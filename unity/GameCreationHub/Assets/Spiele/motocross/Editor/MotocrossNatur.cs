using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// Macht aus dem CC0-Material (Material/liste.json) Stoffe und fertige Vorlagen: Fichten, Felsen, Farn, Totholz, Grasbüschel.
/// Wo etwas steht, entscheidet Laufzeit/Bewuchs.cs; aufgestellt wird es beim Start von Laufzeit/Natur.cs.
public static class MotocrossNatur
{
    const string M = MotocrossBau.Spiel + "/Material/Modelle/", BODEN = MotocrossBau.Spiel + "/Material/Boden"; static string Aus => MotocrossBau.Aus + "/Natur";
    static readonly string[] BAEUME = { "fichte_a", "fichte_b", "fichte_jung_a", "fichte_jung_c" };
    // Meter je Detailstufe. Die feinste Stufe der eigenen Fichten hat 57.000 Dreiecke, die zweite 15.000
    static readonly float[] HEIDE_ALT = { 7, 30, 95, 900 }, HEIDE_JUNG = { 6, 18, 60, 500 };
    public static Stoffe.Satz Boden(string id) => Stoffe.Boden(BODEN, id);

    /// Fichtenrinde, auch für Rundholz
    public static Stoffe.Satz Rinde() => Stoffe.Modell(M + "fichten/textures/fichte_rinde");

    public static void Material()
    {
        var w = Color.white; const string F = M + "fichten/textures/"; Stoffe.Blatt("fichte_zweige", Stoffe.Modell(F + "fichte_zweige", blatt: true), new(.78f, .90f, .62f), .08f); Stoffe.Lit("fichte_rinde", Stoffe.Modell(F + "fichte_rinde"), 1, w, 0, .6f);
        foreach (var b in BAEUME) { if (b is "fichte_a" or "fichte_b") Stoffe.Lit(b + "_stamm", Stoffe.Modell(F + b + "_stamm"), 1, w, 0, .6f); Stoffe.Blatt(b + "_fern", Stoffe.Modell(F + b + "_fern", blatt: true), new(.76f, .88f, .60f), .05f); }
        foreach (var n in new[] { "farn", "gras_hoch", "gras_wiese", "loewenzahn" }) Stoffe.Blatt(n, Stoffe.Modell($"{M}{n}/textures/{n}", blatt: true), n.StartsWith("gras") ? new(.94f, 1.03f, .80f) : w, .7f);
        foreach (var n in new[] { "felsen_moos_braun", "felsen_moos_grau", "baumstamm_tot" }) Stoffe.Lit(n, Stoffe.Modell($"{M}{n}/textures/{n}"), 1, w, 0, .9f, 1.2f); foreach (var n in new[] { "baumstumpf", "altreifen" }) Stoffe.Lit(n, Stoffe.Modell($"{M}{n}/textures/{n}", "1k"), 1, w, 0, .9f, 1.2f);
    }

