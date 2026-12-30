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
        public volatile bool Boden = true, Schaltet;
        // ---- Boden und Umgebung, alles 0 = klingt wie ohne ----
        /// <summary>Nässe des Bodens, wie schnell die Federung arbeitet, wie rau der Boden ist, Dreck vom Vordermann: alles 0…1.</summary>
        public volatile float Nass, Federn, Rau, Hagel;
        /// <summary>0 = freies Feld, 1 = mitten im Wald: Die Stämme werfen den Klang dicht und dunkel zurück.</summary>
        public volatile float Wald;

        readonly ElektroKlang strom; // statt des Verbrenners, sonst null
        readonly MotorKlang motor; readonly FahrKlang fahrt; readonly float rate, dt, kLaut, kInnen, kHelm, kEcho, kDuck; readonly float[] teil = new float[Takt], echo; readonly int maske, e1, e2, e3, e4;
        int stelle, i0 = Takt; float n = Leer, gasTraeg, gasVorher, uebermut, whipUhr, halten = 1, gelandet = 1, leise, innen, helmL, helmR, bauch1, bauch2, echoTief, duck, ruhe, wumms; bool schaltete, whipDa; uint wuerfel = 90001; float flatter, ketteZuck, wald; readonly Nachhall hall;

        /// <summary>Drehzahl der Kurbelwelle, die gerade zu hören ist (1/min).</summary>
        public float Kurbel { get; private set; }

        /// <param name="zweitakt">Zweitakter: zündet jede Umdrehung, singt und kreischt statt zu bollern</param>
        /// <param name="elektro">Elektromotor, Hubraum zählt dann nicht</param>
        public MotorradMischung(int abtastrate, float hubraum = 450f, int saat = 7, bool zweitakt = false, bool elektro = false)
        {
            if (elektro) strom = new ElektroKlang(abtastrate, saat);
            motor = new MotorKlang(abtastrate, hubraum, saat, zweitakt); fahrt = new FahrKlang(abtastrate, saat + 1); rate = abtastrate; dt = Takt / rate;
            float K(float sek) => 1f - (float)Math.Exp(-1.0 / (sek * rate));
            kLaut = K(.025f); kInnen = K(.06f); kHelm = K(1 / (6.2832f * 1500)); kEcho = K(1 / (6.2832f * 1300)); kDuck = K(.12f);
            int g = 1024; while (g < rate * .5f) g *= 2; echo = new float[g]; maske = g - 1; e1 = (int)(.127f * rate); e2 = (int)(.171f * rate); e3 = (int)(.293f * rate); e4 = (int)(.367f * rate); hall = new Nachhall(rate);
        }

        /// <param name="staerke">Aufprall-Geschwindigkeit in m/s; 4 = weich, 14 = hart</param>
        public void Aufprall(float staerke) => fahrt.Aufprall(staerke);
        public void Sturz() => fahrt.Sturz();
        public void Ritsch() => fahrt.Ritsch();

        static float Anteil(float x) => x > 0f ? x < 1f ? x : 1f : 0f;      // auch gegen NaN

        /// Gashand und Drehzahl. Am Boden hängt der Motor am Rad; in der Luft beschleunigt er nur das Rad und jault hoch
        void Regle()
        {
            float gas = Anteil(Gas), soll = Math.Max(Leer, Anteil(Drehzahl)); bool boden = Boden;
            // Die Tastatur zieht das Gas im Spiel gemächlich auf. Zu hören ist die Hand am Griff: Sie ist dem Wert ein Stück voraus
            gasTraeg += (gas - gasTraeg) * dt / .06f; float hand = Anteil(gas + (gas - gasTraeg) * (boden ? 1.5f : 3f));
            if (boden && Math.Abs(Tempo) < 1f && soll > .3f) hand = Math.Max(hand, Anteil((soll - .2f) / .6f));     // am Startgatter: Drehzahl ohne Gang

            if (boden) { whipDa = false; whipUhr = 0; uebermut = 0; gelandet += dt; }
            else
            {
                gelandet = 0; float whip = Anteil(Math.Abs(Whip));
                if (whip > .28f && !whipDa) { whipDa = true; whipUhr = .46f; } else if (whip < .1f) whipDa = false;
                if (hand > .5f && gasVorher <= .5f) uebermut = 1.1f;                                               // frischer Gasstoß darf bis in den Begrenzer
                if (whipUhr > 0) { whipUhr -= dt; hand = whipUhr > .36f ? 0 : 1; if (whipUhr < .36f) uebermut = .3f; } // zu, dann BRAP
                uebermut -= dt;
            }
            // Lastwechsel: Beim Aufreißen und Zudrehen strafft sich die Kette mit einem Schlag
            ketteZuck = Math.Max(ketteZuck - ketteZuck * dt / .09f, boden ? Math.Min(1f, Math.Abs(hand - gasVorher) * 2.5f) : 0f);
            gasVorher = hand;
            // Auf rauem Boden hüpft das Hinterrad: Für Augenblicke fehlt der Widerstand, und die Drehzahl zuckt nach oben
            float rau = Anteil(Rau); wuerfel ^= wuerfel << 13; wuerfel ^= wuerfel >> 17; wuerfel ^= wuerfel << 5;
            flatter += ((wuerfel / 4294967296f) * rau * hand - flatter) * dt / .03f; if (boden) soll = Math.Min(1f, soll + .22f * flatter);
            // Bleibt das Gas in einem langen Sprung einfach stehen, nimmt der Fahrer etwas zurück: Der Motor tritt zurück und man hört den Fahrtwind
            halten += ((!boden && uebermut <= 0 ? .42f : 1f) - halten) * dt / (boden ? .03f : .16f); hand *= halten;

            if (boden) { float z = Math.Min(1f, soll + .10f * Anteil(Schlupf) * hand); n += (z - n) * Math.Min(1f, dt / (gelandet < .25f ? .055f : .018f)); }
            else
            {
                // Gehaltenes Gas pendelt sich unter dem Begrenzer ein, sonst würde jeder lange Sprung durchstottern
                float oben = uebermut > 0 ? 1.04f : .90f;
                if (n < oben) n = Math.Min(oben, n + hand / halten * hand / halten * (1.25f - n) * dt / .13f); else n += (oben - n) * dt / .30f;
                n -= (1f - hand / halten) * (n - Leer) * dt / .42f;
            }
            ruhe += (Anteil(1f - (n - Leer) * 5f) * (1f - hand) - ruhe) * dt / .08f;        // Standgas etwas anheben, sonst geht das Blubbern unter
            bool wechsel = Schaltet; if (wechsel && !schaltete && boden) motor.Schalten(); schaltete = wechsel;
            Kurbel = motor.Leerlauf + (n - Leer) / (1f - Leer) * (motor.Begrenzer * .985f - motor.Leerlauf);
            if (strom != null) { Kurbel = (n - Leer) / (1f - Leer) * ElektroKlang.Hoechst; strom.Setze(Kurbel, hand); ruhe = 0; }
            else motor.Setze(Kurbel, hand, boden ? hand : hand * (uebermut > 0 ? .95f : .35f));
            wumms += ((!boden && uebermut > 0 ? hand : 0f) - wumms) * dt / .02f;             // der Gasstoß in der Luft soll knallen
            fahrt.Tempo = Tempo; fahrt.Schlupf = Schlupf; fahrt.Boden = boden; fahrt.Nass = Nass; fahrt.Federn = Federn; fahrt.Hagel = Hagel;
            fahrt.Kette = boden && Math.Abs(Tempo) > 1f ? Math.Min(1f, ketteZuck * .8f + rau * (1f - .6f * hand)) : 0f;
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
            leise += (Anteil(Laut) - leise) * kLaut; innen += (Anteil(Innen) - innen) * kInnen;
            float m = teil[i0++], f = fahrt.Naechster(), seite = fahrt.Seite;

            // Eine harte Landung drückt den Motor kurz weg, dadurch wirkt sie schwerer, ohne lauter zu sein
            float schlag = Math.Abs(f); duck += (schlag - duck) * (schlag > duck ? kDuck * 40f : kDuck); m *= (.92f + .45f * ruhe + .32f * wumms) * (1f - .45f * Anteil((duck - .25f) * 1.6f));

            // Echo vom Waldrand: ein paar dunkle Rückwürfe, links und rechts verschieden. Im Helm kaum
            echoTief += (m - echoTief) * kEcho; stelle = (stelle + 1) & maske; echo[stelle] = echoTief + 1e-18f;
            float rueck = .15f * (1f - .7f * innen), a = echo[(stelle - e1) & maske], b = echo[(stelle - e2) & maske], c = echo[(stelle - e3) & maske], d = echo[(stelle - e4) & maske];
            float mitte = m + f * (1f + .25f * innen); l = mitte + seite + (a + c * .7f) * rueck; r = mitte - seite + (b + d * .7f) * rueck;
            wald += (Anteil(Wald) - wald) * kLaut * .2f; if (wald > .01f) { hall.Naechster(echoTief, out float hl, out float hr); float w = wald * .30f * (1f - .6f * innen); l += hl * w; r += hr * w; }

            // Helm: Höhen gedämpft, dafür kommt der Motor über Rahmen und Körper tief und direkt an
            helmL += (l - helmL) * kHelm; helmR += (r - helmR) * kHelm; bauch1 += (mitte - bauch1) * .024f * 48000f / rate; bauch2 += (bauch1 - bauch2) * .008f * 48000f / rate;
            float dumpf = .68f * innen, tief = (bauch1 - bauch2) * .55f * innen;
            l = Deckel(l + (helmL - l) * dumpf + tief) * leise; r = Deckel(r + (helmR - r) * dumpf + tief) * leise;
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
