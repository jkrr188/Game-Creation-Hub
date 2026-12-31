using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Wo die großen Dinge der neuen Strecken stehen: Steinbruchgerät, Halden und Transporter in der Roten Grube, Hütte, Stege, Holzstapel
/// und Absperrband im Waldkessel. Reiner Rechenkern ohne Unity-Objekte, bei gleicher Strecke immer gleich.
/// Gebaut wird es von Editor/MotocrossSteinbruch.cs und Editor/MotocrossWaldbau.cs, fest gemacht von Bewuchs.Hindernisse().
public static class Kulissenplan
{
    public enum Ding { Brecher, Bagger, Radlader, Kipper, Container, Buero, Transporter, Bannerwand, Halde, Huette, Holzstapel, Traktor, Wegweiser, Feuerstelle, Rohrstapel, Altreifen, Schachtringe, Kabeltrommel, Paletten, Schranke, Felsgruppe }

    /// ort = Mitte auf dem tiefsten Boden unter dem Grundriss, breit und lang = halbe Maße quer und längs, sockel = so weit fällt der Boden darunter höchstens ab
    public struct Stueck { public Ding was; public int nr; public Vector3 ort; public float yaw, breit, lang, hoch, sockel; }

    /// Flache Stellen neben der Strecke, die noch keiner belegt
    class Suche
    {
        readonly Strecke T;
        readonly Bewuchs plan;
        readonly List<(float x, float z, float r)> belegt = new();
        public readonly List<Stueck> alle = new();

        public Suche(Strecke t, Bewuchs p)
        {
            T = t;
            plan = p;
            foreach (var q in Bewuchs.Lager(t))
            {
                float r = q.was switch { Bewuchs.Bau.Tribuene => 6, Bewuchs.Bau.Zelt => 3.8f, Bewuchs.Bau.Turm => 3, _ => 1.5f };
                belegt.Add((q.ort.x, q.ort.z, r));
            }
            foreach (var g in Bewuchs.Geraete(t)) belegt.Add((g.ort.x, g.ort.z, g.radius + 1));
            if (t.vorlage.kern is Grubenkern grube) foreach (var m in grube.mulden) belegt.Add((m.x, m.y, m.w)); // im Schlamm parkt niemand
        }

        /// Verschiebungen im 2,5-m-Raster, nächste zuerst: So hört die Suche auf, sobald nichts Besseres mehr kommen kann
        static readonly (float x, float z, float d)[] RUNDUM = Enumerable.Range(-24, 49).SelectMany(j => Enumerable.Range(-24, 49).Select(i => (i * 2.5f, j * 2.5f, 2.5f * Mathf.Sqrt(i * i + j * j)))).OrderBy(q => q.Item3).ToArray();

        /// Nächste brauchbare Stelle um (x, z). frei = Meter neben der Fahrbahn, stufe = größter Höhenunterschied unter dem Grundriss
        public bool Hin(Ding was, int nr, float x, float z, float yaw, float breit, float lang, float hoch, float frei, float stufe, float weit = 60, Func<Stueck, bool> auch = null)
        {
            float gut = 1e9f, hx = 0, hz = 0, unten = 0, spanne = 0;
            float w = yaw * Mathf.Deg2Rad, c = Mathf.Cos(w), s = Mathf.Sin(w);
            foreach (var (dx, dz, d) in RUNDUM)
            {
                if (d > weit || d * .1f >= gut) break;
                float X = x + dx, Z = z + dz, lo = 1e9f, hi = -1e9f;
                bool ok = plan.Bauplatz(X, Z, frei);
                for (int j = -2; j <= 2 && ok; j++) for (int i = -2; i <= 2 && ok; i++)
                {
                    float a = i * .5f * breit, b = j * .5f * lang, px = X + c * a + s * b, pz = Z - s * a + c * b;
                    float h = T.Sicht(px, pz);
                    lo = Mathf.Min(lo, h);
                    hi = Mathf.Max(hi, h);
                    ok = hi - lo <= stufe && (i % 2 != 0 || j % 2 != 0 || plan.Bauplatz(px, pz, frei)); // Bauplatz ist teuer, Ecken und Kantenmitten reichen
                }
                if (!ok) continue;
                float r = Mathf.Sqrt(breit * breit + lang * lang);
                foreach (var q in belegt) if ((q.x - X) * (q.x - X) + (q.z - Z) * (q.z - Z) < (q.r + r) * (q.r + r) && Trifft(q, X, Z, c, s, breit, lang)) { ok = false; break; }
                float preis = d * .1f + (hi - lo) * 3;
                if (!ok || preis >= gut) continue;
                if (auch != null && !auch(new Stueck { was = was, nr = nr, ort = new(X, lo, Z), yaw = yaw, breit = breit, lang = lang, hoch = hoch })) continue;
                gut = preis; hx = X; hz = Z; unten = lo; spanne = hi - lo;
            }
            if (gut > 1e8f) return false;
            alle.Add(new Stueck { was = was, nr = nr, ort = new(hx, unten, hz), yaw = yaw, breit = breit, lang = lang, hoch = hoch, sockel = spanne });
            foreach (var k in Kreise(alle[^1])) belegt.Add((k.x, k.z, k.w + .4f));
            return true;
        }
        /// Nimmt fertig gerechnete Stücke auf und hält ihren Platz frei
        public void Belege(IEnumerable<Stueck> stuecke)
        {
            foreach (var s in stuecke.ToArray())
            {
                alle.Add(s);
                foreach (var k in Kreise(s)) belegt.Add((k.x, k.z, k.w + .4f));
            }
        }
        static bool Trifft((float x, float z, float r) q, float X, float Z, float c, float s, float breit, float lang)
        {
            float dx = q.x - X, dz = q.z - Z, a = dx * c - dz * s, b = dx * s + dz * c;
            float ax = Mathf.Max(0, Mathf.Abs(a) - breit), bz = Mathf.Max(0, Mathf.Abs(b) - lang);
            return ax * ax + bz * bz < q.r * q.r;
        }
    }

