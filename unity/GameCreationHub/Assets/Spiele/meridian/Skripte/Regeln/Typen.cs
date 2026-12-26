using System;
using System.Collections.Generic;

namespace Spiele.Meridian.Regeln
{
    // Reine Spielregeln ohne Unity: laufen auch im Test ohne Editor (unity/werkzeuge/meridiantest).

    public enum Phase { Verstaerken, Angreifen, Nachruecken, Verlegen, Vorbei }

    public enum Karte { Nachschub, Luftlandung, Sabotage, Waffenruhe, Eilmarsch, Verdunkelung }

    /// <summary>Was die Welt in dieser Runde bereithält.</summary>
    public enum Weltlage { Ruhig, Sturm, Vulkan, Aufschwung, Finsternis }

    public enum Tat { Setzen, BunkerBauen, Angriff, Sturmangriff, Nachruecken, Verlegen, Karte, Weiter }

    /// <summary>Offene Ziele. Jedes zählt nur für den Ersten, der es schafft.</summary>
    public enum Ziel { ZweiRegionen, Grossreich, Blitzzug, Hauptstadtfall, PolZuPol, Weltenbummler, Festungsbauer, Nachtjaeger, Seemacht, Heerfuehrer, Vulkanfuerst, Goliath }

    public enum Geheimart { Region, DreiOrte, Hauptstadt }

    /// <summary>Was passiert ist. Die Anzeige spielt diese Ereignisse der Reihe nach ab.</summary>
    public enum Was
    {
        SpielStart, RundenStart, LageWechsel, Vulkanausbruch, ZugStart, Gesetzt, BunkerGebaut, Kampf, Erobert, Nachgerueckt, Verlegt,
        KarteGespielt, KarteGezogen, ZielErfuellt, GeheimErfuellt, Ausgeschieden, Aufstand, ZugEnde, Sieg
    }

    [Serializable]
    public sealed class Gebiet
    {
        /// <summary>-1 = frei, sonst Spieler.</summary>
        public int besitzer = -1;
        public int truppen;
        public bool bunker;
        /// <summary>Hier steht die Hauptstadt dieses Spielers, auch wenn sie erobert ist. -1 = keine.</summary>
        public int hauptstadtVon = -1;
    }

    [Serializable]
    public sealed class Geheimauftrag
    {
        public Geheimart art;
        public int region = -1, spieler = -1;
        public int[] orte = new int[0];
        public bool erfuellt;
    }

    [Serializable]
    public sealed class Spieler
    {
        public string name = "";
        /// <summary>0 = Mensch, 1 bis 3 = Computer leicht, normal, stark.</summary>
        public int wer;
        /// <summary>Wer zusammenspielt, hat dieselbe Zahl. Ohne Teams = eigene Nummer.</summary>
        public int team;
        public int hauptstadt = -1;
        public List<int> karten = new List<int>();
        public int sterne;
        public Geheimauftrag geheim = new Geheimauftrag();
        /// <summary>Hat seinen Geheimauftrag schon angesehen.</summary>
        public bool geheimGesehen;
        /// <summary>Truppen, die er sich mit einem Stern verdient hat und beim nächsten Verstärken bekommt.</summary>
        public int praemie;
        /// <summary>Kein Gebiet mehr. Kommt einmal mit einem Aufstand zurück.</summary>
        public bool raus, aufstandVerbraucht;
        /// <summary>Waffenruhe mit diesem Spieler bis zum eigenen nächsten Zug. -1 = keine.</summary>
        public int ruheMit = -1;
        // Für die Endtafel
        public int erobert, verloren, gefallen, besiegt, zuege, meisteGebiete;
        public bool Computer => wer > 0;
    }

    [Serializable]
    public sealed class Aktion
    {
        public Tat tat;
        public int von = -1, nach = -1, anzahl = 1;
        public Karte karte;
        public int spieler = -1;

