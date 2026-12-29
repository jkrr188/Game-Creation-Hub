using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// Der Rand der Rennstrecken: Pfosten mit Flatterband, Strohballen, Luftkissen, Werbebanner am Zaun, Fangzaun, halb eingegrabene Reifen, Startanlage.
/// Alles besteht aus wenigen gemeinsamen Netzen und Stoffen, jedes Stück ist ein eigenes Objekt: So fasst der GPU Resident Drawer sie zusammen.
/// Abstände in Metern ab dem Fahrbahnrand (Strecke.Rand), an die üblichen Vorschriften für Motocross-Bahnen angelehnt
public static class MotocrossStreckenrand
{
    // ---------- Stellwerte ----------
    const float PFOSTEN_VON = 4.5f, PFOSTEN_BIS = 8.5f;   // Abstand der Pfosten. Größer = weniger Objekte
    const float PFOSTEN_AB = .7f, PFOSTEN_WEIT = 1.35f;   // so weit neben der Bahn
    const float PFOSTEN_HOCH = .78f, BAND_HOCH = .64f;
    const float BAND_ANTEIL = .50f;                       // Anteil der Strecke mit Flatterband, 0 … 1
    const float BALLEN_AB = 4.5f, BALLEN_LANG = 1.12f;    // hinter dem Anlieger
    const float KISSEN_LANG = 2.5f, KISSEN_RADIUS = 13;   // Luftkissen nur in Kurven, die enger sind
    const float BANNER_AB = 3.3f, BANNER_LANG = 3;
    const float ZAUN_AB = 6.6f, ZAUN_LANG = 2.5f;
    const float ZAUN_SCHWELLE = .60f;                     // Fangzaun nur, wo das Rauschen darüber liegt. Größer = weniger Zaun
    const float REIFEN_AB = .75f, STAPEL_AB = 2.3f;
    const float WEG_KLEIN = .010f, WEG_GROSS = .006f;     // ab diesem Anteil der Bildhöhe wird nichts mehr gezeichnet. Größer = billiger

    static Strecke T;
    static Bewuchs plan;
    static Zufall z;
    static List<Vector4> fest; // Bäume, Felsen, Zelte und Geräte: x, Oberkante, z, Halbmesser

    public static void Bauen(Transform welt, Strecke strecke, Bewuchs bewuchs)
    {
        T = strecke;
        plan = bewuchs;
        z = new Zufall(5);
        fest = plan.Hindernisse().ToList();
        Stoffe.Glatt("band_rot", "#b3231c", .45f);
        Stoffe.Glatt("band_weiss", "#d9d6cd", .45f);
        Stoffe.Glatt("fangzaun", "#c2521a", .3f);
        Stoffe.Glatt("zaunholz", "#6d5a45", .2f);
        var e = MotocrossBau.Leer("Streckenrand", welt);
        Pfosten(MotocrossBau.Leer("Markierung", e));
        Kurven(MotocrossBau.Leer("Kurvenschutz", e));
        Banner(MotocrossBau.Leer("Banden", e));
        Fangzaun(MotocrossBau.Leer("Fangzaun", e));
        Startanlage(e);
    }

    // ---------- Hilfen ----------
    static Mesh Fertig(Netz n, string name, out string[] stoffe)
    {
        var m = MotocrossBau.Lege(n.AlsMesh(name, out stoffe));
        m.RecalculateUVDistributionMetrics();
        return m;
    }
    /// Ein Netz mit seinen Stoffen, das viele Male in der Szene steht
    class Muster
    {
        public readonly string name;
        public readonly Mesh netz;
        public readonly string[] stoffe;
        public Muster(string name, Netz n) { this.name = name; netz = Fertig(n, name, out stoffe); }
    }
    static Muster[] Sorten(string name, int zahl, System.Action<Netz, int> form)
    {
        var o = new Muster[zahl];
        for (int i = 0; i < zahl; i++)
        {
            var n = new Netz();
            form(n, i);
            o[i] = new Muster($"{name} {i + 1}", n);
        }
        return o;
    }
    static GameObject Stell(Muster m, Transform e, Vector3 ort, Quaternion dreh, float weg)
    {
        var o = MotocrossBau.Ding(m.name, e, m.netz, m.stoffe, ort);
        o.transform.localRotation = dreh;
        Ausblenden(o, weg);
        return o;
    }
    /// Kleinzeug verschwindet in der Ferne ganz
    static void Ausblenden(GameObject o, float anteil)
    {
        var g = o.AddComponent<LODGroup>();
        g.SetLODs(new[] { new LOD(anteil, new Renderer[] { o.GetComponent<MeshRenderer>() }) });
        g.RecalculateBounds();
    }
    static Vector3 Boden(Vector3 p) => new(p.x, T.Sicht(p.x, p.z), p.z);
    /// Liegt der Punkt wirklich so weit neben der Bahn, auch neben dem nächsten Abschnitt, und steht dort nichts?
    static bool Platz(Vector3 p, float abstand, float radius)
    {
        if (T.lat[T.Zelle(p.x, p.z)] < T.W + abstand - .5f) return false;
        foreach (var f in fest)
        {
            float dx = f.x - p.x, dz = f.z - p.z, r = f.w + radius - .3f;
            if (dx * dx + dz * dz < r * r) return false;
        }
        return true;
    }
    static float Kruemmung(float s) => T.pts[T.Index(s)].k;
    static bool Gerade(float von, float bis) { for (float s = von; s <= bis; s += 1.5f) if (Mathf.Abs(Kruemmung(s)) > .004f) return false; return true; }
    static Quaternion Nach(Vector3 richtung) => Quaternion.LookRotation(richtung);

