using System;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Basis.Ton
{
    /// <summary>
    /// Motorklang eines Einzylinder-Viertakters (250–450 cm³), komplett berechnet, ohne Audiodateien.
    ///
    /// Aufbau: Ein Arbeitsspiel (zwei Kurbelumdrehungen) läuft als Phase 0…1. Bei 0 öffnet das Auslassventil
    /// und gibt einen Druckstoß ab, deshalb ist die Grundfrequenz Drehzahl / 120. Der Stoß läuft durch
    /// Krümmer und Dämpfer (zwei Laufzeit-Schleifen). Dazu kommen das Prasseln am Ventil, Ansaugen, Ventiltrieb und Fehlzündungen.
    /// Jedes Arbeitsspiel fällt etwas anders aus, sonst klingt es nach Tongenerator.
    ///
    /// Threads: Setze, Schalten und An dürfen aus jedem Thread kommen. Fuelle und Multipliziere
    /// gehören dem Audio-Thread und legen keinen Speicher an.
    /// </summary>
    public sealed class MotorKlang
    {
        const int Regeltakt = 16;            // alle 16 Abtastwerte werden Filter und Mischung nachgezogen
        const float SchaltDauer = 0.075f;    // Zündunterbrechung beim Gangwechsel (s)
        const float BegrenzerAus = 0.045f;   // Begrenzer: so lange ohne Zündung …
        const float BegrenzerEin = 0.040f;   // … und so lange wieder mit (s)

        readonly float rate, dt;
        readonly float rohr;                 // Rohrlängen-Faktor: kleiner Hubraum = kürzer = heller
        readonly float bauchigkeit;          // 0 = 250er, 1 = 450er (Zweitakt: 125er und 500er)
        readonly bool zwei;                  // Zweitakter
        readonly float proSpiel;             // Drehzahl / proSpiel = Zündungen je Sekunde

        // ---- Übergabe vom Spiel ----
        long stellung;                       // Drehzahl (32 Bit) + Gas (16) + Last (16) in einem Wort, damit nie halb Altes gelesen wird
        int schaltWunsch, schaltGesehen;
        volatile bool an = true;
        volatile float auspuffArt;           // −1 langer Dämpfer … 1 offen

        /// <summary>Mehr Kontrast, 0…1 (0 = wie bisher): unter Last rauer, kräftiger Einsatz nach dem Schalten, Sprotzen beim Gaswegnehmen, der Zweitakter reißt mit einem Kreischen ins Band.</summary>
        public volatile float Schaerfe;

        // ---- geglättete Werte ----
        float drehzahl, gas, last, pegel;
        float zielDrehzahl, zielGas, zielLast;
        readonly float kDrehzahl, kGas, kLast, kPegel, kMisch;
        int bisRegelung;

        // ---- Arbeitsspiel ----
        float phase, taktFaktor = 1f, bummeln, fuellung;
        int naechstesTicken;
        float schaltZeit, begrenzerUhr, begrenzerFaktor = 1f, nachbrand, gasSpitze;
        bool begrenzerSperrt, warAus;
        float knallIn = -1f, knallStaerke;
        float gasTraeg, biss;                // biss: 1 = Klappe gerade aufgerissen, klingt nach etwa 0,2 s ab
        float wechsel = 0.07f; bool zweiter; // jede zweite Zündung etwas schwächer: das Knurren unter Last

        // ---- Klangquellen ----
        Stoss bauch, front, knall;
        float schubRauschen, rissHuelle, rissZiel, kRiss, knallHuelle, tickHuelle, rausch1, klackHuelle;
        readonly float kKnall, kTick, kKlack, kStroemung, kRissAuf, rauschMass;
        float pfeifPhase;

        // ---- Rohre und Filter ----
        readonly Rohr kruemmer, daempfer;
        Filter blech, riss, luftkasten, trichter, zisch, tick1, tick2, tick3, klack;
        float tief1, tief2, kTief, hochEin, hochAus, ansaugTief;
        readonly float kHoch;

        // ---- Mischung: Ziel aus der Regelung, je Abtastwert nachgezogen (sonst hört man die Stufen) ----
        float mAnsaug, zAnsaug, mSchub, zSchub, mTreib = 1f, zTreib = 1f, mMechanik, zMechanik, mPfeif, zPfeif;

        // ---- Charakter des Motors, einmal je Bauart ----
        readonly float hellFaktor, roh, bassAnteil, ausgleich;
        float mBlech = 0.6f, mPrassel = 1f, knallMal = 1f, bass1, bass2; readonly float kBass;

        uint zufall;

        /// <summary>Leerlaufdrehzahl dieses Motors (1/min).</summary>
        public float Leerlauf { get; }
        /// <summary>Ab dieser Drehzahl setzt der Begrenzer die Zündung im Takt aus (1/min).</summary>
        public float Begrenzer { get; }

        /// <param name="abtastrate">Abtastwerte pro Sekunde</param>
        /// <param name="hubraum">250 bis 450 cm³; mehr = tiefer, langsamer, bauchiger</param>
        /// <param name="saat">Zufalls-Start. Je Motorrad eine andere Zahl, sonst laufen zwei Motoren im Gleichklang.</param>
        /// <param name="zweitakt">Zweitakter (125 bis 500 cm³): eine Zündung je Umdrehung, keine Ventile, Resonanzauspuff.</param>
        public MotorKlang(int abtastrate, float hubraum = 450f, int saat = 1, bool zweitakt = false)
        {
            zwei = zweitakt; proSpiel = zweitakt ? 60f : 120f;
            if (abtastrate < 8000) throw new ArgumentOutOfRangeException(nameof(abtastrate));
            rate = abtastrate;
            dt = 1f / rate;
            zufall = unchecked((uint)saat * 2654435761u) ^ 0x9E3779B9u;
            if (zufall == 0) zufall = 1;

            bauchigkeit = Klemme((hubraum - 250f) / 200f, 0f, 1f);
            Leerlauf = 1950f - 200f * bauchigkeit;
            Begrenzer = 13200f - 2000f * bauchigkeit;
            rohr = (0.70f + 0.38f * bauchigkeit) * (1f + 0.025f * Rauschen());
            hellFaktor = 1.30f - 0.42f * bauchigkeit;               // 250er schneidend, 450er dunkel und satt
            roh = 1f; bassAnteil = 0.95f * bauchigkeit; ausgleich = 1f - 0.06f * bauchigkeit;
            if (zwei)
            {
                bauchigkeit = Klemme((hubraum - 125f) / 375f, 0f, 1f);
                Leerlauf = 1900f - 500f * bauchigkeit;
                Begrenzer = 12600f - 4700f * bauchigkeit;
                rohr = 0.50f + 0.56f * bauchigkeit;
                hellFaktor = 1.75f - 0.70f * bauchigkeit;           // 125er giftig und hell
                roh = 1f + 1.1f * bauchigkeit;                      // 500er reißt und spuckt, keine zwei Zündungen gleich
                bassAnteil = 0.55f * bauchigkeit; ausgleich = 0.70f;
            }

            kDrehzahl = Glaettung(0.012f);
            kGas = Glaettung(0.014f);
            kLast = Glaettung(0.025f);
            kPegel = Glaettung(0.07f);
            kMisch = Glaettung(0.004f);
            kKnall = Glaettung(0.0050f);
            kTick = Glaettung(0.0009f);
            kKlack = Glaettung(0.006f);
            kStroemung = Glaettung(0.000035f);
            kRissAuf = Glaettung(0.00012f);
            kRiss = Glaettung(0.002f);
            rauschMass = (float)Math.Sqrt(rate / 48000f);   // gleich lautes Rauschen bei jeder Abtastrate
            kHoch = Glaettung(1f / (6.2832f * 32f));
            kBass = Glaettung(1f / (6.2832f * 130f));

            kruemmer = new Rohr(rate, 0.0060f);
            daempfer = new Rohr(rate, 0.0030f);
            // Ventile, Kette und Kolben regen feste Eigentöne des Gehäuses an
            tick1.Stelle(1850f, 7f, rate);
            tick2.Stelle(3150f, 9f, rate);
            tick3.Stelle(5300f, 8f, rate);
            klack.Stelle(420f, 3f, rate);
            blech.Stelle(1120f / rohr, 0.9f, rate);
            riss.Stelle(1750f / rohr, 0.55f, rate);

            Setze(Leerlauf, 0f, 0f);
            LiesStellung();
            drehzahl = zielDrehzahl;
            Regle();
        }

        // ------------------------------------------------------------------ Spiel-Seite

        /// <summary>Neue Werte vom Spiel. Sprünge sind erlaubt, geglättet wird hier drin.</summary>
        /// <param name="drehzahlNeu">Kurbelwelle in 1/min</param>
        /// <param name="gasNeu">Drosselklappe 0…1</param>
        /// <param name="lastNeu">Wie schwer der Motor zieht, 0…1 (in der Luft oder ausgekuppelt 0)</param>
        public void Setze(float drehzahlNeu, float gasNeu, float lastNeu)
        {
            long wort = (long)BitConverter.SingleToInt32Bits(Klemme(drehzahlNeu, 0f, Begrenzer * 1.08f)) << 32;
            wort |= (long)(ushort)(Klemme(gasNeu, 0f, 1f) * 65535f) << 16;
            wort |= (ushort)(Klemme(lastNeu, 0f, 1f) * 65535f);
            Interlocked.Exchange(ref stellung, wort);
        }

        /// <summary>Gangwechsel: kurze Zündunterbrechung, Klacken des Getriebes, danach voller Einsatz.</summary>
        public void Schalten() => Interlocked.Increment(ref schaltWunsch);

        /// <summary>Zündung. Aus = der Motor verstummt weich, der Synth kostet danach fast nichts.</summary>
        public bool An { get => an; set => an = value; }

        /// <summary>−1 = langer, leiser Dämpfer, 0 = Serie, 1 = offener Rennauspuff.</summary>
        public float Auspuff { get => auspuffArt; set => auspuffArt = Klemme(value, -1f, 1f); }

        /// <summary>
        /// Rechnet die Anzeige-Drehzahl des Browser-Spiels (`b.rev`, 0.19…1) in 1/min um. 1 liegt knapp unter
        /// dem Begrenzer, weil die Automatik dort hochschaltet und sonst vor jedem Gang stottern würde.
        /// </summary>
        public float AusAnteil(float rev) =>
            Leerlauf + (Klemme(rev, 0.19f, 1f) - 0.19f) / 0.81f * (Begrenzer * 0.985f - Leerlauf);

        // ------------------------------------------------------------------ Audio-Seite

        /// <summary>Überschreibt den Puffer. Bei mehreren Kanälen bekommt jeder denselben Wert.</summary>
        public void Fuelle(Span<float> daten, int kanaele = 1)
        {
            int i = 0;
            if (kanaele > 0 && !Stumm())
                for (; i + kanaele <= daten.Length; i += kanaele)
                {
                    float wert = Naechster();
                    for (int k = 0; k < kanaele; k++) daten[i + k] = wert;
                }
            for (; i < daten.Length; i++) daten[i] = 0f;
        }

        /// <summary>
        /// Multipliziert den Klang auf vorhandene Werte. Steckt im Puffer ein Trägersignal aus lauter Einsen,
        /// bleiben Lautstärke, Entfernung und Richtung erhalten, die der Mixer schon eingerechnet hat.
        /// </summary>
        public void Multipliziere(float[] daten, int kanaele = 1)
        {
            int i = 0;
            if (kanaele > 0 && !Stumm())
                for (; i + kanaele <= daten.Length; i += kanaele)
                {
                    float wert = Naechster();
                    for (int k = 0; k < kanaele; k++) daten[i + k] = Klemme(daten[i + k] * wert, -1f, 1f);
                }
            for (; i < daten.Length; i++) daten[i] = 0f;
        }

        bool Stumm() => !an && pegel < 1e-4f;

        float Naechster()
        {
            if (--bisRegelung <= 0) Regle();

            drehzahl += (zielDrehzahl - drehzahl) * kDrehzahl;
            gas += (zielGas - gas) * kGas;
            last += (zielLast - last) * kLast;
            pegel += ((an ? 1f : 0f) - pegel) * kPegel;
            mAnsaug += (zAnsaug - mAnsaug) * kMisch;
            mSchub += (zSchub - mSchub) * kMisch;
            mTreib += (zTreib - mTreib) * kMisch;
            mMechanik += (zMechanik - mMechanik) * kMisch;
            mPfeif += (zPfeif - mPfeif) * kMisch;

            // Weißes Rauschen, dazu eine leicht abgedunkelte Fassung für Gasströmung
            float weiss = Rauschen() * rauschMass;
            rausch1 += (weiss - rausch1) * kStroemung;

            // ---- Kurbelwelle ----
            float schritt = drehzahl * begrenzerFaktor * taktFaktor * dt / proSpiel;
            phase += schritt;
            if (phase >= 1f)
            {
                phase -= 1f;
                NeuesArbeitsspiel();
            }
            Ticken();

            // ---- Auslass: Druckstoß, dann schiebt der Kolben den Rest aus ----
            float stoss = bauch.Naechster() + front.Naechster();
            float aus = Huegel(phase, 0.02f, 0.31f);
            float strom = stoss + aus * fuellung * 0.16f;
            schubRauschen = rausch1 * (stoss * 0.55f + aus * fuellung * 0.10f) * mSchub;

            if (knallIn >= 0f && --knallIn < 0f)
            {
                knall.Anstossen(knallStaerke * 1.7f, 0.00030f, rate);
                knallHuelle += knallStaerke;
                knallStaerke = 0f;
            }
            knallHuelle -= knallHuelle * kKnall;
            float schlag = knall.Naechster() + rausch1 * knallHuelle * 1.3f;

            // Riss: Das Gas verlässt das Ventil mit Schallgeschwindigkeit. Dieses kurze Prasseln je Zündung
            // macht aus dem Brummen ein Knattern; ohne es verschmelzen die Stöße oben zu einem Ton
            rissZiel -= rissZiel * kRiss;
            rissHuelle += (rissZiel - rissHuelle) * kRissAuf;
            float prasseln = riss.Band(weiss * rissHuelle);

            float nachKruemmer = kruemmer.Naechster(strom + schubRauschen + schlag * 0.45f + prasseln * 0.35f);
            float nachDaempfer = daempfer.Naechster(nachKruemmer + schlag * 0.8f);
            float auspuff = nachDaempfer + blech.Band(nachDaempfer) * mBlech + prasseln * 1.5f * mPrassel + schlag * 0.35f;
            hochEin += (auspuff - hochEin) * kHoch;
            auspuff -= hochEin;
            // Laute Druckwellen steilen sich im Rohr auf: mit Last wird der Klang rauer, nicht nur lauter
            auspuff *= mTreib;
            auspuff = Weich(auspuff * (1f + 0.22f * Weich(auspuff)));   // Überdruck steiler als Unterdruck
            tief1 += (auspuff - tief1) * kTief;
            tief2 += (tief1 - tief2) * kTief;

            // Großer Kolben: Der Schlag je Zündung geht in den Bauch, nicht nur ins Ohr
            bass1 += (tief2 - bass1) * kBass; bass2 += (bass1 - bass2) * kBass;

            // ---- Ansaugen: Luftsäule im Luftkasten + Rauschen am Drosselspalt ----
            float sog = Huegel(phase, 0.31f, 0.60f);
            float luft = (-0.55f * sog + weiss * sog * 0.5f) * mAnsaug;
            ansaugTief += (luft - ansaugTief) * kStroemung;
            float ansaug = luftkasten.Band(ansaugTief) * 1.5f + trichter.Band(ansaugTief) * 0.9f + zisch.Band(luft) * 0.35f;

            // ---- Mechanik: Ventile, Kolben, Kette, Zahnräder ----
            tickHuelle -= tickHuelle * kTick;
            klackHuelle -= klackHuelle * kKlack;
            float anreg = weiss * (tickHuelle + 0.035f + 0.05f * Huegel(phase, 0.60f, 0.98f));   // Grundrasseln der Steuerkette, lauter beim Verdichten
            float mechanik = (tick1.Band(anreg) + tick2.Band(anreg) * 0.8f + tick3.Band(anreg) * 0.5f) * mMechanik
                             + klack.Band(rausch1 * klackHuelle) * 0.5f;
            pfeifPhase += schritt * 46f;                    // 23 Zähne am Primärtrieb, zwei Umdrehungen
            if (pfeifPhase >= 1f) pfeifPhase -= (int)pfeifPhase;
            mechanik += Sinus(pfeifPhase) * mPfeif * (0.6f + 0.4f * rausch1);

            float summe = (tief2 * 0.92f + bass2 * bassAnteil) * ausgleich + ansaug + mechanik;
            hochAus += (summe - hochAus) * kHoch;
            return Weich((summe - hochAus) * 0.95f) * pegel;
        }

        // Einmal je Arbeitsspiel, genau wenn das Auslassventil öffnet: Zündet es, und wie kräftig?
        void NeuesArbeitsspiel()
        {
            float dauer = proSpiel / Math.Max(drehzahl, 300f);
            float anteil = drehzahl / Begrenzer;
            float ruhe = Klemme((anteil - 0.15f) * 3f, 0f, 1f);     // im Leerlauf läuft ein Einzylinder deutlich unrunder

            // Mittelwert bleibt 1, damit die Tonhöhe zur Drehzahl passt
            bummeln = bummeln * 0.93f + Rauschen() * 0.0035f * (1f - 0.8f * ruhe);
            taktFaktor = 1f + bummeln + Rauschen() * (0.012f - 0.0055f * ruhe) * roh;

            // Füllung: im Leerlauf wenig, beim Schieben (Gas zu, Drehzahl hoch) etwas weniger, unter Last voll
            float zu = 0.40f - 0.10f * Klemme((anteil - 0.2f) * 3f, 0f, 1f);
            float offen = 0.58f + 0.42f * last;
            float g = 1f - (1f - gas) * (1f - gas);                 // die Klappe wirkt am Anfang am stärksten
            fuellung = zu + (offen - zu) * g;
            fuellung *= 1f + Rauschen() * (0.18f - 0.05f * ruhe) * roh;

            // Die Spülung schwankt mit jedem zweiten Spiel, bei hoher Drehzahl und offener Klappe am stärksten
            zweiter = !zweiter;
            wechsel = Klemme(wechsel + Rauschen() * 0.012f, 0.03f, 0.13f);
            fuellung *= 1f + (zweiter ? wechsel : -wechsel) * ruhe * (0.4f + 0.6f * gas);
            fuellung *= 1f + Schaerfe * 0.16f * Rauschen() * gas * last * ruhe;   // Einzylinder unter Last: keine zwei Schläge gleich, das hört man als Biss
            fuellung *= 1f + 0.30f * biss;                          // Beschleunigerpumpe: fettes Gemisch beim Aufreißen

            // Zweitakter: Mit wenig Gas zündet nur jedes zweite Spiel richtig (Reng-deng-deng), im Resonanzbereich füllt der Auspuff den Zylinder nach
            if (zwei) fuellung *= (1f + (zweiter ? 0.35f : -0.60f) * Klemme(1f - gas * 2.6f, 0f, 1f)) * (0.86f - 0.16f * Schaerfe * gas + (0.42f + 0.20f * Schaerfe) * gas * Klemme((anteil - 0.58f) * (6f + 5f * Schaerfe), 0f, 1f));
            bool schieben = !zwei && gas < 0.10f && anteil > 0.32f;
            if (schieben && Zufall01() < 0.22f + 0.14f * Schaerfe) fuellung *= 0.35f;  // Aussetzer: Gemisch zu mager

            // ---- Begrenzer: taktet nach Zeit, damit er bei gehaltener Drehzahl weiterstottert ----
            if (drehzahl >= Begrenzer * 0.998f)
            {
                begrenzerUhr -= dauer;
                if (begrenzerUhr <= 0f)
                {
                    begrenzerSperrt = !begrenzerSperrt;
                    begrenzerUhr += begrenzerSperrt ? BegrenzerAus : BegrenzerEin;
                    if (begrenzerUhr <= 0f) begrenzerUhr = BegrenzerEin;
                }
            }
            else
            {
                begrenzerSperrt = false;
                begrenzerUhr = 0f;
            }

            bool aus = begrenzerSperrt || schaltZeit > 0f || !an || drehzahl < 300f;
            if (aus) fuellung = 0.13f;                              // Zylinder pumpt nur noch Luft
            else if (warAus && gas > 0.3f)
            {
                fuellung *= 1.22f + 0.16f * Schaerfe;                                  // unverbrannter Rest zündet mit
                if (Zufall01() < 0.75f) PlaneKnall(begrenzerFaktor < 0.99f ? 0.30f + 0.45f * Zufall01() : 0.12f + 0.28f * Zufall01() + 0.35f * Schaerfe, dauer * 0.3f);
            }
            warAus = aus;

            // Druckstoß: der Bauch folgt der Kurbel, die Front wird mit Füllung steiler
            float kurbel = dauer * (0.021f + 0.014f * bauchigkeit);
            float f = Math.Max(0f, fuellung);
            bauch.Anstossen(f * 0.95f, 0.00020f + kurbel * 0.85f, rate);
            front.Anstossen(f * (0.30f + 0.65f * f) * (1f + 0.35f * Rauschen()), (0.00030f - 0.00016f * Math.Min(1f, f)) * (1f + 0.25f * Rauschen()), rate);
            rissZiel = Math.Min(1.1f, rissZiel + f * f * (0.16f + 0.62f * gas + 0.40f * biss) * (1f + 0.30f * Rauschen()));
            kRiss = 1f - (float)Math.Exp(-dt / Math.Min(0.0024f, dauer * 0.13f));

            if (zwei && an && Schaerfe > 0f && gas < 0.10f && anteil > 0.32f && knallIn < 0f && Zufall01() < 0.16f * Schaerfe * nachbrand) PlaneKnall(0.16f + 0.5f * Zufall01() * nachbrand, dauer * Zufall01()); // der Zweitakter spuckt nur ab und zu
            // ---- Knallen beim Gaswegnehmen: Restgemisch verbrennt im heißen Auspuff ----
            if (schieben && an)
            {
                float sprotz = Schaerfe * Klemme(gasSpitze * 1.6f, 0f, 1f);                     // in der ersten halben Sekunde nach Gas zu patscht es dicht
                float chance = (0.05f + (0.55f + 0.5f * sprotz) * nachbrand) * knallMal;
                if (knallIn < 0f && Zufall01() < chance)
                {
                    float w = Zufall01();
                    PlaneKnall((0.20f + 0.22f * sprotz + 1.25f * w * w * w) * (0.45f + 0.55f * nachbrand) * (0.6f + 0.4f * knallMal), dauer * (0.15f + 0.8f * Zufall01()));
                }
            }
        }

        void PlaneKnall(float staerke, float verzug)
        {
            knallStaerke = staerke;
            knallIn = verzug * rate;
        }

        void Ticken()
        {
            // Auslass zu, Einlass zu, Kolbenkippen am Zünd-OT, Auslass auf
            float wann = naechstesTicken == 0 ? 0.035f : naechstesTicken == 1 ? 0.345f : naechstesTicken == 2 ? 0.63f : 0.825f;
            if (phase < wann || (naechstesTicken == 0 && phase > 0.3f)) return;
            float kraft = naechstesTicken == 0 ? 0.45f : naechstesTicken == 1 ? 0.9f : naechstesTicken == 2 ? 0.75f : 0.5f + 0.5f * fuellung;
            tickHuelle += kraft * (0.8f + 0.35f * Rauschen());
            naechstesTicken = (naechstesTicken + 1) & 3;
        }

        // Alles, was nicht je Abtastwert sein muss
        void Regle()
        {
            bisRegelung = Regeltakt;
            LiesStellung();
            const float r = Regeltakt;
            if (klackHuelle < 1e-9f) klackHuelle = 0f;      // sehr kleine Zahlen bremsen die CPU
            if (knallHuelle < 1e-9f) knallHuelle = 0f;
            if (rissZiel < 1e-9f) rissZiel = 0f;
            if (rissHuelle < 1e-9f) rissHuelle = 0f;
            if (tickHuelle < 1e-9f) tickHuelle = 0f;

            int wunsch = Volatile.Read(ref schaltWunsch);
            if (wunsch != schaltGesehen)
            {
                schaltGesehen = wunsch;
                schaltZeit = SchaltDauer;
                klackHuelle += 0.55f;
            }
            else if (schaltZeit > 0f) schaltZeit -= r * dt;

            float anteil = Klemme(drehzahl / Begrenzer, 0f, 1f);
            bool zuendetNicht = schaltZeit > 0f || begrenzerSperrt;

            gasTraeg += (gas - gasTraeg) * r * dt / 0.12f;
            float ruck = Klemme((gas - gasTraeg - 0.08f) * 1.8f, 0f, 1f);
            biss = ruck > biss ? ruck : biss - biss * r * dt / 0.11f;

            // Ohne Zündung fällt die Drehzahl hörbar ab, danach zieht sie wieder an
            begrenzerFaktor += ((begrenzerSperrt ? 0.94f : 1f) - begrenzerFaktor) * r * dt / 0.022f;

            // Nachbrand lädt sich unter Gas auf und entlädt sich beim Schieben
            gasSpitze = Math.Max(gas, gasSpitze - r * dt / 0.35f);
            if (gas > 0.3f && anteil > 0.3f) nachbrand += (anteil - nachbrand) * r * dt / 0.15f;
            else nachbrand -= nachbrand * r * dt / (gasSpitze > 0.3f ? 2.5f : 0.55f);

            // Heißes Gas trägt den Schall schneller: unter Last rücken die Rohrtöne nach oben
            float waerme = 0.35f * anteil + 0.65f * gas * (0.4f + 0.6f * last);
            float schall = 470f + 110f * waerme;
            kruemmer.Stelle(2f * 0.98f * rohr / schall, 0.54f, 0.24f + 0.16f * waerme);
            daempfer.Stelle(2f * 0.37f * rohr * (1f - 0.22f * Math.Max(0f, auspuffArt) + 0.35f * Math.Max(0f, -auspuffArt)) / schall, 0.24f, 0.30f + 0.18f * waerme);

            float hell = 1500f + 1500f * anteil + 4600f * gas * (0.45f + 0.55f * last) + 1800f * biss;
            // Auspuff: Offen kommt das Blech durch und es knallt beim Gaswegnehmen, der lange Dämpfer schluckt alles Helle
            float art = auspuffArt, offen = Math.Max(0f, art), zu = Math.Max(0f, -art);
            hell *= hellFaktor * (1f + 0.55f * offen - 0.58f * zu);
            mBlech = 0.6f + 0.75f * offen - 0.45f * zu;
            mPrassel = (zwei ? 0.85f + 0.15f * roh : 1f) * (1f + 0.7f * offen - 0.72f * zu);
            knallMal = 1f + 0.8f * offen - 0.85f * zu;
            kTief = 1f - (float)Math.Exp(-6.2832f * Math.Min(hell, Math.Min(9000f, rate * 0.4f)) * dt);

            zSchub = 0.6f + 1.3f * gas;
            zTreib = (0.62f + 0.16f * gas * (0.35f + 0.65f * last)) * (1f + 0.16f * offen - 0.30f * zu);
            zAnsaug = zuendetNicht ? 0.06f : (0.14f + 0.86f * gas) * (0.30f + 0.70f * anteil) * (0.70f + 0.25f * biss);
            // Je weiter die Klappe offen ist, desto höher schwingt der Luftkasten
            luftkasten.Stelle((165f + 130f * gas + 45f * anteil) / rohr, 2.2f, rate);
            trichter.Stelle((520f + 260f * gas) / rohr, 2.0f, rate);
            zisch.Stelle(Math.Min(2300f + 900f * gas, rate * 0.4f), 0.8f, rate);

            zMechanik = 0.38f + 0.34f * anteil;
            zPfeif = 0.010f * anteil * anteil * (0.4f + 0.6f * last);
            zTreib *= 1f + 0.10f * Schaerfe * gas * last; zSchub *= 1f + 0.35f * Schaerfe * gas * last; mPrassel *= 1f + 0.35f * Schaerfe * gas * last;
            if (!zwei) return;
            // Birne statt Rohr: starker, heller Nachhall, der den Ton im Resonanzbereich zum Kreischen bringt. Keine Ventile, kaum Mechanik
            float reso = gas * Klemme((anteil - 0.55f) * 5f, 0f, 1f);
            kruemmer.Stelle(2f * 0.72f * rohr / schall, 0.60f + 0.08f * reso, 0.34f + 0.22f * reso);
            daempfer.Stelle(2f * 0.21f * rohr * (1f - 0.22f * offen + 0.35f * zu) / schall, 0.34f, 0.45f + 0.15f * reso);
            kTief = 1f - (float)Math.Exp(-6.2832f * Math.Min(hell + (1400f + 2600f * reso) * (1f - 0.7f * zu), Math.Min(10500f, rate * 0.4f)) * dt);
            zTreib *= 0.92f + 0.40f * reso + Schaerfe * (0.22f * reso - 0.14f * gas * (1f - reso));
            zMechanik *= 0.35f; zPfeif *= 1.6f;
        }

        void LiesStellung()
        {
            long wort = Interlocked.Read(ref stellung);
            zielDrehzahl = BitConverter.Int32BitsToSingle((int)(wort >> 32));
            zielGas = (ushort)(wort >> 16) * (1f / 65535f);
            zielLast = (ushort)wort * (1f / 65535f);
        }

        // ------------------------------------------------------------------ Bausteine

        float Glaettung(float sekunden) => 1f - (float)Math.Exp(-1.0 / (sekunden * rate));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float Rauschen()                                    // xorshift, −1…1
        {
            zufall ^= zufall << 13;
            zufall ^= zufall >> 17;
            zufall ^= zufall << 5;
            return (int)zufall * (1f / 2147483648f);
        }

        float Zufall01() => 0.5f + 0.5f * Rauschen();

        // NaN wird zur unteren Grenze, damit ein kaputter Wert aus dem Spiel nie im Filter landet
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static float Klemme(float x, float von, float bis) => x > von ? (x < bis ? x : bis) : von;

        // Glatter Buckel zwischen zwei Phasen, 0 an den Rändern, 1 in der Mitte
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static float Huegel(float p, float von, float bis)
        {
            if (p <= von || p >= bis) return 0f;
            float x = (p - von) / (bis - von);
            x = 4f * x * (1f - x);
            return x * x;
        }

        // Weiche Begrenzung (tanh-Näherung), verlässt −1…1 nie
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static float Weich(float x)
        {
            if (x >= 3f) return 1f;
            if (x <= -3f) return -1f;
            float q = x * x;
            return x * (27f + q) / (27f + 9f * q);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static float Sinus(float p)                         // Phase 0…1, Parabel-Näherung
        {
            p = p * 2f - 1f;
            return 4f * p * (1f - (p < 0f ? -p : p));
        }

        /// Druckstoß t·e^(−t/τ): zwei Tiefpässe hintereinander, Stöße dürfen sich überlappen.
        struct Stoss
        {
            float a, x, y;

            public void Anstossen(float staerke, float tau, float rate)
            {
                a = 1f - (float)Math.Exp(-1.0 / (tau * rate));
                x += staerke * 2.7183f;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public float Naechster()
            {
                y += (x - y) * a;
                x -= x * a;
                if (x < 1e-12f && y < 1e-12f) x = y = 0f;      // sonst bremsen winzige Zahlen die CPU
                return y;
            }
        }

        /// Bandpass (SVF nach Zavalishin), bleibt stabil, während sich die Frequenz ändert.
        struct Filter
        {
            float g, a1, a2, k, s1, s2;

            public void Stelle(float hz, float guete, float rate)
            {
                g = (float)Math.Tan(Math.PI * Math.Min(hz, rate * 0.45f) / rate);
                k = 1f / guete;
                a1 = 1f / (1f + g * (g + k));
                a2 = g * a1;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public float Band(float ein)
            {
                float v1 = a1 * s1 + a2 * (ein - s2);
                float v2 = s2 + g * v1;
                s1 = 2f * v1 - s1;
                s2 = 2f * v2 - s2 + 1e-18f;
                return v1 * k;
            }
        }

        /// Rohr mit offenem Ende: Die Welle kommt mit umgekehrtem Vorzeichen und dunkler zurück.
        sealed class Rohr
        {
            readonly float[] speicher;
            readonly int maske;
            readonly float rate, kZiel;
            int stelle;
            float laenge, zielLaenge, rueck, daempfung = 0.5f, tief;

            public Rohr(float abtastrate, float maxSekunden)
            {
                rate = abtastrate;
                kZiel = 1f - (float)Math.Exp(-1.0 / (0.02 * abtastrate));
                int n = 16;
                while (n < maxSekunden * abtastrate + 4) n *= 2;
                speicher = new float[n];
                maske = n - 1;
            }

            public void Stelle(float laufzeit, float reflexion, float helligkeit)
            {
                zielLaenge = Klemme(laufzeit * rate - 1f, 1f, maske - 2);
                if (laenge == 0f) laenge = zielLaenge;
                rueck = reflexion;
                daempfung = Math.Min(1f, 1f - (float)Math.Pow(1f - helligkeit, 48000.0 / rate));
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public float Naechster(float ein)
            {
                laenge += (zielLaenge - laenge) * kZiel;
                int ganz = (int)laenge;
                float rest = laenge - ganz;
                float a = speicher[(stelle - ganz) & maske], b = speicher[(stelle - ganz - 1) & maske];
                tief += (a + (b - a) * rest - tief) * daempfung;
                float aus = ein - tief * rueck + 1e-18f;
                stelle = (stelle + 1) & maske;
                speicher[stelle] = aus;
                return aus;
            }
        }
    }
}
