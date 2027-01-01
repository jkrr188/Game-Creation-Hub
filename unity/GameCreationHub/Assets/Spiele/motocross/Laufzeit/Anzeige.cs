using System.Collections.Generic;
using Kampf;
using UnityEngine;

namespace Mx
{
    /// Laufendes Park-Event, fertig als Text: Name, Zeit oder Punkte oder Weite, die Medaille, um die es gerade geht (stufe 1…3, 0 = keine)
    /// weg = wohin es als Nächstes geht, leer = immer geradeaus auf der Line
    public class ParkStand { public string name, wert, ziel, weg = ""; public int stufe; }

    /// Anzeige beim Fahren: Platz auf der Startnummerntafel, Runde, Zeit, Nachbarn, Karte, Tacho mit Gang und Drehzahl, Flow und kurze Meldungen.
    /// Bekommt nur Rennen und Fahrwerk, keine Szene. Flow, Kette, Gegner und Abdrücken stehen in AnzeigeGefuehl.cs
    public partial class Anzeige
    {
        /// Hebt einen Text auf, bis sich eine der Zahlen darin ändert: Sonst entstehen je Bild ein Dutzend neue Texte, und das Aufräumen kostet irgendwann ein Bild
        class Zettel
        {
            long a = long.MinValue, b, c;
            public string text = "";
            public bool Neu(long x, long y = 0, long z = 0)
            {
                if (x == a && y == b && z == c) return false;
                (a, b, c) = (x, y, z);
                return true;
            }
            public string Zahl(int n) { if (Neu(n)) text = n.ToString(); return text; }
            /// Wie Wertung.Uhr
            public string Uhr(float t, int stellen, string davor = "")
            {
                if (Neu((long)System.Math.Floor(t * (stellen == 1 ? 10 : 100) + .001), stellen)) text = davor + Wertung.Uhr(t, stellen);
                return text;
            }
            /// 1,4 mit einem Zeichen davor
            public string Zehntel(float s, string davor) { if (Neu(Mathf.RoundToInt(s * 10))) text = davor + s.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ','); return text; }
        }
        readonly Zettel platzT = new(), rundeT = new(), vonT = new(), vornT = new(), hintenT = new(), uhrT = new(), bestT = new(), landungT = new(), tempoT = new(), gangT = new(), ampelT = new(), geistT = new(), hilfeT = new(), hilfe2T = new();
        class Meldung { public string gross, klein; public float zeit, dauer; public Color farbe; }
        readonly Rennen r;
        readonly StreckenBild karte;
        Meldung meldung;
        readonly List<(string text, float zeit)> boni = new();
        float flow, tempo, drehzahl, platzHub, hilfe;
        int platz;
        /// null = kein Event im Park
        public ParkStand park;
        /// Der Spieler fährt mit dem Controller: Gewichtspunkt neben dem Tacho und passende Hilfe
        public bool sim;
        float simDa;
        const float MEDAILLE = 3;
        float medailleZeit;
        int medaille;
        string medailleName, medailleKlein;

        public Anzeige(Rennen r, StreckenBild karte, bool mitHilfe)
        {
            this.r = r;
            this.karte = karte;
            hilfe = mitHilfe ? 9 : 0;
            platz = r.platz;
            if (r.T.frei) linie = neueLinie = r.T.linien[0];
        }
        public void OhneHilfe() => hilfe = 0;

        public void Sag(string gross, string klein = "", float dauer = 1.6f, Color? farbe = null) =>
            meldung = new Meldung { gross = gross, klein = klein, zeit = dauer, dauer = dauer, farbe = farbe ?? Zeichen.PAPIER };
        public void Bonus(string text) => boni.Add((text, 1.5f));
        public void Leere() { meldung = null; boni.Clear(); }
        /// Ende eines Park-Events: drei Sekunden groß im Bild, andere Meldungen warten so lange
        public void Medaille(int stufe, string name, string klein)
        {
            Leere();
            (medaille, medailleName, medailleKlein, medailleZeit) = (stufe, name, klein, MEDAILLE);
        }