        public static Aktion Setze(int gebiet, int anzahl) => new Aktion { tat = Tat.Setzen, nach = gebiet, anzahl = anzahl };
        public static Aktion Bunker(int gebiet) => new Aktion { tat = Tat.BunkerBauen, nach = gebiet };
        /// <summary>Einmal würfeln.</summary>
        public static Aktion Greife(int von, int nach) => new Aktion { tat = Tat.Angriff, von = von, nach = nach };
        /// <summary>Würfeln bis zur Entscheidung. bleiben = so viele Truppen bleiben mindestens stehen, dann bricht der Angriff ab.</summary>
        public static Aktion Stuerme(int von, int nach, int bleiben = 1) => new Aktion { tat = Tat.Sturmangriff, von = von, nach = nach, anzahl = bleiben };
        /// <summary>Nach einer Eroberung: so viele Truppen ziehen ein.</summary>
        public static Aktion Ruecke(int anzahl) => new Aktion { tat = Tat.Nachruecken, anzahl = anzahl };
        public static Aktion Verlege(int von, int nach, int anzahl) => new Aktion { tat = Tat.Verlegen, von = von, nach = nach, anzahl = anzahl };
        /// <summary>Karte spielen. gebiet für Nachschub, Sabotage, Verdunkelung; spieler für Waffenruhe.</summary>
        public static Aktion Spiele(Karte karte, int gebiet = -1, int spieler = -1) => new Aktion { tat = Tat.Karte, karte = karte, nach = gebiet, spieler = spieler };
        /// <summary>Nächste Phase, nach dem Verlegen der nächste Spieler.</summary>
        public static Aktion Weiter() => new Aktion { tat = Tat.Weiter };
    }

    /// <summary>Ein Wurf. Die Würfel sind absteigend sortiert, der Bonus der Verteidigung ist schon eingerechnet (siehe bonus).</summary>
    [Serializable]
    public sealed class Wurf
    {
        public int[] angriff, abwehr;
        public int verlustAngriff, verlustAbwehr;
    }

    [Serializable]
    public sealed class Ereignis
    {
        public Was was;
        public int spieler = -1, gegner = -1;
        /// <summary>gebiet = wo es passiert, von = Ausgangsgebiet. -1 = keins.</summary>
        public int gebiet = -1, von = -1;
        public int anzahl;
        public Karte karte;
        public Weltlage lage;
        public Ziel ziel;
        /// <summary>Bei Kampf: alle Würfe, Truppen vorher, ob es Nacht war und ob die Verteidigung +1 auf den höchsten Würfel hatte.</summary>
        public List<Wurf> wuerfe;
        public int truppenAngriff, truppenAbwehr;
        public bool nacht, bonus, luft, gewonnen;
        /// <summary>Bei Verlegt und Luftangriff: Weg über Gebiete.</summary>
        public int[] weg;
        /// <summary>Fertiger deutscher Satz für die Chronik.</summary>
        public string text = "";
        public int runde;
    }

    /// <summary>Besitzer aller Gebiete nach einem Zug, für den Zeitraffer am Ende.</summary>
    [Serializable]
    public sealed class Schnappschuss { public int runde, spieler; public int[] besitzer; public string text = ""; }

    /// <summary>Alle Zahlen des Spiels an einer Stelle.</summary>
    public static class Zahlen
    {
        public static int GebieteJeTruppe = 3, MindestTruppen = 3, HauptstadtTruppen = 1;
        public static int StartHauptstadt = 6, StartNachbar = 3, StartNachbarn = 2;
        /// <summary>Freie Gebiete: so viele Truppen.</summary>
        public static int FreiMin = 2, FreiMax = 3;
        public static int BunkerKosten = 3, KartenMax = 5, KartenJeZug = 1;
        public static int NachschubTruppen = 4, SabotageTruppen = 2, EilmarschZuege = 3;
        public static int SternPraemie = 3;
        public static int OffeneZiele = 6;
        /// <summary>So viele Sterne kann man in einem Zug höchstens holen.</summary>
        public static int SterneJeZug = 1;
        /// <summary>Grad, die die Nacht je Runde nach Westen wandert.</summary>
        public static float NachtJeRunde = 60f;
        public static int AufstandTruppen = 5;
        /// <summary>Sterne, die ein Team mehr braucht als ein einzelner Spieler.</summary>
        public static int TeamMehr = 1;
        /// <summary>Nach so vielen Runden gewinnt, wer die meisten Sterne, dann die meisten Gebiete hat. 0 = nie.</summary>
        public static int RundenMax = 20;

