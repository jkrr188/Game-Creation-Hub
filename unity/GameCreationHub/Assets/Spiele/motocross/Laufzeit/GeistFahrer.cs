using UnityEngine;
using UnityEngine.Rendering;

namespace Mx
{
    /// Zeigt den Geist: Kopie von Motorrad und Fahrer in einem einzigen halb durchsichtigen Stoff, ohne Schatten und ohne Kontakt
    public class GeistFahrer
    {
        readonly Motorrad rad;
        readonly Fahrer fahrer;

        /// Der Fahrer muss auf der Vorlage sitzen (nicht gestürzt sein).
        /// stoff = halb durchsichtiges Material aus MotocrossGeist (Editor). Fehlt es, fährt der Geist deckend hellblau
        public GeistFahrer(Motorrad vorlage, Material stoff)
        {
            rad = Object.Instantiate(vorlage, vorlage.transform.parent);
            rad.name = "Geist";
            fahrer = rad.GetComponentInChildren<Fahrer>(true);
            fahrer.ego = false;
            if (rad.TryGetComponent<Stil.Lichtbahn>(out var bahn)) Object.Destroy(bahn); // ein Geist zieht kein Band
            if (rad.TryGetComponent<Fuhrpark>(out var park)) park.OhneRauch();
            if (!stoff)
            {
                stoff = new Material(vorlage.GetComponentInChildren<MeshRenderer>().sharedMaterial);
                stoff.SetColor("_BaseColor", new Color(.45f, .8f, 1));
            }
            foreach (var r in rad.GetComponentsInChildren<Renderer>(true))
            {
                var alle = r.sharedMaterials;
                for (int i = 0; i < alle.Length; i++) alle[i] = stoff;
                r.sharedMaterials = alle;
                r.forceRenderingOff = Fuhrpark.NurSchatten(r); // ohne Schatten stünden diese Netze sichtbar im Bild
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            }
            Sichtbar(false);
        }

        // Bei einem Sturz löst sich der Fahrer vom Motorrad (Fahrer.cs), deshalb immer beide
        public void Sichtbar(bool an)
        {
            if (rad.gameObject.activeSelf != an) rad.gameObject.SetActive(an);
            if (fahrer.gameObject.activeSelf != an) fahrer.gameObject.SetActive(an);
        }
        public void Weg()
        {
            Object.Destroy(fahrer.gameObject);
            Object.Destroy(rad.gameObject);
        }

        /// auge = Kamera: Direkt vor der Linse würde er das ganze Bild färben
        public void Zeige(Geist g, float t, float dt, Vector3 auge)
        {
            if (!g.Da || g.Vorbei(t)) { Sichtbar(false); return; }
            var (a, b, k) = g.Bei(t);
            var l = Lage.Zwischen(Von(a), Von(b), k);
            bool an = (l.ort + Vector3.up * .8f - auge).sqrMagnitude > 2.6f * 2.6f;
            Sichtbar(an);
            if (!an) return;
            rad.Zeige(l, dt);
            fahrer.Zeige(l, dt);
        }
        /// Reihenfolge wie in Geist.Merke
        static Lage Von(float[] w) => new()
        {
            ort = new(w[0], w[1], w[2]), yaw = w[3], neig = w[4], kipp = w[5], heben = w[6], gabel = w[7], daempfer = w[8], lenk = w[9], schlupf = w[10],
            tempo = w[11], gas = w[12], brems = w[13], gewicht = w[14], trick = w[15], seite = w[16], whip = w[17], rueck = w[18], last = w[19],
            luft = w[20] > .5f, sturz = w[21] > .5f, fahrer = new(w[22], w[23], w[24]), fahrerRoll = w[25],
        };
    }
}