    // ---------- Pfosten und Flatterband ----------
    static void Pfosten(Transform e)
    {
        string[] kopf = { "band_rot", "ocker", "band_rot" };
        var pfosten = Sorten("Pfosten", 3, (n, i) =>
        {
            if (i == 2) { n.Kasten("zaunholz", new(0, .24f, 0), new(.045f, 1.08f, .038f), .004f); return; } // einfacher Holzpflock
            n.Rohr("pfosten", new(0, -.3f, 0), new(0, PFOSTEN_HOCH * .74f, 0), .027f, .025f, 7);
            n.Rohr(kopf[i], new(0, PFOSTEN_HOCH * .74f, 0), new(0, PFOSTEN_HOCH, 0), .029f, .027f, 7, true);
        });
        // Länge 1 m in z, beim Aufstellen auf den Abstand der Pfosten gestreckt
        float[] hang = { .05f, .17f, .30f }, dreh = { .5f, 3.4f, 1.6f };
        var band = Sorten("Flatterband", 3, (n, i) => Band(n, t => new(0, -4 * hang[i] * t * (1 - t), t), t => dreh[i] * Mathf.Sin(t * 3.1f) + .4f * Mathf.Sin(t * 11 + i), 12, .075f));
        var riss = Sorten("Flatterband gerissen", 2, (n, i) => Band(n, t => new(.10f * Mathf.Sin(t * 6 + i), -.60f * Mathf.Min(1, t * 1.9f) + .03f * Mathf.Sin(t * 19), .14f * t + 1.25f * Mathf.Max(0, t - .5f)), t => 4 * t + i, 12, .075f));

        foreach (int q in new[] { -1, 1 })
        {
            (Vector3 p, float s)? vorher = null;
            for (float s = 3; s < T.L - 2; s += z.Z(PFOSTEN_VON, PFOSTEN_BIS) * (Mathf.Abs(Kruemmung(s)) > .02f ? .75f : 1))
            {
                bool innen = Kruemmung(s) * q > .02f;
                float ab = innen ? z.Z(.55f, .8f) : z.Z(PFOSTEN_AB, PFOSTEN_WEIT);
                var p = Boden(T.Rand(s, q, ab, out float yaw));
                if (z.Ja(.05f) || !Platz(p, ab, .1f)) { vorher = null; continue; }
                bool liegt = z.Ja(.05f);
                float schief = liegt ? z.Z(66, 86) : z.Z(-1, 1) * z.Z(2, 11);
                var stand = Quaternion.Euler(0, yaw * Mathf.Rad2Deg + (liegt ? z.Z(-70, 70) + q * 90 : z.Z(0, 360)), 0) * Quaternion.Euler(schief, 0, 0) * Quaternion.Euler(0, z.Z(0, 90), 0);
                float holz = Bewuchs.Rausch(s * .013f, 7, 611);
                Stell(pfosten[holz > .62f ? 2 : holz > .45f ? 1 : 0], e, p, stand, WEG_KLEIN);
                var oben = p + stand * new Vector3(0, BAND_HOCH, 0);
                if (liegt) { vorher = null; continue; }
                // Band hängt in Abschnitten, nicht überall. Außen in Kurven öfter
                bool zone = Bewuchs.Rausch(s * .021f, q * 3 + 20, 612) + (Kruemmung(s) * q < -.02f ? .12f : 0) > 1 - BAND_ANTEIL;
                if (zone && vorher is { } v && (oben - v.p).magnitude < PFOSTEN_BIS + 1)
                {
                    if (z.Ja(.07f)) Stell(riss[z.I(0, 2)], e, v.p, Quaternion.Euler(0, yaw * Mathf.Rad2Deg + z.Z(-50, 50), 0), WEG_KLEIN);
                    else Stell(band[z.I(0, 3)], e, v.p, Nach(oben - v.p), WEG_KLEIN).transform.localScale = new(1, 1, (oben - v.p).magnitude);
                }
                vorher = zone ? (oben, s) : null;
            }
        }
    }
    /// Rot-weißes Band entlang einer Linie (t = 0 … 1), um seine Achse verdreht, von beiden Seiten zu sehen
    static void Band(Netz n, System.Func<float, Vector3> mitte, System.Func<float, float> dreh, int teile, float breit)
    {
        (Vector3 a, Vector3 b) Quer(float t)
        {
            float w = dreh(t);
            var h = new Vector3(Mathf.Sin(w), Mathf.Cos(w), 0) * (breit / 2);
            return (mitte(t) - h, mitte(t) + h);
        }
        for (int i = 0; i < teile; i++)
        {
            var (a, b) = Quer(i / (float)teile);
            var (d, c) = Quer((i + 1) / (float)teile);
            var nn = Vector3.Cross(b - a, d - a).normalized;
            foreach (int k in new[] { 1, -1 }) n.Flaeche(i % 2 == 0 ? "band_rot" : "band_weiss", a, b, c, d, nn * k);
        }
    }

