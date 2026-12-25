using System;
using Basis.Ton;

namespace Derby
{
    /// Blech, Holz, Hupe und Geschenke, gerechnet. Ergebnis: Mono −1…1 mit 48 kHz. Schüsse und Explosionen kommen aus Basis/Ton/SchussKlang
    public sealed class BlechKlang
    {
        public const int RATE = 48000;
        readonly Random z;
        public BlechKlang(int saat) => z = new Random(saat);
        float U(float a, float b) => a + (float)z.NextDouble() * (b - a);

        /// Zusammenstoß: dumpfer Schlag, dann knautscht Blech (viele kleine Brüche hintereinander), die Karosserie dröhnt kurz nach,
        /// Glas und Kleinteile fallen. wucht 0 … 1
        public float[] Krach(float wucht)
        {
            float sek = .8f + wucht * 1.3f;
            var x = new float[(int)(sek * RATE)];
            Schlag(x, 0, 58 + 34 * (1 - wucht), .045f + .05f * wucht, .9f);
            var bruch = new float[x.Length];
            Brueche(bruch, 0, .05f + .16f * wucht, 500 + 900 * wucht, 1);
            Brueche(bruch, U(.10f, .22f), .04f + .06f * wucht, 420, .45f * (.4f + wucht)); // federt zurück und schlägt nochmal an
            Blech(x, bruch, 30 + (int)(wucht * 16), 150, 5600, .09f + .22f * wucht, 1);
            for (int i = 0; i < 3 + (int)(wucht * 20); i++) // Glas und Kleinteile
                Ton(x, .06f + (sek - .25f) * .8f * (float)Math.Pow(z.NextDouble(), 1.6), U(2100, 8200), U(.010f, .045f), U(.03f, .13f), 1);
            return Fertig(x, -8 - 3 * (1 - wucht));
        }
        /// Schrammen an der Mauer oder ein loses Teil
        public float[] Scheppern()
        {
            var x = new float[(int)(.6f * RATE)];
            var bruch = new float[x.Length];
            for (int i = 0; i < 4; i++) Brueche(bruch, U(0, .20f), U(.012f, .035f), U(400, 900), U(.4f, 1));
            Blech(x, bruch, 26, 420, 5200, .10f, 1);
            return Fertig(x, -13);
        }
        public float[] Holz()
        {
            var x = new float[(int)(.9f * RATE)];
            Schlag(x, 0, 105, .035f, .7f);
            var bruch = new float[x.Length];
            for (int i = 0; i < 7; i++) Brueche(bruch, i == 0 ? 0 : U(.01f, .34f), U(.006f, .025f), U(500, 1500), i == 0 ? 1 : U(.2f, .8f));
            Blech(x, bruch, 22, 180, 2600, .022f, 1); // Bretter klingen wie Blech mit sehr kurzem Atem
            return Fertig(x, -12);
        }
        /// Viele kleine Stöße, anfangs dicht, dann einzeln: So knickt Blech und splittert Holz
        void Brueche(float[] x, float ab, float dauer, float jeSekunde, float laut)
        {
            int o = (int)(ab * RATE);
            float huelle = 0;
            for (int i = o, k = 0; i < x.Length; i++, k++)
            {
                float t = k / (float)RATE, e = (float)Math.Exp(-t / dauer);
                if (e < .002f && huelle < .001f) return;
                if (k == 0) huelle = 1;
                else if (z.NextDouble() < jeSekunde * e / RATE) { float w = U(0, 1); huelle = Math.Max(huelle, w * w * (.3f + .7f * e)); }
                huelle -= huelle * .018f; // jeder Bruch dauert gut 1 ms
                x[i] += U(-1, 1) * huelle * laut;
            }
        }
        /// Karosserie: viele schiefe Eigentöne, von den Brüchen angeregt. Hohe klingen schneller aus als tiefe
        void Blech(float[] x, float[] anreg, int toene, float von, float bis, float atem, float direkt)
        {
            for (int k = 0; k < toene; k++)
            {
                float f = von * (float)Math.Pow(bis / von, (k + U(0, 1)) / toene), dauer = atem * U(.5f, 1.4f) * (float)Math.Pow(300 / f, .45);
                double rr = Math.Exp(-1 / (dauer * RATE)), c = 2 * rr * Math.Cos(6.28318 * f / RATE), y1 = 0, y2 = 0;
                float g = U(.4f, 1) * (float)Math.Sqrt(f / RATE) * .16f / (float)Math.Sqrt(Math.Max(.01f, dauer * 10));
                for (int i = 0; i < x.Length; i++)
                {
                    double y = anreg[i] + c * y1 - rr * rr * y2 + 1e-20;
                    y2 = y1;
                    y1 = y;
                    x[i] += (float)y * g;
                }
            }
            float a = 0, b = 0;
            for (int i = 0; i < x.Length; i++)
            {
                a += (anreg[i] - a) * .55f;
                b += (a - b) * .07f;
                x[i] += (a - b) * direkt;
            }
        }
        /// Lkw-Hupe des Bosses
        public float[] Horn()
        {
            var x = new float[(int)(1.5f * RATE)];
            foreach (float hz in new[] { 146f, 185f, 220f })
                for (int i = 0; i < x.Length; i++)
                {
                    float t = i / (float)RATE, an = Math.Min(1, t * 18) * Math.Min(1, (1.45f - t) * 9);
                    if (an <= 0) continue;
                    double p = 6.28318 * hz * (1 + .002 * Math.Sin(t * 33)) * t;
                    x[i] += (float)Math.Tanh((Math.Sin(p) + .6 * Math.Sin(2 * p) + .4 * Math.Sin(3 * p)) * 1.6) * an;
                }
            return Fertig(x, -9);
        }
        /// Geschenk eingesammelt: drei Schläge nach oben, metallisch
        public float[] Geschenk()
        {
            var x = new float[(int)(.6f * RATE)];
            float[] hz = { 523, 784, 1046 };
            for (int i = 0; i < 3; i++)
            {
                Ton(x, i * .07f, hz[i], .22f, .6f, 1);
                Ton(x, i * .07f, hz[i] * 2.76f, .08f, .2f, 1);
            }
            return Fertig(x, -13);
        }
        /// Tiefer Gong zur neuen Welle
        public float[] Gong()
        {
            var x = new float[(int)(2.4f * RATE)];
            foreach (var (f, d, a) in new[] { (98f, 1.6f, 1f), (147f, 1.2f, .5f), (233f, .9f, .45f), (311f, .6f, .3f), (523f, .3f, .2f) }) Ton(x, 0, f, d, a, 1);
            Rausch(x, 0, .02f, 1800, .5f);
            return Fertig(x, -12);
        }
        /// Schub der fliegenden Rakete, lässt sich als Schleife spielen
        public float[] Schub()
        {
            var x = new float[RATE];
            float a = 0, b = 0;
            for (int i = 0; i < x.Length; i++)
            {
                a += (U(-1, 1) - a) * .16f;
                b += (a - b) * .02f;
                x[i] = a - b;
            }
            for (int i = 0; i < 4000; i++) { float k = i / 4000f; x[i] = x[i] * k + x[x.Length - 4000 + i] * (1 - k); }
            Array.Resize(ref x, x.Length - 4000);
            return Fertig(x, -14, 0);
        }

