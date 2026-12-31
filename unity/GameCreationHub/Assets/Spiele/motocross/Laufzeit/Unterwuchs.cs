using System.Collections.Generic;
using UnityEngine;

/// Was auf dem Waldboden steht und liegt: Heidelbeeren, Sämlinge, Sauerklee, Steine, Pilze und dürre Äste. Reine Rechnung, Editor/MotocrossGras.cs legt daraus Netze je Feld an, die wie das Gras gezeichnet werden:
/// kein Objekt je Pflanze, dafür gerade drei Zeichenaufrufe. Wo etwas wächst, steht in Graskarte.cs. Bild „unterwuchs“ aus unity/werkzeuge/waldstreu/unterwuchs.py
public static partial class Unterwuchs
{
    /// Kennung im Shader (PflanzeDaten.hlsl): welche Karte die Dichte bestimmt. 7 = Moos
    public const int MOOS = 7, BEEREN = 8, KLEINES = 9;
    public class Form { public readonly List<Vector3> v = new(), n = new(); public readonly List<Vector2> u = new(); public readonly List<int> d = new(); }
    /// marke = Kennung oben · jeQm = Stück je Quadratmeter an der dichtesten Stelle · von, bis = Meter · saat = gleiche Saat und Dichte heißt gleiche Plätze, damit die Stufe wechselt, ohne dass etwas springt
    public struct Sorte { public string name; public int marke, saat; public float jeQm, von, bis; public Form[] formen; }

    // ---------- Stellschrauben ----------
    const float NAH = 16, WEIT = 44, BEERE = 2.8f;
    /// Zwei Netze je Feld: nah mit allem Kleinen, fern nur, was man dort noch sieht
    public static Sorte[] Nah() => new[]
    {
        new Sorte { name = "Heidelbeere", marke = BEEREN, saat = 0, jeQm = BEERE, bis = NAH, formen = Vier(i => Heidelbeere(i, 5)) },
        new Sorte { name = "Sauerklee", marke = MOOS, saat = 20, jeQm = .9f, bis = 16, formen = Vier(Klee) },
        new Sorte { name = "Steine", marke = KLEINES, saat = 40, jeQm = .8f, bis = 16, formen = Vier(Stein) },
        new Sorte { name = "Pilze", marke = KLEINES, saat = 60, jeQm = .14f, bis = 15, formen = Vier(Pilze) },
    };
    public static Sorte[] Fern() => new[]
    {
        new Sorte { name = "Heidelbeere", marke = BEEREN, saat = 0, jeQm = BEERE, von = NAH, bis = WEIT, formen = Vier(i => Heidelbeere(i, 2)) },
        new Sorte { name = "Sämlinge", marke = KLEINES, saat = 80, jeQm = .24f, bis = 44, formen = Vier(Saemling) },
        new Sorte { name = "Äste", marke = KLEINES, saat = 100, jeQm = .12f, bis = 34, formen = Vier(Ast) },
    };
    static Form[] Vier(System.Func<int, Form> f) => new[] { f(1), f(2), f(3), f(4) };

    // ---------- Felder im Bild (0…1, unten links ist 0) ----------
    static readonly Vector4 STRAUCH = new(0, .5f, .5f, .5f), STRAUCH_BEEREN = new(.5f, .5f, .5f, .5f), FICHTE = new(0, 0, .25f, .5f), KLEE = new(.5f, 0, .5f, .5f), STEIN = new(.25f, .25f, .25f, .25f), HUT_ROT = new(.25f, .125f, .125f, .125f), HUT_BRAUN = new(.375f, .125f, .125f, .125f), STIEL = new(.25f, 0, .125f, .125f), RINDE = new(.375f, 0, .125f, .125f);
    static Vector2 Uv(Vector4 f, float x, float y) => new(f.x + f.z * (.01f + .98f * x), f.y + f.w * (.01f + .98f * y));

    class Wuerfel { uint z; public Wuerfel(int saat) { z = 2463534242u + (uint)saat * 7919u; for (int i = 0; i < 9; i++) Z(); } public float Z() { z ^= z << 13; z ^= z >> 17; z ^= z << 5; return (z & 0xffffff) / 16777216f; } public float Z(float a, float b) => a + (b - a) * Z(); }
    static int Punkt(Form o, Vector3 v, Vector3 n, Vector2 u) { o.v.Add(v); o.n.Add(n * (1 / Mathf.Sqrt(n.x * n.x + n.y * n.y + n.z * n.z + 1e-12f))); o.u.Add(u); return o.v.Count - 1; }
    static void Viereck(Form o, int a, int b, int c, int d) { o.d.Add(a); o.d.Add(c); o.d.Add(b); o.d.Add(b); o.d.Add(c); o.d.Add(d); }

