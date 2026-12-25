using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Motorrad-Werte, bewährt aus dem Browser-Spiel (games/dreckflug-mx, bike: {…}). Tempo in m/s.
[Serializable] public class MotorradWerte
{
    public float spitze = 40, leistung = 23, gas = .9f, bremse = 22, lenkung = 1.6f, grip = 16, schwerkraft = 9.81f, luftNicken = 15, luftDrehen = 8.5f, landehilfe = 3.2f, gewicht = 175, sicht = 72, effekte = .6f; // die letzten zwei nur für die Ego-Sicht
    public MotorradWerte Kopie() => (MotorradWerte)MemberwiseClone();
    /// Längsbeschleunigung: Gasstellung bestimmt Kraft und Endtempo, dazu Hangabtrieb, Luft- und Rollwiderstand (auch für die Streckenplanung)
    public float Zug(float v, float g, float neigung, float top, float rollen) => Mathf.Max(-3, leistung * 175 / gewicht * (g - v / top)) - schwerkraft * Mathf.Sin(neigung) - v * Mathf.Abs(v) * .001f - Mathf.Clamp(v, -1, 1) * rollen;
}

public class Hindernis
{
    public string art = "sprung", name; public float ab, anlauf, rampe, h, landeH = -1, welle; public int n; public bool voll;
    [NonSerialized] public float bei, v0, theta, vKante, luecke, hang, min, max, s, ende;
    public float Laenge => art == "sprung" ? rampe + luecke + hang : art == "wellen" ? n * welle : 0;
}
public class Abschnitt { public char art; public float a, r, von, lang; public Hindernis[] teile; }
public struct Punkt { public float x, z, yaw, k, s; }

/// Strecke = Liste aus Geraden und Kurven. Der Planer (aus src/kit/moto.js übertragen) fährt jede Gerade im Kopf ab und legt
/// Lücke und Landehang jedes Sprungs dorthin, wo man mit VOLLEM GAS wirklich aufsetzt. Vor keinem Sprung muss man bremsen.
public class Strecke
{
    public const float DS = .5f, SEITE = 14, BODEN = 6, KRUMM = 1.8f, AUSFAHRT = .92f, NEIGUNG = .46f, TREFFER = .5f, HANG = 7.6f, RASTER = .5f, AUSLAUF = 36, RANDSTREIFEN = 22; public const int FELD = 1025; // Raster 0,5 m → 512 m
    public readonly float W = 6; public float L; public int N; public Punkt[] pts; public List<Hindernis> teile = new(); public Abschnitt[] plan;
    public float x0, z0; public float[,] H, F; // H = sichtbarer Boden, F = was das Fahrwerk davon an den Fahrer weitergibt (Wellen schluckt die Federung)
     public float[] lat; public float[] erde; public int[] nah; public float[] tempo, ecken; // tempo = Ideallinie, ecken = nur für Kurven gebremst (Vollgas auf jeder Geraden)
    public readonly MotorradWerte B = new();

