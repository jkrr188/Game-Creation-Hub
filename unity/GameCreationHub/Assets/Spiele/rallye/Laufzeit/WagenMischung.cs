using System;
using Basis.Ton;

namespace Rallye
{
    /// Klang des Rallyewagens, komplett gerechnet: Fünfzylinder-Turbo mit ungleichen Abständen im Krümmer, Lader, Abblasventil,
    /// Schubknallen, gerade verzahntes Getriebe, dazu Reifen, Wind und Schläge aus Basis/Ton/FahrKlang.
    /// Ohne Unity-Aufrufe. Naechster() läuft im Audio-Faden und legt keinen Speicher an; das Spiel setzt nur die Felder.
    public sealed class WagenMischung
    {
        public volatile float Drehzahl = 950, Gas, Tempo, Schlupf, Lader, Laut = .8f, Innen; public volatile bool Boden = true, Schaltet;
        /// 0 Schotter, 1 Asphalt (Reifen quietschen), 2 Schnee (dumpf)
        public volatile int Belag;

        const int TAKT = 32; static readonly float[] ABSTAND = { .196f, .204f, .199f, .206f, .195f }, KRAFT = { 1, .68f, 1.22f, .82f, 1.18f }, KRUEMMER = { 1, .82f, 1.16f, .92f, 1.06f }; // fünf Zündungen je zwei Umdrehungen, nie ganz gleich: daher das Trommeln
        readonly FahrKlang fahrt; readonly float rate, dt; uint zufall;
        float n = 950, gas, last, laut, innen, bisZuendung, puls, pulsV, front, riss, knall, knallTon, zisch, zischAlt, laderPhase, radPhase, quietsch, quietschPhase, quietschPhase2, ruhe, gleich, weite = 1, schub, vorgas, tief, tief2, tiefL, tiefR, hoch, bauch; int i0, zylinder, reste; bool warSchalten;
        readonly Rohr lang, kurz; Band kasten, blech, rasseln, ventil, luft, reifen;

        public WagenMischung(int abtastrate, int saat = 5)
        {
            rate = abtastrate; dt = 1 / rate; zufall = (uint)saat * 2654435761u | 1; fahrt = new FahrKlang(abtastrate, saat + 1); lang = new Rohr(rate, .0088f, .52f, .34f); kurz = new Rohr(rate, .0031f, .30f, .45f);
            kasten.Stelle(118, 1.6f, rate); blech.Stelle(1450, 1.1f, rate); rasseln.Stelle(2850, .9f, rate); ventil.Stelle(2600, 1.2f, rate); luft.Stelle(900, .8f, rate); reifen.Stelle(1050, 7, rate);
        }
        public void Aufprall(float staerke) => fahrt.Aufprall(staerke);
        public void Kontakt() => fahrt.Sturz();

        float Rausch() { zufall ^= zufall << 13; zufall ^= zufall >> 17; zufall ^= zufall << 5; return zufall / 2147483648f - 1; }
        static float A(float x) => x > 0 ? x < 1 ? x : 1 : 0; // auch gegen NaN
        /// Sinus als Parabel-Näherung (Phase in Umdrehungen), spart im Ton-Faden ein Vielfaches
        static float Sin(float p)
        {
            p = (p - (float)Math.Floor(p)) * 2 - 1;
            float y = -4 * p * (1 - (p < 0 ? -p : p));
            return y * (.775f + .225f * (y < 0 ? -y : y));
        }

