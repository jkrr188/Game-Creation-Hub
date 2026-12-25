using System;

namespace Basis.Ton
{
    /// <summary>
    /// Klang eines Elektromotors mit Untersetzung, ganz gerechnet: Singen der Wicklung, Heulen der Zahnräder,
    /// Kette und ein leises Surren vom Umrichter. Im Stand ist er still. Dieselbe Bedienung wie <see cref="MotorKlang"/>.
    /// </summary>
    public sealed class ElektroKlang
    {
        public const float Hoechst = 14000f;
        readonly float rate, k1, kKette;
        volatile float zielDreh, zielGas;
        float dreh, gas, last, p1, p2, p3, p4, pKette, tief, kette, schweb;
        uint zufall;

        public ElektroKlang(int abtastrate, int saat = 1)
        {
            if (abtastrate < 8000) throw new ArgumentOutOfRangeException(nameof(abtastrate));
            rate = abtastrate; zufall = unchecked((uint)saat * 2654435761u) | 1u;
            k1 = 1f - (float)Math.Exp(-1.0 / (.018 * rate)); kKette = 1f - (float)Math.Exp(-6.2832 * 900 / rate);
        }
        static float Anteil(float x) => x > 0f ? x < 1f ? x : 1f : 0f;

        /// <param name="drehzahl">0 … <see cref="Hoechst"/></param>
        public void Setze(float drehzahl, float gasNeu) { zielDreh = Anteil(drehzahl / Hoechst); zielGas = Anteil(gasNeu); }

        static float Sin(ref float p, float schritt) { p += schritt; if (p >= 1f) p -= (int)p; float x = p * 2f - 1f; return 4f * x * (1f - (x < 0f ? -x : x)); }

        public void Fuelle(float[] daten)
        {
            for (int i = 0; i < daten.Length; i++)
            {
                dreh += (zielDreh - dreh) * k1; gas += (zielGas - gas) * k1; last += (gas - last) * k1 * .3f;
                zufall ^= zufall << 13; zufall ^= zufall >> 17; zufall ^= zufall << 5; float r = (int)zufall * (1f / 2147483648f);
                float da = Anteil(dreh * 14f), hz = 60f + 1500f * dreh;
                // Wicklung und Zahnräder liegen knapp neben ganzen Vielfachen, dadurch schwebt der Ton leicht
                schweb = Sin(ref p4, 5.3f / rate) * .12f;
                float ton = Sin(ref p1, hz / rate) * (.30f + .35f * last) + Sin(ref p2, hz * 2.013f / rate) * (.10f + .26f * last) + Sin(ref p3, hz * 3.52f / rate) * (.05f + .13f * last) * (1f - .5f * dreh);
                // Kette: raues Rasseln im Takt der Glieder
                float glied = Sin(ref pKette, (25f + 420f * dreh) / rate); kette += (r - kette) * kKette;
                float rau = kette * (.35f + .65f * (glied > 0 ? glied : 0f)) * (.25f + .55f * dreh);
                float x = (ton * (1f + schweb) * (.35f + .65f * last) + rau) * da;
                // warmes Knurren, wenn viel Strom fließt
                tief += (x - tief) * .11f * 48000f / rate; x = x * .62f + tief * (.5f + .6f * last);
                daten[i] = x / (1f + (x < 0f ? -x : x) * .6f) * .62f;
            }
        }
    }
}
