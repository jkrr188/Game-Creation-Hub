using System;
using UnityEngine;

namespace Falllinie
{
    /// Stellt beim Start auf, was Wald.cs plant. Die Szene bleibt dadurch klein, gezeichnet wird gebündelt über den GPU Resident Drawer.
    /// Der Dunstkasten läuft mit der Kamera mit: Nur darin fangen sich die Lichtstrahlen, die Ferne bleibt klar
    public class Bepflanzung : MonoBehaviour
    {
        [Serializable] public struct Vorlage { public Gewaechs art; public GameObject[] formen, weit; }
        public Vorlage[] vorlagen;
        public int variante;
        public Transform dunst;
        bool fertig;

        void Start()
        {
            if (!fertig) Pflanze(new Strecke(variante));
        }

        /// Wer die Strecke schon hat, kann sie übergeben und spart das zweite Rechnen
        public void Pflanze(Strecke T)
        {
            if (fertig) return;
            fertig = true;
            foreach (var p in Wald.Von(T).alle)
            {
                var q = Array.Find(vorlagen, q => q.art == p.art);
                var formen = p.weit && q.weit is { Length: > 0 } ? q.weit : q.formen;
                if (formen == null || formen.Length == 0) continue;
                var o = Instantiate(formen[p.form % formen.Length], transform).transform;
                // Bäume wachsen gerade und lehnen nur ein wenig, Steine und Holz liegen im Hang
                var hoch = p.art == Gewaechs.Fichte
                    ? Quaternion.Euler(0, p.yaw * 3, 0) * (Quaternion.Euler(p.neigung, 0, 0) * Vector3.up)
                    : Vector3.Slerp(Vector3.up, Boden(T, p.x, p.z), .85f);
                float tief = p.art == Gewaechs.Fels ? .24f : p.art == Gewaechs.Fichte ? .20f : .05f;
                o.localPosition = new Vector3(p.x, p.y - tief * p.groesse, p.z);
                o.localRotation = Quaternion.FromToRotation(Vector3.up, hoch) * Quaternion.Euler(0, p.yaw, 0);
                o.localScale = Vector3.one * p.groesse;
            }
        }

        static Vector3 Boden(Strecke T, float x, float z)
            => new Vector3(T.Hoch(x - .6f, z) - T.Hoch(x + .6f, z), 1.2f, T.Hoch(x, z - .6f) - T.Hoch(x, z + .6f)).normalized;

        void LateUpdate()
        {
            if (!dunst) return;
            var k = Camera.main;
            if (k) dunst.position = k.transform.position;
        }
    }
}
