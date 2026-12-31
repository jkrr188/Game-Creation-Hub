using System;
using System.Collections.Generic;
using Kampf;
using UnityEngine;

namespace Mx
{
    /// Alle Seiten außerhalb der Fahrt. Maus, Tastatur und Gamepad benutzen dieselben Felder (Kampf.Bedienung).
    /// Kennt keine Szene: Was ein Knopf bewirkt, steckt in den Aktionen
    public class Menue
    {
        public enum Seite { Keine, Start, Karriere, Frei, Pause, Ergebnis, Garage }

        /// Gewähltes Bike und das, was in der Garage gerade gezeigt wird
        public Bike bike = Bikes.Standard, vorschau = Bikes.Standard;
        public Action<Bike> NimmBike;
        /// Läuft gerade freies Fahren? Nur dann darf man das Bike in der Pause wechseln
        public bool freieFahrt;
        Seite garageVon = Seite.Start;
        public bool BikeWaehlbar => seite is Seite.Start or Seite.Karriere or Seite.Frei || seite == Seite.Pause && freieFahrt;
        public void OeffneGarage()
        {
            garageVon = seite;
            vorschau = bike;
            Oeffne(Seite.Garage);
        }

        public Seite seite;
        public Spielstand stand;
        /// Ist die Szene dieser Strecke im Programm?
        public Func<string, bool> spielbar = _ => true;
        public Action<Lauf> Starten;
        public Action<string> FreiFahren;
        public Action Weiter, Neustart, ZumMenue, Regler, Beenden;
        /// Events im Freeride-Park, leer = keine bekannt
        public ParkZeile[] park = Array.Empty<ParkZeile>();
        /// Ist der Park die geladene Strecke? · Das Reglerfenster liegt rechts im Bild
        public bool imPark, reglerOffen;

        Lauf wahl = Kampagne.Alle[0];
        string freieStrecke = "heide";
        float auf;
        int vorwahl = -1;
        /// Seite gewechselt, aber noch nicht gezeichnet: Die Felder in Bedienung gehören noch zur alten
        bool frisch;
        const float X = 110;

        // Ergebnis der letzten Fahrt
        Rennen rennen;
        Wertung wertung;
        List<Rang> rangliste;
        /// Sekunden, bis die Rangliste neu gelesen wird: Die anderen fahren noch ins Ziel
        float listeAlt;
        bool rekord;
        Lauf naechstes, neuOffen;

        public void Oeffne(Seite s)
        {
            seite = s;
            auf = 0;
            frisch = true;
            vorwahl = s == Seite.Karriere ? Kampagne.Nummer(wahl) : s == Seite.Frei ? Array.FindIndex(Strecken.Alle, x => x.id == freieStrecke) : s == Seite.Garage ? Array.IndexOf(Bikes.Alle, bike) : 0;
            Bedienung.Leere();
        }
        /// Nach Bedienung.Beende: Auf einer neuen Seite ist gleich ein Feld gewählt, Enter wirkt also sofort. Die Maus übernimmt, sobald sie sich bewegt
        public void Vorwaehlen()
        {
            if (vorwahl < 0 || frisch || seite == Seite.Keine || Event.current.type != EventType.Repaint) return;
            for (int i = 0; i <= vorwahl; i++) Bedienung.Bewege(0, 1);
            vorwahl = -1;
        }
        /// Karriere mit diesem Event vorgewählt
        public void Waehle(Lauf l) { if (l != null && Kampagne.Nummer(l) >= 0) wahl = l; }
        public void WaehleStrecke(string id) => freieStrecke = id;

        public void ZeigeErgebnis(Rennen r, Wertung w, bool rekord, Lauf naechstes, Lauf neuOffen)
        {
            rennen = r;
            wertung = w;
            rangliste = r.feld != null ? r.Rangliste() : null;
            this.rekord = rekord;
            this.naechstes = naechstes;
            this.neuOffen = neuOffen;
            Oeffne(Seite.Ergebnis);
        }

        // ---------- Tasten ----------
        public void Tasten(int dx, int dy, bool ja, bool zurueck)
        {
            // Auf der Karriere-Seite wählt links/rechts die Stufe, die Liste bleibt stehen
            if (seite == Seite.Karriere && dx != 0) stand.stufe = Mathf.Clamp(stand.stufe + dx, 0, 2);
            else if (dx != 0 || dy != 0) Bedienung.Bewege(dx, dy);
            if (ja) Bedienung.Druecke();
            if (!zurueck) return;
            if (seite is Seite.Karriere or Seite.Frei) Oeffne(Seite.Start);
            else if (seite == Seite.Garage) Oeffne(garageVon);
            else if (seite == Seite.Pause) Weiter();
            else if (seite == Seite.Ergebnis) ZumMenue();
        }

