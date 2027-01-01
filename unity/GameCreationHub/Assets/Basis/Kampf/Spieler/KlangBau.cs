using System;
using Basis.Ton;

namespace Kampf
{
    /// Rechnet Klänge aus Rauschen und Sinus, ohne Dateien und ohne Unity-Aufrufe. Gleiche Saat, gleicher Klang.
    public static class KlangBau
    {
        public enum Boden { Asphalt, Stein, Holz, Metall, Schutt }
        const float TAU = 6.2831853f;

        /// Filter zweiter Ordnung (tief oder Band)
        struct Filter
        {
            float a1, a2, b0, b1, b2, x1, x2, y1, y2;
            public static Filter Tief(float hz, float rate, float q = .7f)
            {
                float w = TAU * Math.Min(hz, rate * .45f) / rate, c = (float)Math.Cos(w), al = (float)Math.Sin(w) / (2 * q), a0 = 1 + al;
                return new Filter { b0 = (1 - c) / 2 / a0, b1 = (1 - c) / a0, b2 = (1 - c) / 2 / a0, a1 = -2 * c / a0, a2 = (1 - al) / a0 };
            }
            public static Filter Band(float hz, float rate, float q)
            {
                float w = TAU * Math.Min(hz, rate * .45f) / rate, c = (float)Math.Cos(w), al = (float)Math.Sin(w) / (2 * q), a0 = 1 + al;
                return new Filter { b0 = al / a0, b1 = 0, b2 = -al / a0, a1 = -2 * c / a0, a2 = (1 - al) / a0 };
            }
            public float Durch(float x)
            {
                float y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                return y;
            }
        }
        static float R(Random z) => (float)z.NextDouble() * 2 - 1;
        static float Ab(float t, float dauer) => t < 0 ? 0 : (float)Math.Exp(-t / dauer * 4.6f);
        static float Sin(float x) => (float)Math.Sin(x);

        static float[] Pegel(float[] d, float spitze)
        {
            float m = 1e-6f;
            foreach (float x in d) m = Math.Max(m, Math.Abs(x));
            for (int i = 0; i < d.Length; i++) d[i] *= spitze / m;
            return d;
        }
        /// Rauschen durch einen Filter mit abklingender Hülle, ab Zeit t0 addiert
        static void Stoss(float[] d, float rate, Random z, float t0, float dauer, float hz, float q, float laut, bool band = true, float anstieg = .001f)
        {
            var f = band ? Filter.Band(hz, rate, q) : Filter.Tief(hz, rate, q);
            int a = (int)(t0 * rate), n = (int)(dauer * 1.6f * rate);
            for (int i = 0; i < n && a + i < d.Length; i++)
            {
                float t = i / rate;
                d[a + i] += f.Durch(R(z)) * Ab(t, dauer) * Math.Min(1, t / anstieg) * laut;
            }
        }
        static void Ton(float[] d, float rate, float t0, float dauer, float von, float nach, float laut)
        {
            int a = (int)(t0 * rate), n = (int)(dauer * 1.6f * rate);
            float ph = 0;
            for (int i = 0; i < n && a + i < d.Length; i++)
            {
                float t = i / rate, k = Math.Min(1, t / dauer);
                ph += TAU * (von + (nach - von) * k) / rate;
                d[a + i] += Sin(ph) * Ab(t, dauer) * Math.Min(1, t / .002f) * laut;
            }
        }

