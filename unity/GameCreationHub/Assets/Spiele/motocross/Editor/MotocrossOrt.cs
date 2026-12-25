using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Basis.Hub.Editor;
using Rep = Basis.Repertoire.Repertoire;

/// Aussehen der neuen Strecken: Licht, Boden, Pflanzen, Lehmwände, Gerät und Pfützen von Roter Grube und Waldkessel.
/// Die Waldheide steht weiter in MotocrossBau und MotocrossNatur und wird von hier nicht berührt. Wo etwas steht, sagt Laufzeit/Bewuchs.cs
public static class MotocrossOrt
{
    /// Alles, was der Bau aus dem Repertoire braucht. Die Kennungen stehen ganz da, damit der Hub sie vor dem Bau lädt
    static readonly string[] GRUBE =
    {
        "rep:abend_schleier", "rep:lehm_rot", "rep:hangschutt", "rep:kiefer_gross", "rep:busch_laub", "rep:grasbueschel_trocken", "rep:fels_trocken", "rep:felswand_breit",
        "rep:flutlicht", "rep:generator", "rep:fass_a", "rep:fass_blau", "rep:betonsperre_a", "rep:schutthaufen",
    };
    static readonly string[] WALD =
    {
        "rep:morgen_dunst", "rep:waldboden", "rep:moos", "rep:schlamm_nass", "rep:fichte_gross", "rep:kiefer_gross", "rep:fichte_jung", "rep:totholz", "rep:baumstumpf", "rep:pfuetze_01", "rep:pfuetze_02",
    };
    public static string[] Fehlt(string id) => (id == "grube" ? GRUBE : id == "wald" ? WALD : new string[0]).Where(x => !RepertoireKatalog.Vorhanden(x)).ToArray();

    // ---------- Farben ----------
    static bool Grube => Strecken.Aktiv == "grube";
    /// Ton der Spurrillen, die als Aufkleber auf der Fahrbahn liegen
    public static Color Spurton => Grube ? new(1.40f, .97f, .80f) : new(.84f, .76f, .68f);
    /// Glätte der Spurrillen: Lehm staubtrocken, Matsch glänzt
    public static float Spurglanz => Grube ? .55f : 1;
    public static Color Brocken => Grube ? new(.95f, .56f, .42f) : new(.42f, .36f, .31f);
    static Color Staub => Grube ? new(.66f, .37f, .23f) : new(.27f, .23f, .18f);

    /// Staub und Erdklumpen in der Farbe des Bodens
    public static void Staubfarbe() { foreach (var n in new[] { "staub_licht", "schwebstaub" }) if (Stoffe.Gibt(n)) { var m = Stoffe.Hol(n); m.SetColor("_Farbe", Staub); EditorUtility.SetDirty(m); } }

    // ---------- Licht ----------
    public static Stimmung.Werte Licht() => Grube
        // Tief stehende Sonne aus Südwest, quer zu den langen Geraden: Jede Kante im Lehm wirft einen Schatten, die Bahn selbst bleibt hell
        ? new()
        {
            bild = Himmel("rep:abend_schleier"), sonne = new(17, 35, 0), farbe = new(1, .74f, .48f), lux = 36000, himmel = 6000, sicht = 420, nebelboden = 4, nebelhoehe = 90,
            dunst = new(1, .82f, .64f), dunstlicht = new(1, .80f, .60f), waerme = 7, saettigung = 0, kontrast = 7, schatten = 150, belichtung = .3f, hell = new(10, 13.2f),
        }
        // Morgendunst: Der Himmel macht das Licht, die Sonne ist nur ein heller Fleck darin. Der Dunst steht unter den Kronen am dichtesten
        : new()
        {
            bild = Himmel("rep:morgen_dunst"), sonne = new(28.5f, 140, 0), farbe = new(.93f, .97f, 1), lux = 7000, himmel = 9000, sicht = 130, nebelboden = 14, nebelhoehe = 58,
            dunst = new(.93f, .97f, 1), dunstlicht = new(.90f, .95f, 1), waerme = -8, saettigung = -10, kontrast = 8, schatten = 110, belichtung = .35f, hell = new(9.4f, 12.8f), schattenlicht = 1.2f,
        };
    static string Himmel(string rep) => $"{RepertoireKatalog.Ordner(rep)}/{RepertoireKatalog.Kennung(rep)}.hdr";

