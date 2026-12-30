using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using Basis.Hub.Editor;

/// Baut die Motocross-Szenen komplett neu, je Strecke eine (Strecken.Szenen, mit -strecke <id> nur diese): Gelände aus Strecke.cs, Motorrad (CC-BY), Fahrer, Licht aus der gemeinsamen Stimmung
public static class MotocrossBau
{
    public const string Spiel = "Assets/Spiele/motocross";
    /// Erzeugtes liegt je Strecke in einem eigenen Ordner, damit sich die Szenen nichts gegenseitig überschreiben. Die Waldheide behält ihren
    public static string Aus => "Assets/Erzeugt/motocross" + (Heide ? "" : "-" + Strecken.Aktiv);
    static bool Heide => Strecken.Aktiv == "heide"; static bool Park => Strecken.Aktiv == "freeride";
    static NetzLager lager; static Strecke T; static Bewuchs plan;
    static Texture2D Tex(string n, bool normal = false, bool linear = false) => Stoffe.Tex($"{Spiel}/Texturen/{n}", normal, linear, klemmen: true);
    public static Mesh Lege(Mesh m) { if (!AssetDatabase.Contains(m)) AssetDatabase.AddObjectToAsset(m, lager); return m; }
    public static GameObject Ding(string n, Transform e, Mesh m, string[] mats, Vector3 ort = default) { var o = new GameObject(n); o.transform.SetParent(e, false); o.transform.localPosition = ort; o.AddComponent<MeshFilter>().sharedMesh = m; o.AddComponent<MeshRenderer>().sharedMaterials = mats.Select(Stoffe.Hol).ToArray(); return o; }
    public static Transform Leer(string n, Transform e, Vector3 ort = default) { var o = new GameObject(n).transform; o.SetParent(e, false); o.localPosition = ort; return o; }

    /// Legt den Ordner an. Nur ein neuer Ordner muss der AssetDatabase gemeldet werden: Ein Refresh durchsucht jedes Mal das ganze Projekt, und Stoffe.Neustart hat das zu Beginn schon getan
    public static void Ordner(string pfad) { if (AssetDatabase.IsValidFolder(pfad)) return; Directory.CreateDirectory(pfad); AssetDatabase.Refresh(); }

