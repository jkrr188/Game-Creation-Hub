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
            new() { name = "Rookie", text = "Ruhige Gegner, viel Zeit", zeit = 1.15f, punkte = .8f, front = 15.8f },
            new() { name = "Amateur", text = "So ist es gedacht", zeit = 1, punkte = 1, front = 21.05f },
            new() { name = "Profi", text = "Schnelle Gegner, knappe Zeiten", zeit = .975f, punkte = 1.3f, front = 21.3f },
        };

        public static readonly Lauf[] Alle =
        {
            new()
            {
                id = "gipfel", name = "Waldheide", strecke = "heide", modus = Modus.Rennen, runden = 3, gegner = 4, perfekt = 24, par = 2600,
                ziel = "Komm vor den anderen ins Ziel.",
                text = "Schmale Bahn am Hang, Whoops und Doppelsprünge im Abendlicht. Wer zu kurz springt, landet in der Mulde.",
            },
            new()
            {
                id = "grube", name = "Rote Grube", strecke = "grube", modus = Modus.Rennen, frei = true, runden = 3, gegner = 4, perfekt = 34, par = 2600,
                ziel = "Komm vor den anderen ins Ziel.",
                text = "Supercross zwischen roten Lehmwänden: enge Anlieger, Whoops und Sprünge im Takt. Hier gewinnt Rhythmus, nicht Vollgas.",
            },
            new()
            {
                id = "lawine", name = "Sturmfront", strecke = "heide", modus = Modus.Front, frei = true, perfekt = 6, par = 2300,
                ziel = "Erreiche das Ziel, bevor dich die Front einholt.",
                text = "Eine Wand aus Staub jagt dich über Whoops und Doppelsprünge der Heide. Ein Sturz zu viel, und sie hat dich.",
            },
            new()
            {
                id = "ko", name = "K.O. in der Grube", strecke = "grube", modus = Modus.KO, frei = true, runden = 4, gegner = 4, perfekt = 40, par = 2200,
                ziel = "Sei am Ende jeder Runde nie Letzter.",
                text = "Der Letzte jeder Runde ist raus. Auf der engen Supercross-Bahn überholst du in den Anliegern, nicht in der Luft.",
            },
            new()
            {
                id = "wald", name = "Waldkessel", strecke = "wald", modus = Modus.Rennen, runden = 3, gegner = 4, perfekt = 18, par = 2600,
                ziel = "Komm vor den anderen ins Ziel.",
                text = "Baumstämme, Wurzeln und Steinfelder unter hohen Fichten. Vorderrad leicht machen, sonst wirft es dich ab.",
            },
            new()
            {
                id = "geist", name = "Geisterjagd", strecke = "wald", modus = Modus.Geist, perfekt = 6, par = 2100,
                ziel = "Schlag deine eigene beste Runde.",
                text = "Allein durch den Wald, über Stämme und Steine. Deine beste Runde fährt beim nächsten Versuch als Geist mit.",
            },
        };

        public static Lauf Finde(string id) => Array.Find(Alle, l => l.id == id);
        public static int Nummer(Lauf l) => Array.IndexOf(Alle, l);

        /// Gute Rundenzeit je Strecke in Sekunden (Amateur): Ein geübter Spieler schafft sie im Rennen etwa jedes zweite Mal (mxtest -- spass)
        public static float Rundenzeit(string strecke) => strecke switch { "grube" => 70, "wald" => 65, _ => 70 };
        /// Anteil einer Runde, den man vor der Sturmfront her fährt
        public const float FRONTWEG = .62f;

        public static float Sollzeit(Lauf l, int stufe)
        {
            float runden = l.modus == Modus.Front ? FRONTWEG : l.runden;
            return (float)Math.Round(Rundenzeit(l.strecke) * runden * Stufen[stufe].zeit);
        }
    }
}