        public void Zeichne(float dt)
        {
            auf = Mathf.Min(1, auf + dt * 5);
            frisch = false;
            if (seite == Seite.Ergebnis && rangliste != null && (listeAlt += dt) > .5f)
            {
                listeAlt = 0;
                rangliste = rennen.Rangliste();
            }
            switch (seite)
            {
                case Seite.Start: Titel(); break;
                case Seite.Karriere: Karriere(); break;
                case Seite.Frei: Freies(); break;
                case Seite.Garage: Garage(); break;
                case Seite.Pause: Pause(); break;
                case Seite.Ergebnis: Ergebnis(); break;
            }
        }

        // ---------- Bausteine ----------
        /// Zeile einer Auswahl: gewählt mit gelbem Balken, sonst nur Schrift
        bool Punkt(float x, float y, string s, float breite = 430)
        {
            var r = new Rect(x - 24, y - 32, breite, 64);
            bool los = Bedienung.Knopf(r, out bool hell);
            if (hell) Zeichner.Flaeche(r, Zeichen.GELB.Mit(auf));
            Zeichner.Text(x, y, s, 36, (hell ? Zeichen.TINTE : Zeichen.PAPIER).Mit(auf), Schnitt.Fett, Rand.Links, !hell, breite - 48);
            return los;
        }
        bool Knopf(Rect r, string s, bool wichtig)
        {
            bool los = Bedienung.Knopf(r, out bool hell);
            var grund = wichtig ? Zeichen.GELB : Zeichen.PAPIER.Mit(.14f);
            Zeichner.Flaeche(r, hell ? Zeichen.PAPIER : grund);
            Zeichner.Text(r.center.x, r.center.y, s, 28, hell || wichtig ? Zeichen.TINTE : Zeichen.PAPIER, Schnitt.Fett, Rand.Mitte, false, r.width - 24);
            return los;
        }
        void Abdunkeln(float a) => Zeichner.Flaeche(new Rect(0, 0, Zeichner.B, Zeichner.H), Zeichen.ERDE.Mit(a * auf));
        void Hinweis(string s) => Zeichner.Text(X, Zeichner.H - 56, s, 22, Zeichen.PAPIER.Mit(.62f * auf), Schnitt.Normal, Rand.Links, true);
        static string Meter(StreckenBild k) => k.Da ? $"{k.Laenge / 1000:0.0} km, {k.Spruenge} Sprünge".Replace('.', ',') : "";

        // ---------- Startseite ----------
        void Titel()
        {
            Zeichner.Form("links", new Rect(0, 0, 1250, Zeichner.H), Zeichen.ERDE.Mit(.90f * auf));
            Zeichner.Text(X - 6, 236, "Motocross", 124, Zeichen.PAPIER.Mit(auf), Schnitt.Fett);
            int n = stand.Sterne;
            string bisher = n == 0 ? "Sechs Events, drei Strecken" : $"{n} von {Spielstand.Hoechstens} Sternen, {Wertung.Tausender(stand.Punkte)} Punkte";
            Zeichner.Text(X, 330, bisher, 28, Zeichen.PAPIER.Mit(.78f * auf));
            if (Punkt(X, 452, "Karriere")) Oeffne(Seite.Karriere);
            if (Punkt(X, 526, "Freies Fahren")) Oeffne(Seite.Frei);
            if (Punkt(X, 600, "Regler")) Regler();
            if (Punkt(X, 674, "Beenden")) Beenden();
            Freeride(new Rect(570, 330, 590, 318)); // nach der Liste: Enter auf der frischen Seite wählt weiter „Karriere“
            BikeKarte(new Rect(570, 664, 590, 120));
            Hinweis("Pfeiltasten wählen, rechts geht es zum Freeride, Enter bestätigt, G öffnet die Garage");
        }

