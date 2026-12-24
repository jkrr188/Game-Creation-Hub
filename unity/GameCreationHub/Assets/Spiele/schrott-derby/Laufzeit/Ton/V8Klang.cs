using System;
using Basis.Ton;

namespace Derby
{
    /// Motor des Muscle-Cars, komplett gerechnet: V8 mit ungleicher Zündfolge auf zwei Auspuffrohren (daher das Brabbeln),
    /// Kompressor-Heulen, Schubknallen, dazu Reifen, Wind und Schläge aus Basis/Ton/FahrKlang und Reifenquietschen.
    /// Ohne Unity-Aufrufe. Naechster() läuft im Audio-Faden und legt keinen Speicher an; das Spiel setzt nur die Felder
    public sealed class V8Klang
    {
        public volatile float Drehzahl = 800, Gas, Tempo, Schlupf, Nitro, Innen, Laut = .8f;
        public volatile bool Boden = true, An = true;

        const int TAKT = 32;
        // Welche Zylinderbank zündet (0 links, 1 rechts) und wie kräftig: nie ganz gleich
        static readonly int[] BANK = { 0, 1, 1, 0, 1, 0, 0, 1 };
        static readonly float[] KRAFT = { 1, .92f, 1.08f, .95f, 1.04f, .90f, 1.06f, .98f };
        static readonly float[] ABSTAND = { .125f, .121f, .129f, .124f, .127f, .123f, .128f, .123f };

        readonly FahrKlang fahrt;
        readonly float dt, rate;
        readonly Rohr links, rechts;
        Band kasten, blech, luft, reifen;
        uint zufall;
        int takt, zylinder, reste;
        float n = 800, gas, last, laut, innen, nitro, bis, vorgas, pulsL, pulsR, stossL, stossR;
        float knall, knallTon, heul, quietsch, quietschTon, tiefL, tiefR, bauchL, bauchR, dumpfL, dumpfR;

        public V8Klang(int abtastrate, int saat = 8)
        {
            rate = abtastrate;
            dt = 1f / abtastrate;
            zufall = (uint)saat * 2654435761u | 1;
            fahrt = new FahrKlang(abtastrate, saat + 1);
            links = new Rohr(rate, .0118f, .50f, .30f);
            rechts = new Rohr(rate, .0131f, .50f, .30f);
            kasten.Stelle(86, 1.3f, rate);
            blech.Stelle(1150, 1.1f, rate);
            reifen.Stelle(980, 7, rate);
        }
        public void Aufprall(float staerke) => fahrt.Aufprall(staerke);

        float Rausch()
        {
            zufall ^= zufall << 13;
            zufall ^= zufall >> 17;
            zufall ^= zufall << 5;
            return zufall / 2147483648f - 1;
        }
        static float A(float x) => x > 0 ? x < 1 ? x : 1 : 0; // auch gegen NaN
        static float Sin(float p) => (float)Math.Sin(p * 6.2831853f);

        /// Alle 32 Abtastwerte: Stellwerte nachziehen
        void Regle()
        {
            float t = TAKT * dt, soll = Drehzahl;
            if (!(soll > 650)) soll = 650;
            if (soll > 7200) soll = 7200;
            n += (soll - n) * Math.Min(1, t / .03f);
            gas += (A(Gas) - gas) * Math.Min(1, t / .02f);
            nitro += (A(Nitro) - nitro) * Math.Min(1, t / .06f);
            last += (Math.Min(1.2f, gas * (Boden ? 1 : .4f) + nitro * .3f) - last) * Math.Min(1, t / .04f);
            laut += ((An ? A(Laut) : 0) - laut) * Math.Min(1, t / .06f);
            innen += (A(Innen) - innen) * Math.Min(1, t / .08f);
            vorgas += (gas - vorgas) * Math.Min(1, t / .1f);
            // Gas weg bei hoher Drehzahl: Rest-Gemisch knallt im Auspuff
            if (vorgas - gas > .3f && n > 3200 && reste == 0) reste = 2 + (int)(Math.Abs(Rausch()) * 6);
            if (reste > 0 && gas < .15f && Rausch() > 1 - 24 * t)
            {
                reste--;
                knall = Math.Max(knall, .4f + .6f * Math.Abs(Rausch()));
                knallTon = 0;
            }
            fahrt.Tempo = Tempo;
            fahrt.Boden = Boden;
            fahrt.Schlupf = A(Schlupf) * .3f;
            float q = Boden ? A((Schlupf - .1f) * 1.7f) * A(Math.Abs(Tempo) / 7) : 0;
            quietsch += (q - quietsch) * Math.Min(1, t / .06f);
            luft.Stelle(420 + 700 * last + n * .05f, .8f, rate);
        }

