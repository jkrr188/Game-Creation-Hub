using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Derby
{
    /// Aufkleber auf dem Boden (HDRP-Decal)
    public static class DerbyDecal
    {
        /// g = Breite, Länge in Metern; bild = Ausschnitt der Textur
        public static void Auf(Transform e, string stoff, Vector3 p, float yaw, Vector2 g, Rect bild, float deckung)
        {
            var o = new GameObject(stoff);
            o.transform.SetParent(e, false);
            o.transform.SetLocalPositionAndRotation(p, Quaternion.Euler(90, yaw, 0));
            var d = o.AddComponent<DecalProjector>();
            d.material = Stoffe.Hol(stoff);
            d.size = new Vector3(g.x, g.y, .16f);
            d.pivot = Vector3.zero;
            d.uvScale = bild.size;
            d.uvBias = bild.position;
            d.fadeFactor = deckung;
            d.drawDistance = 160;
            d.fadeScale = .8f;
        }
    }
}