        // ---------- Garage ----------
        /// „#rrggbb“. Gezeichnet wird in linearen Farben, sonst wirkt alles blass
        static Color Farbe(string hex)
        {
            float K(int i) => Mathf.Pow(Convert.ToInt32(hex.Substring(i, 2), 16) / 255f, 2.2f);
            return new Color(K(1), K(3), K(5), 1);
        }
        /// Zwei schräge Balken in den Farben des Bikes
        void Farbfeld(Rect r, Bike x)
        {
            Zeichner.Echt(r, Farbe(x.farbe).Mit(auf));
            Zeichner.Echt(new Rect(r.xMax - r.width * .3f, r.y, r.width * .3f, r.height), Farbe(x.akzent).Mit(auf));
        }
        void BikeKarte(Rect r)
        {
            bool los = Bedienung.Knopf(r, out bool hell);
            Zeichner.Flaeche(r, (hell ? Zeichen.GELB : Zeichen.PAPIER.Mit(.30f)).Mit(auf));
            Zeichner.Flaeche(new Rect(r.x + 4, r.y + 4, r.width - 8, r.height - 8), Zeichen.ERDE.Mit(auf), false);
            Farbfeld(new Rect(r.x + 4, r.y + 4, 22, r.height - 8), bike);
            Zeichner.Text(r.x + 50, r.y + 44, bike.name, 40, (hell ? Zeichen.GELB : Zeichen.PAPIER).Mit(auf), Schnitt.Fett);
            Zeichner.Text(r.x + 50, r.y + 86, bike.art, 24, Zeichen.PAPIER.Mit(.80f * auf));
            Zeichner.Text(r.xMax - 28, r.center.y, "Bike wechseln", 24, Zeichen.Matt.Mit(auf), Schnitt.Halbfett, Rand.Rechts);
            if (los) OeffneGarage();
        }
        /// Kleine Fassung neben „Zurück“
        void BikeKnopf(Rect r)
        {
            bool los = Bedienung.Knopf(r, out bool hell);
            Zeichner.Flaeche(r, hell ? Zeichen.GELB : Zeichen.PAPIER.Mit(.14f));
            Farbfeld(new Rect(r.x, r.y, 14, r.height), bike);
            Zeichner.Text(r.x + 34, r.center.y, "Bike: " + bike.name, 26, hell ? Zeichen.TINTE : Zeichen.PAPIER, Schnitt.Halbfett);
            if (los) OeffneGarage();
        }
        static readonly string[] BALKEN = { "Durchzug", "Spitze", "Wendigkeit", "Beherrschbar" };
        void Garage()
        {
            Zeichner.Form("links", new Rect(0, 0, 1180, Zeichner.H), Zeichen.ERDE.Mit(.92f * auf));
            Zeichner.Text(X, 100, "Garage", 60, Zeichen.PAPIER.Mit(auf), Schnitt.Fett);
            float y = 158;
            Bike nimm = null;
            foreach (var x in Bikes.Alle)
            {
                var r = new Rect(X - 24, y, 640, 98);
                bool los = Bedienung.Knopf(r, out bool hell);
                if (hell) vorschau = x;
                bool an = vorschau == x;
                var schrift = an ? Zeichen.TINTE : Zeichen.PAPIER;
                Zeichner.Flaeche(r, (an ? Zeichen.PAPIER : Zeichen.PAPIER.Mit(.07f)).Mit(an ? auf : .07f * auf));
                Farbfeld(new Rect(r.x, r.y, 26, r.height), x);
                Zeichner.Text(r.x + 52, r.center.y - 17, x.name, 34, schrift.Mit(auf), Schnitt.Fett);
                Zeichner.Text(r.x + 52, r.center.y + 22, x.art, 23, schrift.Mit(.74f * auf));
                if (x == bike) Zeichner.Text(r.xMax - 24, r.center.y, "Dein Bike", 23, schrift.Mit(.85f * auf), Schnitt.Halbfett, Rand.Rechts);
                if (los) nimm = x;
                y += 106;
            }
            y += 18;
            Zeichner.Absatz(X, y, 600, vorschau.text, 25, Zeichen.PAPIER.Mit(.88f * auf));
            y += 118;
            for (int i = 0; i < BALKEN.Length; i++)
            {
                float bx = X + i % 2 * 316, by = y + i / 2 * 54;
                Zeichner.Text(bx, by, BALKEN[i], 22, Zeichen.PAPIER.Mit(.78f * auf));
                Zeichner.Flaeche(new Rect(bx, by + 17, 284, 8), Zeichen.PAPIER.Mit(.20f * auf));
                Zeichner.Flaeche(new Rect(bx, by + 17, 284 * vorschau.balken[i] * auf, 8), Zeichen.GELB.Mit(auf));
            }
            y += 128;
            if (Punkt(X, y, "Zurück", 220)) { Oeffne(garageVon); return; }
            Hinweis("Hoch und runter zeigt ein Bike, Enter nimmt es, Esc zurück");
            if (nimm == null) return;
            NimmBike(nimm);
            Oeffne(garageVon);
        }
        /// Große Karte neben der Liste. Ihre Mitte liegt zwischen den ersten zwei Zeilen, so führt Pfeil rechts von beiden hierher
        void Freeride(Rect r)
        {
            var info = Strecken.Park;
            bool da = spielbar(info.id), los = Bedienung.Knopf(r, out bool hell);
            var karte = StreckenBild.Hol(info.id);
            Zeichner.Flaeche(r, (hell ? Zeichen.GELB : Zeichen.PAPIER.Mit(.30f)).Mit(auf));
            Zeichner.Flaeche(new Rect(r.x + 4, r.y + 4, r.width - 8, r.height - 8), Zeichen.ERDE.Mit(auf), false);
            float gross = r.height - 36;
            karte.Zeichne(new Rect(r.xMax - gross - 18, r.y + 18, gross, gross), Zeichen.PAPIER.Mit(auf));
            float x = r.x + 32;
            Zeichner.Text(x, r.y + 62, info.name, 54, (hell ? Zeichen.GELB : Zeichen.PAPIER).Mit(auf), Schnitt.Fett);
            Zeichner.Absatz(x, r.y + 104, r.width - gross - 74, info.text, 22, Zeichen.PAPIER.Mit(.80f * auf));
            for (int i = 0; i < park.Length; i++) Anzeige.Muenze(x + 14 + i * 40, r.yMax - 74, 13, stand.Park(park[i].id).stufe, auf);
            Zeichner.Text(x, r.yMax - 40, da ? Meter(karte) : "Fehlt in diesem Programm", 22, Zeichen.Matt.Mit(auf));
            if (los && da) FreiFahren(info.id);
        }

