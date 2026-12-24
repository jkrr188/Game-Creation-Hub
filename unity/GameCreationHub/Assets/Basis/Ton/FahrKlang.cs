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

        /// <summary>Unterschied zwischen links und rechts zum letzten Abtastwert (links = Wert + Seite, rechts = Wert − Seite): Wind strömt an beiden Ohren anders.</summary>
        public float Seite { get; private set; }

        volatile float stossWunsch, sturzWunsch;
        readonly float rate, kZiel, kBoden, kStoss, kStossSchnell, kSturz, kStein, kFlug, kBoe, kAnschlag, kWind;
        float v, s, b, stoss, stossAlt, stossPhase, sturz, scharren, bisStein, stein, flug, boe, boeZiel, anschlag, nachIn, nachStaerke, streu, windTief, windTiefS; bool steinHell;
        int bisBoe; Filter rollen, grollen, schleifen, wind, windSeite, steine, plastik, dumpf, blech, rahmen, feder;
        double stollen;
        uint zufall;

        public FahrKlang(int abtastrate, int saat = 1)
        {
            if (abtastrate < 8000) throw new ArgumentOutOfRangeException(nameof(abtastrate));
            rate = abtastrate; zufall = unchecked((uint)saat * 2654435761u) | 1u;
            float K(float sek) => 1f - (float)Math.Exp(-1.0 / (sek * rate));
            kZiel = K(.03f); kBoden = K(.008f); kStoss = K(.075f); kStossSchnell = K(.012f); kSturz = K(.38f); kStein = K(.0016f); kFlug = K(.28f); kBoe = K(.35f); kWind = K(1 / (6.2832f * 1100)); kAnschlag = K(.028f);
            grollen.Stelle(85, 1.4f, rate); dumpf.Stelle(260, .8f, rate); blech.Stelle(1900, 5, rate); steine.Stelle(2300, 2.2f, rate); plastik.Stelle(780, 3, rate); rahmen.Stelle(205, 5, rate); feder.Stelle(610, 9, rate);
        }

        /// <summary>Landung: bis etwa 5 m/s nur ein dumpfer Tritt in die Erde, darüber arbeitet das Fahrwerk hörbar, ab 8 m/s schlägt es durch.</summary>
        /// <param name="staerke">Aufprall-Geschwindigkeit in m/s; 4 = weich, 14 = hart</param>
        public void Aufprall(float staerke) => stossWunsch = Anteil(staerke / 14f);
        public void Sturz() => sturzWunsch = 1f;

        static float Anteil(float x) => x > 0f ? x < 1f ? x : 1f : 0f;      // NaN wird 0, sonst bliebe der Filter für immer stumm

        float Rausch() { zufall ^= zufall << 13; zufall ^= zufall >> 17; zufall ^= zufall << 5; return zufall / 2147483648f - 1f; }

        /// <summary>Nächster Abtastwert, ungefähr −1…1.</summary>
        public float Naechster()
        {
            if (stossWunsch > 0) { float w = stossWunsch; stossWunsch = 0; stoss = Math.Max(stoss, w); stossAlt = stoss; stossPhase = 0; anschlag = Anteil((w - .55f) / .35f); nachIn = .10f * rate; nachStaerke = w; streu = Math.Max(streu, w); }
            if (sturzWunsch > 0) { sturz = 1; scharren = 0; sturzWunsch = 0; }
            v += (90f * Anteil(Math.Abs(Tempo) / 90f) - v) * kZiel; s += (Anteil(Schlupf) - s) * kZiel; flug += ((Boden ? 0f : 1f) - flug) * kFlug; b += ((Boden ? 1f : 0f) - b) * kBoden;
            float r = Rausch(), tempo = Math.Min(1f, v / 28f);

            // Reifen: Rollgeräusch wird mit dem Tempo heller, die Stollen geben ihm einen Takt (alle 9 cm einer)
            stollen += v / .09 / rate; stollen -= Math.Floor(stollen); float takt = (float)Math.Sin(stollen * 6.2831853);
            rollen.Stelle(260f + 520f * tempo, .9f, rate); float roll = rollen.Band(r) * (.75f + .25f * takt) * (float)Math.Sqrt(tempo) * .20f + grollen.Band(r) * tempo * .9f;
            schleifen.Stelle(620f + 700f * s, 1.3f, rate); float rutsch = (schleifen.Band(r) + r * .10f * s) * s * (.65f + .35f * takt) * (.15f + .85f * Math.Min(1f, v / 8f)) * .62f;
            if (--bisStein <= 0) { bisStein = rate / (2f + 75f * (tempo * (.35f + s) + .5f * streu)) * (.3f + 1.4f * Math.Abs(Rausch())); float w = Math.Abs(Rausch()); stein = (.2f + .8f * w * w) * Math.Max(tempo, streu) * 1.25f; steinHell = Rausch() > -.2f; }
            stein -= stein * kStein; streu -= streu * kFlug * .8f; float kies = (steine.Band(steinHell ? r * stein : 0) + plastik.Band(steinHell ? 0 : r * stein) * 1.5f) * .55f; // hell = Schutzblech und Felge, dunkel = Plastik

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
            // Fahrwerk: Gabel und Dämpfer am Anschlag (Rahmen dröhnt, Metall klackt), 0,1 s später federt alles einmal nach
            if (nachIn > 0 && --nachIn <= 0) { anschlag = Math.Max(anschlag, nachStaerke * nachStaerke * .32f); stossAlt = Math.Max(stossAlt, nachStaerke * .3f); }
            if (anschlag > 1e-4f) { anschlag -= anschlag * kAnschlag; schlag += (rahmen.Band(r) * 2.4f + feder.Band(r) * 1.3f) * anschlag; }
            // Sturz: Metall schrammt über Erde und wird dabei stockend leiser
            if (sturz > 1e-4f) { sturz -= sturz * kSturz; scharren += (11f + 9f * sturz) / rate; if (scharren >= 1) scharren -= 1; float zerr = .45f + .55f * (scharren < .5f ? 1f - scharren * 2f : 0f); schlag += (blech.Band(r) * 1.1f + dumpf.Band(r) * 1.5f) * sturz * zerr; }

            return (roll + rutsch + kies) * b + luft + schlag;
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
