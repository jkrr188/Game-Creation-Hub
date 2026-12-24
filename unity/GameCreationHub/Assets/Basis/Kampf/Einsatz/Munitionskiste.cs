using UnityEngine;

namespace Kampf
{
    /// Kiste, die im Vorbeigehen die Munition auffüllt, danach 25 s Pause. Das grüne Licht zeigt, dass sie bereit ist.
    /// Steht am Ort schon eine Kiste in der Szene, reicht sichtbar = false
    public class Munitionskiste : MonoBehaviour
    {
        public float weite = 1.7f, pause = 25, anteil = 1;
        Einsatz einsatz;
        float uhr;
        Material korpus, stahl, licht;

        public static Munitionskiste Stelle(Einsatz m, Vector3 ort, float yaw, bool sichtbar = true)
        {
            var o = new GameObject("Munitionskiste");
            o.transform.SetParent(m.transform, false);
            o.transform.SetPositionAndRotation(Einsatz.Boden(ort), Quaternion.Euler(0, yaw, 0));
            var k = o.AddComponent<Munitionskiste>();
            k.einsatz = m;
            if (sichtbar && m.ringStoff) k.Baue(m.ringStoff);
            return k;
        }

        void Baue(Material vorlage)
        {
            Material Stoff(Color farbe, float glatt, Color leucht)
            {
                var m = new Material(vorlage);
                m.SetColor("_BaseColor", farbe);
                m.SetFloat("_Smoothness", glatt);
                m.SetFloat("_UseEmissiveIntensity", 0);
                m.SetColor("_EmissiveColor", leucht);
                return m;
            }
            korpus = Stoff(new Color(.075f, .10f, .045f), .30f, Color.black);
            stahl = Stoff(new Color(.05f, .05f, .05f), .55f, Color.black);
            licht = Stoff(Color.black, .8f, Color.black);
            void Teil(Vector3 ort, Vector3 mass, Material m)
            {
                var o = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(o.GetComponent<Collider>()); // niemand soll in der engen Stellung daran hängen bleiben
                o.transform.SetParent(transform, false);
                o.transform.localPosition = ort;
                o.transform.localScale = mass;
                o.GetComponent<Renderer>().sharedMaterial = m;
            }
            Teil(new Vector3(0, .16f, 0), new Vector3(.74f, .32f, .42f), korpus);
            Teil(new Vector3(0, .375f, 0), new Vector3(.77f, .09f, .45f), korpus);
            foreach (float x in new[] { -.27f, .27f })
            {
                Teil(new Vector3(x, .2f, 0), new Vector3(.045f, .445f, .465f), stahl);
                Teil(new Vector3(x, .3f, .235f), new Vector3(.07f, .08f, .02f), stahl);
            }
            foreach (float x in new[] { -.395f, .395f }) Teil(new Vector3(x, .24f, 0), new Vector3(.03f, .03f, .16f), stahl);
            foreach (float z in new[] { -.2285f, .2285f }) Teil(new Vector3(0, .375f, z), new Vector3(.34f, .025f, .006f), licht);
            Leuchte();
        }
        void Leuchte() { if (licht) licht.SetColor("_EmissiveColor", uhr > 0 ? Color.black : new Color(.3f, 1, .35f) * 1400); }

        void Update()
        {
            if (uhr > 0 && (uhr -= Time.deltaTime) <= 0) Leuchte();
            var s = Lage.spieler;
            if (uhr > 0 || !einsatz.Laeuft || s is not { Lebt: true }) return;
            var weg = s.Koerper.position - transform.position;
            if (Mathf.Abs(weg.y) > 1.5f || new Vector2(weg.x, weg.z).magnitude > weite) return;
            uhr = pause;
            Leuchte();
            s.Munition(anteil);
            einsatz.Tipp("+ Munition", .9f);
        }
        void OnDestroy() { foreach (var m in new[] { korpus, stahl, licht }) if (m) Destroy(m); }
    }
}