    // ---------- Boden ----------
    /// Bodensatz aus dem Repertoire als eigene Kopie mit halber Kante. Die Höhe kommt in den blauen Kanal, danach mischt das Gelände
    static Stoffe.Satz Satz(string rep)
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
                L("grund", Satz("rep:waldboden"), 3.4f, new(.92f, .90f, .84f), .7f, 1.3f), L("rand", Satz("rep:schlamm_nass"), 2.8f, new(.84f, .78f, .71f), 1, 1.4f, .20f),
                L("bahn", locker, 2.1f, new(.68f, .59f, .52f), 1, 1.7f, .38f), L("moos", Satz("rep:moos"), 3.1f, new(.72f, .82f, .62f), .5f, 1.2f),
            };
    }
    /// Anteil der vierten Lage neben der Bahn. fein = Rauschen 0…1 für ausgefranste Ränder
    public static float Zweiter(Strecke T, float x, float z, float fein)
    {
        float hang = Mathf.Max(Mathf.Abs(T.Sicht(x + 1, z) - T.Sicht(x - 1, z)), Mathf.Abs(T.Sicht(x, z + 1) - T.Sicht(x, z - 1))) / 2;
        if (T.vorlage.kern is Grubenkern g) { float d = g.HinterFuss(x, z), fuss = Mathf.Clamp01(1 - Mathf.Abs(d + 3) / 7); return Mathf.Clamp01(Mathf.Max(fuss * 1.3f, (hang - .5f) * 2.5f) + (fein - .5f) * .9f); }
        return Mathf.Clamp01((Bewuchs.Rausch(x * .045f, z * .045f, 12) - .52f) * 5 + (fein - .5f) * 1.4f);
    }
    /// Hügelland bis zum Horizont: rote Steppe hinter der Grube, Wald im Dunst um den Kessel
    public static void Fernstoffe()
    {
        if (Grube) { Stoffe.Lit("fernwiese", Satz("rep:lehm_rot"), 9, new(.92f, .72f, .58f), 0, .25f, 1.2f); Stoffe.Lit("fernwald", Satz("rep:hangschutt"), 26, new(.62f, .46f, .33f), 0, .2f, 1); return; }
        Stoffe.Lit("fernwiese", Satz("rep:moos"), 9, new(.60f, .70f, .52f), 0, .3f, 1.2f);
        Stoffe.Lit("fernwald", new Stoffe.Satz { farbe = Stoffe.Tex(MotocrossBau.Spiel + "/Texturen/wipfel_farbe.jpg"), normal = Stoffe.Tex(MotocrossBau.Spiel + "/Texturen/wipfel_normal.jpg", normal: true) }, 64, new(.62f, .72f, .62f), 0, .15f, 1, x => x.SetFloat("_Metallic", 0));
    }

    // ---------- Pflanzen und Steine ----------
    static string Ordner => MotocrossBau.Aus + "/Natur";
    /// Spielarten eines Repertoire-Modells als gespeicherte Vorlagen. scharf = Faktor für die Umschaltpunkte der Detailstufen (1 = Baum).
    /// weit = dieselben Spielarten nur mit der einfachsten Stufe, für alles weit draußen
    static (GameObject[] nah, GameObject[] weit) Sorten(string rep, float weite, float scharf, bool schatten, Color? ton = null, float glatt = .6f, int nur = -1)
    {
        var nah = new List<GameObject>(); var fern = new List<GameObject>(); string id = RepertoireKatalog.Kennung(rep);
        foreach (var o in HubSzenenBau.Sorten(rep, weite, -1, false, ton, glatt))
        {
            if (nur >= 0 && nah.Count > nur) break;
            var g = o.GetComponent<LODGroup>(); var st = g.GetLODs(); float ende = st[^1].screenRelativeTransitionHeight;
            // Die volle Stufe nur ganz nah: Im Wald stehen Tausende, und jeder Stamm kostet auch im Schatten. Fallend und unter 1, sonst nimmt Unity die Stufen nicht an
            for (int i = 0; i < st.Length - 1; i++) st[i].screenRelativeTransitionHeight = Mathf.Min(.98f - i * .02f, Mathf.Max(new[] { 1.1f, .48f, .17f, .1f }[Mathf.Min(i, 3)] * scharf, ende * (st.Length - i)));
            g.SetLODs(st); if (!schatten) foreach (var r in o.GetComponentsInChildren<MeshRenderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            o.SetActive(true); nah.Add(PrefabUtility.SaveAsPrefabAsset(o, $"{Ordner}/{id}_{nah.Count}.prefab"));
            var letzte = st[^1].renderers[0] as MeshRenderer; var w = new GameObject($"{id}_weit_{fern.Count}"); var t = Object.Instantiate(letzte.gameObject, w.transform, false); t.transform.localPosition = letzte.transform.position - o.transform.position; t.transform.localRotation = letzte.transform.rotation; t.transform.localScale = letzte.transform.lossyScale;
            t.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; fern.Add(PrefabUtility.SaveAsPrefabAsset(w, $"{Ordner}/{w.name}.prefab")); Object.DestroyImmediate(w); o.SetActive(false);
        }
        if (nah.Count == 0) throw new System.InvalidOperationException("Keine Vorlagen aus " + rep); return (nah.ToArray(), fern.ToArray());
    }
    /// Vorlagen für Natur.cs. Reihenfolge der Formen wie in Bewuchs.Grube() und Bewuchs.Waldkessel() beschrieben
    public static void Vorlagen(Natur n)
    {
        if (Grube)
        {
            Directory.CreateDirectory(Ordner); AssetDatabase.Refresh(); var kiefer = Sorten("rep:kiefer_gross", 380, .8f, true); var fels = Sorten("rep:fels_trocken", 200, .5f, true, new Color(1.08f, .70f, .52f)); var wand = Sorten("rep:felswand_breit", 700, 1, true, new Color(1.10f, .66f, .47f));
            var busch = Sorten("rep:busch_laub", 110, .5f, true, new Color(1.10f, .88f, .55f)); var kraut = Sorten("rep:grasbueschel_trocken", 65, .4f, false, new Color(1.05f, .92f, .70f));
            n.vorlagen = new Natur.Vorlagen[] { new() { art = Art.Fichte, formen = kiefer.nah, weit = kiefer.weit }, new() { art = Art.Fels, formen = fels.nah }, new() { art = Art.Felswand, formen = wand.nah }, new() { art = Art.Busch, formen = busch.nah }, new() { art = Art.Kraut, formen = kraut.nah } }; return;
        }
        // Der Wald nimmt die Fichten, Moosfelsen, Farne und das Totholz der Heide und stellt hohe Stämme aus dem Repertoire dazu
        MotocrossNatur.Vorlagen(n); var kuehl = new Color(.80f, .90f, .82f); var gross = Sorten("rep:fichte_gross", 230, .85f, true, kuehl); var kie = Sorten("rep:kiefer_gross", 230, .8f, true, kuehl, .6f, 0); var jung = Sorten("rep:fichte_jung", 100, .5f, true, kuehl); var holz = Sorten("rep:totholz", 110, .5f, true); var stumpf = Sorten("rep:baumstumpf", 80, .5f, true);
        for (int i = 0; i < n.vorlagen.Length; i++)
        {
            var v = n.vorlagen[i];
            if (v.art == Art.Fichte) { v.formen = v.formen.Concat(gross.nah.Take(3)).Concat(kie.nah.Take(1)).Concat(jung.nah.Take(2)).ToArray(); v.weit = v.weit.Concat(gross.weit.Take(3)).Concat(kie.weit.Take(1)).Concat(jung.weit.Take(2)).ToArray(); if (v.formen.Length != 10) Debug.LogError($"ORT Waldkessel braucht 10 Baumformen, hat {v.formen.Length}"); }
            if (v.art == Art.Stamm) v.formen = v.formen.Concat(holz.nah).ToArray(); if (v.art == Art.Stumpf) v.formen = v.formen.Concat(stumpf.nah).ToArray(); n.vorlagen[i] = v;
        }
    }

    // ---------- Lehmwände ----------
    /// Farblagen und feiner Hangschutt in einem Bild: 9 × 9 m, in beide Richtungen nahtlos
    static Material Wandstoff()
    {
        const int G = 2048; string z = MotocrossBau.Aus + "/Texturen/wand_", id = "hangschutt", q = $"{RepertoireKatalog.Ordner("rep:hangschutt")}/{id}_";
        void Bild(string datei, bool linear, System.Func<Color32[]> machen) { if (File.Exists(z + datei)) return; var t = new Texture2D(G, G, TextureFormat.RGBA32, false, linear); t.SetPixels32(machen()); File.WriteAllBytes(z + datei, t.EncodeToPNG()); Object.DestroyImmediate(t); AssetDatabase.ImportAsset(z + datei); }
        // Der Schutt liegt dreimal je Kachel, also in seiner echten Größe von 3 m
        Color32[] Dreifach(string art, System.Func<Color32, int, int, Color32> f) { var p = Stoffe.Pixel(q + art, out int w, out int h); var o = new Color32[G * G]; for (int y = 0; y < G; y++) for (int x = 0; x < G; x++) o[y * G + x] = f(p[(int)((long)y * 3 * h / G % h) * w + (int)((long)x * 3 * w / G % w)], x, y); return o; }
        Bild("farbe.png", false, () => Dreifach("color.jpg", (c, x, y) =>
        {
            float u = x / (float)G * Mathf.PI * 2, hoch = y / (float)G * MotocrossWand.KACHEL + .10f * Mathf.Sin(u * 2 + 1) + .05f * Mathf.Sin(u * 7) + .03f * Mathf.Sin(u * 17 + 2); var ton = MotocrossWand.Lage(hoch).farbe;
            float korn = Mathf.Clamp((c.r + c.g + c.b) / 318f, .35f, 1.7f), nass = .93f + .07f * Mathf.Sin(u * 5 + 2) * Mathf.Sin(u * 11); ton *= korn * nass; ton.a = 1; return ton; // 318 = mittlere Summe des Hangschutts
        }));
        Bild("normal.png", true, () => Dreifach("normal.jpg", (c, _, _) => c)); Bild("maske.png", true, () => Dreifach("arm.jpg", (c, _, _) => new Color32(0, c.r, 0, (byte)(255 - c.g))));
        return Stoffe.Lit("lehmwand", new Stoffe.Satz { farbe = Stoffe.Tex(z + "farbe.png"), normal = Stoffe.Tex(z + "normal.png", normal: true), maske = Stoffe.Tex(z + "maske.png", linear: true) }, 1, Color.white, 0, .35f, 1.7f);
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
    public static void Bauen(Transform welt, Strecke T)
    {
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
