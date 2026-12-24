using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rallye
{
    /// Baum = Fichte, Fels = loser Brocken, Wand = Felswand-Stück im Hang
    public enum Gewaechs { Baum, Fels, Wand }

    /// Ein Ding in der Landschaft. weit = steht so weit weg, dass immer die einfachste Form reicht
    public struct Ding
    {
        public Gewaechs art;
        public int form;
        public bool weit;
        public Vector3 ort;
        public float yaw, groesse;
        /// Grad nach hinten geneigt (nur Felswände)
        public float lehnt;
    }

    /// Netz als reine Zahlen, damit es auch ohne Unity geprüft werden kann. uv = Meter (quer, längs), uv1 = Kachel der Mischmaske
    public class Flaeche
    {
        public readonly List<Vector3> v = new();
        public readonly List<Vector2> uv = new(), uv1 = new();
        public readonly List<Color32> farbe = new();
        public readonly List<int> t = new();
    }

    /// Was um die Strecke herum liegt: Gelände bis zum Horizont, Bodenarten, Wald, Felsen, Netz der Fahrbahn.
    /// Reiner Rechenkern, bei gleicher Strecke immer gleich. Editor/RallyeBild.cs macht daraus die Szene.
    public class Landschaft
    {
        public const float KACHEL = 1024, WEIT = 3400;
        // Größe einer Gelände-Kachel, so weit reicht die Ferne darum herum
        public readonly Strecke T;
        public readonly int variante;
        public readonly float x0, z0;
        public readonly int kacheln;
        readonly float[] mittel; const float SCHRITT = 60;
        /// Größe der beiden Felswände (hoch, breit), und so weit schaut ihre Vorderseite im Mittel aus dem Hang
        static readonly Vector3[] WAND = { new(10.2f, 10.5f, 5.2f), new(20.2f, 7.2f, 6.6f) };
        const float WAND_VOR = 2.7f;
        /// Bergseite: −1 = Westen, 1 = Osten (wie Strecke.Roh)
        readonly int berg;

        public Landschaft(Strecke T)
        {
            this.T = T; variante = T.variante; berg = variante == 2 ? 1 : -1;
            kacheln = Mathf.CeilToInt((T.Feld.height + 120) / KACHEL);
            x0 = T.Feld.x + T.Feld.width / 2 - KACHEL / 2;
            z0 = T.Feld.y + T.Feld.height / 2 - kacheln * KACHEL / 2;
            // Mittlere Straßenhöhe je Abschnitt in Nord-Süd-Richtung: daran hängt die Ferne
            int n = Mathf.CeilToInt(T.Feld.height / SCHRITT) + 1;
            var summe = new float[n];
            var zahl = new float[n];
            foreach (var p in T.pts) for (int i = 0; i < n; i++)
            {
                float d = (T.Feld.y + i * SCHRITT - p.z) / 160, w = Mathf.Exp(-d * d) + 1e-9f;
                summe[i] += p.y * w;
                zahl[i] += w;
            }
            mittel = new float[n]; for (int i = 0; i < n; i++) mittel[i] = summe[i] / zahl[i];
        }
        float Mittel(float z)
        {
            float q = Mathf.Clamp((z - T.Feld.y) / SCHRITT, 0, mittel.Length - 1.001f);
            int i = (int)q;
            return Mathf.Lerp(mittel[i], mittel[i + 1], q - i);
        }

        // ---------- Höhe ----------
        static float Weich(float a, float b, float x) => Strecke.Weich(a, b, x);
        static float Rausch(float x, float z, int s) => Strecke.Rausch(x, z, s);
        /// Scharfe Grate: gefaltetes Rauschen, 0 … 1
        static float Grat(float x, float z, int s, int oktaven)
        {
            float v = 0, a = .5f, w = 1; for (int i = 0; i < oktaven; i++)
            {
                float n = 1 - Mathf.Abs(Rausch(x, z, s + i) * 2 - 1);
                n *= n * w;
                w = Mathf.Clamp01(n * 1.7f);
                v += n * a;
                a *= .5f;
                float t = x * 1.62f + z * 1.21f + 17;
                z = z * 1.62f - x * 1.21f + 9;
                x = t;
                // jede Stufe gedreht, sonst sieht man das Gitter
            }
            return v;
        }
        /// Kappt einzelne Nadeln, die Grate bleiben scharf
        static float Spitz(float g) => g < .55f ? g : .55f + .30f * (1 - Mathf.Exp((.55f - g) / .30f));
        /// Geländehöhe überall: auf dem Feld der Strecke deren Berg, dahinter Kamm, Tal und Gegenberge
        public float Hoch(float x, float z)
        {
            const float INNEN = 12;
            float ax = T.Feld.x + INNEN, bx = ax + T.Feld.width - 2 * INNEN, az = T.Feld.y + INNEN, bz = az + T.Feld.height - 2 * INNEN;
            float cx = Mathf.Clamp(x, ax, bx), cz = Mathf.Clamp(z, az, bz), dx = x - cx, dz = z - cz, e = Mathf.Sqrt(dx * dx + dz * dz);
            if (e <= 0) return T.Hoch(x, z);
            float rand = T.Hoch(cx, cz), u = dx * berg, laengs = Mathf.Abs(dz), grund = Mathf.Lerp(rand,
                Mittel(cz) + (variante == 2 ? 12 : 30) * Mathf.Sign(u) * (dx == 0 ? 0 : 1), Weich(0, 420, e));
            float hoch = variante switch { 0 => 460, 1 => 620, _ => 210 }, tief = variante switch { 0 => 130, 1 => 210, _ => 260 };
            if (u > 0) grund += hoch * (1 - Mathf.Exp(-u / 900)); // hinauf zum Kamm
            if (u < 0) grund += -tief * (1 - Mathf.Exp(u / 380)) + (variante == 2 ? 420 : 560) * Weich(700, 2500, -u);
            // hinab ins Tal, drüben wieder hinauf
            grund += (variante == 2 ? 90 : 190) * Weich(150, 1900, laengs);
            float wx = x + (Rausch(x / 420, z / 420, 70) - .5f) * 190, wz = z + (Rausch(x / 420, z / 420, 71) - .5f) * 190;
            float stark = Weich(0, 260, e) * 55 + Weich(200, 1700, e) * (variante == 2 ? 330 : 400);
            return grund + stark * (Spitz(Grat(wx / 980, wz / 980, 40, 6)) - .30f) * 1.35f + Weich(0, 80, e) * 12 * (Rausch(x * .021f, z * .021f, 44) - .5f);
        }
        public Vector3 Normale(float x, float z, float d = 1.5f) => new Vector3(Hoch(x - d, z) - Hoch(x + d, z), 2 * d, Hoch(x, z - d) - Hoch(x, z + d)).normalized;

        // ---------- Bodenarten ----------
        /// Waldgrenze in Metern über dem Start; darüber nur noch einzelne Bäume
        float Waldgrenze => variante switch { 0 => 330, 1 => 270, _ => 60 };
        /// 0 = offen, 1 = dichter Wald
        public float Wald(float x, float z, float y)
        {
            float n = Rausch(x * .0095f, z * .0095f, 3) * .62f + Rausch(x * .034f, z * .034f, 4) * .38f, dicht = variante switch { 0 => .10f, 1 => .0f, _ => -.03f };
            return Weich(.44f, .60f, n + dicht) * (1 - Weich(Waldgrenze - 70, Waldgrenze + 40, y + (n - .5f) * 160));
        }
        /// Anteile der vier Geländeschichten: r Wiese (Schnee: Neuschnee), g Fels, b Waldboden (Schnee: harter Schnee), a Schotterrand
        public Color Boden(float x, float z, float y, Vector3 n)
        {
            float fein = Rausch(x * .31f, z * .31f, 21), grob = Rausch(x * .06f, z * .06f, 22), steil = 1 - n.y, d = T.Abstand(x, z), W = T.pts[0].breite / 2;
            float fels = Weich(.20f, .36f, steil + (fein - .5f) * .16f + (grob - .5f) * .12f) * (variante == 2 ? .85f : 1);
            float rand = d > W + 9 ? 0 : 1 - Weich(W + 1.5f + 2.4f * grob, W + 2.8f + 4 * grob, d + (fein - .5f) * 1.4f);
            if (variante == 1) fels = Mathf.Max(fels, .75f * Weich(.56f, .68f, grob * .6f + fein * .4f));
            float wald = Wald(x, z, y) * (variante == 2 ? .7f : 1);
            wald = Weich(.25f, .75f, wald + (fein - .5f) * .5f);
            if (variante != 2) wald *= Mathf.Lerp(.25f, 1, Weich(W + 7, W + 24, d + (grob - .5f) * 18)); // am Straßenrand fällt Licht ein: dort wächst Gras
            fels *= 1 - rand * .8f;
            float rest = 1 - fels, a = rest * rand, b = (rest - a) * wald;
            return new Color(rest - a - b, fels, b, a);
        }

        // ---------- Fahrbahn ----------
        /// Querlage der Netzspalten, Anteil zählt ab dem Fahrbahnrand (r) oder ab der Mitte (m)
        static readonly (float ab, bool rand)[] SPALTEN = { (0, false), (.38f, false), (.72f, false), (1.0f, false), (1.35f, false), (1.9f, false), (-.75f, true),
            (-.2f, true), (.15f, true), (.55f, true), (1.1f, true), (1.9f, true), (2.9f, true) };
        public const float HUB = .035f, SENKE = .16f;
        // Fahrbahn liegt über, das Gelände unter der gerechneten Höhe
        /// Netz von Meter von bis bis. Farbe r = festgefahrene Spur, g = Rand
        public Flaeche Fahrbahn(int von, int bis)
        {
            var f = new Flaeche();
            int k = SPALTEN.Length, breit = 2 * k - 1;
            for (int s = von; s <= bis; s++)
            {
                var p = T.Bei(s);
                float W = p.breite / 2, zug = Mathf.Clamp(p.k * 26, -.9f, .9f) + .35f * Mathf.Sin(s * .031f) * Mathf.Sin(s * .012f + 1);
                // Ideallinie zieht nach innen
                for (int j = 0; j < breit; j++)
                {
                    int i = Mathf.Abs(j - k + 1);
                    int seite = j < k - 1 ? -1 : 1;
                    var (ab, rand) = SPALTEN[i];
                    float a = rand ? W + ab : ab, q = a * seite, x = p.x + Mathf.Cos(p.yaw) * q, z = p.z - Mathf.Sin(p.yaw) * q;
                    float e = a - W, d = Mathf.Abs(Mathf.Abs(q - zug) - .78f), spur = Mathf.Exp(-d * d / .16f) * (1 - Weich(-.6f, .1f, e)), wilder = Rausch(s * .11f, q * .6f, 31);
                    float y = T.Hoch(x, z) + HUB;
                    if (variante != 1) y += (variante == 0 ? .022f : .03f) * (Weich(.2f, .7f, d) - .5f) * (1 - Weich(0, 1, e)) * (.5f + wilder);
                    if (i == k - 1) y -= HUB + .22f;
                    else if (i == k - 2) y -= .02f;
                    f.v.Add(new Vector3(x, y, z));
                    f.uv.Add(new Vector2(q, s));
                    f.uv1.Add(new Vector2(q / 7 + .37f, s / 7f));
                    f.farbe.Add(new Color(spur * (.55f + .6f * wilder), Weich(-.25f, variante == 1 ? .35f : 1.3f, e + (wilder - .5f) * (variante == 1 ? .25f : .9f)), 0, 1));
                }
                if (s == von) continue;
                int o = (s - von) * breit;
                for (int j = 0; j < breit - 1; j++)
                {
                    int a = o - breit + j, b = o + j;
                    f.t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            }
            return f;
        }

        // ---------- Ferne ----------
        /// Grobes Netz bis zum Horizont mit Loch für die Gelände-Kacheln; Farbe und Form kommen aus Bildern (Hell, Oben)
        public float FernX0 => x0 - WEIT;
        public float FernZ0 => z0 - WEIT;
        public float FernB => KACHEL + 2 * WEIT;
        public float FernL => kacheln * KACHEL + 2 * WEIT;
        public const float RASTER = 34;
        public Flaeche Ferne(int teilX, int teilZ, int teile)
        {
            int nx = Mathf.CeilToInt(FernB / RASTER / teile), nz = Mathf.CeilToInt(FernL / RASTER / teile);
            float gx = FernB / (nx * teile), gz = FernL / (nz * teile);
            var f = new Flaeche();
            float ax = FernX0 + teilX * nx * gx, az = FernZ0 + teilZ * nz * gz;
            float U = 34, x1 = x0 + KACHEL, z1 = z0 + kacheln * KACHEL;
            var hier = new bool[(nx + 1) * (nz + 1)];
            for (int j = 0; j <= nz; j++) for (int i = 0; i <= nx; i++)
            {
                float x = ax + i * gx, z = az + j * gz, innen = Mathf.Min(Mathf.Min(x - x0, x1 - x), Mathf.Min(z - z0, z1 - z));
                hier[j * (nx + 1) + i] = innen < U + 6;
                f.v.Add(new Vector3(x, Hoch(x, z) - 7 * Weich(-60, 0, innen) - 14 * Weich(0, U, innen), z));
                f.uv.Add(new Vector2((x - FernX0) / FernB, (z - FernZ0) / FernL));
                f.uv1.Add(new Vector2(x / 40, z / 40));
                f.farbe.Add(new Color32(255, 255, 255, 255));
            }
            for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++)
            {
                int a = j * (nx + 1) + i, b = a + nx + 1;
                if (hier[a] || hier[a + 1] || hier[b] || hier[b + 1]) f.t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }
            return f;
        }
        /// Farbe der Ferne (lineare Werte): Wald, Wiese, Fels, Schnee nach Höhe und Steilheit
        public Color Fernfarbe(float x, float z, float y, Vector3 n)
        {
            float fleck = Rausch(x / 150, z / 150, 91), fein = Rausch(x / 31, z / 31, 92), krone = Rausch(x / 7.5f, z / 7.5f, 93), steil = 1 - n.y;
            bool schnee = variante == 2;
            float grenze = Waldgrenze + (fleck - .5f) * 190 + (fein - .5f) * 70, wald = Mathf.Max(Wald(x, z, y), .82f * (1 - Weich(grenze - 30, grenze + 30,
                y))) * (1 - Weich(.42f, .58f, steil));
            wald = Weich(.35f, .65f, wald + (krone - .5f) * .5f);
            float fels = Weich(.24f, .42f, steil + (fein - .5f) * .22f + .25f * Weich(grenze + 60, grenze + 260, y));
            var wiese = Color.Lerp(new Color(.13f, .145f, .055f), new Color(.20f, .18f, .085f), fleck);
            if (schnee) wiese = new Color(.80f, .83f, .88f);
            var stein = (variante == 1 ? new Color(.30f, .275f, .235f) : new Color(.215f, .20f, .18f)) * (.65f + .7f * fein);
            var baum = (schnee ? new Color(.17f, .20f, .20f) : new Color(.030f, .046f, .021f)) * (.45f + 1.1f * krone);
            var c = Color.Lerp(Color.Lerp(wiese, stein, fels), baum, wald);
            float weiss = schnee ? .55f * (1 - Weich(.30f, .55f, steil)) * fels : Weich(480, 620, y + (fleck - .5f) * 260) * (1 - Weich(.26f, .44f, steil)) * .9f;
            c = Color.Lerp(c, new Color(.78f, .81f, .87f), weiss * (1 - wald));
            c.a = 1;
            return c;
        }

        // ---------- Was wächst und liegt ----------
        static float Zahl(int x, int z, int s) { unchecked
        {
        uint h = (uint)x * 374761393u + (uint)z * 668265263u + (uint)s * 2246822519u;
        h = (h ^ (h >> 13)) * 1274126177u;
        h = (h ^ (h >> 16)) * 2654435769u;
        return (h ^ (h >> 15)) / 4294967296f;
        }
        }
        public List<Ding> Bepflanzen()
        {
            var o = new List<Ding>(); float W = T.pts[0].breite / 2; int nr = 0;
            // Woran das Fahrwerk anstößt, steht genau dort und ist genau so dick
            foreach (var h in T.Hindernisse)
            {
                bool baum = h.art == "baum"; float q = Zahl(nr, 1, 5); nr++;
                o.Add(new Ding { art = baum ? Gewaechs.Baum : Gewaechs.Fels, form = (int)(q * 97), ort = new Vector3(h.x, h.y, h.z), yaw = Zahl(nr, 2, 5) * 360,
                    groesse = baum ? h.r / .30f : h.r / 1.05f });
            }
            void Streue(int saat, float weite, float von, float bis, Func<float, float, float, float, Vector3, int, int, Ding?> was)
            {
                int nx = (int)(KACHEL / weite), nz = (int)(kacheln * KACHEL / weite);
                for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++)
                {
                    float x = x0 + (i + .1f + .8f * Zahl(i, j, saat)) * weite, z = z0 + (j + .1f + .8f * Zahl(i, j, saat + 1)) * weite, d = T.Abstand(x, z);
                    if (d < W + von || d > W + bis) continue;
                    float y = Hoch(x, z);
                    if (!(was(x, z, y, d - W, Normale(x, z), i, j) is { } p)) continue;
                    p.ort = new Vector3(x, y, z);
                    p.yaw = Zahl(i, j, saat + 2) * 360;
                    o.Add(p);
                }
            }
            // Wald: nah dicht mit echten Bäumen, dahinter dünner und einfach
            Streue(100, 5.6f, 15.5f, 62, (x, z, y, d, n, i, j) =>
            {
                float w = Wald(x, z, y), q = Zahl(i, j, 104);
                if (n.y < .70f || q > w * .60f + (variante == 0 ? .035f : .018f)) return null;
                return new Ding { art = Gewaechs.Baum, form = w > .5f && d > 20 ? (q * 7 % 1 < .7f ? 0 : 1) : 2 + (int)(Zahl(i, j, 105) * 2),
                    groesse = (variante == 2 ? .62f : .75f) + .45f * Zahl(i, j, 106) };
            });
            Streue(110, 10.5f, 62, 300, (x, z, y, d, n, i, j) =>
            {
                float w = Wald(x, z, y), q = Zahl(i, j, 114);
                if (n.y < .66f || q > w * .78f + .02f) return null;
                return new Ding { art = Gewaechs.Baum, form = q < w * .5f ? 0 : 1, weit = true, groesse = (variante == 2 ? .7f : .85f) + .5f * Zahl(i, j, 116) };
            });
            // Felsbrocken im Hang; am Rand nur kleine, die nicht im Weg sind
            Streue(120, 8, 6, 75, (x, z, y, d, n, i, j) =>
            {
                float k = Zahl(i, j, 124), p = .03f + .30f * Weich(.10f, .30f, 1 - n.y) + (variante == 1 ? .10f : 0);
                if (Zahl(i, j, 125) > p) return null;
                return new Ding { art = Gewaechs.Fels, form = (int)(Zahl(i, j, 126) * 97), groesse = d < 14 ? .16f + .22f * k : .35f + 1.5f * k * k };
            });
            // Felswände: dort, wo der Hang neben der Straße steil hinaufgeht. Gescannte Wände liegen im Hang an, nur ihre Vorderseite schaut heraus
            foreach (int seite in new[] { -1, 1 }) for (float s = T.Start - 10; s < T.L - 20; s += 2)
            {
                var p = T.Bei(s);
                if (Mathf.Abs(p.k) > .03f && Mathf.Sign(p.k) == seite) continue;
                float C(float q) => Hoch(p.x + Mathf.Cos(p.yaw) * q * seite, p.z - Mathf.Sin(p.yaw) * q * seite);
                float steigt = C(W + 11) - p.y, dicht = variante == 1 ? 3.2f : variante == 0 ? 5 : 4.6f;
                if (steigt < dicht) continue;
                int a = (int)s, form = Zahl(a, seite, 131) < .62f ? 0 : 1;
                var mass = WAND[form];
                float g = Mathf.Clamp(steigt * 1.25f / mass.y, .55f, 1.2f) * (.9f + .25f * Zahl(a, seite, 133)), quer = W + 8.5f, x = p.x + Mathf.Cos(p.yaw) * quer * seite, z = p.z - Mathf.Sin(p.yaw) * quer * seite;
                var n = Normale(x, z, 3);
                if (T.Abstand(x, z) < W + 7 || n.y > .84f) continue;
                // Mitte der Wand ein Stück unter dem Hang, weniger geneigt als er: So steckt die offene Unterkante tief drin
                float lehnt = Mathf.Asin(Mathf.Clamp01(n.y)) * Mathf.Rad2Deg * .5f, yaw = Mathf.Atan2(n.x, n.z) * Mathf.Rad2Deg + (Zahl(a, seite, 132) - .5f) * 24;
                var auf = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(-lehnt, 0, 0) * Vector3.up;
                var mitte = new Vector3(x, Hoch(x, z), z) - n * (mass.z * .5f - WAND_VOR) * g;
                o.Add(new Ding { art = Gewaechs.Wand, form = form, ort = mitte - auf * mass.y * .78f * g, yaw = yaw, lehnt = lehnt, groesse = g });
                s += mass.x * g * (.62f + .5f * Zahl(a, seite, 134));
            }
            return o;
        }
    }
}
