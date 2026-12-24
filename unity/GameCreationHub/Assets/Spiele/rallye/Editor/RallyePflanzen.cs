using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rallye
{
    /// Vorlagen für Fichten, Brocken und Felswände (Modelle aus motocross/Material) und die Teilchen für Umgebung.cs
    public static partial class RallyeBild
    {
        const string MODELLE = MOTOCROSS + "/Material/Modelle/";

        // ---------- Pflanzen und Felsen ----------
        static void PflanzenStoffe(int v)
        {
            MotocrossNatur.Material();
            foreach (var id in new[] { "felswand_hoch", "felswand_breit" }) Stoffe.Lit(id, FelsSatz(id), 1, id == "felswand_hoch" ? new Color(1.42f, 1.42f, 1.36f) : new Color(1.3f, 1.28f, 1.2f), 0, .9f, 1.2f);
            if (v != 2) return;
            // Verschneite Zweige: Schnee liegt in Flecken auf den hellen Nadeln
            const string F = MODELLE + "fichten/textures/";
            foreach (var n in new[] { "fichte_zweige", "fichte_a_fern", "fichte_b_fern", "fichte_jung_a_fern", "fichte_jung_c_fern" })
            {
                string p = $"{Aus}/Texturen/{n}_schnee_{STAND}.png";
                if (!File.Exists(p))
                {
                    var c = Stoffe.Pixel($"{F}{n}_farbe_2k.png", out int b, out int h);
                    bool fern = n.EndsWith("fern");
                    for (int i = 0; i < c.Length; i++)
                    {
                        float x = i % b * 1024f / b, y = i / b * 1024f / h, hell = (c[i].r + c[i].g + c[i].b) / 765f;
                        float r = Mathf.Sin(x * .045f + Mathf.Sin(y * .06f) * 2) * Mathf.Sin(y * .05f + Mathf.Sin(x * .05f) * 2) * .5f + .5f;
                        float w = Mathf.Clamp01((hell * 1.9f + r * .75f - (fern ? .50f : .55f)) * 2) * .92f;
                        byte Misch(byte a, float z) => (byte)Mathf.Lerp(a, z, w);
                        c[i] = new Color32(Misch(c[i].r, 236), Misch(c[i].g, 241), Misch(c[i].b, 248), c[i].a);
                    }
                    Schreibe(p, c, b, h, false);
                }
                var s = Stoffe.Modell(F + n, blatt: true);
                s.farbe = Stoffe.TexBlatt(p);
                Stoffe.Blatt(n, s, Color.white, .2f);
            }
            // Felsen: oben liegt Schnee. Wo oben ist, steht in den Eckenfarben (Back, schnee)
            foreach (var (n, fels) in new[] { ("felsen_moos_grau", Stoffe.Modell(MODELLE + "felsen_moos_grau/textures/felsen_moos_grau")), ("felswand_hoch", FelsSatz("felswand_hoch")), ("felswand_breit", FelsSatz("felswand_breit")) })
            {
                Stoffe.Schichten(n + "_schnee", null, (fels, 1, new Color(.85f, .87f, .92f), 0, .9f, 1.2f), (Schnee, n != "felsen_moos_grau" ? .22f : .5f, new Color(1.1f,
                    1.12f, 1.16f), 0, .5f, .7f));
            }
        }

        static Stoffe.Satz FelsSatz(string id) => new() { farbe = Stoffe.Tex($"{REP}{id}/textures/{id}_diff.jpg"), normal = Stoffe.Tex($"{REP}{id}/textures/{id}_nor_gl.jpg", normal: true) };

        static void Pflanzen(Umgebung u, int v)
        {
            var nah = new List<GameObject>();
            var weit = new List<GameObject>();
            // Sichtbare Höhe im Bild, ab der die nächste Stufe kommt (lodBias 1,5): eine 19-m-Fichte wechselt bei rund 26, 50 und 130 m
            foreach (var b in new[] { "fichte_a", "fichte_b", "fichte_jung_a", "fichte_jung_c" })
            {
                var t = Lies("fichten", b);
                bool alt = !b.Contains("jung");
                (Mesh, Material[], float) S(int i, float bis)
                {
                    if (!t.TryGetValue($"{b}_LOD{i}", out var f)) { Debug.LogError($"RALLYE Stufe fehlt: {b}_LOD{i}"); f = t.Values.First(); }
                    var stoffe = f.GetComponent<MeshRenderer>().sharedMaterials.Select(x =>
                        Stoffe.Hol(x && x.name.StartsWith("fichte_stamm") ? b + "_stamm" : x ? x.name : "")).ToArray();
                    return (Back(f, $"{b}_{i}", false), stoffe, bis);
                }
                var fern = S(3, .003f);
                nah.Add(Vorlage(b, S(1, alt ? .50f : .32f), S(2, alt ? .19f : .12f), fern));
                weit.Add(Einfach(b + "_weit", fern.Item1, false, fern.Item2));
            }
            GameObject[] Steine(string ordner)
            {
                var stoff = Stoffe.Hol(v == 2 ? ordner + "_schnee" : ordner);
                return Lies(ordner).OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => Vorlage(x.Key, (Back(x.Value, x.Key, true, lod: true, schnee: v == 2),
                    new[] { stoff }, .010f))).ToArray();
            }
            // Zwei gescannte Steilwände, die zusammen eine Felsböschung ergeben (Ränder und Rückseite stecken im Hang)
            GameObject[] Wand() => new[] { "felswand_hoch", "felswand_breit" }.Select(id =>
            {
                var t = Lies(id, id, REP);
                Quaternion? dreh = null;
                // Vorderseite nach +z drehen: Die Scans sind hinten offen, ihre Normalen zeigen im Mittel nach vorn
                Mesh Vorn(Mesh m)
                {
                    var n = m.normals;
                    if (dreh == null)
                    {
                        var summe = Vector3.zero;
                        foreach (var x in n) summe += x;
                        dreh = Quaternion.Euler(0, -Mathf.Atan2(summe.x, summe.z) * Mathf.Rad2Deg, 0);
                        Debug.Log($"RALLYE {id} schaut nach {summe / n.Length}");
                    }
                    var d = dreh.Value;
                    m.vertices = m.vertices.Select(x => d * x).ToArray();
                    m.normals = n.Select(x => d * x).ToArray();
                    m.tangents = m.tangents.Select(x => { var y = d * (Vector3)x; return new Vector4(y.x, y.y, y.z, x.w); }).ToArray();
                    m.RecalculateBounds();
                    return m;
                }
                (Mesh, Material[], float) S(int i, float bis) => (Vorn(Back(t[$"{id}_LOD{i}"], $"{id}_{i}", true, schnee: v == 2)), new[] { Stoffe.Hol(v == 2 ? id + "_schnee" : id) }, bis);
                return Vorlage(id, S(0, .55f), S(1, .24f), S(2, .09f), S(3, .012f));
            }).ToArray();
            u.vorlagen = new[]
            {
                new Umgebung.Vorlagen { art = Gewaechs.Baum, formen = nah.ToArray(), weit = weit.ToArray() },
                new Umgebung.Vorlagen { art = Gewaechs.Fels, formen = Steine("felsen_moos_grau") },
                new Umgebung.Vorlagen { art = Gewaechs.Wand, formen = Wand() },
            };
        }

        /// Alle Teile einer FBX, Schlüssel = Name des Teils
        const string REP = "Assets/Basis/Repertoire/Eigen/";
        static Dictionary<string, MeshFilter> Lies(string ordner, string datei = null, string wo = MODELLE)
        {
            string p = $"{wo}{ordner}/{datei ?? ordner}.fbx";
            if (AssetImporter.GetAtPath(p) is not ModelImporter i) { Debug.LogError("RALLYE Modell fehlt: " + p); return new(); }
            if (!i.isReadable || i.importCameras || i.animationType != ModelImporterAnimationType.None)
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

        /// Kopie in Metern mit eingerechneter Lage. unten: Unterkante auf 0 und seitlich in der Mitte, sonst Ursprung des Modells
        static Mesh Back(MeshFilter f, string name, bool unten, bool lod = false, bool still = false, bool schnee = false)
        {
            var lage = f.transform.localToWorldMatrix;
            var q = f.sharedMesh;
            Mesh Mach(Matrix4x4 m)
            {
                var z = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                z.CombineMeshes(Enumerable.Range(0, q.subMeshCount).Select(k => new CombineInstance { mesh = q, subMeshIndex = k, transform = m }).ToArray(), false, true);
                z.RecalculateBounds();
                return z;
            }
            var probe = Mach(lage);
            var b = probe.bounds;
            UnityEngine.Object.DestroyImmediate(probe);
            Vector3 o = lage.GetColumn(3), weg = unten ? new Vector3(-b.center.x, -b.min.y, -b.center.z) : -o;
            var r = Mach(Matrix4x4.Translate(weg) * lage);
            if (schnee)
            {
                r.colors = r.normals.Select(n => new Color(Strecke.Weich(.42f, .72f, n.y), 0, 0, 1)).ToArray();
                r.uv2 = r.uv; // die Schichten lesen ihre Verteilung über den zweiten Kanal
            }
            r.RecalculateUVDistributionMetrics();
            r.UploadMeshData(false);
            if (lod)
            {
                try { MeshUtility.Optimize(r); MeshLodUtility.GenerateMeshLods(r, 5); }
                catch (Exception x) { Debug.LogWarning("RALLYE LOD: " + x.Message); }
            }
            if (!still) Debug.Log($"RALLYE {name}: {b.size.x:0.0} × {b.size.y:0.0} × {b.size.z:0.0} m, {q.triangles.Length / 3} Dreiecke");
            return still ? r : Lege(r);
        }

        static GameObject Vorlage(string name, params (Mesh m, Material[] s, float bis)[] stufen)
        {
            var o = new GameObject(name);
            var l = new List<LOD>();
            foreach (var (m, s, bis) in stufen)
            {
                var r = Ding("LOD" + l.Count, o.transform, m, s).GetComponent<MeshRenderer>();
                l.Add(new LOD(bis, new Renderer[] { r }) { fadeTransitionWidth = .12f });
            }
            var g = o.AddComponent<LODGroup>();
            g.fadeMode = LODFadeMode.CrossFade;
            g.SetLODs(l.ToArray());
            g.RecalculateBounds();
            return Sichern(o);
        }
        static GameObject Einfach(string name, Mesh m, bool schatten, params Material[] s)
        {
            var o = new GameObject(name);
            o.AddComponent<MeshFilter>().sharedMesh = m;
            var r = o.AddComponent<MeshRenderer>();
            r.sharedMaterials = s;
            r.shadowCastingMode = schatten ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return Sichern(o);
        }
        static GameObject Sichern(GameObject o)
        {
            var p = PrefabUtility.SaveAsPrefabAsset(o, $"{Aus}/Natur/{o.name}.prefab");
            UnityEngine.Object.DestroyImmediate(o);
            return p;
        }

        // ---------- Staub, Schnee, Steine, Reifenspuren ----------
        static void Wirbel(Umgebung u, int v)
        {
            var erde = v switch { 0 => new Color(.60f, .51f, .40f), 1 => new Color(.62f, .60f, .57f), _ => new Color(.93f, .95f, .98f) };
            var bild = Stoffe.Tex(MOTOCROSS + "/Texturen/staub.png", linear: true, klemmen: true, strom: false);
            var stoff = StaubStoff("rallye_staub", bild, erde, v == 2 ? .62f : .70f, .30f, 1.6f, .75f, false);
            bool geht = Shader.Find("Basis/Staub");
            if (geht) { ShaderUtil.CompilePass(stoff, 0, true); geht = !ShaderUtil.ShaderHasError(stoff.shader); }
            if (!geht) { Debug.LogError("RALLYE Shader Basis/Staub übersetzt nicht: Es gibt keinen Staub"); return; }

            // Wolken wachsen erst schnell, dann langsam, und werden dabei dünner
            var (s, sr) = Anlage(u.transform, v == 2 ? "Schneefahne" : "Staub", Umgebung.STAUB, v == 2 ? .10f : -.006f, stoff);
            u.staub = s;
            var h = s.main;
            h.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            sr.maxParticleSize = 1.4f;
            sr.sortMode = ParticleSystemSortMode.Distance;
            var g = s.sizeOverLifetime;
            g.enabled = true;
            g.size = new ParticleSystem.MinMaxCurve(2.8f, new AnimationCurve(new Keyframe(0, .13f, 0, 3.3f), new Keyframe(.12f, .37f, 1.2f, 1.2f), new Keyframe(1, 1, 0, 0)));
            var c = s.colorOverLifetime;
            c.enabled = true;
            var verlauf = new Gradient();
            verlauf.SetKeys(new[] { new GradientColorKey(Color.white, 0) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .04f), new GradientAlphaKey(.65f, .28f), new GradientAlphaKey(.24f, .65f), new GradientAlphaKey(0, 1) });
            c.color = verlauf;
            var l = s.limitVelocityOverLifetime;
            l.enabled = true; l.limit = .5f; l.dampen = .08f;
            var w = s.rotationOverLifetime;
            w.enabled = true; w.z = new ParticleSystem.MinMaxCurve(-.35f, .35f);
            var t = s.textureSheetAnimation;
            t.enabled = true;
            t.mode = ParticleSystemAnimationMode.Grid;
            t.numTilesX = t.numTilesY = 4;
            t.animation = ParticleSystemAnimationType.SingleRow;
            t.rowMode = ParticleSystemAnimationRowMode.Random;
            t.frameOverTime = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0, 1, .74f));

            // Steine oder Schneeklumpen: kleine echte Netze mit Licht und Schatten
            var brocken = Stoffe.Glatt("rallye_steine", v == 2 ? "#eef2f6" : v == 1 ? "#8d877c" : "#7d705f", .2f);
            var (b, br) = Anlage(u.transform, "Steine", Umgebung.STEINE, 1, brocken);
            u.steine = b;
            h = b.main;
            h.startRotation3D = true;
            br.renderMode = ParticleSystemRenderMode.Mesh;
            br.enableGPUInstancing = false;
            br.SetMeshes(Enumerable.Range(0, 3).Select(i => { var n = new Netz(); n.Brocken("s", Vector3.zero, new Vector3(1, .7f, .85f), new System.Random(i + 5));
                return Lege(n.AlsMesh("Stein " + i, out _)); }).ToArray());
            br.SetActiveVertexStreams(new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal,
                ParticleSystemVertexStream.Tangent, ParticleSystemVertexStream.UV });

            if (v == 2)
            {
                var (f, fr) = Anlage(u.transform, "Schneeflocken", Umgebung.FLOCKEN, 0, StaubStoff("schneeflocken", null, Color.white, .85f, .3f, .7f, 1.2f, true));
                u.flocken = f;
                fr.maxParticleSize = .02f;
            }

            // Reifenspur: u quer mit weichem Rand und zwei Profilrillen, v = Stärke
            const int B = 64;
            string p = $"{Aus}/Texturen/reifenspur_{STAND}.png";
            if (!File.Exists(p))
            {
                var q = new Color32[B * B];
                for (int j = 0; j < B; j++) for (int i = 0; i < B; i++)
                {
                    float x = (i + .5f) / B * 2 - 1, rand = Mathf.Clamp01((1 - Mathf.Abs(x)) * 4), rille = Mathf.Abs(Mathf.Abs(x) - .33f) < .06f ? .55f : 1;
                    q[j * B + i] = new Color32(255, 255, 255, (byte)(255 * rand * rille * j / (B - 1f)));
                }
                Schreibe(p, q, B, B, false);
            }
            var (ton, deckung, glatt) = v switch { 0 => (new Color(.17f, .135f, .10f), .55f, .25f), 1 => (new Color(.012f, .012f, .013f), .80f, .35f), _ =>
                (new Color(.46f, .56f, .68f), .60f, .82f) };
            u.spurStoff = Stoffe.Lit("reifenspur", new Stoffe.Satz { farbe = Stoffe.Tex(p, klemmen: true) }, 1, ton, 0, glatt, 1, x =>
            {
                x.SetFloat("_Metallic", 0);
                Stoffe.Durchsichtig(x, deckung);
                x.SetFloat("_EnableBlendModePreserveSpecularLighting", 0);
                x.SetFloat("_TransparentSortPriority", -5);
            });
        }

        static Material StaubStoff(string n, Texture2D bild, Color farbe, float dichte, float weich, float nah, float glut, bool punkt)
        {
            var x = Stoffe.Neu(n, "Basis/Staub");
            x.SetTexture("_Bild", bild);
            x.SetColor("_Farbe", farbe);
            x.SetFloat("_Dichte", dichte);
            x.SetFloat("_Weich", weich);
            x.SetFloat("_Nah", nah);
            x.SetFloat("_Glut", glut);
            x.SetFloat("_Punkt", punkt ? 1 : 0);
            x.enableInstancing = false;
            EditorUtility.SetDirty(x); // kein ValidateMaterial: Das kennt nur HDRPs eigene Shader
            return x;
        }

        static (ParticleSystem, ParticleSystemRenderer) Anlage(Transform e, string n, int max, float schwer, Material m)
        {
            var o = new GameObject(n);
            o.transform.SetParent(e, false);
            var p = o.AddComponent<ParticleSystem>();
            var h = p.main;
            h.maxParticles = max;
            h.simulationSpace = ParticleSystemSimulationSpace.World;
            h.gravityModifier = schwer;
            h.playOnAwake = h.loop = true;
            var em = p.emission;
            em.enabled = false;
            var sh = p.shape;
            sh.enabled = false;
            var r = o.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            // Genau die Reihenfolge, die Staub.shader liest
            r.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV,
                ParticleSystemVertexStream.UV2, ParticleSystemVertexStream.AnimBlend, ParticleSystemVertexStream.SizeX,
            });
            return (p, r);
        }
    }
}
