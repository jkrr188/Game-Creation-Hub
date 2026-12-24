using Newtonsoft.Json.Linq;
using UnityEngine;

/// Möbel für begehbare Häuser. Rücken bei z = 0, Front nach +Z, Ursprung am Boden in der Mitte (wie src/kit/bau/moebel.js).
/// Gleiche Angaben ergeben dasselbe Netz, der Aufrufer legt jedes nur einmal ab (Schluessel).
public static class Moebel
{
    static float F(JToken m, string k, float sonst) => (float?)m[k] ?? sonst;
    static string S(JToken m, string k, string sonst) => "in_" + ((string)m[k] ?? sonst);

    /// Alles, was das Aussehen bestimmt; vom Startwert bleiben zwei Fassungen
    public static string Schluessel(JToken m)
    {
        string s = (string)m["art"]; foreach (var k in new[] { "w", "d", "h", "stoff", "kissen", "farbe", "holz", "front", "platte", "rahmen", "muster", "decke", "kopf", "stuehle" }) if (m[k] != null) s += " " + (m[k].Type == JTokenType.Float ? ((float)m[k]).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : (string)m[k]);
        return "Möbel " + s + " " + ((int?)m["seed"] ?? 0) % 2;
    }
    /// Hält Kugeln und Körper auf (Breite, Höhe, Tiefe); null = nur Bild
    public static Vector3? Kollider(JToken m) => (string)m["art"] switch
    {
        "sofa" => new(F(m, "w", 2.4f), .8f, .95f), "sessel" => new(.95f, .85f, .9f), "tvboard" => new(F(m, "w", 1.8f), .55f, .42f), "regal" => new(F(m, "w", .9f), F(m, "h", 2), .34f), "bett" => new(F(m, "w", 1.8f), .62f, 2.1f),
        "kleiderschrank" => new(F(m, "w", 2), 2.1f, .62f), "kommode" => new(1.1f, .85f, .46f), "kueche" => new(F(m, "w", 3.6f), .92f, .62f), "badewanne" => new(1.75f, .58f, .78f), "waschmaschine" => new(.6f, .85f, .6f), "waschtisch" => new(.8f, .85f, .48f),
        "schreibtisch" => new(F(m, "w", 1.3f), .76f, .65f), "esstisch" => new(F(m, "w", 1.6f), .76f, F(m, "d", .9f)), "toilette" => new(.4f, .78f, .66f), "kartons" => new(.9f, .8f, .6f), "regalMetall" => new(1, 1.9f, .45f), _ => null,
    };
    /// Bilder, Lampen und Tische sitzen in der Mitte statt mit dem Rücken an der Wand
    public static bool Mittig(JToken m) => (string)m["art"] is "esstisch" or "couchtisch" or "teppich" or "deckenlampe";

