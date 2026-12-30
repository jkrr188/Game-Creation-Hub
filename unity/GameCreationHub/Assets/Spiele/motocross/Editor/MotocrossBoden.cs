using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Basis.Hub.Editor;

/// Die Fahrbahn als echtes Netz: Material aus vier Lagen (fester Lehm, lose Krume, feuchter Rillengrund, Schutt), das ferne Netz der ganzen
/// Strecke und der Vorrat, aus dem Laufzeit/BodenNetz.cs rund um die Kamera feine Stücke zeichnet. Woher die Rillen kommen, steht in Laufzeit/Relief.cs.
/// Außerdem: wie tief das Gelände unter der Bahn liegt und wie Erde und Gras am Rand ineinander übergehen
public static class MotocrossBoden
{
    /// Alles, was der Bau aus dem Repertoire braucht. Die Kennungen stehen ganz da, damit der Hub sie vor dem Bau lädt
    public static readonly string[] BRAUCHT = { "rep:schlamm_nass", "rep:erde_krume" };

    // ---- Zum Nachstellen ----
    /// Vorrat an nahen Netzen (je rund 0,35 MB Grafikspeicher)
    const int VORRAT = 160;
    /// Raster des fernen Netzes in Metern: Runde und Freeride-Park (dort zehnmal so viel Strecke)
    const float FERN_RUNDE = .25f, FERN_PARK = .5f;
    /// Ab so viel Höhenunterschied der Bilder deckt eine Lage die andere ganz (Zentimeter, klein = harte Kanten)
    const float UEBERGANG = .9f;
    /// Große Flecken, die jede Kachelung brechen (Meter)
    const float FLECKEN = 31;

    /// Zielfarbe jeder Lage (so sieht sie im Mittel aus, trocken gemessen) und Glätte je Strecke. glattFest = Obergrenze der Glätte im festen Lehm,
    /// nassAb = Glätte, die auch die rauste Stelle im Rillengrund noch hat, nassBis = Pfützenglanz
    struct Ton { public string fest, lose, nass, schutt; public float glattFest, nassAb, nassBis; }
    static Ton Farben(string id) => id switch
    {
        // Rote Grube: heller, trockener, eisenroter Lehm
        "grube" => new() { fest = "#9C6C52", lose = "#8E5E47", nass = "#643C2C", schutt = "#A08470", glattFest = .34f, nassAb = .12f, nassBis = .55f },
        // Waldkessel: fast schwarzer Humus, im Rillengrund steht das Wasser
        "wald" => new() { fest = "#54463A", lose = "#483B30", nass = "#2E251E", schutt = "#5C574E", glattFest = .55f, nassAb = .52f, nassBis = .96f },
        "freeride" => new() { fest = "#7D6550", lose = "#6F5843", nass = "#46372A", schutt = "#8A8172", glattFest = .38f, nassAb = .28f, nassBis = .78f },
        // Waldheide: warmer brauner Lehm, frisch gewässert
        _ => new() { fest = "#7A6049", lose = "#6E5541", nass = "#45352A", schutt = "#7C7264", glattFest = .40f, nassAb = .30f, nassBis = .76f },
    };
    // Mittlere Farbe der Bilder, linear gemessen. Zielfarbe geteilt durch Mittel = Faktor für den Shader
    static readonly Vector3 M_FEST = new(.097f, .051f, .021f), M_LOSE = new(.175f, .105f, .049f), M_NASS = new(.090f, .070f, .046f), M_SCHUTT = new(.173f, .149f, .107f);
    static Color Faktor(string ziel, Vector3 mittel) { var z = Stoffe.Hex(ziel).linear; return new(z.r / mittel.x, z.g / mittel.y, z.b / mittel.z); }
    /// Faktor der losen und der nassen Erde für das Gelände daneben: dieselbe Farbe wie das Netz, dann sieht man keine Naht.
    /// Achtung: Das Gelände rechnet mit dem Faktor, wie er ist. Materialfarben wandelt Unity vorher um, deshalb steht in Stoff() überall .gamma
    public static Color Lose(string id) => Faktor(Farben(id).lose, M_LOSE);
    public static Color Nass(string id) => Faktor(Farben(id).nass, M_NASS);