    /// Kreise, die den Grundriss ausfüllen: x, y = Oberkante, z, w = Halbmesser
    public static IEnumerable<Vector4> Kreise(Stueck s)
    {
        float r = Mathf.Min(s.breit, s.lang), l = Mathf.Max(s.breit, s.lang) - r, w = s.yaw * Mathf.Deg2Rad;
        bool quer = s.breit > s.lang;
        int n = l < .1f ? 1 : 1 + Mathf.CeilToInt(2 * l / (r * 1.2f));
        for (int i = 0; i < n; i++)
        {
            float t = n == 1 ? 0 : -l + 2 * l * i / (n - 1);
            Vector3 v = quer ? new(Mathf.Cos(w), 0, -Mathf.Sin(w)) : new(Mathf.Sin(w), 0, Mathf.Cos(w));
            yield return new(s.ort.x + v.x * t, s.ort.y + s.hoch, s.ort.z + v.z * t, r);
        }
    }

    public static List<Stueck> Alle(Strecke T, Bewuchs plan)
    {
        var o = new Suche(T, plan);
        if (T.vorlage.kern is Grubenkern) Grube(T, o); else if (T.vorlage.kern is Waldkern) Wald(T, o); else if (T.frei) Gipfel(T, o); else Heide(T, o);
        return o.alle;
    }

    /// Fahrzeuge stehen schräg auf dem Hang, Gebautes steht gerade auf der höchsten Ecke und reicht mit den Stützen (sockel) bis zur tiefsten
    public static (Vector3 ort, Vector3 vorn, Vector3 hoch) Stand(Strecke T, Stueck s)
    {
        float w = s.yaw * Mathf.Deg2Rad;
        Vector3 v = new(Mathf.Sin(w), 0, Mathf.Cos(w)), q = new(Mathf.Cos(w), 0, -Mathf.Sin(w));
        if (s.was is not (Ding.Bagger or Ding.Radlader or Ding.Kipper or Ding.Transporter or Ding.Holzstapel or Ding.Traktor or Ding.Rohrstapel or Ding.Altreifen or Ding.Schachtringe or Ding.Kabeltrommel or Ding.Paletten or Ding.Schranke or Ding.Felsgruppe)) return (new(s.ort.x, s.ort.y + s.sockel - .04f, s.ort.z), v, new(0, 1, 0));
        float a = s.breit * .7f, b = s.lang * .6f, mitte = 0;
        float H(float i, float j) => T.Sicht(s.ort.x + q.x * i * a + v.x * j * b, s.ort.z + q.z * i * a + v.z * j * b);
        float h00 = H(-1, -1), h10 = H(1, -1), h01 = H(-1, 1), h11 = H(1, 1);
        mitte = (h00 + h10 + h01 + h11) / 4;
        Vector3 laengs = new(v.x, (h01 + h11 - h00 - h10) / (4 * b), v.z), quer = new(q.x, (h10 + h11 - h00 - h01) / (4 * a), q.z);
        Vector3 hoch = new(laengs.y * quer.z - laengs.z * quer.y, laengs.z * quer.x - laengs.x * quer.z, laengs.x * quer.y - laengs.y * quer.x); // Kreuzprodukt, ausgeschrieben für die Rechentests ohne Unity
        return (new(s.ort.x, mitte - .05f, s.ort.z), laengs * (1 / laengs.magnitude), hoch * (1 / hoch.magnitude));
    }

    /// Ort neben der Strecke; seite wie Strecke.Ort (positiv = rechts)
    static (float x, float z, float yaw) Neben(Strecke T, float s, float quer)
    {
        s = Mathf.Repeat(s, T.L);
        if (Mathf.Abs(quer) > T.W) quer += Mathf.Sign(quer) * (T.Halb(s) - T.W); // der Abstand zählt ab dem Fahrbahnrand
        var p = T.Ort(s, quer, out float yaw);
        return (p.x, p.z, yaw * Mathf.Rad2Deg);
    }

    // ---------- Rote Grube ----------
    /// Einmal um die Grube, senkrecht zur Hülle der Strecke nach außen: Punkt auf der Hülle und Richtung zur Wand. schritt = Abstand an der Wand
    public static IEnumerable<(float x, float z, float nx, float nz)> Umlauf(Grubenkern g, float schritt)
    {
        foreach (var (a, b, nx, nz, mx, mz) in g.Kanten())
        {
            float l = Mathf.Sqrt((b.x - a.x) * (b.x - a.x) + (b.y - a.y) * (b.y - a.y));
            int n = Mathf.Max(1, Mathf.RoundToInt(l / schritt));
            for (int i = 0; i < n; i++) yield return (a.x + (b.x - a.x) * i / n, a.y + (b.y - a.y) * i / n, nx, nz);
            float w0 = Mathf.Atan2(nx, nz), dw = Mathf.Atan2(mx * nz - mz * nx, nx * mx + nz * mz);
            int f = Mathf.RoundToInt(Mathf.Abs(dw) * (Grubenkern.ABSTAND + 12) / schritt);
            for (int i = 0; i < f; i++) { float w = w0 + dw * i / f; yield return (b.x, b.y, Mathf.Sin(w), Mathf.Cos(w)); }
        }
    }
    /// Meter von der Hülle bis zu der Stelle, die ziel Meter hinter dem Wandfuß liegt
    public static float BisFuss(Grubenkern g, float x, float z, float nx, float nz, Func<float, float, float> ziel)
    {
        float t = Grubenkern.ABSTAND - 4;
        while (t < 90 && g.HinterFuss(x + nx * t, z + nz * t) < ziel(x + nx * t, z + nz * t)) t += .5f;
        return t;
    }

