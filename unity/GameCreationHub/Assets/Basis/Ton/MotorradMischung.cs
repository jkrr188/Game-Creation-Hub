using System;

namespace Basis.Ton
{
    /// <summary>
    /// Fertiger Klang eines Motorrads: Motor (<see cref="MotorKlang"/>) + Reifen, Wind, Landung (<see cref="FahrKlang"/>).
    /// Dazu das, was erst im Zusammenspiel entsteht: Hinterrad dreht in der Luft frei, Gasstoß beim Whip,
    /// Echo vom Waldrand, Helm. Rein gerechnet, ohne Unity-Aufrufe; Fuelle läuft im Audio-Thread ohne neuen Speicher.
    /// Das Spiel setzt die Felder je Bild, Sprünge sind erlaubt.
    /// </summary>
    public sealed class MotorradMischung
    {
        const int Takt = 64;                // so oft wird die Drehzahl nachgezogen (1,3 ms)
        const float Leer = .19f;            // Anzeige-Drehzahl im Leerlauf, 1 = kurz vor dem Begrenzer

        /// <summary>Anzeige-Drehzahl 0,19…1, wie sie das Getriebe am Boden vorgibt.</summary>
        public volatile float Drehzahl = Leer;
        public volatile float Gas, Tempo, Schlupf;
        /// <summary>Wie weit das Motorrad in der Luft querliegt, 0…1. Beim Reinlegen gibt der Fahrer einmal kurz Gas.</summary>
        public volatile float Whip;
        /// <summary>0 = Außenkamera, 1 = im Helm: dumpfer, näher, mehr Wind.</summary>
        public volatile float Innen;
        public volatile float Laut = .8f;
        /// <summary>−1 = langer, leiser Dämpfer · 0 = Serie · 1 = offener Rennauspuff. Wirkt auf den Klang, nicht nur auf die Lautstärke.</summary>
        public volatile float Auspuff;
        public volatile bool Boden = true, Schaltet;
        /// <summary>Atem des Fahrers im Helm: 0 = aus, sonst wie sehr er sich anstrengt (bis 1). Nur mit Innen zu hören.</summary>
        public volatile float Atem;
        // ---- Boden und Umgebung, alles 0 = klingt wie ohne ----
        /// <summary>Nässe des Bodens, wie schnell die Federung arbeitet, wie rau der Boden ist, Dreck vom Vordermann: alles 0…1.</summary>
        public volatile float Nass, Federn, Rau, Hagel;
        /// <summary>Schwung nach einem gelungenen Moment, 0…1: Der Motor schiebt hörbar. Walken: Der Anlieger drückt dagegen, 0…1.</summary>
        public volatile float Kick, Walken;
        /// <summary>0 = freies Feld, 1 = mitten im Wald: Die Stämme werfen den Klang dicht und dunkel zurück.</summary>
        public volatile float Wald;

        readonly ElektroKlang strom; // statt des Verbrenners, sonst null
        readonly MotorKlang motor; readonly FahrKlang fahrt; readonly float rate, dt, kLaut, kInnen, kHelm, kEcho, kDuck; readonly float[] teil = new float[Takt], echo; readonly int maske, e1, e2, e3, e4;
        int stelle, i0 = Takt; float n = Leer, gasTraeg, gasVorher, uebermut, whipUhr, halten = 1, gelandet = 1, leise, innen, helmL, helmR, bauch1, bauch2, echoTief, duck, ruhe, wumms; bool schaltete, whipDa; uint wuerfel = 90001; float flatter, ketteZuck, wald, oben0, schub, kick, walken, stille, satz, lueckeZeit = 1; bool warBoden = true; volatile float lueckeWunsch; readonly Nachhall hall;
        readonly AtemKlang atem; readonly bool zwei; volatile bool startet; float startZeit = -1, startPhase, startTief;

        /// <summary>Drehzahl der Kurbelwelle, die gerade zu hören ist (1/min).</summary>
        public float Kurbel { get; private set; }

