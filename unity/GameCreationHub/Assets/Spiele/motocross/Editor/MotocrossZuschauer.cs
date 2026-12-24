using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Baut die Leute für Zuschauer.cs: 19 Figuren (stehend, sitzend, Posten) aus runden Querschnitten, ein gemaltes Bild für alle Stoffe und Gesichter,
/// dazu die Plätze auf der Tribüne und hinter den Gittern aus Bewuchs.Lager
public static class MotocrossZuschauer
{
    const int G = 1024, Z = 8; // Bild und Zellen je Seite
    static readonly string[] ZELLEN = { "haut0", "haut1", "haut2", "haut3", "gesicht0", "gesicht1", "gesicht2", "gesicht3", "haar0", "haar1", "haar2", "haar3", "jeans", "jeans2", "khaki", "schwarz", "grau", "oliv", "schuh", "schuh2", "brille", "flagge", "weste", "kappe0", "kappe1", "kappe2",
        "hemd0", "hemd1", "hemd2", "hemd3", "hemd4", "hemd5", "hemd6", "hemd7", "hemd8", "hemd9", "hemd10", "hemd11", "hemd12", "hemd13", "aermel0", "aermel1", "aermel2", "aermel3", "aermel4", "aermel5", "aermel6", "aermel7", "aermel8", "aermel9", "aermel10", "aermel11", "aermel12", "aermel13", "sohle" };
    static Color C(int h) => new((h >> 16 & 255) / 255f, (h >> 8 & 255) / 255f, (h & 255) / 255f);
    static readonly int[] HAUT = { 0xd2a184, 0xc08c6c, 0x8a5a40, 0xdcb095 }, HAAR = { 0x2a1d15, 0x5a3d24, 0x15120f, 0x9a7a4c }, KAPPE = { 0x1c2c4a, 0x8e2420, 0x22252a };
    // Grundfarbe, zweite Farbe, Muster (0 glatt, 1 Ringel, 2 Karo, 3 Renntrikot, 4 Jacke mit Reißverschluss, 5 Kapuzenpulli, 6 Hemd mit Aufdruck)
    static readonly (int a, int b, int m)[] HEMD = { (0x3b4f6b, 0x222e40, 4), (0xb8b4a8, 0x39424e, 6), (0x7d2a26, 0x1f1b1b, 2), (0x1b4aa0, 0xe8e4da, 3), (0x4c5a3e, 0x2c3426, 4), (0xc9c5ba, 0x27406b, 1), (0x25272b, 0xc9b27a, 6), (0xc56a1e, 0x20242b, 3), (0x6e7378, 0x4a4e53, 5), (0x9c3b2e, 0x6d231c, 5), (0x2f5d62, 0xd8d4c6, 2), (0xd8d6d0, 0x8c1f1f, 3), (0x6b4a5e, 0x452e3c, 4), (0xd9a62c, 0x23262b, 6) };

