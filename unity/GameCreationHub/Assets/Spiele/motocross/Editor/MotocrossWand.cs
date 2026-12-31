using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

/// Geschichtete Lehmwände der Roten Grube. Das Gelände selbst ist dort fast senkrecht und würde die Textur verziehen,
/// deshalb liegt auf jeder Stufe eine eigene Haut mit vorstehenden harten und ausgewaschenen weichen Lagen. Reiner Rechenkern ohne Editor-Aufrufe
public static class MotocrossWand
{
    public class Stueck { public readonly List<Vector3> v = new(); public readonly List<Vector2> uv = new(); public readonly List<int> t = new(); }
    public const float KACHEL = 9, HOCH = 18; // Meter je Bild in der Länge und in der Höhe: So wiederholt sich die Schichtung vom Boden bis zur Kante nicht
    const float SCHRITT = .8f, LANG = 72; const int REIHEN = 15;

    /// Farblagen von unten nach oben: Dicke in Metern (zusammen HOCH), Farbe, wie weit sie vorsteht (−1…1). Unten grauer Ton, dann Ziegelrot, Ocker, Tiefrot, Orange und heller Sand
    public static readonly (float dick, Color farbe, float vor)[] LAGEN =
    {
        (1.40f, new(.46f, .35f, .31f), -.4f), (.20f, new(.33f, .24f, .22f), -1), (1.00f, new(.50f, .37f, .31f), -.2f), (.25f, new(.82f, .69f, .51f), 1), // grauer Ton mit Sandband
        (1.70f, new(.53f, .26f, .18f), .3f), (.35f, new(.34f, .20f, .17f), -.9f), (1.20f, new(.59f, .30f, .20f), .1f), // Ziegelrot
        (1.90f, new(.73f, .49f, .30f), .5f), (.35f, new(.87f, .74f, .56f), 1), (.90f, new(.66f, .39f, .24f), -.1f), // Ocker
        (2.40f, new(.48f, .22f, .15f), .2f), (.30f, new(.33f, .20f, .18f), -1), // Tiefrot
        (1.50f, new(.67f, .37f, .22f), .4f), (1.30f, new(.80f, .63f, .45f), .8f), (.80f, new(.54f, .43f, .37f), -.5f), // Orange, heller Sand, graue Linse
        (1.55f, new(.57f, .29f, .19f), .2f), (.90f, new(.36f, .24f, .19f), -.4f), // Rot, oben dunkler Boden
    };
    /// Lage in der Höhe y (Meter), an den Grenzen weich
    public static (Color farbe, float vor) Lage(float y)
    {
        y = Mathf.Repeat(y, HOCH); float s = 0; for (int i = 0; i < LAGEN.Length; i++)
        {
            float e = s + LAGEN[i].dick; if (y > e && i < LAGEN.Length - 1) { s = e; continue; }
            var n = LAGEN[(i + 1) % LAGEN.Length]; float w = Mathf.Clamp01((y - e + .07f) / .07f) * .5f; return (Color.Lerp(LAGEN[i].farbe, n.farbe, w), Mathf.Lerp(LAGEN[i].vor, n.vor, w));
        }
        return (LAGEN[0].farbe, 0);
    }

    /// Wie weit die Lagen an dieser Stelle gegen die Waagrechte verschoben sind (Meter): Sie fallen, wölben sich und brechen an Klüften um einen halben bis zwei Meter ab.
    /// Ohne das liefen dieselben Streifen schnurgerade um die ganze Grube. u = Meter die Wand entlang. Das große Gefälle hängt am Ort (x, z), damit eine Schicht auf der nächsten Stufe weiterläuft
    static float Verwurf(float u, int stufe, float x, float z)
    {
        float v = 9 * (Bewuchs.Rausch(x * .0085f, z * .0085f, 251) - .5f) + 1.3f * (Bewuchs.Rausch(u * .06f, stufe * 7.3f, 252) - .5f);
        const float SCHOLLE = 46; int k = Mathf.FloorToInt(u / SCHOLLE + stufe * .37f); float t = u / SCHOLLE + stufe * .37f - k; // Kluft: auf 1,5 m Länge versetzt
        return v + 2.6f * (Mathf.Lerp(Bewuchs.Zahl(k, stufe, 253), Bewuchs.Zahl(k + 1, stufe, 253), Mathf.Clamp01((t - 1) * SCHOLLE / 1.5f + 1)) - .5f);
    }