    // ---------- Modelle lesen ----------
    /// Alle Teile einer FBX als Mesh in Metern, Y nach oben. Schlüssel = Name des Teils
    static Dictionary<string, MeshFilter> Lies(string ordner, string datei = null)
    {
        string p = $"{M}{ordner}/{datei ?? ordner}.fbx"; if (AssetImporter.GetAtPath(p) is not ModelImporter i) { Debug.LogError("NATUR Modell fehlt: " + p); return new(); }
        if (!i.isReadable || i.animationType != ModelImporterAnimationType.None || i.importCameras) { i.isReadable = true; i.animationType = ModelImporterAnimationType.None; i.importAnimation = i.importCameras = i.importLights = false; i.importNormals = ModelImporterNormals.Import; i.importTangents = ModelImporterTangents.CalculateMikk; i.meshCompression = ModelImporterMeshCompression.Off; i.SaveAndReimport(); }
        var o = AssetDatabase.LoadAssetAtPath<GameObject>(p); var f = o.GetComponentsInChildren<MeshFilter>(true); var d = new Dictionary<string, MeshFilter>(); foreach (var x in f) d[x.name == o.name ? x.sharedMesh.name : x.name] = x; return d;
    }
    enum Fuss { Ursprung, Unterkante }
    /// Kopie mit eingerechneter Lage: Fuß auf 0, seitlich in der Mitte. Größe wird ins Protokoll geschrieben, damit ein Einheitenfehler sofort auffällt
    static Mesh Back(MeshFilter f, string name, Fuss fuss, bool lod = false, bool still = false)
    {
        var L = f.transform.localToWorldMatrix; var q = f.sharedMesh; Mesh Mach(Matrix4x4 m) { var z = new Mesh { name = name, indexFormat = IndexFormat.UInt32 }; z.CombineMeshes(Enumerable.Range(0, q.subMeshCount).Select(k => new CombineInstance { mesh = q, subMeshIndex = k, transform = m }).ToArray(), false, true); z.RecalculateBounds(); return z; }
        var e = Mach(L); var b = e.bounds; Object.DestroyImmediate(e); var o = L.GetColumn(3); var weg = fuss == Fuss.Unterkante ? new Vector3(-b.center.x, -b.min.y, -b.center.z) : new Vector3(-o.x, -o.y, -o.z); var r = Mach(Matrix4x4.Translate(weg) * L); r.RecalculateUVDistributionMetrics(); r.UploadMeshData(false);
        if (lod) try { MeshUtility.Optimize(r); MeshLodUtility.GenerateMeshLods(r, 5); } catch (System.Exception x) { Debug.LogWarning("NATUR LOD: " + x.Message); }
        if (!still) Debug.Log($"NATUR {name}: {r.bounds.size.x:0.00} × {r.bounds.size.y:0.00} × {r.bounds.size.z:0.00} m, {q.triangles.Length / 3} Dreiecke"); return still ? r : MotocrossBau.Lege(r);
    }
    static Material[] Stoff(MeshFilter f, System.Func<string, string> name) => f.GetComponent<MeshRenderer>().sharedMaterials.Select(x => Stoffe.Hol(name(x ? x.name : ""))).ToArray();
    static GameObject Vorlage(string name, params (Mesh m, Material[] s, float bis)[] stufen)
    {
        var o = new GameObject(name); GameObject Teil(GameObject z, Mesh m, Material[] s) { z.AddComponent<MeshFilter>().sharedMesh = m; z.AddComponent<MeshRenderer>().sharedMaterials = s; return z; }
        var l = new List<LOD>(); foreach (var (m, s, bis) in stufen) { var t = new GameObject("LOD" + l.Count); t.transform.SetParent(o.transform, false); Teil(t, m, s); l.Add(new LOD(bis, new Renderer[] { t.GetComponent<MeshRenderer>() }) { fadeTransitionWidth = .12f }); }
        var g = o.AddComponent<LODGroup>(); g.fadeMode = LODFadeMode.CrossFade; g.SetLODs(l.ToArray()); g.RecalculateBounds(); var p = PrefabUtility.SaveAsPrefabAsset(o, $"{Aus}/{name}.prefab"); Object.DestroyImmediate(o); return p;
    }
    static GameObject Einfach(string name, Mesh m, params Material[] s) { var o = new GameObject(name); o.AddComponent<MeshFilter>().sharedMesh = m; var r = o.AddComponent<MeshRenderer>(); r.sharedMaterials = s; r.shadowCastingMode = ShadowCastingMode.Off; var p = PrefabUtility.SaveAsPrefabAsset(o, $"{Aus}/{name}.prefab"); Object.DestroyImmediate(o); return p; }

