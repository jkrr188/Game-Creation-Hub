using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using Basis.Hub.Editor;

/// Aussehen des Freeride-Parks: Farben, Licht, Boden, Bergwald, Spuren, Pfosten, Fahnen und Holzschilder. Wo die Linien laufen, steht in
/// Laufzeit/StreckePark.cs, was wächst, in Laufzeit/Bewuchs.cs. MotocrossOrt verteilt die Aufrufe
public static partial class MotocrossPark
{
    /// Alles, was der Bau aus dem Repertoire braucht. Die Kennungen stehen ganz da, damit der Hub sie vor dem Bau lädt
    public static readonly string[] BRAUCHT = { "rep:mittag_wolken","rep:fichte_gross", "rep:kiefer_gross", "rep:fichte_mittel", "rep:fichte_jung", "rep:laubbaum_schlank", "rep:laubbaum_gross", "rep:busch_laub", "rep:busch_dunkel", "rep:bretter_verwittert", "rep:farn", "rep:brennnessel", "rep:aeste_boden", "rep:totholz", "rep:baumstumpf" };

    public static readonly Color ERDE = new(.84f, .72f, .59f), BROCKEN = new(.68f, .57f, .47f), STAUB = new(.47f, .38f, .29f);
    public const float GLANZ = .55f;

    /// Sommermittag mit Quellwolken: hell und klar, sattes Grün, weite Sicht. Alle anderen Strecken haben tiefe Sonne, der Park nicht.
    /// Sonne und Himmel mit halber Beleuchtung: Die Belichtung gleicht es aus, und die Berge passen in den Wertebereich ihrer Bilder. Ändert sich hier etwas, MotocrossFerne.PARK mitziehen
    public static Stimmung.Werte Licht() => new()
    {
        bild = MotocrossOrt.Himmel("rep:mittag_wolken"), sonne = new(47.9f, 40, 0), farbe = new(1, .95f, .87f), lux = 50000, himmel = 11000, sicht = 2200, nebelboden = 0, nebelhoehe = 90,
        dunst = new(.90f, .95f, 1), dunstlicht = new(.96f, .98f, 1), waerme = 3, saettigung = 2, kontrast = 9, schatten = 130, belichtung = .80f, hell = new(10.4f, 14.4f), schattenlicht = 1.1f,
    };

    public static MotocrossOrt.Lage[] Boden()
    {
        static MotocrossOrt.Lage L(string name, float kachel, Color ton, float glatt, float relief) => new() { name = name, satz = MotocrossNatur.Boden(name), kachel = kachel, ton = ton, glatt = glatt, relief = relief };
        return new[] { L("wiese", 3.7f, new(.62f, .82f, .52f), .25f, 1.3f), L("lehm_locker", 1.9f, ERDE, .25f, 1.6f), L("lehm_fest", 2.6f, new(.92f, .78f, .63f), .3f, 1.5f), L("waldboden_nadeln", 2.9f, new(.74f, .66f, .54f), .25f, 1.3f) };
    }
    public static void Fernstoffe()
    {
        Stoffe.Lit("fernwiese", MotocrossNatur.Boden("wiese"), 9, new Color(.62f, .82f, .46f), 0, .3f, 1.2f);
        Stoffe.Lit("fernwald", new Stoffe.Satz { farbe = Stoffe.Tex(MotocrossBau.Spiel + "/Texturen/wipfel_farbe.jpg"), normal = Stoffe.Tex(MotocrossBau.Spiel + "/Texturen/wipfel_normal.jpg", normal: true) }, 64, new Color(1.02f, 1.10f, .86f), 0, .15f, 1, x => x.SetFloat("_Metallic", 0));
    }