    static float Weich(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
    static Abschnitt G(params Hindernis[] t) => new() { art = 'G', teile = t };
    static Abschnitt Frei(float lang) => new() { art = 'G', lang = lang, teile = new Hindernis[0] };
    static Abschnitt K(char art, float grad, float radius) => new() { art = art, a = grad, r = radius, teile = new Hindernis[0] };
    static Hindernis S(string name, float anlauf, float rampe, float h, float landeH = -1, bool voll = false) => new() { name = name, anlauf = anlauf, rampe = rampe, h = h, landeH = landeH, voll = voll };

    /// Rampen sind lang und flach, weil man sie mit 90 bis 125 km/h trifft: steiler hieße nur höher und länger in der Luft
    static Abschnitt[] Standard() => new[]
    {
        G(new Hindernis { art = "start", ab = -28 }, S("Holeshot", 54, 15, 2, voll: true)),
        K('R', 90, 27),
        G(S("Bergsprung", 40, 13, 1.9f, 3.2f, true), S("Klippe", 38, 13, 2, 2.6f, true)),
        K('R', 172, 23),
        G(new Hindernis { art = "wellen", name = "Waschbrett", anlauf = 22, n = 9, welle = 3.2f, h = .5f }, S("Whip-Table", 30, 12, 2.4f, voll: true)),
        K('L', 164, 25),
        G(S("Rhythmus 1", 30, 10, 1.4f, 2, true), S("Rhythmus 2", 24, 10, 1.2f, 2, true), S("Rhythmus 3", 24, 10, 1.2f, 2, true)),
        K('R', 82, 34),
        G(S("Waldsprung", 30, 11, 1.7f, 2.2f, true), S("Talsprung", 26, 11, 1.4f, 2.2f)),
        K('R', 90, 27),
        G(S("Vollgas-Sprung", 66, 16, 2.8f, 3, true)),
        K('R', 30, 56), Frei(10), K('L', 60, 56), Frei(10), K('R', 30, 56),
        Frei(52), K('R', 90, 28),
        G(S("Weitsprung", 28, 14, 2f, 2.7f), S("Zielsprung", 25, 13, 1.8f, 2.4f, true)),
    };

    public float KurvenTempo(float r) => .9f * Mathf.Sqrt(r * (B.grip + Mathf.Min(NEIGUNG, 20 / r) * B.schwerkraft));
    public static float Landeverlust(float aufprall) => Mathf.Clamp((aufprall - 7) * .05f, 0, .35f);
    /// Flug ab der Kante. ziel(x) = Höhe über der Kante, bei der man x Meter weiter aufsetzt
    static (float x, float hv, float vy) Flug(float v, float theta, Func<float, float> ziel, float g)
    {
        float x = 0, y = 0, hv = v * Mathf.Cos(theta), vy = v * Mathf.Sin(theta);
        for (int i = 0; i < 600 && !(vy < 0 && y <= ziel(x)); i++) { vy -= g / 60; float k = 1 - .0015f * new Vector2(hv, vy).magnitude / 60; hv *= k; vy *= k; x += hv / 60; y += vy / 60; }
        return (x, hv, vy);
    }
    /// grund(x) = Gelände x Meter hinter der Kante, bezogen auf das Gelände unter der Kante
    float Einpassen(Hindernis f, Func<float, float> grund)
    {
        float v = f.vKante, g = B.schwerkraft, th = f.theta; f.hang = f.landeH * HANG; float Weite(float q, float hoch) => Flug(v * q, th, x => grund(x) + hoch - f.h, g).x; var hit = Flug(v, th, x => grund(x) + f.landeH * Mathf.Pow(1 - TREFFER, 1.3f) - f.h, g); f.luecke = Mathf.Round(Mathf.Max(6, hit.x - TREFFER * f.hang));
        float Suche(Func<float, bool> ok) { float a = .3f, c = 1.8f; for (int i = 0; i < 18; i++) { float q = (a + c) / 2; if (ok(q)) c = q; else a = q; } return c; }
        float lo = Suche(q => Weite(q, f.landeH) >= f.luecke + .5f), hi = Suche(q => Weite(q, f.landeH * .1f) >= f.luecke + .85f * f.hang); float Fuss(float q) => Mathf.Sqrt(Mathf.Max(16, f.v0 * f.v0 + v * v * (q * q - 1)));
        f.min = Fuss(lo); f.max = Fuss(hi); float w = Mathf.Atan(1.3f / HANG * Mathf.Pow(1 - TREFFER, .3f) - (grund(hit.x + 1) - grund(hit.x - 1)) / 2), auf = -hit.vy * Mathf.Cos(w) - hit.hv * Mathf.Sin(w);
        return (hit.hv * Mathf.Cos(w) - hit.vy * Mathf.Sin(w)) * (1 - Landeverlust(auf));
    }

    /// hoch(s) = Geländehöhe unter der Strecke aus dem vorigen Durchgang: bergauf wird man langsamer, bergab fliegt man weiter
    void Planen(Func<float, float> hoch)
    {
        float v = B.spitze * .8f; for (int si = 0; si < plan.Length; si++)
        {
            var seg = plan[si]; if (seg.art != 'G') continue; var kurve = plan[(si - 1 + plan.Length) % plan.Length]; float u = 0; if (si == 0) v = 27; /* Mitte zwischen stehendem Start und fliegender Runde */ if (kurve.art != 'G') v = Mathf.Min(KurvenTempo(kurve.r) * AUSFAHRT, B.spitze * .85f); float Steig(float x) => (hoch(seg.von + x + 1) - hoch(seg.von + x - 1)) / 2;
            void Fahr(float l, Func<float, float> neig) { for (float x = 0; x < l; x += .25f) v = Mathf.Sqrt(Mathf.Max(25, v * v + .5f * B.Zug(v, 1, Mathf.Atan(neig(x) + Steig(u + x)), B.spitze, .3f))); }
            foreach (var f in seg.teile)
            {
                if (f.art == "start") { f.bei = f.ab; continue; }
                Fahr(f.anlauf, _ => 0); u += f.anlauf; f.bei = u; f.v0 = v;
                if (f.art == "sprung")
                {
                    float Neig(float x) => KRUMM * f.h / f.rampe * Mathf.Pow(x / f.rampe, KRUMM - 1);
                    Fahr(f.rampe, Neig); float kante = seg.von + u + f.rampe; f.theta = Mathf.Atan(Neig(f.rampe - 1.2f) + Steig(u + f.rampe)); f.vKante = v; if (f.landeH < 0) f.landeH = f.h; v = Einpassen(f, x => hoch(kante + x) - hoch(kante)); u += f.rampe + f.luecke + TREFFER * f.hang; float rest = f.hang * (1 - TREFFER); Fahr(rest, _ => -.8f / HANG); u += rest;
                }
                else { Fahr(f.Laenge, _ => 0); u += f.Laenge; }
            }
            seg.a = seg.teile.Length > 0 ? u + AUSLAUF : seg.lang;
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
        float s0 = 0; foreach (var g in plan) { g.von = s0; s0 += g.art == 'G' ? g.a : g.a * Mathf.Deg2Rad * g.r; }
    }

    static float Hoehe(Hindernis f, float u)
    {
        if (f.art == "wellen") return f.h * .5f * (1 - Mathf.Cos(2 * Mathf.PI * u / f.welle)); if (f.art != "sprung") return 0;
        if (u <= f.rampe) return f.h * Mathf.Pow(Mathf.Max(0, u) / f.rampe, KRUMM); float v = u - f.rampe, zurueck = f.landeH * 1.8f;
        if (v < f.luecke) return f.voll ? f.h + (f.landeH - f.h) * v / f.luecke : Mathf.Max(.55f * Mathf.Min(f.h, f.landeH) * Weich(0, 5, v), v > f.luecke - zurueck ? f.landeH * (v - f.luecke + zurueck) / zurueck : 0); // halb gefüllt: zu kurz tut weh, wirft aber nicht ab
        return f.landeH * Mathf.Pow(Mathf.Max(0, 1 - (v - f.luecke) / f.hang), 1.3f);
    }

    public readonly string id;
    public Strecke(string id = null)
    {
        this.id = id ??= Strecken.Aktiv;
        // Sprünge und Gelände hängen voneinander ab (bergab fliegt man weiter, dadurch verschiebt sich die Strecke): ein paar Durchgänge, bis beides passt
        plan = Standard(); float[] unten = null; for (int d = 0; d < 6; d++)
        {
            float Hoch(float s) { if (unten == null) return 0; float q = Mathf.Repeat(s, L) / L * N; int i = Mathf.Min((int)q, N - 1); return Mathf.Lerp(unten[i], unten[(i + 1) % N], q - i); }
            Planen(Hoch); Punkte(); unten = grund = Unterbau();
        }
        foreach (var g in plan) foreach (var f in g.teile) { f.s = g.von + f.bei; f.ende = f.s + f.Laenge; teile.Add(f); }
        x0 = Mathf.Floor((ax + bx) / 2 - 256); z0 = Mathf.Floor((az + bz) / 2 - 256); if (Mathf.Max(bx - ax, bz - az) > 512 - 2 * RANDSTREIFEN) throw new Exception($"Strecke passt nicht ins Gelände: {bx - ax:0} × {bz - az:0} m. " + string.Join(", ", plan.Select((g, i) => $"{i}{g.art} {(g.art == 'G' ? g.a : g.a * Mathf.Deg2Rad * g.r):0}"))); Gelaende(); Tempo();
    }
    float ax, bx, az, bz; float[] grund;
    void Punkte()
    {
        var P = new List<Punkt>(); float x = 0, z = 0, yaw = 0;
        foreach (var g in plan)
        {
            bool kurve = g.art != 'G'; float len = kurve ? g.a * Mathf.Deg2Rad * g.r : g.a; int n = Mathf.RoundToInt(len / DS); float ds = len / n, k = kurve ? (g.art == 'L' ? 1 : -1) / g.r : 0;
            for (int i = 0; i < n; i++) { P.Add(new Punkt { x = x, z = z, yaw = yaw, k = k, s = g.von + i * ds }); float m = yaw + k * ds / 2; x += Mathf.Sin(m) * ds; z += Mathf.Cos(m) * ds; yaw += k * ds; }
        }
        N = P.Count; var e = plan[^1]; L = e.von + (e.art == 'G' ? e.a : e.a * Mathf.Deg2Rad * e.r); pts = P.ToArray(); for (int i = 0; i < N; i++) { pts[i].x -= x * i / N; pts[i].z -= z * i / N; }
        ax = pts.Min(p => p.x); bx = pts.Max(p => p.x); az = pts.Min(p => p.z); bz = pts.Max(p => p.z);
    }
    /// Gleitendes Mittel über ±r Punkte. Jeder Punkt zählt mit: Mit nur jedem vierten entstanden an Kurvenein- und -ausgängen bis 16 cm hohe Stufen
    float[] Mittel(Func<int, float> hol, int r)
    {
        var o = new float[N]; double q = 0; for (int j = -r; j <= r; j++) q += hol((j + N) % N);
        for (int i = 0; i < N; i++) { o[i] = (float)(q / (2 * r + 1)); q += hol((i + r + 1) % N) - hol((i - r + N) % N); } return o;
    }
    /// Höhe der Fahrbahn ohne Sprünge: das Gelände darunter, geglättet
    float[] Unterbau() { var roh = pts.Select(p => Grund(p.x, p.z)).ToArray(); var eins = Mittel(i => roh[i], 32); var o = Mittel(i => eins[i], 32);
        foreach (var g in plan) foreach (var f in g.teile) if (f.art == "sprung")
            { int a = Mathf.RoundToInt((g.von + f.bei - 4) / L * N), b = Mathf.RoundToInt((g.von + f.bei + f.Laenge) / L * N); float ha = o[(a + N) % N], hb = o[b % N]; for (int i = a; i <= b; i++) o[(i + N) % N] = Mathf.Lerp(ha, hb, (i - a) / (float)(b - a)); } // unter einem Sprung läuft das Gelände gerade durch
        return Mittel(i => o[i], 8); }

    /// Grundgelände ohne Strecke: Hügel und Mulden, durch die es spürbar bergauf und bergab geht, zum Rand hin höhere Hügel
    float Grund(float x, float z)
    {
        float e = Mathf.Min(Mathf.Min(x - ax, z - az), Mathf.Min(bx - x, bz - z)) + 60;
        return BODEN + 4.6f * Mathf.Sin(x * .0215f + 1.1f) * Mathf.Cos(z * .019f + .4f) + 1.7f * Mathf.Sin((x + z) * .031f) + .7f * Mathf.Sin(x * .05f - z * .034f + 2) + (13 + 4 * Mathf.Sin(x * .085f + z * .06f) + 2.8f * Mathf.Sin(x * .16f - z * .12f)) * (1 - Weich(0, 34, e)) + Mathf.Max(0, -e) * .12f;
    }
    void Gelaende()
    {
        var neig = Mittel(i => -Mathf.Clamp(pts[i].k * 20, -NEIGUNG, NEIGUNG), 24); var weich = Mittel(i => neig[i], 20); neig = weich; // Querneigung langsam auf- und abbauen, sonst hebt man am Kurvenausgang ab
        nah = new int[FELD * FELD]; Array.Fill(nah, -1); var best = new float[FELD * FELD]; Array.Fill(best, 1e9f); int R = Mathf.CeilToInt((W + SEITE) / RASTER);
        for (int i = 0; i < N; i++)
        {
            var p = pts[i]; int cx = Mathf.RoundToInt((p.x - x0) / RASTER), cz = Mathf.RoundToInt((p.z - z0) / RASTER);
            for (int iz = cz - R; iz <= cz + R; iz++) for (int ix = cx - R; ix <= cx + R; ix++) { float dx = ix * RASTER + x0 - p.x, dz = iz * RASTER + z0 - p.z, q = dx * dx + dz * dz; int k = iz * FELD + ix; if (q < best[k]) { best[k] = q; nah[k] = i; } }
        }
        H = new float[FELD, FELD]; F = new float[FELD, FELD]; lat = new float[FELD * FELD]; erde = new float[FELD * FELD];
        for (int iz = 0; iz < FELD; iz++) for (int ix = 0; ix < FELD; ix++)
        {
            int k = iz * FELD + ix, i = nah[k]; float X = ix * RASTER + x0, Z = iz * RASTER + z0, amb = Grund(X, Z), huegel = .32f * (5.5f * Mathf.Sin(X * .0105f + 1.3f) * Mathf.Cos(Z * .0125f - .4f) + 2.4f * Mathf.Sin(X * .026f + Z * .019f) + 3);
            F[iz, ix] = H[iz, ix] = amb + huegel; lat[k] = 999; if (i < 0) continue;
            var p = pts[i]; float dx = X - p.x, dz = Z - p.z, q = dx * Mathf.Cos(p.yaw) - dz * Mathf.Sin(p.yaw), dc = Mathf.Clamp(q, -W, W), laengs = dx * Mathf.Sin(p.yaw) + dz * Mathf.Cos(p.yaw), ad = Mathf.Sqrt(best[k]);
            int i2 = (i + (laengs >= 0 ? 1 : N - 1)) % N; var p2 = pts[i2]; float l2 = (X - p2.x) * Mathf.Sin(p2.yaw) + (Z - p2.z) * Mathf.Cos(p2.yaw), u = Mathf.Abs(laengs - l2) < .05f ? 0 : Mathf.Clamp01(laengs / (laengs - l2)), s = p.s + Mathf.Sign(laengs) * u * DS, ne = Mathf.Lerp(neig[i], neig[i2], u); // zwischen zwei Streckenpunkten stufenlos
            var f = teile.Find(t => s >= t.s && s < t.ende); float fh = f == null ? 0 : Hoehe(f, s - f.s), h = Mathf.Lerp(grund[i], grund[i2], u) + ne * dc, hp = huegel * Weich(W + 5, W + SEITE, ad);
            float aussen = Mathf.Clamp01(Mathf.Sign(ne) * q / W), lippe = Mathf.Abs(ne) * 2.2f * Weich(.35f, 1.05f, aussen); // Anlieger: außen steiler werdende Wand
            float fs = fh * (1 - Weich(W - .2f, W + 1.4f + fh * .85f, ad)), w = Weich(W, W + SEITE, ad); H[iz, ix] = h + (amb - h) * w + lippe * (1 - Weich(W + 1.2f, W + 8, ad)) + fs + hp; F[iz, ix] = H[iz, ix] - (f?.art == "wellen" ? fs * .9f : 0); lat[k] = ad;
            erde[k] = Mathf.Max(1 - Weich(W, W + 2.5f, ad), Mathf.Max(Mathf.Clamp01(fs / .4f), Mathf.Clamp01((H[iz, ix] - fs - hp - amb - .6f) / 1.5f)));
        }
    }

    /// Kleine Löcher und Rillen, die nur Federung und Kamera spüren (± 5 cm), feiner als das Höhenraster
    public static float Rau(float x, float z) => (Bewuchs.Rausch(x * .85f, z * .85f, 9) - .5f) * .16f + (Bewuchs.Rausch(x * 2.3f, z * 2.3f, 10) - .5f) * .05f;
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
        tempo = new float[N]; ecken = new float[N]; float top = B.spitze * .9f; for (int i = 0; i < N; i++) { float k = Mathf.Abs(pts[i].k); tempo[i] = k > 1e-4f ? Mathf.Min(top, KurvenTempo(1 / k)) : top; ecken[i] = k > 1e-4f ? KurvenTempo(1 / k) : B.spitze * 1.5f; }
        foreach (var f in teile) { if (f.art == "sprung") for (float s = f.s - 6; s < f.s + f.rampe; s += .5f) { int i = Index(s); tempo[i] = Mathf.Min(tempo[i], f.v0 * 1.02f); } else if (f.art == "wellen") for (float s = f.s; s < f.ende; s += .5f) { int i = Index(s); tempo[i] = Mathf.Min(tempo[i], 22); } }
        void Bremsen(float[] t, float b) { for (int r = 0; r < 2; r++) for (int i = N - 1; i >= 0; i--) { float n = t[(i + 1) % N]; t[i] = Mathf.Min(t[i], Mathf.Sqrt(n * n + 2 * b * (L / N))); } }
        Bremsen(tempo, 11); Bremsen(ecken, 14);
    }
}