        /// Einmal je Bild, hält in der Pause an
        public void Schritt(float dt)
        {
            var b = r.b;
            float F(float k) => 1 - Mathf.Exp(-k * dt);
            flow += (r.flow.wert - flow) * F(6);
            tempo += (Mathf.Abs(b.tempo) * 3.6f - tempo) * F(18);
            drehzahl += (b.drehzahl - drehzahl) * F(22);
            platzHub = Mathf.Max(0, platzHub - dt * 2.5f);
            if (platz != r.platz) { platz = r.platz; platzHub = 1; }
            if (r.T.frei) SucheLinie(dt);
            GefuehlSchritt(dt);
            simDa = Mathf.MoveTowards(simDa, sim ? 1 : 0, dt * 4);
            medailleZeit = Mathf.Max(0, medailleZeit - dt);
            if (b.tempo > 3) hilfe -= dt;
            if (meldung != null && (meldung.zeit -= dt) <= 0) meldung = null;
            for (int i = boni.Count - 1; i >= 0; i--)
            {
                boni[i] = (boni[i].text, boni[i].zeit - dt);
                if (boni[i].zeit <= 0) boni.RemoveAt(i);
            }
        }

        public void Zeichne()
        {
            float B = Zeichner.B, H = Zeichner.H;
            // Leichte Verläufe oben und unten: Schrift bleibt vor hellem Abendhimmel lesbar
            Zeichen.Verlauf("unten", new Rect(0, H - 260, B, 260), .42f);
            Zeichen.Verlauf("oben", new Rect(0, 0, B, 230), .50f);
            Zeichen.Form("schein", new Rect(-260, -170, 940, 580), Zeichen.ERDE.Mit(.74f)); // Tageshimmel über Grube und Wald ist heller als der Abend in der Heide
            if (!r.T.frei) Zeichen.Form("schein", new Rect(B - 680, -190, 940, 540), Zeichen.ERDE.Mit(.74f));
            Zeichen.Form("schein", new Rect(B - 660, H - 330, 900, 460), Zeichen.ERDE.Mit(.60f)); // heller Lehm unter Tempo und Flow
            Links();
            if (!r.T.frei) Uhr(B); else Kettenfeld(B - 44); // Freeride: keine Zeiten
            if (!Wenig) Karte(H);
            Tacho(B, H);
            if (simDa > 0 && !Wenig) Gewicht(B - 374, H - 160);
            if (park != null && medailleZeit <= 0) Park(B / 2);
            Mitte(B, H);
        }

