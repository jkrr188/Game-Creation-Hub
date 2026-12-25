using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object = UnityEngine.Object;

/// Baut die Schauplätze aus Assets/Daten/haeuserkampf/strasse-<id>.json komplett neu, je Einsatz eine Szene (Liste und Werte: Schauplatz.cs).
///   Menü „Häuserkampf / Alle Schauplätze neu bauen“ oder Unity -batchmode -executeMethod Strasse.Bauen [-einsatz m2]
/// Alles Erzeugte landet in Assets/Erzeugt (nicht im Repo). Gleiche Daten → gleiche Straße.
public static partial class Strasse
{
    public const string Szene = Materialien.Spiel + "/Strasse.unity"; const float KANTE = .15f, HB = 5.5f, GW = 3.4f, AUSSEN = 128;
    static Transform welt; static NetzLager lager; static readonly Dictionary<string, (Mesh m, Material[] mat)> teile = new(); static readonly Dictionary<string, Material[]> modellMat = new(); static JObject D; static float[] sx, sz;

    static Vector3 V(JToken t) => new((float)t[0], (float)t[1], (float)t[2]);
    static Material[] Mats(string[] n) => n.Select(Materialien.Hol).ToArray();
    static Mesh Ablegen(Mesh m) { if (m.uv.Length > 0 && !m.name.StartsWith("Rauch") && m.name != "Feuer") m.RecalculateUVDistributionMetrics(); /* sonst lädt Unity zu unscharfe Texturstufen */ AssetDatabase.AddObjectToAsset(m, lager); return m; }
    static (Mesh, Material[]) Fest(string name, Netz n, bool lod = false) { var m = n.AlsMesh(name, out var mats); if (lod && m.vertexCount > 300) try { MeshLodUtility.GenerateMeshLods(m, 5); } catch (Exception e) { Debug.LogWarning("STRASSE LOD " + name + ": " + e.Message); } return (Ablegen(m), Mats(mats)); }
    static (Mesh m, Material[] mat) Teil(string name, Func<Netz> bau) { if (!teile.TryGetValue(name, out var t) || !t.m) teile[name] = t = Gemeinsam(() => Fest(name, bau(), true)); return t; }

    static GameObject Setze(string name, (Mesh m, Material[] mat) t, Vector3 p, Quaternion q, Transform eltern, float skala = 1, bool schatten = true)
    {
        var o = new GameObject(name); o.transform.SetParent(eltern, false); o.transform.SetPositionAndRotation(p, q); if (skala != 1) o.transform.localScale = Vector3.one * skala; o.AddComponent<MeshFilter>().sharedMesh = t.m; var r = o.AddComponent<MeshRenderer>(); r.sharedMaterials = t.mat; r.shadowCastingMode = schatten ? ShadowCastingMode.On : ShadowCastingMode.Off; return o;
    }
    static GameObject Setze(string name, (Mesh, Material[]) t, Vector3 p, float yaw, Transform e, float s = 1, bool schatten = true) => Setze(name, t, p, Quaternion.Euler(0, yaw, 0), e, s, schatten);
    static Transform Gruppe(string n) { var o = new GameObject(n); o.transform.SetParent(welt); return o.transform; }
    static void Kasten(GameObject o, Vector3 m, Vector3 g) { var b = o.AddComponent<BoxCollider>(); b.center = m; b.size = g; }

    static void Fleck(Transform e, string mat, Vector3 p, Vector3 richtung, Vector2 g, float dreh, Rect uv, float tiefe = .3f, float weit = 70)
    {
        var o = new GameObject(mat); o.transform.SetParent(e, false); o.transform.SetPositionAndRotation(p, Quaternion.LookRotation(-richtung, Mathf.Abs(richtung.y) > .9f ? Vector3.forward : Vector3.up) * Quaternion.Euler(0, 0, dreh)); var d = o.AddComponent<DecalProjector>(); d.material = Materialien.Hol(mat); d.size = new Vector3(g.x, g.y, tiefe * 2); d.pivot = Vector3.zero; d.uvScale = uv.size; d.uvBias = uv.position; d.drawDistance = weit; d.fadeScale = .85f; d.startAngleFade = 60; d.endAngleFade = 85;
    }

