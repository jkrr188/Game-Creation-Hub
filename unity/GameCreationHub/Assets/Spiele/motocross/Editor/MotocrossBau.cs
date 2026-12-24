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
    public const string Spiel = "Assets/Spiele/motocross", Aus = "Assets/Erzeugt/motocross", Szene = Spiel + "/Motocross.unity"; static NetzLager lager; static Strecke T; static Bewuchs plan;
    static Texture2D Tex(string n, bool normal = false, bool linear = false) => Stoffe.Tex($"{Spiel}/Texturen/{n}", normal, linear, klemmen: true);
    public static Mesh Lege(Mesh m) { AssetDatabase.AddObjectToAsset(m, lager); return m; }
    static GameObject Ding(string n, Transform e, Mesh m, string[] mats, Vector3 ort = default) { var o = new GameObject(n); o.transform.SetParent(e, false); o.transform.localPosition = ort; o.AddComponent<MeshFilter>().sharedMesh = m; o.AddComponent<MeshRenderer>().sharedMaterials = mats.Select(Stoffe.Hol).ToArray(); return o; }
    static Transform Leer(string n, Transform e, Vector3 ort = default) { var o = new GameObject(n).transform; o.SetParent(e, false); o.localPosition = ort; return o; }

    [MenuItem("Motocross/Strecke neu bauen")]
    public static void Bauen()
    {
        var uhr = System.Diagnostics.Stopwatch.StartNew(); Directory.CreateDirectory(Aus); Stimmung.Pipeline(); Stoffe.Neustart(Aus, Spiel + "/CC0"); Material(); var szene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        string np = Aus + "/Netze.asset"; AssetDatabase.DeleteAsset(np); lager = ScriptableObject.CreateInstance<NetzLager>(); AssetDatabase.CreateAsset(lager, np); T = new Strecke(); plan = new Bewuchs(T); var welt = new GameObject("Motocross").transform;
        Gelaende(welt); Spur(welt); Rand(welt); Markierung(welt); foreach (var (lm, ls, name) in MotocrossKulisse.Baue(T)) { var m = Lege(lm); m.RecalculateUVDistributionMetrics(); Ding(name, welt, m, ls); }
        int leute = 0, ecken = 0; foreach (var (lm, ls, zahl) in MotocrossKulisse.Leute(T)) { try { MeshUtility.Optimize(lm); MeshLodUtility.GenerateMeshLods(lm, 5); } catch (System.Exception e) { Debug.LogWarning("STRASSE LOD: " + e.Message); } Ding("Zuschauer", welt, Lege(lm), ls); leute += zahl; ecken += lm.vertexCount; } Debug.Log($"NATUR Zuschauer: {leute}, {ecken / 1000}k Ecken");
        var (rad, fahrer) = Fahrzeug(welt); Licht(welt, rad, fahrer); FotoPunkte(welt); AssetDatabase.SaveAssets(); EditorSceneManager.SaveScene(szene, Szene); Debug.Log($"STRASSE Motocross fertig in {uhr.Elapsed.TotalSeconds:0.0} s, Strecke {T.L:0} m, Netze {new FileInfo(np).Length / 1000000} MB");
    }

    static void Material()
    {
        var w = Color.white; var tuch = Stoffe.Bib("innen", "polsterstoff"); void Stoff(string n, string bild) => Stoffe.Lit(n, new Stoffe.Satz { farbe = Tex(bild), normal = Tex("falten_normal.jpg", true) }, 1, w, 0, .22f, n == "trikot" ? .7f : 1, x => { x.SetFloat("_Metallic", 0); });
        Stoff("trikot", "trikot.jpg"); Stoff("aermel", "aermel.jpg"); Stoff("hose", "hose.jpg"); Stoff("oberarm", "oberarm.jpg"); void Dreck(string n, float glatt, float metall = 0, float kachel = 2) => Stoffe.Lit(n, new Stoffe.Satz { farbe = Stoffe.Tex($"{Spiel}/Texturen/schmutz_{n}.jpg"), maske = Stoffe.Tex($"{Spiel}/Texturen/schmutz_maske.png", linear: true) }, kachel, w, 0, glatt, 1, x => { x.SetFloat("_MetallicRemapMin", 0); x.SetFloat("_MetallicRemapMax", metall); }); Stoffe.Glatt("handschuh", "#15171b", .3f); Dreck("stiefel", .55f, 0, 2.2f); Stoffe.Glatt("sohle", "#111214", .25f); Stoffe.Glatt("ocker", "#f0a814", .55f); Stoffe.Glatt("brille", "#1a0d04", .95f, .3f); Stoffe.Glatt("haut", "#0c0c0e", .2f);
        Stoffe.Lit("helm", new Stoffe.Satz { farbe = Tex("helm_farbe.jpg"), normal = Tex("helm_normal.jpg", true), maske = Tex("helm_maske.png", linear: true) }, 1, w, 0, .85f, 1, x => x.SetFloat("_CoatMask", .6f));
        Dreck("schwarzmetall", .55f, .3f); Stoffe.Glatt("chrom", "#b9bbbd", .72f, 1); Stoffe.Glatt("gold", "#c08a2c", .74f, 1); Stoffe.Glatt("kruemmer", "#b98a52", .66f, 1); Stoffe.Glatt("kette", "#2a2a2c", .5f, .8f); Dreck("weiss", .68f); Dreck("gummi", .2f); Stoffe.Glatt("dunkelgrau", "#26282b", .4f); Dreck("plastik", .74f); Dreck("alu", .6f, 1);
        Stoffe.Glatt("pfosten", "#d8d4c8", .35f); Stoffe.Glatt("traverse", "#9a9ea2", .6f, 1); Stoffe.Lit("banner", new Stoffe.Satz { farbe = Tex("banner.jpg") }, 1, w, 0, .3f); MotocrossNatur.Material(); MotocrossKulisse.Material(); Stoffe.Lit("fernwiese", MotocrossNatur.Boden("wiese"), 9, new Color(.66f, .80f, .48f), 0, .3f, 1.2f); Stoffe.Lit("fernwald", new Stoffe.Satz { farbe = Stoffe.Tex(Spiel + "/Texturen/wipfel_farbe.jpg"), normal = Stoffe.Tex(Spiel + "/Texturen/wipfel_normal.jpg", normal: true) }, 64, new Color(.80f, .88f, .74f), 0, .15f, 1, x => x.SetFloat("_Metallic", 0));
        var sp = new[] { Stoffe.Tex(Spiel + "/Texturen/spur_farbe.png"), Stoffe.Tex(Spiel + "/Texturen/spur_normal.jpg", normal: true), Stoffe.Tex(Spiel + "/Texturen/spur_maske.png", linear: true) }; foreach (var t in sp) if (AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(t)) is TextureImporter i && i.wrapModeV != TextureWrapMode.Clamp) { i.wrapModeU = TextureWrapMode.Repeat; i.wrapModeV = TextureWrapMode.Clamp; i.SaveAndReimport(); }
        var rillen = Stoffe.Decal("spur", sp[0], sp[1], LEHM, .5f); rillen.SetTexture("_MaskMap", sp[2]); rillen.SetFloat("_MaskBlendSrc", 0); rillen.SetFloat("_NormalBlendSrc", 0); rillen.SetFloat("_SmoothnessRemapMax", .8f); rillen.SetFloat("_DecalMeshBiasType", 1); rillen.SetFloat("_DecalMeshViewBias", .10f); Stoffe.Fertig(rillen); Stoffe.Lit("banden", new Stoffe.Satz { farbe = Stoffe.Tex(Spiel + "/Texturen/banden.jpg") }, 1, w, 0, .35f);
        Stoffe.Lit("stroh", Stoffe.Bib("gelaende", "sand"), .9f, new Color(1f, .84f, .5f), 0, .2f, 1.6f);
        Teilchen("staub", new Color(.50f, .43f, .36f, .24f), Punkt("wolke", 128, r => Mathf.Pow(Mathf.Clamp01(1 - r), 1.6f))); Stoffe.Lit("brocken", MotocrossNatur.Boden("lehm_locker"), .25f, new Color(.75f, .68f, .62f), 0, .25f);
    }
    static Texture2D Punkt(string n, int g, System.Func<float, float> f) { string p = $"{Aus}/Texturen/{n}.png"; if (!File.Exists(p)) { var t = new Texture2D(g, g, TextureFormat.RGBA32, false); for (int y = 0; y < g; y++) for (int x = 0; x < g; x++) { float r = new Vector2(x + .5f - g / 2f, y + .5f - g / 2f).magnitude / (g / 2f), q = Mathf.PerlinNoise(x * 7f / g + 3, y * 7f / g); t.SetPixel(x, y, new Color(1, 1, 1, f(r + (q - .5f) * .35f * (g > 40 ? 1 : 0)) * (g > 40 ? Mathf.Clamp01((1 - r) * 4) : 1))); } File.WriteAllBytes(p, t.EncodeToPNG()); AssetDatabase.ImportAsset(p); } return Stoffe.Tex(p, klemmen: true, strom: false); }
    static void Teilchen(string n, Color c, Texture2D t) { var x = Stoffe.Neu(n, "HDRP/Lit"); x.SetTexture("_BaseColorMap", t); x.SetColor("_BaseColor", c); x.SetFloat("_Smoothness", .05f); Stoffe.Durchsichtig(x, c.a); x.SetFloat("_DoubleSidedEnable", 1); x.SetFloat("_EnableBlendModePreserveSpecularLighting", 0); x.SetFloat("_SpecularAAScreenSpaceVariance", 0); Stoffe.Fertig(x); }

    static void Gelaende(Transform w)
    {
        int n = Strecke.FELD; float lo = 1e9f, hi = -1e9f; foreach (var h in T.H) { lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h); } lo -= 1; float hoch = hi - lo + 1; string p = Aus + "/Gelaende.asset"; AssetDatabase.DeleteAsset(p); var d = new TerrainData { heightmapResolution = n, alphamapResolution = 1024, baseMapResolution = 1024 }; d.size = new(512, hoch, 512);
        var H = new float[n, n]; for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) H[j, i] = (T.H[j, i] - lo) / hoch; d.SetHeights(0, 0, H); AssetDatabase.CreateAsset(d, p);
        TerrainLayer Schicht(string id, float g, Color ton, float glatt, float nst) { var s = MotocrossNatur.Boden(id); string q = $"{Aus}/{id}.terrainlayer"; AssetDatabase.DeleteAsset(q); var l = new TerrainLayer { diffuseTexture = s.farbe, normalMapTexture = s.normal, maskMapTexture = s.maske, tileSize = new(g, g), normalScale = nst, diffuseRemapMin = Vector4.zero, diffuseRemapMax = ton, maskMapRemapMin = Vector4.zero, maskMapRemapMax = new(0, 1, 1, glatt) }; AssetDatabase.CreateAsset(l, q); return l; }
        d.terrainLayers = new[] { Schicht("wiese", 3.7f, new(.80f, 1f, .60f), .3f, 1.2f), Schicht("lehm_locker", 1.9f, LEHM, .3f, 1.5f), Schicht("lehm_fest", 2.6f, LEHM, .4f, 1.4f), Schicht("waldboden_nadeln", 2.9f, new(.72f, .66f, .56f), .25f, 1.3f) };
        static float Rausch(float x, float z) => Bewuchs.Rausch(x, z, 1); const int A = 1024; var a = new float[A, A, 4]; var wiese = new float[A, A]; for (int j = 0; j < A; j++) for (int i = 0; i < A; i++)
        {
            float X = T.x0 + (i + .5f) * .5f, Z = T.z0 + (j + .5f) * .5f; int c = T.Zelle(X, Z); float e = T.erde[c], q = Rausch(X * .23f, Z * .23f), fein = Rausch(X * .9f, Z * .9f), er = Mathf.Clamp01((e - .5f) * 2.6f + .5f + (q + fein - 1) * .9f), spur = er * Mathf.Clamp01((T.W - 1.2f - T.lat[c]) * .7f + .5f + (q - .5f) * 1.6f), nadel = Mathf.Clamp01((plan.Wald(X, Z) - .5f) * 3 + (fein - .5f) * 1.2f); if (er < .02f) er = spur = 0;
            a[j, i, 2] = spur; a[j, i, 1] = er - spur; wiese[j, i] = a[j, i, 0] = (1 - er) * (1 - nadel); a[j, i, 3] = (1 - er) * nadel;
        }
        d.SetAlphamaps(0, 0, a); MotocrossNatur.Gras(d, T, plan, (x, z) => wiese[Mathf.Clamp((int)((z - T.z0) * 2), 0, A - 1), Mathf.Clamp((int)((x - T.x0) * 2), 0, A - 1)]); var o = Terrain.CreateTerrainGameObject(d); o.name = "Gelände"; o.transform.SetParent(w); o.transform.position = new(T.x0, lo, T.z0); Object.DestroyImmediate(o.GetComponent<TerrainCollider>()); var t = o.GetComponent<Terrain>();
        var m = Stoffe.Neu("gelaende", "HDRP/TerrainLit"); m.SetFloat("_EnableHeightBlend", 1); m.SetFloat("_HeightTransition", .22f); Stoffe.Fertig(m); t.materialTemplate = m; t.heightmapPixelError = 2; t.basemapDistance = 400; t.detailObjectDistance = 58; t.detailObjectDensity = 1; t.drawTreesAndFoliage = true; t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; t.drawInstanced = true; EditorUtility.SetDirty(d);
    }
    static readonly Color LEHM = new(.86f, .74f, .62f);
    /// Spurrillen: Decal-Netz auf der Fahrbahn, u läuft mit der Strecke mit (8 m je Kachel), v quer. Nur fürs Bild
    static void Spur(Transform w)
    {
        const int Q = 24; int n = T.N; float dreh = Mathf.Round(T.L / 8) / n; var v = new Vector3[(n + 1) * (Q + 1)]; var u = new Vector2[v.Length]; var t = new List<int>();
        for (int i = 0; i <= n; i++) for (int k = 0; k <= Q; k++) { float q = (k / (float)Q - .5f) * 2 * T.W, a = i * Mathf.PI * 2 / n; var o = T.pts[i % n]; var p = new Vector3(o.x + Mathf.Cos(o.yaw) * q, 0, o.z - Mathf.Sin(o.yaw) * q); p.y = T.Sicht(p.x, p.z) + .02f; int c = i * (Q + 1) + k; v[c] = p; float zug = .55f * (Bewuchs.Rausch(o.s * .085f, q * .22f + 40, 9) - .5f) + .22f * (Bewuchs.Rausch(o.s * .21f, q * .3f + 90, 9) - .5f), naht = Mathf.Clamp01(Mathf.Min(i, n - i) / 20f); u[c] = new(i * dreh, q / 12 + .5f + (zug * naht * 1.6f + .40f * Mathf.Sin(a * 13) + .25f * Mathf.Sin(a * 31 + 1)) / 12); if (i < n && k < Q) t.AddRange(new[] { c, c + Q + 1, c + 1, c + 1, c + Q + 1, c + Q + 2 }); }
        var m = new Mesh { name = "Spur", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.SetVertices(v); m.SetUVs(0, u); m.SetTriangles(t, 0); m.RecalculateNormals(); if (m.normals.Average(x => x.y) < 0) { t.Reverse(); m.SetTriangles(t, 0); m.RecalculateNormals(); } m.RecalculateTangents(); m.RecalculateUVDistributionMetrics(); var r = Ding("Spur", w, Lege(m), new[] { "spur" }).GetComponent<MeshRenderer>(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
    /// Hügelland um das Gelände herum bis 1,8 km: innen Wiese unter echten Bäumen, dahinter Wald als Wipfelfläche
    static void Rand(Transform w)
    {
        const int n = Bewuchs.RAND; const float g = Bewuchs.RASTER; var v = new Vector3[n * n]; var u = new Vector2[n * n]; var wald = new float[n * n]; List<int> t = new(), f = new(); float cx = T.x0 + 256, cz = T.z0 + 256;
        for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) { float x = cx + (i - n / 2) * g, z = cz + (j - n / 2) * g, r = Mathf.Max(Mathf.Abs(x - cx), Mathf.Abs(z - cz)) - 256; int c = j * n + i; wald[c] = r < 60 ? 0 : plan.Wald(x, z); v[c] = new(x, Bewuchs.RandEcke(T, i, j) + Mathf.Clamp01((wald[c] - .3f) * 3) * 11 * Mathf.Clamp01((r - Bewuchs.AUSSEN + 40) / 60), z); u[c] = new(x, z); }
        for (int j = 0; j < n - 1; j++) for (int i = 0; i < n - 1; i++) { int a = j * n + i; var m = (v[a] + v[a + n + 1]) / 2; if (Mathf.Max(Mathf.Abs(m.x - cx), Mathf.Abs(m.z - cz)) < 225) continue; foreach (var d in new[] { new[] { a, a + n, a + 1 }, new[] { a + 1, a + n, a + n + 1 } }) (d.Average(k => wald[k]) > .42f || Mathf.Max(Mathf.Abs(m.x - cx), Mathf.Abs(m.z - cz)) > 256 + Bewuchs.AUSSEN + 30 ? f : t).AddRange(d); }
        var q = new Mesh { name = "Hügelland", subMeshCount = 2 }; q.SetVertices(v); q.SetUVs(0, u); q.SetTriangles(t, 0); q.SetTriangles(f, 1); q.RecalculateNormals(); q.RecalculateTangents(); q.RecalculateUVDistributionMetrics(); Ding("Hügelland", w, Lege(q), new[] { "fernwiese", "fernwald" }).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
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
        // Reifenstapel innen in den Kurven, halb versetzt
        var re = MotocrossNatur.Reifen(); var ci = new List<CombineInstance>(); letzte = -9; float dick = Mathf.Min(re.bounds.size.x, Mathf.Min(re.bounds.size.y, re.bounds.size.z)); var liegt = re.bounds.size.y <= dick * 1.01f ? Quaternion.identity : re.bounds.size.z <= dick * 1.01f ? Quaternion.Euler(90, 0, 0) : Quaternion.Euler(0, 0, 90); var mitte = Matrix4x4.Translate(-re.bounds.center);
        for (int i = 0; i < T.N; i++) { var pt = T.pts[i]; if (Mathf.Abs(pt.k) < .03f || pt.s - letzte < 1.5f) continue; letzte = pt.s; var p = T.Ort(pt.s, Mathf.Sign(pt.k) * (T.W + 2.4f), out _); if (T.lat[T.Zelle(p.x, p.z)] < T.W + 1.9f) continue; int hoch = 2 + z.I(0, 2); for (int k = 0; k < hoch; k++) ci.Add(new CombineInstance { mesh = re, transform = Matrix4x4.TRS(p + new Vector3(z.Z(-.05f, .05f), dick * (k + .35f), z.Z(-.05f, .05f)), Quaternion.Euler(z.Z(-3, 3), z.Z(0, 360), z.Z(-3, 3)) * liegt, Vector3.one) * mitte }); }
        if (ci.Count > 0) { var rm = new Mesh { name = "Reifenstapel", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; rm.CombineMeshes(ci.ToArray(), true, true); rm.RecalculateUVDistributionMetrics(); try { MeshLodUtility.GenerateMeshLods(rm, 4); } catch (System.Exception e) { Debug.LogWarning("STRASSE LOD: " + e.Message); } Ding("Reifenstapel", w, Lege(rm), new[] { "altreifen" }); }
        // Werbebanden außen an den Geraden, 3 × 0,8 m; vier Motive untereinander im Bild
        var P = new Netz(); int motiv = 0; for (float s = 4; s < T.L - 4; s += 3.15f) { var pt = T.pts[Mathf.Clamp((int)(s / T.L * T.N), 0, T.N - 1)]; if (Mathf.Abs(pt.k) > .001f || (int)(s / 32) % 2 == 1) continue; if ((int)(s / 3.15f) % 5 == 0) motiv = z.I(0, 4); var p = T.Ort(s, T.W + 3.4f, out float yaw); if (T.lat[T.Zelle(p.x, p.z)] < T.W + 3 || Mathf.Abs(T.Sicht(p.x + 1, p.z) - T.Sicht(p.x - 1, p.z)) + Mathf.Abs(T.Sicht(p.x, p.z + 1) - T.Sicht(p.x, p.z - 1)) > .8f) continue;
            P.Push(p, yaw * Mathf.Rad2Deg + 90 + z.Z(-1.5f, 1.5f)); var uv = new Rect(0, 1 - (motiv + 1) * .25f, 1, .25f); P.Flaeche("banden", new(1.5f, .12f, .03f), new(1.5f, .92f, .03f), new(-1.5f, .92f, .03f), new(-1.5f, .12f, .03f), Vector3.forward, uv); P.Flaeche("banden", new(-1.5f, .12f, -.03f), new(-1.5f, .92f, -.03f), new(1.5f, .92f, -.03f), new(1.5f, .12f, -.03f), Vector3.back, uv); foreach (float x in new[] { -1.45f, 1.45f }) P.Rohr("traverse", new(x, -.35f, 0), new(x, .98f, 0), .024f); P.Pop(); }
        if (P.Ecken > 0) { var pm = Lege(P.AlsMesh("Banden", out var ps)); pm.RecalculateUVDistributionMetrics(); Ding("Banden", w, pm, ps); }
        // Startbogen
        var N = new Netz(); var sp = T.Ort(T.Start + 4, 0, out float sy); N.Push(new Vector3(sp.x, sp.y, sp.z), sy * Mathf.Rad2Deg); float br = T.W + 1.4f; foreach (int q in new[] { -1, 1 }) foreach (float dx in new[] { -.18f, .18f }) foreach (float dz in new[] { -.18f, .18f }) N.Rohr("traverse", new(q * br + dx, -.5f, dz), new(q * br + dx, 6.2f, dz), .03f);
        foreach (int q in new[] { -1, 1 }) for (float y = 0; y < 6; y += .5f) { N.Rohr("traverse", new(q * br - .18f, y, -.18f), new(q * br + .18f, y + .5f, -.18f), .014f); N.Rohr("traverse", new(q * br - .18f, y, .18f), new(q * br + .18f, y + .5f, .18f), .014f); N.Rohr("traverse", new(q * br - .18f, y, -.18f), new(q * br - .18f, y + .5f, .18f), .014f); }
        foreach (float y in new[] { 4.6f, 6.1f }) foreach (float dz in new[] { -.18f, .18f }) N.Rohr("traverse", new(-br, y, dz), new(br, y, dz), .03f); foreach (int q in new[] { -1, 1 }) N.Flaeche("banner", new(br * -q * -1, 4.65f, q * .22f), new(br * -q * -1, 6.05f, q * .22f), new(br * -q, 6.05f, q * .22f), new(br * -q, 4.65f, q * .22f), new(0, 0, q), new Rect(0, 0, 1, 1)); N.Pop();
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
            g.oben = Teil("Oberarm" + l, o, new Form().Loft("oberarm", new[] { R(-.01f, .064f, .068f), R(.05f, .066f, .068f), R(.11f, .057f, .060f), R(.17f, .058f, .058f), R(.22f, .049f, .052f), R(.27f, .053f, .054f), R(.30f, .048f, .050f) }, 28, 4)); g.unten = Teil("Unterarm" + l, o, new Form().Loft("aermel", new[] { R(-.01f, .048f, .050f), R(.03f, .053f, .053f), R(.07f, .048f, .050f), R(.12f, .047f, .047f), R(.17f, .040f, .042f), R(.205f, .041f, .042f), R(.24f, .033f, .035f), R(.262f, .035f, .037f), R(.275f, .031f, .033f) }, 28, 4));
            var fa = new Form().Kasten("handschuh", new(0, .032f, -.036f), new(.092f, .036f, .088f), Quaternion.Euler(4, 0, 0), 3).Kugel("handschuh", new(0, .026f, -.082f), new(.036f, .032f, .036f)).Kasten("ocker", new(0, .052f, -.036f), new(.062f, .010f, .05f), Quaternion.Euler(4, 0, 0), 3); for (int i = 0; i < 4; i++) { float x = (i - 1.5f) * .022f; fa.Schlauch("handschuh", .0118f, new(x, .036f, .004f), new(x, .026f, .030f), new(x, .002f, .036f), new(x, -.022f, .024f), new(x, -.028f, .002f)); } fa.Schlauch("handschuh", .0125f, new(-s * .036f, .018f, -.05f), new(-s * .054f, -.008f, -.032f), new(-s * .056f, -.028f, -.006f), new(-s * .050f, -.022f, .02f)); g.ende = Teil("Hand" + l, o, fa);
            var b = f.beine[k] = new Fahrer.Glied { s = s, a = .435f, b = .40f };
            b.oben = Teil("Oberschenkel" + l, o, new Form().Loft("hose", new[] { R(-.03f, .090f, .095f), R(.06f, .096f, .102f), R(.18f, .088f, .094f), R(.31f, .072f, .078f), R(.42f, .064f, .070f) }, 24, 3)); b.unten = Teil("Unterschenkel" + l, o, new Form().Loft("hose", new[] { R(-.02f, .064f, .070f), R(.05f, .066f, .072f), R(.12f, .068f, .074f, -.004f) }, 22, 3).Kugel("sohle", new(0, .0f, .035f), new(.058f, .085f, .05f)).Loft("stiefel", new[] { R(.09f, .070f, .078f, -.006f), R(.17f, .072f, .082f, -.010f), R(.28f, .058f, .066f, -.004f), R(.36f, .052f, .060f, .0f), R(.40f, .052f, .062f, .0f) }, 24, 3, null, 2.6f).Kasten("ocker", new(0, .20f, .066f), new(.075f, .17f, .025f), Quaternion.Euler(-3, 0, 0), 3).Kasten("sohle", new(s * .066f, .19f, 0), new(.014f, .022f, .06f)).Kasten("sohle", new(s * .06f, .28f, 0), new(.014f, .022f, .06f)));
            b.ende = Teil("Stiefel" + l, o, new Form().Loft("stiefel", new[] { R(-.085f, .044f, .044f), R(-.04f, .050f, .050f, .006f), R(.05f, .048f, .046f, .0f), R(.13f, .050f, .038f, -.012f), R(.185f, .040f, .028f, -.02f) }, 22, 3, Matrix4x4.TRS(new(0, -.012f, 0), Quaternion.Euler(90, 0, 0), new(1, 1, -1)), 2.7f).Loft("sohle", new[] { R(-.09f, .046f, .012f), R(.02f, .050f, .012f), R(.12f, .052f, .012f), R(.19f, .040f, .012f) }, 18, 3, Matrix4x4.TRS(new(0, -.058f, 0), Quaternion.Euler(90, 0, 0), Vector3.one), 3));
        }
        return f;
    }

    static void Licht(Transform w, Motorrad rad, Fahrer fahrer)
    {
        // Dieses Abendlicht gefällt j ausdrücklich (24.12.2026): nicht umbauen, höchstens Kleinigkeiten
        Stimmung.Baue(w, Aus, new() { sonne = new(17, 62, 0), farbe = new(1, .80f, .58f), lux = 42000, himmel = 6500, sicht = 900, nebelboden = 0, nebelhoehe = 70, waerme = 6, schatten = 150, belichtung = .35f, hell = new(10.2f, 13.4f) });
        var k = new GameObject("Kamera") { tag = "MainCamera" }; k.transform.SetParent(w); var c = k.AddComponent<Camera>(); c.nearClipPlane = .12f; c.farClipPlane = 4000; k.AddComponent<AudioListener>(); Stimmung.Kamera(k);
        var s = new GameObject("Spiel"); s.transform.SetParent(w); var m = s.AddComponent<Motocross>(); m.rad = rad; m.fahrer = fahrer; m.kamera = c; m.natur = new GameObject("Natur").AddComponent<Natur>(); m.natur.transform.SetParent(w); MotocrossNatur.Vorlagen(m.natur); s.AddComponent<AudioSource>(); m.klang = s.AddComponent<Motorklang>(); m.staub = Teilchen(s.transform, "staub", 600, 0, true); m.brocken = Teilchen(s.transform, "brocken", 900, 1, false);
    }
    /// Bilder für die Prüfung im Hub: Ort und Ziel als Meter entlang der Strecke, quer und über dem Boden
    static void FotoPunkte(Transform w)
    {
        var g = Leer("Foto-Punkte", w); float Bei(string n) => T.teile.Find(f => f.name == n).s; Vector3 Ort(float s, float quer, float hoch) { var p = T.Ort(Mathf.Repeat(s, T.L), quer, out _); return new(p.x, T.Sicht(p.x, p.z) + hoch, p.z); }
        void P(string titel, Vector3 von, Vector3 auf, float winkel) { var o = Leer(titel, g, von); o.rotation = Quaternion.LookRotation(auf - von); var f = o.gameObject.AddComponent<Basis.Hub.FotoPunkt>(); f.titel = titel; f.blickwinkel = winkel; }
        P("Start", Ort(T.Start - 12, -3, 1.8f), Ort(T.Start + 30, 1, 2.2f), 58); P("Sprung", Ort(Bei("Whip-Table") - 6, 10, 2.2f), Ort(Bei("Whip-Table") + 22, 0, 3), 60); P("Waldschneise", Ort(Bei("Waldsprung") - 14, 3, 1.7f), Ort(Bei("Waldsprung") + 40, -2, 4), 60); P("Fahrerlager", Ort(T.Start - 26, 4, 3.2f), Ort(T.Start + 18, -14, 1.5f), 62); P("Überblick", Ort(Bei("Holeshot"), -14, 26), Ort(Bei("Rhythmus 2"), 0, 0), 60);
    }
    static ParticleSystem Teilchen(Transform e, string mat, int max, float schwer, bool wolke)
    {
        var o = new GameObject(mat); o.transform.SetParent(e, false); var p = o.AddComponent<ParticleSystem>(); var m = p.main; m.maxParticles = max; m.simulationSpace = ParticleSystemSimulationSpace.World; m.gravityModifier = schwer; m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f); m.playOnAwake = true; m.loop = true; var em = p.emission; em.enabled = false; var sh = p.shape; sh.enabled = false;
        if (wolke) { var g = p.sizeOverLifetime; g.enabled = true; g.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, .45f, 1, 3.2f)); var c = p.colorOverLifetime; c.enabled = true; var q = new Gradient(); q.SetKeys(new[] { new GradientColorKey(Color.white, 0) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .08f), new GradientAlphaKey(.45f, .4f), new GradientAlphaKey(0, 1) }); c.color = q; var l = p.limitVelocityOverLifetime; l.enabled = true; l.limit = .6f; l.dampen = .09f; }
        var r = o.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = Stoffe.Hol(mat); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.maxParticleSize = 3;
        if (!wolke) { r.renderMode = ParticleSystemRenderMode.Mesh; var k = new Zufall(8); r.SetMeshes(Enumerable.Range(0, 3).Select(i => { var q = new Form().Kugel("brocken", Vector3.zero, new(.5f, .36f, .42f), null, 10).AlsMesh("Erdbrocken " + i, out _); q.vertices = q.vertices.Select(e => e * (.62f + .75f * Mathf.PerlinNoise(e.x * 3.1f + i * 7 + 9, e.y * 3.1f + e.z * 2.3f + 5))).ToArray(); q.RecalculateNormals(); return Lege(q); }).ToArray()); r.enableGPUInstancing = false; r.alignment = ParticleSystemRenderSpace.World; m.startRotation3D = true; var d = p.rotationOverLifetime; d.enabled = true; d.separateAxes = true; d.x = d.y = d.z = new ParticleSystem.MinMaxCurve(-9, 9); }
        return p;
    }

    public static void Bilder() { ShaderUtil.allowAsyncCompilation = false; EditorSceneManager.OpenScene(Szene); EditorSettings.enterPlayModeOptionsEnabled = true; EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload; EditorApplication.EnterPlaymode(); }
    public static void BauenUndProgramm() { Bauen(); Programm(); }
    public static void BauenUndBilder() { Bauen(); Bilder(); }
    /// Unity -batchmode -quit -executeMethod MotocrossBau.Programm → Build/motocross/motocross
    public static void Programm() { var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Szene }, locationPathName = "Build/motocross/motocross", target = BuildTarget.StandaloneLinux64, options = BuildOptions.None }); Debug.Log($"STRASSE Programm: {r.summary.result}, {r.summary.totalSize / 1000000} MB, {r.summary.totalTime.TotalSeconds:0} s"); }
}
