using System;
using System.Collections.Generic;

namespace Spiele.Inselreiche.Regeln
{
    // Reine Spielregeln ohne Unity: laufen auch im Test ohne Editor (unity/werkzeuge/inselreiche-test).

    public enum Ware { Holz, Stein, Korn, Gold }
    public enum Landschaft { Wasser, Wald, Fels, Korn, Gold, Drache }
    public enum Bauwerk { Nichts, Dorf, Burg }
    public enum Wetter { Sonne, Regen, Frost, Sterne, Sturm, Nebel }
    /// <summary>Würfelseite. Ein Stern zählt als Schwert und Schild zugleich.</summary>
    public enum Seite { Schwert, Schild, Stern }

    public enum Tat { Erschliessen, Dorf, Burg, Hafen, Wunder, Ritter, Ziehen, Angriff, Tausch, Handel, Wetterzauber, Blitz, Drachenhorn, ZugEnde }

    public enum Auftrag { Kornkammer, Holzbaron, Steinreich, Goldgrube, Seefahrer, Festung, Eroberer, Heerfuehrer, Schatzkammer, Entdecker }

    /// <summary>Was passiert ist. Die Anzeige spielt diese Ereignisse der Reihe nach ab, der Rückblick spielt sie noch einmal.</summary>
    public enum Was
    {
        SpielStart, ZugStart, WetterWechsel, Ernte, Erschlossen, DorfGebaut, BurgGebaut, HafenGebaut, WunderGebaut, RitterAusgebildet, RitterGezogen,
        Kampf, FeldErobert, DrachenKampf, DracheGezaehmt, Getauscht, Gehandelt, WetterGerufen, BlitzSchlag, HornGeblasen, GlutSteigt, DracheErwacht, FeldVerbrannt,
        AuftragErfuellt, GroesstesReich, ZugEnde, Sieg
    }

    [Serializable]
    public sealed class Feld
    {
        public int nummer, q, r;
        public Landschaft land;
        /// <summary>-1 = niemand, sonst Team 0 oder 1.</summary>
        public int besitzer = -1;
        public Bauwerk bau;
        public bool hafen, kueste, heimat;
        /// <summary>Stufen des Wunders, 0 bis 3.</summary>
        public int wunder;
        public int ritter;
        /// <summary>So viele eigene Ernten fällt das Feld nach Drachenfeuer noch aus.</summary>
        public int verbrannt;
        public bool Fest => land != Landschaft.Wasser;
        /// <summary>Mittelpunkt bei Sechseck-Außenradius 1 (flache Kante zeigt nach Norden und Süden). X = Ost, Z = Nord.</summary>
        public float X => 1.5f * q;
        public float Z => 1.7320508f * (r + q * 0.5f);
    }

    [Serializable]
    public sealed class Team
    {
        public string name = "";
        public string[] spieler = { "", "" };
        /// <summary>Index = (int)Ware.</summary>
        public int[] waren = new int[4];
        /// <summary>Zählt für den Rückblick und die Endtafel.</summary>
        public int erobert, geerntet, gefallen, siegeGegenDrache;
        public bool computer;
        public int zuege;
    }

    [Serializable]
    public struct Aktion
    {
        public Tat tat;
        public int feld, nach, anzahl;
        public Ware gibt, will;
        public int gibtMenge, willMenge;
        public Wetter wetter;

        public static Aktion Baue(Tat tat, int feld) => new Aktion { tat = tat, feld = feld };
        public static Aktion Ziehe(int von, int nach, int anzahl) => new Aktion { tat = Tat.Ziehen, feld = von, nach = nach, anzahl = anzahl };
        public static Aktion Greife(int von, int nach, int anzahl) => new Aktion { tat = Tat.Angriff, feld = von, nach = nach, anzahl = anzahl };
        /// <summary>Tausch mit dem Markt zum aktuellen Kurs.</summary>
        public static Aktion Tausche(Ware gibt, Ware will) => new Aktion { tat = Tat.Tausch, gibt = gibt, will = will };
        /// <summary>Handel mit dem anderen Team. Die Anzeige fragt vorher, ob beide einverstanden sind.</summary>
        public static Aktion Handle(Ware gibt, int gibtMenge, Ware will, int willMenge) => new Aktion { tat = Tat.Handel, gibt = gibt, gibtMenge = gibtMenge, will = will, willMenge = willMenge };
        public static Aktion Rufe(Wetter wetter) => new Aktion { tat = Tat.Wetterzauber, wetter = wetter };
        public static Aktion Beende() => new Aktion { tat = Tat.ZugEnde };
    }

