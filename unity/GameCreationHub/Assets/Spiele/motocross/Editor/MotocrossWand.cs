using System.Collections.Generic;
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
        (1.05f, new(.43f, .16f, .09f), .3f), (.30f, new(.72f, .47f, .28f), 1), (.85f, new(.52f, .21f, .11f), -.3f), (.50f, new(.36f, .14f, .10f), -.9f), (.95f, new(.62f, .29f, .15f), .4f), (.22f, new(.82f, .64f, .45f), 1), (.70f, new(.50f, .19f, .10f), -.2f),
        (1.10f, new(.58f, .25f, .13f), .2f), (.34f, new(.33f, .15f, .12f), -1), (.60f, new(.70f, .40f, .22f), .7f), (.95f, new(.47f, .17f, .09f), 0), (.24f, new(.80f, .60f, .42f), .9f), (1.20f, new(.55f, .23f, .12f), -.1f),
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

    public static List<Stueck> Rechne(Strecke T, Grubenkern g)
    {
        var o = new List<Stueck>(); float x0 = T.x0 + 1, z0 = T.z0 + 1, x1 = T.x0 + 511, z1 = T.z0 + 511; bool Drin(float x, float z) => x > x0 && z > z0 && x < x1 && z < z1;
        // Einmal um die Grube: Strahlen senkrecht zur Hülle nach außen, an den Ecken aufgefächert
        var strahl = new List<(float x, float z, float nx, float nz)>(); foreach (var (a, b, nx, nz, mx, mz) in g.Kanten())
        {
            float l = Mathf.Sqrt((b.x - a.x) * (b.x - a.x) + (b.y - a.y) * (b.y - a.y)); int n = Mathf.Max(1, Mathf.RoundToInt(l / SCHRITT)); for (int i = 0; i < n; i++) strahl.Add((a.x + (b.x - a.x) * i / n, a.y + (b.y - a.y) * i / n, nx, nz));
            float w0 = Mathf.Atan2(nx, nz), dw = Mathf.Atan2(nx * mz - nz * mx, nx * mx + nz * mz); int f = Mathf.RoundToInt(Mathf.Abs(dw) * (Grubenkern.ABSTAND + 12) / SCHRITT); for (int i = 0; i < f; i++) { float w = w0 + dw * i / f; strahl.Add((b.x, b.y, Mathf.Sin(w), Mathf.Cos(w))); }
        }
        for (int st = 0; st < Grubenkern.STUFEN.Length; st++)
        {
            float u = 0; Stueck s = null; bool alt = false; Vector2 vorher = default;
            for (int i = 0; i <= strahl.Count; i++)
            {
                var r = strahl[i % strahl.Count]; float Hinter(float t) { float x = r.x + r.nx * t, z = r.z + r.nz * t; return g.HinterFuss(x, z) - g.Stufe(st, x, z); }
                float Finde(float ziel) { float t = Grubenkern.ABSTAND - 4; while (t < 90 && Hinter(t) < ziel) t += .5f; float a = t - .5f, b = t; for (int k = 0; k < 7; k++) { float m = (a + b) / 2; if (Hinter(m) < ziel) a = m; else b = m; } return b; }
                float von = Finde(-.45f), bis = Mathf.Max(von + 1, Finde(Grubenkern.STEIL + .55f)); float px = r.x + r.nx * von, pz = r.z + r.nz * von; bool gut = bis < 89 && Drin(px, pz) && Drin(r.x + r.nx * bis, r.z + r.nz * bis);
                if (i > 0) u += Mathf.Min(4, Mathf.Sqrt((px - vorher.x) * (px - vorher.x) + (pz - vorher.y) * (pz - vorher.y))); vorher = new(px, pz); if (!gut) { alt = false; continue; }
                if (s == null || u - s.uv[0].x * KACHEL > LANG) { var neu = new Stueck(); if (alt) for (int k = 0; k < REIHEN; k++) { neu.v.Add(s.v[s.v.Count - REIHEN + k]); neu.uv.Add(s.uv[s.uv.Count - REIHEN + k]); } o.Add(s = neu); }
                int c = s.v.Count; for (int k = 0; k < REIHEN; k++)
                {
                    float q = k / (REIHEN - 1f), t = von + (bis - von) * q, x = r.x + r.nx * t, z = r.z + r.nz * t, y = T.Sicht(x, z), rand = Mathf.Clamp01(Mathf.Min(q, 1 - q) * 6);
                    float weg = -.06f + rand * (.42f + .24f * Lage(y).vor + .7f * (Bewuchs.Rausch(u * .33f, y * .4f, 241 + st) - .5f) + .3f * (Bewuchs.Rausch(u * .9f, y * 1.3f, 244) - .5f));
                    s.v.Add(new(x - r.nx * weg, y + (rand < 1 ? -.05f * (1 - rand) : 0), z - r.nz * weg)); s.uv.Add(new(u / KACHEL, y / KACHEL));
                }
                if (alt) for (int k = 0; k < REIHEN - 1; k++) { int a = c - REIHEN + k, b = c + k; s.t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 }); } alt = true;
            }
        }
        o.RemoveAll(q => q.t.Count == 0); return o;
    }
}
