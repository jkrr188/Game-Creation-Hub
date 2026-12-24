using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

/// Dritter Teil von Strasse: die besonderen Stellen der Missionen 2–6 (Vorbild src/kit/bau/aufstand.js).
/// Posten, Flutlicht, Streife, Einsatzwagen, Turm der Bewohner, Wand der Namen, Befehlsstelle, Bus, Barrikade mit Banner.
/// KORDON ist erfunden, alle Zeichen stammen aus Texturen/zeichen.png. Lokal: +Z = Vorderseite der Stelle.
public static partial class Strasse
{
    // Felder im Zeichen-Blatt (Pixel von oben links, 1024 × 1024), wie MARKE in src/kit/bau/spuren.js
    static readonly System.Collections.Generic.Dictionary<string, (int x, int y, int b, int h)> MARKE = new()
    {
        ["kordon"] = (0, 0, 512, 104), ["sperrzone"] = (512, 0, 512, 104), ["ring"] = (0, 104, 200, 200), ["k7"] = (200, 104, 200, 128), ["karo"] = (0, 304, 512, 40), ["schraffe"] = (512, 304, 512, 40), ["halt"] = (400, 104, 240, 104),
        ["kontrolle"] = (640, 104, 384, 104), ["giebel"] = (0, 344, 256, 256), ["schluessel"] = (256, 344, 256, 256), ["bleiben"] = (512, 208, 512, 96), ["viertel"] = (512, 344, 512, 128), ["sperre"] = (512, 472, 512, 128), ["strasse"] = (0, 600, 640, 128),
        ["nein"] = (640, 600, 384, 128), ["hand"] = (0, 728, 296, 296), ["namen"] = (296, 728, 296, 296), ["banner"] = (592, 728, 432, 148), ["licht"] = (592, 876, 432, 148),
    };
    static Rect Feld(string n) { var (x, y, b, h) = MARKE[n]; const float e = 1.5f, G = 1024; return new Rect((x + e) / G, 1 - (y + h - e) / G, (b - 2 * e) / G, (h - 2 * e) / G); }
    /// Aufdruck: Mitte, Blickrichtung der Fläche, oben, Breite und Höhe in Metern
    static void Druck(Netz N, string zeichen, string farbe, Vector3 m, Vector3 nn, Vector3 oben, float b, float h)
    {
        Vector3 r = Vector3.Cross(oben, -nn) * b / 2, o = oben * h / 2; N.Flaeche("zeichen_" + farbe, m - r - o, m - r + o, m + r + o, m + r - o, nn, Feld(zeichen));
    }
    static Vector3 Dreh(float yaw) => Quaternion.Euler(0, yaw, 0) * Vector3.forward;

    /// Licht einer Stelle, ohne Schatten; nach nach = Strahler, sonst rundum
    static Light Leuchte(Transform e, string name, Vector3 lokal, Color farbe, float candela, float weit, Vector3? nach = null, float winkel = 70)
    {
        var L = new GameObject(name); L.transform.SetParent(e, false); L.transform.localPosition = lokal; if (nach is { } n) L.transform.localRotation = Quaternion.LookRotation(n - lokal); L.AddHDLight(nach == null ? LightType.Point : LightType.Spot);
        var li = L.GetComponent<Light>(); li.color = farbe; if (nach != null) { li.spotAngle = winkel; li.innerSpotAngle = winkel * .5f; } li.lightUnit = LightUnit.Candela; li.intensity = candela; li.range = weit; li.shadows = LightShadows.None; L.GetComponent<HDAdditionalLightData>().fadeDistance = 90; return li;
    }
    static float Kunstlicht => W.zeit == "nacht" ? 1 : W.zeit == "abend" ? .7f : .5f;
    static void Blau(Transform e, Vector3 p) => Leuchte(e, "Blaulicht", p, new Color(.2f, .4f, 1), 5000 * Kunstlicht, 16).gameObject.AddComponent<Rundumlicht>();