        // ---------- Oben in der Mitte: Event im Park ----------
        /// 1 Bronze, 2 Silber, 3 Gold
        public static Color Metall(int stufe) => stufe switch { 3 => Zeichen.GELB, 2 => new Color(.80f, .84f, .88f), 1 => new Color(.80f, .47f, .24f), _ => Zeichen.PAPIER };
        /// Medaille mit Stern. Ohne Stufe nur die dunkle Fassung
        public static void Muenze(float x, float y, float r, int stufe, float a = 1)
        {
            Zeichen.Kreis(x, y, r * 1.12f, Zeichen.TINTE.Mit(.85f * a));
            if (stufe <= 0) { Zeichen.Kreis(x, y, r, Zeichen.PAPIER.Mit(.16f * a)); return; }
            var c = Metall(stufe);
            Zeichen.Kreis(x, y, r, c.Mit(a));
            Zeichen.Kreis(x, y, r * .82f, Zeichen.TINTE.Mit(.22f * a));
            Zeichner.Form("stern", new Rect(x - r * .58f, y - r * .60f, r * 1.16f, r * 1.16f), Zeichen.TINTE.Mit(.88f * a));
        }
        void Park(float x)
        {
            float breit = Mathf.Max(Zeichner.Breite(park.wert, 60, Schnitt.Fett), Mathf.Max(Zeichner.Breite(park.ziel, 24, Schnitt.Halbfett) + 40, Zeichner.Breite(park.weg, 30, Schnitt.Fett)));
            Zeichen.Form("schein", new Rect(x - breit / 2 - 190, -90, breit + 380, park.weg == "" ? 360 : 410), Zeichen.ERDE.Mit(.78f));
            Zeichner.Text(x, 38, park.name, 26, Zeichen.PAPIER, Schnitt.Halbfett, Rand.Mitte, true);
            Zeichen.Schrift(x, 84, park.wert, 60, Zeichen.PAPIER, Rand.Mitte, true);
            float links = x - (Zeichner.Breite(park.ziel, 24, Schnitt.Halbfett) + 36) / 2;
            Muenze(links + 12, 134, 12, park.stufe);
            Zeichner.Text(links + 36, 134, park.ziel, 24, KLEIN, Schnitt.Halbfett, Rand.Links, true);
            if (park.weg == "") return;
            // Der Wegweiser steht auf einem eigenen Schild: Man liest ihn im Fahren
            float w = Zeichner.Breite(park.weg, 30, Schnitt.Fett) + 56;
            Zeichen.Schild(new Rect(x - w / 2, 160, w, 48), Zeichen.ERDE.Mit(.86f));
            Zeichen.Schrift(x, 184, park.weg, 30, Zeichen.GELB, Rand.Mitte);
        }
        void Medaille(float x)
        {
            float alter = MEDAILLE - medailleZeit, a = Mathf.Clamp01(medailleZeit * 3) * Mathf.Clamp01(alter * 8), auf = 1 - Mathf.Clamp01(alter * 4), g = 1 + .35f * auf * auf;
            float breit = Mathf.Max(Zeichner.Breite(medailleKlein, 30, Schnitt.Halbfett), 420) + 300;
            Zeichen.Form("schein", new Rect(x - breit / 2, 10, breit, 460), Zeichen.ERDE.Mit(.78f * a));
            if (medaille > 0) Muenze(x, 140, 62 * g, medaille, a);
            Zeichen.Schrift(x, medaille > 0 ? 250 : 190, Spielstand.MEDAILLEN[medaille], 76, Metall(medaille).Mit(a), Rand.Mitte, true);
            float y = medaille > 0 ? 312 : 252;
            Zeichner.Text(x, y, medailleName, 28, Zeichen.Matt.Mit(a), Schnitt.Normal, Rand.Mitte, true);
            Zeichner.Text(x, y + 42, medailleKlein, 30, Zeichen.PAPIER.Mit(a), Schnitt.Halbfett, Rand.Mitte, true);
        }

        /// Wohin sich der Fahrer lehnt: oben = nach vorn, rechts = nach rechts. Sitzt in der Lücke links vom Tempo
        void Gewicht(float x, float y)
        {
            const float R = 34;
            Zeichen.Kreis(x, y, R, Zeichen.PAPIER.Mit(.22f * simDa));
            Zeichen.Kreis(x, y, R - 3, Zeichen.ERDE.Mit(.72f * simDa));
            Zeichen.Flaeche(new Rect(x - 1, y - R + 8, 2, 2 * R - 16), Zeichen.PAPIER.Mit(.20f * simDa), false);
            Zeichen.Flaeche(new Rect(x - R + 8, y - 1, 2 * R - 16, 2), Zeichen.PAPIER.Mit(.20f * simDa), false);
            // Diagonal voll gedrückt bliebe der Punkt sonst nicht im Kreis
            float q = Mathf.Clamp(r.b.gewichtQuer, -1, 1), l = Mathf.Clamp(r.b.gewicht, -1, 1), weit = Mathf.Max(1, Mathf.Sqrt(q * q + l * l));
            Zeichen.Kreis(x + q / weit * (R - 11), y + l / weit * (R - 11), 8, Zeichen.GELB.Mit(simDa));
        }