    /// Sichtbare Höhe im Bild, ab der die nächste Stufe kommt (lodBias 1,5): eine 19-m-Fichte ist bei 0,50 rund 50 m, bei 0,19 rund 130 m weg
    public static void Vorlagen(Natur n)
    {
        MotocrossBau.Ordner(Aus); var nah = new List<GameObject>(); var fern = new List<GameObject>();
        foreach (var b in BAEUME)
        {
            var t = Lies("fichten", b); (Mesh, Material[], float) S(int i, float bis) { if (!t.TryGetValue($"{b}_LOD{i}", out var f)) { Debug.LogError($"NATUR Stufe fehlt: {b}_LOD{i} (vorhanden: {string.Join(", ", t.Keys)})"); f = t.Values.First(); } return (Back(f, $"{b}_{i}", Fuss.Ursprung), Stoff(f, x => x.StartsWith("fichte_stamm") ? b + "_stamm" : x), bis); }
            bool alt = !b.Contains("jung"); var l3 = S(3, .003f); nah.Add(Vorlage(b, S(0, alt ? .95f : .65f), S(1, alt ? .50f : .32f), S(2, alt ? .19f : .12f), l3)); fern.Add(Einfach(b + "_weit", l3.Item1, l3.Item2));
        }
        var felsen = new List<GameObject>(); foreach (var g in new[] { "felsen_moos_grau", "felsen_moos_braun" }) foreach (var (k, f) in Lies(g).OrderBy(x => x.Key, System.StringComparer.Ordinal)) felsen.Add(Vorlage(k, (Back(f, k, Fuss.Unterkante, true), new[] { Stoffe.Hol(g) }, .012f)));
        felsen[KLOTZ] = felsen[ERSATZ];
        var farn = Lies("farn").OrderBy(x => x.Key, System.StringComparer.Ordinal).Select(x => Vorlage(x.Key, (Back(x.Value, x.Key, Fuss.Ursprung), new[] { Stoffe.Hol("farn") }, .012f))).ToArray();
        GameObject Holz(string d, string teil) { var t = Lies(d); if (!t.TryGetValue(teil, out var f)) f = t.Values.First(); return Vorlage(d, (Back(f, d, Fuss.Ursprung, true), new[] { Stoffe.Hol(d) }, .012f)); }
        n.vorlagen = new[] { new Natur.Vorlagen { art = Art.Fichte, formen = nah.ToArray(), weit = fern.ToArray() }, new() { art = Art.Fels, formen = felsen.ToArray() }, new() { art = Art.Farn, formen = farn }, new() { art = Art.Stumpf, formen = new[] { Holz("baumstumpf", "tree_stump_01") } }, new() { art = Art.Stamm, formen = new[] { Holz("baumstamm_tot", "dead_tree_trunk_02_LOD2") } } }; if (Strecken.Aktiv != "heide") return; Heidewald(n); Fertig(n);
    }
    /// Der 13. Stein ist ein Klotz mit senkrechten, ebenen Seiten ringsum, egal wie man ihn dreht: Er sah am Hang aus wie ein abgesägter Baumstumpf. An seiner Stelle steht der 11., er ist gleich groß. Stelle in den sieben kleinen Steinen
    public const int KLOTZ = 6, ERSATZ = 4;
    /// Zur Heide dazu: Kiefer und mittlere Fichten (Formen 4–6 der Bäume), Büsche, Äste und Wurzelteller aus dem Repertoire. Reihenfolge wie in Bewuchs.Heide()
    public static readonly string[] HEIDE = { "rep:kiefer_gross", "rep:fichte_mittel", "rep:fichte_jung", "rep:busch_dunkel", "rep:wurzelstock", "rep:aeste_boden" };
    static void Heidewald(Natur n)
    {
        MotocrossBau.Ordner(MotocrossOrt.Ordner); float[] baum = { 14, 36, 85, 900 }, klein = { 7, 18, 42, 110 }; var ton = new Color(.94f, 1, .84f);
        var kiefer = MotocrossOrt.Sorten("rep:kiefer_gross", baum, true, ton, .22f, 0); var mittel = MotocrossOrt.Sorten("rep:fichte_mittel", baum, true, ton, .22f); var jung = MotocrossOrt.Sorten("rep:fichte_jung", klein, true, ton, .22f).nah; var busch = MotocrossOrt.Sorten("rep:busch_dunkel", klein, true, ton, .22f).nah;
        ref var v = ref n.vorlagen[0]; v.formen = v.formen.Append(kiefer.nah[0]).Concat(Enumerable.Range(0, 2).Select(i => mittel.nah[i % mittel.nah.Length])).ToArray(); v.weit = v.weit.Append(kiefer.weit[0]).Concat(Enumerable.Range(0, 2).Select(i => mittel.weit[i % mittel.weit.Length])).ToArray();
        if (v.formen.Length != 7) Debug.LogError($"NATUR Heide braucht 7 Baumformen, hat {v.formen.Length}");
        n.vorlagen = n.vorlagen.Concat(new Natur.Vorlagen[]
        {
            new() { art = Art.Busch, formen = Enumerable.Range(0, 4).Select(i => busch[i % busch.Length]).Concat(Enumerable.Range(0, 2).Select(i => jung[i % jung.Length])).ToArray() },
            new() { art = Art.Wurzel, formen = MotocrossOrt.Sorten("rep:wurzelstock", new float[] { 14, 30, 60, 90 }, true).nah }, new() { art = Art.Ast, formen = MotocrossOrt.Sorten("rep:aeste_boden", new float[] { 6, 16, 36 }, false, null, .6f, -1, 1).nah },
        }).ToArray();
        for (int i = 0; i < 4; i++) MotocrossOrt.Umstufen(v.formen[i], i < 2 ? HEIDE_ALT : HEIDE_JUNG);
        foreach (var f in v.formen.Concat(jung).Concat(busch).Distinct()) Schatten(f);
    }