    /// Unter dem Kopf jedes Förderbands liegt ein Kegel, siehe MotocrossSteinbruch.BAENDER
    static IEnumerable<Stueck> Halden(Strecke T, Stueck brecher)
    {
        int nr = 1;
        foreach (var (ab, richtung, lang, hoch) in BAENDER)
        {
            var k = Kopf(brecher, ab, richtung, lang);
            float h = hoch - .9f;
            yield return new Stueck { was = Ding.Halde, nr = nr++, ort = new(k.x, T.Sicht(k.x, k.z), k.z), breit = h * 1.45f, lang = h * 1.45f, hoch = h };
        }
    }
    /// Meter zwischen einem Stück und dem Fahrbahnrand, negativ = es ragt in die Bahn. mxtest prüft das für alle Strecken
    public static float NebenDerBahn(Strecke T, Stueck s) => Kreise(s).Min(k => Freiraum(T, k.x, k.z, k.w));
    /// Dasselbe für einen Kreis. Geht am Rand entlang, weil T.lat zur nächsten Bahn zählt und die hinter dem Kreis liegen kann
    public static float Freiraum(Strecke T, float x, float z, float r)
    {
        float d = T.lat[T.Zelle(x, z)] - T.W - r;
        for (int i = 0; i < 12; i++) d = Mathf.Min(d, T.lat[T.Zelle(x + Mathf.Cos(i * .5236f) * r, z + Mathf.Sin(i * .5236f) * r)] - T.W);
        return d;
    }

    /// Womit eine Strecke gepflegt wird: Traktor am Table, Bagger am großen Sprung, Radlader an der Klippe. Ein zweiter Traktor steht am Fahrerlager
    static void Heide(Strecke T, Suche o)
    {
        void Hin(Ding was, int nr, float s, float quer, float dreh, float breit, float lang, float hoch)
        {
            var (x, z, yaw) = Neben(T, s, quer);
            o.Hin(was, nr, x, z, yaw + dreh, breit, lang, hoch, 9, 1.6f, 34);
        }
        Hindernis tisch = T.Rolle("tisch"), gross = T.Rolle("gross"), klippe = T.Rolle("klippe");
        Hin(Ding.Traktor, 0, tisch.ende + 12, T.W + 14, 25, 1.25f, 2.6f, 2.9f);
        Hin(Ding.Bagger, 0, gross.s + gross.rampe + 14, T.W + 17, 200, 2.2f, 5.2f, 6.5f);
        Hin(Ding.Radlader, 0, klippe.s - 16, -T.W - 15, 160, 1.6f, 4.2f, 3.4f);
        Hin(Ding.Traktor, 1, T.Start + 62, -T.vorlage.lagerSeite * (T.W + 19), 100, 1.25f, 2.6f, 2.9f);
    }