        // ---------- Karriere ----------
        void Karriere()
        {
            float B = Zeichner.B;
            Abdunkeln(.80f);
            Zeichner.Text(X, 104, "Karriere", 60, Zeichen.PAPIER, Schnitt.Fett);
            Zeichner.Text(X + 640, 104, $"{stand.Sterne}/{Spielstand.Hoechstens} Sterne mit Park", 26, Zeichen.Matt, Schnitt.Halbfett, Rand.Rechts);
            float y = 178;
            for (int i = 0; i < Kampagne.Alle.Length; i++, y += 112) Zeile(Kampagne.Alle[i], i + 1, new Rect(X - 24, y, 688, 104));
            if (Punkt(X, y + 42, "Zurück", 340)) { Oeffne(Seite.Start); return; } // so breit, dass „runter“ vom letzten Event hier landet
            BikeKnopf(new Rect(X + 330, y + 10, 334, 64));
            Einzelheiten(new Rect(X + 740, 74, Mathf.Min(B - X - 740 - 90, 900), 860));
            Hinweis("Hoch und runter wählt das Event, links und rechts die Stufe, G das Bike, Enter startet, Esc zurück");
        }
        string Warum(Lauf l, bool da) => !da ? "Strecke fehlt in diesem Programm" : $"Erst {stand.Vorgaenger(l)?.name} schaffen";
        void Zeile(Lauf l, int nr, Rect r)
        {
            bool da = spielbar(l.strecke), offen = da && stand.Offen(l);
            bool los = Bedienung.Knopf(r, out bool hell);
            if (hell) wahl = l;
            bool gewaehlt = wahl == l;
            Zeichner.Flaeche(r, gewaehlt ? Zeichen.PAPIER : Zeichen.PAPIER.Mit(.07f));
            var schrift = gewaehlt ? Zeichen.TINTE : Zeichen.PAPIER;
            float a = offen ? 1 : .55f, m = r.center.y;
            Zeichen.Tafel(new Rect(r.x + 22, m - 34, 62, 70), nr.ToString(), (offen ? Zeichen.GELB : gewaehlt ? Zeichen.TINTE.Mit(.35f) : Zeichen.PAPIER.Mit(.4f)), offen ? Zeichen.TINTE : gewaehlt ? Zeichen.PAPIER : Zeichen.ERDE);
            Zeichner.Text(r.x + 108, m - 17, l.name, 32, schrift.Mit(a), Schnitt.Fett);
            Zeichner.Text(r.x + 108, m + 21, offen ? Art(l) + ", " + Strecken.Info(l.strecke).ort : Warum(l, da), 22, schrift.Mit(offen ? .74f : .66f));
            if (offen)
            {
                int n = stand.Von(l).sterne;
                for (int i = 0; i < 3; i++) Zeichner.Form("stern", new Rect(r.xMax - 142 + i * 40, m - 17, 34, 34), i < n ? (gewaehlt ? new Color(.80f, .50f, 0) : Zeichen.GELB) : schrift.Mit(.18f));
            }
            else Zeichner.Form("schloss", new Rect(r.xMax - 64, m - 20, 34, 40), schrift.Mit(.6f));
            if (los && offen) Starten(l);
        }
        static string Art(Lauf l) => l.modus switch
        {
            Modus.Rennen => $"Rennen über {l.runden} Runden",
            Modus.KO => "K.O.-Rennen",
            Modus.Front => "Verfolgung",
            Modus.Geist => "Eine Runde allein",
            _ => "Freies Fahren",
        };

