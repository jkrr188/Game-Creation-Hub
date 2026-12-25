using System;

namespace Basis.Ton
{
    /// Gemeinsames Lautstärke-Ziel aller Spiele. Gemessen wird wie beim Rundfunk (ITU-R BS.1770, lauteste 400 ms, in LUFS), weil gleiche
    /// Spitzen sehr verschieden laut klingen. Die Zahlen gelten am Ohr, also nach der Lautstärke der AudioSource.
    /// Prüfen ohne Unity: `dotnet run -c Release --project unity/werkzeuge/klangtest`
    public static class Lautheit
    {
        /// Eigener Schuss; große Kaliber und Explosionen bis 2 darüber
        public const float SCHUSS = -11;
        /// Eigener Motor bei Vollgas (Maßstab ist das Motocross-Motorrad)
        public const float MOTOR = -13;
        /// Eigener Motor im Leerlauf
        public const float LEERLAUF = -24;
        /// Eigene Handgriffe: Nachladen, Treffer-Töne
        public const float HAND = -21;
        /// Eigene Schritte
        public const float SCHRITT = -26;
        /// Musik unter dem Spiel
        public const float MUSIK = -23;
        /// Wind, Meer, Wald: hörbar, sobald sonst nichts ist
        public const float UMGEBUNG = -29;

        /// Lauteste 400 ms eines Clips in LUFS. Mono zählt doppelt, weil Unity es auf beide Seiten gibt
        public static float Miss(float[] x, int kanaele, float rate)
        {
            int n = x.Length / kanaele, schritt = Math.Max(1, (int)(rate / 10));
            var e = new double[Math.Max(4, n / schritt + 1)];
            // K-Filter: Höhen +4 dB ab 1,7 kHz (Kopf), Bässe unter 38 Hz weg
            double k = Math.Tan(Math.PI * 1681.97 / rate), q = .7071752, vh = 1.584865, vb = 1.258721, n0 = 1 + k / q + k * k;
            double b0 = (vh + vb * k / q + k * k) / n0, b1 = 2 * (k * k - vh) / n0, b2 = (vh - vb * k / q + k * k) / n0;
            double a1 = 2 * (k * k - 1) / n0, a2 = (1 - k / q + k * k) / n0;
            double g = Math.Tan(Math.PI * 38.13547 / rate), p = .5003270, m0 = 1 + g / p + g * g, c1 = 2 * (g * g - 1) / m0, c2 = (1 - g / p + g * g) / m0;
            for (int c = 0; c < kanaele; c++)
            {
                double x1 = 0, x2 = 0, y1 = 0, y2 = 0, z1 = 0, z2 = 0;
                for (int i = 0; i < n; i++)
                {
                    double v = x[i * kanaele + c];
                    double y = b0 * v + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                    double z = y - 2 * y1 + y2 - c1 * z1 - c2 * z2;
                    x2 = x1; x1 = v; y2 = y1; y1 = y; z2 = z1; z1 = z;
                    e[i / schritt] += z * z * (kanaele == 1 ? 2 : 1);
                }
            }
            double best = 0;
            for (int b = 0; b + 4 <= e.Length; b++) best = Math.Max(best, e[b] + e[b + 1] + e[b + 2] + e[b + 3]);
            return (float)(-.691 + 10 * Math.Log10(Math.Max(1e-9, best / (rate * .4))));
        }

        /// Bringt einen Clip auf die gewünschte Lautheit. Spitzen über `spitze` werden weich gerundet, nie abgeschnitten.
        /// Sehr kurze, spitze Klänge erreichen das Ziel nicht ganz: Mehr als das Doppelte wird nicht hineingedrückt
        public static float[] Bringe(float[] x, int kanaele, float rate, float ziel, float spitze = .95f)
        {
            float hoch = 1e-6f, knie = spitze * .7f, rest = spitze - knie, v = 1;
            foreach (float y in x) hoch = Math.Max(hoch, Math.Abs(y));
            var aus = new float[x.Length];
            float ist = Miss(x, kanaele, rate);
            for (int runde = 0; runde < 4; runde++)
            {
                float neu = Math.Min(v * (float)Math.Pow(10, (ziel - ist) / 20), 2 * spitze / hoch);
                if (runde > 0 && Math.Abs(neu / v - 1) < .02f) break;
                v = neu;
                for (int i = 0; i < x.Length; i++)
                {
                    float y = x[i] * v, b = Math.Abs(y);
                    aus[i] = b <= knie ? y : Math.Sign(y) * (knie + rest * (float)Math.Tanh((b - knie) / rest));
                }
                ist = Miss(aus, kanaele, rate);
            }
            return aus;
        }
    }
}
