using UnityEngine;
using UnityEngine.Rendering;

/// Blendet das Bild-Volumen für Innenräume ein, sobald die Kamera in einem begehbaren Haus ist: weniger Himmelslicht, längere Belichtung
public class Innenstimmung : MonoBehaviour
{
    [System.Serializable] public struct Raum { public Vector3 mitte, halb; public float yaw; }
    public Raum[] raeume = System.Array.Empty<Raum>();
    public Volume volumen;
    /// Übergang an der Tür in Metern
    public float rand = 1.4f;

    void LateUpdate()
    {
        var k = Camera.main;
        if (!k || !volumen) return;
        float g = 0;
        foreach (var r in raeume)
        {
            var p = Quaternion.Euler(0, -r.yaw, 0) * (k.transform.position - r.mitte);
            float tief = Mathf.Min(r.halb.x - Mathf.Abs(p.x), Mathf.Min(r.halb.y - Mathf.Abs(p.y), r.halb.z - Mathf.Abs(p.z)));
            g = Mathf.Max(g, Mathf.Clamp01(tief / rand));
        }
        volumen.weight = g;
    }
}