        void Einzelheiten(Rect r)
        {
            var l = wahl;
            bool da = spielbar(l.strecke), offen = da && stand.Offen(l);
            var karte = StreckenBild.Hol(l.strecke);
            const float KARTE = 330;
            // Auf 4:3-Bildschirmen reicht der Platz nicht für Karte und Text
            bool platz = r.width > 700;
            if (platz) karte.Zeichne(new Rect(r.xMax - KARTE, r.y, KARTE, KARTE), Zeichen.PAPIER);
            if (platz) Zeichner.Text(r.xMax, r.y + KARTE + 14, Meter(karte), 22, Zeichen.Matt, Schnitt.Normal, Rand.Rechts);
            float breit = platz ? r.width - KARTE - 40 : r.width, y = r.y + 30;
            Zeichner.Text(r.x, y, l.name, breit > 440 ? 44 : 36, Zeichen.PAPIER, Schnitt.Fett);
            y += 48;
            y += Zeichner.Absatz(r.x, y, breit, l.text, 26, Zeichen.PAPIER.Mit(.86f)) + 14;

            y = r.y + KARTE + 56;
            Zeichner.Text(r.x, y, "Ziele", 28, Zeichen.PAPIER, Schnitt.Fett);
            y += 42;
            void Ziel(string s) { Zeichner.Form("raute-voll", new Rect(r.x + 2, y - 7, 14, 14), Zeichen.GELB); Zeichner.Text(r.x + 32, y, s, 26, Zeichen.PAPIER.Mit(.9f)); y += 38; }
            Ziel(l.ziel);
            if (l.modus is Modus.Rennen or Modus.Geist) Ziel("Unter " + Wertung.Uhr(Kampagne.Sollzeit(l, stand.stufe), 0) + " bleiben");
            Ziel($"{l.perfekt} perfekte Landungen");

            y += 26;
            Zeichner.Text(r.x, y, "Stufe", 28, Zeichen.PAPIER, Schnitt.Fett);
            Zeichner.Text(r.x + 100, y, Kampagne.Stufen[stand.stufe].text, 24, Zeichen.Matt);
            y += 32;
            float w = (r.width - 24) / 3;
            for (int i = 0; i < 3; i++)
            {
                var q = new Rect(r.x + i * (w + 12), y, w, 62);
                bool los = Bedienung.Knopf(q, out bool hell), an = i == stand.stufe;
                Zeichner.Flaeche(q, an ? Zeichen.PAPIER : Zeichen.PAPIER.Mit(hell ? .24f : .10f));
                Zeichner.Text(q.center.x, q.center.y, Kampagne.Stufen[i].name, 26, an ? Zeichen.TINTE : Zeichen.PAPIER, Schnitt.Halbfett, Rand.Mitte);
                if (los) stand.stufe = i;
            }
            y += 98;
            var e = stand.Von(l);
            string best = e.sterne == 0 ? "Noch nicht geschafft" : $"Dein Rekord: {Wertung.Tausender(e.punkte)} Punkte" + (e.zeit > 0 ? ", " + Wertung.Uhr(e.zeit, 2) : "");
            Zeichner.Text(r.x, y, best, 24, Zeichen.Matt);
            y += 36;
            if (!offen) Zeichner.Text(r.x, y + 37, Warum(l, da), 28, Zeichen.GELB, Schnitt.Halbfett);
            else if (Knopf(new Rect(r.x, y, r.width, 74), "Starten", true)) Starten(l);
        }

