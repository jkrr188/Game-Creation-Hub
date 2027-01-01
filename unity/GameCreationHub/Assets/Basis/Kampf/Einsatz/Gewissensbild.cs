using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Kampf
{
    /// Farbe weicht aus dem Bild: ganz kurz nach einem schweren Schuss, und ein wenig mit jedem Namen, der dazukommt.
    /// Zwei eigene Volumen über der Stimmung der Szene, feste Werte, nur das Gewicht ändert sich
    public class Gewissensbild : MonoBehaviour
    {
        Volume schock, last;
        readonly VolumeProfile[] profile = new VolumeProfile[2];

        void Awake()
        {
            last = Schicht(0, "Gewissen Last", 95, -34, 4, new Color(.90f, .95f, 1), .28f);
            schock = Schicht(1, "Gewissen Schock", 96, -85, -6, new Color(.92f, .96f, 1), .40f);
            Setze(0, 0); // ein Hauch ist von Anfang an da: Sonst übersetzt die Grafikkarte das Bildkorn erst beim ersten Toten, und es hakt
        }
        Volume Schicht(int nr, string name, float rang, float saettigung, float kontrast, Color filter, float korn)
        {
            var o = new GameObject(name); // Ebene 0, auf die auch die Stimmung der Szene hört
            o.transform.SetParent(transform, false);
            var v = o.AddComponent<Volume>();
            (v.isGlobal, v.priority, v.weight, v.enabled) = (true, rang, 0, false);
            var p = v.sharedProfile = profile[nr] = ScriptableObject.CreateInstance<VolumeProfile>();
            var c = p.Add<ColorAdjustments>();
            c.saturation.Override(saettigung);
            c.contrast.Override(kontrast);
            c.colorFilter.Override(filter);
            p.Add<FilmGrain>().intensity.Override(korn);
            return v;
        }
        /// beide 0…1
        public void Setze(float schock01, float last01) { Gewicht(schock, schock01); Gewicht(last, Mathf.Max(.006f, last01)); }
        static void Gewicht(Volume v, float g)
        {
            bool an = g > .004f;
            if (v.enabled != an) v.enabled = an;
            v.weight = an ? g : 0;
        }
        void OnDestroy() { foreach (var p in profile) if (p) CoreUtils.Destroy(p); }
    }
}