    /// Wert hinter einem Schalter der Kommandozeile, null wenn er fehlt
    static string Arg(string name) { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
    /// -strecke <id>: nur diese, sonst was der Hub mit -hubSzenen nennt, sonst alle. Welche Datei zu welcher Strecke gehört, steht in spiel.json
    static StreckenInfo[] Gewaehlt()
    {
        string id = Arg("-strecke"); if (id == null) return Strecken.Szenen.Where(x => HubSzenenBau.Gewaehlt(x.id)).ToArray(); var s = Strecken.Szenen.Where(x => x.id == id).ToArray();
        return s.Length > 0 ? s : throw new System.ArgumentException($"Strecke „{id}“ gibt es nicht, nur {string.Join(", ", Strecken.Szenen.Select(x => x.id))}");
    }

    [MenuItem("Motocross/Alle Strecken neu bauen")]
    public static void Bauen() => Bauen(Gewaehlt());
    [MenuItem("Motocross/Nur Freeride neu bauen")]
    public static void BauenPark() => Bauen(new[] { Strecken.Park });
    static void Bauen(StreckenInfo[] welche)
    {
        var fehler = new List<string>(); foreach (var s in welche)
        {
            Strecken.Aktiv = s.id; var fehlt = MotocrossOrt.Fehlt(s.id);
            if (fehlt.Length > 0) { Debug.LogError($"STRASSE {s.name} nicht gebaut, aus dem Repertoire fehlt {string.Join(", ", fehlt)}. Laden: node tools/unity/repertoire.mjs laden --spiel motocross"); continue; }
            try { BaueStrecke(s); } catch (System.Exception e) { Debug.LogException(e); fehler.Add($"{s.name}: {e.Message}"); } finally { WarteAufMessung(); }
        }
        Strecken.Aktiv = "heide"; HubSzenenBau.Beende(); if (File.Exists(Strecken.Alle[0].szene) && Arg("-strecke") == null) EditorSceneManager.OpenScene(Strecken.Alle[0].szene);
        if (fehler.Count > 0) throw new System.InvalidOperationException("Motocross: " + string.Join(" · ", fehler));
    }
    static void BaueStrecke(StreckenInfo info)
    {
        var uhr = System.Diagnostics.Stopwatch.StartNew(); Directory.CreateDirectory(Aus); Stimmung.Pipeline(); Stoffe.Neustart(Aus, Spiel + "/CC0"); HubSzenenBau.Beginne("motocross"); Material(); var szene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        string np = Aus + "/Netze.asset"; AssetDatabase.DeleteAsset(np); lager = ScriptableObject.CreateInstance<NetzLager>(); AssetDatabase.CreateAsset(lager, np); T = new Strecke(); plan = Bewuchs.Von(T); var welt = new GameObject("Motocross").transform;
        Gelaende(welt); Spur(welt); Rand(welt); Markierung(welt); foreach (var (lm, ls, name) in MotocrossKulisse.Baue(T)) { var m = Lege(lm); m.RecalculateUVDistributionMetrics(); Ding(name, welt, m, ls); }
        MotocrossEnduro.Bauen(welt, T); if (!Park) Nachmessen(); var (rad, fahrer) = Fahrzeug(welt); if (info.id != "wald") MotocrossFerne.Bauen(welt, T, Aus, Lege); // Im Waldkessel ist nach 200 m nur noch Dunst
        MotocrossFuhrpark.Probe(T, plan); if (Park) MotocrossPark.Probe(T, plan); else { MotocrossZuschauer.Bauen(welt, T, plan, Aus, rad.transform, Lege); if (!Heide) MotocrossOrt.Bauen(welt, T, plan); } Licht(welt, rad, fahrer); FotoPunkte(welt); MotocrossKosten.Schreibe(welt, T, plan);
        HubSzenenBau.Beende(); // räumt die Muster der Pflanzen aus der Szene, die Vorlagen sind da schon gespeichert
        AssetDatabase.SaveAssets(); EditorSceneManager.SaveScene(szene, info.szene); Debug.Log($"STRASSE Motocross {info.name} fertig in {uhr.Elapsed.TotalSeconds:0.0} s, Strecke {T.L:0} m, Netze {new FileInfo(np).Length / 1000000} MB");
    }

    /// Eine Runde schließt sich immer, sie kann sich aber selbst zu nahe kommen. Das Ergebnis samt Fahrtest steht in Library/Hub/strecke-<id>.txt
    static void Nachmessen()
    {
        float eng = 999; int a = 0, b = 0; for (int i = 0; i < T.N; i += 6) for (int j = i + 6; j < T.N; j += 6) { float ds = (j - i) * T.L / T.N; ds = Mathf.Min(ds, T.L - ds); if (ds < 60) continue; float dx = T.pts[i].x - T.pts[j].x, dz = T.pts[i].z - T.pts[j].z, d = Mathf.Sqrt(dx * dx + dz * dz); if (d < eng) { eng = d; a = i; b = j; } }
        string o = $"{T.id}: {T.L:0} m, {T.pts.Max(p => p.x) - T.pts.Min(p => p.x):0} × {T.pts.Max(p => p.z) - T.pts.Min(p => p.z):0} m, engste Stelle {eng:0.0} m bei {T.pts[a].s:0} und {T.pts[b].s:0}\n"; if (eng < T.W * 2 + 6) Debug.LogError("STRASSE Strecke kommt sich zu nahe: " + o);
        foreach (var g in T.plan) o += $"{g.art} ab {g.von:0} m: {(g.art == 'G' ? $"{g.a:0} m" : $"{g.a:0}° Radius {g.r:0}")} von ({T.pts[T.Index(g.von)].x:0}, {T.pts[T.Index(g.von)].z:0}) {string.Join(", ", g.teile.Select(f => $"{f.name} {f.s:0}–{f.ende:0} ({f.v0 * 3.6f:0} km/h)"))}\n";
        Directory.CreateDirectory("Library/Hub"); string datei = $"Library/Hub/strecke-{T.id}.txt"; messung = System.Threading.Tasks.Task.Run(() => File.WriteAllText(datei, o + Fahrtest.Lauf(new MotorradWerte(), 4)));
    }
    /// Der Fahrtest rechnet neben dem Bauen her. Vor der nächsten Szene muss er fertig sein: Er liest Strecken.Aktiv
    static System.Threading.Tasks.Task messung;
    static void WarteAufMessung() { var m = messung; messung = null; try { m?.Wait(); } catch (System.AggregateException e) { Debug.LogWarning("STRASSE Fahrtest: " + e.InnerException); } }

    static void Material()
    {
        var w = Color.white; var tuch = Stoffe.Bib("innen", "polsterstoff"); void Stoff(string n, string bild) => Stoffe.Lit(n, new Stoffe.Satz { farbe = Tex(bild), normal = Tex("falten_normal.jpg", true) }, 1, w, 0, .22f, n == "trikot" ? .7f : 1, x => { x.SetFloat("_Metallic", 0); });
        Stoff("trikot", "trikot.jpg"); Stoff("aermel", "aermel.jpg"); Stoff("hose", "hose.jpg"); Stoff("oberarm", "oberarm.jpg"); void Dreck(string n, float glatt, float metall = 0, float kachel = 2) => Stoffe.Lit(n, new Stoffe.Satz { farbe = Stoffe.Tex($"{Spiel}/Texturen/schmutz_{n}.jpg"), maske = Stoffe.Tex($"{Spiel}/Texturen/schmutz_maske.png", linear: true) }, kachel, w, 0, glatt, 1, x => { x.SetFloat("_MetallicRemapMin", 0); x.SetFloat("_MetallicRemapMax", metall); }); Stoffe.Glatt("handschuh", "#15171b", .3f); Dreck("stiefel", .55f, 0, 2.2f); Stoffe.Glatt("sohle", "#111214", .25f); Stoffe.Glatt("ocker", "#f0a814", .55f); Stoffe.Glatt("brille", "#1a0d04", .95f, .3f); Stoffe.Glatt("haut", "#0c0c0e", .2f);
        Stoffe.Lit("helm", new Stoffe.Satz { farbe = Tex("helm_farbe.jpg"), normal = Tex("helm_normal.jpg", true), maske = Tex("helm_maske.png", linear: true) }, 1, w, 0, .85f, 1, x => x.SetFloat("_CoatMask", .6f));
        Dreck("schwarzmetall", .55f, .3f); Stoffe.Glatt("chrom", "#b9bbbd", .72f, 1); Stoffe.Glatt("gold", "#c08a2c", .74f, 1); Stoffe.Glatt("kruemmer", "#b98a52", .66f, 1); Stoffe.Glatt("kette", "#2a2a2c", .5f, .8f); Dreck("weiss", .68f); Dreck("gummi", .2f); Stoffe.Glatt("dunkelgrau", "#26282b", .4f); Dreck("plastik", .74f); Dreck("alu", .6f, 1);
        Stoffe.Glatt("pfosten", "#d8d4c8", .35f); Stoffe.Glatt("traverse", "#9a9ea2", .6f, 1); Stoffe.Lit("banner", new Stoffe.Satz { farbe = Tex("banner.jpg") }, 1, w, 0, .3f); MotocrossNatur.Material(); MotocrossKulisse.Material(); if (Heide) { Stoffe.Lit("fernwiese", MotocrossNatur.Boden("wiese"), 9, new Color(.66f, .80f, .48f), 0, .3f, 1.2f); Stoffe.Lit("fernwald", new Stoffe.Satz { farbe = Stoffe.Tex(Spiel + "/Texturen/wipfel_farbe.jpg"), normal = Stoffe.Tex(Spiel + "/Texturen/wipfel_normal.jpg", normal: true) }, 64, new Color(.80f, .88f, .74f), 0, .15f, 1, x => x.SetFloat("_Metallic", 0)); } else MotocrossOrt.Fernstoffe();
        var sp = new[] { Stoffe.Tex(Spiel + "/Texturen/spur_farbe.png"), Stoffe.Tex(Spiel + "/Texturen/spur_normal.jpg", normal: true), Stoffe.Tex(Spiel + "/Texturen/spur_maske.png", linear: true) }; foreach (var t in sp) if (AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(t)) is TextureImporter i && i.wrapModeV != TextureWrapMode.Clamp) { i.wrapModeU = TextureWrapMode.Repeat; i.wrapModeV = TextureWrapMode.Clamp; i.SaveAndReimport(); }
        var rillen = Stoffe.Decal("spur", sp[0], sp[1], Heide ? LEHM : MotocrossOrt.Spurton, .5f); rillen.SetTexture("_MaskMap", sp[2]); rillen.SetFloat("_MaskBlendSrc", 0); rillen.SetFloat("_NormalBlendSrc", 0); rillen.SetFloat("_SmoothnessRemapMax", Heide ? .8f : MotocrossOrt.Spurglanz); rillen.SetFloat("_DecalMeshBiasType", 1); rillen.SetFloat("_DecalMeshViewBias", .10f); Stoffe.Fertig(rillen); Stoffe.Lit("banden", new Stoffe.Satz { farbe = Stoffe.Tex(Spiel + "/Texturen/banden.jpg") }, 1, w, 0, .35f);
        Stoffe.Lit("stroh", Stoffe.Bib("gelaende", "sand"), .9f, new Color(1f, .84f, .5f), 0, .2f, 1.6f);
        Teilchen("staub", new Color(.50f, .43f, .36f, .24f), Punkt("wolke", 128, r => Mathf.Pow(Mathf.Clamp01(1 - r), 1.6f))); Stoffe.Lit("brocken", MotocrossNatur.Boden("lehm_locker"), .25f, Heide ? new Color(.75f, .68f, .62f) : MotocrossOrt.Brocken, 0, .25f);
    }
    static Texture2D Punkt(string n, int g, System.Func<float, float> f) { string p = $"{Aus}/Texturen/{n}.png"; if (!File.Exists(p)) { var t = new Texture2D(g, g, TextureFormat.RGBA32, false); for (int y = 0; y < g; y++) for (int x = 0; x < g; x++) { float r = new Vector2(x + .5f - g / 2f, y + .5f - g / 2f).magnitude / (g / 2f), q = Mathf.PerlinNoise(x * 7f / g + 3, y * 7f / g); t.SetPixel(x, y, new Color(1, 1, 1, f(r + (q - .5f) * .35f * (g > 40 ? 1 : 0)) * (g > 40 ? Mathf.Clamp01((1 - r) * 4) : 1))); } File.WriteAllBytes(p, t.EncodeToPNG()); AssetDatabase.ImportAsset(p); } return Stoffe.Tex(p, klemmen: true, strom: false); }
    public static void Teilchen(string n, Color c, Texture2D t) { var x = Stoffe.Neu(n, "HDRP/Lit"); x.SetTexture("_BaseColorMap", t); x.SetColor("_BaseColor", c); x.SetFloat("_Smoothness", .05f); Stoffe.Durchsichtig(x, c.a); x.SetFloat("_DoubleSidedEnable", 1); x.SetFloat("_EnableBlendModePreserveSpecularLighting", 0); x.SetFloat("_SpecularAAScreenSpaceVariance", 0); Stoffe.Fertig(x); }

