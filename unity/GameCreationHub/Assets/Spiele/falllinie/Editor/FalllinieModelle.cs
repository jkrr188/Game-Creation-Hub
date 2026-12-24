using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Falllinie
{
    /// Macht aus dem CC0-Material von Motocross (über den Pfad geladen, nicht kopiert) die Vorlagen für den Bergwald.
    /// Stoffe kommen aus MotocrossNatur.Material(), hier werden nur Netze eingerechnet und Stufen gebaut
    public static class FalllinieModelle
    {
        const string M = "Assets/Spiele/motocross/Material/Modelle/";
        static string Aus => FalllinieBild.Aus + "/Natur";
        static readonly string[] BAEUME = { "fichte_a", "fichte_b", "fichte_jung_a", "fichte_jung_c" };
        static Bepflanzung.Vorlage[] fertig;
        public static void Neustart() => fertig = null;

        /// Alle Teile einer FBX, Schlüssel = Name des Teils
        static Dictionary<string, MeshFilter> Lies(string ordner, string datei = null)
        {
            string p = $"{M}{ordner}/{datei ?? ordner}.fbx";
            if (AssetImporter.GetAtPath(p) is not ModelImporter i) { Debug.LogError("FALLLINIE Modell fehlt: " + p); return new(); }
            if (!i.isReadable || i.animationType != ModelImporterAnimationType.None || i.importCameras)
            {
                i.isReadable = true;
                i.animationType = ModelImporterAnimationType.None;
                i.importAnimation = i.importCameras = i.importLights = false;
                i.importNormals = ModelImporterNormals.Import;
                i.importTangents = ModelImporterTangents.CalculateMikk;
                i.meshCompression = ModelImporterMeshCompression.Off;
                i.SaveAndReimport();
            }
            var o = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            var d = new Dictionary<string, MeshFilter>();
            foreach (var x in o.GetComponentsInChildren<MeshFilter>(true)) d[x.name == o.name ? x.sharedMesh.name : x.name] = x;
            return d;
        }

        /// Kopie mit eingerechneter Lage: Fuß auf 0. unten = Unterkante auf den Boden und seitlich in die Mitte
        static Mesh Back(MeshFilter f, string name, bool unten = false, int stufen = 0, bool ablegen = true)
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
            var weg = unten ? new Vector3(-b.center.x, -b.min.y, -b.center.z) : new Vector3(-o.x, -o.y, -o.z);
            var r = Mach(Matrix4x4.Translate(weg) * L);
            return ablegen ? FalllinieBild.Lege(r, stufen) : r;
        }

        static GameObject Teil(string n, Mesh m, Material[] s, bool schatten = true)
        {
            var o = new GameObject(n);
            o.AddComponent<MeshFilter>().sharedMesh = m;
            var r = o.AddComponent<MeshRenderer>();
            r.sharedMaterials = s;
            r.shadowCastingMode = schatten ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return o;
        }

        static GameObject Speichern(GameObject o)
        {
            var p = PrefabUtility.SaveAsPrefabAsset(o, $"{Aus}/{o.name}.prefab");
            UnityEngine.Object.DestroyImmediate(o);
            return p;
        }

        /// bis = sichtbare Höhe im Bild, unter der die nächste Stufe kommt
        static GameObject Vorlage(string name, params (Mesh m, Material[] s, float bis)[] stufen)
        {
            var o = new GameObject(name);
            var l = new List<LOD>();
            foreach (var (m, s, bis) in stufen)
            {
                var t = Teil("LOD" + l.Count, m, s);
                t.transform.SetParent(o.transform, false);
                l.Add(new LOD(bis, new Renderer[] { t.GetComponent<MeshRenderer>() }) { fadeTransitionWidth = .12f });
            }
            var g = o.AddComponent<LODGroup>();
            g.fadeMode = LODFadeMode.CrossFade;
            g.SetLODs(l.ToArray());
            g.RecalculateBounds();
            return Speichern(o);
        }

        static Material[] Stoff(MeshFilter f, Func<string, string> name)
            => f.GetComponent<MeshRenderer>().sharedMaterials.Select(x => Stoffe.Hol(name(x ? x.name : ""))).ToArray();

        /// Werden einmal gebaut und von allen drei Abfahrten benutzt
        public static Bepflanzung.Vorlage[] Vorlagen()
        {
            if (fertig != null) return fertig;
            Directory.CreateDirectory(Aus);
            AssetDatabase.Refresh();
            var nah = new List<GameObject>();
            var fern = new List<GameObject>();
            foreach (var b in BAEUME)
            {
                var t = Lies("fichten", b);
                (Mesh, Material[], float) S(int i, float bis)
                {
                    if (!t.TryGetValue($"{b}_LOD{i}", out var f))
                    {
                        Debug.LogError($"FALLLINIE Stufe fehlt: {b}_LOD{i} (vorhanden: {string.Join(", ", t.Keys)})");
                        f = t.Values.First();
                    }
                    return (Back(f, $"{b}_{i}"), Stoff(f, x => x.StartsWith("fichte_stamm") ? b + "_stamm" : x), bis);
                }
                // Der Wald steht viel dichter am Weg als beim Motocross, deshalb kommen die einfacheren Stufen früher. Werte müssen unter 1 liegen und fallen, sonst zeigt Unity immer die volle Stufe
                bool alt = !b.Contains("jung");
                var l3 = S(3, .003f);
                nah.Add(Vorlage(b, S(0, alt ? .995f : .97f), S(1, alt ? .92f : .60f), S(2, alt ? .52f : .32f), l3));
                fern.Add(Speichern(Teil(b + "_weit", l3.Item1, l3.Item2, false)));
            }
            var felsen = new List<GameObject>();
            foreach (var g in new[] { "felsen_moos_grau", "felsen_moos_braun" })
                foreach (var (k, f) in Lies(g).OrderBy(x => x.Key, StringComparer.Ordinal))
                    felsen.Add(Vorlage(k, (Back(f, k, true, 5), new[] { Stoffe.Hol(g) }, .014f)));
            var farn = Lies("farn").OrderBy(x => x.Key, StringComparer.Ordinal)
                .Select(x => Vorlage(x.Key, (Back(x.Value, x.Key), new[] { Stoffe.Hol("farn") }, .030f))).ToArray();
            foreach (var x in farn) foreach (var r in x.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off; // im Waldschatten sieht man ihren ohnehin nicht
            GameObject Holz(string d, string teil)
            {
                var t = Lies(d);
                if (!t.TryGetValue(teil, out var f)) f = t.Values.First();
                return Vorlage(d, (Back(f, d, false, 5), new[] { Stoffe.Hol(d) }, .014f));
            }
            return fertig = new Bepflanzung.Vorlage[]
            {
                new() { art = Gewaechs.Fichte, formen = nah.ToArray(), weit = fern.ToArray() },
                new() { art = Gewaechs.Fels, formen = felsen.ToArray() },
                new() { art = Gewaechs.Farn, formen = farn },
                new() { art = Gewaechs.Stumpf, formen = new[] { Holz("baumstumpf", "tree_stump_01") } },
                new() { art = Gewaechs.Stamm, formen = new[] { Holz("baumstamm_tot", "dead_tree_trunk_02_LOD2") } },
            };
        }

        // ---------- Gras ----------
        static GameObject gras;

        static GameObject Bueschel()
        {
            if (gras) return gras;
            var t = Lies("gras_wiese");
            var z = new Zufall(5);
            var c = new List<CombineInstance>();
            foreach (var (teil, zahl, gross) in new[] { ("grass_medium_01_tall_b", 1, 1f), ("grass_medium_01_tiny_a", 5, 1.6f), ("grass_medium_01_tiny_f", 5, 1.6f) })
            {
                if (!t.TryGetValue(teil, out var f)) { Debug.LogError("FALLLINIE Gras fehlt: " + teil); continue; }
                var m = Back(f, teil, ablegen: false);
                for (int i = 0; i < zahl; i++)
                {
                    float w = z.Z(0, 6.28f), r = .32f * Mathf.Sqrt(z.Z());
                    var dreh = Quaternion.Euler(z.Z(-9, 9), z.Z(0, 360), z.Z(-9, 9));
                    c.Add(new CombineInstance { mesh = m, transform = Matrix4x4.TRS(new Vector3(Mathf.Cos(w) * r, 0, Mathf.Sin(w) * r), dreh, Vector3.one * gross * z.Z(.8f, 1.2f)) });
                }
            }
            var b = new Mesh { name = "waldgras", indexFormat = IndexFormat.UInt32 };
            b.CombineMeshes(c.ToArray(), true, true);
            b.RecalculateBounds();
            return gras = Speichern(Teil("waldgras", FalllinieBild.Lege(b, 0), new[] { Stoffe.Hol("gras_wiese") }, false));
        }

        /// Wenig Gras: am Wegrand büschelweise, auf den Lichtungen dichter, im dunklen Wald keins
        public static void Gras(TerrainData d, Strecke T, Wald plan)
        {
            const int A = 2048;
            d.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
            d.SetDetailResolution(A, 32);
            d.detailPrototypes = new[]
            {
                new DetailPrototype
                {
                    prototype = Bueschel(), usePrototypeMesh = true, useInstancing = true, renderMode = DetailRenderMode.VertexLit, minWidth = .7f, maxWidth = 1.25f, minHeight = .6f, maxHeight = 1.3f,
                    noiseSpread = .12f, healthyColor = Color.white, dryColor = Color.white, alignToGround = .8f, positionJitter = 1,
                },
            };
            var a = new int[A, A];
            int summe = 0;
            var f = T.Feld;
            float dx = f.width / A, dz = f.height / A, je = dx * dz;
            for (int j = 0; j < A; j++)
                for (int i = 0; i < A; i++)
                {
                    float x = f.x + (i + .5f) * dx, z = f.y + (j + .5f) * dz;
                    if (!T.Lage(x, z, out float s, out float quer)) continue;
                    float rand = Mathf.Abs(quer) - T.pts[T.Index(s)].breite / 2;
                    if (rand < .25f) continue;
                    float offen = 1 - plan.Dichte(x, z), n = Strecke.Rausch(x * .22f, z * .22f, 41);
                    float amWeg = Wald.Weich(3.4f, .5f, rand) * Wald.Weich(.42f, .62f, n);
                    float p = Mathf.Max(4.5f * amWeg, 4.5f * Wald.Weich(.35f, .85f, offen) * Wald.Weich(.25f, .5f, n)) * je; // Büschel je Quadratmeter mal Fläche
                    if (Wald.Zahl(i, j, 51) > p) continue;
                    a[j, i] = 1;
                    summe++;
                }
            d.SetDetailLayer(0, 0, 0, a);
            Debug.Log($"FALLLINIE Gras: {summe} Büschel");
        }
    }
}