    // ---------- Kurven: Ballen und Luftkissen außen, Reifen innen ----------
    static void Kurven(Transform e)
    {
        var ballen = Sorten("Strohballen", 4, Ballen);
        var kissen = Sorten("Luftkissen", 2, Kissen);
        var re = MotocrossNatur.Reifen();
        var reifen = MotocrossBau.Lege(re);
        var (achse, dick, gross) = Reifenlage(re.bounds);
        int nr = 0;
        for (int i = 0; i < T.N; i++)
        {
            if (Mathf.Abs(T.pts[i].k) < .02f) continue;
            int ab = i, seite = T.pts[i].k > 0 ? 1 : -1; // seite = innen
            float spitze = 0;
            while (i < T.N && T.pts[i].k * seite > .02f) { spitze = Mathf.Max(spitze, Mathf.Abs(T.pts[i].k)); i++; }
            float von = T.pts[ab].s, bis = T.pts[i - 1].s, radius = 1 / spitze;
            if (bis - von < 4) continue;
            nr++;

            // Außen: in den engsten Kurven Luftkissen, sonst Ballen in lockeren Gruppen. Vor allem dort, wo man hinausgetragen würde: ab der Mitte
            if (radius < KISSEN_RADIUS && nr % 2 == 0)
                Reihe(von + (bis - von) * .25f, bis + 2, KISSEN_LANG + .1f, -seite, BALLEN_AB + .3f, (p, dreh, k) => Stell(kissen[k / 2 % 2], e, p, dreh * Quaternion.Euler(z.Z(-3, 3), 90 + z.Z(-3, 3), 0), WEG_GROSS));
            else for (float s = von + z.Z(0, 5); s < bis + 4; s += z.Z(3, 9))
            {
                float ende = Mathf.Min(bis + 5, s + BALLEN_LANG * z.I(3, 8)), weit = BALLEN_AB + z.Z(-.2f, .7f);
                Reihe(s, ende, BALLEN_LANG + .06f, -seite, weit, (p, dreh, k) =>
                {
                    Stell(ballen[z.I(0, 4)], e, p + Vector3.up * z.Z(.15f, .21f), dreh * Quaternion.Euler(z.Z(-5, 5), 90 + z.Z(-10, 10), z.Z(-4, 4)), WEG_KLEIN);
                    if (z.Ja(.22f)) Stell(ballen[z.I(0, 4)], e, p + Vector3.up * z.Z(.62f, .66f), dreh * Quaternion.Euler(z.Z(-6, 6), 90 + z.Z(-25, 25), 0), WEG_KLEIN);
                });
                s = ende;
            }

            // Innen: Reifen, zur Hälfte im Boden, als Kante in den engen Kurven. Dazu ein, zwei kleine Stapel
            if (radius < 17)
                Reihe(von + 1, bis - 1, gross * 1.02f, seite, REIFEN_AB, (p, dreh, k) =>
                {
                    if (z.Ja(.10f)) return;
                    var d = dreh * Quaternion.Euler(z.Z(-9, 9), 90 + z.Z(-8, 8), 0) * Quaternion.FromToRotation(achse, Vector3.forward);
                    Lege(reifen, e, p + Vector3.up * gross * z.Z(-.06f, .10f), d);
                });
            foreach (float t in radius < 17 ? new[] { .5f } : new[] { .3f, .7f })
            {
                float s = Mathf.Lerp(von, bis, t);
                var p = Boden(T.Rand(s, seite, STAPEL_AB, out _));
                if (!Platz(p, STAPEL_AB, .4f)) continue;
                int hoch = z.I(2, 4);
                for (int k = 0; k < hoch; k++)
                {
                    var schief = Quaternion.Euler(z.Z(-4, 4), z.Z(0, 360), z.Z(-4, 4)) * Quaternion.FromToRotation(achse, Vector3.up);
                    Lege(reifen, e, p + new Vector3(z.Z(-.07f, .07f), dick * (k + .32f), z.Z(-.07f, .07f)), schief);
                }
                if (z.Ja(.6f)) Lege(reifen, e, Boden(p + new Vector3(z.Z(.6f, .8f) * z.Aus(-1, 1), 0, z.Z(-.5f, .5f))) + Vector3.up * dick * .35f, Quaternion.Euler(z.Z(-9, 9), 0, z.Z(-9, 9)) * Quaternion.FromToRotation(achse, Vector3.up));
            }
        }

        void Lege(Mesh m, Transform eltern, Vector3 mitte, Quaternion dreh)
        {
            var o = MotocrossBau.Ding("Reifen", eltern, m, new[] { "altreifen" }, mitte - dreh * m.bounds.center);
            o.transform.localRotation = dreh;
            Ausblenden(o, WEG_KLEIN);
        }
    }
    /// Stellt Stücke der Länge lang aneinander, an den Boden angeschmiegt. dreh: z zeigt an der Bahn entlang
    static void Reihe(float von, float bis, float lang, int seite, float ab, System.Action<Vector3, Quaternion, int> hin)
    {
        int k = 0;
        var a = T.Rand(von, seite, ab, out _);
        for (float s = von; s < bis; s += .25f)
        {
            var b = T.Rand(s, seite, ab, out _);
            float dx = b.x - a.x, dz = b.z - a.z;
            if (dx * dx + dz * dz < lang * lang) continue;
            Vector3 p = Boden(a), q = Boden(b), m = (p + q) / 2;
            m.y = Mathf.Min(m.y, T.Sicht(m.x, m.z) + .05f);
            if (Platz(m, ab, lang * .4f)) hin(m, Nach(q - p), k++);
            a = b;
        }
    }
    static (Vector3 achse, float dick, float gross) Reifenlage(Bounds b)
    {
        var g = b.size;
        float dick = Mathf.Min(g.x, Mathf.Min(g.y, g.z)), gross = Mathf.Max(g.x, Mathf.Max(g.y, g.z));
        return (g.y <= dick * 1.01f ? Vector3.up : g.z <= dick * 1.01f ? Vector3.forward : Vector3.right, dick, gross);
    }

