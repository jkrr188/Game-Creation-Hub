using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

/// Zeichnet die beiden fernen Schattenstufen der Sonne nur alle paar Bilder neu, die nahen (Rillen, Motorrad) in jedem.
/// Warum das hält (HDRP 17.3): Alle Stufen liegen in einem Bild, das stehen bleibt (HDShadowManager.cs:770), übersprungene Stufen fasst niemand an
/// (HDShadowAtlas.cs:368) und sucht niemand ab (HDShadowCullingUtils.cs, splitExclusionMask). Der Shader zählt dazu, wie weit die Kamera seither gefahren ist
/// (cacheTranslationDelta), der Schatten bleibt also an seinem Ort. Nur der Ausschnitt hinkt nach: Das deckt der weiche Rand der Stufe, solange er nicht
/// zu weit wandert, und dafür sorgt RAND. Nie werden beide fernen Stufen im selben Bild gezeichnet, außer nach einem Sprung der Kamera
public sealed class Schattentakt
{
    // ---------- Zahlen zum Nachstellen ----------
    /// Spätestens nach so vielen Bildern ist die Stufe wieder dran. 1 = jedes Bild
    static readonly int[] TAKT = { 1, 1, 2, 8 };
    /// Statt TAKT für die dritte Stufe (rund 30 bis 90 m), solange dort nichts fährt: Baumschatten stehen still. Bei 90 Bildern/s sind das gut 20 Schattenbilder je Sekunde
    const int TAKT_STILL = 4;
    /// So weit darf die Mitte der Stufe wandern, Anteil ihrer Reichweite, dann kommt sie früher dran. Der weiche Rand ist rund 7 % breit
    const float RAND = .04f;
    /// Nach Sprung, Neustart oder neuen Schattenwerten so viele Bilder alles
    const int VOLL = 3;

    /// Zum Vergleichen beim Messen: false = jede Stufe in jedem Bild
    public static bool An = true;
    /// Meldet Feld in jedem Bild, in dem ein Gegner in der dritten Stufe Schatten wirft: Dann bleibt es bei jedem zweiten Bild, sonst zuckte sein Schatten. Gilt nur für das nächste Zeichnen
    public static bool Bewegt;
    /// Stufen, die im letzten Bild gezeichnet wurden (Bitmuster)
    public static int Gezeichnet { get; private set; } = 15;

    HDAdditionalLightData sonne;
    Light licht;
    Vector4 werte;
    Quaternion richtung;
    int voll, seitSuche, allein;
    readonly int[] alter = new int[4];
    readonly Vector3[] mitte = new Vector3[4];

    /// Alles neu, sobald das nächste Bild kommt
    public void Neu() => voll = VOLL;

    /// Vor jedem Zeichnen. nur = außer dieser Kamera zeichnet niemand: Die Stufen gehören immer der Kamera, die zuletzt gezeichnet hat
    public void VorDemBild(Camera k, bool nur)
    {
        if (!nur) allein = 0; else if (allein < 5) allein++;
        if (!sonne || !sonne.isActiveAndEnabled) Suche();
        if (!sonne) return;
        if (!An || allein < 5 || licht.shadows == LightShadows.None) { Aus(); return; }
        if (sonne.shadowUpdateMode != ShadowUpdateMode.OnDemand)
        {
            sonne.shadowUpdateMode = ShadowUpdateMode.OnDemand;
            voll = VOLL;
        }

        var h = HDCamera.GetOrCreate(k).volumeStack?.GetComponent<HDShadowSettings>();
        if (h == null) { Aus(); return; }
        float weit = h.maxShadowDistance.value;
        int stufen = h.cascadeShadowSplitCount.value;
        var neu = new Vector4(h.cascadeShadowSplit0.value, h.cascadeShadowSplit1.value, h.cascadeShadowSplit2.value, stufen);
        var dreh = sonne.transform.rotation;
        if (neu != werte || Quaternion.Angle(dreh, richtung) > .05f) voll = VOLL;
        (werte, richtung) = (neu, dreh);

        int zeichne = 0, beste = -1, ruhig = Bewegt ? TAKT[2] : TAKT_STILL;
        Bewegt = false;
        float dran = 0, ab = 0;
        var o = k.transform;
        for (int i = 0; i < stufen; i++)
        {
            float bis = i < stufen - 1 ? neu[i] * weit : weit;
            var hier = o.position + o.forward * ((ab + bis) / 2);
            float wandert = (hier - mitte[i]).magnitude / (bis * RAND);
            ab = bis;
            alter[i]++;
            int takt = i == 2 ? ruhig : TAKT[i];
            if (voll > 0 || takt <= 1 || wandert > 2) zeichne |= 1 << i;
            else
            {
                float wie = Mathf.Max((float)alter[i] / takt, wandert);
                if (wie >= 1 && wie > dran) (beste, dran) = (i, wie);
            }
        }
        // Von den fernen nur die, die es am nötigsten hat. Die andere kommt im nächsten Bild
        if (beste >= 0 && (zeichne & 12) == 0) zeichne |= 1 << beste;
        ab = 0;
        for (int i = 0; i < stufen; i++)
        {
            float bis = i < stufen - 1 ? neu[i] * weit : weit;
            if ((zeichne >> i & 1) != 0)
            {
                sonne.RequestSubShadowMapRendering(i);
                alter[i] = 0;
                mitte[i] = o.position + o.forward * ((ab + bis) / 2);
            }
            ab = bis;
        }
        if (voll > 0) voll--;
        Gezeichnet = zeichne;
    }
    /// Zurück zum gewöhnlichen Weg: jede Stufe in jedem Bild
    public void Aus()
    {
        if (sonne && sonne.shadowUpdateMode != ShadowUpdateMode.EveryFrame) sonne.shadowUpdateMode = ShadowUpdateMode.EveryFrame;
        Gezeichnet = 15;
    }
    void Suche()
    {
        if (seitSuche-- > 0) return;
        seitSuche = 30;
        sonne = null;
        foreach (var l in Object.FindObjectsByType<HDAdditionalLightData>(FindObjectsSortMode.None))
            if (l.isActiveAndEnabled && l.TryGetComponent<Light>(out var q) && q.type == LightType.Directional && q.shadows != LightShadows.None) (sonne, licht) = (l, q);
    }
}