    /// Karte vom Boden nach oben, die sich nach außen neigt. Die Normalen zeigen wie auf einer Kuppel, sonst sieht man im Licht jede Karte einzeln
    static void Karte(Form o, Vector4 bild, float w, float breit, float hoch, float fuss, float neigt, bool spiegel)
    {
        Vector3 quer = new(Mathf.Cos(w), 0, Mathf.Sin(w)), weg = new(-Mathf.Sin(w), 0, Mathf.Cos(w)); int ab = o.v.Count;
        for (int j = 0; j < 3; j++) for (int i = 0; i < 2; i++)
        {
            float t = j / 2f, x = i - .5f; Vector3 p = quer * (x * breit) + weg * (fuss + neigt * hoch * t * (.4f + .6f * t)) + Vector3.up * (hoch * t * (1 - .12f * neigt * t) - .02f);
            Punkt(o, p, quer * (x * 1.1f) + weg * .45f + Vector3.up * (.35f + .75f * t), Uv(bild, spiegel ? 1 - i : i, t));
        }
        for (int j = 0; j < 2; j++) Viereck(o, ab + j * 2, ab + j * 2 + 1, ab + j * 2 + 2, ab + j * 2 + 3);
    }
    /// Kniehoher Zwergstrauch, breiter als hoch
    static Form Heidelbeere(int saat, int karten)
    {
        var o = new Form(); var z = new Wuerfel(saat); float dreh = z.Z(0, 6.28f); for (int k = 0; k < karten; k++) { float a = z.Z(), b = z.Z(), c = z.Z(); Karte(o, saat % 2 == 0 ? STRAUCH_BEEREN : STRAUCH, dreh + k * (karten > 2 ? 1.2566f : 1.65f) + .4f * (a - .5f), karten > 2 ? .56f + .14f * b : .74f, karten > 2 ? .36f + .10f * c : .42f, karten > 2 ? .05f : -.06f, karten > 2 ? .35f + .40f * a : .25f, b > .5f); } return o;
    }
    /// Zwei bis fünf Jahre alte Fichte, 45 bis 90 cm
    static Form Saemling(int saat) { var o = new Form(); var z = new Wuerfel(saat + 10); float hoch = .42f + .14f * saat, dreh = z.Z(0, 3.14f); for (int k = 0; k < 3; k++) Karte(o, FICHTE, dreh + k * 1.0472f, hoch * .56f, hoch, 0, 0, k == 1); return o; }
    /// Flacher Teppich, schmiegt sich dem Boden an
    static Form Klee(int saat)
    {
        var o = new Form(); float weit = .24f + .05f * saat; for (int j = 0; j < 3; j++) for (int i = 0; i < 3; i++) Punkt(o, new((i - 1) * weit, i == 1 && j == 1 ? .07f : .025f, (j - 1) * weit), new((i - 1) * .35f, 1, (j - 1) * .35f), Uv(KLEE, i / 2f, j / 2f));
        for (int j = 0; j < 2; j++) for (int i = 0; i < 2; i++) { int a = j * 3 + i; Viereck(o, a, a + 1, a + 3, a + 4); } return o;
    }
    /// Halb im Boden steckender Stein, dazu ein kleiner daneben
    static Form Stein(int saat)
    {
        var o = new Form(); var z = new Wuerfel(saat + 20); Brocken(o, z, Vector3.zero, .055f + .028f * saat); if (saat > 1) { float w = z.Z(0, 6.28f), r = .09f + .045f * saat; Brocken(o, z, new(Mathf.Cos(w) * r, 0, Mathf.Sin(w) * r), .035f + .012f * saat); } return o;
    }
    static void Brocken(Form o, Wuerfel z, Vector3 ort, float r)
    {
        const int E = 6; float lang = z.Z(1, 1.45f), hoch = z.Z(.55f, .85f), dreh = z.Z(0, 6.28f), u0 = z.Z(0, .45f), v0 = z.Z(0, .45f); int ab = o.v.Count; Vector3 Lage(float w, float weit, float y) { float x = Mathf.Cos(w) * weit * lang, q = Mathf.Sin(w) * weit; return ort + new Vector3(x * Mathf.Cos(dreh) - q * Mathf.Sin(dreh), y, x * Mathf.Sin(dreh) + q * Mathf.Cos(dreh)) * r; }
        void P(Vector3 p, Vector3 n) { var q = (p - ort) * (1 / r); Punkt(o, p, n, Uv(STEIN, u0 + .27f + q.x * .18f, v0 + .27f + (q.z + .6f * q.y) * .14f)); }
        P(Lage(z.Z(0, 6.28f), .12f, hoch), Vector3.up); foreach (var (weit, y) in new[] { (.62f, .82f), (1f, .30f), (.98f, -.25f) }) for (int k = 0; k < E; k++) { float w = (k + z.Z(-.25f, .25f)) * 6.2832f / E; var p = Lage(w, weit * z.Z(.84f, 1.12f), y * hoch * z.Z(.86f, 1.1f)); P(p, (p - ort) * (1 / r) + Vector3.up * (.15f + .6f * y)); }
        for (int k = 0; k < E; k++) { int b = (k + 1) % E; o.d.Add(ab); o.d.Add(ab + 1 + b); o.d.Add(ab + 1 + k); for (int j = 0; j < 2; j++) Viereck(o, ab + 1 + j * E + b, ab + 1 + j * E + k, ab + 1 + (j + 1) * E + b, ab + 1 + (j + 1) * E + k); }
    }
    /// Kleine Gruppe: Fliegenpilze oder braune Röhrlinge, jeder anders groß und leicht schief
    static Form Pilze(int saat)
    {
        var o = new Form(); var z = new Wuerfel(saat + 30); bool rot = saat == 2; int zahl = 2 + saat % 3; for (int i = 0; i < zahl; i++)
        {
            const int E = 7; float w = z.Z(0, 6.28f), weg = i * .055f, g = z.Z(.7f, 1.25f) * (i == 0 ? 1.2f : 1), hoch = (rot ? .115f : .085f) * g, r = (rot ? .046f : .050f) * g, st = (rot ? .010f : .017f) * g; Vector3 fuss = new(Mathf.Cos(w) * weg, 0, Mathf.Sin(w) * weg), oben = fuss + new Vector3(z.Z(-.18f, .18f), 1, z.Z(-.18f, .18f)) * hoch; int a = o.v.Count; var hut = rot ? HUT_ROT : HUT_BRAUN;
            for (int j = 0; j < 2; j++) for (int k = 0; k <= 5; k++) { float q = k * 1.2566f; Vector3 n = new(Mathf.Cos(q), 0, Mathf.Sin(q)); Punkt(o, (j == 0 ? fuss - Vector3.up * .02f : oben) + n * (st * (j == 0 ? 1.35f : .9f)), n, Uv(STIEL, k / 5f, j)); } for (int k = 0; k < 5; k++) Viereck(o, a + k + 1, a + k, a + k + 7, a + k + 6);
            int m = Punkt(o, oben + Vector3.up * (r * .72f), Vector3.up, Uv(hut, .5f, .5f)); foreach (var (weit, y) in new[] { (.62f, .50f), (1f, -.02f) }) for (int k = 0; k < E; k++) { float q = k * 6.2832f / E; Vector3 n = new(Mathf.Cos(q), 0, Mathf.Sin(q)); Punkt(o, oben + n * (r * weit) + Vector3.up * (r * y), n * weit + Vector3.up * (1.15f - weit), Uv(hut, .5f + n.x * weit * .47f, .5f + n.z * weit * .47f)); }
            int unten = Punkt(o, oben + Vector3.up * (r * .10f), Vector3.up * -1, Uv(STIEL, .5f, .95f)); for (int k = 0; k < E; k++) { int b = (k + 1) % E; o.d.Add(m); o.d.Add(m + 1 + b); o.d.Add(m + 1 + k); Viereck(o, m + 1 + b, m + 1 + k, m + 1 + E + b, m + 1 + E + k); o.d.Add(unten); o.d.Add(m + 1 + E + k); o.d.Add(m + 1 + E + b); }
        }
        return o;
    }
    /// Dürrer Ast am Boden, krumm und mit abgebrochenen Seitenzweigen
    static Form Ast(int saat) => Ast(saat, RINDE);
    static Form Ast(int saat, Vector4 rinde)
    {
        var o = new Form(); var z = new Wuerfel(saat + 40); float lang = .8f + .25f * saat, dick = .012f + .005f * saat; void Rohr(Vector3 von, float w, float l, float r, int teile, int seiten, float steigt)
        {
            int ab = o.v.Count; var p = von; for (int j = 0; j <= teile; j++)
            {
                float t = j / (float)teile, q = r * (1 - .6f * t); Vector3 quer = new(-Mathf.Sin(w), 0, Mathf.Cos(w)); for (int k = 0; k <= seiten; k++) { float a = k * 6.2832f / seiten; var n = quer * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a); Punkt(o, p + n * q + Vector3.up * (r * .7f), n + Vector3.up * .3f, Uv(rinde, k / (float)seiten, t)); }
                w += z.Z(-.32f, .32f); p += new Vector3(Mathf.Cos(w), steigt, Mathf.Sin(w)) * (l / teile);
            }
            for (int j = 0; j < teile; j++) for (int k = 0; k < seiten; k++) { int a = ab + j * (seiten + 1) + k; Viereck(o, a + 1, a, a + seiten + 2, a + seiten + 1); }
        }
        Rohr(new(-lang / 2, 0, 0), 0, lang, dick, 4, 4, .01f); Rohr(new(-lang * .12f, 0, 0), .8f, lang * .38f, dick * .55f, 2, 3, .22f); Rohr(new(lang * .16f, 0, 0), -.95f, lang * .30f, dick * .5f, 2, 3, .10f); return o;
    }
}
