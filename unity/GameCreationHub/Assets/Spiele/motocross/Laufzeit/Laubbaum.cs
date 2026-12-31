using System;
using System.Collections.Generic;
using UnityEngine;

/// Laubbäume mit Blättern in echter Größe: ein Stamm, der sich verzweigt, und an den Zweigenden Büschel aus gut einen halben Meter breiten Zweigbildern (selbst gemalt, „laubzweig“).
/// Die Bäume des Repertoires hängen 2 m große Bilder an den Ast, einzeln beleuchtet sah jedes aus wie ein riesiges Blatt. Hier schauen alle Normalen aus der Krone heraus.
/// Reine Rechnung, bei gleicher Saat immer gleich. Editor/MotocrossBaeume.cs macht daraus Netze
public sealed class Laubbaum
{
    public sealed class Netz { public readonly List<Vector3> v = new(), n = new(); public readonly List<Vector2> u = new(); public readonly List<int> d = new(); }
    /// hoch, breit = Meter · frei = Anteil des Stamms ohne Äste · steil = wie sehr die Äste nach oben zeigen (0…1) · zweige = Büschel in der vollen Stufe · hell = Reihe im Bild (0 = rundes Laub, 1 = kleines, helles)
    public struct Art { public string name; public int saat, staemme, aeste, zweige, hell; public float hoch, breit, frei, steil, stamm, bild; }
    public static readonly Art[] ARTEN =
    {
        new() { name = "ahorn", saat = 11, staemme = 1, aeste = 17, zweige = 3500, hoch = 14, breit = 10.5f, frei = .18f, steil = .34f, stamm = .26f, bild = .80f },
        new() { name = "esche", saat = 23, staemme = 1, aeste = 22, zweige = 2500, hoch = 15.5f, breit = 6.6f, frei = .22f, steil = .55f, stamm = .17f, bild = .68f, hell = 1 },
        new() { name = "hasel", saat = 37, staemme = 6, aeste = 5, zweige = 660, hoch = 2.1f, breit = 2.4f, frei = .06f, steil = .75f, stamm = .032f, bild = .46f, hell = 1 },
        new() { name = "strauch", saat = 53, staemme = 8, aeste = 4, zweige = 420, hoch = 1.35f, breit = 2.1f, frei = .05f, steil = .55f, stamm = .022f, bild = .35f, hell = 1 },
    };
    /// Büschel, Größe der Bilder und Seiten der Äste je Detailstufe
    static readonly (float zahl, float gross, int seiten, int feinst)[] STUFEN = { (1, 1, 7, 2), (.46f, 1.42f, 5, 1), (.18f, 2.1f, 4, 0) };

