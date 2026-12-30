using System;
using System.Collections.Generic;
using UnityEngine;

/// Grobe, geschlossene Form eines Baums nur für seinen Schatten: übereinander hängende gezackte Röcke und ein dreikantiger Stamm, zusammen gut hundert Dreiecke.
/// Kein ausgeschnittenes Bild: Die Schattenkarte muss dafür keinen einzigen Zweig nachschlagen. Reine Rechnung, Editor/MotocrossNatur.cs macht daraus Netze
public static class Schattennetz
{
    const float ENG = .80f, KERBE = .52f; // schmaler als der Baum, damit die Zweigspitzen Licht behalten; so tief sind die Kerben zwischen den Zacken

    /// punkte = Ecken der Zweige (Fuß auf 0, Y oben) · lagen = Röcke übereinander · zacken = Spitzen je Rock · stamm = Halbmesser am Fuß
    public static (Vector3[] ecken, int[] drei) Rechne(IReadOnlyList<Vector3> punkte, int lagen, int zacken, float stamm)
    {
        var v = new List<Vector3>(); var d = new List<int>(); float hoch = 0; foreach (var p in punkte) hoch = Mathf.Max(hoch, p.y); if (hoch <= 0) return (v.ToArray(), d.ToArray());
        var je = new List<Vector3>[lagen]; for (int i = 0; i < lagen; i++) je[i] = new(); foreach (var p in punkte) je[Mathf.Clamp((int)(p.y / hoch * lagen), 0, lagen - 1)].Add(p);
        float dicke = hoch / lagen; int voll = 0; foreach (var l in je) voll += l.Count; float krone = hoch; var mitteUnten = Vector3.zero; bool erste = true;
        for (int i = 0; i < lagen; i++)
        {
            var l = je[i]; if (l.Count < Mathf.Max(6, voll / lagen / 14)) continue; float mx = 0, mz = 0; foreach (var p in l) { mx += p.x; mz += p.z; } mx /= l.Count; mz /= l.Count;
            var alle = new List<float>(l.Count); foreach (var p in l) alle.Add(Weg(p)); alle.Sort(); float Weg(Vector3 p) => Mathf.Sqrt((p.x - mx) * (p.x - mx) + (p.z - mz) * (p.z - mz));
            float mittel = alle[(int)(alle.Count * .86f)]; if (mittel < Mathf.Max(.12f, hoch * .018f)) continue; // nur Stamm
            // Je Zacke die Weite der Zweige in ihrer Richtung
            var weit = new float[zacken]; for (int k = 0; k < zacken; k++) { var q = new List<float>(); foreach (var p in l) if (Mathf.Abs(Dreh(Mathf.Atan2(p.z - mz, p.x - mx) - Winkel(k, i))) < Mathf.PI / zacken) q.Add(Weg(p)); q.Sort(); weit[k] = q.Count < 4 ? mittel * .7f : Mathf.Lerp(mittel, q[(int)(q.Count * .90f)], .7f); }
            float Winkel(int k, int lage) => (k + (lage % 2) * .5f) * 2 * Mathf.PI / zacken; static float Dreh(float w) => Mathf.Atan2(Mathf.Sin(w), Mathf.Cos(w));
            float unten = i * dicke + .10f * dicke, oben = Mathf.Min(hoch, unten + dicke * 1.45f); int ab = v.Count; v.Add(new(mx, oben, mz));
            for (int k = 0; k < zacken * 2; k++) { bool spitze = k % 2 == 0; float w = Winkel(0, i) + k * Mathf.PI / zacken, r = ENG * (spitze ? weit[k / 2] : KERBE * .5f * (weit[k / 2] + weit[(k / 2 + 1) % zacken])); v.Add(new(mx + Mathf.Cos(w) * r, unten + (spitze ? 0 : .30f * dicke), mz + Mathf.Sin(w) * r)); }
            for (int k = 0; k < zacken * 2; k++) { d.Add(ab); d.Add(ab + 1 + (k + 1) % (zacken * 2)); d.Add(ab + 1 + k); }
            if (erste) { erste = false; krone = Mathf.Lerp(unten, oben, .7f); mitteUnten = new(mx, 0, mz); }
        }
        int s = v.Count; for (int k = 0; k < 3; k++) { float w = k * 2 * Mathf.PI / 3; var a = new Vector3(Mathf.Cos(w), 0, Mathf.Sin(w)); v.Add(a * stamm - Vector3.up * .3f); v.Add(mitteUnten + a * (stamm * .7f) + Vector3.up * krone); }
        for (int k = 0; k < 3; k++) { int a = s + k * 2, b = s + (k + 1) % 3 * 2; d.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 }); }
        return (v.ToArray(), d.ToArray());
    }

    /// Wurzelanlauf: ein Stern aus Wurzeln, der am Stamm hochläuft und im Boden verschwindet. uv im Bild „waldstreu“: oben Rinde, unten Moos
    public static (Vector3[] ecken, Vector2[] uv, int[] drei) Wurzeln(float r, int wurzeln)
    {
        var v = new List<Vector3>(); var u = new List<Vector2>(); var d = new List<int>(); int n = wurzeln * 2;
        // Höhe, Weite in der Kerbe, Weite auf der Wurzel, Höhe im Bild
        var ringe = new[] { (y: 1.05f + r, tal: 1.00f, grat: 1.03f, t: .98f), (y: .42f + .4f * r, tal: 1.06f, grat: 1.32f, t: .62f), (y: .10f, tal: 1.22f, grat: 2.05f, t: .34f), (y: -.16f, tal: 1.45f, grat: 3.1f, t: .16f), (y: -.60f, tal: 1.6f, grat: 3.7f, t: .02f) };
        foreach (var q in ringe) for (int k = 0; k <= n; k++) { bool grat = k % 2 == 1; float w = (k + .35f * Mathf.Sin(k % n * 2.3f)) * Mathf.PI / wurzeln, lang = .80f + .4f * Mathf.Abs(Mathf.Sin(k % n * 1.7f + 1)), f = grat ? 1 + (q.grat - 1) * lang : q.tal; v.Add(new(Mathf.Cos(w) * r * f, q.y, Mathf.Sin(w) * r * f)); u.Add(new(.01f + .48f * k / n, .004f + .242f * q.t)); }
        for (int j = 0; j + 1 < ringe.Length; j++) for (int k = 0; k < n; k++) { int a = j * (n + 1) + k, b = a + n + 1; d.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 }); }
        return (v.ToArray(), u.ToArray(), d.ToArray());
    }
}