        /// <param name="zweitakt">Zweitakter: zündet jede Umdrehung, singt und kreischt statt zu bollern</param>
        /// <param name="elektro">Elektromotor, Hubraum zählt dann nicht</param>
        public MotorradMischung(int abtastrate, float hubraum = 450f, int saat = 7, bool zweitakt = false, bool elektro = false)
        {
            if (elektro) strom = new ElektroKlang(abtastrate, saat);
            motor = new MotorKlang(abtastrate, hubraum, saat, zweitakt); fahrt = new FahrKlang(abtastrate, saat + 1); rate = abtastrate; dt = Takt / rate;
            float K(float sek) => 1f - (float)Math.Exp(-1.0 / (sek * rate));
            kLaut = K(.025f); kInnen = K(.06f); kHelm = K(1 / (6.2832f * 1500)); kEcho = K(1 / (6.2832f * 1300)); kDuck = K(.12f); motor.Schaerfe = 1f; fahrt.Fahrtwind = elektro ? .6f : 1f;
            int g = 1024; while (g < rate * .5f) g *= 2; echo = new float[g]; maske = g - 1; e1 = (int)(.127f * rate); e2 = (int)(.171f * rate); e3 = (int)(.293f * rate); e4 = (int)(.367f * rate); hall = new Nachhall(rate); atem = new AtemKlang(rate, saat + 2); zwei = zweitakt;
        }

        /// <param name="staerke">Aufprall-Geschwindigkeit in m/s; 4 = weich, 14 = hart</param>
        public void Aufprall(float staerke) { fahrt.Aufprall(staerke); atem.Aufprall(staerke); }
        /// <param name="guete">1 = genau in den Hang, satt und trocken · 0 = hart und metallisch</param>
        public void Aufprall(float staerke, float guete) { fahrt.Aufprall(staerke, guete); atem.Aufprall(staerke * (1.1f - .4f * Anteil(guete))); }
        /// <summary>Genau an der Kante los, Güte 0…1: Federung atmet aus.</summary>
        public void Abdruck(float guete) { fahrt.Abdruck(guete); lueckeWunsch = .5f + .5f * Anteil(guete); }
        /// <summary>Luftzug, −1 = links, 1 = rechts.</summary>
        public void Vorbei(float seite, float guete) => fahrt.Vorbei(seite, guete);
        /// <summary>Motor aus und neu anlassen: Viertakter mit Anlasser, Zweitakter mit einem Tritt, Elektro schaltet nur ein. Dauert <see cref="AnlassZeit"/>.</summary>
        public void Anlassen() => startet = true;
        public float AnlassZeit => strom != null ? .30f : zwei ? .40f : .55f;
        public void Sturz() => fahrt.Sturz();
        public void Ritsch() => fahrt.Ritsch();

        static float Anteil(float x) => x > 0f ? x < 1f ? x : 1f : 0f;      // auch gegen NaN

