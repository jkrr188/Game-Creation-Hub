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
    /// einzeln = Anteil der Büschel, die nicht in Gruppen stehen; flor = feiner Halmteppich zwischen den Büscheln (Shader: Art .3)
    struct Sorte { public string rep; public Graskarte.Art art; public float groesse, schatten, einzeln; public bool flor; public Color ton; public Stufe[] stufen; }
    static Stufe S(int stufe, float bis, float jeQm, float plus = 1, bool gross = false) => new() { stufe = stufe, bis = bis, jeQm = jeQm, plus = plus, gross = gross };
    const float WEIT = 1000; // letzte Stufe: Das Ende macht der Shader (Gras.SICHT)

    // ---------- Stellschrauben: Dichte und Entfernung je Art. Dreiecke je Bild stehen nach dem Bau im Protokoll (NATUR Gras) ----------
    // Kurz, hoch und trocken haben ab 16 bis 22 m eine Stufe aus Karten (6 Dreiecke je Büschel): Dort hörte die Wiese auf, und einzelne breite Fladen lagen auf glattem Boden.
    // Bezahlt hat das die zweite Stufe (26 Dreiecke), die dafür 7 m früher endet
    static readonly Sorte[] SORTEN =
    {
        new() { rep = "rep:grasbueschel_kurz", art = Graskarte.Art.Kurz, groesse = 1.3f, einzeln = .6f, ton = Color.white, stufen = new[] { S(0, 4.5f, 3.6f), S(1, 16, 3.6f), S(2, 58, 2.2f, 1.25f), S(2, WEIT, .40f, 2.2f, true) } },
        new() { rep = "rep:grasbueschel_hoch", art = Graskarte.Art.Hoch, groesse = 1.35f, schatten = 4.5f, ton = Color.white, stufen = new[] { S(0, 6.5f, 2.2f), S(1, 22, 2.2f), S(2, 50, 1.1f, 1.25f), S(2, WEIT, .45f, 1.9f, true) } },
        new() { rep = "rep:grasbueschel_trocken", art = Graskarte.Art.Trocken, groesse = 1.2f, schatten = 4.5f, ton = Color.white, stufen = new[] { S(0, 6, 1.6f), S(1, 22, 1.6f), S(2, 48, .9f, 1.25f), S(2, WEIT, .36f, 1.9f, true) } },
        new() { rep = "rep:brennnessel", art = Graskarte.Art.Kraut, groesse = 1, schatten = 4, ton = Color.white, stufen = new[] { S(2, 9, .30f), S(3, 60, .30f, 1.1f) } },
        new() { rep = "rep:wildkraut", art = Graskarte.Art.Kraut, groesse = .95f, schatten = 4, ton = Color.white, stufen = new[] { S(2, 9, .22f), S(3, 60, .22f, 1.1f) } },
        new() { rep = "rep:farn", art = Graskarte.Art.Farn, groesse = 1.35f, schatten = 4, ton = Color.white, stufen = new[] { S(2, 8.5f, .9f), S(3, 70, .7f, 1.15f) } },
        new() { rep = "rep:loewenzahn", art = Graskarte.Art.Bluete, groesse = 1.1f, ton = Color.white, stufen = new[] { S(2, 7, .6f), S(3, 26, .6f) } },
    };
    /// Parkwiese: gemäht und dicht statt in Horsten. Ab 23 m standen nur .45 breite Büschel je m², jedes lag als dunkler Fladen auf hellem Boden. Jetzt füllt bis 50 m eine eigene Stufe aus Karten
    /// (6 Dreiecke je Büschel), und bis 17 m wächst ein Flor aus halb so großen Büscheln auch dort, wo die Wiese in die Erde ausläuft
    static readonly Sorte[] PARKWIESE =
    {
        new() { rep = "rep:grasbueschel_kurz", art = Graskarte.Art.Kurz, groesse = 1.3f, einzeln = .9f, ton = Color.white, stufen = new[] { S(0, 4.5f, 3.6f), S(1, 20, 3.6f), S(2, 56, 2.6f, 1.2f), S(2, WEIT, .33f, 2.6f, true) } },
        new() { rep = "rep:grasbueschel_kurz", art = Graskarte.Art.Kurz, groesse = .72f, einzeln = .9f, flor = true, ton = Color.white, stufen = new[] { S(1, 5, 5), S(2, 17, 5, 1.1f) } },
    };
    const float GLANZ = .38f, DURCHLICHT = .4f;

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
    /// Nadeln sind dunkel und fast grau: Fichte linear etwa .040/.060/.025, Kiefer .062/.076/.037. Die Bilder sind doppelt so hell und haben nur ein Fünftel Blau (gemessen: Fichte .055/.086/.017, Kiefer .082/.095/.035,
    /// eigene Fichten der Heide .079/.104/.030). Der Ton gleicht das aus und ersetzt den der Vorlage; nahe Fichten waren damit im Park noch blauschwarz (R/G .62, B/G .55), deshalb etwas mehr Rot und weniger Blau. Durchlicht haben Nadeln keins: Es malte den ganzen Baum gelbgrün, und mit Durchlicht rechnet HDRP grauen Glanz dazu
    static Color? Nadelton(Material m)
    {
        string bild = m.HasProperty("_BaseColorMap") && m.GetTexture("_BaseColorMap") is { } t ? t.name : ""; bool karte = bild.EndsWith("_karte"); if (!bild.Contains("kiefer") && !bild.Contains("fichte") || !karte && !bild.Contains("zweige")) return null;
        if (karte) return Color.white; // schon beim Fotografieren gefärbt, dort bleibt der Stamm braun (unity/werkzeuge/baumkarten/backe.cjs)
        return (bild.Contains("kiefer") ? new Color(.76f, .80f, 1.05f) : bild.Contains("_farbe") ? new Color(.74f, .71f, .98f) : new Color(.86f, .76f, 1.22f)).gamma; // linear gerechnet, Unity rechnet Materialfarben selbst um: ohne .gamma wurden nahe Fichten blauschwarz
    }
    /// Kopie eines fertigen Lit-Materials für Motocross/Pflanze. HDRP prüft nur seine eigenen Shader, deshalb erst als Lit fertig machen, dann wechseln
    /// matt = ohne Durchlicht: Dürres Gras in der Grube leuchtete gegen die Sonne gelbgrün, die Sträucher daneben haben auch keins
    public static Material Windig(Material alt, string art = null, bool matt = false)
    {
        if (!Geht || !alt || alt.shader.name != "HDRP/Lit") return alt; string name = alt.name + (art == null ? "_wind" : "_" + art.ToLowerInvariant()) + (matt ? "_matt" : ""); if (Stoffe.Gibt(name)) return Stoffe.Hol(name);
        var m = Stoffe.Neu(name, "HDRP/Lit"); m.CopyPropertiesFromMaterial(alt); m.SetFloat("_SupportDecals", 0); if (Nadelton(alt) is { } nadel) { m.SetColor("_BaseColor", nadel); m.SetFloat("_TransmissionEnable", 0); m.SetFloat("_MaterialID", 1); } if (art == "MX_GRAS") m.SetFloat("_TransmissionMask", DURCHLICHT); if (matt) { m.SetFloat("_TransmissionEnable", 0); m.SetFloat("_MaterialID", 1); } Stoffe.Fertig(m); m.enableInstancing = true;
        var schluessel = m.shaderKeywords; int reihe = m.renderQueue; string marke = m.GetTag("RenderType", false); m.shader = Shader.Find("Motocross/Pflanze"); m.shaderKeywords = art == null ? schluessel : schluessel.Append(art).ToArray(); m.renderQueue = reihe; if (marke != "") m.SetOverrideTag("RenderType", marke);
        EditorUtility.SetDirty(m); return m;
    }
    /// Alle Vorlagen, die sich bewegen sollen, bekommen ihre Materialien mit Wind. Felsen, Stümpfe und liegende Stämme bleiben, wie sie sind
    public static void Bewege(Natur n)
    {
        if (!Geht) return;
        foreach (var o in n.vorlagen.Where(v => v.art is Art.Fichte or Art.Busch or Art.Farn or Art.Nessel or Art.Kraut).SelectMany(v => v.formen.Concat(v.weit ?? new GameObject[0])).Where(o => o).Distinct())
        {
            string p = AssetDatabase.GetAssetPath(o); var w = PrefabUtility.LoadPrefabContents(p); foreach (var r in w.GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterials = r.sharedMaterials.Select(m => Windig(m, !m ? null : m.name.EndsWith("_karte") ? "MX_KARTE" : m.name.Contains("_fern") ? "MX_FERN" : null)).ToArray();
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
    /// Karten neigen sich nach außen wie ein echtes Büschel. Senkrecht sah man sie von oben und an Hängen nur auf der Kante: grüne Balken und Kreuze auf dem Boden
    static Teil Gespreizt(Teil q, float weit = .65f)
    {
        var v = (Vector3[])q.v.Clone(); var fertig = new bool[v.Length]; for (int i = 0; i + 2 < q.d.Length; i += 3)
        {
            var n = Vector3.Cross(q.v[q.d[i + 1]] - q.v[q.d[i]], q.v[q.d[i + 2]] - q.v[q.d[i]]); n.y = 0; if (n.sqrMagnitude < 1e-12f) continue; n.Normalize();
            for (int k = 0; k < 3; k++) { int e = q.d[i + k]; if (fertig[e]) continue; fertig[e] = true; v[e] += n * (Mathf.Max(0, v[e].y) * weit); }
        }
        return new Teil { v = v, n = q.n, t = q.t, u = q.u, d = q.d, m = q.m };
    }
    class Sammler { public readonly List<Vector3> v = new(), n = new(); public readonly List<Vector4> t = new(); public readonly List<Vector2> u = new(), wurzel = new(), wer = new(), weit = new(); public readonly List<int> d = new(); }
    struct Bueschel { public Vector2 ort; public float zufall, z1, z2, z3, yaw, kippX, kippZ, g; public int form; }
    /// Büschel eines Felds: ein Teil einzeln (sonst ein Drittel), der Rest in Gruppen von etwa sieben. Eine Gruppe hat ähnliche Zufallszahlen, wo wenig wächst, bleiben also ganze Gruppen stehen.
    /// Der Shader dreht und spiegelt jedes Feld anders, sonst käme alle 8 m dasselbe Büschel wieder
    static Bueschel[] Streu(float kante, float jeQm, int formen, int saat, float einzeln = 0)
    {
        var z = new Zufall(saat); int k = Mathf.Max(2, Mathf.RoundToInt(Mathf.Sqrt(jeQm) * kante)), zahl = k * k, gruppen = Mathf.Max(1, zahl / 7); float Um(float x) => Mathf.Repeat(x + kante / 2, kante) - kante / 2;
        var mitten = Enumerable.Range(0, gruppen).Select(_ => (ort: new Vector2(z.Z(-.5f, .5f), z.Z(-.5f, .5f)) * kante, weit: z.Z(.30f, 1.0f), zufall: z.Z())).ToArray(); var ort = new Vector2[zahl]; var rang = new float[zahl];
        for (int i = 0; i < zahl; i++)
        {
            if (z.Ja(einzeln > 0 ? einzeln : .34f)) { ort[i] = new(((i % k + z.Z()) / k - .5f) * kante, ((i / k + z.Z()) / k - .5f) * kante); rang[i] = z.Z(); continue; }
            var g = mitten[z.I(0, gruppen)]; float w = z.Z(0, 6.2832f), r = g.weit * Mathf.Sqrt(-Mathf.Log(1 - .97f * z.Z())); ort[i] = new(Um(g.ort.x + Mathf.Cos(w) * r), Um(g.ort.y + Mathf.Sin(w) * r)); rang[i] = .6f * g.zufall + .4f * z.Z();
        }
        var folge = new int[zahl]; int nr = 0; foreach (int i in Enumerable.Range(0, zahl).OrderBy(i => rang[i])) folge[i] = nr++;
        return Enumerable.Range(0, zahl).Select(i => new Bueschel { ort = ort[i], zufall = (folge[i] + .5f) / zahl, z1 = z.Z(), z2 = z.Z(), z3 = z.Z(), yaw = z.Z(0, 360), kippX = z.Z(-9, 9), kippZ = z.Z(-9, 9), g = z.Z(.68f, 1.30f), form = z.I(0, formen) }).ToArray();
    }
    static void Setze(Sammler o, Teil q, Bueschel b, float g, float art, float von, float bis)
    {
        var dreh = Quaternion.Euler(b.kippX, b.yaw, b.kippZ); int ab = o.v.Count; for (int i = 0; i < q.v.Length; i++)
        {
            var p = dreh * (q.v[i] * (g * b.g)); o.v.Add(new(b.ort.x + p.x, p.y, b.ort.y + p.z)); o.n.Add(dreh * q.n[i]); var t = dreh * (Vector3)q.t[i]; o.t.Add(new(t.x, t.y, t.z, q.t[i].w)); o.u.Add(q.u[i]); o.wurzel.Add(b.ort); o.wer.Add(new(b.zufall, art)); o.weit.Add(new(von, bis));
        }
        foreach (int i in q.d) o.d.Add(ab + i);
    }
    static float Grenze(float bis, float z) => bis >= WEIT ? WEIT * 10 : bis * (.80f + .40f * z);
    const float STREUT = 1.2f;

    static IEnumerable<Gras.Schicht> Schichten(Sorte s, int saat, bool matt)
    {
        var formen = HubSzenenBau.Sorten(s.rep, 60, -1, false, s.ton, GLANZ).Select(o => o.GetComponent<LODGroup>().GetLODs().Select(l => Lies((MeshRenderer)l.renderers[0], o.transform)).ToArray()).ToArray(); int art = (int)s.art; float marke = s.flor ? .3f : art;
        if (s.art is Graskarte.Art.Kurz or Graskarte.Art.Hoch or Graskarte.Art.Trocken) foreach (var f in formen) if (f.Length > 2) f[2] = Gespreizt(f[2]);
        if (s.art is Graskarte.Art.Farn or Graskarte.Art.Kraut) foreach (var f in formen) if (f.Length > 3) f[3] = Gespreizt(f[3], s.art == Graskarte.Art.Farn ? .5f : .25f); // drei senkrechte Karten waren von oben ein Stern aus Strichen
        Teil Von(int form, int stufe) => formen[form][Mathf.Min(stufe, formen[form].Length - 1)];
        IEnumerable<Gras.Schicht> Fertig(Dictionary<Material, Sammler> je, string name, float kante, float von, float bis, bool schatten)
        {
            int nr = 0; foreach (var (m, o) in je)
            {
                if (o.d.Count == 0) continue; var z = new Mesh { name = $"Gras {name} {nr++}", indexFormat = o.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; z.SetVertices(o.v); z.SetNormals(o.n); z.SetTangents(o.t); z.SetUVs(0, o.u); z.SetUVs(1, o.wurzel); z.SetUVs(2, o.wer); z.SetUVs(3, o.weit); z.SetTriangles(o.d, 0);
                z.bounds = new Bounds(Vector3.zero, new(kante + 2, 40, kante + 2)); z.RecalculateUVDistributionMetrics(); yield return new Gras.Schicht { stoff = Windig(m, "MX_GRAS", matt), netz = MotocrossBau.Lege(z), art = art, kante = kante, von = von, bis = bis, schatten = schatten };
            }
        }
        float vorher = 0; for (int k = 0; k < s.stufen.Length; k++)
        {
            var t = s.stufen[k]; float kante = t.gross ? Gras.KLEIN * Gras.BUENDEL : Gras.KLEIN; var je = new Dictionary<Material, Sammler>();
            // Nahe Stufen haben dieselben Büschel an derselben Stelle: Beim Wechsel wird nur ihr Netz einfacher
            foreach (var b in Streu(kante, t.jeQm, formen.Length, saat + (t.gross ? 50 : 0) + (k > 0 && !t.gross && t.jeQm != s.stufen[0].jeQm ? 20 : 0), s.einzeln)) { var q = Von(b.form, t.stufe); if (!je.TryGetValue(q.m, out var o)) je[q.m] = o = new(); Setze(o, q, b, s.groesse * t.plus, marke, k == 0 ? 0 : Grenze(vorher, b.z1), Grenze(t.bis, k == 0 ? b.z1 : b.z2)); }
            foreach (var x in Fertig(je, $"{s.art} {s.rep[4..]}{(s.flor ? " Flor" : "")} {k}", kante, vorher * .8f, t.bis * STREUT, false)) yield return x; vorher = t.bis;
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
    /// Trockenes Gras hellt der Shader fern noch auf (× 1,42 / 1,14 / 0,92). In der Grube ist alles trocken, also hier herausgerechnet: Sonst standen dort gelbe Flecken mit
    /// scharfem Umriss auf dem roten Boden. Ein Viertel heller als der Boden bleibt es, mit einem Hauch Stroh
    static Color FernTrocken(Color b) => new(b.r * 1.25f / 1.42f, b.g * 1.35f / 1.14f, b.b * 1.25f / .92f);
    static Color Mittel(TerrainLayer l)
    {
        string p = AssetDatabase.GetAssetPath(l.diffuseTexture); if (string.IsNullOrEmpty(p) || !System.IO.File.Exists(p)) return new(.18f, .20f, .062f); var b = Stoffe.Pixel(p, out _, out _); double r = 0, g = 0, c = 0; int n = 0;
        for (int i = 0; i < b.Length; i += 37, n++) { r += Mathf.GammaToLinearSpace(b[i].r / 255f); g += Mathf.GammaToLinearSpace(b[i].g / 255f); c += Mathf.GammaToLinearSpace(b[i].b / 255f); } var t = l.diffuseRemapMax; return new((float)(r / n) * t.x, (float)(g / n) * t.y, (float)(c / n) * t.z);
    }

    /// Höhe, die man wirklich sieht. Neben der Bahn ist das Gelände abgesenkt, darüber liegt das feine Bodennetz: Dort zählen Streckenhöhe und Relief (Wall, Rillen, Klumpen),
    /// weiter draußen das Gelände. Genommen wird das Mittel um den Punkt, damit ein Büschel weder in einer Rille verschwindet noch auf einer Kante schwebt
    static float[] Boden(Strecke T)
    {
        int f = T.feld; var o = new float[f * f]; var relief = new Relief(T); System.Threading.Tasks.Parallel.For(0, f, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 6 }, j => { for (int i = 0; i < f; i++)
        {
            int c = j * f + i; float m = T.lat[c] - T.W, h = T.H[j, i]; if ((m > -1.5f || T.frei) && m < Relief.RAND + .5f) { float x = T.x0 + i * Strecke.RASTER, z = T.z0 + j * Strecke.RASTER; h += (2 * relief.Hoehe(x, z) + relief.Hoehe(x - .2f, z) + relief.Hoehe(x + .2f, z) + relief.Hoehe(x, z - .2f) + relief.Hoehe(x, z + .2f)) / 6; } o[c] = h;
        } }); return o;
    }

    // ---------- Waldboden ----------
    /// Flache Matten aus Nadeln und Laub, die sich dem Boden anschmiegen, dazu Zapfen, Zweige und Moospolster. Bild „waldstreu“ in vier Feldern: Nadeln, Laub, Zapfen | Zweig über Wurzelrinde, Moos
    static IEnumerable<Gras.Schicht> Waldboden()
    {
        var stoff = MotocrossNatur.Streustoff(); Vector3[] nach(System.Func<int, Vector3> p, int zahl) => Enumerable.Range(0, zahl).Select(p).ToArray();
        // Matte aus 2 × 2 Zellen, der Rand liegt am Boden, die Mitte etwas höher
        Teil Matte(float u, float w, float weit, float dick) { var v = nach(i => new((i % 3 - 1) * weit, i == 4 ? dick : 0, (i / 3 - 1) * weit), 9); return Aus(v, Enumerable.Range(0, 9).Select(i => new Vector2(u + (i % 3) * .249f + .001f, w + (i / 3) * .249f + .001f)).ToArray(), Enumerable.Range(0, 4).SelectMany(k => { int a = k / 2 * 3 + k % 2; return k is 0 or 3 ? new[] { a, a + 3, a + 4, a, a + 4, a + 1 } : new[] { a, a + 3, a + 1, a + 1, a + 3, a + 4 }; }).ToArray()); }
        // Zapfen und Zweige sind kleine Röhren, die auf dem Boden liegen
        Teil Rohr(float lang, float r0, float rMitte, int seiten, Vector2 uv, bool krumm) { var v = new List<Vector3>(); var t = new List<Vector2>(); var d = new List<int>(); for (int j = 0; j < 4; j++) for (int k = 0; k <= seiten; k++) { float w = k * 2 * Mathf.PI / seiten, r = j is 0 or 3 ? (j == 0 ? r0 : r0 * .4f) : rMitte; v.Add(new((j / 3f - .5f) * lang, rMitte * .7f + Mathf.Cos(w) * r, Mathf.Sin(w) * r + (krumm && j == 2 ? lang * .07f : 0))); t.Add(uv + new Vector2(.24f * k / seiten + .005f, .24f * j / 3 + .005f)); }
            for (int j = 0; j < 3; j++) for (int k = 0; k < seiten; k++) { int a = j * (seiten + 1) + k, b = a + seiten + 1; d.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 }); } return Aus(v.ToArray(), t.ToArray(), d.ToArray()); }
        // Moospolster: mehrere Kuppen, unrunder Rand, der in den Boden läuft. Flach und rund sah es aus wie eine grüne Scheibe
        Teil Polster(float weit, float hoch, int saat)
        {
            const int E = 11, R = 4; var z = new Zufall(saat); var kuppen = Enumerable.Range(0, 5).Select(k => { float w = (k + z.Z(-.3f, .3f)) * 1.2566f, a = k == 0 ? .1f : z.Z(.35f, .62f); return new Vector4(Mathf.Cos(w) * a, Mathf.Sin(w) * a, z.Z(.26f, .42f), z.Z(.55f, 1)); }).ToArray();
            float p1 = z.Z(0, 6.28f), p2 = z.Z(0, 6.28f); var v = new List<Vector3>(); var u = new List<Vector2>(); var d = new List<int>();
            void Punkt(float r, float w) { u.Add(new(.75f + Mathf.Cos(w) * r * .243f, .25f + Mathf.Sin(w) * r * .243f)); // der Rand liegt auf den ausgefransten Pixeln des Bilds
                float rand = 1 + .20f * Mathf.Sin(2 * w + p1) + .13f * Mathf.Sin(5 * w + p2), x = Mathf.Cos(w) * r, y = Mathf.Sin(w) * r, h = 0; foreach (var k in kuppen) { float q = ((x - k.x) * (x - k.x) + (y - k.y) * (y - k.y)) / (k.z * k.z); h = Mathf.Max(h, k.w * Mathf.Exp(-q * .9f)); } v.Add(new(x * weit * rand, r >= .99f ? -.04f : hoch * (.12f + .88f * h) * Mathf.Sqrt(1 - .75f * r * r), y * weit * rand)); }
            Punkt(0, 0); foreach (float r in new[] { .30f, .60f, .86f, 1f }) for (int k = 0; k < E; k++) Punkt(r, (k + z.Z(-.22f, .22f)) * 6.2832f / E);
            for (int k = 0; k < E; k++) { int b = (k + 1) % E; d.AddRange(new[] { 0, 1 + b, 1 + k }); for (int j = 0; j < R - 1; j++) { int a0 = 1 + j * E + k, b0 = 1 + j * E + b; d.AddRange(new[] { a0, b0, a0 + E, b0, b0 + E, a0 + E }); } }
            return Aus(v.ToArray(), u.ToArray(), d.ToArray());
        }
        Teil Aus(Vector3[] v, Vector2[] u, int[] d) { var m = new Mesh { vertices = v, uv = u, triangles = d }; m.RecalculateNormals(); m.RecalculateTangents(); var q = new Teil { v = v, n = m.normals, t = m.tangents, u = u, d = d, m = stoff }; Object.DestroyImmediate(m); return q; }
        IEnumerable<Gras.Schicht> Lage(string name, Graskarte.Art art, Teil[] formen, float jeQm, float bis, int saat)
        {
            var o = new Sammler(); foreach (var b in Streu(Gras.KLEIN, jeQm, formen.Length, saat)) { var q = b; q.kippX = q.kippZ = 0; Setze(o, formen[b.form], q, 1, (int)art, 0, Grenze(bis, b.z1)); }
            var z = new Mesh { name = $"Wald {name}", indexFormat = IndexFormat.UInt16 }; z.SetVertices(o.v); z.SetNormals(o.n); z.SetTangents(o.t); z.SetUVs(0, o.u); z.SetUVs(1, o.wurzel); z.SetUVs(2, o.wer); z.SetUVs(3, o.weit); z.SetTriangles(o.d, 0); z.bounds = new Bounds(Vector3.zero, new(Gras.KLEIN + 2, 40, Gras.KLEIN + 2)); z.RecalculateUVDistributionMetrics();
            yield return new Gras.Schicht { stoff = Windig(stoff, "MX_GRAS"), netz = MotocrossBau.Lege(z), art = (int)art, kante = Gras.KLEIN, von = 0, bis = bis * STREUT };
        }
        return Lage("Matten", Graskarte.Art.Streu, new[] { Matte(0, .5f, .40f, .025f), Matte(0, .5f, .52f, .03f), Matte(.5f, .5f, .36f, .025f) }, MATTEN, 30, 1700)
            .Concat(Lage("Zapfen", Graskarte.Art.Streu, new[] { Rohr(.10f, .012f, .021f, 5, new(0, .25f), false), Rohr(.085f, .012f, .019f, 5, new(0, .25f), false), Rohr(.42f, .007f, .008f, 3, new(.25f, .25f), true), Rohr(.70f, .010f, .011f, 3, new(.25f, .25f), true) }, ZAPFEN, 13, 1720))
            .Concat(Lage("Moos", Graskarte.Art.Moos, new[] { Polster(.30f, .15f, 1), Polster(.42f, .19f, 2), Polster(.21f, .11f, 3) }, POLSTER, 30, 1740)).Concat(Unterholz(Unterwuchs.Nah(), "nah")).Concat(Unterholz(Unterwuchs.Fern(), "fern"));
    }
    const float MATTEN = 4.0f, ZAPFEN = 2.2f, POLSTER = .6f; // je Quadratmeter, wo der Wald am dichtesten ist

    /// Heidelbeeren, Sämlinge, Klee, Steine, Pilze und Äste (Laufzeit/Unterwuchs.cs): alles in einem Netz mit einem Bild, damit es nur ein Zeichenaufruf ist
    static IEnumerable<Gras.Schicht> Unterholz(Unterwuchs.Sorte[] sorten, string name, string bild = "unterwuchs", bool schatten = false, Graskarte.Art art = Graskarte.Art.Moos)
    {
        var stoff = Stoffe.Gibt(bild) ? Stoffe.Hol(bild) : Stoffe.Blatt(bild, Stoffe.Modell($"{MotocrossBau.Spiel}/Material/Modelle/{bild}/textures/{bild}", "1k", blatt: true), Color.white, bild == "unterwuchs" ? .25f : .12f); var o = new Sammler(); float von = sorten.Min(s => s.von), bis = sorten.Max(s => s.bis);
        foreach (var s in sorten)
        {
            var formen = s.formen.Select(f => { var m = new Mesh { vertices = f.v.ToArray(), normals = f.n.ToArray(), uv = f.u.ToArray(), triangles = f.d.ToArray() }; m.RecalculateTangents(); var q = new Teil { v = m.vertices, n = m.normals, t = m.tangents, u = m.uv, d = m.triangles, m = stoff }; Object.DestroyImmediate(m); return q; }).ToArray();
            foreach (var b in Streu(Gras.KLEIN, s.jeQm, formen.Length, 1800 + s.saat)) { var q = b; q.kippX = q.kippZ = 0; Setze(o, formen[b.form], q, 1, s.marke, s.von > 0 ? Grenze(s.von, b.z1) : 0, Grenze(s.bis, s.von > 0 ? b.z2 : b.z1)); }
        }
        var z = new Mesh { name = $"{(bild == "unterwuchs" ? "Wald Unterwuchs" : "Trockenbusch")} {name}", indexFormat = o.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; z.SetVertices(o.v); z.SetNormals(o.n); z.SetTangents(o.t); z.SetUVs(0, o.u); z.SetUVs(1, o.wurzel); z.SetUVs(2, o.wer); z.SetUVs(3, o.weit); z.SetTriangles(o.d, 0); z.bounds = new Bounds(Vector3.zero, new(Gras.KLEIN + 2, 40, Gras.KLEIN + 2)); z.RecalculateUVDistributionMetrics();
        yield return new Gras.Schicht { stoff = Windig(stoff, "MX_GRAS"), netz = MotocrossBau.Lege(z), art = (int)art, kante = Gras.KLEIN, von = von * .8f, bis = bis * STREUT, schatten = schatten };
    }
    /// Rote Grube: struppige Sträucher, trockene Horste und dürre Äste (Laufzeit/Trockenbusch.cs) statt Nadeln, Moos und Heidelbeeren. Netze nur aus Sträuchern hängen am Kanal „Streu“, damit leere Felder nichts kosten
    static IEnumerable<Gras.Schicht> Trocken() => Unterholz(Unterwuchs.TrockenNah(), "nah", "trockenbusch").Concat(Unterholz(Unterwuchs.TrockenMitte(), "Mitte", "trockenbusch")).Concat(Unterholz(Unterwuchs.TrockenFern(), "fern", "trockenbusch", false, Graskarte.Art.Streu)).Concat(Unterholz(Unterwuchs.TrockenSchatten(), "Schatten", "trockenbusch", true, Graskarte.Art.Streu));

    /// Nach den Vorlagen aufrufen, solange HubSzenenBau noch offen ist. offen wie in Graskarte
    public static void Baue(Natur natur, Strecke T, Bewuchs plan, System.Func<float, float, float> offen, TerrainLayer[] grund)
    {
        if (!Geht) return; var uhr = System.Diagnostics.Stopwatch.StartNew(); var g = natur.gameObject.AddComponent<Gras>(); var karte = new Graskarte(T, plan, offen); string datei = MotocrossBau.Aus + "/Gras.asset"; bool da = false;
        int f = T.feld; float lo = 1e9f, hi = -1e9f; var boden = Boden(T); foreach (float h in boden) { lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h); } hi = Mathf.Max(hi, lo + 1); var hoch = new ushort[f * f]; for (int k = 0; k < hoch.Length; k++) hoch[k] = (ushort)Mathf.RoundToInt((boden[k] - lo) / (hi - lo) * 65535);
        var th = Bild("Grashöhe", f, TextureFormat.R16); th.SetPixelData(hoch, 0); th.Apply(false); var ta = Bild("Gras A", karte.n, TextureFormat.RGBA32); ta.SetPixels32(karte.a); ta.Apply(false); var tb = Bild("Gras B", karte.n, TextureFormat.RGBA32); tb.SetPixels32(karte.b); tb.Apply(false); var tc = Bild("Gras C", karte.n, TextureFormat.RGBA32); tc.SetPixelData(karte.c, 0); tc.Apply(false);
        g.hoehe = Merke(th, datei, ref da); g.maskeA = Merke(ta, datei, ref da); g.maskeB = Merke(tb, datei, ref da); g.maskeC = Merke(tc, datei, ref da); foreach (var t in new[] { th, ta, tb, tc }) Sperre(t); g.feld = new(T.x0, T.z0, T.weit, f); g.hub = new(lo, hi - lo); (g.zahl, g.waechst, g.unten, g.oben) = karte.Felder(T, Gras.KLEIN);
        // Die Ferne läuft in die Farbe der ersten Bodenschicht (Wiese, Moos), der Staub hat die der zweiten (lose Erde)
        if (grund is { Length: > 1 }) { g.fern = Mittel(grund[0]); g.staub = Mittel(grund[1]); g.staub.a = T.vorlage.kern is Waldkern ? .75f : .65f; } else if (T.vorlage.kern is Grubenkern) { g.staub = new(.42f, .19f, .10f, .75f); g.fern = AssetDatabase.LoadAssetAtPath<TerrainLayer>(MotocrossBau.Aus + "/grund.terrainlayer") is { } roter ? FernTrocken(Mittel(roter)) : new(.12f, .07f, .05f); }
        g.fern.a = T.frei ? 1 : T.vorlage.kern is Grubenkern ? 0 : T.vorlage.kern is Waldkern ? .3f : .45f; // wie weit das kurze Gras auch nah zur Bodenfarbe hin läuft: ganz auf der Parkwiese, halb auf der Heide
        int alle = 0; foreach (byte w in g.waechst) alle |= w; g.schichten = (T.frei ? PARKWIESE.Concat(SORTEN.Skip(1)) : SORTEN).Where(s => (alle >> (int)s.art & 1) != 0).SelectMany((s, i) => Schichten(s, 900 + i * 100, T.vorlage.kern is Grubenkern)).Concat(T.vorlage.kern is Grubenkern ? Trocken() : (alle >> (int)Graskarte.Art.Streu) != 0 ? Waldboden() : Enumerable.Empty<Gras.Schicht>()).ToArray();
        Debug.Log($"NATUR Gras: {g.schichten.Length} Netze, {g.schichten.Sum(s => s.netz.vertexCount) / 1000} Tsd. Ecken, {string.Join(", ", g.schichten.Select(s => $"{s.netz.name} {s.netz.GetIndexCount(0) / 3}"))}, {uhr.Elapsed.TotalSeconds:0.0} s");
    }
}