        // ---------- Freies Fahren ----------
        void Freies()
        {
            Abdunkeln(.80f);
            Zeichner.Text(X, 104, "Freies Fahren", 60, Zeichen.PAPIER, Schnitt.Fett);
            Zeichner.Text(X, 164, "Runden ohne Gegner und ohne Ende. Gut zum Üben.", 26, Zeichen.Matt);
            float y = 230;
            foreach (var s in Strecken.Alle)
            {
                var r = new Rect(X - 24, y, 688, 116);
                bool da = spielbar(s.id), los = Bedienung.Knopf(r, out bool hell);
                if (hell) freieStrecke = s.id;
                bool an = freieStrecke == s.id;
                var schrift = an ? Zeichen.TINTE : Zeichen.PAPIER;
                Zeichner.Flaeche(r, an ? Zeichen.PAPIER : Zeichen.PAPIER.Mit(.07f));
                Zeichner.Text(X + 6, r.center.y - 18, s.name, 34, schrift.Mit(da ? 1 : .55f), Schnitt.Fett);
                Zeichner.Text(X + 6, r.center.y + 24, da ? s.ort : "Strecke fehlt in diesem Programm", 24, schrift.Mit(.72f));
                if (!da) Zeichner.Form("schloss", new Rect(r.xMax - 64, r.center.y - 20, 34, 40), schrift.Mit(.6f));
                if (los && da) FreiFahren(s.id);
                y += 128;
            }
            if (Punkt(X, y + 46, "Zurück", 340)) { Oeffne(Seite.Start); return; }
            BikeKnopf(new Rect(X + 330, y + 14, 334, 64));
            var info = Strecken.Info(freieStrecke);
            var karte = StreckenBild.Hol(info.id);
            float kx = X + 780, breit = Mathf.Min(Zeichner.B - kx - 90, 620);
            karte.Zeichne(new Rect(kx, 130, breit, breit), Zeichen.PAPIER);
            Zeichner.Text(kx, 130 + breit + 34, Meter(karte), 26, Zeichen.PAPIER, Schnitt.Halbfett);
            Zeichner.Absatz(kx, 130 + breit + 62, breit, info.text, 26, Zeichen.Matt);
            Hinweis("Hoch und runter wählt die Strecke, G das Bike, Enter startet, Esc zurück");
        }