    static void Grube(Strecke T, Suche o)
    {
        // Alle Orte beziehen sich auf die freie Fläche zwischen den Whoops und der Dreierreihe, nicht auf die Geländemitte: So wandert die Kulisse mit, wenn ein Sprung länger wird
        Hindernis wellen = T.Rolle("wellen"), reihe = T.teile.Find(f => f.name == "Takt 6") ?? T.Rolle("ziel");
        float cx = (Neben(T, (wellen.s + wellen.ende) / 2, 0).x + Neben(T, (reihe.s + reihe.ende) / 2, 0).x) / 2, cz = Neben(T, T.Start, 0).z;
        // Brecheranlage mitten in dieser Fläche, möglichst längs zu den Bahnen. Zu ihr gehören die Halden unter ihren Bändern: Auch die müssen neben der Bahn liegen
        var mulden = ((Grubenkern)T.vorlage.kern).mulden;
        bool Trocken(Stueck h) => mulden.All(m => (m.x - h.ort.x) * (m.x - h.ort.x) + (m.y - h.ort.z) * (m.y - h.ort.z) > (m.w + h.breit) * (m.w + h.breit));
        bool Haldenfrei(Stueck b) => Halden(T, b).All(h => NebenDerBahn(T, h) > 4 && Trocken(h));
        foreach (var (stufe, weit) in new[] { (2.2f, 10f), (4f, 14f), (4f, 60f) })
        {
            foreach (float yaw in new[] { 5f, 185, 50, 230, -40, 140, 95, 275 }) if (o.Hin(Ding.Brecher, 0, cx, cz - 2, yaw, 4.5f, 11, 7.5f, 14, stufe, weit, Haldenfrei)) break;
            if (o.alle.Count > 0) break;
        }
        if (o.alle.Count > 0) o.Belege(Halden(T, o.alle[0]));
        o.Hin(Ding.Radlader, 0, cx - 6, cz - 38, 285, 1.6f, 4.2f, 3.4f, 12, 1.2f);
        o.Hin(Ding.Kipper, 0, cx + 14, cz - 46, 20, 1.9f, 4.6f, 3.9f, 12, 1.2f);
        // Bagger auf dem Platz hinter dem Roten Riesen, der zweite im Südwesten am Fuß der Wand
        o.Hin(Ding.Bagger, 0, cx - 29, cz + 135, 205, 2.2f, 5.2f, 6.5f, 13, 1.4f);
        o.Hin(Ding.Kipper, 1, cx + 12, cz + 135, 120, 1.9f, 4.6f, 3.9f, 12, 1.2f);
        o.Hin(Ding.Bagger, 1, cx - 84, cz - 67, 340, 2.2f, 5.2f, 6.5f, 13, 1.4f);
        o.Hin(Ding.Radlader, 1, cx - 66, cz - 70, 75, 1.6f, 4.2f, 3.4f, 12, 1.2f);
        // Baustellenbüro und Container hinter dem Fahrerlager, daneben die Transporter der Teams längs der Zielgeraden. Die Zelte brauchen 40 m vor und nach lagerBei
        var (lx, lz, ly) = Neben(T, T.Start + T.vorlage.lagerBei - 72, T.vorlage.lagerSeite * (T.W + 34));
        o.Hin(Ding.Buero, 0, lx, lz + 24, ly + 90, 3.1f, 1.7f, 2.9f, 14, 1.1f);
        for (int i = 0; i < 3; i++) o.Hin(Ding.Container, i, lx - 4, lz + 14 - i * 7, ly + 90 + i * 4 - 4, 3.05f, 1.25f, 2.6f, 14, 1.1f);
        for (int i = 0; i < 4; i++)
        {
            var (tx, tz, ty) = Neben(T, T.Start + T.vorlage.lagerBei - 118 + i * 15, T.vorlage.lagerSeite * (T.W + 26));
            o.Hin(Ding.Transporter, i, tx, tz, ty + 90 * T.vorlage.lagerSeite + 180, 1.35f, 4.3f, 3.4f, 16, 1.1f, 30);
        }
        for (int i = 0; i < 2; i++) o.Hin(Ding.Container, 3 + i, cx + 14 + i * 9, cz - 23 + i * 4, 62 + i * 90, 3.05f, 1.25f, 2.6f, 12, 1.1f);
        // Freie Halden als Gruppen in den leeren Flächen
        float[] hx = { -4, 16, -62, -10, -48, -78, -12 }, hz = { -92, -106, 132, 202, 194, -94, -68 };
        for (int i = 0; i < hx.Length; i++) { float h = 2.6f + 1.9f * Bewuchs.Zahl(i, 3, 301); o.Hin(Ding.Halde, FREI + i, cx + hx[i], cz + hz[i], 0, h * 1.5f, h * 1.5f, h, 12, 3); }
        Bannerwaende(T, o);
        // Altes Material am Rand der Lkw-Pisten, zuletzt: Es nimmt keinem Gerät den Platz weg
        var g = (Grubenkern)T.vorlage.kern;
        bool AnDerPiste(Stueck s) { float d = Mathf.Abs(g.Piste(s.ort.x, s.ort.z)) - Grubenkern.PISTE; return d > Mathf.Min(s.breit, s.lang) + .8f && d < 9; }
        int nr = 0;
        for (int j = -3; j <= 4; j++) for (int i = -3; i <= 3; i++)
        {
            float x = cx + (i + .6f * (Bewuchs.Zahl(i, j, 341) - .5f)) * 38, z = cz + (j + .6f * (Bewuchs.Zahl(i, j, 342) - .5f)) * 38, yaw = 360 * Bewuchs.Zahl(i, j, 343);
            if (g.HinterFuss(x, z) > -5) continue;
            var (was, breit, lang, hoch) = SCHROTT[nr % SCHROTT.Length];
            if (o.Hin(was, nr, x, z, yaw, breit, lang, hoch, 9, .7f, 15, AnDerPiste)) nr++;
        }
        // Arbeitsplätze dort, wo man vorbeifährt: je ein größeres Stück und daneben etwas Kleines, das dazugehört. Unregelmäßig, lange Stücke bleiben leer
        int platz = 0;
        for (float a = 40; a < T.L - 30; a += 24)
        {
            int k = Mathf.RoundToInt(a / 24);
            if (Bewuchs.Zahl(k, 1, 344) > .62f) continue;
            int seite = Bewuchs.Zahl(k, 2, 344) < .5f ? -1 : 1;
            var (x, z, yaw) = Neben(T, a, seite * (T.W + 13 + 6 * Bewuchs.Zahl(k, 3, 344)));
            if (g.HinterFuss(x, z) > -3) continue;
            float dreh = yaw + 50 * (Bewuchs.Zahl(k, 4, 344) - .5f);
            var (was, dazu) = PLATZ[platz % PLATZ.Length];
            if (!o.Hin(was, 40 + platz, x, z, dreh, Mass(was).x, Mass(was).z, Mass(was).y, 9.5f, 1.0f, 12)) continue;
            platz++;
            var bei = o.alle[^1].ort;
            float w = dreh * Mathf.Deg2Rad, weg = Mass(was).z + Mass(dazu).z + .8f;
            o.Hin(dazu, 60 + platz, bei.x + Mathf.Sin(w) * weg, bei.z + Mathf.Cos(w) * weg, dreh + 70 * (Bewuchs.Zahl(k, 5, 344) - .5f), Mass(dazu).x, Mass(dazu).z, Mass(dazu).y, 9.5f, 1.0f, 6);
        }
    }
    static readonly (Ding was, Ding dazu)[] PLATZ = { (Ding.Felsgruppe, Ding.Schranke), (Ding.Paletten, Ding.Kabeltrommel), (Ding.Felsgruppe, Ding.Felsgruppe), (Ding.Rohrstapel, Ding.Schranke), (Ding.Paletten, Ding.Altreifen), (Ding.Felsgruppe, Ding.Paletten) };
    /// Halbe Breite, Höhe, halbe Länge
    static Vector3 Mass(Ding was) => was switch { Ding.Paletten => new(1.5f, 1.4f, 2.3f), Ding.Schranke => new(.7f, 1.1f, 3.4f), Ding.Felsgruppe => new(1.9f, 1.5f, 2.6f), Ding.Rohrstapel => new(1.5f, 1.6f, 3), Ding.Altreifen => new(1.9f, 1.7f, 2.2f), _ => new(1.3f, 1.8f, 2.2f) };
    static readonly (Ding was, float breit, float lang, float hoch)[] SCHROTT = { (Ding.Rohrstapel, 1.5f, 3, 1.6f), (Ding.Altreifen, 1.9f, 2.2f, 1.7f), (Ding.Kabeltrommel, 1.3f, 2.2f, 1.8f), (Ding.Schachtringe, 1.7f, 2.9f, 1.9f) };