    // ---------- Boden ----------
    static float Woelb(float x, float z) { float h = 0; foreach (var c in sx) h = Mathf.Max(h, 1 - Mathf.Pow((x - c) / HB, 2)); foreach (var c in sz) h = Mathf.Max(h, 1 - Mathf.Pow((z - c) / HB, 2)); return Mathf.Max(0, h) * .075f; }
    static float P(float x, float z, float f, float s) => Mathf.PerlinNoise(x * f + s, z * f + s * 1.7f);
    static void Boden()
    {
        var e = Gruppe("Boden"); var N = new Netz();
        void Stueck(float x0, float x1, float z0, float z1, string mat, float y)
        {
            int nx = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / 1f)), nz = Mathf.Max(1, Mathf.RoundToInt((z1 - z0) / 1f)); var ix = new int[nx + 1, nz + 1]; bool str = mat == "fahrbahn";
            for (int i = 0; i <= nx; i++) for (int j = 0; j <= nz; j++)
            {
                float x = Mathf.Lerp(x0, x1, i / (float)nx), z = Mathf.Lerp(z0, z1, j / (float)nz), h = str ? Woelb(x, z) + (P(x, z, .35f, 3) - .5f) * .03f : y + (P(x, z, .5f, 9) - .5f) * .02f, rinne = str ? 1 - Mathf.Clamp01(Woelb(x, z) / .045f) : 0;
                N.farbe = str ? new Color(Mathf.Clamp01(P(x, z, .045f, 21) * 6 - 2.9f), Mathf.Clamp01(rinne * 1.0f + P(x, z, .06f, 5) * 1.6f - .62f + W.pfuetzen), Mathf.Clamp01(.35f + rinne * .6f), 1) : new Color(Mathf.Clamp01(P(x, z, .09f, 2) * 2.4f - .8f), .5f, .8f, 1);
                const float d = .3f; var nn = str ? new Vector3(-(Woelb(x + d, z) - Woelb(x - d, z)) / (2 * d), 1, -(Woelb(x, z + d) - Woelb(x, z - d)) / (2 * d)).normalized : Vector3.up; ix[i, j] = N.Ecke(new(x, h, z), nn, new(x, z));
            }
            for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++) { N.Dreieck(mat, ix[i, j], ix[i, j + 1], ix[i + 1, j]); N.Dreieck(mat, ix[i + 1, j], ix[i, j + 1], ix[i + 1, j + 1]); } N.farbe = Color.white;
        }
        void Raus(string n, bool koll) { var o = Setze(n, Nass(koll ? Fest(n, N) : Block(n, N)), Vector3.zero, 0f, e, 1, false); if (koll) o.AddComponent<MeshCollider>().sharedMesh = o.GetComponent<MeshFilter>().sharedMesh; N = new Netz(); }
        for (int i = 0; i < sx.Length; i++) { for (float z = -AUSSEN; z < AUSSEN; z += 64) { Stueck(sx[i] - HB, sx[i] + HB, z, z + 64, "fahrbahn", 0); Raus($"Fahrbahn L{i} {z}", true); } }
        var xs = new List<float> { -AUSSEN }; foreach (var c in sx) { xs.Add(c - HB); xs.Add(c + HB); } xs.Add(AUSSEN); var zs = new List<float> { -AUSSEN }; foreach (var c in sz) { zs.Add(c - HB); zs.Add(c + HB); } zs.Add(AUSSEN);
        foreach (var c in sz) for (int i = 0; i < xs.Count; i += 2) { Stueck(xs[i], xs[i + 1], c - HB, c + HB, "fahrbahn", 0); Raus($"Fahrbahn Q{c:0} {i}", true); }
        var z1 = new Zufall(11); for (int i = 0; i < xs.Count; i += 2) for (int j = 0; j < zs.Count; j += 2)
        {   // Blöcke: Gehweg und Hof auf Bordsteinhöhe, Granitsteine am Rand
            float a = xs[i], b = xs[i + 1], c = zs[j], d = zs[j + 1]; const float K = .16f; Stueck(a + K, b - K, c + K, d - K, "gehweg", KANTE); N.Flaeche("dunkel", new(a + .01f, .1f, c + .01f), new(a + .01f, .1f, d - .01f), new(b - .01f, .1f, d - .01f), new(b - .01f, .1f, c + .01f), Vector3.up); // Fugen am Bordstein schließen
            void Reihe(Vector3 p, Vector3 r, float l) { int n = Mathf.RoundToInt(l / 1.05f); float s = l / n; for (int k = 0; k < n; k++) { if (z1.Ja(.012f)) continue; N.versatz = new(z1.Z(0, 9), z1.Z(0, 9)); N.Push(Matrix4x4.TRS(p + r * s * (k + .5f) + Vector3.up * z1.Z(-.012f, .008f), Quaternion.LookRotation(r) * Quaternion.Euler(z1.Z(-.5f, .5f), z1.Z(-.4f, .4f), z1.Z(-1.5f, 1.5f)), Vector3.one)); N.Kasten("bordstein", new(0, KANTE / 2 - .06f, 0), new(K, KANTE + .13f, s - .012f), .006f); N.Pop(); } N.versatz = default; }
            if (a > -AUSSEN) Reihe(new(a + K / 2, 0, c), Vector3.forward, d - c); if (b < AUSSEN) Reihe(new(b - K / 2, 0, c), Vector3.forward, d - c); if (c > -AUSSEN) Reihe(new(a, 0, c + K / 2), Vector3.right, b - a); if (d < AUSSEN) Reihe(new(a, 0, d - K / 2), Vector3.right, b - a);
            Raus($"Block {i / 2}{j / 2}", false); var o = new GameObject("Block-Koll"); o.transform.SetParent(e); Kasten(o, new((a + b) / 2, KANTE - 1, (c + d) / 2), new(b - a, 2, d - c));
        }
    }

    // ---------- Häuser ----------
    struct Platz { public Vector3 p; public float w, t, yaw; public bool haupt; public int etagen; public JObject innen; }
    static void Haeuser()
    {
        var e = Gruppe("Häuser"); var L = D["haeuser"].Select(h => new Platz { p = V(h["ort"]), w = (float)h["breite"], t = (float)h["tiefe"], yaw = (float)h["yaw"], haupt = true, innen = h["innen"] as JObject }).ToList(); int echte = L.Count; var z = new Zufall(5);
        // Kulisse: Häuserring um die Karte, die Straßen laufen dazwischen weiter
        void Reihe(Vector3 a, Vector3 r, float l, float yaw, float t) { int n = Mathf.Max(1, Mathf.RoundToInt(l / 12)); for (int i = 0; i < n; i++) L.Add(new Platz { p = a + r * (l / n * (i + .5f)) - Quaternion.Euler(0, yaw, 0) * Vector3.forward * (t / 2), w = l / n, t = t, yaw = yaw }); }
        const float T = 11, R = HB + GW; foreach (var s in new[] { -1, 1 })
        {
            var gx = new List<float> { -118 }; foreach (var c in sx) { gx.Add(c - R); gx.Add(c + R); } gx.Add(118); var gz = new List<float> { -118 }; foreach (var c in sz) { gz.Add(c - R); gz.Add(c + R); } gz.Add(118); float zr = (s > 0 ? sz.Max() : sz.Min()) + s * R, xr = (s > 0 ? sx.Max() : sx.Min()) + s * R;
            for (int i = 0; i < gx.Count; i += 2) { Reihe(new(gx[i], 0, zr), Vector3.right, gx[i + 1] - gx[i], s > 0 ? 180 : 0, T); if (i > 0) Reihe(new(gx[i], 0, s > 0 ? zr + T : zr - T - 14), Vector3.forward, 14, -90, T); if (i < gx.Count - 2) Reihe(new(gx[i + 1], 0, s > 0 ? zr + T : zr - T - 14), Vector3.forward, 14, 90, T); }
            for (int i = 2; i < gz.Count - 2; i += 2) { Reihe(new(xr, 0, gz[i]), Vector3.forward, gz[i + 1] - gz[i], s > 0 ? -90 : 90, T); Reihe(new(s > 0 ? xr + T : xr - T - 14, 0, gz[i]), Vector3.right, 14, 180, T); Reihe(new(s > 0 ? xr + T : xr - T - 14, 0, gz[i + 1]), Vector3.right, 14, 0, T); }
        }
        bool Drin(Vector3 q, int ohne) { for (int i = 0; i < L.Count; i++) { if (i == ohne) continue; var l = Quaternion.Euler(0, -L[i].yaw, 0) * (q - L[i].p); if (Mathf.Abs(l.x) < L[i].w / 2 && Mathf.Abs(l.z) < L[i].t / 2) return true; } return false; }
        float ZurStrasse(Vector3 q) { float d = 99; foreach (var c in sx) d = Mathf.Min(d, Mathf.Abs(q.x - c)); foreach (var c in sz) d = Mathf.Min(d, Mathf.Abs(q.z - c)); return d; }
        // Granatlöcher an der Straße des Spielers (X ≈ 25,8), wo man sie sieht
        var loch = new HashSet<int>(); foreach (var (hx, hz) in W.loecher) { int b = -1; float bd = 1e9f; for (int i = 0; i < echte; i++) { if (L[i].innen != null) continue; var f = L[i].p + Quaternion.Euler(0, L[i].yaw, 0) * Vector3.forward * L[i].t / 2; float d = Vector2.Distance(new(f.x, f.z), new(hx, hz)); if (d < bd) { bd = d; b = i; } } loch.Add(b); }
        int nF = 0; for (int i = 0; i < L.Count; i++)
        {
            var h = L[i]; if (h.innen != null) { Begehbar(h, i, e); continue; } float nahe = W.Nah(h.p, 20) ? 1 : 0; float schaden = loch.Contains(i) ? .95f : (z.Z(.12f, .55f) + nahe * .12f) * W.schaden; var q = Quaternion.Euler(0, h.yaw, 0); var seiten = new int[4];
            for (int s = 0; s < 4; s++) { var d = Quaternion.Euler(0, s * 90, 0) * Vector3.forward; var m = h.p + q * (d * ((s % 2 == 0 ? h.t : h.w) / 2 + .8f)); seiten[s] = Drin(m, i) ? 1 : ZurStrasse(m) < R + .2f ? 2 : 1; }
            seiten[0] = 2; int offen = loch.Contains(i) ? z.I(1, 3) : 0; var H = Hausnetz(h, seiten, i, schaden, offen); var wo = h.p + Vector3.up * KANTE; var o = Setze($"Haus {i}", H.netz, wo, h.yaw, e); Kasten(o, new(0, H.Hoehe / 2, 0), new(h.w, H.Hoehe, h.t));
            if (!h.haupt || !W.Nah(h.p, 32))
            {   // abseits der Spielerstraße wirft ein einfacher Klotz den Schatten, nicht jede Fensterbank
                o.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off; float hh = H.Hoehe; var k = Setze("Schattenklotz", Teil($"Klotz {h.w:0.0} {h.t:0.0} {hh:0.0}", () => { var K = new Netz(); K.Kasten("dunkel", new(0, hh / 2, 0), new(h.w + .02f, hh, h.t - .1f)); K.Kasten("dunkel", new(0, hh + 1.2f, 0), new(h.w + .02f, 2.4f, h.t * .55f)); return K; }), wo, h.yaw, o.transform); k.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
            foreach (var s in H.stuecke)
            {
                (Mesh, Material[]) t; int v = s.variante; bool warm = v % 17 == 3;
                switch (s.art)
                {
                    case "fenster": { int art = v < 14 ? 8 : v < 22 ? 9 : v < 29 ? 10 : warm ? (v % 2 == 0 ? 3 : 7) : new[] { 0, 1, 2, 4, 5, 6 }[v % 6], r = (i * 7) % 3; if (!h.haupt && art is 8 or 9) art = 2; t = Teil($"Fenster {art} {r}", () => Haus.Fenster(art, r, art)); break; }
                    case "tuer": case "tor": { int a = v % 3; bool tor = s.art == "tor"; t = Teil($"{s.art} {a}", () => Haus.Tuer(tor, a)); break; }
                    case "laden": { int a = v < 34 ? 4 : v < 60 ? 3 : v % 3; t = Teil($"Laden {a}", () => Haus.Laden(a, 40 + a)); break; }
                    case "balkon": { int a = v % 2; t = Teil($"Balkon {a}", () => Haus.Balkon(a)); break; }
                    default: { int a = v % 4; t = Teil($"Markise {a}", () => Haus.Markise(a % 2, a)); break; }
                }
                Setze(s.art, t, s.p, s.yaw, o.transform, 1, s.art is "balkon" or "markise").transform.SetLocalPositionAndRotation(s.p, Quaternion.Euler(0, s.yaw, 0)); nF++;
            }
            if (h.haupt) foreach (var f in H.flecken) Fleck(o.transform, f.mat, wo + q * f.p, q * f.richtung, f.g, f.dreh, f.uv, .22f, f.mat == "d_einschuss" ? 45 : 90);
            foreach (var l in H.loecher) { var p = wo + q * l + q * Vector3.forward * .75f; int k = i % 3; Setze("Schutt", Teil($"Haufen {k}", () => Requisiten.Haufen(2.0f, 1.15f, .95f, 70 + k, 170)), p, h.yaw, o.transform); Brocken(o.transform, p, h.yaw, new(2, .95f, 1.15f), 14, 500 + i * 7); Setze("Streu", Teil($"Streu {k}", () => Requisiten.Streu(2.2f, 220, 80 + k)), p + q * Vector3.forward * 1.6f, i * 40f, o.transform, 1.2f); }
        }
        Debug.Log($"STRASSE Häuser: {echte} aus den Daten, {L.Count - echte} Kulisse, {nF} Einzelteile, Löcher {loch.Count}");
    }

    // ---------- Fertige CC0-Modelle ----------
    static Material[] modell(string id, int n) => Enumerable.Repeat(Materialien.Hol("ph_" + id), n).ToArray();
    static readonly Dictionary<string, (Mesh, Material[], Bounds)[]> modelle = new();
    /// Ganzes Modell als ein Netz, auf den Boden gestellt und mittig; nur die feinste Stufe (Unity rechnet die gröberen selbst). „…_rust…“ ist eine zweite Fassung.
    static (Mesh m, Material[] mat, Bounds b)[] Modell(string id)
    {
        if (modelle.TryGetValue(id, out var l)) return l; string p = $"{Materialien.Spiel}/CC0/{id}/{id}.fbx"; if (AssetImporter.GetAtPath(p) is ModelImporter im && (im.materialImportMode != ModelImporterMaterialImportMode.None || !im.isReadable)) { im.materialImportMode = ModelImporterMaterialImportMode.None; im.isReadable = true; im.importAnimation = false; im.SaveAndReimport(); }
        var g = AssetDatabase.LoadAssetAtPath<GameObject>(p); var aus = new List<(Mesh, Material[], Bounds)>();
        foreach (var gr in g.GetComponentsInChildren<MeshFilter>().Where(f => !System.Text.RegularExpressions.Regex.IsMatch(f.name, "LOD[1-9]")).GroupBy(f => f.name.Contains("_rust")))
        {
            var m = new Mesh { name = id, indexFormat = IndexFormat.UInt32 }; m.CombineMeshes(gr.SelectMany(f => Enumerable.Range(0, f.sharedMesh.subMeshCount).Select(k => new CombineInstance { mesh = f.sharedMesh, subMeshIndex = k, transform = f.transform.localToWorldMatrix })).ToArray(), true, true); m.RecalculateBounds(); var b = m.bounds; var c = new Vector3(b.center.x, b.min.y, b.center.z);
            m.vertices = m.vertices.Select(x => x - c).ToArray(); m.RecalculateBounds(); m.RecalculateTangents(); try { if (m.vertexCount > 400) MeshLodUtility.GenerateMeshLods(m, 5); } catch { } Gemeinsam(() => Ablegen(m)); aus.Add((m, modell(id, 1), m.bounds));
        }
        Debug.Log($"STRASSE Modell {id}: " + string.Join(", ", aus.Select(x => $"{x.Item3.size.x:0.00}×{x.Item3.size.y:0.00}×{x.Item3.size.z:0.00} ({x.Item1.vertexCount})"))); return modelle[id] = aus.ToArray();
    }
    static GameObject Stell(string id, int teil, Vector3 p, Quaternion q, Transform e, float s = 1) { var m = Modell(id); var t = m[teil % m.Length]; return Setze(id, (t.m, t.mat), p, q, e, s); }
    static GameObject Stell(string id, int teil, Vector3 p, float yaw, Transform e, float s = 1) => Stell(id, teil, p, Quaternion.Euler(0, yaw, 0), e, s);

    // ---------- Gescannte Brocken aus dem Repertoire ----------
    static readonly Dictionary<string, (Mesh m, Material[] mat)[]> gescannt = new();
    static (Mesh m, Material[] mat)[] Gescannt(string id)
    {
        if (gescannt.TryGetValue(id, out var t) && t.All(x => x.m)) return t;
        string o = $"Assets/Basis/Repertoire/Eigen/{id}/", b = o + "textures/" + id; var liste = new List<(Mesh, Material[])>();
        var satz = new Stoffe.Satz { farbe = Stoffe.Tex(b + "_diff.jpg"), normal = Stoffe.Tex(b + "_nor_gl.jpg", normal: true), maske = Stoffe.Maske(id, $"{Materialien.Aus}/Texturen/{id}_maske.png", () => { var p = Stoffe.Pixel(b + "_arm.jpg", out int w, out int h); for (int i = 0; i < p.Length; i++) { var c = p[i]; p[i] = new Color32(c.b, c.r, 0, (byte)(255 - c.g)); } return (p, w, h); }) };
        var stoff = Stoffe.Lit("rep_" + id, satz, 1, new Color(.92f, .87f, .8f), 0, .8f);
        foreach (var f in AssetDatabase.LoadAssetAtPath<GameObject>(o + id + ".fbx").GetComponentsInChildren<MeshFilter>(true))
        {
            if (System.Text.RegularExpressions.Regex.IsMatch(f.name, "_LOD[1-9]")) continue;
            var m = new Mesh { name = "Rep " + f.name, indexFormat = IndexFormat.UInt32 }; var q = f.sharedMesh; m.CombineMeshes(Enumerable.Range(0, q.subMeshCount).Select(i => new CombineInstance { mesh = q, subMeshIndex = i, transform = f.transform.localToWorldMatrix }).ToArray(), true, true);
            var mitte = m.bounds.center; mitte.y = m.bounds.min.y; m.vertices = m.vertices.Select(x => x - mitte).ToArray(); m.RecalculateBounds(); try { MeshLodUtility.GenerateMeshLods(m, 6); } catch (Exception e) { Debug.LogWarning("STRASSE LOD " + f.name + ": " + e.Message); }
            liste.Add((Gemeinsam(() => Ablegen(m)), new[] { stoff }));
        }
        Debug.Log($"STRASSE Rep {id}: " + string.Join(", ", liste.Select(x => $"{x.Item1.bounds.size} {x.Item1.GetIndexCount(0) / 3}"))); return gescannt[id] = liste.ToArray();
    }
    /// Verteilt n große Brocken auf und um einen Schutthaufen (Halbachsen g.x und g.z, Höhe g.y)
    static void Brocken(Transform e, Vector3 p, float yaw, Vector3 g, int n, int saat)
    {
        var z = new Zufall(saat);
        for (int i = 0; i < n; i++)
        {
            string id = i == 0 ? "betonplatte_gebrochen" : i % 5 == 1 ? "bretter_zersplittert" : i % 2 == 0 ? "ziegelbrocken" : "betonbrocken"; var s = Gescannt(id); var t = s[z.I(0, s.Length)]; float w = z.Z(0, 6.28f), d = Mathf.Lerp(.15f, 1.25f, Mathf.Sqrt(z.Z())), gross = Mathf.Max(t.m.bounds.size.x, t.m.bounds.size.z), soll = Mathf.Min(gross, id switch { "betonplatte_gebrochen" => 1.1f, "bretter_zersplittert" => 1.2f, "ziegelbrocken" => .3f, _ => .5f }) * z.Z(.75f, 1.15f);
            var o = p + Quaternion.Euler(0, yaw, 0) * new Vector3(Mathf.Cos(w) * d * g.x, 0, Mathf.Sin(w) * d * g.z); o.y += g.y * Mathf.Pow(Mathf.Clamp01(1 - d), .8f) - .02f; float kipp = d < 1 ? 28 : 7;
            Setze("Brocken", t, o, Quaternion.Euler(z.Z(-kipp, kipp), z.Z(0, 360), z.Z(-kipp, kipp)), e, soll / gross);
        }
    }

    // ---------- Autos ----------
    static readonly List<(Vector3 p, float g)> feuer = new();
    static readonly List<Kampf.Fahrzeug> scharf = new();
    static void AutosSetzen()
    {
        var e = Gruppe("Autos"); var z = new Zufall(77); var quelle = autoQuelle; var netze = autoNetze; int i = 0, hell = 0;
        var heil = new List<(GameObject o, string quelle, string lack, float leben)>();
        foreach (var a in D["autos"])
        {
            i++; string art = (string)a["art"]; bool wrack = (bool)a["wrack"], streife = (bool)a["streife"], schuss = art.EndsWith("_schuss"); float L = (float)a["laenge"], B = (float)a["breite"]; string g = art.StartsWith("klein") ? "klein" : art.StartsWith("kombi") ? "kombi" : "auto";
            var p = V(a["ort"]); p.y = Woelb(p.x, p.z); float yaw = (float)a["yaw"];
            if (g == "kombi" && !wrack && !schuss && z.Ja(.12f)) { var o1 = Stell("covered_car", 0, p, yaw, e); Kasten(o1, new(0, .7f, 0), new(1.9f, 1.4f, 4.5f)); continue; }
            string f = g == "klein" ? z.Aus("kleinwagen_a", "klein") : g == "kombi" ? z.Aus("kleinwagen_b", "limousine_b") : z.Aus("limousine_a", "limousine_b"); if (streife) f = "limousine_a"; int zu = wrack ? 2 : schuss ? 1 : 0, var = zu == 0 ? 0 : z.I(0, 2); float ziel = f == "kleinwagen_b" ? 4.0f : L; string key = $"{f} {ziel} {zu} {var}";
            if (!netze.TryGetValue(key, out var n)) { string q = $"{f} {ziel}"; if (!quelle.TryGetValue(q, out var t)) quelle[q] = t = Autos.Lies($"{Materialien.Spiel}/CC0/autos/{f}.glb", ziel, B); var m = Autos.Baue(t, "Auto " + key, zu, (int)Bauart("Auto " + key, 300 + netze.Count)[0], out var mats); netze[key] = n = (Gemeinsam(() => Ablegen(m)), mats); }
            string lack = streife ? "lack_streife" : "lack" + z.I(0, Materialien.Lacke.Length); var o = Setze($"Auto {i} {art}", (n.Item1, n.Item2.Select(x => Materialien.Hol(x == "lack" ? lack : x)).ToArray()), p, yaw, e); Kasten(o, new(0, .72f, 0), new(B, 1.44f, ziel));
            if (streife) { var b = Setze("Blaulicht", Teil("Blaulicht", () => { var N = new Netz(); N.Kasten("kunststoff", new(0, .03f, 0), new(1.15f, .05f, .24f), .015f); foreach (var s in new[] { -1, 1 }) N.Kasten("blaulicht", new(s * .38f, .10f, 0), new(.36f, .11f, .22f), .035f); N.Kasten("kunststoff", new(0, .09f, 0), new(.36f, .08f, .2f), .02f); return N; }), p + Vector3.up * (n.Item1.bounds.max.y - .02f), yaw, o.transform); }
            if (wrack) { Fleck(e, "d_brand", p + Vector3.up * .05f, Vector3.up, new(4.2f, 5.6f), yaw, new Rect(0, 0, 1, 1)); if (z.Ja(.16f)) { feuer.Add((p + Quaternion.Euler(0, yaw, 0) * new Vector3(0, .75f, 1.25f), .8f)); hell++; } }
            else heil.Add((o, $"{f} {ziel}", lack, (float?)a["leben"] ?? 420));
            if (!wrack && z.Ja(.3f)) Fleck(e, "d_brand", p + Vector3.up * .05f, Vector3.up, Vector2.one * z.Z(.6f, 1.3f), z.Z(0, 360), new Rect(0, 0, 1, 1), .2f, 40);
        }
        // Jedes heile Auto kann in die Luft gehen. Die Wracks dazu entstehen erst jetzt, damit die Straße genauso aussieht wie vorher
        foreach (var (o, q, lack, leben) in heil)
        {
            string key = q + " 2 0";
            if (!netze.TryGetValue(key, out var n)) { var m = Autos.Baue(quelle[q], "Auto " + key, 2, (int)Bauart("Auto " + key, 300 + netze.Count)[0], out var mats); netze[key] = n = (Gemeinsam(() => Ablegen(m)), mats); }
            scharf.Add(SpielBau.Scharf(o, leben, n.Item1, n.Item2.Select(x => Materialien.Hol(x == "lack" ? lack : x)).ToArray()));
        }
        Debug.Log($"STRASSE Autos: {i}, Netze {netze.Count}, brennend {hell}, explosiv {scharf.Count}");
    }

    // ---------- Deckung, Szenen, Laternen ----------
    static void DeckungSetzen()
    {
        var e = Gruppe("Deckung"); var z = new Zufall(19); int n = 0;
        foreach (var d in D["deckung"])
        {
            n++; string art = (string)d["art"]; float w = (float)d["breite"], t = (float)d["tiefe"], yaw = (float)d["yaw"]; var p = V(d["ort"]); p.y = Mathf.Max(ImBlock(p) ? KANTE : 0, Woelb(p.x, p.z)); GameObject o = null; int k = n % 3;
            if (art == "betonsperre") { string id = n % 2 == 0 ? "concrete_road_barrier" : "concrete_road_barrier_02"; var b = Modell(id)[0].b.size; bool quer = b.z > b.x; int st = Mathf.Max(1, Mathf.RoundToInt(w / Mathf.Max(b.x, b.z))); for (int i = 0; i < st; i++) o = Stell(id, 0, p + Quaternion.Euler(0, yaw, 0) * Vector3.right * ((i - (st - 1) / 2f) * w / st), yaw + (quer ? 90 : 0) + z.Z(-3, 3), e, w / st / Mathf.Max(b.x, b.z)); }
            else if (art == "sandsaecke") o = Setze(art, Teil("Säcke 24", () => Requisiten.Sandsaecke(2.4f, 1.05f, 31)), p, yaw, e);
            else if (Mathf.Approximately(w, 2)) o = Setze("Säcke", Teil("Säcke 20 " + k, () => Requisiten.Sandsaecke(2, 1.05f, 32 + k)), p, yaw, e);
            else if (Mathf.Approximately(w, .5f)) o = Setze("Säcke", Teil("Säcke 14", () => Requisiten.Sandsaecke(1.4f, .75f, 39)), p, yaw + 90, e);
            else if (Mathf.Approximately(w, 2.5f)) { o = Setze("Barrikade", Teil("Barrikade 25 " + k, () => Requisiten.Barrikade(2.5f, 1.25f, 50 + k)), p, yaw, e); Stell("old_tyre", 0, p + Quaternion.Euler(0, yaw, 0) * new Vector3(.6f, .1f, .6f), Quaternion.Euler(90, yaw, 0), e); }
            else if (Mathf.Approximately(w, .58f)) { o = Stell("barrel_03", 0, p, z.Z(0, 360), e); Kasten(o, new(0, .45f, 0), new(.6f, .9f, .6f)); feuer.Add((p + Vector3.up * .82f, .45f)); }
            else if (Mathf.Approximately(w, 1.7f)) o = Setze("Schutt", Teil("Haufen P" + k, () => Requisiten.Haufen(1.1f, 1.75f, 1.1f, 60 + k, 150)), p, yaw, e); if (Mathf.Approximately(w, 1.7f)) Brocken(e, p, yaw, new(1.1f, 1.1f, 1.75f), 14, 900 + n);
            if (o && !o.GetComponent<Collider>()) { var b = o.GetComponent<MeshFilter>().sharedMesh.bounds; Kasten(o, b.center, b.size * .9f); }
        }
        foreach (var s in D["szenen"])
        {
            if (Besonders(s, e)) continue; string art = (string)s["art"]; var p = V(s["ort"]); p.y = Woelb(p.x, p.z); float yaw = (float)s["yaw"]; var q = Quaternion.Euler(0, yaw, 0); var wagen = Teil("Mannschaftswagen", () => Requisiten.Wagen(8)); GameObject o;
            switch (art)
            {
                case "gekippt": o = Setze(art, wagen, p + Vector3.up * 1.0f + q * new Vector3(-1.2f, 0, 0), q * Quaternion.Euler(0, 0, 90), e); Kasten(o, new(0, 1.3f, 0), new(2, 2.5f, 5.3f)); feuer.Add((p + q * new Vector3(1.6f, 1.2f, -1.1f), 1.3f)); feuer.Add((p + q * new Vector3(-2, .5f, 1), .8f)); foreach (var x in new[] { -4.6f, 4.4f }) Setze("Barrikade", Teil("Barrikade 40", () => Requisiten.Barrikade(4, 1.6f, 57)), p + q * new Vector3(x, 0, .3f), yaw + x, e); break;
                case "transporter": o = Setze(art, wagen, p, yaw, e); Kasten(o, new(0, 1.25f, 0), new(2.05f, 2.5f, 5.4f)); feuer.Add((p + q * new Vector3(0, 1.35f, .9f), 1.5f)); feuer.Add((p + q * new Vector3(.2f, 1.2f, -1.2f), 1.2f)); Fleck(e, "d_brand", p + Vector3.up * .05f, Vector3.up, new(6, 8.5f), yaw, new Rect(0, 0, 1, 1)); break;
                case "gitter": for (int i = 0; i < 3; i++) { o = Setze(art, Teil("Gitter", Requisiten.Gitter), p + q * new Vector3((i - 1) * 2.38f, i == 2 ? .05f : 0, 0), i == 2 ? q * Quaternion.Euler(86, 8, 0) : q * Quaternion.Euler(0, z.Z(-7, 7), 0), e); Kasten(o, new(0, .55f, 0), new(2.3f, 1.1f, .3f)); } break;
                case "barrikade": o = Setze(art, Teil("Barrikade 60", () => Requisiten.Barrikade(6, 1.9f, 58)), p, yaw, e); Kasten(o, new(0, .9f, 0), new(6, 1.8f, 1.1f)); feuer.Add((p + q * new Vector3(2.1f, .7f, .3f), .8f)); for (int i = 0; i < 7; i++) Stell("old_tyre", 0, p + q * new Vector3(z.Z(-3, 3), .1f + i % 3 * .16f, z.Z(.7f, 1.3f)), Quaternion.Euler(90 + z.Z(-8, 8), z.Z(0, 360), 0), e); break;
            }
        }
        var la = Gruppe("Laternen"); int an = 0; foreach (var l in D["laternen"])
        {
            var p = V(l["ort"]); float dx = 99, yaw = 0; foreach (var c in sx) if (Mathf.Abs(p.x - c) < dx) { dx = Mathf.Abs(p.x - c); yaw = p.x > c ? -90 : 90; } foreach (var c in sz) if (Mathf.Abs(p.z - c) < dx) { dx = Mathf.Abs(p.z - c); yaw = p.z > c ? 180 : 0; }
            bool licht = z.Ja(W.laternen), schief = z.Ja(.12f); var o = Setze("Laterne", Teil(licht ? "Laterne an" : "Laterne aus", () => Laterne(licht)), new(p.x, KANTE, p.z), Quaternion.Euler(schief ? z.Z(4, 11) : 0, yaw, schief ? z.Z(-9, 9) : z.Z(-1, 1)), la); Kasten(o, new(0, 1.5f, 0), new(.24f, 3, .24f)); if (!licht) continue; an++;
            var L = new GameObject("Licht"); L.transform.SetParent(o.transform, false); L.transform.localPosition = new(0, 5.45f, 1.05f); L.AddHDLight(LightType.Point); var li = L.GetComponent<Light>(); li.color = new Color(1, .72f, .42f); li.lightUnit = LightUnit.Candela; li.intensity = W.laterne; li.range = W.laterneWeit; li.shadows = LightShadows.None; L.GetComponent<HDAdditionalLightData>().fadeDistance = 70;
        }
        Debug.Log($"STRASSE Deckung: {n}, Szenen {D["szenen"].Count()}, Laternen {D["laternen"].Count()} ({an} an)");
    }
    static bool ImBlock(Vector3 p) => sx.All(c => Mathf.Abs(p.x - c) > HB) && sz.All(c => Mathf.Abs(p.z - c) > HB);
    static Netz Laterne(bool an)
    {   // gusseiserner Mast mit Ausleger und hängender Leuchte, Lichtpunkt bei 5,45 m
        var N = new Netz(); const string E = "eisen"; foreach (var (y0, y1, r0, r1) in new[] { (0f, .10f, .20f, .19f), (.10f, .16f, .17f, .13f), (.16f, .85f, .115f, .10f), (.85f, .93f, .13f, .13f), (.93f, 1.05f, .10f, .075f), (1.05f, 5.0f, .066f, .046f), (5.0f, 5.07f, .075f, .075f), (5.07f, 5.95f, .042f, .03f), (5.95f, 6.1f, .05f, .004f) }) N.Rohr(E, new(0, y0, 0), new(0, y1, 0), r0, r1, 14);
        Vector3 v = new(0, 5.3f, 0); for (int i = 1; i <= 10; i++) { float w = i / 10f * Mathf.PI * .62f; var q = new Vector3(0, 5.3f + Mathf.Sin(w) * .62f, (1 - Mathf.Cos(w)) * .80f); N.Rohr(E, v, q, .024f, -1, 8); v = q; } var k = new Vector3(0, 5.72f, 1.05f); N.Rohr(E, v, k + Vector3.up * .12f, .02f, -1, 8); for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6, b = a + Mathf.PI / 6; N.Rohr(E, new(0, 5.35f + Mathf.Sin(a) * .11f, .3f + Mathf.Cos(a) * .11f), new(0, 5.35f + Mathf.Sin(b) * .11f, .3f + Mathf.Cos(b) * .11f), .011f, -1, 5); }
        N.Rohr(E, k + Vector3.up * .12f, k, .035f, .06f, 14); N.Rohr(E, k, k - Vector3.up * .12f, .06f, .24f, 18); N.Rohr(E, k - Vector3.up * .12f, k - Vector3.up * .15f, .25f, .25f, 18); Vector3 g = k - Vector3.up * .15f; for (int i = 0; i < 6; i++) { float a = i / 6f * Mathf.PI / 2, b = (i + 1) / 6f * Mathf.PI / 2; N.Rohr(an ? "lampenglas" : "lampe_aus", g - Vector3.up * Mathf.Sin(a) * .2f, g - Vector3.up * Mathf.Sin(b) * .2f, Mathf.Cos(a) * .2f, Mathf.Cos(b) * .2f + .001f, 16); } return N;
    }

    // ---------- Kleinkram, der die Straße lebendig macht ----------
    static void Spuren()
    {
        var e = Gruppe("Spuren"); var z = new Zufall(23); var ganz = new Rect(0, 0, 1, 1); var up = Vector3.up; (Mesh, Material[]) S(int k) => Teil($"Streu {k}", () => Requisiten.Streu(1.6f + k * .3f, 150 + k * 40, 80 + k));
        foreach (var s in D["strassen"])
        {
            var a = V(s["von"]); var b = V(s["bis"]); var r = (b - a).normalized; var quer = Vector3.Cross(up, r); float l = Vector3.Distance(a, b), yaw = Mathf.Atan2(r.x, r.z) * Mathf.Rad2Deg; bool haupt = W.Haupt(a, b); Vector3 O(float o, float t, float y = .06f) { var p = a + r * t + quer * o; p.y = ImBlock(p) ? KANTE + y : Woelb(p.x, p.z) + y; return p; }
            for (float t = 2.5f; t < l - 2; t += 6) Fleck(e, "d_strich", O(0, t + 1.2f), up, new(.14f, 3), yaw, new Rect(z.Z(), z.Z(), .1f, 1), .15f, 80); // Mittelstreifen
            foreach (var t in new[] { 1.6f, l - 1.6f }) for (float o = -4.9f; o <= 4.9f; o += .98f) Fleck(e, "d_strich", O(o, t), up, new(.5f, 2.6f), yaw, new Rect(z.Z(), z.Z(), .4f, 1), .15f, 60); // Zebrastreifen
            int m = haupt ? 3 : 1; for (int i = 0; i < l / 13 * m; i++) { var p = O(z.Z(-4, 4), z.Z(3, l - 3)); float g = z.Z(1.8f, 4); Fleck(e, "d_ausbruch", p, up, new(g, g * z.Z(.6f, 1)), z.Z(0, 360), ganz); }
            for (int i = 0; i < l / 12 * m; i++) Fleck(e, z.Aus("d_brand", "d_riss", "d_reifen", "d_riss"), O(z.Z(-4, 4), z.Z(3, l - 3)), up, new Vector2(z.Z(1.2f, 3), z.Z(2, 4)), yaw + z.Z(-20, 20), ganz);
            for (int i = 0; i < l / 7 * m; i++) { int k = z.I(0, 4); Setze("Streu", S(k), O((z.Ja(.5f) ? 1 : -1) * z.Z(1.2f, 7.4f), z.Z(1, l - 1), 0), z.Z(0, 360), e, z.Z(.7f, 1.2f), false); }
            for (int i = 0; i < l / 26; i++) Stell("water_manhole_cover", 0, O(z.Z(-2.5f, 2.5f), z.Z(4, l - 4), -.012f), z.Z(0, 360), e);
            for (int i = 0; i < l / 9; i++)
            {   // an der Hauswand
                int sd = z.Ja(.5f) ? 1 : -1; var p = O(sd * (HB + GW - .45f), z.Z(3, l - 3), 0); float w = yaw + (sd > 0 ? -90 : 90); switch (z.I(0, 6)) { case 0: Stell("utility_box_01", 0, p, w, e); break; case 1: Stell("utility_box_02", 0, p, w, e); break; case 2: case 3: for (int k = 0; k < z.I(1, 4); k++) Stell("trashbag", 0, p + new Vector3(z.Z(-.6f, .6f), 0, z.Z(-.6f, .6f)) * .7f, z.Z(0, 360), e, z.Z(.8f, 1.15f)); break; case 4: Stell("metal_trash_can", z.I(0, 4), p, w, e); break; default: Stell("wooden_military_crate", 0, p, w + z.Z(-20, 20), e); break; }
            }
            // Kabel quer über die Straße, einige gerissen
            var N = new Netz(); for (float t = z.Z(3, 8); t < l - 2; t += z.Z(6, 12)) { float y0 = z.Z(6.4f, 10.5f), y1 = y0 + z.Z(-1.2f, 1.2f), h = z.Z(.5f, 1.3f), H = HB + GW; bool ab = z.Ja(.2f); Vector3 v = default; const int n = 16; for (int i = 0; i <= n; i++) { float u = i / (float)n; var p = ab ? a + r * t + quer * (-H + u * 1.1f) + up * (y0 - Mathf.Pow(u, .7f) * (y0 - 2.4f)) : a + r * (t + (y1 - y0) * u) + quer * (-H + 2 * H * u) + up * (Mathf.Lerp(y0, y1, u) - h * 4 * u * (1 - u)); if (i > 0) N.Rohr("kabel", v, p, .013f, -1, 5); v = p; } if (!ab && z.Ja(.3f)) { var m0 = a + r * (t + (y1 - y0) / 2) + up * ((y0 + y1) / 2 - h); N.Rohr("eisen", m0, m0 - up * .25f, .03f, .20f, 14); N.Rohr("lampe_aus", m0 - up * .25f, m0 - up * .33f, .15f, .05f, 12); } }
            if (N.Ecken > 0) Setze("Kabel", Fest("Kabel " + a + b, N), Vector3.zero, 0f, e);
        }
    }

    static void RauchUndFeuer()
    {
        string nacht = W.zeit == "nacht" ? "_nacht" : ""; var e = Gruppe("Rauch und Feuer"); int n = 0; var fl = Wolke(() => Requisiten.Feuer("Feuer", 7, 1.15f, 1.7f, .42f, 3), "Feuer"); var ra = Wolke(() => Requisiten.Rauch("Rauch", 26, 1.0f, 6, 17, 5.5f, 11, .40f, 4), "Rauch"); var kl = Wolke(() => Requisiten.Rauch("Rauch klein", 16, .4f, 2.2f, 6, 2.2f, 7, .26f, 5, .1f), "Rauch klein"); var fern = Wolke(() => Requisiten.Rauch("Rauch fern", 60, 11, 58, 130, 70, 46, .8f, 6, 5), "Rauch fern");
        void Brand(Transform e, Vector3 p, float g, string schein)
        {
            n++; Setze("Feuer", (fl, new[] { Materialien.Hol("feuer" + nacht) }), p, n * 77f, e, g, false); bool gr = g > .6f; Setze("Rauch", (gr ? ra : kl, new[] { Materialien.Hol((gr ? "rauch" : "rauch_hell") + nacht) }), p + Vector3.up * .6f * g, 0f, e, gr ? Mathf.Lerp(.5f, 1, g) : 1, false);
            var L = new GameObject(schein); L.transform.SetParent(e); L.transform.position = p + Vector3.up * .8f * g; L.AddHDLight(LightType.Point); var li = L.GetComponent<Light>(); li.color = new Color(1, .48f, .16f); li.lightUnit = LightUnit.Candela; li.intensity = W.feuer * g; li.range = 13 * Mathf.Sqrt(g); li.shadows = LightShadows.None; L.GetComponent<HDAdditionalLightData>().fadeDistance = 90;
        }
        foreach (var (p, g) in feuer) Brand(e, p, g, "Feuerschein");
        // Vorlagen für Autos, die im Spiel Feuer fangen (bleiben ausgeschaltet)
        var vf = new GameObject("Vorlage Feuer"); vf.transform.SetParent(e); Brand(vf.transform, Vector3.zero, .9f, "Schein"); n--;
        var vq = new GameObject("Vorlage Qualm"); vq.transform.SetParent(e); Setze("Rauch", (kl, new[] { Materialien.Hol("rauch_hell" + nacht) }), Vector3.zero, 0f, vq.transform, 1, false);
        SpielBau.Feuervorlagen(scharf, vq, vf);
        foreach (var (w, d, g) in new[] { (-1.72f, 95f, 1f), (1.36f, 150f, 1.25f), (.5f, 120f, 1.1f), (2.0f, 130f, 1f), (-1.0f, 110f, 1.1f) }) if (W.krieg) Setze("Rauchsäule", (fern, new[] { Materialien.Hol("rauch" + nacht) }), new(Mathf.Cos(w) * (81 + d), 0, Mathf.Sin(w) * (87 + d)), 0f, e, g, false);
        Debug.Log($"STRASSE Feuer: {n}");
    }

    /// Alle Missionen des Häuserkampfs nacheinander, mit „-einsatz m2“ nur diese eine, vom Hub mit „-hubSzenen m2,m5“ nur die veralteten
    [MenuItem("Häuserkampf/Alle Schauplätze neu bauen")]
    public static void Bauen()
    {
        var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-einsatz");
        if (i >= 0 && i + 1 < a.Length) { Einsatz(a[i + 1]); return; }
        var dran = Missionen.Where(Basis.Hub.Editor.HubSzenenBau.Gewaehlt).ToArray(); Vorbereiten("Netze", dran.Length == Missionen.Length);
        try { foreach (var id in dran) Einsatz(id); } finally { Fertig(); }
        if (File.Exists(Szene)) EditorSceneManager.OpenScene(Szene);
    }
    [MenuItem("Häuserkampf/Nur Mission 1 neu bauen")]
    public static void BaueM1() => Einsatz("m1");

    /// Die Schritte eines Schauplatzes; Vorbereiten, Speichern und Aufräumen macht Einsatz in Schauplatz.cs
    static void Aufbauen(Action<string> zeit)
    {
        Boden(); zeit("Boden"); Haeuser(); zeit("Häuser"); AutosSetzen(); zeit("Autos"); DeckungSetzen(); zeit("Deckung"); Spuren(); zeit("Spuren"); RauchUndFeuer(); LichtSetzen();
    }
    static void LichtSetzen()
    {
        foreach (var n in new[] { "Licht", "Spieler", "Ablauf" }) { var a = welt.Find(n); if (a) Object.DestroyImmediate(a.gameObject); }
        var s = D["sonne"]; ColorUtility.TryParseHtmlString((string)s["farbe"], out var f); var licht = Gruppe("Licht"); if (W.id != "m1") { Beleuchte(licht, V(s["rotation"]), f); return; } Licht.Baue(licht, V(s["rotation"]), f); foreach (var z in new[] { -66f, -38f, -8f, 17f, 35f, 58f, 80f }) Licht.Sonde(licht, new(25.8f, 3, z), new(18, 24, 32)); SpielBau.Ablauf(welt, SpielBau.Spieler(welt, V(D["start"]["ort"]), (float)D["start"]["yaw"]));
    }
    /// Nur Licht, Materialien und Kamera neu (gut 10 s statt einer Minute)
    [MenuItem("Häuserkampf/Nur Licht und Materialien neu")]
    public static void NurLicht() { Licht.Pipeline(); Materialien.Alle(); InnenStoffe(); foreach (var id in Missionen.Where(id => File.Exists(Pfad(id)))) { var szene = EditorSceneManager.OpenScene(Pfad(id)); Lies(id); welt = GameObject.Find("Straße").transform; LichtSetzen(); AssetDatabase.SaveAssets(); EditorSceneManager.SaveScene(szene); } EditorSceneManager.OpenScene(Szene); }
    public static void NurLichtUndBilder() { NurLicht(); Bilder(); }

    /// Bilder machen: Unity -batchmode -executeMethod Strasse.Bilder -fotos <ordner> (ohne -quit): Ego-Bilder und Straße, siehe Haeuserkampf.Fotos
    public static void Bilder() { ShaderUtil.allowAsyncCompilation = false; EditorSceneManager.OpenScene(Szene); EditorSettings.enterPlayModeOptionsEnabled = true; EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload; EditorApplication.EnterPlaymode(); }
    public static void BauenUndBilder() { Bauen(); Bilder(); }
    /// Spiel bauen: Unity -batchmode -executeMethod Strasse.Programm -quit → Build/Haeuserkampf
    public static void Programm()
    {
        var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = Missionen.Select(Pfad).Where(File.Exists).ToArray(), locationPathName = "Build/Haeuserkampf/Haeuserkampf", target = BuildTarget.StandaloneLinux64, options = BuildOptions.None }); Debug.Log($"STRASSE Programm: {r.summary.result}, {r.summary.totalSize / 1000000} MB, {r.summary.totalTime.TotalSeconds:0} s"); if (r.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
