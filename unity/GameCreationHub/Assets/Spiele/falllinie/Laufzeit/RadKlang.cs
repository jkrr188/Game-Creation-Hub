using System;

namespace Falllinie
{
    /// Alles, was an einem Downhill-Rad zu hören ist, komplett gerechnet: Freilauf, Reifen, Wurzeln, Kette, Bremse, Wind, Landung, Sturz.
    /// Ohne Unity-Aufrufe und ohne neuen Speicher im Audio-Faden. Das Spiel setzt die Felder je Bild, Sprünge sind erlaubt
    public sealed class RadKlang
    {
        /// Tempo in m/s · Rau 0 = glatter Boden … 1 = Steinfeld · Schlupf 0…1 · Tritt = Kurbel treibt · Innen 1 = im Helm
        public volatile float Tempo, Rau, Schlupf, Tritt, Bremse, Innen, Laut = .8f;
        public volatile bool Boden = true;

        const int RASTEN = 54, ZAEHNE = 34; const float UMFANG = 2.29f, STOLLEN = .021f;
        readonly float rate, kZiel, kBoden, kFlug, kBoe, kKlick, kRumms, kKette, kStoss, kSturz, kKnack, kHelm;
        volatile float stossWunsch, sturzWunsch, ketteWunsch, tonWunsch, tonHoehe;
        float v, rau, schlupf, tritt, brems, innen, laut, b = 1, flug, boe, boeZiel;
        float rast, klick, stollen, rumms, rummsPhase, rummsHz = 95, kette, zahn, stoss, stossPhase, anschlag, sturz, scharren, knack, quietsch, ton, tonPhase, tonHz = 880, helmL, helmR;
        int bisRumms, bisKnack, bisBoe; uint zufall;
        Filter fKlick, fKlick2, fRollen, fTief, fKnack, fKette, fKette2, fSchleif, fBremse, fTon, fWind, fWind2, fDumpf, fBlech;

        public RadKlang(int abtastrate, int saat = 3)
        {
            if (abtastrate < 8000) throw new ArgumentOutOfRangeException(nameof(abtastrate));
            rate = abtastrate; zufall = unchecked((uint)saat * 2654435761u) | 1u; float K(float sek) => 1f - (float)Math.Exp(-1.0 / (sek * rate));
            kZiel = K(.03f); kBoden = K(.008f); kFlug = K(.25f); kBoe = K(.35f); kKlick = K(.0011f); kRumms = K(.028f); kKette = K(.011f); kStoss = K(.07f); kSturz = K(.35f); kKnack = K(.002f); kHelm = K(1 / (6.2832f * 1700));
            fKlick.Stelle(3400, 4, rate); fKlick2.Stelle(5600, 5, rate); fTief.Stelle(120, 1, rate); fKnack.Stelle(1900, 1.6f, rate); fKette.Stelle(1550, 5, rate); fKette2.Stelle(2900, 6, rate);
            fSchleif.Stelle(900, 1.1f, rate); fBremse.Stelle(2400, 1.2f, rate); fDumpf.Stelle(240, .8f, rate); fBlech.Stelle(1700, 5, rate); fTon.Stelle(1180, 30, rate);
        }

        /// 4 = weich, 12 = hart (m/s senkrecht zum Boden)
        public void Aufprall(float staerke) => stossWunsch = Anteil(staerke / 13f);
        /// Kette schlägt gegen die Strebe, 0…1
        public void Kettenschlag(float staerke) => ketteWunsch = Math.Max(ketteWunsch, Anteil(staerke));
        public void Sturz() => sturzWunsch = 1;
        /// Kurzer Glockenton für Tor, Start und Ziel
        public void Glocke(float hz, float staerke = .5f) { tonHoehe = hz; tonWunsch = Anteil(staerke); }

        static float Anteil(float x) => x > 0f ? x < 1f ? x : 1f : 0f; // NaN wird 0
        float Rausch() { zufall ^= zufall << 13; zufall ^= zufall >> 17; zufall ^= zufall << 5; return zufall / 2147483648f - 1f; }

