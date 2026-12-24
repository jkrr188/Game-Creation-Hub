using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Nachtflut
{
    /// Vorlagen aus fertigem CC0-Material anderer Spiele (über den Pfad geladen, nicht kopiert): Fichten, Felsen, Farn, Totholz, Gras, Fass.
    /// Jede Form ist auf eine feste Größe gebracht: Höhe bei Pflanzen, längste Seite bei Felsen. Größe 1 im Plan = diese Größe
    public static class InselModelle
    {
        const string M = "Assets/Spiele/motocross/Material/Modelle/", CC0 = "Assets/Spiele/haeuserkampf/CC0/";
        public struct Form { public GameObject vorlage; public Bounds mass; }
        static NetzLager lager;
        static string Aus => Stoffe.Aus + "/Natur";

        public static void Neustart()
        {
            Directory.CreateDirectory(Aus);
            AssetDatabase.Refresh();
            string p = Stoffe.Aus + "/Netze.asset";
            AssetDatabase.DeleteAsset(p);
            lager = ScriptableObject.CreateInstance<NetzLager>();
            AssetDatabase.CreateAsset(lager, p);
        }
        public static Mesh Lege(Mesh m, int stufen = 0)
        {
            if (AssetDatabase.Contains(m)) return m;
            m.RecalculateUVDistributionMetrics();
            if (stufen > 0)
                try { MeshUtility.Optimize(m); MeshLodUtility.GenerateMeshLods(m, stufen); }
                catch (Exception e) { Debug.LogWarning("INSEL LOD: " + e.Message); }
            AssetDatabase.AddObjectToAsset(m, lager);
            return m;
        }

        static Dictionary<string, MeshFilter> Lies(string p)
        {
            var d = new Dictionary<string, MeshFilter>();
            if (AssetImporter.GetAtPath(p) is not ModelImporter i) { Debug.LogError("INSEL Modell fehlt: " + p); return d; }
            if (!i.isReadable)
            {
                i.isReadable = true;
                i.animationType = ModelImporterAnimationType.None;
                i.importAnimation = i.importCameras = i.importLights = false;
                i.importNormals = ModelImporterNormals.Import;
                i.importTangents = ModelImporterTangents.CalculateMikk;
                i.SaveAndReimport();
            }
            var o = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            foreach (var x in o.GetComponentsInChildren<MeshFilter>(true)) d[x.name == o.name ? x.sharedMesh.name : x.name] = x;
            return d;
        }

        /// Kopie mit eingerechneter Lage. fuss: Ursprung des Modells bleibt unten in der Mitte; sonst Unterkante auf 0 und seitlich mittig
        static Mesh Back(MeshFilter f, string name, bool fuss, float gross = 1)
        {
            var L = f.transform.localToWorldMatrix;
            var q = f.sharedMesh;
            Mesh Mach(Matrix4x4 m)
            {
                var z = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                z.CombineMeshes(Enumerable.Range(0, q.subMeshCount).Select(k => new CombineInstance { mesh = q, subMeshIndex = k, transform = m }).ToArray(), false, true);
                z.RecalculateBounds();
                return z;
            }
            var e = Mach(L);
            var b = e.bounds;
            UnityEngine.Object.DestroyImmediate(e);
            var o = L.GetColumn(3);
            var weg = fuss ? new Vector3(-o.x, -o.y, -o.z) : new Vector3(-b.center.x, -b.min.y, -b.center.z);
            return Mach(Matrix4x4.Scale(Vector3.one * gross) * Matrix4x4.Translate(weg) * L);
        }
        /// Maßstab der Datei egal: gemessen wird das fertige Netz
        static float Mass(MeshFilter f, bool hoehe)
        {
            var m = Back(f, "mass", false);
            var s = m.bounds.size;
            UnityEngine.Object.DestroyImmediate(m);
            return Mathf.Max(.001f, hoehe ? s.y : Mathf.Max(s.x, s.y, s.z));
        }

        static Form Vorlage(string name, bool schatten, params (Mesh m, Material[] s, float bis)[] stufen)
        {
            var o = new GameObject(name);
            var l = new List<LOD>();
            foreach (var (m, s, bis) in stufen)
            {
                var t = new GameObject("LOD" + l.Count);
                t.transform.SetParent(o.transform, false);
                t.AddComponent<MeshFilter>().sharedMesh = m;
                var r = t.AddComponent<MeshRenderer>();
                r.sharedMaterials = s;
                r.shadowCastingMode = schatten ? ShadowCastingMode.On : ShadowCastingMode.Off;
                l.Add(new LOD(bis, new Renderer[] { r }) { fadeTransitionWidth = .12f });
            }
            var g = o.AddComponent<LODGroup>();
            g.fadeMode = LODFadeMode.CrossFade;
            g.SetLODs(l.ToArray());
            g.RecalculateBounds();
            var p = PrefabUtility.SaveAsPrefabAsset(o, $"{Aus}/{name}.prefab");
            UnityEngine.Object.DestroyImmediate(o);
            return new Form { vorlage = p, mass = stufen[0].m.bounds };
        }
        static Material[] Stoff(MeshFilter f, Func<string, string> name) => f.GetComponent<MeshRenderer>().sharedMaterials.Select(x => Stoffe.Hol(name(x ? x.name : ""))).ToArray();

        public static Dictionary<InselForm.Art, Form[]> Alle()
        {
            MotocrossNatur.Material();
            var d = new Dictionary<InselForm.Art, Form[]>();
            var fichten = new List<Form>();
            // vom Wind klein gehaltene Bäume: alte Fichten 9,5 m, junge 6 m bei Größe 1
            foreach (var (b, hoch) in new[] { ("fichte_a", 9.5f), ("fichte_b", 9.5f), ("fichte_jung_a", 6f), ("fichte_jung_c", 6f) })
            {
                var t = Lies($"{M}fichten/{b}.fbx");
                if (t.Count == 0) continue;
                MeshFilter T(int i) => t.TryGetValue($"{b}_LOD{i}", out var f) ? f : t.OrderBy(x => x.Key, StringComparer.Ordinal).Last().Value;
                float g = hoch / Mass(T(0), true);
                (Mesh, Material[], float) S(int i, float bis) => (Lege(Back(T(i), $"{b}_{i}", true, g)), Stoff(T(i), x => x.StartsWith("fichte_stamm") ? b + "_stamm" : x), bis);
                fichten.Add(Vorlage(b, true, S(0, .85f), S(1, .42f), S(2, .15f), S(3, .003f)));
            }
            d[InselForm.Art.Fichte] = fichten.ToArray();
            var felsen = new List<Form>();
            foreach (var n in new[] { "felsen_moos_grau", "felsen_moos_braun" }) foreach (var (k, f) in Lies($"{M}{n}/{n}.fbx").OrderBy(x => x.Key, StringComparer.Ordinal))
                felsen.Add(Vorlage(k, true, (Lege(Back(f, k, false, 1.5f / Mass(f, false)), 5), new[] { Stoffe.Hol(n) }, .012f)));
            d[InselForm.Art.Fels] = felsen.ToArray();
            d[InselForm.Art.Farn] = Lies($"{M}farn/farn.fbx").OrderBy(x => x.Key, StringComparer.Ordinal)
                .Select(x => Vorlage(x.Key, false, (Lege(Back(x.Value, x.Key, true, .55f / Mass(x.Value, true))), new[] { Stoffe.Hol("farn") }, .03f))).ToArray();
            Form Holz(string n, string teil, float gross, bool hoehe)
            {
                var t = Lies($"{M}{n}/{n}.fbx");
                if (!t.TryGetValue(teil, out var f)) f = t.Values.First();
                return Vorlage(n, true, (Lege(Back(f, n, false, gross / Mass(f, hoehe)), 5), new[] { Stoffe.Hol(n) }, .012f));
            }
            d[InselForm.Art.Stumpf] = new[] { Holz("baumstumpf", "tree_stump_01", 1.1f, false) };
            d[InselForm.Art.Stamm] = new[] { Holz("baumstamm_tot", "dead_tree_trunk_02_LOD3", 4.2f, false) };
            Form Ding(string n, float laengste)
            {
                Stoffe.Lit(n, Stoffe.CC0(n), 1, new Color(.52f, .47f, .40f));
                var f = Lies($"{CC0}{n}/{n}.fbx").Values.First();
                return Vorlage(n, true, (Lege(Back(f, n, false, laengste / Mass(f, false)), 4), f.GetComponent<MeshRenderer>().sharedMaterials.Select(_ => Stoffe.Hol(n)).ToArray(), .012f));
            }
            d[InselForm.Art.Fass] = new[] { Ding("barrel_03", .9f) };
            return d;
        }

        /// Hohe Büschel aus Halmgruppen der CC0-Wiese (je rund 1200 Dreiecke), Höhe bei Größe 1 rund 75 cm
        public static GameObject[] Gras()
        {
            var t = Lies($"{M}gras_hoch/gras_hoch.fbx").Concat(Lies($"{M}gras_wiese/gras_wiese.fbx")).ToDictionary(x => x.Key, x => x.Value);
            var r = new List<GameObject>();
            foreach (var (name, stoff, teile) in new[]
            {
                ("inselgras_a", "gras_wiese", new[] { ("grass_medium_01_tall_a", 3, .80f), ("grass_medium_01_tall_c", 1, .55f) }),
                ("inselgras_b", "gras_wiese", new[] { ("grass_medium_01_tall_b", 3, .72f), ("grass_medium_01_tall_c", 1, .50f) }),
                ("inselgras_c", "gras_hoch", new[] { ("grass_medium_02_a", 2, .74f) }),
            })
            {
                var z = new Zufall(name[^1]);
                var c = new List<CombineInstance>();
                foreach (var (teil, zahl, hoch) in teile)
                {
                    if (!t.TryGetValue(teil, out var f)) { Debug.LogError($"INSEL Gras fehlt: {teil} (da: {string.Join(", ", t.Keys)})"); continue; }
                    var m = Back(f, teil, true, hoch / Mass(f, true));
                    for (int i = 0; i < zahl; i++)
                    {
                        float w = z.Z(0, 6.28f), q = .36f * Mathf.Sqrt(z.Z());
                        var dreh = Quaternion.Euler(z.Z(-8, 8), z.Z(0, 360), z.Z(-8, 8));
                        c.Add(new CombineInstance { mesh = m, transform = Matrix4x4.TRS(new Vector3(Mathf.Cos(w) * q, 0, Mathf.Sin(w) * q), dreh, Vector3.one * z.Z(.8f, 1.15f)) });
                    }
                }
                if (c.Count == 0) continue;
                Mesh Buendel(string n, CombineInstance[] l)
                {
                    var b = new Mesh { name = n, indexFormat = IndexFormat.UInt32 };
                    b.CombineMeshes(l, true, true);
                    b.RecalculateBounds();
                    Debug.Log($"INSEL {n}: {b.triangles.Length / 3} Dreiecke, {b.bounds.size.y:0.00} m hoch");
                    return Lege(b);
                }
                // Ab gut 12 m reicht eine Halmgruppe, ab 50 m nichts mehr
                var s = new[] { Stoffe.Hol(stoff) };
                r.Add(Vorlage(name, false, (Buendel(name, c.ToArray()), s, .08f), (Buendel(name + "_fern", c.Take(1).ToArray()), s, .018f)).vorlage);
            }
            return r.ToArray();
        }
    }
}