        /// Ein Schritt mit Stiefel: Ferse, Abrollen, Körnchen
        public static float[] Tritt(Boden art, int variante, float rate)
        {
            var z = new Random(100 * (int)art + variante);
            var d = new float[(int)(.34f * rate)];
            float s = 1 + .12f * R(z), rollt = .055f + .02f * (float)z.NextDouble();
            var (tief, mitte, hell, korn) = art switch
            {
                Boden.Asphalt => (.75f, 900f, 2600f, 9),
                Boden.Stein => (.6f, 1300f, 3600f, 5),
                Boden.Holz => (1f, 420f, 1500f, 2),
                Boden.Metall => (.5f, 700f, 2900f, 2),
                _ => (.55f, 1100f, 4200f, 26),
            };
            Ton(d, rate, 0, .055f, 112 * s, 62, tief * .6f);
            Stoss(d, rate, z, 0, .05f, 260 * s, .8f, tief * 1.1f);
            Stoss(d, rate, z, 0, .045f, mitte * s, .8f, 1.5f);
            Stoss(d, rate, z, 0, .02f, hell * s, 1, .9f);
            // Ballen: weicher als die Ferse, der Sohlengummi reibt kurz nach
            Stoss(d, rate, z, rollt, .05f, 210 * s, .8f, tief * .55f, true, .004f);
            Stoss(d, rate, z, rollt, .06f, mitte * 1.3f * s, .7f, .75f, true, .006f);
            Stoss(d, rate, z, rollt + .03f, .07f, hell * 1.1f * s, .7f, .16f, true, .02f);
            // Hose und Ausrüstung
            Stoss(d, rate, z, .02f + .03f * (float)z.NextDouble(), .13f, 3300, .6f, .07f + .06f * (float)z.NextDouble(), true, .03f);
            for (int i = 0; i < korn; i++) Stoss(d, rate, z, .01f + .16f * (float)z.NextDouble(), .006f, hell * (.8f + .8f * (float)z.NextDouble()), 2, .3f + .5f * (float)z.NextDouble());
            if (art == Boden.Holz) { Ton(d, rate, 0, .12f, 190 * s, 170, .7f); Ton(d, rate, .004f, .08f, 340 * s, 320, .35f); }
            if (art == Boden.Metall) { foreach (var (f, l) in new[] { (430f, .22f), (730f, .22f), (1130f, .15f), (1910f, .12f), (2870f, .08f) })
                    Ton(d, rate, 0, .20f * (.6f + .6f * (float)z.NextDouble()), f * s, f * s * .99f, l * (.5f + .8f * (float)z.NextDouble())); }
            return Lautheit.Bringe(d, 1, rate, Lautheit.SCHRITT + 9.4f, .9f); // gespielt mit .34
        }

        /// Körper und Ausrüstung setzen auf
        public static float[] Landung(float rate)
        {
            var z = new Random(7);
            var d = new float[(int)(.5f * rate)];
            Ton(d, rate, 0, .10f, 98, 46, .9f);
            Stoss(d, rate, z, 0, .09f, 230, .8f, 1.2f);
            Stoss(d, rate, z, 0, .09f, 500, .7f, 1.6f);
            Stoss(d, rate, z, .05f, .14f, 2400, .8f, .35f, true, .01f);
            Stoss(d, rate, z, .09f, .03f, 3300, 3, .5f);
            return Lautheit.Bringe(d, 1, rate, -16);
        }
        /// Stoff streift: Absprung, Rutschen
        public static float[] Stoff(float dauer, float rate, int saat)
        {
            var z = new Random(saat);
            var d = new float[(int)(dauer * 1.2f * rate)];
            var f = Filter.Band(2100, rate, .6f);
            var g = Filter.Band(520, rate, .7f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / rate / dauer, h = t < .15f ? t / .15f : Math.Max(0, 1 - (t - .15f) / 1.05f), r = R(z);
                d[i] = (f.Durch(r) * .7f + g.Durch(r) * 1.2f) * h * h * (.8f + .2f * Sin(t * 60));
            }
            return Pegel(d, .6f);
        }

        /// Treffer am eigenen Körper: dumpfer Schlag und Weste
        public static float[] Koerpertreffer(int variante, float rate)
        {
            var z = new Random(40 + variante);
            var d = new float[(int)(.3f * rate)];
            Ton(d, rate, 0, .06f, 165 - 12 * variante, 80, .8f);
            Stoss(d, rate, z, 0, .06f, 340, .7f, 2);
            Stoss(d, rate, z, .002f, .03f, 1700, 1, .9f);
            Stoss(d, rate, z, .03f, .09f, 2600, .7f, .22f, true, .01f); // Weste und Atem
            return Lautheit.Bringe(d, 1, rate, -15);
        }
        /// Zwei Herzschläge, für wenig Leben
        public static float[] Herz(float rate)
        {
            var d = new float[(int)(.95f * rate)];
            Ton(d, rate, 0, .13f, 62, 44, 1);
            Ton(d, rate, .24f, .15f, 54, 38, .75f);
            return Pegel(d, .9f);
        }

