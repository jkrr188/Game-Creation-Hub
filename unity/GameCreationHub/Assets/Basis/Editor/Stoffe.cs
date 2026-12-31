using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

/// Gemeinsamer Material-Baukasten für alle Spiele: Texturen einlesen, HDRP-Masken bauen, Lit/Schichten/Decal-Materialien.
/// Bib(gruppe, id) nimmt die Textur-Bibliothek des Hubs (assets/library), CC0(id) die Sätze im Ordner des Spiels.
public static class Stoffe
{
    public static string Aus = "Assets/Erzeugt", CC0Ordner = "";
    public static readonly Dictionary<string, Material> m = new();
    public static string Bibliothek => Path.GetFullPath(Path.Combine(Application.dataPath, "../../../assets/library"));
    public struct Satz { public Texture2D farbe, normal, maske; }
    public static readonly Dictionary<string, Satz> saetze = new();

    public static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
    /// Vor jedem Bau aufrufen: wohin Erzeugtes kommt und wo die CC0-Sätze des Spiels liegen
    public static void Neustart(string aus, string cc0) { Aus = aus; CC0Ordner = cc0; m.Clear(); saetze.Clear(); foreach (var o in new[] { "Texturen", "Materialien", "Netze" }) Directory.CreateDirectory($"{Aus}/{o}"); AssetDatabase.Refresh(); Glatt("fehlt", "#ff00ff", 0); }
    public static Material Hol(string n) { if (m.TryGetValue(n, out var x) && x) return x; Debug.LogError("STOFF Material fehlt: " + n); return m["fehlt"]; }
    public static bool Gibt(string n) => m.ContainsKey(n);

