using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kampf
{
    /// Waffe als Gegenstand in der Welt (zum Aufheben, auf Tischen, im Waffenschrank): dieselbe Vorlage wie in der Hand, in wahrer Größe.
    /// Beispiel: WaffenAblage.Stelle("mg", ort, 30) – liegt auf der Seite, Unterkante genau auf ort
    public static class WaffenAblage
    {
        public static GameObject Stelle(string id, Vector3 ort, float yaw, bool liegt = true, ICollection<string> aufsaetze = null, Transform eltern = null)
        {
            var v = Resources.Load<GameObject>("Waffen/" + id);
            if (!v)
            {
                Debug.LogError("WAFFEN Vorlage fehlt: Waffen/" + id);
                return null;
            }
            var o = new GameObject("Ablage " + id) { layer = Ebene.LOSE };
            o.transform.SetParent(eltern, false);
            var w = Object.Instantiate(v, o.transform, false);
            var m = w.GetComponent<WaffenModell>();
            m.Setze(aufsaetze ?? (ICollection<string>)new List<string>(WaffenStand.Werk(id)));
            if (m.patrone)
                m.patrone.gameObject.SetActive(false);
            w.transform.localRotation = liegt ? Quaternion.Euler(0, 0, 90) : Quaternion.identity;
            o.transform.SetPositionAndRotation(ort, Quaternion.Euler(0, yaw, 0));
            // Unterkante aus den Netzen, nicht aus renderer.bounds: die stimmen erst nach dem ersten Bild
            float unten = float.MaxValue;
            foreach (var f in w.GetComponentsInChildren<MeshFilter>())
            {
                f.gameObject.layer = Ebene.LOSE;
                f.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
                var b = f.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var e = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1));
                    unten = Mathf.Min(unten, f.transform.TransformPoint(e).y);
                }
            }
            if (unten < float.MaxValue)
                w.transform.position += Vector3.up * (ort.y - unten + .002f);
            Stil.Schalter.Melde(o);
            return o;
        }
    }
}