    // ---------- Material ----------
    static Texture2D Hoehe(string id) => Stoffe.Tex($"{MotocrossBau.Spiel}/Material/Boden/{id}/{id}_displacement.jpg", linear: true);
    static Texture2D RepHoehe(string rep)
    {
        string id = RepertoireKatalog.Kennung(rep), q = $"{RepertoireKatalog.Ordner(rep)}/{id}_disp.jpg", z = $"{MotocrossBau.Aus}/Texturen/rep_{id}_hoehe.jpg";
        if (!File.Exists(z)) { File.Copy(q, z); AssetDatabase.ImportAsset(z); }
        return Stoffe.Tex(z, linear: true, max: 1024);
    }
    static Material Stoff(string id)
    {
        var f = Farben(id); var fest = MotocrossNatur.Boden("lehm_fest"); var lose = MotocrossNatur.Boden("lehm_locker"); var nass = MotocrossOrt.Satz("rep:schlamm_nass"); var schutt = MotocrossNatur.Boden("schotter");
        // Eckenfarbe mal Flecken entscheidet, welche Lage liegt (R lose, G nass, B Schutt, A fest). Die Höhe der Bilder schärft den Übergang:
        // Krümel stehen aus dem Schlamm heraus, statt durchzuscheinen
        var x = Stoffe.Schichten("fahrbahn", Flecken(), (fest, 2.6f, Faktor(f.fest, M_FEST).gamma, 0, f.glattFest, 1.2f), (lose, 1.7f, Faktor(f.lose, M_LOSE).gamma, 0, .30f, 1.25f), (nass, 1.7f, Faktor(f.nass, M_NASS).gamma, f.nassAb, f.nassBis, 1.1f), (schutt, 1.5f, Faktor(f.schutt, M_SCHUTT).gamma, 0, .42f, 1.2f));
        x.SetFloat("_UVBlendMask", 0); x.SetColor("_UVMappingMaskBlendMask", new Color(1, 0, 0, 0)); x.SetColor("_UVMappingMaskEmissive", new Color(1, 0, 0, 0)); x.SetTextureScale("_LayerMaskMap", Vector2.one / FLECKEN);
        x.SetFloat("_UseHeightBasedBlend", 1); x.SetFloat("_HeightTransition", UEBERGANG * .01f);
        var hoch = new[] { Hoehe("lehm_fest"), Hoehe("lehm_locker"), RepHoehe("rep:schlamm_nass"), Hoehe("schotter") }; float[] cm = { 1.4f, 3, 1.8f, 3.6f };
        var krume = Stoffe.Tex($"{RepertoireKatalog.Ordner("rep:erde_krume")}/erde_krume_detail.png", linear: true, max: 1024);
        for (int i = 0; i < 4; i++)
        {
            x.SetTexture("_HeightMap" + i, hoch[i]); x.SetFloat("_HeightMapParametrization" + i, 1); // 1 = Spanne in cm um einen Mittelwert
            x.SetFloat("_HeightTessAmplitude" + i, cm[i]); x.SetFloat("_HeightTessCenter" + i, .5f); x.SetFloat("_HeightOffset" + i, 0);
            x.SetFloat("_Metallic" + i, 0); x.SetFloat("_MetallicRemapMin" + i, 0); x.SetFloat("_MetallicRemapMax" + i, 0);
            x.SetFloat("_AORemapMin" + i, 0); x.SetFloat("_AORemapMax" + i, 1);
            if (i > 1) continue; // feine Krümel nur, wo die Erde trocken ist: im Schlamm und auf Steinen wären sie falsch
            x.SetTexture("_DetailMap" + i, krume); x.SetFloat("_LinkDetailsWithBase" + i, 0); x.SetFloat("_UVDetail" + i, 0); x.SetTextureScale("_DetailMap" + i, Vector2.one / .43f);
            x.SetFloat("_DetailAlbedoScale" + i, i == 0 ? .7f : .9f); x.SetFloat("_DetailNormalScale" + i, i == 0 ? .55f : .7f); x.SetFloat("_DetailSmoothnessScale" + i, .5f);
        }
        Stoffe.Fertig(x); return x;
    }
    /// Vier unabhängige weiche Rauschbilder, nahtlos: Wo sie dunkel sind, tritt die Lage zurück
    static Texture2D Flecken()
    {
        const int G = 512; string z = MotocrossBau.Aus + "/Texturen/fahrbahn_flecken.png"; var p = new Color[G * G]; float[] tief = { .55f, .60f, .75f, 0 };
        Parallel.For(0, G, y => { for (int x = 0; x < G; x++)
        {
            var c = Color.white;
            for (int k = 0; k < 3; k++)
            {
                float v = 0, g = .5f; for (int o = 0; o < 5; o++, g *= .55f) { int raster = 5 << o; v += (Nahtlos(x * raster / (float)G, y * raster / (float)G, raster, 90 + k * 7 + o) - .5f) * g; }
                c[k] = 1 - tief[k] * Mathf.Clamp01(.5f - v * 1.7f);
            }
            p[y * G + x] = c;
        } });
        var t = new Texture2D(G, G, TextureFormat.RGBA32, false, true); t.SetPixels(p); File.WriteAllBytes(z, t.EncodeToPNG()); Object.DestroyImmediate(t); AssetDatabase.ImportAsset(z); return Stoffe.Tex(z, linear: true, strom: false);
    }
    static float Nahtlos(float x, float y, int raster, int saat)
    {
        int i = (int)x, j = (int)y; float a = x - i, b = y - j; a = a * a * (3 - 2 * a); b = b * b * (3 - 2 * b); float Z(int u, int v) => Bewuchs.Rausch(u % raster * 1.37f + .41f, v % raster * 1.61f + .27f, saat);
        return Mathf.Lerp(Mathf.Lerp(Z(i, j), Z(i + 1, j), a), Mathf.Lerp(Z(i, j + 1), Z(i + 1, j + 1), a), b);
    }

