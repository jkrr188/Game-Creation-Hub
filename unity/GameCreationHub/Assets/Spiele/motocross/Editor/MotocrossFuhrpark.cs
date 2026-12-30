using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Mx;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// Baut aus dem einen Motorrad-Modell (ein Zweitakter, CC-BY) die Bikes aus Mx.Bikes: Motor und Auspuff werden herausgetrennt,
/// Viertakter und Elektro bekommen eigene, dazu Farben, Aufkleber und Startnummern. Umgeschaltet wird im Spiel von Laufzeit/Fuhrpark.cs
public static class MotocrossFuhrpark
{
    /// Bilder für alle Strecken gemeinsam. Bei Änderungen am Aussehen FASSUNG hochzählen, sonst bleiben die alten Bilder liegen
    const string BILDER = "Assets/Erzeugt/motocross-bikes"; const int FASSUNG = 6;
    static readonly string[] ZWEI = { "wespe", "furie" }, VIER = { "luchs", "donner" }, VERBRENNER = { "wespe", "furie", "luchs", "donner" };
    static readonly List<(string gruppe, Mesh netz, string[] mats)> stuecke = new();

    // ---------- Das Modell zerlegen ----------
    static bool In(Bounds b, float x, float y0, float y1, float z0, float z1) => b.min.x > -x && b.max.x < x && b.min.y > y0 && b.max.y < y1 && b.min.z > z0 && b.max.z < z1;
    /// Zu welcher Baugruppe gehört ein zusammenhängendes Stück? null = bleibt am Rahmen
    static string Gruppe(string stoff, Bounds b)
    {
        var c = b.center; if (stoff is "plastik" or "weiss" or "kruemmer") return null;
        if (stoff == "alu" && b.size.z > .3f) return "auspuff";
        if (stoff == "dunkelgrau" && b.min.x > .10f && c.y > .5f && c.z < 0) return "kick";
        if (stoff == "dunkelgrau" && Mathf.Abs(c.y - .68f) < .03f && Mathf.Abs(c.z - .105f) < .03f) return "kopf";
        if (stoff == "chrom" && Mathf.Abs(c.y - .61f) < .03f && Mathf.Abs(c.z + .14f) < .03f && b.size.z > .06f) return "motor";
        return In(b, .115f, .425f, .79f, -.15f, .25f) ? "motor" : null;
    }
    /// Nimmt Motor und Auspuff aus dem Netz des Rahmens heraus und merkt sie sich für Baue
    public static void Zerlege(Mesh m, string[] mats)
    {
        stuecke.Clear(); var p = m.vertices; var nr = new Dictionary<Vector3Int, int>(); var id = p.Select(q => { var k = Vector3Int.RoundToInt(q * 8000); if (!nr.TryGetValue(k, out int i)) nr[k] = i = nr.Count; return i; }).ToArray();
        var neu = new Dictionary<string, Dictionary<string, List<int>>>(); void Zu(string g, string stoff, int[] d, int i) { if (!neu.TryGetValue(g, out var s)) neu[g] = s = new(); if (!s.TryGetValue(stoff, out var l)) s[stoff] = l = new(); l.Add(d[i]); l.Add(d[i + 1]); l.Add(d[i + 2]); }
        for (int s = 0; s < mats.Length; s++)
        {
            var d = m.GetTriangles(s); var par = Enumerable.Range(0, nr.Count).ToArray(); int W(int a) { while (par[a] != a) a = par[a] = par[par[a]]; return a; }
            for (int i = 0; i < d.Length; i += 3) { par[W(id[d[i]])] = W(id[d[i + 1]]); par[W(id[d[i + 1]])] = W(id[d[i + 2]]); }
            var b = new Dictionary<int, (Bounds b, int n)>(); for (int i = 0; i < d.Length; i++) { int w = W(id[d[i]]); if (!b.TryGetValue(w, out var x)) x = (new Bounds(p[d[i]], Vector3.zero), 0); x.b.Encapsulate(p[d[i]]); x.n++; b[w] = x; }
            var ziel = b.ToDictionary(x => x.Key, x => Gruppe(mats[s], x.Value.b)); var bleibt = new List<int>();
            for (int i = 0; i < d.Length; i += 3)
            {
                int w = W(id[d[i]]); string g = ziel[w];
                // Rahmen und Motorblock hängen im Modell zusammen: Was mitten im Rahmendreieck liegt, ist Motor
                if (g == null && mats[s] == "chrom" && b[w].n > 60000) { var c = (p[d[i]] + p[d[i + 1]] + p[d[i + 2]]) / 3; if (Mathf.Abs(c.x) < .088f && c.y > .43f && c.y < .76f && c.z > -.11f && c.z < .22f || c.x > .07f && new Vector2(c.z + .12f, c.y - .49f).magnitude < .088f) g = "motor"; }
                if (g == null) { bleibt.Add(d[i]); bleibt.Add(d[i + 1]); bleibt.Add(d[i + 2]); } else Zu(g, mats[s], d, i);
            }
            m.SetTriangles(bleibt, s);
        }
        foreach (var (g, l) in neu) stuecke.Add((g, Auszug(m, "Bike " + g, l.Values.ToArray()), l.Keys.ToArray()));
        Debug.Log("BIKES zerlegt: " + string.Join(", ", stuecke.Select(s => $"{s.gruppe} {s.netz.vertexCount} Ecken")));
    }
    /// Felge und Bremsscheibe haben im Modell denselben Stoff. Alles nah an der Achse wird „nabe“, damit nur die Felge bunt wird
    public static string[] Nabe(Mesh m, string[] mats, Vector3 achse)
    {
        int s = Array.IndexOf(mats, "schwarzmetall"); if (s < 0) return mats; if (!Stoffe.Gibt("nabe")) Stoffe.Fertig(Kopie("nabe", "schwarzmetall")); var p = m.vertices; var d = m.GetTriangles(s); List<int> aussen = new(), innen = new();
        for (int i = 0; i < d.Length; i += 3) { var c = (p[d[i]] + p[d[i + 1]] + p[d[i + 2]]) / 3 - achse; var l = c.y * c.y + c.z * c.z < .19f * .19f ? innen : aussen; for (int k = 0; k < 3; k++) l.Add(d[i + k]); }
        m.SetTriangles(aussen, s); m.subMeshCount++; m.SetTriangles(innen, m.subMeshCount - 1); return mats.Append("nabe").ToArray();
    }
    /// Verschiebt Dreiecke eines Stoffs, für die weg gilt (Mitte, Richtung), in einen anderen. Fehlt der Zielstoff, kommt er dazu
    static string[] Umhaengen(Mesh m, string[] mats, string von, string nach, Func<Vector3, Vector3, bool> weg)
    {
        int s = Array.IndexOf(mats, von), z = Array.IndexOf(mats, nach);
        if (s < 0) return mats;
        var p = m.vertices;
        var n = m.normals;
        var d = m.GetTriangles(s);
        List<int> bleibt = new(), geht = new();
        for (int i = 0; i < d.Length; i += 3)
        {
            int a = d[i], b = d[i + 1], c = d[i + 2];
            var l = weg((p[a] + p[b] + p[c]) / 3, (n[a] + n[b] + n[c]).normalized) ? geht : bleibt;
            for (int k = 0; k < 3; k++) l.Add(d[i + k]);
        }
        if (geht.Count == 0) { Debug.LogWarning($"BIKES nichts von {von} nach {nach}"); return mats; }
        if (z >= 0) geht.InsertRange(0, m.GetTriangles(z)); else { z = m.subMeshCount++; mats = mats.Append(nach).ToArray(); }
        m.SetTriangles(bleibt, s);
        m.SetTriangles(geht, z);
        return mats;
    }
    /// Rückseite und Rand der vorderen Nummerntafel werden dunkler Halter: Aus dem Helm war sie ein weißer Kasten mit grauem Rand
    public static void Tafel(Mesh m, string[] mats)
    {
        var vorn = new Vector3(0, .524f, .851f);
        Umhaengen(m, mats, "weiss", "dunkelgrau", (_, n) => Vector3.Dot(n, vorn) < .6f);
    }
    /// Die Sitzbank bekommt einen eigenen, griffigen Bezug
    public static string[] Sitz(Mesh m, string[] mats)
    {
        if (!Stoffe.Gibt("sitz")) Stoffe.Glatt("sitz", "#1e2023", .26f, 0, x =>
        {
            x.SetTexture("_DetailMap", Stoffe.Tex(MotocrossBau.Spiel + "/Texturen/fahrer_gewebe.png", linear: true));
            x.SetTextureScale("_DetailMap", Vector2.one * 22); // eine Masche rund 3 mm
            x.SetFloat("_DetailNormalScale", 1.6f);
            x.SetFloat("_DetailAlbedoScale", .9f);
            x.SetFloat("_DetailSmoothnessScale", .8f);
        });
        return Umhaengen(m, mats, "dunkelgrau", "sitz", (c, _) => c.y > .82f && c.z > -.61f && c.z < .115f && Mathf.Abs(c.x) < .10f);
    }
    /// Kupplungs- und Bremshebel stehen beim Motocross schräg nach unten: So liegt der Zeigefinger des stehenden Fahrers darauf.
    /// Gedreht wird um die Achse des Griffs, was dicker ist als der Griff selbst. Das Fahrernetz ist darauf gebaut
    public static void Hebel(Mesh m)
    {
        const float GRAD = 17, GRIFF_RADIUS = .0185f, UEBERGANG = .004f;
        var p = m.vertices;
        var n = m.normals;
        for (int i = 0; i < p.Length; i++)
        {
            if (Mathf.Abs(p[i].x) < .2f) continue;
            float s = Mathf.Sign(p[i].x);
            var mitte = new Vector3(s * .325f, 1.165f, .225f);
            var achse = new Vector3(1, s * .06f, -s * .16f).normalized;
            var d = p[i] - mitte;
            var laengs = achse * Vector3.Dot(d, achse);
            var quer = d - laengs;
            float w = GRAD * Mathf.Deg2Rad * Mathf.Clamp01((quer.magnitude - GRIFF_RADIUS) / UEBERGANG);
            p[i] = mitte + laengs + quer * Mathf.Cos(w) + Vector3.Cross(achse, quer) * Mathf.Sin(w);
            n[i] = Quaternion.AngleAxis(w * Mathf.Rad2Deg, achse) * n[i];
        }
        m.vertices = p;
        m.normals = n;
        m.RecalculateTangents();
        m.RecalculateBounds();
    }
    /// Eigenes Netz nur mit den benutzten Ecken
    static Mesh Auszug(Mesh m, string name, IList<int>[] unter)
    {
        var platz = new Dictionary<int, int>(); var alt = new List<int>(); var neu = unter.Select(l => l.Select(i => { if (!platz.TryGetValue(i, out int k)) { platz[i] = k = alt.Count; alt.Add(i); } return k; }).ToArray()).ToArray();
        var o = new Mesh { name = name, indexFormat = alt.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; T[] Nimm<T>(T[] q) => q.Length == 0 ? q : alt.Select(i => q[i]).ToArray();
        o.vertices = Nimm(m.vertices); o.normals = Nimm(m.normals); o.uv = Nimm(m.uv); o.tangents = Nimm(m.tangents); o.subMeshCount = neu.Length; for (int i = 0; i < neu.Length; i++) o.SetTriangles(neu[i], i); if (o.tangents.Length == 0) o.RecalculateTangents(); o.RecalculateBounds(); return o;
    }

    // ---------- Zusammenbauen ----------
    public static void Baue(Motorrad r, Transform fahrer)
    {
        Directory.CreateDirectory(BILDER); Material(); var f = r.gameObject.AddComponent<Fuhrpark>(); f.ids = Bikes.Alle.Select(b => b.id).ToArray(); var teile = new List<Fuhrpark.Teil>(); var fest = new List<Renderer>();
        GameObject Neu(string n, Mesh m, string[] mats, params string[] bikes)
        {
            try { MeshLodUtility.GenerateMeshLods(m, 4); } catch (Exception e) { Debug.LogWarning("BIKES LOD: " + e.Message); }
            m.RecalculateUVDistributionMetrics(); var o = MotocrossBau.Ding(n, r.koerper, MotocrossBau.Lege(m), mats); teile.Add(new Fuhrpark.Teil { o = o, bikes = bikes }); return o;
        }
        void Eigen(string n, Netz N, params string[] bikes) { var m = N.AlsMesh("Bike " + n, out var mats); foreach (var x in Neu(n, m, mats, bikes).GetComponents<Renderer>()) fest.Add(x); }
        foreach (var (g, m, mats) in stuecke) { var o = Neu(g, m, mats.Select(x => g == "motor" && x == "chrom" ? "guss" : x).ToArray(), g switch { "auspuff" => new[] { "wespe" }, "kick" => ZWEI, "kopf" => ZWEI, _ => VERBRENNER }); fest.Add(o.GetComponent<Renderer>()); }
        Eigen("Birne 500", Birne(), "furie"); Eigen("Viertakter", Viertakter(), VIER); Eigen("Auspuff 250", Auspuff(false), "luchs"); Eigen("Auspuff 450", Auspuff(true), "donner"); Eigen("Akku", Akku(), "volt");
        var cockpit = Cockpit().AlsMesh("Bike Cockpit", out var cm); cockpit.RecalculateUVDistributionMetrics();
        fest.Add(MotocrossBau.Ding("Cockpit", r.lenkung, MotocrossBau.Lege(cockpit), cm, -Motorrad.STEUER).GetComponent<Renderer>());
        var bank = Tankdeckel().AlsMesh("Bike Tankdeckel", out var tm); bank.RecalculateUVDistributionMetrics();
        fest.Add(MotocrossBau.Ding("Tankdeckel", r.koerper, MotocrossBau.Lege(bank), tm, Vector3.zero).GetComponent<Renderer>());
        var rohre = Standrohre().AlsMesh("Bike Standrohre", out var sm); rohre.RecalculateUVDistributionMetrics();
        fest.Add(MotocrossBau.Ding("Standrohre", r.gabel, MotocrossBau.Lege(rohre), sm, -Motorrad.STEUER).GetComponent<Renderer>());

        // Rauch der Zweitakter
        var q = MotocrossBau.Leer("Qualm", r.koerper, new(.085f, .86f, -.80f)); q.localRotation = Quaternion.LookRotation(new Vector3(.12f, .25f, -1)); f.qualm = Qualm(q.gameObject); teile.Add(new Fuhrpark.Teil { o = q.gameObject, bikes = ZWEI });

        // Startnummern und Aufkleber
        var s = r.GetComponent<Rivalenstoffe>(); var kleber = new List<GameObject>(); var faerben = new List<Fuhrpark.Faerbe>();
        void Kleben(string n, Mesh m, Transform ort, string stoff)
        {
            if (!m || !ort) return; var o = new GameObject(n); o.transform.SetParent(ort, false); o.AddComponent<MeshFilter>().sharedMesh = m; var x = o.AddComponent<MeshRenderer>(); x.shadowCastingMode = ShadowCastingMode.Off; kleber.Add(o);
            faerben.Add(new Fuhrpark.Faerbe { r = x, je = Bikes.Alle.Select(b => new Fuhrpark.Stoffsatz { m = new[] { Stoffe.Hol($"bike_{b.id}_{stoff}") } }).ToArray() });
        }
        Kleben("Nummer vorn", s.schildVorn, s.ortVorn, "nummer"); Kleben("Nummer Seite", s.schildSeite, s.ortSeite, "nummer"); var rahmen = r.koerper.Find("rahmen"); Kleben("Aufkleber", Verkleidung(rahmen), rahmen, "dekor");
        var lenker = r.lenkung.Find("lenkung"); Kleben("Lenkerpolster", Polster(lenker), lenker, "dekor");

        // Farben: alles am Motorrad außer Motor, Aufklebern und Fahrer
        foreach (var x in r.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (fest.Contains(x) || kleber.Contains(x.gameObject) || fahrer && x.transform.IsChildOf(fahrer)) continue; bool amRahmen = x.name is "rahmen" or "schwinge", rad = x.name.EndsWith("rad");
            string Fuer(Bike b, string alt) => alt switch { "plastik" => "lack", "gold" => "gabel", "weiss" => "tafel", "chrom" when amRahmen => "rahmen", "schwarzmetall" when rad => "felge", _ => null } is { } n && Stoffe.Gibt($"bike_{b.id}_{n}") ? $"bike_{b.id}_{n}" : null;
            var alt = x.sharedMaterials; faerben.Add(new Fuhrpark.Faerbe { r = x, je = Bikes.Alle.Select(b => new Fuhrpark.Stoffsatz { m = alt.Select(a => Fuer(b, a.name) is { } n ? Stoffe.Hol(n) : a).ToArray() }).ToArray() });
        }
        // Kleidung und Helm passend zum Bike: Beim Fahren sieht man vor allem den Fahrer
        if (fahrer) foreach (var x in fahrer.GetComponentsInChildren<Renderer>(true))
        {
            var alt = x.sharedMaterials; if (!alt.Any(a => KLEIDUNG.Contains(a.name) || a.name == "ocker")) continue; faerben.Add(new Fuhrpark.Faerbe { r = x, je = Bikes.Alle.Select(b => new Fuhrpark.Stoffsatz { m = alt.Select(a => Stoffe.Gibt($"bike_{b.id}_{a.name}") ? Stoffe.Hol($"bike_{b.id}_{a.name}") : a).ToArray() }).ToArray() });
        }
        f.teile = teile.ToArray(); f.faerben = faerben.ToArray(); f.dekor = kleber.ToArray(); f.staender = Staender(r.transform); MotocrossSchlamm.Baue(r, f); f.Setze(Bikes.Standard.id);
    }

    // ---------- Stoffe ----------
    static Material Kopie(string n, string von) { var x = Stoffe.Neu(n, "HDRP/Lit"); x.CopyPropertiesFromMaterial(Stoffe.Hol(von)); x.enableInstancing = true; return x; }
    static void Material()
    {
        Stoffe.Glatt("knopf", "#c2160f", .55f); Stoffe.Glatt("guss", "#77787a", .50f, 1); Stoffe.Glatt("topfalu", "#a6a8aa", .60f, 1); Stoffe.Glatt("titan", "#8d8279", .70f, 1); Stoffe.Glatt("russ", "#0b0b0b", .15f); Stoffe.Glatt("schlauch", "#141518", .45f); Stoffe.Glatt("rohstahl", "#7c7369", .58f, 1); Stoffe.Glatt("anlauf", "#6b4f63", .66f, 1); Stoffe.Glatt("topfschwarz", "#1c1d20", .62f, .6f); Stoffe.Glatt("magnesium", "#4b4a45", .5f, .9f); Stoffe.Glatt("kabel", "#ff6a00", .55f);
        var strom = Bikes.Finde("volt"); Stoffe.Glatt("leuchtband", strom.akzent, .5f, 0, x => Stoffe.Leuchtet(x, Stoffe.Hex(strom.akzent).linear, 9000)); Dreckig("akku", "#2c3036", .6f);
        MotocrossBau.Teilchen("qualm", new Color(.70f, .75f, .84f, .20f), (Texture2D)Stoffe.Hol("staub").GetTexture("_BaseColorMap"));
        var schrift = new Lazy<byte[]>(() => MotocrossPark.Schrift(Bikes.Alle.Select(b => b.name.ToUpperInvariant().Replace(" ", "  ")).Concat(Bikes.Alle.Select(Nummer)).ToArray(), 1, 11, TEXT_B, 40, TEXT_B - 80, .999f)); // erst, wenn wirklich ein Bild fehlt
        for (int i = 0; i < Bikes.Alle.Length; i++)
        {
            var b = Bikes.Alle[i]; string v = $"bike_{b.id}_";
            if (!b.Standard)
            {   // der 450er behält die Stoffe des Modells: Danach färben sich auch die Gegner um
                foreach (var k in KLEIDUNG) Kleidung(v + k, k, Stoffe.Hex(b.farbe), Stoffe.Hex(b.akzent)); var o = Kopie(v + "ocker", "ocker"); o.SetColor("_BaseColor", Stoffe.Hex(b.akzent)); Stoffe.Fertig(o);
                Dreckig(v + "lack", b.farbe, .60f); bool farbig = Stoffe.Hex(b.rahmen).maxColorComponent > .9f; Stoffe.Glatt(v + "rahmen", b.rahmen, .7f, farbig ? 0 : 1); Stoffe.Glatt(v + "gabel", b.gabel, .74f, 1); if (b.felge != Bikes.Standard.felge) Stoffe.Glatt(v + "felge", b.felge, .62f, b.motor == MotorArt.Elektro ? .3f : 1);
            }
            if (b.schild != Bikes.Standard.schild) { var t = Kopie(v + "tafel", "weiss"); t.SetColor("_BaseColor", Stoffe.Hex(b.schild)); Stoffe.Fertig(t); }
            Stoffe.Lit(v + "nummer", new Stoffe.Satz { farbe = Bild(v + "nummer", 256, 256, (x, y) => { float d = Text(schrift.Value, 5 + i, x / 256f, (y / 256f - .5f) * 2.0f + .5f, .64f); return Staubig(Color.Lerp(Stoffe.Hex(b.schild), Stoffe.Hex(b.ziffer), d), x / 256f, y / 256f); }) }, 1, Color.white, 0, .55f);
            Stoffe.Lit(v + "dekor", new Stoffe.Satz { farbe = Bild(v + "dekor", DEKOR_B, DEKOR_H * 2, (x, y) => Aufkleber(b, i, schrift.Value, x, y)) }, 1, Color.white, 0, .72f, 1, x => { x.SetFloat("_AlphaCutoffEnable", 1); x.SetFloat("_AlphaCutoff", .5f); });
        }
    }
    static string Nummer(Bike b) => b.hubraum > 0 ? b.hubraum.ToString() : "E";
    /// Bild rechnen, wenn es noch keines gibt. y = 0 ist unten
    static Texture2D Bild(string n, int b, int h, Func<int, int, Color> f)
    {
        string z = $"{BILDER}/{n}_{FASSUNG}.png"; if (!File.Exists(z)) { var o = new Color[b * h]; for (int y = 0; y < h; y++) for (int x = 0; x < b; x++) o[y * b + x] = f(x, y); var t = new Texture2D(b, h, TextureFormat.RGBA32, false); t.SetPixels(o); File.WriteAllBytes(z, t.EncodeToPNG()); Object.DestroyImmediate(t); AssetDatabase.ImportAsset(z); }
        return Stoffe.Tex(z, klemmen: true);
    }
    /// Lack in eigener Farbe mit demselben Dreck wie das blaue Plastik
    static void Dreckig(string n, string farbe, float glatt)
    {
        string z = $"{BILDER}/{n}_{FASSUNG}.png"; if (!File.Exists(z))
        {
            var p = Stoffe.Pixel(MotocrossBau.Spiel + "/Texturen/schmutz_plastik.jpg", out int w, out int h); var c = (Color)Stoffe.Hex(farbe) * .97f; var braun = new Color(84 / 255f, 57 / 255f, 38 / 255f); var o = new Color[w * h / 4];
            for (int y = 0; y < h / 2; y++) for (int x = 0; x < w / 2; x++) { var q = p[y * 2 * w + x * 2]; var k = Color.Lerp(c, braun, Mathf.Clamp01((q.r - q.b + 125) / 150f)); k.a = 1; o[y * (w / 2) + x] = k; }
            var t = new Texture2D(w / 2, h / 2, TextureFormat.RGB24, false); t.SetPixels(o); File.WriteAllBytes(z, t.EncodeToPNG()); Object.DestroyImmediate(t); AssetDatabase.ImportAsset(z);
        }
        var m = Kopie(n, "plastik"); m.SetTexture("_BaseColorMap", Stoffe.Tex(z)); m.SetFloat("_Smoothness", glatt); m.SetFloat("_SmoothnessRemapMax", glatt); Stoffe.Fertig(m);
    }

    static readonly string[] KLEIDUNG = { "fahrer", "helm" };
    /// Blau wird zur Farbe des Bikes, Ocker zum Akzent, Falten und Schatten bleiben (wie unity/werkzeuge/motocross-gegner.py)
    static void Kleidung(string n, string von, Color farbe, Color akzent)
    {
        string z = $"{BILDER}/{n}_{FASSUNG}.png"; if (!File.Exists(z))
        {
            var p = Stoffe.Pixel($"{MotocrossBau.Spiel}/Texturen/{(von == "helm" ? "helm_farbe" : von)}.jpg", out int w, out int h); int s = w > 1024 ? 2 : 1, b = w / s, l = h / s; var o = new Color[b * l];
            for (int y = 0; y < l; y++) for (int x = 0; x < b; x++)
            {
                var q = p[y * s * w + x * s]; float blau = Mathf.Clamp01((q.b - Mathf.Max(q.r, q.g)) / 60f), gelb = Mathf.Clamp01((Mathf.Min(q.r, q.g) - q.b) / 90f); var c = Color.Lerp((Color)q, farbe * Mathf.Clamp(q.b / 165f, .35f, 1.2f), blau); c = Color.Lerp(c, akzent * Mathf.Clamp(q.r / 245f, .35f, 1.05f), gelb); c.a = 1; o[y * b + x] = c;
            }
            var t = new Texture2D(b, l, TextureFormat.RGB24, false); t.SetPixels(o); File.WriteAllBytes(z, t.EncodeToPNG()); Object.DestroyImmediate(t); AssetDatabase.ImportAsset(z);
        }
        var m = Kopie(n, von); m.SetTexture("_BaseColorMap", Stoffe.Tex(z, klemmen: true)); Stoffe.Fertig(m);
    }

    // ---------- Aufkleber ----------
    const int TEXT_B = 1024, TEXT_H = 256, DEKOR_B = 1024, DEKOR_H = 768;
    /// Deckung der Schrift Nummer nr an der Stelle u, v im Feld (0 … 1). eng = so viel der Feldbreite wird benutzt
    static float Text(byte[] t, int nr, float u, float v, float eng = 1)
    {
        u = (u - .5f) * eng + .5f; if (t == null || u <= 0 || u >= 1 || v <= 0 || v >= 1) return 0; return t[(nr * TEXT_H + (int)(v * TEXT_H)) * TEXT_B + (int)(u * TEXT_B)] / 255f;
    }
    /// Gebrauchte Folie: feiner Staubschleier mit Wolken. u, v = 0 … 1
    static Color Staubig(Color c, float u, float v)
    {
        float wolke = Mathf.PerlinNoise(u * 7 + 3, v * 7 + 9) * .65f + Mathf.PerlinNoise(u * 31, v * 31 + 5) * .35f;
        var o = Color.Lerp(c, new Color(.47f, .37f, .26f), .04f + .45f * Mathf.Clamp01(wolke - .48f));
        o.a = c.a;
        return o;
    }
    /// Ein Bildpunkt des Aufklebers aus vier Proben: Kanten werden glatt. Durchsichtige Punkte tragen die Lackfarbe, sonst säumt der Akzent jeden Streifen
    static Color Aufkleber(Bike b, int nr, byte[] text, int x, int y)
    {
        Color summe = default;
        for (int k = 0; k < 4; k++)
        {
            int px = Mathf.Min(x + (k & 1), DEKOR_B - 1), py = Mathf.Min(y % DEKOR_H + (k >> 1), DEKOR_H - 1);
            var c = Muster(b, nr, text, y >= DEKOR_H ? px : DEKOR_B - 1 - px, px, py);
            summe += new Color(c.r * c.a, c.g * c.a, c.b * c.a, c.a);
        }
        if (summe.a < .01f) { var lack = (Color)Stoffe.Hex(b.farbe); lack.a = 0; return lack; }
        return Staubig(new Color(summe.r / summe.a, summe.g / summe.a, summe.b / summe.a, summe.a / 4), x / (float)DEKOR_B, y / (float)DEKOR_H);
    }
    /// Aufkleber auf der Kühlerverkleidung. x läuft nach vorn, bild von links nach rechts (für die Schrift), y nach oben. Durchsichtig = Lack
    static Color Muster(Bike b, int nr, byte[] text, int x, int bild, int y)
    {
        float a = x / (float)DEKOR_B * 1.333f, v = y / (float)DEKOR_H, q = a - v * .55f; Color akzent = Stoffe.Hex(b.akzent), dunkel = new(.055f, .06f, .07f), hell = new(.94f, .93f, .90f); Color? c = null; static float M(float s, float l) => Mathf.Repeat(s, l);
        switch (b.id)
        {
            case "wespe": if (q > .10f && q < .86f && M(q, .15f) < .035f + .085f * Mathf.Clamp01((q - .1f) / .7f)) c = dunkel; break;
            case "luchs": { float k = M(q, .13f); float spitz = .058f * Mathf.Clamp01((.95f - v) * 2) * Mathf.Clamp01((v - .05f) * 2.5f); if (q > .36f && q < .75f && k < spitz) c = hell; else if (q > .78f) c = dunkel; break; }
            case "donner": { float z = q + .10f * (Mathf.Abs(M(v * 3.2f, 1) - .5f) * 2); if (z > .58f && z < .70f) c = akzent; else if (z > .72f && z < .745f || z > .535f && z < .56f) c = hell; break; }
            case "furie": if (q > .62f) c = akzent; else if (q > .52f) c = M(a * 14, 1) < .5f != M(v * 14 * .75f, 1) < .5f ? hell : dunkel; else if (q > .46f) c = new Color(1, .86f, .05f); break;
            case "volt": { float knick = v > .55f ? q : a - .55f * .55f + (v - .55f) * .35f; if (knick > .30f && knick < .66f && M(knick, .06f) < .013f) c = akzent; else if (knick > .72f && knick < .80f) c = akzent; break; }
        }
        // Name in der Mitte, rundherum etwas Luft
        float tu = (bild / (float)DEKOR_B - .5f) / .74f + .5f, tv = (v - .47f) / (.185f * 1.333f) + .5f; if (tu > -.02f && tu < 1.02f && tv > .16f && tv < .84f) { c = null; if (Text(text, nr, tu, tv) > .5f) c = b.id is "wespe" ? dunkel : b.id == "volt" ? akzent : hell; }
        var o = c ?? new Color(akzent.r, akzent.g, akzent.b, 0); return o;
    }
    /// Außenflächen der Kühlerverkleidung, 1,5 mm angehoben. Links und rechts haben je eine Bildhälfte, damit die Schrift nirgends spiegelt
    static Mesh Verkleidung(Transform rahmen)
    {
        var m = rahmen.GetComponent<MeshFilter>().sharedMesh; int unter = Array.FindIndex(rahmen.GetComponent<MeshRenderer>().sharedMaterials, x => x.name == "plastik"); var p = m.vertices; var n = m.normals; var d = m.GetTriangles(unter); List<Vector3> v = new(), no = new(); List<Vector2> u = new(); var t = new List<int>();
        for (int i = 0; i < d.Length; i += 3)
        {
            var N = (n[d[i]] + n[d[i + 1]] + n[d[i + 2]]).normalized; var c = (p[d[i]] + p[d[i + 1]] + p[d[i + 2]]) / 3; if (Mathf.Abs(N.x) < .42f || N.x * c.x < 0 || Mathf.Abs(c.x) < .05f || c.y < .62f || c.y > 1.04f || c.z < -.12f || c.z > .43f) continue; float s = Mathf.Sign(c.x);
            for (int k = 0; k < 3; k++) { var q = p[d[i + k]]; t.Add(v.Count); v.Add(q + n[d[i + k]] * .0015f); no.Add(n[d[i + k]]); u.Add(new((q.z - .155f) * s / .54f + .5f, Mathf.Clamp01((q.y - .83f) / .405f + .5f) * .498f + (s > 0 ? .501f : .001f))); }
        }
        var g = new Mesh { name = "Bike Aufkleber" }; g.SetVertices(v); g.SetNormals(no); g.SetUVs(0, u); g.SetTriangles(t, 0); g.RecalculateTangents(); g.RecalculateBounds(); return MotocrossBau.Lege(g);
    }

    /// Oberseite des Lenkerpolsters, 1 mm angehoben: Darauf steht der Name des Bikes, immer im Blick aus dem Helm
    static Mesh Polster(Transform lenker)
    {
        var netz = lenker.GetComponent<MeshFilter>().sharedMesh;
        int unter = Array.FindIndex(lenker.GetComponent<MeshRenderer>().sharedMaterials, x => x.name == "plastik");
        var p = netz.vertices;
        var n = netz.normals;
        var d = netz.GetTriangles(unter);
        var oben = V(0, .837f, -.468f);
        var hinauf = V(0, .468f, .837f);
        const float MITTE = .0068f, BREITE = .24f; // Lage des Polsters im Modell
        List<Vector3> v = new(), no = new();
        for (int i = 0; i < d.Length; i += 3)
        {
            var m = (p[d[i]] + p[d[i + 1]] + p[d[i + 2]]) / 3;
            if (Mathf.Abs(m.x) > .13f || m.y < 1.07f || m.z > .34f) continue;
            if (Vector3.Dot((n[d[i]] + n[d[i + 1]] + n[d[i + 2]]).normalized, oben) < .75f) continue;
            for (int k = 0; k < 3; k++) { v.Add(p[d[i + k]] + n[d[i + k]] * .001f); no.Add(n[d[i + k]]); }
        }
        if (v.Count == 0) { Debug.LogWarning("BIKES kein Lenkerpolster gefunden"); return null; }
        float unten = v.Min(q => Vector3.Dot(q, hinauf)), hoch = v.Max(q => Vector3.Dot(q, hinauf)), mitteHoch = (unten + hoch) / 2;
        // Bildausschnitt: der Schriftzug in der oberen Hälfte des Aufklebers, im selben Seitenverhältnis
        const float AUSSCHNITT = 1.14f; // so breit, dass der Name zwischen die Klettbänder passt
        var u = v.Select(q => new Vector2(.5f + (q.x - MITTE) / BREITE * AUSSCHNITT, .5f + .5f * Mathf.Clamp01(.47f + (Vector3.Dot(q, hinauf) - mitteHoch) / BREITE * AUSSCHNITT * DEKOR_B / DEKOR_H))).ToList();
        var g = new Mesh { name = "Bike Lenkerpolster" };
        g.SetVertices(v); g.SetNormals(no); g.SetUVs(0, u); g.SetTriangles(Enumerable.Range(0, v.Count).ToArray(), 0);
        g.RecalculateTangents(); g.RecalculateBounds();
        return MotocrossBau.Lege(g);
    }
    /// Was aus dem Helm am Lenker auffällt: Züge und Bremsschlauch, Ringe der Griffe, Ausschalter. Maße im Raum des Motorrads
    static Netz Cockpit()
    {
        var N = new Netz();
        Zug(N, "schlauch", 8, 6, (V(-.228f, 1.162f, .238f), .0042f), (V(-.192f, 1.168f, .330f), .0042f), (V(-.155f, 1.110f, .368f), .0042f), (V(-.100f, 1.020f, .358f), .0042f), (V(-.050f, .950f, .338f), .0042f)); // Kupplung
        foreach (float x in new[] { 0, .011f }) // Gas: zwei dünne Züge nebeneinander
            Zug(N, "schlauch", 7, 6, (V(.238f + x, 1.164f, .238f), .0032f), (V(.224f + x, 1.182f, .322f), .0032f), (V(.166f + x, 1.120f, .362f), .0032f), (V(.098f + x, 1.010f, .352f), .0032f), (V(.050f + x, .940f, .335f), .0032f));
        Zug(N, "schlauch", 9, 6, (V(.226f, 1.160f, .282f), .0052f), (V(.186f, 1.162f, .345f), .0052f), (V(.152f, 1.080f, .381f), .0052f), (V(.118f, .970f, .380f), .0052f), (V(.105f, .870f, .372f), .0052f)); // Bremse
        foreach (int s in new[] { -1, 1 })
        {
            var mitte = V(s * .325f, 1.165f, .225f);
            var aussen = V(1, s * .06f, -s * .16f).normalized * s;
            foreach (var (ab, dick) in new[] { (-.063f, .027f), (.058f, .022f) }) // innen breiter Ring gegen Blasen, außen das Griffende
            {
                var p = mitte + aussen * ab;
                Zug(N, "gummi", 24, 1, (p - aussen * .0035f, .0170f), (p - aussen * .0025f, dick * .95f), (p, dick), (p + aussen * .0025f, dick * .95f), (p + aussen * .0035f, .0170f));
            }
        }
        N.Kasten("schwarzmetall", V(-.243f, 1.180f, .226f), V(.020f, .022f, .026f), .004f);
        N.Rohr("knopf", V(-.243f, 1.190f, .222f), V(-.243f, 1.197f, .219f), .0065f, -1, 14, true);

        // Bremspumpe rechts: Ausgleichsbehälter mit Deckel und zwei Schrauben, davor der Zylinder mit Anschluss des Schlauchs
        N.Push(Matrix4x4.TRS(V(.228f, 1.202f, .262f), Quaternion.Euler(-14, 9, 0), Vector3.one));
        N.Kasten("guss", V(0, 0, 0), V(.054f, .022f, .036f), .006f);
        N.Kasten("schwarzmetall", V(0, .0135f, 0), V(.058f, .006f, .040f), .0025f);
        foreach (int s in new[] { -1, 1 }) Schraube(N, V(s * .021f, .0150f, 0), Vector3.up, .0042f);
        N.Rohr("schlauch", V(0, -.001f, -.0165f), V(0, -.001f, -.0195f), .0062f, -1, 14, true); // Schauglas zum Fahrer
        N.Pop();
        Zug(N, "guss", 14, 1, (V(.268f, 1.182f, .278f), .0085f), (V(.262f, 1.182f, .279f), .0105f), (V(.206f, 1.176f, .288f), .0105f), (V(.200f, 1.175f, .289f), .0080f));
        // Kupplung links: Einstellrad am Zug mit Gummitülle
        Zug(N, "schwarzmetall", 12, 1, (V(-.226f, 1.166f, .262f), .0078f), (V(-.218f, 1.168f, .284f), .0078f));
        Zug(N, "gummi", 12, 1, (V(-.218f, 1.168f, .284f), .0072f), (V(-.208f, 1.171f, .304f), .0050f));
        // Schellen der Hebel: je zwei Schrauben zum Fahrer hin
        foreach (int s in new[] { -1, 1 }) foreach (float y in new[] { 1.146f, 1.180f }) Schraube(N, V(s * .222f, y, .2075f), V(0, .30f, -.95f), .0042f);

        // Lenkerpolster: Bezug mit zwei Klettbändern und einem Keder rundum, sonst ist es nur ein Kasten
        var oben = V(0, .873f, -.488f);
        var hinauf = V(0, .488f, .873f);
        N.Push(Matrix4x4.TRS(V(-.007f, 0, 0) + oben * .8835f + hinauf * .7650f, Quaternion.LookRotation(hinauf, oben), Vector3.one));
        foreach (int s in new[] { -1, 1 })
        {
            N.Kasten("schlauch", V(s * .098f, .0008f, 0), V(.016f, .0036f, .058f), .0012f);
            N.Kasten("schwarzmetall", V(s * .098f, .0022f, -.014f), V(.018f, .0036f, .012f), .0012f);
        }
        foreach (int s in new[] { -1, 1 }) Zug(N, "schlauch", 6, 1, (V(-.112f, 0, s * .026f), .0014f), (V(.112f, 0, s * .026f), .0014f));
        N.Pop();
        return N;
    }
    /// Entlüftungsschlauch vom Tankdeckel in den Lenkkopf, Griffrand am Deckel, Querrippen und Nähte auf der Sitzbank
    static Netz Tankdeckel()
    {
        const float MITTE = .0085f, BANK = .9666f;
        var N = new Netz();
        var deckel = V(.009f, 1.024f, .163f);
        N.Rohr("schwarzmetall", deckel, deckel + V(0, .008f, 0), .0070f, .0045f, 12, true);
        Zug(N, "schlauch", 8, 6, (deckel + V(0, .006f, 0), .0032f), (deckel + V(.004f, .030f, .012f), .0032f), (deckel + V(.008f, .046f, .052f), .0032f), (V(.012f, 1.052f, .258f), .0032f));
        for (int i = 0; i < 12; i++)
        {
            float w = i * Mathf.PI / 6;
            N.Kasten("dunkelgrau", deckel + V(Mathf.Sin(w) * .0315f, -.009f, Mathf.Cos(w) * .0315f), V(.006f, .013f, .006f), .0015f);
        }
        for (int i = 0; i < 10; i++) N.Kasten("sitz", V(MITTE, BANK + .0004f, -.46f + i * .048f), V(.118f, .0042f, .0075f), .0018f);
        foreach (int s in new[] { -1, 1 }) Zug(N, "schlauch", 5, 1, (V(MITTE + s * .0635f, BANK, -.50f), .0014f), (V(MITTE + s * .0635f, BANK, .015f), .0014f));
        return N;
    }
    /// Blanke Innenrohre der Gabel. Sie hängen am Rad und tauchen beim Einfedern in die goldenen Rohre, vorher klaffte dort beim Ausfedern eine Lücke
    static Netz Standrohre()
    {
        const float DICK = .0195f, UNTEN = .385f, LANG = .40f; // reicht vom Achshalter bis weit ins goldene Rohr
        var N = new Netz();
        var achse = V(0, .899f, -.438f);
        foreach (float x in new[] { -.070f, .090f })
        {
            var fuss = V(x, UNTEN, .6645f);
            Zug(N, "chrom", 18, 1, (fuss, DICK), (fuss + achse * LANG, DICK));
            var staub = V(x, .572f, .5735f); // Staubring über dem Schützer
            Zug(N, "gummi", 18, 1, (staub, .0285f), (staub + achse * .010f, .0285f), (staub + achse * .016f, .0215f));
        }
        return N;
    }

    // ---------- Eigene Teile ----------
    static Vector3 V(float x, float y, float z) => new(x, y, z);
    /// Rohr durch Punkte mit eigenem Halbmesser, weich gebogen (fein > 1) und glatt schattiert
    static void Zug(Netz N, string mat, int seg, int fein, params (Vector3 p, float r)[] k)
    {
        var o = new List<(Vector3 p, float r)>(); (Vector3 p, float r) A(int i) => k[Mathf.Clamp(i, 0, k.Length - 1)];
        for (int i = 0; i < k.Length - 1; i++) for (int j = 0; j < fein; j++) { float q = j / (float)fein; Vector3 a = A(i - 1).p, b = A(i).p, c = A(i + 1).p, d = A(i + 2).p; o.Add((fein == 1 ? b : .5f * (2 * b + (c - a) * q + (2 * a - 5 * b + 4 * c - d) * q * q + (3 * b - a - 3 * c + d) * q * q * q), Mathf.Lerp(A(i).r, A(i + 1).r, Mathf.SmoothStep(0, 1, q)))); } o.Add(k[^1]);
        var s = Vector3.zero; int start = 0; float lang = 0; for (int i = 0; i < o.Count; i++)
        {
            var vor = o[Mathf.Min(i + 1, o.Count - 1)]; var her = o[Mathf.Max(i - 1, 0)]; var w = vor.p - her.p; var d = w.normalized; float steig = (vor.r - her.r) / Mathf.Max(1e-4f, w.magnitude); if (i == 0) s = Vector3.Cross(d, Mathf.Abs(d.y) > .9f ? Vector3.right : Vector3.up); s = (s - d * Vector3.Dot(s, d)).normalized; var t = Vector3.Cross(d, s); if (i > 0) lang += (o[i].p - o[i - 1].p).magnitude;
            for (int j = 0; j <= seg; j++) { float a = j * Mathf.PI * 2 / seg; var nn = s * Mathf.Cos(a) + t * Mathf.Sin(a); int e = N.Ecke(o[i].p + nn * o[i].r, (nn - d * steig).normalized, new Vector2(a * .04f, lang)); if (i == 0 && j == 0) start = e; }
            if (i > 0) for (int j = 0; j < seg; j++) { int a = start + (i - 1) * (seg + 1) + j, b = a + seg + 1; N.Dreieck(mat, a, a + 1, b); N.Dreieck(mat, a + 1, b + 1, b); }
        }
    }
    /// Endtopf mit Kappe, zwei Schellen und schwarzem Loch
    static void Topf(Netz N, Vector3 a, Vector3 b, float r, string rohr, string kappe)
    {
        var d = (b - a).normalized; float l = (b - a).magnitude; Zug(N, kappe, 24, 1, (a, .019f), (a + d * .012f, .022f), (a + d * .055f, r * 1.02f), (a + d * .070f, r * 1.02f)); Zug(N, rohr, 24, 1, (a + d * .062f, r), (a + d * (l - .06f), r)); Zug(N, kappe, 24, 1, (a + d * (l - .068f), r * 1.03f), (a + d * (l - .035f), r * 1.03f), (a + d * (l - .008f), r * .62f), (b, r * .50f), (b + d * .001f, r * .42f));
        N.Rohr("russ", b - d * .03f, b - d * .004f, r * .44f, -1, 16, true); foreach (float q in new[] { .36f, .70f }) { Zug(N, "schwarzmetall", 24, 1, (a + d * (l * q - .009f), r * 1.01f), (a + d * (l * q - .007f), r * 1.05f), (a + d * (l * q + .007f), r * 1.05f), (a + d * (l * q + .009f), r * 1.01f)); }
    }
    static void Schraube(Netz N, Vector3 p, Vector3 d, float r = .0055f) => N.Rohr("chrom", p, p + d * .006f, r, -1, 6, true);
    /// Runder Deckel an der Motorseite (s = −1 links, 1 rechts) mit Stufe und Schraubenkranz
    static void Deckel(Netz N, int s, Vector3 m, float r, float dick, string aussen, string innen)
    {
        var x = V(s, 0, 0); Zug(N, aussen, 32, 1, (m, r), (m + x * dick * .75f, r), (m + x * dick, r * .90f), (m + x * dick * 1.02f, r * .60f)); N.Rohr(innen, m + x * dick * .8f, m + x * (dick + .004f), r * .66f, -1, 28, true); for (int i = 0; i < 7; i++) { float w = i * Mathf.PI * 2 / 7; Schraube(N, m + x * dick * .93f + V(0, Mathf.Sin(w), Mathf.Cos(w)) * r * .84f, x); }
    }

    /// Großer Zylinderkopf mit Ventildeckel, Wasserschläuchen und Motordeckeln: So sieht man den Viertakter sofort
    static Netz Viertakter()
    {
        var N = new Netz(); N.Push(Matrix4x4.TRS(V(.005f, .700f, .105f), Quaternion.Euler(-6, 0, 0), Vector3.one));
        N.Kasten("alu", V(0, -.012f, 0), V(.128f, .036f, .146f), .008f); for (int i = 0; i < 3; i++) N.Kasten("alu", V(0, .016f + i * .015f, 0), V(.134f, .006f, .150f), .002f); N.Kasten("alu", V(0, .030f, 0), V(.120f, .056f, .138f), .006f); // Kopf mit Rippen
        N.Kasten("magnesium", V(0, .080f, -.004f), V(.118f, .046f, .122f), .016f); foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) Schraube(N, V(x * .047f, .102f, -.004f + z * .049f), Vector3.up); N.Rohr("schlauch", V(0, .098f, -.004f), V(0, .128f, -.004f), .013f, .010f, 12, true); N.Kasten("magnesium", V(-.069f, .020f, 0), V(.016f, .100f, .060f), .006f); // Steuerkette links
        N.Pop(); Deckel(N, 1, V(.092f, .492f, -.115f), .078f, .036f, "magnesium", "topfalu"); Deckel(N, 1, V(.060f, .478f, .040f), .040f, .036f, "magnesium", "topfalu"); Deckel(N, -1, V(-.066f, .490f, .045f), .056f, .030f, "magnesium", "topfalu");
        foreach (int s in new[] { -1, 1 }) Zug(N, "schlauch", 10, 6, (V(s * .040f, .715f, .165f), .012f), (V(s * .062f, .735f, .200f), .012f), (V(s * .095f, .745f, .225f), .012f), (V(s * .115f, .790f, .245f), .012f)); return N;
    }
    /// Krümmer vorn aus dem Kopf, rechts am Motor vorbei unter die Seitentafel. zwei = 450er mit einem Topf auf jeder Seite
    static Netz Auspuff(bool zwei)
    {
        var N = new Netz(); string rohr = zwei ? "titan" : "kruemmer"; foreach (int s in zwei ? new[] { 1, -1 } : new[] { 1 })
        {
            Vector3 P(float x, float y, float z) => V(s * x, y, z); Zug(N, rohr, 18, 8, (P(.018f, .690f, .170f), .021f), (P(.030f, .678f, .232f), .021f), (P(.060f, .628f, .262f), .021f), (P(.095f, .572f, .222f), .021f), (P(.112f, .552f, .130f), .021f), (P(.114f, .562f, .020f), .021f), (P(.110f, .598f, -.110f), .021f), (P(.098f, .645f, -.230f), .021f), (P(.086f, .682f, -.350f), .020f));
            Zug(N, "schwarzmetall", 18, 1, (P(.017f, .692f, .160f), .029f), (P(.019f, .689f, .176f), .029f), (P(.020f, .688f, .178f), .022f)); if (!zwei) Zug(N, "titan", 18, 4, (P(.108f, .560f, .185f), .024f), (P(.113f, .551f, .120f), .034f), (P(.114f, .556f, .055f), .024f)); // Kammer im Krümmer
            Topf(N, P(.086f, .680f, -.345f), P(.098f, .862f, zwei ? -.775f : -.830f), zwei ? .046f : .052f, zwei ? "topfschwarz" : "topfalu", zwei ? "titan" : "topfschwarz");
        }
        return N;
    }
    /// Dicke Birne aus rohem Stahl mit Schweißnähten für den 500er
    static Netz Birne()
    {
        var N = new Netz(); var k = new[] { (V(.012f, .600f, .185f), .024f), (V(.020f, .575f, .262f), .027f), (V(.045f, .505f, .300f), .038f), (V(.080f, .440f, .235f), .054f), (V(.104f, .440f, .130f), .063f), (V(.112f, .490f, .020f), .058f), (V(.112f, .562f, -.085f), .040f), (V(.100f, .625f, -.200f), .021f), (V(.086f, .672f, -.330f), .015f) }; Zug(N, "rohstahl", 24, 8, k);
        for (int i = 1; i < 8; i++) { var d = (k[i + 1].Item1 - k[i - 1].Item1).normalized; var (p, r) = k[i]; Zug(N, "anlauf", 24, 1, (p - d * .006f, r * .995f), (p - d * .002f, r + .0022f), (p + d * .002f, r + .0022f), (p + d * .006f, r * .995f)); }
        Topf(N, V(.086f, .670f, -.325f), V(.096f, .845f, -.760f), .036f, "topfalu", "topfschwarz"); return N;
    }
    /// Akkukasten mit Kühlrippen und Lichtband, darunter der Motor mit orangen Starkstromkabeln
    static Netz Akku()
    {
        var N = new Netz(); N.Push(Matrix4x4.TRS(V(0, .640f, .062f), Quaternion.Euler(-9, 0, 0), Vector3.one)); N.Kasten("akku", V(0, 0, 0), V(.172f, .285f, .262f), .022f); N.Kasten("schwarzmetall", V(0, .150f, 0), V(.150f, .030f, .220f), .010f);
        foreach (int s in new[] { -1, 1 }) { for (int i = 0; i < 8; i++) N.Kasten("topfalu", V(s * .090f, -.062f + i * .022f, 0), V(.022f, .0075f, .222f), .0025f); N.Kasten("leuchtband", V(s * .091f, -.096f, 0), V(.012f, .013f, .214f), .003f); N.Kasten("schwarzmetall", V(s * .088f, -.096f, 0), V(.010f, .030f, .232f), .002f); foreach (int z in new[] { -1, 1 }) foreach (float y in new[] { -.124f, .126f }) Schraube(N, V(s * .085f, y, z * .108f), V(s, 0, 0), .007f); }
        N.Pop(); var m = V(0, .462f, -.062f); N.Rohr("alu", m + V(-.088f, 0, 0), m + V(.088f, 0, 0), .074f, -1, 36, true); for (int i = 0; i < 9; i++) N.Rohr("magnesium", m + V(-.070f + i * .0165f, 0, 0), m + V(-.064f + i * .0165f, 0, 0), .080f, -1, 36, true);
        foreach (int s in new[] { -1, 1 }) { Deckel(N, s, m + V(s * .084f, 0, 0), .066f, .018f, "topfalu", "topfschwarz"); } Zug(N, "leuchtband", 32, 1, (m + V(.101f, 0, 0), .049f), (m + V(.104f, 0, 0), .049f), (m + V(.104f, 0, 0), .044f), (m + V(.101f, 0, 0), .044f));
        for (int i = 0; i < 3; i++) Zug(N, "kabel", 10, 6, (V(.080f, .530f + i * .006f, .150f - i * .022f), .0075f), (V(.108f, .505f, .140f - i * .024f), .0075f), (V(.112f, .490f, .085f - i * .024f), .0075f), (V(.092f, .505f, .035f - i * .022f), .0075f), (V(.070f, .505f, .012f - i * .022f), .0075f)); return N;
    }
    /// Montageständer für die Garage und die geparkten Bikes
    static GameObject Staender(Transform e)
    {
        var N = new Netz(); N.Kasten("schwarzmetall", V(0, .338f, .02f), V(.24f, .018f, .34f), .005f); N.Kasten("gummi", V(0, .352f, .02f), V(.22f, .012f, .32f), .004f); foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) { N.Rohr("alu", V(x * .10f, .335f, .02f + z * .15f), V(x * .19f, .012f, .02f + z * .21f), .015f, -1, 12, true); N.Rohr("gummi", V(x * .185f, .03f, .02f + z * .207f), V(x * .192f, 0, .02f + z * .212f), .024f, -1, 12, true); }
        foreach (int s in new[] { -1, 1 }) { N.Rohr("alu", V(s * .165f, .10f, -.17f), V(s * .165f, .10f, .21f), .011f, -1, 10); N.Rohr("alu", V(-.165f, .10f, .02f + s * .19f), V(.165f, .10f, .02f + s * .19f), .011f, -1, 10); } var m = N.AlsMesh("Bike Ständer", out var mats); m.RecalculateUVDistributionMetrics(); var o = MotocrossBau.Ding("Ständer", e, MotocrossBau.Lege(m), mats); o.SetActive(false); return o;
    }
    static ParticleSystem Qualm(GameObject o)
    {
        var p = o.AddComponent<ParticleSystem>(); var h = p.main; h.maxParticles = 60; h.simulationSpace = ParticleSystemSimulationSpace.World; h.startSpeed = new ParticleSystem.MinMaxCurve(.8f, 1.8f); h.startLifetime = new ParticleSystem.MinMaxCurve(.5f, 1.1f); h.startSize = new ParticleSystem.MinMaxCurve(.14f, .26f); h.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2); h.gravityModifier = -.03f; h.loop = true; h.playOnAwake = true;
        var e = p.emission; e.rateOverTime = 5; e.enabled = false; var f = p.shape; f.enabled = true; f.shapeType = ParticleSystemShapeType.Cone; f.angle = 9; f.radius = .01f; var g = p.sizeOverLifetime; g.enabled = true; g.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, .3f), new Keyframe(.3f, 1), new Keyframe(1, 2.4f)));
        var c = p.colorOverLifetime; c.enabled = true; var v = new Gradient(); v.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(.0f, 0), new GradientAlphaKey(1, .12f), new GradientAlphaKey(0, 1) }); c.color = v; var r = o.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = Stoffe.Hol("qualm"); r.shadowCastingMode = ShadowCastingMode.Off; return p;
    }

    // ---------- Geparkte Bikes am Start des Freeride-Parks ----------
    static readonly List<(string name, Vector3 ort, Quaternion dreh)> reihe = new();
    public static void Reihe(Transform w, Strecke T, Motorrad vorlage)
    {
        reihe.Clear(); var e = MotocrossBau.Leer("Geparkte Bikes", w); for (int i = 0; i < Bikes.Alle.Length; i++)
        {
            var b = Bikes.Alle[i]; var p = T.Ort(T.Start - 13.5f + i * 2.1f, -T.W - 4.2f, out float yaw); float gier = yaw * Mathf.Rad2Deg + 32; /* links vor dem Startbogen, Motor und Auspuff zur Strecke */ var vorn = Quaternion.Euler(0, gier, 0) * Vector3.forward; var quer = Quaternion.Euler(0, gier, 0) * Vector3.right; float H(Vector3 q) => T.Sicht(q.x, q.z);
            float nick = Mathf.Atan2(H(p + vorn * .74f) - H(p - vorn * .74f), 1.48f) * Mathf.Rad2Deg; p.y = Mathf.Max(H(p), (H(p + vorn * .74f) + H(p - vorn * .74f)) / 2);
            var o = Object.Instantiate(vorlage.gameObject, e); o.name = b.name; o.transform.SetPositionAndRotation(p, Quaternion.Euler(-nick, gier, 0)); var f = o.GetComponent<Fuhrpark>(); f.Setze(b.id); f.Aufbocken(true); Object.DestroyImmediate(o.GetComponentInChildren<Fahrer>(true).gameObject); if (f.qualm) Object.DestroyImmediate(f.qualm.gameObject); var weg = f.teile.Where(t => t.o && !t.o.activeSelf).Select(t => t.o).ToArray(); Object.DestroyImmediate(f); foreach (var x in weg) Object.DestroyImmediate(x);
            Object.DestroyImmediate(o.GetComponent<Rivalenstoffe>()); Object.DestroyImmediate(o.GetComponent<Schlamm>()); Object.DestroyImmediate(o.GetComponent<Motorrad>()); o.AddComponent<Geparkt>(); reihe.Add((b.name, p, Quaternion.Euler(0, gier, 0)));
        }
    }
    /// einzeln = jedes Bike noch einmal nah, sonst nur die ganze Reihe
    public static void Fotos(Action<string, Vector3, Vector3, float> P, bool einzeln)
    {
        if (reihe.Count == 0) return; var m = reihe[2]; var ab = m.dreh * Quaternion.Euler(0, -32, 0); P("Fünf Bikes", m.ort + ab * V(6.4f, 1.55f, .3f), m.ort + ab * V(0, .62f, 0), 58);
        if (einzeln) foreach (var (n, p, d) in reihe) P(n, p + d * V(2.15f, .95f, .75f), p + d * V(0, .62f, -.02f), 46);
    }

    // ---------- Probefahrt ----------
    /// Jedes Bike fährt die Strecke im Kopf ab: Kommt es über alle Sprünge, und wie verschieden sind die Zeiten? Ergebnis in Library/Hub/bikes-probe-<strecke>.txt
    public static void Probe(Strecke T, Bewuchs plan)
    {
        var baeume = plan.Hindernisse().ToList(); var zeilen = new string[Bikes.Alle.Length]; Parallel.For(0, zeilen.Length, nr => // jede Fahrt hat ihr eigenes Fahrwerk, Strecke und Bäume werden nur gelesen
        {
            var bike = Bikes.Alle[nr];
            MotorradWerte W() { var w = new MotorradWerte(); if (!bike.Standard) bike.Fuelle(new MotorradWerte(), w); return w; }
            var a = new Fahrwerk(T, W()); float zeit = 0, weg = 0, t50 = 0, t100 = 0, x0 = a.x, z0 = a.z; while (zeit < 7) { a.Schritt(new Steuer { gas = 1 }); zeit += Fahrwerk.DT; if (t50 == 0 && a.tempo > 50 / 3.6f) t50 = zeit; if (t100 == 0 && a.tempo > 100 / 3.6f) t100 = zeit; if (zeit <= 3) weg = new Vector2(a.x - x0, a.z - z0).magnitude; }
            var kopf = FormattableString.Invariant($"{bike.name}: 0-50 {t50:0.00} s, 0-100 {t100:0.00} s, nach 3 s {weg:0} m"); var arten = new[] { ("ruhig", 0f), ("Vollgas", .95f) }; var s = new string[arten.Length];
            Parallel.For(0, arten.Length, k =>
            {
                var (art, gas) = arten[k];
                var f = new Fahrwerk(T, W()) { baeume = baeume }; var bot = new Bot(f) { vollgas = gas }; float von = f.prog, uhr = 0; while (uhr < 300 && f.prog - von < T.L) { f.Schritt(bot.Denk()); uhr += Fahrwerk.DT; }
                s[k] = FormattableString.Invariant($"{art} {uhr:0.0} s, {f.stuerze} Stürze {string.Join(" ", f.sturzOrte.Select(q => $"{q.warum}@{q.s:0}"))}, zu kurz/weit {f.spruenge.Count(q => q.daneben < 0)}/{f.spruenge.Count(q => q.daneben > 0)}");
            });
            zeilen[nr] = kopf + " · " + string.Join(" · ", s);
        });
        foreach (var z in zeilen) Debug.Log("BIKES " + T.id + " " + z); Directory.CreateDirectory("Library/Hub"); File.WriteAllLines($"Library/Hub/bikes-probe-{T.id}.txt", zeilen);
    }
}