        /// Gashand und Drehzahl. Am Boden hängt der Motor am Rad; in der Luft beschleunigt er nur das Rad und jault hoch
        void Regle()
        {
            float gas = Anteil(Gas), soll = Math.Max(Leer, Anteil(Drehzahl)); bool boden = Boden;
            if (startet) { startet = false; startZeit = startPhase = 0; }
            if (startZeit >= 0 && startZeit < AnlassZeit) { gas = 0; soll = n = Leer; }
            // Die Tastatur zieht das Gas im Spiel gemächlich auf. Zu hören ist die Hand am Griff: Sie ist dem Wert ein Stück voraus
            gasTraeg += (gas - gasTraeg) * dt / .06f; float hand = Anteil(gas + (gas - gasTraeg) * (boden ? 1.5f : 3f));
            if (boden && Math.Abs(Tempo) < 1f && soll > .3f) hand = Math.Max(hand, Anteil((soll - .2f) / .6f));     // am Startgatter: Drehzahl ohne Gang

            kick += (Anteil(Kick) - kick) * dt / .03f; walken += (Anteil(Walken) - walken) * dt / .05f;
            if (boden) { whipDa = false; whipUhr = 0; uebermut = 0; gelandet += dt; }
            else
            {
                // Der Reifen löst sich: Das freie Rad jault kurz hoch, dann macht der Fahrer zu, und oben hört man nur noch Wind und Kette
                if (warBoden) uebermut = hand > .4f ? FREI : 0f;
                gelandet = 0; float whip = Anteil(Math.Abs(Whip));
                if (whip > .28f && !whipDa) { whipDa = true; whipUhr = .46f; } else if (whip < .1f) whipDa = false;
                if (hand > .5f && gasVorher <= .5f) uebermut = .8f;                                               // frischer Gasstoß darf bis in den Begrenzer
                if (whipUhr > 0) { whipUhr -= dt; hand = whipUhr > .36f ? 0 : 1; if (whipUhr < .36f) uebermut = .3f; } // zu, dann BRAP
                uebermut -= dt;
            }
            warBoden = boden;
            // Lastwechsel: Beim Aufreißen und Zudrehen strafft sich die Kette mit einem Schlag
            ketteZuck = Math.Max(ketteZuck - ketteZuck * dt / .09f, boden ? Math.Min(1f, Math.Abs(hand - gasVorher) * 2.5f) : 0f);
            gasVorher = hand;
            // Auf rauem Boden hüpft das Hinterrad: Für Augenblicke fehlt der Widerstand, und die Drehzahl zuckt nach oben
            float rau = Anteil(Rau); wuerfel ^= wuerfel << 13; wuerfel ^= wuerfel >> 17; wuerfel ^= wuerfel << 5;
            flatter += ((wuerfel / 4294967296f) * rau * hand - flatter) * dt / .03f; if (boden) soll = Math.Min(1f, soll + .22f * flatter);
            // Bleibt das Gas in der Luft einfach stehen (Tastatur), macht der Fahrer trotzdem zu. Erst die Stille gibt der Landung ihre Wucht
            // Gelandet: erst der Schlag allein, einen Wimpernschlag später reißt der Fahrer das Gas wieder auf
            if (!boden) griff = stille > .5f ? GRIFF : 0f; else if (griff > 0) griff -= dt;
            bool still = boden ? griff > 0 : uebermut <= 0; halten += ((still ? 0f : 1f) - halten) * dt / (boden && !still ? .03f : .07f); stille += ((still ? 1f : 0f) - stille) * dt / (still ? .13f : .03f); hand *= halten;

            // Am Anschlag (Kupplung gezogen, Hinterrad dreht durch, letzter Gang ausgedreht): Der Begrenzer hackt
            oben0 = boden && soll > .985f && hand > .7f ? oben0 + dt : 0;
            if (boden) { float z = oben0 > .12f && strom == null ? 1.03f : Math.Min(1f, soll + .10f * Anteil(Schlupf) * hand); n += (z * (1f - .05f * walken) - n) * Math.Min(1f, dt / (gelandet < .25f ? .045f : .018f)); }
            else
            {
                float oben = gelandet <= 0 && uebermut > FREI ? 1.04f : 1f;                      // nur ein frischer Gasstoß darf in den Begrenzer hacken
                if (n < oben) n = Math.Min(oben, n + hand * hand * (1.25f - n) * dt / .13f); else n += (oben - n) * dt / .30f;
                n -= (1f - hand) * (n - Leer) * dt / .30f;
            }
            ruhe += (Anteil(1f - (n - Leer) * 5f) * (1f - hand) - ruhe) * dt / .08f;        // Standgas etwas anheben, sonst geht das Blubbern unter
            bool wechsel = Schaltet; if (wechsel && !schaltete && boden) motor.Schalten(); if (!wechsel && schaltete && boden && strom == null) { satz = 1; fahrt.Ruck(.35f + .65f * hand); } satz -= satz * dt / .10f; schaltete = wechsel;
            Kurbel = motor.Leerlauf + (n - Leer) / (1f - Leer) * (motor.Begrenzer * .985f - motor.Leerlauf);
            if (strom != null) { Kurbel = (n - Leer) / (1f - Leer) * ElektroKlang.Hoechst; strom.Setze(Kurbel, hand); ruhe = 0; }
            else motor.Auspuff = Auspuff;
            if (strom == null) motor.Setze(Kurbel, hand, boden ? hand : hand * .95f);
            // Motorbremse: Gas zu bei hoher Drehzahl, der Motor grollt und knallt gegen das Rad. In der Luft halb so stark
            schub += (Anteil((n - .30f) * 2.4f) * (1f - hand) * (boden ? 1f : .25f) - schub) * dt / .10f;
            wumms += ((!boden && uebermut > 0 ? hand : 0f) - wumms) * dt / .02f;             // der Gasstoß in der Luft soll knallen
            fahrt.Tempo = Tempo; fahrt.Schlupf = Schlupf; fahrt.Boden = boden; fahrt.Nass = Nass; fahrt.Federn = Federn; fahrt.Hagel = Hagel; fahrt.Innen = Innen; fahrt.Walken = boden ? walken : 0f;
            fahrt.Kette = boden && Math.Abs(Tempo) > 1f ? Math.Min(1f, ketteZuck * .8f + rau * (1f - .6f * hand)) : boden ? 0f : .16f * stille;  // in der Luft läuft die Kette lose mit
        }

