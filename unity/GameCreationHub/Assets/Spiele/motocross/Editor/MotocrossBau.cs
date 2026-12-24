using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

/// Baut die Motocross-Szene komplett neu: Gelände aus Strecke.cs, Motorrad (CC-BY), Fahrer, Licht aus der gemeinsamen Stimmung
public static class MotocrossBau
{
    public const string Spiel = "Assets/Spiele/motocross", Aus = "Assets/Erzeugt/motocross", Szene = Spiel + "/Motocross.unity"; static NetzLager lager; static Strecke T;
    static Texture2D Tex(string n, bool normal = false, bool linear = false) => Stoffe.Tex($"{Spiel}/Texturen/{n}", normal, linear, klemmen: true);
    static Mesh Lege(Mesh m) { AssetDatabase.AddObjectToAsset(m, lager); return m; }
    static GameObject Ding(string n, Transform e, Mesh m, string[] mats, Vector3 ort = default) { var o = new GameObject(n); o.transform.SetParent(e, false); o.transform.localPosition = ort; o.AddComponent<MeshFilter>().sharedMesh = m; o.AddComponent<MeshRenderer>().sharedMaterials = mats.Select(Stoffe.Hol).ToArray(); return o; }
    static Transform Leer(string n, Transform e, Vector3 ort = default) { var o = new GameObject(n).transform; o.SetParent(e, false); o.localPosition = ort; return o; }

    [MenuItem("Motocross/Strecke neu bauen")]
    public static void Bauen()
    {
        var uhr = System.Diagnostics.Stopwatch.StartNew(); Directory.CreateDirectory(Aus); Stimmung.Pipeline(); Stoffe.Neustart(Aus, Spiel + "/CC0"); Material(); var szene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        string np = Aus + "/Netze.asset"; AssetDatabase.DeleteAsset(np); lager = ScriptableObject.CreateInstance<NetzLager>(); AssetDatabase.CreateAsset(lager, np); T = new Strecke(); var welt = new GameObject("Motocross").transform;
        Gelaende(welt); Rand(welt); Markierung(welt); var (rad, fahrer) = Fahrzeug(welt); Licht(welt, rad, fahrer); AssetDatabase.SaveAssets(); EditorSceneManager.SaveScene(szene, Szene); Debug.Log($"STRASSE Motocross fertig in {uhr.Elapsed.TotalSeconds:0.0} s, Strecke {T.L:0} m, Netze {new FileInfo(np).Length / 1000000} MB");
    }

