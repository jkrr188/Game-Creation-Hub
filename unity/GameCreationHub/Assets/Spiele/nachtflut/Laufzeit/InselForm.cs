using System.Collections.Generic;
using UnityEngine;

namespace Nachtflut
{
    /// Form der Funkinsel als reine Rechnung: Höhe, Küste, Wege, Untergrund und wo was steht. Bau, Gras und Spiel fragen dieselben Zahlen.
    /// Um Mast, Schuppen und Leuchtfeuer ist der Boden eben auf 0; nach Süden fällt der Strand ins Wasser, im Norden steigt ein Felskopf an.
    public static class InselForm
    {
        /// Wasserspiegel und Grund weit draußen
        public const float MEER = -.55f, GRUND = -4.5f;
        /// Lage wie in Daten/nachtflut/insel.json (InselBau vergleicht): x, z, yaw. +Z des Schuppens zeigt zum Mast
        public static readonly Vector3[] SCHUPPEN = { new(-4.263f, 21.583f, 168.827f), new(20.823f, -7.1f, -71.173f), new(-16.56f, -14.483f, 48.827f) };
        public static readonly Vector2 FEUER = new(0, -29), STEG = new(-1.95f, -34), START = new(0, -7);

        // ---------- Rauschen ----------
        static uint Misch(int x, int z, int s) { unchecked { uint h = (uint)x * 374761393u + (uint)z * 668265263u + (uint)s * 2246822519u; h = (h ^ (h >> 13)) * 1274126177u; return h ^ (h >> 16); } }
        public static float Zahl(int x, int z, int s) => (Misch(x, z, s) & 0xffffff) / 16777216f;
        public static float Weich(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }
        static int Ab(float x) => x >= 0 ? (int)x : (int)x - 1;
        public static float Rausch(float x, float z, int s)
        {
            int i = Ab(x), j = Ab(z);
            float a = x - i, b = z - j;
            a = a * a * (3 - 2 * a);
            b = b * b * (3 - 2 * b);
            return Mathf.Lerp(Mathf.Lerp(Zahl(i, j, s), Zahl(i + 1, j, s), a), Mathf.Lerp(Zahl(i, j + 1, s), Zahl(i + 1, j + 1, s), a), b);
        }
        static float Rau(float x, float z, int s) => Rausch(x, z, s) * .6f + Rausch(x * 2.1f, z * 2.1f, s + 1) * .27f + Rausch(x * 4.3f, z * 4.3f, s + 2) * .13f;

