using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Falllinie
{
    /// Berghang, Weg, Wald, Ferne, Tore und Licht für eine Abfahrt. Aufruf aus FalllinieBau:
    /// einmal Material() nach Stoffe.Neustart, dann je Abfahrt Baue(welt, T, variante); Wirbel(wurzel, kamera) für Staub und Laub.
    public static class FalllinieBild
    {
        public const string Spiel = "Assets/Spiele/falllinie", Aus = "Assets/Erzeugt/falllinie";
        const string MOTO = "Assets/Spiele/motocross";
        static NetzLager lager;

        // ---------- Netze ablegen ----------
        /// Speichert das Netz in der Sammeldatei. stufen > 0: zusätzliche einfachere Stufen im selben Netz (Mesh LOD)
        public static Mesh Lege(Mesh m, int stufen = 0)
        {
            if (!lager) NeuesLager();
            if (AssetDatabase.Contains(m)) return m;
            m.RecalculateUVDistributionMetrics();
            if (stufen > 0)
                try { MeshUtility.Optimize(m); MeshLodUtility.GenerateMeshLods(m, stufen); }
                catch (System.Exception e) { Debug.LogWarning("FALLLINIE LOD: " + e.Message); }
            AssetDatabase.AddObjectToAsset(m, lager);
            return m;
        }

        static void NeuesLager()
        {
            Directory.CreateDirectory(Aus);
            string p = Aus + "/Netze.asset";
            AssetDatabase.DeleteAsset(p);
            lager = ScriptableObject.CreateInstance<NetzLager>();
            AssetDatabase.CreateAsset(lager, p);
        }

        static GameObject Ding(string n, Transform e, Mesh m, string[] mats, bool schatten = true)
        {
            var o = new GameObject(n);
            o.transform.SetParent(e, false);
            o.AddComponent<MeshFilter>().sharedMesh = m;
            var r = o.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats.Select(Stoffe.Hol).ToArray();
            r.shadowCastingMode = schatten ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return o;
        }

        static Transform Leer(string n, Transform e)
        {
            var o = new GameObject(n).transform;
            o.SetParent(e, false);
            return o;
        }

        // ---------- Stoffe ----------
        public static void Material()
        {
            NeuesLager();
            FalllinieModelle.Neustart();
            MotocrossNatur.Material();
            FalllinieRad.Material();
            FalllinieReiter.Material();
            var w = Color.white;
            Stoffe.Lit("rinde", Stoffe.Modell(MOTO + "/Material/Modelle/fichten/textures/fichte_rinde"), 1, new Color(.92f, .84f, .76f), 0, .55f, 1.2f, x => x.SetFloat("_Metallic", 0));
            Stoffe.Lit("bretter", Stoffe.Bib("aussen", "holz_fassade"), 2.5f, w, 0, .45f, 1.3f);
            Stoffe.Lit("fels", MotocrossNatur.Boden("fels_grau"), 1.7f, new Color(.62f, .63f, .55f), 0, .45f, 1.4f);
            Stoffe.Glatt("torstange", "#e8e6df", .5f);
            Stoffe.Glatt("pflock", "#8d6f4b", .25f);
            Stoffe.Lit("fahne", new Stoffe.Satz { farbe = Stoffe.Tex(Spiel + "/Texturen/fahne.jpg") }, 1, w, 0, .25f, 1, x => x.SetFloat("_Metallic", 0));
            var wipfel = new Stoffe.Satz { farbe = Stoffe.Tex(MOTO + "/Texturen/wipfel_farbe.jpg"), normal = Stoffe.Tex(MOTO + "/Texturen/wipfel_normal.jpg", normal: true) };
            Stoffe.Lit("fernwald", wipfel, 64, new Color(.72f, .84f, .66f), 0, .12f, 1.2f, x => x.SetFloat("_Metallic", 0));
            Spurrillen();
        }

        static void Spurrillen()
        {
            Texture2D Rand(string n, bool normal = false, bool linear = false)
            {
                string p = $"{MOTO}/Texturen/{n}";
                var t = Stoffe.Tex(p, normal, linear);
                if (AssetImporter.GetAtPath(p) is not TextureImporter i || i.wrapModeV == TextureWrapMode.Clamp) return t;
                i.wrapModeU = TextureWrapMode.Repeat;
                i.wrapModeV = TextureWrapMode.Clamp;
                i.SaveAndReimport();
                return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            }
            var x = Stoffe.Decal("wegspur", Rand("spur_farbe.png"), Rand("spur_normal.jpg", normal: true), new Color(.62f, .52f, .43f), .4f, .8f);
            x.SetTexture("_MaskMap", Rand("spur_maske.png", linear: true));
            x.SetFloat("_MaskBlendSrc", 0);
            x.SetFloat("_NormalBlendSrc", 0);
            x.SetFloat("_SmoothnessRemapMax", .6f);
            x.SetFloat("_DecalMeshBiasType", 1);
            x.SetFloat("_DecalMeshViewBias", .10f);
            Stoffe.Fertig(x);
        }

        // ---------- Eine Abfahrt ----------
        public static void Baue(Transform welt, Strecke T, int variante)
        {
            string aus = $"{Aus}/v{variante}";
            foreach (var o in new[] { "", "/Texturen", "/Materialien" }) Directory.CreateDirectory(aus + o);
            AssetDatabase.Refresh();
            if (!lager) Material();
            var plan = Wald.Von(T);
            Gelaende(welt, T, plan, aus);
            Spur(welt, T);
            foreach (var (name, schatten, sammler) in FalllinieWeg.Baue(T))
            {
                var g = Leer(name, welt);
                foreach (var (nr, teil) in sammler.Alle) Ding($"{name} {nr}", g, Lege(teil.AlsMesh($"{name} {nr}", out var mats), 3), mats, schatten);
            }
            Ferne(welt, T, variante);
            var b = Leer("Wald", welt).gameObject.AddComponent<Bepflanzung>();
            b.variante = variante;
            b.vorlagen = FalllinieModelle.Vorlagen();
            Licht(welt, T, variante, aus, b);
            Debug.Log($"FALLLINIE Bild {variante}: {plan.alle.Count} Pflanzen, davon {plan.alle.Count(p => p.art == Gewaechs.Fichte)} Fichten, {Wald.Hindernisse(T).Count} Hindernisse");
        }

        static void Gelaende(Transform welt, Strecke T, Wald plan, string aus)
        {
            const int n = 4097, A = 2048;
            var f = T.Feld;
            var h = new float[n, n];
            Parallel.For(0, n, j =>
            {
                for (int i = 0; i < n; i++)
                {
                    float x = f.x + i * f.width / (n - 1), z = f.y + j * f.height / (n - 1), y = T.Hoch(x, z);
                    if (T.Lage(x, z, out float s, out float quer) && FalllinieWeg.UnterSteg(T, s, quer, out float boden)) y = boden;
                    h[j, i] = y;
                }
            });
            float lo = 1e9f, hi = -1e9f;
            foreach (var y in h) { lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y); }
            lo -= 1;
            float hoch = hi - lo + 1;
            Parallel.For(0, n, j => { for (int i = 0; i < n; i++) h[j, i] = (h[j, i] - lo) / hoch; });
            string p = aus + "/Gelaende.asset";
            AssetDatabase.DeleteAsset(p);
            var d = new TerrainData { heightmapResolution = n, alphamapResolution = A, baseMapResolution = 1024 };
            d.size = new Vector3(f.width, hoch, f.height);
            d.SetHeights(0, 0, h);
            AssetDatabase.CreateAsset(d, p);

            // Schichten: Moosboden, Nadelstreu, loser Lehm am Wegrand, fest gefahrene Spur
            TerrainLayer Schicht(string id, Stoffe.Satz s, float g, Color ton, float glatt, float nst, bool ohneHoehe = false)
            {
                string q = $"{aus}/{id}.terrainlayer";
                AssetDatabase.DeleteAsset(q);
                var l = new TerrainLayer
                {
                    diffuseTexture = s.farbe, normalMapTexture = s.normal, maskMapTexture = s.maske, tileSize = new Vector2(g, g), normalScale = nst, diffuseRemapMin = Vector4.zero, diffuseRemapMax = ton,
                    maskMapRemapMin = new Vector4(0, 0, ohneHoehe ? .5f : 0, 0), maskMapRemapMax = new Vector4(0, 1, ohneHoehe ? .5f : 1, glatt),
                };
                AssetDatabase.CreateAsset(l, q);
                return l;
            }
            d.terrainLayers = new[]
            {
                Schicht("moos", Stoffe.Bib("gelaende", "waldboden"), 3.4f, new Color(.50f, .70f, .48f), .25f, 1.2f, true), Schicht("nadeln", MotocrossNatur.Boden("waldboden_nadeln"), 2.7f, new Color(.50f, .42f, .33f), .22f, 1.4f),
                Schicht("lehm_locker", MotocrossNatur.Boden("lehm_locker"), 1.8f, new Color(.66f, .56f, .46f), .28f, 1.5f), Schicht("lehm_fest", MotocrossNatur.Boden("lehm_fest"), 2.3f, new Color(.78f, .66f, .54f), .38f, 1.4f),
            };
            var a = new float[A, A, 4];
            Parallel.For(0, A, j =>
            {
                for (int i = 0; i < A; i++)
                {
                    float x = f.x + (i + .5f) * f.width / A, z = f.y + (j + .5f) * f.height / A, weg = 0, fest = 0, rand = 99;
                    float q = Strecke.Rausch(x * .30f, z * .30f, 42), fein = Strecke.Rausch(x * 1.3f, z * 1.3f, 43);
                    if (T.Lage(x, z, out float s, out float quer))
                    {
                        float halb = T.pts[T.Index(s)].breite / 2;
                        rand = Mathf.Abs(quer) - halb;
                        weg = Mathf.Clamp01(.5f - (rand + (q - .5f) * 1.1f + (fein - .5f) * .7f) * 1.8f); // ausgefranster Rand
                        fest = weg * Mathf.Clamp01(1.25f - Mathf.Abs(quer) / halb * 1.5f + (q - .5f) * .9f);
                        if (T.Bei(s) is { art: "northshore" } t && s < t.Kante) { weg *= .25f; fest = 0; }
                    }
                    float schatten = plan.Dichte(x, z), nadel = Mathf.Clamp01((q - .38f) * 2.4f + (fein - .5f) * .8f) * Mathf.Lerp(.25f, 1, schatten);
                    if (rand < 1.6f) nadel = Mathf.Max(nadel, .6f * Mathf.Clamp01(1.6f - rand)); // am Weg ist das Moos abgetreten
                    a[j, i, 3] = fest;
                    a[j, i, 2] = weg - fest;
                    a[j, i, 1] = (1 - weg) * nadel;
                    a[j, i, 0] = (1 - weg) * (1 - nadel);
                }
            });
            d.SetAlphamaps(0, 0, a);
            FalllinieModelle.Gras(d, T, plan);
            var o = Terrain.CreateTerrainGameObject(d);
            o.name = "Gelände";
            o.transform.SetParent(welt, false);
            o.transform.localPosition = new Vector3(f.x, lo, f.y);
            Object.DestroyImmediate(o.GetComponent<TerrainCollider>());
            var m = Stoffe.Neu("waldgelaende", "HDRP/TerrainLit");
            m.SetFloat("_EnableHeightBlend", 1);
            m.SetFloat("_HeightTransition", .25f);
            Stoffe.Fertig(m);
            var e = o.GetComponent<Terrain>();
            e.materialTemplate = m;
            e.heightmapPixelError = 2.5f;
            e.basemapDistance = 160;
            e.detailObjectDistance = 42;
            e.detailObjectDensity = 1;
            e.drawTreesAndFoliage = true;
            e.shadowCastingMode = ShadowCastingMode.On;
            e.drawInstanced = true;
            EditorUtility.SetDirty(d);
        }

        /// Reifenspuren als Decal-Netz, u läuft mit dem Weg, v quer
        static void Spur(Transform welt, Strecke T)
        {
            const int Q = 8, JE = 140; // Punkte je Stück (70 m)
            var g = Leer("Spur", welt);
            for (int von = 0; von < T.N - 1; von += JE)
            {
                int n = Mathf.Min(JE, T.N - 1 - von);
                var v = new List<Vector3>();
                var u = new List<Vector2>();
                var t = new List<int>();
                for (int i = 0; i <= n; i++)
                    for (int k = 0; k <= Q; k++)
                    {
                        var o = T.pts[von + i];
                        float q = (k / (float)Q - .5f) * (o.breite - .5f);
                        v.Add(T.Ort(o.s, q, out _) + Vector3.up * .035f);
                        float zug = .7f * (Strecke.Rausch(o.s * .05f, 3, 44) - .5f);
                        u.Add(new Vector2(o.s / 8, .5f + (q * 1.5f + zug) / 12));
                        if (i == n || k == Q || T.Bei(o.s, 1) is { art: "northshore" } h && o.s < h.Kante) continue;
                        int c = i * (Q + 1) + k;
                        t.AddRange(new[] { c, c + Q + 1, c + 1, c + 1, c + Q + 1, c + Q + 2 });
                    }
                if (t.Count == 0) continue;
                var m = new Mesh { name = "Spur " + von / JE };
                m.SetVertices(v);
                m.SetUVs(0, u);
                m.SetTriangles(t, 0);
                m.RecalculateNormals();
                m.RecalculateTangents();
                m.RecalculateBounds();
                Ding(m.name, g, Lege(m), new[] { "wegspur" }, false);
            }
        }

        // ---------- Ferne ----------
        /// Nach Änderungen an FalllinieFerne.Bild erhöhen, sonst bleiben die alten Bilder liegen
        const int STAND = 1;

        static void Ferne(Transform welt, Strecke T, int variante)
        {
            var g = Leer("Ferne", welt);
            Ding("Hang", g, Lege(FalllinieFerne.HangNetz(T)), new[] { "fernwald" }, false);
            for (int k = 0; k < FalllinieFerne.KETTEN; k++)
            {
                string n = "bergkette" + k, p = $"{Aus}/Texturen/{n}_{STAND}.png";
                if (!File.Exists(p))
                {
                    var t = new Texture2D(FalllinieFerne.BREIT, FalllinieFerne.HOCH, TextureFormat.RGB24, false);
                    t.SetPixels32(FalllinieFerne.Bild(k));
                    File.WriteAllBytes(p, t.EncodeToPNG());
                    Object.DestroyImmediate(t);
                    AssetDatabase.ImportAsset(p);
                }
                if (!Stoffe.Gibt(n))
                {
                    var bild = Stoffe.Tex(p, max: FalllinieFerne.BREIT, strom: false);
                    if (AssetImporter.GetAtPath(p) is TextureImporter i && i.wrapModeV != TextureWrapMode.Clamp)
                    {
                        i.wrapModeU = TextureWrapMode.Repeat;
                        i.wrapModeV = TextureWrapMode.Clamp;
                        i.SaveAndReimport();
                        bild = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
                    }
                    Stoffe.Lit(n, new Stoffe.Satz { farbe = bild }, 1, Color.white, 0, .1f, 1, x => { x.SetFloat("_Metallic", 0); x.SetFloat("_ReceivesSSR", 0); });
                }
                Ding("Bergkette " + (k + 1), g, Lege(FalllinieFerne.Kette(T, k)), new[] { n }, false).GetComponent<MeshRenderer>().receiveShadows = false;
            }
        }

        // ---------- Licht ----------
        /// Drei Tageszeiten. Himmelsrichtung der Sonne = sonne.y + 180: immer schräg vor dem Fahrer, damit das Licht durch die Bäume bricht
        static Stimmung.Werte Tageszeit(int variante, float tal) => variante switch
        {
            // Mittag im Wald: hell, harte Lichtflecken, klare Sicht
            1 => new()
            {
                bild = MOTO + "/Material/Himmel/mittag_huegel/mittag_huegel_4k.hdr", sonne = new(44, 128, 0), farbe = new(1, .95f, .87f), lux = 78000, himmel = 19000, schattenlicht = 1.7f, sicht = 3200, nebelboden = tal, nebelhoehe = tal + 700,
                dunst = new(.90f, .95f, 1), dunstlicht = new(.93f, .97f, 1), waerme = 3, schatten = 70, belichtung = 1.0f, hell = new(9.0f, 14.2f), kontrast = 8, saettigung = 2,
            },
            // Abend: tiefe, warme Sonne wie beim Motocross
            2 => new()
            {
                sonne = new(15, 152, 0), farbe = new(1, .77f, .52f), lux = 42000, himmel = 7000, sicht = 2300, nebelboden = tal, nebelhoehe = tal + 480,
                waerme = 7, schatten = 70, belichtung = .95f, hell = new(8.4f, 13.3f), kontrast = 6, saettigung = 0,
            },
            // Morgennebel: kühles Licht, im Tal liegt ein Nebelmeer, oben schaut man darüber hinweg
            _ => new()
            {
                sonne = new(20, 222, 0), farbe = new(1, .88f, .74f), lux = 34000, himmel = 8500, sicht = 420, nebelboden = tal + 10, nebelhoehe = tal + 150,
                dunst = new(.93f, .96f, 1), dunstlicht = new(.96f, .97f, 1), waerme = -3, schatten = 70, belichtung = .95f, hell = new(8.3f, 13.2f), kontrast = 5, saettigung = -4,
            },
        };

        static void Licht(Transform welt, Strecke T, int variante, string aus, Bepflanzung wald)
        {
            Stimmung.Baue(Leer("Licht", welt), aus, Tageszeit(variante, FalllinieFerne.Tal(T)));
            // Im trockenen Wald spiegelt nichts: ohne Spiegelungen gut 1 ms je Bild gespart
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(aus + "/Stimmung.asset") is { } profil && profil.TryGet(out ScreenSpaceReflection spiegel))
            {
                spiegel.enabled.Override(false);
                EditorUtility.SetDirty(profil);
            }
            // Dichterer Dunst nur in der Nähe: In ihm zeichnen sich die Lichtstrahlen ab, der Blick ins Tal bleibt frei
            var o = Leer("Walddunst", welt);
            var nebel = o.gameObject.AddComponent<LocalVolumetricFog>();
            float weit = variante switch { 1 => 210, 2 => 150, _ => 95 };
            var ton = variante switch { 1 => new Color(.95f, .98f, 1), 2 => new Color(1, .90f, .76f), _ => new Color(.95f, .97f, 1) };
            var p = new LocalVolumetricFogArtistParameters(ton, weit, 0) { size = new Vector3(230, 60, 230) };
            p.positiveFade = p.negativeFade = new Vector3(.4f, .45f, .4f);
            nebel.parameters = p;
            wald.dunst = o;
        }

        // ---------- Staub und Laub ----------
        static Material Staubstoff()
        {
            var bild = Stoffe.Tex(MOTO + "/Texturen/staub.png", linear: true, klemmen: true, strom: false);
            var s = Shader.Find("Basis/Staub");
            if (s)
            {
                var x = Stoffe.Neu("wegstaub", "Basis/Staub");
                x.SetTexture("_Bild", bild);
                x.SetColor("_Farbe", new Color(.50f, .41f, .32f));
                x.SetFloat("_Dichte", .6f);
                x.SetFloat("_Weich", .30f);
                x.SetFloat("_Nah", 1.2f);
                x.SetFloat("_Glut", .75f);
                x.SetFloat("_Punkt", 0);
                x.enableInstancing = false;
                EditorUtility.SetDirty(x);
                ShaderUtil.CompilePass(x, 0, true);
                if (!ShaderUtil.ShaderHasError(s)) return x;
            }
            Debug.LogError("FALLLINIE Shader Basis/Staub übersetzt nicht, der Staub fehlt");
            return null;
        }

        static (ParticleSystem, ParticleSystemRenderer) Anlage(Transform e, string n, int max, float schwer, Material m)
        {
            var o = Leer(n, e).gameObject;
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
            return (p, r);
        }

        /// Einmal für das ganze Spiel. Danach jedes Bild wirbel.Zeige(stand, T, dt) aufrufen
        public static Wirbel Wirbel(Transform wurzel, Camera kamera)
        {
            var o = Leer("Staub und Laub", wurzel);
            var w = o.gameObject.AddComponent<Wirbel>();
            w.kamera = kamera;
            if (kamera) kamera.farClipPlane = Mathf.Max(kamera.farClipPlane, 6500); // die letzte Bergkette steht bis 4,7 km weg
            var stoff = Staubstoff();
            if (stoff)
            {
                var (s, r) = Anlage(o, "Staub", Falllinie.Wirbel.STAUB, -.004f, stoff);
                w.staub = s;
                var h = s.main;
                h.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
                r.maxParticleSize = 1;
                r.sortMode = ParticleSystemSortMode.Distance;
                var g = s.sizeOverLifetime;
                g.enabled = true;
                g.size = new ParticleSystem.MinMaxCurve(2.2f, new AnimationCurve(new Keyframe(0, .15f, 0, 3), new Keyframe(.15f, .42f, 1.1f, 1.1f), new Keyframe(1, 1, 0, 0)));
                var c = s.colorOverLifetime;
                c.enabled = true;
                var q = new Gradient();
                q.SetKeys(new[] { new GradientColorKey(Color.white, 0) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .06f), new GradientAlphaKey(.45f, .45f), new GradientAlphaKey(0, 1) });
                c.color = q;
                var l = s.limitVelocityOverLifetime;
                l.enabled = true;
                l.limit = .4f;
                l.dampen = .09f;
                // Genau die Reihenfolge, die Staub.shader liest
                r.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
                {
                    ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV, ParticleSystemVertexStream.UV2, ParticleSystemVertexStream.AnimBlend, ParticleSystemVertexStream.SizeX,
                });
                var t = s.textureSheetAnimation;
                t.enabled = true;
                t.mode = ParticleSystemAnimationMode.Grid;
                t.numTilesX = t.numTilesY = 4;
                t.animation = ParticleSystemAnimationType.SingleRow;
                t.rowMode = ParticleSystemAnimationRowMode.Random;
                t.frameOverTime = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0, 1, .74f));
            }
            Kruemel(o, w);
            Laub(o, w);
            return w;
        }

        static readonly List<ParticleSystemVertexStream> NETZSTROM = new()
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Tangent, ParticleSystemVertexStream.UV,
        };

        static void Kruemel(Transform o, Wirbel w)
        {
            Stoffe.Lit("kruemel", MotocrossNatur.Boden("lehm_locker"), .25f, new Color(.58f, .49f, .40f), 0, .22f);
            var (s, r) = Anlage(o, "Krümel", Falllinie.Wirbel.KRUEMEL, 1, Stoffe.Hol("kruemel"));
            w.kruemel = s;
            var h = s.main;
            h.startRotation3D = true;
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.alignment = ParticleSystemRenderSpace.World;
            r.enableGPUInstancing = false;
            r.SetMeshes(Enumerable.Range(0, 3).Select(i => Lege(new Bauteil().Kugel("kruemel", Vector3.zero, new Vector3(.5f, .30f + .06f * i, .42f), Quaternion.Euler(0, 0, 30 * i), 7).AlsMesh("Krümel " + i, out _))).ToArray());
            r.SetActiveVertexStreams(NETZSTROM);
            var g = s.sizeOverLifetime;
            g.enabled = true;
            g.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 1), new Keyframe(.85f, 1), new Keyframe(1, 0)));
        }

        static void Laub(Transform o, Wirbel w)
        {
            string p = Spiel + "/Texturen/laub.png";
            var satz = new Stoffe.Satz { farbe = Stoffe.TexBlatt(p) };
            Stoffe.Blatt("laubblatt", satz, Color.white, .2f);
            var (s, r) = Anlage(o, "Laub", Falllinie.Wirbel.LAUB, .16f, Stoffe.Hol("laubblatt"));
            w.laub = s;
            var h = s.main;
            h.startRotation3D = true;
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.alignment = ParticleSystemRenderSpace.World;
            r.enableGPUInstancing = false;
            // Vier leicht gewölbte Blätter, jedes mit seinem Feld der Textur
            r.SetMeshes(Enumerable.Range(0, 4).Select(i =>
            {
                var m = new Mesh { name = "Blatt " + i };
                m.vertices = new[] { new Vector3(-.5f, .06f, -.5f), new Vector3(-.5f, .06f, .5f), new Vector3(0, -.05f, -.5f), new Vector3(0, -.05f, .5f), new Vector3(.5f, .08f, -.5f), new Vector3(.5f, .08f, .5f) };
                m.uv = new[] { new Vector2(i * .25f, 0), new Vector2(i * .25f, 1), new Vector2(i * .25f + .125f, 0), new Vector2(i * .25f + .125f, 1), new Vector2(i * .25f + .25f, 0), new Vector2(i * .25f + .25f, 1) };
                m.triangles = new[] { 0, 1, 2, 2, 1, 3, 2, 3, 4, 4, 3, 5 };
                m.RecalculateNormals();
                m.RecalculateTangents();
                m.RecalculateBounds();
                return Lege(m);
            }).ToArray());
            r.SetActiveVertexStreams(NETZSTROM);
            var l = s.limitVelocityOverLifetime;
            l.enabled = true;
            l.limit = 1.1f;
            l.dampen = .07f;
            var n = s.noise;
            n.enabled = true;
            n.strength = .7f;
            n.frequency = .5f;
        }
    }
}
