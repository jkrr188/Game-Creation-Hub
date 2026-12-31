using System;

/// Die Bikes zur Auswahl. Steht für sich, weil Editor/MotocrossFuhrpark.cs sie in jede Szene baut (spiel.json, „quellen“)
namespace Mx
{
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
        public float spitze = 1, leistung = 1, gewicht = 1, bremse = 1, lenkung = 1, grip = 1, nicken = 1, drehen = 1, ansprechen = 1, motorbremse = 1, wheelie = 1, heck = 1, schwung = 1;
        /// Wie viel Aufprall die Federung schluckt · wie viel Fehler das Bike verzeiht, bevor es abwirft
        public float federweg = 1, standfest = 1;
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
            nach.motor = motor; nach.gaenge = gaenge ?? von.gaenge; nach.ansprechen = ansprechen; nach.motorbremse = motorbremse; nach.wheelie = wheelie; nach.heck = heck; nach.schwung = schwung; nach.hilfe = von.hilfe;
            nach.federweg = federweg; nach.standfest = standfest; nach.sturzhaerte = von.sturzhaerte;
            nach.sprunghilfe = !Standard;
            nach.unten = nach.oben = nach.blockiert = nach.schlaege = nach.ruhe = nach.landen = nach.haltSand = nach.haltFest = nach.haltMatsch = nach.haltFels = 1; nach.schutz = nach.walk = nach.sprungrand = 0; // Umbauten rechnet Aufbau.Fuelle dazu
        }
    }

    public static class Bikes
    {
        public static readonly Bike[] Alle =
        {
            new()
            {
                id = "wespe", name = "Wespe 125", art = "2-Takt, 125 ccm", motor = MotorArt.Zweitakt, hubraum = 125,
                text = "Federleicht und giftig. Unten passiert wenig, dann schlägt die Kraft zu. Halte die Drehzahl hoch.",
                farbe = "#f4c400", akzent = "#16181c", gabel = "#2a2d32", felge = "#17181b", rahmen = "#c3c6c9", schild = "#15171a", ziffer = "#f4c400",
                spitze = .88f, leistung = .60f, gewicht = .80f, bremse = 1.26f, lenkung = 1.28f, grip = 1.09f, nicken = 1.3f, drehen = 1.5f, ansprechen = 1.7f, motorbremse = .3f, schwung = .35f, wheelie = .9f, heck = 1.1f, federweg = .88f, standfest = .95f,
                gaenge = new[] { 0, 8.6f, 13.8f, 19.5f, 25.6f, 32, 42 }, balken = new[] { .35f, .48f, 1, .5f },
            },
            new()
            {
                id = "luchs", name = "Luchs 250F", art = "4-Takt, 250 ccm", motor = MotorArt.Viertakt, hubraum = 250,
                text = "Der Alleskönner. Lenkt willig ein, zieht sauber durch und verzeiht Fehler. Gut zum Lernen.",
                farbe = "#0aa39c", akzent = "#f3f1ea", gabel = "#3a3f46", felge = "#17181b", rahmen = "#b9bbbd", schild = "#f0efe9", ziffer = "#101216",
                spitze = .90f, leistung = .77f, gewicht = .91f, bremse = 1.12f, lenkung = 1.14f, grip = 1.06f, nicken = 1.12f, drehen = 1.18f, ansprechen = 1.1f, motorbremse = .8f, schwung = .8f, wheelie = .85f, heck = .65f, federweg = 1.1f, standfest = 1.35f,
                gaenge = new[] { 0, 9.2f, 14.6f, 20.8f, 27, 33.6f, 44 }, balken = new[] { .52f, .58f, .8f, 1 },
            },
            new()
            {
                id = "donner", name = "Donner 450", art = "4-Takt, 450 ccm", motor = MotorArt.Viertakt, hubraum = 450,
                text = "Das Renngerät. Satter Druck aus jeder Kurve und kräftige Motorbremse. Alle Strecken sind darauf gebaut.",
                farbe = "#1a4aac", akzent = "#f0a814", gabel = "#c08a2c", felge = "#17181b", rahmen = "#b9bbbd", schild = "#f0efe9", ziffer = "#101216", balken = new[] { .72f, .8f, .62f, .72f },
            },
            new()
            {
                id = "furie", name = "Furie 500", art = "2-Takt, 500 ccm", motor = MotorArt.Zweitakt, hubraum = 500,
                text = "Die Legende der Neunziger. Brutaler Schlag, das Heck will immer vorbei. Nur für ruhige Hände.",
                farbe = "#ee1c74", akzent = "#25d0e6", gabel = "#d9dbdd", felge = "#c9973a", rahmen = "#ececea", schild = "#f0efe9", ziffer = "#ee1c74",
                spitze = 1.14f, leistung = 1.24f, gewicht = 1.0f, bremse = 1.06f, lenkung = .88f, grip = .92f, nicken = .95f, drehen = .9f, ansprechen = 1.35f, motorbremse = .25f, schwung = .5f, wheelie = 1.35f, heck = 1.6f, federweg = .95f, standfest = .85f,
                gaenge = new[] { 0, 13, 21, 30, 39, 53f }, balken = new[] { 1, 1, .42f, .2f },
            },
            new()
            {
                id = "volt", name = "Volt E", art = "Elektro, ein Gang", motor = MotorArt.Elektro,
                text = "Kein Schalten, kein Lärm. Volle Kraft ab dem ersten Meter, und ohne Gas bremst der Motor kräftig mit.",
                farbe = "#24282d", akzent = "#5cf28a", gabel = "#17191c", felge = "#5cf28a", rahmen = "#33373c", schild = "#17191c", ziffer = "#5cf28a",
                spitze = .90f, leistung = .98f, gewicht = 1.08f, bremse = 1.0f, lenkung = .98f, grip = 1.05f, nicken = .86f, drehen = .82f, ansprechen = 3, motorbremse = 1.9f, schwung = .2f, wheelie = 1.15f, heck = .8f, federweg = 1.05f, standfest = 1.15f,
                gaenge = new[] { 0, 42f }, balken = new[] { .92f, .5f, .6f, .8f },
            },
        };
        /// Darauf sind Strecken, Sollzeiten und Gegner abgestimmt
        public static readonly Bike Standard = Array.Find(Alle, b => b.id == "donner");
        public static Bike Finde(string id) => Array.Find(Alle, b => b.id == id);
    }
}
