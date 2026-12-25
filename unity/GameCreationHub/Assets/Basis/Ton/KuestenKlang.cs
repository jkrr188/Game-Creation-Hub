using System;

namespace Basis.Ton
{
    /// Küste und Funkmast aus Rechnung, ohne Dateien und ohne Unity-Aufrufe: einzelne Brecher, Böen und das Brummen eines Sendemasts.
    /// Jede Funktion gibt fertige Mono-Werte (−1…1) für einen Clip; gleiche Saat = gleicher Klang
    public static class KuestenKlang
    {
        const double TAU = Math.PI * 2;

        /// Tiefpass und Hochpass erster Ordnung in einem
        struct Pass
        {
            float y;
            public float Tief(float x, float hz, float rate) { y += (x - y) * Math.Min(1, (float)(TAU * hz / rate)); return y; }
        }
        static float Rausch(Random z) => (float)z.NextDouble() * 2 - 1;
        static float Weich(float a, float b, float x) { x = Math.Min(1, Math.Max(0, (x - a) / (b - a))); return x * x * (3 - 2 * x); }
        static float[] Pegel(float[] d, float spitze)
        {
            float m = 1e-6f;
            foreach (float x in d) m = Math.Max(m, Math.Abs(x));
            for (int i = 0; i < d.Length; i++) d[i] *= spitze / m;
            return d;
        }

        /// Ein Brecher am Strand: rollt an, schlägt um, läuft zischend auf und zieht Kies zurück (5–7 s)
        public static float[] Brecher(int saat, float rate)
        {
            var z = new Random(saat * 101 + 7);
            float dauer = 5.2f + 1.8f * (float)z.NextDouble(), schlag = 1.5f + .5f * (float)z.NextDouble();
            var d = new float[(int)(dauer * rate)];
            Pass a = default, b = default, c = default, e = default, k = default;
            float korn = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / rate, r = Rausch(z), nach = t - schlag;
                float roll = a.Tief(b.Tief(r, 210, rate), 160, rate) * 9 * Weich(0, schlag, t) * Weich(schlag + 1.1f, schlag, t);
                float wucht = nach > -.12f ? c.Tief(r, 900 * (float)Math.Exp(-Math.Max(0, nach) * 1.1f) + 260, rate) * 2.6f * Weich(-.12f, .26f, nach) * (float)Math.Exp(-Math.Max(0, nach) * 1.5f) : 0;
                float zisch = r - e.Tief(r, 2600, rate); // nur Höhen: Schaum auf Sand
                zisch *= .42f * Weich(.05f, .7f, nach) * (float)Math.Exp(-Math.Max(0, nach - .6f) * .95f);
                // Kiesel, die mit dem Wasser zurückrollen
                if (z.NextDouble() < 420 / rate) korn = Rausch(z);
                korn *= 1 - 900 / rate;
                float kies = (korn - k.Tief(korn, 1500, rate)) * .5f * Weich(1.4f, 2.3f, nach) * Weich(dauer - schlag, dauer - schlag - 1.2f, nach);
                d[i] = (float)Math.Tanh(roll + wucht + zisch + kies) * Weich(0, .3f, t) * Weich(dauer, dauer - .8f, t);
            }
            return Pegel(d, .8f);
        }

        /// Böe in Draht und Gestänge: hohles Pfeifen, das an- und abschwillt (6 s)
        public static float[] Boe(int saat, float rate)
        {
            var z = new Random(saat * 57 + 3);
            var d = new float[(int)(6 * rate)];
            double f = 300 + 160 * z.NextDouble(), weg = z.NextDouble() * 6;
            // Resonator (Zustandsform), dessen Ton mit der Stärke der Böe steigt
            double lp = 0, bp = 0, lp2 = 0, bp2 = 0;
            Pass w = default;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / rate, stark = Weich(0, 2.4f, t) * Weich(6, 3.2f, t) * (.8f + .2f * (float)Math.Sin(t * 5.1 + weg));
                double r = Rausch(z), g = 2 * Math.Sin(Math.PI * f * (.75 + .6 * stark) / rate), g2 = g * 1.98;
                lp += g * bp;
                bp += g * (r * .3 - lp - .05 * bp);
                lp2 += g2 * bp2;
                bp2 += g2 * (r * .3 - lp2 - .07 * bp2);
                d[i] = stark * ((float)(bp * .5 + bp2 * .22) + w.Tief((float)r, 380, rate) * 1.8f);
            }
            return Pegel(d, .6f);
        }

        /// Sendemast unter Strom: 50 Hz mit Obertönen, Knistern, leise Trägerpfeife. Schleife ohne Naht (4 s, ganze Schwingungen)
        public static float[] Mastbrummen(float rate)
        {
            int n = (int)(4 * rate);
            var d = new float[n];
            var z = new Random(77);
            float knack = 0, funke = 0;
            for (int i = 0; i < n; i++)
            {
                double t = i * 4.0 / n, schweb = .8 + .2 * Math.Sin(TAU * .5 * t);
                double y = Math.Sin(TAU * 50 * t) * .5 + Math.Sin(TAU * 100 * t + .4) * .9 * schweb + Math.Sin(TAU * 150 * t) * .22 + Math.Sin(TAU * 200 * t + 1.1) * .34 + Math.Sin(TAU * 300.25 * t) * .13 + Math.Sin(TAU * 600.5 * t) * .05;
                y += Math.Sin(TAU * 2350 * t + 2 * Math.Sin(TAU * .25 * t)) * .012;
                // Knistern sitzt auf den Spitzen der Netzspannung; an der Naht still
                if (Math.Abs(Math.Sin(TAU * 50 * t)) > .97 && z.NextDouble() < 260 / rate) knack = Rausch(z);
                knack *= 1 - 2600 / rate;
                funke += (knack - funke) * Math.Min(1, 16000 / rate); // rundet die Kante, sonst klingt es nach digitalem Knacken
                d[i] = (float)Math.Tanh(y * .8) + funke * .5f * Weich(0, .05f, i / (float)n) * Weich(1, .95f, i / (float)n);
            }
            return Pegel(d, .55f);
        }
    }
}