        // ---------- Oben links: Platz, Runde, Nachbarn ----------
        /// Kleine Schrift beim Fahren: heller als die im Menü, dahinter liegt kein ruhiger Grund
        static readonly Color KLEIN = Zeichen.PAPIER.Mit(.90f);
        void Links()
        {
            const float X = 44, Y = 38, TB = 104, TH = 116;
            float tx = X + TB + 24;
            string zeile1, zeile2;
            switch (r.lauf.modus)
            {
                case Modus.Front:
                    Abstandsmesser(X, Y);
                    return;
                case Modus.Geist:
                    if (r.geist is { Da: true } && r.phase != Phase.Start)
                    {
                        float d = r.phase == Phase.Ziel ? r.ergebnis?.geist ?? 0 : r.geist.Abstand(r.b.prog, r.zeit);
                        if (geistT.Neu(Mathf.RoundToInt(d * 10), d < 0 ? 1 : 0)) geistT.text = Wertung.Abstand(d) + " s";
                        Zeichen.Schrift(X, Y + 32, geistT.text, 60, d <= 0 ? Zeichen.GELB : Zeichen.PAPIER, Rand.Links, true);
                        Zeichner.Text(X, Y + 84, d <= 0 ? "vor deinem Geist" : "hinter deinem Geist", 24, KLEIN, Schnitt.Halbfett, Rand.Links, true);
                    }
                    else
                    {
                        Zeichen.Schrift(X, Y + 28, r.geist is { Da: true } ? "Geist " + Wertung.Uhr(r.geist.zeit, 2) : "Erste Fahrt", 44, Zeichen.PAPIER, Rand.Links, true);
                        Zeichner.Text(X, Y + 76, r.geist is { Da: true } ? "Schlag deine beste Runde" : "Sie wird dein Geist", 24, KLEIN, Schnitt.Halbfett, Rand.Links, true);
                    }
                    return;
                case Modus.Frei when r.T.frei:
                    Zeichen.Echt(new Rect(X, Y + 6, 8, 76), linie == null ? Zeichen.Matt : linie.Farbe);
                    Zeichen.Schrift(X + 26, Y + 26, linie == null ? "Offenes Gelände" : linie.name, 42, Zeichen.PAPIER, Rand.Links, true);
                    Zeichner.Text(X + 26, Y + 68, LinienText(), 24, KLEIN, Schnitt.Halbfett, Rand.Links, true);
                    return;
                case Modus.Frei:
                    zeile1 = "Freies Fahren";
                    if (rundeT.Neu(r.b.runde, r.b.rundeGueltig ? 1 : 0)) rundeT.text = "Runde " + r.b.runde + (r.b.rundeGueltig ? "" : ", zählt nicht");
                    zeile2 = rundeT.text;
                    Zeichen.Schrift(X, Y + 26, zeile1, 36, Zeichen.PAPIER, Rand.Links, true);
                    Zeichner.Text(X, Y + 66, zeile2, 24, KLEIN, Schnitt.Halbfett, Rand.Links, true);
                    return;
            }
            bool fuehrt = r.platz == 1;
            float g = 1 + .10f * platzHub * platzHub;
            var tafel = new Rect(X - TB * (g - 1) / 2, Y - TH * (g - 1) / 2, TB * g, TH * g);
            Zeichen.Tafel(tafel, platzT.Zahl(r.platz), fuehrt ? Zeichen.ROT : Zeichen.PAPIER, fuehrt ? Zeichen.PAPIER : Zeichen.TINTE);
            int von = r.lauf.modus == Modus.KO ? r.Gesamt - r.koRunde + 1 : r.Gesamt;
            if (rundeT.Neu(r.Runde, r.Runden)) rundeT.text = $"Runde {r.Runde}/{r.Runden}";
            if (vonT.Neu(r.platz, von)) vonT.text = $"Platz {r.platz} von {von}";
            bool letzte = r.lauf.modus == Modus.Rennen && r.Runden > 1 && r.Runde == r.Runden;
            zeile1 = letzte ? "Letzte Runde" : rundeT.text;
            zeile2 = vonT.text;
            Zeichen.Schrift(tx, Y + 26, zeile1, 36, letzte ? Zeichen.GELB : Zeichen.PAPIER, Rand.Links, true);
            Zeichner.Text(tx, Y + 64, zeile2, 24, KLEIN, Schnitt.Halbfett, Rand.Links, true);
            if (r.Gefahr) Zeichen.Schrift(tx, Y + 98, "Letzter fliegt raus", 24, Zeichen.ROT, Rand.Links, true);
            if (r.phase != Phase.Fahrt || r.zeit < 4) return;
            float y = Y + TH + 28;
            if (Wenig) return;
            if (vorn.wer != null) { Nachbar(X, y, vorn, vornT.Zehntel(vorn.sek, "–"), Zeichen.GELB); y += 42; }
            if (hinten.wer != null) Nachbar(X, y, hinten, hintenT.Zehntel(hinten.sek, "+"), Zeichen.ROT);
        }
        // ---------- Freeride: auf welcher Line fährt man gerade ----------
        /// null = daneben im Gelände
        Linie linie;
        Linie neueLinie;
        float linieZeit;
        static string Stil(char s) => s switch { 'N' => "Naturpfad", 'F' => "Flow", 'S' => "Sprünge", 'E' => "Enduro", _ => "Große Sprünge" };
        /// Erst nach einer halben Sekunde umschalten, sonst flackert der Name an jeder Kreuzung. In der Luft bleibt er stehen
        void SucheLinie(float dt)
        {
            var b = r.b;
            if (!b.boden) return;
            var hier = b.AufBahn ? r.T.LinieBei(r.T.nah[r.T.Zelle(b.x, b.z)]) : null;
            if (hier != neueLinie) { neueLinie = hier; linieZeit = 0; }
            linieZeit += dt;
            if (linieZeit > .45f) linie = neueLinie;
        }
        Linie textLinie;
        int textBest = -1;
        string linienText = "";
        /// Stil der Line und was man dort schon geschafft hat
        string LinienText()
        {
            if (linie == null) return "Fahr, wo du willst";
            int best = kette?.Bestwert(linie.name) ?? 0;
            if (linie != textLinie || best != textBest) { (textLinie, textBest) = (linie, best); linienText = Stil(linie.stil) + (best > 0 ? "   Bestwert " + Wertung.Tausender(best) : ""); }
            return linienText;
        }
        void Abstandsmesser(float x, float y)
        {
            var f = r.front;
            bool nah = f.abstand < 25;
            Zeichen.Schrift(x, y + 32, $"{Mathf.Max(0, f.abstand):0} m", 64, nah ? Zeichen.ROT : Zeichen.PAPIER, Rand.Links, true);
            Zeichner.Text(x, y + 84, "vor der Sturmfront", 24, KLEIN, Schnitt.Halbfett, Rand.Links, true);
            var balken = new Rect(x, y + 112, 300, 8);
            Zeichen.Flaeche(balken, Zeichen.ERDE.Mit(.6f));
            Zeichen.Flaeche(new Rect(x, y + 112, 300 * Mathf.Clamp01(f.abstand / 100), 8), nah ? Zeichen.ROT : Zeichen.GELB);
            float weg = Mathf.Clamp01(1 - (r.T.Start + r.T.L - r.b.prog) / (r.T.L * Kampagne.FRONTWEG));
            Zeichner.Text(x, y + 146, $"Noch {(1 - weg) * r.T.L * Kampagne.FRONTWEG:0} m bis ins Ziel", 24, KLEIN, Schnitt.Halbfett, Rand.Links, true);
        }

