using UnityEngine;

namespace Kampf
{
    /// Kurze Zeitlupe für große Momente: letzter Gegner im Finale, Combo-Treffer. Dauer in echter Zeit.
    /// Greift nie in Pause, Menü oder Zeitraffer der Prüfungen ein: Läuft die Zeit nicht normal, passiert nichts
    public class Zeitlupe : MonoBehaviour
    {
        static Zeitlupe eine;
        float rest, faktor;

        public static void Los(float sekunden, float faktor)
        {
            if (!eine)
            {
                if (!Mathf.Approximately(Time.timeScale, 1)) return;
                eine = new GameObject("Zeitlupe").AddComponent<Zeitlupe>();
            }
            // Eine laufende Zeitlupe wird nur verlängert, nicht durch eine schwächere ersetzt
            eine.rest = Mathf.Max(eine.rest, sekunden);
            eine.faktor = eine.faktor > 0 ? Mathf.Min(eine.faktor, faktor) : faktor;
            Time.timeScale = eine.faktor;
        }
        void Update()
        {
            // Jemand anders (Pause, Ende, neue Szene) hat die Zeit übernommen
            if (!Mathf.Approximately(Time.timeScale, faktor)) { Weg(); return; }
            rest -= Time.unscaledDeltaTime;
            if (rest > 0) return;
            Time.timeScale = 1;
            Weg();
        }
        void Weg()
        {
            eine = null;
            Destroy(gameObject);
        }
        void OnDestroy() { if (eine == this) eine = null; }
    }
}