    /// Baut die Stelle, wenn sie hierher gehört; false = die Fassung aus Mission 1 (DeckungSetzen) übernimmt
    static bool Besonders(JToken s, Transform eltern)
    {
        string art = (string)s["art"]; bool brand = (bool?)s["brand"] ?? false;
        if (W.id == "m1" || art is "gekippt" or "gitter" || art == "transporter" && brand) return false;
        var p = V(s["ort"]); p.y = Mathf.Max(ImBlock(p) ? KANTE : 0, Woelb(p.x, p.z)); var o = new GameObject("Stelle " + art).transform; o.SetParent(eltern, false); o.SetPositionAndRotation(p, Quaternion.Euler(0, (float?)s["yaw"] ?? 0, 0));
        void Stein(string name, Vector3 m, Vector3 g, float yaw = 0) { var c = new GameObject(name); c.transform.SetParent(o, false); c.transform.SetLocalPositionAndRotation(m, Quaternion.Euler(0, yaw, 0)); Kasten(c, Vector3.zero, g); }
        GameObject Lege(string name, (Mesh, Material[]) t, Vector3 lokal, float yaw = 0) => Setze(name, t, o.TransformPoint(lokal), o.rotation * Quaternion.Euler(0, yaw, 0), o);
        void Feuerstelle(float x, float y, float z, float g) => feuer.Add((o.TransformPoint(new(x, y, z)), g));
        switch (art)
        {
            case "posten":
            {   // Kontrollposten quer zur Fahrbahn, KORDON schaut nach +Z
                Lege("Wachhaus", Teil("Wachhaus", Wachhaus), new(4.3f, 0, -.4f)); Stein("Metall Wachhaus", new(4.3f, 1.25f, -.4f), new(1.75f, 2.5f, 1.75f)); Lege("Schlagbaum", Teil("Schlagbaum", Schlagbaum), new(3.05f, 0, .25f)); Stein("Metall Schlagbaum", new(1.2f, 1, .25f), new(3.9f, .16f, .12f)); Stein("Metall Pfosten", new(3.05f, .55f, .25f), new(.4f, 1.1f, .4f));
                var g = Lege("Gitter", Teil("Gitter KORDON", SperrGitter), new(-4, 0, .3f), 9); Kasten(g, new(0, .6f, 0), new(2.3f, 1.2f, .2f)); var sa = Lege("Säcke", Teil("Säcke Posten", () => Requisiten.Sandsaecke(2.2f, 1.05f, 31)), new(4.1f, 0, 1.5f), -6); Kasten(sa, new(0, .52f, 0), new(2.2f, 1.05f, .55f));
                Streifenwagen(o, new(-3.8f, 0, -3.6f), -24); Flutlicht(o, new(4.3f, 0, -3.2f), -9); Lege("Hütchen", Teil("Hütchen", Huetchen), Vector3.zero);
                Lege("Halt", Teil("Halt", () => { var N = new Netz(); Druck(N, "halt", "hell", new(1.1f, .07f, 4), Vector3.up, Vector3.back, 3, 1.5f); return N; }), Vector3.zero); break;
            }
            case "flutlicht": Flutlicht(o, Vector3.zero, 0); break;
            case "streife": Streifenwagen(o, Vector3.zero, 0); break;
            case "transporter": Lege("Einsatzwagen", Teil("Einsatzwagen", Einsatzwagen), Vector3.zero); Stein("Metall Einsatzwagen", new(0, 1.25f, 0), new(2.05f, 2.5f, 5.4f)); if ((bool?)s["an"] ?? false) Blau(o, new(0, 3, .7f)); break;
            case "turm":
                Lege("Turm", Teil("Turm der Bewohner", Turm), Vector3.zero); Stein("Holz Turm", new(0, 1.2f, 0), new(2.6f, 2.4f, 2.6f)); for (int i = 0; i < 16; i++) if (i % 4 != 2 && i % 2 == 1) { float w = i / 16f * 360; Stein("Reifen", Dreh(w) * 2.5f + Vector3.up * .42f, new(1.5f, .84f, .75f), w); }
                Feuerstelle(1.85f, .8f, 1.75f, .8f); Feuerstelle(-1.9f, .75f, -1.7f, .65f); break;
            case "wand": Lege("Wand der Namen", Teil("Wand der Namen", NamensWand), Vector3.zero); Stein("Holz Wand", new(0, 1.4f, .05f), new(7, 2.8f, .16f)); Stein("Holz Stufen", new(0, .2f, .55f), new(6.5f, .4f, .5f)); foreach (var x in new[] { -2.4f, .2f, 2.5f }) Leuchte(o, "Kerzenschein", new(x, .8f, 1.3f), new Color(1, .62f, .28f), 900 * Kunstlicht, 6); break;
            case "sprecher":
                Lege("Lautsprecherturm", Teil("Lautsprecherturm", Sprecherturm), Vector3.zero); Stein("Metall Turm", new(0, 1.5f, 0), new(1.3f, 3, 1.3f)); Lege("Lagetisch", Teil("Lagetisch", Lagetisch), new(0, 0, 3)); Stein("Holz Lagetisch", new(0, .45f, 3), new(2.2f, .9f, 1.15f)); Stein("Kiste", new(1.7f, .5f, .3f), new(1.1f, 1, 1.4f));
                var sack = Lege("Säcke", Teil("Säcke 24", () => Requisiten.Sandsaecke(2.4f, 1.05f, 31)), new(-2.6f, 0, .2f), -29); Kasten(sack, new(0, .52f, 0), new(2.4f, 1.05f, .55f)); Leuchte(o, "Tischlampe", new(0, 2.1f, 3), new Color(1, .86f, .66f), 1200 * Kunstlicht, 6, new(0, 0, 3), 130); break;
            case "bus":
                Lege("Bus", Teil("Bus ausgebrannt", Bus), Vector3.zero); Stein("Metall Bus", new(0, 1.4f, 0), new(10.4f, 2.8f, 2.45f)); Lege("Paletten", Teil("Barrikade 28", () => Requisiten.Barrikade(2.8f, 1.2f, 61)), new(3.4f, 0, -1.95f), -7); Stein("Palette Holz", new(3.4f, .6f, -1.95f), new(2.8f, 1.2f, .6f)); Stein("Reifen", new(-3.95f, .4f, 1.8f), new(2.8f, .8f, .7f));
                Feuerstelle(-3.1f, 2.55f, 0, 1.1f); Feuerstelle(3.9f, .55f, 2.35f, .7f); Feuerstelle(-4.2f, .7f, 1.9f, .7f); Fleck(eltern, "d_brand", p + Vector3.up * .06f, Vector3.up, new(12, 7), o.eulerAngles.y, new Rect(0, 0, 1, 1)); break;
            case "barrikade":
            {
                float b = (float?)s["breite"] ?? 6; string text = (string)s["banner"]; Lege("Barrikade", Teil($"Barrikade {b:0.0}", () => Requisiten.Barrikade(b, 1.9f, 58)), Vector3.zero); Stein("Holz Barrikade", new(0, .8f, 0), new(b, 1.6f, 1.15f)); if (brand) Feuerstelle(-b * .36f, .7f, .3f, .8f);
                if (text != null && MARKE.ContainsKey(text)) Lege("Banner", Teil($"Banner {text} {b:0.0}", () => { var N = new Netz(); foreach (var x in new[] { -1, 1 }) N.Rohr("bretter", new(x * b / 2, 0, 0), new(x * b / 2, 3.8f, 0), .05f, .04f, 8, true); Banner(N, new(b / 2, 3.6f, 0), new(-b / 2, 3.6f, 0), .95f, text); return N; }), Vector3.zero); break;
            }
            default: Debug.LogWarning("STRASSE Stelle unbekannt: " + art); break;
        }
        return true;
    }

