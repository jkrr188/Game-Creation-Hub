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
        static readonly HashSet<string> LIT = new() { "HDRP/Lit", "HDRP/LitTessellation", "HDRP/LayeredLit", "HDRP/LayeredLitTessellation", "Motocross/Pflanze" };
        const string GELAENDE = "HDRP/TerrainLit";

        /// Vergleicht Materialien nur als Objekte. Unitys eigener Vergleich fragt jedes Mal nach, ob sie noch leben
        sealed class Gleich : IEqualityComparer<Material>
        {
            public static readonly Gleich Sein = new();
            public bool Equals(Material a, Material b) => ReferenceEquals(a, b);
            public int GetHashCode(Material m) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(m);
        }

        readonly Shader retro, boden;
        readonly List<Material> originale = new();
        /// Original → Kopie, [1] für Figuren
        readonly Dictionary<Material, Material>[] kopien = { new(Gleich.Sein), new(Gleich.Sein) };
        /// Kopie → Original, der schnelle Weg zurück. Von renderer.material vervielfältigte Kopien stehen hier nicht, die finden über ihre Nummer heim
        readonly Dictionary<Material, Material> heim = new(Gleich.Sein);
        /// Materialien ohne Retro-Fassung (Glas, Himmel, die Kopien selbst). Die Prüfung kostet je Material einen Text, bei 60.000 Flächen zu viel
        readonly HashSet<Material> ohne = new(Gleich.Sein);
        readonly Dictionary<Terrain, (Material alt, Material neu, float grund)> gelaende = new();
        readonly List<Material> faecher = new();

        public StoffTausch(Material retro, Material boden)
        {
            this.retro = Geht(retro);
            this.boden = Geht(boden);
        }
        /// Ein Shader, den die Grafikkarte nicht kann, bleibt draußen: lieber das normale Material als Rosa
        static Shader Geht(Material m) => m && m.shader && m.shader.isSupported ? m.shader : null;

        public int Zahl => kopien[0].Count + kopien[1].Count;

        static bool Passt(Material m)
        {
            if (!m || !m.shader || !LIT.Contains(m.shader.name)) return false;
            bool durchsichtig = m.HasFloat("_SurfaceType") && m.GetFloat("_SurfaceType") > .5f;
            return !durchsichtig && m.renderQueue <= (int)RenderQueue.GeometryLast;
        }

        /// PS1-Kopie eines Materials, oder das Material selbst, wenn es keine braucht
        public Material Kopie(Material m, bool figur)
        {
            if (!retro || m is null || ohne.Contains(m)) return m;
            var fach = kopien[figur ? 1 : 0];
            if (fach.TryGetValue(m, out var k) && k) return k;
            if (!Passt(m)) { ohne.Add(m); return m; }
            k = new Material(retro) { name = m.name + " (Retro)", hideFlags = HideFlags.DontSave };
            int nummer = originale.IndexOf(m);
            if (nummer < 0) { nummer = originale.Count; originale.Add(m); }
            Uebernimm(m, k, figur, nummer);
            heim[k] = m; ohne.Add(k);
            return fach[m] = k;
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
            if (k is null || !retro) return null;
            if (heim.TryGetValue(k, out var o)) return o;
            if (!k || k.shader != retro) return null;
            int n = Mathf.RoundToInt(k.GetFloat(NUMMER));
            return n >= 0 && n < originale.Count ? originale[n] : null;
        }

        /// Vor jedem Wechsel zu Retro, solange alles seine Originale trägt: Werte nachziehen, die das Spiel seit dem letzten Mal geändert hat
        public void Auffrischen()
        {
            ohne.Clear();
            for (int f = 0; f < 2; f++)
            {
                List<Material> weg = null;
                foreach (var (m, k) in kopien[f])
                {
                    if (Passt(m) && k) { Uebernimm(m, k, f == 1, originale.IndexOf(m)); ohne.Add(k); }
                    else (weg ??= new()).Add(m); // inzwischen gelöscht oder durchsichtig geworden
                }
                if (weg == null) continue;
                foreach (var m in weg)
                {
                    var k = kopien[f][m];
                    kopien[f].Remove(m);
                    heim.Remove(k);
                    if (k) Object.Destroy(k);
                }
            }
        }

        /// figur wird nur gefragt, wenn die Fläche wirklich etwas zu tauschen hat
        public void Hin(Renderer r, System.Func<Renderer, bool> figur)
        {
            if (!retro || r is not (MeshRenderer or SkinnedMeshRenderer) || !r) return;
            r.GetSharedMaterials(faecher);
            bool neu = false, gefragt = false, istFigur = false;
            for (int i = 0; i < faecher.Count; i++)
            {
                var m = faecher[i];
                if (m is null || ohne.Contains(m)) continue;
                if (!gefragt) { istFigur = figur(r); gefragt = true; }
                var k = Kopie(m, istFigur);
                if (ReferenceEquals(k, m)) continue;
                faecher[i] = k; neu = true;
            }
            if (neu) r.SetSharedMaterials(faecher);
        }

        public void Zurueck(Renderer r)
        {
            if (r is not (MeshRenderer or SkinnedMeshRenderer) || !r) return;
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
            foreach (var fach in kopien)
            {
                foreach (var k in fach.Values) if (k) Object.Destroy(k);
                fach.Clear();
            }
            foreach (var paar in gelaende.Values) if (paar.neu) Object.Destroy(paar.neu);
            heim.Clear(); ohne.Clear(); gelaende.Clear(); originale.Clear();
        }
    }
}