    public static Texture2D Tex(string pfad, bool normal = false, bool linear = false, bool klemmen = false, int max = 2048, bool strom = true)
    {
        if (AssetImporter.GetAtPath(pfad) is not TextureImporter i) { Debug.LogError("STOFF Textur fehlt: " + pfad); return null; }
        var typ = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; var wrap = klemmen ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        if (i.textureShape != TextureImporterShape.Texture2D || i.textureType != typ || i.sRGBTexture != !(linear || normal) || i.wrapMode != wrap || i.anisoLevel != 8 || i.maxTextureSize != max || i.streamingMipmaps != strom)
        {
            i.textureShape = TextureImporterShape.Texture2D; // manche neuen Bilder kamen als Würfelbild herein und blieben dann weiß
            i.textureType = typ; if (!normal) i.sRGBTexture = !linear; i.wrapMode = wrap; i.anisoLevel = 8; i.maxTextureSize = max; i.streamingMipmaps = strom; i.mipmapEnabled = true;
            i.textureCompression = TextureImporterCompression.CompressedHQ; i.alphaIsTransparency = false; i.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(pfad);
    }
    public static Color32[] Pixel(string datei, out int w, out int h) { var t = new Texture2D(2, 2); t.LoadImage(File.ReadAllBytes(datei)); w = t.width; h = t.height; var p = t.GetPixels32(); Object.DestroyImmediate(t); return p; }

    /// HDRP-Maske: R Metall, G Schatten, B frei, A Glätte
    public static Texture2D Maske(string id, string ziel, System.Func<(Color32[] p, int w, int h)> machen)
    {
        if (!File.Exists(ziel)) { var (p, w, h) = machen(); var t = new Texture2D(w, h, TextureFormat.RGBA32, false, true); t.SetPixels32(p); File.WriteAllBytes(ziel, t.EncodeToPNG()); Object.DestroyImmediate(t); AssetDatabase.ImportAsset(ziel); }
        return Tex(ziel, linear: true);
    }
    /// Satz aus CC0/<id>/ (Poly Haven, arm = Schatten, Rauheit, Metall)
    public static Satz CC0(string id)
    {
        if (saetze.TryGetValue(id, out var s)) return s; string o = $"{CC0Ordner}/{id}/{id}_";
        s.farbe = Tex(o + "farbe.jpg"); s.normal = Tex(o + "normal.jpg", normal: true);
        s.maske = Maske(id, $"{Aus}/Texturen/{id}_maske.png", () => { var p = Pixel(o + "arm.jpg", out int w, out int h); for (int i = 0; i < p.Length; i++) { var c = p[i]; p[i] = new Color32(c.b, c.r, 0, (byte)(255 - c.g)); } return (p, w, h); });
        return saetze[id] = s;
    }
    /// Bodensatz aus <ordner>/<id>/ mit color, normal_gl, rough, ao, displacement. Die Höhe kommt in den blauen Kanal, danach mischt das Gelände seine Schichten
    public static Satz Boden(string ordner, string id)
    {
        if (saetze.TryGetValue(id, out var s)) return s; string o = $"{ordner}/{id}/{id}_"; s.farbe = Tex(o + "color.jpg"); s.normal = Tex(o + "normal_gl.jpg", normal: true);
        // Die Maske liegt fertig im erzeugten Ordner. Ist das Höhenbild seitdem neu dazugekommen, muss sie neu gerechnet werden
        string fertig = $"{Aus}/Texturen/{id}_maske.png"; if (File.Exists(fertig) && File.GetLastWriteTimeUtc(o + "displacement.jpg") > File.GetLastWriteTimeUtc(fertig)) File.Delete(fertig);
        s.maske = Maske(id, fertig, () => { var r = Pixel(o + "rough.jpg", out int w, out int h); var a = Pixel(o + "ao.jpg", out _, out _); var d = Pixel(o + "displacement.jpg", out _, out _); if (a.Length != r.Length || d.Length != r.Length) Debug.LogError("STOFF Bilder verschieden groß: " + id); for (int i = 0; i < r.Length; i++) r[i] = new Color32(0, a[i % a.Length].r, d[i % d.Length].r, (byte)(255 - r[i].r)); return (r, w, h); });
        return saetze[id] = s;
    }
    /// Satz eines Modells: <pfad>_farbe_<g>.jpg|png, _nor_gl_<g>.jpg, _arm_<g>.jpg (Schatten, Rauheit, Metall). blatt = Farbe mit ausgeschnittenem Rand
    public static Satz Modell(string pfad, string g = "2k", bool blatt = false)
    {
        string id = Path.GetFileName(pfad); if (saetze.TryGetValue(id, out var s)) return s; string Bild(string n) => File.Exists($"{pfad}_{n}_{g}.jpg") ? $"{pfad}_{n}_{g}.jpg" : $"{pfad}_{n}_{g}.png"; string f = File.Exists(Bild("farbe")) ? Bild("farbe") : Bild("diff"), arm = Bild("arm");
        s.farbe = blatt ? TexBlatt(f) : Tex(f); s.normal = Tex(Bild("nor_gl"), normal: true); if (File.Exists(arm)) s.maske = Maske(id, $"{Aus}/Texturen/{id}_maske.png", () => { var p = Pixel(arm, out int w, out int h); for (int i = 0; i < p.Length; i++) { var c = p[i]; p[i] = new Color32(c.b, c.r, 0, (byte)(255 - c.g)); } return (p, w, h); });
        return saetze[id] = s;
    }
    public const float SCHNITT = .4f;
    /// Blattwerk: Deckung bleibt in den kleinen Mipmaps erhalten, sonst werden ferne Bäume löchrig
    public static Texture2D TexBlatt(string pfad)
    {
        var t = Tex(pfad); if (!t || AssetImporter.GetAtPath(pfad) is not TextureImporter i) return t; if (!i.mipMapsPreserveCoverage || !i.alphaIsTransparency || i.alphaTestReferenceValue != SCHNITT) { i.mipMapsPreserveCoverage = true; i.alphaTestReferenceValue = SCHNITT; i.alphaIsTransparency = true; i.SaveAndReimport(); } return AssetDatabase.LoadAssetAtPath<Texture2D>(pfad);
    }
    /// Ausgeschnitten und doppelseitig, beide Seiten mit derselben Normale (Gras, Farn, Zweige)
    public static Material Blatt(string n, Satz s, Color ton, float glatt = .35f, float nst = 1) => Lit(n, s, 1, ton, 0, glatt, nst, x => { x.SetFloat("_Metallic", 0); x.SetFloat("_AlphaCutoffEnable", 1); x.SetFloat("_AlphaCutoff", SCHNITT); x.SetFloat("_DoubleSidedEnable", 1); x.SetFloat("_DoubleSidedNormalMode", 2); });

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

    public static Material Neu(string n, string shader)
    {
        string p = $"{Aus}/Materialien/{n}.mat"; var x = AssetDatabase.LoadAssetAtPath<Material>(p); var s = Shader.Find(shader); if (!s) { Debug.LogError("STOFF Shader fehlt: " + shader); s = Shader.Find("HDRP/Lit"); }
        if (!x) { x = new Material(s); AssetDatabase.CreateAsset(x, p); } else { x.shader = s; x.CopyPropertiesFromMaterial(new Material(s)); }
        x.enableInstancing = true; return m[n] = x;
    }
    public static void Fertig(Material x) { HDMaterial.ValidateMaterial(x); EditorUtility.SetDirty(x); }

    /// Einfaches Lit-Material; kachel = Größe der Textur in Metern (UV0 ist in Metern)
    public static Material Lit(string n, Satz s, float kachel, Color? ton = null, float g0 = 0, float g1 = 1, float nst = 1, System.Action<Material> mehr = null)
    {
        var x = Neu(n, "HDRP/Lit"); x.SetColor("_BaseColor", ton ?? Color.white); x.SetFloat("_Smoothness", g1); x.SetFloat("_SmoothnessRemapMin", g0); x.SetFloat("_SmoothnessRemapMax", g1);
        if (s.farbe) x.SetTexture("_BaseColorMap", s.farbe); if (s.normal) { x.SetTexture("_NormalMap", s.normal); x.SetFloat("_NormalScale", nst); } if (s.maske) x.SetTexture("_MaskMap", s.maske);
        x.SetTextureScale("_BaseColorMap", Vector2.one / kachel); mehr?.Invoke(x); Fertig(x); return x;
    }
    public static Material Glatt(string n, string farbe, float glatt, float metall = 0, System.Action<Material> mehr = null) => Lit(n, default, 1, Hex(farbe), 0, glatt, 1, x => { x.SetFloat("_Metallic", metall); mehr?.Invoke(x); });

    public static void Schicht(Material x, int i, Satz s, float kachel, Color ton, float g0, float g1, float nst)
    {
        x.SetTexture("_BaseColorMap" + i, s.farbe); x.SetTexture("_NormalMap" + i, s.normal); x.SetTexture("_MaskMap" + i, s.maske); x.SetTextureScale("_BaseColorMap" + i, Vector2.one / kachel);
        x.SetColor("_BaseColor" + i, ton); x.SetFloat("_SmoothnessRemapMin" + i, g0); x.SetFloat("_SmoothnessRemapMax" + i, g1); x.SetFloat("_NormalScale" + i, nst); x.SetFloat("_UVBase" + i, 0);
    }
    public static Material Schichten(string n, Texture2D maske, params (Satz s, float kachel, Color ton, float g0, float g1, float nst)[] l)
    {
        var x = Neu(n, "HDRP/LayeredLit"); x.SetFloat("_LayerCount", l.Length); x.SetTexture("_LayerMaskMap", maske); x.SetFloat("_UVBlendMask", 1); x.SetColor("_UVMappingMaskBlendMask", new Color(0, 1, 0, 0)); x.SetColor("_UVMappingMaskEmissive", new Color(0, 1, 0, 0)); /* ohne das lässt HDRP UV1 weg (LayeredLitData.hlsl fragt die Maske nicht ab) */ x.SetFloat("_VertexColorMode", 1);
        for (int i = 0; i < l.Length; i++) Schicht(x, i, l[i].s, l[i].kachel, l[i].ton, l[i].g0, l[i].g1, l[i].nst); Fertig(x); return x;
    }
    public static void Durchsichtig(Material x, float a) { x.SetFloat("_SurfaceType", 1); x.SetFloat("_BlendMode", 0); x.SetFloat("_EnableFogOnTransparent", 1); var c = x.GetColor("_BaseColor"); c.a = a; x.SetColor("_BaseColor", c); x.SetFloat("_EnableBlendModePreserveSpecularLighting", 1); }
    public static void Leuchtet(Material x, Color c, float nits, Texture t = null) { x.SetFloat("_UseEmissiveIntensity", 0); x.SetColor("_EmissiveColor", c * nits); if (t) x.SetTexture("_EmissiveColorMap", t); }

    public static Material Decal(string n, Texture2D farbe, Texture2D normal, Color ton, float glatt = -1, float a = 1)
    {
        var x = Neu(n, "HDRP/Decal"); ton.a = a; x.SetColor("_BaseColor", ton); if (farbe) x.SetTexture("_BaseColorMap", farbe); if (normal) x.SetTexture("_NormalMap", normal); x.SetFloat("_DecalBlend", 1);
        x.SetFloat("_AffectNormal", normal ? 1 : 0); x.SetFloat("_AffectMetal", 0); x.SetFloat("_AffectSmoothness", glatt >= 0 ? 1 : 0); x.SetFloat("_AffectAO", 0); if (glatt >= 0) x.SetFloat("_Smoothness", glatt); Fertig(x); return x;
    }
}