        /// <summary>Soll je Ziel: bei Einzelspielern nach Spielerzahl, bei Teams mehr.</summary>
        public static int Soll(Ziel z, int spieler, bool teams)
        {
            switch (z)
            {
                case Ziel.ZweiRegionen: return teams ? 3 : 2;
                case Ziel.Grossreich: return teams ? 24 : new[] { 22, 22, 22, 19, 17, 15, 14 }[spieler];
                case Ziel.Blitzzug: return 6;
                case Ziel.Hauptstadtfall: return 1;
                case Ziel.PolZuPol: return 2;
                case Ziel.Weltenbummler: return teams ? 9 : 7;
                case Ziel.Festungsbauer: return teams ? 7 : 5;
                case Ziel.Nachtjaeger: return 5;
                case Ziel.Seemacht: return teams ? 20 : 14;
                case Ziel.Heerfuehrer: return teams ? 60 : 35;
                case Ziel.Vulkanfuerst: return teams ? 7 : 5;
                case Ziel.Goliath: return 7;
                default: return 1;
            }
        }
    }

    public static class Worte
    {
        public static readonly string[] Farbe = { "Rubin", "Saphir", "Smaragd", "Bernstein", "Amethyst", "Onyx" };
        public static string Name(Karte k) => new[] { "Nachschub", "Luftlandung", "Sabotage", "Waffenruhe", "Eilmarsch", "Verdunkelung" }[(int)k];
        public static string Wirkung(Karte k) => new[] {
            "Sofort " + Zahlen.NachschubTruppen + " Truppen in ein eigenes Gebiet",
            "Ein Angriff auf jedes Gebiet der Erde, egal wie weit weg",
            "Zerstört einen fremden Bunker, sonst fallen " + Zahlen.SabotageTruppen + " Truppen",
            "Ein Gegner und du greift euch bis zu deinem nächsten Zug nicht an",
            "In diesem Zug darfst du " + Zahlen.EilmarschZuege + "-mal verlegen",
            "Ein Gebiet liegt in diesem Zug im Dunkeln" }[(int)k];
        public static string Name(Weltlage l) => new[] { "Ruhige Welt", "Sturm", "Vulkan", "Aufschwung", "Sonnenfinsternis" }[(int)l];
        public static string Name(Phase p) => new[] { "Verstärken", "Angreifen", "Nachrücken", "Verlegen", "Vorbei" }[(int)p];
        public static string Name(Ziel z) => new[] { "Zwei Regionen", "Großreich", "Blitzzug", "Hauptstadtfall", "Von Pol zu Pol", "Weltenbummler", "Festungsbauer", "Nachtjäger", "Seemacht", "Heerführer", "Vulkanfürst", "Goliath" }[(int)z];
        public static string Aufgabe(Ziel z, int soll) => new[] {
            "Halte " + soll + " ganze Regionen", "Besitze " + soll + " Gebiete", "Erobere " + soll + " Gebiete in einem Zug", "Halte eine fremde Hauptstadt",
            "Besitze je ein Gebiet in Arktis und Antarktis", "Besitze Gebiete in " + soll + " Regionen", "Besitze " + soll + " Bunker", "Erobere " + soll + " dunkle Gebiete in einem Zug",
            "Besitze " + soll + " Gebiete mit Seeweg", "Habe " + soll + " Truppen", "Besitze " + soll + " Gebiete mit Vulkan", "Erobere ein Gebiet mit mindestens " + soll + " Truppen" }[(int)z];
    }

    /// <summary>Kleiner Zufallsgenerator, dessen Stand mitgespeichert wird. So lässt sich jede Partie genau wiederholen.</summary>
    [Serializable]
    public sealed class Zufall
    {
        public uint stand;
        public Zufall() { stand = 1; }
        public Zufall(uint keim) { stand = keim * 2654435761u ^ 0x9E3779B9u; if (stand == 0) stand = 1; for (int i = 0; i < 4; i++) Naechste(); }
        uint Naechste() { stand ^= stand << 13; stand ^= stand >> 17; stand ^= stand << 5; return stand; }
        /// <summary>0 bis n - 1.</summary>
        public int Bis(int n) => (int)(((ulong)Naechste() * (ulong)n) >> 32);
        public int Wuerfel() => 1 + Bis(6);
        public double Eins() => Naechste() / 4294967296.0;
        public void Mische<T>(IList<T> l) { for (int i = l.Count - 1; i > 0; i--) { int j = Bis(i + 1); T t = l[i]; l[i] = l[j]; l[j] = t; } }
    }
}
