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

        // ---- Der ganze Körper hört mit. Alles 0 = klingt wie ohne ----
        /// <summary>Über 0 = so laut ist ein Fahrtwind, der mit dem Tempo bis 40 m/s weiter wächst und im Helm anders klingt als außen (<see cref="Innen"/>). 0 = schlichter Wind bis 28 m/s.</summary>
        public volatile float Fahrtwind;
        /// <summary>0 = Ohr im Freien, 1 = im Helm. Nur mit Fahrtwind.</summary>
        public volatile float Innen;
        /// <summary>Der Anlieger drückt dagegen, 0…1: Die Reifen walken die Erde.</summary>
        public volatile float Walken;

        volatile float stossWunsch, sturzWunsch, ritschWunsch, wuchtWunsch, wuchtGuete, abdruckWunsch, vorbeiWunsch, vorbeiSeite, ruckWunsch;
        float wuStark, wuGut, wuZeit = 9, wuPhase, wuHart, abStark, abZeit = 9, voStark, voSeite, voZeit = 9, ruckStark, ruckPhase, innen, walken, ruettelt, ruettelZiel; readonly float dt, kHart, kRuck, kFlatter; int bisRuettel;
        Filter wuFeder, wuErde, wuKlatsch, wuBlech, wuRahmen, wuGabel, abLuft, voLuft, knete, kante, ruckKlack;
        readonly float rate, kZiel, kBoden, kStoss, kStossSchnell, kSturz, kStein, kFlug, kBoe, kAnschlag, kWind;
        float v, s, b, stoss, stossAlt, stossPhase, sturz, scharren, bisStein, stein, flug, boe, boeZiel, anschlag, nachIn, nachStaerke, streu, windTief, windTiefS, nass, federn, kette, hagel, bisGlied, glied, ritsch; bool steinHell;
        int bisBoe; Filter rollen, grollen, schleifen, wind, windSeite, steine, plastik, dumpf, blech, rahmen, feder, matsch, oel, gelenk, metall, folie;
        double stollen;
        uint zufall;

        public FahrKlang(int abtastrate, int saat = 1)
        {
            if (abtastrate < 8000) throw new ArgumentOutOfRangeException(nameof(abtastrate));
            rate = abtastrate; dt = 1f / rate; zufall = unchecked((uint)saat * 2654435761u) | 1u;
            float K(float sek) => 1f - (float)Math.Exp(-1.0 / (sek * rate));
            kZiel = K(.03f); kBoden = K(.008f); kStoss = K(.075f); kStossSchnell = K(.012f); kSturz = K(.38f); kStein = K(.0016f); kFlug = K(.28f); kBoe = K(.35f); kWind = K(1 / (6.2832f * 1100)); kAnschlag = K(.028f);
            grollen.Stelle(85, 1.4f, rate); dumpf.Stelle(260, .8f, rate); blech.Stelle(1900, 5, rate); steine.Stelle(2300, 2.2f, rate); plastik.Stelle(780, 3, rate); rahmen.Stelle(205, 5, rate); feder.Stelle(610, 9, rate);
            kHart = K(.055f); kRuck = K(.035f); kFlatter = K(.045f); wuErde.Stelle(430, .7f, rate); wuKlatsch.Stelle(1250, .8f, rate); wuBlech.Stelle(2350, 9, rate); wuRahmen.Stelle(212, 6, rate); wuGabel.Stelle(655, 8, rate); knete.Stelle(150, 1.1f, rate); ruckKlack.Stelle(1650, 4, rate);
            matsch.Stelle(340, 1.1f, rate); oel.Stelle(1500, .8f, rate); gelenk.Stelle(290, 4, rate); metall.Stelle(2700, 4, rate); folie.Stelle(3200, .9f, rate);
        }

        /// <summary>Landung: bis etwa 5 m/s nur ein dumpfer Tritt in die Erde, darüber arbeitet das Fahrwerk hörbar, ab 8 m/s schlägt es durch.</summary>
        /// <param name="staerke">Aufprall-Geschwindigkeit in m/s; 4 = weich, 14 = hart</param>
        public void Aufprall(float staerke) => stossWunsch = Anteil(staerke / 14f);
        /// <summary>Landung als Körperschall in drei Schichten: Druck im Bauch, arbeitende Federung, Dreck gegen das Schutzblech.</summary>
        /// <param name="guete">1 = genau in den Hang: satt und trocken · 0 = schlecht: hart und metallisch, das Plastik scheppert nach</param>
        public void Aufprall(float staerke, float guete) { wuchtGuete = Anteil(guete); wuchtWunsch = Anteil((.22f + staerke / 14f) * Anteil(staerke / 2f)); } // die meisten Sprünge setzen mit 3 bis 6 m/s auf
        /// <summary>Genau an der Kante los: Die gespannte Federung atmet einmal kurz aus.</summary>
        public void Abdruck(float guete) => abdruckWunsch = .35f + .65f * Anteil(guete);
        /// <summary>Haarscharf vorbei: ein Luftzug auf dieser Seite (−1 = links, 1 = rechts).</summary>
        public void Vorbei(float seite, float guete) { vorbeiSeite = seite < 0 ? -1 : 1; vorbeiWunsch = .4f + .6f * Anteil(guete); }
        /// <summary>Ruck durch Kette und Getriebe, wenn der nächste Gang fasst.</summary>
        public void Ruck(float staerke) => ruckWunsch = Anteil(staerke);
        public void Sturz() => sturzWunsch = 1f;
        /// <summary>Folie von der Brille gerissen: kurzes, helles Ritschen</summary>
        public void Ritsch() => ritschWunsch = 1f;

        static float Anteil(float x) => x > 0f ? x < 1f ? x : 1f : 0f;      // NaN wird 0, sonst bliebe der Filter für immer stumm

        float Rausch() { zufall ^= zufall << 13; zufall ^= zufall >> 17; zufall ^= zufall << 5; return zufall / 2147483648f - 1f; }

        /// <summary>Nächster Abtastwert, ungefähr −1…1.</summary>
        public float Naechster()
        {
            if (stossWunsch > 0) { float w = stossWunsch; stossWunsch = 0; stoss = Math.Max(stoss, w); stossAlt = stoss; stossPhase = 0; anschlag = Anteil((w - .55f) / .35f); nachIn = .10f * rate; nachStaerke = w; streu = Math.Max(streu, w); }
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
            if (Fahrtwind > 0) luft = Wind(r, tempo);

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

            if (wuchtWunsch > 0) { wuStark = Math.Max(wuchtWunsch, wuZeit < .1f ? wuStark : 0); wuchtWunsch = 0; wuGut = wuchtGuete; wuZeit = wuPhase = 0; wuHart = 0; streu = Math.Max(streu, wuStark * (1.1f - .5f * wuGut)); }
            if (wuZeit < .7f) schlag += Wucht(r);
            if (abdruckWunsch > 0) { abStark = abdruckWunsch; abdruckWunsch = 0; abZeit = 0; }
            if (abZeit < .26f) werk += Ausatmen(r);
            if (vorbeiWunsch > 0) { voStark = vorbeiWunsch; voSeite = vorbeiSeite; vorbeiWunsch = 0; voZeit = 0; }
            if (voZeit < .42f) { float z = Luftzug(r); luft += z * .6f; Seite -= z * .6f * voSeite; }
            if (ruckWunsch > 0) { ruckStark = ruckWunsch; ruckWunsch = 0; ruckPhase = 0; }
            if (ruckStark > 1e-4f) { ruckStark -= ruckStark * kRuck; ruckPhase += 74f * dt; werk += ((float)Math.Sin(ruckPhase * 6.2831853f) * .42f + ruckKlack.Band(r) * ruckStark * .55f) * ruckStark; }
            walken += (Anteil(Walken) - walken) * kZiel;
            if (walken > .01f) roll += knete.Band(r) * walken * (.45f + .55f * Math.Max(0f, takt)) * (.3f + .7f * tempo) * .95f; // die Stollen kneten im Takt, der Wall gibt dumpf nach

            return (roll + rutsch) * b + kies * Math.Max(b, hagel) + werk + luft + schlag;
        }

        /// Druck (0 … 0,25 s), Federung (voll nach 45 ms), Dreck (sofort). Der Druck ist übersteuert gerechnet: Seine Obertöne tragen ihn über kleine Lautsprecher
        float Wucht(float r)
        {
            float t = wuZeit, k = wuStark, schlecht = 1f - wuGut; wuZeit += dt;
            wuPhase += (44f + 105f * (float)Math.Exp(-t / .016f)) * dt; if (wuPhase >= 1f) wuPhase -= 1f;
            float huelle = Math.Min(1f, t / .0015f) * (float)Math.Exp(-t / (.062f + .030f * wuGut)), s = (float)Math.Sin(wuPhase * 6.2831853f) * huelle * (1.1f + 2.6f * k);
            float druck = (s / (1f + Math.Abs(s)) + .30f * s * s / (1f + s * s)) * (.20f + .54f * k) * (1f - .25f * schlecht);
            wuFeder.Stelle(880f - 480f * Math.Min(1f, t / .09f), .9f, rate); float hub = t / .045f;
            float feder = wuFeder.Band(r) * hub * (float)Math.Exp(1f - hub) * (.14f + .80f * k);
            float erde = (wuErde.Band(r) * 1.35f + wuKlatsch.Band(r) * (.62f + .30f * schlecht)) * (float)Math.Exp(-t / (.030f + .020f * schlecht)) * (.22f + .92f * k);
            // Schlecht gelandet: Nach 30 ms ist der Federweg zu Ende, Rahmen und Gabel schlagen an, das Schutzblech flattert nach
            if (t >= .030f && t < .030f + dt) wuHart += schlecht * k; if (t >= .105f && t < .105f + dt) wuHart += schlecht * k * .45f;
            wuHart -= wuHart * kHart; float metall = wuHart > 1e-4f ? (wuRahmen.Band(r) * 1.9f + wuGabel.Band(r) * 1.7f + wuBlech.Band(r) * .9f) * wuHart : 0f;
            return druck + feder + erde + metall;
        }
        float Ausatmen(float r)
        {
            float q = abZeit / .26f; abZeit += dt; abLuft.Stelle(620f + 1500f * q, .8f, rate);
            return abLuft.Band(r) * (float)Math.Sin(3.1416f * Math.Sqrt(q)) * (1f - q) * abStark * .95f;
        }
        float Luftzug(float r)
        {
            float q = voZeit / .42f; voZeit += dt; voLuft.Stelle(1150f - 800f * q, 1.1f, rate); float h = (float)Math.Sin(3.1416f * q);
            return voLuft.Band(r) * h * h * h * voStark * (.25f + .75f * Math.Min(1f, v / 18f)) * .95f;
        }
        /// Außen zischt er hell vorbei. Im Helm ist er dunkel, rüttelt in Stößen am Kopf, und ab etwa 80 km/h pfeift die Helmkante leise mit
        float Wind(float r, float tempo)
        {
            innen += (Anteil(Innen) - innen) * kZiel; float x = Math.Min(1.43f, v / 28f);
            if (--bisRuettel <= 0) { bisRuettel = (int)(rate * (.045f + .09f * Math.Abs(Rausch()))); ruettelZiel = Rausch(); } ruettelt += (ruettelZiel - ruettelt) * kFlatter;
            float stoss = 1f + .35f * boe + .75f * innen * Math.Min(1f, x) * ruettelt, hz = (520f + 1000f * x) * (1f - innen) + (130f + 210f * x) * innen;
            wind.Stelle(hz * (1f + .2f * boe), .6f, rate); windSeite.Stelle(hz * 1.2f, .6f, rate); kante.Stelle(720f + 420f * x + 60f * ruettelt, 7f, rate);
            float a = wind.Band(r), c = windSeite.Band(Rausch()); windTief += (a - windTief) * kWind; windTiefS += (c - windTiefS) * kWind;
            float sog = x * x * (.27f + .36f * flug) * Math.Max(.1f, stoss) * (1f + .42f * innen) * Fahrtwind, hell = .35f * (1f - innen), pfiff = Math.Max(0f, x - .75f);
            Seite = (windTiefS * (1f - hell) + c * hell) * sog * .6f;
            return (windTief * (1f - hell) + a * hell) * sog + kante.Band(r) * pfiff * pfiff * innen * .35f;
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