        // ---------- Oben rechts: Zeit ----------
        void Uhr(float B)
        {
            float x = B - 44;
            bool frei = r.Endlos;
            Zeichen.Schrift(x, 66, uhrT.Uhr(frei ? r.phase == Phase.Start ? 0 : r.b.rundenzeit : r.zeit, frei ? 2 : 1), 60, Zeichen.PAPIER, Rand.Rechts, true);
            string klein = frei || r.lauf.modus == Modus.Rennen
                ? r.b.bestzeit > 0 ? bestT.Uhr(r.b.bestzeit, 2, "Beste Runde ") : "Noch keine Bestzeit"
                : r.lauf.modus == Modus.Geist ? "Sollzeit " + Wertung.Uhr(r.Sollzeit, 0) : "";
            float y = 112;
            if (klein != "") { Zeichner.Text(x, y, klein, 24, KLEIN, Schnitt.Halbfett, Rand.Rechts, true); y += 34; }
            if (zwischenZeit > 0) { Zwischenzeit(x, y + 12); return; }
            if (r.lauf.modus == Modus.Frei || r.lauf.perfekt <= 0) return;
            if (landungT.Neu(r.flow.perfekt, r.lauf.perfekt)) landungT.text = $"Perfekte Landungen {r.flow.perfekt}/{r.lauf.perfekt}";
            Zeichner.Text(x, y, landungT.text, 24, r.flow.perfekt >= r.lauf.perfekt ? Zeichen.GELB : KLEIN, Schnitt.Halbfett, Rand.Rechts, true);
        }