        // ---------- Pause ----------
        void Pause()
        {
            Abdunkeln(.45f);
            Zeichner.Form("links", new Rect(0, 0, 980, Zeichner.H), Zeichen.ERDE.Mit(.80f * auf));
            Zeichner.Text(X - 4, 250, "Pause", 92, Zeichen.PAPIER, Schnitt.Fett);
            if (Punkt(X, 400, "Weiter")) Weiter();
            if (Punkt(X, 474, "Neu starten")) Neustart();
            if (Punkt(X, 548, "Regler")) Regler();
            if (Punkt(X, 622, "Zum Menü")) ZumMenue();
            if (Punkt(X, 696, "Beenden")) Beenden();
            if (freieFahrt && Punkt(X, 796, "Bike wechseln")) { OeffneGarage(); return; }
            Hinweis("Pfeiltasten wählen, Enter bestätigt, Esc fährt weiter");
            if (reglerOffen) return; // das Fenster liegt genau hier
            float x = X + 590, breit = Mathf.Min(Zeichner.B - x - 70, 860), y = 120;
            if (imPark && park.Length > 0) y += Medaillen(x, y, breit) + 24;
            Steuerung(x, y, breit);
        }
        /// Park-Events mit Medaille, Bestwert und der nächsten Grenze. Gibt die Höhe zurück
        float Medaillen(float x, float y, float breit)
        {
            float hoch = 78 + park.Length * 68;
            Zeichner.Flaeche(new Rect(x, y, breit, hoch), Zeichen.ERDE.Mit(.82f * auf));
            Zeichner.Text(x + 28, y + 36, "Events im Park", 28, Zeichen.PAPIER.Mit(auf), Schnitt.Fett);
            Zeichner.Text(x + breit - 28, y + 36, "Fahr durch ein Tor", 22, Zeichen.Matt.Mit(auf), Schnitt.Normal, Rand.Rechts);
            for (int i = 0; i < park.Length; i++)
            {
                var p = park[i];
                var m = stand.Park(p.id);
                float m0 = y + 98 + i * 68;
                string ziel = m.stufe < 3 ? p.Ziel(m.stufe + 1) : "Gold geholt";
                Anzeige.Muenze(x + 50, m0, 21, m.stufe, auf);
                Zeichner.Text(x + 90, m0 - 13, p.name, 26, Zeichen.PAPIER.Mit(auf), Schnitt.Halbfett);
                Zeichner.Text(x + 90, m0 + 16, p.was, 20, Zeichen.PAPIER.Mit(.70f * auf));
                Zeichner.Text(x + breit - 28, m0 - 13, m.best > 0 ? p.Wert(m.best) : "Noch offen", 26, (m.best > 0 ? Zeichen.GELB : Zeichen.Matt).Mit(auf), Schnitt.Halbfett, Rand.Rechts);
                // Auf 4:3-Bildschirmen reicht die Zeile nur für die Beschreibung
                if (breit > 800) Zeichner.Text(x + breit - 28, m0 + 16, ziel, 20, Zeichen.PAPIER.Mit(.70f * auf), Schnitt.Normal, Rand.Rechts);
            }
            return hoch;
        }
        static readonly (string was, string tasten, string pad)[] STEUERUNG =
        {
            ("Gas", "W", "RT"),
            ("Bremse", "S", "LT vorn, RB hinten"),
            ("Lenken, in der Luft Whip", "A D", "Linker Stick"),
            ("Zurücklehnen", "Shift", "R-Stick zurück"),
            ("Ducken, nach vorn", "Strg", "R-Stick vor"),
            ("Kupplung", "", "LB"),
            ("Handbremse", "Leertaste", ""),
            ("Trick in der Luft", "E", "A"),
            ("Scrub an der Kante", "G", "X"),
            ("Zurücksetzen", "R", "B"),
            ("Neustart", "N", "Select"),
            ("Ego-Sicht", "C", "Y"),
        };
        void Steuerung(float x, float y, float breit)
        {
            const float ZEILE = 36;
            float hoch = 130 + STEUERUNG.Length * ZEILE, tx = x + breit * .50f, px = x + breit * .68f;
            Zeichner.Flaeche(new Rect(x, y, breit, hoch), Zeichen.ERDE.Mit(.82f * auf));
            Zeichner.Text(x + 28, y + 36, "Steuerung", 28, Zeichen.PAPIER.Mit(auf), Schnitt.Fett);
            Zeichner.Text(tx, y + 36, "Tastatur", 22, Zeichen.Matt.Mit(auf), Schnitt.Halbfett);
            Zeichner.Text(px, y + 36, "Controller", 22, Zeichen.Matt.Mit(auf), Schnitt.Halbfett);
            float z = y + 80;
            foreach (var (was, tasten, pad) in STEUERUNG)
            {
                Zeichner.Flaeche(new Rect(x + 28, z - ZEILE / 2, breit - 56, 1), Zeichen.PAPIER.Mit(.14f * auf), false);
                Zeichner.Text(x + 28, z, was, 22, Zeichen.PAPIER.Mit(.84f * auf));
                Zeichner.Text(tx, z, tasten, 22, Zeichen.PAPIER.Mit(auf), Schnitt.Halbfett);
                Zeichner.Text(px, z, pad, 22, Zeichen.PAPIER.Mit(auf), Schnitt.Halbfett);
                z += ZEILE;
            }
            Zeichner.Text(x + 28, z + 8, "Ducken und vor der Kante loslassen: mehr Absprung", 22, Zeichen.GELB.Mit(auf));
        }

