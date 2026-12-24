using System;

namespace Rausch
{
    /// Rechnet die Klänge der Combo: ein Schlag mit Akkord, der mit jeder Stufe höher klettert, Heilung, Ende der Kette.
    /// Ohne Dateien und ohne Unity-Aufrufe.
    public static class Rauschklang
    {
        const float TAU = 6.2831853f;
        /// Moll-Pentatonik in Halbtönen über dem Grundton, je Combo-Stufe ein Ton
        static readonly int[] LEITER = { 0, 3, 5, 7, 10, 12, 15, 17, 19, 22, 24, 27 };
        const float GRUND = 130.81f; // c

        static float Hoch(float halbtoene) => GRUND * (float)Math.Pow(2, halbtoene / 12);
        static float Ab(float t, float dauer) => t < 0 ? 0 : (float)Math.Exp(-t / dauer * 4.6f);

        /// Sägezahn aus wenigen Obertönen, damit nichts übersteuert oder pfeift
        static float Saege(float phase, int obertoene)
        {
            float s = 0;
            for (int n = 1; n <= obertoene; n++) s += (float)Math.Sin(phase * n) / n;
            return s * .55f;
        }
        static void Ton(float[] d, float rate, float t0, float dauer, float hz, float laut, int obertoene, float schwebung = 0)
        {
            int a = (int)(t0 * rate), n = (int)(dauer * 1.4f * rate);
            for (int i = 0; i < n && a + i < d.Length; i++)
            {
                float t = i / rate, h = Ab(t, dauer) * Math.Min(1, t / .004f) * laut;
                float s = Saege(TAU * hz * t, obertoene);
                if (schwebung > 0) s = (s + Saege(TAU * hz * (1 + schwebung) * t, obertoene)) * .6f;
                d[a + i] += s * h;
            }
        }
        /// Der Schlag darunter: fällt schnell von hoch nach tief
        static void Schlag(float[] d, float rate, float dauer, float von, float nach, float laut)
        {
            float ph = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / rate;
                ph += TAU * (nach + (von - nach) * (float)Math.Exp(-t * 34)) / rate;
                d[i] += (float)Math.Sin(ph) * Ab(t, dauer) * laut;
            }
        }
        /// Laut machen, ohne hart zu kappen; letzte 10 ms ausblenden
        static float[] Fertig(float[] d, float rate, float druck, float spitze)
        {
            float m = 1e-6f;
            for (int i = 0; i < d.Length; i++) { d[i] = (float)Math.Tanh(d[i] * druck); m = Math.Max(m, Math.Abs(d[i])); }
            int aus = (int)(.01f * rate);
            for (int i = 0; i < d.Length; i++) d[i] *= spitze / m * Math.Min(1, (d.Length - 1 - i) / (float)aus);
            return d;
        }

        public static float[] Stufe(int stufe, float rate)
        {
            int s = Math.Max(1, Math.Min(LEITER.Length, stufe));
            float hitze = (s - 1) / 11f;
            var d = new float[(int)((.42f + .25f * hitze) * rate)];
            Schlag(d, rate, .13f + .05f * hitze, 190, 48, .9f);
            float hz = Hoch(LEITER[s - 1]);
            Ton(d, rate, .008f, .24f + .2f * hitze, hz, .42f, 7, .006f);
            Ton(d, rate, .008f, .2f + .2f * hitze, hz * 1.4983f, .25f, 5); // Quinte
            if (s >= 5) Ton(d, rate, .05f, .3f, hz * 2, .22f, 4, .004f); // ab ×5 legt sich die Oktave darüber
            return Fertig(d, rate, 1.5f + hitze, .8f);
        }
        public static float[] Heilung(float rate)
        {
            var d = new float[(int)(.75f * rate)];
            int[] lauf = { 12, 15, 19, 24 };
            for (int i = 0; i < lauf.Length; i++) Ton(d, rate, i * .065f, .4f, Hoch(lauf[i]), .4f, 2);
            return Fertig(d, rate, 1, .55f);
        }
        public static float[] Ende(float rate)
        {
            var d = new float[(int)(.5f * rate)];
            float ph = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / rate;
                ph += TAU * (Hoch(0) * (float)Math.Exp(-t * 2.2f)) / rate;
                d[i] = Saege(ph, 4) * Ab(t, .4f) * Math.Min(1, t / .02f);
            }
            return Fertig(d, rate, 1, .4f);
        }
    }
}