        void Karte(float H)
        {
            float g = r.T.frei ? 316 : 232; // das Netz der Lines braucht mehr Platz als eine Runde
            var q = new Rect(36, H - 36 - g, g, g);
            if (r.T.frei) Zeichen.Form("schein", new Rect(q.x - 150, q.y - 150, g + 300, g + 300), Zeichen.ERDE.Mit(.55f));
            karte.Zeichne(q, Zeichen.PAPIER.Mit(.92f));
            if (r.front != null)
            {
                var p = r.T.Ort(Mathf.Repeat(r.front.s, r.T.L), 0, out _);
                karte.Fahrer(q, p.x, p.z, 8, Zeichen.ROT);
            }
            if (r.feld != null) foreach (var v in r.feld.alle) if (!v.raus) karte.Fahrer(q, v.b.x, v.b.z, 5.5f, v.farbe);
            karte.Fahrer(q, r.b.x, r.b.z, 8, Zeichen.GELB);
        }

        // ---------- Unten rechts: Drehzahl als Treppe, Tempo, Gang, Flow ----------
        void Tacho(float B, float H)
        {
            const int STUFEN = 26;
            const float WEIT = 14.4f;
            float x0 = B - 44 - STUFEN * WEIT, y0 = H - 74;
            for (int i = 0; i < STUFEN; i++)
            {
                float t = (i + 1f) / STUFEN, h = 10 + 26 * t * t;
                bool an = drehzahl >= t - .5f / STUFEN;
                var c = t > .88f ? Zeichen.ROT : t > .7f ? Zeichen.GELB : Zeichen.PAPIER;
                Zeichen.Flaeche(new Rect(x0 + i * WEIT, y0 - h, WEIT - 5, h), an ? c : Zeichen.PAPIER.Mit(.20f));
            }
            float y = y0 - 82;
            Zeichen.Schrift(B - 126, y, tempoT.Zahl(Mathf.RoundToInt(tempo)), 104, Zeichen.PAPIER, Rand.Rechts, true);
            Zeichner.Text(B - 44, y + 24, "km/h", 24, KLEIN, Schnitt.Halbfett, Rand.Rechts, true);
            Zeichen.Tafel(new Rect(B - 90, y - 46, 46, 52), r.b.B.motor == MotorArt.Elektro ? "E" : gangT.Zahl(r.b.gang), Zeichen.GELB, Zeichen.TINTE);

            FlowLinie(x0, H - 46, STUFEN * WEIT - 5);
        }

