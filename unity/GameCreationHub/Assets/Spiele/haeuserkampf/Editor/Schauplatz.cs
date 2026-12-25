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

/// Zweiter Teil von Strasse: was die Schauplätze unterscheidet (Tageszeit, Nässe, Krieg), begehbare Häuser, besondere Orte
/// und der Ablauf über mehrere Szenen. Mehrere Szenen teilen sich die Materialien, ein voller Lauf auch die Netze:
///   Strasse.Vorbereiten("Netze", alle); foreach (id) Strasse.Einsatz(id); Strasse.Fertig();
/// Ein Teilbau (alle = false) und ein einzelner Strasse.Einsatz("m2") legen alles in die Netz-Datei der eigenen Szene.
public static partial class Strasse
{
    public static readonly string[] Missionen = { "m1", "m2", "m3", "m4", "m5", "m6" };
    const string DATEN = "Assets/Daten/haeuserkampf/strasse-";

    /// Szene eines Einsatzes: m1 = Strasse.unity, m2 … = M2.unity, s1 … = Straßenrausch
    public static string Pfad(string id) => id == "m1" ? Szene : $"{(id[0] == 's' ? "Assets/Spiele/strassenrausch" : Materialien.Spiel)}/{id.ToUpperInvariant()}.unity";
    /// Ordner für Bildvolumen und Wegenetz der Szene
    static string Ordner(string id) => id == "m1" ? Materialien.Aus : $"{Materialien.Aus}/{id.ToUpperInvariant()}";

    // ---------- Werte je Einsatz ----------
    class Werte
    {
        public string id = "m1", zeit = "abend"; public bool krieg = true, innen; public float nass, nacht;
        /// Anteil leuchtender Laternen, ihre Stärke (Candela) und Reichweite, Helligkeit von Feuer und Zimmerlampen
        public float laternen = .42f, laterne = 3600, laterneWeit = 12, feuer = 9000, zimmer = 900, schaden = 1, pfuetzen;
        /// Stellen (X, Z), an denen Häuser Granatlöcher bekommen
        public (float, float)[] loecher = Array.Empty<(float, float)>();
        /// Plätze, die der Spieler sieht: Start, Orte, besondere Stellen; dazu die Gegner
        public List<Vector3> plaetze = new(), gegner = new();

        const float MITTE1 = 25.8f; // Straße von Mission 1
        static float Weit(Vector3 a, Vector3 b) => Vector2.Distance(new(a.x, a.z), new(b.x, b.z));
        /// Sieht der Spieler diesen Ort aus der Nähe?
        public bool Nah(Vector3 p, float d) => id == "m1" ? Mathf.Abs(p.x - MITTE1) < d : plaetze.Any(q => Weit(p, q) < d + 6) || gegner.Any(q => Weit(p, q) < d * .7f);
        /// Straßenstück, auf dem gespielt wird (mehr Spuren)
        public bool Haupt(Vector3 a, Vector3 b)
        {
            if (id == "m1") return Mathf.Abs(a.x - 25.794f) < .1f && Mathf.Abs(a.z - b.z) > .5f * Vector3.Distance(a, b);
            float l = Vector3.Distance(a, b); var r = (b - a) / l; return plaetze.Any(p => Weit(p, a + r * Mathf.Clamp(Vector3.Dot(p - a, r), 0, l)) < 9);
        }
    }
    static Werte W = new();

    /// Daten und Werte eines Einsatzes laden
    static void Lies(string id)
    {
        D = JObject.Parse(File.ReadAllText(DATEN + id + ".json"));
        innenRaeume.Clear();
        float[] Linien(int a, int b) => D["strassen"].Where(s => Mathf.Abs((float)s["von"][a] - (float)s["bis"][a]) < .1f).Select(s => (float)s["von"][a]).Distinct().OrderBy(x => x).ToArray();
        sx = Linien(0, 2); sz = Linien(2, 0);
        W = new Werte { id = id, zeit = (string)D["zeit"] ?? "abend", loecher = new[] { (16.9f, -56.9f), (34.7f, -51.3f), (34.7f, -36.3f), (17.0f, 6.8f), (34.7f, 6.8f), (16.2f, 20f), (34.7f, 50f), (16f, 49.8f) } };
        if (id == "m1") return;
        var w = D["wetter"]; W.nacht = (float?)w?["nacht"] ?? 0; W.krieg = ((int?)D["stadtteil"]?["krieg"] ?? 1) > 0; W.innen = D["haeuser"].Any(h => h["innen"] is JObject);
        // Nachts ist der Boden immer feucht: Erst die Spiegelungen machen die Laternen schön
        W.nass = Mathf.Max((float?)w?["nass"] ?? 0, .55f * W.nacht); W.pfuetzen = W.nass > .4f ? W.nass * .42f : 0;
        W.schaden = W.krieg ? 1 : .35f; W.laternen = W.zeit switch { "nacht" => .85f, "abend" => .75f, _ => 0 };
        if (W.zeit == "nacht") { W.laterne = 9000; W.laterneWeit = 17; W.feuer = 3200; W.zimmer = 520; } else if (W.zeit == "tag") W.zimmer = 1500;
        W.plaetze.Add(V(D["start"]["ort"])); if (D["orte"] is JObject orte) W.plaetze.AddRange(orte.Properties().Select(o => V(o.Value["p"]))); W.plaetze.AddRange(D["szenen"].Select(s => V(s["ort"])));
        W.gegner.AddRange(D["gegner"].Select(g => V(g["ort"])));
        W.loecher = W.krieg ? W.plaetze.SelectMany(p => new[] { (p.x - 9, p.z + 4), (p.x + 9, p.z - 4) }).Take(8).ToArray() : Array.Empty<(float, float)>();
    }

