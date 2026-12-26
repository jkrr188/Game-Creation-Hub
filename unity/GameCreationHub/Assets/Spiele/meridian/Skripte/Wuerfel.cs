using System.Collections.Generic;
using UnityEngine;

namespace Spiele.Meridian
{
    /// <summary>Ein Würfel auf der Bühne vor der Kamera, mit weichem Schatten und Lichthof. Maße in Würfelkanten, Achsen wie die Kamera. Fehlt das Modell, tut alles nichts.</summary>
    public sealed class Wuerfel
    {
        static readonly int IdFarbe = Shader.PropertyToID("_BaseColor"), IdLicht = Shader.PropertyToID("_EmissiveColor");

        struct Flaeche { public Renderer bild; public int platz; public Color farbe, licht; }

        readonly Transform wurzel;
        readonly GameObject modell;
        readonly MeshRenderer schatten, hof;
        readonly List<Flaeche> flaechen = new List<Flaeche>();
        MaterialPropertyBlock block;
        int spieler = -9;

        public Vector3 ort;
        public Quaternion lage = Quaternion.identity;
        public bool Da { get; private set; }

        public Wuerfel(Transform buehne)
        {
            wurzel = new GameObject("Wuerfel").transform;
            wurzel.SetParent(buehne, false);
            Katalog k = Katalog.Da;
            if (k != null && k.wuerfel != null)
            {
                modell = Object.Instantiate(k.wuerfel, wurzel, false);
                modell.transform.localPosition = Vector3.zero;
                modell.transform.localRotation = Quaternion.identity;
                modell.transform.localScale = k.wuerfel.transform.localScale / Mass.Wuerfel;
                modell.SetActive(true);
                // Er schwebt vor der Kamera: Sein Schatten fiele sonst quer über den Globus
                foreach (Renderer r in modell.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if (Effekt.SchattenStoff != null) { schatten = Effekt.Teil("Schatten", buehne, EffektFormen.Fleck, Effekt.SchattenStoff); hof = Effekt.Teil("Hof", buehne, EffektFormen.Fleck, Effekt.ZeichenStoff); }
            Zeige(false);
        }

        /// <summary>Spielerfarbe, -1 = freie Truppen.</summary>
        public void Faerbe(int neu)
        {
            if (modell == null || neu == spieler) return;
            spieler = neu;
            Katalog.Da.Faerbe(modell, neu);
            flaechen.Clear();
            foreach (Renderer r in modell.GetComponentsInChildren<Renderer>(true))
            {
                Material[] m = r.sharedMaterials;
                for (int i = 0; i < m.Length; i++)
                    if (m[i] != null) flaechen.Add(new Flaeche { bild = r, platz = i, farbe = m[i].HasProperty(IdFarbe) ? m[i].GetColor(IdFarbe) : Color.white, licht = m[i].HasProperty(IdLicht) ? m[i].GetColor(IdLicht) : Color.black });
            }
        }

        public void Zeige(bool an)
        {
            Da = an;
            if (wurzel != null) wurzel.gameObject.SetActive(an);
            if (schatten != null) schatten.enabled = an;
            if (hof != null) hof.enabled = false;
        }

        /// <summary>Hinstellen. ablage und hoch beschreiben die unsichtbare Fläche darunter, auf ihr liegt der Schatten.</summary>
        public void Lege(Vector3 neuOrt, Quaternion neuLage, float groesse, Vector3 ablage, Vector3 hoch, float deckung = 1f)
        {
            ort = neuOrt; lage = neuLage;
            if (wurzel == null) return;
            wurzel.localPosition = ort; wurzel.localRotation = lage; wurzel.localScale = Vector3.one * Mathf.Max(0.001f, groesse);
            if (schatten == null) return;
            float h = Mathf.Max(0f, Vector3.Dot(ort - ablage, hoch) - 0.5f);
            schatten.transform.localPosition = ort - hoch * (h + 0.47f);
            schatten.transform.localRotation = Quaternion.LookRotation(-hoch, Vector3.up);
            schatten.transform.localScale = Vector3.one * ((1.75f + h * 0.8f) * groesse);
            Effekt.Tint(schatten, new Color(0, 0, 0, 0.75f * deckung * groesse / (1f + h * 1.6f)));
        }

        /// <summary>hell = 1 normal, kleiner = abgedunkelt; schein = 0 bis 1 Lichthof und Glühen in der Farbe des Spielers.</summary>
        public void Leuchte(float hell, float schein, Color licht)
        {
            if (hof != null)
            {
                hof.enabled = Da && schein > 0.01f;
                if (hof.enabled)
                {
                    hof.transform.localPosition = ort + new Vector3(0, 0, 0.75f);
                    hof.transform.localScale = Vector3.one * (2.2f + 0.5f * schein);
                    Effekt.Tint(hof, new Color(licht.r, licht.g, licht.b, 0.42f * schein));
                }
            }
            block ??= new MaterialPropertyBlock();
            foreach (Flaeche f in flaechen)
            {
                if (f.bild == null) continue;
                Color farbe = f.farbe * hell;
                // Leuchtdichte in Nits, linear: als Vektor, sonst rechnet Unity Farben über 1 noch einmal um
                Vector4 glanz = (Vector4)f.licht * hell + (Vector4)licht.linear * (5f * schein);
                farbe.a = f.farbe.a;
                block.Clear();
                block.SetColor(IdFarbe, farbe); block.SetVector(IdLicht, glanz);
                f.bild.SetPropertyBlock(block, f.platz);
            }
        }
    }
}