    /// Gepresster Ballen: Kanten rund gescheuert, zwei Schnüre schneiden ein, Halme stehen ab
    static void Ballen(Netz n, int nr)
    {
        const int A = 9, U = 16;
        var zu = new Zufall(70 + nr);
        const float B = .27f, H = .24f, L = BALLEN_LANG / 2;
        Vector3 P(int i, int j)
        {
            float t = i / (float)A * 2 - 1, w = (j % U + .5f) * Mathf.PI * 2 / U, c = Mathf.Cos(w), s = Mathf.Sin(w);
            float eck = Mathf.Pow(Mathf.Pow(Mathf.Abs(c), 7) + Mathf.Pow(Mathf.Abs(s), 7), -1 / 7f);
            float schnur = .035f * (Mathf.Exp(-Sq((t - .38f) / .07f)) + Mathf.Exp(-Sq((t + .38f) / .07f)));
            float zug = 1 - schnur * 2 - .07f * Mathf.Pow(Mathf.Abs(t), 6), rau = .035f * (Bewuchs.Rausch(i * 1.7f + nr * 9, j % U * 1.3f, 620) - .5f);
            return new(t * L + rau, s * eck * (H * zug + rau), c * eck * (B * zug + rau));
        }
        static float Sq(float x) => x * x;
        // Normale des abgerundeten Querschnitts, an den Schnüren und Enden leicht gekippt
        Vector3 N(int i, int j)
        {
            float w = (j % U + .5f) * Mathf.PI * 2 / U, c = Mathf.Cos(w), s = Mathf.Sin(w), kipp = (Dicke(i - 1, j) - Dicke(i + 1, j)) * 2;
            return new Vector3(kipp, s * s * s, c * c * c).normalized;
        }
        float Dicke(int i, int j) { var p = P(Mathf.Clamp(i, 0, A), j); return Mathf.Sqrt(p.y * p.y + p.z * p.z); }
        for (int i = 0; i < A; i++) for (int j = 0; j < U; j++)
        {
            Vector3 a = P(i, j), b = P(i, j + 1), c = P(i + 1, j + 1), d = P(i + 1, j);
            int x = n.Ecke(a, N(i, j)), y = n.Ecke(b, N(i, j + 1)), w = n.Ecke(c, N(i + 1, j + 1)), v = n.Ecke(d, N(i + 1, j));
            if (Vector3.Dot(Vector3.Cross(b - a, d - a), N(i, j) + N(i, j + 1)) >= 0) { n.Dreieck("stroh", x, y, w); n.Dreieck("stroh", x, w, v); }
            else { n.Dreieck("stroh", x, w, y); n.Dreieck("stroh", x, v, w); }
        }
        foreach (int s in new[] { 0, A }) for (int j = 0; j < U; j++)
        {
            Vector3 a = P(s, j), b = P(s, j + 1), m = new(a.x, 0, 0), nn = new(s == 0 ? -1 : 1, 0, 0);
            int x = n.Ecke(m, nn), y = n.Ecke(a, nn), w = n.Ecke(b, nn);
            if (Vector3.Dot(Vector3.Cross(a - m, b - m), nn) >= 0) n.Dreieck("stroh", x, y, w); else n.Dreieck("stroh", x, w, y);
        }
        for (int k = 0; k < 34; k++) // lose Halme
        {
            var p = P(zu.I(0, A + 1), zu.I(0, U));
            var r = new Vector3(zu.Z(-1, 1), p.y * 2.2f + zu.Z(-.3f, .5f), p.z * 2.2f + zu.Z(-.4f, .4f)).normalized * zu.Z(.05f, .13f);
            var q = Vector3.Cross(r, new Vector3(.3f, 1, .2f)).normalized * .005f;
            foreach (int f in new[] { 1, -1 }) n.Dreieck("stroh", n.Ecke(p - q * f, Vector3.up), n.Ecke(p + r, Vector3.up), n.Ecke(p + q * f, Vector3.up));
        }
    }
    /// Luftkissen aus Plane: vier pralle Kammern, unten ausladend, oben ein weißer Streifen
    static void Kissen(Netz n, int nr)
    {
        const int A = 24;
        const float L = KISSEN_LANG / 2, H = 1.12f;
        Vector2[] form = { new(.40f, -.12f), new(.45f, .12f), new(.40f, .38f), new(.34f, .62f), new(.28f, .80f), new(.21f, .98f), new(.10f, H), new(-.10f, H), new(-.21f, .98f), new(-.28f, .80f), new(-.34f, .62f), new(-.40f, .38f), new(-.45f, .12f), new(-.40f, -.12f) };
        Vector3 P(int i, int j)
        {
            float t = i / (float)A, prall = Mathf.Pow(Mathf.Abs(Mathf.Sin(t * 4 * Mathf.PI)), .35f), ende = 1 - .10f * Mathf.Pow(Mathf.Abs(2 * t - 1), 8);
            return new((2 * t - 1) * L, form[j].y * (.955f + .045f * prall) * ende, form[j].x * (.80f + .20f * prall) * ende);
        }
        Vector3 N(int i, int j)
        {
            var l = P(Mathf.Min(i + 1, A), j) - P(Mathf.Max(i - 1, 0), j);
            var u = P(i, Mathf.Min(j + 1, form.Length - 1)) - P(i, Mathf.Max(j - 1, 0));
            var nn = Vector3.Cross(l, u).normalized;
            var weg = new Vector3(0, form[j].y - .4f, form[j].x);
            return Vector3.Dot(nn, weg) < 0 ? -nn : nn;
        }
        string stoff = nr == 0 ? "zelt_blau" : "band_rot";
        for (int j = 0; j < form.Length - 1; j++)
        {
            string m = j is 3 or 9 ? "band_weiss" : stoff;
            for (int i = 0; i < A; i++)
            {
                Vector3 a = P(i, j), b = P(i, j + 1), c = P(i + 1, j + 1), d = P(i + 1, j);
                int x = n.Ecke(a, N(i, j)), y = n.Ecke(b, N(i, j + 1)), w = n.Ecke(c, N(i + 1, j + 1)), v = n.Ecke(d, N(i + 1, j));
                if (Vector3.Dot(Vector3.Cross(b - a, d - a), N(i, j)) >= 0) { n.Dreieck(m, x, y, w); n.Dreieck(m, x, w, v); }
                else { n.Dreieck(m, x, w, y); n.Dreieck(m, x, v, w); }
            }
        }
        foreach (int i in new[] { 0, A }) for (int j = 0; j < form.Length; j++)
        {
            Vector3 nn = new(i == 0 ? -1 : 1, 0, 0), m = new(P(i, 0).x + nn.x * .05f, .45f, 0), a = P(i, j), b = P(i, (j + 1) % form.Length);
            int x = n.Ecke(m, nn), y = n.Ecke(a, nn), w = n.Ecke(b, nn);
            if (Vector3.Dot(Vector3.Cross(a - m, b - m), nn) >= 0) n.Dreieck(stoff, x, y, w); else n.Dreieck(stoff, x, w, y);
        }
    }