    [Serializable]
    public sealed class Ereignis
    {
        public Was was;
        /// <summary>Handelndes oder betroffenes Team, -1 = keins.</summary>
        public int team = -1;
        /// <summary>feld = wo es passiert, von = Ausgangsfeld (Ziehen, Kampf). -1 = keins.</summary>
        public int feld = -1, von = -1;
        public int anzahl;
        public Ware ware, ware2;
        public int menge, menge2;
        /// <summary>Bei Ernte: Ertrag je Ware, Index = (int)Ware.</summary>
        public int[] ertrag;
        public Wetter wetter;
        public Auftrag auftrag;
        /// <summary>Bei Kampf und DrachenKampf: Würfel (Seite als int), Verluste. verluste = Angreifer, verluste2 = Verteidiger (beim Drachen: Treffer).</summary>
        public int[] wuerfelAngriff, wuerfelAbwehr;
        public int verluste, verluste2;
        /// <summary>Bei Kampf: Feld ist gefallen. Danach folgt noch das Ereignis FeldErobert.</summary>
        public bool gewonnen;
        /// <summary>Fertiger deutscher Satz für die Chronik.</summary>
        public string text = "";
        public int runde;
    }

    /// <summary>Alle Zahlen des Spiels an einer Stelle. Reihenfolge der Kosten: Holz, Stein, Korn, Gold.</summary>
    public static class Zahlen
    {
        public static int Ziel = 12;
        public static int[] Startwaren = { 3, 2, 3, 1 };
        public static int[] KostenErschliessen = { 1, 0, 1, 0 };
        public static int[] KostenDorf = { 2, 1, 1, 0 };
        public static int[] KostenBurg = { 1, 3, 0, 1 };
        public static int[] KostenHafen = { 2, 1, 0, 0 };
        public static int[] KostenWunder = { 2, 2, 2, 2 };
        public static int[] KostenRitter = { 0, 0, 1, 1 };
        public static int[] KostenWetterzauber = { 0, 0, 0, 2 };
        public static int[] KostenBlitz = { 0, 0, 0, 3 };
        public static int[] KostenDrachenhorn = { 0, 0, 1, 2 };
        public static int KursMarkt = 3, KursHafen = 2;
        public static int MaxRitterJeFeld = 5, MaxAngreifer = 3, WunderStufen = 3;
        public static int GlutVoll = 9, GlutJeZug = 1, GlutJeKampf = 1, GlutHorn = 3;
        public static int DrachenWuerfel = 4, DrachenHerzen = 3, DrachenHilfe = 2;
        public static int RuhmBerg = 2, RuhmReich = 1, ReichAb = 7, RuhmAuftrag = 1;
        public static int LagerMax = 12;

        public static int[] Kosten(Tat tat)
        {
            switch (tat)
            {
                case Tat.Erschliessen: return KostenErschliessen;
                case Tat.Dorf: return KostenDorf;
                case Tat.Burg: return KostenBurg;
                case Tat.Hafen: return KostenHafen;
                case Tat.Wunder: return KostenWunder;
                case Tat.Ritter: return KostenRitter;
                case Tat.Wetterzauber: return KostenWetterzauber;
                case Tat.Blitz: return KostenBlitz;
                case Tat.Drachenhorn: return KostenDrachenhorn;
                default: return new int[4];
            }
        }
    }

    public static class Worte
    {
        public static string Name(Ware w) => new[] { "Holz", "Stein", "Korn", "Gold" }[(int)w];
        public static string Name(Landschaft l) => new[] { "Meer", "Wald", "Gebirge", "Kornfeld", "Goldmine", "Drachenberg" }[(int)l];
        public static string Name(Wetter w) => new[] { "Sonnenschein", "Regen", "Frost", "Sternenregen", "Sturm", "Nebel" }[(int)w];
        public static string Wirkung(Wetter w) => new[] {
            "Jedes Kornfeld bringt 1 Korn mehr", "Jeder Wald bringt 1 Holz mehr", "Jedes Gebirge bringt 1 Stein mehr", "Jede Goldmine bringt 1 Gold mehr",
            "Felder an der Küste bringen nichts", "Wer angreift, würfelt mit 1 Würfel mehr" }[(int)w];
        public static string Name(Auftrag a) => new[] { "Kornkammer", "Holzbaron", "Steinreich", "Goldgrube", "Seefahrer", "Festung", "Eroberer", "Heerführer", "Schatzkammer", "Entdecker" }[(int)a];
        public static string Ziel(Auftrag a) => new[] {
            "Besitzt 3 Kornfelder", "Besitzt 3 Wälder", "Besitzt 3 Gebirge", "Besitzt 2 Goldminen", "Baut 2 Häfen", "Baut 2 Burgen",
            "Erobert 2 Felder", "Habt 6 Ritter zugleich", "Habt 7 Gold im Lager", "Besitzt 8 Felder" }[(int)a];
        public static string Name(Tat t) => new[] { "Erschließen", "Dorf", "Burg", "Hafen", "Wunder", "Ritter", "Ziehen", "Angriff", "Markt", "Handel", "Wetterzauber", "Blitz", "Drachenhorn", "Zug beenden" }[(int)t];
    }
}