        /// Alle 32 Abtastwerte: Stellwerte nachziehen und entscheiden, was gerade passiert
        void Regle()
        {
            float t = TAKT * dt, soll = Drehzahl; if (!(soll > 700)) soll = 700; if (soll > 8200) soll = 8200; n += (soll - n) * Math.Min(1, t / .018f); float g = Schaltet ? 0 : A(Gas); gas += (g - gas) * Math.Min(1, t / .012f); last += (gas * (Boden ? 1 : .35f) - last) * Math.Min(1, t / .03f);
            ruhe += (A(1 - (n - 950) / 1800) * (1 - gas) - ruhe) * Math.Min(1, t / .1f); // Standgas anheben, sonst geht es unter
            laut += (A(Laut) - laut) * Math.Min(1, t / .05f); innen += (A(Innen) - innen) * Math.Min(1, t / .08f); vorgas += (gas - vorgas) * Math.Min(1, t / .09f);
            // Gas weg bei Ladedruck: Abblasventil zischt, danach knallt unverbranntes Gemisch im Auspuff
            if (vorgas - gas > .25f && Lader > .45f && zisch < .1f && zischAlt <= 0) { zisch = A(Lader); zischAlt = .35f; reste = 3 + (int)(Math.Abs(Rausch()) * 7 * A((n - 3200) / 2500)); } zischAlt -= t; zisch -= zisch * t / .13f;
            if (Schaltet && !warSchalten && n > 4500) { knall = Math.Max(knall, .55f + .3f * Math.Abs(Rausch())); knallTon = 0; } warSchalten = Schaltet;
            schub = A((n - 2600) / 2600) * (1 - A(gas * 5)); if (reste > 0 && gas < .1f && Rausch() > 1 - 26 * t) { reste--; knall = Math.Max(knall, .35f + .65f * Math.Abs(Rausch())); knallTon = 0; }
            fahrt.Tempo = Tempo; fahrt.Boden = Boden; fahrt.Schlupf = A(Schlupf) * (Belag == 0 ? 1 : Belag == 1 ? .25f : .6f); quietsch += ((Belag == 1 && Boden ? A((Schlupf - .12f) * 1.8f) * A(Math.Abs(Tempo) / 8) : 0) - quietsch) * Math.Min(1, t / .06f);
            lang.Stelle(1 + .10f * last); ventil.Stelle(2300 + 1500 * zisch, 1.1f, rate); luft.Stelle(500 + 900 * last + n * .06f, .8f, rate);
        }

