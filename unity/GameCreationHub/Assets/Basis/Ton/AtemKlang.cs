using System;

namespace Basis.Ton
{
    /// <summary>
    /// Atem im Helm: leises Rauschen durch Nase und Mund, ein heller Zug ein und ein dunklerer aus. Wer sich anstrengt, atmet schneller und tiefer.
    /// In langen Sprüngen hält der Fahrer die Luft an, bei der Landung stößt er sie aus. Rein gerechnet, kein neuer Speicher
    /// </summary>
    public sealed class AtemKlang
    {
        const float LANGSAM = .27f, SCHNELL = .62f;  // Züge je Sekunde in Ruhe und voll angestrengt
        const float ANHALTEN = .45f;                 // so lange in der Luft (s), dann hält er an

        readonly float dt, kHuelle;
        float phase, huelle, luftZeit, stoss, tief, mitte1, mitte2, zufallsMass = 1;
        uint wuerfel;

        public AtemKlang(float rate, int saat) { dt = 1f / rate; kHuelle = 1f - (float)Math.Exp(-dt / .03f); wuerfel = (uint)(saat * 7919 + 1); }

        /// <param name="staerke">4 = weich, 14 = hart: Der Aufprall drückt die Luft heraus</param>
        public void Aufprall(float staerke) => stoss = Math.Max(stoss, Math.Min(1f, Math.Max(0f, (staerke - 3f) / 8f)));

        /// <param name="muehe">0 = ruhig, 1 = voll angestrengt</param>
        public float Naechster(float muehe, bool boden)
        {
            wuerfel ^= wuerfel << 13; wuerfel ^= wuerfel >> 17; wuerfel ^= wuerfel << 5;
            float r = (int)wuerfel * (1f / 2147483648f);
            luftZeit = boden ? 0 : luftZeit + dt;
            bool haelt = luftZeit > ANHALTEN;
            if (!haelt) phase += dt * (LANGSAM + (SCHNELL - LANGSAM) * muehe) * zufallsMass;
            if (phase >= 1f) { phase -= 1f; zufallsMass = .88f + .24f * (.5f + .5f * r); } // kein Zug ist wie der andere
            // 0 … 0,40 ein · 0,46 … 0,92 aus · dazwischen kurze Pausen
            bool ein = phase < .43f;
            float q = ein ? phase / .40f : (phase - .46f) / .46f, ziel = q > 0f && q < 1f && !haelt ? 4f * q * (1f - q) * (ein ? .75f : 1f - .35f * q) : 0f;
            stoss -= stoss * dt / .22f;
            if (stoss > .02f) { ziel = Math.Max(ziel, stoss * 2.4f); ein = false; }
            huelle += (ziel - huelle) * kHuelle;
            // Zwei Tiefpässe und ein Hochpass: ein bei etwa 2 kHz, aus bei etwa 900 Hz
            float k = Math.Min(.6f, 6.2832f * (ein ? 2300f : 1050f) * dt);
            mitte1 += (r - mitte1) * k; mitte2 += (mitte1 - mitte2) * k; tief += (mitte2 - tief) * Math.Min(.5f, 6.2832f * 380f * dt);
            return (mitte2 - tief) * huelle * (.55f + .45f * muehe) * (ein ? .8f : 1.15f);
        }
    }
}
