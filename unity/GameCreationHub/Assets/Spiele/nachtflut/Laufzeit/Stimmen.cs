using System;
using Basis.Ton;

namespace Nachtflut
{
    /// Rechnet die Klänge der Insel aus Rauschen und Sägezahn, ohne Dateien und ohne Unity-Aufrufe. Gleiche Saat, gleicher Klang
    public static class Stimmen
    {
        const float TAU = 6.2831853f;

        class Band
        {
            readonly float b0, a1, a2;
            float x1, x2, y1, y2;
            public Band(float hz, float rate, float q)
            {
                float w = TAU * Math.Min(hz, rate * .45f) / rate, al = (float)Math.Sin(w) / (2 * q), a0 = 1 + al;
                b0 = al / a0;
                a1 = -2 * (float)Math.Cos(w) / a0;
                a2 = (1 - al) / a0;
            }
            public float Durch(float x)
            {
                float y = b0 * (x - x2) - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                return y;
            }
        }
        static float R(Random z) => (float)z.NextDouble() * 2 - 1;
        static float[] Pegel(float[] d, float spitze)
        {
            float m = 1e-6f;
            foreach (float x in d) m = Math.Max(m, Math.Abs(x));
            for (int i = 0; i < d.Length; i++) d[i] *= spitze / m;
            return d;
        }

        /// Kehle: rauer Sägezahn durch drei Formanten, dazu Atem. verlauf(0…1) = Tonhöhe in Hz, laut(0…1) = Hülle
        static float[] Kehle(float dauer, int saat, float rate, Func<float, float> verlauf, Func<float, float> laut, float rau, float atem, float weit)
        {
            var z = new Random(saat);
            int n = (int)(dauer * rate);
            var d = new float[n];
            float kopf = .9f + .2f * (float)z.NextDouble();
            var f1 = new Band(430 * kopf * weit, rate, 4);
            var f2 = new Band(980 * kopf * weit, rate, 5);
            var f3 = new Band(2350 * kopf, rate, 6);
            var hauch = new Band(1500, rate, .7f);
            float phase = 0, wackel = 0, tief = 0, gleich = 0, gurgeln = 0, gurgelHz = 28;
            for (int i = 0; i < n; i++)
            {
                float k = i / (float)n;
                if (i % 220 == 0) wackel = R(z);
                if (i % 3000 == 0) gurgelHz = 30 + 9 * R(z); // Schleim in der Kehle: Die Stimme setzt unregelmäßig aus
                float hz = verlauf(k) * (1 + rau * .16f * wackel);
                phase += hz / rate;
                float saege = phase % 1 * 2 - 1;
                // Halbe Tonhöhe dazu: So klingt Knarren statt Gesang
                float halb = Math.Sign(Math.Sin(phase * TAU / 2)) * rau;
                float q = saege + halb * .6f + R(z) * .25f * rau;
                float s = f1.Durch(q) * 1.6f + f2.Durch(q) * .9f + f3.Durch(q) * .3f + hauch.Durch(R(z)) * atem;
                tief += (s - tief) * .55f;
                gurgeln += gurgelHz / rate;
                float y = (float)Math.Tanh(tief * 2.6f) * (1 - .5f * rau * Math.Max(0, (float)Math.Sin(gurgeln * TAU)));
                gleich += (y - gleich) * TAU * 40 / rate;
                d[i] = (y - gleich) * laut(k);
            }
            return d;
        }
        static float Bogen(float k, float an, float ab) => Math.Min(1, k / an) * Math.Min(1, (1 - k) / ab);

