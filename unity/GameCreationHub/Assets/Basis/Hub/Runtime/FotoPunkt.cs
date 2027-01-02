using UnityEngine;

namespace Basis.Hub
{
    /// <summary>
    /// Ein Blickpunkt für die Hub-Prüfung: Von hier wird ein Bild gemacht (Blick entlang der blauen Z-Achse).
    /// Höchstens acht Punkte werden fotografiert. Als Kind eines Fahrzeugs fährt der Punkt mit: So ist es immer nah und scharf im Bild.
    /// </summary>
    [AddComponentMenu("Hub/Foto-Punkt")]
    public class FotoPunkt : MonoBehaviour
    {
        [Tooltip("Name des Bildes, z. B. Tor im Abendlicht")]
        public string titel = "ansicht";

        [Tooltip("Blickwinkel in Grad, 0 = wie die Spielkamera")]
        [Range(0f, 120f)] public float blickwinkel = 0f;

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.65f, 0.1f, 0.9f);
            Gizmos.DrawSphere(transform.position, 0.15f);
            Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
            Gizmos.DrawFrustum(Vector3.zero, blickwinkel > 1f ? blickwinkel : 60f, 3f, 0.2f, 16f / 9f);
        }
    }
}