        /// <summary>Addiert den Klang auf den Puffer (verschränkte Kanäle). Mehr als zwei Kanäle bekommen links/rechts im Wechsel.</summary>
        public void Fuelle(float[] daten, int kanaele)
        {
            if (kanaele < 1) return;
            for (int i = 0; i + kanaele <= daten.Length; i += kanaele)
            {
                Naechster(out float l, out float r);
                if (kanaele == 1) daten[i] += (l + r) * .5f; else for (int k = 0; k < kanaele; k++) daten[i + k] += (k & 1) == 0 ? l : r;
            }
        }

        public void Naechster(out float l, out float r)
        {
            if (i0 >= Takt) { i0 = 0; Regle(); if (strom != null) strom.Fuelle(teil); else motor.Fuelle(teil); }
            leise += (Math.Min(2f, Math.Max(0f, Laut)) - leise) * kLaut; innen += (Anteil(Innen) - innen) * kInnen;
            float m = teil[i0++], f = fahrt.Naechster(), seite = fahrt.Seite;

            // Eine harte Landung drückt den Motor kurz weg, dadurch wirkt sie schwerer, ohne lauter zu sein
            float schlag = Math.Abs(f); duck += (schlag - duck) * (schlag > duck ? kDuck * 40f : kDuck); if (lueckeWunsch > 0) { lueckeZeit = 0; luecke = lueckeWunsch; lueckeWunsch = 0; }
            lueckeZeit += 1f / rate; if (lueckeZeit < .2f) m *= 1f - .6f * luecke * (float)Math.Sin(3.1416f * lueckeZeit / .2f); // für das Ausatmen der Federung tritt der Motor kurz zurück
            m *= (.86f + .45f * ruhe * (1f - stille) + .32f * wumms + 1.05f * schub + .24f * satz + .22f * kick + .16f * walken) * (1f - LUFT_LEISE * stille) * (1f - .45f * Anteil((duck - .25f) * 1.6f));

            if (startZeit >= 0)
            {
                // Solange der Anlasser dreht, zündet nichts
                float da = Anteil((startZeit - AnlassZeit) / .05f); m = m * da + Anlasser(startZeit); startZeit += 1f / rate; if (startZeit > AnlassZeit + .3f) startZeit = -1;
            }

            // Echo vom Waldrand: ein paar dunkle Rückwürfe, links und rechts verschieden. Im Helm kaum
            echoTief += (m - echoTief) * kEcho; stelle = (stelle + 1) & maske; echo[stelle] = echoTief + 1e-18f;
            float rueck = .15f * (1f - .7f * innen), a = echo[(stelle - e1) & maske], b = echo[(stelle - e2) & maske], c = echo[(stelle - e3) & maske], d = echo[(stelle - e4) & maske];
            if (strom != null) { m *= .78f; f *= 1.7f - .6f * innen; seite *= 1.4f - .4f * innen; }                    // ohne Auspuff hört man Reifen, Kette und Wind
            float mitte = m + f * (1f + .25f * innen); l = mitte + seite + (a + c * .7f) * rueck; r = mitte - seite + (b + d * .7f) * rueck;
            wald += (Anteil(Wald) - wald) * kLaut * .2f; if (wald > .01f) { hall.Naechster(echoTief, out float hl, out float hr); float w = wald * .30f * (1f - .6f * innen); l += hl * w; r += hr * w; }

            // Helm: Höhen gedämpft, dafür kommt der Motor über Rahmen und Körper tief und direkt an
            helmL += (l - helmL) * kHelm; helmR += (r - helmR) * kHelm; bauch1 += (mitte - bauch1) * .024f * 48000f / rate; bauch2 += (bauch1 - bauch2) * .008f * 48000f / rate;
            float dumpf = .68f * innen, tief = (bauch1 - bauch2) * .55f * innen;
            float zug = 0, muehe = Anteil(Atem); if (innen > .01f && muehe > 0) zug = atem.Naechster(muehe, Boden) * ATEM * innen * Math.Min(1f, muehe * 5f);
            l = Deckel(l + (helmL - l) * dumpf + tief + zug) * leise; r = Deckel(r + (helmR - r) * dumpf + tief + zug) * leise;
            if (leise > 1f) { l = Deckel(l); r = Deckel(r); }                              // Regler über 100 %: lauter, aber nie übersteuert
        }