    // ---------- Banner und Fangzaun ----------
    /// Werbebanner an Pfosten, an den Geraden in Gruppen von drei bis sieben mit demselben Motiv. Das Tuch wirft Falten und hängt zwischen den Ösen durch
    static void Banner(Transform e)
    {
        var tuch = Sorten("Banner", 8, (n, i) => Tuch(n, i % 4, i / 4));
        foreach (int q in new[] { -1, 1 })
        {
            float s = 6 + (q > 0 ? 0 : 23);
            while (s < T.L - 10)
            {
                int zahl = z.I(3, 8), motiv = z.I(0, 4);
                float ende = s + zahl * BANNER_LANG, ab = BANNER_AB + z.Z(-.2f, .6f);
                if (!Gerade(s - 2, ende + 2)) { s += 5; continue; }
                Reihe(s, ende + .4f, BANNER_LANG + .02f, q, ab, (p, dreh, k) =>
                {
                    if (Mathf.Abs((dreh * Vector3.forward).y) > .30f) return; // am steilen Hang stünde der Zaun quer
                    Stell(tuch[motiv + 4 * z.I(0, 2)], e, p, dreh * Quaternion.Euler(0, q < 0 ? 90 : -90, z.Z(-1.5f, 1.5f)), WEG_GROSS);
                });
                s = ende + z.Z(14, 46);
            }
        }
    }
    /// Vorn (Schrift) zeigt nach +z, also zur Bahn. 3 m breit, 0,85 m hoch
    static void Tuch(Netz n, int motiv, int art)
    {
        const int A = 26, B = 7;
        const float U = .13f, O = .98f, L = BANNER_LANG / 2 - .04f;
        float Tiefe(float x, float y)
        {
            float oben = 1 - y, spannung = Mathf.Abs(Mathf.Sin(x * Mathf.PI * 3)); // drei Felder zwischen den Ösen
            float quer = Bewuchs.Rausch(x * 7 + art * 31 + motiv * 5, y * 1.6f + 3, 630) - .5f, schraeg = Mathf.Sin((x * 9 + y * 2.6f + art * 2) * 2.1f);
            return .085f * quer * (.35f + .65f * oben) + .020f * schraeg * (.4f + .6f * oben) + .045f * spannung * oben * oben * (art == 0 ? 1 : -.7f);
        }
        Vector3 P(int i, int j)
        {
            float x = i / (float)A, y = j / (float)B, durch = .035f * Mathf.Abs(Mathf.Sin(x * Mathf.PI * 3)) * (.4f + .6f * y);
            return new(L - 2 * L * x, Mathf.Lerp(U, O, y) - durch + (y < .01f ? .02f * Mathf.Sin(x * 17 + art) : 0), Tiefe(x, y) + .035f);
        }
        Vector3 N(int i, int j)
        {
            Vector3 l = P(Mathf.Min(i + 1, A), j) - P(Mathf.Max(i - 1, 0), j), h = P(i, Mathf.Min(j + 1, B)) - P(i, Mathf.Max(j - 1, 0));
            var nn = Vector3.Cross(h, l).normalized;
            return nn.z < 0 ? -nn : nn;
        }
        for (int i = 0; i < A; i++) for (int j = 0; j < B; j++) foreach (int k in new[] { 1, -1 })
        {
            int E(int a, int b)
            {
                var nn = N(a, b) * k;
                float u = a / (float)A;
                return n.Ecke(P(a, b) + nn * .003f, nn, new Vector2(k > 0 ? u : 1 - u, 1 - (motiv + 1) * .25f + .25f * b / B));
            }
            int x = E(i, j), y = E(i, j + 1), w = E(i + 1, j + 1), v = E(i + 1, j);
            // x läuft nach links: Unity zeigt Flächen, deren Ecken von vorn gesehen im Uhrzeigersinn stehen
            bool richtig = Vector3.Dot(Vector3.Cross(P(i, j + 1) - P(i, j), P(i + 1, j) - P(i, j)), N(i, j) * k) >= 0;
            if (richtig) { n.Dreieck("banden", x, y, w); n.Dreieck("banden", x, w, v); }
            else { n.Dreieck("banden", x, w, y); n.Dreieck("banden", x, v, w); }
        }
        n.Rohr("traverse", new(L + .02f, -.4f, -.01f), new(L + .02f, 1.08f, -.01f), .02f, -1, 6, true);
        n.Rohr("traverse", new(0, -.4f, -.03f), new(0, 1.02f, -.03f), .017f, -1, 6, true);
        n.Rohr("schwarzmetall", new(L, O - .03f, -.01f), new(-L, O - .03f, -.01f), .004f, -1, 4); // Spannseil
    }
    /// Orangefarbener Fangzaun an Holzpflöcken: weiter außen, dort wo Zuschauer stehen und hinter den großen Sprüngen
    static void Fangzaun(Transform e)
    {
        var feld = Sorten("Fangzaun", 3, Feld);
        foreach (int q in new[] { -1, 1 })
            for (float s = 12 + q * 5; s < T.L - 12;)
            {
                float lang = ZAUN_LANG * z.I(6, 14), ab = ZAUN_AB + z.Z(0, 1.6f);
                if (Bewuchs.Rausch(s * .011f, q * 5 + 60, 613) < ZAUN_SCHWELLE) { s += 12; continue; }
                Reihe(s, s + lang, ZAUN_LANG, q, ab, (p, dreh, k) => Stell(feld[z.I(0, 3)], e, p, dreh * Quaternion.Euler(0, 90, z.Z(-2, 2)), WEG_GROSS));
                s += lang + z.Z(6, 25);
            }
    }
    static void Feld(Netz n, int nr)
    {
        const float L = ZAUN_LANG / 2, H = 1.06f;
        const int A = 14, B = 6;
        var zu = new Zufall(90 + nr);
        n.Push(Matrix4x4.TRS(new(L, 0, 0), Quaternion.Euler(zu.Z(-7, 7), 20, zu.Z(-5, 5)), Vector3.one));
        n.Kasten("zaunholz", new(0, .40f, 0), new(.05f, 1.64f, .045f), .005f);
        n.Pop();
        Vector3 P(float i, float j)
        {
            float x = i / A, y = j / B, durch = (.05f + .05f * nr) * Mathf.Sin(x * Mathf.PI) * (.3f + .7f * y);
            return new(L - 2 * L * x, .06f + (H - .06f) * y - durch, .035f * Mathf.Sin(x * 8 + y * 3 + nr * 2) + .02f);
        }
        // Geschnittenes Netz: breite Querstege, schmale Längsstege. Beide Seiten
        foreach (int k in new[] { 1, -1 })
        {
            Vector3 nn = new(0, 0, k);
            for (int j = 0; j <= B; j++) for (int i = 0; i < A; i += 2) { float b = j == 0 || j == B ? .16f : .10f; n.Flaeche("fangzaun", P(i, j - b), P(i, j + b), P(i + 2, j + b), P(i + 2, j - b), nn); }
            for (int i = 0; i <= A; i++) n.Flaeche("fangzaun", P(i - .10f, 0), P(i - .10f, B), P(i + .10f, B), P(i + .10f, 0), nn);
        }
    }

