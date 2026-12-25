using System;

namespace Mx
{
    /// Frei = Runden ohne Ende · KO = der Letzte jeder Runde ist raus · Front = eine Sturmfront jagt dich · Geist = gegen die eigene Bestfahrt
    public enum Modus { Frei, Rennen, KO, Front, Geist }

    /// Ein Event der Karriere
    public class Lauf
    {
        public string id, name, strecke, text, ziel;
        public Modus modus;
        /// Von Anfang an offen. Sonst geht es auf, sobald das Event davor geschafft ist
        public bool frei;
        public int runden = 1, gegner;
        /// Nebenziel: so viele perfekte Landungen
        public int perfekt;
        /// Ab so vielen Punkten (vor dem Faktor der Stufe) gibt es drei Sterne, ab 60 % zwei
        public int par;
    }

    /// Ein Bike zur Auswahl. Die Zahlen sind Faktoren auf die Regler (MotorradWerte): So wirken die Regler weiter auf alle Bikes.
    /// Aussehen baut Editor/MotocrossFuhrpark.cs, den Klang rechnet Basis/Ton
    public class Bike
    {
        /// art = Kurzform für Karten, text = wie es sich fährt
        public string id, name, art, text;
        public MotorArt motor;
        public int hubraum;
        /// Lack · Streifen und Schrift · Gabel · Felgen · Rahmen · Nummernschild · Ziffer
        public string farbe, akzent, gabel, felge, rahmen, schild, ziffer;
        public float spitze = 1, leistung = 1, gewicht = 1, bremse = 1, lenkung = 1, grip = 1, nicken = 1, drehen = 1, ansprechen = 1, motorbremse = 1, wheelie = 1, heck = 1;
        public float[] gaenge;
        /// Balken in der Garage, 0 … 1: Durchzug, Spitze, Wendigkeit, Beherrschbar
        public float[] balken;
        public bool Standard => this == Bikes.Standard;

        /// nach = Werte des Spielers, von = was die Regler sagen (damit fahren die Gegner)
        public void Fuelle(MotorradWerte von, MotorradWerte nach)
        {
            nach.spitze = von.spitze * spitze; nach.leistung = von.leistung * leistung; nach.gewicht = von.gewicht * gewicht;
            nach.bremse = von.bremse * bremse; nach.lenkung = von.lenkung * lenkung; nach.grip = von.grip * grip;
            nach.luftNicken = von.luftNicken * nicken; nach.luftDrehen = von.luftDrehen * drehen;
            nach.gas = von.gas; nach.schwerkraft = von.schwerkraft; nach.landehilfe = von.landehilfe; nach.sicht = von.sicht; nach.effekte = von.effekte;
            nach.motor = motor; nach.gaenge = gaenge ?? von.gaenge; nach.ansprechen = ansprechen; nach.motorbremse = motorbremse; nach.wheelie = wheelie; nach.heck = heck;
            nach.sprunghilfe = !Standard;
        }
    }