    // Vom Gipfel sieht man über den ganzen Park: Bäume verschwinden nie, werden aber früh einfacher
    static readonly float[] FICHTE = { 14, 40, 110, 1500 }, HOCH_WALD = { 20, 50, 110, 1500 };
    /// Reihenfolge der Formen wie in Bewuchs.Park(): 0–3 Fichten der Heide, 4–6 hohe Fichten, 7 Kiefer, 8–9 mittlere Fichten, 10–11 Laubbäume; acht Büsche. Die Laubbäume des Repertoires zeigen auf jeder Karte einen ganzen Ast und sehen aus der Nähe wie Riesenblätter aus: Bewuchs stellt sie erst gut 20 m neben die Bahn
    public static void Vorlagen(Natur n)
    {
        // Wenig Glanz und wenig Durchlicht: Sonst stehen die Bäume im Gegenlicht weiß da
        static (GameObject[] nah, GameObject[] weit) Laub(string rep, float[] meter, Color ton)
        {
            var s = MotocrossOrt.Sorten(rep, meter, true, ton, .22f); foreach (var m in s.nah.Concat(s.weit).SelectMany(o => o.GetComponentsInChildren<MeshRenderer>(true)).SelectMany(r => r.sharedMaterials).Distinct())
                if (m && m.HasProperty("_TransmissionEnable") && m.GetFloat("_TransmissionEnable") > 0) { m.SetFloat("_TransmissionMask", .35f); EditorUtility.SetDirty(m); } return s;
        }
        MotocrossNatur.Vorlagen(n); var gross = Laub("rep:fichte_gross", HOCH_WALD, new(.96f, 1, .82f)); var schlank = Laub("rep:kiefer_gross", HOCH_WALD, new(1, 1, .84f));
        var mittel = Laub("rep:fichte_mittel", new float[] { 16, 40, 90, 1500 }, new(.96f, 1, .82f)); var laub = Laub("rep:laubbaum_schlank", HOCH_WALD, new(1.02f, 1, .72f)); var krone = Laub("rep:laubbaum_gross", HOCH_WALD, new(1.02f, 1, .72f)); var hell = Laub("rep:busch_laub", new float[] { 9, 22, 50, 110 }, new(1.04f, 1, .70f));
        var jung = Laub("rep:fichte_jung", new float[] { 9, 22, 45, 130 }, new(.98f, 1, .80f)); var dunkel = Laub("rep:busch_dunkel", new float[] { 9, 22, 50, 110 }, new(.94f, 1, .86f));
        static IEnumerable<GameObject> Reihe(GameObject[] g, int zahl) => Enumerable.Range(0, zahl).Select(i => g[i % g.Length]);
        for (int i = 0; i < n.vorlagen.Length; i++)
        {
            var v = n.vorlagen[i];
            if (v.art == Art.Farn) v.formen = MotocrossOrt.Sorten("rep:farn", new float[] { 9, 26, 60 }, false, new(.92f, 1, .84f), .4f, -1, 1).nah; // mit Detailstufen: An den Trails stehen viel mehr davon
            // Stamm und Stumpf der Heide haben 20.000 und 41.000 Dreiecke ohne Umschaltpunkte: Hier nur die mit Detailstufen
            if (v.art == Art.Stamm) v.formen = MotocrossOrt.Sorten("rep:totholz", new float[] { 14, 32, 70, 130 }, true).nah;
            if (v.art == Art.Stumpf) v.formen = MotocrossOrt.Sorten("rep:baumstumpf", new float[] { 14, 32, 60, 100 }, true).nah;
            // Dieselben 13 Felsen wie in der Heide, aber mit Moos und Detailstufen. Die alten zeigten im Hang ihre schwarze, nie gescannte Unterseite
            if (v.art == Art.Fels) { var moos = new Color(.86f, .85f, .80f); v.formen = MotocrossOrt.Sorten("rep:fels_moos", new float[] { 16, 40, 80, 150 }, true, moos, .75f).nah.Concat(MotocrossOrt.Sorten("rep:fels_moos_klein", new float[] { 12, 30, 60, 110 }, true, moos, .75f).nah).ToArray(); }
            n.vorlagen[i] = v; if (v.art != Art.Fichte) continue; foreach (var f in v.formen) MotocrossOrt.Umstufen(f, FICHTE);
            v.formen = v.formen.Concat(Reihe(gross.nah, 3)).Concat(Reihe(schlank.nah, 1)).Concat(Reihe(mittel.nah, 2)).Concat(Reihe(laub.nah, 1)).Concat(Reihe(krone.nah, 1)).ToArray(); v.weit = v.weit.Concat(Reihe(gross.weit, 3)).Concat(Reihe(schlank.weit, 1)).Concat(Reihe(mittel.weit, 2)).Concat(Reihe(laub.weit, 1)).Concat(Reihe(krone.weit, 1)).ToArray(); n.vorlagen[i] = v;
            if (v.formen.Length != 12) Debug.LogError($"FREERIDE braucht 12 Baumformen, hat {v.formen.Length}"); foreach (var f in v.formen.Distinct()) MotocrossOrt.Schattenstufe(f);
        }
        n.vorlagen = n.vorlagen.Concat(new Natur.Vorlagen[]
        {
            new() { art = Art.Busch, formen = Reihe(dunkel.nah, 4).Concat(Reihe(jung.nah, 2)).Concat(Reihe(hell.nah, 2)).ToArray() }, new() { art = Art.Nessel, formen = MotocrossOrt.Sorten("rep:brennnessel", new float[] { 6, 16, 45 }, false, null, .6f, -1, 1).nah },
            new() { art = Art.Ast, formen = MotocrossOrt.Sorten("rep:aeste_boden", new float[] { 6, 16, 36 }, false, null, .6f, -1, 1).nah },
        }).ToArray();
    }