        public void Naechster(out float l, out float r)
        {
            if (--takt <= 0) { takt = TAKT; Regle(); }
            float w = Rausch();
            bis -= n * dt / 120;
            if (bis <= 0)
            {
                bis += ABSTAND[zylinder] * (1 + .015f * Rausch());
                float k = KRAFT[zylinder] * (.34f + .75f * last + .06f * Rausch());
                if (n < 1100) k *= .8f + .5f * Math.Abs(Rausch()); // unrunder Leerlauf mit scharfer Nockenwelle
                if (BANK[zylinder] == 0) stossL += k; else stossR += k;
                zylinder = (zylinder + 1) & 7;
            }
            float kp = Math.Min(.5f, 6.2832f * (110 + n * .06f) * dt);
            pulsL += (stossL - pulsL) * kp;
            stossL -= stossL * kp;
            pulsR += (stossR - pulsR) * kp;
            stossR -= stossR * kp;
            knall -= knall * dt / .02f;
            knallTon += dt * (80 + 220 * knall);
            float peng = knall > .002f ? (Sin(knallTon) + w * .7f) * knall : 0;
            float hell = Math.Min(.7f, 6.2832f * (1300 + 3200 * last + n * .2f + 2200 * knall) * dt);

            float a = links.Naechster(pulsL * 2.2f + pulsL * w * .25f * last + peng), b = rechts.Naechster(pulsR * 2.2f + pulsR * w * .25f * last + peng * .7f);
            bauchL += (a - bauchL) * dt * 150;
            bauchR += (b - bauchR) * dt * 150;
            tiefL += (a - bauchL - tiefL) * hell;
            tiefR += (b - bauchR - tiefR) * hell;
            float summe = tiefL + tiefR;
            float grund = kasten.Naechster(summe) * .55f + blech.Naechster(summe) * .42f * (.45f + last);
            float ansaug = luft.Naechster(w * (.3f + pulsL + pulsR)) * (.04f + .16f * last);
            // Kompressor: Heulen, das mit der Drehzahl steigt; der Nachbrenner zischt dazu
            heul += dt * n * .19f;
            heul -= (int)heul;
            float pfeif = (Sin(heul) + .4f * Sin(heul * 2)) * (.012f + .03f * last) * A(n / 5000) + w * nitro * .10f;
            float motor = Weich(grund * (1 + .7f * last)) * .85f + ansaug + pfeif;

            float f = fahrt.Naechster(), seite = fahrt.Seite;
            if (quietsch > .001f)
            {
                quietschTon += dt * (690 + 240 * quietsch + 55 * w);
                quietschTon -= (int)quietschTon;
                f += (Sin(quietschTon) * .15f + reifen.Naechster(w) * .30f) * quietsch * .5f;
            }
            l = motor + Weich(tiefL * 1.4f) * .30f + f * .85f + seite;
            r = motor + Weich(tiefR * 1.4f) * .30f + f * .85f - seite;
            float k2 = Math.Min(.8f, 6.2832f * 1700 * dt);
            dumpfL += (l - dumpfL) * k2;
            dumpfR += (r - dumpfR) * k2;
            l = Deckel(l + (dumpfL - l) * .55f * innen) * laut;
            r = Deckel(r + (dumpfR - r) * .55f * innen) * laut;
        }

        static float Weich(float x) => x / (1 + (x < 0 ? -x : x) * .6f);
        /// Bis 0,6 unverändert, darüber weich gegen 0,97
        static float Deckel(float x)
        {
            float b = x < 0 ? -x : x;
            if (!(b > .6f)) return b <= .6f ? x : 0;
            b = .6f + .37f * (float)Math.Tanh((b - .6f) / .37f);
            return x < 0 ? -b : b;
        }

        /// Laufzeit im Auspuff mit gedämpfter Rückkehr
        sealed class Rohr
        {
            readonly float[] s;
            readonly int maske, weg;
            readonly float rueck, k;
            float tief;
            int i;

            public Rohr(float rate, float sek, float rueck, float hell)
            {
                int g = 64;
                while (g < sek * rate + 4) g *= 2;
                s = new float[g];
                maske = g - 1;
                weg = (int)(sek * rate);
                this.rueck = rueck;
                k = Math.Min(.95f, hell * 48000 / rate);
            }
            public float Naechster(float x)
            {
                float d = s[(i - weg) & maske];
                tief += (d - tief) * k;
                float y = x - tief * rueck + 1e-18f;
                i = (i + 1) & maske;
                s[i] = y;
                return y + d * .35f;
            }
        }
        /// Zustandsfilter, bleibt auch stabil, wenn die Frequenz wandert
        struct Band
        {
            float g, k, a, u, v;
            public void Stelle(float hz, float guete, float rate)
            {
                g = (float)Math.Tan(Math.PI * Math.Min(.45f, hz / rate));
                k = 1 / guete;
                a = 1 / (1 + g * (g + k));
            }
            public float Naechster(float x)
            {
                float d = x - v, p = a * u + g * a * d, q = v + g * p;
                u = 2 * p - u + 1e-20f;
                v = 2 * q - v;
                return p * k;
            }
        }
    }
}