        public void Naechster(out float links, out float rechts)
        {
            Ereignisse(); v += (40f * Anteil(Math.Abs(Tempo) / 40f) - v) * kZiel; rau += (Anteil(Rau) - rau) * kZiel; schlupf += (Anteil(Schlupf) - schlupf) * kZiel; tritt += (Anteil(Tritt) - tritt) * kZiel;
            brems += (Anteil(Bremse) - brems) * kZiel; innen += (Anteil(Innen) - innen) * kZiel; laut += (Anteil(Laut) - laut) * kZiel; b += ((Boden ? 1f : 0f) - b) * kBoden; flug += ((Boden ? 0f : 1f) - flug) * kFlug;
            float r = Rausch(), tempo = Math.Min(1f, v / 22f), mitte = 0;

            // Freilauf: 54 Rasten je Umdrehung. Bei 50 km/h schnurrt er, langsam tickt er. Beim Treten ist er still
            rast += v / UMFANG * RASTEN / rate; if (rast >= 1f) { rast -= (float)Math.Floor(rast); klick = 1f - .25f * Math.Abs(Rausch()); }
            klick -= klick * kKlick; float frei = (1f - tritt) * Math.Min(1f, v * .5f); mitte += (fKlick.Band(r * klick) * .9f + fKlick2.Band(r * klick) * .6f + klick * klick * .02f) * frei * (.32f - .14f * tempo);

            // Reifen auf Waldboden: weiches Rauschen, die Stollen summen mit, dazu knacken Nadeln und Zweige
            stollen += v / STOLLEN / rate; stollen -= (float)Math.Floor(stollen); float summ = Dreieck(stollen);
            fRollen.Stelle(190f + 420f * tempo, .8f, rate); float roll = fRollen.Band(r) * (float)Math.Sqrt(tempo) * .30f + summ * tempo * .018f * (.6f + rau) + fTief.Band(r) * tempo * .5f;
            if (--bisKnack <= 0) { bisKnack = (int)(rate / (1.5f + 26f * tempo) * (.3f + 1.4f * Math.Abs(Rausch()))); float w = Rausch(); knack = w * w * w * w * Math.Min(1f, tempo * 2f); }
            knack -= knack * kKnack; roll += fKnack.Band(r * knack) * .9f;

            // Wurzeln und Steine: dumpfe Schläge in den Reifen, alle halbe bis ganze Meter einer; jeder lässt die Kette klappern
            if (--bisRumms <= 0)
            {
                bisRumms = (int)(rate * (.35f + .75f * Math.Abs(Rausch())) / Math.Max(3f, v));
                if (rau > .3f && v > 1.5f && b > .5f) { float w = rau * (.45f + .55f * Math.Abs(Rausch())) * Math.Min(1f, .35f + tempo); rumms = Math.Max(rumms, w); rummsPhase = 0; rummsHz = 78f + 48f * Math.Abs(Rausch()); if (w > .5f) kette = Math.Max(kette, w * .7f); }
            }
            if (rumms > 1e-4f) { rumms -= rumms * kRumms; rummsPhase += rummsHz * (1f + rumms) / rate; if (rummsPhase >= 1f) rummsPhase -= 1f; roll += Sinus(rummsPhase) * rumms * .55f + fDumpf.Band(r) * rumms * .4f; }

            // Rutschen und Bremsen: Scheibe schleift, bei fester Bremse singt sie leise und schwankend
            roll += fSchleif.Band(r) * schlupf * Math.Min(1f, v / 6f) * .75f; mitte += roll * b;
            float reibt = brems * Math.Min(1f, v / 5f); quietsch += ((reibt > .62f && v > 3f ? reibt : 0f) - quietsch) * kFlug * .6f;
            tonPhaseB += (1130f + 60f * boe) / rate; if (tonPhaseB >= 1f) tonPhaseB -= 1f; mitte += fBremse.Band(r) * reibt * .10f + (Sinus(tonPhaseB) * .5f + fTon.Band(r) * .5f) * quietsch * .055f;

            // Kette: leises Surren beim Treten, Klappern bei Schlägen
            zahn += tritt * Math.Min(1.8f, .3f + v * .12f) * ZAEHNE / rate; if (zahn >= 1f) zahn -= 1f; mitte += (Dreieck(zahn) * .012f + fKette2.Band(r) * .03f * (zahn < .25f ? 1f : .2f)) * tritt;
            if (kette > 1e-4f) { kette -= kette * kKette; mitte += (fKette.Band(r) * 1.2f + fKette2.Band(r) * .8f) * kette * .5f; }

            // Wind: wächst mit dem Quadrat des Tempos, in der Luft fällt das Rollen weg und er rauscht frei. Böen, beide Ohren verschieden
            if (--bisBoe <= 0) { bisBoe = (int)(rate * (.12f + .3f * Math.Abs(Rausch()))); boeZiel = Rausch(); } boe += (boeZiel - boe) * kBoe;
            float hz = (260f + 620f * tempo) * (1f + .2f * boe + .2f * flug), sog = tempo * tempo * (.34f + .30f * flug) * (1f + .4f * boe) * (1f + .35f * innen);
            fWind.Stelle(hz, .6f, rate); fWind2.Stelle(hz * 1.17f, .6f, rate); float wl = fWind.Band(Rausch()) * sog, wr = fWind2.Band(Rausch()) * sog;

            mitte += Schlaege(r); float ping = 0; if (ton > 1e-4f) { ton -= ton * kStoss * .28f; tonPhase += tonHz / rate; if (tonPhase >= 1f) tonPhase -= 1f; ping = (Sinus(tonPhase) + .3f * Sinus(tonPhase * 2f % 1f)) * ton * .22f; }

            // Im Helm klingt das Rad dumpfer, der Wind näher
            links = mitte + wl; rechts = mitte + wr; helmL += (links - helmL) * kHelm; helmR += (rechts - helmR) * kHelm; float zu = .55f * innen;
            links = Deckel((links + (helmL - links) * zu + ping) * laut); rechts = Deckel((rechts + (helmR - rechts) * zu + ping) * laut);
        }
        float tonPhaseB;