    static void Flutlicht(Transform e, Vector3 p, float yaw)
    {
        var o = Setze("Flutlicht", Teil("Flutlichtmast", Flutmast), e.TransformPoint(p), e.rotation * Quaternion.Euler(0, yaw, 0), e); Kasten(o, new(0, .5f, -.05f), new(1.2f, 1, 1.7f)); Leuchte(o.transform, "Flutlicht", new(0, 4.2f, .5f), new Color(.88f, .93f, 1), 42000 * Kunstlicht, 32, new(0, 0, 10), 95);
    }
    static void Streifenwagen(Transform e, Vector3 p, float yaw)
    {
        const string F = "limousine_a"; const float L = 4.4f, B = 1.8f; string q = $"{F} {L}", key = q + " 0 0";
        if (!autoNetze.TryGetValue(key, out var n) || !n.Item1) { if (!autoQuelle.TryGetValue(q, out var t)) autoQuelle[q] = t = Autos.Lies($"{Materialien.Spiel}/CC0/autos/{F}.glb", L, B); var m = Autos.Baue(t, "Auto " + key, 0, 300, out var mats); autoNetze[key] = n = (Gemeinsam(() => Ablegen(m)), mats); }
        var o = Setze("Streifenwagen", (n.Item1, n.Item2.Select(x => Materialien.Hol(x == "lack" ? "lack_streife" : x)).ToArray()), e.TransformPoint(p), e.rotation * Quaternion.Euler(0, yaw, 0), e); Kasten(o, new(0, .72f, 0), new(B, 1.44f, L)); float h = n.Item1.bounds.max.y;
        Setze("Blaulicht", Teil("Blaulicht an", () => { var N = new Netz(); N.Kasten("kunststoff", new(0, .03f, 0), new(1.15f, .05f, .24f), .015f); foreach (var s in new[] { -1, 1 }) N.Kasten("blau_an", new(s * .38f, .10f, 0), new(.36f, .11f, .22f), .035f); return N; }), o.transform.TransformPoint(new(0, h - .02f, 0)), o.transform.rotation, o.transform); Blau(o.transform, new(0, h + .5f, .1f));
    }