    public static class Bikes
    {
        public static readonly Bike[] Alle =
        {
            new()
            {
                id = "wespe", name = "Wespe 125", art = "2-Takt, 125 cm³", motor = MotorArt.Zweitakt, hubraum = 125,
                text = "Federleicht und giftig. Unten passiert wenig, dann schlägt die Kraft zu. Halte die Drehzahl hoch.",
                farbe = "#f4c400", akzent = "#16181c", gabel = "#2a2d32", felge = "#17181b", rahmen = "#c3c6c9", schild = "#15171a", ziffer = "#f4c400",
                spitze = .92f, leistung = .82f, gewicht = .80f, bremse = 1.1f, lenkung = 1.28f, grip = 1.09f, nicken = 1.3f, drehen = 1.5f, ansprechen = 1.7f, motorbremse = .3f, wheelie = .9f, heck = 1.1f,
                gaenge = new[] { 0, 9, 14.5f, 20.5f, 27, 33.5f, 44 }, balken = new[] { .45f, .55f, 1, .5f },
            },
            new()
            {
                id = "luchs", name = "Luchs 250F", art = "4-Takt, 250 cm³", motor = MotorArt.Viertakt, hubraum = 250,
                text = "Der Alleskönner. Lenkt willig ein, zieht sauber durch und verzeiht Fehler. Gut zum Lernen.",
                farbe = "#0aa39c", akzent = "#f3f1ea", gabel = "#3a3f46", felge = "#17181b", rahmen = "#b9bbbd", schild = "#f0efe9", ziffer = "#101216",
                spitze = .95f, leistung = .87f, gewicht = .91f, bremse = 1.04f, lenkung = 1.14f, grip = 1.06f, nicken = 1.12f, drehen = 1.18f, ansprechen = 1.1f, motorbremse = .8f, wheelie = .85f, heck = .65f,
                gaenge = new[] { 0, 9.5f, 15, 21.5f, 28, 35, 46 }, balken = new[] { .55f, .62f, .8f, 1 },
            },
            new()
            {
                id = "donner", name = "Donner 450", art = "4-Takt, 450 cm³", motor = MotorArt.Viertakt, hubraum = 450,
                text = "Das Renngerät. Satter Druck aus jeder Kurve und kräftige Motorbremse. Alle Strecken sind darauf gebaut.",
                farbe = "#1a4aac", akzent = "#f0a814", gabel = "#c08a2c", felge = "#17181b", rahmen = "#b9bbbd", schild = "#f0efe9", ziffer = "#101216", balken = new[] { .72f, .8f, .62f, .72f },
            },
            new()
            {
                id = "furie", name = "Furie 500", art = "2-Takt, 500 cm³", motor = MotorArt.Zweitakt, hubraum = 500,
                text = "Die Legende der Neunziger. Brutaler Schlag, das Heck will immer vorbei. Nur für ruhige Hände.",
                farbe = "#ee1c74", akzent = "#25d0e6", gabel = "#d9dbdd", felge = "#c9973a", rahmen = "#ececea", schild = "#f0efe9", ziffer = "#ee1c74",
                spitze = 1.14f, leistung = 1.32f, gewicht = 1.0f, bremse = .92f, lenkung = .88f, grip = .92f, nicken = .95f, drehen = .9f, ansprechen = 1.35f, motorbremse = .25f, wheelie = 1.35f, heck = 1.75f,
                gaenge = new[] { 0, 13, 21, 30, 39, 53f }, balken = new[] { 1, 1, .42f, .2f },
            },
            new()
            {
                id = "volt", name = "Volt E", art = "Elektro, ein Gang", motor = MotorArt.Elektro,
                text = "Kein Schalten, kein Lärm. Volle Kraft ab dem ersten Meter, und ohne Gas bremst der Motor kräftig mit.",
                farbe = "#24282d", akzent = "#5cf28a", gabel = "#17191c", felge = "#5cf28a", rahmen = "#33373c", schild = "#17191c", ziffer = "#5cf28a",
                spitze = .90f, leistung = .98f, gewicht = 1.08f, bremse = 1.05f, lenkung = .98f, grip = 1.05f, nicken = .88f, drehen = .92f, ansprechen = 3, motorbremse = 1.9f, wheelie = 1.15f, heck = .8f,
                gaenge = new[] { 0, 42f }, balken = new[] { .92f, .5f, .6f, .8f },
            },
        };
        /// Darauf sind Strecken, Sollzeiten und Gegner abgestimmt
        public static readonly Bike Standard = Array.Find(Alle, b => b.id == "donner");
        public static Bike Finde(string id) => Array.Find(Alle, b => b.id == id);
    }

    /// Rookie, Amateur, Profi: Sollzeit, Punkte und Tempo der Sturmfront. Wie schnell die Gegner sind, regelt das Feld
    public class Stufe
    {
        public string name, text;
        public float zeit, punkte, front;
    }

