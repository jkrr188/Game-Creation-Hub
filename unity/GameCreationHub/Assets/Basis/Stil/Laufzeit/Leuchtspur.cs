using UnityEngine;

namespace Stil
{
    /// Leuchtende Kante am Fahrbahnrand, nur im Stil Neon zu sehen: So bleibt der Weg auch im dunklen Wald lesbar. Gebaut von StilBau.Leuchtspur
    [RequireComponent(typeof(MeshRenderer))]
    public class Leuchtspur : MonoBehaviour
    {
        MeshRenderer bild;

        void OnEnable()
        {
            bild = GetComponent<MeshRenderer>();
            Schalter.Gewechselt += Zeige;
            Zeige(Schalter.Aktuell);
        }
        void OnDisable() => Schalter.Gewechselt -= Zeige;
        void Zeige(string stil) => bild.enabled = stil == Schalter.NEON;
    }
}
