using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Basis.Hub.Editor;

/// Baut, was Laufzeit/Gras.cs zeichnet: je Art und Entfernung ein Netz mit allen Büscheln eines Felds (8 × 8 m nah, 32 × 32 m fern), dazu die Karten mit Höhe und Dichte.
/// Warum so: Einzelne Büschel als Objekte wären Hunderttausende, eigene Netze je Feld kosteten im Park Gigabytes. Hier teilen sich alle Felder rund 25 Netze,
/// und Gelände, Dichte, Wind und Stufenwechsel rechnet der Eckpunkt-Shader.
public static class MotocrossGras
{
    /// Aus dem Repertoire, damit der Hub sie vor dem Bau lädt
    public static readonly string[] BRAUCHT = { "rep:grasbueschel_kurz", "rep:grasbueschel_hoch", "rep:grasbueschel_trocken", "rep:brennnessel", "rep:wildkraut", "rep:farn", "rep:loewenzahn" };

    /// stufe = Detailstufe des Modells, bis = Meter, jeQm = Büschel je Quadratmeter, wo es am dichtesten steht, plus = Größe dazu (weniger, aber breitere Büschel)
    struct Stufe { public int stufe; public float bis, jeQm, plus; public bool gross; }
    struct Sorte { public string rep; public Graskarte.Art art; public float groesse, schatten; public Color ton; public Stufe[] stufen; }
    static Stufe S(int stufe, float bis, float jeQm, float plus = 1, bool gross = false) => new() { stufe = stufe, bis = bis, jeQm = jeQm, plus = plus, gross = gross };
    const float WEIT = 1000; // letzte Stufe: Das Ende macht der Shader (Gras.SICHT)

    // ---------- Stellschrauben: Dichte und Entfernung je Art. Dreiecke je Bild stehen nach dem Bau im Protokoll (NATUR Gras) ----------
    static readonly Sorte[] SORTEN =
    {
        new() { rep = "rep:grasbueschel_kurz", art = Graskarte.Art.Kurz, groesse = 1.3f, ton = Color.white, stufen = new[] { S(0, 4.5f, 3.6f), S(1, 27, 3.6f), S(2, WEIT, .45f, 2.1f, true) } },
        new() { rep = "rep:grasbueschel_hoch", art = Graskarte.Art.Hoch, groesse = 1.35f, schatten = 16, ton = Color.white, stufen = new[] { S(0, 6.5f, 2.2f), S(1, 34, 2.2f), S(2, WEIT, .45f, 1.9f, true) } },
        new() { rep = "rep:grasbueschel_trocken", art = Graskarte.Art.Trocken, groesse = 1.2f, schatten = 16, ton = Color.white, stufen = new[] { S(0, 6, 1.6f), S(1, 34, 1.6f), S(2, WEIT, .36f, 1.9f, true) } },
        new() { rep = "rep:brennnessel", art = Graskarte.Art.Kraut, groesse = 1, schatten = 10, ton = Color.white, stufen = new[] { S(2, 9, .30f), S(3, 60, .30f, 1.1f) } },
        new() { rep = "rep:wildkraut", art = Graskarte.Art.Kraut, groesse = .95f, schatten = 10, ton = Color.white, stufen = new[] { S(2, 9, .22f), S(3, 60, .22f, 1.1f) } },
        new() { rep = "rep:farn", art = Graskarte.Art.Farn, groesse = 1.35f, schatten = 9, ton = Color.white, stufen = new[] { S(2, 8.5f, .9f), S(3, 70, .7f, 1.15f) } },
        new() { rep = "rep:loewenzahn", art = Graskarte.Art.Bluete, groesse = 1.1f, ton = Color.white, stufen = new[] { S(2, 7, .6f), S(3, 26, .6f) } },
    };
    const float GLANZ = .38f, DURCHLICHT = .6f;