    // ---------- Netze ----------
    /// Tuch zwischen zwei Punkten, hängt durch, Schrift auf der Seite +Z. a liegt rechts (+X), damit die Schrift von vorn lesbar ist
    static void Banner(Netz N, Vector3 a, Vector3 c, float h, string text)
    {
        const int n = 14; var f = Feld(text); var r = c - a; var nn = Vector3.Cross(r, Vector3.up).normalized; if (nn.z < 0) nn = -nn;
        Vector3 P(float u, float v, float vor) => a + r * u - Vector3.up * (Mathf.Sin(u * Mathf.PI) * .24f + v * h * (1 + .04f * Mathf.Sin(u * 11))) + nn * (Mathf.Sin(u * 19) * .05f * v + vor);
        for (int i = 0; i < n; i++) for (int j = 0; j < 3; j++)
        {
            float u0 = i / (float)n, u1 = (i + 1f) / n, v0 = j / 3f, v1 = (j + 1) / 3f; foreach (var s in new[] { 1, -1 }) N.Flaeche("tuch", P(u0, v1, 0), P(u0, v0, 0), P(u1, v0, 0), P(u1, v1, 0), nn * s);
            // Von vorn gesehen liegt +X links: u läuft mit der Schrift
            N.Flaeche("zeichen_rot", P(u0, v1, .02f), P(u0, v0, .02f), P(u1, v0, .02f), P(u1, v1, .02f), nn, Rect.MinMaxRect(f.xMin + f.width * u0, f.yMax - f.height * v1, f.xMin + f.width * u1, f.yMax - f.height * v0));
            // Rückseite: dieselbe Schrift, von hinten lesbar
            N.Flaeche("zeichen_rot", P(u1, v1, -.02f), P(u1, v0, -.02f), P(u0, v0, -.02f), P(u0, v1, -.02f), -nn, Rect.MinMaxRect(f.xMax - f.width * u1, f.yMax - f.height * v1, f.xMax - f.width * u0, f.yMax - f.height * v0));
        }
    }
    static Netz Wachhaus()
    {
        var N = new Netz(); const float w = 1.7f, h = 2.45f; N.Kasten("beton", new(0, .06f, 0), new(w + .2f, .12f, w + .2f), .02f); foreach (var x in new[] { -1, 1 }) { N.Kasten("kordon_blau", new(x * w / 2, .62f, 0), new(.07f, 1.04f, w), .01f); Druck(N, "ring", "hell", new(x * (w / 2 + .04f), .66f, 0), Vector3.right * x, Vector3.up, .7f, .7f); foreach (var z in new[] { -1, 1 }) N.Kasten("kordon_weiss", new(x * w / 2, h / 2, z * w / 2), new(.1f, h, .1f), .012f); }
        N.Kasten("kordon_blau", new(0, .62f, w / 2), new(w, 1.04f, .07f), .01f); N.Kasten("kordon_blau", new(-.55f, .62f, -w / 2), new(.6f, 1.04f, .07f), .01f); N.Kasten("kunststoff", new(0, h + .05f, 0), new(w + .5f, .12f, w + .5f), .02f); N.Kasten("kordon_weiss", new(0, h - .14f, 0), new(w + .12f, .24f, w + .12f), .01f);
        foreach (var s in new[] { -1, 1 }) Druck(N, "kontrolle", "blau", new(0, h - .14f, s * (w / 2 + .066f)), Vector3.forward * s, Vector3.up, 1.5f, .2f); N.Kasten("in_glas", new(0, 1.55f, w / 2), new(w - .12f, .78f, .02f)); foreach (var x in new[] { -1, 1 }) N.Kasten("in_glas", new(x * w / 2, 1.55f, 0), new(.02f, .78f, w - .12f)); N.Kasten("in_eiche", new(0, 1.12f, .35f), new(w - .2f, .05f, .5f), .008f); N.Kasten("flutlicht", new(0, h - .27f, 0), new(.7f, .02f, .12f)); return N;
    }
    static Netz Schlagbaum()
    {   // Drehpunkt bei x = 0, Baum nach −X
        var N = new Netz(); N.Kasten("warn_gelb", new(0, .55f, 0), new(.3f, 1.1f, .34f), .02f); N.Kasten("kunststoff", new(.45f, 1, 0), new(.5f, .3f, .24f), .02f); for (int i = 0; i < 7; i++) N.Kasten(i % 2 == 0 ? "kordon_weiss" : "warn_rot", new(-.2f - (i + .5f) * .53f, 1, 0), new(.53f, .1f, .07f), i == 6 ? .01f : 0); N.Kasten("kunststoff", new(-3.85f, .5f, 0), new(.12f, 1, .12f), .01f); return N;
    }
    static Netz SperrGitter()
    {
        var N = Requisiten.Gitter(); N.Kasten("kordon_weiss", new(0, .76f, .03f), new(1.66f, .42f, .015f)); foreach (var s in new[] { 1, -1 }) { float z = s > 0 ? .041f : .019f; Druck(N, "sperrzone", "blau", new(0, .82f, z), Vector3.forward * s, Vector3.up, 1.47f, .24f); Druck(N, "schraffe", "gelb", new(0, .61f, z), Vector3.forward * s, Vector3.up, 1.6f, .1f); } return N;
    }
    static Netz Huetchen()
    {
        var N = new Netz(); foreach (var (x, z, um) in new[] { (2.3f, 1.9f, false), (1.1f, 2.2f, false), (-.1f, 2, true), (-2.1f, 1.6f, false) }) { N.Push(Matrix4x4.TRS(new(x, um ? .14f : 0, z), Quaternion.Euler(um ? 90 : 0, x * 60, 0), Vector3.one)); N.Kasten("kunststoff", new(0, .02f, 0), new(.34f, .04f, .34f), .008f); N.Rohr("huetchen", new(0, .04f, 0), new(0, .52f, 0), .14f, .03f, 16, true); N.Rohr("kordon_weiss", new(0, .24f, 0), new(0, .36f, 0), .097f, .07f, 16); N.Pop(); } return N;
    }
    static Netz Flutmast()
    {
        var N = new Netz(); const float H = 4.2f; N.Kasten("warn_gelb", new(0, .55f, -.1f), new(1, .62f, 1.3f), .03f); N.Kasten("kunststoff", new(0, .9f, -.1f), new(.9f, .08f, 1.2f), .015f); N.Kasten("eisen", new(0, .3f, 0), new(1.1f, .08f, 1.7f), .01f); Druck(N, "k7", "blau", new(.506f, .6f, -.4f), Vector3.right, Vector3.up, .4f, .26f);
        foreach (var s in new[] { -1, 1 }) { N.Rohr("reifen", new(s * .49f, .24f, -.1f), new(s * .63f, .24f, -.1f), .24f, -1, 20, true); foreach (var t in new[] { -1, 1 }) N.Rohr("eisen", new(s * .4f, .3f, t * .6f), new(s * .85f, .02f, t * .95f), .025f); } N.Rohr("eisen", new(0, .9f, .1f), new(0, H, .1f), .05f, .035f, 10); N.Kasten("eisen", new(0, H - .05f, .12f), new(1.5f, .06f, .06f));
        foreach (var x in new[] { -.55f, .55f }) foreach (var y in new[] { -.24f, .24f }) { N.Push(Matrix4x4.TRS(new(x, H + y, .24f), Quaternion.Euler(24, 0, 0), Vector3.one)); N.Kasten("kunststoff", Vector3.zero, new(.5f, .38f, .12f), .02f); N.Kasten("flutlicht", new(0, 0, .063f), new(.44f, .32f, .008f)); N.Pop(); } return N;
    }
    static void Raeder(Netz N, float x, params float[] zz) { foreach (var s in new[] { -1, 1 }) foreach (var z in zz) { N.Rohr("reifen", new(s * (x - .22f), .36f, z), new(s * x, .36f, z), .36f, -1, 24, true); N.Rohr("felge", new(s * x, .36f, z), new(s * (x + .012f), .36f, z), .2f, .17f, 18, true); } }
    /// Heiler Mannschaftswagen des KORDON, 5,4 m lang
    static Netz Einsatzwagen()
    {
        var N = new Netz(); N.Kasten("kordon_blau", new(0, .85f, -.05f), new(2, .8f, 5.3f), .08f); N.Kasten("kordon_weiss", new(0, 1.82f, -.55f), new(1.92f, 1.3f, 4.2f), .14f); N.Kasten("kunststoff", new(0, .42f, 0), new(1.84f, .2f, 5.1f), .04f); N.Kasten("kunststoff", new(0, .55f, 2.62f), new(1.9f, .24f, .16f), .05f); N.Kasten("kunststoff", new(0, .55f, -2.72f), new(1.9f, .24f, .12f), .04f);
        N.Flaeche("glas_leer", new(-.84f, 1.24f, 2.12f), new(-.76f, 2.2f, 1.42f), new(.76f, 2.2f, 1.42f), new(.84f, 1.24f, 2.12f), new Vector3(0, .6f, .8f)); N.Kasten("kordon_blau", new(0, 1.2f, 2.2f), new(1.9f, .16f, .85f), .06f);
        foreach (var s in new[] { -1, 1 })
        {   // Keil zwischen Haube und Dach, Fenster mit Gitter, Schrift
            float x = s * .955f; int a = N.Ecke(new(x, 1.24f, 1.5f), Vector3.right * s), b = N.Ecke(new(x, 2.2f, 1.5f), Vector3.right * s), c = N.Ecke(new(x, 1.24f, 2.14f), Vector3.right * s); if (s > 0) N.Dreieck("kordon_weiss", a, b, c); else N.Dreieck("kordon_weiss", a, c, b);
            foreach (var z in new[] { 1.0f, -.1f, -1.2f }) { N.Kasten("glas_leer", new(s * .955f, 1.88f, z), new(.03f, .56f, .9f), .01f); for (int i = 0; i < 6; i++) N.Rohr("eisen", new(s * .985f, 1.6f, z - .4f + i * .16f), new(s * .985f, 2.16f, z - .4f + i * .16f), .008f, -1, 5); }
            Druck(N, "kordon", "hell", new(s * 1.006f, .92f, -.6f), Vector3.right * s, Vector3.up, 2.1f, .43f); Druck(N, "karo", "blau", new(s * .968f, 1.4f, -.4f), Vector3.right * s, Vector3.up, 3.2f, .16f); N.Kasten("lampenglas", new(s * .74f, .92f, 2.6f), new(.28f, .16f, .03f), .01f); N.Kasten("warn_rot", new(s * .88f, 1.2f, -2.66f), new(.1f, .3f, .03f), .01f); N.Kasten("kunststoff", new(s * 1.12f, 1.6f, 1.65f), new(.12f, .26f, .1f), .02f);
        }
        N.Kasten("kunststoff", new(0, 2.5f, .7f), new(1.5f, .06f, .3f), .02f); foreach (var s in new[] { -1, 1 }) N.Kasten("blau_an", new(s * .5f, 2.59f, .7f), new(.46f, .13f, .26f), .04f); Raeder(N, 1.0f, 1.72f, -1.62f); return N;
    }
    /// Linienbus quer, 10,5 m entlang X: ausgebrannt, bemalt, Banner auf dem Dach
    static Netz Bus()
    {
        var N = new Netz(); var z = new Zufall(41); const float L = 10.4f, B = 2.5f; N.Kasten("brandblech", new(0, .72f, 0), new(L, .76f, B), .06f); N.Kasten("brandblech", new(0, 2.68f, 0), new(L - .1f, .3f, B - .06f), .1f); N.Kasten("verkohlt", new(0, .4f, 0), new(L - .4f, .2f, B - .3f)); N.Kasten("verkohlt", new(0, 1.12f, 0), new(L - .2f, .06f, B - .2f));
        foreach (var s in new[] { -1, 1 })
        {
            for (int i = 0; i <= 7; i++) N.Kasten("brandblech", new(-L / 2 + .1f + i * (L - .2f) / 7, 1.85f, s * (B / 2 - .05f)), new(.12f, 1.5f, .08f), .015f); foreach (var x in new[] { -1, 1 }) N.Kasten("brandblech", new(x * (L / 2 - .05f), 1.3f, s * .62f), new(.08f, .5f, 1.2f), .02f);
            for (int i = 0; i < 7; i++) if (z.Ja(.4f)) { float x = -L / 2 + .8f + i * (L - .2f) / 7; N.Flaeche("glas_leer", new(x - .6f, 1.12f, s * 1.2f), new(x - .55f, 1.12f + z.Z(.2f, .8f), s * 1.2f), new(x + z.Z(-.2f, .5f), 1.12f + z.Z(.1f, .4f), s * 1.2f), new(x + .6f, 1.12f, s * 1.2f), Vector3.forward * s); }
            Druck(N, "strasse", "hell", new(.3f * s, .78f, s * (B / 2 + .012f)), Vector3.forward * s, Vector3.up, 6.2f, .74f); Druck(N, "giebel", "gelb", new(4.1f * s, .85f, s * (B / 2 + .014f)), Vector3.forward * s, Vector3.up, .8f, .8f); foreach (var x in new[] { -3.4f, 2.9f }) { N.Rohr("rost", new(x, .46f, s * .95f), new(x, .46f, s * 1.22f), .4f, -1, 24, true); N.Rohr("verkohlt", new(x, .46f, s * 1.0f), new(x, .46f, s * 1.2f), .47f, -1, 24, true); }
        }
        for (int i = 0; i < 8; i++) foreach (var s in new[] { -1, 1 }) { float x = -4.2f + i * 1.15f; N.Kasten("rost", new(x, 1.4f, s * .7f), new(.42f, .06f, .8f), .01f); N.Kasten("rost", new(x - .2f, 1.75f, s * .7f), new(.05f, .7f, .8f), .01f); }
        foreach (var x in new[] { -3.6f, 3.6f }) N.Rohr("bretter", new(x, 2.7f, .5f), new(x, 4.1f, .5f), .05f, .04f, 8, true); Banner(N, new(3.6f, 3.95f, .5f), new(-3.6f, 3.95f, .5f), .95f, "licht"); Reifen(N, z, -2.9f, 1.75f, 3); Reifen(N, z, -3.7f, 1.9f, 2); Reifen(N, z, -4.5f, 1.8f, 3); return N;
    }
    /// Autoreifen als liegender Stapel: Mantel, Loch und Flanken
    static void Reifen(Netz N, Zufall z, float x, float zz, int n)
    {
        for (int i = 0; i < n; i++)
        {
            N.Push(Matrix4x4.TRS(new(x + z.Z(-.06f, .06f), .02f + i * .21f, zz + z.Z(-.06f, .06f)), Quaternion.Euler(z.Z(-4, 4), z.Z(0, 360), z.Z(-4, 4)), Vector3.one)); Vector3 u = Vector3.zero, o = Vector3.up * .2f;
            N.Rohr("reifen", u, u + o * .25f, .27f, .33f, 18); N.Rohr("reifen", u + o * .25f, u + o * .75f, .33f, -1, 18); N.Rohr("reifen", u + o * .75f, u + o, .33f, .27f, 18); N.Rohr("reifen", o, o * .7f, .27f, .18f, 18); N.Rohr("dunkel", o * .68f, o * .69f, .19f, -1, 14, true); N.Pop();
        }
    }
    /// Turm der Bewohner auf der Kreuzung: Reifenring, Möbelberg, Mast mit Hauszeichen und vier Tüchern
    static Netz Turm()
    {
        var N = new Netz(); var z = new Zufall(43); const float H = 8.2f; for (int i = 0; i < 16; i++) if (i % 4 != 2) { var p = Dreh(i / 16f * 360) * 2.5f; Reifen(N, z, p.x, p.z, i % 3 == 0 ? 4 : 3); }
        void K(string mat, Vector3 p, Vector3 g, float x, float y, float zz, float f = .015f) { N.Push(Matrix4x4.TRS(p, Quaternion.Euler(x, y, zz), Vector3.one)); N.Kasten(mat, Vector3.zero, g, f); N.Pop(); }
        K("in_holz_dunkel", new(0, .95f, .4f), new(1.1f, 1.9f, .55f), 7, -11, 0); K("in_keramik", new(.75f, .8f, -.2f), new(.62f, 1.6f, .6f), 0, -80, -6); K("in_stoff_rot", new(-.7f, .75f, -.55f), new(1.9f, .5f, .85f), 20, -40, -6, .08f); K("in_stoff_rot", new(-.85f, 1.1f, -.75f), new(1.9f, .6f, .22f), 20, -40, -6, .07f); K("in_nussbaum", new(-.35f, 1.7f, -.35f), new(1.1f, 1.9f, .55f), 0, -109, -86);
        K("in_bettwaesche", new(.5f, 1.75f, .25f), new(.95f, 1.95f, .2f), -23, -29, -23, .07f); K("tuer_gruen", new(-.75f, 1.5f, .55f), new(.86f, 1.98f, .05f), -20, 40, -17); K("in_eiche", new(-.2f, 2.35f, .25f), new(1.5f, .05f, .85f), 29, -52, -11); K("tuer_rot", new(1.15f, 1, -.75f), new(.86f, 1.98f, .05f), -17, -137, -6);
        for (int i = 0; i < 22; i++) { float w = z.Z(0, 360); K(z.Aus("bretter", "in_holz_hell", "holz"), Dreh(w) * z.Z(.6f, 1.5f) + Vector3.up * z.Z(.6f, 2.6f), new(.13f, z.Z(1.2f, 2.4f), .035f), z.Z(-35, 35), w, z.Z(-50, 50), .004f); }
        for (int i = 0; i < 6; i++) { float w = i * 60 + 23; var q = Quaternion.Euler(-17, w, 0); N.Push(Matrix4x4.TRS(Dreh(w) * 1.35f + Vector3.up * .62f, q, Vector3.one)); for (int k = 0; k < 7; k++) N.Kasten("bretter", new(-.52f + k * .173f, 0, .06f), new(.12f, 1.2f, .022f), .003f); foreach (var y in new[] { -.5f, 0, .5f }) N.Kasten("bretter", new(0, y, 0), new(1.2f, .1f, .09f), .004f); N.Pop(); }
        N.Rohr("eisen", Vector3.zero, new(0, H, 0), .09f, .055f, 12, true); N.Kasten("eisen", new(0, H - .4f, 0), new(3.6f, .07f, .07f)); N.Kasten("eisen", new(0, H - .4f, 0), new(.07f, .07f, 3.6f));
        for (int i = 0; i < 4; i++)
        {
            N.Push(Vector3.zero, i * 90); N.Kasten("holz", new(0, H + .75f, .5f), new(1.5f, 1.5f, .04f), .01f); Druck(N, "giebel", "hell", new(0, H + .72f, .53f), Vector3.forward, Vector3.up, 1.35f, 1.35f); foreach (var s in new[] { -1, 1 }) N.Rohr("eisen", new(s * .7f, H + .1f, .48f), new(0, H - .4f, 0), .02f, -1, 6);
            bool a = i % 2 == 1; foreach (var s in new[] { 1, -1 }) N.Flaeche(a ? "plane" : "tuch", new(-.75f, H - 2.55f, 1.8f), new(-.75f, H - .42f, 1.8f), new(.75f, H - .42f, 1.8f), new(.75f, H - 2.55f, 1.8f), Vector3.forward * s); Druck(N, a ? "hand" : "schluessel", a ? "hell" : "blau", new(0, H - 1.5f, 1.82f), Vector3.forward, Vector3.up, 1.3f, 1.5f); N.Pop();
        }
        Druck(N, "viertel", "hell", new(0, .09f, 4.6f), Vector3.up, Vector3.back, 5.4f, 1.35f); Druck(N, "bleiben", "hell", new(0, .09f, -4.6f), Vector3.up, Vector3.forward, 5.4f, 1.1f); return N;
    }
    /// Wand der Namen, 7 m breit: Wandbild, Namen, Zettel, Kerzen und Blumen auf Kistenstufen
    static Netz NamensWand()
    {
        var N = new Netz(); var z = new Zufall(47); const float w = 7; var vorn = Vector3.forward; for (int i = 0; i < 6; i++) { float x = -w / 2 + (i + .5f) * w / 6; N.Kasten(i % 2 == 0 ? "bretter" : "holz", new(x, 1.45f, .05f), new(w / 6 - .02f, 2.5f + i % 2 * .16f, .05f), .006f); N.Push(Matrix4x4.TRS(new(x, .7f, -.35f), Quaternion.Euler(29, 0, 0), Vector3.one)); N.Kasten("bretter", Vector3.zero, new(.09f, 1.7f, .09f), .006f); N.Pop(); }
        Druck(N, "hand", "gelb", new(0, 1.4f, .082f), vorn, Vector3.up, 1.75f, 1.75f); foreach (var s in new[] { -1, 1 }) Druck(N, "namen", "hell", new(s * 2.25f, 1.55f, .082f), vorn, Vector3.up, 1.9f, 1.9f); Druck(N, "banner", "hell", new(0, 2.46f, .084f), vorn, Vector3.up, 2.7f, .38f);
        for (int i = 0; i < 44; i++) { float x = z.Z(-3.2f, 3.2f), y = z.Z(.75f, 1.95f); if (Mathf.Abs(x) < 1) continue; N.Push(Matrix4x4.TRS(new(x, y, .09f + z.Z(0, .012f)), Quaternion.Euler(0, 0, z.Z(-8, 8)), Vector3.one)); N.Wand("wachs", -.105f, .105f, -.145f, .145f, 0); if (z.Ja(.6f)) N.Wand(z.Aus("in_stoff_grau", "in_leder", "in_stoff_blau"), -.055f, .055f, -.04f, .1f, .002f); N.Pop(); }
        for (int i = 0; i < 5; i++) { N.Push(new Vector3(-2.6f + i * 1.3f, .2f, .55f), z.Z(-3, 3)); N.Kasten("bretter", Vector3.zero, new(1.2f, .4f, .5f), .008f); N.Pop(); }
        for (int i = 0; i < 46; i++) { bool o = z.Ja(.6f); var p = new Vector3(z.Z(-3.1f, 3.1f), o ? .4f : 0, o ? z.Z(.36f, .72f) : z.Z(.95f, 1.65f)); float h = z.Z(.07f, .21f); N.Rohr(z.Ja(.3f) ? "warn_rot" : "wachs", p, p + Vector3.up * h, .032f, -1, 12, true); N.Rohr("kerze", p + Vector3.up * (h + .005f), p + Vector3.up * (h + .06f), .011f, .002f, 6); }
        foreach (var x in new[] { -3.1f, -1.5f, 1.7f, 3 }) { N.Rohr("blech", new(x, 0, 1), new(x, .32f, 1), .12f, .15f, 16, true); for (int i = 0; i < 11; i++) { float a = z.Z(0, 6.28f), d = z.Z(.05f, .25f); var k = new Vector3(x + Mathf.Cos(a) * d, z.Z(.5f, .74f), 1 + Mathf.Sin(a) * d); N.Rohr("in_blatt", new(x, .3f, 1), k, .006f, -1, 4); N.Kasten(z.Aus("warn_rot", "warn_gelb", "kordon_weiss", "in_stoff_rot"), k, new(.07f, .06f, .07f), .02f); } } return N;
    }
    /// Lautsprecherturm der Befehlsstelle: Gittermast, acht Hörner, Tafeln des KORDON mit übermaltem Hauszeichen
    static Netz Sprecherturm()
    {
        var N = new Netz(); const float H = 7, g = .62f; foreach (var x in new[] { -1, 1 }) foreach (var z in new[] { -1, 1 }) N.Rohr("eisen", new(x * g, 0, z * g), new(x * g * .62f, H, z * g * .62f), .045f, .035f, 8);
        for (int q = 0; q < 4; q++)
        {
            N.Push(Vector3.zero, q * 90); for (int i = 0; i < 6; i++) { float y = .5f + i * 1.15f, k = g * (1 - .38f * y / H), l = g * (1 - .38f * (y + 1.15f) / H); int s = i % 2 == 0 ? 1 : -1; N.Rohr("eisen", new(-k, y, k), new(k, y, k), .022f, -1, 6); if (i < 5) N.Rohr("eisen", new(s * k, y, k), new(-s * l, y + 1.15f, l), .018f, -1, 5); }
            foreach (var (y, d) in new[] { (H + .1f, 0f), (H - .85f, 20f) }) { N.Push(Matrix4x4.TRS(new(0, y, 0), Quaternion.Euler(7, d, 0), Vector3.one)); N.Rohr("kordon_weiss", new(0, 0, .44f), new(0, 0, 1.06f), .09f, .42f, 22); N.Rohr("kunststoff", new(0, 0, 1.05f), new(0, 0, .5f), .41f, .08f, 22); N.Kasten("kunststoff", new(0, .02f, .36f), new(.24f, .24f, .26f), .03f); N.Pop(); }
            N.Kasten("kordon_blau", new(0, 2.6f, .62f), new(1.5f, 1.1f, .03f), .008f); Druck(N, "ring", "hell", new(.42f, 2.6f, .64f), Vector3.forward, Vector3.up, .62f, .62f); Druck(N, "kordon", "hell", new(-.3f, 2.6f, .64f), Vector3.forward, Vector3.up, .66f, .19f); if (q % 2 == 0) Druck(N, "giebel", "gelb", new(0, 2.55f, .65f), Vector3.forward, Vector3.up, 1.15f, 1.15f); N.Pop();
        }
        N.Rohr("eisen", new(0, H, 0), new(0, H + 3, 0), .03f, .012f, 6); N.Kasten("blau_an", new(0, H + .62f, 0), new(.18f, .2f, .18f), .03f); foreach (var (x, z, y) in new[] { (1.7f, .7f, 0f), (1.75f, .72f, .5f), (1.6f, -.2f, 0f) }) { N.Push(Matrix4x4.TRS(new(x, y + .25f, z), Quaternion.Euler(0, 90 + z * 20, 0), Vector3.one)); N.Kasten("in_lack_anthrazit", Vector3.zero, new(.95f, .48f, .55f), .02f); Druck(N, "k7", "hell", new(0, .245f, 0), Vector3.up, Vector3.forward, .4f, .26f); N.Pop(); } return N;
    }
    static Netz Lagetisch()
    {
        var N = new Netz(); foreach (var x in new[] { -1, 1 }) foreach (var z in new[] { -1, 1 }) { N.Rohr("eisen", new(x * 1.9f, 0, z * 1.2f), new(x * 1.9f, 2.3f, z * 1.2f), .03f, -1, 8); N.Kasten("bretter", new(x, .43f, z * .45f), new(.07f, .86f, .07f)); } var P = new Vector3[] { new(-2.1f, 2.2f, -1.4f), new(2.1f, 2.2f, -1.4f), new(2.1f, 2.2f, 1.4f), new(-2.1f, 2.2f, 1.4f) }; var m = new Vector3(0, 2.75f, 0);
        for (int i = 0; i < 4; i++) { Vector3 a = P[i], b = P[(i + 1) % 4], nn = Vector3.Cross(b - a, m - a).normalized; if (nn.y < 0) nn = -nn; foreach (var s in new[] { 1, -1 }) { int x = N.Ecke(a, nn * s), y = N.Ecke(b, nn * s), z = N.Ecke(m, nn * s); if (Vector3.Dot(Vector3.Cross(b - a, m - a), nn * s) >= 0) N.Dreieck("plane", x, y, z); else N.Dreieck("plane", x, z, y); } }
        N.Kasten("bretter", new(0, .88f, 0), new(2.2f, .06f, 1.15f), .008f); N.Kasten("tuch", new(.1f, .913f, .02f), new(1.6f, .005f, .95f)); for (int i = 0; i < 4; i++) for (int j = 0; j < 3; j++) N.Kasten((i + j) % 3 == 0 ? "warn_rot" : "in_teppich_beige", new(-.5f + i * .39f, .917f, -.3f + j * .31f), new(.3f, .003f, .2f)); N.Kasten("in_lack_anthrazit", new(-.88f, 1.06f, -.2f), new(.34f, .3f, .4f), .015f); N.Kasten("lampenglas", new(0, 2.32f, 0), new(.5f, .02f, .1f)); return N;
    }
}
