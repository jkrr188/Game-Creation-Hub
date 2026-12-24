using System.Collections.Generic;
using UnityEngine;

namespace Spiele.Inselreiche
{
    /// <summary>Lichtfigur oder Lichtkulisse im Kampf: Kopie einer Vorlage aus dem Katalog im Hologramm-Material.</summary>
    public sealed class KampfbildFigur
    {
        public readonly Transform t;
        public readonly float hoehe;
        public Vector3 platz;
        public Quaternion lage = Quaternion.identity;
        public bool gefallen;
        readonly List<Renderer> bilder = new List<Renderer>();
        readonly Color farbe;
        readonly float nits, deckung;
        static Mesh ersatzRitter, ersatzHaus;

        public KampfbildFigur(Transform eltern, GameObject vorlage, float mass, float hoehe, Color farbe, float nits, float deckung, bool haus)
        {
            this.hoehe = hoehe; this.farbe = farbe; this.nits = nits; this.deckung = deckung;
            t = new GameObject(haus ? "Lichtkulisse" : "Lichtritter").transform;
            t.SetParent(eltern, false);
            if (vorlage != null)
            {
                GameObject g = Object.Instantiate(vorlage, t);
                g.transform.localPosition = Vector3.zero; g.transform.localRotation = Quaternion.identity; g.transform.localScale = vorlage.transform.localScale * mass;
                g.SetActive(true);
                foreach (Collider c in g.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
                foreach (Light l in g.GetComponentsInChildren<Light>(true)) l.enabled = false;
                foreach (LODGroup l in g.GetComponentsInChildren<LODGroup>(true)) l.ForceLOD(0);
            }
            else
            {
                if (ersatzRitter == null) { ersatzRitter = Ritter(); ersatzHaus = Haus(); }
                MeshRenderer r = Effekt.Teil("Ersatz", t, haus ? ersatzHaus : ersatzRitter, Effekt.HoloStoff);
                r.transform.localScale = Vector3.one * hoehe;
            }
            Material holo = Effekt.HoloStoff;
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) { r.enabled = false; continue; }
                var m = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < m.Length; i++) m[i] = holo;
                r.sharedMaterials = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                bilder.Add(r);
            }
        }

        public Vector3 Mitte => t.position + Vector3.up * (hoehe * 0.55f);

        /// <summary>auf 0 bis 1: von unten sichtbar bis zur Höhe. blitz macht die ganze Figur kurz heller.</summary>
        public void Zeichne(float auf, float blitz = 0f)
        {
            float y = auf >= 0.999f ? 999f : t.position.y - 0.05f + auf * (hoehe * 1.12f + 0.1f);
            foreach (Renderer r in bilder) { if (r == null) continue; r.enabled = auf > 0.01f; Effekt.Holo(r, farbe, nits * (1f + blitz * 2.5f), y, -999f, deckung, 0.6f); }
        }

        /// <summary>Lichtpunkte an der wandernden Schnittkante.</summary>
        public void Zerstaeube(float auf, int anzahl)
        {
            for (int i = 0; i < anzahl; i++)
            {
                Vector2 r = Random.insideUnitCircle * (hoehe * 0.24f);
                Effekt.Punkt(t.position + new Vector3(r.x, auf * hoehe, r.y), new Vector3(r.x * 1.2f, Random.Range(0.3f, 1.3f), r.y * 1.2f), farbe, Random.Range(0.04f, 0.10f), Random.Range(0.6f, 1.4f));
            }
        }

        /// <summary>Einfacher Ritter der Höhe 1: Umhang, Brust, Helm mit Kamm, Schild und erhobenes Schwert.</summary>
        static Mesh Ritter()
        {
            var n = new EffektNetz();
            n.Schlauch(new[] { new Vector3(0, 0, 0), new Vector3(0, 0.02f, 0), new Vector3(0, 0.22f, 0), new Vector3(0, 0.42f, 0), new Vector3(0, 0.56f, 0), new Vector3(0, 0.63f, 0), new Vector3(0, 0.66f, 0) },
                new[] { new Vector2(0.01f, 0.01f), new Vector2(0.17f, 0.15f), new Vector2(0.13f, 0.11f), new Vector2(0.11f, 0.085f), new Vector2(0.15f, 0.10f), new Vector2(0.07f, 0.06f), new Vector2(0.03f, 0.03f) }, 18, Vector3.forward);
            n.Schlauch(new[] { new Vector3(0, 0.63f, 0), new Vector3(0, 0.65f, 0), new Vector3(0, 0.74f, 0.005f), new Vector3(0, 0.81f, 0), new Vector3(0, 0.84f, 0) },
                new[] { new Vector2(0.03f, 0.03f), new Vector2(0.066f, 0.072f), new Vector2(0.072f, 0.080f), new Vector2(0.050f, 0.056f), new Vector2(0.002f, 0.002f) }, 14, Vector3.forward);
            n.Schlauch(new[] { new Vector3(0, 0.80f, 0.07f), new Vector3(0, 0.88f, 0.02f), new Vector3(0, 0.86f, -0.09f), new Vector3(0, 0.74f, -0.13f) }, new[] { new Vector2(0.004f, 0.01f), new Vector2(0.014f, 0.04f), new Vector2(0.014f, 0.04f), new Vector2(0.003f, 0.01f) }, 8);
            for (int s = -1; s <= 1; s += 2)
                n.Schlauch(new[] { new Vector3(s * 0.12f, 0.57f, 0), new Vector3(s * 0.20f, 0.50f, 0.04f), new Vector3(s * 0.20f, 0.46f, 0.16f) }, new[] { new Vector2(0.045f, 0.045f), new Vector2(0.036f, 0.036f), new Vector2(0.026f, 0.026f) }, 8);
            n.lage = Matrix4x4.TRS(new Vector3(0.20f, 0.46f, 0.17f), Quaternion.Euler(-68f, 0, 0), Vector3.one);
            n.Koerper(new[] { new Vector2(-0.022f, 0.05f), new Vector2(-0.018f, 0.44f), new Vector2(0, 0.52f), new Vector2(0.018f, 0.44f), new Vector2(0.022f, 0.05f) }, 0.006f, 0.014f);
            n.Koerper(new[] { new Vector2(-0.075f, 0.03f), new Vector2(-0.075f, 0.055f), new Vector2(0.075f, 0.055f), new Vector2(0.075f, 0.03f) }, 0.016f, 0.02f);
            n.lage = Matrix4x4.TRS(new Vector3(-0.17f, 0.42f, 0.17f), Quaternion.Euler(84f, 180f, 0), Vector3.one);
            n.Koerper(new[] { new Vector2(0, 0.17f), new Vector2(0.12f, 0.14f), new Vector2(0.115f, -0.03f), new Vector2(0, -0.19f), new Vector2(-0.115f, -0.03f), new Vector2(-0.12f, 0.14f) }, 0.015f, 0.04f);
            return n.Fertig("Lichtritter");
        }

        static Mesh Haus()
        {
            var n = new EffektNetz();
            n.Koerper(new[] { new Vector2(-0.42f, -0.32f), new Vector2(-0.42f, 0.32f), new Vector2(0.42f, 0.32f), new Vector2(0.42f, -0.32f) }, 0.5f, 0.5f);
            Vector3 a = new Vector3(-0.5f, 0.48f, -0.4f), b = new Vector3(0.5f, 0.48f, -0.4f), c = new Vector3(0.5f, 0.48f, 0.4f), d = new Vector3(-0.5f, 0.48f, 0.4f), e = new Vector3(-0.46f, 1f, 0), f = new Vector3(0.46f, 1f, 0);
            n.Flach(a, b, f, new Vector3(0, 1, -1)); n.Flach(a, f, e, new Vector3(0, 1, -1)); n.Flach(c, d, e, new Vector3(0, 1, 1)); n.Flach(c, e, f, new Vector3(0, 1, 1)); n.Flach(a, d, e, Vector3.left); n.Flach(b, c, f, Vector3.right);
            return n.Fertig("Lichthaus");
        }
    }
}
