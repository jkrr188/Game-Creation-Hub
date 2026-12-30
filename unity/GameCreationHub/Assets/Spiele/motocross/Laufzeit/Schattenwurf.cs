using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// Wer wirft wie weit Schatten: Pfosten, Ballen, Steine und Stümpfe nur, solange man ihren Schatten sieht. Die feine Fahrbahn wirft fern gar keinen,
/// dort wirft das Gelände darunter, das jeden Sprung auch hat. Bäume und Büsche regelt der Bau über ihre Detailstufen (MotocrossNatur.Schatten), die bleiben hier unberührt
public sealed class Schattenwurf
{
    // ---------- Zahlen zum Nachstellen ----------
    /// Reichweite je Meter Größe, mindestens NAH · größer als KLEIN zählt nicht als Kleinzeug · so weit reicht der Schatten der feinen Fahrbahn · Meter Luft zwischen aus und an
    const float JE_METER = 45, NAH = 40, KLEIN = 4, FAHRBAHN = 62, LUFT = 5;
    /// In so vielen Bildern ist jedes Ding einmal dran · so viele wechseln höchstens je Bild
    const int RUNDE = 24, WECHSEL = 10;

    /// Zum Vergleichen beim Messen: false = alle werfen so weit wie gebaut
    public static bool An = true;

    struct Ding { public Renderer r; public Vector3 ort; public float weit; public bool wirft; }
    Ding[] dinge = System.Array.Empty<Ding>();
    int reihe;
    bool galt;

    /// Einmal je Szene, wenn alles steht
    public void Sammle(float schattenweite)
    {
        var l = new List<Ding>();
        var boden = new HashSet<Renderer>();
        foreach (var n in Object.FindObjectsByType<BodenNetz>(FindObjectsSortMode.None)) if (n.fern != null) boden.UnionWith(n.fern);
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (r.shadowCastingMode != ShadowCastingMode.On) continue;
            float weit;
            Vector3 ort;
            if (boden.Contains(r)) (weit, ort) = (FAHRBAHN, r.bounds.center);
            else
            {
                if (r.GetComponentInParent<BodenNetz>(true) || r.GetComponentInParent<Motorrad>(true)) continue; // die nahen Bodenstücke wandern, die Motorräder regelt Feld
                var g = r.GetComponentInParent<LODGroup>(true);
                var skala = g ? g.transform.lossyScale : Vector3.one;
                float gross = g ? g.size * Mathf.Max(skala.x, skala.y, skala.z) : r.bounds.size.magnitude;
                if (gross > KLEIN || gross <= 0) continue;
                (weit, ort) = (Mathf.Max(NAH, gross * JE_METER), g ? g.transform.position : r.bounds.center);
            }
            if (weit < schattenweite) l.Add(new Ding { r = r, ort = ort, weit = weit, wirft = true });
        }
        dinge = l.ToArray();
        reihe = 0;
        galt = An;
        if (An) Pruefe(Camera.main ? Camera.main.transform.position : default, dinge.Length, int.MaxValue);
        Debug.Log($"SCHATTENWURF {dinge.Length} Dinge werfen nur nah");
    }
    public void Bild(Vector3 auge)
    {
        if (dinge.Length == 0) return;
        if (galt != An) { galt = An; Pruefe(auge, dinge.Length, int.MaxValue); return; }
        if (An) Pruefe(auge, dinge.Length / RUNDE + 1, WECHSEL);
    }
    public void Alle(Vector3 auge) { if (An && dinge.Length > 0) Pruefe(auge, dinge.Length, int.MaxValue); }

    void Pruefe(Vector3 auge, int zahl, int wechsel)
    {
        while (zahl-- > 0 && wechsel > 0)
        {
            reihe = (reihe + 1) % dinge.Length;
            ref var d = ref dinge[reihe];
            float w = d.weit + (d.wirft ? LUFT : 0);
            bool soll = !An || (d.ort - auge).sqrMagnitude < w * w;
            if (soll == d.wirft || !d.r) continue;
            d.wirft = soll;
            d.r.shadowCastingMode = soll ? ShadowCastingMode.On : ShadowCastingMode.Off;
            wechsel--;
        }
    }
}