    /// Förderbänder des Brechers: Fußpunkt in seinem eigenen Maß (x quer, y Höhe, z längs), Richtung in Grad gegen seine Längsachse, Länge am Boden, Höhe des Kopfs
    public static readonly (Vector3 ab, float richtung, float lang, float hoch)[] BAENDER = { (new(0, 1.5f, 8), 8, 24, 8.2f), (new(-1.6f, 2.0f, 2), -72, 17, 6.0f), (new(1.6f, 2.0f, -1), 82, 15, 5.4f) };
    /// Wo das Band sein Material abwirft
    public static Vector3 Kopf(Stueck b, Vector3 ab, float richtung, float lang)
    {
        float w = b.yaw * Mathf.Deg2Rad, r = w + richtung * Mathf.Deg2Rad;
        float x = b.ort.x + Mathf.Cos(w) * ab.x + Mathf.Sin(w) * ab.z + Mathf.Sin(r) * (lang + .8f), z = b.ort.z - Mathf.Sin(w) * ab.x + Mathf.Cos(w) * ab.z + Mathf.Cos(r) * (lang + .8f);
        return new(x, b.ort.y, z);
    }

    /// Weg zwischen zwei Geräten oder der Platz um eines (l = 0): Anfang, Richtung, Länge im Quadrat, halbe Breite
    public struct Weg { public float x, z, ex, ez, l, breit; }
    static bool OhneWeg(Ding was) => was is Ding.Halde or Ding.Bannerwand or Ding.Rohrstapel or Ding.Altreifen or Ding.Schachtringe or Ding.Kabeltrommel or Ding.Paletten or Ding.Schranke or Ding.Felsgruppe;
    /// Alle Wege und Plätze für Arbeitsflaeche. Hängt nur von den Stücken ab, deshalb einmal vorweg statt für jeden Bildpunkt
    public static Weg[] Wege(List<Stueck> alle)
    {
        var o = new List<Weg>();
        for (int i = 0; i < alle.Count; i++)
        {
            var a = alle[i];
            if (OhneWeg(a.was)) continue;
            for (int k = i; k < alle.Count; k++)
            {
                var b = alle[k];
                if (OhneWeg(b.was)) continue;
                float ex = b.ort.x - a.ort.x, ez = b.ort.z - a.ort.z, l = ex * ex + ez * ez;
                if (l > 75 * 75) continue; // nur Nachbarn verbindet ein Weg, nie quer über die Strecke
                o.Add(new Weg { x = a.ort.x, z = a.ort.z, ex = ex, ez = ez, l = l, breit = k == i ? Mathf.Max(a.breit, a.lang) + 1.5f : 2.6f });
            }
        }
        return o.ToArray();
    }
    /// Platt gefahrener, heller Boden um das Gerät und auf den Wegen dazwischen, 0…1
    public static float Arbeitsflaeche(Weg[] wege, float x, float z)
    {
        float d = 1e9f;
        foreach (var a in wege)
        {
            float t = a.l < .1f ? 0 : Mathf.Clamp01(((x - a.x) * a.ex + (z - a.z) * a.ez) / a.l), qx = x - a.x - a.ex * t, qz = z - a.z - a.ez * t;
            d = Mathf.Min(d, Mathf.Sqrt(qx * qx + qz * qz) - a.breit);
        }
        if (d > 6) return 0; // das Rauschen verschiebt den Rand nur um 1,5 m
        return Mathf.Clamp01(1 - (d + 3 * (Bewuchs.Rausch(x * .16f, z * .16f, 331) - .5f)) / 3.5f);
    }

    /// Große Werbewände außen an den Kurven, weit hinter dem Auslauf: Beim Anbremsen schaut man darauf
    static void Bannerwaende(Strecke T, Suche o)
    {
        int nr = 0;
        foreach (var a in T.plan)
        {
            if (a.art == 'G') continue;
            float s = a.von + a.a * Mathf.Deg2Rad * a.r * .42f;
            var (x, z, yaw) = Neben(T, s, (a.art == 'L' ? -1 : 1) * 34);
            float drehung = yaw + (a.art == 'L' ? 90 : -90);
            o.Hin(Ding.Bannerwand, nr++, x, z, drehung, 4.2f, .5f, 3.1f, 22, 2.2f, 26);
        }
    }

