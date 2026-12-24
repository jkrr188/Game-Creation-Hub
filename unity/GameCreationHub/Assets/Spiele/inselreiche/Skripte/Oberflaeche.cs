using System;
using System.Collections;
using Spiele.Inselreiche.Regeln;
using UnityEngine;

namespace Spiele.Inselreiche
{
    /// <summary>Alle Anzeigen (UI Toolkit). Kennt nur den Spielstand zum Zeigen, ändert ihn nie, sondern meldet Wünsche als Ereignis.</summary>
    public sealed class Oberflaeche : MonoBehaviour
    {
        public static Oberflaeche Da { get; private set; }
        void Awake() { Da = this; }

#pragma warning disable CS0067
        public event Action<Partie> NeuesSpiel;
        public event Action Fortsetzen, ZumTitel, Beenden;
        /// <summary>Tat in der Leiste gewählt, die noch ein Feld braucht. null = Auswahl aufheben.</summary>
        public event Action<Tat?> TatGewaehlt;
        /// <summary>Fertige Tat ohne Feldwahl (Markt, Handel nach Zustimmung, Wetterzauber, Drachenhorn, Zug beenden) oder aus Feldmenü und Kampfkarte.</summary>
        public event Action<Aktion> Gewollt;
        public event Action Weiter;
        public event Action Rueckgaengig;
#pragma warning restore CS0067

        /// <summary>Liegt die Maus über einer Anzeige? Dann ignoriert das Brett Klicks.</summary>
        public bool MausDrauf => false;
        /// <summary>Ist ein Fenster offen (Markt, Regeln, Menü, Übergabe), das das Brett sperrt?</summary>
        public bool Gesperrt => false;

        public void Titel(bool kannFortsetzen, Partie vorgabe) { }
        /// <summary>Spielanzeige ein- oder ausblenden (aus während Auftritt, Übergabe, Rückblick).</summary>
        public void Spielansicht(bool an) { }
        /// <summary>Alle Zahlen neu zeichnen: Waren, Ruhm beider Teams, Wetter und Vorhersage, Glut, Aufträge, Kosten, Chronik.</summary>
        public void Aktualisiere(Spielstand s, bool darfRueckgaengig) { }
        /// <summary>Markiert die gewählte Tat in der Leiste.</summary>
        public void Auswahl(Tat? tat) { }
        /// <summary>Kurzer Satz unten in der Mitte, verschwindet von selbst.</summary>
        public void Hinweis(string text, bool fehler = false) { }
        /// <summary>Großer Schriftzug in der Mitte (Wetter, Auftrag erfüllt, Drache erwacht). Etwa 1,6 s / tempo.</summary>
        public IEnumerator Banner(string gross, string klein, Color farbe, float tempo) { yield break; }
        /// <summary>Kleine Karte neben der Maus zum Feld unter dem Zeiger. feld = -1 blendet aus.</summary>
        public void Feldkarte(Spielstand s, int feld, Vector2 bildschirm) { }
        /// <summary>Menü am angeklickten Feld mit allem, was hier geht (Kosten, Gründe). Wahl kommt über Gewollt.</summary>
        public void Feldmenue(Spielstand s, int feld, Vector2 bildschirm) { }
        /// <summary>Vor dem Kampf: Anzahl Ritter wählen, Würfel beider Seiten, Siegchance. Wahl kommt über Gewollt (Angriff) oder TatGewaehlt(null).</summary>
        public void Kampfkarte(Spielstand s, int von, int nach) { }
        /// <summary>Während des Kampfs: großer Aufruf an die Verteidiger, bis Weiter kommt (Leertaste oder Klick).</summary>
        public IEnumerator Abwehrruf(string teamname, int team, int wuerfel) { yield break; }
        /// <summary>
        /// Vollbild zwischen den Zügen: Ring aus Messing, „Laptop zu Team Blau drehen“, wer diese Runde die Maus hat, Knopf „Wir sind da“.
        /// gedreht = Text steht um so viele Grad gedreht, damit ihn das andere Team schon beim Drehen lesen kann; nach dem Drehen richtet er sich auf. Endet nach dem Klick.
        /// </summary>
        public IEnumerator Uebergabe(string teamname, int team, string spieler, int gedreht) { yield break; }
        /// <summary>Balken „Rückblick“ mit Satz zum Ereignis und Knopf Überspringen (setzt RueckblickAbgebrochen). null = ausblenden.</summary>
        public void Rueckblick(string text) { }
        public bool RueckblickAbgebrochen { get; set; }
        /// <summary>Endtafel: Sieger, Ruhm-Aufschlüsselung, kleine Statistik, „Nochmal“ und „Zum Titel“.</summary>
        public void Ende(Spielstand s) { }
        /// <summary>Alles schließen (Fenster, Menüs, Karten).</summary>
        public void Schliesse() { }
    }
}
