using System;
using System.Collections.Generic;
using Mx;
using UnityEngine;

/// Zieht den Fahrer um. Je Muster gibt es ein Bild mit Anteilen (Rot Hauptfarbe, Grün Akzent, Blau hell, Rest dunkel, Deckkraft unter 0,5 Schatten, darüber Staub).
/// Daraus mischt die Grafikkarte beim Umziehen einmal das fertige Farbbild. So bleibt nur das gewählte Outfit im Speicher, und Netz und Stoffe bleiben dieselben.
/// Das Farbbild der Ego-Arme gibt es nur in der Ego-Sicht. Die Muster liegen sonst nur klein im Speicher: Gemischt wird sofort mit dem, was da ist, und noch einmal, sobald das Muster scharf geladen ist
/// Gefüllt von Editor/MotocrossFahrer.cs
public class Kleidung : MonoBehaviour
{
    /// Ein Bild am Körper: Körper, Ego-Arme oder Helm. teile sagt je Bildpunkt, welches Kleidungsstück es ist (0 Trikot, 1 Hose, 2 Handschuh, 3 Stiefel, 4 Helm)
    [Serializable]
    public class Bild
    {
        /// Nur aus dem Helm zu sehen: sonst kein Farbbild (22 MB)
        public bool nurEgo;
        public Renderer[] an;
        public Texture2D[] muster;
        public Texture2D teile;
        public int groesse = 2048;
        [NonSerialized] public RenderTexture fertig;
        [NonSerialized] public Material zuletzt;
        /// Muster, das noch scharf nachlädt · so lange wird höchstens gewartet · ab dann dürfen alle Muster wieder klein werden · ab dann geht das Farbbild weg (Sekunden seit Start, 0 = nie)
        [NonSerialized] public Texture2D laedt;
        [NonSerialized] public float frist, wach, weg;
    }
    [Serializable] public class Zusatz { public Extra was; public GameObject o; }

    /// Sekunden: So lange darf ein Muster zum Laden brauchen · so lange bleiben die Muster nach dem Umziehen scharf (Blättern in der Werkstatt)
    /// und das Farbbild der Ego-Arme nach einem Sturz oder Blick von außen
    const float LADEN = 2, WACH = 20;

    public Bild[] bilder;
    public Zusatz[] zusaetze;
    public Renderer brille;
    bool nurSchatten;
    public Shader mischer;

    static readonly int FARBEN = Shader.PropertyToID("_Farben"), TEILE = Shader.PropertyToID("_Teile"), TON = Shader.PropertyToID("_BaseColor");
    static readonly int[] KARTE = { Shader.PropertyToID("_BaseColorMap0"), Shader.PropertyToID("_BaseColorMap") };
    readonly Vector4[] farben = new Vector4[20];
    /// Im Editor sind die Stoffe Dateien: Was geändert wurde, wird am Ende zurückgestellt
    readonly Dictionary<Material, Texture> vorher = new();
    Material mische;
    MaterialPropertyBlock block;
    Outfit outfit;
    string bike;

    /// Kopien des Spielers (Gegner, Geist) tragen keine Extras
    void Awake() { if (outfit == null && zusaetze != null) foreach (var z in zusaetze) if (z.o) z.o.SetActive(false); }

