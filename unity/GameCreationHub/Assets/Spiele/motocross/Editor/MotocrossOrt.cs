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
        "rep:abend_schleier", "rep:lehm_rot", "rep:hangschutt", "rep:kiefer_gross", "rep:busch_laub", "rep:grasbueschel_trocken", "rep:fels_trocken", "rep:felswand_breit",
        "rep:felswand_hoch", "rep:felswand_rot", "rep:rost_lack_gelb", "rep:rost_lack_weiss", "rep:flutlicht", "rep:generator", "rep:fass_a", "rep:fass_blau", "rep:betonsperre_a", "rep:schutthaufen",
    };
    static readonly string[] WALD =
    {
        "rep:morgen_dunst", "rep:waldboden", "rep:moos", "rep:schlamm_nass", "rep:fichte_gross", "rep:kiefer_gross", "rep:fichte_jung", "rep:totholz", "rep:baumstumpf", "rep:pfuetze_01", "rep:pfuetze_02",
        "rep:farn", "rep:brennnessel", "rep:wurzelstock", "rep:aeste_boden", "rep:bretter_verwittert",
    };
    public static string[] Fehlt(string id) => (id == "grube" ? GRUBE : id == "wald" ? WALD : id == "freeride" ? MotocrossPark.BRAUCHT : MotocrossNatur.HEIDE).Concat(MotocrossEnduro.BRAUCHT).Concat(MotocrossGras.BRAUCHT).Distinct().Where(x => !RepertoireKatalog.Vorhanden(x)).ToArray();

    // ---------- Farben ----------
    static bool Grube => Strecken.Aktiv == "grube"; static bool Park => Strecken.Aktiv == "freeride";
    /// Ton der Spurrillen, die als Aufkleber auf der Fahrbahn liegen
    public static Color Spurton => Grube ? new(1.40f, .97f, .80f) : Park ? MotocrossPark.ERDE : new(.84f, .76f, .68f);
    /// Glätte der Spurrillen: Lehm staubtrocken, Matsch glänzt
    public static float Spurglanz => Grube ? .55f : Park ? MotocrossPark.GLANZ : 1;
    public static Color Brocken => Grube ? new(.95f, .56f, .42f) : Park ? MotocrossPark.BROCKEN : new(.42f, .36f, .31f);
    static Color Staub => Grube ? new(.66f, .37f, .23f) : Park ? MotocrossPark.STAUB : new(.27f, .23f, .18f);

    /// Staub und Erdklumpen in der Farbe des Bodens
    public static void Staubfarbe() { foreach (var n in new[] { "staub_licht", "schwebstaub" }) if (Stoffe.Gibt(n)) { var m = Stoffe.Hol(n); m.SetColor("_Farbe", Staub); EditorUtility.SetDirty(m); } }

    // ---------- Licht ----------
    public static Stimmung.Werte Licht() => Park ? MotocrossPark.Licht() : Grube
        // Tief stehende Sonne aus Südwest, quer zu den langen Geraden: Jede Kante im Lehm wirft einen Schatten, die Bahn selbst bleibt hell.
        // Ändern sich Sonne oder Himmel, MotocrossFerne.GRUBE mitziehen
        ? new()
        {
            bild = Himmel("rep:abend_schleier"), sonne = new(17, 35, 0), farbe = new(1, .78f, .54f), lux = 38000, himmel = 6000, sicht = 420, nebelboden = 4, nebelhoehe = 90,
            dunst = new(1, .84f, .68f), dunstlicht = new(1, .82f, .64f), waerme = 5, saettigung = -4, kontrast = 6, schatten = 150, belichtung = .55f, hell = new(10, 13.2f), schattenlicht = 1.15f,
        }
        // Nebelmorgen: Der Dunst steht unter den Kronen am dichtesten, die Sonne kommt schräg durch die Stämme und zeichnet Lichtbahnen hinein.
        // Schatten nur bis 85 m: Dahinter verschluckt sie der Dunst, und jeder Meter mehr kostet Tausende Bäume in der Schattenkarte
        : new()
        {
            bild = Himmel("rep:morgen_dunst"), sonne = new(28.5f, 140, 0), farbe = new(1, .95f, .86f), lux = 13000, himmel = 8500, sicht = 135, nebelboden = 14, nebelhoehe = 130,
            dunst = new(.94f, .97f, 1), dunstlicht = new(.94f, .96f, .98f), waerme = -4, saettigung = -6, kontrast = 8, schatten = 85, belichtung = .62f, hell = new(9.2f, 12.8f), schattenlicht = 1.2f,
        };
    /// Nach Licht und Staub: Farbe des Staubs, Staubfahnen über den Förderbändern, Lichtbahnen im Nebel
    public static void Nach(Transform welt, Strecke T, Bewuchs plan, Dreck dreck)
    {
        Staubfarbe(); if (Park) { foreach (var hd in welt.GetComponentsInChildren<HDAdditionalLightData>()) if (hd.name == "Sonne") hd.SetShadowResolution(2048); return; } // vorn immer noch gut 1 cm je Bildpunkt
        if (Grube) { Staubfahnen(welt, T, plan, dreck); return; }
        foreach (var hd in welt.GetComponentsInChildren<HDAdditionalLightData>()) if (hd.name == "Sonne") { hd.volumetricDimmer = 1.35f; hd.SetShadowResolution(2048); } // nur im Nebel heller, nicht auf dem Boden
        var profil = AssetDatabase.LoadAssetAtPath<VolumeProfile>(MotocrossBau.Aus + "/Stimmung.asset");
        if (profil && profil.TryGet<Fog>(out var nebel)) { nebel.depthExtent.Override(80); if (profil.TryGet<HDShadowSettings>(out var sch)) { sch.cascadeShadowSplitCount.Override(2); sch.cascadeShadowSplit0.Override(.2f); } EditorUtility.SetDirty(profil); } // halbe Auflösung und zwei statt drei Stufen: im Dunst nicht zu sehen, spart 5 ms. Feinere Schichten: scharfe Kanten der Lichtbahnen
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
    public static Stoffe.Satz Satz(string rep)
    {
        string id = RepertoireKatalog.Kennung(rep), q = $"{RepertoireKatalog.Ordner(rep)}/{id}_", z = $"{MotocrossBau.Aus}/Texturen/rep_{id}_";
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
    public struct Lage { public string name; public Stoffe.Satz satz; public float kachel, nass, glatt, relief; public Color ton; }
    /// nass = Glätte, die auch die rauste Stelle noch hat. Vier Lagen in der Reihenfolge Grund, Rand der Bahn, Bahn, zweiter Grund (Wandfuß bzw. Nadeln)
    public static Lage[] Boden()
    {
        if (Park) return MotocrossPark.Boden();
        static Lage L(string name, Stoffe.Satz s, float kachel, Color ton, float glatt, float relief, float nass = 0) => new() { nass = nass, name = name, satz = s, kachel = kachel, ton = ton, glatt = glatt, relief = relief };
        var locker = MotocrossNatur.Boden("lehm_locker"); var fest = MotocrossNatur.Boden("lehm_fest");
        return Grube
            ? new[]
            {
                L("grund", Satz("rep:lehm_rot"), 4.6f, new(1.14f, 1.00f, .90f), .35f, 1.3f), L("rand", locker, 1.9f, new(1.12f, .80f, .66f), .3f, 1.6f),
                L("bahn", fest, 2.6f, new(1.50f, 1.08f, .92f), .4f, 1.5f), L("schutt", Satz("rep:hangschutt"), 3.8f, new(1.08f, .80f, .66f), .3f, 1.5f),
            }
            : new[]
            {
                L("grund", Satz("rep:waldboden"), 3.4f, new(.92f, .90f, .84f), .7f, 1.3f), L("rand", Satz("rep:schlamm_nass"), 2.8f, new(.74f, .60f, .49f), .5f, 1.4f),
                L("bahn", locker, 2.1f, new(.68f, .59f, .52f), 1, 1.7f, .38f), L("moos", Satz("rep:moos"), 3.1f, new(.72f, .82f, .62f), .5f, 1.2f),
            };
    }
    /// Anteil der vierten Lage neben der Bahn. fein = Rauschen 0…1 für ausgefranste Ränder
    public static float Zweiter(Strecke T, float x, float z, float fein)
    {
        float hang = Mathf.Max(Mathf.Abs(T.Sicht(x + 1, z) - T.Sicht(x - 1, z)), Mathf.Abs(T.Sicht(x, z + 1) - T.Sicht(x, z - 1))) / 2;
        if (T.vorlage.kern is Grubenkern g) { float d = g.HinterFuss(x, z), fuss = Mathf.Clamp01(1 - Mathf.Abs(d + 3) / 7); float geroell = (Bewuchs.Rausch(x * .022f, z * .022f, 13) - .55f) * 5; return Mathf.Clamp01(Mathf.Max(Mathf.Max(fuss * 1.3f, geroell), (hang - .5f) * 2.5f) + (fein - .5f) * .9f); }
        return Mathf.Clamp01((Bewuchs.Rausch(x * .045f, z * .045f, 12) - .52f) * 5 + (fein - .5f) * 1.4f);
    }
    /// Hügelland bis zum Horizont: rote Steppe hinter der Grube, Wald im Dunst um den Kessel
    public static void Fernstoffe()
    {
        if (Park) { MotocrossPark.Fernstoffe(); return; }
        if (Grube) { Stoffe.Lit("fernwiese", Satz("rep:lehm_rot"), 9, new(.92f, .72f, .58f), 0, .25f, 1.2f); Stoffe.Lit("fernwald", Satz("rep:hangschutt"), 26, new(.62f, .46f, .33f), 0, .2f, 1); return; }
        Stoffe.Lit("fernwiese", Satz("rep:moos"), 9, new(.60f, .70f, .52f), 0, .3f, 1.2f);
        Stoffe.Lit("fernwald", new Stoffe.Satz { farbe = Stoffe.Tex(MotocrossBau.Spiel + "/Texturen/wipfel_farbe.jpg"), normal = Stoffe.Tex(MotocrossBau.Spiel + "/Texturen/wipfel_normal.jpg", normal: true) }, 64, new(.62f, .72f, .62f), 0, .15f, 1, x => x.SetFloat("_Metallic", 0));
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
    /// Schatten wirft bei Bäumen immer die dritte, einfache Stufe, auch wenn die feine im Bild steht: Im Wald kostete der Schatten der feinen Nadeln fast die halbe Bildzeit
    public static void Schattenstufe(GameObject vorlage)
    {
        string p = AssetDatabase.GetAssetPath(vorlage); var o = PrefabUtility.LoadPrefabContents(p);
        if (o.TryGetComponent<LODGroup>(out var g) && g.GetLODs() is { Length: > 3 } st && !o.transform.Find("Schatten"))
        {
            foreach (var r in o.GetComponentsInChildren<MeshRenderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            var q = st[2].renderers[0]; var s = Object.Instantiate(q.gameObject, q.transform.parent, false); s.name = "Schatten"; var w = s.GetComponent<MeshRenderer>(); w.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            for (int i = 0; i < 3; i++) st[i].renderers = st[i].renderers.Append(w).ToArray(); g.SetLODs(st); PrefabUtility.SaveAsPrefabAsset(o, p);
        }
        PrefabUtility.UnloadPrefabContents(o);
    }
    // Detailstufen in Metern. Gerechnet entlang der ganzen Runde im Waldkessel, ohne Verdeckung:
    // im Mittel 0,31 Mio. Dreiecke im Bild und 0,77 Mio. im Schatten, mit den früheren Weiten 1,03 und 2,02 Mio.
    static readonly float[] HOCHWALD = { 20, 45, 80, 260 }, HEIDEFICHTE = { 9, 26, 75, 260 }, JUNGWUCHS = { 9, 20, 38, 110 }, KIEFER = { 25, 60, 120, 420 }, FELSWAND = { 45, 95, 220, 900 };
    /// Vorlagen für Natur.cs. Reihenfolge der Formen wie in Bewuchs.Grube() und Bewuchs.Waldkessel() beschrieben
    public static void Vorlagen(Natur n) { Sammle(n); MotocrossNatur.Fertig(n); }
    static void Sammle(Natur n)
    {
        MotocrossBau.Ordner(Ordner); if (Park) { MotocrossPark.Vorlagen(n); return; }
        if (Grube)
        {
            var kiefer = Sorten("rep:kiefer_gross", KIEFER, true); var fels = Sorten("rep:fels_trocken", new float[] { 20, 45, 90, 200 }, true, new Color(1.08f, .70f, .52f)); var rot = new Color(1.14f, .70f, .50f);
            var breit = Sorten("rep:felswand_breit", FELSWAND, true, rot); var hoch = Sorten("rep:felswand_hoch", FELSWAND, true, rot);
            var busch = Sorten("rep:busch_laub", new float[] { 9, 20, 50, 110 }, true, new Color(1.10f, .88f, .55f)); var kraut = Sorten("rep:grasbueschel_trocken", new float[] { 12, 30, 65 }, false, new Color(1.05f, .92f, .70f));
            n.vorlagen = new Natur.Vorlagen[] { new() { art = Art.Fichte, formen = kiefer.nah, weit = kiefer.weit }, new() { art = Art.Fels, formen = fels.nah }, new() { art = Art.Felswand, formen = breit.nah.Take(1).Concat(hoch.nah.Take(1)).ToArray() }, new() { art = Art.Busch, formen = busch.nah }, new() { art = Art.Kraut, formen = kraut.nah } }; return;
        }
        // Der Wald nimmt die Fichten, Moosfelsen und das Totholz der Heide und stellt hohe Stämme und Unterholz aus dem Repertoire dazu
        MotocrossNatur.Vorlagen(n); var kuehl = new Color(.80f, .90f, .82f); var gross = Sorten("rep:fichte_gross", HOCHWALD, true, kuehl); var kie = Sorten("rep:kiefer_gross", HOCHWALD, true, kuehl, .6f, 0); var jung = Sorten("rep:fichte_jung", JUNGWUCHS, true, kuehl); var holz = Sorten("rep:totholz", new float[] { 10, 25, 60, 110 }, true); var stumpf = Sorten("rep:baumstumpf", new float[] { 10, 25, 50, 80 }, true);
        for (int i = 0; i < n.vorlagen.Length; i++)
        {
            var v = n.vorlagen[i];
            if (v.art == Art.Fichte) { for (int k = 0; k < v.formen.Length; k++) Umstufen(v.formen[k], k < 2 ? HEIDEFICHTE : JUNGWUCHS); v.formen = v.formen.Concat(gross.nah.Take(3)).Concat(kie.nah.Take(1)).Concat(jung.nah.Take(2)).ToArray(); v.weit = v.weit.Concat(gross.weit.Take(3)).Concat(kie.weit.Take(1)).Concat(jung.weit.Take(2)).ToArray(); if (v.formen.Length != 10) Debug.LogError($"ORT Waldkessel braucht 10 Baumformen, hat {v.formen.Length}"); }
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
    /// Gebrochener Fels mit Rissen, darüber die Farblagen der Wand: 9 × 9 m, in beide Richtungen nahtlos. Die Lagen folgen den Kanten im Fels, sonst sähen sie aus wie aufgemalt
    static Material Wandstoff()
    {
        const int G = 2048; string z = MotocrossBau.Aus + "/Texturen/wandfels_", id = "felswand_rot", q = $"{RepertoireKatalog.Ordner("rep:felswand_rot")}/{id}_";
        void Bild(string datei, bool linear, System.Func<Color32[]> machen) { if (File.Exists(z + datei)) return; var t = new Texture2D(G, G, TextureFormat.RGBA32, false, linear); t.SetPixels32(machen()); File.WriteAllBytes(z + datei, t.EncodeToPNG()); Object.DestroyImmediate(t); AssetDatabase.ImportAsset(z + datei); }
        static Color32[] Klein(Color32[] p, int w, int h) { var o = new Color32[G * G]; for (int y = 0; y < G; y++) for (int x = 0; x < G; x++) o[y * G + x] = p[(int)((long)y * h / G) * w + (int)((long)x * w / G)]; return o; }
        Color32[] Lies(string art) { var p = Stoffe.Pixel(q + art, out int w, out int h); return Klein(p, w, h); }
        Bild("farbe.png", false, () =>
        {
            var c = Lies("color.jpg"); var d = Lies("disp.jpg"); double hell = 0, tief = 0, quadrat = 0; for (int i = 0; i < c.Length; i++) { hell += (c[i].r + c[i].g + c[i].b) / 765.0; double t = d[i].r / 255.0; tief += t; quadrat += t * t; }
            float mittel = (float)(hell / c.Length), dm = (float)(tief / c.Length), streu = Mathf.Max(.01f, Mathf.Sqrt((float)(quadrat / c.Length) - dm * dm));
            for (int y = 0; y < G; y++) for (int x = 0; x < G; x++)
            {
                var p = c[y * G + x]; float u = x / (float)G * Mathf.PI * 2, L = Mathf.Max(.02f, (p.r + p.g + p.b) / 765f), hoch = y / (float)G * MotocrossWand.KACHEL + .12f * Mathf.Sin(u * 2 + 1) + .06f * Mathf.Sin(u * 5) + (d[y * G + x].r / 255f - dm) / streu * .16f;
                var ton = MotocrossWand.Lage(hoch).farbe; float grau = (ton.r + ton.g + ton.b) / 3, k = Mathf.Pow(Mathf.Clamp(L / mittel, .25f, 1.9f), 1.15f); ton = Color.Lerp(ton, new Color(grau, grau, grau), .28f) * (k * .72f); float e = mittel / L * k * .30f / 255; ton += new Color(p.r * e * 1.35f, p.g * e * 1.02f, p.b * e * .84f); ton.a = 1; c[y * G + x] = ton;
            }
            return c;
        });
        Bild("normal.png", true, () => Lies("normal.jpg")); Bild("maske.png", true, () => Lies("arm.jpg").Select(c => new Color32(0, c.r, 0, (byte)(255 - c.g))).ToArray());
        return Stoffe.Lit("lehmwand", new Stoffe.Satz { farbe = Stoffe.Tex(z + "farbe.png"), normal = Stoffe.Tex(z + "normal.png", normal: true), maske = Stoffe.Tex(z + "maske.png", linear: true) }, 1, Color.white, 0, .35f, 1.8f);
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
    static void Bauwerkstoffe()
    {
        if (Grube)
        {
            var gelb = Satz("rep:rost_lack_gelb"); var weiss = Satz("rep:rost_lack_weiss");
            Stoffe.Lit("maschinenlack", gelb, 1.35f, new(1, .92f, .80f), 0, .8f); Stoffe.Glatt("maschinendunkel", "#26282a", .35f); Stoffe.Glatt("fensterglas", "#0c1114", .94f);
            foreach (var (n, f) in new[] { ("blau", new Color(.17f, .33f, .52f)), ("rot", new Color(.56f, .19f, .14f)), ("grau", new Color(.74f, .75f, .73f)) }) Stoffe.Lit("container_" + n, weiss, 1.6f, f, 0, .75f);
            Stoffe.Lit("halde", Satz("rep:hangschutt"), 3, new(1.16f, .86f, .70f), 0, .3f, 1.5f); return;
        }
        var bretter = Satz("rep:bretter_verwittert"); Stoffe.Lit("waldbretter", bretter, 1, new(.86f, .80f, .72f), 0, .7f, 1.2f); Stoffe.Lit("waldbalken", MotocrossNatur.Rinde(), 1.2f, new(.80f, .74f, .68f), 0, .6f); Stoffe.Lit("moosdach", Satz("rep:moos"), 2.4f, new(.74f, .84f, .62f), 0, .4f, 1.6f);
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
        foreach (var s in plan.stuecke)
        {
            nr++; if (s.was == Ding.Halde) { Stell(e, "Halde", MotocrossSteinbruch.Kegel("Halde " + nr, s.ort, s.hoch, s.lang, nr, Boden), new[] { "halde" }, s.ort, Quaternion.identity); continue; }
            var N = new Netz(); MotocrossSteinbruch.Baue(N, s.was, s.nr, s.sockel); MotocrossWaldbau.Baue(N, s.was, s.nr, s.sockel); var (ort, vorn, hoch) = Kulissenplan.Stand(T, s); var m = N.AlsMesh($"{s.was} {nr}", out var stoffe); Stell(e, s.was.ToString(), m, stoffe, ort, Quaternion.LookRotation(vorn, hoch));
        }
        foreach (var k in Kulissenplan.Schuttkegel(T)) { nr++; var p = new Vector3(k.x, T.Sicht(k.x, k.z), k.z); Stell(e, "Schuttkegel", MotocrossSteinbruch.Kegel("Schuttkegel " + nr, p, k.y, k.w, nr, (x, z) => Mathf.Min(T.Sicht(x, z), p.y + .6f)), new[] { "halde" }, p, Quaternion.identity); }
        foreach (var l in Kulissenplan.Stege(T)) { var N = new Netz(); MotocrossWaldbau.Steg(N, l, l[0], Boden, ++nr); var m = N.AlsMesh("Steg " + nr, out var stoffe); Stell(e, "Steg", m, stoffe, l[0], Quaternion.identity); }
        foreach (var l in Kulissenplan.Band(T)) { var N = new Netz(); MotocrossWaldbau.Band(N, l, l[0], ++nr); var m = N.AlsMesh("Absperrband " + nr, out var stoffe); Stell(e, "Absperrband", m, stoffe, l[0], Quaternion.identity); }
        Debug.Log($"ORT {Strecken.Aktiv}: {plan.stuecke.Count} große Stücke, {e.childCount} Netze in der Kulisse");
    }
    public static void Bauen(Transform welt, Strecke T, Bewuchs plan)
    {
        Kulisse(welt, T, plan);
        if (T.vorlage.kern is Grubenkern g)
        {
            var w = new GameObject("Lehmwände").transform; w.SetParent(welt, false); Wand(w, T, g); var e = new GameObject("Gerät").transform; e.SetParent(welt, false);
            foreach (var x in Bewuchs.Geraete(T))
            {
                var o = HubSzenenBau.Modell(x.id, "rep:" + x.id, x.ort + Vector3.down * .03f, x.yaw, x.groesse, e, false, x.teil);
                foreach (var c in o.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c); // Anstoßen rechnet Fahrwerk.cs
            }
        }
        var l = new GameObject("Pfützen").transform; l.SetParent(welt, false); int nr = 0;
        foreach (var p in Bewuchs.Pfuetzen(T)) { nr++; Rep.Aufkleber(nr % 3 == 0 ? "pfuetze_02" : "pfuetze_01", new Vector3(p.x, p.y, p.z), Vector3.down, breite: p.w, drehung: nr * 137 % 360, tiefe: .6f, sicht: 90, reihenfolge: 5, eltern: l); }
    }
}