    /// Gemaltes Bild: Zellen mit Stofffalten, Mustern und Gesichtern. In jeder Zelle u = rundum (0,25 = vorn, 0/0,5 = Seiten), v = unten → oben
    public static Color32[] Bild(int g = G)
    {
        var o = new Color32[g * g]; int z = g / Z; for (int y = 0; y < g; y++) for (int x = 0; x < g; x++)
        {
            int k = y / z * Z + x / z; if (k >= ZELLEN.Length) { o[y * g + x] = new Color32(90, 90, 90, 255); continue; } float u = Mathf.Clamp01(((x % z + .5f) / z - .03f) / .94f), v = Mathf.Clamp01(((y % z + .5f) / z - .03f) / .94f); var c = Punkt(ZELLEN[k], u, v, k); o[y * g + x] = c;
        }
        return o;
    }
    static float Weich(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
    static Color Punkt(string n, float u, float v, int k)
    {
        int nr = int.TryParse(new string(n.Where(char.IsDigit).ToArray()), out int q) ? q : 0; float f(float a, float b, int s) => Bewuchs.Rausch(u * a, v * b, k * 7 + s) - .5f; float vorn = Mathf.Abs(u - .25f), korn = 1 + .10f * (Bewuchs.Zahl((int)(u * 128), (int)(v * 128), k) - .5f);
        if (n.StartsWith("haut")) return C(HAUT[nr]) * (1 + .10f * f(4, 4, 1));
        if (n.StartsWith("haar")) return C(HAAR[nr]) * (.8f + .9f * Mathf.Abs(f(26, 3, 1)) + .3f * v);
        if (n.StartsWith("gesicht"))
        {
            var c = C(HAUT[nr]) * (1 + .08f * f(5, 5, 1)); float x = (u - .25f) * .54f, y = (v - .5f) * .24f, ax = Mathf.Abs(x); void M(Color w, float a) => c = Color.Lerp(c, w, a); float E(float cx, float cy, float rx, float ry) => 1 - Weich(.7f, 1.1f, Mathf.Sqrt((ax - cx) * (ax - cx) / (rx * rx) + (y - cy) * (y - cy) / (ry * ry))); // Meter auf dem Gesicht
            M(C(HAUT[nr]) * .72f, .55f * E(.030f, .014f, .020f, .013f)); M(C(0xb8604c), .22f * E(.040f, -.022f, .018f, .016f)); if (nr != 3) M(C(HAAR[nr]) * 1.2f, .17f * Weich(-.015f, -.060f, y) * Weich(.11f, .05f, ax)); // Augenhöhlen, Wangen, Bartschatten
            M(new Color(.86f, .84f, .80f), E(.030f, .011f, .0115f, .0055f)); M(new Color(.09f, .06f, .05f), E(.030f, .011f, .0052f, .0056f)); M(C(HAAR[nr]) * .8f, .85f * E(.031f, .026f, .018f, .0036f)); M(new Color(.50f, .22f, .19f), .8f * E(0, -.044f, .022f, .0050f)); M(C(HAUT[nr]) * .6f, .5f * E(0, -.018f, .013f, .004f)); return c;
        }
        float falten = 1 + .34f * f(9, 2.2f, 2) + .22f * f(5, 7, 3); if (n[0] != 'a') falten *= .80f + .20f * Weich(0, .18f, v); // Falten, unten dunkler
        if (n is "jeans" or "jeans2" or "khaki" or "schwarz" or "grau" or "oliv") { var c = C(n switch { "jeans" => 0x3f5878, "jeans2" => 0x232f42, "khaki" => 0x9a8a68, "oliv" => 0x4d4f38, "grau" => 0x5d5f63, _ => 0x1d1e21 }); if (n.StartsWith("jeans")) c = Color.Lerp(c, C(0x8da2bb), .45f * Mathf.Exp(-vorn * vorn * 90) * Weich(.25f, .5f, v)); return c * (falten * korn * (1 + .25f * f(7, 12, 5) * Weich(.45f, .3f, v))); }
        if (n == "schuh") return C(v < .3f ? 0xcfccc4 : 0x2a2c31) * korn; if (n == "schuh2") return C(v < .3f ? 0x3a2a1c : 0x6b4a30) * korn; if (n == "sohle") return C(0x1a1a1b); if (n == "brille") return C(0x0d0d10) * (1 + 1.5f * v);
        if (n == "flagge") return C(0xe9bd1e) * (1 + .35f * f(2, 5, 1)); if (n.StartsWith("kappe")) return C(KAPPE[nr]) * (korn * (1 + .15f * Mathf.Cos(u * 6 * 2 * Mathf.PI))) + (vorn < .05f && v > .35f && v < .6f ? new Color(.35f, .33f, .28f) : Color.black);
        if (n == "weste") { var c = C(0xe0641a) * falten; bool band = v > .22f && v < .32f || v > .45f && v < .55f || Mathf.Abs(vorn - .10f) < .022f && v > .5f; return band ? new Color(.72f, .74f, .72f) * korn : c * korn; }
        // Hemden und Ärmel
        var (a, b, m) = HEMD[nr]; Color A = C(a), B = C(b), h = A; bool arm = n[0] == 'a'; float hinten = Mathf.Abs(u - .75f), naht = Mathf.Min(vorn, hinten);
        if (m == 1) h = (int)(v * (arm ? 9 : 13)) % 2 == 0 ? A : B; else if (m == 2) { float kx = Mathf.Repeat(u * (arm ? 5 : 12), 1), ky = Mathf.Repeat(v * (arm ? 6 : 9), 1); h = Color.Lerp(A, B, (kx < .45f ? .5f : 0) + (ky < .45f ? .5f : 0)); if (Mathf.Abs(kx - .72f) < .05f || Mathf.Abs(ky - .72f) < .05f) h = Color.Lerp(h, new Color(.8f, .75f, .62f), .35f); }
        else if (m == 3) { float s = v + Mathf.Abs(naht) * 1.6f; h = s > .62f && s < .74f || v > .93f ? B : s < .30f ? A * .55f : A; if (!arm && naht < .055f && v > .48f && v < .66f && (Mathf.Abs(naht - .03f) < .017f || Mathf.Abs(v - .57f) < .02f)) h = B; }
        else if (m == 4) { if (!arm && vorn < .006f) h = new Color(.62f, .6f, .55f); else if (!arm && Mathf.Abs(vorn - .075f) < .012f && v > .2f && v < .36f) h = B; else if (v > .92f || !arm && v < .06f) h = B; }
        else if (m == 5) { if (!arm && vorn < .075f && v > .12f && v < .34f) h = Color.Lerp(A, B, .45f); if (!arm && Mathf.Abs(vorn - .012f) < .004f && v > .66f) h = new Color(.75f, .73f, .68f); if (arm ? v > .93f : v < .06f) h = B; }
        else if (m == 6 && !arm) { float dx = (u - .25f) * 7, dy = (v - .66f) * 5; float r = Mathf.Sqrt(dx * dx + dy * dy); if (r < .55f && (r > .42f || Mathf.Abs(dy - dx * .5f) < .13f)) h = B; if (hinten < .07f && v > .62f && v < .72f) h = B; }
        return h * (falten * korn);
    }

    // ---------- Figuren (1,76 m, Füße bei 0, Blick nach +z; Sitzende: Sitzfläche bei 0) ----------
    struct Typ { public int haut, haar, hemd, hose; public float breit, bauch; public bool frau, kurz, kappe, brille, sitzt, posten, bart; }
    static readonly string[] HOSE = { "jeans", "jeans2", "khaki", "schwarz", "grau", "oliv" };
    static readonly Typ[] TYPEN =
    {
        new() { haut = 0, haar = 0, hemd = 0, hose = 0, breit = 1, kappe = true }, new() { haut = 1, haar = 1, hemd = 1, hose = 3, breit = 1.02f, bauch = .035f, kurz = true, brille = true }, new() { haut = 3, haar = 3, hemd = 12, hose = 1, breit = .9f, frau = true }, new() { haut = 1, haar = 2, hemd = 3, hose = 2, breit = 1.05f, bauch = .02f, kappe = true, brille = true, kurz = true },
        new() { haut = 0, haar = 1, hemd = 2, hose = 0, breit = 1.08f, bauch = .06f, bart = true }, new() { haut = 3, haar = 1, hemd = 8, hose = 4, breit = .88f, frau = true, brille = true }, new() { haut = 2, haar = 2, hemd = 6, hose = 1, breit = 1, kurz = true }, new() { haut = 0, haar = 3, hemd = 7, hose = 3, breit = .98f, kappe = true },
        new() { haut = 1, haar = 0, hemd = 4, hose = 2, breit = 1.04f, bauch = .03f, sitzt = true, kappe = true }, new() { haut = 3, haar = 3, hemd = 5, hose = 0, breit = .88f, frau = true, sitzt = true, brille = true }, new() { haut = 0, haar = 1, hemd = 9, hose = 1, breit = 1, sitzt = true }, new() { haut = 2, haar = 2, hemd = 11, hose = 4, breit = 1.02f, sitzt = true, kurz = true, kappe = true },
        new() { haut = 1, haar = 2, hemd = 10, hose = 5, breit = 1.06f, bauch = .05f, sitzt = true, bart = true, brille = true }, new() { haut = 3, haar = 0, hemd = 13, hose = 0, breit = .9f, frau = true, sitzt = true, kurz = true },
        new() { haut = 0, haar = 0, hemd = 0, hose = 3, breit = 1.03f, bauch = .03f, sitzt = true, kappe = true, brille = true }, new() { haut = 1, haar = 1, hemd = 2, hose = 0, breit = 1.05f, sitzt = true, bart = true }, new() { haut = 3, haar = 1, hemd = 12, hose = 1, breit = .88f, frau = true, sitzt = true }, new() { haut = 0, haar = 3, hemd = 3, hose = 2, breit = 1, sitzt = true, kurz = true },
        new() { haut = 0, haar = 1, hemd = 6, hose = 3, breit = 1.02f, kappe = true, brille = true, posten = true },
    };
    const int STEHEND = 8, SITZEND = 10, POSTEN = 18;
    static Vector4 R(float y, float x, float z, float v = 0) => new(y, x, z, v);
    static Matrix4x4 Von(Vector3 a, Vector3 b) => Matrix4x4.TRS(a, Quaternion.FromToRotation(Vector3.up, b - a), Vector3.one);
    static void Ei(Form f, string m, Vector3 o, Vector3 r, int seg, int n, Quaternion? d = null) { var k = new Vector4[n + 1]; for (int i = 0; i <= n; i++) { float w = Mathf.PI * i / n, s = Mathf.Max(.004f, Mathf.Sin(w)); k[i] = R(-Mathf.Cos(w) * r.y, s * r.x, s * r.z); } f.Loft(m, k, seg, 1, Matrix4x4.TRS(o, d ?? Quaternion.identity, Vector3.one), 2, false); }

    static Mesh Rumpf(Typ t, bool fern, int nr)
    {
        var f = new Form(); int S(int s) => fern ? Mathf.Max(6, s / 2) : s; int fein = fern ? 1 : 2; float b = t.breit, h = t.sitzt ? .08f : .93f, neig = t.sitzt ? 7 : 0; string hose = HOSE[t.hose], hemd = t.posten ? "weste" : "hemd" + t.hemd, haut = "haut" + t.haut, schuh = nr % 3 == 0 ? "schuh2" : "schuh"; float hb = t.frau ? 1.08f : 1;
        foreach (int s in new[] { -1, 1 })
        {
            float ax = s * (nr % 2 == 0 ? .115f : .14f); Vector3 fuss;
            if (t.sitzt)
            {
                Vector3 hu = new(s * .085f, .075f, .02f), kn = new(s * (.10f + .05f * (nr % 3)), .085f, .46f), kno = new(s * (.10f + .03f * (nr % 2)), -.32f, .44f + .05f * (nr % 2)); f.Loft(hose, new[] { R(-.04f, .088f * b, .085f), R(.12f, .088f * b, .082f), R(.30f, .072f, .070f), R(.44f, .062f, .064f) }, S(12), fein, Von(hu, kn), 2, !fern); f.Loft(hose, new[] { R(-.03f, .062f, .064f), R(.10f, .062f, .064f), R(.26f, .058f, .062f), R(.39f, .060f, .066f) }, S(12), fein, Von(kn, kno), 2, !fern); fuss = kno;
            }
            else { Vector3 hu = new(s * .088f, h, 0), kno = new(ax, .085f, nr % 4 == 1 ? .05f * s : 0); f.Loft(hose, new[] { R(-.02f, .100f * b, .108f), R(.14f, .088f * b, .096f), R(.38f, .070f, .074f, .008f), R(.52f, .064f, .072f, -.006f), R(.70f, .058f, .066f, -.004f), R(.82f, .060f, .070f) }, S(14), fein, Von(hu, kno) * Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new(1, 1, -1)), 2, !fern); fuss = kno; }
            var sm = Matrix4x4.TRS(fuss + new Vector3(0, -.045f, -.01f), Quaternion.Euler(0, s * 9, 0) * Quaternion.Euler(90, 0, 0), new(1, 1, -1)); f.Loft(schuh, new[] { R(-.075f, .036f, .036f, .005f), R(-.03f, .043f, .048f, .008f), R(.06f, .046f, .040f, .0f), R(.13f, .050f, .030f, -.008f), R(.185f, .040f, .022f, -.013f) }, S(12), fein, sm, 2.6f); if (!fern) f.Loft("sohle", new[] { R(-.085f, .040f, .010f), R(.05f, .050f, .010f), R(.14f, .054f, .010f), R(.195f, .040f, .010f) }, 10, 1, sm * Matrix4x4.Translate(new(0, 0, -.034f)), 2.6f);
        }
        var ob = Matrix4x4.TRS(new(0, h, 0), Quaternion.Euler(neig, 0, 0), Vector3.one); float ba = t.bauch; f.Loft(hose, new[] { R(-.10f, .11f * b, .10f), R(-.03f, .172f * b * hb, .128f, -.006f), R(.06f, .165f * b * hb, .122f, -.002f) }, S(18), fein, ob, 2.3f, !fern);
        f.Loft(hemd, new[] { R(t.sitzt ? -.02f : -.085f, .186f * b * hb, .140f + ba * .5f, ba * .2f), R(.0f, .184f * b * hb, .137f + ba * .8f, ba * .4f), R(.08f, .170f * b, .126f + ba, ba * .5f), R(.18f, (t.frau ? .148f : .168f) * b, .118f + ba, ba * .5f), R(.30f, .178f * b, .124f + ba * .4f + (t.frau ? .012f : 0), .004f), R(.40f, .188f * b, .116f, -.002f), R(.47f, .165f * b, .096f, -.010f), R(.515f, .100f * b, .076f, -.012f), R(.535f, .066f, .064f, -.010f) }, S(20), fein, ob, 2.35f, !fern);
        if (!t.posten && HEMD[t.hemd].m == 5) f.Loft("aermel" + t.hemd, new[] { R(.44f, .10f, .05f, -.105f), R(.50f, .125f, .066f, -.082f), R(.55f, .098f, .060f, -.055f) }, S(14), fein, ob); // Kapuze
        f.Loft(haut, new[] { R(.50f, .056f, .058f, -.012f), R(.58f, .052f, .056f, -.004f), R(.63f, .050f, .056f, .004f) }, S(12), 1, ob, 2, false);
        // Kopf: Kinn .60, Scheitel .83
        var ko = ob * Matrix4x4.TRS(new(0, .690f, .014f), Quaternion.Euler(-neig - 2, 0, 0), Vector3.one * 1.03f); f.Loft("gesicht" + t.haut, new[] { R(-.118f, .012f, .014f, .046f), R(-.108f, .034f, .040f, .034f), R(-.080f, .053f, .066f, .018f), R(-.040f, .066f, .084f, .006f), R(.0f, .072f, .092f, .0f), R(.045f, .074f, .096f, -.004f), R(.085f, .064f, .084f, -.008f), R(.112f, .036f, .050f, -.012f), R(.12f, .004f, .006f, -.012f) }, S(20), fein, ko, 2.1f, false);
        if (!fern) { f.Loft(haut, new[] { R(-.012f, .0125f, .012f, .096f), R(.004f, .011f, .012f, .093f), R(.026f, .006f, .008f, .086f) }, 8, 2, ko * Matrix4x4.Translate(new(0, -.012f, .002f))); foreach (int s in new[] { -1, 1 }) f.Loft(haut, new[] { R(-.026f, .006f, .010f), R(.0f, .010f, .017f), R(.026f, .008f, .015f, -.004f) }, 8, 2, ko * Matrix4x4.TRS(new(s * .073f, .0f, -.006f), Quaternion.Euler(0, s * -18, 0), Vector3.one)); }
        string haar = "haar" + t.haar; if (t.kappe) { string kp = "kappe" + nr % 3; f.Loft(kp, new[] { R(.040f, .0775f, .100f, -.004f), R(.075f, .076f, .097f, -.006f), R(.108f, .060f, .077f, -.008f), R(.128f, .030f, .040f, -.010f), R(.133f, .004f, .005f, -.010f) }, S(18), fein, ko, 2.1f, false); f.Loft(kp, new[] { R(0, .070f, .005f), R(.045f, .066f, .005f, -.003f), R(.082f, .044f, .004f, -.009f) }, S(12), fein, ko * Matrix4x4.TRS(new(0, .047f, .074f), Quaternion.Euler(94, 0, 0), new(1, 1, -1)), 2.8f); f.Loft(haar, new[] { R(-.045f, .060f, .050f, -.050f), R(-.005f, .0755f, .070f, -.036f), R(.045f, .077f, .080f, -.024f) }, S(14), fein, ko, 2.1f, false); }
        else f.Loft(haar, t.frau ? new[] { R(-.20f, .060f, .026f, -.082f), R(-.13f, .078f, .046f, -.062f), R(-.05f, .080f, .066f, -.042f), R(.03f, .083f, .080f, -.028f), R(.085f, .076f, .090f, -.010f), R(.118f, .048f, .062f, -.012f), R(.134f, .006f, .008f, -.012f) } : new[] { R(-.060f, .056f, .046f, -.050f), R(-.02f, .074f, .066f, -.040f), R(.035f, .080f, .080f, -.026f), R(.072f, .077f, .094f, -.010f), R(.104f, .058f, .074f, -.010f), R(.126f, .026f, .034f, -.012f), R(.131f, .004f, .006f, -.012f) }, S(18), fein, ko, 2.15f, false);
        if (t.bart) f.Loft(haar, new[] { R(-.126f, .016f, .016f, .044f), R(-.108f, .040f, .046f, .033f), R(-.078f, .058f, .070f, .018f), R(-.052f, .064f, .076f, .008f) }, S(14), fein, ko, 2.1f, false);
        if (t.brille) f.Loft("brille", new[] { R(-.016f, .060f, .030f, .064f), R(.0f, .069f, .034f, .0655f), R(.016f, .070f, .034f, .0635f) }, S(16), 1, ko * Matrix4x4.Translate(new(0, .012f, .0f)), 2.6f);
        return Vereint(f, "Zuschauer " + nr + (fern ? " fern" : ""));
    }
    static Mesh Oberarm(Typ t, bool fern, int nr) { var f = new Form(); int s = fern ? 6 : 12; float b = t.frau ? .86f : 1; string a = "aermel" + t.hemd; f.Loft(a, new[] { R(-.035f, .046f * b, .050f * b), R(.03f, .062f * b, .064f * b), R(.10f, .055f * b, .058f * b), R(t.kurz ? .16f : .20f, .052f * b, .054f * b), R(t.kurz ? .19f : .285f, (t.kurz ? .055f : .046f) * b, (t.kurz ? .057f : .048f) * b) }, s, fern ? 1 : 2, null, 2, !fern); if (t.kurz) f.Loft("haut" + t.haut, new[] { R(.15f, .044f * b, .046f * b), R(.23f, .040f * b, .042f * b), R(.285f, .037f * b, .040f * b) }, s, fern ? 1 : 2, null, 2, !fern); return Vereint(f, "Oberarm " + nr); }
    static Mesh Unterarm(Typ t, bool fern, int nr, bool flagge)
    {
        var f = new Form(); int s = fern ? 6 : 12, fe = fern ? 1 : 2; float b = t.frau ? .86f : 1; string h = "haut" + t.haut; if (t.kurz) f.Loft(h, new[] { R(-.012f, .038f * b, .040f * b), R(.06f, .042f * b, .042f * b), R(.15f, .034f * b, .034f * b), R(.235f, .024f * b, .027f * b) }, s, fe, null, 2, !fern); else { f.Loft("aermel" + t.hemd, new[] { R(-.012f, .046f * b, .048f * b), R(.06f, .048f * b, .049f * b), R(.16f, .041f * b, .042f * b), R(.225f, .036f * b, .038f * b) }, s, fe, null, 2, !fern); f.Loft(h, new[] { R(.20f, .024f, .026f), R(.24f, .025f, .028f) }, s, 1, null, 2, false); }
        f.Loft(h, flagge ? new[] { R(.235f, .026f, .028f), R(.275f, .040f, .034f), R(.315f, .038f, .034f), R(.335f, .026f, .026f) } : new[] { R(.235f, .017f, .027f), R(.27f, .019f, .040f), R(.315f, .017f, .042f), R(.365f, .012f, .036f, .004f), R(.405f, .008f, .024f, .006f) }, s, fe, null, 2.5f); if (!fern && !flagge) f.Loft(h, new[] { R(0, .012f, .012f), R(.035f, .011f, .011f), R(.062f, .008f, .008f) }, 8, 1, Von(new(0, .265f, .030f), new(0, .318f, .070f)));
        if (flagge) { f.Loft("kappe2", new[] { R(-.14f, .011f, .011f), R(.95f, .011f, .011f) }, 6, 1, Matrix4x4.TRS(new(0, .295f, 0), Quaternion.Euler(-12, 0, 0), Vector3.one)); f.Loft("flagge", new[] { R(.0f, .25f, .003f, 0), R(.14f, .25f, .003f, .035f), R(.28f, .245f, .003f, -.025f), R(.42f, .25f, .003f, .03f), R(.58f, .24f, .003f, -.02f) }, 8, fern ? 1 : 3, Matrix4x4.TRS(new(0, .97f, -.145f), Quaternion.Euler(-12, 0, 0) * Quaternion.Euler(0, 0, -90) * Quaternion.Euler(0, 0, 0), Vector3.one), 5); }
        return Vereint(f, "Unterarm " + nr);
    }
    /// Alle Stoffe einer Figur auf das gemeinsame Bild legen: ein Netz, ein Material
    static Mesh Vereint(Form f, string name)
    {
        var m = f.AlsMesh(name, out var mats); var u = m.uv; var alle = new List<int>(); var fertig = new bool[u.Length]; for (int s = 0; s < mats.Length; s++)
        {
            int z = Array.IndexOf(ZELLEN, mats[s]); if (z < 0) throw new Exception("Zelle fehlt: " + mats[s]); var t = m.GetTriangles(s); alle.AddRange(t); foreach (int i in t) { if (fertig[i]) continue; fertig[i] = true; u[i] = new((z % Z + .03f + .94f * Mathf.Clamp01(u[i].x)) / Z, (z / Z + .03f + .94f * Mathf.Clamp01(u[i].y)) / Z); }
        }
        m.subMeshCount = 1; m.SetTriangles(alle, 0); m.SetUVs(0, u); m.RecalculateBounds(); return m;
    }
    public static Zuschauer.Koerper[] Koerper(Func<Mesh, Mesh> lege) => TYPEN.Select((t, i) =>
    {
        float h = t.sitzt ? .08f : .93f; var links = lege(Unterarm(t, false, i, false)); var linksFern = lege(Unterarm(t, true, i, false));
        return new Zuschauer.Koerper { rumpf = lege(Rumpf(t, false, i)), rumpfFern = lege(Rumpf(t, true, i)), oben = lege(Oberarm(t, false, i)), obenFern = lege(Oberarm(t, true, i)), unten2 = links, unten2Fern = linksFern, unten = t.posten ? lege(Unterarm(t, false, i, true)) : links, untenFern = t.posten ? lege(Unterarm(t, true, i, true)) : linksFern, schulter = new(.172f * t.breit, h + .435f, t.sitzt ? .045f : -.004f) };
    }).ToArray();

