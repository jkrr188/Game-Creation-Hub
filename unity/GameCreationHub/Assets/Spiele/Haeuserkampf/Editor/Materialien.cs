using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

/// Baut alle Materialien aus den CC0-Texturen (Ordner CC0), der Textur-Bibliothek des Hubs (assets/library)
/// und den eigenen Texturen (Ordner Texturen). Ergebnis liegt in Assets/Erzeugt (nicht im Repo).
public static class Materialien
{
    public const string Spiel = "Assets/Spiele/Haeuserkampf", Aus = "Assets/Erzeugt";
    static readonly Dictionary<string, Material> m = new();
    static string Bibliothek => Path.GetFullPath(Path.Combine(Application.dataPath, "../../../assets/library"));
    public struct Satz { public Texture2D farbe, normal, maske; }
    static readonly Dictionary<string, Satz> saetze = new();
    public static readonly string[] Putz = { "#c9b183", "#a8ab8f", "#b9a48c", "#b98f7a", "#98a0a0", "#cdc3aa", "#a68a5f", "#8f8a7c" };
    public static readonly string[] Lacke = { "#5e1512", "#1d2f45", "#b9b6a8", "#2f3a2c", "#6e6a5c", "#8a6a26", "#23262a", "#4d6470", "#7d3a1e" };

    public static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
    public static Material Hol(string n) { if (m.TryGetValue(n, out var x) && x) return x; Debug.LogError("STRASSE Material fehlt: " + n); return m["fehlt"]; }
    public static bool Gibt(string n) => m.ContainsKey(n);