        /// So lange (s) jault das freie Rad nach dem Absprung · so weit tritt der Motor danach in der Luft zurück
        const float FREI = .20f, LUFT_LEISE = .62f;
        /// Nach einer Landung bleibt das Gas noch so lange zu (s)
        const float GRIFF = .09f;
        float luecke, griff;
        const float ATEM = .45f;            // so laut ist der Atem gegen den Motor
        float Anlasser(float t)
        {
            wuerfel ^= wuerfel << 13; wuerfel ^= wuerfel >> 17; wuerfel ^= wuerfel << 5; float r = (int)wuerfel * (1f / 2147483648f), d = AnlassZeit;
            float klack = t < .03f ? r * (float)Math.Exp(-t / .004f) * .20f : 0f;           // Relais oder Kickhebel
            if (strom != null)
            {
                float q = t / (d + .2f); if (q >= 1f) return klack;
                startPhase += (320f + 620f * q) / rate; if (startPhase >= 1f) startPhase -= 1f;
                return klack + (float)Math.Sin(6.2832f * startPhase) * 4f * q * (1f - q) * .035f;
            }
            float ende = Anteil(t / .02f) * Anteil((d + .04f - t) / .06f); if (ende <= 0f) return klack;
            if (zwei)
            {
                // Ein Tritt: Zahnräder surren hoch, der Kolben schiebt die Luft durch
                float z = t / d; startPhase += (60f + 190f * z * (1.6f - z)) / rate; if (startPhase >= 1f) startPhase -= 1f;
                startTief += (r - startTief) * .06f; return klack + ((startPhase - .5f) * .07f + startTief * .45f * (float)Math.Sin(3.1416f * z)) * ende;
            }
            // Anlasser: surrt und kämpft bei jeder Verdichtung
            float druck = (float)Math.Abs(Math.Sin(3.1416f * 9.5f * t)); startPhase += (215f + 45f * (1f - druck) * Anteil(t / .08f)) / rate; if (startPhase >= 1f) startPhase -= 1f;
            double w = 6.2832 * startPhase; startTief += (r - startTief) * .10f;
            return klack + ((float)(Math.Sin(w) + .55 * Math.Sin(2 * w) + .35 * Math.Sin(5 * w)) * .06f + startTief * .22f) * (.45f + .55f * druck) * ende;
        }

        /// Dichter, dunkler Nachhall: vier Verzögerungen, die sich gegenseitig speisen (etwa 1,1 s bis zur Stille)
        sealed class Nachhall
        {
            const float RUECK = .74f;
            readonly float[][] puffer = new float[4][]; readonly int[] stelle = new int[4]; readonly float[] tief = new float[4]; readonly float kTief;
            public Nachhall(float rate) { float[] ms = { 47.3f, 59.9f, 68.9f, 81.7f }; for (int i = 0; i < 4; i++) puffer[i] = new float[(int)(ms[i] * .001f * rate)]; kTief = 1f - (float)Math.Exp(-6.2832f * 1900f / rate); }
            public void Naechster(float x, out float l, out float r)
            {
                float a = Hol(0), b = Hol(1), c = Hol(2), d = Hol(3), halb = (a + b + c + d) * .5f;
                Leg(0, x + (a - halb) * RUECK); Leg(1, x + (b - halb) * RUECK); Leg(2, (c - halb) * RUECK - x); Leg(3, (d - halb) * RUECK + x);
                l = a + c; r = b + d;
            }
            float Hol(int i) { tief[i] += (puffer[i][stelle[i]] - tief[i]) * kTief; return tief[i]; }
            void Leg(int i, float x) { puffer[i][stelle[i]] = x + 1e-18f; if (++stelle[i] >= puffer[i].Length) stelle[i] = 0; }
        }

        /// Bis 0,6 unverändert, darüber weich gegen 0,97: Spitzen bleiben Spitzen, übersteuert wird nie
        static float Deckel(float x) { float b = x < 0 ? -x : x; if (!(b > .6f)) return b <= .6f ? x : 0; b = .6f + .37f * (float)Math.Tanh((b - .6f) / .37f); return x < 0 ? -b : b; }
    }
}
