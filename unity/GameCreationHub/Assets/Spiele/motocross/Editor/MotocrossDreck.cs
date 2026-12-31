using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// Baut Netze, Partikelsysteme und Stoffe für Dreck.cs. Texturen: unity/werkzeuge/staub/textur.py, Shader: Basis/Shader/Staub.shader.
/// Nach MotocrossBau.Material() aufrufen
public static class MotocrossDreck
{
    const string Bilder = MotocrossBau.Spiel + "/Texturen/";
    static readonly Color STAUBFARBE = new(.56f, .45f, .34f);

    /// Nasse Spritzer sind so viel heller als die Krümel (Dreck.ERDE nimmt es bei trockener Erde wieder heraus)
    const float NASS_HELL = 1.25f;

    /// Je Strecke: wie viel Staub, wie grobe Klumpen, Farbe und Glätte der frisch aufgerissenen Erde (feuchter und dunkler als die Bahn)
    struct Boden { public float trocken, grob, glatt, fahne; public Color erde, schwarm; }
    static Boden Von(string strecke) => strecke switch
    {
        "grube" => new() { trocken = 1.25f, grob = .35f, glatt = .18f, erde = new(.80f, .47f, .34f), schwarm = new(.40f, .21f, .13f), fahne = 1.55f },
        "wald" => new() { trocken = .16f, grob = .80f, glatt = .52f, erde = new(.47f, .37f, .285f), schwarm = new(.17f, .122f, .086f), fahne = 1.5f },
        "freeride" => new() { trocken = .75f, grob = .50f, glatt = .24f, erde = new(.58f, .47f, .38f), schwarm = new(.25f, .185f, .13f), fahne = 1.5f },
        _ => new() { trocken = .70f, grob = .65f, glatt = .32f, erde = new(.62f, .53f, .46f), schwarm = new(.23f, .16f, .11f), fahne = 1.5f },
    };