    // ---------- Waldkessel ----------
    /// Startplatz am Gipfel des Parks: Wegweiser und Feuerstelle (x, z)
    public static readonly Vector2 WEGWEISER = new(-17.2f, 354), FEUER = new(-9, 377);
    /// Abfahrten auf dem Wegweiser. Ihr eigenes Schild entfällt, wenn es keine WEGWEISER_NAH Meter daneben stünde
    public static readonly string[] ABFAHRTEN = { "Große Runde", "Falllinie", "Schlange", "Kammflug", "Hexenwald", "Wurzelgasse" };
    public const float WEGWEISER_NAH = 45;
    /// Berghütte mit Blick auf die Startrampe, daneben Brennholz
    static void Gipfel(Strecke T, Suche o)
    {
        o.Hin(Ding.Huette, 0, -3, 366, -75, 4.2f, 3.8f, 5.2f, 5, 1.9f, 16);
        // Als Stücke gemeldet, damit dort nichts wächst und man nicht hindurchfährt. Gebaut werden sie in Editor/MotocrossHolz.cs
        void Fest(Ding was, Vector2 p, float r, float hoch) => o.Belege(new[] { new Stueck { was = was, ort = new(p.x, T.Sicht(p.x, p.y), p.y), breit = r, lang = r, hoch = hoch } });
        Fest(Ding.Wegweiser, WEGWEISER, .25f, 3.6f); Fest(Ding.Feuerstelle, FEUER, 2.3f, .7f);
        o.Hin(Ding.Holzstapel, 0, -8, 386, 40, 1.6f, 3.1f, 1.9f, 4, 1.3f, 16);
    }
    static void Wald(Strecke T, Suche o)
    {
        // Blockhütte auf der Lichtung am Fahrerlager, eine zweite im Wald hinter der großen Schneise
        var (x, z, yaw) = Neben(T, T.Start + 66, T.vorlage.lagerSeite * (T.W + 30));
        float quer = yaw - 90 * T.vorlage.lagerSeite; // lieber eben, sonst auf höheren Stützen am Hang
        if (!o.Hin(Ding.Huette, 0, x, z, quer, 4.2f, 3.8f, 5.2f, 16, 1.8f)) o.Hin(Ding.Huette, 0, x, z, quer, 4.2f, 3.8f, 5.2f, 13, 3.2f, 90);
        var f = T.Rolle("gross");
        (x, z, yaw) = Neben(T, f.s + 20, -(T.W + 24)); // neben dem Sprung: Gleich dahinter kommt die Kurve, und deren Außenseite bleibt frei
        o.Hin(Ding.Huette, 1, x, z, yaw + 90, 4.2f, 3.8f, 5.2f, 14, 2.4f);
        int nr = 0;
        for (float s = 150; s < T.L; s += 175)
        {
            int seite = nr % 2 == 0 ? 1 : -1;
            (x, z, yaw) = Neben(T, s, seite * (T.W + 13));
            o.Hin(Ding.Holzstapel, nr++, x, z, yaw, 1.6f, 3.1f, 1.9f, 11, 1.0f, 22);
        }
    }

    /// Holzsteg über den nassen Grund: Stützpunkte im Abstand von 2 m, y = Oberkante der Bretter. Läuft neben der Strecke her
    public static List<List<Vector3>> Stege(Strecke T)
    {
        var o = new List<List<Vector3>>();
        if (T.vorlage.kern is not Waldkern) return o;
        void Lauf(float von, float bis, float quer)
        {
            var l = new List<Vector3>();
            for (float s = von; s <= bis; s += 2)
            {
                float rs = Mathf.Repeat(s, T.L);
                var p = T.Ort(rs, quer + Mathf.Sign(quer) * (T.Halb(rs) - T.W) + .7f * Mathf.Sin(s * .16f), out _);
                bool frei = T.lat[T.Zelle(p.x, p.z)] > Mathf.Abs(quer) - 1.2f;
                if (frei) l.Add(new(p.x, T.Sicht(p.x, p.z), p.z));
                if (frei && s + 2 <= bis) continue;
                if (l.Count >= 5) { Glatt(l); o.Add(l); }
                l = new();
            }
        }
        // Der Steg folgt dem Boden, bleibt aber überall mindestens 22 cm darüber und wird nie steiler als eine Treppe
        void Glatt(List<Vector3> l)
        {
            var h = l.Select(p => p.y).ToArray();
            for (int i = 0; i < l.Count; i++)
            {
                float m = 0, g = 0;
                for (int k = -3; k <= 3; k++) { int q = Mathf.Clamp(i + k, 0, l.Count - 1); m += h[q] * (4 - Mathf.Abs(k)); g += 4 - Mathf.Abs(k); }
                l[i] = new(l[i].x, Mathf.Max(m / g, h[i]) + .22f, l[i].z);
            }
        }
        float w = T.W + 13.5f;
        int innen = T.vorlage.lagerSeite;
        Lauf(T.Start + 58, T.Start + 104, innen * (w + 2));
        foreach (var (rolle, seite) in new[] { ("wellen", -1), ("tisch", -1), ("gross", 1) }) { var f = T.Rolle(rolle); Lauf(f.s + 6, f.s + 48, seite * w); }
        return o;
    }

