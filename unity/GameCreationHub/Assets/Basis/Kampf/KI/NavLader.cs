using UnityEngine;
using UnityEngine.AI;

namespace Kampf
{
    /// Lädt beim Start das Wegenetz, das NavBau gespeichert hat
    [DefaultExecutionOrder(-900)]
    public class NavLader : MonoBehaviour
    {
        public NavMeshData netz;
        NavMeshDataInstance geladen;

        void OnEnable()
        {
            if (!netz) { Debug.LogError("KI: Wegenetz fehlt, NavBau.Baue muss im Szenenbau laufen"); return; }
            geladen = NavMesh.AddNavMeshData(netz);
            if (!geladen.valid) Debug.LogError("KI: Wegenetz ließ sich nicht laden");
        }
        void OnDisable() { if (geladen.valid) geladen.Remove(); }
    }
}