        // ---------- Küste und Höhe ----------
        /// Abstand der Klippenkante von der Mitte in Richtung (x, z)
        public static float Rand(float x, float z)
        {
            float r = Mathf.Max(.01f, Mathf.Sqrt(x * x + z * z)), a = x / r, b = z / r;
            return (1 - .11f * Bucht(x, z)) * (40.5f + (Rausch(a * 2.2f + 9, b * 2.2f + 9, 3) - .5f) * 7 + (Rausch(a * 7 + 20, b * 7 + 20, 4) - .5f) * 3 + 2 * Mathf.Max(0, b));
        }
        /// 1 = Sandstrand im Süden
        public static float Strand(float x, float z)
        {
            float r = Mathf.Max(.01f, Mathf.Sqrt(x * x + z * z));
            return Weich(.74f, .90f, -z / r + (Rausch(x * .15f, z * .15f, 6) - .5f) * .06f) * Weich(20, 27, r);
        }
        /// 1 = Blick frei aufs Meer: eine Bucht im Nordosten (vom Start aus zu sehen), dazu Lücken im Westen und Osten
        public static float Bucht(float x, float z)
        {
            float a = Mathf.Atan2(x, z) * Mathf.Rad2Deg, b = 0;
            foreach (var (mitte, halb) in BUCHTEN) b = Mathf.Max(b, Weich(halb + 5, halb - 5, Mathf.Abs(Mathf.DeltaAngle(a, mitte))));
            return b;
        }
        static readonly (float, float)[] BUCHTEN = { (30, 23), (-84, 14), (100, 11) };
        public static float Hoehe(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z), nord = Weich(-.15f, .85f, z / Mathf.Max(r, .01f));
            // Eben, wo gespielt wird
            float eben = Weich(5, 10, r);
            foreach (var s in SCHUPPEN) eben *= Weich(4, 8, Mathf.Sqrt((x - s.x) * (x - s.x) + (z - s.y) * (z - s.y)));
            eben *= Weich(4, 8, Mathf.Sqrt((x - FEUER.x) * (x - FEUER.x) + (z - FEUER.y) * (z - FEUER.y)));
            float h = (Rau(x * .09f, z * .09f, 11) - .5f) * .75f * eben;
            h -= .05f * Weich(1.0f, .25f, WegAbstand(x, z));
            // Rand: im Norden Felskopf, sonst flacher Buckel mit Steinen
            h += Weich(29.5f, 42, r) * (1 - .92f * Bucht(x, z)) * (.6f + 3.8f * nord * nord) * (.7f + .6f * Rau(x * .16f, z * .16f, 15));
            float st = Strand(x, z);
            if (st > 0)
            {   // Strand: erst sanft, unter Wasser steiler
                float d = -z - 30.2f, sand = d <= 0 ? 0 : -(d * .26f + d * d * .022f);
                h = Mathf.Lerp(h, Mathf.Max(GRUND, sand + (Rausch(x * .4f, z * .4f, 17) - .5f) * .06f), st);
            }
            float bucht = Bucht(x, z) * Weich(23, 37, r);
            if (bucht > 0) h = Mathf.Lerp(h, -.38f + (Rausch(x * .4f, z * .4f, 17) - .5f) * .1f, bucht); // läuft flach zum Wasser aus
            float weg = r - Rand(x, z);
            if (weg > -.6f)
            {   // Klippe: zerfurcht, unten Geröllfuß
                float furche = Rau(x * .35f, z * .35f, 21), k = Weich(-.6f, 2.8f + 1.4f * furche, weg);
                float fuss = MEER - .4f + .9f * furche - Weich(3, 13, weg) * 3.6f;
                h = Mathf.Lerp(h, Mathf.Lerp(fuss, Mathf.Min(h, fuss), st), k);
                // Bänke und Rippen im Fels, nur in der Wand selbst
                float wand = 4 * k * (1 - k) * (1 - st);
                h += wand * ((Rau(x * .8f, z * .8f, 23) - .5f) * 2.2f + .28f * Mathf.Sin(h * 6 + 3 * furche));
            }
            return Mathf.Max(h, GRUND);
        }
        public static Vector3 Normale(float x, float z)
        {
            const float E = .3f;
            return new Vector3(Hoehe(x - E, z) - Hoehe(x + E, z), 2 * E, Hoehe(x, z - E) - Hoehe(x, z + E)).normalized;
        }
        /// Bis zum Knie ins Wasser, nicht über die Klippe
        public static bool Begehbar(float x, float z) => Hoehe(x, z) > MEER - .45f && Mathf.Sqrt(x * x + z * z) < Rand(x, z) - .9f;
        /// Wo Spieler und Infizierte aufgehalten werden, von der Mitte in Richtung winkel (Grad, 0 = Nord, 90 = Ost)
        public static float Grenze(float winkel)
        {
            float a = Mathf.Sin(winkel * Mathf.Deg2Rad), b = Mathf.Cos(winkel * Mathf.Deg2Rad), r = 29;
            while (r < 46 && Begehbar(a * r, b * r)) r += .25f;
            return r - .25f;
        }

        // ---------- Wege ----------
        static Vector2[][] wege;
        static Vector2[][] Wege
        {
            get
            {
                if (wege != null) return wege;
                var l = new List<Vector2[]>();
                void Weg(Vector2 a, Vector2 b, float bogen)
                {
                    var p = new Vector2[13];
                    float dx = b.x - a.x, dz = b.y - a.y;
                    for (int i = 0; i < 13; i++)
                    {
                        float t = i / 12f, q = Mathf.Sin(t * Mathf.PI) * bogen + (Zahl(i, l.Count, 31) - .5f) * .5f * Mathf.Sin(t * Mathf.PI);
                        p[i] = new Vector2(a.x + dx * t - dz * q * .1f, a.y + dz * t + dx * q * .1f);
                    }
                    l.Add(p);
                }
                foreach (var s in SCHUPPEN)
                {   // endet vor der offenen Seite
                    float w = s.z * Mathf.Deg2Rad;
                    Weg(new Vector2(0, -1.5f), new Vector2(s.x + Mathf.Sin(w) * 2.4f, s.y + Mathf.Cos(w) * 2.4f), l.Count == 1 ? -1.1f : 1);
                }
                Weg(new Vector2(0, -1.5f), new Vector2(0, -26.5f), .7f);
                Weg(new Vector2(0, -26.5f), new Vector2(STEG.x, -31), -.4f);
                return wege = l.ToArray();
            }
        }
        /// Meter bis zur Mitte des nächsten Trampelpfads
        public static float WegAbstand(float x, float z)
        {
            float best = 1e9f;
            foreach (var p in Wege) for (int i = 0; i + 1 < p.Length; i++)
            {
                float ax = p[i].x, az = p[i].y, dx = p[i + 1].x - ax, dz = p[i + 1].y - az, t = Mathf.Clamp01(((x - ax) * dx + (z - az) * dz) / (dx * dx + dz * dz));
                float ex = x - ax - dx * t, ez = z - az - dz * t, d = ex * ex + ez * ez;
                if (d < best) best = d;
            }
            return Mathf.Sqrt(best);
        }