    static void Material()
    {
        var w = Color.white; var tuch = Stoffe.Bib("innen", "polsterstoff"); void Stoff(string n, string bild) => Stoffe.Lit(n, new Stoffe.Satz { farbe = Tex(bild) }, 1, w, 0, .28f, 1, x => { x.SetFloat("_Metallic", 0); });
        Stoff("trikot", "trikot.jpg"); Stoff("aermel", "aermel.jpg"); Stoff("hose", "hose.jpg"); Stoffe.Glatt("oberarm", "#123e96", .28f); Stoffe.Glatt("handschuh", "#15171b", .3f); Stoffe.Glatt("stiefel", "#d9dadb", .55f); Stoffe.Glatt("sohle", "#111214", .25f); Stoffe.Glatt("ocker", "#f0a814", .55f); Stoffe.Glatt("brille", "#1a0d04", .95f, .3f); Stoffe.Glatt("haut", "#0c0c0e", .2f);
        Stoffe.Lit("helm", new Stoffe.Satz { farbe = Tex("helm_farbe.jpg"), normal = Tex("helm_normal.jpg", true), maske = Tex("helm_maske.png", linear: true) }, 1, w, 0, .85f, 1, x => x.SetFloat("_CoatMask", .6f));
        Stoffe.Glatt("schwarzmetall", "#15161a", .55f, .3f); Stoffe.Glatt("chrom", "#b9bbbd", .72f, 1); Stoffe.Glatt("gold", "#c08a2c", .74f, 1); Stoffe.Glatt("kruemmer", "#b98a52", .66f, 1); Stoffe.Glatt("kette", "#2a2a2c", .5f, .8f); Stoffe.Glatt("weiss", "#e6e7e8", .68f); Stoffe.Glatt("gummi", "#141311", .18f); Stoffe.Glatt("dunkelgrau", "#26282b", .4f); Stoffe.Glatt("plastik", "#123e96", .74f); Stoffe.Glatt("alu", "#8d9296", .6f, 1);
        Stoffe.Glatt("pfosten", "#d8d4c8", .35f); Stoffe.Glatt("traverse", "#9a9ea2", .6f, 1); Stoffe.Lit("banner", new Stoffe.Satz { farbe = Tex("banner.jpg") }, 1, w, 0, .3f); Stoffe.Lit("fernwiese", Stoffe.Bib("gelaende", "gras_wild"), 9, new Color(.62f, .66f, .5f), 0, .3f, 1.2f); Stoffe.Lit("stroh", Stoffe.Bib("gelaende", "sand"), .9f, new Color(1f, .84f, .5f), 0, .2f, 1.6f);
        Teilchen("staub", new Color(.50f, .43f, .36f, .24f), Punkt("wolke", 128, r => Mathf.Pow(Mathf.Clamp01(1 - r), 1.6f))); Teilchen("brocken", new Color(.20f, .125f, .075f, 1), Punkt("scheibe", 32, r => r < .8f ? 1 : 0));
    }
    static Texture2D Punkt(string n, int g, System.Func<float, float> f) { string p = $"{Aus}/Texturen/{n}.png"; if (!File.Exists(p)) { var t = new Texture2D(g, g, TextureFormat.RGBA32, false); for (int y = 0; y < g; y++) for (int x = 0; x < g; x++) { float r = new Vector2(x + .5f - g / 2f, y + .5f - g / 2f).magnitude / (g / 2f), q = Mathf.PerlinNoise(x * 7f / g + 3, y * 7f / g); t.SetPixel(x, y, new Color(1, 1, 1, f(r + (q - .5f) * .35f * (g > 40 ? 1 : 0)) * (g > 40 ? Mathf.Clamp01((1 - r) * 4) : 1))); } File.WriteAllBytes(p, t.EncodeToPNG()); AssetDatabase.ImportAsset(p); } return Stoffe.Tex(p, klemmen: true, strom: false); }
    static void Teilchen(string n, Color c, Texture2D t) { var x = Stoffe.Neu(n, "HDRP/Lit"); x.SetTexture("_BaseColorMap", t); x.SetColor("_BaseColor", c); x.SetFloat("_Smoothness", .05f); Stoffe.Durchsichtig(x, c.a); x.SetFloat("_DoubleSidedEnable", 1); x.SetFloat("_EnableBlendModePreserveSpecularLighting", 0); x.SetFloat("_SpecularAAScreenSpaceVariance", 0); Stoffe.Fertig(x); }

