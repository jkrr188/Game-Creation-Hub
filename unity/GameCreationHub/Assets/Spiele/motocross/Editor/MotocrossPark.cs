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
    public static readonly string[] BRAUCHT = { "rep:fichte_gross", "rep:kiefer_gross", "rep:fichte_mittel", "rep:fichte_jung", "rep:laubbaum_gross", "rep:busch_dunkel", "rep:bretter_verwittert", "rep:farn", "rep:brennnessel", "rep:aeste_boden", "rep:totholz", "rep:baumstumpf", "rep:moos" };

    public static readonly Color ERDE = new(.84f, .72f, .59f), BROCKEN = new(.68f, .57f, .47f), STAUB = new(.47f, .38f, .29f);

    public static MotocrossOrt.Lage[] Boden()
    {
        static MotocrossOrt.Lage L(string name, float kachel, Color ton, float glatt, float relief) => new() { name = name, satz = MotocrossNatur.Boden(name), kachel = kachel, ton = ton, glatt = glatt, relief = relief };
        return new[] { L("wiese", 3.7f, new(.42f, .65f, .38f), .25f, 1.3f), L("lehm_locker", 1.7f, MotocrossBoden.Lose("freeride"), .30f, 1.6f), L("lehm_fest", 2.6f, MotocrossBoden.Fest("freeride"), .26f, 1.5f), L("waldboden_nadeln", 2.3f, new(.29f, .40f, .33f), .25f, 1.5f) };
    }

    // Vom Gipfel sieht man über den ganzen Park: Bäume verschwinden nie, werden aber früh einfacher
    static readonly float[] FICHTE = { 12, 34, 95, 1500 }, HOCH_WALD = { 17, 44, 95, 1500 };
    /// Reihenfolge der Formen wie in Bewuchs.Park(): 0–3 Fichten der Heide, 4–6 hohe Fichten, 7 Kiefer, 8–9 mittlere Fichten, 10–11 Laubbäume; acht Büsche. Laubbäume und Laubbüsche kommen aus MotocrossBaeume.cs: Die des Repertoires sahen aus der Nähe aus wie Riesenblätter
    public static void Vorlagen(Natur n)
    {
        // Wenig Glanz und wenig Durchlicht: Sonst stehen die Bäume im Gegenlicht weiß da
        static (GameObject[] nah, GameObject[] weit) Laub(string rep, float[] meter, Color ton)
        {
            var s = MotocrossOrt.Sorten(rep, meter, true, ton, .22f); foreach (var m in s.nah.Concat(s.weit).SelectMany(o => o.GetComponentsInChildren<MeshRenderer>(true)).SelectMany(r => r.sharedMaterials).Distinct())
                if (m && m.HasProperty("_TransmissionEnable") && m.GetFloat("_TransmissionEnable") > 0) { m.SetFloat("_TransmissionMask", .35f); EditorUtility.SetDirty(m); } return s;
        }
        MotocrossNatur.Vorlagen(n); var gross = Laub("rep:fichte_gross", HOCH_WALD, new(.96f, 1, .82f)); var schlank = Laub("rep:kiefer_gross", HOCH_WALD, new(1, 1, .84f));
        var mittel = Laub("rep:fichte_mittel", new float[] { 16, 40, 90, 1500 }, new(.96f, 1, .82f)); var laub = MotocrossBaeume.Laub("esche", HOCH_WALD); var krone = MotocrossBaeume.Laub("ahorn", HOCH_WALD); var hell = MotocrossBaeume.Laub("hasel", new float[] { 9, 22, 110 }).nah;
        var jung = Laub("rep:fichte_jung", new float[] { 8, 19, 45, 130 }, new(.98f, 1, .80f)); var dunkel = Laub("rep:busch_dunkel", new float[] { 8, 19, 46, 110 }, new(.94f, 1, .86f));
        static IEnumerable<GameObject> Reihe(GameObject[] g, int zahl) => Enumerable.Range(0, zahl).Select(i => g[i % g.Length]);
        for (int i = 0; i < n.vorlagen.Length; i++)
        {
            var v = n.vorlagen[i];
            if (v.art == Art.Farn) v.formen = MotocrossOrt.Sorten("rep:farn", new float[] { 9, 26, 60 }, false, new(.92f, 1, .84f), .4f, -1, 1).nah; // mit Detailstufen: An den Trails stehen viel mehr davon
            // Stamm und Stumpf der Heide haben 20.000 und 41.000 Dreiecke ohne Umschaltpunkte: Hier nur die mit Detailstufen
            if (v.art == Art.Stamm) v.formen = MotocrossOrt.Sorten("rep:totholz", new float[] { 14, 32, 70, 130 }, true).nah;
            if (v.art == Art.Stumpf) v.formen = MotocrossOrt.Sorten("rep:baumstumpf", new float[] { 14, 32, 60, 100 }, true).nah;
            // Dieselben 13 Felsen wie in der Heide, aber mit Moos und Detailstufen. Die alten zeigten im Hang ihre schwarze, nie gescannte Unterseite
            if (v.art == Art.Fels) { var moos = new Color(.86f, .85f, .80f); v.formen = MotocrossOrt.Sorten("rep:fels_moos", new float[] { 16, 40, 80, 150 }, true, moos, .75f).nah.Concat(MotocrossOrt.Sorten("rep:fels_moos_klein", new float[] { 12, 30, 60, 110 }, true, moos, .75f).nah).ToArray(); v.formen[6 + MotocrossNatur.KLOTZ] = v.formen[6 + MotocrossNatur.ERSATZ]; }
            n.vorlagen[i] = v; if (v.art != Art.Fichte) continue; foreach (var f in v.formen) MotocrossOrt.Umstufen(f, FICHTE);
            v.formen = v.formen.Concat(Reihe(gross.nah, 3)).Concat(Reihe(schlank.nah, 1)).Concat(Reihe(mittel.nah, 2)).Append(laub.nah).Append(krone.nah).ToArray(); v.weit = v.weit.Concat(Reihe(gross.weit, 3)).Concat(Reihe(schlank.weit, 1)).Concat(Reihe(mittel.weit, 2)).Append(laub.weit).Append(krone.weit).ToArray(); n.vorlagen[i] = v;
            if (v.formen.Length != 12) Debug.LogError($"FREERIDE braucht 12 Baumformen, hat {v.formen.Length}"); foreach (var f in v.formen.Distinct()) MotocrossOrt.Schattenstufe(f);
        }
        n.vorlagen = n.vorlagen.Concat(new Natur.Vorlagen[]
        {
            new() { art = Art.Busch, formen = Reihe(dunkel.nah, 4).Concat(Reihe(jung.nah, 2)).Concat(Enumerable.Repeat(hell, 2)).ToArray() }, new() { art = Art.Nessel, formen = MotocrossOrt.Sorten("rep:brennnessel", new float[] { 6, 16, 45 }, false, null, .6f, -1, 1).nah },
            new() { art = Art.Ast, formen = MotocrossOrt.Sorten("rep:aeste_boden", new float[] { 6, 16, 36 }, false, null, .6f, -1, 1).nah },
        }).ToArray();
    }

    // ---------- Pfosten, Fahnen, Schilder ----------
    static Color Lack(Linie l) => l.stil switch { 'N' => new(.10f, .40f, .16f), 'F' => new(.07f, .26f, .60f), 'S' => new(.66f, .09f, .07f), 'E' => new(.76f, .33f, .035f), _ => new(.055f, .055f, .06f) };
    static string Marke(Linie l) => "marke_" + l.stil;
    /// Kurze helle Pfosten mit farbigem Kopf links und rechts jeder Linie (an Enduro-Trails nur alle 20 m, abwechselnd links und rechts), Fahnen an jeder Absprungkante, ein Schild an jedem Einstieg
    public static void Marken(Transform w, Strecke T)
    {
        foreach (var l in T.linien) if (!Stoffe.Gibt(Marke(l))) { var c = Lack(l); Stoffe.Glatt(Marke(l), "#" + ColorUtility.ToHtmlStringRGB(new Color(c.r * 1.25f, c.g * 1.25f, c.b * 1.25f)), .45f); }
        Stoffe.Lit("waldbretter", MotocrossOrt.Satz("rep:bretter_verwittert"), 1, new(.86f, .80f, .72f), 0, .7f, 1.2f); Stoffe.Lit("waldbalken", MotocrossOrt.Satz("rep:bretter_verwittert"), 2.2f, MotocrossOrt.BALKEN, 0, .5f, 1.1f); Schildstoff(T.linien); Bannerstoff();
        var e = MotocrossBau.Leer("Markierung", w); var zu = new Zufall(5); int nr = 0; bool Belegt(Vector3 p, float frei) => T.lat[T.Zelle(p.x, p.z)] < T.W + frei;
        foreach (var l in T.linien)
        {
            var N = new Netz(); float ab = l.ab * Strecke.DS, bis = (l.bis - 1) * Strecke.DS;
            bool trail = l.stil == 'E'; int pf = 0; for (float s = ab + 4; s < bis; s += (trail ? 20 : 12) * zu.Z(.7f, 1.35f), pf++) foreach (int q in new[] { -1, 1 })
            {
                if (trail && q != (pf % 2 == 0 ? 1 : -1)) continue; var p = T.Ort(s, q * (l.Breite + 1.1f), out _); if (zu.Ja(.05f) || Belegt(p, .7f)) continue; p.y = T.Sicht(p.x, p.z) - zu.Z(0, .12f);
                N.Push(Matrix4x4.TRS(p, Quaternion.Euler(zu.Z(-10, 10), zu.Z(0, 90), zu.Z(-10, 10)), Vector3.one)); N.Rohr("pfosten", new(0, -.3f, 0), new(0, .62f, 0), .045f); N.Rohr(Marke(l), new(0, .62f, 0), new(0, .86f, 0), .049f, -1, 8, true); N.Pop();
            }
            foreach (var f in T.teile) if (f.art == "sprung" && f.s >= ab && f.s <= bis) foreach (int q in new[] { -1, 1 })
            {
                var p = T.Ort(f.s + f.rampe, q * (l.Breite + .7f), out float yaw); if (Belegt(p, .4f)) continue; p.y = T.Sicht(p.x, p.z); N.Push(p, yaw * Mathf.Rad2Deg); Fahne(N, Marke(l), q, zu.Z(0, 6)); N.Pop();
            }
            if (N.Ecken > 0) { var m = MotocrossBau.Lege(N.AlsMesh("Marken " + l.name, out var ms)); m.RecalculateUVDistributionMetrics(); MotocrossBau.Ding("Marken " + l.name, e, m, ms); }
            // Schild an der ersten freien Stelle nach dem Abzweig, die Schrift schaut dem Fahrer entgegen
            if (Bewuchs.Schildplatz(T, l) is { } platz)
            {
                var p = T.Ort(platz.s, platz.q, out float yaw); p.y = T.Sicht(p.x, p.z);
                if (System.Array.IndexOf(Kulissenplan.ABFAHRTEN, l.name) >= 0 && (new Vector2(p.x, p.z) - Kulissenplan.WEGWEISER).magnitude < Kulissenplan.WEGWEISER_NAH) { nr++; continue; } // steht schon auf dem Wegweiser
                var S = new Netz(); S.Push(p, yaw * Mathf.Rad2Deg + 180 + Mathf.Sign(platz.q) * 14); Schild(S, nr); S.Pop();
                var m = MotocrossBau.Lege(S.AlsMesh("Schild " + l.name, out var ms)); m.RecalculateUVDistributionMetrics(); MotocrossBau.Ding("Schild " + l.name, e, m, ms);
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
    /// Brett am Wegweiser: hängt am Pfosten im Ursprung, zeigt nach +x und ist von beiden Seiten zu lesen. Dieselben Bilder wie auf den Schildern
    public static void Pfeil(Netz N, int nr)
    {
        const float L = 1.5f, H = .345f, AB = -.18f, T = .10f; N.Kasten("waldbretter", new(AB + L / 2, 0, T), new(L, H, .04f), .006f); float x0 = AB + .02f, x1 = AB + L - .02f, h = H / 2 - .015f; var r = new Rect(nr % 2 * .5f, nr / 2 / (float)REIHEN, .5f, 1f / REIHEN);
        N.Flaeche("schilder", new(x1, -h, T + .022f), new(x1, h, T + .022f), new(x0, h, T + .022f), new(x0, -h, T + .022f), Vector3.forward, r); N.Flaeche("schilder", new(x0, -h, T - .022f), new(x0, h, T - .022f), new(x1, h, T - .022f), new(x1, -h, T - .022f), Vector3.back, r);
        // Spitze
        float e = AB + L, s = H * .55f; foreach (int q in new[] { -1, 1 }) { var nn = new Vector3(0, 0, q); int a = N.Ecke(new(e, -H / 2, T + q * .02f), nn), b = N.Ecke(new(e, H / 2, T + q * .02f), nn), c = N.Ecke(new(e + s, 0, T + q * .02f), nn); if (q > 0) N.Dreieck("waldbretter", a, c, b); else N.Dreieck("waldbretter", a, b, c); }
        N.Flaeche("waldbretter", new(e, H / 2, T - .02f), new(e, H / 2, T + .02f), new(e + s, 0, T + .02f), new(e + s, 0, T - .02f), new Vector3(H / 2, s, 0).normalized); N.Flaeche("waldbretter", new(e, -H / 2, T - .02f), new(e, -H / 2, T + .02f), new(e + s, 0, T + .02f), new(e + s, 0, T - .02f), new Vector3(H / 2, -s, 0).normalized);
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

    // ---------- Probefahrt ----------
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