        // ---------- Bausteine ----------
        static void Schlag(float[] x, float ab, float hz, float dauer, float laut)
        {
            double p = 0;
            for (int i = (int)(ab * RATE), k = 0; i < x.Length; i++, k++)
            {
                float t = k / (float)RATE, h = (float)Math.Exp(-t / dauer);
                if (h < .001f) return;
                p += 6.28318 * hz * (1 + 1.6 * Math.Exp(-t / .02)) / RATE;
                x[i] += (float)Math.Tanh(Math.Sin(p) * 2) * h * laut * Math.Min(1, t * 1500);
            }
        }
        void Rausch(float[] x, float ab, float dauer, float hz, float laut)
        {
            float k = 1 - (float)Math.Exp(-6.2832f * hz / RATE), a = 0, b = 0;
            for (int i = (int)(ab * RATE), j = 0; i < x.Length; i++, j++)
            {
                float h = (float)Math.Exp(-j / (dauer * RATE));
                if (h < .001f) return;
                a += (U(-1, 1) - a) * k;
                b += (a - b) * k * .25f;
                x[i] += (a - b) * 2.2f * h * laut;
            }
        }
        static void Ton(float[] x, float ab, float hz, float dauer, float laut, float fall)
        {
            double p = 0;
            for (int i = (int)(ab * RATE), k = 0; i < x.Length; i++, k++)
            {
                float t = k / (float)RATE, h = (float)Math.Exp(-t / dauer);
                if (h < .001f) return;
                p += 6.28318 * hz * (fall + (1 - fall) * Math.Exp(-t / .05)) / RATE;
                x[i] += (float)Math.Sin(p) * h * laut * Math.Min(1, t * 3000);
            }
        }
        /// ziel = Lautheit des Clips in LUFS (siehe Basis/Ton/Lautheit)
        static float[] Fertig(float[] x, float ziel, float aus = .03f)
        {
            if (aus > 0) for (int i = 0; i < x.Length; i++) x[i] *= Math.Min(1, (x.Length - 1 - i) / (aus * RATE));
            return Lautheit.Bringe(x, 1, RATE, ziel);
        }
    }
}