    public static List<Stueck> Rechne(Strecke T, Grubenkern g)
    {
        var o = new List<Stueck>(); float x0 = T.x0 + 1, z0 = T.z0 + 1, x1 = T.x0 + 511, z1 = T.z0 + 511; bool Drin(float x, float z) => x > x0 && z > z0 && x < x1 && z < z1;
        // Einmal um die Grube: Strahlen senkrecht zur Hülle nach außen, an den Ecken aufgefächert
        var strahl = new List<(float x, float z, float nx, float nz)>(); foreach (var (a, b, nx, nz, mx, mz) in g.Kanten())
        {
            float l = Mathf.Sqrt((b.x - a.x) * (b.x - a.x) + (b.y - a.y) * (b.y - a.y)); int n = Mathf.Max(1, Mathf.RoundToInt(l / SCHRITT)); for (int i = 0; i < n; i++) strahl.Add((a.x + (b.x - a.x) * i / n, a.y + (b.y - a.y) * i / n, nx, nz));
            float w0 = Mathf.Atan2(nx, nz), dw = Mathf.Atan2(mx * nz - mz * nx, nx * mx + nz * mz); int f = Mathf.RoundToInt(Mathf.Abs(dw) * (Grubenkern.ABSTAND + 12) / SCHRITT); for (int i = 0; i < f; i++) { float w = w0 + dw * i / f; strahl.Add((b.x, b.y, Mathf.Sin(w), Mathf.Cos(w))); }
        }
        for (int st = 0; st < Grubenkern.STUFEN.Length; st++)
        {
            float u = 0; Stueck s = null; bool alt = false; Vector2 vorher = default; int stufe = st; var grenzen = new (float von, float bis)[strahl.Count];
            Parallel.For(0, strahl.Count, i =>
            {
                var r = strahl[i]; float Hinter(float t) { float x = r.x + r.nx * t, z = r.z + r.nz * t; return g.HinterFuss(x, z) - g.Stufe(stufe, x, z); }
                float Finde(float ziel) { float t = Grubenkern.ABSTAND - 4; while (t < 90 && Hinter(t) < ziel) t += .5f; float a = t - .5f, b = t; for (int k = 0; k < 7; k++) { float m = (a + b) / 2; if (Hinter(m) < ziel) a = m; else b = m; } return b; }
                float a0 = Finde(-.45f); grenzen[i] = (a0, Mathf.Max(a0 + 1, Finde(Grubenkern.STEIL + .55f)));
            });
            for (int i = 0; i <= strahl.Count; i++)
            {
                var r = strahl[i % strahl.Count]; var (von, bis) = grenzen[i % strahl.Count]; float px = r.x + r.nx * von, pz = r.z + r.nz * von; bool gut = bis < 89 && Drin(px, pz) && Drin(r.x + r.nx * bis, r.z + r.nz * bis);
                if (i > 0) u += Mathf.Min(4, Mathf.Sqrt((px - vorher.x) * (px - vorher.x) + (pz - vorher.y) * (pz - vorher.y))); vorher = new(px, pz); if (!gut) { alt = false; continue; }
                if (s == null || u - s.uv[0].x * KACHEL > LANG) { var neu = new Stueck(); if (alt) for (int k = 0; k < REIHEN; k++) { neu.v.Add(s.v[s.v.Count - REIHEN + k]); neu.uv.Add(s.uv[s.uv.Count - REIHEN + k]); } o.Add(s = neu); }
                int c = s.v.Count; float versatz = Verwurf(u, st, px, pz); for (int k = 0; k < REIHEN; k++)
                {
                    float q = k / (REIHEN - 1f), t = von + (bis - von) * q, x = r.x + r.nx * t, z = r.z + r.nz * t, y = T.Sicht(x, z), rand = Mathf.Clamp01(Mathf.Min(q, 1 - q) * 6);
                    float weg = -.06f + rand * (.42f + .24f * Lage(y + versatz).vor + .7f * (Bewuchs.Rausch(u * .33f, y * .4f, 241 + st) - .5f) + .3f * (Bewuchs.Rausch(u * .9f, y * 1.3f, 244) - .5f));
                    s.v.Add(new(x - r.nx * weg, y + (rand < 1 ? -.05f * (1 - rand) : 0), z - r.nz * weg)); s.uv.Add(new(u / KACHEL, (y + versatz) / HOCH));
                }
                if (alt) for (int k = 0; k < REIHEN - 1; k++) { int a = c - REIHEN + k, b = c + k; s.t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 }); } alt = true;
            }
        }
        o.RemoveAll(q => q.t.Count == 0); return o;
    }
}
