using System;
using System.Collections.Generic;
using Kampf;
using UnityEngine;

namespace Mx
{
    /// Alle Seiten außerhalb der Fahrt. Maus, Tastatur und Gamepad benutzen dieselben Felder (Kampf.Bedienung).
    /// Hier steht nur, welche Seite offen ist, die Seiten selbst stehen in Menue….cs. Kennt keine Szene: Was ein Knopf bewirkt, steckt in den Aktionen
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
            // Zurück aus den Einstellungen steht die Auswahl wieder dort, wo man herkam
            bool zurueck = seite == Seite.Einstellungen && s == einstellungenVon;
            seite = s;
            GlanzNeu();
            auf = 0;
            frisch = true;
            vorwahl = s == Seite.Karriere ? Kampagne.Nummer(wahl) : s == Seite.Frei ? Array.FindIndex(Strecken.Alle, x => x.id == freieStrecke) : zurueck ? s == Seite.Start ? 4 : 2 : 0;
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
            ergebnisSeit = 0;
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
            if (Event.current.type == EventType.Repaint) (knopfVorher, knopfJetzt) = (knopfJetzt, null);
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

        // ---------- Farben eines Bikes ----------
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
    }
}