    /// Absperrband an Pflöcken: je Lauf die Pflockspitzen (y = Boden). Nur auf Geraden neben der Fahrbahn; das Band gibt nach und ist kein Hindernis
    public static List<List<Vector3>> Band(Strecke T)
    {
        var o = new List<List<Vector3>>();
        if (T.vorlage.kern is not Waldkern) return o;
        foreach (int seite in new[] { -1, 1 })
        {
            var l = new List<Vector3>();
            void Schluss() { if (l.Count >= 4) o.Add(l); l = new(); }
            int n = 0;
            for (float s = 50; s < T.L - 50; s += 3.6f)
            {
                n++;
                float quer = seite * (T.Halb(s) + 4.4f + .5f * Mathf.Sin(s * .07f + seite));
                var p = T.Ort(s, quer, out _);
                bool luecke = Bewuchs.Rausch(s * .012f, seite * 7.3f, 311) < .42f, gerade = Mathf.Abs(T.pts[T.Index(s)].k) < .001f;
                if (luecke || !gerade || T.lat[T.Zelle(p.x, p.z)] < T.W + 3.6f) { Schluss(); continue; }
                l.Add(new(p.x, T.Sicht(p.x, p.z), p.z));
                if (l.Count >= 14) { var letzter = l[^1]; Schluss(); l.Add(letzter); }
            }
            Schluss();
        }
        return o;
    }

    /// Schutt am Fuß der Grubenwände: Gruppen aus zusammengewachsenen Kegeln, dazwischen Lücken. In der Mitte der Gruppe liegt das meiste, manche Kegel sind breit ausgelaufen.
    /// Je Kegel Mitte auf dem Wandfuß, y = Höhe, w = Halbmesser
    public static List<List<Vector4>> Schutthalden(Strecke T)
    {
        var o = new List<List<Vector4>>();
        if (T.vorlage.kern is not Grubenkern g) return o;
        int i = 0, nr = 0, rest = 0, lang = 0;
        float gross = 0;
        List<Vector4> gruppe = null;
        foreach (var (x, z, nx, nz) in Umlauf(g, 4.6f))
        {
            i++;
            if (rest == 0)
            {
                nr++;
                float l = Bewuchs.Zahl(nr, 1, 321);
                gross = nr % 2 == 0 ? 0 : .25f + .75f * Bewuchs.Zahl(nr, 2, 321); // jede zweite Gruppe ist eine Lücke
                rest = lang = gross == 0 ? 2 + (int)(6 * l * l) : 1 + (int)(8 * l);
                gruppe = null;
            }
            rest--;
            if (gross == 0) continue;
            float mitte = 1 - Mathf.Abs(2 * (rest + .5f) / lang - 1), h = (1.3f + 5.4f * gross * (.35f + .65f * mitte)) * (.55f + .6f * Bewuchs.Zahl(i, 3, 321)), r = h * 1.5f;
            bool flach = Bewuchs.Zahl(i, 4, 321) < .3f;
            if (flach) { h *= .42f; r = h * 3.2f; }
            float vor = (flach ? -1.6f : .4f) + 1.6f * (Bewuchs.Zahl(i, 5, 321) - .5f), t = BisFuss(g, x, z, nx, nz, (_, _) => vor), X = x + nx * t, Z = z + nz * t;
            if (X < T.x0 + r + 2 || Z < T.z0 + r + 2 || X > T.x0 + 510 - r || Z > T.z0 + 510 - r) continue;
            if (gruppe == null) o.Add(gruppe = new());
            gruppe.Add(new(X, h, Z, r));
        }
        return o;
    }
    public static IEnumerable<Vector4> Schuttkegel(Strecke T) => Schutthalden(T).SelectMany(k => k);
    public const int FREI = 20; // ab dieser Nummer liegt eine Halde frei, davor unter einem Förderband
    /// Freie Halde aus mehreren Ladungen verschiedener Größe, alles innerhalb von s.lang
    public static List<Vector4> Ladungen(Stueck s)
    {
        var o = new List<Vector4>();
        float w = Bewuchs.Zahl(s.nr, 1, 322) * 6.2832f;
        for (int i = 0; i < 4; i++)
        {
            float a = w + new[] { 0, 3.3f, 1.4f, 4.7f }[i], h = s.hoch * new[] { .95f, .68f, .45f, .36f }[i] * (.85f + .3f * Bewuchs.Zahl(s.nr, i, 323)), r = h * (i == 2 ? 2.1f : 1.45f), d = Mathf.Min(s.lang - r, s.lang * (i == 0 ? .28f : .62f));
            if (d < 0) { d = 0; r = s.lang; }
            o.Add(new(s.ort.x + Mathf.Cos(a) * d, h, s.ort.z + Mathf.Sin(a) * d, r));
        }
        return o;
    }
}

/// Sieht eine Kamera ihr Ziel? Rechnet mit den Kronen aus Bewuchs, für die Prüfbilder (MotocrossFotos, MotocrossPruefung) und mxtest
public static class Sichtfeld
{
    const float NAH = 1.2f, WEIT = 55;     // so viel Luft um die Linse · weiter weg stört ein Baum nicht mehr
    public const float ERLAUBT = .14f;     // so viel vom mittleren Bild darf ein naher Baum verdecken

