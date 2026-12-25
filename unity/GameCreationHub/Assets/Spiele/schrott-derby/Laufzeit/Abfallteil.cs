using UnityEngine;

namespace Derby
{
    /// Abgerissenes Blech: fliegt, prallt ab, rutscht, bleibt liegen und verschwindet nach einer Weile im Boden. Ohne Kollider, Boden = y 0
    public class Abfallteil : MonoBehaviour
    {
        const int HOECHSTENS = 40;
        const float LIEGT = 45;
        static readonly System.Collections.Generic.Queue<Abfallteil> alle = new();
        Vector3 v, w;
        float zeit, dicke = .06f;
        bool ruht;

        public static void Los(Transform t, Vector3 tempo)
        {
            // Drehpunkt in die Mitte legen, sonst kreist das Teil um sein Scharnier
            var b = new Bounds(t.position, Vector3.zero);
            bool da = false;
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>())
                if (da) b.Encapsulate(r.bounds); else { b = r.bounds; da = true; }
            var o = new GameObject("Abgefallen " + t.name);
            o.transform.SetPositionAndRotation(b.center, t.rotation);
            t.SetParent(o.transform, true);
            var a = o.AddComponent<Abfallteil>();
            a.v = tempo;
            a.w = Random.insideUnitSphere * 420;
            alle.Enqueue(a);
            while (alle.Count > HOECHSTENS) { var alt = alle.Dequeue(); if (alt) Destroy(alt.gameObject); }
        }

        /// Neues Spiel: Blech aus dem letzten Gefecht wegräumen
        public static void Weg()
        {
            foreach (var a in alle) if (a) Destroy(a.gameObject);
            alle.Clear();
        }

        /// Verbeulte Netze sind eigene Kopien und müssen mit weg
        void OnDestroy()
        {
            foreach (var f in GetComponentsInChildren<MeshFilter>(true))
                if (f.sharedMesh && f.sharedMesh.name.EndsWith("(Clone)")) Destroy(f.sharedMesh);
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, .05f);
            zeit += dt;
            if (ruht)
            {
                if (zeit > LIEGT) transform.position += Vector3.down * dt * .12f;
                if (zeit > LIEGT + 4) Destroy(gameObject);
                return;
            }
            v += Physics.gravity * dt;
            v *= 1 - .25f * dt;
            var p = transform.position + v * dt;
            transform.rotation = Quaternion.AngleAxis(w.magnitude * dt, w.sqrMagnitude > .01f ? w.normalized : Vector3.up) * transform.rotation;
            var flach = new Vector2(p.x, p.z);
            if (flach.magnitude > 59) { flach = flach.normalized * 59; p.x = flach.x; p.z = flach.y; v.x *= -.3f; v.z *= -.3f; }
            if (p.y < dicke)
            {
                p.y = dicke;
                bool hart = v.y < -1.5f;
                v = new Vector3(v.x * .62f, hart ? -v.y * .32f : 0, v.z * .62f);
                w *= .5f;
                // legt sich flach hin: die dünnste Richtung nach oben
                var auf = transform.up;
                transform.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(auf, auf.y >= 0 ? Vector3.up : Vector3.down), hart ? .35f : .8f) * transform.rotation;
                if (!hart && v.sqrMagnitude < .3f) { ruht = true; zeit = 0; }
            }
            transform.position = p;
        }
    }
}