        public void Naechster(out float l, out float r)
        {
            if (--i0 <= 0) { i0 = TAKT; Regle(); } float w = Rausch(), dreh = n * dt / 120; // Umdrehungen: ein Arbeitsspiel = zwei

            // Zündungen: jeder Zylinder schiebt einen Druckstoß in den Krümmer
            bisZuendung -= dreh; if (bisZuendung <= 0)
            {
                bisZuendung += ABSTAND[zylinder] * (1 + .012f * Rausch()); float k = KRAFT[zylinder] * (.30f + .70f * last) * (1 + (.09f + .10f * ruhe) * Rausch()) * (n > 7600 && (zylinder & 1) == 0 ? .2f : 1); if (Schaltet) k *= .25f; if (schub > .1f) k *= .6f + .5f * Math.Abs(Rausch());
                pulsV += k; weite = KRUEMMER[zylinder]; front = k * (.40f + .95f * last); riss += k * (.10f + .60f * last); zylinder = (zylinder + 1) % 5;
            }
            float kp = Math.Min(.5f, 6.2832f * (150 + n * .075f) * weite * dt); puls += (pulsV - puls) * kp; pulsV -= pulsV * kp; front -= front * Math.Min(.9f, dt / .00022f); riss -= riss * dt / .0016f;
            knall -= knall * dt / .016f; knallTon += dt * (95 + 260 * knall); float peng = knall > .002f ? (Sin(knallTon) * .9f + w * .8f) * knall : 0;
            float rohr = kurz.Naechster(lang.Naechster(puls * 2.1f + front * .5f + w * riss * .5f + peng * .9f)) ; bauch += (rohr - bauch) * dt * 6.2832f * 28; rohr -= bauch; // Gleichanteil weg
            float hell = Math.Min(.8f, 6.2832f * (900 + 3800 * last + n * .16f + 2500 * knall) * dt); tief += (rohr - tief) * hell; tief2 += (tief - tief2) * hell; float auspuff = tief2 * .85f + (blech.Naechster(rohr) * .34f + rasseln.Naechster(rohr) * .26f) * (.3f + last) + kasten.Naechster(rohr) * .5f;
            // Überdruck steilt sich stärker auf als Unterdruck; der Gleichanteil, der dabei entsteht, kommt wieder heraus
            auspuff *= 1 + .9f * last; auspuff = Weich(auspuff * (1 + .3f * Weich(auspuff))); gleich += (auspuff - gleich) * dt * 6.2832f * 24; auspuff = (auspuff - gleich) * (.50f + .20f * last + 1.05f * ruhe);

            // Ansaugen, Turbopfeifen, Zischen, Getriebe
            float ansaug = luft.Naechster(w * (.25f + puls)) * (.05f + .22f * last) * A(n / 5000); laderPhase += dt * (2400 + 5200 * A(Lader) + n * .12f); laderPhase -= (int)laderPhase; float pfeif = Sin(laderPhase + .1f * w) * A(Lader) * A(Lader) * .030f, ab = ventil.Naechster(w * (.7f + .3f * Sin(zischAlt * 31))) * zisch * .55f;
            radPhase += dt * Math.Abs(Tempo) * 23; radPhase -= (int)radPhase; float getriebe = (Sin(radPhase) + .4f * Sin(radPhase * 2)) * A(Math.Abs(Tempo) / 30) * (.012f + .022f * last);
            float motor = auspuff * .78f + (ansaug + pfeif + ab) * (1 - .25f * innen) + getriebe * (.4f + innen);

            // Reifen und Wind. Auf Asphalt singen rutschende Reifen
            float f = fahrt.Naechster() * .85f, seite = fahrt.Seite; if (Belag == 2) { hoch += (f - hoch) * .09f; f = hoch * 1.5f; } if (quietsch > .001f) { quietschPhase += dt * (780 + 260 * quietsch + 60 * w); quietschPhase -= (int)quietschPhase; quietschPhase2 += dt * (1130 + 300 * quietsch + 90 * w); quietschPhase2 -= (int)quietschPhase2; f += (Sin(quietschPhase) * .10f + Sin(quietschPhase2) * .07f + reifen.Naechster(w) * .32f) * quietsch * .55f; }
            // Innen: Blech hält Höhen ab, der Motor kommt tief durch die Spritzwand
            float mitte = motor * (1 - .15f * innen) + f * (.85f + .25f * innen); l = mitte + seite; r = mitte - seite; float dumpf = .60f * innen, k2 = Math.Min(.8f, 6.2832f * 1900 * dt); tiefL += (l - tiefL) * k2; tiefR += (r - tiefR) * k2; l = Deckel(l + (tiefL - l) * dumpf) * laut; r = Deckel(r + (tiefR - r) * dumpf) * laut;
        }
        static float Weich(float x) { float a = x < 0 ? -x : x; return x / (1 + a * .55f); }
        /// Bis 0,6 unverändert, darüber weich gegen 0,97
        static float Deckel(float x) { float b = x < 0 ? -x : x; if (!(b > .6f)) return b <= .6f ? x : 0; b = .6f + .37f * (float)Math.Tanh((b - .6f) / .37f); return x < 0 ? -b : b; }

        /// Laufzeit im Auspuff mit gedämpfter Rückkehr
        sealed class Rohr
        {
            readonly float[] s; readonly int maske; readonly float grund, rueck, k; float weite, tief; int i;
            public Rohr(float rate, float sek, float rueck, float hell) { int g = 64; while (g < sek * 1.4f * rate + 4) g *= 2; s = new float[g]; maske = g - 1; grund = weite = sek * rate; this.rueck = rueck; k = Math.Min(.95f, hell * 48000 / rate); }
            public void Stelle(float kuerzer) => weite = grund / kuerzer;
            public float Naechster(float x) { int a = (int)weite; float t = weite - a, d = s[(i - a) & maske] * (1 - t) + s[(i - a - 1) & maske] * t; tief += (d - tief) * k; float y = x - tief * rueck + 1e-18f; i = (i + 1) & maske; s[i] = y; return y + d * .35f; }
        }
        /// Zustandsfilter, bleibt auch stabil, wenn die Frequenz wandert
        struct Band
        {
            float g, k, a, u, v; public void Stelle(float hz, float guete, float rate) { g = (float)Math.Tan(Math.PI * Math.Min(.45f, hz / rate)); k = 1 / guete; a = 1 / (1 + g * (g + k)); }
            public float Naechster(float x) { float d = x - v, p = a * u + g * a * d, q = v + g * p; u = 2 * p - u + 1e-20f; v = 2 * q - v; return p * k; }
        }
    }
}
