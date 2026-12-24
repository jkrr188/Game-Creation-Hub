using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Nachtflut
{
    /// Abend (Einsatz 1) oder Mondnacht (2 und 3). Aufruf beim Start eines Einsatzes: Inselwetter.Stelle(nacht, nebel 0…1)
    public class Inselwetter : MonoBehaviour
    {
        public GameObject abend, nacht;
        public LocalVolumetricFog bodennebel;
        public Meer meer;
        public static Inselwetter Eins { get; private set; }
        /// Vorgabe beim Öffnen der Szene
        public bool startNacht;

        void Awake()
        {
            Eins = this;
            Setze(startNacht, startNacht ? .35f : 0);
        }
        void OnDestroy() { if (Eins == this) Eins = null; }
        public static void Stelle(bool nacht, float nebel = 0)
        {
            if (!Eins) Eins = FindFirstObjectByType<Inselwetter>();
            if (Eins) Eins.Setze(nacht, nebel);
        }

        /// nebel 0 = nur dünne Schwaden, 1 = man sieht noch gut 20 m
        public void Setze(bool dunkel, float nebel)
        {
            nebel = Mathf.Clamp01(nebel);
            if (abend) abend.SetActive(!dunkel);
            if (nacht) nacht.SetActive(dunkel);
            var welt = (dunkel ? nacht : abend)?.GetComponentInChildren<Volume>(true);
            // „profile“ legt eine eigene Kopie an, die gespeicherte Stimmung bleibt unberührt
            if (welt && welt.profile.TryGet(out Fog f)) f.meanFreePath.Override(dunkel ? Mathf.Lerp(120, 38, nebel) : Mathf.Lerp(170, 60, nebel));
            if (bodennebel) bodennebel.parameters.meanFreePath = Mathf.Lerp(34, 15, nebel) * (dunkel ? 1 : 1.6f);
            if (meer) meer.seegang = dunkel ? 1.25f : 1;
        }
    }
}
