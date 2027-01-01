using System;

namespace Basis.Ton
{
    /// <summary>
    /// Alles, was außer dem Motor zu hören ist: Reifen auf Erde, Durchdrehen, Fahrtwind, Aufprall, Sturz.
    /// Rein gerechnet, ohne Unity-Aufrufe und ohne neuen Speicher im Audio-Thread. Das Spiel setzt die Felder je Bild.
    /// </summary>
    public sealed class FahrKlang
    {
        /// <summary>Tempo in m/s.</summary>
        public volatile float Tempo;
        /// <summary>0 = Reifen rollt, 1 = dreht voll durch oder rutscht quer.</summary>
        public volatile float Schlupf;
        /// <summary>Reifen am Boden? In der Luft bleibt nur der Wind.</summary>
        public volatile bool Boden = true;

        // ---- Nur für Zweiräder. Alles 0 = klingt wie ohne ----
        /// <summary>Nasser Boden: 0 = trocken, 1 = Schlamm. Das Rollen wird dumpf und schmatzt, Steinchen fliegen kaum noch.</summary>
        public volatile float Nass;
        /// <summary>Wie schnell die Federung arbeitet, 0…1 (1 = sie schießt durch den ganzen Weg).</summary>
        public volatile float Federn;
        /// <summary>Kette schlägt auf die Schwinge, 0…1.</summary>
        public volatile float Kette;
        /// <summary>Erde und Steine vom Vordermann prasseln auf Helm und Plastik, 0…1.</summary>
        public volatile float Hagel;

        /// <summary>Unterschied zwischen links und rechts zum letzten Abtastwert (links = Wert + Seite, rechts = Wert − Seite): Wind strömt an beiden Ohren anders.</summary>
        public float Seite { get; private set; }

        /// <summary>Tiefer Federweg bei der Landung, 0 = ohne (Autos), 1 = Motorrad.</summary>
        public volatile float Wucht;
        volatile float stossWunsch, sturzWunsch, ritschWunsch;
        readonly float rate, kZiel, kBoden, kStoss, kStossSchnell, kSturz, kStein, kFlug, kBoe, kAnschlag, kWind, kWeg;
        float v, s, b, stoss, stossAlt, stossPhase, weg, wegPhase, sturz, scharren, bisStein, stein, flug, boe, boeZiel, anschlag, nachIn, nachStaerke, streu, windTief, windTiefS, nass, federn, kette, hagel, bisGlied, glied, ritsch; bool steinHell;
        int bisBoe; Filter rollen, grollen, schleifen, wind, windSeite, steine, plastik, dumpf, blech, rahmen, feder, matsch, oel, gelenk, metall, folie;
        double stollen;
        uint zufall;

        public FahrKlang(int abtastrate, int saat = 1)
        {
            if (abtastrate < 8000) throw new ArgumentOutOfRangeException(nameof(abtastrate));
            rate = abtastrate; zufall = unchecked((uint)saat * 2654435761u) | 1u;
            float K(float sek) => 1f - (float)Math.Exp(-1.0 / (sek * rate));
            kZiel = K(.03f); kBoden = K(.008f); kStoss = K(.075f); kStossSchnell = K(.012f); kSturz = K(.38f); kStein = K(.0016f); kFlug = K(.28f); kBoe = K(.35f); kWind = K(1 / (6.2832f * 1100)); kAnschlag = K(.028f); kWeg = K(.13f);
            grollen.Stelle(85, 1.4f, rate); dumpf.Stelle(260, .8f, rate); blech.Stelle(1900, 5, rate); steine.Stelle(2300, 2.2f, rate); plastik.Stelle(780, 3, rate); rahmen.Stelle(205, 5, rate); feder.Stelle(610, 9, rate);
            matsch.Stelle(340, 1.1f, rate); oel.Stelle(1500, .8f, rate); gelenk.Stelle(290, 4, rate); metall.Stelle(2700, 4, rate); folie.Stelle(3200, .9f, rate);
        }

        /// <summary>Landung: bis etwa 5 m/s nur ein dumpfer Tritt in die Erde, darüber arbeitet das Fahrwerk hörbar, ab 8 m/s schlägt es durch.</summary>
        /// <param name="staerke">Aufprall-Geschwindigkeit in m/s; 4 = weich, 14 = hart</param>
        public void Aufprall(float staerke) => stossWunsch = Anteil(staerke / 14f);
        public void Sturz() => sturzWunsch = 1f;
        /// <summary>Folie von der Brille gerissen: kurzes, helles Ritschen</summary>
        public void Ritsch() => ritschWunsch = 1f;

