using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

/// Geschichtete Lehmwände der Roten Grube. Das Gelände selbst ist dort fast senkrecht und würde die Textur verziehen,
/// deshalb liegt auf jeder Stufe eine eigene Haut mit vorstehenden harten und ausgewaschenen weichen Lagen. Reiner Rechenkern ohne Editor-Aufrufe
public static class MotocrossWand
{
    public class Stueck { public readonly List<Vector3> v = new(); public readonly List<Vector2> uv = new(); public readonly List<int> t = new(); }
    public const float KACHEL = 9; // Meter je Bild, in der Höhe wie in der Länge
    const float SCHRITT = .8f, LANG = 72; const int REIHEN = 15;

    /// Farblagen von unten nach oben: Dicke in Metern (zusammen KACHEL), Farbe, wie weit sie vorsteht (−1…1)
    public static readonly (float dick, Color farbe, float vor)[] LAGEN =
    {
        (1.05f, new(.46f, .23f, .16f), .3f), (.30f, new(.75f, .54f, .35f), 1), (.85f, new(.55f, .28f, .18f), -.3f), (.50f, new(.39f, .21f, .17f), -.9f), (.95f, new(.65f, .36f, .22f), .4f), (.22f, new(.85f, .71f, .52f), 1), (.70f, new(.53f, .26f, .17f), -.2f),
        (1.10f, new(.61f, .32f, .20f), .2f), (.34f, new(.36f, .22f, .19f), -1), (.60f, new(.73f, .47f, .29f), .7f), (.95f, new(.50f, .24f, .16f), 0), (.24f, new(.83f, .67f, .49f), .9f), (1.20f, new(.58f, .30f, .19f), -.1f),
    };
    /// Lage in der Höhe y (Meter), an den Grenzen weich
    public static (Color farbe, float vor) Lage(float y)
    {
        y = Mathf.Repeat(y, KACHEL); float s = 0; for (int i = 0; i < LAGEN.Length; i++)
        {
            float e = s + LAGEN[i].dick; if (y > e && i < LAGEN.Length - 1) { s = e; continue; }
            var n = LAGEN[(i + 1) % LAGEN.Length]; float w = Mathf.Clamp01((y - e + .07f) / .07f) * .5f; return (Color.Lerp(LAGEN[i].farbe, n.farbe, w), Mathf.Lerp(LAGEN[i].vor, n.vor, w));
        }
        return (LAGEN[0].farbe, 0);
    }

    /// Wie weit die Lagen an dieser Stelle gegen die Waagrechte verschoben sind (Meter): Sie fallen, wölben sich und brechen an Klüften um einen halben bis zwei Meter ab.
    /// Ohne das liefen dieselben Streifen schnurgerade um die ganze Grube. u = Meter die Wand entlang
    static float Verwurf(float u, int stufe)
    {
        float v = 5.2f * (Bewuchs.Rausch(u * .013f, stufe * 7.3f, 251) - .5f) + 1.3f * (Bewuchs.Rausch(u * .06f, stufe * 7.3f, 252) - .5f) + stufe * 3.7f;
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
                int c = s.v.Count; float versatz = Verwurf(u, st); for (int k = 0; k < REIHEN; k++)
                {
                    float q = k / (REIHEN - 1f), t = von + (bis - von) * q, x = r.x + r.nx * t, z = r.z + r.nz * t, y = T.Sicht(x, z), rand = Mathf.Clamp01(Mathf.Min(q, 1 - q) * 6);
                    float weg = -.06f + rand * (.42f + .24f * Lage(y + versatz).vor + .7f * (Bewuchs.Rausch(u * .33f, y * .4f, 241 + st) - .5f) + .3f * (Bewuchs.Rausch(u * .9f, y * 1.3f, 244) - .5f));
                    s.v.Add(new(x - r.nx * weg, y + (rand < 1 ? -.05f * (1 - rand) : 0), z - r.nz * weg)); s.uv.Add(new(u / KACHEL, (y + versatz) / KACHEL));
                }
                if (alt) for (int k = 0; k < REIHEN - 1; k++) { int a = c - REIHEN + k, b = c + k; s.t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 }); } alt = true;
            }
        }
        o.RemoveAll(q => q.t.Count == 0); return o;
    }
}
