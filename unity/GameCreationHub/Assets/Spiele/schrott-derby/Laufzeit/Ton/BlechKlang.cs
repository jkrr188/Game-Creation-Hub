using System;

namespace Derby
{
    /// Blech, Holz, Hupe und Geschenke, gerechnet. Ergebnis: Mono −1…1 mit 48 kHz. Schüsse und Explosionen kommen aus Basis/Ton/SchussKlang
    public sealed class BlechKlang
    {
        public const int RATE = 48000;
        readonly Random z;
        public BlechKlang(int saat) => z = new Random(saat);
        float U(float a, float b) => a + (float)z.NextDouble() * (b - a);

        /// Zusammenstoß: dumpfer Schlag, kurz knirschendes Blech, viele schwingende Teile. wucht 0 … 1
        public float[] Krach(float wucht)
        {
            float sek = .7f + wucht * 1.3f;
            var x = new float[(int)(sek * RATE)];
            Schlag(x, 0, 62 + 40 * (1 - wucht), .10f + .10f * wucht, 1);
            int stoesse = 2 + (int)(wucht * 9);
            for (int i = 0; i < stoesse; i++) Rausch(x, i == 0 ? 0 : U(.01f, .28f) * (.4f + wucht), U(.012f, .05f), U(900, 3800), i == 0 ? 1 : U(.2f, .6f));
            int teile = 10 + (int)(wucht * 26);
            for (int i = 0; i < teile; i++) Ton(x, U(0, .05f + .25f * wucht), U(190, 2600), U(.03f, .10f + .35f * wucht), U(.04f, .22f), U(.985f, 1));
            // Kleinteile und Glas fallen nach
            for (int i = 0; i < (int)(wucht * 16); i++) Ton(x, U(.2f, sek * .8f), U(2400, 7600), U(.015f, .05f), U(.02f, .10f), 1);
            return Fertig(x, .95f);
        }
        /// Schrammen an der Mauer oder ein loses Teil
        public float[] Scheppern()
        {
            var x = new float[(int)(.45f * RATE)];
            for (int i = 0; i < 5; i++) Rausch(x, U(0, .2f), .02f, U(1500, 4200), U(.3f, .8f));
            for (int i = 0; i < 12; i++) Ton(x, U(0, .2f), U(500, 3400), U(.03f, .14f), U(.08f, .3f), .995f);
            return Fertig(x, .8f);
        }
        public float[] Holz()
        {
            var x = new float[(int)(.8f * RATE)];
            Schlag(x, 0, 120, .06f, .8f);
            for (int i = 0; i < 14; i++) Rausch(x, U(0, .30f), U(.006f, .03f), U(500, 2400), U(.2f, 1));
            for (int i = 0; i < 9; i++) Ton(x, U(0, .4f), U(240, 900), U(.02f, .06f), U(.1f, .35f), .98f);
            return Fertig(x, .85f);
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
            return Fertig(x, .9f);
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
            return Fertig(x, .6f);
        }
        /// Tiefer Gong zur neuen Welle
        public float[] Gong()
        {
            var x = new float[(int)(2.4f * RATE)];
            foreach (var (f, d, a) in new[] { (98f, 1.6f, 1f), (147f, 1.2f, .5f), (233f, .9f, .45f), (311f, .6f, .3f), (523f, .3f, .2f) }) Ton(x, 0, f, d, a, 1);
            Rausch(x, 0, .02f, 1800, .5f);
            return Fertig(x, .8f);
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
            return Fertig(x, .7f, 0);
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
        static float[] Fertig(float[] x, float spitze, float aus = .03f)
        {
            float m = 1e-6f;
            foreach (float v in x) m = Math.Max(m, Math.Abs(v));
            for (int i = 0; i < x.Length; i++) x[i] *= spitze / m * (aus > 0 ? Math.Min(1, (x.Length - i) / (aus * RATE)) : 1);
            return x;
        }
    }
}
