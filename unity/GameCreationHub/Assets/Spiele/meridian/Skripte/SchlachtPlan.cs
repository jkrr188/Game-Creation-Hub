using Spiele.Meridian.Regeln;
using UnityEngine;

namespace Spiele.Meridian
{
    /// <summary>Was die Schlacht zeigt und wie lange, ohne Unity-Objekte. Wird in unity/werkzeuge/meridiantest-wurf gegen die Regeln geprüft.</summary>
    public static class SchlachtPlan
    {
        /// <summary>Sekunden bei Tempo 1: Anflug vor dem ersten Wurf, Ausklang nach dem letzten.</summary>
        public const float Anflug = 1.5f, Ausklang = 0.65f;
        /// <summary>Ab dieser Länge wird richtig geworfen, darunter kippen die liegenden Würfel nur noch weiter.</summary>
        public const float Voll = 1.5f;
        const float Rest = 2.5f;

        /// <summary>Dauer jedes Wurfs in Sekunden bei Tempo 1. Die ersten zwei (bei kurzen Schlachten alle) in Ruhe, danach immer schneller.</summary>
        public static float[] Zeiten(int wuerfe)
        {
            var z = new float[wuerfe];
            for (int i = 0; i < wuerfe; i++) z[i] = wuerfe <= 3 ? 2.05f : i == 0 ? 1.8f : 1.6f;
            if (wuerfe <= 3) return z;
            float summe = 0, w = 0.8f;
            for (int i = 2; i < wuerfe; i++, w *= 0.84f) { z[i] = Mathf.Max(w, 0.05f); summe += z[i]; }
            float mal = Mathf.Min(1, Rest / summe);
            for (int i = 2; i < wuerfe; i++) z[i] *= mal;
            z[wuerfe - 1] += 0.4f; // den letzten Wurf soll man lesen können
            return z;
        }

        /// <summary>Augen, die der Würfel zeigt: Der Bonus der Verteidigung steckt im ersten Wert schon drin und wird wieder abgezogen.</summary>
        public static int Augen(Ereignis e, Wurf w, bool angriff, int i) => angriff ? w.angriff[i] : w.abwehr[i] - (e.bonus && i == 0 ? 1 : 0);

        public static int Paare(Wurf w) => w.angriff.Length < w.abwehr.Length ? w.angriff.Length : w.abwehr.Length;

        /// <summary>Gewinnt der Angreifer dieses Paar? Gleichstand geht an die Verteidigung, bei Nacht im ersten Paar an den Angriff.</summary>
        public static bool AngriffGewinnt(Ereignis e, Wurf w, int paar) => e.nacht && paar == 0 ? w.angriff[paar] >= w.abwehr[paar] : w.angriff[paar] > w.abwehr[paar];

        /// <summary>Wie hoch ein Schuss über die gerade Linie steigen muss, damit er auf der Kugel nicht durch den Boden geht.</summary>
        public static float Bogen(float weite, float radius, bool schwer)
        {
            float halb = Mathf.Min(weite * 0.5f, radius * 0.99f), erde = radius - Mathf.Sqrt(radius * radius - halb * halb);
            return erde * 1.2f + (schwer ? 0.12f + 0.16f * weite : 0.03f + 0.02f * weite);
        }
    }
}