        public static float[] Stoehnen(int saat, float rate)
        {
            var z = new Random(saat * 31);
            float von = 78 + 40 * (float)z.NextDouble(), zieht = .7f + .5f * (float)z.NextDouble(), dauer = 1.1f + (float)z.NextDouble();
            return Lautheit.Bringe(Kehle(dauer, saat, rate, k => von * (1 + (zieht - 1) * k + .05f * (float)Math.Sin(k * 19)), k => Bogen(k, .25f, .45f), .7f, .5f, 1), 1, rate, -10);
        }
        public static float[] Greifen(int saat, float rate)
        {
            var z = new Random(saat * 17);
            float von = 130 + 50 * (float)z.NextDouble();
            return Lautheit.Bringe(Kehle(.55f, saat, rate, k => von * (1.35f - .5f * k), k => Bogen(k, .06f, .5f), 1, .9f, 1.2f), 1, rate, -9);
        }
        /// Einer hat dich entdeckt
        public static float[] Schrei(int saat, float rate)
        {
            var z = new Random(saat * 13);
            float von = 230 + 90 * (float)z.NextDouble();
            var d = Kehle(1.5f, saat, rate, k => von * (.7f + 1.1f * (float)Math.Sin(Math.Min(1, k * 1.6f) * 1.9f)), k => Bogen(k, .05f, .55f), .9f, .7f, 1.45f);
            return Lautheit.Bringe(Hall(d, rate, .11f, .3f), 1, rate, -8);
        }
        public static float[] Tod(int saat, float rate)
        {
            var z = new Random(saat * 7);
            float von = 120 + 40 * (float)z.NextDouble();
            return Lautheit.Bringe(Kehle(.8f, saat, rate, k => von * (1.1f - .75f * k), k => Bogen(k, .03f, .85f), .9f, .8f, .9f), 1, rate, -9);
        }
        /// Viele Kehlen weit weg, anschwellend: Eine Welle kündigt sich an
        public static float[] Horde(int saat, float rate)
        {
            int n = (int)(5.2f * rate);
            var d = new float[n];
            var z = new Random(saat);
            for (int s = 0; s < 11; s++)
            {
                float von = 90 + 190 * (float)z.NextDouble(), dauer = 1.6f + 1.5f * (float)z.NextDouble();
                var e = Kehle(dauer, saat * 100 + s, rate, k => von * (.8f + .6f * (float)Math.Sin(k * 2.6f)), k => Bogen(k, .3f, .5f), .8f, .5f, 1.2f);
                int a = (int)(z.NextDouble() * (n - e.Length));
                for (int i = 0; i < e.Length; i++) d[a + i] += e[i] * (.4f + .6f * (float)z.NextDouble());
            }
            float tief = 0;
            for (int i = 0; i < n; i++) { tief += (d[i] - tief) * .12f; d[i] = tief; } // Ferne nimmt die Höhen
            return Lautheit.Bringe(Hall(d, rate, .23f, .45f), 1, rate, -12);
        }
        static float[] Hall(float[] d, float rate, float zeit, float staerke)
        {
            var aus = new float[d.Length + (int)(zeit * 5 * rate)];
            Array.Copy(d, aus, d.Length);
            int v = (int)(zeit * rate), w = (int)(zeit * 1.37f * rate);
            for (int i = w; i < aus.Length; i++) aus[i] += aus[i - v] * staerke * .6f + aus[i - w] * staerke * .4f;
            return aus;
        }

        /// Brandung, stereo, als Schleife
        public static float[] Meer(float sekunden, float rate)
        {
            int blende = (int)(2 * rate), n = (int)(sekunden * rate), ganz = n + blende;
            var d = new float[ganz * 2];
            var z = new Random(3);
            for (int c = 0; c < 2; c++)
            {
                var rausch = new Band(420, rate, .5f);
                var gischt = new Band(3200, rate, .6f);
                for (int i = 0; i < ganz; i++)
                {
                    float t = i / rate, r = R(z);
                    float welle = (float)Math.Pow(.5 + .5 * Math.Sin(TAU * t / 7.1f + c * .7f), 2) * .7f + .3f * (float)Math.Pow(.5 + .5 * Math.Sin(TAU * t / 11.3f + 2), 3);
                    d[i * 2 + c] = rausch.Durch(r) * (.35f + welle) + gischt.Durch(r) * welle * welle * .5f;
                }
            }
            var aus = new float[n * 2];
            Array.Copy(d, aus, aus.Length);
            for (int i = 0; i < blende; i++)
            {
                float k = i / (float)blende, rein = (float)Math.Sqrt(k), raus = (float)Math.Sqrt(1 - k);
                for (int c = 0; c < 2; c++) aus[i * 2 + c] = d[i * 2 + c] * rein + d[(n + i) * 2 + c] * raus;
            }
            return Pegel(aus, .5f);
        }
        /// Tiefer, schwebender Ton unter allem; wird lauter, je näher die Horde ist. Ganze Schwingungen, darum ohne Naht
        public static float[] Druck(float rate)
        {
            int n = (int)(8 * rate);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / rate;
                d[i] = (float)(Math.Sin(TAU * 41 * t) + .8 * Math.Sin(TAU * 43.5 * t) + .35 * Math.Sin(TAU * 61.25 * t) * (.5 + .5 * Math.Sin(TAU * .25 * t)));
            }
            return Pegel(d, .6f);
        }
        /// Schalter der Taschenlampe
        public static float[] Klick(float rate)
        {
            var d = new float[(int)(.05f * rate)];
            var z = new Random(5);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / rate, zwei = t > .018f ? t - .018f : 1; // drücken und einrasten
                d[i] = R(z) * ((float)Math.Exp(-t * 900) + .6f * (float)Math.Exp(-zwei * 700));
            }
            return Pegel(d, .5f);
        }
        /// Funkmast entlädt sich
        public static float[] Entladung(float rate)
        {
            int n = (int)(.9f * rate);
            var d = new float[n];
            var z = new Random(9);
            var band = new Band(2100, rate, .8f);
            float p = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / rate, ab = (float)Math.Exp(-t * 6);
                p += TAU * (58 + 420 * (float)Math.Exp(-t * 22)) / rate;
                d[i] = (float)Math.Sin(p) * ab + band.Durch(R(z)) * (float)Math.Exp(-t * 9) * (R(z) > .2f ? 1.6f : .3f);
            }
            return Pegel(d, .85f);
        }
    }
}
