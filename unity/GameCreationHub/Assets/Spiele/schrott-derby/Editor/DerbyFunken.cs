using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Derby
{
    /// Baut Funkenwerk (Laufzeit/Funkenwerk.cs): Teilchen, Leuchtspur, Blitz, Rakete, Geschenke, Reifenspuren, Brandfleck.
    /// Shader und Bilder sind die der Ego-Shooter in Basis/Kampf (Aufbau wie WaffenBau.BaueWirkung)
    public static class DerbyFunken
    {
        const string BILDER = "Assets/Basis/Kampf/Texturen/";
        static NetzLager lager;

        static Mesh Lege(Mesh m)
        {
            AssetDatabase.AddObjectToAsset(m, lager);
            return m;
        }
        static Material Eigen(string n, string shader, Action<Material> tu)
        {
            var x = Stoffe.Neu(n, shader);
            tu(x);
            x.enableInstancing = false;
            EditorUtility.SetDirty(x);
            if (ShaderUtil.ShaderHasError(x.shader)) Debug.LogError("DERBY Shader hat Fehler: " + shader);
            return x;
        }
        static Material Glut(string n, float nits, bool strich, Texture2D bild) => Eigen(n, "Basis/Glut", x =>
        {
            x.SetFloat("_Punkt", strich ? 1 : 0);
            x.SetFloat("_Nits", nits);
            if (bild) x.SetTexture("_Bild", bild);
        });

        public static Funkenwerk Baue(Transform welt)
        {
            string pfad = Stoffe.Aus + "/Netze/Funkenwerk.asset";
            AssetDatabase.DeleteAsset(pfad);
            lager = ScriptableObject.CreateInstance<NetzLager>();
            AssetDatabase.CreateAsset(lager, pfad);

            var o = new GameObject("Funkenwerk");
            o.transform.SetParent(welt, false);
            var w = o.AddComponent<Funkenwerk>();
            var bild = Stoffe.Tex(BILDER + "staub.png", linear: true, klemmen: true, strom: false);

            Material S(string n, float dichte, float glut) => Eigen("wolke_" + n, "Basis/Staub", x =>
            {
                x.SetTexture("_Bild", bild);
                x.SetColor("_Farbe", Color.white);
                x.SetFloat("_Dichte", dichte);
                x.SetFloat("_Weich", .35f);
                x.SetFloat("_Nah", .8f);
                x.SetFloat("_Glut", glut);
            });
            w.staub = Wolke(o.transform, "Staub", 900, -.006f, S("staub", .8f, .8f), 3.2f, .10f, Verlauf((0, .9f), (.08f, 1), (.4f, .55f), (1, 0)));
            w.qualm = Wolke(o.transform, "Qualm", 420, -.06f, S("qualm", 1, .5f), 2.7f, .09f, Verlauf((0, .4f), (.08f, 1), (.5f, .7f), (1, 0)));
            var heiss = new Gradient();
            heiss.SetKeys(
                new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(.62f, 1, 0), .35f), new GradientColorKey(new Color(.12f, 1, 0), 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.95f, .4f), new GradientAlphaKey(0, 1) });
            w.glut = Wolke(o.transform, "Glut", 300, -.12f, Glut("feuerball", 26000, false, bild), 2.1f, .14f, heiss);
            w.funken = Funken(o.transform);
            w.splitter = Splitter(o.transform);

            w.spur = Teil("Leuchtspur", o.transform, Strich(), Glut("leuchtspur", 30000, true, null));
            w.spur.SetActive(false);
            w.blitz = Blitz(o.transform);
            w.rakete = Rakete(o.transform);
            w.geschenkLeben = Geschenk(o.transform, true);
            w.geschenkRaketen = Geschenk(o.transform, false);
            w.licht = Licht(o.transform);
            w.brand = Stoffe.Decal("brandfleck", Stoffe.Tex(BILDER + "brand.png", klemmen: true), null, Color.white, .05f, .9f);
            w.gummi = Gummi();
            AssetDatabase.SaveAssets();
            return w;
        }

        // ---------- Teilchen ----------
        static Gradient Verlauf(params (float t, float a)[] deck)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0) }, deck.Select(d => new GradientAlphaKey(d.a, d.t)).ToArray());
            return g;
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
            h.playOnAwake = true;
            h.loop = true;
            h.startSpeed = 0;
            h.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var em = p.emission;
            em.enabled = false;
            var sh = p.shape;
            sh.enabled = false;
            var r = o.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = true;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.maxParticleSize = 1.5f;
            return (p, r);
        }
        /// Was die Shader Basis/Staub und Basis/Glut erwarten, genau in dieser Reihenfolge
        static readonly List<ParticleSystemVertexStream> STROEME = new List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV,
            ParticleSystemVertexStream.UV2, ParticleSystemVertexStream.AnimBlend, ParticleSystemVertexStream.SizeX,
        };
        static ParticleSystem Wolke(Transform e, string n, int max, float schwer, Material m, float wachs, float bremse, Gradient farbe)
        {
            var (p, r) = Anlage(e, n, max, schwer, m);
            r.SetActiveVertexStreams(STROEME);
            r.sortMode = ParticleSystemSortMode.Distance;
            var h = p.main;
            h.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            var g = p.sizeOverLifetime;
            g.enabled = true;
            g.size = new ParticleSystem.MinMaxCurve(wachs, new AnimationCurve(new Keyframe(0, 1 / wachs, 0, 3), new Keyframe(.25f, .62f, .9f, .9f), new Keyframe(1, 1, .2f, 0)));
            var c = p.colorOverLifetime;
            c.enabled = true;
            c.color = farbe;
            var l = p.limitVelocityOverLifetime;
            l.enabled = true;
            l.limit = .4f;
            l.dampen = bremse;
            var w = p.rotationOverLifetime;
            w.enabled = true;
            w.z = new ParticleSystem.MinMaxCurve(-.5f, .5f);
            var t = p.textureSheetAnimation;
            t.enabled = true;
            t.mode = ParticleSystemAnimationMode.Grid;
            t.numTilesX = t.numTilesY = 4;
            t.animation = ParticleSystemAnimationType.SingleRow;
            t.rowMode = ParticleSystemAnimationRowMode.Random;
            t.frameOverTime = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0, 1, .74f)); // .74: letztes der vier Bilder
            return p;
        }
        static ParticleSystem Funken(Transform e)
        {
            var (p, r) = Anlage(e, "Funken", 1200, 1, Glut("funken", 42000, true, null));
            r.SetActiveVertexStreams(STROEME);
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = .022f;
            r.lengthScale = 1.5f;
            var c = p.colorOverLifetime;
            c.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(.35f, 0, 0), 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, .5f), new GradientAlphaKey(0, 1) });
            c.color = g;
            var l = p.limitVelocityOverLifetime;
            l.enabled = true;
            l.limit = 4;
            l.dampen = .05f;
            return p;
        }
        static ParticleSystem Splitter(Transform e)
        {
            var (p, r) = Anlage(e, "Splitter", 700, 1, Eigen("splitter", "Basis/Splitter", _ => { }));
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.alignment = ParticleSystemRenderSpace.World;
            r.enableGPUInstancing = false;
            r.SetMeshes(new[] { Scherbe(1), Scherbe(2), Scherbe(3) });
            r.SetActiveVertexStreams(new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Color });
            var h = p.main;
            h.startRotation3D = true;
            h.startRotationX = h.startRotationY = h.startRotationZ = new ParticleSystem.MinMaxCurve(0, 6.28f);
            var w = p.rotationOverLifetime;
            w.enabled = true;
            w.separateAxes = true;
            w.x = w.y = w.z = new ParticleSystem.MinMaxCurve(-9, 9);
            var g = p.sizeOverLifetime;
            g.enabled = true;
            g.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 1), new Keyframe(.8f, 1), new Keyframe(1, 0)));
            // Fallen auf den Boden der Arena und bleiben kurz liegen
            var k = p.collision;
            k.enabled = true;
            k.type = ParticleSystemCollisionType.Planes;
            var boden = new GameObject("Boden").transform;
            boden.SetParent(e, false);
            boden.localPosition = new Vector3(0, .02f, 0);
            k.AddPlane(boden);
            k.bounce = .3f;
            k.dampen = .35f;
            return p;
        }
        static Mesh Scherbe(int saat)
        {
            var n = new Netz();
            n.Brocken("x", Vector3.zero, new Vector3(1, .22f, .7f), new System.Random(saat));
            return Lege(n.AlsMesh("scherbe_" + saat, out _));
        }

        // ---------- Einzelteile ----------
        static GameObject Teil(string n, Transform e, Mesh m, params Material[] s)
        {
            var o = new GameObject(n);
            o.transform.SetParent(e, false);
            o.AddComponent<MeshFilter>().sharedMesh = m;
            var r = o.AddComponent<MeshRenderer>();
            r.sharedMaterials = s;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return o;
        }
        /// Zwei gekreuzte Streifen der Länge 1 entlang +Z, Ströme wie Basis/Glut sie liest
        static Mesh Strich()
        {
            var v = new List<Vector3>();
            var u = new List<Vector4>();
            var t = new List<int>();
            for (int k = 0; k < 2; k++)
            {
                int o = v.Count;
                var s = (k == 0 ? Vector3.right : Vector3.up) * .5f;
                v.AddRange(new[] { -s, s, s + Vector3.forward, -s + Vector3.forward });
                u.AddRange(new[] { new Vector4(0, .15f, 0, 0), new Vector4(1, .15f, 0, 0), new Vector4(1, .85f, 0, 0), new Vector4(0, .85f, 0, 0) });
                t.AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3 });
            }
            var m = new Mesh { name = "leuchtspur" };
            m.SetVertices(v);
            m.SetUVs(0, u);
            m.SetUVs(1, v.Select(_ => Vector2.zero).ToList());
            m.SetColors(v.Select(_ => new Color(.95f, 0, 0, 1)).ToList());
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return Lege(m);
        }
        static Mesh Viereck(string n, float b, float h, Matrix4x4 lage)
        {
            var m = new Mesh { name = n };
            m.vertices = new[] { new Vector3(-b, -h), new Vector3(b, -h), new Vector3(b, h), new Vector3(-b, h) }.Select(p => lage.MultiplyPoint3x4(p * .5f)).ToArray();
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return Lege(m);
        }
        static GameObject Blitz(Transform e)
        {
            var bild = Stoffe.Tex(BILDER + "blitz.png", linear: true, klemmen: true, strom: false);
            Material M(string n, Vector4 kanal, float nits, string farbe) => Eigen("blitz_" + n, "Basis/Blitz", x =>
            {
                x.SetTexture("_Bild", bild);
                x.SetVector("_Kanal", kanal);
                x.SetFloat("_Nits", nits);
                x.SetColor("_Farbe", Stoffe.Hex(farbe));
            });
            var o = new GameObject("Blitz");
            o.transform.SetParent(e, false);
            Teil("schein", o.transform, Viereck("schein", .62f, .62f, Matrix4x4.Translate(new Vector3(0, 0, .02f))), M("schein", new Vector4(0, 0, 1, 0), 9000, "#ff8a35"));
            Teil("stern", o.transform, Viereck("stern", .2f, .2f, Matrix4x4.Translate(new Vector3(0, 0, .012f))), M("stern", new Vector4(1, 0, 0, 0), 60000, "#ff8c33"));
            var zunge = M("zunge", new Vector4(0, 1, 0, 0), 45000, "#ff7a22");
            for (int i = 0; i < 3; i++)
            {
                var lage = Matrix4x4.Rotate(Quaternion.Euler(0, 0, i * 60 + 12)) * Matrix4x4.Translate(new Vector3(0, 0, .092f)) * Matrix4x4.Rotate(Quaternion.Euler(0, -90, 0));
                Teil("zunge" + i, o.transform, Viereck("zunge" + i, .2f, .085f, lage), zunge);
            }
            o.SetActive(false);
            return o;
        }
        static GameObject Rakete(Transform e)
        {
            var n = new Netz();
            n.Rohr("rumpf", new Vector3(0, 0, -.38f), new Vector3(0, 0, .22f), .075f, .075f, 14, true);
            n.Rohr("kopf", new Vector3(0, 0, .22f), new Vector3(0, 0, .46f), .075f, .008f, 14, false);
            n.Rohr("duese", new Vector3(0, 0, -.44f), new Vector3(0, 0, -.38f), .06f, .05f, 14, true);
            for (int i = 0; i < 4; i++)
            {
                n.Push(Matrix4x4.Rotate(Quaternion.Euler(0, 0, i * 90)));
                n.Kasten("kopf", new Vector3(0, .13f, -.30f), new Vector3(.008f, .12f, .15f));
                n.Pop();
            }
            var m = Lege(n.AlsMesh("rakete", out var namen));
            Stoffe.Glatt("rakete_rumpf", "#b8b4a4", .55f, .4f);
            Stoffe.Glatt("rakete_kopf", "#c8391c", .5f);
            Stoffe.Glatt("rakete_duese", "#ffb060", .2f, 0, x => Stoffe.Leuchtet(x, new Color(1, .45f, .12f), 30000));
            var o = Teil("Rakete", e, m, namen.Select(s => Stoffe.Hol("rakete_" + s)).ToArray());
            o.SetActive(false);
            return o;
        }
        /// Geschenke: Werkzeugkasten mit Kreuz (Leben) und Munitionskiste mit Raketen, darunter ein leuchtender Ring
        static GameObject Geschenk(Transform e, bool leben)
        {
            var n = new Netz();
            n.Kasten("koerper", Vector3.zero, new Vector3(1.1f, .62f, .7f));
            n.Kasten("kante", new Vector3(0, .33f, 0), new Vector3(1.16f, .06f, .76f));
            n.Kasten("kante", new Vector3(0, -.31f, 0), new Vector3(1.16f, .06f, .76f));
            if (leben)
            {
                foreach (float z in new[] { -1f, 1f })
                {
                    n.Kasten("zeichen", new Vector3(0, 0, z * .355f), new Vector3(.42f, .13f, .03f));
                    n.Kasten("zeichen", new Vector3(0, 0, z * .355f), new Vector3(.13f, .42f, .03f));
                }
                n.Rohr("kante", new Vector3(-.25f, .46f, 0), new Vector3(.25f, .46f, 0), .035f, .035f, 10, true);
                foreach (float x in new[] { -.25f, .25f }) n.Rohr("kante", new Vector3(x, .34f, 0), new Vector3(x, .47f, 0), .03f, .03f, 8, true);
            }
            else
            {
                for (int i = 0; i < 3; i++)
                {
                    float x = -.3f + i * .3f;
                    n.Rohr("kante", new Vector3(x, .3f, 0), new Vector3(x, .62f, 0), .10f, .10f, 12, false);
                    n.Rohr("zeichen", new Vector3(x, .62f, 0), new Vector3(x, .86f, 0), .10f, .015f, 12, false);
                }
            }
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI / 12, b = (i + 1) * Mathf.PI / 12;
                n.Rohr("ring", new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * .95f + Vector3.down * .75f, new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b)) * .95f + Vector3.down * .75f, .03f, .03f, 6, false);
            }
            string art = leben ? "leben" : "munition";
            var farbe = leben ? new Color(.35f, 1, .30f) : new Color(.25f, .65f, 1);
            Stoffe.Glatt(art + "_koerper", leben ? "#2f6b34" : "#31465c", .45f, .2f);
            Stoffe.Glatt(art + "_kante", "#2a2826", .5f, .8f);
            Stoffe.Glatt(art + "_zeichen", leben ? "#e8f4e4" : "#c8391c", .4f, 0, x => { if (leben) Stoffe.Leuchtet(x, farbe, 6000); });
            Stoffe.Glatt(art + "_ring", "#101010", .4f, 0, x => Stoffe.Leuchtet(x, farbe, 16000));
            var m = Lege(n.AlsMesh("geschenk_" + art, out var namen));
            var o = Teil("Geschenk " + art, e, m, namen.Select(s => Stoffe.Hol(art + "_" + s)).ToArray());
            o.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
            o.SetActive(false);
            return o;
        }
        static Light Licht(Transform e)
        {
            var o = new GameObject("Blitzlicht");
            o.transform.SetParent(e, false);
            var hd = o.AddHDLight(LightType.Point);
            var l = o.GetComponent<Light>();
            l.color = new Color(1, .66f, .34f);
            l.useColorTemperature = false;
            l.shadows = LightShadows.None;
            l.range = 16;
            l.intensity = 60000;
            hd.affectsVolumetric = false;
            hd.fadeDistance = 140;
            hd.shapeRadius = .05f;
            o.SetActive(false);
            return l;
        }
        /// Gummi auf dem Boden: u quer über den Reifen, v = Stärke
        static Material Gummi()
        {
            string p = Stoffe.Aus + "/Texturen/reifenspur.png";
            if (!File.Exists(p))
            {
                const int B = 64, H = 128;
                var t = new Texture2D(B, H, TextureFormat.RGBA32, false);
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < B; x++)
                    {
                        float u = (x + .5f) / B, v = (y + .5f) / H, rille = Mathf.Abs(Mathf.Repeat(u * 5, 1) - .5f) > .40f ? .45f : 1;
                        t.SetPixel(x, y, new Color(.035f, .032f, .03f, Mathf.Clamp01(Mathf.Min(u, 1 - u) * 9) * rille * v * .85f));
                    }
                File.WriteAllBytes(p, t.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(p);
            }
            var x2 = Stoffe.Neu("reifenspur", "HDRP/Lit");
            x2.SetTexture("_BaseColorMap", Stoffe.Tex(p, klemmen: true, strom: false));
            x2.SetFloat("_Smoothness", .35f);
            Stoffe.Durchsichtig(x2, 1);
            x2.SetFloat("_EnableBlendModePreserveSpecularLighting", 0);
            x2.SetFloat("_DoubleSidedEnable", 1);
            Stoffe.Fertig(x2);
            return x2;
        }
    }
}