    // ---------- Netz ----------
    public static BodenNetz Baue(Transform w, Strecke T)
    {
        var uhr = System.Diagnostics.Stopwatch.StartNew(); var stoff = Stoff(T.id); var e = MotocrossBau.Leer("Fahrbahn", w); var netz = e.gameObject.AddComponent<BodenNetz>(); var relief = new Relief(T);
        // Ferne Stücke von 32 m, in Kernen gerechnet und danach der Reihe nach angelegt
        const int F = BodenNetz.FERN; int x0 = Mathf.FloorToInt(T.x0 / F), z0 = Mathf.FloorToInt(T.z0 / F), n = Mathf.CeilToInt(T.weit / F) + 1; var orte = new List<Vector2Int>();
        for (int j = z0; j < z0 + n; j++) for (int i = x0; i < x0 + n; i++) if (Enumerable.Range(0, 4).Any(k => relief.plan.Beruehrt(i * 2 + (k & 1), j * 2 + (k >> 1)))) orte.Add(new(i, j));
        var fertig = new Bodenkachel[orte.Count]; int zellen = Mathf.RoundToInt(F / (T.frei ? FERN_PARK : FERN_RUNDE));
        Parallel.For(0, orte.Count, new ParallelOptions { MaxDegreeOfParallelism = 6 }, k => { var b = new Bodenkachel(zellen, false); b.Rechne(relief, orte[k].x * F, orte[k].y * F, F, 0); fertig[k] = b; });
        var fern = new List<MeshRenderer>(); var fernOrt = new List<Vector2Int>(); long dreiecke = 0; var weite = MotocrossBau.Leer("Fern", e);
        for (int k = 0; k < orte.Count; k++)
        {
            var b = fertig[k]; fertig[k] = null; if (b.zahlI == 0) continue; var m = new Mesh { name = $"Fahrbahn {orte[k].x} {orte[k].y}" };
            m.SetVertexBufferParams(b.zahlE, BodenNetz.FORMAT); m.SetVertexBufferData(b.ecken, 0, 0, b.zahlE); m.SetIndexBufferParams(b.zahlI, IndexFormat.UInt16); m.SetIndexBufferData(b.index, 0, 0, b.zahlI); m.subMeshCount = 1; m.SetSubMesh(0, new SubMeshDescriptor(0, b.zahlI)); m.RecalculateBounds();
            m.RecalculateUVDistributionMetrics(); try { MeshUtility.Optimize(m); MeshLodUtility.GenerateMeshLods(m, 4); } catch (System.Exception x) { Debug.LogWarning("BODEN Detailstufen: " + x.Message); }
            var r = MotocrossBau.Ding(m.name, weite, MotocrossBau.Lege(m), new[] { "fahrbahn" }, new(orte[k].x * F, 0, orte[k].y * F)).GetComponent<MeshRenderer>(); Ruhig(r); fern.Add(r); fernOrt.Add(orte[k]); dreiecke += b.zahlI / 3;
        }
        // Vorrat für die Nähe. Diese Netze ändern sich laufend: Der GPU-Zeichner müsste sie jedes Mal neu einlesen, deshalb bleiben sie draußen
        var vorrat = new MeshRenderer[VORRAT]; var nah = MotocrossBau.Leer("Nah", e); var ohneGpu = System.Type.GetType("UnityEngine.Rendering.DisallowGPUDrivenRendering, Unity.RenderPipelines.GPUDriven.Runtime");
        if (ohneGpu == null) Debug.LogWarning("BODEN DisallowGPUDrivenRendering nicht gefunden: Die nahen Stücke laufen über den GPU-Zeichner");
        for (int i = 0; i < VORRAT; i++)
        {
            var o = new GameObject("Stück " + i); o.transform.SetParent(nah, false); o.AddComponent<MeshFilter>(); var r = vorrat[i] = o.AddComponent<MeshRenderer>(); r.sharedMaterial = stoff; r.enabled = false; Ruhig(r); if (ohneGpu != null) o.AddComponent(ohneGpu);
        }
        netz.fern = fern.ToArray(); netz.fernOrt = fernOrt.ToArray(); netz.vorrat = vorrat;
        netz.scharf = stoff.GetTexturePropertyNames().Select(p => stoff.GetTexture(p)).OfType<Texture2D>().Distinct().ToArray();
        Debug.Log($"BODEN {T.id}: {fern.Count} ferne Stücke, {dreiecke / 1000} Tausend Dreiecke in voller Feinheit, {netz.scharf.Length} Bilder, {uhr.Elapsed.TotalSeconds:0.0} s"); return netz;
    }
    static void Ruhig(MeshRenderer r) { r.shadowCastingMode = ShadowCastingMode.On; r.motionVectorGenerationMode = MotionVectorGenerationMode.Camera; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes; }

