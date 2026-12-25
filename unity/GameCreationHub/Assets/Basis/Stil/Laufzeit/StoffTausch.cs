using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stil
{
    /// Tauscht undurchsichtige HDRP-Materialien gegen PS1-Kopien und zurück. Die Originale werden nie verändert.
    /// Jede Kopie trägt die Nummer ihres Originals: So findet auch ein Material zurück, das das Spiel inzwischen selbst vervielfältigt hat.
    public class StoffTausch
    {
        static readonly int NUMMER = Shader.PropertyToID("_StilNummer"), FIGUR = Shader.PropertyToID("_StilFigur"), PUNKTE = Shader.PropertyToID("_StilPunkte"), BREITE = Shader.PropertyToID("_StilBreite");
        static readonly HashSet<string> LIT = new() { "HDRP/Lit", "HDRP/LitTessellation", "HDRP/LayeredLit", "HDRP/LayeredLitTessellation" };
        const string GELAENDE = "HDRP/TerrainLit";

        readonly Shader retro, boden;
        readonly List<Material> originale = new();
        readonly Dictionary<(Material, bool), Material> kopien = new();
        readonly Dictionary<Terrain, (Material alt, Material neu, float grund)> gelaende = new();
        readonly List<Material> faecher = new();

        public StoffTausch(Material retro, Material boden)
        {
            this.retro = Geht(retro);
            this.boden = Geht(boden);
        }
        /// Ein Shader, den die Grafikkarte nicht kann, bleibt draußen: lieber das normale Material als Rosa
        static Shader Geht(Material m) => m && m.shader && m.shader.isSupported ? m.shader : null;

        public int Zahl => kopien.Count;

        static bool Passt(Material m)
        {
            if (!m || !m.shader || !LIT.Contains(m.shader.name)) return false;
            bool durchsichtig = m.HasFloat("_SurfaceType") && m.GetFloat("_SurfaceType") > .5f;
            return !durchsichtig && m.renderQueue <= (int)RenderQueue.GeometryLast;
        }

        /// PS1-Kopie eines Materials, oder das Material selbst, wenn es keine braucht
        public Material Kopie(Material m, bool figur)
        {
            if (!retro || !Passt(m)) return m;
            if (kopien.TryGetValue((m, figur), out var k) && k) return k;
            k = new Material(retro) { name = m.name + " (Retro)", hideFlags = HideFlags.DontSave };
            int nummer = originale.IndexOf(m);
            if (nummer < 0) { nummer = originale.Count; originale.Add(m); }
            Uebernimm(m, k, figur, nummer);
            return kopien[(m, figur)] = k;
        }

        static void Uebernimm(Material m, Material k, bool figur, int nummer)
        {
            bool schichten = m.shader.name.StartsWith("HDRP/Layered");
            k.CopyPropertiesFromMaterial(m);
            k.shaderKeywords = System.Array.Empty<string>();
            if (m.HasFloat("_AlphaCutoffEnable") && m.GetFloat("_AlphaCutoffEnable") > .5f) k.EnableKeyword("_ALPHATEST_ON");
            if (schichten) k.EnableKeyword("STIL_SCHICHTEN");
            if (m.HasFloat("_DoubleSidedEnable") && m.GetFloat("_DoubleSidedEnable") > .5f) k.SetFloat("_CullMode", (float)CullMode.Off);
            k.enableInstancing = m.enableInstancing;
            k.SetFloat(NUMMER, nummer);
            k.SetFloat(FIGUR, figur ? 1 : 0);
            var p = new Vector4();
            for (int i = 0; i < 4; i++) p[i] = Punkte(m, schichten ? "_BaseColorMap" + i : "_BaseColorMap");
            k.SetVector(PUNKTE, p);
        }

        /// Bildpunkte je Kachel. Liegt das UV in Metern (Kachelung ≠ 1), sind es rund 3 cm je Punkt, sonst ist es das Bild eines Modells
        static float Punkte(Material m, string bild)
        {
            if (!m.HasTexture(bild)) return 64;
            float kachel = Mathf.Abs(m.GetTextureScale(bild).x);
            if (Mathf.Abs(kachel - 1) < .001f) return 256;
            return Mathf.Clamp(Mathf.ClosestPowerOfTwo(Mathf.RoundToInt(30 / Mathf.Max(kachel, .01f))), 16, 128);
        }

        /// Original zu einer Kopie, auch wenn das Spiel sie über renderer.material vervielfältigt hat. null = keine Kopie
        public Material Original(Material k)
        {
            if (!k || !retro || k.shader != retro) return null;
            int n = Mathf.RoundToInt(k.GetFloat(NUMMER));
            return n >= 0 && n < originale.Count ? originale[n] : null;
        }

        /// Werte, die das Spiel seit dem letzten Mal an den Originalen geändert hat, nachziehen
        public void Auffrischen()
        {
            foreach (var ((m, figur), k) in kopien) if (m && k) Uebernimm(m, k, figur, originale.IndexOf(m));
        }

        public void Hin(Renderer r, bool figur)
        {
            if (!retro || !r || r is not (MeshRenderer or SkinnedMeshRenderer)) return;
            r.GetSharedMaterials(faecher);
            bool neu = false;
            for (int i = 0; i < faecher.Count; i++)
            {
                var k = Kopie(faecher[i], figur);
                if (k == faecher[i]) continue;
                faecher[i] = k; neu = true;
            }
            if (neu) r.SetSharedMaterials(faecher);
        }

        public void Zurueck(Renderer r)
        {
            if (!r || r is not (MeshRenderer or SkinnedMeshRenderer)) return;
            r.GetSharedMaterials(faecher);
            bool neu = false;
            for (int i = 0; i < faecher.Count; i++)
                if (Original(faecher[i]) is { } o && o) { faecher[i] = o; neu = true; }
            if (neu) r.SetSharedMaterials(faecher);
        }

        public void GelaendeHin()
        {
            if (!boden) return;
            // Mehrere Kacheln (Rallye): Mit dem Retro-Boden schien an den Nähten der Himmel durch. Dort bleibt der echte Boden, grob wird er im Bild
            if (Terrain.activeTerrains.Length > 1) return;
            foreach (var t in Terrain.activeTerrains)
            {
                var alt = t.materialTemplate;
                if (!alt || !alt.shader || alt.shader.name != GELAENDE || !t.terrainData) continue;
                if (!gelaende.TryGetValue(t, out var paar) || !paar.neu)
                {
                    paar.neu = new Material(boden) { name = alt.name + " (Retro)", hideFlags = HideFlags.DontSave, enableInstancing = true };
                    paar.neu.SetFloat(BREITE, t.terrainData.size.x);
                    // Den Schalter für acht Schichten setzt Unity selbst; hier nur zur Sicherheit, falls es ihn vom Material erwartet
                    if (t.terrainData.alphamapLayers > 4) paar.neu.EnableKeyword("_TERRAIN_8_LAYERS");
                }
                // Ab basemapDistance zeichnet HDRP mit eigenem Shader weiter: An der Grenze deckte ein heller Streifen die Bäume zu
                paar.grund = t.basemapDistance; t.basemapDistance = 20000;
                paar.alt = alt; gelaende[t] = paar; t.materialTemplate = paar.neu;
            }
        }
        public void GelaendeZurueck()
        {
            foreach (var (t, paar) in gelaende) if (t && t.materialTemplate == paar.neu) { t.materialTemplate = paar.alt; t.basemapDistance = paar.grund; }
        }

        public void Wegwerfen()
        {
            foreach (var k in kopien.Values) if (k) Object.Destroy(k);
            foreach (var paar in gelaende.Values) if (paar.neu) Object.Destroy(paar.neu);
            kopien.Clear(); gelaende.Clear(); originale.Clear();
        }
    }
}