    /// bikeId entscheidet nur beim Werksoutfit über die Farben
    public void Zeige(Outfit o, string bikeId)
    {
        outfit = o;
        bike = bikeId;
        if (!mischer || bilder == null) return;
        if (!mische) mische = new Material(mischer) { hideFlags = HideFlags.HideAndDontSave };
        var b = Bikes.Finde(bikeId) ?? Bikes.Standard;
        var stuecke = new[] { o.trikot, o.hose, o.handschuh, o.stiefel, o.helm };
        for (int i = 0; i < stuecke.Length; i++)
        {
            farben[i * 4] = Farbe(stuecke[i].haupt ?? b.farbe);
            farben[i * 4 + 1] = Farbe(stuecke[i].akzent ?? b.akzent);
            farben[i * 4 + 2] = Farbe(stuecke[i].hell);
            farben[i * 4 + 3] = Farbe(stuecke[i].dunkel);
        }
        mische.SetVectorArray(FARBEN, farben);
        foreach (var x in bilder) if (x.nurEgo && !nurSchatten) { Leere(x); x.wach = Time.unscaledTime + WACH; } else Fordere(x);
        foreach (var z in zusaetze) if (z.o) z.o.SetActive((o.extra & z.was) != 0);
        Brille(o, b);
        Haenge();
    }
    void Fordere(Bild x)
    {
        if (x.muster == null || x.muster.Length == 0) return;
        var m = x.muster[Mathf.Min((int)outfit.schnitt, x.muster.Length - 1)];
        if (!m) return;
        if (m.streamingMipmaps) m.requestedMipmapLevel = 0;
        x.laedt = Scharf(m) ? null : m;
        x.frist = Time.unscaledTime + LADEN;
        x.wach = Time.unscaledTime + WACH;
        Mische(x, m);
    }
    static bool Scharf(Texture2D m) => !m.streamingMipmaps || m.loadedMipmapLevel == 0;
    /// Sobald ein Muster scharf da ist, wird noch einmal gemischt. Danach dürfen die Muster wieder klein werden
    void Lade()
    {
        float jetzt = Time.unscaledTime;
        foreach (var x in bilder)
        {
            if (x.laedt && (Scharf(x.laedt) || jetzt > x.frist)) { if (x.fertig) Mische(x, x.laedt); x.laedt = null; }
            if (x.weg > 0 && jetzt > x.weg) Leere(x);
            if (x.wach <= 0 || jetzt < x.wach || x.laedt) continue;
            x.wach = 0;
            foreach (var m in x.muster) if (m && m.streamingMipmaps) m.requestedMipmapLevel = m.mipmapCount - 1;
        }
    }
    /// Farbbild freigeben. Die Stoffe bekommen ihr altes Bild zurück
    void Leere(Bild x)
    {
        x.laedt = null;
        x.weg = 0;
        if (!x.fertig) return;
        foreach (var (m, t) in vorher)
            if (m) foreach (var k in KARTE) if (m.HasProperty(k) && m.GetTexture(k) == x.fertig) m.SetTexture(k, t);
        x.fertig.Release();
        Destroy(x.fertig);
        x.fertig = null;
        x.zuletzt = null;
    }
    void Mische(Bild x, Texture2D muster)
    {
        if (!x.fertig)
        {
            x.fertig = new RenderTexture(x.groesse, x.groesse, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            { name = "Outfit", useMipMap = true, autoGenerateMips = false, anisoLevel = 8, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            x.fertig.Create();
        }
        mische.SetTexture(TEILE, x.teile);
        var vorher = RenderTexture.active;
        Graphics.Blit(muster, x.fertig, mische);
        x.fertig.GenerateMips();
        RenderTexture.active = vorher; // Blit lässt sonst das Outfit als Ziel stehen
        x.zuletzt = null;
    }
    void Brille(Outfit o, Bike b)
    {
        if (!brille) return;
        block ??= new MaterialPropertyBlock();
        var m = brille.sharedMaterials;
        for (int i = 0; i < m.Length; i++)
        {
            if (!m[i]) continue;
            string name = Stil.Schalter.Original(m[i]).name; // im Stil Retro heißen die Kopien anders
            bool glas = name == "brille";
            if (!glas && !name.EndsWith("ocker")) continue;
            block.SetColor(TON, Hex(glas ? o.glas : o.band ?? b.akzent));
            brille.SetPropertyBlock(block, i);
        }
    }
    /// Aus dem Helm gesehen werfen die Extras nur Schatten, wie der Rumpf. Dafür brauchen die Ego-Arme jetzt ihr Farbbild
    public void NurSchatten(bool an)
    {
        if (an == nurSchatten || zusaetze == null) return;
        nurSchatten = an;
        if (outfit != null && mische && bilder != null)
        {
            foreach (var x in bilder) if (x.nurEgo) { x.weg = an ? 0 : Time.unscaledTime + WACH; if (an && !x.fertig) Fordere(x); }
            Haenge();
        }
        foreach (var z in zusaetze)
            if (z.o && z.o.TryGetComponent<Renderer>(out var r)) r.shadowCastingMode = an ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
    }
    /// Der Fuhrpark hängt beim Wechsel des Motorrads andere Stoffe an: Dann kommt das Farbbild auch dorthin
    void LateUpdate()
    {
        if (outfit == null || bilder == null) return;
        Lade();
        Haenge();
    }
    void Haenge()
    {
        foreach (var x in bilder)
        {
            if (!x.fertig || x.an.Length == 0 || !x.an[0]) continue;
            var m = x.an[0].sharedMaterial;
            if (m == x.zuletzt || !m) continue;
            x.zuletzt = m;
            foreach (var k in KARTE)
            {
                if (!m.HasProperty(k)) continue;
                if (!vorher.ContainsKey(m)) vorher[m] = m.GetTexture(k);
                m.SetTexture(k, x.fertig);
                break;
            }
        }
    }
    void OnDestroy()
    {
        foreach (var (m, t) in vorher)
            if (m) foreach (var k in KARTE) if (m.HasProperty(k)) { m.SetTexture(k, t); break; }
        if (bilder != null) foreach (var x in bilder) if (x.fertig) { x.fertig.Release(); Destroy(x.fertig); }
        if (mische) Destroy(mische);
    }
    static Color Hex(string s) => ColorUtility.TryParseHtmlString(s, out var c) ? c : Color.magenta;
    static Vector4 Farbe(string s) => Hex(s).linear;
}