    // ---------- Schatten und Stammfüße ----------
    const float WURZELN_AB = .09f; // dünnere Stämme bekommen keine Wurzeln
    static Material Schattenstoff() => Stoffe.Gibt("baumschatten") ? Stoffe.Hol("baumschatten") : Stoffe.Glatt("baumschatten", "#20301a", 0, 0, x => { x.SetFloat("_DoubleSidedEnable", 1); x.SetFloat("_DoubleSidedNormalMode", 2); });
    /// Selbst gemaltes Bild: Nadeln, Laub, Zapfen, Rinde und Moos (Quelle in CREDITS.md)
    public static Material Streustoff() => Stoffe.Gibt("waldstreu") ? Stoffe.Hol("waldstreu") : Stoffe.Blatt("waldstreu", Stoffe.Modell($"{M}waldstreu/textures/waldstreu", "1k", blatt: true), Color.white, .25f);
    static Mesh Netz(string name, Vector3[] v, Vector2[] uv, int[] d, Vector3[] n = null) { var m = new Mesh { name = name, vertices = v }; if (uv != null) m.uv = uv; m.triangles = d; if (n != null) m.normals = n; else m.RecalculateNormals(); if (uv != null) m.RecalculateTangents(); m.RecalculateBounds(); if (uv != null) m.RecalculateUVDistributionMetrics(); return MotocrossBau.Lege(m); }
    /// Schatten eines Baums oder Buschs: ganz nah die einfache Stufe mit echten Zweigen, danach rund 700 Dreiecke, die den Zweigbüscheln folgen (mit 200 war der Schatten naher Bäume ein Sägeblatt), weit weg 90. Beides ohne ausgeschnittenes Bild (Schattennetz.cs).
    /// Die Zweige kosteten in jeder Schattenstufe das Nachschlagen im Bild, auf der Heide 7,5 ms. Dazu bekommen Bäume Wurzeln am Fuß, im Material ihres Stamms
    public static void Schatten(GameObject vorlage)
    {
        string p = AssetDatabase.GetAssetPath(vorlage); var o = PrefabUtility.LoadPrefabContents(p);
        if (o.TryGetComponent<LODGroup>(out var g) && g.GetLODs() is { Length: > 2 } st && !o.transform.Find("Schatten"))
        {
            foreach (var x in o.GetComponentsInChildren<MeshRenderer>(true)) x.shadowCastingMode = ShadowCastingMode.Off;
            int letzte = st.Length - 1; var q = (MeshRenderer)st[letzte - 1].renderers[0]; var netz = q.GetComponent<MeshFilter>().sharedMesh; var lage = o.transform.worldToLocalMatrix * q.transform.localToWorldMatrix; var alle = netz.vertices;
            var zweige = new List<Vector3>(); var holz = new List<Vector3>(); for (int k = 0; k < netz.subMeshCount; k++) { var ziel = q.sharedMaterials[k].name is { } s && (s.Contains("rinde") || s.Contains("stamm")) ? holz : zweige; foreach (int i in netz.GetIndices(k).Distinct()) ziel.Add(lage.MultiplyPoint3x4(alle[i])); }
            if (zweige.Count == 0) zweige = holz; float hoch = zweige.Max(x => x.y); var fuss = holz.Where(x => x.y < Mathf.Max(.4f, hoch * .05f) && x.x * x.x + x.z * x.z < 1.2f).Select(x => Mathf.Sqrt(x.x * x.x + x.z * x.z)).OrderBy(x => x).ToArray(); float r = fuss.Length > 2 ? fuss[fuss.Length / 2] : hoch * .010f; r = Mathf.Clamp(r, .02f, .55f);
            MeshRenderer Neu(string name, Mesh m, Material s, ShadowCastingMode art) { var t = new GameObject(name); t.transform.SetParent(o.transform, false); t.AddComponent<MeshFilter>().sharedMesh = m; var x = t.AddComponent<MeshRenderer>(); x.sharedMaterial = s; x.shadowCastingMode = art; return x; }
            bool baum = hoch > 4;
            // Büsche haben in der einfachen Stufe nur eine Handvoll Karten: Dann die volle nehmen
            if (zweige.Count < 150 && st[0].renderers[0] is MeshRenderer voll) { var vn = voll.GetComponent<MeshFilter>().sharedMesh; var vl = o.transform.worldToLocalMatrix * voll.transform.localToWorldMatrix; zweige = vn.vertices.Select(x => vl.MultiplyPoint3x4(x)).ToList(); }
            // Hohe und junge Fichten des Repertoires sind dicht, Kiefern, Laubbäume und die eigenen Fichten der Heide licht
            float kern = vorlage.name.StartsWith("fichte_gross") || vorlage.name.StartsWith("fichte_mittel") ? .78f : vorlage.name.StartsWith("fichte_jung") ? .55f : .30f;
            var (fv, fd) = Schattennetz.Rechne(zweige, baum ? 480 : 40, baum ? 1.45f : 1.6f, kern, r);
            // In der Grube steht die Sonne tief: Dort fallen die Schatten der Bäume vom Wandrand bis auf die Bahn. Mit 90 Dreiecken lagen da scharfe Dreiecke auf der Erde
            int fernteile = baum ? Strecken.Aktiv == "grube" ? 300 : 60 : 16;
            var (gv, gd) = Schattennetz.Rechne(zweige, fernteile, baum ? 1.5f : 1.7f, kern, r); var fein = Neu("Schatten", Netz(vorlage.name + "_schatten", fv, null, fd), Schattenstoff(), ShadowCastingMode.ShadowsOnly);
            var nah = Object.Instantiate(q.gameObject, q.transform.parent, false); nah.name = "Schatten nah"; var n = nah.GetComponent<MeshRenderer>(); n.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            st[0].renderers = st[0].renderers.Append(n).ToArray(); for (int i = 1; i < letzte; i++) st[i].renderers = st[i].renderers.Append(fein).ToArray(); if (baum) st[letzte].renderers = st[letzte].renderers.Append(Neu("Schatten fern", Netz(vorlage.name + "_schatten_fern", gv, null, gd), Schattenstoff(), ShadowCastingMode.ShadowsOnly)).ToArray();
            // Die eigenen großen Fichten sind mit ihrem Fuß gescannt (Material …_stamm) und brauchen keinen
            if (baum && r > WURZELN_AB && st[0].renderers[0] is MeshRenderer feinste && !feinste.sharedMaterials.Any(x => x && x.name.EndsWith("_stamm")))
            {
                var sm = feinste.GetComponent<MeshFilter>().sharedMesh; var sl = o.transform.worldToLocalMatrix * feinste.transform.localToWorldMatrix; int rinde = System.Array.FindIndex(feinste.sharedMaterials, x => x && x.name.Contains("rinde"));
                var sv = sm.vertices.Select(x => sl.MultiplyPoint3x4(x)).ToArray(); var sn = sm.normals.Select(x => sl.MultiplyVector(x).normalized).ToArray(); var su = sm.uv; bool da = rinde >= 0;
                for (int i = 0; i < 2 && da; i++)
                {
                    var (wv, wn, wu, wd) = Schattennetz.Wurzeln(sv, sn, su, sm.GetIndices(rinde), i == 0); if (!(da = wd.Length > 0)) break;
                    st[i].renderers = st[i].renderers.Append(Neu(i == 0 ? "Wurzeln" : "Wurzeln grob", Netz($"{vorlage.name}_wurzeln_{i}", wv, wu, wd, wn), feinste.sharedMaterials[rinde], ShadowCastingMode.Off)).ToArray();
                }
                if (!da) Debug.LogWarning($"NATUR {vorlage.name}: kein Stamm für die Wurzeln gefunden");
            }
            var mitte = g.localReferencePoint; float gross = g.size; g.SetLODs(st); g.localReferencePoint = mitte; g.size = gross; PrefabUtility.SaveAsPrefabAsset(o, p); Debug.Log($"NATUR Schatten {vorlage.name}: {netz.triangles.Length / 3} → {fd.Length / 3} → {gd.Length / 3} Dreiecke, Stamm {r:0.00} m");
        }
        PrefabUtility.UnloadPrefabContents(o);
    }
    /// Misst an jedem Baum, wo unten seine Schnittkante liegt, und an jedem Fels dazu, welche Seite ebener, dunkler Anschnitt ist (Standfest in Schattennetz.cs). Natur.cs stellt sie danach so, dass am Hang nichts davon herausschaut
    static void Miss(Natur n)
    {
        for (int i = 0; i < n.vorlagen.Length; i++) if (n.vorlagen[i].art is Art.Fichte or Art.Fels) { ref var v = ref n.vorlagen[i]; bool fels = v.art == Art.Fels; v.fuss = v.formen.Select(o => Fussmass(o, fels)).ToArray(); }
    }
    public static Standfuss Fussmass(GameObject vorlage, bool fels)
    {
        var alle = vorlage.GetComponentsInChildren<MeshRenderer>(true); var fein = vorlage.TryGetComponent<LODGroup>(out var g) && g.GetLODs() is { Length: > 0 } st && st[0].renderers.FirstOrDefault() is MeshRenderer erste ? erste : alle.FirstOrDefault(); if (!fein) return default;
        Vector3[] Ecken(MeshRenderer r) { var m = vorlage.transform.worldToLocalMatrix * r.transform.localToWorldMatrix; return r.GetComponent<MeshFilter>().sharedMesh.vertices.Select(x => m.MultiplyPoint3x4(x)).ToArray(); }
        var netz = fein.GetComponent<MeshFilter>().sharedMesh; var p = Ecken(fein); Standfuss f; if (fels) f = Standfest.Fels(p, netz.triangles, Helligkeit(fein.sharedMaterial, netz.uv));
        else
        {
            var stoffe = fein.sharedMaterials; bool Heisst(int k, string s) => k < stoffe.Length && stoffe[k] && stoffe[k].name.Contains(s); var teile = Enumerable.Range(0, netz.subMeshCount); var holz = teile.Where(k => Heisst(k, "_stamm")).ToArray(); if (holz.Length == 0) holz = teile.Where(k => Heisst(k, "rinde")).ToArray();
            var wurzeln = alle.FirstOrDefault(r => r.name == "Wurzeln"); f = Standfest.Baum(wurzeln ? Ecken(wurzeln) : holz.SelectMany(k => netz.GetIndices(k)).Distinct().Select(k => p[k]).ToArray()); // mit Wurzeln zählen nur sie, sonst gälte ein hängender Ast als Fuß
        }
        if (f.rand is not { Length: > 0 }) { Debug.LogWarning($"NATUR {vorlage.name}: Fuß nicht gefunden, steht am Hang wie früher"); return f; }
        Debug.Log($"NATUR Fuß {vorlage.name}: Kante bei {f.rand.Min(q => q.y):0.00} m, {f.rand.Max(q => Mathf.Sqrt(q.x * q.x + q.z * q.z)):0.00} m weit" + (fels ? $", schöne Seite {f.schau:0}°" : "")); return f;
    }
    static readonly Dictionary<string, (Color32[] p, int w, int h)> bilder = new();
    /// Wie hell das Bild an jeder Ecke ist, null ohne lesbares Bild
    static float[] Helligkeit(Material m, Vector2[] uv)
    {
        string p = m && m.HasProperty("_BaseColorMap") ? AssetDatabase.GetAssetPath(m.GetTexture("_BaseColorMap")) : ""; if (uv.Length == 0 || !(p.EndsWith(".jpg") || p.EndsWith(".png"))) return null; if (!bilder.TryGetValue(p, out var b)) { var c = Stoffe.Pixel(p, out int w, out int h); bilder[p] = b = (c, w, h); }
        return uv.Select(u => { var c = b.p[Mathf.Min((int)(Mathf.Repeat(u.y, 1) * b.h), b.h - 1) * b.w + Mathf.Min((int)(Mathf.Repeat(u.x, 1) * b.w), b.w - 1)]; return (c.r + c.g + c.b) / 765f; }).ToArray();
    }
    /// Letzter Schritt für alle Strecken: Wind in die Materialien, dann Gras und Kräuter
    public static void Fertig(Natur n) { MotocrossBaeume.Tausche(n); Miss(n); MotocrossGras.Bewege(n); var plan = Bewuchs.Letzter; MotocrossGras.Baue(n, plan.Strecke, plan, wiese, grund); wiese = null; }
    /// Anteil Wiese am Boden, wie ihn das Gelände gemalt hat (aus Gras). Die Grube hat keinen
    static System.Func<float, float, float> wiese; static TerrainLayer[] grund;
    public static Mesh Reifen() => Back(Lies("altreifen").Values.First(), "altreifen", Fuss.Unterkante, lod: true);

