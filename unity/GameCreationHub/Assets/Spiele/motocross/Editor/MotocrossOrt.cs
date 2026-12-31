using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Basis.Hub.Editor;
using Ding = Kulissenplan.Ding;
using Rep = Basis.Repertoire.Repertoire;

/// Aussehen der neuen Strecken: Licht, Boden, Pflanzen, Lehmwände, Gerät und Pfützen von Roter Grube und Waldkessel.
/// Die Waldheide steht weiter in MotocrossBau und MotocrossNatur und wird von hier nicht berührt. Wo etwas steht, sagt Laufzeit/Bewuchs.cs
public static class MotocrossOrt
{
    /// Alles, was der Bau aus dem Repertoire braucht. Die Kennungen stehen ganz da, damit der Hub sie vor dem Bau lädt
    static readonly string[] GRUBE =
    {
        "rep:lehm_rot", "rep:hangschutt", "rep:kiefer_gross", "rep:laubbaum_gross", "rep:grasbueschel_trocken", "rep:fels_trocken", "rep:felswand_breit",
        "rep:felswand_hoch", "rep:felswand_rot", "rep:rost_lack_gelb", "rep:rost_lack_weiss", "rep:flutlicht", "rep:generator", "rep:fass_a", "rep:fass_blau", "rep:betonsperre_a", "rep:schutthaufen",
    };
    static readonly string[] WALD =
    {
        "rep:waldboden", "rep:moos", "rep:schlamm_nass", "rep:fichte_gross", "rep:kiefer_gross", "rep:fichte_mittel", "rep:fichte_jung", "rep:totholz", "rep:baumstumpf", "rep:pfuetze_01", "rep:pfuetze_02",
        "rep:farn", "rep:brennnessel", "rep:wurzelstock", "rep:aeste_boden", "rep:bretter_verwittert",
    };
    public static string[] Fehlt(string id) => (id == "grube" ? GRUBE.Concat(MotocrossSteinbruch.BRAUCHT) : id == "wald" ? WALD : id == "freeride" ? MotocrossPark.BRAUCHT : MotocrossNatur.HEIDE).Concat(MotocrossEnduro.BRAUCHT).Concat(MotocrossStreckenrand.BRAUCHT).Concat(MotocrossGras.BRAUCHT).Concat(MotocrossBoden.BRAUCHT).Append(MotocrossLicht.Himmel(id)).Distinct().Where(x => !RepertoireKatalog.Vorhanden(x)).ToArray();

    // ---------- Farben ----------
    static bool Grube => Strecken.Aktiv == "grube"; static bool Park => Strecken.Aktiv == "freeride";
    public static Color Brocken => Grube ? new(.95f, .56f, .42f) : Park ? MotocrossPark.BROCKEN : new(.42f, .36f, .31f);
    static Color Staub => Grube ? new(.66f, .37f, .23f) : Park ? MotocrossPark.STAUB : new(.27f, .23f, .18f);

    /// Staub und Erdklumpen in der Farbe des Bodens
    public static void Staubfarbe() { foreach (var n in new[] { "staub_licht", "schwebstaub" }) if (Stoffe.Gibt(n)) { var m = Stoffe.Hol(n); m.SetColor("_Farbe", Staub); EditorUtility.SetDirty(m); } }

    // ---------- Licht ----------
    public static Stimmung.Werte Licht() => MotocrossLicht.Werte();
    /// Nach Licht und Staub: Farbe des Staubs, Staubfahnen über den Förderbändern
    public static void Nach(Transform welt, Strecke T, Bewuchs plan, Dreck dreck)
    {
        Staubfarbe(); if (Grube) Staubfahnen(welt, T, plan, dreck);
    }
    /// Kopien des Fahrstaubs, die an den Köpfen der Bänder ruhig vor sich hin stauben
    static void Staubfahnen(Transform welt, Strecke T, Bewuchs plan, Dreck dreck)
    {
        if (!dreck || !dreck.staub) return;
        foreach (var b in plan.stuecke.Where(s => s.was == Ding.Brecher)) foreach (var (ab, richtung, lang, hoch) in Kulissenplan.BAENDER)
        {
            var o = Object.Instantiate(dreck.staub.gameObject, welt); o.name = "Staubfahne"; o.transform.position = Kulissenplan.Kopf(b, ab, richtung, lang) + Vector3.up * (hoch + b.sockel - .8f);
            var p = o.GetComponent<ParticleSystem>(); var h = p.main; h.maxParticles = 40; h.loop = true; h.playOnAwake = true; h.prewarm = true; h.duration = 8; h.startLifetime = new ParticleSystem.MinMaxCurve(6, 9); h.startSpeed = .3f; h.startSize = new ParticleSystem.MinMaxCurve(1.6f, 2.8f); h.startColor = new Color(1, 1, 1, .30f);
            var e = p.emission; e.enabled = true; e.rateOverTime = 4; var f = p.shape; f.enabled = true; f.shapeType = ParticleSystemShapeType.Sphere; f.radius = .5f;
            var v = p.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = new ParticleSystem.MinMaxCurve(.7f, 1.3f); v.y = new ParticleSystem.MinMaxCurve(-.25f, .05f); v.z = new ParticleSystem.MinMaxCurve(.2f, .6f);
            var g = p.limitVelocityOverLifetime; g.enabled = false;
        }
    }
    public static string Himmel(string rep) => $"{RepertoireKatalog.Ordner(rep)}/{RepertoireKatalog.Kennung(rep)}.hdr";

