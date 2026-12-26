using UnityEngine;

namespace Spiele.Meridian
{
    /// <summary>
    /// Vorlagen und Materialien, die der Bauplan in die Szene legt. Vorlagen sind ausgeschaltete Objekte: Instantiate, dann SetActive(true).
    /// Jede Vorlage steht mit der Unterseite auf y = 0, schaut nach +Z und hat die Höhe aus <see cref="Mass"/>.
    /// Teile in Spielerfarbe tragen das Material <see cref="lack"/>[0], <see cref="Faerbe"/> tauscht es. Leere Einträge sind erlaubt.
    /// </summary>
    public sealed class Katalog : MonoBehaviour
    {
        public static Katalog Da { get; private set; }
        void Awake() { Da = this; }

        [Header("Figuren")]
        public GameObject soldat;
        public GameObject panzer, laeufer, bunker, hauptstadt, flugzeug, vulkan;
        /// <summary>Würfel mit Augen, Kante <see cref="Mass.Wuerfel"/>, Mitte im Ursprung. Oben (+Y) 1, +Z 2, +X 3, -X 4, -Z 5, unten 6. Teile in Spielerfarbe wie bei den Figuren.</summary>
        public GameObject wuerfel;
        [Header("Umgebung")]
        /// <summary>Messingring samt Halterung, wird beim Ausrollen versenkt.</summary>
        public Transform gestell;
        /// <summary>Arm mit der Sonne: dreht sich um die Y-Achse des Globus.</summary>
        public Transform sonnenarm;
        public Light hauptlicht, randlicht;
        public UnityEngine.Rendering.Volume himmel;
        [Header("Materialien")]
        public Material[] lack = new Material[6];
        /// <summary>Freie Truppen und Teile ohne Besitzer.</summary>
        public Material lackFrei;
        public Material messing;
        /// <summary>Land mit Relief, wird je Gebiet eingefärbt; Meer; Kanten der Platten.</summary>
        public Material land, meer, kante;
        /// <summary>Eigene Shader: Meridian/Nacht (Schleier mit Stadtlichtern), Meridian/Band (Linien, Seewege, Pfeile), Meridian/Funken (Licht und Rauch), Meridian/Wirbel (Sturm).</summary>
        public Material nacht, band, funken, wirbel;

        /// <summary>Setzt die Spielerfarbe auf alle Teile, die sie tragen. spieler -1 = frei.</summary>
        public void Faerbe(GameObject go, int spieler)
        {
            Material ziel = spieler < 0 ? lackFrei : lack[spieler];
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                Material[] m = r.sharedMaterials;
                bool neu = false;
                for (int i = 0; i < m.Length; i++)
                    if (m[i] != null && m[i] != ziel && Lack(m[i])) { m[i] = ziel; neu = true; }
                if (neu) r.sharedMaterials = m;
            }
        }

        bool Lack(Material m)
        {
            if (m == lackFrei) return true;
            foreach (Material l in lack) if (m == l) return true;
            return false;
        }
    }
}