    // ---------- Spuren ----------
    /// Spurrillen je Linie in Stücken von 64 m, damit nur gezeichnet wird, was im Bild ist. An offenen Enden laufen sie spitz zu, statt quer abzubrechen
    public static void Spur(Transform w, Strecke T)
    {
        const int Q = 20, STUECK = 128; var e = MotocrossBau.Leer("Spur", w); if (T.linien.Any(l => l.stil == 'E')) Rinnenstoff();
        foreach (var l in T.linien)
        {
            bool trail = l.stil == 'E'; // Trails: eine einzige ausgefahrene Rinne, das Bild ist genau so breit wie die Spur und wiederholt sich alle 4 m
            int n = l.bis - l.ab, letzter = l.rund ? n : n - 1; float dreh = Mathf.Round(n * Strecke.DS / 8) / n, wogen = Mathf.Round(n * Strecke.DS / 120);
            for (int von = 0; von < letzter; von += STUECK)
            {
                int bis = Mathf.Min(letzter, von + STUECK), z = bis - von + 1; var v = new Vector3[z * (Q + 1)]; var u = new Vector2[v.Length]; var t = new List<int>();
                for (int j = 0; j < z; j++) for (int k = 0; k <= Q; k++)
                {
                    int i = von + j; var o = T.pts[l.ab + i % n]; float ende = l.rund ? 1 : Mathf.Clamp01(Mathf.Min(i, letzter - i) / 22f), q = (k / (float)Q - .5f) * 2 * l.Breite * Mathf.Max(.02f, ende * (2 - ende)), a = i * Mathf.PI * 2 / n * wogen, s = i * Strecke.DS;
                    var p = new Vector3(o.x + Mathf.Cos(o.yaw) * q, 0, o.z - Mathf.Sin(o.yaw) * q); p.y = T.Sicht(p.x, p.z) + .05f; int c = j * (Q + 1) + k; v[c] = p;
                    float naht = Mathf.Clamp01(Mathf.Min(i, n - i) / 20f), zug = .55f * (Bewuchs.Rausch(s * .085f, q * .22f + 40, 9) - .5f) + .22f * (Bewuchs.Rausch(s * .21f, q * .3f + 90, 9) - .5f);
                    u[c] = trail ? new Vector2(s / 4, k / (float)Q) : new(i * dreh, q / (2 * l.Breite) + .5f + (zug * naht * 1.6f + .40f * Mathf.Sin(a) + .25f * Mathf.Sin(a * 2 + 1)) / 12); if (j < z - 1 && k < Q) t.AddRange(new[] { c, c + Q + 1, c + 1, c + 1, c + Q + 1, c + Q + 2 });
                }
                var m = new Mesh { name = $"Spur {l.name} {von / STUECK}" }; m.SetVertices(v); m.SetUVs(0, u); m.SetTriangles(t, 0); m.RecalculateNormals(); if (m.normals.Average(x => x.y) < 0) { t.Reverse(); m.SetTriangles(t, 0); m.RecalculateNormals(); }
                m.RecalculateTangents(); m.RecalculateBounds(); m.RecalculateUVDistributionMetrics(); MotocrossBau.Ding(m.name, e, MotocrossBau.Lege(m), new[] { trail ? "trailrinne" : "spur" }).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
    }
    /// Ausgefahrene Rinne der Enduro-Trails als Aufkleber, 4 × 3,6 m: feuchter dunkler Waldboden, in der Mitte die Furche mit Stollenabdrücken, daneben aufgeworfene Wälle und eine zweite, flachere Spur. Längs nahtlos, zu den Rändern hin durchsichtig
    static void Rinnenstoff()
    {
        const int B = 1024, H = 512; const float LANG = 4, BREITE = 3.6f; string z = MotocrossBau.Aus + "/Texturen/trailrinne_"; var hoch = new float[B * H]; var ab = new float[B * H];
        float Glocke(float d, float b) => Mathf.Exp(-d * d / (b * b));
        float Nahtlos(float s, float q, int saat) { float t = s / LANG; return Mathf.Lerp(Bewuchs.Rausch(s * 2.2f, q, saat), Bewuchs.Rausch((s - LANG) * 2.2f, q, saat), t); }
        Parallel.For(0, H, y => { for (int x = 0; x < B; x++)
        {
            float s = x / (float)B * LANG, q = (y + .5f) / H * BREITE - BREITE / 2, w = s / LANG * Mathf.PI * 2, grob = Nahtlos(s, q * 2.4f, 521) - .5f, fein = Nahtlos(s * 1, q * 9 + 40, 522) - .5f;
            float d = q - .14f * Mathf.Sin(w) - .05f * Mathf.Sin(3 * w + 1) + .10f * grob, neben = q - .74f - .12f * Mathf.Sin(w + 2.2f), stollen = Mathf.Sin(s / LANG * Mathf.PI * 2 * 32 + Mathf.Abs(d) * 14);
            hoch[y * B + x] = -.105f * Glocke(d, .19f) + .045f * Glocke(Mathf.Abs(d) - .37f, .13f) - .038f * Glocke(neben, .14f) + .010f * stollen * Glocke(d, .13f) + .035f * grob + .016f * fein;
            float rand = Mathf.Abs(q) + .55f * grob + .25f * fein; ab[y * B + x] = Mathf.Clamp01((1.42f - rand) / .55f) * Mathf.Clamp01((BREITE / 2 - Mathf.Abs(q)) / .12f);
        } });
        var f = new Color[B * H]; var n = new Color[B * H];
        Parallel.For(0, H, y => { for (int x = 0; x < B; x++)
        {
            float H0(int i, int j) => hoch[Mathf.Clamp(j, 0, H - 1) * B + (i + B) % B]; float h = H0(x, y), gx = (H0(x + 1, y) - H0(x - 1, y)) / (2 * LANG / B), gy = (H0(x, y + 1) - H0(x, y - 1)) / (2 * BREITE / H);
            var v = new Vector3(-gx, -gy, 1).normalized; n[y * B + x] = new Color(v.x * .5f + .5f, v.y * .5f + .5f, v.z * .5f + .5f, 1);
            var c = Color.Lerp(new Color(.17f, .125f, .09f), new Color(.40f, .315f, .235f), Mathf.Clamp01((h + .085f) / .15f)); c.a = .94f * ab[y * B + x]; f[y * B + x] = c;
        } });
        void Bild(string name, Color[] p, bool linear) { var t = new Texture2D(B, H, TextureFormat.RGBA32, false, linear); t.SetPixels(p); File.WriteAllBytes(z + name, t.EncodeToPNG()); Object.DestroyImmediate(t); AssetDatabase.ImportAsset(z + name); }
        Bild("farbe.png", f, false); Bild("normal.png", n, true); var m = Stoffe.Decal("trailrinne", Stoffe.Tex(z + "farbe.png"), Stoffe.Tex(z + "normal.png", normal: true), Color.white, .34f);
        m.SetFloat("_NormalBlendSrc", 0); m.SetFloat("_MaskBlendSrc", 0); m.SetFloat("_DecalMeshBiasType", 1); m.SetFloat("_DecalMeshViewBias", .10f); Stoffe.Fertig(m);
    }

    // ---------- Pfosten, Fahnen, Schilder ----------
    static Color Lack(Linie l) => l.stil switch { 'N' => new(.10f, .40f, .16f), 'F' => new(.07f, .26f, .60f), 'S' => new(.66f, .09f, .07f), 'E' => new(.76f, .33f, .035f), _ => new(.055f, .055f, .06f) };
    static string Marke(Linie l) => "marke_" + l.stil;
    /// Kurze helle Pfosten mit farbigem Kopf links und rechts jeder Linie (an Enduro-Trails nur alle 20 m, abwechselnd links und rechts), Fahnen an jeder Absprungkante, ein Schild an jedem Einstieg
    public static void Marken(Transform w, Strecke T)
    {
        foreach (var l in T.linien) if (!Stoffe.Gibt(Marke(l))) { var c = Lack(l); Stoffe.Glatt(Marke(l), "#" + ColorUtility.ToHtmlStringRGB(new Color(c.r * 1.25f, c.g * 1.25f, c.b * 1.25f)), .45f); }
        Stoffe.Lit("waldbretter", MotocrossOrt.Satz("rep:bretter_verwittert"), 1, new(.86f, .80f, .72f), 0, .7f, 1.2f); Stoffe.Lit("waldbalken", MotocrossNatur.Rinde(), 1.2f, new(.80f, .74f, .68f), 0, .6f); Schildstoff(T.linien); Bannerstoff();
        var e = MotocrossBau.Leer("Markierung", w); var zu = new Zufall(5); int nr = 0; bool Belegt(Vector3 p, float frei) => T.lat[T.Zelle(p.x, p.z)] < T.W + frei;
        foreach (var l in T.linien)
        {
            var N = new Netz(); float ab = l.ab * Strecke.DS, bis = (l.bis - 1) * Strecke.DS;
            bool trail = l.stil == 'E'; int pf = 0; for (float s = ab + 4; s < bis; s += trail ? 20 : 12, pf++) foreach (int q in new[] { -1, 1 })
            {
                if (trail && q != (pf % 2 == 0 ? 1 : -1)) continue; var p = T.Ort(s, q * (l.Breite + 1.1f), out _); if (Belegt(p, .7f)) continue; p.y = T.Sicht(p.x, p.z);
                N.Push(Matrix4x4.TRS(p, Quaternion.Euler(zu.Z(-4, 4), zu.Z(0, 90), zu.Z(-4, 4)), Vector3.one)); N.Rohr("pfosten", new(0, -.3f, 0), new(0, .62f, 0), .045f); N.Rohr(Marke(l), new(0, .62f, 0), new(0, .86f, 0), .049f, -1, 8, true); N.Pop();
            }
            foreach (var f in T.teile) if (f.art == "sprung" && f.s >= ab && f.s <= bis) foreach (int q in new[] { -1, 1 })
            {
                var p = T.Ort(f.s + f.rampe, q * (l.Breite + .7f), out float yaw); if (Belegt(p, .4f)) continue; p.y = T.Sicht(p.x, p.z); N.Push(p, yaw * Mathf.Rad2Deg); Fahne(N, Marke(l), q, zu.Z(0, 6)); N.Pop();
            }
            if (N.Ecken > 0) { var m = MotocrossBau.Lege(N.AlsMesh("Marken " + l.name, out var ms)); m.RecalculateUVDistributionMetrics(); MotocrossBau.Ding("Marken " + l.name, e, m, ms); }
            // Schild an der ersten freien Stelle nach dem Abzweig, die Schrift schaut dem Fahrer entgegen
            bool steht = false; for (float s = ab + 3; s < Mathf.Min(bis, ab + 70) && !steht; s += 1.5f) foreach (int q in new[] { 1, -1 })
            {
                var p = T.Ort(s, q * (l.Breite + 2.5f), out float yaw); if (Belegt(p, 1.9f)) continue; p.y = T.Sicht(p.x, p.z); var S = new Netz(); S.Push(p, yaw * Mathf.Rad2Deg + 180 + q * 14); Schild(S, nr); S.Pop();
                var m = MotocrossBau.Lege(S.AlsMesh("Schild " + l.name, out var ms)); m.RecalculateUVDistributionMetrics(); MotocrossBau.Ding("Schild " + l.name, e, m, ms); steht = true; break;
            }
            nr++;
        }
    }
    /// Schmale Stoffbahn an einem Stab, leicht vom Wind gewellt
    static void Fahne(Netz N, string stoff, int seite, float phase)
    {
        N.Rohr("pfosten", new(0, -.4f, 0), new(0, 2.5f, 0), .02f, .014f); const int n = 7; Vector3 P(int i, float y) { float t = i / (float)n; return new(seite * .02f + seite * t * .62f, y - .10f * t * t, .09f * t * Mathf.Sin(t * 7 + phase)); }
        for (int i = 0; i < n; i++) { float a0 = 1.25f + .30f * i / n, a1 = 1.25f + .30f * (i + 1) / n; Vector3 a = P(i, a0), b = P(i, 2.46f), c = P(i + 1, 2.46f), d = P(i + 1, a1); foreach (int k in new[] { 1, -1 }) N.Flaeche(stoff, a, b, c, d, new Vector3(0, 0, k)); }
    }
    const int ZB = 1024, REIHEN = 16; // zwei Schilder je Reihe, die oberste muss frei bleiben: Platz für 30. 16 × 256 = 4096 Bildpunkte hoch, eine Zweierpotenz, sonst rechnet Unity das Bild klein
    const float BREIT = 2.4f, HOCH = .6f;
    static void Schild(Netz N, int nr)
    {
        foreach (float x in new[] { -.95f, .95f }) N.Rohr("waldbalken", new(x, -.5f, -.09f), new(x, 2.22f, -.09f), .07f, .06f, 10, true);
        N.Kasten("waldbretter", new(0, 1.7f, 0), new(BREIT + .06f, HOCH + .06f, .055f), .012f); float x0 = BREIT / 2, y0 = 1.7f - HOCH / 2;
        N.Flaeche("schilder", new(x0, y0, .031f), new(x0, y0 + HOCH, .031f), new(-x0, y0 + HOCH, .031f), new(-x0, y0, .031f), Vector3.forward, new Rect(nr % 2 * .5f, nr / 2 / (float)REIHEN, .5f, 1f / REIHEN));
    }
    /// Alle Schilder in einem Bild: verwittertes Holz, darauf der Lack der Schwierigkeit mit Zeichen und Name. Reihe 0 ist unten, die oberste bleibt leer
    static void Schildstoff(Linie[] linien)
    {
        string z = MotocrossBau.Aus + "/Texturen/schilder.png"; const int B = 2 * ZB, H = REIHEN * ZH; var schrift = Schrift(linien.Select(l => l.name).ToArray(), 2, REIHEN, ZB, 256, 724, 1);
        var holz = Stoffe.Pixel($"{RepertoireKatalog.Ordner("rep:bretter_verwittert")}/{RepertoireKatalog.Kennung("rep:bretter_verwittert")}_color.jpg", out int hw, out int hh); var o = new Color[B * H];
        Parallel.For(0, H, y => { for (int x = 0; x < B; x++)
        {
            int nr = y / ZH * 2 + x / ZB; var h = (Color)holz[(y * 2 + nr * 311) % hh * hw + (x * 2 + nr * 977) % hw]; if (nr >= linien.Length) { o[y * B + x] = h; continue; }
            var l = linien[nr]; int u = x % ZB, v = y % ZH; float hell = (h.r + h.g + h.b) / 3, ab = Bewuchs.Rausch(x * .021f, y * .06f, 501) * .6f + Bewuchs.Rausch(x * .11f, y * .19f, 502) * .4f, rand = Mathf.Min(Mathf.Min(u, ZB - 1 - u), Mathf.Min(v, ZH - 1 - v));
            float deckt = Mathf.Clamp01((ab - .30f + Mathf.Min(rand, 40) * .004f) * 9) * .94f, weiss = Mathf.Max(schrift == null ? 0 : schrift[y * B + x] / 255f, Zeichen(l.stil, u, v)), rahmen = rand > 9 && rand < 16 ? .8f : 0;
            var farbe = Color.Lerp(Lack(l), new Color(.93f, .91f, .85f), Mathf.Max(weiss, rahmen)) * (.72f + .56f * hell); var c = Color.Lerp(h, farbe, deckt); c.a = 1; o[y * B + x] = c;
        } });
        var t = new Texture2D(B, H, TextureFormat.RGBA32, false); t.SetPixels(o); File.WriteAllBytes(z, t.EncodeToPNG()); Object.DestroyImmediate(t); AssetDatabase.ImportAsset(z); Stoffe.Lit("schilder", new Stoffe.Satz { farbe = Stoffe.Tex(z, max: 4096) }, 1, Color.white, 0, .35f);
    }
    /// Kreis = leicht, Quadrat = mittel, Raute = Sprünge, zwei Rauten = groß, Dreieck = Enduro
    static float Zeichen(char stil, int u, int v)
    {
        float x = u - 134, y = v - ZH / 2f; float Raute(float m) => 62 - (Mathf.Abs(x - m) + Mathf.Abs(y)) * .7071f;
        float d = stil switch { 'N' => 72 - Mathf.Sqrt(x * x + y * y), 'F' => 62 - Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)), 'S' => Raute(0) + 2, 'E' => 44 - Mathf.Max(-y - 14, .866f * Mathf.Abs(x) + .5f * (y + 14)), _ => Mathf.Max(Raute(-38) - 18, Raute(52) - 18) }; return Mathf.Clamp01(d + .5f);
    }
    /// Tuch über dem Startbogen (14,8 × 1,4 m): dunkel, außen schräge Streifen in den fünf Farben der Linien, in der Mitte der Name
    static void Bannerstoff()
    {
        string z = MotocrossBau.Aus + "/Texturen/banner_park.png"; const int B = 2048, H = ZH; var schrift = Schrift(new[] { "FREERIDE" }, 1, 2, B, 560, 928, .757f); var o = new Color[B * H];
        var streifen = new[] { new Color(.20f, .62f, .28f), new(.16f, .45f, .92f), new(.90f, .20f, .14f), new(1, .58f, .12f), new(.94f, .93f, .89f) };
        Parallel.For(0, H, y => { for (int x = 0; x < B; x++)
        {
            float quer = Mathf.Min(x, B - 1 - x) - y * .5f - 60; var c = new Color(.045f, .05f, .06f); int k = Mathf.FloorToInt(quer / 72); if (k >= 0 && k < streifen.Length && quer - k * 72 < 56) c = streifen[k];
            c = Color.Lerp(c, new Color(.95f, .94f, .90f), schrift == null ? 0 : schrift[y * B + x] / 255f); if (y < 10 || y >= H - 10) c = new Color(.94f, .93f, .89f); c *= .93f + .07f * Bewuchs.Rausch(x * .012f, y * .02f, 503); c.a = 1; o[y * B + x] = c;
        } });
        var t = new Texture2D(B, H, TextureFormat.RGBA32, false); t.SetPixels(o); File.WriteAllBytes(z, t.EncodeToPNG()); Object.DestroyImmediate(t); AssetDatabase.ImportAsset(z); Stoffe.Lit("banner_park", new Stoffe.Satz { farbe = Stoffe.Tex(z) }, 1, Color.white, 0, .3f);
    }

