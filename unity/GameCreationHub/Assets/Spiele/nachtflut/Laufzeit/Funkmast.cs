using UnityEngine;

namespace Nachtflut
{
    /// Funkmast: Relais-Lampen für die eingesetzten Batterien, rotes Blinklicht an der Spitze. Aufruf aus dem Spiel: Stufe(0…3)
    public class Funkmast : MonoBehaviour
    {
        /// Leuchtende Ringe und ihr Licht, von unten nach oben
        public GameObject[] relais;
        public Flackern spitze;
        public void Stufe(int stufe)
        {
            for (int i = 0; i < relais.Length; i++) if (relais[i]) relais[i].SetActive(i < stufe);
        }
        void Awake() => Stufe(0);
    }
}
