using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sternensprung
{
    /// Teilchen. Die Vorlagen liegen in Resources, das Spiel lädt sie mit
    /// Resources.Load<GameObject>("sternensprung/<name>"): staub, landung, stampfer, dash, stern, muenze, checkpoint, portal, broesel, sprung
    public static partial class SternBild
    {
        const string QUELLE = "Assets/Erzeugt/sternensprung/Resources/sternensprung";
        public static readonly string[] EFFEKTE = { "staub", "landung", "stampfer", "dash", "stern", "muenze", "checkpoint", "portal", "broesel", "sprung" };
        public static void Effekte()
        {
            Bereit();
            Directory.CreateDirectory(QUELLE);
            AssetDatabase.Refresh();
            foreach (var n in EFFEKTE)
            {
                var o = new GameObject(n);
                Fuelle(o.transform, n);
                PrefabUtility.SaveAsPrefabAsset(o, $"{QUELLE}/{n}.prefab");
                Object.DestroyImmediate(o);
            }
        }
        static void Fuelle(Transform o, string n)
        {
            switch (n)
            {
                // Dauerläufer beim Laufen: das Spiel regelt emission.rateOverTime oder ruft Emit(1)
                case "staub": Puff(o, 0, .22f, .5f, .7f, new(.35f, .6f), .12f); break;
                case "sprung": Puff(o, 7, .2f, 1.4f, .3f, new(.35f, .55f), .3f); break;
                case "landung":
                    Puff(o, 14, .3f, 2.6f, .25f, new(.45f, .8f), .3f);
                    Ring(o, 2.2f, .38f, "#fff3dc", .7f);
                    break;
                case "stampfer":
                    Puff(o, 26, .42f, 5.2f, .35f, new(.55f, 1), .35f);
                    Ring(o, 5, .5f, "#ffd27a", 1);
                    Funken(o, 18, 5, .34f, new(.4f, .8f), 1.2f, "#ffd27a", true);
                    break;
                case "dash": Puff(o, 9, .26f, 1.2f, .2f, new(.3f, .5f), .1f); Funken(o, 8, 2, .22f, new(.25f, .45f), 0, "#9fe6ff", false); break;
                case "stern":
                    Funken(o, 26, 4.2f, .42f, new(.5f, 1.1f), .5f, "#ffd34a", true);
                    Ring(o, 3, .45f, "#ffe08a", 1.3f, true);
                    Blitz(o, 3.4f, .3f, "#ffe3a0");
                    break;
                case "muenze": Funken(o, 9, 2.4f, .26f, new(.3f, .6f), .6f, "#ffd34a", true); Blitz(o, 1.1f, .18f, "#ffe3a0"); break;
                case "checkpoint": Konfetti(o, 46, 6.5f); Ring(o, 3.4f, .5f, "#7dffb4", 1); Funken(o, 16, 3.4f, .3f, new(.6f, 1), .3f, "#a8ffce", true); break;
                case "portal":
                    Muenzregen(o, 34);
                    Konfetti(o, 90, 9);
                    Funken(o, 50, 6, .5f, new(.8f, 1.6f), .2f, "#9fe6ff", true);
                    Ring(o, 8, .8f, "#9fe6ff", 1.4f, true);
                    Blitz(o, 9, .5f, "#dff4ff");
                    break;
                case "broesel": Brocken(o, 16); Puff(o, 8, .3f, .9f, .4f, new(.5f, .9f), .2f); break;
            }
        }
        static (ParticleSystem p, ParticleSystemRenderer r) Anlage(Transform e, string n, int stoss, float schwer, Vector2 leben, Material m)
        {
            var o = Leer(e, n);
            var p = o.AddComponent<ParticleSystem>();
            p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var h = p.main;
            h.duration = 1;
            h.loop = stoss == 0;
            h.playOnAwake = true;
            h.maxParticles = Mathf.Max(60, stoss * 3);
            h.simulationSpace = ParticleSystemSimulationSpace.World;
            h.gravityModifier = schwer;
            h.startLifetime = new ParticleSystem.MinMaxCurve(leben.x, leben.y);
            h.useUnscaledTime = false;
            var em = p.emission;
            em.rateOverTime = 0;
            if (stoss > 0) em.SetBursts(new[] { new ParticleSystem.Burst(0, (short)stoss) });
            var r = o.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return (p, r);
        }
        static void Verlauf(ParticleSystem p, Color a, Color b, params (float t, float a)[] deck)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(a, 0), new GradientColorKey(b, 1) }, deck.Select(d => new GradientAlphaKey(d.a, d.t)).ToArray());
            var c = p.colorOverLifetime;
            c.enabled = true;
            c.color = g;
        }
        static void Groesse(ParticleSystem p, params Keyframe[] k)
        {
            var g = p.sizeOverLifetime;
            g.enabled = true;
            g.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(k));
        }
        /// Weiche helle Wölkchen, die am Boden auseinanderlaufen
        static void Puff(Transform e, int stoss, float g, float tempo, float schwebt, Vector2 leben, float dreh)
        {
            var (p, r) = Anlage(e, "Wölkchen", stoss, -.03f, leben, Stoffe.Hol("st_staub"));
            var h = p.main;
            h.startSize = new ParticleSystem.MinMaxCurve(g * .7f, g * 1.35f);
            h.startSpeed = new ParticleSystem.MinMaxCurve(tempo * .55f, tempo);
            h.startRotation = new ParticleSystem.MinMaxCurve(-dreh, dreh);
            var s = p.shape;
            s.enabled = true;
            s.shapeType = ParticleSystemShapeType.Cone;
            s.angle = Mathf.Lerp(84, 30, schwebt);
            s.radius = .16f;
            s.rotation = new(-90, 0, 0);
            Groesse(p, new Keyframe(0, .45f, 0, 5), new Keyframe(.3f, 1.25f), new Keyframe(1, 1.9f));
            Verlauf(p, Color.white, Color.white, (0, .9f), (.35f, .7f), (1, 0));
            var l = p.limitVelocityOverLifetime;
            l.enabled = true;
            l.limit = .3f;
            l.dampen = .14f;
            var t = p.textureSheetAnimation;
            t.enabled = true;
            t.numTilesX = t.numTilesY = 2;
            t.startFrame = new ParticleSystem.MinMaxCurve(0, .99f);
            t.frameOverTime = new ParticleSystem.MinMaxCurve(0);
            // genau die Ströme, die Basis/Staub liest
            r.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV,
                ParticleSystemVertexStream.UV2, ParticleSystemVertexStream.AnimBlend, ParticleSystemVertexStream.SizeX,
            });
            r.sortMode = ParticleSystemSortMode.Distance;
        }
        /// Funkelsterne nach allen Seiten
        static void Funken(Transform e, int stoss, float tempo, float g, Vector2 leben, float schwer, string farbe, bool kugel)
        {
            var (p, _) = Anlage(e, "Funkeln", stoss, schwer, leben, Stoffe.Hol("st_teil_funke"));
            var h = p.main;
            h.startSize = new ParticleSystem.MinMaxCurve(g * .5f, g * 1.5f);
            h.startSpeed = new ParticleSystem.MinMaxCurve(tempo * .3f, tempo);
            h.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
            var s = p.shape;
            s.enabled = true;
            s.shapeType = kugel ? ParticleSystemShapeType.Sphere : ParticleSystemShapeType.Hemisphere;
            s.radius = .25f;
            Groesse(p, new Keyframe(0, .2f, 0, 8), new Keyframe(.18f, 1.3f), new Keyframe(1, 0));
            Verlauf(p, Color.white, Stoffe.Hex(farbe), (0, 1), (.6f, .9f), (1, 0));
            var l = p.limitVelocityOverLifetime;
            l.enabled = true;
            l.limit = .6f;
            l.dampen = .09f;
        }
        /// Flacher Ring am Boden (oder zur Kamera), läuft auseinander
        static void Ring(Transform e, float g, float dauer, string farbe, float deck, bool steht = false)
        {
            var (p, r) = Anlage(e, "Ring", 1, 0, new(dauer, dauer), Stoffe.Hol("st_teil_ring"));
            var h = p.main;
            h.startSize = g;
            h.startSpeed = 0;
            var s = p.shape;
            s.enabled = false;
            if (!steht)
            {
                r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
                p.transform.localPosition = new(0, .06f, 0);
            }
            Groesse(p, new Keyframe(0, .12f, 0, 4), new Keyframe(.45f, .8f), new Keyframe(1, 1));
            Verlauf(p, Stoffe.Hex(farbe), Stoffe.Hex(farbe), (0, deck), (.4f, deck * .6f), (1, 0));
        }
        static void Blitz(Transform e, float g, float dauer, string farbe)
        {
            var (p, _) = Anlage(e, "Blitz", 1, 0, new(dauer, dauer), Stoffe.Hol("st_teil_schein"));
            var h = p.main;
            h.startSize = g;
            h.startSpeed = 0;
            var s = p.shape;
            s.enabled = false;
            Groesse(p, new Keyframe(0, .5f), new Keyframe(.3f, 1), new Keyframe(1, .7f));
            Verlauf(p, Stoffe.Hex(farbe), Stoffe.Hex(farbe), (0, 1), (1, 0));
        }
        static void NetzTeile(ParticleSystem p, ParticleSystemRenderer r, params Mesh[] netze)
        {
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.SetMeshes(netze);
            r.alignment = ParticleSystemRenderSpace.World;
            r.enableGPUInstancing = false; // HDRP/Lit kennt die Teilchen-Instanzen nicht
            r.SetActiveVertexStreams(new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal,
                ParticleSystemVertexStream.Tangent, ParticleSystemVertexStream.UV });
            r.shadowCastingMode = ShadowCastingMode.On;
            var h = p.main;
            h.startRotation3D = true;
            h.startRotationX = h.startRotationY = h.startRotationZ = new ParticleSystem.MinMaxCurve(0, 6.28f);
            var w = p.rotationOverLifetime;
            w.enabled = true;
            w.separateAxes = true;
            w.x = w.y = w.z = new ParticleSystem.MinMaxCurve(-7, 7);
        }
        static void Konfetti(Transform e, int stoss, float tempo)
        {
            foreach (var f in new[] { F.Pink, F.Gelb, F.Tuerkis, F.Weiss })
            {
                var (p, r) = Anlage(e, "Konfetti", stoss / 4, .55f, new(1.6f, 2.6f), Stoffe.Hol("st_blatt"));
                var m = new Modell();
                m.Blatt("st_blatt", new(0, 0, -.5f), Vector3.forward, Vector3.right * .4f, Vector3.up, P(f, .8f), P(f, .95f));
                NetzTeile(p, r, Lege(m.AlsMesh("Konfetti", out _)));
                var h = p.main;
                h.startSize = new ParticleSystem.MinMaxCurve(.1f, .2f);
                h.startSpeed = new ParticleSystem.MinMaxCurve(tempo * .4f, tempo);
                Kegel(p, 32, .3f);
                Groesse(p, new Keyframe(0, 1), new Keyframe(.8f, 1), new Keyframe(1, 0));
                var l = p.limitVelocityOverLifetime;
                l.enabled = true;
                l.limit = 1.4f;
                l.dampen = .08f;
            }
        }
        static void Kegel(ParticleSystem p, float winkel, float radius)
        {
            var s = p.shape;
            s.enabled = true;
            s.shapeType = ParticleSystemShapeType.Cone;
            s.angle = winkel;
            s.radius = radius;
            s.rotation = new(-90, 0, 0);
        }
        static void Muenzregen(Transform e, int stoss)
        {
            var (p, r) = Anlage(e, "Münzen", stoss, 1.1f, new(1.6f, 2.4f), Stoffe.Hol("st_gold"));
            if (!muenzNetz) { var o = Muenze(e); Object.DestroyImmediate(o); }
            NetzTeile(p, r, muenzNetz);
            var h = p.main;
            h.startSize = new ParticleSystem.MinMaxCurve(.6f, .9f);
            h.startSpeed = new ParticleSystem.MinMaxCurve(6, 11);
            Kegel(p, 24, .4f);
            Groesse(p, new Keyframe(0, 1), new Keyframe(.88f, 1), new Keyframe(1, 0));
        }
        static void Brocken(Transform e, int stoss)
        {
            var (p, r) = Anlage(e, "Brocken", stoss, 1.3f, new(.9f, 1.4f), Stoffe.Hol("st_lehm"));
            NetzTeile(p, r, Enumerable.Range(0, 3).Select(i =>
            {
                var m = new Modell();
                m.Kugel("st_lehm", Vector3.zero, new(.5f, .36f, .42f), 8, d => .65f + .6f * Rausch.Drei(d * 1.9f + Vector3.one * (i * 7)));
                return Lege(m.AlsMesh("Brocken", out _));
            }).ToArray());
            var h = p.main;
            h.startSize = new ParticleSystem.MinMaxCurve(.12f, .34f);
            h.startSpeed = new ParticleSystem.MinMaxCurve(.4f, 2);
            var s = p.shape;
            s.enabled = true;
            s.shapeType = ParticleSystemShapeType.Box;
            s.scale = new(2.2f, .2f, 2.2f);
            Groesse(p, new Keyframe(0, 1), new Keyframe(.75f, 1), new Keyframe(1, 0));
        }
    }
}