        /// Anteile der Schichten: x Erde (Wege, Hof), y Sand, z Fels; Rest Gras
        public static Vector3 Grund(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z), n = Rau(x * .5f, z * .5f, 41), h = Hoehe(x, z), steil = 1 - Normale(x, z).y;
            float hof = Weich(4.6f, 2.2f, r + n * 2);
            foreach (var s in SCHUPPEN) hof = Mathf.Max(hof, Weich(4.4f, 2.4f, Mathf.Sqrt((x - s.x) * (x - s.x) + (z - s.y) * (z - s.y)) + n * 1.6f));
            float erde = Mathf.Max(hof, Weich(1.25f, .45f, WegAbstand(x, z) + (n - .5f) * .9f));
            float sand = Mathf.Max(Mathf.Max(Strand(x, z) * Weich(26, 30, -z + (n - .5f) * 5), Bucht(x, z) * Weich(31, 34, r + (n - .5f) * 5)), Weich(MEER + .25f, MEER - .15f, h));
            float fels = Mathf.Max(Weich(.16f, .34f, steil + (n - .5f) * .14f), Weich(-1.8f, .4f, r - Rand(x, z) + (n - .5f) * 3) * (1 - Strand(x, z)));
            fels = Mathf.Max(fels, Weich(.66f, .80f, Rau(x * .22f, z * .22f, 45)) * Weich(24, 31, r) * .9f) * (1 - .85f * Mathf.Max(Strand(x, z), Bucht(x, z)));
            sand *= 1 - fels;
            erde *= (1 - fels) * (1 - sand * .85f);
            return new Vector3(erde, sand, fels);
        }
        /// Wie dicht das Gras steht, 0…1
        public static float Gras(float x, float z)
        {
            var g = Grund(x, z);
            float frei = 1 - Mathf.Clamp01(g.x * 1.6f + g.y * 1.15f + g.z * 1.3f);
            return Hoehe(x, z) < MEER + .3f ? 0 : frei * Weich(.22f, .55f, Rau(x * .16f, z * .16f, 51) + .12f);
        }

        // ---------- Was wo steht ----------
        public enum Art { Fichte, Fels, Stumpf, Stamm, Farn, Kiste, Fass, Laterne, Zaun, Fichtenwald, Kiefer, Laubbaum, Jungfichte, Busch }
        public struct Ding { public Art art; public int form; public float x, y, z, yaw, groesse; }

        /// baeume: x, z, Größe aus insel.json (leer = eigener Kranz)
        public static List<Ding> Plan(IList<Vector3> baeume)
        {
            var l = new List<Ding>();
            void Hin(Art a, float x, float z, float yaw, float g, int form = 0, float tief = 0) => l.Add(new Ding { art = a, form = form, x = x, z = z, y = Hoehe(x, z) - tief, yaw = yaw, groesse = g });
            float Q(int i, int s) => Zahl(i, 77, s);
            bool Platz(float x, float z, float weit)
            {
                foreach (var d in l) if ((d.x - x) * (d.x - x) + (d.z - z) * (d.z - z) < weit * weit) return false;
                foreach (var s in SCHUPPEN) if ((x - s.x) * (x - s.x) + (z - s.y) * (z - s.y) < 22) return false;
                return true;
            }
            if (baeume == null || baeume.Count == 0)
            {
                var b = new List<Vector3>();
                for (int i = 0; i < 34; i++)
                {
                    float w = i * 2 * Mathf.PI / 34 + Q(i, 1) * .1f, r = 32 + 4 * Q(i, 2), x = Mathf.Sin(w) * r, z = Mathf.Cos(w) * r;
                    if (Mathf.Abs(x) >= 5 || z > 0) b.Add(new Vector3(x, z, .7f + .8f * Q(i, 3)));
                }
                baeume = b;
            }
            // Gruppen aus vier Arten: Fichten im Norden, Kiefern an der Kante, dazwischen Laubbäume, dazu Jungwuchs
            void Baum(float x, float z, int nr, float g)
            {
                float feld = Rausch(x * .11f + 40, z * .11f + 40, 81) + (Q(nr, 82) - .5f) * .35f;
                Hin(feld < .36f ? Art.Kiefer : feld < .60f ? Art.Fichtenwald : feld < .74f ? Art.Laubbaum : Art.Fichte, x, z, Q(nr, 83) * 360, g * (.82f + .4f * Q(nr, 84)), (int)(Q(nr, 85) * 60), .12f);
            }
            int n = 0;
            foreach (var b in baeume)
            {
                n++;
                if (Hoehe(b.x, b.y) < MEER + .5f) continue; // nicht im Wasser
                if (Bucht(b.x, b.y) > .4f) continue;
                Baum(b.x, b.y, n, .8f + b.z * .22f);
            }
            // Dahinter und dazwischen im Norden dichter: Der Felskopf trägt einen kleinen Wald
            for (int i = 0; i < 460; i++)
            {
                float w = Q(i, 5) * 2 * Mathf.PI, r = 30.5f + 10 * Q(i, 6), x = Mathf.Sin(w) * r, z = Mathf.Cos(w) * r;
                if (r > Rand(x, z) - 1.4f || Strand(x, z) > .05f || Bucht(x, z) > .35f || Rausch(x * .16f, z * .16f, 86) < .60f - .34f * Weich(-.3f, .7f, z / r) || Hoehe(x, z) < MEER + .5f) continue;
                if (!Platz(x, z, 1.9f)) continue;
                Baum(x, z, i + 500, .86f);
            }
            // Unterholz: Jungfichten und Büsche dicht bei den Bäumen, davor ein lockerer Saum
            for (int i = 0; i < 520; i++)
            {
                float w = Q(i, 87) * 2 * Mathf.PI, r = 28.5f + 11.5f * Q(i, 88), x = Mathf.Sin(w) * r, z = Mathf.Cos(w) * r;
                if (r > Rand(x, z) - 1 || Strand(x, z) > .05f || Bucht(x, z) > .5f || WegAbstand(x, z) < 2.5f || Hoehe(x, z) < MEER + .4f) continue;
                bool amBaum = !Platz(x, z, 3.4f);
                if (!Platz(x, z, 1.05f) || Q(i, 89) > (amBaum ? .75f : .12f)) continue;
                Hin(Q(i, 90) < .4f ? Art.Jungfichte : Art.Busch, x, z, Q(i, 91) * 360, .55f + .5f * Q(i, 92), (int)(Q(i, 93) * 60), .06f);
            }
            // Felsen: Kranz an der Kante, Brocken im Wasser, einzelne im Gras
            for (int i = 0; i < 130; i++)
            {
                float w = i * 2 * Mathf.PI / 130 + Q(i, 11) * .05f, a = Mathf.Sin(w), c = Mathf.Cos(w), rand = Rand(a * 40, c * 40);
                if (Strand(a * 34, c * 34) > .35f && Q(i, 12) > .22f) continue;
                float k = Q(i, 13), r = rand + (k < .4f ? -1.2f + 1.4f * Q(i, 14) : 1 + 5.5f * Q(i, 14)), g = k < .4f ? .5f + .9f * Q(i, 15) : 1 + 1.7f * Q(i, 15) * Q(i, 16);
                if (Bucht(a, c) > .4f) g *= .45f;
                Hin(Art.Fels, a * r, c * r, Q(i, 17) * 360, g, i, .45f * g);
            }
            for (int i = 0; i < 26; i++)
            {
                float w = Q(i, 21) * 2 * Mathf.PI, r = 12 + 18 * Q(i, 22), x = Mathf.Sin(w) * r, z = Mathf.Cos(w) * r;
                if (Frei(x, z, 2.4f)) Hin(Art.Fels, x, z, Q(i, 23) * 360, .3f + .5f * Q(i, 24) * Q(i, 24), i * 3, .1f);
            }
            for (int i = 0; i < 70; i++)
            {
                float w = Q(i, 31) * 2 * Mathf.PI, r = 24 + 14 * Q(i, 32), x = Mathf.Sin(w) * r, z = Mathf.Cos(w) * r;
                if (Frei(x, z, 1.4f) && Gras(x, z) > .1f) Hin(Art.Farn, x, z, Q(i, 33) * 360, .9f + .7f * Q(i, 34), i);
            }
            foreach (var (x, z, yaw, art) in new[] { (12.5f, 15.5f, 40f, Art.Stamm), (-24f, 3.5f, 110f, Art.Stamm), (9.5f, -20f, 0f, Art.Stumpf), (-12f, 13.5f, 80f, Art.Stumpf), (25.5f, 8f, 20f, Art.Stumpf) })
                Hin(art, x, z, yaw, art == Art.Stamm ? 1 : .55f, 0, .03f);
            // Deckung: Kisten und Fässer am Mast, an den Schuppen, am Strand
            foreach (var (x, z, yaw, g, art) in new[]
            {
                (3.4f, 2.7f, 24f, 1f, Art.Kiste), (4.3f, 1.9f, 70f, .8f, Art.Kiste), (-3.6f, 3.1f, -15f, 1f, Art.Kiste), (-3.1f, -2.9f, 0f, 1f, Art.Fass), (-3.8f, -2.5f, 60f, 1f, Art.Fass),
                (3.2f, -21.5f, 12f, 1f, Art.Kiste), (4.1f, -26.7f, 48f, .9f, Art.Kiste), (-4.8f, -27.2f, 0f, 1f, Art.Fass), (-4.2f, -27.7f, 40f, 1f, Art.Fass), (-3.9f, -30.3f, 15f, .85f, Art.Kiste),
                (8.6f, 9.6f, 35f, 1f, Art.Kiste), (-10.4f, 6.2f, 10f, 1f, Art.Kiste), (11.7f, -11.6f, -20f, 1f, Art.Kiste), (-8.3f, -19.3f, 55f, .9f, Art.Kiste),
            }) Hin(art, x, z, yaw, g, 0, .02f);
            foreach (var s in SCHUPPEN)
            {   // vor der Rückwand außen und an der offenen Ecke
                float w = s.z * Mathf.Deg2Rad, a = Mathf.Sin(w), c = Mathf.Cos(w);
                void Am(Art art, float rechts, float vorn, float yaw, float g) => Hin(art, s.x + rechts * c + vorn * a, s.y - rechts * a + vorn * c, s.z + yaw, g);
                Am(Art.Fass, 3.1f, 1.4f, 20, 1);
                Am(Art.Fass, 3.15f, .65f, 130, 1);
                Am(Art.Kiste, -3.4f, -1.5f, 8, 1);
                Am(Art.Laterne, -3.1f, 2.9f, 0, 1);
            }
            // Laternen am Weg zum Strand: warme Inseln im Dunkeln
            foreach (var (x, z) in new[] { (2.6f, -12.8f), (-2.4f, -20.4f), (-3.3f, -30.8f) }) Hin(Art.Laterne, x, z, 0, 1);
            // Zaun an den Klippen, mit Lücken
            for (int i = 0; i < 78; i++)
            {
                float w = i * 2 * Mathf.PI / 78, x = Mathf.Sin(w), z = Mathf.Cos(w), r = Rand(x * 40, z * 40) - 2.4f;
                x *= r; z *= r;
                if (Strand(x, z) > .02f || Rausch(i * .19f, 3, 61) < .47f) continue;
                Hin(Art.Zaun, x, z, w * Mathf.Rad2Deg, 1, i);
            }
            return l;
        }
        /// Abseits von Wegen, Hof, Schuppen und Feuer
        static bool Frei(float x, float z, float weit)
        {
            if (WegAbstand(x, z) < weit || x * x + z * z < 49 || (x - FEUER.x) * (x - FEUER.x) + (z - FEUER.y) * (z - FEUER.y) < 25) return false;
            foreach (var s in SCHUPPEN) if ((x - s.x) * (x - s.x) + (z - s.y) * (z - s.y) < 30) return false;
            return Begehbar(x, z);
        }
    }
}