        // ---------- Ergebnis ----------
        string Ueberschrift()
        {
            var e = rennen.ergebnis;
            if (!e.geschafft) return rennen.lauf.modus == Modus.KO ? "Ausgeschieden" : rennen.lauf.modus == Modus.Front ? "Eingeholt" : "Abgebrochen";
            return rennen.lauf.modus switch
            {
                Modus.Front => "Entkommen",
                Modus.KO => "Sieg",
                Modus.Geist => e.geist == null ? "Geist gesetzt" : e.geist < 0 ? "Geist geschlagen" : "Im Ziel",
                _ => e.platz == 1 ? "Sieg" : e.platz <= 3 ? $"Podest, Platz {e.platz}" : $"Platz {e.platz}",
            };
        }
        string Unterzeile()
        {
            var e = rennen.ergebnis;
            string wo = $"{rennen.lauf.name}, {Kampagne.Stufen[rennen.stufe].name}";
            if (!e.geschafft) return rennen.lauf.modus == Modus.KO ? $"In Runde {e.runde}. {wo}" : wo;
            if (rennen.lauf.modus == Modus.Geist && e.geist == null) return "Beim nächsten Versuch fährt diese Runde als Geist mit";
            return wo;
        }
        void Ergebnis()
        {
            float B = Zeichner.B, y = 128;
            Abdunkeln(.78f);
            Zeichner.Text(X - 4, y, Ueberschrift(), 84, rennen.ergebnis.geschafft ? Zeichen.PAPIER : Zeichen.ROT, Schnitt.Fett);
            Zeichner.Text(X, y + 72, Unterzeile(), 28, Zeichen.Matt);
            Zeichen.Sterne(B - X - 3 * 84 * 1.18f + 14, y - 40, 84, wertung.sterne);

            // Punkte-Tabelle links
            float breit = rangliste != null ? Mathf.Min(760, (B - 2 * X) * .54f) : 860;
            y = 282;
            foreach (var z in wertung.zeilen)
            {
                Zeichner.Text(X, y, z.name, 28, Zeichen.PAPIER);
                Zeichner.Text(X + breit - 170, y, z.wert, 28, Zeichen.Matt, Schnitt.Normal, Rand.Rechts);
                Zeichner.Text(X + breit, y, Wertung.Tausender(z.punkte), 28, Zeichen.PAPIER, Schnitt.Halbfett, Rand.Rechts);
                Zeichner.Flaeche(new Rect(X, y + 25, breit, 1), Zeichen.PAPIER.Mit(.16f));
                y += 52;
            }
            y += 14;
            Zeichner.Text(X, y, "Punkte", 34, Zeichen.PAPIER, Schnitt.Fett);
            Zeichner.Text(X + breit, y, Wertung.Tausender(wertung.punkte), 44, Zeichen.GELB, Schnitt.Fett, Rand.Rechts);
            y += 54;
            if (rekord) { Zeichner.Text(X, y, "Neuer Rekord", 28, Zeichen.GELB, Schnitt.Fett); y += 42; }
            if (neuOffen != null) Zeichner.Text(X, y, "Neues Event offen: " + neuOffen.name, 28, Zeichen.GELB, Schnitt.Halbfett);

            if (rangliste != null) Rangliste(X + breit + 80, 262, B - X);

            // Knöpfe unten
            float kx = X, ky = Zeichner.H - 172;
            const float W = 330;
            bool weiter = naechstes != null && rennen.ergebnis.geschafft;
            if (weiter) { if (Knopf(new Rect(kx, ky, W, 74), "Nächstes Event", true)) { Starten(naechstes); return; } kx += W + 16; }
            if (Knopf(new Rect(kx, ky, W, 74), "Noch einmal", !weiter)) { Neustart(); return; }
            kx += W + 16;
            if (Knopf(new Rect(kx, ky, W, 74), "Zum Menü", false)) { ZumMenue(); return; }
            Hinweis(weiter ? "Als Nächstes: " + naechstes.name : "N startet sofort neu");
        }
        void Rangliste(float x, float y, float rechts)
        {
            for (int i = 0; i < rangliste.Count; i++, y += 72)
            {
                var g = rangliste[i];
                bool ich = g.rivale == null;
                Zeichner.Flaeche(new Rect(x, y, rechts - x, 64), ich ? Zeichen.PAPIER : Zeichen.PAPIER.Mit(.08f));
                var c = ich ? Zeichen.TINTE : Zeichen.PAPIER;
                Zeichner.Flaeche(new Rect(x, y, 8, 64), g.farbe);
                Zeichner.Text(x + 50, y + 32, (i + 1).ToString(), 34, c, Schnitt.Fett, Rand.Mitte);
                Zeichner.Text(x + 88, y + 32, g.name, 28, c, ich ? Schnitt.Fett : Schnitt.Halbfett);
                Zeichner.Text(rechts - 20, y + 32, g.zeit, 24, c.Mit(.8f), Schnitt.Normal, Rand.Rechts);
            }
        }
    }
}