        static float Anteil(float x) => x > 0f ? x < 1f ? x : 1f : 0f;      // NaN wird 0, sonst bliebe der Filter für immer stumm

        float Rausch() { zufall ^= zufall << 13; zufall ^= zufall >> 17; zufall ^= zufall << 5; return zufall / 2147483648f - 1f; }

        /// <summary>Nächster Abtastwert, ungefähr −1…1.</summary>
        public float Naechster()
        {
            if (stossWunsch > 0) { float w = stossWunsch; stossWunsch = 0; stoss = Math.Max(stoss, w); stossAlt = stoss; stossPhase = 0; weg = Math.Max(weg, Anteil((w - .25f) / .5f) * Anteil(Wucht)); wegPhase = 0; anschlag = Anteil((w - .55f) / .35f); nachIn = .10f * rate; nachStaerke = w; streu = Math.Max(streu, w); }
            if (sturzWunsch > 0) { sturz = 1; scharren = 0; sturzWunsch = 0; }
            v += (90f * Anteil(Math.Abs(Tempo) / 90f) - v) * kZiel; s += (Anteil(Schlupf) - s) * kZiel; flug += ((Boden ? 0f : 1f) - flug) * kFlug; b += ((Boden ? 1f : 0f) - b) * kBoden;
            nass += (Anteil(Nass) - nass) * kZiel; federn += (Anteil(Federn) - federn) * kZiel; kette += (Anteil(Kette) - kette) * kZiel; hagel += (Anteil(Hagel) - hagel) * kZiel;
            float r = Rausch(), tempo = Math.Min(1f, v / 28f);

            // Reifen: Rollgeräusch wird mit dem Tempo heller, die Stollen geben ihm einen Takt (alle 9 cm einer)
            stollen += v / .09 / rate; stollen -= Math.Floor(stollen); float takt = (float)Math.Sin(stollen * 6.2831853);
            rollen.Stelle((260f + 520f * tempo) * (1f - .4f * nass), .9f, rate); float roll = rollen.Band(r) * (1f - .35f * nass) * (.75f + .25f * takt) * (float)Math.Sqrt(tempo) * .20f + grollen.Band(r) * tempo * .9f;
            schleifen.Stelle(620f + 700f * s, 1.3f, rate); float rutsch = (schleifen.Band(r) + r * .10f * s) * s * (.65f + .35f * takt) * (.15f + .85f * Math.Min(1f, v / 8f)) * .62f;
            if (--bisStein <= 0) { bisStein = rate / (2f + 75f * (tempo * (.35f + s) * (1f - .8f * nass) + .5f * streu + .8f * hagel)) * (.3f + 1.4f * Math.Abs(Rausch())); float w = Math.Abs(Rausch()); stein = (.2f + .8f * w * w) * Math.Max(Math.Max(tempo, streu), hagel) * 1.25f; steinHell = Rausch() > -.2f; }
            stein -= stein * kStein; streu -= streu * kFlug * .8f; float kies = (steine.Band(steinHell ? r * stein : 0) + plastik.Band(steinHell ? 0 : r * stein) * 1.5f) * .55f; // hell = Schutzblech und Felge, dunkel = Plastik
            // Schlamm: Die Stollen ziehen sich einzeln heraus, das schmatzt im Takt
            if (nass > .01f) { float zug = takt > 0 ? takt * takt : 0; roll += matsch.Band(r) * zug * nass * (.25f + .75f * s) * (float)Math.Sqrt(tempo) * .55f; }
            // Fahrwerk in Arbeit: Öl zischt durch die Ventile, Gelenke arbeiten dumpf mit
            float werk = 0;
            if (federn > .01f) werk = oel.Band(r) * federn * federn * .16f + gelenk.Band(r) * federn * .34f;
            // Kette: Glieder klappern in unregelmäßigen Schlägen auf den Schleifer
            if (kette > .01f)
            {
                if (--bisGlied <= 0) { bisGlied = rate / (14f + 26f * tempo) * (.5f + Math.Abs(Rausch())); glied = kette * (.4f + .6f * Math.Abs(Rausch())); }
                glied -= glied * kStein * .5f; werk += metall.Band(r * glied) * .42f;
            }
            if (ritschWunsch > 0) { ritschWunsch = 0; ritsch = 1; }
            if (ritsch > 0) { ritsch -= 1f / (.16f * rate); if (ritsch > 0) werk += folie.Band(r) * ritsch * (1f - ritsch) * 1.1f; }

            // Wind: In der Luft fällt das Rollen weg und die Strömung rauscht frei am Helm vorbei. Böen, damit es nicht wie ein Rauschgenerator steht
            if (--bisBoe <= 0) { bisBoe = (int)(rate * (.10f + .25f * Math.Abs(Rausch()))); boeZiel = Rausch(); } boe += (boeZiel - boe) * kBoe;
            float hz = (300f + 850f * tempo) * (1f + .22f * boe + .25f * flug), sog = tempo * tempo * (.22f + .42f * flug) * (1f + .45f * boe);
            wind.Stelle(hz, .6f, rate); windSeite.Stelle(hz * 1.2f, .6f, rate); windTief += (wind.Band(Rausch()) - windTief) * kWind; windTiefS += (windSeite.Band(Rausch()) - windTiefS) * kWind; // dunkel halten: helles Zischen deckt den Motor zu
            float luft = windTief * sog; Seite = windTiefS * sog * .55f;

            // Aufprall: dumpfer Schlag, der in der Tonhöhe fällt, dazu Erde und kurzes Klacken der Federung
            float schlag = 0; if (stoss > 1e-4f)
            {
                stoss -= stoss * kStoss; stossAlt -= stossAlt * kStossSchnell; stossPhase += (48f + 75f * stossAlt) / rate; if (stossPhase >= 1) stossPhase -= 1;
                schlag = (float)Math.Sin(stossPhase * 6.2831853) * stoss * .95f + dumpf.Band(r) * stoss * .8f + blech.Band(r) * stossAlt * stossAlt * .35f;
            }
            // Federweg: Ganz tief sackt das Gewicht in die Federung, der Ton fällt mit, das Öl presst sich durch die Ventile
            if (weg > 1e-4f) { weg -= weg * kWeg; wegPhase += (34f + 34f * weg) / rate; if (wegPhase >= 1) wegPhase -= 1; schlag += (float)Math.Sin(wegPhase * 6.2831853) * weg * .46f + gelenk.Band(r) * weg * (1f - weg) * 1.1f; }
            // Fahrwerk: Gabel und Dämpfer am Anschlag (Rahmen dröhnt, Metall klackt), 0,1 s später federt alles einmal nach
            if (nachIn > 0 && --nachIn <= 0) { anschlag = Math.Max(anschlag, nachStaerke * nachStaerke * .32f); stossAlt = Math.Max(stossAlt, nachStaerke * .3f); }
            if (anschlag > 1e-4f) { anschlag -= anschlag * kAnschlag; schlag += (rahmen.Band(r) * 2.4f + feder.Band(r) * 1.3f) * anschlag; }
            // Sturz: Metall schrammt über Erde und wird dabei stockend leiser
            if (sturz > 1e-4f) { sturz -= sturz * kSturz; scharren += (11f + 9f * sturz) / rate; if (scharren >= 1) scharren -= 1; float zerr = .45f + .55f * (scharren < .5f ? 1f - scharren * 2f : 0f); schlag += (blech.Band(r) * 1.1f + dumpf.Band(r) * 1.5f) * sturz * zerr; }

            return (roll + rutsch) * b + kies * Math.Max(b, hagel) + werk + luft + schlag;
        }

        /// Zustandsfilter (Bandpass), stabil auch wenn die Frequenz jeden Abtastwert wandert
        struct Filter
        {
            float g, k, a, ic1, ic2, hz;
            public void Stelle(float f, float guete, float rate) { if (Math.Abs(f - hz) < 2f && k > 0) return; hz = f; g = (float)Math.Tan(Math.PI * Math.Min(.45f, f / rate)); k = 1f / guete; a = 1f / (1f + g * (g + k)); }
            public float Band(float x) { float v3 = x - ic2, v1 = a * ic1 + g * a * v3, v2 = ic2 + g * v1; ic1 = 2 * v1 - ic1; ic2 = 2 * v2 - ic2; return v1 * k * 1.6f; }
        }
    }
}