    // ---------- Gelände unter und neben der Bahn ----------
    /// Sichtbare Höhe des Geländes: Unter der Bahn liegt es tiefer, damit es in keiner Detailstufe durch das Netz stößt. T.H und T.F bleiben, wie sie sind
    public static float Gelaende(Strecke T, int zelle, float hoehe) { float m = T.lat[zelle] - T.W; return m > 3 ? hoehe : hoehe - Bodenkachel.Senkung(m, Bodenkachel.Enge(T, T.nah[zelle])); }

    static float Rausch(float x, float z) => Bewuchs.Rausch(x, z, 1);
    static float Weich(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
    /// Erde neben der Bahn, 0…1: geschlossen bis zum Wall, dahinter Zungen und Spritzer, die in Kurven weiter ins Gras reichen
    public static float Spritzer(Strecke T, float x, float z, int zelle)
    {
        float m = T.lat[zelle] - T.W; int n = T.nah[zelle]; if (n < 0 || m > 9) return 0; float enge = Bodenkachel.Enge(T, n); var p = T.pts[n]; m /= enge;
        float quer = (x - p.x) * Mathf.Cos(p.yaw) - (z - p.z) * Mathf.Sin(p.yaw), wurf = Mathf.Clamp01(-Mathf.Sign(quer) * p.k * 22); // außen in der Kurve fliegt der Dreck
        float grob = Rausch(x * .33f + 7, z * .33f), fein = Rausch(x * 1.05f, z * 1.05f + 3), rand = 1 - Weich(1.9f, 3.1f + 1.4f * wurf, m + (grob - .5f) * 2.4f);
        float flecken = Weich(.60f, .74f, .55f * fein + .45f * grob + .22f * wurf) * (1 - Weich(3, 6.5f + 2 * wurf, m)) * .85f; return Mathf.Max(rand, flecken);
    }
    /// Platt gefahrenes, staubiges Gras: ein Streifen neben der Bahn, dazu große trockene Flecken im Gelände, sonst sähe die Wiese aus wie ein Golfplatz
    public static float Platt(Strecke T, float x, float z, int zelle, float fein)
    {
        float m = T.lat[zelle] - T.W, neben = T.nah[zelle] < 0 ? 0 : .62f * (1 - Weich(2.5f, 6.5f, m + (Rausch(x * .19f, z * .19f + 5) - .5f) * 4));
        float gross = .55f * Mathf.Clamp01((Rausch(x * .021f + 30, z * .021f) * .65f + Rausch(x * .083f, z * .083f + 9) * .35f - .52f) * 6 + (fein - .5f) * 1.2f); return Mathf.Max(neben * (.6f + .8f * fein), gross);
    }
}