    static void Gelaende(Transform w)
    {
        int n = Strecke.FELD; float lo = 1e9f, hi = -1e9f; foreach (var h in T.H) { lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h); } lo -= 1; float hoch = hi - lo + 1; string p = Aus + "/Gelaende.asset"; AssetDatabase.DeleteAsset(p); var d = new TerrainData { heightmapResolution = n, alphamapResolution = 1024, baseMapResolution = 1024 }; d.size = new(512, hoch, 512);
        var H = new float[n, n]; for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) H[j, i] = (T.H[j, i] - lo) / hoch; d.SetHeights(0, 0, H); AssetDatabase.CreateAsset(d, p);
        TerrainLayer Schicht(string id, float g, Color ton, float glatt, float nst) { var s = Stoffe.Bib("gelaende", id); string q = $"{Aus}/{id}.terrainlayer"; AssetDatabase.DeleteAsset(q); var l = new TerrainLayer { diffuseTexture = s.farbe, normalMapTexture = s.normal, maskMapTexture = s.maske, tileSize = new(g, g), normalScale = nst, diffuseRemapMin = Vector4.zero, diffuseRemapMax = ton, maskMapRemapMin = Vector4.zero, maskMapRemapMax = new(0, 1, 1, glatt) }; AssetDatabase.CreateAsset(l, q); return l; }
        d.terrainLayers = new[] { Schicht("gras_kurz", 3.1f, new(.95f, 1.05f, .78f), .3f, 1.2f), Schicht("gras_wild", 2.7f, new(.8f, .86f, .62f), .3f, 1.4f), Schicht("erde_trocken", 2.6f, new(.82f, .72f, .6f), .3f, 1.5f), Schicht("schlamm_reifenspuren", 2.4f, new(1.15f, 1.5f, 1.75f), .35f, 1.6f) };
        const int A = 1024; var a = new float[A, A, 4]; for (int j = 0; j < A; j++) for (int i = 0; i < A; i++)
        {
            float X = T.x0 + (i + .5f) * .5f, Z = T.z0 + (j + .5f) * .5f; int c = T.Zelle(X, Z); float e = T.erde[c], q = Mathf.PerlinNoise(X * .23f, Z * .23f), q2 = Mathf.PerlinNoise(X * .045f + 9, Z * .045f), fein = Mathf.PerlinNoise(X * .9f, Z * .9f), er = Mathf.Clamp01((e - .5f) * 2.6f + .5f + (q + fein - 1) * .9f), spur = er * Mathf.Clamp01((T.W - 1.2f - T.lat[c]) * .7f + .5f + (q - .5f) * 1.6f), wild = Mathf.Clamp01((q2 - .42f) * 5 + (fein - .5f)); if (er < .02f) er = spur = 0;
            a[j, i, 3] = spur; a[j, i, 2] = er - spur; a[j, i, 0] = (1 - er) * (1 - wild); a[j, i, 1] = (1 - er) * wild;
        }
        d.SetAlphamaps(0, 0, a); var o = Terrain.CreateTerrainGameObject(d); o.name = "Gelände"; o.transform.SetParent(w); o.transform.position = new(T.x0, lo, T.z0); Object.DestroyImmediate(o.GetComponent<TerrainCollider>()); var t = o.GetComponent<Terrain>();
        var m = Stoffe.Neu("gelaende", "HDRP/TerrainLit"); m.SetFloat("_EnableHeightBlend", 0); Stoffe.Fertig(m); t.materialTemplate = m; t.heightmapPixelError = 3; t.basemapDistance = 400; t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; t.drawInstanced = true; EditorUtility.SetDirty(d);
    }
    /// Hügelland um das Gelände herum bis 1,8 km
    static void Rand(Transform w)
    {
        const int n = 181; const float g = 20; var v = new Vector3[n * n]; var u = new Vector2[n * n]; var t = new List<int>(); float cx = T.x0 + 256, cz = T.z0 + 256;
        for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) { float x = cx + (i - n / 2) * g, z = cz + (j - n / 2) * g, r = Mathf.Max(Mathf.Abs(x - cx), Mathf.Abs(z - cz)) - 256, ex = Mathf.Clamp(x, T.x0 + 1, T.x0 + 511), ez = Mathf.Clamp(z, T.z0 + 1, T.z0 + 511), k = Mathf.Clamp01(r / 1500); float h = T.Sicht(ex, ez) + (r <= 0 ? -2.5f - Mathf.Min(30, -r) * .4f : -.6f + r * .05f + Mathf.PerlinNoise(x * .004f + 5, z * .004f) * 150 * k + Mathf.PerlinNoise(x * .009f, z * .009f + 7) * 14 * Mathf.Clamp01(r / 200)); v[j * n + i] = new(x, h, z); u[j * n + i] = new(x, z); }
        for (int j = 0; j < n - 1; j++) for (int i = 0; i < n - 1; i++) { int a = j * n + i; var m = (v[a] + v[a + n + 1]) / 2; if (Mathf.Max(Mathf.Abs(m.x - cx), Mathf.Abs(m.z - cz)) < 225) continue; t.AddRange(new[] { a, a + n, a + 1, a + 1, a + n, a + n + 1 }); }
        var q = new Mesh { name = "Hügelland" }; q.SetVertices(v); q.SetUVs(0, u); q.SetTriangles(t, 0); q.RecalculateNormals(); q.RecalculateTangents(); q.RecalculateUVDistributionMetrics(); Ding("Hügelland", w, Lege(q), new[] { "fernwiese" }).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
    static void Markierung(Transform w)
    {
        var f = new Form(); var z = new Zufall(5); for (float s = 3; s < T.L; s += 7) foreach (int q in new[] { -1, 1 })
        {
            var p = T.Ort(s, q * (T.W + 1.1f), out _); int c = T.Zelle(p.x, p.z); if (T.lat[c] < T.W + .6f) continue; float k = z.Z(-.06f, .06f); f.Loft("pfosten", new[] { new Vector4(-.3f, .035f, .035f, 0), new(.72f, .035f, .035f, 0) }, 8, 1, Matrix4x4.TRS(p, Quaternion.Euler(k * 57, z.Z(0, 90), k * 40), Vector3.one)); f.Loft("ocker", new[] { new Vector4(.72f, .037f, .037f, 0), new(.95f, .037f, .037f, 0) }, 8, 1, Matrix4x4.TRS(p, Quaternion.Euler(k * 57, z.Z(0, 90), k * 40), Vector3.one));
        }
        // Strohballen außen in den Kurven
        float letzte = -9; for (int i = 0; i < T.N; i++) { var pt = T.pts[i]; if (Mathf.Abs(pt.k) < .03f || pt.s - letzte < 1.9f) continue; letzte = pt.s; var p = T.Ort(pt.s, -Mathf.Sign(pt.k) * (T.W + 5.2f), out float yaw); if (T.lat[T.Zelle(p.x, p.z)] < T.W + 4) continue; f.Kasten("stroh", p + Vector3.up * .22f, new(.55f, .5f, 1.15f), Quaternion.Euler(z.Z(-4, 4), yaw * Mathf.Rad2Deg + z.Z(-9, 9), 0), 7); }
        var m = Lege(f.AlsMesh("Markierung", out var mats)); m.RecalculateUVDistributionMetrics(); Ding("Markierung", w, m, mats);
        // Startbogen
        var N = new Netz(); var sp = T.Ort(T.Start + 4, 0, out float sy); N.Push(new Vector3(sp.x, sp.y, sp.z), sy * Mathf.Rad2Deg); float br = T.W + 1.4f; foreach (int q in new[] { -1, 1 }) foreach (float dx in new[] { -.18f, .18f }) foreach (float dz in new[] { -.18f, .18f }) N.Rohr("traverse", new(q * br + dx, -.5f, dz), new(q * br + dx, 6.2f, dz), .03f);
        foreach (int q in new[] { -1, 1 }) for (float y = 0; y < 6; y += .5f) { N.Rohr("traverse", new(q * br - .18f, y, -.18f), new(q * br + .18f, y + .5f, -.18f), .014f); N.Rohr("traverse", new(q * br - .18f, y, .18f), new(q * br + .18f, y + .5f, .18f), .014f); N.Rohr("traverse", new(q * br - .18f, y, -.18f), new(q * br - .18f, y + .5f, .18f), .014f); }
        foreach (float y in new[] { 4.6f, 6.1f }) foreach (float dz in new[] { -.18f, .18f }) N.Rohr("traverse", new(-br, y, dz), new(br, y, dz), .03f); foreach (int q in new[] { -1, 1 }) N.Flaeche("banner", new(br * -q * -1, 4.65f, q * .22f), new(br * -q * -1, 6.05f, q * .22f), new(br * -q, 6.05f, q * .22f), new(br * -q, 4.65f, q * .22f), new(0, 0, q), new Rect(1, 0, -1, 1)); N.Pop();
        var b = Lege(N.AlsMesh("Startbogen", out var bm)); Ding("Startbogen", w, b, bm);
    }

    static (Motorrad, Fahrer) Fahrzeug(Transform w)
    {
        var o = new GameObject("Motorrad"); o.transform.SetParent(w); var r = o.AddComponent<Motorrad>(); r.kippe = Leer("Kippe", o.transform); r.koerper = Leer("Körper", r.kippe); r.schwinge = Leer("Schwinge", r.koerper, Motorrad.SCHWINGE); r.hinterrad = Leer("Hinterrad", r.schwinge, Motorrad.HINTEN - Motorrad.SCHWINGE); r.lenkung = Leer("Lenkung", r.koerper, Motorrad.STEUER); r.gabel = Leer("Gabel", r.lenkung); r.vorderrad = Leer("Vorderrad", r.gabel, Motorrad.VORN - Motorrad.STEUER);
        foreach (var t in Glb.Lies(Spiel + "/CCBY/motorrad.glb"))
        {
            MeshUtility.Optimize(t.mesh); try { MeshLodUtility.GenerateMeshLods(t.mesh, 4); } catch (System.Exception e) { Debug.LogWarning("STRASSE LOD: " + e.Message); }
            var (e2, p) = t.name switch { "rahmen" => (r.koerper, Vector3.zero), "schwinge" => (r.schwinge, Motorrad.SCHWINGE), "hinterrad" => (r.hinterrad, Motorrad.HINTEN), "lenkung" => (r.lenkung, Motorrad.STEUER), "gabel" => (r.gabel, Motorrad.STEUER), _ => (r.vorderrad, Motorrad.VORN) }; Ding(t.name, e2, Lege(t.mesh), t.mats, -p);
        }
        return (r, FahrerBauen(r));
    }
    static Vector4 R(float y, float x, float z, float v = 0) => new(y, x, z, v);
    static Fahrer FahrerBauen(Motorrad r)
    {
        var o = Leer("Fahrer", r.koerper); var f = o.gameObject.AddComponent<Fahrer>(); f.lenkung = r.lenkung; Transform Teil(string n, Transform e, Form m, Vector3 ort = default) { var q = Lege(m.AlsMesh(n, out var ms)); return Ding(n, e, q, ms, ort).transform; }
        // Rumpf: Hüfte 0, Schultern 0,45, Hals 0,55
        Teil("Becken", o, new Form().Loft("hose", new[] { R(-.13f, .10f, .09f, .01f), R(-.07f, .165f, .135f), R(.02f, .172f, .14f, -.01f), R(.10f, .155f, .118f, -.005f) }, 28, 4, null, 2.3f));
        f.torso = Teil("Rumpf", o, new Form().Loft("trikot", new[] { R(.03f, .163f, .124f, -.005f), R(.12f, .160f, .118f), R(.22f, .172f, .126f, .005f), R(.33f, .190f, .134f, .006f), R(.42f, .186f, .122f, .0f), R(.48f, .135f, .098f, -.005f), R(.53f, .078f, .076f, .0f) }, 32, 4, null, 2.35f).Loft("ocker", new[] { R(.515f, .086f, .084f, 0), R(.545f, .084f, .082f, .002f) }, 24, 2)
            .Loft("sohle", new[] { R(.015f, .168f, .13f, -.005f), R(.045f, .168f, .13f, -.005f) }, 28, 1, null, 2.35f).Kugel("oberarm", new(-.175f, .435f, 0), new(.083f, .078f, .082f)).Kugel("oberarm", new(.175f, .435f, 0), new(.083f, .078f, .082f)));
        f.kopf = Leer("Kopf", f.torso, new(0, .60f, .02f)); Teil("Gesicht", f.kopf, new Form().Loft("haut", new[] { R(-.12f, .06f, .06f), R(0, .066f, .07f), R(.1f, .09f, .1f, .01f), R(.2f, .07f, .08f, 0) }).Kasten("brille", new(0, .098f, .118f), new(.165f, .075f, .05f), Quaternion.Euler(-4, 0, 0), 3.2f).Kasten("ocker", new(0, .098f, .112f), new(.18f, .09f, .04f), Quaternion.Euler(-4, 0, 0), 3.2f));
        var h = Glb.Lies(Spiel + "/CCBY/helm.glb", true, null, n => n == "Object_4")[0]; var bb = h.mesh.bounds; Debug.Log("STRASSE Helm " + bb); float hs = .275f / bb.size.x; var hv = h.mesh.vertices; for (int i = 0; i < hv.Length; i++) hv[i] = (hv[i] - bb.center) * hs; h.mesh.vertices = hv; h.mesh.RecalculateBounds(); Ding("Helm", f.kopf, Lege(h.mesh), new[] { "helm" }, new(0, .085f, .035f));
        f.arme = new Fahrer.Glied[2]; f.beine = new Fahrer.Glied[2];
        for (int k = 0; k < 2; k++)
        {
            int s = k * 2 - 1; string l = s < 0 ? " links" : " rechts"; var g = f.arme[k] = new Fahrer.Glied { s = s, a = .295f, b = .285f };
            g.oben = Teil("Oberarm" + l, o, new Form().Loft("oberarm", new[] { R(-.01f, .068f, .070f), R(.08f, .066f, .068f), R(.17f, .058f, .060f), R(.27f, .052f, .054f), R(.30f, .050f, .052f) }, 20, 3)); g.unten = Teil("Unterarm" + l, o, new Form().Loft("aermel", new[] { R(-.01f, .051f, .053f), R(.06f, .055f, .056f), R(.15f, .047f, .047f), R(.24f, .036f, .038f), R(.275f, .034f, .036f) }, 20, 3));
            var fa = new Form().Kasten("handschuh", new(0, .032f, -.036f), new(.092f, .036f, .088f), Quaternion.Euler(4, 0, 0), 3).Kugel("handschuh", new(0, .026f, -.082f), new(.036f, .032f, .036f)).Kasten("ocker", new(0, .052f, -.036f), new(.062f, .010f, .05f), Quaternion.Euler(4, 0, 0), 3); for (int i = 0; i < 4; i++) { float x = (i - 1.5f) * .022f; fa.Schlauch("handschuh", .0118f, new(x, .036f, .004f), new(x, .026f, .030f), new(x, .002f, .036f), new(x, -.022f, .024f), new(x, -.028f, .002f)); } fa.Schlauch("handschuh", .0125f, new(-s * .036f, .018f, -.05f), new(-s * .054f, -.008f, -.032f), new(-s * .056f, -.028f, -.006f), new(-s * .050f, -.022f, .02f)); g.ende = Teil("Hand" + l, o, fa);
            var b = f.beine[k] = new Fahrer.Glied { s = s, a = .435f, b = .40f };
            b.oben = Teil("Oberschenkel" + l, o, new Form().Loft("hose", new[] { R(-.03f, .090f, .095f), R(.06f, .096f, .102f), R(.18f, .088f, .094f), R(.31f, .072f, .078f), R(.42f, .064f, .070f) }, 24, 3)); b.unten = Teil("Unterschenkel" + l, o, new Form().Loft("hose", new[] { R(-.02f, .064f, .070f), R(.05f, .066f, .072f), R(.12f, .068f, .074f, -.004f) }, 22, 3).Kugel("sohle", new(0, .0f, .035f), new(.058f, .085f, .05f)).Loft("stiefel", new[] { R(.09f, .070f, .078f, -.006f), R(.17f, .072f, .082f, -.010f), R(.28f, .058f, .066f, -.004f), R(.36f, .052f, .060f, .0f), R(.40f, .052f, .062f, .0f) }, 24, 3, null, 2.6f).Kasten("ocker", new(0, .20f, .066f), new(.075f, .17f, .025f), Quaternion.Euler(-3, 0, 0), 3).Kasten("sohle", new(s * .066f, .19f, 0), new(.014f, .022f, .06f)).Kasten("sohle", new(s * .06f, .28f, 0), new(.014f, .022f, .06f)));
            b.ende = Teil("Stiefel" + l, o, new Form().Loft("stiefel", new[] { R(-.085f, .044f, .044f), R(-.04f, .050f, .050f, .006f), R(.05f, .048f, .046f, .0f), R(.13f, .050f, .038f, -.012f), R(.185f, .040f, .028f, -.02f) }, 22, 3, Matrix4x4.TRS(new(0, -.012f, 0), Quaternion.Euler(90, 0, 0), new(1, 1, -1)), 2.7f).Loft("sohle", new[] { R(-.09f, .046f, .012f), R(.02f, .050f, .012f), R(.12f, .052f, .012f), R(.19f, .040f, .012f) }, 18, 3, Matrix4x4.TRS(new(0, -.058f, 0), Quaternion.Euler(90, 0, 0), Vector3.one), 3));
        }
        return f;
    }

    static void Licht(Transform w, Motorrad rad, Fahrer fahrer)
    {
        Stimmung.Baue(w, Aus, new() { sonne = new(17, 62, 0), farbe = new(1, .80f, .58f), lux = 42000, himmel = 6500, sicht = 900, nebelboden = 0, nebelhoehe = 70, waerme = 6, schatten = 150, belichtung = .35f, hell = new(10.2f, 13.4f) });
        var k = new GameObject("Kamera") { tag = "MainCamera" }; k.transform.SetParent(w); var c = k.AddComponent<Camera>(); c.nearClipPlane = .12f; c.farClipPlane = 4000; k.AddComponent<AudioListener>(); Stimmung.Kamera(k);
        var s = new GameObject("Spiel"); s.transform.SetParent(w); var m = s.AddComponent<Motocross>(); m.rad = rad; m.fahrer = fahrer; m.kamera = c; s.AddComponent<AudioSource>(); m.klang = s.AddComponent<Motorklang>(); m.staub = Teilchen(s.transform, "staub", 600, 0, true); m.brocken = Teilchen(s.transform, "brocken", 900, 1, false);
    }
    static ParticleSystem Teilchen(Transform e, string mat, int max, float schwer, bool wolke)
    {
        var o = new GameObject(mat); o.transform.SetParent(e, false); var p = o.AddComponent<ParticleSystem>(); var m = p.main; m.maxParticles = max; m.simulationSpace = ParticleSystemSimulationSpace.World; m.gravityModifier = schwer; m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f); m.playOnAwake = true; m.loop = true; var em = p.emission; em.enabled = false; var sh = p.shape; sh.enabled = false;
        if (wolke) { var g = p.sizeOverLifetime; g.enabled = true; g.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, .45f, 1, 3.2f)); var c = p.colorOverLifetime; c.enabled = true; var q = new Gradient(); q.SetKeys(new[] { new GradientColorKey(Color.white, 0) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .08f), new GradientAlphaKey(.45f, .4f), new GradientAlphaKey(0, 1) }); c.color = q; var l = p.limitVelocityOverLifetime; l.enabled = true; l.limit = .6f; l.dampen = .09f; }
        var r = o.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = Stoffe.Hol(mat); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.maxParticleSize = 3; return p;
    }

    public static void Bilder() { ShaderUtil.allowAsyncCompilation = false; EditorSceneManager.OpenScene(Szene); EditorSettings.enterPlayModeOptionsEnabled = true; EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload; EditorApplication.EnterPlaymode(); }
    public static void BauenUndProgramm() { Bauen(); Programm(); }
    public static void BauenUndBilder() { Bauen(); Bilder(); }
    /// Unity -batchmode -quit -executeMethod MotocrossBau.Programm → Build/motocross/motocross
    public static void Programm() { var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Szene }, locationPathName = "Build/motocross/motocross", target = BuildTarget.StandaloneLinux64, options = BuildOptions.None }); Debug.Log($"STRASSE Programm: {r.summary.result}, {r.summary.totalSize / 1000000} MB, {r.summary.totalTime.TotalSeconds:0} s"); }
}