    // ---------- Bilder und Probefahrt ----------
    public static void Fotos(Strecke T, System.Action<string, Vector3, Vector3, float> P)
    {
        Vector3 Boden(float x, float z, float hoch) => new(x, T.Sicht(x, z) + hoch, z); Linie L(string n) => System.Array.Find(T.linien, l => l.name == n);
        Vector3 Ort(float s, float quer, float hoch) { var p = T.Ort(s, quer, out _); return Boden(p.x, p.z, hoch); }
        Hindernis Sprung(string linie) { var l = L(linie); return T.teile.Where(f => f.art == "sprung" && f.s >= l.ab * Strecke.DS && f.s < l.bis * Strecke.DS).OrderByDescending(f => f.h).FirstOrDefault() ?? T.teile.Find(f => f.art == "sprung"); }
        // Der Hub macht nur von den ersten sechs Stellen Bilder: zuerst die Trails, das Tor und der große Sprung.
        // Auf jedem Trail vor seinem typischen Hindernis, in Augenhöhe und mit Blick die Spur entlang
        foreach (var (name, art) in new[] { ("Wurzelgasse", "wurzeln"), ("Steinbach", "steine"), ("Holzweg", "stamm") })
        {
            if (L(name) is not { } l) continue; float von = l.ab * Strecke.DS, bis = (l.bis - 1) * Strecke.DS; var da = T.teile.Where(f => f.s >= von + 40 && f.ende < bis - 30).ToArray(); var h = da.FirstOrDefault(f => f.art == art) ?? da.FirstOrDefault(f => f.art is "stamm" or "steine" or "wurzeln"); float s0 = h?.s ?? (von + bis) / 2;
            P(name, Ort(s0 - 4.5f, .35f, 1.65f), Ort(s0 + 8, 0, .35f), 64);
        }
        foreach (var e in Mx.ParkEvents.Alle) if (e.art == Mx.ParkArt.Enduro && Mx.ParkEvents.LinieVon(T, e) is { } bahn) { float tor = Mx.ParkEvents.TorS(T, e); P("Event-Tor", Ort(Mathf.Max(bahn.ab * Strecke.DS, tor - 11), -.8f, 1.9f), Ort(tor, 0, 2.7f), 62); break; }
        var g = Sprung("Talschuss"); P("Großer Sprung", Ort(g.s - 7, 9.5f, 2.2f), Ort(g.s + g.rampe + 14, -1, 2.5f), 62);
        P("Gipfel", Ort(T.Start - 9, -3.5f, 3.4f), Boden(8, 110, 6), 66);
        MotocrossFuhrpark.Fotos(P, false);
        var s = L("Schlange"); int k = s.ab; for (int i = s.ab + 60; i < s.bis - 60; i++) if (Mathf.Abs(T.pts[i].k) > .02f) { k = i; break; } P("Anlieger", Ort(k * Strecke.DS - 9, Mathf.Sign(T.pts[k].k) * 1.5f, 2.1f), Ort(k * Strecke.DS + 22, 0, .8f), 64);
        // Dort, wo ein Naturpfad am tiefsten im Wald steckt
        var plan = Bewuchs.Von(T); float dicht = -1, wo = 0; foreach (var l in T.linien) if (l.stil == 'N') for (int i = l.ab + 30; i < l.bis - 80; i += 6) { float w = 0; for (int j = 0; j <= 60; j += 12) for (int q = -1; q <= 1; q += 2) { var p = T.Ort((i + j) * Strecke.DS, q * 13, out _); w += plan.Wald(p.x, p.z); } if (w > dicht) { dicht = w; wo = i * Strecke.DS; } }
        P("Waldpfad", Ort(wo, 0, 1.9f), Ort(wo + 24, 0, .9f), 62);
        P("Sprungwiese", Ort(Sprung("Sprungwiese").s - 24, -7, 5.5f), Ort(Sprung("Sprungwiese").s + 40, 3, 1), 64);
        P("Überblick", Boden(30, -330, 46), Boden(-10, 180, 10), 58);
    }
    /// Fährt jede Linie einmal im Kopf ab und schreibt ins Protokoll, ob man heil ankommt
    public static void Probe(Strecke T, Bewuchs plan)
    {
        var zeilen = new List<string>(); void Sag(string t) { zeilen.Add(t); Debug.Log("FREERIDE " + t); } var baeume = plan.Hindernisse().ToList(); int stuerze = 0; var fahrten = T.linien.SelectMany(l => new[] { (l, gas: false), (l, gas: true) }).ToArray(); var werte = new (Fahrwerk f, float zeit, bool da)[fahrten.Length]; Parallel.For(0, fahrten.Length, nr => // jede Fahrt hat ihr eigenes Fahrwerk, Strecke und Bäume werden nur gelesen
        {
            var (l, gas) = fahrten[nr]; var f = new Fahrwerk(T, new MotorradWerte()) { baeume = baeume }; f.Aufsetzen(l.ab * Strecke.DS + (l.rund ? T.Start : 1), 10); f.prog = f.s; float von = f.prog; var b = new Bot(f) { linie = l, vollgas = gas ? 1 : 0 }; float zeit = 0; bool da = false;
            while (zeit < 240 && !da) { f.Schritt(b.Denk()); zeit += Fahrwerk.DT; da = l.rund ? f.prog - von > T.L - 5 : b.Rest < 12; } werte[nr] = (f, zeit, da);
        });
        for (int nr = 0; nr < fahrten.Length; nr++)
        {
            var (l, gas) = fahrten[nr]; var (f, zeit, da) = werte[nr]; int zahl = T.teile.Count(t => t.art == "sprung" && t.s >= l.ab * Strecke.DS && t.s < l.bis * Strecke.DS); stuerze += f.stuerze;
            Sag($"{l.name} ({l.stil}{(gas ? ", Vollgas" : "")}): {(l.bis - l.ab) * Strecke.DS:0} m, {zahl} Sprünge, {(da ? $"{zeit:0} s" : "NICHT ANGEKOMMEN")}, {f.stuerze} Stürze {string.Join(" ", f.sturzOrte.Select(q => $"{q.warum}@{q.s - l.ab * Strecke.DS:0}"))} · Flüge {string.Join(" ", f.spruenge.Where(q => q.zeit > .5f).Select(q => $"{q.weite:0}m/{q.zeit:0.0}s/{q.aufprall:0}"))}");
        }
        Sag($"Probefahrt: {stuerze} Stürze, {plan.alle.Count(p => p.art == Art.Fichte)} Bäume, {plan.alle.Count} Pflanzen und Steine"); Directory.CreateDirectory("Library/Hub"); File.WriteAllLines("Library/Hub/freeride-probe.txt", zeilen);
    }
}