        /// Funkspruch ohne Worte: Rauschsperre auf, Silben durch einen kleinen Lautsprecher, Rauschsperre zu
        public static float[] Funk(int silben, int saat, float rate)
        {
            var z = new Random(saat);
            var zeiten = new float[silben + 1];
            zeiten[0] = .1f;
            for (int i = 0; i < silben; i++) zeiten[i + 1] = zeiten[i] + .1f + .1f * (float)z.NextDouble() + (i % 5 == 4 ? .14f : 0);
            var d = new float[(int)((zeiten[silben] + .25f) * rate)];
            Stoss(d, rate, z, 0, .07f, 2400, 1.5f, .9f);
            for (int i = 0; i < silben; i++) Silbe(d, rate, z, zeiten[i], .07f + .05f * (float)z.NextDouble());
            Stoss(d, rate, z, zeiten[silben], .09f, 1900, 1.5f, .8f);
            var e = Filter.Band(1300, rate, .55f);
            var g = Filter.Tief(3200, rate);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / rate, an = t < zeiten[silben] + .05f ? 1 : 0;
                d[i] = g.Durch(e.Durch((float)Math.Tanh(d[i] * 1.8f) + R(z) * .035f * an));
            }
            return Pegel(d, .5f);
        }
        /// Zuruf eines Gegners: gebellte Silben, deutlich lauter und offener als Funk
        public static float[] Zuruf(int silben, int saat, float rate)
        {
            var z = new Random(saat);
            var d = new float[(int)((silben * .19f + .5f) * rate)];
            for (int i = 0; i < silben; i++) Silbe(d, rate, z, .01f + i * .17f, .1f + .05f * (float)z.NextDouble());
            var e = Filter.Band(900, rate, .4f);
            for (int i = 0; i < d.Length; i++) d[i] = e.Durch((float)Math.Tanh(d[i] * 2.6f) + R(z) * .02f * (i < d.Length * .7f ? 1 : 0));
            int echo = (int)(.13f * rate);
            for (int i = d.Length - 1; i >= echo; i--) d[i] += d[i - echo] * .22f; // Hauswand gegenüber
            return Lautheit.Bringe(d, 1, rate, -12);
        }
        // ---------- Menschen (Häuserkampf). Mono, Lautheit wie bei den Nachbarn ----------
        /// Geflüsterte Worte eines Sterbenden: behauchte Silben mit Pausen und nassem Atem dazwischen
        public static float[] Fluestern(int silben, int saat, float rate) => Zuruf(silben, saat, rate);
        /// Ruhiges Gespräch zweier Streifen, leise und ungehetzt
        public static float[] Gemurmel(int silben, int saat, float rate) => Zuruf(silben, saat, rate);
        /// Flehen: höher, brüchig, atemlos
        public static float[] Flehen(int silben, int saat, float rate) => Zuruf(silben, saat, rate);
        /// Eigener Atem nach dem Töten: zittrig ein und aus, als Schleife
        public static float[] Zitteratem(float sekunden, float rate) => Wind(sekunden, rate);
        /// Ton im Ohr, als Schleife
        public static float[] Tinnitus(float sekunden, float rate) => Wind(sekunden, rate);
        /// Handy in einer Jackentasche: einmal Klingeln mit Vibration, am Ende Pause, als Schleife
        public static float[] Handy(float rate) => Herz(rate);

        static void Silbe(float[] d, float rate, Random z, float t0, float dauer)
        {
            float hz = 185 + 60 * (float)z.NextDouble(), zieht = .88f + .2f * (float)z.NextDouble(), ph = 0;
            var f1 = Filter.Band(480 + 380 * (float)z.NextDouble(), rate, 5);
            var f2 = Filter.Band(1300 + 700 * (float)z.NextDouble(), rate, 6);
            int a = (int)(t0 * rate), n = (int)(dauer * 1.3f * rate);
            for (int i = 0; i < n && a + i < d.Length; i++)
            {
                float t = i / rate, h = Math.Min(1, t / .015f) * Math.Max(0, Math.Min(1, (dauer * 1.3f - t) / .03f));
                ph += hz * (1 + (zieht - 1) * t / dauer) / rate;
                float saege = (ph % 1) * 2 - 1;
                d[a + i] += (f1.Durch(saege) * 1.4f + f2.Durch(saege) * .9f) * h * 1.3f;
            }
        }

