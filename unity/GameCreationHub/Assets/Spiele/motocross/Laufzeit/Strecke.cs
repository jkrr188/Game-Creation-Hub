using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Motorrad-Werte, bewährt aus dem Browser-Spiel (games/dreckflug-mx, bike: {…}). Tempo in m/s.
[Serializable] public class MotorradWerte
{
    public float spitze = 40, leistung = 28, gas = .9f, bremse = 22, lenkung = 1.6f, grip = 16, schwerkraft = 9.81f, luftNicken = 15, luftDrehen = 8.5f, landehilfe = 3.2f, gewicht = 175;
    public MotorradWerte Kopie() => (MotorradWerte)MemberwiseClone();
    /// Längsbeschleunigung: Gasstellung bestimmt Kraft und Endtempo, dazu Hangabtrieb, Luft- und Rollwiderstand (auch für die Streckenplanung)
    public float Zug(float v, float g, float neigung, float top, float rollen) => Mathf.Max(-3, leistung * 175 / gewicht * (g - v / top)) - schwerkraft * Mathf.Sin(neigung) - v * Mathf.Abs(v) * .001f - Mathf.Clamp(v, -1, 1) * rollen;
}

public class Hindernis
{
    public string art = "sprung", name; public float ab, anlauf, rampe, h, landeH = -1, langsam = 1, welle; public int n; public bool voll, gas;
    [NonSerialized] public float bei, v0, theta, vKante, luecke, hang, min, max, s, ende;
    public float Laenge => art == "sprung" ? rampe + luecke + hang : art == "wellen" ? n * welle : 0;
}
public class Abschnitt { public char art; public float a, r; public Hindernis[] teile; }
public struct Punkt { public float x, z, yaw, k, s; }

/// Strecke = Liste aus Geraden und Kurven. Der Planer (aus src/kit/moto.js übertragen) fährt jede Gerade im Kopf ab und legt
/// Lücke und Landehang jedes Sprungs dorthin, wo man mit dem geplanten Tempo wirklich aufsetzt.
public class Strecke
{
    public const float DS = .5f, SEITE = 14, BODEN = 6, KRUMM = 1.8f, NEIGUNG = .46f, TREFFER = .45f, HANG = 6.2f, RASTER = .5f, AUSLAUF = 24; public const int FELD = 1025; // Raster 0,5 m → 512 m
    public readonly float W = 6; public float L; public int N; public Punkt[] pts; public List<Hindernis> teile = new(); public Abschnitt[] plan;
    public float x0, z0; public float[,] H, F; // H = sichtbarer Boden, F = was das Fahrwerk davon an den Fahrer weitergibt (Wellen schluckt die Federung)
     public float[] lat; public float[] erde; public int[] nah; public float[] tempo; // tempo = Ideallinie
    public readonly MotorradWerte B = new();