    // ---------- Boden ----------
    /// Bodensatz aus dem Repertoire als eigene Kopie mit halber Kante. Die Höhe kommt in den blauen Kanal, danach mischt das Gelände
    public static Stoffe.Satz Satz(string rep, bool boden = false, float einfarbig = 0)
    {
        if (boden) return Flaeche(rep, einfarbig); string id = RepertoireKatalog.Kennung(rep), q = $"{RepertoireKatalog.Ordner(rep)}/{id}_", z = $"{MotocrossBau.Aus}/Texturen/rep_{id}_";
        foreach (var b in new[] { "color.jpg", "normal.jpg" }) if (!File.Exists(z + b)) { File.Copy(q + b, z + b); AssetDatabase.ImportAsset(z + b); }
        return new()
        {
            farbe = Stoffe.Tex(z + "color.jpg"), normal = Stoffe.Tex(z + "normal.jpg", normal: true),
            maske = Stoffe.Maske(id, z + "maske.png", () =>
            {
                var a = Stoffe.Pixel(q + "arm.jpg", out int w, out int h); var d = Stoffe.Pixel(q + "disp.jpg", out int dw, out int dh); int W = w / 2, H = h / 2; var o = new Color32[W * H];
                for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { var c = a[y * 2 * w + x * 2]; o[y * W + x] = new Color32(0, c.r, d[y * dh / H * dw + x * dw / W].r, (byte)(255 - c.g)); }
                return (o, W, H);
            }),
        };
    }
    /// Dasselbe für große Flächen: ohne die groben Wellen und Flecken des Bilds, die sich aus der Ferne als Kacheln wiederholen.
    /// einfarbig 0…1 = so weit nähert sich jeder Bildpunkt dem mittleren Farbton (graue Stellen im Schlamm spiegeln sonst violett)
    static Stoffe.Satz Flaeche(string rep, float einfarbig)
    {
        string id = RepertoireKatalog.Kennung(rep), q = $"{RepertoireKatalog.Ordner(rep)}/{id}_", z = $"{MotocrossBau.Aus}/Texturen/rep_{id}_", farbe = z + (einfarbig > 0 ? $"eben{einfarbig * 100:0}_color.jpg" : "eben_color.jpg"); // der Wert steht im Namen, sonst bliebe das alte Bild liegen
        if (!File.Exists(z + "normal.jpg")) { File.Copy(q + "normal.jpg", z + "normal.jpg"); AssetDatabase.ImportAsset(z + "normal.jpg"); }
        if (!File.Exists(farbe)) { var p = Stoffe.Pixel(q + "color.jpg", out int w, out int h); BodenBild.Kleiner(ref p, ref w, ref h, 2048); BodenBild.Farbe(p, w, h, einfarbig); BodenBild.Schreibe(farbe, p, w, h); }
        return new()
        {
            farbe = Stoffe.Tex(farbe), normal = Stoffe.Tex(z + "normal.jpg", normal: true),
            maske = Stoffe.Maske(id, z + "eben_maske.png", () =>
            {
                var a = Stoffe.Pixel(q + "arm.jpg", out int w, out int h); BodenBild.Kleiner(ref a, ref w, ref h, 2048); var d = Stoffe.Pixel(q + "disp.jpg", out int dw, out int dh); BodenBild.Kleiner(ref d, ref dw, ref dh, 2048); BodenBild.Hoehe(d, dw, dh);
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { var c = a[y * w + x]; a[y * w + x] = new Color32(0, c.r, d[y * dh / h * dw + x * dw / w].r, (byte)(255 - c.g)); }
                return (a, w, h);
            }),
        };
    }
    public struct Lage { public string name; public Stoffe.Satz satz; public float kachel, nass, glatt, relief; public Color ton; }
    /// nass = Glätte, die auch die rauste Stelle noch hat. Vier Lagen in der Reihenfolge Grund, Rand der Bahn, Bahn, zweiter Grund (Wandfuß bzw. Nadeln)
    public static Lage[] Boden()
    {
        if (Park) return MotocrossPark.Boden();
        static Lage L(string name, Stoffe.Satz s, float kachel, Color ton, float glatt, float relief, float nass = 0) => new() { nass = nass, name = name, satz = s, kachel = kachel, ton = ton, glatt = glatt, relief = relief };
        var locker = MotocrossNatur.Boden("lehm_locker");
        return Grube
            ? new[]
            {
                L("grund", Satz("rep:lehm_rot", true), 4.6f, new(1.14f, 1.00f, .90f), .35f, 1.3f), L("rand", locker, 1.7f, MotocrossBoden.Lose("grube"), .3f, 1.6f),
                L("bahn", Satz("rep:piste_steinig", true), 3.1f, new(1.16f, .84f, .64f), .4f, 1.1f), L("schutt", Satz("rep:hangschutt", true), 3.8f, new(1.10f, .70f, .52f), .3f, 1.5f), // „bahn“ sieht man nur neben der Strecke, auf den Lkw-Pisten
            }
            : new[]
            {
                L("grund", Satz("rep:waldboden", true, .42f), 3.4f, new(.72f, .86f, 1.30f), .4f, 1.05f), L("rand", locker, 1.7f, MotocrossBoden.Lose("wald"), .38f, 1.6f, .08f),
                L("bahn", Satz("rep:schlamm_nass", true, MotocrossBoden.SCHLAMM), 1.7f, MotocrossBoden.Nass("wald"), .46f, 1.4f, .08f), L("moos", Satz("rep:moos", true), 3.1f, new(.54f, .70f, 1.20f), .35f, 1.4f),
            };
    }
    /// Anteil der vierten Lage neben der Bahn. fein = Rauschen 0…1 für ausgefranste Ränder
    public static float Zweiter(Strecke T, float x, float z, float fein)
    {
        float hang = Mathf.Max(Mathf.Abs(T.Sicht(x + 1, z) - T.Sicht(x - 1, z)), Mathf.Abs(T.Sicht(x, z + 1) - T.Sicht(x, z - 1))) / 2;
        if (T.vorlage.kern is Grubenkern g) { float d = g.HinterFuss(x, z), fuss = Mathf.Clamp01(1 - Mathf.Abs(d + 3) / 7); return Mathf.Clamp01(Mathf.Max(Mathf.Max(fuss * 1.3f, g.Abraum(x, z)), (hang - .5f) * 2.5f) + (fein - .5f) * .9f); }
        return Mathf.Clamp01((Bewuchs.Rausch(x * .045f, z * .045f, 12) - .52f) * 5 + (fein - .5f) * 1.4f);
    }