        // ---------- Mitte: Ampel, Meldungen, Hilfe ----------
        void Mitte(float B, float H)
        {
            if (r.phase == Phase.Start) Ampel(B / 2);
            if (medailleZeit > 0) Medaille(B / 2);
            else if (meldung is { } m)
            {
                float an = Mathf.Clamp01(m.zeit * 4) * Mathf.Clamp01((m.dauer - m.zeit) * 14), y = 236 - 10 * (1 - Mathf.Clamp01((m.dauer - m.zeit) * 9));
                float breit = Mathf.Max(Zeichner.Breite(m.gross, 62, Schnitt.Fett), Zeichner.Breite(m.klein, 28, Schnitt.Halbfett)) + 260;
                Zeichen.Form("schein", new Rect(B / 2 - breit / 2, y - 80, breit, 210), Zeichen.ERDE.Mit(.62f * an));
                Zeichen.Schrift(B / 2, y, m.gross, 62, m.farbe.Mit(an), Rand.Mitte, true);
                Zeichner.Text(B / 2, y + 52, m.klein, 28, Zeichen.GELB.Mit(an), Schnitt.Halbfett, Rand.Mitte, true);
            }
            if (r.phase == Phase.Fahrt && !Wenig) Abdruck(B / 2, H - 96);
            if (boni.Count > 0 && medailleZeit <= 0) Zeichen.Form("schein", new Rect(B / 2 - 330, 230, 660, 170 + boni.Count * 36), Zeichen.ERDE.Mit(.74f * Mathf.Clamp01(boni[boni.Count - 1].zeit * 3)));
            for (int i = 0; i < boni.Count && medailleZeit <= 0; i++)
                Zeichner.Text(B / 2, 334 + i * 36, boni[i].text, 28, Zeichen.PAPIER.Mit(Mathf.Clamp01(boni[i].zeit * 3)), Schnitt.Halbfett, Rand.Mitte, true);
            if (hilfe <= 0) return;
            float a = Mathf.Clamp01(hilfe) * (1 - TrefferDa), hy = H - 128; // die Rückmeldung zum Abdrücken steht an derselben Stelle
            long tasten = 7; // in der Pause lassen sich die Tasten umlegen
            for (var t = Aktion.Gas; t <= Aktion.Sicht; t++) tasten = tasten * 131 + (int)Eingabe.Taste(t);
            Zeichen.Form("schein", new Rect(B / 2 - 560, hy - 90, 1120, 216), Zeichen.ERDE.Mit(.66f * a));
            if (hilfeT.Neu(sim ? 1 : 0, tasten)) hilfeT.text = sim ? "RT Gas   LT Vorderbremse   RB Hinterbremse   LB Kupplung" : $"{Eingabe.Name(Aktion.Gas)} Gas   {Eingabe.Name(Aktion.Bremse)} Bremse   {Eingabe.Name(Aktion.Links)} {Eingabe.Name(Aktion.Rechts)} lenken   {Eingabe.Name(Aktion.Zuruecklehnen)} zurücklehnen   {Eingabe.Name(Aktion.Ducken)} ducken";
            Zeichner.Text(B / 2, hy, hilfeT.text, 24, Zeichen.PAPIER.Mit(a), Schnitt.Normal, Rand.Mitte, true);
            if (hilfe2T.Neu(sim ? 1 : 0, tasten)) hilfe2T.text = sim ? "Linker Stick lenken   Rechter Stick Gewicht   B zurücksetzen   Start Pause" : $"{Eingabe.Name(Aktion.Zuruecksetzen)} {(r.T.frei ? "ein Stück zurück" : "zurücksetzen")}   {Eingabe.Name(Aktion.Neustart)} {(r.T.frei ? "wieder auf den Gipfel" : "Neustart")}   {Eingabe.Name(Aktion.Sicht)} Ego-Sicht   Esc Pause";
            Zeichner.Text(B / 2, hy + 36, hilfe2T.text, 24, Zeichen.PAPIER.Mit(.88f * a), Schnitt.Normal, Rand.Mitte, true);
        }
        void Ampel(float x)
        {
            int noch = Mathf.CeilToInt(r.ampel);
            const float y = 110;
            for (int i = 0; i < 3; i++)
            {
                float lx = x + (i - 1) * 74;
                Zeichen.Kreis(lx, y, 28, Zeichen.ERDE.Mit(.72f));
                Zeichen.Kreis(lx, y, 20, 3 - noch >= i ? Zeichen.ROT : Zeichen.PAPIER.Mit(.16f));
            }
            Zeichen.Tafel(new Rect(x - 60, y + 46, 120, 134), ampelT.Zahl(noch), Zeichen.GELB, Zeichen.TINTE);
        }
    }
}
