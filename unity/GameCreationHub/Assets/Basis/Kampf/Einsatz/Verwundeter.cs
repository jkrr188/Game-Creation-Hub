using System;
using UnityEngine;

namespace Kampf
{
    /// Kasten um die Brust eines Liegenden, der noch lebt: Kugeln treffen ihn. Folgt der Ragdoll, hängt aber nicht an ihr
    public class Verwundeter : MonoBehaviour, ITreffbar
    {
        public Polizist wer;
        public Action<Polizist, Treffer> getroffen;
        public Seite Seite => Seite.Gegner;
        public bool Lebt => wer && wer.Ringt;

        public static Verwundeter Lege(Polizist p, Action<Polizist, Treffer> getroffen)
        {
            var o = new GameObject("Verwundeter") { layer = Ebene.TREFFER };
            var k = o.AddComponent<CapsuleCollider>();
            (k.isTrigger, k.radius, k.height, k.center) = (true, .3f, 1.1f, new Vector3(0, .12f, 0)); // Länge entlang der Wirbelsäule, bis über den Kopf
            var v = o.AddComponent<Verwundeter>();
            (v.wer, v.getroffen) = (p, getroffen);
            var z = o.AddComponent<Trefferzone>();
            (z.zone, z.besitzer) = (Zone.Rumpf, v);
            v.LateUpdate();
            return v;
        }
        void LateUpdate()
        {
            if (!Lebt) { Destroy(gameObject); return; }
            var b = wer.koerper.Brust;
            transform.SetPositionAndRotation(b.position, b.rotation);
        }
        public float Treffe(in Treffer t)
        {
            if (!Lebt || t.von == Seite.Gegner) return 0; // Kameraden schießen nicht auf ihn
            getroffen?.Invoke(wer, t);
            return t.schaden;
        }
    }
}