    public static Netz Baue(JToken m)
    {
        var N = new Netz(); var z = new Zufall(31 + ((int?)m["seed"] ?? 0) % 2); float w = F(m, "w", 1);
        void K(string mat, float x, float y, float zz, float b, float h, float t, float f = .008f) => N.Kasten(mat, new(x, y, zz), new(b, h, t), f);
        void Beine(string mat, float b, float t, float h, float r = .02f, float zm = 0) { foreach (var x in new[] { -1, 1 }) foreach (var q in new[] { -1, 1 }) N.Rohr(mat, new(x * b, 0, zm + q * t), new(x * b, h, zm + q * t), r * .7f, r, 8); }
        void Griff(float x, float y, float zz, float l = .12f) { N.Rohr("in_metall", new(x - l / 2, y, zz + .025f), new(x + l / 2, y, zz + .025f), .006f, -1, 6, true); foreach (var s in new[] { -1, 1 }) N.Rohr("in_metall", new(x + s * l * .4f, y, zz), new(x + s * l * .4f, y, zz + .025f), .004f, -1, 5); }
        void Buecher(float x0, float x1, float y, float tief)
        {
            for (float x = x0; x < x1 - .05f;) { float b = z.Z(.018f, .05f), h = z.Z(.17f, .26f); if (z.Ja(.12f)) { x += z.Z(.05f, .18f); continue; } K(z.Aus("in_stoff_rot", "in_stoff_blau", "in_stoff_gruen", "in_leder", "in_stoff_beige", "in_lack_anthrazit"), x + b / 2, y + h / 2, tief, b * .94f, h, .16f, .003f); x += b; }
        }
        switch ((string)m["art"])
        {
            case "sofa": case "sessel":
            {
                bool sofa = (string)m["art"] == "sofa"; if (!sofa) w = .9f; string st = S(m, "stoff", "stoff_grau"), ki = S(m, "kissen", "stoff_beige"); int n = sofa ? 3 : 1; float innen = w - .4f;
                K(st, 0, .24f, .47f, w - .04f, .22f, .84f, .04f); K(st, 0, .56f, .13f, w - .04f, .56f, .22f, .07f); foreach (var s in new[] { -1, 1 }) K(st, s * (w / 2 - .1f), .42f, .47f, .2f, .5f, .9f, .07f);
                for (int i = 0; i < n; i++) { float x = -innen / 2 + innen * (i + .5f) / n; K(st, x, .42f, .54f, innen / n - .015f, .17f, .7f, .05f); N.Push(Matrix4x4.TRS(new(x, .67f, .27f), Quaternion.Euler(-12, 0, 0), Vector3.one)); K(st, 0, 0, 0, innen / n - .03f, .42f, .17f, .06f); N.Pop(); }
                foreach (var s in sofa ? new[] { -1, 1 } : new[] { 1 }) { N.Push(Matrix4x4.TRS(new(s * (innen / 2 - .2f), .64f, .42f), Quaternion.Euler(-22, s * -14, s * 8), Vector3.one)); K(ki, 0, 0, 0, .42f, .4f, .13f, .055f); N.Pop(); }
                Beine("in_holz_dunkel", w / 2 - .1f, .34f, .13f, .022f, .47f); break;
            }
            case "couchtisch": K("in_eiche", 0, .4f, 0, 1.1f, .04f, .6f); K("in_eiche", 0, .16f, 0, .94f, .025f, .46f); Beine("in_metall_dunkel", .5f, .25f, .39f); for (int i = 0; i < 3; i++) K(z.Aus("in_stoff_rot", "in_stoff_blau", "in_leder"), -.25f + z.Z(-.03f, .03f), .43f + i * .022f, .05f, .24f, .02f, .17f, .003f); N.Rohr("in_keramik", new(.24f, .42f, -.08f), new(.24f, .51f, -.08f), .035f, .042f, 14, true); break;
            case "esstisch":
            {
                w = F(m, "w", 1.6f); float d = F(m, "d", .9f); int n = (int)F(m, "stuehle", 4); K("in_eiche", 0, .74f, 0, w, .04f, d, .01f); K("in_eiche", 0, .68f, 0, w - .2f, .08f, d - .2f); Beine("in_eiche", w / 2 - .08f, d / 2 - .08f, .72f, .035f);
                for (int i = 0; i < n; i++) { int s = i % 2 == 0 ? 1 : -1; float x = n > 2 ? (i / 2 * 2 - 1) * w * .24f : 0; N.Push(Matrix4x4.TRS(new(x + z.Z(-.05f, .05f), 0, s * (d / 2 + z.Z(.1f, .3f))), Quaternion.Euler(0, (s > 0 ? 180 : 0) + z.Z(-16, 16), 0), Vector3.one)); Stuhl(); N.Pop(); }
                N.Rohr("in_keramik", new(0, .76f, 0), new(0, .82f, 0), .07f, .13f, 18, true); for (int i = 0; i < 2; i++) N.Rohr("in_keramik", new(-w * .3f + i * w * .6f, .76f, .16f), new(-w * .3f + i * w * .6f, .775f, .16f), .11f, .13f, 18, true); break;
            }
            case "tvboard": K("in_holz_dunkel", 0, .28f, .21f, w, .36f, .4f); foreach (var s in new[] { -1, 1 }) { K("in_eiche", s * w / 4, .28f, .418f, w / 2 - .03f, .31f, .02f); Griff(s * w / 4, .36f, .428f); } Beine("in_metall_dunkel", w / 2 - .1f, .14f, .1f, .015f, .2f); K("kunststoff", 0, .48f, .2f, .5f, .02f, .2f); K("kunststoff", 0, .53f, .18f, .08f, .1f, .03f); K("kunststoff", 0, .88f, .18f, 1.2f, .7f, .04f, .01f); N.Flaeche("in_bildschirm", new(-.58f, .55f, .202f), new(-.58f, 1.21f, .202f), new(.58f, 1.21f, .202f), new(.58f, .55f, .202f), Vector3.forward); break;
            case "regal":
            {
                string hz = S(m, "holz", "holz_mittel"); float h = F(m, "h", 2); int n = Mathf.RoundToInt(h / .38f); foreach (var s in new[] { -1, 1 }) K(hz, s * (w / 2 - .012f), h / 2, .15f, .024f, h, .3f, .004f); K(hz, 0, h / 2, .008f, w, h, .014f, .002f);
                for (int i = 0; i <= n; i++) { float y = .04f + i * (h - .06f) / n; K(hz, 0, y, .15f, w - .03f, .022f, .29f, .003f); if (i < n) { if (z.Ja(.78f)) Buecher(-w / 2 + .05f, w / 2 - (z.Ja(.4f) ? .35f : .05f), y + .011f, .13f); else N.Rohr("in_keramik", new(z.Z(-.2f, .2f), y + .01f, .15f), new(0, y + .2f, .15f), .06f, .04f, 14, true); } } break;
            }
            case "regalMetall": foreach (var s in new[] { -1, 1 }) foreach (var q in new[] { .03f, .42f }) K("in_metall", s * .48f, .95f, q, .03f, 1.9f, .03f, .003f); for (int i = 0; i < 5; i++) { K("in_metall", 0, .1f + i * .44f, .22f, 1, .025f, .44f, .004f); if (i < 4 && z.Ja(.8f)) K("in_karton", z.Z(-.2f, .2f), .27f + i * .44f, .22f, .45f, .3f, .34f, .004f); } break;
            case "stehlampe": N.Rohr("in_metall_dunkel", new(0, 0, .25f), new(0, .03f, .25f), .15f, .14f, 20, true); N.Rohr("in_metall_dunkel", new(0, .03f, .25f), new(0, 1.5f, .25f), .012f, -1, 10); Schirm(new(0, 1.38f, .25f), .2f, .14f, .27f); break;
            case "deckenlampe":
            {
                float h = F(m, "h", 2.78f); int a = (int)F(m, "muster", 0); if (a == 1) { N.Rohr("in_metall", new(0, h, 0), new(0, h - .03f, 0), .19f, -1, 24, true); N.Rohr("in_lampe", new(0, h - .03f, 0), new(0, h - .09f, 0), .18f, .12f, 24, true); break; }
                N.Rohr("in_metall_dunkel", new(0, h, 0), new(0, h - .04f, 0), .05f, -1, 14, true); N.Rohr("kabel", new(0, h - .04f, 0), new(0, h - .5f, 0), .004f, -1, 5); if (a == 2) Schirm(new(0, h - .72f, 0), .24f, .18f, .24f); else { N.Rohr("in_metall_dunkel", new(0, h - .48f, 0), new(0, h - .66f, 0), .04f, .19f, 24); N.Rohr("in_lack_weiss", new(0, h - .485f, 0), new(0, h - .659f, 0), .036f, .186f, 24); N.Rohr("in_lampe", new(0, h - .56f, 0), new(0, h - .64f, 0), .035f, .045f, 14, true); } break;
            }
            case "teppich": { float d = F(m, "d", 1.7f); K(S(m, "farbe", "teppich_beige"), 0, .008f, 0, w, .014f, d, .004f); foreach (var s in new[] { -1, 1 }) { K("in_stoff_beige", 0, .0165f, s * (d / 2 - .12f), w - .2f, .004f, .03f, 0); K("in_stoff_beige", s * (w / 2 - .12f), .0165f, 0, .03f, .004f, d - .2f, 0); } break; }
            case "pflanze":
                N.Rohr("in_topf", new(0, 0, .25f), new(0, .3f, .25f), .12f, .17f, 18, true); K("schutt", 0, .29f, .25f, .2f, .02f, .2f, .005f); for (int i = 0; i < 16; i++) { float a = i * 2.4f, l = z.Z(.35f, .75f), nei = z.Z(.15f, .5f); var r = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var p = new Vector3(0, .3f, .25f); var q = p + r * l * nei * .5f + Vector3.up * l * .7f; var e = p + r * l * nei + Vector3.up * l * .85f; var quer = Vector3.Cross(r, Vector3.up) * z.Z(.03f, .06f); N.Rohr("in_blatt", p, q, .005f, -1, 5); foreach (var o in new[] { Vector3.up, Vector3.down }) { N.Flaeche("in_blatt", q - r * .08f, q + quer, e, q - quer, o); } } break;
            case "bild": { float h = F(m, "h", .7f), y = F(m, "y", 1.55f); int a = (int)F(m, "muster", 0); K(S(m, "rahmen", "holz_dunkel"), 0, y, .015f, w, h, .028f, .006f); N.Flaeche("in_bild" + a % 4, new(-w / 2 + .05f, y - h / 2 + .05f, .031f), new(-w / 2 + .05f, y + h / 2 - .05f, .031f), new(w / 2 - .05f, y + h / 2 - .05f, .031f), new(w / 2 - .05f, y - h / 2 + .05f, .031f), Vector3.forward, new Rect(0, 0, 1, 1)); break; }
            case "heizkoerper": { float h = F(m, "h", .55f); int n = Mathf.RoundToInt(w / .07f); for (int i = 0; i < n; i++) K("in_lack_weiss", -w / 2 + (i + .5f) * w / n, .12f + h / 2, .08f, w / n - .014f, h, .09f, .016f); foreach (var y in new[] { .17f, h + .07f }) N.Rohr("in_lack_weiss", new(-w / 2, y, .08f), new(w / 2, y, .08f), .02f, -1, 8, true); N.Rohr("in_metall", new(w / 2 - .02f, 0, .08f), new(w / 2 - .02f, .17f, .08f), .01f, -1, 6); break; }
            case "bett":
            {
                string de = S(m, "decke", "bettwaesche"), ko = S(m, "kopf", "holz_dunkel"); w = F(m, "w", 1.8f); K("in_holz_dunkel", 0, .2f, 1.03f, w, .2f, 2.02f, .015f); K(ko, 0, .55f, .04f, w + .04f, .95f, .08f, .03f); K("in_bettwaesche", 0, .37f, 1.05f, w - .06f, .2f, 1.94f, .06f);
                K(de, 0, .45f, 1.36f, w + .02f, .13f, 1.32f, .055f); K(de, z.Z(-.1f, .1f), .5f, .78f, w * .96f, .09f, .26f, .04f); int n = w > 1.3f ? 2 : 1; for (int i = 0; i < n; i++) { N.Push(Matrix4x4.TRS(new(n > 1 ? (i - .5f) * w * .48f : 0, .53f, .33f), Quaternion.Euler(-14, z.Z(-7, 7), 0), Vector3.one)); K("in_bettwaesche", 0, 0, 0, .66f, .14f, .42f, .065f); N.Pop(); } Beine("in_holz_dunkel", w / 2 - .08f, .9f, .1f, .03f, 1.03f); break;
            }
            case "nachttisch": K("in_holz_mittel", 0, .3f, .2f, .45f, .36f, .38f); K("in_holz_mittel", 0, .34f, .395f, .41f, .16f, .015f); Griff(0, .34f, .402f); Beine("in_metall_dunkel", .19f, .15f, .12f, .012f, .2f); N.Rohr("in_metall_dunkel", new(-.05f, .48f, .18f), new(-.05f, .66f, .18f), .012f, -1, 8); Schirm(new(-.05f, .62f, .18f), .11f, .08f, .16f); break;
            case "kleiderschrank": { string c = S(m, "farbe", "holz_mittel"); int n = w > 1.5f ? 3 : 2; K(c, 0, 1.05f, .29f, w, 2.1f, .56f, .008f); for (int i = 0; i < n; i++) { float x = -w / 2 + (i + .5f) * w / n; K(c, x, 1.08f, .58f, w / n - .012f, 1.98f, .02f, .006f); N.Rohr("in_metall", new(x + w / n * .4f, .95f, .605f), new(x + w / n * .4f, 1.25f, .605f), .007f, -1, 6, true); } K("in_metall_dunkel", 0, .04f, .27f, w - .04f, .08f, .5f); K("in_karton", -w * .22f, 2.22f, .28f, .5f, .24f, .4f, .006f); break; }
            case "kommode": { string c = S(m, "farbe", "nussbaum"); K(c, 0, .46f, .22f, 1.1f, .74f, .42f); for (int i = 0; i < 3; i++) foreach (var s in new[] { -1, 1 }) { K(c, s * .27f, .22f + i * .235f, .438f, .52f, .215f, .02f, .006f); Griff(s * .27f, .24f + i * .235f, .448f); } Beine("in_metall_dunkel", .48f, .16f, .09f, .015f, .22f); N.Rohr("in_keramik", new(.3f, .83f, .2f), new(.3f, 1.05f, .2f), .07f, .035f, 16, true); Buecher(-.45f, -.2f, .83f, .2f); break; }
            case "schreibtisch": w = F(m, "w", 1.3f); K("in_eiche", 0, .73f, .32f, w, .035f, .64f); K("in_lack_weiss", w / 2 - .22f, .42f, .32f, .4f, .56f, .56f); for (int i = 0; i < 3; i++) Griff(w / 2 - .22f, .27f + i * .18f, .6f); foreach (var q in new[] { .06f, .58f }) N.Rohr("in_metall_dunkel", new(-w / 2 + .06f, 0, q), new(-w / 2 + .06f, .72f, q), .018f, -1, 8); K("kunststoff", -.15f, 1.0f, .16f, .56f, .34f, .03f, .008f); N.Flaeche("in_bildschirm", new(-.41f, .85f, .177f), new(-.41f, 1.15f, .177f), new(.11f, 1.15f, .177f), new(.11f, .85f, .177f), Vector3.forward); K("kunststoff", -.15f, .79f, .16f, .05f, .12f, .03f); K("kunststoff", -.15f, .757f, .4f, .42f, .018f, .14f, .004f); N.Push(Matrix4x4.TRS(new(-.1f, 0, .95f), Quaternion.Euler(0, 180 + z.Z(-35, 35), 0), Vector3.one)); Stuhl(); N.Pop(); break;
            case "spielkiste": K("in_holz_hell", 0, .18f, .2f, .7f, .34f, .4f); foreach (var c in new[] { "in_stoff_rot", "in_stoff_blau", "in_stoff_gruen", "in_teppich_rot" }) K(c, z.Z(-.25f, .25f), .4f, z.Z(.1f, .3f), .12f, .12f, .12f, .012f); for (int i = 0; i < 5; i++) K(z.Aus("in_stoff_rot", "in_stoff_blau", "in_stoff_gruen"), z.Z(-.6f, .6f), .04f, z.Z(.55f, 1.0f), .08f, .08f, .08f, .008f); break;
            case "kueche":
            {
                string fr = S(m, "front", "lack_weiss"), pl = S(m, "platte", "eiche"); w = F(m, "w", 3.6f); int n = Mathf.Max(2, Mathf.RoundToInt(w / .6f)); float b = w / n; K("in_metall_dunkel", 0, .05f, .28f, w - .02f, .1f, .5f); K("in_lack_weiss", 0, .49f, .29f, w, .78f, .56f, .003f); K(pl, 0, .9f, .31f, w + .02f, .04f, .63f, .006f); K("in_fliesen_weiss", 0, 1.17f, .006f, w, .5f, .012f, 0);
                for (int i = 0; i < n; i++) { float x = -w / 2 + b * (i + .5f); bool herd = i == n / 2; if (herd) { K("kunststoff", x, .49f, .58f, b - .01f, .76f, .02f, .005f); N.Flaeche("in_bildschirm", new(x - b * .36f, .25f, .592f), new(x - b * .36f, .62f, .592f), new(x + b * .36f, .62f, .592f), new(x + b * .36f, .25f, .592f), Vector3.forward); Griff(x, .7f, .59f, b * .7f); K("in_bildschirm", x, .923f, .31f, b - .04f, .008f, .5f, .002f); }
                    else { K(fr, x, .49f, .58f, b - .01f, .76f, .02f, .005f); Griff(x, .8f, .59f, b * .5f); } if (i != n / 2) { K("in_lack_weiss", x, 1.82f, .16f, b, .72f, .32f, .003f); K(fr, x, 1.82f, .33f, b - .01f, .7f, .02f, .005f); Griff(x, 1.53f, .34f, b * .5f); } else K("in_metall", x, 1.6f, .2f, b - .02f, .08f, .38f, .01f); }
                float sx = -w / 2 + b * .9f; K("in_metall", sx, .921f, .31f, .5f, .006f, .4f, .002f); K("in_metall_dunkel", sx, .925f, .31f, .42f, .004f, .32f, 0); N.Rohr("chrom", new(sx, .92f, .08f), new(sx, 1.2f, .08f), .013f, -1, 10); N.Rohr("chrom", new(sx, 1.2f, .08f), new(sx, 1.17f, .26f), .011f, -1, 10, true); N.Rohr("in_keramik", new(w / 2 - .3f, .92f, .25f), new(w / 2 - .3f, 1.1f, .25f), .08f, .07f, 16, true); break;
            }
            case "badewanne": K("in_keramik", 0, .28f, .385f, 1.7f, .54f, .75f, .06f); K("in_wasser", 0, .553f, .385f, 1.42f, .006f, .5f, .002f); foreach (var s in new[] { -1, 1 }) K("in_keramik", 0, .565f, .385f + s * .32f, 1.7f, .035f, .11f, .016f); foreach (var s in new[] { -1, 1 }) K("in_keramik", s * .78f, .565f, .385f, .14f, .035f, .75f, .016f); N.Rohr("chrom", new(-.4f, .75f, 0), new(-.4f, .75f, .16f), .018f, -1, 10, true); N.Rohr("chrom", new(-.5f, .75f, .05f), new(-.3f, .75f, .05f), .015f, -1, 10, true); break;
            case "toilette": K("in_keramik", 0, .6f, .09f, .38f, .36f, .17f, .025f); N.Rohr("in_keramik", new(0, 0, .36f), new(0, .3f, .38f), .13f, .18f, 20); N.Rohr("in_keramik", new(0, .3f, .38f), new(0, .4f, .4f), .18f, .21f, 22, true); N.Rohr("in_lack_weiss", new(0, .4f, .4f), new(0, .435f, .4f), .215f, .21f, 22, true); K("in_metall", 0, .79f, .09f, .06f, .015f, .04f, .004f); break;
            case "waschtisch": K("in_lack_weiss", 0, .42f, .22f, .72f, .5f, .4f); foreach (var s in new[] { -1, 1 }) { K("in_lack_weiss", s * .18f, .42f, .43f, .345f, .47f, .018f, .005f); Griff(s * .18f, .58f, .439f); } K("in_keramik", 0, .74f, .24f, .8f, .14f, .47f, .035f); K("in_metall_dunkel", 0, .812f, .26f, .48f, .004f, .28f, 0); N.Rohr("chrom", new(0, .8f, .06f), new(0, .98f, .06f), .014f, -1, 10); N.Rohr("chrom", new(0, .98f, .06f), new(0, .95f, .19f), .012f, -1, 10, true); K("in_metall", 0, 1.55f, .012f, .72f, .82f, .02f, .005f); N.Flaeche("in_spiegel", new(-.34f, 1.16f, .024f), new(-.34f, 1.94f, .024f), new(.34f, 1.94f, .024f), new(.34f, 1.16f, .024f), Vector3.forward); break;
            case "waschmaschine": K("in_lack_weiss", 0, .43f, .3f, .6f, .85f, .58f, .015f); N.Rohr("in_metall", new(0, .42f, .59f), new(0, .42f, .612f), .19f, .18f, 26, true); N.Rohr("in_bildschirm", new(0, .42f, .611f), new(0, .42f, .62f), .15f, .13f, 26, true); K("in_metall_dunkel", .12f, .78f, .592f, .28f, .06f, .006f, .002f); N.Rohr("in_metall", new(-.18f, .78f, .59f), new(-.18f, .78f, .615f), .025f, -1, 14, true); break;
            case "garderobe": K("in_eiche", 0, 1.7f, .015f, .9f, .12f, .025f); for (int i = 0; i < 5; i++) { float x = -.36f + i * .18f; N.Rohr("in_metall_dunkel", new(x, 1.69f, .02f), new(x, 1.71f, .1f), .008f, -1, 6, true); if (i % 2 == 0) { string st = z.Aus("in_leder", "in_stoff_blau", "in_stoff_grau", "in_stoff_gruen"); K(st, x, 1.28f, .1f, .34f, .78f, .13f, .05f); foreach (var s in new[] { -1, 1 }) K(st, x + s * .17f, 1.24f, .1f, .09f, .62f, .1f, .04f); } } K("in_eiche", 0, .36f, .17f, .9f, .03f, .3f); foreach (var s in new[] { -1, 1 }) { K("in_eiche", s * .42f, .18f, .17f, .03f, .35f, .28f); foreach (var q in new[] { -.05f, .05f }) K("in_leder", s * .2f + q, .05f, .17f, .085f, .09f, .27f, .03f); } break;
            case "muelleimer": N.Rohr("in_metall", new(0, 0, .16f), new(0, .42f, .16f), .11f, .13f, 20, true); N.Rohr("in_metall_dunkel", new(0, .42f, .16f), new(0, .45f, .16f), .133f, .1f, 20, true); break;
            case "kartons": K("in_karton", -.2f, .2f, .28f, .5f, .4f, .4f, .005f); K("in_karton", .28f, .15f, .26f, .4f, .3f, .36f, .005f); K("in_karton", -.12f, .53f, .27f, .42f, .26f, .34f, .005f); break;
            default: Debug.LogWarning("MÖBEL unbekannt: " + (string)m["art"]); break;
        }
        return N;

        void Stuhl()
        {   // Sitz mittig, Lehne bei −Z
            K("in_holz_hell", 0, .45f, 0, .42f, .03f, .42f, .008f); foreach (var s in new[] { -1, 1 }) { N.Rohr("in_holz_hell", new(s * .18f, 0, .18f), new(s * .17f, .44f, .17f), .014f, .018f, 8); N.Rohr("in_holz_hell", new(s * .18f, 0, -.2f), new(s * .17f, .9f, -.22f), .016f, .015f, 8, true); } foreach (var y in new[] { .62f, .8f }) K("in_holz_hell", 0, y, -.21f, .34f, .09f, .018f, .006f);
        }
        void Schirm(Vector3 p, float unten, float oben, float h)
        {   // Stoffschirm, von innen hell
            N.Rohr("in_schirm", p, p + Vector3.up * h, unten, oben, 24); N.Rohr("in_lampe", p + Vector3.up * h * .3f, p + Vector3.up * h * .65f, .03f, .03f, 12, true);
        }
    }
}