    public static Texture2D Tex(string pfad, bool normal = false, bool linear = false, bool klemmen = false, int max = 2048, bool strom = true)
    {
        if (AssetImporter.GetAtPath(pfad) is not TextureImporter i) { Debug.LogError("STRASSE Textur fehlt: " + pfad); return null; }
        var typ = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; var wrap = klemmen ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        if (i.textureType != typ || i.sRGBTexture != !(linear || normal) || i.wrapMode != wrap || i.anisoLevel != 8 || i.maxTextureSize != max || i.streamingMipmaps != strom)
        {
            i.textureType = typ; if (!normal) i.sRGBTexture = !linear; i.wrapMode = wrap; i.anisoLevel = 8; i.maxTextureSize = max; i.streamingMipmaps = strom; i.mipmapEnabled = true;
            i.textureCompression = TextureImporterCompression.CompressedHQ; i.alphaIsTransparency = false; i.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(pfad);
    }
    static Color32[] Pixel(string datei, out int w, out int h) { var t = new Texture2D(2, 2); t.LoadImage(File.ReadAllBytes(datei)); w = t.width; h = t.height; var p = t.GetPixels32(); Object.DestroyImmediate(t); return p; }

    /// HDRP-Maske: R Metall, G Schatten, B frei, A Glätte
    static Texture2D Maske(string id, string ziel, System.Func<(Color32[] p, int w, int h)> machen)
    {
        if (!File.Exists(ziel)) { var (p, w, h) = machen(); var t = new Texture2D(w, h, TextureFormat.RGBA32, false, true); t.SetPixels32(p); File.WriteAllBytes(ziel, t.EncodeToPNG()); Object.DestroyImmediate(t); AssetDatabase.ImportAsset(ziel); }
        return Tex(ziel, linear: true);
    }
    /// Satz aus CC0/<id>/ (Poly Haven, arm = Schatten, Rauheit, Metall)
    public static Satz CC0(string id)
    {
        if (saetze.TryGetValue(id, out var s)) return s; string o = $"{Spiel}/CC0/{id}/{id}_";
        s.farbe = Tex(o + "farbe.jpg"); s.normal = Tex(o + "normal.jpg", normal: true);
        s.maske = Maske(id, $"{Aus}/Texturen/{id}_maske.png", () => { var p = Pixel(o + "arm.jpg", out int w, out int h); for (int i = 0; i < p.Length; i++) { var c = p[i]; p[i] = new Color32(c.b, c.r, 0, (byte)(255 - c.g)); } return (p, w, h); });
        return saetze[id] = s;
    }
    /// Satz aus der Bibliothek des Hubs (assets/library/<gruppe>/<id>) – wird nur kopiert, nicht doppelt ins Repo gelegt
    public static Satz Bib(string gruppe, string id)
    {
        if (saetze.TryGetValue(id, out var s)) return s; string q = $"{Bibliothek}/{gruppe}/{id}/", z = $"{Aus}/Texturen/{id}_";
        foreach (var (a, b) in new[] { ("color.jpg", "farbe.jpg"), ("normal.jpg", "normal.jpg") }) if (!File.Exists(z + b)) { File.Copy(q + a, z + b); AssetDatabase.ImportAsset(z + b); }
        s.farbe = Tex(z + "farbe.jpg"); s.normal = Tex(z + "normal.jpg", normal: true);
        s.maske = Maske(id, z + "maske.png", () =>
        {
            var r = Pixel(q + "rough.jpg", out int w, out int h); var a = File.Exists(q + "ao.jpg") ? Pixel(q + "ao.jpg", out _, out _) : null; bool metall = id is "rost" or "riffelblech" or "wellblech" or "metall_fassade";
            for (int i = 0; i < r.Length; i++) r[i] = new Color32((byte)(metall ? 120 : 0), a != null && a.Length == r.Length ? a[i].r : (byte)255, 0, (byte)(255 - r[i].r)); return (r, w, h);
        });
        return saetze[id] = s;
    }

    static Material Neu(string n, string shader)
    {
        string p = $"{Aus}/Materialien/{n}.mat"; var x = AssetDatabase.LoadAssetAtPath<Material>(p); var s = Shader.Find(shader); if (!s) { Debug.LogError("STRASSE Shader fehlt: " + shader); s = Shader.Find("HDRP/Lit"); }
        if (!x) { x = new Material(s); AssetDatabase.CreateAsset(x, p); } else { x.shader = s; x.CopyPropertiesFromMaterial(new Material(s)); }
        x.enableInstancing = true; return m[n] = x;
    }
    static void Fertig(Material x) { HDMaterial.ValidateMaterial(x); EditorUtility.SetDirty(x); }

    /// Einfaches Lit-Material; kachel = Größe der Textur in Metern (UV0 ist in Metern)
    public static Material Lit(string n, Satz s, float kachel, Color? ton = null, float g0 = 0, float g1 = 1, float nst = 1, System.Action<Material> mehr = null)
    {
        var x = Neu(n, "HDRP/Lit"); x.SetColor("_BaseColor", ton ?? Color.white); x.SetFloat("_Smoothness", g1); x.SetFloat("_SmoothnessRemapMin", g0); x.SetFloat("_SmoothnessRemapMax", g1);
        if (s.farbe) x.SetTexture("_BaseColorMap", s.farbe); if (s.normal) { x.SetTexture("_NormalMap", s.normal); x.SetFloat("_NormalScale", nst); } if (s.maske) x.SetTexture("_MaskMap", s.maske);
        x.SetTextureScale("_BaseColorMap", Vector2.one / kachel); mehr?.Invoke(x); Fertig(x); return x;
    }
    static Material Glatt(string n, string farbe, float glatt, float metall = 0, System.Action<Material> mehr = null) => Lit(n, default, 1, Hex(farbe), 0, glatt, 1, x => { x.SetFloat("_Metallic", metall); mehr?.Invoke(x); });

    static void Schicht(Material x, int i, Satz s, float kachel, Color ton, float g0, float g1, float nst)
    {
        x.SetTexture("_BaseColorMap" + i, s.farbe); x.SetTexture("_NormalMap" + i, s.normal); x.SetTexture("_MaskMap" + i, s.maske); x.SetTextureScale("_BaseColorMap" + i, Vector2.one / kachel);
        x.SetColor("_BaseColor" + i, ton); x.SetFloat("_SmoothnessRemapMin" + i, g0); x.SetFloat("_SmoothnessRemapMax" + i, g1); x.SetFloat("_NormalScale" + i, nst); x.SetFloat("_UVBase" + i, 0);
    }
    static Material Schichten(string n, Texture2D maske, params (Satz s, float kachel, Color ton, float g0, float g1, float nst)[] l)
    {
        var x = Neu(n, "HDRP/LayeredLit"); x.SetFloat("_LayerCount", l.Length); x.SetTexture("_LayerMaskMap", maske); x.SetFloat("_UVBlendMask", 1); x.SetColor("_UVMappingMaskBlendMask", new Color(0, 1, 0, 0)); x.SetColor("_UVMappingMaskEmissive", new Color(0, 1, 0, 0)); /* ohne das lässt HDRP UV1 weg (LayeredLitData.hlsl fragt die Maske nicht ab) */ x.SetFloat("_VertexColorMode", 1);
        for (int i = 0; i < l.Length; i++) Schicht(x, i, l[i].s, l[i].kachel, l[i].ton, l[i].g0, l[i].g1, l[i].nst); Fertig(x); return x;
    }
    static void Durchsichtig(Material x, float a) { x.SetFloat("_SurfaceType", 1); x.SetFloat("_BlendMode", 0); x.SetFloat("_EnableFogOnTransparent", 1); var c = x.GetColor("_BaseColor"); c.a = a; x.SetColor("_BaseColor", c); x.SetFloat("_EnableBlendModePreserveSpecularLighting", 1); }
    static void Leuchtet(Material x, Color c, float nits, Texture t = null) { x.SetFloat("_UseEmissiveIntensity", 0); x.SetColor("_EmissiveColor", c * nits); if (t) x.SetTexture("_EmissiveColorMap", t); }

    public static Material Decal(string n, Texture2D farbe, Texture2D normal, Color ton, float glatt = -1, float a = 1)
    {
        var x = Neu(n, "HDRP/Decal"); ton.a = a; x.SetColor("_BaseColor", ton); if (farbe) x.SetTexture("_BaseColorMap", farbe); if (normal) x.SetTexture("_NormalMap", normal); x.SetFloat("_DecalBlend", 1);
        x.SetFloat("_AffectNormal", normal ? 1 : 0); x.SetFloat("_AffectMetal", 0); x.SetFloat("_AffectSmoothness", glatt >= 0 ? 1 : 0); x.SetFloat("_AffectAO", 0); if (glatt >= 0) x.SetFloat("_Smoothness", glatt); Fertig(x); return x;
    }

    public static void Alle()
    {
        m.Clear(); saetze.Clear(); foreach (var o in new[] { "Texturen", "Materialien", "Netze" }) Directory.CreateDirectory($"{Aus}/{o}"); AssetDatabase.Refresh();
        string T = Spiel + "/Texturen/"; Color w = Color.white;
        Glatt("fehlt", "#ff00ff", 0);
        Satz putz = CC0("painted_plaster_wall"), grob = CC0("plastered_wall_03"), ziegel = CC0("broken_brick_wall"), schutt = CC0("concrete_debris"), alt = CC0("damaged_plaster");
        var strM = Tex(T + "strasse_maske.png", linear: true, strom: false);
        for (int i = 0; i < Putz.Length; i++)
        {
            var c = Hex(Putz[i]); var d = Color.Lerp(c, Hex("#3a342b"), .62f);
            foreach (var st in "abc") Schichten("putz" + i + st, Tex(T + "wand_maske_" + st + ".png", linear: true, strom: false), (putz, 3, Color.Lerp(c, w, .08f) * 1.05f, 0, .5f, 1), (ziegel, 1.8f, new Color(.80f, .70f, .64f), 0, .4f, 1.4f), (grob, 2.6f, d * 1.5f, 0, .3f, 1.1f), (grob, 1.6f, new Color(1.12f, 1.06f, .96f), 0, .25f, 1.8f));
            Lit("stuck" + i, putz, 2, Color.Lerp(c, Hex("#e6dcc6"), .55f) * .92f, 0, .5f, .9f);
            Lit("sockel" + i, grob, 2.2f, Color.Lerp(c, Hex("#6b6458"), .6f) * 1.15f, 0, .45f, 1.4f);
        }
        Lit("klinker", Bib("aussen", "backstein_rot"), 1.4f, new Color(.72f, .62f, .56f), 0, .55f, 1.2f); Lit("klinker_hell", Bib("aussen", "backstein_hell"), 1.5f, new Color(.78f, .68f, .52f), 0, .5f, 1.2f);
        Lit("ziegel", ziegel, 1.8f, new Color(.9f, .78f, .7f), 0, .4f, 1.4f); Lit("altputz", alt, 1.85f, new Color(.82f, .78f, .72f), 0, .4f, 1.2f);
        Lit("dach", Bib("aussen", "dachziegel"), 2.5f, new Color(.62f, .52f, .48f), 0, .5f); Lit("schiefer", Bib("aussen", "schieferdach"), 3, new Color(.6f, .6f, .62f), 0, .7f);
        Glatt("blech", "#454a48", .25f, 0); Lit("eisen", Bib("aussen", "rost"), 1.2f, new Color(.20f, .19f, .18f), .1f, .6f, .5f); Lit("rost", Bib("aussen", "rost"), 1, w, 0, .6f);
        Lit("holz", Bib("innen", "holz_dunkel"), 2, new Color(.75f, .62f, .50f), 0, .6f); Lit("bretter", Bib("aussen", "holz_fassade"), 1.57f, new Color(1.45f, 1.32f, 1.1f), 0, .45f);
        Lit("tuer_gruen", Bib("innen", "holz_dunkel"), 2, new Color(.42f, .62f, .48f), 0, .6f); Lit("tuer_rot", Bib("innen", "holz_dunkel"), 2, new Color(.72f, .32f, .24f), 0, .6f);
        Lit("rahmen0", putz, 1, new Color(.72f, .69f, .62f), .1f, .65f, .5f); Lit("rahmen1", Bib("innen", "holz_dunkel"), 2, new Color(.42f, .27f, .18f), 0, .6f); Lit("rahmen2", putz, 1, new Color(.27f, .33f, .28f), .1f, .6f, .5f);
        Lit("dielen", Bib("innen", "eiche_dielen"), 1.7f, new Color(.5f, .42f, .34f), 0, .5f); Lit("tapete", Bib("innen", "tapete_alt"), 2.5f, new Color(.55f, .5f, .4f), 0, .4f); Glatt("dunkel", "#0b0a09", .1f);
        // Fenster: innen gemalt, außen Glas als Klarlack-Schicht → spiegelt Himmel und Straße, bleibt günstig
        Lit("scheibe", new Satz { farbe = Tex(T + "fenster_farbe.jpg", klemmen: true) }, 1, new Color(.8f, .8f, .8f), 0, .3f, 1, x => { x.SetFloat("_CoatMask", 1); Leuchtet(x, new Color(1, .8f, .55f), 900, Tex(T + "fenster_licht.jpg", klemmen: true)); });
        Glatt("glas_leer", "#050607", .96f);
        Glatt("markise0", "#5a2a22", .15f); Glatt("markise1", "#33453a", .15f); Lit("schilder", new Satz { farbe = Tex(T + "schilder.jpg", klemmen: true) }, 1, w * .8f, 0, .35f);
        // Straße
        Satz asph = CC0("asphalt_02"), pfl = CC0("cobblestone_05"), geh = Bib("stadt", "gehwegplatten");
        Schichten("fahrbahn", strM, (asph, 3, new Color(.98f, .95f, .91f), .05f, .62f, 1.2f), (pfl, 2.4f, new Color(.80f, .76f, .70f), 0, .6f, 1.2f), (asph, 3, new Color(.16f, .155f, .15f), .93f, .97f, .10f), (schutt, 2, new Color(.55f, .5f, .45f), 0, .3f, 1));
        Schichten("gehweg", strM, (geh, 1.8f, new Color(.66f, .64f, .61f), 0, .55f, 1.2f), (schutt, 2, new Color(.6f, .55f, .5f), 0, .3f, 1), (geh, 1.8f, new Color(.27f, .26f, .25f), .55f, .88f, .6f), (geh, 1.8f, new Color(.45f, .42f, .38f), 0, .4f, 1));
        Lit("pflaster", pfl, 2.4f, new Color(.55f, .52f, .48f), 0, .6f, 1.2f); Lit("bordstein", Bib("stadt", "beton_glatt"), 1.6f, new Color(1.5f, 1.45f, 1.36f), 0, .1f, .9f); Lit("beton", Bib("stadt", "beton_roh"), 2.7f, new Color(1.0f, .94f, .85f), 0, .4f, 1.2f);
        Lit("schutt", schutt, 2, new Color(.72f, .66f, .6f), 0, .3f, 1.3f); Lit("sandsack", new Satz { farbe = Tex(T + "jute_farbe.jpg"), normal = Tex(T + "jute_normal.png", normal: true) }, .5f, new Color(.95f, .92f, .86f), 0, .12f, 1.2f);
        Glatt("papier", "#7a7466", .1f); Glatt("kabel", "#0c0c0c", .35f);
        // Autos
        for (int i = 0; i < Lacke.Length; i++) { var c = Hex(Lacke[i]); Lit("lack" + i, new Satz { farbe = CC0("plastered_wall_03").farbe, maske = CC0("plastered_wall_03").maske }, 2.3f, c * 1.9f, .25f, .92f, 1, x => { x.SetFloat("_CoatMask", .75f); }); }
        Glatt("lack_streife", "#c8c8c2", .75f, 0, x => x.SetFloat("_CoatMask", .7f)); Glatt("streifen_blau", "#14284f", .7f); Glatt("blaulicht", "#0a1c58", .9f);
        Glatt("autoglas", "#0b0f0e", .96f, 0, x => Durchsichtig(x, .62f)); Lit("autoglas_kaputt", new Satz { normal = Tex(T + "riss_normal.png", normal: true) }, .9f, new Color(.42f, .46f, .45f), 0, .75f, 2, x => Durchsichtig(x, .72f));
        Glatt("scheinwerfer", "#9a9a94", .92f, .6f, x => x.SetFloat("_CoatMask", 1)); Glatt("ruecklicht", "#4a0503", .9f, 0, x => x.SetFloat("_CoatMask", 1)); Glatt("blinker", "#8a3a04", .9f, 0, x => x.SetFloat("_CoatMask", 1));
        Glatt("chrom", "#a9a9a6", .82f, 1); Glatt("felge", "#6f7072", .55f, .8f); Glatt("reifen", "#101010", .22f); Glatt("kunststoff", "#111111", .35f); Glatt("innenraum", "#1a1714", .2f); Glatt("kennzeichen", "#b5b2a6", .4f);
        Lit("brandblech", Bib("aussen", "rost"), 1.1f, new Color(.50f, .43f, .38f), 0, .3f, 1.2f, x => x.SetFloat("_MetallicRemapMax", 0)); Glatt("verkohlt", "#1b1816", .12f);
        Glatt("glut", "#1a0702", .2f, 0, x => Leuchtet(x, new Color(1, .25f, .04f), 6000)); Glatt("lampenglas", "#d8c9a4", .6f, 0, x => Leuchtet(x, new Color(1, .74f, .42f), 14000)); Glatt("lampe_aus", "#6c6a62", .85f);
        // Decals
        Decal("d_einschuss", Tex(T + "einschuss.png", klemmen: true), Tex(T + "einschuss_normal.png", normal: true, klemmen: true), w, .1f); Decal("d_russ", Tex(T + "russ.png", klemmen: true), null, w, .1f); Decal("d_brand", Tex(T + "brandfleck.png", klemmen: true), null, w, .15f, .9f);
        Decal("d_strich", Tex(T + "strich.png"), null, w, .35f); Decal("d_riss", Tex(T + "riss.png", klemmen: true), Tex(T + "riss_normal.png", normal: true, klemmen: true), w, .1f);
        for (int i = 0; i < 4; i++) { Decal("d_plakat" + i, Tex(T + "plakate.png", klemmen: true), null, w * .8f, .2f); }
        Decal("d_lauf", Tex(T + "laufspur.png", klemmen: true), null, w, .25f, .9f); Decal("d_reifen", Tex(T + "reifenspur.png", klemmen: true), null, w, .4f); Decal("d_ausbruch", Tex(T + "ausbruch.png", klemmen: true), Tex(T + "ausbruch_normal.png", normal: true, klemmen: true), w, .15f);
        foreach (var id in new[] { "concrete_road_barrier", "concrete_road_barrier_02", "metal_trash_can", "water_manhole_cover", "old_tyre", "utility_box_01", "utility_box_02", "trashbag", "barrel_03", "wooden_military_crate", "covered_car" })
            Lit("ph_" + id, CC0(id), 1, w, 0, 1, 1, x => { x.SetFloat("_MetallicRemapMax", 1); x.SetFloat("_Metallic", 1); });
        var ra = Neu("rauch", "Haeuserkampf/Rauch"); ra.SetTexture("_Bild", Tex(T + "rauch.png", linear: true, klemmen: true)); var rh = Neu("rauch_hell", "Haeuserkampf/Rauch"); rh.SetTexture("_Bild", ra.GetTexture("_Bild")); rh.SetColor("_Farbe", new Color(.36f, .34f, .32f)); var fe = Neu("feuer", "Haeuserkampf/Feuer"); fe.SetTexture("_Bild", Tex(T + "feuer.png", linear: true, klemmen: true));
        AssetDatabase.SaveAssets();
    }
}