    public readonly Netz holz = new(), laub = new();
    readonly Art a; readonly int seiten, feinst; uint k; readonly List<(Vector3 p, Vector3 r)> enden = new();
    float Z() { k ^= k << 13; k ^= k >> 17; k ^= k << 5; return (k & 0xffffff) / 16777216f; }
    static Vector3 Eins(Vector3 p) { float l = Mathf.Sqrt(p.x * p.x + p.y * p.y + p.z * p.z); return l < 1e-6f ? new Vector3(0, 1, 0) : p * (1 / l); }
    static Vector3 Kreuz(Vector3 a, Vector3 b) => new(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
    static Vector3 Zwischen(Vector3 a, Vector3 b, float t) => a + (b - a) * t;
    static float Punkt(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;

    public Laubbaum(Art art, int stufe)
    {
        a = art; k = (uint)(art.saat * 7919 + 13); for (int i = 0; i < 8; i++) Z(); float gross; float zahl; (zahl, gross, seiten, feinst) = STUFEN[stufe]; if (art.staemme > 1) { seiten = Math.Max(3, seiten - 2); feinst = 0; } bool nurStamm = art.staemme > 1 && stufe == 2; // in Büschen sieht man die feinen Zweige nie, sie waren vier Fünftel der Dreiecke
        for (int s = 0; s < a.staemme; s++)
        {
            float w = s * 2.4f + Z(), schief = a.staemme > 1 ? .20f + .22f * Z() : .03f, lang = a.hoch * (a.staemme > 1 ? .72f + .2f * Z() : .90f); var fuss = a.staemme > 1 ? new Vector3(Mathf.Cos(w) * a.hoch * .035f, -.1f, Mathf.Sin(w) * a.hoch * .035f) : new Vector3(0, -.15f, 0);
            var stamm = Lauf(fuss, Eins(new Vector3(Mathf.Cos(w) * schief, 1, Mathf.Sin(w) * schief)), lang, 9, .10f, .10f); Rohr(stamm, a.stamm, a.stamm * .16f, seiten, 1.15f);
            for (int i = 0; i < a.aeste; i++)
            {
                float h = Mathf.Lerp(a.frei, .97f, (i + .6f * Z()) / a.aeste), wo = h * (stamm.Length - 1); int j = Math.Min((int)wo, stamm.Length - 2); var p = Zwischen(stamm[j], stamm[j + 1], wo - j); float um = i * 2.39996f + .6f * Z() + s;
                // Eiförmige Krone: unten schnell breit, oben rund
                float t = (h - a.frei) / (1 - a.frei), weit = a.breit * .5f * Mathf.Pow(Mathf.Sin(Mathf.PI * (.16f + .80f * t)), .7f) * (.72f + .46f * Z()) * (a.staemme > 1 ? .62f : 1), hebt = Mathf.Lerp(.25f, 1.5f, a.steil) * (.55f + .9f * t);
                var ast = Lauf(p, Eins(new Vector3(Mathf.Cos(um), hebt, Mathf.Sin(um))), weit * Mathf.Sqrt(1 + hebt * hebt * .55f), 5, .16f, .10f); float dick = Mathf.Max(a.hoch * .0015f, a.stamm * .42f * (1 - .72f * h)); if (!nurStamm) Rohr(ast, dick, dick * .25f, Math.Max(3, seiten - 2), 0);
                for (int q = 0; q < 6; q++)
                {
                    float b = .34f + .13f * q, bo = b * (ast.Length - 1); int bj = Math.Min((int)bo, ast.Length - 2); var bp = Zwischen(ast[bj], ast[bj + 1], bo - bj); var hin = Eins(ast[bj + 1] - ast[bj]); var quer = Eins(Kreuz(hin, new Vector3(0, 1, 0))) * (q % 2 == 0 ? 1 : -1);
                    var ab = Lauf(bp, Eins(hin * .55f + quer * (.75f + .4f * Z()) + new Vector3(0, .5f * (Z() - .25f), 0)), weit * (.44f - .035f * q) * (.8f + .5f * Z()), 3, .20f, .06f); if (feinst > 0) Rohr(ab, dick * .32f, dick * .1f, 3, 0);
                    for (int e = 1; e < ab.Length; e++) enden.Add((ab[e], Eins(ab[e] - ab[e - 1]))); enden.Add((Zwischen(ab[0], ab[1], .6f), quer));
                }
                enden.Add((ast[^1], Eins(ast[^1] - ast[^2])));
            }
            enden.Add((stamm[^1], new Vector3(0, 1, 0)));
        }
        Laub((int)(a.zweige * zahl), a.bild * gross);
    }
    /// Gekrümmter Lauf eines Asts: weicht zufällig ab und richtet sich zum Licht auf
    Vector3[] Lauf(Vector3 p, Vector3 r, float lang, int teile, float wirr, float hebt)
    {
        var o = new Vector3[teile + 1]; o[0] = p; for (int i = 1; i <= teile; i++) { r = Eins(r + new Vector3((Z() - .5f) * 2 * wirr, (Z() - .5f) * wirr + hebt * .5f, (Z() - .5f) * 2 * wirr)); p += r * (lang / teile); o[i] = p; } return o;
    }
    void Rohr(Vector3[] p, float r0, float r1, int n, float fuss)
    {
        int ab = holz.v.Count; float lang = 0; for (int i = 0; i < p.Length; i++)
        {
            if (i > 0) { var q = p[i] - p[i - 1]; lang += Mathf.Sqrt(Punkt(q, q)); } var hin = Eins(p[Math.Min(i + 1, p.Length - 1)] - p[Math.Max(i - 1, 0)]); var x = Eins(Kreuz(Mathf.Abs(hin.y) > .9f ? new Vector3(1, 0, 0) : new Vector3(0, 1, 0), hin)); var y = Kreuz(hin, x); float t = i / (p.Length - 1f), r = Mathf.Lerp(r0, r1, Mathf.Pow(t, .8f)) * (1 + (i == 0 ? fuss * .55f : 0));
            for (int j = 0; j <= n; j++) { float w = j * 2 * Mathf.PI / n; var m = x * Mathf.Cos(w) + y * Mathf.Sin(w); holz.v.Add(p[i] + m * r); holz.n.Add(m); holz.u.Add(new Vector2(j / (float)n * Mathf.Max(1, Mathf.Round(r0 * 6.3f)), lang * .8f)); }
        }
        for (int i = 0; i + 1 < p.Length; i++) for (int j = 0; j < n; j++) { int c = ab + i * (n + 1) + j, d = c + n + 1; holz.d.Add(c); holz.d.Add(c + 1); holz.d.Add(d); holz.d.Add(d); holz.d.Add(c + 1); holz.d.Add(d + 1); }
    }
    /// Zweigbilder: Jedes hängt mit dem Stiel am Astende, beliebig um seinen Stiel gedreht und über die Diagonale geknickt, zwei Dreiecke.
    /// Lagen alle fast waagerecht, sah man sie aus Augenhöhe von der Kante: Der Baum bestand aus langen Wedeln
    void Laub(int zahl, float g)
    {
        float unten = 1e9f, oben = 0; foreach (var (p, _) in enden) { unten = Mathf.Min(unten, p.y); oben = Mathf.Max(oben, p.y); } var mitte = new Vector3(0, Mathf.Lerp(unten, oben, .42f), 0); float halb = (oben - unten) * .5f, breit = a.breit * .5f;
        for (int i = 0; i < zahl; i++)
        {
            var (p, r) = enden[(int)(((long)i * enden.Count / zahl + (int)(Z() * 3)) % enden.Count)]; p += new Vector3(Z() - .5f, Z() - .5f, Z() - .5f) * Mathf.Min(.55f, a.hoch * .1f); float tief = a.hoch * .14f; bool flachUeberBoden = p.y < tief; if (flachUeberBoden) p.y = tief * (1 + .5f * Z());
            var aus = Eins(new Vector3(p.x / breit, (p.y - mitte.y) / halb, p.z / breit)); var hin = Eins(r + aus * .7f + new Vector3(Z() - .5f, Z() - .62f, Z() - .5f) * 1.5f); if (flachUeberBoden) hin = Eins(new Vector3(hin.x, .35f, hin.z)); var quer = Eins(Kreuz(hin, Mathf.Abs(hin.y) > .9f ? new Vector3(1, 0, 0) : new Vector3(0, 1, 0))); float rolle = Z() * 6.2832f; var seite = quer * Mathf.Cos(rolle) + Kreuz(quer, hin) * Mathf.Sin(rolle); var flach = Kreuz(seite, hin); float s = g * (.78f + .5f * Z());
            int nr = (int)(Z() * 4); float u0 = nr * .25f, v0 = a.hell == 1 ? .5f : 0; bool um = Z() < .5f; int ab = laub.v.Count;
            for (int j = 0; j < 2; j++) for (int q = 0; q < 2; q++)
            {
                var ort = p + hin * ((j - .06f) * s) + seite * ((q - .5f) * s * .74f) + flach * (s * (j == q ? .09f : -.09f)); laub.v.Add(ort);
                laub.n.Add(Eins(Eins(new Vector3(ort.x / breit, (ort.y - mitte.y) / halb, ort.z / breit)) * .62f + new Vector3(0, .52f, 0) + flach * (Punkt(flach, aus) < 0 ? -.34f : .34f))); laub.u.Add(new Vector2(u0 + ((q == 1) != um ? .247f : .003f), v0 + .003f + j * .494f));
            }
            laub.d.Add(ab); laub.d.Add(ab + 2); laub.d.Add(ab + 1); laub.d.Add(ab + 1); laub.d.Add(ab + 2); laub.d.Add(ab + 3);
        }
    }
}
