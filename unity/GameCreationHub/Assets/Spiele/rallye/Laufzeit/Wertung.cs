using System.Globalization;
using UnityEngine;

namespace Rallye
{
    /// Punkte und Sterne wie in games/rallye/kampagne.js: Ankunft 1000, Zeit bis 1500, sauber 400, Zeitziel 300
    public static class Wertung
    {
        public static readonly string[] STUFEN = { "Locker", "Sportlich", "Profi" }; static readonly float[] ZEIT = { 1.2f, 1, .88f }, PUNKTE = { .8f, 1, 1.3f };
        public static readonly string[] PRUEFUNGEN = { "Kozji Pass", "Kehrenwand", "Bijeli Vrh" }, ORTE = { "Schotter · Morgen", "Asphalt · Bergauf", "Schnee · Gipfel" };
        public static readonly string[] TEXTE =
        {
            "Lose Steine und zwei Sprungkuppen. Früh bremsen, am Scheitel aufs Gas.",
            "Griffiger Asphalt und Haarnadeln bergauf. In der Kehre hilft die Handbremse.",
            "Kaum Haftung. Sanft lenken, Gas dosieren und das Heck mit Gegenlenken fangen.",
        };
        public static float Sollzeit(Strecke T, int stufe) => Mathf.Round(T.Sollzeit * ZEIT[Mathf.Clamp(stufe, 0, 2)]);
        public static (int punkte, int sterne, bool zeitziel) Werte(Strecke T, int stufe, float zeit, int kontakte)
        {
            float soll = Sollzeit(T, stufe); bool ziel = zeit <= soll; int roh = 1000 + Mathf.RoundToInt(1000 * Mathf.Clamp(2 - zeit / T.Sollzeit, 0, 1.5f)) + Mathf.Max(0, 400 - 100 * kontakte) + (ziel ? 300 : 0);
            int sterne = ziel && kontakte <= 1 ? 3 : roh >= 1560 ? 2 : 1; return (Mathf.RoundToInt(roh * PUNKTE[Mathf.Clamp(stufe, 0, 2)]), sterne, ziel);
        }
        public static string Uhr(float t) => t < 0 ? "–" : string.Format(CultureInfo.InvariantCulture, "{0}:{1:00.00}", (int)(t / 60), t % 60).Replace('.', ',');
        public static string Abstand(float d) => (d >= 0 ? "+" : "−") + Mathf.Abs(d).ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',');
    }
}
