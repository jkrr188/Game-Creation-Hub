using UnityEngine;

namespace Kampf
{
    /// Parkendes Auto: steckt Treffer ein, qualmt, brennt, explodiert und bleibt als Wrack stehen (wie src/kit/foot/autos.js).
    /// Netze, Stoffe und Feuer-Vorlage setzt der Szenenbau.
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class Fahrzeug : MonoBehaviour, ITreffbar
    {
        const float RADIUS = 5.5f, SCHADEN = 130, BRENNT = 2.2f;
        public float leben = 420;
        public Mesh wrackNetz;
        public Material[] wrackStoffe;
        /// Ausgeschaltete Vorlagen in der Szene: leichter Qualm, Feuer mit Rauch und Licht
        public GameObject qualmVorlage, feuerVorlage;
        /// Wo der Motor sitzt (Feuer und Rauch), im Raum des Autos
        public Vector3 motor = new(0, .8f, 1.3f);

        enum Zustand { Heil, Brennt, Wrack }
        Zustand zustand;
        float voll, uhr;
        GameObject qualm, feuer;
        Light schein;

        public Seite Seite => Seite.Neutral;
        public bool Lebt => zustand == Zustand.Heil;
        void Awake() => voll = leben;

        public float Treffe(in Treffer t)
        {
            if (zustand != Zustand.Heil || t.schaden <= 0) return 0;
            float alt = leben;
            leben -= t.schaden;
            if (leben < voll * .5f && !qualm) qualm = Stelle(qualmVorlage);
            if (leben > 0) return t.schaden;
            zustand = Zustand.Brennt;
            // Eine Explosion nebenan zündet schneller: Kettenreaktion
            uhr = t.explosion ? .35f + Random.value * .5f : BRENNT;
            feuer = Stelle(feuerVorlage);
            if (feuer) schein = feuer.GetComponentInChildren<Light>();
            return alt;
        }

        GameObject Stelle(GameObject vorlage)
        {
            if (!vorlage) return null;
            var o = Instantiate(vorlage, transform.TransformPoint(motor), Quaternion.Euler(0, Random.value * 360, 0), transform);
            o.SetActive(true);
            return o;
        }

        void Update()
        {
            if (zustand == Zustand.Heil) return;
            if (schein) schein.intensity = 9000 * (.75f + .5f * Mathf.PerlinNoise(Time.time * 9, voll));
            if (zustand != Zustand.Brennt) return;
            uhr -= Time.deltaTime;
            if (uhr <= 0) Explodiere();
        }

        void Explodiere()
        {
            zustand = Zustand.Wrack;
            if (qualm) Destroy(qualm);
            if (wrackNetz) GetComponent<MeshFilter>().sharedMesh = wrackNetz;
            if (wrackStoffe is { Length: > 0 }) GetComponent<MeshRenderer>().sharedMaterials = wrackStoffe;
            Schuss.Explodiere?.Invoke(transform.position + Vector3.up * .9f, RADIUS, SCHADEN, Seite.Neutral, "auto");
            Lage.Laut(transform.position, 90, Seite.Neutral);
        }
    }
}