    /// Die sechs Events der Browser-Fassung (games/dreckflug-mx/kampagne.js), auf den Strecken der Unity-Fassung
    public static class Kampagne
    {
        public static readonly Stufe[] Stufen =
        {
            new() { name = "Rookie", text = "Ruhige Gegner, viel Zeit", zeit = 1.15f, punkte = .8f, front = 18f },
            new() { name = "Amateur", text = "So ist es gedacht", zeit = 1, punkte = 1, front = 22.5f },
            new() { name = "Profi", text = "Schnelle Gegner, knappe Zeiten", zeit = .975f, punkte = 1.3f, front = 24.5f },
        };

        public static readonly Lauf[] Alle =
        {
            new()
            {
                id = "gipfel", name = "Waldheide", strecke = "heide", modus = Modus.Rennen, runden = 3, gegner = 4, perfekt = 24, par = 2600,
                ziel = "Komm vor den anderen ins Ziel.",
                text = "Vier Gegner, drei Runden, Abendlicht über der Heide. Sauber landen bringt mehr als wild fahren.",
            },
            new()
            {
                id = "grube", name = "Rote Grube", strecke = "grube", modus = Modus.Rennen, frei = true, runden = 3, gegner = 4, perfekt = 34, par = 2600,
                ziel = "Komm vor den anderen ins Ziel.",
                text = "Enge Anlieger und kurze Sprünge im Takt. Hier gewinnt Rhythmus, nicht Vollgas.",
            },
            new()
            {
                id = "lawine", name = "Sturmfront", strecke = "heide", modus = Modus.Front, frei = true, perfekt = 6, par = 2300,
                ziel = "Erreiche das Ziel, bevor dich die Front einholt.",
                text = "Hinter dir rollt eine Wand aus Staub und Sturm über die Heide. Ein Sturz zu viel, und sie hat dich.",
            },
            new()
            {
                id = "ko", name = "K.O. in der Grube", strecke = "grube", modus = Modus.KO, frei = true, runden = 4, gegner = 4, perfekt = 40, par = 2200,
                ziel = "Sei am Ende jeder Runde nie Letzter.",
                text = "Wer eine Runde als Letzter beendet, ist raus. Halte dich vor mindestens einem Gegner, bis nur du übrig bist.",
            },
            new()
            {
                id = "wald", name = "Waldkessel", strecke = "wald", modus = Modus.Rennen, runden = 3, gegner = 4, perfekt = 40, par = 2600,
                ziel = "Komm vor den anderen ins Ziel.",
                text = "Wellen, Step-ups und Pfützen unter hohen Fichten. Im Dunst siehst du den Absprung spät.",
            },
            new()
            {
                id = "geist", name = "Geisterjagd", strecke = "wald", modus = Modus.Geist, perfekt = 12, par = 2100,
                ziel = "Schlag deine eigene beste Runde.",
                text = "Eine Runde allein gegen die Uhr. Deine beste Fahrt fährt beim nächsten Versuch als Geist mit.",
            },
        };

        public static Lauf Finde(string id) => Array.Find(Alle, l => l.id == id);
        public static int Nummer(Lauf l) => Array.IndexOf(Alle, l);

        /// Gute Rundenzeit je Strecke in Sekunden (Amateur): Ein geübter Spieler schafft sie im Rennen etwa jedes zweite Mal (mxtest -- spass)
        public static float Rundenzeit(string strecke) => strecke switch { "grube" => 73, "wald" => 71.5f, _ => 80 };
        /// Anteil einer Runde, den man vor der Sturmfront her fährt
        public const float FRONTWEG = .62f;

        public static float Sollzeit(Lauf l, int stufe)
        {
            float runden = l.modus == Modus.Front ? FRONTWEG : l.runden;
            return (float)Math.Round(Rundenzeit(l.strecke) * runden * Stufen[stufe].zeit);
        }
    }
}