        // ---------- Umgebung ----------
        /// Zusammennähen: Das Ende blendet in den Anfang, damit die Schleife nicht knackt
        static float[] Naht(float[] d, int kanaele, int blende)
        {
            int n = d.Length / kanaele - blende;
            var aus = new float[n * kanaele];
            Array.Copy(d, aus, aus.Length);
            for (int i = 0; i < blende; i++)
            {
                float k = i / (float)blende, rein = (float)Math.Sqrt(k), raus = (float)Math.Sqrt(1 - k);
                for (int c = 0; c < kanaele; c++) aus[i * kanaele + c] = d[i * kanaele + c] * rein + d[(n + i) * kanaele + c] * raus;
            }
            return aus;
        }
        /// Wind zwischen Häusern, stereo, als Schleife
        public static float[] Wind(float sekunden, float rate)
        {
            var z = new Random(11);
            int blende = (int)(1.5f * rate), n = (int)(sekunden * rate) + blende;
            var d = new float[n * 2];
            for (int c = 0; c < 2; c++)
            {
                var tief = Filter.Tief(210, rate);
                var pfeif = Filter.Band(c == 0 ? 560 : 640, rate, 3.5f);
                var luft = Filter.Band(1700, rate, .5f);
                for (int i = 0; i < n; i++)
                {
                    float t = i / rate, r = R(z);
                    float boe = .55f + .25f * Sin(t * .9f + c) + .2f * Sin(t * 2.3f + 2 * c + 1);
                    d[i * 2 + c] = tief.Durch(r) * 1.6f * boe + pfeif.Durch(r) * .35f * boe * boe + luft.Durch(r) * .05f;
                }
            }
            return Pegel(Naht(d, 2, blende), .5f);
        }
        /// Prasselndes Feuer als Schleife
        public static float[] Feuer(float sekunden, float rate)
        {
            var z = new Random(23);
            int blende = (int)(.5f * rate), n = (int)(sekunden * rate) + blende;
            var d = new float[n];
            var tief = Filter.Tief(160, rate);
            var hauch = Filter.Band(700, rate, .5f);
            for (int i = 0; i < n; i++)
            {
                float t = i / rate, r = R(z), flackern = .7f + .3f * Sin(t * 7.3f) * Sin(t * 3.1f + 1);
                d[i] = tief.Durch(r) * 1.5f * flackern + hauch.Durch(r) * .22f * flackern;
            }
            int knacke = (int)(sekunden * 14);
            for (int i = 0; i < knacke; i++)
            {
                float stark = (float)Math.Pow(z.NextDouble(), 3);
                Stoss(d, rate, z, (float)z.NextDouble() * sekunden, .003f + .012f * (float)z.NextDouble(), 1200 + 3500 * (float)z.NextDouble(), 1.5f, .25f + 1.6f * stark);
            }
            return Pegel(Naht(d, 1, blende), .7f);
        }
        /// Feuerstoß ein paar Straßen weiter: dumpf, mit Echo von den Fassaden
        public static float[] FerneSchuesse(int schuesse, float jeMinute, int saat, float rate)
        {
            var z = new Random(saat);
            float takt = 60 / jeMinute;
            var d = new float[(int)((schuesse * takt + 2.6f) * rate)];
            for (int i = 0; i < schuesse; i++)
            {
                float t = i * takt * (1 + .03f * R(z)), laut = .8f + .2f * (float)z.NextDouble();
                Stoss(d, rate, z, t, .05f, 900, .7f, laut, false);
                Stoss(d, rate, z, t, .16f, 260, .8f, laut * 1.6f, false);
                foreach (var (echo, l) in new[] { (.19f, .4f), (.34f, .28f), (.61f, .17f), (.93f, .1f) }) Stoss(d, rate, z, t + echo + .02f * R(z), .24f, 330, .7f, laut * l, false, .03f);
            }
            return Pegel(d, .8f);
        }
        /// Einschlag in der Ferne: Grollen
        public static float[] FerneExplosion(int saat, float rate)
        {
            var z = new Random(saat);
            var d = new float[(int)(4.2f * rate)];
            Stoss(d, rate, z, 0, .5f, 130, .7f, 2, false, .01f);
            Stoss(d, rate, z, .12f, 1.6f, 80, .8f, 2.4f, false, .08f);
            Stoss(d, rate, z, .5f, 2.4f, 210, .7f, .5f, false, .3f);
            Ton(d, rate, 0, .6f, 48, 26, .5f);
            return Pegel(d, .9f);
        }
    }
}
