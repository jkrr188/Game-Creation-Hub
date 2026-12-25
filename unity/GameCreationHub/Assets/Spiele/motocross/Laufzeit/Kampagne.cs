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