    static void Gelaende(Transform w)
    {
        int n = T.feld, A = T.frei ? 2048 : 1024; float lo = 1e9f, hi = -1e9f; foreach (var h in T.H) { lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h); } lo -= 1; float hoch = hi - lo + 1; string p = Aus + "/Gelaende.asset"; AssetDatabase.DeleteAsset(p); var d = new TerrainData { heightmapResolution = n, alphamapResolution = A, baseMapResolution = A }; d.size = new(T.weit, hoch, T.weit);
        var H = new float[n, n]; for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) H[j, i] = (T.H[j, i] - lo) / hoch; d.SetHeights(0, 0, H); AssetDatabase.CreateAsset(d, p);
        TerrainLayer Schicht(string id, float g, Color ton, float glatt, float nst, Stoffe.Satz? eigen = null, float nass = 0) { var s = eigen ?? MotocrossNatur.Boden(id); string q = $"{Aus}/{id}.terrainlayer"; AssetDatabase.DeleteAsset(q); var l = new TerrainLayer { diffuseTexture = s.farbe, normalMapTexture = s.normal, maskMapTexture = s.maske, tileSize = new(g, g), normalScale = nst, diffuseRemapMin = Vector4.zero, diffuseRemapMax = ton, maskMapRemapMin = new(0, 0, 0, nass), maskMapRemapMax = new(0, 1, 1, glatt) }; AssetDatabase.CreateAsset(l, q); return l; }
        d.terrainLayers = !Heide ? MotocrossOrt.Boden().Select(b => Schicht(b.name, b.kachel, b.ton, b.glatt, b.relief, b.satz, b.nass)).ToArray() : new[] { Schicht("wiese", 3.7f, new(.80f, 1f, .60f), .3f, 1.2f), Schicht("lehm_locker", 1.9f, LEHM, .3f, 1.5f), Schicht("lehm_fest", 2.6f, LEHM, .4f, 1.4f), Schicht("waldboden_nadeln", 2.9f, new(.72f, .66f, .56f), .25f, 1.3f) };
        static float Rausch(float x, float z) => Bewuchs.Rausch(x, z, 1); bool grube = Strecken.Aktiv == "grube", wald = Strecken.Aktiv == "wald"; var a = new float[A, A, 4]; var wiese = new float[A, A]; var wege = Kulissenplan.Wege(plan.stuecke); System.Threading.Tasks.Parallel.For(0, A, j => { for (int i = 0; i < A; i++) // reine Rechnung, jede Reihe für sich
        {
            float X = T.x0 + (i + .5f) * .5f, Z = T.z0 + (j + .5f) * .5f; int c = T.Zelle(X, Z); float e = T.erde[c], q = Rausch(X * .23f, Z * .23f), fein = Rausch(X * .9f, Z * .9f), er = Mathf.Clamp01((e - .5f) * 2.6f + .5f + (q + fein - 1) * .9f), spur = er * Mathf.Clamp01((T.W - 1.2f - T.lat[c]) * .7f + .5f + (q - .5f) * 1.6f), weg = grube ? (1 - er) * .85f * Kulissenplan.Arbeitsflaeche(wege, X, Z) : 0, nadel = Heide || Park ? Mathf.Clamp01((plan.Wald(X, Z) - .5f) * 3 + (fein - .5f) * 1.2f) : MotocrossOrt.Zweiter(T, X, Z, fein); if (er < .02f) er = spur = 0; if (Park) nadel = Mathf.Max(nadel, .55f * Mathf.Clamp01((Rausch(X * .021f + 30, Z * .021f) * .65f + Rausch(X * .083f, Z * .083f + 9) * .35f - .52f) * 6 + (fein - .5f) * 1.2f)); // trockene Flecken, sonst sähe die Wiese aus wie ein Golfplatz
            a[j, i, 2] = spur; a[j, i, 1] = er - spur + weg; wiese[j, i] = a[j, i, 0] = (1 - er - weg) * (1 - nadel); a[j, i, 3] = (1 - er - weg) * nadel; if (wald) wiese[j, i] = (1 - er) * (.30f + .70f * nadel); // Gras steht im Wald vor allem auf dem Moos
        } });
        d.SetAlphamaps(0, 0, a); if (Heide || wald || Park) MotocrossNatur.Gras(d, T, plan, (x, z) => wiese[Mathf.Clamp((int)((z - T.z0) * 2), 0, A - 1), Mathf.Clamp((int)((x - T.x0) * 2), 0, A - 1)]); var o = Terrain.CreateTerrainGameObject(d); o.name = "Gelände"; o.transform.SetParent(w); o.transform.position = new(T.x0, lo, T.z0); Object.DestroyImmediate(o.GetComponent<TerrainCollider>()); var t = o.GetComponent<Terrain>();
        var m = Stoffe.Neu("gelaende", "HDRP/TerrainLit"); m.SetFloat("_EnableHeightBlend", 1); m.SetFloat("_HeightTransition", .22f); Stoffe.Fertig(m); t.materialTemplate = m; t.heightmapPixelError = 2; t.basemapDistance = 400; t.detailObjectDistance = 58; t.detailObjectDensity = 1; t.drawTreesAndFoliage = true; t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; t.drawInstanced = true; EditorUtility.SetDirty(d);
    }
    static readonly Color LEHM = new(.86f, .74f, .62f);
    /// Spurrillen: Decal-Netz auf der Fahrbahn, u läuft mit der Strecke mit (8 m je Kachel), v quer. Nur fürs Bild
    static void Spur(Transform w)
    {
        if (Park) { MotocrossPark.Spur(w, T); return; } const int Q = 24; int n = T.N; float dreh = Mathf.Round(T.L / 8) / n; var v = new Vector3[(n + 1) * (Q + 1)]; var u = new Vector2[v.Length]; var t = new List<int>();
        for (int i = 0; i <= n; i++) for (int k = 0; k <= Q; k++) { float q = (k / (float)Q - .5f) * 2 * T.halb[i % n], a = i * Mathf.PI * 2 / n; var o = T.pts[i % n]; var p = new Vector3(o.x + Mathf.Cos(o.yaw) * q, 0, o.z - Mathf.Sin(o.yaw) * q); p.y = T.Sicht(p.x, p.z) + .05f; int c = i * (Q + 1) + k; v[c] = p; float zug = .55f * (Bewuchs.Rausch(o.s * .085f, q * .22f + 40, 9) - .5f) + .22f * (Bewuchs.Rausch(o.s * .21f, q * .3f + 90, 9) - .5f), naht = Mathf.Clamp01(Mathf.Min(i, n - i) / 20f); u[c] = new(i * dreh, q / 12 + .5f + (zug * naht * 1.6f + .40f * Mathf.Sin(a * 13) + .25f * Mathf.Sin(a * 31 + 1)) / 12); if (i < n && k < Q) t.AddRange(new[] { c, c + Q + 1, c + 1, c + 1, c + Q + 1, c + Q + 2 }); }
        var m = new Mesh { name = "Spur", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.SetVertices(v); m.SetUVs(0, u); m.SetTriangles(t, 0); m.RecalculateNormals(); if (m.normals.Average(x => x.y) < 0) { t.Reverse(); m.SetTriangles(t, 0); m.RecalculateNormals(); } m.RecalculateTangents(); m.RecalculateUVDistributionMetrics(); var r = Ding("Spur", w, Lege(m), new[] { "spur" }).GetComponent<MeshRenderer>(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
    /// Hügelland um das Gelände herum bis 1,8 km: innen Wiese unter echten Bäumen, dahinter Wald als Wipfelfläche
    static void Rand(Transform w)
    {
        const int n = Bewuchs.RAND; const float g = Bewuchs.RASTER; var v = new Vector3[n * n]; var u = new Vector2[n * n]; var wald = new float[n * n]; List<int> t = new(), f = new(); float halb = T.weit / 2, cx = T.x0 + halb, cz = T.z0 + halb;
        for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) { float x = cx + (i - n / 2) * g, z = cz + (j - n / 2) * g, r = Mathf.Max(Mathf.Abs(x - cx), Mathf.Abs(z - cz)) - halb; int c = j * n + i; wald[c] = r < 60 ? 0 : plan.Wald(x, z); v[c] = new(x, Bewuchs.RandEcke(T, i, j) + Mathf.Clamp01((wald[c] - .3f) * 3) * 11 * Mathf.Clamp01((r - Bewuchs.AUSSEN + 40) / 60), z); u[c] = new(x, z); }
        for (int j = 0; j < n - 1; j++) for (int i = 0; i < n - 1; i++) { int a = j * n + i; var m = (v[a] + v[a + n + 1]) / 2; if (Mathf.Max(Mathf.Abs(m.x - cx), Mathf.Abs(m.z - cz)) < halb - 31) continue; foreach (var d in new[] { new[] { a, a + n, a + 1 }, new[] { a + 1, a + n, a + n + 1 } }) (d.Average(k => wald[k]) > .42f || Mathf.Max(Mathf.Abs(m.x - cx), Mathf.Abs(m.z - cz)) > halb + Bewuchs.AUSSEN + 30 ? f : t).AddRange(d); }
        var q = new Mesh { name = "Hügelland", subMeshCount = 2 }; q.SetVertices(v); q.SetUVs(0, u); q.SetTriangles(t, 0); q.SetTriangles(f, 1); q.RecalculateNormals(); q.RecalculateTangents(); q.RecalculateUVDistributionMetrics(); Ding("Hügelland", w, Lege(q), new[] { "fernwiese", "fernwald" }).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
    static void Markierung(Transform w)
    {
        if (Park) { MotocrossPark.Marken(w, T); Startbogen(w, "banner_park"); return; }
        var f = new Form(); var z = new Zufall(5); for (float s = 3; s < T.L; s += 7) foreach (int q in new[] { -1, 1 })
        {
            var p = T.Ort(s, q * (T.W + 1.1f), out _); int c = T.Zelle(p.x, p.z); if (T.lat[c] < T.W + .6f) continue; float k = z.Z(-.06f, .06f); f.Loft("pfosten", new[] { new Vector4(-.3f, .035f, .035f, 0), new(.72f, .035f, .035f, 0) }, 8, 1, Matrix4x4.TRS(p, Quaternion.Euler(k * 57, z.Z(0, 90), k * 40), Vector3.one)); f.Loft("ocker", new[] { new Vector4(.72f, .037f, .037f, 0), new(.95f, .037f, .037f, 0) }, 8, 1, Matrix4x4.TRS(p, Quaternion.Euler(k * 57, z.Z(0, 90), k * 40), Vector3.one));
        }
        // Strohballen außen in den Kurven
        float letzte = -9; for (int i = 0; i < T.N; i++) { var pt = T.pts[i]; if (Mathf.Abs(pt.k) < .03f || pt.s - letzte < 1.9f) continue; letzte = pt.s; var p = T.Ort(pt.s, -Mathf.Sign(pt.k) * (T.W + 5.2f), out float yaw); if (T.lat[T.Zelle(p.x, p.z)] < T.W + 4) continue; f.Kasten("stroh", p + Vector3.up * .22f, new(.55f, .5f, 1.15f), Quaternion.Euler(z.Z(-4, 4), yaw * Mathf.Rad2Deg + z.Z(-9, 9), 0), 7); }
        var m = Lege(f.AlsMesh("Markierung", out var mats)); m.RecalculateUVDistributionMetrics(); Ding("Markierung", w, m, mats);
        // Reifenstapel innen in den Kurven, halb versetzt. Jeder Reifen ein eigenes Objekt: Nur so greifen Detailstufen und Ausblenden
        var re = MotocrossNatur.Reifen(); var reifen = Lege(re); var stapel = Leer("Reifenstapel", w); letzte = -9; float dick = Mathf.Min(re.bounds.size.x, Mathf.Min(re.bounds.size.y, re.bounds.size.z)); var liegt = re.bounds.size.y <= dick * 1.01f ? Quaternion.identity : re.bounds.size.z <= dick * 1.01f ? Quaternion.Euler(90, 0, 0) : Quaternion.Euler(0, 0, 90);
        for (int i = 0; i < T.N; i++) { var pt = T.pts[i]; if (Mathf.Abs(pt.k) < .03f || pt.s - letzte < 1.5f) continue; letzte = pt.s; var p = T.Ort(pt.s, Mathf.Sign(pt.k) * (T.W + 2.4f), out _); if (T.lat[T.Zelle(p.x, p.z)] < T.W + 1.9f) continue; int hoch = 2 + z.I(0, 2); for (int k = 0; k < hoch; k++) { var platz = p + new Vector3(z.Z(-.05f, .05f), dick * (k + .35f), z.Z(-.05f, .05f)); var dreh = Quaternion.Euler(z.Z(-3, 3), z.Z(0, 360), z.Z(-3, 3)) * liegt; Ding("Reifen", stapel, reifen, new[] { "altreifen" }, platz - dreh * re.bounds.center).transform.localRotation = dreh; } }
        // Werbebanden außen an den Geraden, 3 × 0,8 m; vier Motive untereinander im Bild
        var P = new Netz(); int motiv = 0; for (float s = 4; s < T.L - 4; s += 3.15f) { var pt = T.pts[Mathf.Clamp((int)(s / T.L * T.N), 0, T.N - 1)]; if (Mathf.Abs(pt.k) > .001f || (int)(s / 32) % 2 == 1) continue; if ((int)(s / 3.15f) % 5 == 0) motiv = z.I(0, 4); var p = T.Ort(s, T.W + 3.4f, out float yaw); if (T.lat[T.Zelle(p.x, p.z)] < T.W + 3 || Mathf.Abs(T.Sicht(p.x + 1, p.z) - T.Sicht(p.x - 1, p.z)) + Mathf.Abs(T.Sicht(p.x, p.z + 1) - T.Sicht(p.x, p.z - 1)) > .8f) continue;
            P.Push(p, yaw * Mathf.Rad2Deg + 90 + z.Z(-1.5f, 1.5f)); var uv = new Rect(0, 1 - (motiv + 1) * .25f, 1, .25f); P.Flaeche("banden", new(1.5f, .12f, .03f), new(1.5f, .92f, .03f), new(-1.5f, .92f, .03f), new(-1.5f, .12f, .03f), Vector3.forward, uv); P.Flaeche("banden", new(-1.5f, .12f, -.03f), new(-1.5f, .92f, -.03f), new(1.5f, .92f, -.03f), new(1.5f, .12f, -.03f), Vector3.back, uv); foreach (float x in new[] { -1.45f, 1.45f }) P.Rohr("traverse", new(x, -.35f, 0), new(x, .98f, 0), .024f); P.Pop(); }
        if (P.Ecken > 0) { var pm = Lege(P.AlsMesh("Banden", out var ps)); pm.RecalculateUVDistributionMetrics(); Ding("Banden", w, pm, ps); }
        Startbogen(w);
    }
    static void Startbogen(Transform w, string tuch = "banner")
    {
        var N = new Netz(); var sp = T.Ort(T.Start + 4, 0, out float sy); N.Push(new Vector3(sp.x, sp.y, sp.z), sy * Mathf.Rad2Deg); float br = T.W + 1.4f; foreach (int q in new[] { -1, 1 }) foreach (float dx in new[] { -.18f, .18f }) foreach (float dz in new[] { -.18f, .18f }) N.Rohr("traverse", new(q * br + dx, -.5f, dz), new(q * br + dx, 6.2f, dz), .03f);
        foreach (int q in new[] { -1, 1 }) for (float y = 0; y < 6; y += .5f) { N.Rohr("traverse", new(q * br - .18f, y, -.18f), new(q * br + .18f, y + .5f, -.18f), .014f); N.Rohr("traverse", new(q * br - .18f, y, .18f), new(q * br + .18f, y + .5f, .18f), .014f); N.Rohr("traverse", new(q * br - .18f, y, -.18f), new(q * br - .18f, y + .5f, .18f), .014f); }
        foreach (float y in new[] { 4.6f, 6.1f }) foreach (float dz in new[] { -.18f, .18f }) N.Rohr("traverse", new(-br, y, dz), new(br, y, dz), .03f); foreach (int q in new[] { -1, 1 }) N.Flaeche(tuch, new(br * -q * -1, 4.65f, q * .22f), new(br * -q * -1, 6.05f, q * .22f), new(br * -q, 6.05f, q * .22f), new(br * -q, 4.65f, q * .22f), new(0, 0, q), new Rect(0, 0, 1, 1)); N.Pop();
        var b = Lege(N.AlsMesh("Startbogen", out var bm)); Ding("Startbogen", w, b, bm);
    }

    static (Motorrad, Fahrer) Fahrzeug(Transform w)
    {
        var o = new GameObject("Motorrad"); o.transform.SetParent(w); var r = o.AddComponent<Motorrad>(); r.kippe = Leer("Kippe", o.transform); r.koerper = Leer("Körper", r.kippe); r.schwinge = Leer("Schwinge", r.koerper, Motorrad.SCHWINGE); r.hinterrad = Leer("Hinterrad", r.schwinge, Motorrad.HINTEN - Motorrad.SCHWINGE); r.lenkung = Leer("Lenkung", r.koerper, Motorrad.STEUER); r.gabel = Leer("Gabel", r.lenkung); r.vorderrad = Leer("Vorderrad", r.gabel, Motorrad.VORN - Motorrad.STEUER);
        foreach (var t in Glb.Lies(Spiel + "/CCBY/motorrad.glb"))
        {
            if (t.name == "rahmen") MotocrossFuhrpark.Zerlege(t.mesh, t.mats); // Motor und Auspuff werden eigene Teile
            if (t.name.EndsWith("rad")) t.mats = MotocrossFuhrpark.Nabe(t.mesh, t.mats, t.name == "hinterrad" ? Motorrad.HINTEN : Motorrad.VORN);
            MeshUtility.Optimize(t.mesh); try { MeshLodUtility.GenerateMeshLods(t.mesh, 4); } catch (System.Exception e) { Debug.LogWarning("STRASSE LOD: " + e.Message); }
            var (e2, p) = t.name switch { "rahmen" => (r.koerper, Vector3.zero), "schwinge" => (r.schwinge, Motorrad.SCHWINGE), "hinterrad" => (r.hinterrad, Motorrad.HINTEN), "lenkung" => (r.lenkung, Motorrad.STEUER), "gabel" => (r.gabel, Motorrad.STEUER), _ => (r.vorderrad, Motorrad.VORN) }; Ding(t.name, e2, Lege(t.mesh), t.mats, -p);
        }
        var fahrer = MotocrossFahrer.Baue(r); MotocrossFuhrpark.Baue(r, fahrer.transform); if (Park) MotocrossFuhrpark.Reihe(w, T, r); return (r, fahrer);
    }
    static void Licht(Transform w, Motorrad rad, Fahrer fahrer)
    {
        // Dieses Abendlicht gefällt j ausdrücklich (24.12.2026): nicht umbauen, höchstens Kleinigkeiten
        Stimmung.Baue(w, Aus, !Heide ? MotocrossOrt.Licht() : new() { sonne = new(17, 62, 0), farbe = new(1, .80f, .58f), lux = 42000, himmel = 6500, sicht = 900, nebelboden = 0, nebelhoehe = 70, waerme = 6, schatten = 150, belichtung = .35f, hell = new(10.2f, 13.4f) });
        var k = new GameObject("Kamera") { tag = "MainCamera" }; k.transform.SetParent(w); var c = k.AddComponent<Camera>(); c.nearClipPlane = .12f; c.farClipPlane = 4000; k.AddComponent<AudioListener>(); Stimmung.Kamera(k); Stile(w, c);
        var s = new GameObject("Spiel"); s.transform.SetParent(w); var m = s.AddComponent<Motocross>(); m.strecke = T.id; m.geistStoff = MotocrossGeist.Stoff(); m.rad = rad; m.fahrer = fahrer; m.kamera = c; m.natur = new GameObject("Natur").AddComponent<Natur>(); m.natur.transform.SetParent(w); if (Heide) MotocrossNatur.Vorlagen(m.natur); else MotocrossOrt.Vorlagen(m.natur); s.AddComponent<AudioSource>(); m.klang = s.AddComponent<Motorklang>(); m.dreck = MotocrossDreck.Baue(w, T); m.dreck.kamera = c; if (!Heide) MotocrossOrt.Nach(w, T, plan, m.dreck);
        var so = new SerializedObject(m); if (so.FindProperty("strecke") is { } feld) { feld.stringValue = T.id; so.ApplyModifiedPropertiesWithoutUndo(); } // die Szene weiß, welche Strecke sie zeigt
        MotocrossNeon.Baue(w, T, rad); // Lichtbahnen und Absprungkanten, nur im Stil Neon zu sehen
    }
    /// Vier Stile, Taste T. Umgeschaltet wird im laufenden Spiel, die Szene bleibt eine. Realistisch ist genau das Bild von oben
    static void Stile(Transform w, Camera kamera)
    {
        var stil = StilBau.Baue(w, kamera, "motocross", "realistisch", "retro", "neon", "comic");
        stil.neon = new(.9f, 1, 1);
        stil.dunst = new(80, 230, 1, 1); // bei 110 km/h braucht man mehr Sicht als zu Fuß
        stil.nachschauen = false; // über 10.000 Pflanzen: Was dazukommt, melden Feld und Fuhrpark selbst
        var spuren = Leer("Leuchtspuren", w);
        void Spur(string name, int ab, int bis, float breite, bool rund)
        {
            foreach (int seite in new[] { -1, 1 })
            {
                var punkte = new List<Vector3>();
                for (int i = ab; i < bis + (rund ? 1 : 0); i += 2)
                {
                    var o = T.pts[i < bis ? i : ab];
                    float q = seite * (T.HalbBei(i < bis ? i : ab) + .3f), x = o.x + Mathf.Cos(o.yaw) * q, z = o.z - Mathf.Sin(o.yaw) * q;
                    punkte.Add(new(x, T.Sicht(x, z), z));
                }
                if (rund) punkte.Add(punkte[0]);
                StilBau.Leuchtspur(spuren, $"Leuchtspur {name} {(seite < 0 ? "links" : "rechts")}", punkte, seite < 0);
            }
        }
        if (T.frei) foreach (var l in T.linien) Spur(l.name, l.ab, l.bis, l.Breite, l.rund); else Spur("Strecke", 0, T.N, T.W, true);
    }
    /// Bilder für die Prüfung im Hub: Ort und Ziel als Meter entlang der Strecke, quer und über dem Boden
    static void FotoPunkte(Transform w)
    {
        var g = Leer("Foto-Punkte", w); float Bei(string n) => T.teile.Find(f => f.name == n).s; Vector3 Ort(float s, float quer, float hoch) { var p = T.Ort(Mathf.Repeat(s, T.L), quer, out _); return new(p.x, T.Sicht(p.x, p.z) + hoch, p.z); }
        void P(string titel, Vector3 von, Vector3 auf, float winkel) { var o = Leer(titel, g, von); o.rotation = Quaternion.LookRotation(auf - von); var f = o.gameObject.AddComponent<Basis.Hub.FotoPunkt>(); f.titel = titel; f.blickwinkel = winkel; }
        if (Park) { MotocrossPark.Fotos(T, P); return; }
        if (!Heide)
        {
            Hindernis t = T.Rolle("tisch"), g2 = T.Rolle("gross"), w2 = T.Rolle("wellen"), k = T.Rolle("klippe"); int innen = T.vorlage.lagerSeite; P("Start", Ort(T.Start - 12, -3, 1.8f), Ort(T.Start + 30, 1, 2.2f), 58);
            P("Sprung", Ort(t.s - 6, -innen * 9, 2.2f), Ort(t.s + 22, 0, 3), 60); P(g2.name, Ort(g2.s - 14, 3, 1.7f), Ort(g2.s + 40, -2, 4), 60); P(w2.name, Ort(w2.s - 5, -2, 1.6f), Ort(w2.s + 30, 1, .6f), 58); P(k.name, Ort(k.s - 9, 4, 1.6f), Ort(k.s + 26, 0, 3), 60);
            P("Fahrerlager", Ort(T.Start - 26, -innen * 4, 3.2f), Ort(T.Start + 18, innen * 14, 1.5f), 62); P("Überblick", Ort(T.Start + 60, -innen * 14, 26), Ort(t.s, 0, 0), 62);
            foreach (var b in plan.stuecke.Where(b => b.nr == 0 && b.was is Kulissenplan.Ding.Brecher or Kulissenplan.Ding.Huette)) { float v = b.yaw * Mathf.Deg2Rad + .55f, weit = b.was == Kulissenplan.Ding.Brecher ? 34 : 13; Vector3 von = new(b.ort.x + Mathf.Sin(v) * weit, 0, b.ort.z + Mathf.Cos(v) * weit); von.y = T.Sicht(von.x, von.z) + 2.2f; P(b.was == Kulissenplan.Ding.Brecher ? "Brecheranlage" : "Hütte", von, b.ort + Vector3.up * 2.4f, 58); }
            return;
        }
        P("Start", Ort(T.Start - 12, -3, 1.8f), Ort(T.Start + 30, 1, 2.2f), 58); P("Sprung", Ort(Bei("Whip-Table") - 6, 10, 2.2f), Ort(Bei("Whip-Table") + 22, 0, 3), 60); P("Waldschneise", Ort(Bei("Waldsprung") - 14, 3, 1.7f), Ort(Bei("Waldsprung") + 40, -2, 4), 60); P("Fahrerlager", Ort(T.Start - 26, 4, 3.2f), Ort(T.Start + 18, -14, 1.5f), 62); P("Überblick", Ort(Bei("Holeshot"), -14, 26), Ort(Bei("Rhythmus 2"), 0, 0), 60);
    }

    /// Ohne -strecke die Waldheide
    public static void Bilder() { ShaderUtil.allowAsyncCompilation = false; EditorSceneManager.OpenScene(Gewaehlt()[0].szene); EditorSettings.enterPlayModeOptionsEnabled = true; EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload; EditorApplication.EnterPlaymode(); }
    public static void BauenUndProgramm() { Bauen(); Programm(); }
    public static void BauenUndBilder() { Bauen(); Bilder(); }
    /// Unity -batchmode -quit -executeMethod MotocrossBau.Programm → Build/motocross/motocross
    public static void Programm() => Programm("Build/motocross/motocross", BuildOptions.None);
    /// Nur zum Messen (-messenTeile): Im Entwicklungsbau meldet jeder Durchgang seine Zeit. Er ist langsamer, die Bildrate misst man im normalen Programm
    public static void ProgrammMessen() => Programm("Build/motocross-messen/motocross", BuildOptions.Development);
    static void Programm(string ziel, BuildOptions wahl)
    {
        var szenen = Strecken.Szenen.Select(s => s.szene).Where(File.Exists).ToArray(); // Waldheide zuerst: Sie startet
        if (szenen.Length < Strecken.Szenen.Length) Debug.LogWarning("STRASSE Programm ohne " + string.Join(", ", Strecken.Szenen.Where(s => !File.Exists(s.szene)).Select(s => s.name)));
        var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = szenen, locationPathName = ziel, target = BuildTarget.StandaloneLinux64, options = wahl }); Debug.Log($"STRASSE Programm: {r.summary.result}, {r.summary.totalSize / 1000000} MB, {r.summary.totalTime.TotalSeconds:0} s");
    }
}
