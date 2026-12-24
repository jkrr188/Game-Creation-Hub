using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static Derby.DerbyTeile;

namespace Derby
{
    /// Rauch und Feuer an den Wagen (Partikel mit Basis/Staub, Flammen mit Basis/Feuer)
    public static class DerbyEffekte
    {
        /// Qualm (läuft im Raum der Welt mit) und Flammen am Motor, beides anfangs aus
        public static void Brand(Wagenbild w, Vector3 motor, float g)
        {
            var o = Leer("Qualm", w.transform, motor);
            var p = o.gameObject.AddComponent<ParticleSystem>();
            var h = p.main;
            h.maxParticles = 90;
            h.simulationSpace = ParticleSystemSimulationSpace.World;
            h.gravityModifier = -.02f;
            h.playOnAwake = true;
            h.loop = true;
            h.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            var em = p.emission;
            em.enabled = false;
            var sh = p.shape;
            sh.enabled = false;
            var s = p.sizeOverLifetime;
            s.enabled = true;
            s.size = new ParticleSystem.MinMaxCurve(4.2f * g, new AnimationCurve(new Keyframe(0, .18f, 0, 2.2f), new Keyframe(1, 1, 0, 0)));
            var c = p.colorOverLifetime;
            c.enabled = true;
            var q = new Gradient();
            q.SetKeys(new[] { new GradientColorKey(Color.white, 0) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .08f), new GradientAlphaKey(.6f, .45f), new GradientAlphaKey(0, 1) });
            c.color = q;
            var l = p.limitVelocityOverLifetime;
            l.enabled = true;
            l.limit = 2.2f;
            l.dampen = .06f;
            var dreh = p.rotationOverLifetime;
            dreh.enabled = true;
            dreh.z = new ParticleSystem.MinMaxCurve(-.5f, .5f);
            var t = p.textureSheetAnimation;
            t.enabled = true;
            t.mode = ParticleSystemAnimationMode.Grid;
            t.numTilesX = t.numTilesY = 4;
            t.animation = ParticleSystemAnimationType.SingleRow;
            t.rowMode = ParticleSystemAnimationRowMode.Random;
            t.frameOverTime = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0, 1, .74f));
            var r = o.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Qualmstoff();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.maxParticleSize = 2;
            r.sortMode = ParticleSystemSortMode.Distance;
            // Reihenfolge, die Staub.shader liest
            r.SetActiveVertexStreams(new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV, ParticleSystemVertexStream.UV2, ParticleSystemVertexStream.AnimBlend, ParticleSystemVertexStream.SizeX });
            w.qualm = p;

            var brand = Leer("Brand", w.transform, motor - Vector3.up * .15f).gameObject;
            var flammen = Lege(Requisiten.Feuer("Feuer", 7, 1.1f * g, 1.9f * g, .5f * g, 11));
            var a = Ding("Flammen vorn", brand.transform, flammen, new[] { "derby_feuer" });
            var b = Ding("Flammen innen", brand.transform, flammen, new[] { "derby_feuer" }, new Vector3(0, .1f, -motor.z * 1.15f));
            foreach (var x in new[] { a, b }) x.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var schein = Leer("Feuerschein", brand.transform, new Vector3(0, 1.1f, 0)).gameObject;
            DerbyLicht.Punkt(schein, new Color(1, .46f, .15f), 7000 * g, 12 * g);
            w.brand = brand;
            w.schein = schein;
            brand.SetActive(false);
        }

        static Material Qualmstoff()
        {
            if (Stoffe.Gibt("derby_qualm")) return Stoffe.Hol("derby_qualm");
            var x = Stoffe.Neu("derby_qualm", "Basis/Staub");
            x.SetTexture("_Bild", Stoffe.Tex("Assets/Spiele/motocross/Texturen/staub.png", linear: true, klemmen: true, strom: false));
            x.SetColor("_Farbe", new Color(.13f, .12f, .115f));
            x.SetFloat("_Dichte", .85f);
            x.SetFloat("_Weich", .3f);
            x.SetFloat("_Nah", 1.4f);
            x.SetFloat("_Glut", .5f);
            x.SetFloat("_Punkt", 0);
            x.enableInstancing = false;
            UnityEditor.EditorUtility.SetDirty(x);
            return x;
        }
    }
}