    // ---------- Plätze ----------
    public static Zuschauer.Person[] Leute(Strecke T, Bewuchs plan)
    {
        var z = new Zufall(77); var o = new List<Zuschauer.Person>(); var baum = plan.alle.Where(p => p.art != Art.Farn).ToList(); int letzter = -1; int Wer(int von, int n) { int k; do k = von + z.I(0, n); while (k == letzter); return letzter = k; }
        void Hin(Vector3 p, float yaw, int k, Zuschauer.Haltung h) { bool kind = h != Zuschauer.Haltung.Sitzen && h != Zuschauer.Haltung.Posten && z.Ja(.09f); o.Add(new() { ort = p, yaw = yaw + z.Z(-.22f, .22f), groesse = kind ? z.Z(.68f, .8f) : (TYPEN[k].frau ? .95f : 1) * z.Z(.95f, 1.05f), koerper = k, haltung = h }); }
        foreach (var p in Bewuchs.Lager(T))
        {
            Vector3 vorn = new(Mathf.Sin(p.yaw), 0, Mathf.Cos(p.yaw)), seit = new(Mathf.Cos(p.yaw), 0, -Mathf.Sin(p.yaw)); Vector3 O(float x, float y, float v) => p.ort + seit * x + Vector3.up * y + vorn * v;
            if (p.was == Bewuchs.Bau.Tribuene) for (int r = 0; r < 6; r++) for (float x = -4.0f; x < 4.1f; x += .58f) { if (!z.Ja(r == 0 ? .30f : .52f)) continue; float y = .45f + r * .42f, v = 1.6f - r * .78f; Hin(O(x + z.Z(-.06f, .06f), y + .425f, v - .08f), p.yaw, Wer(STEHEND, SITZEND), Zuschauer.Haltung.Sitzen); } // Maße wie MotocrossKulisse.Tribuene
            else if (p.was == Bewuchs.Bau.Posten) Hin(p.ort, p.yaw, POSTEN, Zuschauer.Haltung.Posten);
            else if (p.was == Bewuchs.Bau.Zaun)
            {
                float dicht = Bewuchs.Rausch(p.ort.x * .06f, p.ort.z * .06f, 55); for (int reihe = 0; reihe < 2; reihe++) for (int i = 0; i < 2; i++)
                {
                    if (!z.Ja(Mathf.Clamp01((dicht - .30f) * 2.6f) * (reihe == 0 ? .85f : .35f))) continue; var q = O((i - .5f) * 1.12f + z.Z(-.22f, .22f), 0, reihe == 0 ? -.42f - z.Z(0, .22f) : -1.25f - z.Z(0, .5f)); if (T.lat[T.Zelle(q.x, q.z)] < T.W + 5 || baum.Any(b => (b.x - q.x) * (b.x - q.x) + (b.z - q.z) * (b.z - q.z) < 1.4f)) continue;
                    q.y = T.Sicht(q.x, q.z); Hin(q, p.yaw, Wer(0, STEHEND), reihe == 0 && z.Ja(.4f) ? Zuschauer.Haltung.Gelaender : (Zuschauer.Haltung)z.I(0, 6) is var h && h == Zuschauer.Haltung.Gelaender ? Zuschauer.Haltung.Haengend : h);
                }
            }
        }
        return o.ToArray();
    }

#if !OHNE_UNITY
    public static Zuschauer Bauen(Transform welt, Strecke T, Bewuchs plan, string aus, Transform rad, Func<Mesh, Mesh> lege)
    {
        string p = aus + "/Texturen/zuschauer.png"; var t = new Texture2D(G, G, TextureFormat.RGB24, false); t.SetPixels32(Bild()); System.IO.File.WriteAllBytes(p, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t); UnityEditor.AssetDatabase.ImportAsset(p);
        var m = Stoffe.Lit("zuschauer", new Stoffe.Satz { farbe = Stoffe.Tex(p, klemmen: true, strom: false) }, 1, Color.white, 0, .22f); var o = new GameObject("Zuschauer"); o.transform.SetParent(welt, false); var z = o.AddComponent<Zuschauer>(); z.stoff = m; z.rad = rad; z.koerper = Koerper(lege); z.leute = Leute(T, plan); Debug.Log($"STRASSE Zuschauer: {z.leute.Length}"); return z;
    }
#endif
}