    /// Halbmesser der Krone, Höhe des Baums und Höhe der untersten Äste (Meter), nach Bewuchs.Heide() und Park()
    static (float r, float hoch, float ab) Krone(Pflanze p) => p.art switch
    {
        Art.Fichte => p.form switch { 2 or 3 => (1.6f, 5, 0), 0 or 1 => (2.7f, 13, 1), 8 or 9 => (2.2f, 11, .5f), 10 or 11 => (5.5f, 12, 1.5f), _ => (3.4f, 23, 4) },
        Art.Busch => (1.3f, 1.9f, 0),
        _ => (0, 0, 0),
    };
    /// Hängt die Linse in einer Krone, einem Busch oder unter dem Boden?
    public static bool Steckt(Strecke T, IEnumerable<Pflanze> alle, Vector3 von)
    {
        if (von.y < T.Sicht(von.x, von.z) + .5f) return true;
        foreach (var p in alle)
        {
            var (r, hoch, ab) = Krone(p);
            if (r <= 0) continue;
            float dx = p.x - von.x, dz = p.z - von.z, g = p.groesse, weit = r * g + NAH * .5f;
            if (dx * dx + dz * dz < weit * weit && von.y > p.y + ab * g && von.y < p.y + hoch * g) return true;
        }
        return false;
    }
    /// Anteil des mittleren Bilds, den Kronen, Stämme und Gelände verdecken: 0 = frei, 2 = die Kamera steckt im Baum oder das Ziel selbst ist verdeckt
    public static float Verdeckt(Strecke T, IEnumerable<Pflanze> alle, Vector3 von, Vector3 auf)
    {
        if (von.y < T.Sicht(von.x, von.z) + .5f) return 2;
        var blick = auf - von;
        float weg = blick.magnitude, ende = Mathf.Min(weg - 1.5f, WEIT), waage = Mathf.Sqrt(blick.x * blick.x + blick.z * blick.z);
        var nah = new List<(float x, float y, float z, float r, float hoch, float ab)>();
        foreach (var p in alle)
        {
            var (r, hoch, ab) = Krone(p);
            if (r <= 0) continue;
            r *= p.groesse; hoch *= p.groesse; ab *= p.groesse;
            float dx = p.x - von.x, dz = p.z - von.z, d = dx * dx + dz * dz;
            if (d > (WEIT + r) * (WEIT + r)) continue;
            if (d < (r + NAH) * (r + NAH) && von.y > p.y + ab - NAH && von.y < p.y + hoch + NAH) return 2;
            nah.Add((p.x, p.y, p.z, r, hoch, ab));
        }
        // Strahlen durch die mittleren zwei Drittel des Bilds
        int zu = 0, zahl = 0;
        for (int j = -2; j <= 2; j++) for (int i = -4; i <= 4; i++)
        {
            float yaw = Mathf.Atan2(blick.x, blick.z) + i * .085f, steil = Mathf.Atan2(blick.y, waage) + j * .075f;
            Vector3 r = new(Mathf.Sin(yaw) * Mathf.Cos(steil), Mathf.Sin(steil), Mathf.Cos(yaw) * Mathf.Cos(steil));
            bool trifft = false;
            foreach (var k in nah)
            {
                float l = (k.x - von.x) * r.x + (k.z - von.z) * r.z;
                float c2 = r.x * r.x + r.z * r.z;
                l /= Mathf.Max(.01f, c2);
                if (l < .3f || l > ende) continue;
                float dx = von.x + r.x * l - k.x, dz = von.z + r.z * l - k.z, h = von.y + r.y * l - k.y;
                if (h < 0 || h > k.hoch) continue;
                float oben = h < k.ab ? .1f : Mathf.Max(.15f, 1 - (h - k.ab) / (k.hoch - k.ab)), breit = k.r * oben; // Kegel, darunter der Stamm
                if (dx * dx + dz * dz < breit * breit) { trifft = true; break; }
            }
            if (i == 0 && j == 0)
            {
                for (float l = 2; l < weg - 2 && !trifft; l += 1.5f) { var q = von + r * l; trifft = q.y < T.Sicht(q.x, q.z) - .1f; }
                if (trifft) return 2;
            }
            zahl++;
            if (trifft) zu++;
        }
        return zu / (float)zahl;
    }
    /// Freie Stelle für die Kamera: zuerst die gewünschte, dann im Kreis um das Ziel und höher hinauf. Findet sich keine freie, gewinnt die beste
    public static Vector3 Ausweichen(Strecke T, Bewuchs plan, Vector3 von, Vector3 auf)
    {
        float gut = Verdeckt(T, plan.alle, von, auf);
        if (gut <= ERLAUBT) return von;
        var best = von;
        float hoch = von.y - T.Sicht(von.x, von.z);
        foreach (float dazu in new[] { 0, 1.5f, 4, 9, 16 }) foreach (float zoom in new[] { 1, .8f, 1.25f }) for (int k = 1; k <= 24; k++)
        {
            float w = (k % 2 == 0 ? -1 : 1) * (k / 2) * 15 * Mathf.Deg2Rad, dx = (von.x - auf.x) * zoom, dz = (von.z - auf.z) * zoom;
            float x = auf.x + dx * Mathf.Cos(w) + dz * Mathf.Sin(w), z = auf.z - dx * Mathf.Sin(w) + dz * Mathf.Cos(w);
            if (x < T.x0 + 4 || z < T.z0 + 4 || x > T.x0 + T.weit - 4 || z > T.z0 + T.weit - 4) continue;
            Vector3 p = new(x, T.Sicht(x, z) + hoch + dazu, z);
            float v = Verdeckt(T, plan.alle, p, auf);
            if (v <= ERLAUBT) return p;
            if (v < gut) { gut = v; best = p; }
        }
        return best;
    }
}
