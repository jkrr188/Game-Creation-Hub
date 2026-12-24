using UnityEngine;

namespace Falllinie
{
    /// Texte, Sollzeiten und Spielstand der drei Abfahrten. Drei Sterne: Ziel · Sollzeit · Punkte
    public static class Kampagne
    {
        public static readonly string[] ORT = { "Waldhang, flüssig", "Schattenseite, eng", "Sonnenhang, Sprünge" };
        public static readonly string[] TEXT =
        {
            "Weite Anlieger, elf Tore und Tables im Fluss. Geht ganz ohne Bremse.",
            "Kehre an Kehre über Wurzeln und Steine. Schau weit voraus und lenk früh ein, neben dem Weg stehen Bäume.",
            "Sechzehn Sprünge hintereinander. Zieh Whips und lande im Gefälle, das gibt Airtime-Punkte.",
        };
        /// Sollzeit in Sekunden und Punktziel bei „Flott“ (gemessen mit simulierten Tastatur-Fahrern, siehe Fahrtest)
        static readonly float[] SOLL = { 106, 99, 86 };
        public static readonly int[] PUNKTE = { 3500, 2400, 5000 };
        public static readonly string[] STUFEN = { "Locker", "Flott", "Profi" };
        static readonly float[] FAKTOR = { 1.2f, 1, .94f };

        public static float Sollzeit(int v, int stufe) => Mathf.Round(SOLL[v] * FAKTOR[stufe]);
        public static int Sterne(int v, int stufe, float zeit, float punkte) => 1 + (zeit <= Sollzeit(v, stufe) ? 1 : 0) + (punkte >= PUNKTE[v] ? 1 : 0);

        public static float Bestzeit(int v) => PlayerPrefs.GetFloat("falllinie-zeit-" + v, 0);
        public static int BestePunkte(int v) => PlayerPrefs.GetInt("falllinie-punkte-" + v, 0);
        public static int BesteSterne(int v, int stufe) => PlayerPrefs.GetInt($"falllinie-sterne-{v}-{stufe}", 0);
        public static int Stufe { get => Mathf.Clamp(PlayerPrefs.GetInt("falllinie-stufe", 1), 0, 2); set => PlayerPrefs.SetInt("falllinie-stufe", value); }

        /// Trägt eine Fahrt ein. true = neue Bestzeit
        public static bool Melde(int v, int stufe, float zeit, float punkte)
        {
            float alt = Bestzeit(v); bool neu = alt <= 0 || zeit < alt; if (neu) PlayerPrefs.SetFloat("falllinie-zeit-" + v, zeit);
            PlayerPrefs.SetInt("falllinie-punkte-" + v, Mathf.Max(BestePunkte(v), Mathf.RoundToInt(punkte)));
            PlayerPrefs.SetInt($"falllinie-sterne-{v}-{stufe}", Mathf.Max(BesteSterne(v, stufe), Sterne(v, stufe, zeit, punkte))); PlayerPrefs.Save(); return neu;
        }
    }
}