    // ---------- Szenen nacheinander bauen, Netze teilen ----------
    static NetzLager sammel;
    static readonly Dictionary<string, List<Autos.Teil>> autoQuelle = new();
    static readonly Dictionary<string, (Mesh, string[])> autoNetze = new();
    class Fund { public float Hoehe; public List<Haus.Stueck> stuecke; public List<Haus.Fleck> flecken; public List<Vector3> loecher; public (Mesh, Material[]) netz; }
    static readonly Dictionary<string, Fund> hausNetze = new();
    static readonly Dictionary<string, (Innen haus, (Mesh, Material[]) huelle, (Mesh, Material[]) raeume)> innenNetze = new();

    static NetzLager NeuesLager(string name)
    {
        string p = $"{Materialien.Aus}/{name}.asset"; AssetDatabase.DeleteAsset(p); var l = ScriptableObject.CreateInstance<NetzLager>(); AssetDatabase.CreateAsset(l, p); return l;
    }
    /// Was hier abgelegt wird, benutzen alle Szenen dieses Laufs
    static T Gemeinsam<T>(Func<T> bau)
    {
        var alt = lager; if (sammel) lager = sammel;
        try { return bau(); } finally { lager = alt; }
    }

    static bool vorbereitet;
    /// Einmal vor mehreren Einsätzen: Pipeline, Waffen, Figuren, Materialien. alle = true: leere Netz-Datei „name“ für alle zusammen.
    /// false (Teilbau): jede Szene für sich. „name“ bleibt dann, wie sie ist, daran hängen die Szenen, die gerade nicht gebaut werden
    public static void Vorbereiten(string name, bool alle = true)
    {
        var uhr = System.Diagnostics.Stopwatch.StartNew(); autoQuelle.Clear(); VergissNetze();
        Directory.CreateDirectory(Materialien.Aus); Licht.Pipeline(); SpielBau.Vorlagen(); Materialien.Alle(); InnenStoffe();
        sammel = alle ? NeuesLager(name) : null; bauartDatei = $"{Materialien.Aus}/{name}_Bauart.json"; bauart.Clear();
        if (!alle && File.Exists(bauartDatei))
            try { foreach (var p in JObject.Parse(File.ReadAllText(bauartDatei)).Properties()) bauart[p.Name] = p.Value.ToObject<float[]>(); } catch (Newtonsoft.Json.JsonException) { Debug.LogWarning("STRASSE Bauart unlesbar, Häuser können etwas anders aussehen: " + bauartDatei); }
        vorbereitet = true; Debug.Log($"STRASSE Vorlagen und Materialien: {uhr.Elapsed.TotalSeconds:0.0} s, Netze {(alle ? "gemeinsam" : "je Szene")}");
    }
    public static void Fertig() { sammel = null; vorbereitet = false; SzenenListe(); }
    static void VergissNetze() { teile.Clear(); modelle.Clear(); gescannt.Clear(); autoNetze.Clear(); hausNetze.Clear(); innenNetze.Clear(); }

    /// Wer ein Haus oder Auto als Erster baut, gibt den späteren Einsätzen Startzahl, Schaden und Loch vor. Ein voller Lauf schreibt das auf,
    /// damit ein Teilbau dieselben Häuser und Beulen bekommt
    static readonly Dictionary<string, float[]> bauart = new(); static string bauartDatei;
    static float[] Bauart(string wer, params float[] werte) { if (!bauart.TryGetValue(wer, out var b)) bauart[wer] = b = werte; return b; }

