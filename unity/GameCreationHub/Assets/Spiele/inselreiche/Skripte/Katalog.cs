using UnityEngine;

namespace Spiele.Inselreiche
{
    /// <summary>
    /// Vorlagen und Materialien, die der Bauplan in die Szene legt. Vorlagen sind ausgeschaltete Objekte, zum Benutzen Instantiate + SetActive(true).
    /// Jede Vorlage steht mit der Unterseite auf y = 0, Blick nach +Z, Höhe laut <see cref="Mass"/>. Leere Einträge sind erlaubt: Dann baut das Brett einen einfachen Ersatz.
    /// Teile, die die Teamfarbe tragen sollen, haben das Material <see cref="teamStoff"/>[0]; <see cref="Faerbe"/> tauscht es.
    /// </summary>
    public sealed class Katalog : MonoBehaviour
    {
        public static Katalog Da { get; private set; }
        void Awake() { Da = this; }

        [Header("Natur")]
        public GameObject[] nadelbaeume = new GameObject[0], laubbaeume = new GameObject[0], felsen = new GameObject[0], berge = new GameObject[0], buesche = new GameObject[0];
        public GameObject getreide, muehle, mine, drachenberg;
        [Header("Bauwerke")]
        public GameObject[] haeuser = new GameObject[0];
        public GameObject burg, hafen, schiff, fahne;
        /// <summary>Wunder in drei Ausbaustufen, jede enthält alles bis dahin (Leuchtturm der Sterne).</summary>
        public GameObject[] wunder = new GameObject[0];
        [Header("Figuren")]
        public GameObject ritter;
        /// <summary>Mit Animator oder Animation; Namen der Clips in drachenClips (Schlaf, Flug, Feuer, Bruellen), leer = keiner.</summary>
        public GameObject drache;
        public string[] drachenClips = { "", "", "", "" };
        [Header("Materialien")]
        public Material[] teamStoff = new Material[2];
        public Material wiese, waldboden, acker, fels, strand, goldboden, asche, wasser, messing, holz;
        /// <summary>Durchsichtig leuchtend, Shader Inselreiche/Hologramm.</summary>
        public Material hologramm;
        [Header("Tisch")]
        public Light[] kerzen = new Light[0];
        public Light sonne;
        public UnityEngine.Rendering.Volume himmel;

        /// <summary>Setzt die Teamfarbe auf alle Teile, die sie tragen.</summary>
        public void Faerbe(GameObject go, int team)
        {
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                Material[] m = r.sharedMaterials;
                bool neu = false;
                for (int i = 0; i < m.Length; i++)
                    if (m[i] != null && (m[i] == teamStoff[0] || m[i] == teamStoff[1]) && m[i] != teamStoff[team]) { m[i] = teamStoff[team]; neu = true; }
                if (neu) r.sharedMaterials = m;
            }
        }
    }
}