    // ---------- Shader mit Wind ----------
    static bool? geht;
    /// Ist der Pflanzen-Shader da und fehlerfrei? Sonst bleibt alles bei HDRP/Lit, und statt der Felder stehen die alten Gelände-Details da
    public static bool Geht
    {
        get
        {
            if (geht is { } g) return g; var s = Shader.Find("Motocross/Pflanze"); bool gut = s && !ShaderUtil.ShaderHasError(s);
            if (!gut) Debug.LogError("NATUR Shader Motocross/Pflanze fehlt oder hat Fehler: Gras und Bäume bleiben ohne Wind" + (s ? ": " + string.Join(" · ", ShaderUtil.GetShaderMessages(s).Where(m => m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error).Take(4).Select(m => $"{m.message} ({m.file}:{m.line})")) : ""));
            geht = gut; return gut;
        }
    }
    /// Kopie eines fertigen Lit-Materials für Motocross/Pflanze. HDRP prüft nur seine eigenen Shader, deshalb erst als Lit fertig machen, dann wechseln
    public static Material Windig(Material alt, string art = null)
    {
        if (!Geht || !alt || alt.shader.name != "HDRP/Lit") return alt; string name = alt.name + (art == null ? "_wind" : "_" + art.ToLowerInvariant()); if (Stoffe.Gibt(name)) return Stoffe.Hol(name);
        var m = Stoffe.Neu(name, "HDRP/Lit"); m.CopyPropertiesFromMaterial(alt); m.SetFloat("_SupportDecals", 0); if (art == "MX_GRAS") m.SetFloat("_TransmissionMask", DURCHLICHT); Stoffe.Fertig(m); m.enableInstancing = true;
        var schluessel = m.shaderKeywords; int reihe = m.renderQueue; string marke = m.GetTag("RenderType", false); m.shader = Shader.Find("Motocross/Pflanze"); m.shaderKeywords = art == null ? schluessel : schluessel.Append(art).ToArray(); m.renderQueue = reihe; if (marke != "") m.SetOverrideTag("RenderType", marke);
        EditorUtility.SetDirty(m); return m;
    }
    /// Alle Vorlagen, die sich bewegen sollen, bekommen ihre Materialien mit Wind. Felsen, Stümpfe und liegende Stämme bleiben, wie sie sind
    public static void Bewege(Natur n)
    {
        if (!Geht) return;
        foreach (var o in n.vorlagen.Where(v => v.art is Art.Fichte or Art.Busch or Art.Farn or Art.Nessel or Art.Kraut).SelectMany(v => v.formen.Concat(v.weit ?? new GameObject[0])).Where(o => o).Distinct())
        {
            string p = AssetDatabase.GetAssetPath(o); var w = PrefabUtility.LoadPrefabContents(p); foreach (var r in w.GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterials = r.sharedMaterials.Select(m => Windig(m, m && m.name.Contains("_fern") ? "MX_FERN" : null)).ToArray();
            PrefabUtility.SaveAsPrefabAsset(w, p); PrefabUtility.UnloadPrefabContents(w);
        }
    }

    // ---------- Netze ----------
    class Teil { public Vector3[] v, n; public Vector4[] t; public Vector2[] u; public int[] d; public Material m; }
    static Teil Lies(MeshRenderer r, Transform fuss)
    {
        var q = r.GetComponent<MeshFilter>().sharedMesh; var m = fuss.worldToLocalMatrix * r.transform.localToWorldMatrix; var nm = m.inverse.transpose; var o = new Teil { v = q.vertices, n = q.normals, t = q.tangents, u = q.uv, d = q.triangles, m = r.sharedMaterials[0] };
        if (o.t.Length != o.v.Length) o.t = Enumerable.Repeat(new Vector4(1, 0, 0, 1), o.v.Length).ToArray();
        for (int i = 0; i < o.v.Length; i++) { o.v[i] = m.MultiplyPoint3x4(o.v[i]); o.n[i] = nm.MultiplyVector(o.n[i]).normalized; var t = m.MultiplyVector(o.t[i]).normalized; o.t[i] = new(t.x, t.y, t.z, o.t[i].w); } return o;
    }
    class Sammler { public readonly List<Vector3> v = new(), n = new(); public readonly List<Vector4> t = new(); public readonly List<Vector2> u = new(), wurzel = new(), wer = new(), weit = new(); public readonly List<int> d = new(); }
    struct Bueschel { public Vector2 ort; public float zufall, z1, z2, z3, yaw, kippX, kippZ, g; public int form; }
    /// Büschel eines Felds: gleichmäßig verstreut (je Gitterzelle eins), Zufallszahl geschichtet, damit es beim Ausdünnen überall gleich dünner wird
    static Bueschel[] Streu(float kante, float jeQm, int formen, int saat)
    {
        var z = new Zufall(saat); int k = Mathf.Max(2, Mathf.RoundToInt(Mathf.Sqrt(jeQm) * kante)), zahl = k * k; var folge = Enumerable.Range(0, zahl).ToArray(); for (int i = zahl - 1; i > 0; i--) { int j = z.I(0, i + 1); (folge[i], folge[j]) = (folge[j], folge[i]); }
        return Enumerable.Range(0, zahl).Select(i => new Bueschel { ort = new(((i % k + z.Z(.05f, .95f)) / k - .5f) * kante, ((i / k + z.Z(.05f, .95f)) / k - .5f) * kante), zufall = (folge[i] + .5f) / zahl, z1 = z.Z(), z2 = z.Z(), z3 = z.Z(), yaw = z.Z(0, 360), kippX = z.Z(-9, 9), kippZ = z.Z(-9, 9), g = z.Z(.82f, 1.22f), form = z.I(0, formen) }).ToArray();
    }
    static void Setze(Sammler o, Teil q, Bueschel b, float g, int art, float von, float bis)
    {
        var dreh = Quaternion.Euler(b.kippX, b.yaw, b.kippZ); int ab = o.v.Count; for (int i = 0; i < q.v.Length; i++)
        {
            var p = dreh * (q.v[i] * (g * b.g)); o.v.Add(new(b.ort.x + p.x, p.y, b.ort.y + p.z)); o.n.Add(dreh * q.n[i]); var t = dreh * (Vector3)q.t[i]; o.t.Add(new(t.x, t.y, t.z, q.t[i].w)); o.u.Add(q.u[i]); o.wurzel.Add(b.ort); o.wer.Add(new(b.zufall, art)); o.weit.Add(new(von, bis));
        }
        foreach (int i in q.d) o.d.Add(ab + i);
    }
    static float Grenze(float bis, float z) => bis >= WEIT ? WEIT * 10 : bis * (.80f + .40f * z);
    const float STREUT = 1.2f;

    static IEnumerable<Gras.Schicht> Schichten(Sorte s, int saat)
    {
        var formen = HubSzenenBau.Sorten(s.rep, 60, -1, false, s.ton, GLANZ).Select(o => o.GetComponent<LODGroup>().GetLODs().Select(l => Lies((MeshRenderer)l.renderers[0], o.transform)).ToArray()).ToArray(); int art = (int)s.art;
        Teil Von(int form, int stufe) => formen[form][Mathf.Min(stufe, formen[form].Length - 1)];
        IEnumerable<Gras.Schicht> Fertig(Dictionary<Material, Sammler> je, string name, float kante, float von, float bis, bool schatten)
        {
            int nr = 0; foreach (var (m, o) in je)
            {
                if (o.d.Count == 0) continue; var z = new Mesh { name = $"Gras {name} {nr++}", indexFormat = o.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; z.SetVertices(o.v); z.SetNormals(o.n); z.SetTangents(o.t); z.SetUVs(0, o.u); z.SetUVs(1, o.wurzel); z.SetUVs(2, o.wer); z.SetUVs(3, o.weit); z.SetTriangles(o.d, 0);
                z.bounds = new Bounds(Vector3.zero, new(kante + 2, 40, kante + 2)); z.RecalculateUVDistributionMetrics(); yield return new Gras.Schicht { stoff = Windig(m, "MX_GRAS"), netz = MotocrossBau.Lege(z), art = art, kante = kante, von = von, bis = bis, schatten = schatten };
            }
        }
        float vorher = 0; for (int k = 0; k < s.stufen.Length; k++)
        {
            var t = s.stufen[k]; float kante = t.gross ? Gras.KLEIN * Gras.BUENDEL : Gras.KLEIN; var je = new Dictionary<Material, Sammler>();
            // Nahe Stufen haben dieselben Büschel an derselben Stelle: Beim Wechsel wird nur ihr Netz einfacher
            foreach (var b in Streu(kante, t.jeQm, formen.Length, saat + (t.gross ? 50 : 0) + (k > 0 && !t.gross && t.jeQm != s.stufen[0].jeQm ? 20 : 0))) { var q = Von(b.form, t.stufe); if (!je.TryGetValue(q.m, out var o)) je[q.m] = o = new(); Setze(o, q, b, s.groesse * t.plus, art, k == 0 ? 0 : Grenze(vorher, b.z1), Grenze(t.bis, k == 0 ? b.z1 : b.z2)); }
            foreach (var x in Fertig(je, $"{s.art} {s.rep[4..]} {k}", kante, vorher * .8f, t.bis * STREUT, false)) yield return x; vorher = t.bis;
        }
        if (s.schatten <= 0) yield break; // Schatten werfen nur die nahen Büschel, in der zweiten Stufe
        var sj = new Dictionary<Material, Sammler>(); foreach (var b in Streu(Gras.KLEIN, s.stufen[0].jeQm, formen.Length, saat)) { var q = Von(b.form, s.stufen[1].stufe); if (!sj.TryGetValue(q.m, out var o)) sj[q.m] = o = new(); Setze(o, q, b, s.groesse, art, 0, Grenze(s.schatten, b.z3)); }
        foreach (var x in Fertig(sj, $"{s.art} {s.rep[4..]} Schatten", Gras.KLEIN, 0, s.schatten * STREUT, true)) yield return x;
    }

    // ---------- Karten ----------
    static T Merke<T>(T o, string datei, ref bool da) where T : Object { if (da) AssetDatabase.AddObjectToAsset(o, datei); else { AssetDatabase.DeleteAsset(datei); AssetDatabase.CreateAsset(o, datei); da = true; } return o; }
    /// Im Programm braucht die Karten nur die Grafikkarte. Erst nach dem Speichern sperren, vorher wären sie leer
    static void Sperre(Texture2D t) { var o = new SerializedObject(t); if (o.FindProperty("m_IsReadable") is { } f) { f.boolValue = false; o.ApplyModifiedPropertiesWithoutUndo(); } }
    static Texture2D Bild(string name, int n, TextureFormat f) => new(n, n, f, false, true) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, anisoLevel = 0 };

    /// Mittlere Farbe einer Bodenschicht samt Ton (linear). Ändert jemand den Boden, zieht das ferne Gras von selbst mit
    static Color Mittel(TerrainLayer l)
    {
        string p = AssetDatabase.GetAssetPath(l.diffuseTexture); if (string.IsNullOrEmpty(p) || !System.IO.File.Exists(p)) return new(.18f, .20f, .062f); var b = Stoffe.Pixel(p, out _, out _); double r = 0, g = 0, c = 0; int n = 0;
        for (int i = 0; i < b.Length; i += 37, n++) { r += Mathf.GammaToLinearSpace(b[i].r / 255f); g += Mathf.GammaToLinearSpace(b[i].g / 255f); c += Mathf.GammaToLinearSpace(b[i].b / 255f); } var t = l.diffuseRemapMax; return new((float)(r / n) * t.x, (float)(g / n) * t.y, (float)(c / n) * t.z);
    }

    /// Nach den Vorlagen aufrufen, solange HubSzenenBau noch offen ist. offen wie in Graskarte
    public static void Baue(Natur natur, Strecke T, Bewuchs plan, System.Func<float, float, float> offen, TerrainLayer[] grund)
    {
        if (!Geht) return; var uhr = System.Diagnostics.Stopwatch.StartNew(); var g = natur.gameObject.AddComponent<Gras>(); var karte = new Graskarte(T, plan, offen); string datei = MotocrossBau.Aus + "/Gras.asset"; bool da = false;
        int f = T.feld; float lo = 1e9f, hi = -1e9f; foreach (float h in T.H) { lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h); } hi = Mathf.Max(hi, lo + 1); var hoch = new ushort[f * f]; for (int j = 0; j < f; j++) for (int i = 0; i < f; i++) hoch[j * f + i] = (ushort)Mathf.RoundToInt((T.H[j, i] - lo) / (hi - lo) * 65535);
        var th = Bild("Grashöhe", f, TextureFormat.R16); th.SetPixelData(hoch, 0); th.Apply(false); var ta = Bild("Gras A", karte.n, TextureFormat.RGBA32); ta.SetPixels32(karte.a); ta.Apply(false); var tb = Bild("Gras B", karte.n, TextureFormat.RGBA32); tb.SetPixels32(karte.b); tb.Apply(false);
        g.hoehe = Merke(th, datei, ref da); g.maskeA = Merke(ta, datei, ref da); g.maskeB = Merke(tb, datei, ref da); foreach (var t in new[] { th, ta, tb }) Sperre(t); g.feld = new(T.x0, T.z0, T.weit, f); g.hub = new(lo, hi - lo); (g.zahl, g.waechst, g.unten, g.oben) = karte.Felder(T, Gras.KLEIN);
        // Die Ferne läuft in die Farbe der ersten Bodenschicht (Wiese, Moos), der Staub hat die der zweiten (lose Erde)
        if (grund is { Length: > 1 }) { g.fern = Mittel(grund[0]); g.staub = Mittel(grund[1]); g.staub.a = T.vorlage.kern is Waldkern ? .75f : .65f; } else if (T.vorlage.kern is Grubenkern) { g.staub = new(.42f, .19f, .10f, .75f); g.fern = new(.36f, .19f, .11f); }
        int alle = 0; foreach (byte w in g.waechst) alle |= w; g.schichten = SORTEN.Where(s => (alle >> (int)s.art & 1) != 0).SelectMany((s, i) => Schichten(s, 900 + i * 100)).ToArray();
        Debug.Log($"NATUR Gras: {g.schichten.Length} Netze, {g.schichten.Sum(s => s.netz.vertexCount) / 1000} Tsd. Ecken, {string.Join(", ", g.schichten.Select(s => $"{s.netz.name} {s.netz.GetIndexCount(0) / 3}"))}, {uhr.Elapsed.TotalSeconds:0.0} s");
    }
}