    // ---------- Startanlage ----------
    /// Balken am Fuß des Gatters, Seitenwände aus Ballen und Banner, Podest des Starters mit Schaltkasten
    static void Startanlage(Transform e)
    {
        const float GATTER = 1.75f; // so weit steht das Gatter vor den Rädern, wie Startgatter.VOR
        float halb = T.Halb(T.Start), s0 = T.Start + GATTER;
        var p = Boden(T.Ort(s0, 0, out float yaw));
        var n = new Netz();
        n.Push(p, yaw * Mathf.Rad2Deg);
        n.Kasten("traverse", new(0, .012f, .07f), new(2 * halb - .3f, .06f, .12f), .01f); // Schwelle, bündig im Boden
        foreach (int q in new[] { -1, 1 })
        {
            n.Kasten("schwarzmetall", new(q * (halb + .02f), .28f, 0), new(.16f, .62f, .30f), .02f); // Lagerbock
            n.Rohr("schwarzmetall", new(q * (halb + .1f), .1f, -.05f), new(q * (halb + 1.7f), .02f, -.9f), .018f, -1, 6);
        }
        // Podest des Starters rechts neben der Bahn
        float px = halb + 2.4f;
        foreach (float x in new[] { -.7f, .7f }) foreach (float y in new[] { -.7f, .7f }) n.Kasten("zaunholz", new(px + x, .55f, -1 + y), new(.09f, 2.1f, .09f), .008f);
        for (int i = 0; i < 8; i++) n.Kasten("holzbank", new(px, .62f, -1.72f + i * .206f), new(1.66f, .04f, .19f), .006f);
        foreach (float h in new[] { 1.1f, 1.58f }) { n.Kasten("zaunholz", new(px, h, -1.72f), new(1.6f, .09f, .03f), .005f); n.Kasten("zaunholz", new(px + .73f, h, -1), new(.03f, .09f, 1.5f), .005f); }
        for (int i = 0; i < 2; i++) n.Kasten("holzbank", new(px, .22f + i * .2f, -2.2f + i * .26f), new(.8f, .05f, .26f), .006f);
        n.Kasten("ocker", new(px - .5f, .95f, -.45f), new(.26f, .34f, .16f), .02f); // Schaltkasten
        n.Pop();
        var m = Fertig(n, "Startanlage", out var stoffe);
        MotocrossBau.Ding("Startanlage", e, m, stoffe);
    }
    /// Unterstand des Streckenpostens: Lattenrost auf dem Hang, Geländer hinten, Sonnenschirm, davor Strohballen. Vorn = +z
    public static void Podest(Netz n, Zufall zu)
    {
        for (int i = 0; i < 9; i++) n.Kasten("zaunholz", new(0, -.02f, -.86f + i * .215f), new(2.1f, .035f, .19f), .005f);
        foreach (float x in new[] { -.95f, 0, .95f }) n.Kasten("zaunholz", new(x, -.34f, 0), new(.09f, .60f, 1.8f), .008f);
        foreach (float x in new[] { -1, 1 }) foreach (float y in new[] { -.88f, .75f }) n.Kasten("zaunholz", new(x, .25f, y), new(.07f, 1.6f, .07f), .006f);
        foreach (float h in new[] { .55f, .98f })
        {
            n.Kasten("zaunholz", new(0, h, -.92f), new(2.1f, .10f, .028f), .005f);
            foreach (float x in new[] { -1.04f, 1.04f }) n.Kasten("zaunholz", new(x, h, -.06f), new(.028f, .10f, 1.8f), .005f);
        }
        n.Rohr("alu", new(.78f, -.2f, -.7f), new(.70f, 2.35f, -.62f), .018f, -1, 7);
        const int R = 8;
        Vector3 S(int i, float r) { float w = i * Mathf.PI * 2 / R; return new(.70f + Mathf.Cos(w) * r, 2.38f - .30f * r * r, -.62f + Mathf.Sin(w) * r); }
        for (int i = 0; i < R; i++) foreach (int k in new[] { 1, -1 })
        {
            string stoff = i % 2 == 0 ? "zelt_ocker" : "band_weiss";
            var nn = (S(i, .7f) + S(i + 1, .7f) - 2 * S(0, 0) + Vector3.up * .9f).normalized * k;
            n.Flaeche(stoff, S(i, .02f), S(i, .62f), S(i + 1, .62f), S(i + 1, .02f), nn);
            n.Flaeche(stoff, S(i, .62f), S(i, 1.15f), S(i + 1, 1.15f), S(i + 1, .62f), nn);
        }
        n.Rohr("band_rot", new(-.82f, .02f, -.68f), new(-.82f, .42f, -.68f), .075f, .07f, 9, true); // Feuerlöscher
        foreach (float x in new[] { -1.16f, 0, 1.14f })
        {
            n.Push(Matrix4x4.TRS(new(x, .20f, 1.42f + zu.Z(-.05f, .08f)), Quaternion.Euler(zu.Z(-4, 4), zu.Z(-7, 7), zu.Z(-4, 4)), Vector3.one));
            Ballen(n, zu.I(0, 4));
            n.Pop();
        }
    }
}
