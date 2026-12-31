using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Basis.Hub.Editor;
using Object = UnityEngine.Object;

/// Eigene Laubbäume (Rechnung in Laufzeit/Laubbaum.cs) und die Karten ferner Bäume: je Baum ein Bild aus acht Richtungen, das sich zur Kamera dreht (Schlüsselwort MX_KARTE in PflanzeDaten.hlsl).
/// Die Bilder macht unity/werkzeuge/baumkarten/ aus der feinsten Stufe
public static class MotocrossBaeume
{
    const string M = MotocrossBau.Spiel + "/Material/Modelle/", KARTEN = M + "baumkarten/"; static string Aus => MotocrossBau.Aus + "/Natur";
    [Serializable] class Karte { public string id; public float breit; }
    [Serializable] class Liste { public Karte[] karten; }
    static Karte[] karten; static Karte[] Alle => karten ??= File.Exists(KARTEN + "karten.json") ? JsonUtility.FromJson<Liste>(File.ReadAllText(KARTEN + "karten.json")).karten : new Karte[0];

    // ---------- Laubbäume ----------
    /// trocken = staubiges Oliv für die Grube. Sonst liegt der Ton nahe Weiß: Das Zweigbild ist schon in gedecktem Waldgrün gemalt (linear .07/.10/.02). In Unity war Laub giftig (R/G .56, B/G .24, echt etwa .7 und .3): weniger Grün, weniger Durchlicht.
    /// Der trockene Ton ist linear gerechnet, deshalb .gamma: ohne wurde er orange (.15/.10/.04 statt .10/.10/.03)
    static Material Zweig(bool trocken = false) => Stoffe.Gibt(trocken ? "laubzweig_trocken" : "laubzweig") ? Stoffe.Hol(trocken ? "laubzweig_trocken" : "laubzweig") : Stoffe.Lit(trocken ? "laubzweig_trocken" : "laubzweig", Stoffe.Modell(M + "laubzweig/textures/laubzweig", "1k", blatt: true), 1, trocken ? new Color(1.45f, 1.02f, 1.30f).gamma : new(1, .93f, .96f), 0, .22f, .8f, x =>
    {
        x.SetFloat("_Metallic", 0); x.SetFloat("_AlphaCutoffEnable", 1); x.SetFloat("_AlphaCutoff", Stoffe.SCHNITT); x.SetFloat("_DoubleSidedEnable", 1); x.SetFloat("_DoubleSidedNormalMode", 2);
        // Licht scheint durch die Blätter, wie HubSzenenBau.Durchscheinend
        var profil = AssetDatabase.LoadAssetAtPath<DiffusionProfileSettings>("Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipelineResources/FoliageDiffusionProfile.asset"); if (!profil) return;
        x.SetFloat("_MaterialID", 5); x.SetFloat("_TransmissionEnable", 1); x.SetFloat("_TransmissionMask", .42f); x.SetFloat("_Thickness", .7f); HDMaterial.SetDiffusionProfile(x, profil);
    });
    static Material Rinde()
    {
        if (Stoffe.Gibt("laubbaum_rinde")) return Stoffe.Hol("laubbaum_rinde"); string q = RepertoireKatalog.Ordner("rep:laubbaum_gross") + "/textures/laub_rinde_";
        return Stoffe.Lit("laubbaum_rinde", File.Exists(q + "diff.jpg") ? new Stoffe.Satz { farbe = Stoffe.Tex(q + "diff.jpg"), normal = Stoffe.Tex(q + "nor_gl.jpg", normal: true) } : MotocrossNatur.Rinde(), 1, new(.80f, .78f, .74f), 0, .2f);
    }
    /// Ein Laubbaum mit drei Stufen und Karte. meter wie bei MotocrossOrt.Sorten; ohne Karte (Büsche) endet er mit der gröbsten Stufe
    public static (GameObject nah, GameObject weit) Laub(string name, float[] meter, bool trocken = false)
    {
        MotocrossBau.Ordner(Aus); var art = Laubbaum.ARTEN.First(a => a.name == name); var o = new GameObject("laub_" + name + (trocken ? "_trocken" : "")); var st = new List<LOD>(); void Stufe(Mesh m, params Material[] s)
        {
            var t = new GameObject("LOD" + st.Count); t.transform.SetParent(o.transform, false); t.AddComponent<MeshFilter>().sharedMesh = m; var r = t.AddComponent<MeshRenderer>(); r.sharedMaterials = s; st.Add(new LOD(.5f / (st.Count + 1), new Renderer[] { r }) { fadeTransitionWidth = .12f });
        }
        for (int i = 0; i < 3; i++)
        {
            var b = new Laubbaum(art, i); int ab = b.laub.v.Count; var m = new Mesh { name = $"laub_{name}_{i}", indexFormat = ab + b.holz.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(b.laub.v.Concat(b.holz.v).ToList()); m.SetNormals(b.laub.n.Concat(b.holz.n).ToList()); m.SetUVs(0, b.laub.u.Concat(b.holz.u).ToList()); m.subMeshCount = 2; m.SetTriangles(b.laub.d, 0); m.SetTriangles(b.holz.d.Select(x => x + ab).ToList(), 1);
            m.RecalculateTangents(); m.RecalculateBounds(); m.RecalculateUVDistributionMetrics(); Debug.Log($"NATUR laub_{name}_{i}: {(b.laub.d.Count + b.holz.d.Count) / 3} Dreiecke, {m.bounds.size.y:0.0} m hoch"); Stufe(MotocrossBau.Lege(m), Zweig(trocken), Rinde());
        }
        GameObject weit = null; if (Alle.FirstOrDefault(k => k.id == name) is { } karte) { var b = st[0].renderers[0].GetComponent<MeshFilter>().sharedMesh.bounds; var (m, s) = Bild(karte, b.min.y, b.size.y, Vector3.zero, Zweig().GetColor("_BaseColor")); Stufe(m, s); weit = Einzeln(karte.id, m, s); }
        var g = o.AddComponent<LODGroup>(); g.fadeMode = LODFadeMode.CrossFade; g.SetLODs(st.ToArray()); g.RecalculateBounds(); string p = $"{Aus}/{o.name}.prefab"; var nah = PrefabUtility.SaveAsPrefabAsset(o, p); Object.DestroyImmediate(o); MotocrossOrt.Umstufen(nah, meter); return (AssetDatabase.LoadAssetAtPath<GameObject>(p), weit);
    }

    // ---------- Karten ----------
    static GameObject Einzeln(string id, Mesh m, Material s) { var o = new GameObject(id + "_karte"); o.AddComponent<MeshFilter>().sharedMesh = m; var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = s; r.shadowCastingMode = ShadowCastingMode.Off; var p = PrefabUtility.SaveAsPrefabAsset(o, $"{Aus}/{id}_karte.prefab"); Object.DestroyImmediate(o); return p; }
    /// Zwei gekreuzte Flächen, Feld 0 und Feld 2 des Bilds. Der Shader zeigt nur die erste und dreht sie zur Kamera; MotocrossLand backt beide so, wie sie sind, in den fernen Wald
    static (Mesh, Material) Bild(Karte k, float unten, float hoch, Vector3 fuss, Color ton)
    {
        hoch *= 1.01f; float b = k.breit * hoch * .5f; var m = new Mesh { name = k.id + "_karte" }; Vector3 P(float x, float y, float z) => new(fuss.x + x, unten + y * hoch, fuss.z + z);
        m.vertices = new[] { P(b, 0, 0), P(-b, 0, 0), P(b, 1, 0), P(-b, 1, 0), P(0, 0, -b), P(0, 0, b), P(0, 1, -b), P(0, 1, b) }; m.uv = new Vector2[] { new(0, .5f), new(.25f, .5f), new(0, 1), new(.25f, 1), new(.5f, .5f), new(.75f, .5f), new(.5f, 1), new(.75f, 1) };
        m.normals = Enumerable.Repeat(Vector3.up, 8).ToArray(); m.triangles = new[] { 0, 2, 1, 1, 2, 3, 4, 6, 5, 5, 6, 7 }; m.RecalculateTangents(); m.bounds = new Bounds(new(fuss.x, unten + hoch / 2, fuss.z), new(b * 2.1f, hoch, b * 2.1f)); m.RecalculateUVDistributionMetrics();
        return (MotocrossBau.Lege(m), Stoffe.Gibt(k.id + "_karte") ? Stoffe.Hol(k.id + "_karte") : Stoffe.Blatt(k.id + "_karte", new Stoffe.Satz { farbe = Stoffe.TexBlatt($"{KARTEN}{k.id}_karte.png") }, ton, .05f));
    }
    /// Bäume verschwinden nie. Die letzte Stufe endete bei 260 bis 420 m mal Größe des Baums, und Unity blendet schon auf den letzten 15 % der Bildhöhe aus: Ein kleiner Baum am anderen Rand der Grube (170 bis 400 m)
    /// war deshalb dauerhaft halb weggerastert, das waren die „Kiefern aus Punkten“. Mit der Deckkraft der Bilder hatte es nichts zu tun. Eine Karte sind vier Dreiecke
    static void Bleibt(Natur n)
    {
        foreach (var f in n.vorlagen.Where(v => v.art == Art.Fichte).SelectMany(v => v.formen).Distinct())
        {
            string p = AssetDatabase.GetAssetPath(f); var o = PrefabUtility.LoadPrefabContents(p);
            if (o.TryGetComponent<LODGroup>(out var g)) { var st = g.GetLODs(); st[^1].screenRelativeTransitionHeight = .001f; st[^1].fadeTransitionWidth = 0; g.SetLODs(st); PrefabUtility.SaveAsPrefabAsset(o, p); } PrefabUtility.UnloadPrefabContents(o);
        }
    }
    /// Tauscht bei allen Bäumen die letzte Stufe gegen die neue Karte: Die alten waren drei gekreuzte Flächen ohne Lücken zwischen den Ästen. Welches Bild dazugehört, sagt der Name des alten Materials (…_fern)
    public static void Tausche(Natur n)
    {
        Bleibt(n);
        if (!MotocrossGras.Geht || Alle.Length == 0) return; var neu = new Dictionary<string, GameObject>();
        foreach (var v in n.vorlagen.Where(v => v.art == Art.Fichte)) for (int i = 0; i < v.formen.Length; i++)
        {
            string p = AssetDatabase.GetAssetPath(v.formen[i]); if (!neu.TryGetValue(p, out var weit))
            {
                var o = PrefabUtility.LoadPrefabContents(p); if (o.TryGetComponent<LODGroup>(out var g) && g.GetLODs() is { Length: > 1 } st && st[^1].renderers.FirstOrDefault() is MeshRenderer alt)
                {
                    string name = alt.sharedMaterial ? alt.sharedMaterial.name : ""; // Die junge Fichte gibt es zweimal unter demselben Namen: eigen (Vorlage heißt so) und im Repertoire (rep_…)
                    var k = Alle.FirstOrDefault(k => k.id.StartsWith("rep_") && name.Contains(k.id[4..] + "_fern") && v.formen[i].name != k.id[4..]) ?? Alle.FirstOrDefault(k => name.Contains(k.id + "_fern")); var fein = (MeshRenderer)st[0].renderers[0]; var zweig = fein.sharedMaterials.FirstOrDefault(m => m && m.name.Contains("zweige"));
                    if (k != null && zweig)
                    {
                        var lage = o.transform.worldToLocalMatrix * fein.transform.localToWorldMatrix; var netz = fein.GetComponent<MeshFilter>().sharedMesh; float unten = 1e9f, oben = -1e9f; foreach (var x in netz.vertices) { float y = lage.MultiplyPoint3x4(x).y; unten = Mathf.Min(unten, y); oben = Mathf.Max(oben, y); }
                        var (m, s) = Bild(k, unten, oben - unten, Vector3.zero, zweig.GetColor("_BaseColor")); alt.transform.localPosition = Vector3.zero; alt.transform.localRotation = Quaternion.identity; alt.transform.localScale = Vector3.one; alt.GetComponent<MeshFilter>().sharedMesh = m; alt.sharedMaterials = new[] { s }; alt.shadowCastingMode = ShadowCastingMode.Off;
                        PrefabUtility.SaveAsPrefabAsset(o, p); weit = Einzeln(k.id, m, s);
                    }
                    else if (!name.Contains("_karte")) Debug.LogWarning($"NATUR keine Baumkarte für {v.formen[i].name} ({name})");
                }
                PrefabUtility.UnloadPrefabContents(o); neu[p] = weit;
            }
            if (weit && v.weit != null && i < v.weit.Length) v.weit[i] = weit;
        }
    }
}
