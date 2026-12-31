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
    const float UEBERGANG = 1.6f;
    /// Große Flecken, die jede Kachelung brechen (Meter)
    const float FLECKEN = 31;

    /// Zielfarbe jeder Lage (so sieht sie im Mittel aus, trocken gemessen) und Glätte je Strecke. glattFest = Obergrenze der Glätte im festen Lehm,
    /// glattLose = dasselbe für die Krume, nassAb = Glätte, die auch die rauste Stelle im Rillengrund noch hat, nassBis = Glanz der glattesten (Wasser spiegelt nur in Pfuetzen.cs)
    struct Ton { public string fest, lose, nass, schutt; public float glattFest, glattLose, nassAb, nassBis; }
    static Ton Farben(string id) => id switch
    {
        // Rote Grube: heller, trockener, eisenroter Lehm
        "grube" => new() { fest = "#9C6C52", lose = "#875A45", nass = "#643C2C", schutt = "#A08470", glattFest = .30f, glattLose = .28f, nassAb = .04f, nassBis = .42f },
        // Waldkessel: dunkler, satt brauner Waldboden. Er liegt fast nur im Schatten, dort färbt ihn der Himmel blau: deshalb wärmer und matter, als er in der Sonne sein müsste
        "wald" => new() { fest = "#624A36", lose = "#503A29", nass = "#372719", schutt = "#62523F", glattFest = .27f, glattLose = .19f, nassAb = .04f, nassBis = .40f },
        "freeride" => new() { fest = "#77624B", lose = "#614D3A", nass = "#523E2B", schutt = "#867864", glattFest = .26f, glattLose = .24f, nassAb = .03f, nassBis = .36f },
        // Waldheide: warmer brauner Lehm, frisch gewässert
        _ => new() { fest = "#7C634B", lose = "#67503B", nass = "#46352A", schutt = "#7C7264", glattFest = .34f, glattLose = .28f, nassAb = .06f, nassBis = .54f },
    };
    /// So weit nähert sich jeder Bildpunkt des Schlamms seinem mittleren Braun: Die grauen Stellen spiegelten den Himmel und wirkten violett
    public const float SCHLAMM = .75f;
    /// Nadeln auf der Bahn im Wald des Parks, dieselbe Farbe wie auf dem Gelände daneben
    const string NADELN = "#6E5439";
    // Mittlere Farbe der Bilder, linear gemessen. Zielfarbe geteilt durch Mittel = Faktor für den Shader
    static readonly Vector3 M_FEST = new(.097f, .051f, .021f), M_LOSE = new(.175f, .105f, .049f), M_NASS = new(.090f, .070f, .046f), M_SCHUTT = new(.173f, .149f, .107f), M_NADEL = new(.347f, .226f, .140f);
    static Color Faktor(string ziel, Vector3 mittel) { var z = Stoffe.Hex(ziel).linear; return new(z.r / mittel.x, z.g / mittel.y, z.b / mittel.z); }
    /// Faktor der losen und der nassen Erde für das Gelände daneben: dieselbe Farbe wie das Netz, dann sieht man keine Naht.
    /// Achtung: Das Gelände rechnet mit dem Faktor, wie er ist. Materialfarben wandelt Unity vorher um, deshalb steht in Stoff() überall .gamma
    public static Color Lose(string id) => Faktor(Farben(id).lose, M_LOSE);
    public static Color Nass(string id) => Faktor(Farben(id).nass, M_NASS);

    // ---------- Material ----------
    static Texture2D Hoehe(string id) => Stoffe.Tex($"{MotocrossBau.Spiel}/Material/Boden/{id}/{id}_displacement.jpg", linear: true);
    static Texture2D RepHoehe(string rep)
    {
        string id = RepertoireKatalog.Kennung(rep), q = $"{RepertoireKatalog.Ordner(rep)}/{id}_disp.jpg", z = $"{MotocrossBau.Aus}/Texturen/rep_{id}_eben_hoehe.jpg";
        if (!File.Exists(z)) { var p = Stoffe.Pixel(q, out int w, out int h); BodenBild.Kleiner(ref p, ref w, ref h, 1024); BodenBild.Hoehe(p, w, h); BodenBild.Schreibe(z, p, w, h, true); }
        return Stoffe.Tex(z, linear: true, max: 1024);
    }
    /// Verschiebung der Höhe einer Geländelage (Blau der Maske), damit alle im Mittel gleich hoch liegen. Aus der Ferne zeigt jedes Bild nur noch sein Mittel:
    /// Liegt eine Lage dort höher als die andere, gewinnt sie überall und ihr Umriss wird hart
    public static float Mittig(Texture2D maske)
    {
        if (!maske) return 0; var p = Stoffe.Pixel(AssetDatabase.GetAssetPath(maske), out _, out _); double s = 0; int n = 0;
        for (int i = 0; i < p.Length; i += 7, n++) s += p[i].b; return .5f - (float)(s / n / 255);
    }
    /// nadeln = Fahrbahn unter Bäumen im Park: Die vierte Lage ist dort Nadelstreu statt Schutt
    static Material Stoff(string id, bool nadeln = false)
    {
        bool wald = id == "wald"; // im Wald ist auch die lose Erde Schlamm. Der Lehm mit den vielen Steinchen sah dort aus wie Schotter
        var f = Farben(id); var fest = MotocrossNatur.Boden("lehm_fest"); var lose = MotocrossNatur.Boden("lehm_locker"); var nass = MotocrossOrt.Satz("rep:schlamm_nass", true, SCHLAMM); var schutt = MotocrossNatur.Boden(nadeln ? "waldboden_nadeln" : "schotter");
        // Der feste Lehm hat eine sehr körnige Normale: In tiefer Sonne sah er aus wie Sandpapier, deshalb nur .35
        // Eckenfarbe mal Flecken entscheidet, welche Lage liegt (R lose, G nass, B Schutt, A fest). Die Höhe der Bilder schärft den Übergang:
        // Krümel stehen aus dem Schlamm heraus, statt durchzuscheinen
        var x = Stoffe.Schichten(nadeln ? "fahrbahn_nadeln" : "fahrbahn", Flecken(), (fest, 2.6f, Faktor(f.fest, M_FEST).gamma, 0, f.glattFest, .35f), wald ? (nass, 2.3f, Faktor(f.lose, M_NASS).gamma, 0, f.glattLose, 1.2f) : (lose, 1.7f, Faktor(f.lose, M_LOSE).gamma, 0, f.glattLose, 1.25f), (nass, 1.7f, Faktor(f.nass, M_NASS).gamma, f.nassAb, f.nassBis, 1.1f), nadeln ? (schutt, 2.4f, Faktor(NADELN, M_NADEL).gamma, 0, .25f, 1.2f) : (schutt, 1.5f, Faktor(f.schutt, M_SCHUTT).gamma, 0, .42f, 1.2f));
        x.SetFloat("_UVBlendMask", 0); x.SetColor("_UVMappingMaskBlendMask", new Color(1, 0, 0, 0)); x.SetColor("_UVMappingMaskEmissive", new Color(1, 0, 0, 0)); x.SetTextureScale("_LayerMaskMap", Vector2.one / FLECKEN);
        x.SetFloat("_UseHeightBasedBlend", 1); x.SetFloat("_HeightTransition", UEBERGANG * .01f);
        var hoch = new[] { Hoehe("lehm_fest"), wald ? RepHoehe("rep:schlamm_nass") : Hoehe("lehm_locker"), RepHoehe("rep:schlamm_nass"), Hoehe(nadeln ? "waldboden_nadeln" : "schotter") }; float[] cm = { 1.4f, 3, 1.8f, nadeln ? 2.4f : 3.6f };
        var krume = Stoffe.Tex($"{RepertoireKatalog.Ordner("rep:erde_krume")}/erde_krume_detail.png", linear: true, max: 1024);
        for (int i = 0; i < 4; i++)
        {
            x.SetTexture("_HeightMap" + i, hoch[i]); x.SetFloat("_HeightMapParametrization" + i, 1); // 1 = Spanne in cm um einen Mittelwert
            x.SetFloat("_HeightTessAmplitude" + i, cm[i]); x.SetFloat("_HeightTessCenter" + i, nadeln && i == 3 ? .27f : .5f); x.SetFloat("_HeightOffset" + i, 0);
            x.SetFloat("_Metallic" + i, 0); x.SetFloat("_MetallicRemapMin" + i, 0); x.SetFloat("_MetallicRemapMax" + i, 0);
            x.SetFloat("_AORemapMin" + i, i == 0 ? .5f : 0); x.SetFloat("_AORemapMax" + i, 1);
            if (i > 2) continue; // auf Steinen wären Krümel falsch
            // Fester Lehm: Reifenabdrücke entlang der Fahrbahn (zweite UV). Lose Erde: Krümel. Rillengrund: Krümel, die den Glanz brechen
            bool spur = i == 0; x.SetTexture("_DetailMap" + i, spur ? Abdruck() : krume); x.SetFloat("_LinkDetailsWithBase" + i, 0); x.SetFloat("_UVDetail" + i, spur ? 1 : 0); x.SetColor("_UVDetailsMappingMask" + i, spur ? new Color(0, 1, 0, 0) : new Color(1, 0, 0, 0));
            x.SetTextureScale("_DetailMap" + i, Vector2.one * (spur ? Bodenkachel.SPUR / ABDRUCK : 1 / .43f));
            x.SetFloat("_DetailAlbedoScale" + i, i == 0 ? 1.4f : .9f); x.SetFloat("_DetailNormalScale" + i, i == 0 ? 1.5f : i == 1 ? .7f : .6f); x.SetFloat("_DetailSmoothnessScale" + i, i == 2 ? 1.6f : .6f);
        }
        Stoffe.Fertig(x); return x;
    }
    /// Reifenabdrücke als Detailbild (R Helligkeit, G/A Normale, B Glätte; Mitte .5 = nichts): sieben Spuren mit Stollen, die sich schlängeln und verlaufen.
    /// Erste Achse quer zur Bahn, zweite entlang. Wiederholt sich alle ABDRUCK Meter, die Flecken der Lagen darüber brechen das auf
    const float ABDRUCK = 4;
    static Texture2D Abdruck()
    {
        const int G = 1024; string z = MotocrossBau.Aus + "/Texturen/fahrbahn_abdruck.png"; var h = new float[G * G]; var p = new Color[G * G]; const float M = ABDRUCK / G, W = 2 * Mathf.PI / ABDRUCK;
        Parallel.For(0, G, y =>
        {
            float s = y * M;
            for (int k = 0; k < 7; k++)
            {
                float mitte = (k + .5f) * ABDRUCK / 7 + .08f * Mathf.Sin(W * s + k * 2.4f) + .015f * Mathf.Sin(3 * W * s + k * 4.1f), da = Mathf.Clamp01(.5f + 1.1f * Mathf.Sin(W * s * (1 + k % 2) + k * 1.9f)) * (k % 3 == 0 ? 1 : .7f), breit = k % 2 == 0 ? .060f : .045f;
                for (int d = -20; d <= 20; d++)
                {
                    int x = ((int)(mitte / M) + d + G) % G; float q = d * M; if (Mathf.Abs(q) > breit) continue;
                    // Stollenreihen alle 5 cm: abwechselnd zwei innen, zwei außen
                    float reihe = s / .05f; int nr = Mathf.FloorToInt(reihe); float laengs = Mathf.Abs(reihe - nr - .5f) * 2, u = Mathf.Abs(q) / breit, ort = nr % 2 == 0 ? .30f : .74f, stolle = (1 - Weich(.55f, .80f, laengs)) * (1 - Weich(.18f, .27f, Mathf.Abs(u - ort)));
                    h[y * G + x] = Mathf.Min(h[y * G + x], -da * (.35f * (1 - Weich(.7f, 1, u)) + .65f * stolle));
                }
            }
        });
        Parallel.For(0, G, y => { for (int x = 0; x < G; x++)
        {
            float H(int a, int b) => h[(b + G) % G * G + (a + G) % G]; float v = h[y * G + x], nx = (H(x - 1, y) - H(x + 1, y)) * 1.1f, ny = (H(x, y - 1) - H(x, y + 1)) * 1.1f, l = 1 / Mathf.Sqrt(nx * nx + ny * ny + 1), korn = (Bewuchs.Rausch(x * .31f, y * .31f, 5) - .5f) * .10f;
            p[y * G + x] = new Color(.5f + .34f * v + korn, .5f + .5f * ny * l, .5f - .22f * v + korn, .5f + .5f * nx * l);
        } });
        var t = new Texture2D(G, G, TextureFormat.RGBA32, false, true); t.SetPixels(p); File.WriteAllBytes(z, t.EncodeToPNG()); Object.DestroyImmediate(t); AssetDatabase.ImportAsset(z); return Stoffe.Tex(z, linear: true, max: 1024);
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
        var uhr = System.Diagnostics.Stopwatch.StartNew(); var stoff = Stoff(T.id); var nadel = T.frei ? Stoff(T.id, true) : null; var e = MotocrossBau.Leer("Fahrbahn", w); var netz = e.gameObject.AddComponent<BodenNetz>(); var relief = new Relief(T);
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
            var r = MotocrossBau.Ding(m.name, weite, MotocrossBau.Lege(m), new[] { nadel && relief.plan.Waldfeld(orte[k].x, orte[k].y) ? "fahrbahn_nadeln" : "fahrbahn" }, new(orte[k].x * F, 0, orte[k].y * F)).GetComponent<MeshRenderer>(); Ruhig(r, ShadowCastingMode.Off); fern.Add(r); fernOrt.Add(orte[k]); dreiecke += b.zahlI / 3;
        }
        // Vorrat für die Nähe. Diese Netze ändern sich laufend: Der GPU-Zeichner müsste sie jedes Mal neu einlesen, deshalb bleiben sie draußen
        var vorrat = new MeshRenderer[VORRAT]; var nah = MotocrossBau.Leer("Nah", e); var ohneGpu = System.Type.GetType("UnityEngine.Rendering.DisallowGPUDrivenRendering, Unity.RenderPipelines.GPUDriven.Runtime");
        if (ohneGpu == null) Debug.LogWarning("BODEN DisallowGPUDrivenRendering nicht gefunden: Die nahen Stücke laufen über den GPU-Zeichner");
        // Schatten wirft ein eigenes grobes Netz: einfachstes Material, nur Orte (Bodenkachel.Wirf). Ab 80 m wirft das Gelände darunter, das jeden Sprung auch hat
        var schwarz = Stoffe.Neu("fahrbahn_schatten", "HDRP/Unlit"); Stoffe.Fertig(schwarz);
        for (int i = 0; i < VORRAT; i++)
        {
            var o = new GameObject("Stück " + i); o.transform.SetParent(nah, false); o.AddComponent<MeshFilter>(); var r = vorrat[i] = o.AddComponent<MeshRenderer>(); r.sharedMaterial = stoff; r.enabled = false; Ruhig(r, ShadowCastingMode.Off); if (ohneGpu != null) o.AddComponent(ohneGpu);
            var k = new GameObject("Schatten"); k.transform.SetParent(o.transform, false); k.AddComponent<MeshFilter>(); var wurf = k.AddComponent<MeshRenderer>(); wurf.sharedMaterial = schwarz; wurf.forceRenderingOff = true; Ruhig(wurf, ShadowCastingMode.ShadowsOnly); if (ohneGpu != null) k.AddComponent(ohneGpu);
        }
        netz.fern = fern.ToArray(); netz.fernOrt = fernOrt.ToArray(); netz.vorrat = vorrat; netz.stoff = stoff; netz.waldstoff = nadel;
        netz.scharf = new[] { stoff, nadel }.Where(m => m).SelectMany(m => m.GetTexturePropertyNames().Select(p => m.GetTexture(p))).OfType<Texture2D>().Distinct().ToArray();
        Debug.Log($"BODEN {T.id}: {fern.Count} ferne Stücke, {dreiecke / 1000} Tausend Dreiecke in voller Feinheit, {netz.scharf.Length} Bilder, {uhr.Elapsed.TotalSeconds:0.0} s"); return netz;
    }
    static void Ruhig(MeshRenderer r, ShadowCastingMode schatten) { r.shadowCastingMode = schatten; r.motionVectorGenerationMode = MotionVectorGenerationMode.Camera; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes; }

    // ---------- Gelände unter und neben der Bahn ----------
    /// Sichtbare Höhe des Geländes: Unter der Bahn liegt es tiefer, damit es in keiner Detailstufe durch das Netz stößt. T.H und T.F bleiben, wie sie sind
    public static float Gelaende(Strecke T, int zelle, float hoehe) { float m = T.lat[zelle] - T.W; return m > 3 ? hoehe : hoehe - Bodenkachel.Senkung(m, Bodenkachel.Enge(T, T.nah[zelle])); }

    static float Rausch(float x, float z) => Bewuchs.Rausch(x, z, 1);
    /// Unter Bäumen decken Nadeln den Auswurf neben der Bahn fleckig wieder zu, 0…1. Direkt an der Spur bleibt die Erde offen
    public static float Verweht(Strecke T, int zelle, float nadel, float grob, float fein) => nadel * Weich(.1f, 1.5f, T.lat[zelle] - T.W + (grob - .5f) * 1.6f) * Weich(.30f, .62f, .5f * grob + .5f * fein + .15f * nadel);
    static float Weich(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
    /// Im Park wächst das Gras bis dicht an die Spur: So viele Meter endet die Erde früher als auf einer Rennstrecke
    const float PARK_SCHMAL = 1.1f;
    /// Erde neben der Bahn, 0…1: geschlossen bis zum Wall, dahinter Buchten, Zungen und Spritzer, die in Kurven weiter ins Gras reichen, und einzelne Reifenspuren
    public static float Spritzer(Strecke T, float x, float z, int zelle)
    {
        float m = T.lat[zelle] - T.W; int n = T.nah[zelle]; if (n < 0 || m > 9) return 0; float enge = Bodenkachel.Enge(T, n); var p = T.pts[n]; m /= enge; if (T.frei) m += PARK_SCHMAL;
        float quer = (x - p.x) * Mathf.Cos(p.yaw) - (z - p.z) * Mathf.Sin(p.yaw), wurf = Mathf.Clamp01(-Mathf.Sign(quer) * p.k * 22); // außen in der Kurve fliegt der Dreck
        // Der Rand springt in drei Größen: lange Buchten, Zungen, Krümel. So liest er sich auch aus der Höhe nicht als Linie
        float bucht = Rausch(x * .085f + 3, z * .085f), grob = Rausch(x * .33f + 7, z * .33f), fein = Rausch(x * 1.05f, z * 1.05f + 3);
        float rand = 1 - Weich(1.6f, 3.4f + 1.4f * wurf, m + (bucht - .5f) * 3.2f + (grob - .5f) * 2.2f + (fein - .5f) * 1.3f);
        float flecken = Weich(.58f, .74f, .55f * fein + .45f * grob + .22f * wurf) * (1 - Weich(3, 7 + 2 * wurf, m)) * .85f;
        // Einzelne Reifenspuren neben der Bahn: Wer rausfährt, fährt ein Stück daneben weiter und kommt wieder herein
        float s = n * Strecke.DS, seite = quer < 0 ? 40 : 0, weg = 2.2f + 4.6f * (Rausch(s * .022f, seite + 5) - .15f), da = Weich(.46f, .60f, Rausch(s * .016f, seite + 17)) * (.55f + .45f * fein), ab = Mathf.Abs(m - weg);
        float spur = da * Mathf.Max(1 - Weich(.15f, .60f, ab), .75f * (1 - Weich(.15f, .55f, Mathf.Abs(ab - 1.15f))));
        return Mathf.Max(Mathf.Max(rand, flecken), spur * .8f);
    }
    /// Platt gefahrenes, staubiges Gras: ein Streifen neben der Bahn, dazu große trockene Flecken im Gelände, sonst sähe die Wiese aus wie ein Golfplatz
    public static float Platt(Strecke T, float x, float z, int zelle, float fein)
    {
        float m = T.lat[zelle] - T.W, neben = T.nah[zelle] < 0 ? 0 : .62f * (1 - Weich(2.5f, 6.5f, m + (Rausch(x * .19f, z * .19f + 5) - .5f) * 4));
        float gross = .55f * Mathf.Clamp01((Rausch(x * .021f + 30, z * .021f) * .65f + Rausch(x * .083f, z * .083f + 9) * .35f - .52f) * 6 + (fein - .5f) * 1.2f); return Mathf.Max(neben * (.6f + .8f * fein), gross);
    }
}
