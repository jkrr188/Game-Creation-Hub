using System;
using System.Collections.Generic;
using UnityEngine;

/// Form eines Baums nur für seinen Schatten: jeder Zweigbüschel ein unregelmäßiges Dreieck, dazu ein dreikantiger Stamm. Dazwischen fällt Licht durch, der Schatten wird gefiedert.
/// Früher waren es übereinander hängende geschlossene Röcke. Bei 15 Grad Sonne ist ein Schatten viermal so lang wie hoch, da sah man jede Rockkante als meterlangen schwarzen Keil.
/// Kein ausgeschnittenes Bild: Die Schattenkarte muss dafür keinen einzigen Zweig nachschlagen. Reine Rechnung, Editor/MotocrossNatur.cs macht daraus Netze
public static class Schattennetz
{
    const float ENG = .86f;   // die Ecken der Zweigbilder sind durchsichtig, der sichtbare Baum ist schmaler
    const float HOEHE = 1.7f; // Büschel trennen sich eher in der Höhe als in der Breite: Die tiefe Sonne zieht jeden Höhenunterschied in die Länge

    /// punkte = Ecken der Zweige (Fuß auf 0, Y oben) · zahl = Dreiecke für die Zweige · fuelle = wie weit ein Dreieck über seinen Büschel reicht · kern = Dicke des dunklen Inneren (0 = lichte Kiefer, .6 = dichte Fichte) · stamm = Halbmesser am Fuß
    public static (Vector3[] ecken, int[] drei) Rechne(IReadOnlyList<Vector3> punkte, int zahl, float fuelle, float kern, float stamm)
    {
        var v = new List<Vector3>(); var d = new List<int>(); float hoch = 0; foreach (var p in punkte) hoch = Mathf.Max(hoch, p.y); if (hoch <= 0) return (v.ToArray(), d.ToArray());
        uint z = 2463534242; float Z() { z ^= z << 13; z ^= z >> 17; z ^= z << 5; return (z & 0xffffff) / 16777216f; }
        // Büschel: Punkte der Zweige um gut verteilte Mitten sammeln (erst die jeweils fernste Stelle, dann achtmal nachrücken)
        int n = punkte.Count; zahl = Mathf.Min(zahl, Mathf.Max(1, n / 3)); var mitte = new Vector3[zahl]; var wem = new int[n]; var weg = new float[n]; for (int i = 0; i < n; i++) weg[i] = 1e9f; int naechster = 0;
        static float Weit(Vector3 a, Vector3 b) { float x = a.x - b.x, y = (a.y - b.y) * HOEHE, w = a.z - b.z; return x * x + y * y + w * w; }
        for (int k = 0; k < zahl; k++) { mitte[k] = punkte[naechster]; float fern = -1; for (int i = 0; i < n; i++) { weg[i] = Mathf.Min(weg[i], Weit(punkte[i], mitte[k])); float w = weg[i] * (.4f + .6f * Z()); if (w > fern) { fern = w; naechster = i; } } }
        for (int lauf = 0; lauf < 8; lauf++)
        {
            for (int i = 0; i < n; i++) { float nah = 1e9f; for (int k = 0; k < zahl; k++) { float w = Weit(punkte[i], mitte[k]); if (w < nah) { nah = w; wem[i] = k; } } }
            var summe = new Vector3[zahl]; var je = new int[zahl]; for (int i = 0; i < n; i++) { summe[wem[i]] += punkte[i]; je[wem[i]]++; } for (int k = 0; k < zahl; k++) if (je[k] > 0) mitte[k] = summe[k] * (1f / je[k]);
        }
        float krone = hoch * .9f; for (int k = 0; k < zahl; k++)
        {
            // Hauptrichtungen des Büschels: die längste und die zweitlängste spannen das Dreieck auf, die Spitze zeigt vom Stamm weg
            float xx = 0, yy = 0, zz = 0, xy = 0, xz = 0, yz = 0; int m = 0; for (int i = 0; i < n; i++) if (wem[i] == k) { var q = punkte[i] - mitte[k]; xx += q.x * q.x; yy += q.y * q.y; zz += q.z * q.z; xy += q.x * q.y; xz += q.x * q.z; yz += q.y * q.z; m++; } if (m < 2) continue;
            Vector3 Mal(Vector3 a) => new(xx * a.x + xy * a.y + xz * a.z, xy * a.x + yy * a.y + yz * a.z, xz * a.x + yz * a.y + zz * a.z); static float Punkt(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z; static float Lang(Vector3 a) => Mathf.Sqrt(Punkt(a, a));
            Vector3 Achse(Vector3 a, Vector3 ohne) { for (int r = 0; r < 14; r++) { a -= ohne * Punkt(a, ohne); float l = Lang(a); if (l < 1e-9f) return new Vector3(0, 0, 0); a = Mal(a * (1 / l)); } a -= ohne * Punkt(a, ohne); float e = Lang(a); return e < 1e-9f ? new Vector3(0, 0, 0) : a * (1 / e); }
            var laengs = Achse(new Vector3(.61f, .37f, .53f), new Vector3(0, 0, 0)); var quer = Achse(new Vector3(-.43f, .77f, .21f), laengs); float s1 = Mathf.Sqrt(Punkt(laengs, Mal(laengs)) / m), s2 = Mathf.Max(.35f * s1, Mathf.Sqrt(Mathf.Max(0, Punkt(quer, Mal(quer)) / m)));
            if (laengs.x * mitte[k].x + laengs.z * mitte[k].z < 0) laengs = laengs * -1; float a1 = fuelle * s1, a2 = fuelle * s2; int ab = v.Count; var hier = new Vector3(mitte[k].x * ENG, mitte[k].y, mitte[k].z * ENG);
            v.Add(hier + laengs * (a1 * (1.4f + .6f * Z())) + quer * (a2 * (Z() - .5f))); v.Add(hier - laengs * (a1 * (.6f + .7f * Z())) + quer * (a2 * (1.0f + .6f * Z()))); v.Add(hier - laengs * (a1 * (.6f + .7f * Z())) - quer * (a2 * (1.0f + .6f * Z()))); d.Add(ab); d.Add(ab + 1); d.Add(ab + 2);
        }
        // Inneres der Krone: eine schmale unregelmäßige Säule, deren Rand die Zweige verdecken
        if (kern > 0)
        {
            int ringe = zahl > 300 ? 16 : zahl > 90 ? 6 : 4, seiten = zahl > 300 ? 7 : zahl > 90 ? 4 : 3; /* mit 6 × 4 war der Kern großer Fichten im Schatten ein Sägeblatt */ float unten = hoch; foreach (var p in punkte) unten = Mathf.Min(unten, p.y); unten = Mathf.Max(unten, hoch * .03f); int ab = v.Count;
            for (int j = 0; j <= ringe; j++)
            {
                float y = Mathf.Lerp(unten, hoch, j / (float)ringe), band = (hoch - unten) / ringe * .6f, sx = 0, sz = 0, sr = 0; int m = 0; foreach (var p in punkte) if (Mathf.Abs(p.y - y) < band) { sx += p.x; sz += p.z; sr += Mathf.Sqrt(p.x * p.x + p.z * p.z); m++; }
                if (m > 0) { sx /= m; sz /= m; sr /= m; } float r = j == ringe ? .02f : kern * sr * (j == 0 ? .6f : 1); for (int k = 0; k < seiten; k++) { float w = (k + .5f * (j % 2) + .4f * Z()) * 2 * Mathf.PI / seiten, g = r * (.7f + .6f * Z()); v.Add(new(sx * .5f + Mathf.Cos(w) * g, y + band * .5f * (Z() - .5f), sz * .5f + Mathf.Sin(w) * g)); }
            }
            for (int j = 0; j < ringe; j++) for (int k = 0; k < seiten; k++) { int a = ab + j * seiten + k, b = ab + j * seiten + (k + 1) % seiten; d.AddRange(new[] { a, a + seiten, b, b, a + seiten, b + seiten }); }
        }
        int s = v.Count; for (int k = 0; k < 3; k++) { float w = k * 2 * Mathf.PI / 3; var a = new Vector3(Mathf.Cos(w), 0, Mathf.Sin(w)); v.Add(a * (stamm * .75f) - Vector3.up * .3f); v.Add(a * (stamm * .3f) + Vector3.up * krone); }
        for (int k = 0; k < 3; k++) { int a = s + k * 2, b = s + (k + 1) % 3 * 2; d.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 }); }
        return (v.ToArray(), d.ToArray());
    }

    /// Wurzelanlauf: ein Stern aus Wurzeln, der am Stamm hochläuft und im Boden verschwindet. uv im Bild „waldstreu“: oben Rinde, unten Moos
    public static (Vector3[] ecken, Vector2[] uv, int[] drei) Wurzeln(float r, int wurzeln)
    {
        var v = new List<Vector3>(); var u = new List<Vector2>(); var d = new List<int>(); int n = wurzeln * 2;
        // Der oberste Ring steckt im Stamm: Stand er davor, sah der Anlauf aus wie ein Blumentopf.
        // Höhe, Weite in der Kerbe, Weite auf der Wurzel, Höhe im Bild
        var ringe = new[] { (y: 1.05f + r, tal: .50f, grat: .56f, t: .98f), (y: .42f + .4f * r, tal: .90f, grat: 1.24f, t: .62f), (y: .10f, tal: 1.22f, grat: 2.05f, t: .34f), (y: -.16f, tal: 1.45f, grat: 3.1f, t: .16f), (y: -.60f, tal: 1.6f, grat: 3.7f, t: .02f) };
        foreach (var q in ringe) for (int k = 0; k <= n; k++) { bool grat = k % 2 == 1; float w = (k + .35f * Mathf.Sin(k % n * 2.3f)) * Mathf.PI / wurzeln, lang = .80f + .4f * Mathf.Abs(Mathf.Sin(k % n * 1.7f + 1)), f = grat ? 1 + (q.grat - 1) * lang : q.tal; v.Add(new(Mathf.Cos(w) * r * f, q.y, Mathf.Sin(w) * r * f)); u.Add(new(.01f + .48f * k / n, .004f + .242f * q.t)); }
        for (int j = 0; j + 1 < ringe.Length; j++) for (int k = 0; k < n; k++) { int a = j * (n + 1) + k, b = a + n + 1; d.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 }); }
        return (v.ToArray(), u.ToArray(), d.ToArray());
    }
}