        void Ereignisse()
        {
            if (stossWunsch > 0) { stoss = Math.Max(stoss, stossWunsch); anschlag = Anteil((stossWunsch - .5f) * 2.5f); kette = Math.Max(kette, stossWunsch); stossPhase = 0; stossWunsch = 0; }
            if (ketteWunsch > 0) { kette = Math.Max(kette, ketteWunsch); ketteWunsch = 0; }
            if (sturzWunsch > 0) { sturz = 1; scharren = 0; sturzWunsch = 0; }
            if (tonWunsch > 0) { ton = tonWunsch; tonHz = tonHoehe; tonPhase = 0; tonWunsch = 0; }
        }
        float Schlaege(float r)
        {
            float y = 0;
            if (stoss > 1e-4f) { stoss -= stoss * kStoss; stossPhase += (52f + 60f * stoss) / rate; if (stossPhase >= 1f) stossPhase -= 1f; y += Sinus(stossPhase) * stoss * .75f + fDumpf.Band(r) * stoss * .7f; }
            if (anschlag > 1e-4f) { anschlag -= anschlag * kRumms; y += fBlech.Band(r) * anschlag * .9f; } // Federung schlägt durch
            if (sturz > 1e-4f) { sturz -= sturz * kSturz; scharren += (10f + 9f * sturz) / rate; if (scharren >= 1f) scharren -= 1f; y += (fBlech.Band(r) * .9f + fDumpf.Band(r) * 1.4f) * sturz * (.4f + .6f * (scharren < .5f ? 1f - 2f * scharren : 0f)); }
            return y;
        }

        static float Sinus(float p) { p = p * 2f - 1f; float y = -4f * p * (1f - (p < 0f ? -p : p)); return y * (.775f + .225f * (y < 0 ? -y : y)); }
        static float Dreieck(float p) => p < .5f ? 4f * p - 1f : 3f - 4f * p;
        static float Deckel(float x) => x > -10f && x < 10f ? .95f * (float)Math.Tanh(x) : 0f;

        /// Zustandsfilter (Bandpass), stabil auch bei wandernder Frequenz
        struct Filter
        {
            float g, k, a, ic1, ic2, hz;
            public void Stelle(float f, float guete, float rate) { if (Math.Abs(f - hz) < 2f && k > 0) return; hz = f; g = (float)Math.Tan(Math.PI * Math.Min(.45f, f / rate)); k = 1f / guete; a = 1f / (1f + g * (g + k)); }
            public float Band(float x) { float v3 = x - ic2, v1 = a * ic1 + g * a * v3, v2 = ic2 + g * v1; ic1 = 2 * v1 - ic1 + 1e-18f; ic2 = 2 * v2 - ic2; return v1 * k * 1.6f; }
        }
    }
}
