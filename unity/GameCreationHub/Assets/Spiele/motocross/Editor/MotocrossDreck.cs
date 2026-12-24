using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// Baut Partikelsysteme und Stoffe für Dreck.cs. Texturen: unity/werkzeuge/staub/textur.py, Shader: Basis/Shader/Staub.shader.
/// Nach MotocrossBau.Material() aufrufen, weil der Stoff „brocken“ von dort kommt
public static class MotocrossDreck
{
    const string Bilder = MotocrossBau.Spiel + "/Texturen/"; static readonly Color ERDE = new(.56f, .45f, .34f);

    /// Übersetzt den Shader wirklich einmal. Klappt das nicht, bleibt der alte, schlichte Staub im Spiel statt rosa Vierecke
    static bool ShaderGeht(Material m) { var s = Shader.Find("Basis/Staub"); if (!s) return false; ShaderUtil.CompilePass(m, 0, true); return !ShaderUtil.ShaderHasError(s); }

    static Material Stoff(string n, Texture2D bild, float dichte, float weich, float nah, float glut, bool punkt)
    {
        var x = Stoffe.Neu(n, "Basis/Staub"); x.SetTexture("_Bild", bild); x.SetColor("_Farbe", ERDE); x.SetFloat("_Dichte", dichte); x.SetFloat("_Weich", weich); x.SetFloat("_Nah", nah); x.SetFloat("_Glut", glut); x.SetFloat("_Punkt", punkt ? 1 : 0); x.enableInstancing = false; EditorUtility.SetDirty(x); return x; // kein ValidateMaterial: Das kennt nur HDRPs eigene Shader
    }
    static (ParticleSystem, ParticleSystemRenderer) Anlage(Transform e, string n, int max, float schwer, Material m)
    {
        var o = new GameObject(n); o.transform.SetParent(e, false); var p = o.AddComponent<ParticleSystem>(); var h = p.main; h.maxParticles = max; h.simulationSpace = ParticleSystemSimulationSpace.World; h.gravityModifier = schwer; h.playOnAwake = true; h.loop = true; var em = p.emission; em.enabled = false; var sh = p.shape; sh.enabled = false;
        var r = o.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = true; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; return (p, r);
    }
    /// Genau die Reihenfolge, die Staub.shader liest: TEXCOORD0 = UV + UV2, TEXCOORD1 = Bildwechsel, Größe
    static void Stroeme(ParticleSystemRenderer r) => r.SetActiveVertexStreams(new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV, ParticleSystemVertexStream.UV2, ParticleSystemVertexStream.AnimBlend, ParticleSystemVertexStream.SizeX });

    public static Dreck Baue(Transform welt, Strecke T)
    {
        var o = new GameObject("Dreck"); o.transform.SetParent(welt, false); var d = o.AddComponent<Dreck>(); var bild = Stoffe.Tex(Bilder + "staub.png", linear: true, klemmen: true, strom: false); d.tropfen = Stoffe.Tex(Bilder + "spritzer.png", klemmen: true, strom: false);
        var licht = Stoff("staub_licht", bild, .72f, .30f, 1.4f, .75f, false); bool geht = ShaderGeht(licht); if (!geht) Debug.LogError("DRECK Shader Basis/Staub übersetzt nicht, nehme den schlichten Staub");

        // Staub: wächst erst schnell, dann langsam, und wird dabei dünner
        var (s, sr) = Anlage(o.transform, "Staub", Dreck.STAUB, -.006f, geht ? licht : Stoffe.Hol("staub")); d.staub = s; var h = s.main; h.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2); sr.maxParticleSize = 1.3f; sr.sortMode = ParticleSystemSortMode.Distance;
        var g = s.sizeOverLifetime; g.enabled = true; g.size = new ParticleSystem.MinMaxCurve(2.7f, new AnimationCurve(new Keyframe(0, .13f, 0, 3.3f), new Keyframe(.12f, .37f, 1.2f, 1.2f), new Keyframe(1, 1, 0, 0)));
        var c = s.colorOverLifetime; c.enabled = true; var q = new Gradient(); q.SetKeys(new[] { new GradientColorKey(Color.white, 0) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .04f), new GradientAlphaKey(.7f, .3f), new GradientAlphaKey(.28f, .65f), new GradientAlphaKey(0, 1) }); c.color = q;
        var l = s.limitVelocityOverLifetime; l.enabled = true; l.limit = .45f; l.dampen = .08f; var w = s.rotationOverLifetime; w.enabled = true; w.z = new ParticleSystem.MinMaxCurve(-.35f, .35f);
        if (geht) { Stroeme(sr); var t = s.textureSheetAnimation; t.enabled = true; t.mode = ParticleSystemAnimationMode.Grid; t.numTilesX = t.numTilesY = 4; t.animation = ParticleSystemAnimationType.SingleRow; t.rowMode = ParticleSystemAnimationRowMode.Random; t.frameOverTime = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0, 1, .74f)); } // .74: letztes Bild ohne Überblenden zurück zum ersten

        // Erdbrocken: echte kleine Netze, undurchsichtig, damit sie Licht und Schatten haben
        var (b, br) = Anlage(o.transform, "Erdbrocken", Dreck.BROCKEN, 1, Stoffe.Hol("brocken")); d.brocken = b; h = b.main; h.startRotation3D = true; br.renderMode = ParticleSystemRenderMode.Mesh; br.alignment = ParticleSystemRenderSpace.World; br.enableGPUInstancing = false;
        br.SetMeshes(Enumerable.Range(0, 3).Select(i => { var n = new Form().Kugel("brocken", Vector3.zero, new(.5f, .36f, .42f), null, 10).AlsMesh("Erdklumpen " + i, out _); n.vertices = n.vertices.Select(e => e * (.62f + .75f * Mathf.PerlinNoise(e.x * 3.1f + i * 7 + 9, e.y * 3.1f + e.z * 2.3f + 5))).ToArray(); n.RecalculateNormals(); n.RecalculateTangents(); return MotocrossBau.Lege(n); }).ToArray()); br.SetActiveVertexStreams(new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Tangent, ParticleSystemVertexStream.UV });
        g = b.sizeOverLifetime; g.enabled = true; g.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 1), new Keyframe(.85f, 1), new Keyframe(1, 0)));

        // Schwebstaub: Dreck.cs setzt die Punkte selbst
        if (geht) { var (p, pr) = Anlage(o.transform, "Schwebstaub", Dreck.SCHWEB, 0, Stoff("schwebstaub", null, .55f, .3f, .7f, 1.6f, true)); d.schweb = p; Stroeme(pr); pr.maxParticleSize = .02f; }
        return d;
    }
}