    // ---------- Gras ----------
    /// Büschel aus einzelnen Halmgruppen: wenige Dreiecke je Quadratmeter, trotzdem dicht
    static Mesh Bueschel(string name, Dictionary<string, MeshFilter> t, int saat, float weite, params (string teil, int zahl, float g)[] was)
    {
        var z = new Zufall(saat); var c = new List<CombineInstance>(); foreach (var (teil, zahl, g) in was) { if (!t.TryGetValue(teil, out var f)) { Debug.LogError("NATUR Gras fehlt: " + teil); continue; } var m = Back(f, teil, Fuss.Ursprung, still: true); for (int i = 0; i < zahl; i++) { float w = z.Z(0, 6.28f), r = weite * Mathf.Sqrt(z.Z()); c.Add(new CombineInstance { mesh = m, transform = Matrix4x4.TRS(new(Mathf.Cos(w) * r, 0, Mathf.Sin(w) * r), Quaternion.Euler(z.Z(-9, 9), z.Z(0, 360), z.Z(-9, 9)), Vector3.one * g * z.Z(.8f, 1.2f)) }); } }
        var b = new Mesh { name = name, indexFormat = IndexFormat.UInt32 }; b.CombineMeshes(c.ToArray(), true, true); b.RecalculateBounds(); Debug.Log($"NATUR {name}: {b.triangles.Length / 3} Dreiecke, {b.bounds.size.y:0.00} m hoch"); return MotocrossBau.Lege(b);
    }
    /// Von oben waren die Wiesen in Park und Heide ein glatter grüner Teppich. Trockene und feuchte Flecken, gemähte Schläge und alte Fahrspuren (Bewuchs.Wiesenton) entstehen aus den Schichten, die schon da sind.
    /// Nur gemalt, kostet im Spiel nichts
    static void Flecken(TerrainData d, Strecke T, Bewuchs plan)
    {
        int A = d.alphamapResolution; var a = d.GetAlphamaps(0, 0, A, A); float je = T.weit / A;
        Parallel.For(0, A, j => { for (int i = 0; i < A; i++)
        {
            float g = a[j, i, 0]; if (g < .3f) continue; var t = plan.Wiesenton(T.x0 + (i + .5f) * je, T.z0 + (j + .5f) * je) * g; a[j, i, 0] = g - t.x - t.y - t.z; a[j, i, 3] += t.x; a[j, i, 2] += t.y; a[j, i, 1] += t.z;
        } });
        d.SetAlphamaps(0, 0, a);
    }
    /// Im Hochwald lag zwischen den Farnen blanke braune Erde. Moos ist die vierte Schicht des Bodens und schon da: Hier greift sie in Flecken und Fetzen weiter aus, überall wo Bäume stehen.
    /// Nur gemalt; das Gras richtet sich weiter nach dem alten Anteil, es kommt also kein Halm dazu
    static void Moosdecke(TerrainData d, Strecke T, Bewuchs plan)
    {
        int A = d.alphamapResolution; var a = d.GetAlphamaps(0, 0, A, A); float je = T.weit / A; static float W(float von, float bis, float x) { float t = Mathf.Clamp01((x - von) / (bis - von)); return t * t * (3 - 2 * t); }
        Parallel.For(0, A, j => { for (int i = 0; i < A; i++)
        {
            float g = a[j, i, 0]; if (g < .05f) continue; float x = T.x0 + (i + .5f) * je, z = T.z0 + (j + .5f) * je; float N(float w, int s) => Bewuchs.Rausch(x * w, z * w, s);
            float moos = g * .85f * W(.40f, .58f, N(.06f, 68) * .35f + N(.21f, 69) * .35f + N(.75f, 70) * .30f) * W(.15f, .5f, plan.Wald(x, z)); a[j, i, 0] = g - moos; a[j, i, 3] += moos;
        } });
        d.SetAlphamaps(0, 0, a);
    }
    /// Merkt sich, wo Wiese ist; das Gras selbst baut MotocrossGras.cs. Nur wenn dessen Shader nicht geht, stehen hier wie früher Gelände-Details bis 58 m:
    /// Gras, hohes Gras am Waldrand und Löwenzahn. offen(x, z) = Anteil Wiese 0…1 (0 = Erde)
    public static void Gras(TerrainData d, Strecke T, Bewuchs plan, System.Func<float, float, float> offen)
    {
        wiese = offen; grund = d.terrainLayers; if (T.frei || T.vorlage.kern is not (Waldkern or Grubenkern)) Flecken(d, T, plan); else if (T.vorlage.kern is Waldkern) Moosdecke(d, T, plan); if (MotocrossGras.Geht) return;
        MotocrossBau.Ordner(Aus); var w = Lies("gras_wiese"); var h = Lies("gras_hoch"); var l = Lies("loewenzahn", "loewenzahn_a"); foreach (var (k, v) in Lies("loewenzahn", "loewenzahn_c")) l[k] = v; const string g1 = "grass_medium_01_", g2 = "grass_medium_02_";
        DetailPrototype D(string n, Mesh m, string stoff, float min, float max) => new() { prototype = Einfach(n, m, Stoffe.Hol(stoff)), usePrototypeMesh = true, useInstancing = true, renderMode = DetailRenderMode.VertexLit, minWidth = min, maxWidth = max, minHeight = min * .85f, maxHeight = max * 1.1f, noiseSpread = .12f, healthyColor = Color.white, dryColor = Color.white, alignToGround = .8f, positionJitter = 1 };
        int A = T.frei ? 2048 : 1024; d.SetDetailScatterMode(DetailScatterMode.InstanceCountMode); d.SetDetailResolution(A, 16); d.detailPrototypes = new[]
        {
            D("gras_1", Bueschel("gras_1", w, 1, .34f, (g1 + "tall_a", 1, 1), (g1 + "tall_b", 1, 1), (g1 + "tiny_a", 5, 1.5f), (g1 + "tiny_f", 5, 1.6f)), "gras_wiese", .8f, 1.35f), D("gras_2", Bueschel("gras_2", w, 2, .34f, (g1 + "tall_c", 2, 1), (g1 + "tiny_a", 4, 1.7f), (g1 + "tiny_e", 6, 1.5f)), "gras_wiese", .8f, 1.35f),
            D("gras_hoch", Bueschel("gras_hoch", h, 3, .25f, (g2 + "c", 1, 1.3f), (g2 + "a", 1, 1.6f)), "gras_hoch", .9f, 1.6f), D("loewenzahn", Bueschel("loewenzahn", l, 4, .3f, ("dandelion_01_a_LOD2", 1, 1), ("dandelion_01_c_LOD2", 1, 1)), "loewenzahn", .8f, 1.2f),
        };
        var a = Enumerable.Range(0, 4).Select(_ => new int[A, A]).ToArray(); var zahl = new int[A, 4]; Parallel.For(0, A, j => { for (int i = 0; i < A; i++)
        {
            float x = T.x0 + (i + .5f) * .5f, z = T.z0 + (j + .5f) * .5f, frei = T.lat[T.Zelle(x, z)] - T.W, o = offen(x, z); if (frei < .5f || o < .05f) continue; o *= 1 - .8f * Mathf.Clamp01((plan.Wald(x, z) - .4f) * 3); if (o < .05f) continue; float p = Bewuchs.Zahl(i, j, 51), q = Bewuchs.Zahl(i, j, 52), dicht = Mathf.Clamp01(.35f + (Bewuchs.Rausch(x * .16f, z * .16f, 6) - .3f) * 1.6f);
            void Setz(int k) { a[k][j, i] = 1; zahl[j, k]++; } if (p < o * dicht * .85f) Setz(q < .5f ? 0 : 1); if (Bewuchs.Zahl(i, j, 53) < o * (.02f + .28f * Mathf.Clamp01((Bewuchs.Rausch(x * .05f, z * .05f, 7) - .55f) * 6))) Setz(2); if (Bewuchs.Zahl(i, j, 54) < o * .07f * Mathf.Clamp01((Bewuchs.Rausch(x * .06f, z * .06f, 8) - .5f) * 6)) Setz(3);
        } });
        var summe = Enumerable.Range(0, 4).Select(k => Enumerable.Range(0, A).Sum(j => zahl[j, k])); for (int k = 0; k < 4; k++) d.SetDetailLayer(0, 0, k, a[k]); Debug.Log($"NATUR Gras: {string.Join(" / ", summe)} Büschel");
    }
}