    static float Weich(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
    static Abschnitt G(params Hindernis[] t) => new() { art = 'G', teile = t };
    static Abschnitt K(char art, float grad, float radius) => new() { art = art, a = grad, r = radius, teile = new Hindernis[0] };
    static Hindernis S(string name, float anlauf, float rampe, float h, float langsam = 1, float landeH = -1, bool voll = false, bool gas = false) => new() { name = name, anlauf = anlauf, rampe = rampe, h = h, langsam = langsam, landeH = landeH, voll = voll, gas = gas };

    /// Gleiche Runde wie „MX & Trackbuilding“ im Browser (dort über viele Fahrtests eingestellt)
    static Abschnitt[] Standard() => new[]
    {
        G(new Hindernis { art = "start", ab = 8 }, S("Holeshot", 60, 10, 2.8f, .58f, voll: true)),
        K('R', 90, 22),
        G(S("Treppe hoch", 14, 10, 2.6f, .7f, 3.8f, true), S("Treppe runter", 16, 11, 3.4f, .7f, 2.6f, true), new Hindernis { art = "wellen", name = "Waschbrett", anlauf = 14, n = 8, welle = 3, h = .6f }),
        K('R', 180, 18),
        G(S("Whip-Table", 12, 10, 3.4f, .75f, voll: true), S("Doppel", 16, 9, 2.6f, .7f)),
        K('L', 180, 18),
        G(S("Rhythmus 1", 12, 8, 2, .68f, voll: true), S("Rhythmus 2", 12, 8, 2, .68f, voll: true), S("Rhythmus 3", 12, 8, 2, .68f, voll: true)),
        K('L', 40, 30), K('R', 130, 24),
        G(S("Vollgas-Sprung", 10, 12, 2.8f, .93f, gas: true)),
        K('R', 90, 20),
        G(S("Klippe", 16, 11, 2.8f, .72f, 4, true), S("Weitsprung", 16, 11, 3.2f, .72f), S("Zielsprung", 16, 10, 2.8f, .7f, voll: true)),
        K('R', 90, 24),
    };

    public float KurvenTempo(float r) => .9f * Mathf.Sqrt(r * (B.grip + Mathf.Min(NEIGUNG, 20 / r) * B.schwerkraft));
    public static float Landeverlust(float aufprall) => Mathf.Clamp((aufprall - 7) * .05f, 0, .35f);
    static (float x, float hv, float vy) Flug(float v, float theta, float h, float ende, float g)
    {
        float x = 0, y = h, hv = v * Mathf.Cos(theta), vy = v * Mathf.Sin(theta);
        for (int i = 0; i < 600 && !(vy < 0 && y <= ende); i++) { vy -= g / 60; float k = 1 - .0015f * new Vector2(hv, vy).magnitude / 60; hv *= k; vy *= k; x += hv / 60; y += vy / 60; }
        return (x, hv, vy);
    }
    float Einpassen(Hindernis f)
    {
        float v = f.vKante, g = B.schwerkraft, th = f.theta; f.hang = f.landeH * HANG; var hit = Flug(v, th, f.h, f.landeH * Mathf.Pow(1 - TREFFER, 1.3f), g); f.luecke = Mathf.Round(Mathf.Max(6, hit.x - TREFFER * f.hang));
        float Suche(Func<float, bool> ok) { float a = .3f, c = 1.8f; for (int i = 0; i < 18; i++) { float q = (a + c) / 2; if (ok(q)) c = q; else a = q; } return c; }
        float lo = Suche(q => Flug(v * q, th, f.h, f.landeH, g).x >= f.luecke + .5f), hi = Suche(q => Flug(v * q, th, f.h, f.landeH * .1f, g).x >= f.luecke + .85f * f.hang); float Fuss(float q) => Mathf.Sqrt(Mathf.Max(16, f.v0 * f.v0 + v * v * (q * q - 1)));
        f.min = Fuss(lo); f.max = Fuss(hi); float w = Mathf.Atan(1.3f / HANG * Mathf.Pow(1 - TREFFER, .3f)), auf = -hit.vy * Mathf.Cos(w) - hit.hv * Mathf.Sin(w);
        return (hit.hv * Mathf.Cos(w) - hit.vy * Mathf.Sin(w)) * (1 - Landeverlust(auf));
    }

    void Planen()
    {
        for (int si = 0; si < plan.Length; si++)
        {
            var seg = plan[si]; if (seg.art != 'G') continue; var kurve = plan[(si - 1 + plan.Length) % plan.Length]; float u = 0, v = Mathf.Min(KurvenTempo(kurve.r), B.spitze * .85f);
            void Fahr(float l, Func<float, float> neig) { for (float x = 0; x < l; x += .25f) v = Mathf.Sqrt(Mathf.Max(25, v * v + .5f * B.Zug(v, 1, neig(x), B.spitze, .3f))); }
            foreach (var f in seg.teile)
            {
                if (f.art == "start") { f.bei = f.ab; continue; }
                Fahr(f.anlauf, _ => 0); u += f.anlauf; f.bei = u; v *= f.langsam; f.v0 = v;
                if (f.art == "sprung")
                {
                    float Neig(float x) => Mathf.Atan(KRUMM * f.h / f.rampe * Mathf.Pow(x / f.rampe, KRUMM - 1));
                    Fahr(f.rampe, Neig); f.theta = Neig(f.rampe * .93f); f.vKante = v; if (f.landeH < 0) f.landeH = f.h; v = Einpassen(f); Fahr(f.hang * (1 - TREFFER), _ => -Mathf.Atan(.8f / HANG));
                }
                u += f.Laenge;
            }
            seg.a = Mathf.Max(seg.a, u + AUSLAUF);
        }
        // Runde schließen: im Kopf abfahren und passend ausgerichtete Geraden um den Rest verlängern
        float X = 0, Z = 0, yaw = 0; var ri = new List<(Abschnitt s, float x, float z)>();
        foreach (var s in plan)
        {
            if (s.art == 'G') { ri.Add((s, Mathf.Sin(yaw), Mathf.Cos(yaw))); X += Mathf.Sin(yaw) * s.a; Z += Mathf.Cos(yaw) * s.a; continue; }
            float sg = s.art == 'L' ? 1 : -1, y1 = yaw + sg * s.a * Mathf.Deg2Rad; X += sg * s.r * (Mathf.Cos(yaw) - Mathf.Cos(y1)); Z += sg * s.r * (Mathf.Sin(y1) - Mathf.Sin(yaw)); yaw = y1;
        }
        for (int i = ri.Count - 1; i >= 0; i--) if (-Mathf.Sign(X) * ri[i].x > .99f) { ri[i].s.a += Mathf.Abs(X); break; }
        for (int i = ri.Count - 1; i >= 0; i--) if (-Mathf.Sign(Z) * ri[i].z > .99f) { ri[i].s.a += Mathf.Abs(Z); break; }
    }

    static float Hoehe(Hindernis f, float u)
    {
        if (f.art == "wellen") return f.h * .5f * (1 - Mathf.Cos(2 * Mathf.PI * u / f.welle)); if (f.art != "sprung") return 0;
        if (u <= f.rampe) return f.h * Mathf.Pow(Mathf.Max(0, u) / f.rampe, KRUMM); float v = u - f.rampe, zurueck = f.landeH * 1.8f;
        if (v < f.luecke) return f.voll ? f.h + (f.landeH - f.h) * v / f.luecke : Mathf.Max(.55f * Mathf.Min(f.h, f.landeH) * Weich(0, 5, v), v > f.luecke - zurueck ? f.landeH * (v - f.luecke + zurueck) / zurueck : 0); // halb gefüllt: zu kurz tut weh, wirft aber nicht ab
        return f.landeH * Mathf.Pow(Mathf.Max(0, 1 - (v - f.luecke) / f.hang), 1.3f);
    }

    public Strecke()
    {
        plan = Standard(); Planen(); var P = new List<Punkt>(); float x = 0, z = 0, yaw = 0, s0 = 0;
        foreach (var g in plan)
        {
            bool kurve = g.art != 'G'; float len = kurve ? g.a * Mathf.Deg2Rad * g.r : g.a; int n = Mathf.RoundToInt(len / DS); float ds = len / n, k = kurve ? (g.art == 'L' ? 1 : -1) / g.r : 0;
            foreach (var f in g.teile) { f.s = s0 + f.bei; f.ende = f.s + f.Laenge; teile.Add(f); }
            for (int i = 0; i < n; i++) { P.Add(new Punkt { x = x, z = z, yaw = yaw, k = k, s = s0 + i * ds }); float m = yaw + k * ds / 2; x += Mathf.Sin(m) * ds; z += Mathf.Cos(m) * ds; yaw += k * ds; }
            s0 += len;
        }
        N = P.Count; L = s0; pts = P.ToArray(); for (int i = 0; i < N; i++) { pts[i].x -= x * i / N; pts[i].z -= z * i / N; }
        float ax = pts.Min(p => p.x), bx = pts.Max(p => p.x), az = pts.Min(p => p.z), bz = pts.Max(p => p.z); x0 = Mathf.Floor((ax + bx) / 2 - 256); z0 = Mathf.Floor((az + bz) / 2 - 256); Gelaende(ax - 60, bx + 60, az - 60, bz + 60); Tempo();
    }

    /// Grundgelände ohne Strecke: sanfte Mulde, zum Rand hin steigen Hügel an
    static float Grund(float x, float z, float a, float b, float c, float d)
    {
        float e = Mathf.Min(Mathf.Min(x - a, z - c), Mathf.Min(b - x, d - z));
        return BODEN + 1.8f * Mathf.Sin(x * .021f + .7f) * Mathf.Cos(z * .016f) + 1.1f * Mathf.Sin((x + z) * .037f) + (13 + 4 * Mathf.Sin(x * .085f + z * .06f) + 2.8f * Mathf.Sin(x * .16f - z * .12f)) * (1 - Weich(0, 34, e)) + Mathf.Max(0, -e) * .12f;
    }
    void Gelaende(float a, float b, float c, float d)
    {
        float[] Mittel(Func<int, float> hol, int r) { var o = new float[N]; for (int i = 0; i < N; i++) { float q = 0; int n = 0; for (int j = -r; j <= r; j += 4) { q += hol((i + j + N) % N); n++; } o[i] = q / n; } return o; }
        var roh = pts.Select(p => Grund(p.x, p.z, a, b, c, d)).ToArray(); var grund = Mittel(i => roh[i], 60); var neig = Mittel(i => -Mathf.Clamp(pts[i].k * 20, -NEIGUNG, NEIGUNG), 20);
        nah = new int[FELD * FELD]; Array.Fill(nah, -1); var best = new float[FELD * FELD]; Array.Fill(best, 1e9f); int R = Mathf.CeilToInt((W + SEITE) / RASTER);
        for (int i = 0; i < N; i++)
        {
            var p = pts[i]; int cx = Mathf.RoundToInt((p.x - x0) / RASTER), cz = Mathf.RoundToInt((p.z - z0) / RASTER);
            for (int iz = cz - R; iz <= cz + R; iz++) for (int ix = cx - R; ix <= cx + R; ix++) { float dx = ix * RASTER + x0 - p.x, dz = iz * RASTER + z0 - p.z, q = dx * dx + dz * dz; int k = iz * FELD + ix; if (q < best[k]) { best[k] = q; nah[k] = i; } }
        }
        H = new float[FELD, FELD]; F = new float[FELD, FELD]; lat = new float[FELD * FELD]; erde = new float[FELD * FELD];
        for (int iz = 0; iz < FELD; iz++) for (int ix = 0; ix < FELD; ix++)
        {
            int k = iz * FELD + ix, i = nah[k]; float X = ix * RASTER + x0, Z = iz * RASTER + z0, amb = Grund(X, Z, a, b, c, d), huegel = .32f * (5.5f * Mathf.Sin(X * .0105f + 1.3f) * Mathf.Cos(Z * .0125f - .4f) + 2.4f * Mathf.Sin(X * .026f + Z * .019f) + 3);
            F[iz, ix] = H[iz, ix] = amb + huegel; lat[k] = 999; if (i < 0) continue;
            var p = pts[i]; float dx = X - p.x, dz = Z - p.z, q = dx * Mathf.Cos(p.yaw) - dz * Mathf.Sin(p.yaw), dc = Mathf.Clamp(q, -W, W), laengs = dx * Mathf.Sin(p.yaw) + dz * Mathf.Cos(p.yaw), ad = Mathf.Sqrt(best[k]);
            int i2 = (i + (laengs >= 0 ? 1 : N - 1)) % N; var p2 = pts[i2]; float l2 = (X - p2.x) * Mathf.Sin(p2.yaw) + (Z - p2.z) * Mathf.Cos(p2.yaw), u = Mathf.Abs(laengs - l2) < .05f ? 0 : Mathf.Clamp01(laengs / (laengs - l2)), s = p.s + Mathf.Sign(laengs) * u * DS, ne = Mathf.Lerp(neig[i], neig[i2], u); // zwischen zwei Streckenpunkten stufenlos
            var f = teile.Find(t => s >= t.s && s < t.ende); float fh = f == null ? 0 : Hoehe(f, s - f.s), h = Mathf.Lerp(grund[i], grund[i2], u) + ne * dc, hp = huegel * Weich(W + 5, W + SEITE, ad);
            float aussen = Mathf.Clamp01(Mathf.Sign(ne) * q / W), lippe = Mathf.Abs(ne) * 2.2f * Weich(.35f, 1.05f, aussen); // Anlieger: außen steiler werdende Wand
            float fs = fh * (1 - Weich(W - .2f, W + 1.4f + fh * .85f, ad)), w = Weich(W, W + SEITE, ad); H[iz, ix] = h + (amb - h) * w + lippe * (1 - Weich(W + .6f, W + 4.5f, ad)) + fs + hp; F[iz, ix] = H[iz, ix] - (f?.art == "wellen" ? fs * .9f : 0); lat[k] = ad;
            erde[k] = Mathf.Max(1 - Weich(W, W + 2.5f, ad), Mathf.Max(Mathf.Clamp01(fs / .4f), Mathf.Clamp01((H[iz, ix] - fs - hp - amb - .6f) / 1.5f)));
        }
    }

    public float Hoch(float x, float z) => Lies(F, x, z);
    public float Sicht(float x, float z) => Lies(H, x, z);
    float Lies(float[,] H, float x, float z)
    {
        float fx = Mathf.Clamp((x - x0) / RASTER, 0, FELD - 1.001f), fz = Mathf.Clamp((z - z0) / RASTER, 0, FELD - 1.001f); int i = (int)fx, j = (int)fz; float a = fx - i, b = fz - j;
        return (H[j, i] * (1 - a) + H[j, i + 1] * a) * (1 - b) + (H[j + 1, i] * (1 - a) + H[j + 1, i + 1] * a) * b;
    }
    public float Neigung(float x, float z, float yaw, float d0, float d1) { float sx = Mathf.Sin(yaw), cz = Mathf.Cos(yaw); return Mathf.Atan((Hoch(x + sx * d1, z + cz * d1) - Hoch(x + sx * d0, z + cz * d0)) / (d1 - d0)); }
    public int Zelle(float x, float z) => Mathf.Clamp(Mathf.RoundToInt((z - z0) / RASTER), 0, FELD - 1) * FELD + Mathf.Clamp(Mathf.RoundToInt((x - x0) / RASTER), 0, FELD - 1);
    public int Index(float s) => Mathf.Clamp((int)(Mathf.Repeat(s, L) / L * N), 0, N - 1);
    public Vector3 Ort(float s, float quer, out float yaw) { var p = pts[Index(s)]; yaw = p.yaw; float x = p.x + Mathf.Cos(p.yaw) * quer, z = p.z - Mathf.Sin(p.yaw) * quer; return new(x, Hoch(x, z), z); }
    public float Start => teile[0].s;
    public Hindernis Bei(float s, float vor = 0, float nach = 0) => teile.Find(f => f.Laenge > 0 && s >= f.s - vor && s < f.ende + nach);

    /// Tempo-Profil der Ideallinie: Kurven nach Seitenhalt, vor Sprüngen Planungstempo, rückwärts gebremst
    void Tempo()
    {
        tempo = new float[N]; float top = B.spitze * .9f; for (int i = 0; i < N; i++) { float k = Mathf.Abs(pts[i].k); tempo[i] = k > 1e-4f ? Mathf.Min(top, KurvenTempo(1 / k)) : top; }
        foreach (var f in teile) { if (f.art == "sprung") for (float s = f.s - 6; s < f.s + f.rampe; s += .5f) { int i = Index(s); tempo[i] = Mathf.Min(tempo[i], f.v0 * 1.02f); } else if (f.art == "wellen") for (float s = f.s; s < f.ende; s += .5f) { int i = Index(s); tempo[i] = Mathf.Min(tempo[i], 22); } }
        for (int r = 0; r < 2; r++) for (int i = N - 1; i >= 0; i--) { float n = tempo[(i + 1) % N]; tempo[i] = Mathf.Min(tempo[i], Mathf.Sqrt(n * n + 2 * 11 * (L / N))); }
    }
}