    /// Einen Einsatz als Szene bauen, speichern und offen lassen
    public static void Einsatz(string id)
    {
        if (vorbereitet) { BaueSzene(id); return; }
        Vorbereiten(id[0] == 's' ? "Netze_Rausch" : "Netze", false); try { BaueSzene(id); } finally { vorbereitet = false; }
    }
    static void BaueSzene(string id)
    {
        var uhr = System.Diagnostics.Stopwatch.StartNew(); void Zeit(string n) => Debug.Log($"STRASSE {id} Zeit {n}: {uhr.Elapsed.TotalSeconds:0.0} s");
        if (!File.Exists(DATEN + id + ".json")) throw new FileNotFoundException("STRASSE Daten fehlen, erst node tools/unity/export-haeuserkampf.mjs", DATEN + id + ".json");
        if (!sammel) VergissNetze(); // sonst hinge die Szene an der Netz-Datei der vorigen
        Lies(id); feuer.Clear(); scharf.Clear(); AssetDatabase.SaveAssets();
        string pfad = Pfad(id), aus = Ordner(id), np = "Netze_" + id.ToUpperInvariant(); Directory.CreateDirectory(aus); Directory.CreateDirectory(Path.GetDirectoryName(pfad)); AssetDatabase.Refresh();
        var szene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); welt = new GameObject("Straße").transform; lager = NeuesLager(np);
        Aufbauen(Zeit);
        SpielBau.Wege(V(D["grenze"]["min"]), V(D["grenze"]["max"]), W.innen ? 8 : 5, aus); Zeit("Wegenetz");
        AssetDatabase.SaveAssets(); EditorSceneManager.SaveScene(szene, pfad); if (id[0] == 'm') SzenenListe(); if (sammel) File.WriteAllText(bauartDatei, JObject.FromObject(bauart).ToString()); Zeit("fertig");
        long Kb(string p) => File.Exists(p) ? new FileInfo(p).Length / 1000 : 0; int Zahl<T>() where T : Object => Object.FindObjectsByType<T>(FindObjectsSortMode.None).Length;
        Debug.Log($"STRASSE {id} fertig: {Zahl<MeshRenderer>()} Objekte, {Zahl<DecalProjector>()} Decals, {Zahl<Light>()} Lichter, Szene {Kb(pfad)} KB, eigene Netze {Kb($"{Materialien.Aus}/{np}.asset")} KB, gemeinsame {(sammel ? Kb(AssetDatabase.GetAssetPath(sammel)) : 0)} KB");
    }
    static void SzenenListe() => EditorBuildSettings.scenes = Missionen.Select(Pfad).Where(File.Exists).Select(p => new EditorBuildSettingsScene(p, true)).ToArray();

    /// Rauch und Feuer: Sie brauchen keine Fernstufen, sonst wie Teil
    static Mesh Wolke(Func<Mesh> bau, string name) { if (!teile.TryGetValue("Wolke " + name, out var t) || !t.m) teile["Wolke " + name] = t = (Gemeinsam(() => Ablegen(bau())), Array.Empty<Material>()); return t.m; }
    /// Nasse Fassung der Straße auf dasselbe Netz legen
    static (Mesh, Material[]) Nass((Mesh m, Material[] mat) t)
    {
        if (W.nass < .4f) return t;
        return (t.m, t.mat.Select(x => x && Materialien.Gibt(x.name + "_nass") ? Materialien.Hol(x.name + "_nass") : x).ToArray());
    }
    /// Gehwege und Bordsteine hängen nur am Straßenraster: Schauplätze im selben Viertel teilen sie sich
    static (Mesh, Material[]) Block(string name, Netz n)
    {
        string wer = "Raster " + string.Join(" ", sx.Concat(sz).Select(x => x.ToString("0.0"))) + name;
        if (!teile.TryGetValue(wer, out var t) || !t.m) teile[wer] = t = Gemeinsam(() => Fest(name, n)); return t;
    }
    /// Dasselbe Haus steht in mehreren Einsätzen: Fassade nur einmal rechnen und ablegen
    static Fund Hausnetz(Platz h, int[] seiten, int nr, float schaden, int loch)
    {
        string wer = $"{h.p.x:0.0} {h.p.z:0.0} {h.w:0.0} {h.t:0.0} {h.yaw:0} {string.Concat(seiten)} {W.krieg}";
        if (hausNetze.TryGetValue(wer, out var f) && f.netz.Item1) return f;
        var a = Bauart(wer, 100 + nr * 7, schaden, loch); var H = new Haus((int)a[0], a[1]); H.Baue(h.w, h.t, seiten, (int)a[2]); return hausNetze[wer] = new Fund { Hoehe = H.Hoehe, stuecke = H.stuecke, flecken = H.flecken, loecher = H.loecher, netz = Gemeinsam(() => Fest($"Haus {nr}", H.N)) };
    }

    // ---------- Materialien ----------
    static void InnenStoffe()
    {
        Color w = Color.white; string T = Materialien.Spiel + "/Texturen/"; Stoffe.Satz I(string id) => Stoffe.Bib("innen", id); var putz = Stoffe.CC0("painted_plaster_wall"); var wand = I("wand_gestrichen"); var holz = I("moebelholz"); var hell = I("laminat"); var stoff = I("polsterstoff"); stoff.farbe = null; // die Vorlage ist rot, hier zählen nur Webmuster und Glanz
        // Nasser Boden: dunkler und glatter, die Pfützen kommen aus der Maske
        var maske = Stoffe.Tex(T + "strasse_maske.png", linear: true, strom: false); Stoffe.Satz asph = Stoffe.CC0("asphalt_02"), pfl = Stoffe.CC0("cobblestone_05"), geh = Stoffe.Bib("stadt", "gehwegplatten"), schutt = Stoffe.CC0("concrete_debris");
        Stoffe.Schichten("fahrbahn_nass", maske, (asph, 3, new Color(.50f, .49f, .48f), .38f, .88f, 1), (pfl, 2.4f, new Color(.42f, .40f, .38f), .32f, .86f, 1.1f), (asph, 3, new Color(.10f, .10f, .10f), .95f, .985f, .05f), (schutt, 2, new Color(.32f, .29f, .26f), .2f, .6f, 1));
        Stoffe.Schichten("gehweg_nass", maske, (geh, 1.8f, new Color(.36f, .35f, .34f), .3f, .84f, 1.1f), (schutt, 2, new Color(.34f, .31f, .29f), .2f, .6f, 1), (geh, 1.8f, new Color(.17f, .165f, .16f), .7f, .95f, .4f), (geh, 1.8f, new Color(.26f, .245f, .23f), .25f, .7f, 1));
        // Fassaden der begehbaren Häuser
        foreach (var (n, c) in new[] { ("rosa", "#b98f7a"), ("blau", "#8a979c"), ("salbei", "#97a088"), ("grau", "#9b988f"), ("weiss", "#cfc8b8") }) Stoffe.Lit("fassade_" + n, putz, 3, Stoffe.Hex(c), 0, .45f, 1);
        // Böden
        Stoffe.Lit("in_parkett", I("parkett"), 2, w * .8f, .05f, .8f); Stoffe.Lit("in_laminat", I("laminat"), 2, w * .8f, 0, .75f); Stoffe.Lit("in_dielen", I("eiche_dielen"), 1.7f, new Color(.72f, .62f, .52f), 0, .7f);
        Stoffe.Lit("in_fliesen_boden", I("bodenfliesen"), 1.6f, w * .8f, .1f, .9f); Stoffe.Lit("in_teppichboden", I("teppich"), 1.4f, new Color(2.2f, 2.1f, 2), 0, .2f); Stoffe.Lit("in_schwelle", I("holz_dunkel"), 2, w * .8f, 0, .6f);
        foreach (var (n, c) in new[] { ("rot", "#7d3a30"), ("blau", "#3c5068"), ("beige", "#a4937a") }) Stoffe.Lit("in_teppich_" + n, I("teppich"), .9f, Stoffe.Hex(c) * 3.2f, 0, .15f);
        // Wände und Decke
        foreach (var (n, c) in new[] { ("weiss", "#d8d2c4"), ("beige", "#cdbb99"), ("salbei", "#a3ab8f"), ("grau", "#a9a9a4"), ("blau", "#8fa0ad"), ("rosa", "#c4a197") }) Stoffe.Lit("in_wand_" + n, wand, 2.4f, Stoffe.Hex(c) * 1.45f, 0, .35f);
        Stoffe.Lit("in_tapete", I("tapete_alt"), 2.2f, w * 1.3f, 0, .35f); Stoffe.Lit("in_badfliesen", I("badfliesen"), 1.5f, w * .85f, .1f, .95f); Stoffe.Lit("in_fliesen_weiss", I("fliesen_weiss"), 1.5f, w * .85f, .1f, .95f); Stoffe.Lit("in_decke", wand, 2.6f, Stoffe.Hex("#d6d1c6") * 1.45f, 0, .2f);
        // Möbel
        Stoffe.Lit("in_holz_hell", hell, 2.6f, new Color(1.35f, 1.35f, 1.3f), 0, .55f); Stoffe.Lit("in_eiche", hell, 2.6f, new Color(1.2f, 1.12f, 1), 0, .6f); Stoffe.Lit("in_holz_mittel", I("eiche_dielen"), 2.2f, new Color(1.2f, 1.1f, .95f), 0, .55f);
        Stoffe.Lit("in_holz_dunkel", holz, 1.5f, new Color(1.15f, 1.05f, 1), 0, .6f); Stoffe.Lit("in_nussbaum", holz, 1.5f, new Color(1.7f, 1.5f, 1.35f), 0, .6f);
        foreach (var (n, c) in new[] { ("beige", "#b5a68d"), ("grau", "#6f7174"), ("blau", "#3f556e"), ("gruen", "#4f5d45"), ("rot", "#8a3b2e") }) Stoffe.Lit("in_stoff_" + n, stoff, .8f, Stoffe.Hex(c), 0, .2f);
        Stoffe.Lit("in_bettwaesche", stoff, .8f, Stoffe.Hex("#d9d5ca"), 0, .15f, .5f); Stoffe.Lit("in_decke_bett", stoff, .8f, Stoffe.Hex("#56687a"), 0, .15f, .7f); Stoffe.Lit("in_leder", I("leder"), 1, new Color(.62f, .5f, .42f), .1f, .7f);
        foreach (var (n, c) in new[] { ("weiss", "#cfccc4"), ("schwarz", "#1a1a1b"), ("anthrazit", "#34383b"), ("salbei", "#8b967c") }) Stoffe.Glatt("in_lack_" + n, c, .62f);
        Stoffe.Lit("in_marmor", I("marmor"), 1.6f, w * .85f, .3f, .95f); Stoffe.Glatt("in_arbeitsplatte", "#3a3a39", .6f); Stoffe.Glatt("in_keramik", "#d9d8d2", .9f); Stoffe.Lit("in_metall", I("metall_gebuerstet"), 1, w * .8f, .2f, .8f, .6f, x => x.SetFloat("_Metallic", 1)); Stoffe.Glatt("in_metall_dunkel", "#232425", .55f, .6f);
        Stoffe.Glatt("in_karton", "#8a6a45", .2f); Stoffe.Glatt("in_topf", "#8c4f35", .35f); Stoffe.Glatt("in_blatt", "#33502a", .45f); Stoffe.Glatt("in_bildschirm", "#07090b", .94f); Stoffe.Glatt("in_spiegel", "#c9ced0", .985f, 1); Stoffe.Glatt("in_wasser", "#4f6a70", .97f);
        Stoffe.Glatt("in_glas", "#aebfc2", .97f, 0, x => { Stoffe.Durchsichtig(x, .10f); x.SetFloat("_TransparentBackfaceEnable", 0); x.SetFloat("_DoubleSidedEnable", 1); });
        Stoffe.Glatt("in_lampe", "#fff0d8", .4f, 0, x => Stoffe.Leuchtet(x, new Color(1, .82f, .58f), 5200)); Stoffe.Glatt("in_schirm", "#e6d3b0", .15f, 0, x => { Stoffe.Leuchtet(x, new Color(1, .74f, .45f), 420); x.SetFloat("_DoubleSidedEnable", 1); });
        foreach (var (n, c) in new[] { (0, "#7f6a4c"), (1, "#5d7382"), (2, "#8c5a45"), (3, "#6d7a5b") }) Stoffe.Lit("in_bild" + n, new Stoffe.Satz { farbe = Stoffe.Tex(T + "plakate.png", klemmen: true) }, 1, Stoffe.Hex(c) * 1.6f, 0, .5f);
        // Zeichen und Parolen (eigene Zeichnung aus src/kit/bau/spuren.js), ausgeschnitten
        var z = new Stoffe.Satz { farbe = Stoffe.TexBlatt(T + "zeichen.png") }; foreach (var (n, c) in new[] { ("hell", "#e2dcca"), ("rot", "#7a1f16"), ("blau", "#1c2f4d"), ("gelb", "#d6a640") }) Stoffe.Blatt("zeichen_" + n, z, Stoffe.Hex(c), .2f);
        Stoffe.Glatt("kordon_blau", "#22365a", .6f, 0, x => x.SetFloat("_CoatMask", .5f)); Stoffe.Glatt("kordon_weiss", "#c2c1b8", .6f); Stoffe.Glatt("warn_gelb", "#b5a63c", .5f); Stoffe.Glatt("warn_rot", "#a8321d", .5f); Stoffe.Glatt("huetchen", "#d8541e", .4f); Stoffe.Lit("matratze", new Stoffe.Satz { farbe = Stoffe.Tex(T + "matratze.jpg"), normal = stoff.normal }, .9f, w, 0, .15f, .6f); Stoffe.Lit("altes_blech", new Stoffe.Satz { farbe = Stoffe.Tex(T + "auto_lack2.jpg"), maske = Stoffe.Tex(T + "auto_maske.png", linear: true, klemmen: true) }, 3, w, .05f, .7f, .5f); Stoffe.Lit("tuch", stoff, 1.2f, Stoffe.Hex("#cfc7b2"), 0, .1f); Stoffe.Lit("plane", stoff, 1.2f, Stoffe.Hex("#3e4a5c"), 0, .2f);
        Stoffe.Glatt("flutlicht", "#ffffff", .5f, 0, x => Stoffe.Leuchtet(x, new Color(.86f, .92f, 1), 22000)); Stoffe.Glatt("blau_an", "#0a1c58", .9f, 0, x => Stoffe.Leuchtet(x, new Color(.15f, .35f, 1), 9000)); Stoffe.Glatt("kerze", "#ffd9a0", .3f, 0, x => Stoffe.Leuchtet(x, new Color(1, .62f, .25f), 9000)); Stoffe.Glatt("wachs", "#ded5bd", .4f);
    }

    // ---------- Begehbare Häuser ----------
    static readonly List<Innenstimmung.Raum> innenRaeume = new();
    static void Begehbar(Platz h, int nr, Transform eltern)
    {
        string wer = $"{h.p.x:0.0} {h.p.z:0.0} {h.yaw:0} {W.krieg}";
        if (!innenNetze.TryGetValue(wer, out var t) || !t.huelle.Item1)
        {
            var neu = new Innen(h.innen, 700 + Mathf.RoundToInt(Mathf.Abs(h.p.x * 7 + h.p.z * 3)), W.krieg);
            innenNetze[wer] = t = (neu, Gemeinsam(() => Fest("Haus begehbar", neu.huelle)), Gemeinsam(() => Fest("Zimmer", neu.raeume)));
        }
        var q = Quaternion.Euler(0, h.yaw, 0); var wo = new Vector3(h.p.x, (float)h.innen["boden"], h.p.z); var o = Setze($"Haus begehbar {nr}", t.huelle, wo, q, eltern); Setze("Zimmer", t.raeume, wo, q, o.transform);
        var koll = new GameObject("Kollider").transform; koll.SetParent(o.transform, false);
        foreach (var k in t.haus.kloetze) { var c = new GameObject(k.name); c.transform.SetParent(koll, false); c.transform.SetLocalPositionAndRotation(k.mitte, k.dreh); Kasten(c, Vector3.zero, k.groesse); }
        var moebel = new GameObject("Möbel").transform; moebel.SetParent(o.transform, false);
        foreach (var m in h.innen["moebel"])
        {
            var p = V(m["ort"]); float yaw = (float)m["yaw"]; string art = (string)m["art"]; var s = Setze("Möbel " + art, Teil(Moebel.Schluessel(m), () => Moebel.Baue(m)), wo + q * p, q * Quaternion.Euler(0, yaw, 0), moebel, 1, art is not ("bild" or "teppich" or "deckenlampe" or "garderobe"));
            if (Moebel.Kollider(m) is { } g) { bool hart = art is "badewanne" or "waschmaschine" or "toilette"; s.name = (hart ? "Fliesen " : "Holz ") + art; Kasten(s, new(0, g.y / 2, Moebel.Mittig(m) ? 0 : g.z / 2), g); }
        }
        foreach (var l in h.innen["lampen"])
        {   // Ohne Schatten, deshalb kurze Reichweite: Sonst scheint es durch Wände und Decken
            var L = new GameObject("Zimmerlampe"); L.transform.SetParent(o.transform, false); L.transform.SetLocalPositionAndRotation(V(l["ort"]) + Vector3.down * .12f, Quaternion.identity); L.AddHDLight(LightType.Point); var li = L.GetComponent<Light>();
            li.color = new Color(1, .80f, .58f); li.lightUnit = LightUnit.Candela; li.intensity = W.zimmer * (float)l["staerke"]; li.range = 5.2f; li.shadows = LightShadows.None; var hd = L.GetComponent<HDAdditionalLightData>(); hd.fadeDistance = 45; hd.affectsVolumetric = false;
        }
        innenRaeume.Add(new Innenstimmung.Raum { mitte = wo + Vector3.up * t.haus.Hoehe / 2, halb = new(h.w / 2 + .2f, t.haus.Hoehe / 2 + .2f, h.t / 2 + .2f), yaw = h.yaw });
        if (!W.krieg) return; var z = new Zufall(900 + nr); for (int i = 0; i < 6; i++) Fleck(o.transform, "d_einschuss", wo + q * new Vector3(z.Z(-.45f, .45f) * h.w, z.Z(.6f, 5), h.t / 2 + .15f), q * Vector3.forward, Vector2.one * z.Z(.8f, 1.8f), z.Z(0, 360), new Rect(0, 0, 1, 1), .25f, 45);
    }

    // ---------- Licht, Blicke, Spieler ----------
    static string Mittag()
    {   // Himmel des Hubs, nur kopiert
        const string Z = Materialien.Aus + "/Himmel/mittag_wolken.hdr"; if (File.Exists(Z)) return Z;
        Directory.CreateDirectory(Path.GetDirectoryName(Z)); File.Copy($"{Stoffe.Bibliothek}/himmel/mittag_wolken/sky.hdr", Z); AssetDatabase.Refresh(); return Z;
    }
    static void Beleuchte(Transform licht, Vector3 sonne, Color farbe)
    {
        var s = new Stimmung.Werte { sonne = sonne, farbe = farbe };
        switch (W.zeit)
        {
            case "nacht": // Mondlicht wie im Film: blau und dunkel, aber lesbar
                s.bild = Mittag(); s.lux = 55; s.himmel = 30; s.hell = new(5.6f, 9); s.belichtung = -.1f; s.sicht = 95; s.dunst = new(.46f, .56f, .82f); s.dunstlicht = new(.62f, .72f, 1); s.waerme = -10; s.saettigung = -4; s.kontrast = 5; s.schattenlicht = 3; break;
            case "tag":
                bool regen = W.nass > .4f; s.bild = Mittag(); s.lux = regen ? 17000 : 46000; s.himmel = regen ? 9000 : 11000; s.hell = new(9, 13.8f); s.belichtung = .2f; s.sicht = regen ? 150 : 260; s.dunst = new(.93f, .95f, 1); s.dunstlicht = new(.95f, .95f, .95f); s.waerme = 3; s.saettigung = -8; s.kontrast = 6; s.schattenlicht = 1.4f; break;
            default: s.farbe = Color.Lerp(farbe, new Color(1, .74f, .48f), .5f); s.lux = 27000; s.himmel = 3000; s.hell = new(8.6f, 12.4f); s.belichtung = .3f; s.schattenlicht = 1.6f; break;
        }
        string aus = Ordner(W.id); Stimmung.Baue(licht, aus, s);
        var sonden = new List<Vector3>(); foreach (var p in W.plaetze) { var m = Strassenmitte(p); if (sonden.Count < 8 && sonden.All(x => Vector3.Distance(x, m) > 20)) sonden.Add(m); } foreach (var p in sonden) Stimmung.Sonde(licht, p + Vector3.up * 3, new(24, 24, 24));
        if (innenRaeume.Count == 0) InnenAusDaten(); if (innenRaeume.Count > 0) Innenvolumen(licht, aus);
        SpielBau.Ablauf(welt, SpielBau.Spieler(welt, V(D["start"]["ort"]), (float)D["start"]["yaw"]), W.id, Fahrten(), Bilderpunkte());
    }
    /// „Nur Licht neu“ baut keine Häuser: Maße dann aus den Daten
    static void InnenAusDaten() { foreach (var h in D["haeuser"].Where(h => h["innen"] is JObject)) { float hoch = (int)h["innen"]["etagen"] * (float)h["innen"]["geschoss"]; innenRaeume.Add(new Innenstimmung.Raum { mitte = V(h["ort"]) + Vector3.up * hoch / 2, halb = new((float)h["breite"] / 2 + .2f, hoch / 2 + .3f, (float)h["tiefe"] / 2 + .2f), yaw = (float)h["yaw"] }); } }
    static void Innenvolumen(Transform licht, string aus)
    {
        string p = aus + "/Innen.asset"; AssetDatabase.DeleteAsset(p); var v = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(v, p);
        T Add<T>() where T : VolumeComponent { var c = v.Add<T>(true); c.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(c, v); foreach (var q in c.parameters) q.overrideState = false; return c; }
        // Der Himmel leuchtet sonst durch die Wände: im Haus nur ein Rest davon, dafür belichtet das Auge länger
        var i = Add<IndirectLightingController>(); i.indirectDiffuseLightingMultiplier.Override(W.zeit == "nacht" ? .5f : W.zeit == "tag" ? .17f : .22f); i.reflectionLightingMultiplier.Override(.35f);
        var e = Add<Exposure>(); e.limitMin.Override(W.zeit == "nacht" ? 5 : 5.6f); e.limitMax.Override(W.zeit == "nacht" ? 8 : 9.7f); EditorUtility.SetDirty(v);
        var o = new GameObject("Innenstimmung"); o.transform.SetParent(licht); var vol = o.AddComponent<Volume>(); vol.isGlobal = true; vol.priority = 5; vol.weight = 0; vol.sharedProfile = v; var s = o.AddComponent<Innenstimmung>(); s.volumen = vol; s.raeume = innenRaeume.ToArray();
        foreach (var r in innenRaeume) { bool quer = Mathf.Abs(Mathf.Sin(r.yaw * Mathf.Deg2Rad)) > .5f; Stimmung.Sonde(licht, r.mitte + Vector3.down * (r.halb.y - 1.7f), quer ? new(r.halb.z * 2, r.halb.y * 2, r.halb.x * 2) : r.halb * 2); }
    }
    static Vector3 Strassenmitte(Vector3 p)
    {
        float bx = sx.OrderBy(c => Mathf.Abs(c - p.x)).First(), bz = sz.OrderBy(c => Mathf.Abs(c - p.z)).First(); return Mathf.Abs(bx - p.x) < Mathf.Abs(bz - p.z) ? new(bx, 0, p.z) : new(p.x, 0, bz);
    }
    /// Blick von der Straßenmitte bei p in die Richtung, in der am meisten Straße liegt
    static SpielBau.Ansicht Blick(string name, Vector3 p, float hoch, float nick = 0)
    {
        var m = Strassenmitte(p); bool laengs = sx.Any(c => Mathf.Abs(c - m.x) < .01f); var min = V(D["grenze"]["min"]); var max = V(D["grenze"]["max"]); float yaw = laengs ? (max.z - m.z > m.z - min.z ? 0 : 180) : max.x - m.x > m.x - min.x ? 90 : -90;
        return new SpielBau.Ansicht { name = name, ort = m + Vector3.up * hoch, nick = nick, yaw = yaw };
    }
    static List<SpielBau.Ansicht> Fahrten()
    {
        var l = new List<SpielBau.Ansicht>(); int n = 0;
        foreach (var p in W.plaetze.Take(3))
        {
            var a = Blick($"Fahrt {++n} von", p, 1.6f, -1); var vor = Quaternion.Euler(0, a.yaw, 0); a.ort += vor * new Vector3(1.4f, 0, 3); a.yaw -= 4; var b = a; b.name = $"Fahrt {n} bis"; b.ort += vor * new Vector3(-.8f, .4f, 3); b.yaw += 8; l.Add(a); l.Add(b);
        }
        return l;
    }
    /// 11 m vor einem Schauplatz, näher heran, wenn dort schon ein Haus steht
    static Vector3 FreierBlick(Vector3 p, Quaternion q)
    {
        Physics.SyncTransforms();
        for (float z = 11; z > 5; z -= 1.5f) { var o = p + q * new Vector3(2 * z / 11, 1.7f, z); if (!Physics.CheckSphere(o, .5f) && !Physics.Linecast(o, p + Vector3.up * 1.7f + q * Vector3.forward * 2.5f)) return o; }
        return p + q * new Vector3(1, 1.7f, 5);
    }
    static List<SpielBau.Ansicht> Bilderpunkte()
    {
        var l = new List<SpielBau.Ansicht> { Blick("Start", V(D["start"]["ort"]), 1.7f) };
        foreach (var h in D["haeuser"].Where(h => h["innen"] is JObject).Take(1)) foreach (var (raum, titel) in new[] { ("Wohnzimmer", "Wohnzimmer"), ("Treppenhaus", "Treppe") })
        {
            var r = h["innen"]["raeume"].FirstOrDefault(x => (string)x["name"] == raum && (int)x["etage"] == 0); if (r == null) continue; float x0 = (float)r["x0"], x1 = (float)r["x1"], z0 = (float)r["z0"], z1 = (float)r["z1"]; var q = Quaternion.Euler(0, (float)h["yaw"], 0);
            Vector3 von = raum == "Treppenhaus" ? new((x0 + x1) / 2, 1.6f, z1 + 2.2f) : new(x0 + .6f, 1.6f, z1 - .5f), nach = raum == "Treppenhaus" ? new((x0 + x1) / 2, 1.5f, z0) : new(x1 - .5f, .8f, z0 + .8f); var d = q * (nach - von);
            l.Add(new SpielBau.Ansicht { name = titel, ort = V(h["ort"]) + Vector3.up * (float)h["innen"]["boden"] + q * von, nick = -Mathf.Asin(d.normalized.y) * Mathf.Rad2Deg, yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg });
        }
        foreach (var s in D["szenen"].Take(2)) { var p = V(s["ort"]); var q = Quaternion.Euler(0, (float)s["yaw"], 0); l.Add(new SpielBau.Ansicht { name = char.ToUpper(((string)s["art"])[0]) + ((string)s["art"])[1..], ort = FreierBlick(p, q), yaw = (float)s["yaw"] + 180 + 9 }); }
        if (D["orte"] is JObject orte) foreach (var o in orte.Properties().Take(2)) l.Add(Blick("Ort " + o.Name, V(o.Value["p"]), 1.7f)); return l;
    }
}