    /// Übersetzt den Shader wirklich einmal. Klappt das nicht, bleibt der alte, schlichte Staub im Spiel statt rosa Vierecke
    static bool ShaderGeht(Material m)
    {
        var s = Shader.Find("Basis/Staub");
        if (!s) return false;
        ShaderUtil.CompilePass(m, 0, true);
        return !ShaderUtil.ShaderHasError(s);
    }
    static Material Stoff(string n, Texture2D bild, Color farbe, float dichte, float weich, float nah, float glut, bool punkt)
    {
        var x = Stoffe.Neu(n, "Basis/Staub");
        x.SetTexture("_Bild", bild);
        x.SetColor("_Farbe", farbe);
        x.SetFloat("_Dichte", dichte);
        x.SetFloat("_Weich", weich);
        x.SetFloat("_Nah", nah);
        x.SetFloat("_Glut", glut);
        x.SetFloat("_Punkt", punkt ? 1 : 0);
        x.SetFloat("_Ton", 1);
        x.SetFloat("_Fern", 1);
        x.enableInstancing = false;
        EditorUtility.SetDirty(x);
        return x; // kein ValidateMaterial: Das kennt nur HDRPs eigene Shader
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
        return (p, r);
    }
    /// Genau die Reihenfolge, die Staub.shader liest: TEXCOORD0 = UV + UV2, TEXCOORD1 = Bildwechsel, Größe
    /// Gibt einem fremden Rauch (Auspuff) denselben weichen, beleuchteten Stoff. Übersetzt der Shader nicht, bleibt der alte
    public static void Weich(ParticleSystem p)
    {
        var m = Stoff("auspuffqualm", Stoffe.Tex(Bilder + "staub.png", linear: true, klemmen: true, strom: false), new(.62f, .64f, .67f), 1, .5f, 1.2f, .55f, false);
        if (!ShaderGeht(m)) return;
        var r = p.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = m;
        r.maxParticleSize = .35f;
        // Der Fahrtwind reißt ihn auseinander: ein Teil des Tempos geht mit, dann bleibt er stehen
        var i = p.inheritVelocity;
        i.enabled = true;
        i.mode = ParticleSystemInheritVelocityMode.Initial;
        i.curve = new ParticleSystem.MinMaxCurve(.25f, .6f);
        var l = p.limitVelocityOverLifetime;
        l.enabled = true;
        l.limit = .6f;
        l.dampen = .12f;
        Stroeme(r);
        Bilderfolge(p);
    }
    static void Stroeme(ParticleSystemRenderer r) => r.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
    {
        ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV, ParticleSystemVertexStream.UV2, ParticleSystemVertexStream.AnimBlend, ParticleSystemVertexStream.SizeX,
    });
    /// Vier Zeilen mit je vier Bildern: jedes Teilchen nimmt eine Zeile und spielt sie einmal ab
    static void Bilderfolge(ParticleSystem p)
    {
        var t = p.textureSheetAnimation;
        t.enabled = true;
        t.mode = ParticleSystemAnimationMode.Grid;
        t.numTilesX = t.numTilesY = 4;
        t.animation = ParticleSystemAnimationType.SingleRow;
        t.rowMode = ParticleSystemAnimationRowMode.Random;
        t.frameOverTime = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0, 1, .74f)); // .74: letztes Bild ohne Überblenden zurück zum ersten
    }
    static void Deckung(ParticleSystem p, params (float a, float t)[] punkte)
    {
        var c = p.colorOverLifetime;
        c.enabled = true;
        var q = new Gradient();
        q.SetKeys(new[] { new GradientColorKey(Color.white, 0) }, System.Array.ConvertAll(punkte, x => new GradientAlphaKey(x.a, x.t)));
        c.color = q;
    }

    public static Dreck Baue(Transform welt, Strecke T)
    {
        var o = new GameObject("Dreck");
        o.transform.SetParent(welt, false);
        var d = o.AddComponent<Dreck>();
        var w = Von(T.id);
        d.trocken = w.trocken;
        d.grob = w.grob;
        d.tropfen = Stoffe.Tex(Bilder + "spritzer.png", klemmen: true, strom: false);
        var bild = Stoffe.Tex(Bilder + "staub.png", linear: true, klemmen: true, strom: false);
        var licht = Stoff("staub_licht", bild, STAUBFARBE, .75f, .34f, 2.6f, 1.05f, false);
        bool geht = ShaderGeht(licht);
        if (!geht) Debug.LogError("DRECK Shader Basis/Staub übersetzt nicht, nehme den schlichten Staub");

        // Staub: wenige große Wolken. Sie wachsen erst schnell, stehen dann in der Luft und werden dünner
        var (s, sr) = Anlage(o.transform, "Staub", Dreck.STAUB, -.004f, geht ? licht : Stoffe.Hol("staub"));
        d.staub = s;
        var h = s.main;
        h.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
        sr.maxParticleSize = .9f; // höchstens so viel der Bildhöhe: begrenzt, was eine Wolke direkt vor der Linse kostet
        sr.sortMode = ParticleSystemSortMode.Distance;
        var g = s.sizeOverLifetime;
        g.enabled = true;
        g.size = new ParticleSystem.MinMaxCurve(2.9f, new AnimationCurve(new Keyframe(0, .13f, 0, 3.6f), new Keyframe(.12f, .42f, 1.1f, 1.1f), new Keyframe(1, 1, 0, 0)));
        Deckung(s, (0, 0), (1, .04f), (.72f, .25f), (.34f, .6f), (0, 1));
        var l = s.limitVelocityOverLifetime;
        l.enabled = true;
        l.limit = .42f;
        l.dampen = .11f;
        var dreht = s.rotationOverLifetime;
        dreht.enabled = true;
        dreht.z = new ParticleSystem.MinMaxCurve(-.28f, .28f);
        if (geht) { Stroeme(sr); Bilderfolge(s); }

        // Schwärme feiner Erde zwischen den Klumpen: ein Teilchen zeigt über hundert Krümel und fällt wie sie
        if (geht)
        {
            var krume = Stoffe.Tex(Bilder + "krume.png", linear: true, klemmen: true, strom: false);
            var (k, kr) = Anlage(o.transform, "Erdschwarm", Dreck.SCHWARM, 1, Stoff("erdschwarm", krume, w.schwarm * NASS_HELL, 1, .12f, 1.3f, .18f, false));
            d.schwarm = k;
            h = k.main;
            h.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            kr.maxParticleSize = .5f;
            g = k.sizeOverLifetime;
            g.enabled = true;
            g.size = new ParticleSystem.MinMaxCurve(1.6f, new AnimationCurve(new Keyframe(0, .42f, 0, 2), new Keyframe(1, 1, .3f, 0)));
            Deckung(k, (0, 0), (1, .04f), (.55f, .5f), (0, 1)); // dicht am Reifen, nach hinten dünner
            l = k.limitVelocityOverLifetime; // Krümel bremst die Luft, 1,2 je Sekunde entspricht rund 5 mm
            l.enabled = true;
            l.limit = 1000;
            l.dampen = 0;
            l.drag = 1.2f;
            l.multiplyDragByParticleSize = l.multiplyDragByParticleVelocity = false;
            Stroeme(kr);
            Bilderfolge(k);

            // Weiche Erdfahne: der feinste Teil des Wurfs, dicht am Reifen und nach einer halben Sekunde verweht. Verbindet die einzelnen Krümel
            var (e, er) = Anlage(o.transform, "Erdfahne", Dreck.FAHNE, .55f, Stoff("erdfahne", bild, w.schwarm * (w.fahne * NASS_HELL), .62f, .28f, 1.6f, .30f, false));
            d.fahne = e;
            h = e.main;
            h.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            er.maxParticleSize = .45f;
            g = e.sizeOverLifetime;
            g.enabled = true;
            g.size = new ParticleSystem.MinMaxCurve(2.4f, new AnimationCurve(new Keyframe(0, .28f, 0, 2.2f), new Keyframe(1, 1, .4f, 0)));
            Deckung(e, (0, 0), (1, .08f), (.45f, .45f), (0, 1));
            l = e.limitVelocityOverLifetime;
            l.enabled = true;
            l.limit = 1000;
            l.dampen = 0;
            l.drag = 2.4f;
            l.multiplyDragByParticleSize = l.multiplyDragByParticleVelocity = false;
            dreht = e.rotationOverLifetime;
            dreht.enabled = true;
            dreht.z = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);
            Stroeme(er);
            Bilderfolge(e);
        }

        // Klumpen: echte Netze mit Licht und Schatten, gezeichnet von Dreck.cs in fünf Aufrufen
        d.klumpen = new[] { Klumpen(0, 2, .46f), Klumpen(1, 1, .50f), Klumpen(2, 1, .42f), Klumpen(3, 1, .34f), Klumpen(4, 0, .30f) };
        d.erde = Stoffe.Lit("erdklumpen", MotocrossNatur.Boden("lehm_locker"), 1.6f, w.erde, 0, w.glatt, 1.4f);

        // Schwebstaub: Dreck.cs setzt die Punkte selbst
        if (geht)
        {
            var (p, pr) = Anlage(o.transform, "Schwebstaub", Dreck.SCHWEB, 0, Stoff("schwebstaub", null, STAUBFARBE, .42f, .3f, 1.8f, 1.3f, true));
            d.schweb = p;
            Stroeme(pr);
            pr.maxParticleSize = .004f; // höchstens sechs Bildpunkte bei 1440 Zeilen
        }
        return d;
    }

    /// Erdklumpen mit Durchmesser 1: Zwanzigflächner, stufe-mal unterteilt (20, 80, 320 Dreiecke), verbeult und unregelmäßig gestaucht
    static Mesh Klumpen(int nr, int stufe, float rauh)
    {
        float t = (1 + Mathf.Sqrt(5)) / 2;
        var v = new List<Vector3> { new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0), new(0, -1, t), new(0, 1, t), new(0, -1, -t), new(0, 1, -t), new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1) };
        var d = new List<int> { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
        for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
        for (int n = 0; n < stufe; n++)
        {
            var mitten = new Dictionary<long, int>();
            int Mitte(int a, int b)
            {
                long s = a < b ? (long)a << 32 | (uint)b : (long)b << 32 | (uint)a;
                if (mitten.TryGetValue(s, out int m)) return m;
                v.Add(((v[a] + v[b]) / 2).normalized);
                return mitten[s] = v.Count - 1;
            }
            var neu = new List<int>();
            for (int i = 0; i < d.Count; i += 3)
            {
                int a = d[i], b = d[i + 1], c = d[i + 2], ab = Mitte(a, b), bc = Mitte(b, c), ca = Mitte(c, a);
                neu.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            d = neu;
        }
        float Beule(Vector3 p, float f, int saat)
            => (Mathf.PerlinNoise(p.x * f + saat * 7.3f + 20, p.y * f + 31) + Mathf.PerlinNoise(p.y * f + saat * 3.7f + 40, p.z * f + 17) + Mathf.PerlinNoise(p.z * f + 60, p.x * f + saat * 5.1f + 23)) / 3 - .5f;
        var flach = new Vector3(1, .50f + .06f * nr, .74f); // Schollen und Splitter, keine Kugeln
        var uv = new List<Vector2>();
        float gross = 0;
        for (int i = 0; i < v.Count; i++)
        {
            var p = v[i];
            p = Vector3.Scale(p, flach) * (1 + rauh * 2.2f * Beule(p, 1.3f, nr) + rauh * 1.6f * Beule(p, 3.4f, nr + 9));
            v[i] = p;
            gross = Mathf.Max(gross, p.magnitude);
        }
        for (int i = 0; i < v.Count; i++)
        {
            v[i] /= 2 * gross;
            uv.Add(new Vector2(v[i].x + .6f * v[i].z + nr * .37f, v[i].y - .5f * v[i].z + nr * .61f));
        }
        var netz = new Mesh { name = "Erdklumpen " + nr };
        netz.SetVertices(v);
        netz.SetUVs(0, uv);
        netz.SetTriangles(d, 0);
        netz.RecalculateNormals();
        netz.RecalculateTangents();
        netz.RecalculateBounds();
        netz.RecalculateUVDistributionMetrics();
        return MotocrossBau.Lege(netz);
    }
}
