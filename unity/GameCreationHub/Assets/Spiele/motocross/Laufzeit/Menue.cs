using System;
using System.Collections.Generic;
using Kampf;
using UnityEngine;

namespace Mx
{
    /// Alle Seiten außerhalb der Fahrt. Maus, Tastatur und Gamepad benutzen dieselben Felder (Kampf.Bedienung).
    /// Kennt keine Szene: Was ein Knopf bewirkt, steckt in den Aktionen
    public partial class Menue
    {
        public enum Seite { Keine, Start, Karriere, Frei, Pause, Ergebnis, Garage, Einstellungen }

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
            Oeffne(Seite.Garage);
        }

        public Seite seite;
        public Spielstand stand;
        /// Ist die Szene dieser Strecke im Programm?
        public Func<string, bool> spielbar = _ => true;
        public Action<Lauf> Starten;
        public Action<string> FreiFahren;
        public Action Weiter, Neustart, ZumMenue, Beenden;
        /// Events im Freeride-Park, leer = keine bekannt
        public ParkZeile[] park = Array.Empty<ParkZeile>();
        /// Ist der Park die geladene Strecke?
        public bool imPark;

        Lauf wahl = Kampagne.Alle[0];
        string freieStrecke = "heide";
        float auf;
        /// So viele Schritte nach unten und nach rechts bis zum Feld, das auf der neuen Seite gewählt ist
        int vorwahl = -1, vorwahlX;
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
            // Zurück aus Einstellungen oder Werkstatt steht die Auswahl wieder dort, wo man herkam
            bool zurueck = seite == Seite.Einstellungen && s == einstellungenVon, ausWerkstatt = seite == Seite.Garage && s == garageVon;
            seite = s;
            GlanzNeu();
            auf = 0;
            frisch = true;
            vorwahl = s == Seite.Karriere ? Kampagne.Nummer(wahl) : s == Seite.Frei ? Array.FindIndex(Strecken.Alle, x => x.id == freieStrecke) : zurueck ? s == Seite.Start ? 4 : freieFahrt ? 3 : 2 : ausWerkstatt ? s == Seite.Start ? 3 : 2 : 0;
            vorwahlX = 0;
            Bedienung.Leere();
            OeffneReiter(Reiter.Bike, s == Seite.Garage);
        }
        /// Nach Bedienung.Beende: Auf einer neuen Seite ist gleich ein Feld gewählt, Enter wirkt also sofort. Die Maus übernimmt, sobald sie sich bewegt
        public void Vorwaehlen()
        {
            if (vorwahl < 0 || frisch || seite == Seite.Keine || Event.current.type != EventType.Repaint) return;
            if (Bedienung.MitMaus) { vorwahl = -1; return; } // sonst leuchtet nach einem Klick eine andere Zeile als die unter der Maus
            if (seite == Seite.Einstellungen) Bedienung.Fokus = BLAETTER.Length; // die erste Zeile unter den Reitern
            else for (int i = 0; i <= vorwahl; i++) Bedienung.Bewege(0, 1);
            for (int i = 0; i < vorwahlX; i++) Bedienung.Bewege(1, 0);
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
            seitErgebnis = 0;
            Oeffne(Seite.Ergebnis);
        }

        // ---------- Tasten ----------
        public void Tasten(int dx, int dy, bool ja, bool zurueck)
        {
            if (seite == Seite.Einstellungen) { EinstellungenTasten(dx, dy, ja, zurueck); return; }
            // Auf der Karriere-Seite wählt links/rechts die Stufe, die Liste bleibt stehen
            if (seite == Seite.Karriere && dx != 0) stand.stufe = Mathf.Clamp(stand.stufe + dx, 0, 2);
            else if (seite == Seite.Garage && (dx < 0 && zeileLinks || dx > 0 && zeileRechts)) { }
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
            takt = dt;
            auf = Mathf.Min(1, auf + dt * 5);
            frisch = false;
            if (seite == Seite.Ergebnis && rangliste != null && (listeAlt += dt) > .5f)
            {
                listeAlt = 0;
                rangliste = rennen.Rangliste();
            }
            switch (seite)
            {
                case Seite.Start: Startseite(); break;
                case Seite.Karriere: Karriere(); break;
                case Seite.Frei: Freies(); break;
                case Seite.Garage: Garage(dt); break;
                case Seite.Pause: Pause(); break;
                case Seite.Ergebnis: Ergebnis(); break;
                case Seite.Einstellungen: EinstellungenSeite(); break;
            }
        }

        // ---------- Bausteine ----------
        static string Meter(StreckenBild k) => k.Da ? $"{k.Laenge / 1000:0.0} km, {k.Spruenge} Sprünge".Replace('.', ',') : "";
        /// „#rrggbb“. Gezeichnet wird in linearen Farben, sonst wirkt alles blass
        static Color Farbe(string hex)
        {
            float K(int i) => Mathf.Pow(Convert.ToInt32(hex.Substring(i, 2), 16) / 255f, 2.2f);
            return new Color(K(1), K(3), K(5), 1);
        }
        /// Womit man gerade fährt, führt in die Werkstatt
        void BikeKnopf(Rect r)
        {
            bool los = Bedienung.Knopf(r, out bool hell);
            float g = Weich(Glanz("Bike", hell));
            Zeichen.Schild(r, Zeichen.PAPIER.Mit(.12f * auf));
            Zeichen.Schild(new Rect(r.x, r.y, r.width * g, r.height), Zeichen.GELB.Mit(auf));
            var c = (g > .4f ? Zeichen.TINTE : Zeichen.PAPIER).Mit(auf);
            Zeichner.Echt(new Rect(r.x + 24, r.y + 14, 12, r.height - 28), Farbe(bike.farbe).Mit(auf));
            Zeichner.Echt(new Rect(r.x + 36, r.y + 14, 6, r.height - 28), Farbe(bike.akzent).Mit(auf));
            Zeichen.Schrift(r.x + 60, r.center.y, bike.name, 28, c);
            if (los) { Klang(true); OeffneGarage(); }
        }
        string fotoJetzt = "", fotoWar = "";
        float fotoZeit = 1;
        const float FOTO = 700, FOTOHOCH = 560;
        /// Karriere und Freies Fahren: oben rechts das Bild der gewählten Strecke, das nach links und unten im Dunkel ausläuft. Ein Wechsel blendet über
        void Kopfbild(string id)
        {
            if (id != fotoJetzt) (fotoWar, fotoJetzt, fotoZeit) = (fotoJetzt, id, 0);
            fotoZeit = Mathf.Min(1, fotoZeit + takt * 4);
            Zeichen.Flaeche(new Rect(0, 0, Zeichner.B, Zeichner.H), Zeichen.ERDE.Mit(auf), false);
            var r = new Rect(FOTO, 0, Zeichner.B - FOTO, FOTOHOCH);
            if (fotoZeit < 1 && fotoWar != "") Zeichen.Foto(fotoWar, r, auf);
            if (!Zeichen.Foto(id, r, auf * (fotoWar == "" ? 1 : fotoZeit))) return;
            Zeichen.Verlauf("links", new Rect(FOTO - 1, 0, 420, FOTOHOCH + 1), auf);
            Zeichen.Verlauf("unten", new Rect(FOTO - 1, FOTOHOCH - 420, r.width + 2, 421), auf);
        }
        /// Kopf der rechten Hälfte: Name, Unterzeile und Text über dem Fuß des Bildes. Gibt zurück, wo es darunter weitergeht
        float Kopf(float x, float breit, string name, string klein, string text)
        {
            Zeichen.Schrift(x - 3, 432, name, breit > 700 ? 68 : 54, Zeichen.PAPIER.Mit(auf), Rand.Links, true);
            Zeichner.Text(x, 488, klein, 26, Zeichen.GELB.Mit(auf), Schnitt.Halbfett, Rand.Links, true);
            return 516 + Zeichner.Absatz(x, 516, Mathf.Min(breit, 760), text, 25, Zeichen.PAPIER.Mit(.92f * auf));
        }
        /// Rechte Hälfte: linke Kante und Breite des Inhalts
        static float RechtsX => X + SPALTE + 60;
        static float RechtsB => Zeichner.B - RechtsX - 90;
        const float UNTEN = 850;
        /// Unter jeder Liste steht dasselbe an derselben Stelle. true = zurück gedrückt
        bool Fusszeile()
        {
            if (Punkt(X, UNTEN, "Zurück", 300, 36, "")) { Oeffne(Seite.Start); return true; }
            BikeKnopf(new Rect(X + 330, UNTEN - 32, SPALTE - 354, 64));
            return seite is not (Seite.Karriere or Seite.Frei);
        }
        /// Grund einer Zeile in einer Liste: gelb unter Maus oder Tasten, Papier = gewählt. Gibt die Schriftfarbe zurück
        Color Zeilengrund(Rect r, string name, bool hell, bool gewaehlt, out bool gelb)
        {
            float g = Weich(Glanz(name, hell));
            Zeichen.Schild(r, (gewaehlt ? Zeichen.PAPIER : Zeichen.PAPIER.Mit(.08f)).Mit(auf));
            Zeichen.Schild(new Rect(r.x, r.y, r.width * g, r.height), Zeichen.GELB.Mit(auf));
            gelb = g > .4f;
            return (gelb || gewaehlt ? Zeichen.TINTE : Zeichen.PAPIER).Mit(auf);
        }

        // ---------- Karriere ----------
        void Karriere()
        {
            Kopfbild(wahl.strecke);
            Zeichen.Schrift(X - 4, 86, "Karriere", 72, Zeichen.PAPIER.Mit(auf));
            Zeichner.Text(X + SPALTE - 48, 94, $"{stand.Sterne} von {Spielstand.Hoechstens} Sternen", 24, Zeichen.PAPIER.Mit(.92f * auf), Schnitt.Halbfett, Rand.Rechts);
            for (int i = 0; i < Kampagne.Alle.Length; i++) if (Zeile(Kampagne.Alle[i], i + 1, new Rect(X - 24, 150 + i * 108, SPALTE, 100))) return;
            if (Fusszeile()) return;
            Einzelheiten(RechtsX, RechtsB);
            Tastenzeile("[Enter|A] starten [Links][Rechts] Stufe [G|Y] Werkstatt [Esc|B] zurück");
        }
        string Warum(Lauf l, bool da) => !da ? "Strecke fehlt in diesem Programm" : $"Erst {stand.Vorgaenger(l)?.name} schaffen";
        /// true = gestartet
        bool Zeile(Lauf l, int nr, Rect r)
        {
            bool da = spielbar(l.strecke), offen = da && stand.Offen(l);
            bool los = Bedienung.Knopf(r, out bool hell);
            // Mit der Maus wählt erst der Klick: Auf dem Weg zu „Starten“ fährt sie über andere Zeilen. Der zweite Klick auf die gewählte Zeile startet
            bool schon = wahl == l;
            if (hell && !Bedienung.MitMaus || los) wahl = l;
            if (Bedienung.MitMaus && !schon) los = false;
            bool gewaehlt = wahl == l;
            var schrift = Zeilengrund(r, l.id, hell, gewaehlt, out bool gelb);
            bool aufHell = gelb || gewaehlt;
            float m = r.center.y;
            var (grund, zahl) = !offen ? (schrift.Mit(.13f), schrift.Mit(.85f)) : gelb ? (Zeichen.TINTE.Mit(auf), Zeichen.PAPIER.Mit(auf)) : (Zeichen.GELB.Mit(auf), Zeichen.TINTE.Mit(auf));
            Zeichen.Tafel(new Rect(r.x + 24, m - 34, 60, 68), nr.ToString(), grund, zahl);
            Zeichen.Schrift(r.x + 108, m - 17, l.name, 34, schrift.Mit(offen || aufHell ? 1 : .8f));
            Zeichner.Text(r.x + 108, m + 21, offen ? Art(l) : Warum(l, da), 22, schrift.Mit(aufHell ? 1 : .86f), aufHell ? Schnitt.Halbfett : Schnitt.Normal);
            if (offen)
            {
                int n = stand.Von(l).sterne;
                for (int i = 0; i < 3; i++) Zeichen.Stern(new Rect(r.xMax - 146 + i * 38, m - 17, 34, 34), i < n ? aufHell ? schrift : Zeichen.GELB.Mit(auf) : schrift.Mit(aufHell ? .28f : .18f));
            }
            else Zeichner.Form("schloss", new Rect(r.xMax - 66, m - 20, 34, 40), schrift.Mit(.75f));
            if (!los) return false;
            Klang(true);
            if (offen) Starten(l);
            return offen;
        }
        static string Art(Lauf l) => l.modus switch
        {
            Modus.Rennen => $"Rennen über {l.runden} Runden",
            Modus.KO => "K.O.-Rennen",
            Modus.Front => "Verfolgung",
            Modus.Geist => "Eine Runde allein",
            _ => "Freies Fahren",
        };
        static List<string> Ziele(Lauf l, int stufe)
        {
            var z = new List<string> { l.ziel };
            if (l.modus is Modus.Rennen or Modus.Geist) z.Add("Unter " + Wertung.Uhr(Kampagne.Sollzeit(l, stufe), 0) + " bleiben");
            if (l.perfekt > 0) z.Add($"{l.perfekt} perfekte Landungen");
            return z;
        }

        void Einzelheiten(float x, float breit)
        {
            var l = wahl;
            bool da = spielbar(l.strecke), offen = da && stand.Offen(l);
            var karte = StreckenBild.Hol(l.strecke);
            // Auf 4:3-Bildschirmen reicht der Platz nicht für Karte und Ziele nebeneinander
            bool platz = breit > 700;
            float y = Kopf(x, breit, l.name, Art(l), l.text);
            const float KARTE = 200;
            if (platz)
            {
                karte.Zeichne(new Rect(x + breit - KARTE, 594, KARTE, KARTE), Zeichen.PAPIER.Mit(auf));
                Zeichner.Text(x + breit - KARTE - 24, 742, Strecken.Info(l.strecke).ort, 22, Zeichen.Matt.Mit(auf), Schnitt.Normal, Rand.Rechts);
                Zeichner.Text(x + breit - KARTE - 24, 772, Meter(karte), 22, Zeichen.Matt.Mit(auf), Schnitt.Normal, Rand.Rechts);
            }
            y = Mathf.Max(y + 32, 618);
            foreach (string z in Ziele(l, stand.stufe))
            {
                Zeichner.Form("raute-voll", new Rect(x + 1, y - 8, 16, 16), Zeichen.Licht(Zeichen.GELB).Mit(auf));
                Zeichner.Text(x + 32, y, z, 25, Zeichen.PAPIER.Mit(auf), Schnitt.Halbfett);
                y += 38;
            }
            y = 822;
            const float LUECKE = 10;
            float w = (breit - 2 * LUECKE) / 3;
            for (int i = 0; i < 3; i++)
            {
                var q = new Rect(x + i * (w + LUECKE), y - 25, w, 50);
                bool los = Bedienung.Knopf(q, out bool hell), an = i == stand.stufe;
                float g = Weich(Glanz("Stufe " + i, hell && Bedienung.MitMaus));
                Zeichen.Schild(q, (an ? Zeichen.PAPIER : Zeichen.PAPIER.Mit(.12f)).Mit(auf));
                Zeichen.Schild(new Rect(q.x, q.y, q.width * g, q.height), Zeichen.GELB.Mit(auf));
                Zeichen.Schrift(q.center.x, q.center.y, Kampagne.Stufen[i].name, 26, (an || g > .5f ? Zeichen.TINTE : Zeichen.PAPIER).Mit(auf), Rand.Mitte);
                if (los) { Klang(true); stand.stufe = i; }
            }
            y += 50;
            var e = stand.Von(l);
            string best = e.sterne == 0 ? "Noch nicht geschafft" : $"Rekord: {Wertung.Tausender(e.punkte)} Punkte" + (e.zeit > 0 ? ", " + Wertung.Uhr(e.zeit, 2) : "");
            // Womit er gefahren wurde. Auf 4:3-Bildschirmen reicht der Platz nicht
            if (breit > 900 && e.sterne > 0 && stand.BestMit(l.id) is { } mit) best += $" ({Bikes.Finde(mit.bike)?.name}, {mit.Paket()?.name ?? "eigener Aufbau"})";
            Zeichner.Text(x, y, Kampagne.Stufen[stand.stufe].text, 22, Zeichen.Matt.Mit(auf));
            Zeichner.Text(x + breit, y, best, 22, Zeichen.PAPIER.Mit(auf), Schnitt.Halbfett, Rand.Rechts);
            if (!offen)
            {
                Zeichen.Schild(new Rect(x, STARTEN, breit, 74), Zeichen.PAPIER.Mit(.08f * auf));
                Zeichner.Form("schloss", new Rect(x + 32, STARTEN + 18, 32, 38), Zeichen.PAPIER.Mit(.8f * auf));
                Zeichen.Schrift(x + 86, STARTEN + 37, Warum(l, da), 28, Zeichen.PAPIER.Mit(auf));
            }
            else if (SchildKnopf(new Rect(x, STARTEN, breit, 74), "Starten", true, 36)) Starten(l);
        }
        const float STARTEN = 904;

        // ---------- Freies Fahren ----------
        /// Beste Runde auf dieser Strecke in Sekunden, 0 = noch keine
        public Func<string, float> Bestzeit = _ => 0;
        void Freies()
        {
            var info = Strecken.Info(freieStrecke);
            Kopfbild(info.id);
            Zeichen.Schrift(X - 4, 86, "Freies Fahren", 72, Zeichen.PAPIER.Mit(auf));
            const float HOCH = 204;
            float y = 150;
            foreach (var s in Strecken.Alle)
            {
                var r = new Rect(X - 24, y, SPALTE, HOCH);
                bool da = spielbar(s.id), los = Bedienung.Knopf(r, out bool hell), schon = freieStrecke == s.id;
                if (hell && !Bedienung.MitMaus || los) freieStrecke = s.id;
                if (Bedienung.MitMaus && !schon) los = false;
                bool an = freieStrecke == s.id;
                var schrift = Zeilengrund(r, s.id, hell, an, out bool gelb);
                bool aufHell = an || gelb;
                float x = r.x + 40;
                if (Zeichen.Foto(s.id, new Rect(r.x + 28, r.y + 14, 260, HOCH - 28), auf * (da ? 1 : .4f))) x = r.x + 314;
                Zeichen.Schrift(x, r.center.y - 34, s.name, 38, schrift);
                Zeichner.Text(x, r.center.y + 8, da ? s.ort : "Fehlt in diesem Programm", 24, schrift.Mit(aufHell ? 1 : .86f), aufHell ? Schnitt.Halbfett : Schnitt.Normal);
                float t = Bestzeit(s.id);
                if (da) Zeichner.Text(x, r.center.y + 42, t > 0 ? "Beste Runde " + Wertung.Uhr(t, 2) : "Noch keine Zeit", 22, schrift.Mit(aufHell ? 1 : .86f));
                else Zeichner.Form("schloss", new Rect(r.xMax - 66, r.center.y + 34, 34, 40), schrift.Mit(.75f));
                if (los && da) { Klang(true); FreiFahren(s.id); return; }
                y += HOCH + 12;
            }
            if (Fusszeile()) return;
            float rx = RechtsX, breit = RechtsB;
            var karte = StreckenBild.Hol(info.id);
            float unten = Kopf(rx, breit, info.name, info.ort, info.text), g = Mathf.Min(STARTEN - 30 - unten - 20, 300);
            karte.Zeichne(new Rect(rx + breit - g, STARTEN - 30 - g, g, g), Zeichen.PAPIER.Mit(auf));
            float best = Bestzeit(info.id), z = unten + 40;
            void Wert(string was, string wert)
            {
                Zeichner.Text(rx, z, was, 25, Zeichen.Matt.Mit(auf));
                Zeichner.Text(rx + 190, z, wert, 25, Zeichen.PAPIER.Mit(auf), Schnitt.Halbfett);
                z += 40;
            }
            Wert("Strecke", Meter(karte));
            Wert("Beste Runde", best > 0 ? Wertung.Uhr(best, 2) : "noch keine");
            if (best > 0 && stand.BestMit(info.id) is { } mit) Wert("Gefahren mit", Bikes.Finde(mit.bike)?.name ?? bike.name);
            Zeichner.Text(rx, STARTEN - 28, "Ohne Gegner, ohne Ende. Gut zum Üben.", 22, Zeichen.Matt.Mit(auf));
            if (spielbar(info.id) && SchildKnopf(new Rect(rx, STARTEN, breit, 74), "Losfahren", true, 36)) { FreiFahren(info.id); return; }
            Tastenzeile("[Enter|A] losfahren [G|Y] Werkstatt [Esc|B] zurück");
        }

        // ---------- Pause ----------
        /// Die Fahrt, die gerade steht. Setzt Motocross
        public Rennen laeuft;
        void Pause()
        {
            Zeichen.Flaeche(new Rect(0, 0, Zeichner.B, Zeichner.H), Zeichen.ERDE.Mit(.45f * auf), false);
            Zeichen.Verlauf("links", new Rect(0, 0, 1080, Zeichner.H), .97f * auf);
            Zeichen.Schrift(X - 5, 190, "Pause", 112, Zeichen.PAPIER.Mit(auf), Rand.Links, true);
            if (laeuft is { } r) Zeichner.Text(X, 264, r.lauf.modus == Modus.Frei ? imPark ? "Freeride-Park" : "Freies Fahren, " + r.lauf.name : $"{r.lauf.name}, {Kampagne.Stufen[r.stufe].name}", 28, Zeichen.PAPIER.Mit(.92f * auf), Schnitt.Halbfett, Rand.Links, true);
            float y = 370;
            if (Punkt(X, y, "Weiter", SPALTE, 44, "")) { Weiter(); return; }
            if (Punkt(X, y += 74, imPark ? "Wieder auf den Gipfel" : "Neu starten", SPALTE, 44, "")) { Neustart(); return; }
            if (freieFahrt && Punkt(X, y += 74, "Werkstatt", SPALTE, 44, "")) { OeffneGarage(); return; }
            if (Punkt(X, y += 74, "Einstellungen", SPALTE, 44, "")) { OeffneEinstellungen(); return; }
            if (Punkt(X, y += 74, "Zum Menü", SPALTE, 44, "")) { ZumMenue(); return; }
            if (Punkt(X, y += 74, "Beenden", SPALTE, 44, "")) Beenden();
            Tastenzeile(freieFahrt ? "[Enter|A] wählen [G|Y] Werkstatt [Esc|B] weiterfahren" : "[Enter|A] wählen [Esc|B] weiterfahren");
            float breit = Mathf.Min(Zeichner.B - X - SPALTE - 90, imPark ? 860 : 620), x = Zeichner.B - 90 - breit;
            if (imPark && park.Length > 0)
            {
                float hoch = Medaillen(x, 120, breit), g = Mathf.Min(breit, 900 - hoch);
                StreckenBild.Hol(Strecken.Park.id).Zeichne(new Rect(x + breit - g, 144 + hoch, g, g), Zeichen.PAPIER.Mit(auf));
            }
            else if (laeuft != null) Zwischenstand(laeuft, x, 120, breit);
        }
        /// Wie es gerade steht: die Ziele des Events mit dem Stand von jetzt, darunter die Karte mit allen Fahrern
        void Zwischenstand(Rennen r, float x, float y, float breit)
        {
            const float ZEILE = 50;
            var werte = new List<(string was, string wert, bool gut)>();
            var l = r.lauf;
            if (r.feld != null) werte.Add(("Platz", $"{r.platz} von {(l.modus == Modus.KO ? r.Gesamt - r.koRunde + 1 : r.Gesamt)}", r.platz == 1));
            if (r.front != null) werte.Add(("Vorsprung vor der Front", $"{Mathf.Max(0, r.front.abstand):0} m", false));
            else if (l.modus != Modus.Geist) werte.Add(("Runde", r.Endlos ? r.Runde.ToString() : $"{r.Runde} von {r.Runden}", false));
            werte.Add((r.Endlos ? "Diese Runde" : "Zeit", Wertung.Uhr(r.Endlos ? r.b.rundenzeit : r.zeit, 1), false));
            if (l.modus is Modus.Rennen or Modus.Geist) werte.Add(("Sollzeit", Wertung.Uhr(r.Sollzeit, 0), false));
            if (r.b.bestzeit > 0) werte.Add(("Beste Runde", Wertung.Uhr(r.b.bestzeit, 2), false));
            if (l.perfekt > 0) werte.Add(("Perfekte Landungen", $"{r.flow.perfekt} von {l.perfekt}", r.flow.perfekt >= l.perfekt));
            float oben = 84 + werte.Count * ZEILE, g = Mathf.Min(breit - 56, 850 - oben - 28);
            Zeichen.Flaeche(new Rect(x, y, breit, oben + g + 28), Zeichen.ERDE.Mit(.95f * auf));
            Zeichen.Flaeche(new Rect(x, y, breit, 5), Zeichen.GELB.Mit(auf), false);
            Zeichen.Schrift(x + 28, y + 46, "Zwischenstand", 32, Zeichen.PAPIER.Mit(auf));
            float z = y + 84 + ZEILE / 2;
            foreach (var (was, wert, gut) in werte)
            {
                Zeichner.Text(x + 28, z, was, 25, Zeichen.Matt.Mit(auf));
                Zeichner.Text(x + breit - 28, z, wert, 28, (gut ? Zeichen.GELB : Zeichen.PAPIER).Mit(auf), Schnitt.Fett, Rand.Rechts);
                Zeichen.Flaeche(new Rect(x + 28, z + ZEILE / 2 - 1, breit - 56, 1), Zeichen.PAPIER.Mit(.14f * auf), false);
                z += ZEILE;
            }
            var karte = StreckenBild.Hol(l.strecke);
            var q = new Rect(x + (breit - g) / 2, y + oben + 14, g, g);
            karte.Zeichne(q, Zeichen.PAPIER.Mit(auf));
            if (r.feld != null) foreach (var v in r.feld.alle) if (!v.raus) karte.Fahrer(q, v.b.x, v.b.z, 7, v.farbe);
            if (r.front != null)
            {
                var p = r.T.Ort(Mathf.Repeat(r.front.s, r.T.L), 0, out _);
                karte.Fahrer(q, p.x, p.z, 10, Zeichen.ROT);
            }
            karte.Fahrer(q, r.b.x, r.b.z, 10, Zeichen.GELB);
        }
        /// Park-Events mit Medaille, Bestwert und der nächsten Grenze. Gibt die Höhe zurück
        float Medaillen(float x, float y, float breit)
        {
            float hoch = 84 + park.Length * 68;
            Zeichen.Flaeche(new Rect(x, y, breit, hoch), Zeichen.ERDE.Mit(.95f * auf));
            Zeichen.Flaeche(new Rect(x, y, breit, 5), Zeichen.GELB.Mit(auf), false);
            Zeichen.Schrift(x + 28, y + 44, "Events im Park", 32, Zeichen.PAPIER.Mit(auf));
            Zeichner.Text(x + breit - 28, y + 44, "Fahr durch ein Tor", 22, Zeichen.Matt.Mit(auf), Schnitt.Normal, Rand.Rechts);
            for (int i = 0; i < park.Length; i++)
            {
                var p = park[i];
                var m = stand.Park(p.id);
                float m0 = y + 106 + i * 68;
                string ziel = m.stufe < 3 ? p.Ziel(m.stufe + 1) : "Gold geholt";
                Anzeige.Muenze(x + 50, m0, 21, m.stufe, auf);
                Zeichner.Text(x + 90, m0 - 13, p.name, 26, Zeichen.PAPIER.Mit(auf), Schnitt.Halbfett);
                Zeichner.Text(x + 90, m0 + 16, p.was, 20, Zeichen.PAPIER.Mit(.80f * auf));
                Zeichner.Text(x + breit - 28, m0 - 13, m.best > 0 ? p.Wert(m.best) : "Noch offen", 26, (m.best > 0 ? Zeichen.GELB : Zeichen.Matt).Mit(auf), Schnitt.Halbfett, Rand.Rechts);
                // Auf 4:3-Bildschirmen reicht die Zeile nur für die Beschreibung
                if (breit > 800) Zeichner.Text(x + breit - 28, m0 + 16, ziel, 20, Zeichen.PAPIER.Mit(.80f * auf), Schnitt.Normal, Rand.Rechts);
            }
            return hoch;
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
        /// Sekunden seit dem Öffnen: Punkte zählen hoch, die Sterne springen nacheinander auf
        float seitErgebnis;
        void Ergebnis()
        {
            float B = Zeichner.B, zaehlt = Weich(Mathf.Clamp01(seitErgebnis / 1.2f));
            seitErgebnis += takt;
            bool gut = rennen.ergebnis.geschafft;
            Zeichen.Flaeche(new Rect(0, 0, B, Zeichner.H), Zeichen.ERDE.Mit(.72f * auf), false);
            Zeichen.Verlauf("links", new Rect(0, 0, B * .9f, Zeichner.H), .95f * auf);
            Zeichen.Schrift(X - 5, 116, Ueberschrift(), 104, (gut ? Zeichen.PAPIER : Zeichen.ROT).Mit(auf), Rand.Links, true);
            Zeichner.Text(X, 188, Unterzeile(), 28, Zeichen.PAPIER.Mit(.92f * auf), Schnitt.Halbfett, Rand.Links, true);
            const float STERN = 92;
            for (int i = 0; i < 3; i++)
            {
                float mx = B - 90 - STERN * (.5f + (2 - i) * 1.16f), an = i < wertung.sterne ? Mathf.Clamp01((seitErgebnis - .45f - i * .28f) * 6) : 0, g = STERN * (1 + .45f * an * (1 - an) * 4 * .5f);
                Zeichen.Stern(new Rect(mx - STERN / 2, 130 - STERN / 2, STERN, STERN), Zeichen.PAPIER.Mit(.16f * auf));
                if (an > 0) Zeichen.Stern(new Rect(mx - g / 2, 130 - g / 2, g, g), Zeichen.GELB.Mit(an * auf));
            }

            // Punkte-Tabelle links
            float breit = rangliste != null ? Mathf.Min(760, (B - 2 * X) * .54f) : 860, y = 276;
            foreach (var z in wertung.zeilen)
            {
                Zeichner.Text(X, y, z.name, 28, Zeichen.PAPIER.Mit(auf));
                Zeichner.Text(X + breit - 150, y, z.wert, 26, Zeichen.Matt.Mit(auf), Schnitt.Normal, Rand.Rechts);
                Zeichner.Text(X + breit - 24, y, Wertung.Tausender(z.punkte), 28, Zeichen.PAPIER.Mit(auf), Schnitt.Halbfett, Rand.Rechts);
                Zeichen.Flaeche(new Rect(X, y + 25, breit - 24, 1), Zeichen.PAPIER.Mit(.18f * auf), false);
                y += 52;
            }
            y += 34;
            Zeichen.Schild(new Rect(X - 24, y - 42, breit + 24, 84), Zeichen.PAPIER.Mit(.12f * auf));
            Zeichen.Schrift(X + 6, y, "Punkte", 38, Zeichen.PAPIER.Mit(auf));
            Zeichen.Schrift(X + breit - 24, y, Wertung.Tausender(Mathf.RoundToInt(wertung.punkte * zaehlt)), 58, Zeichen.GELB.Mit(auf), Rand.Rechts);
            y += 82;
            if (rekord)
            {
                float w = Zeichner.Breite("Neuer Rekord", 28, Schnitt.Fett) + 56;
                Zeichen.Schild(new Rect(X - 24, y - 24, w, 48), Zeichen.GELB.Mit(auf));
                Zeichen.Schrift(X + 4, y, "Neuer Rekord", 28, Zeichen.TINTE.Mit(auf));
                if (neuOffen != null) Zeichner.Text(X + w + 6, y, "Neu offen: " + neuOffen.name, 26, Zeichen.PAPIER.Mit(auf), Schnitt.Halbfett);
            }
            else if (neuOffen != null) Zeichner.Text(X, y, "Neu offen: " + neuOffen.name, 26, Zeichen.PAPIER.Mit(auf), Schnitt.Halbfett);

            if (rangliste != null) Rangliste(X + breit + 70, 250, B - 90);

            // Knöpfe unten
            float kx = X - 18, ky = STARTEN;
            const float W = 330;
            bool weiter = naechstes != null && gut;
            if (weiter) { if (SchildKnopf(new Rect(kx, ky, W, 74), "Nächstes Event", true, 32)) { Starten(naechstes); return; } kx += W + 14; }
            if (SchildKnopf(new Rect(kx, ky, W, 74), "Noch einmal", !weiter, 32)) { Neustart(); return; }
            kx += W + 14;
            if (SchildKnopf(new Rect(kx, ky, W, 74), "Zum Menü", false, 32)) { ZumMenue(); return; }
            if (weiter && kx + W + 40 + Zeichner.Breite("Weiter mit " + naechstes.name, 26, Schnitt.Halbfett) < B - 90) Zeichner.Text(kx + W + 40, ky + 37, "Weiter mit " + naechstes.name, 26, Zeichen.PAPIER.Mit(auf), Schnitt.Halbfett);
            Tastenzeile($"[Enter|A] wählen [{Eingabe.Name(Aktion.Neustart)}|Select] sofort neu [Esc|B] zum Menü");
        }
        void Rangliste(float x, float y, float rechts)
        {
            for (int i = 0; i < rangliste.Count; i++, y += 76)
            {
                var g = rangliste[i];
                bool ich = g.rivale == null;
                Zeichen.Schild(new Rect(x, y, rechts - x, 68), (ich ? Zeichen.PAPIER : Zeichen.PAPIER.Mit(.10f)).Mit(auf));
                var c = (ich ? Zeichen.TINTE : Zeichen.PAPIER).Mit(auf);
                Zeichen.Schrift(x + 44, y + 34, (i + 1).ToString(), 38, c, Rand.Mitte);
                Zeichen.Echt(new Rect(x + 76, y + 18, 8, 32), g.farbe.Mit(auf));
                Zeichner.Text(x + 100, y + 34, g.name, 28, c, ich ? Schnitt.Fett : Schnitt.Halbfett);
                Zeichner.Text(rechts - 26, y + 34, g.zeit, 25, c, Schnitt.Halbfett, Rand.Rechts);
            }
        }
    }
}