    // ---------- Pflanzen und Steine ----------
    public static string Ordner => MotocrossBau.Aus + "/Natur";
    /// Sichtbare Höhe im Bild (Unitys Maß), bei der ein Ding der Größe g m Meter weit weg ist. 1,5 = QualitySettings.lodBias aus Stimmung.Pipeline, 1,155 = 2 × tan 30°
    static float Hoehe(float g, float m) => g * 1.5f / (1.155f * m);
    /// Umschaltpunkte der Detailstufen in Metern bei 60° Bildwinkel; die letzte Zahl ist das Ende der Sicht. Fallend und unter 1, sonst nimmt Unity die Stufen nicht an
    static void Umschalten(LODGroup g, float[] meter)
    {
        var st = g.GetLODs(); int n = st.Length, zu = meter.Length - n; // hat ein Modell weniger Stufen, fallen die nächsten Zahlen weg
        for (int i = 0; i < n; i++) st[i].screenRelativeTransitionHeight = Mathf.Clamp(Hoehe(g.size, meter[Mathf.Clamp(i + zu, 0, meter.Length - 1)]), .001f, .98f - i * .02f);
        g.SetLODs(st);
    }
    /// Spielarten eines Repertoire-Modells als gespeicherte Vorlagen. meter = bis dahin gilt die jeweilige Detailstufe (volle zuerst, die letzte ist bei Bäumen ein flaches Bild).
    /// ab = so viele der feinsten Stufen weglassen. weit = dieselben Spielarten nur mit der einfachsten Stufe, für alles weit draußen
    public static (GameObject[] nah, GameObject[] weit) Sorten(string rep, float[] meter, bool schatten, Color? ton = null, float glatt = .6f, int nur = -1, int ab = 0)
    {
        var nah = new List<GameObject>(); var fern = new List<GameObject>(); string id = RepertoireKatalog.Kennung(rep);
        foreach (var o in HubSzenenBau.Sorten(rep, meter[^1], -1, false, ton, glatt))
        {
            if (nur >= 0 && nah.Count > nur) break;
            var g = o.GetComponent<LODGroup>(); var st = g.GetLODs();
            if (ab > 0 && st.Length > ab) { for (int i = 0; i < ab; i++) foreach (var r in st[i].renderers) Object.DestroyImmediate(r.gameObject); st = st.Skip(ab).ToArray(); g.SetLODs(st); g.RecalculateBounds(); }
            Umschalten(g, meter); if (!schatten) foreach (var r in o.GetComponentsInChildren<MeshRenderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            o.SetActive(true); nah.Add(PrefabUtility.SaveAsPrefabAsset(o, $"{Ordner}/{id}_{nah.Count}.prefab"));
            var letzte = st[^1].renderers[0] as MeshRenderer; var w = new GameObject($"{id}_weit_{fern.Count}"); var t = Object.Instantiate(letzte.gameObject, w.transform, false); t.transform.localPosition = letzte.transform.position - o.transform.position; t.transform.localRotation = letzte.transform.rotation; t.transform.localScale = letzte.transform.lossyScale;
            t.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off; fern.Add(PrefabUtility.SaveAsPrefabAsset(w, $"{Ordner}/{w.name}.prefab")); Object.DestroyImmediate(w); o.SetActive(false);
        }
        if (nah.Count == 0) throw new System.InvalidOperationException("Keine Vorlagen aus " + rep); return (nah.ToArray(), fern.ToArray());
    }
    /// Gespeicherte Vorlage aus MotocrossNatur mit engeren Umschaltpunkten. Im Wald stehen fünfmal so viele Bäume nah an der Bahn wie in der Heide
    public static void Umstufen(GameObject vorlage, float[] meter)
    {
        string p = AssetDatabase.GetAssetPath(vorlage); var o = PrefabUtility.LoadPrefabContents(p);
        if (o.TryGetComponent<LODGroup>(out var g)) { Umschalten(g, meter); PrefabUtility.SaveAsPrefabAsset(o, p); } PrefabUtility.UnloadPrefabContents(o);
    }
    /// Bäume und Büsche werfen ihren Schatten als grobe Form, siehe MotocrossNatur.Schatten
    public static void Schattenstufe(GameObject vorlage) => MotocrossNatur.Schatten(vorlage);
    // Detailstufen in Metern. Gerechnet entlang der ganzen Runde im Waldkessel, ohne Verdeckung:
    // im Mittel 0,31 Mio. Dreiecke im Bild und 0,77 Mio. im Schatten, mit den früheren Weiten 1,03 und 2,02 Mio.
    static readonly float[] HOCHWALD = { 20, 48, 95, 260 }, HEIDEFICHTE = { 9, 26, 75, 260 }, JUNGWUCHS = { 9, 20, 38, 110 }, KIEFER = { 25, 60, 120, 420 }, FELSWAND = { 45, 95, 220, 900 };
    /// Vorlagen für Natur.cs. Reihenfolge der Formen wie in Bewuchs.Grube() und Bewuchs.Waldkessel() beschrieben
    public static void Vorlagen(Natur n) { Sammle(n); MotocrossNatur.Fertig(n); }
    static void Sammle(Natur n)
    {
        MotocrossBau.Ordner(Ordner); if (Park) { MotocrossPark.Vorlagen(n); return; }
        if (Grube)
        {
            var kiefer = Sorten("rep:kiefer_gross", KIEFER, true); var fels = Sorten("rep:fels_trocken", new float[] { 20, 45, 90, 200 }, true, new Color(1.24f, .86f, .67f)); // Die Platten bekommen die mittlere Farbe der Wand (.58 .32 .21): Ton = Wandfarbe durch mittlere Farbe des Modellbilds
            var breit = Sorten("rep:felswand_breit", FELSWAND, true, new Color(1.42f, .94f, .73f)); var hoch = Sorten("rep:felswand_hoch", FELSWAND, true, new Color(1.42f, .92f, .78f));
            var busch = new[] { "strauch", "hasel" }.Select(b => MotocrossBaeume.Laub(b, new float[] { 9, 24, 110 }, true).nah).ToArray(); busch = new[] { busch[0], busch[1], busch[0] }; var kraut = Sorten("rep:grasbueschel_trocken", new float[] { 12, 30, 65 }, false, new Color(1.05f, .92f, .70f));
            n.vorlagen = new Natur.Vorlagen[] { new() { art = Art.Fichte, formen = kiefer.nah, weit = kiefer.weit }, new() { art = Art.Fels, formen = fels.nah }, new() { art = Art.Felswand, formen = breit.nah.Take(1).Concat(hoch.nah.Take(1)).ToArray() }, new() { art = Art.Busch, formen = busch }, new() { art = Art.Kraut, formen = kraut.nah } }; foreach (var f in kiefer.nah.Concat(busch).Distinct()) Schattenstufe(f); return;
        }
        // Der Wald nimmt die Fichten, Moosfelsen und das Totholz der Heide und stellt hohe Stämme und Unterholz aus dem Repertoire dazu
        MotocrossNatur.Vorlagen(n); var kuehl = new Color(.80f, .90f, .82f); var gross = Sorten("rep:fichte_gross", HOCHWALD, true, kuehl); var kie = Sorten("rep:kiefer_gross", HOCHWALD, true, kuehl, .6f, 0); var jung = Sorten("rep:fichte_jung", JUNGWUCHS, true, kuehl); var mittel = Sorten("rep:fichte_mittel", new float[] { 14, 34, 70, 200 }, true, new Color(.86f, .92f, .80f)); var holz = Sorten("rep:totholz", new float[] { 10, 25, 60, 110 }, true); var stumpf = Sorten("rep:baumstumpf", new float[] { 10, 25, 50, 80 }, true);
        for (int i = 0; i < n.vorlagen.Length; i++)
        {
            var v = n.vorlagen[i];
            if (v.art == Art.Fichte) { for (int k = 0; k < v.formen.Length; k++) Umstufen(v.formen[k], k < 2 ? HEIDEFICHTE : JUNGWUCHS); v.formen = v.formen.Concat(gross.nah.Take(3)).Concat(kie.nah.Take(1)).Concat(jung.nah.Take(2)).Concat(mittel.nah.Take(2)).ToArray(); v.weit = v.weit.Concat(gross.weit.Take(3)).Concat(kie.weit.Take(1)).Concat(jung.weit.Take(2)).Concat(mittel.weit.Take(2)).ToArray(); if (v.formen.Length != 12) Debug.LogError($"ORT Waldkessel braucht 12 Baumformen, hat {v.formen.Length}"); }
            if (v.art == Art.Farn) v.formen = Sorten("rep:farn", new float[] { 9, 26, 60 }, false, null, .6f, -1, 1).nah; // die Farne der Heide haben keine Detailstufen, hier stehen dreimal so viele
            if (v.art == Art.Stamm) v.formen = v.formen.Concat(holz.nah).ToArray(); if (v.art == Art.Stumpf) v.formen = v.formen.Concat(stumpf.nah).ToArray(); n.vorlagen[i] = v;
        }
        n.vorlagen = n.vorlagen.Concat(new Natur.Vorlagen[]
        {
            new() { art = Art.Busch, formen = jung.nah.Take(2).ToArray() }, new() { art = Art.Wurzel, formen = Sorten("rep:wurzelstock", new float[] { 14, 30, 60, 90 }, true).nah },
            new() { art = Art.Nessel, formen = Sorten("rep:brennnessel", new float[] { 6, 16, 45 }, false, null, .6f, -1, 1).nah }, new() { art = Art.Ast, formen = Sorten("rep:aeste_boden", new float[] { 6, 16, 36 }, false, null, .6f, -1, 1).nah },
        }).ToArray();
        foreach (var f in n.vorlagen.Where(v => v.art is Art.Fichte or Art.Busch).SelectMany(v => v.formen).Distinct()) Schattenstufe(f);
    }

    // ---------- Lehmwände ----------
    /// Gebrochener Fels mit Rissen, darüber die Farblagen der Wand: 9 m breit, 18 m hoch, in beide Richtungen nahtlos. Die Lagen folgen den Kanten im Fels, sonst sähen sie aus wie aufgemalt
    static Material Wandstoff()
    {
        const int G = 2048, H = 2 * G; string z = MotocrossBau.Aus + "/Texturen/wandfels3_", id = "felswand_rot", q = $"{RepertoireKatalog.Ordner("rep:felswand_rot")}/{id}_";
        void Bild(string datei, bool linear, System.Func<Color32[]> machen) { if (File.Exists(z + datei)) return; var t = new Texture2D(G, H, TextureFormat.RGBA32, false, linear); t.SetPixels32(machen()); File.WriteAllBytes(z + datei, t.EncodeToPNG()); Object.DestroyImmediate(t); AssetDatabase.ImportAsset(z + datei); }
        static Color32[] Klein(Color32[] p, int w, int h) { var o = new Color32[G * H]; for (int y = 0; y < H; y++) for (int x = 0; x < G; x++) o[y * G + x] = p[(int)((long)(y % G) * h / G) * w + (int)((long)x * w / G)]; return o; }
        Color32[] Lies(string art) { var p = Stoffe.Pixel(q + art, out int w, out int h); return Klein(p, w, h); }
        Bild("farbe.png", false, () =>
        {
            var c = Lies("color.jpg"); var d = Lies("disp.jpg"); double hell = 0, tief = 0, quadrat = 0; for (int i = 0; i < c.Length; i++) { hell += (c[i].r + c[i].g + c[i].b) / 765.0; double t = d[i].r / 255.0; tief += t; quadrat += t * t; }
            float mittel = (float)(hell / c.Length), dm = (float)(tief / c.Length), streu = Mathf.Max(.01f, Mathf.Sqrt((float)(quadrat / c.Length) - dm * dm));
            System.Threading.Tasks.Parallel.For(0, H, y => { for (int x = 0; x < G; x++)
            {
                var p = c[y * G + x]; float u = x / (float)G * Mathf.PI * 2, L = Mathf.Max(.02f, (p.r + p.g + p.b) / 765f), hoch = y / (float)H * MotocrossWand.HOCH + .26f * Mathf.Sin(u + 2) + .14f * Mathf.Sin(u * 2 + 1) + .07f * Mathf.Sin(u * 5) + (d[y * G + x].r / 255f - dm) / streu * .16f;
                var ton = MotocrossWand.Lage(hoch).farbe; float grau = (ton.r + ton.g + ton.b) / 3, k = Mathf.Pow(Mathf.Clamp(L / mittel, .25f, 1.9f), 1.15f); float v = y / (float)G * Mathf.PI * 2, deck = .20f + .20f * Mathf.Sin(u + v * 2) + .14f * Mathf.Sin(u * 3 - v + 2); // Lagen verlaufen und verschwinden stellenweise unter Staub, sonst Zebrastreifen
                ton = Color.Lerp(ton, new Color(.58f, .32f, .21f), Mathf.Clamp01(deck)); ton = Color.Lerp(ton, new Color(grau, grau, grau), .22f) * (k * .72f); float e = mittel / L * k * .30f / 255; ton += new Color(p.r * e * 1.35f, p.g * e * 1.02f, p.b * e * .84f); ton.a = 1; c[y * G + x] = ton;
            } });
            return c;
        });
        Bild("normal.png", true, () => Lies("normal.jpg")); Bild("maske.png", true, () => Lies("arm.jpg").Select(c => new Color32(0, c.r, 0, (byte)(255 - c.g))).ToArray());
        return Stoffe.Lit("lehmwand", new Stoffe.Satz { farbe = Stoffe.Tex(z + "farbe.png", max: H), normal = Stoffe.Tex(z + "normal.png", normal: true, max: H), maske = Stoffe.Tex(z + "maske.png", linear: true, max: H) }, 1, Color.white, 0, .35f, 1.8f);
    }
    static void Wand(Transform e, Strecke T, Grubenkern g)
    {
        var stoff = Wandstoff(); int nr = 0; foreach (var s in MotocrossWand.Rechne(T, g))
        {
            var m = new Mesh { name = "Lehmwand " + ++nr, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.SetVertices(s.v); m.SetUVs(0, s.uv); m.SetTriangles(s.t, 0); m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds(); m.RecalculateUVDistributionMetrics();
            var o = new GameObject(m.name); o.transform.SetParent(e, false); o.AddComponent<MeshFilter>().sharedMesh = MotocrossBau.Lege(m); o.AddComponent<MeshRenderer>().sharedMaterial = stoff;
        }
    }

    // ---------- Was sonst noch steht und liegt ----------
    /// Entrindetes, verwittertes Rundholz. Mit dem Rindenbild (fast schwarz) sahen Hütten, Stege und Pfosten aus wie verkohlt
    public static readonly Color BALKEN = new(.88f, .70f, .52f);
    public static void Bauwerkstoffe()
    {
        if (Grube)
        {
            Stoffe.Lit("maschinenlack", MotocrossSteinbruch.Lack("rep:rost_lack_gelb", new(.80f, .52f, .10f), true), 2.7f, Color.white, 0, .48f); var weiss = MotocrossSteinbruch.Lack("rep:rost_lack_weiss", new(.86f, .87f, .86f), false); Stoffe.Glatt("maschinendunkel", "#26282a", .35f); Stoffe.Glatt("fensterglas", "#0c1114", .94f);
            foreach (var (n, f) in new[] { ("blau", new Color(.17f, .33f, .52f)), ("rot", new Color(.56f, .19f, .14f)), ("grau", new Color(.74f, .75f, .73f)) }) Stoffe.Lit("container_" + n, weiss, 3.1f, f, 0, .42f);
            Stoffe.Lit("halde", Satz("rep:hangschutt"), 3, new(1.14f, .80f, .61f), 0, .3f, 1.5f); MotocrossSteinbruch.Material(); return;
        }
        var bretter = Satz("rep:bretter_verwittert"); Stoffe.Lit("waldbretter", bretter, 1, new(.86f, .80f, .72f), 0, .7f, 1.2f); Stoffe.Lit("waldbalken", bretter, 2.2f, BALKEN, 0, .5f, 1.1f); Stoffe.Lit("moosdach", Satz("rep:moos"), 1.5f, new(.44f, .47f, .32f), 0, .3f, 1.6f);
        Stoffe.Glatt("hirnholz", "#a5794c", .2f); Stoffe.Lit("sockelstein", MotocrossNatur.Boden("fels_grau"), 1.6f, new(.80f, .80f, .78f), 0, .4f, 1.3f); Stoffe.Glatt("huettenlicht", "#2a1c0c", .5f, 0, x => Stoffe.Leuchtet(x, new Color(1, .58f, .24f), 2600));
        Stoffe.Glatt("band_rot", "#b5121b", .45f); Stoffe.Glatt("band_weiss", "#e4e4e0", .45f);
    }
    static void Stell(Transform e, string name, Mesh m, string[] stoffe, Vector3 ort, Quaternion dreh)
    {
        m.RecalculateUVDistributionMetrics(); var o = new GameObject(name); o.transform.SetParent(e, false); o.transform.SetPositionAndRotation(ort, dreh); o.AddComponent<MeshFilter>().sharedMesh = MotocrossBau.Lege(m); o.AddComponent<MeshRenderer>().sharedMaterials = stoffe.Select(Stoffe.Hol).ToArray();
    }
    static void Kulisse(Transform welt, Strecke T, Bewuchs plan)
    {
        Bauwerkstoffe(); var e = new GameObject("Kulisse").transform; e.SetParent(welt, false); int nr = 0; float Boden(float x, float z) => T.Sicht(x, z);
        void Schutt(string name, List<Vector4> kegel) { var (mitte, m) = MotocrossSteinbruch.Schutthalde(name + nr, kegel, nr, Boden); Stell(e, name.Trim(), m, MotocrossSteinbruch.KEGEL, mitte, Quaternion.identity); }
        foreach (var s in plan.stuecke)
        {
            nr++; if (s.was == Ding.Halde && s.nr >= Kulissenplan.FREI) { Schutt("Halde ", Kulissenplan.Ladungen(s)); continue; }
            if (s.was == Ding.Halde) { Stell(e, "Halde", MotocrossSteinbruch.Kegel("Halde " + nr, s.ort, s.hoch, s.lang, nr, Boden), MotocrossSteinbruch.KEGEL, s.ort, Quaternion.identity); continue; }
            var N = new Netz(); MotocrossSteinbruch.Baue(N, s.was, s.nr, s.sockel); MotocrossWaldbau.Baue(N, s.was, s.nr, s.sockel); var (ort, vorn, hoch) = Kulissenplan.Stand(T, s); var m = N.AlsMesh($"{s.was} {nr}", out var stoffe); Stell(e, s.was.ToString(), m, stoffe, ort, Quaternion.LookRotation(vorn, hoch));
        }
        foreach (var k in Kulissenplan.Schutthalden(T)) { nr++; Schutt("Schutthalde ", k); }
        foreach (var (ort, m) in MotocrossSteinbruch.Geroell(T)) Stell(e, "Geröll", m, new[] { "haldenstein" }, ort, Quaternion.identity);
        foreach (var l in Kulissenplan.Stege(T)) { var N = new Netz(); MotocrossWaldbau.Steg(N, l, l[0], Boden, ++nr); var m = N.AlsMesh("Steg " + nr, out var stoffe); Stell(e, "Steg", m, stoffe, l[0], Quaternion.identity); }
        foreach (var l in Kulissenplan.Band(T)) { var N = new Netz(); MotocrossWaldbau.Band(N, l, l[0], ++nr); var m = N.AlsMesh("Absperrband " + nr, out var stoffe); Stell(e, "Absperrband", m, stoffe, l[0], Quaternion.identity); }
        Debug.Log($"ORT {Strecken.Aktiv}: {plan.stuecke.Count} große Stücke, {e.childCount} Netze in der Kulisse");
    }
    public static void Bauen(Transform welt, Strecke T, Bewuchs plan)
    {
        Kulisse(welt, T, plan);
        if (T.vorlage.kern is Grubenkern g)
        {
            var w = new GameObject("Lehmwände").transform; w.SetParent(welt, false); Wand(w, T, g); MotocrossSteinbruch.Boden(welt, T, plan); var e = new GameObject("Gerät").transform; e.SetParent(welt, false);
            foreach (var x in Bewuchs.Geraete(T))
            {
                var o = HubSzenenBau.Modell(x.id, "rep:" + x.id, x.ort + Vector3.down * .03f, x.yaw, x.groesse, e, false, x.teil);
                foreach (var c in o.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c); // Anstoßen rechnet Fahrwerk.cs
            }
        }
        Pfuetzen(welt, T);
    }
    /// Wasser steht waagrecht in den Senken und spiegelt, darum herum ein dunkler, nasser Saum als Aufkleber
    static void Pfuetzen(Transform welt, Strecke T)
    {
        var relief = new Relief(T);
        var alle = global::Pfuetzen.InSenken(T, relief, Bewuchs.Pfuetzen(T));
        if (alle.Count == 0) return;
        var l = MotocrossBau.Leer("Pfützen", welt);
        var saum = Stoffe.Decal("pfuetze_saum", Stoffe.Tex(MotocrossBau.Spiel + "/Texturen/pfuetze_saum.png", linear: true, klemmen: true, strom: false), null, new(.17f, .125f, .09f), .46f, .62f);
        // Trübes Wasser: Ein glatter Spiegel zeigte überall denselben hellen Himmel und war eine weiße Scheibe. Kleine Wellen holen Wald und Schatten ins Bild.
        // Flach gesehen spiegelt HDRP den Himmel auch bei Glanzfarbe null fast voll. Nur die Verdeckung in der Maske (Grün, .4) bremst das
        Stoffe.Glatt("pfuetze", "#33281c", .90f, 0, x =>
        {
            x.SetFloat("_SupportDecals", 0);
            x.SetFloat("_MaterialID", 4); x.SetColor("_SpecularColor", new Color(.0025f, .0025f, .0025f).gamma);
            x.SetTexture("_NormalMap", Stoffe.Tex(MotocrossBau.Spiel + "/Texturen/pfuetze_wellen.png", normal: true, strom: false)); x.SetFloat("_NormalScale", .7f);
            x.SetTexture("_MaskMap", Stoffe.Tex(MotocrossBau.Spiel + "/Texturen/pfuetze_maske.png", linear: true, strom: false));
            x.SetTextureScale("_BaseColorMap", Vector2.one / .9f);
        });
        var ecken = new List<Vector3>();
        var dreiecke = new List<int>();
        int nr = 0;
        foreach (var p in alle)
        {
            if (!global::Pfuetzen.Wasser(T, relief, p, ecken, dreiecke)) continue;
            var d = MotocrossBau.Leer("Saum", l, new(p.x, p.y, p.z)).gameObject.AddComponent<UnityEngine.Rendering.HighDefinition.DecalProjector>();
            d.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward) * Quaternion.Euler(0, 0, nr++ * 137 % 360);
            d.material = saum;
            d.scaleMode = UnityEngine.Rendering.HighDefinition.DecalScaleMode.ScaleInvariant;
            d.pivot = Vector3.zero;
            d.size = new(p.w * 1.45f, p.w * 1.45f, .6f);
            d.drawDistance = 80;
            d.fadeScale = .75f;
        }
        if (nr == 0) return;
        var netz = new Mesh { name = "Pfützen", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        netz.SetVertices(ecken);
        netz.SetNormals(ecken.ConvertAll(_ => Vector3.up));
        netz.SetUVs(0, ecken.ConvertAll(e => new Vector2(e.x, e.z)));
        netz.SetTriangles(dreiecke, 0);
        netz.RecalculateTangents();
        netz.RecalculateBounds();
        netz.RecalculateUVDistributionMetrics();
        MotocrossBau.Ding("Wasser", l, MotocrossBau.Lege(netz), new[] { "pfuetze" }).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Debug.Log($"PFÜTZEN {nr}, {dreiecke.Count / 3} Dreiecke");
    }
}
