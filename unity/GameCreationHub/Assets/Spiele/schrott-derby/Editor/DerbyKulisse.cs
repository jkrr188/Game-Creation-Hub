using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static Derby.DerbyBild;
using static Derby.DerbyTeile;

namespace Derby
{
    /// Alles hinter der Mauer: Tribünen mit Publikum, Flutlichtmasten, Kran, Autopresse, Hallen, Schlote mit Rauch, Schrottberge, Lichterketten
    public static class DerbyKulisse
    {
        const float KRAN = 24, PRESSE = 338;
        static readonly float[] MASTEN = { 20, 66, 114, 156, 204, 246, 294, 340 };

        public static void Baue(Transform e)
        {
            var leute = new List<Zuschauer.Person>();
            foreach (float w in TRIBUENEN) Tribuene(e, w, leute);
            Dachgaeste(leute);
            Publikum(e, leute);
            Masten(e);
            Grosstafel(e);
            KranFuss(e);
            PresseFuss(e);
            Hallen(e);
            Berge(e);
            Ferne(e);
            Feuertonnen(e);
        }

        // ---------- Tribünen ----------
        const int REIHEN = 9;
        const float LANG = 34, TIEF = .85f, STUFE = .48f, VORN = 2.75f;
        /// Gerüst aus Rohr und Bohlen, gerade Sehne hinter der Mauer
        static void Tribuene(Transform e, float w, List<Zuschauer.Person> leute)
        {
            var ort = Rund(w, 65.2f);
            var dreh = Hinein(w);
            var o = Leer("Tribüne", e, ort, dreh);
            var n = new Netz();
            var z = new Zufall((int)w);
            // vorn = +Z; Reihe 0 vorn unten
            for (int r = 0; r < REIHEN; r++)
            {
                float y = VORN + r * STUFE, q = -r * TIEF;
                n.versatz = new(r * .7f, r * .31f);
                n.Kasten("holz", new(0, y, q), new(LANG, .06f, .62f), .008f);
                n.Kasten("holz", new(0, y + .42f, q - .22f), new(LANG, .05f, .30f), .008f);
                n.Kasten("dunkel", new(0, y - .22f, q - .33f), new(LANG, .42f, .02f));
            }
            n.versatz = default;
            for (float x = -LANG / 2; x <= LANG / 2 + .1f; x += LANG / 10)
            {
                float h = VORN + REIHEN * STUFE, hinten = -REIHEN * TIEF;
                n.Rohr("stahl", new(x, 0, .4f), new(x, VORN + 1.05f, .4f), .045f, -1, 6);
                n.Rohr("stahl", new(x, 0, hinten), new(x, h + 1.1f, hinten), .045f, -1, 6);
                n.Rohr("stahl", new(x, 0, hinten / 2), new(x, h / 2 + 1.2f, hinten / 2), .045f, -1, 6);
                n.Rohr("stahl", new(x, VORN - .12f, .4f), new(x, h - .3f, hinten), .05f, -1, 6);
                n.Rohr("stahl", new(x, 0, .4f), new(x, VORN + 1.6f, hinten / 2), .035f, -1, 6);
                n.Rohr("stahl", new(x, 0, hinten / 2), new(x, h - .4f, hinten), .035f, -1, 6);
            }
            foreach (float y in new[] { .5f, 1.05f }) n.Rohr("stahl", new(-LANG / 2, VORN + y, .4f), new(LANG / 2, VORN + y, .4f), .03f, -1, 6);
            n.Rohr("stahl", new(-LANG / 2, VORN + REIHEN * STUFE + 1.1f, -REIHEN * TIEF), new(LANG / 2, VORN + REIHEN * STUFE + 1.1f, -REIHEN * TIEF), .03f, -1, 6);
            for (int i = 0; i < 6; i++) Tafel(n, "banner", ((int)w / 30 + i * 3) % 13, new(-LANG / 2 + (i + .5f) * LANG / 6, VORN - .55f, .47f), 5.4f, 1.3f, Quaternion.identity);
            // Fahnen an der Rückwand
            for (int i = 0; i < 7; i++)
            {
                float x = -LANG / 2 + i * LANG / 6, h = VORN + REIHEN * STUFE;
                n.Rohr("stahl", new(x, h, -REIHEN * TIEF), new(x, h + 4.2f, -REIHEN * TIEF), .03f, -1, 6);
                string f = i % 3 == 0 ? "reifen_rot" : i % 3 == 1 ? "reifen_weiss" : "blech_ocker";
                for (int k = 0; k < 6; k++)
                {
                    Vector3 P(int j, float y) => new(x + j * .28f, h + y - j * .05f, -REIHEN * TIEF + Mathf.Sin(j * 1.1f + i) * .13f);
                    foreach (var nn in new[] { Vector3.forward, Vector3.back }) n.Flaeche(f, P(k, 3.0f), P(k, 4.1f), P(k + 1, 4.1f), P(k + 1, 3.0f), nn);
                }
            }
            Ding("Gerüst", o, n);

            float yaw = (w + 180) * Mathf.Deg2Rad;
            for (int r = 0; r < REIHEN; r++)
                for (float x = -LANG / 2 + .4f; x < LANG / 2 - .3f; x += .60f)
                {
                    if (!z.Ja(.66f - r * .015f)) continue;
                    bool steht = r == REIHEN - 1 || z.Ja(.16f);
                    var p = ort + dreh * new Vector3(x + z.Z(-.07f, .07f), VORN + r * STUFE + (steht ? .03f : .445f), -r * TIEF + (steht ? .12f : -.16f));
                    leute.Add(new() { ort = p, yaw = yaw + z.Z(-.25f, .25f), groesse = z.Z(.94f, 1.06f), koerper = steht ? z.I(0, 8) : 8 + z.I(0, 10), haltung = steht ? (Zuschauer.Haltung)z.I(0, 6) : Zuschauer.Haltung.Sitzen });
                }
        }
        /// Einzelne Leute auf der Containerkante der Tore
        static void Dachgaeste(List<Zuschauer.Person> leute)
        {
            var z = new Zufall(61);
            foreach (var t in arena.tore)
            {
                var dreh = Dreh(0, t.yaw, 0);
                for (int s = -1; s <= 1; s += 2) for (int i = 0; i < 5; i++)
                {
                    if (!z.Ja(.75f)) continue;
                    var p = new Vector3(t.x, 5.2f, t.z) + dreh * new Vector3(s * (t.breite / 2 + z.Z(.5f, 2.3f)), 0, -.75f - i * 1.1f);
                    leute.Add(new() { ort = p, yaw = t.yaw * Mathf.Deg2Rad + z.Z(-.4f, .4f), groesse = z.Z(.95f, 1.05f), koerper = z.I(0, 8), haltung = (Zuschauer.Haltung)z.I(0, 6) });
                }
            }
        }
        static void Publikum(Transform e, List<Zuschauer.Person> leute)
        {
            string p = Stoffe.Aus + "/Texturen/derby_zuschauer.png";
            const int G = 1024;
            var t = new Texture2D(G, G, TextureFormat.RGB24, false);
            t.SetPixels32(MotocrossZuschauer.Bild(G));
            File.WriteAllBytes(p, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(p);
            var o = Leer("Zuschauer", e).gameObject.AddComponent<Zuschauer>();
            o.stoff = Stoffe.Lit("derby_zuschauer", new Stoffe.Satz { farbe = Stoffe.Tex(p, klemmen: true, strom: false) }, 1, Color.white, 0, .22f);
            o.koerper = MotocrossZuschauer.Koerper(Lege);
            o.leute = leute.ToArray();
            Debug.Log($"DERBY Zuschauer: {leute.Count}");
        }

        // ---------- Flutlicht ----------
        static void Masten(Transform e)
        {
            const float H = 23;
            var n = new Netz();
            const float A = .75f;
            for (int k = 0; k < 4; k++)
            {
                // Ecke k und nächste Ecke im Kreis
                Vector3 a = new(k is 0 or 3 ? -A : A, 0, k < 2 ? -A : A);
                int m = (k + 1) % 4;
                Vector3 b = new(m is 0 or 3 ? -A : A, 0, m < 2 ? -A : A);
                Vector3 O(Vector3 q, float h) => q * Mathf.Lerp(1, .5f, h / H) + Vector3.up * h;
                n.Rohr("rostig", O(a, 0), O(a, H), .07f, .05f, 6);
                for (int i = 0; i < 9; i++)
                {
                    float h0 = i * H / 9, h1 = (i + 1) * H / 9;
                    n.Rohr("rostig", O(i % 2 == 0 ? a : b, h0), O(i % 2 == 0 ? b : a, h1), .032f, -1, 5);
                    n.Rohr("rostig", O(a, h1), O(b, h1), .028f, -1, 5);
                }
            }
            n.Kasten("beton", new(0, .3f, 0), new(2.4f, .6f, 2.4f), .05f);
            // Lampenträger: 3 × 5 Strahler, leicht nach unten geneigt, vorn = +Z
            n.Push(Matrix4x4.TRS(new(0, H + 1.4f, .2f), Dreh(20, 0, 0), Vector3.one));
            n.Kasten("rostig", new(0, 0, -.1f), new(5.2f, .12f, .12f));
            Beide(s => n.Kasten("rostig", new(s * 1.3f, 0, -.12f), new(.12f, 2.9f, .10f)));
            for (int x = 0; x < 5; x++) for (int y = 0; y < 3; y++)
            {
                var p = new Vector3((x - 2) * 1.02f, (y - 1) * .96f, .12f);
                n.Kasten("schwarz", p, new(.86f, .78f, .30f), .05f);
                n.Flaeche((x * 3 + y * 5) % 11 == 7 ? "dunkel" : "licht_weiss", p + new Vector3(-.37f, -.33f, .152f), p + new Vector3(-.37f, .33f, .152f), p + new Vector3(.37f, .33f, .152f), p + new Vector3(.37f, -.33f, .152f), Vector3.forward);
            }
            n.Pop();
            var netz = Lege(n.AlsMesh("Flutlichtmast", out var mats));
            for (int i = 0; i < MASTEN.Length; i++)
            {
                float w = MASTEN[i];
                var p = Rund(w, 76);
                Ding("Mast", e, netz, mats, p, Hinein(w));
                DerbyLicht.Flut(e, p + Vector3.up * (H + 1.2f) + Hinein(w) * Vector3.forward * .8f, Rund(w + 180, 6), i is 2 or 5);
            }
            // Lichterketten von Mast zu Mast, dazu Leitungen
            n = new Netz();
            for (int i = 0; i < MASTEN.Length; i++)
            {
                Vector3 a = Rund(MASTEN[i], 75.2f, 15), b = Rund(MASTEN[(i + 1) % MASTEN.Length], 75.2f, 15);
                const int K = 30;
                Vector3 P(int k) { float t = k / (float)K; return Vector3.Lerp(a, b, t) - Vector3.up * (4 * t * (1 - t) * 4.2f); }
                for (int k = 0; k < K; k++)
                {
                    n.Rohr("schwarz", P(k), P(k + 1), .014f, -1, 4);
                    if (k > 0) n.Kasten("birne", P(k) - Vector3.up * .12f, new(.13f, .17f, .13f), .045f);
                }
            }
            Ding("Lichterketten", e, n);
        }

        /// Riesenschild über der Nordmauer, genau in Startrichtung
        static void Grosstafel(Transform e)
        {
            var o = Leer("Großtafel", e, Rund(0, 71), Hinein(0));
            var n = new Netz();
            const float B = 24, H = 6;
            Tafel(n, "banner_licht", 0, new(0, 11.2f, 0), B, H, Quaternion.identity);
            n.Kasten("rostig", new(0, 11.2f, -.12f), new(B + .5f, H + .5f, .16f), .03f);
            for (int i = 0; i < 5; i++)
            {
                float x = (i - 2) * 5.6f;
                Rohre(n, "rostig", .14f, new(x, 0, -.4f), new(x, 14.6f, -.4f));
                Rohre(n, "rostig", .09f, new(x, 13, -.4f), new(x, 0, -6));
                Rohre(n, "rostig", .07f, new(x, 6, -.4f), new(x, 4, -4.2f));
            }
            for (int i = 0; i < 9; i++)
            {
                float x = (i - 4) * 2.8f;
                Rohre(n, "stahl", .03f, new(x, 14.4f, -.1f), new(x, 14.9f, 1.1f));
                n.Kasten("schwarz", new(x, 14.85f, 1.2f), new(.5f, .16f, .3f), .03f);
                n.Kasten("licht_weiss", new(x, 14.76f, 1.2f), new(.42f, .02f, .22f));
            }
            Ding("Schild", o, n);
            Wrack(o, 3, 1, new(0, 14.5f, -.3f), Dreh(-5, 62, 3));
        }

        // ---------- Kran ----------
        static void Gitter(Netz n, string mat, Vector3 a, Vector3 b, float g0, float g1, int felder, Vector3 hoch)
        {
            // Fachwerk mit quadratischem Querschnitt von a nach b
            var d = (b - a).normalized;
            var s = Vector3.Cross(hoch, d).normalized;
            var u = Vector3.Cross(d, s);
            Vector3 P(int k, float t) { float g = Mathf.Lerp(g0, g1, t) / 2; return Vector3.Lerp(a, b, t) + s * (k is 0 or 3 ? -g : g) + u * (k < 2 ? -g : g); }
            for (int k = 0; k < 4; k++)
            {
                n.Rohr(mat, P(k, 0), P(k, 1), .09f, .07f, 5);
                int m = (k + 1) % 4;
                for (int i = 0; i < felder; i++)
                {
                    float t0 = i / (float)felder, t1 = (i + 1f) / felder;
                    n.Rohr(mat, P(i % 2 == 0 ? k : m, t0), P(i % 2 == 0 ? m : k, t1), .04f, -1, 4);
                    n.Rohr(mat, P(k, t1), P(m, t1), .035f, -1, 4);
                }
            }
        }
        const float KRANHOCH = 34;
        static void KranFuss(Transform e)
        {
            var n = new Netz();
            Gitter(n, "blech_ocker", Vector3.zero, new(0, KRANHOCH, 0), 2.4f, 2.0f, 16, Vector3.forward);
            n.Kasten("beton", new(0, .5f, 0), new(6, 1, 6), .08f);
            Ding("Kranturm", e, n, Rund(KRAN, 96));
        }
        public static void Bewegtes(Transform e)
        {
            // Ausleger schwenkt langsam über die Arena, am Haken pendelt ein Wrack
            var k = Leer("Kran", e, Rund(KRAN, 96, KRANHOCH), Hinein(KRAN + 9));
            var g = k.gameObject.AddComponent<Getriebe>();
            g.dreht = new Vector3(0, 17, 0);
            g.dauer = 75;
            var n = new Netz();
            Gitter(n, "blech_ocker", new(0, 1.4f, -14), new(0, 1.4f, 62), 1.7f, 1.1f, 34, Vector3.up);
            Gitter(n, "blech_ocker", new(0, .5f, 0), new(0, 8.5f, 0), 1.8f, .8f, 4, Vector3.forward);
            n.Kasten("blech_weiss", new(1.6f, .4f, 1.6f), new(1.5f, 1.9f, 1.9f), .06f);
            n.Kasten("beton", new(0, .3f, -12.5f), new(2.4f, 2.6f, 2.6f), .05f);
            foreach (float q in new[] { 24f, 46f }) n.Rohr("schwarz", new(0, 8.4f, 0), new(0, 2.2f, q), .04f, -1, 5);
            n.Rohr("schwarz", new(0, 8.4f, 0), new(0, 2.2f, -12), .05f, -1, 5);
            n.Kasten("licht_rot", new(0, 8.8f, 0), new(.3f, .3f, .3f), .08f);
            n.Kasten("licht_rot", new(0, 2.3f, 62), new(.3f, .3f, .3f), .08f);
            Ding("Ausleger", k, n);
            const float SEIL = 17;
            var h = Leer("Haken", k, new(0, .8f, 52));
            var p = h.gameObject.AddComponent<Getriebe>();
            p.dreht = new Vector3(3.2f, 0, 2.1f);
            p.dauer = 8.5f;
            n = new Netz();
            Beide(s => n.Rohr("schwarz", new(s * .25f, 0, 0), new(s * .12f, -SEIL, 0), .022f, -1, 5));
            n.Rohr("rostig", new(0, -SEIL, 0), new(0, -SEIL - .45f, 0), .35f, 1.05f, 18, true);
            n.Rohr("derby_platte", new(0, -SEIL - .45f, 0), new(0, -SEIL - .75f, 0), 1.05f, -1, 18, true);
            Ding("Magnet", h, n);
            Wrack(h, 4, 1, new(.1f, -SEIL - 2.15f, .1f), Dreh(4, 30, -5));

            // Presse: Stempel fährt auf und ab
            var s0 = Leer("Stempel", e, Rund(PRESSE, 71.5f, 6.4f), Hinein(PRESSE));
            g = s0.gameObject.AddComponent<Getriebe>();
            g.faehrt = new Vector3(0, 1.35f, 0);
            g.dauer = 14;
            g.halt = .5f;
            n = new Netz();
            n.Kasten("derby_platte", default, new(6.6f, .8f, 3.2f), .06f);
            n.Kasten("warn", new(0, 0, 1.62f), new(6.4f, .5f, .04f));
            foreach (float x in new[] { -2f, 2f }) n.Rohr("stahl", new(x, .3f, 0), new(x, 4.2f, 0), .28f, -1, 14);
            Ding("Platte", s0, n);

            foreach (var t in arena.tore) for (int s = -1; s <= 1; s += 2)
            {
                var l = Leer("Drehlicht", e, new Vector3(t.x, t.hoehe + .98f, t.z) + Dreh(0, t.yaw, 0) * new Vector3(s * (t.breite / 2 + .28f), 0, .05f));
                g = l.gameObject.AddComponent<Getriebe>();
                g.dreht = new Vector3(0, 360, 0);
                g.dauer = 1.1f;
                g.rundum = true;
                n = new Netz();
                n.Rohr("licht_rot", new(0, -.13f, 0), new(0, .13f, 0), .12f, .10f, 12, true);
                n.Kasten("dunkel", new(0, 0, -.075f), new(.26f, .28f, .12f));
                Ding("Glas", l, n);
                if (s > 0) DerbyLicht.Punkt(Leer("Schein", l, new(0, 0, .5f)).gameObject, new Color(1, .14f, .05f), 2600, 14);
            }
        }
        static void PresseFuss(Transform e)
        {
            var o = Leer("Autopresse", e, Rund(PRESSE, 71.5f), Hinein(PRESSE));
            var n = new Netz();
            n.Kasten("blech_ocker", new(0, 1.4f, 0), new(8.4f, 2.8f, 4.4f), .08f);
            Beide(s => { n.Kasten("blech_ocker", new(s * 3.8f, 6, 0), new(.9f, 8, 2.2f), .06f); n.Kasten("warn", new(s * 3.8f, 6, 1.12f), new(.8f, 7.4f, .03f)); });
            n.Kasten("blech_ocker", new(0, 10.4f, 0), new(9.2f, 1.5f, 3.4f), .1f);
            foreach (float x in new[] { -2f, 2f }) n.Rohr("rostig", new(x, 9.8f, 0), new(x, 13.4f, 0), .5f, -1, 14, true);
            Tafel(n, "banner", 6, new(0, 10.4f, 1.73f), 5.4f, 1.3f, Quaternion.identity);
            n.Kasten("licht_weiss", new(2.9f, 9.5f, 1.6f), new(.5f, .2f, .1f), .03f);
            Ding("Presse", o, n);
            Wrack(o, 3, 2, new(0, 2.8f, 0), Dreh(0, 90, 0), .55f);
        }

        // ---------- Hallen, Schlote, Schrottberge ----------
        static void Hallen(Transform e)
        {
            var n = new Netz();
            var z = new Zufall(8);
            var rauch = Lege(Requisiten.Rauch("Rauch Schlot", 46, 4, 34, 60, 62, 40, .62f, 6, 1.2f));
            // Richtung, Abstand, Breite, Tiefe, Höhe
            foreach (var (w, r, b, t, h) in new[] { (352f, 128f, 60f, 30f, 13f), (46f, 134f, 48f, 34f, 16f), (296f, 126f, 54f, 26f, 12f), (112f, 138f, 58f, 32f, 14f), (215f, 140f, 64f, 30f, 13f), (158f, 146f, 40f, 30f, 18f) })
            {
                n.Push(Matrix4x4.TRS(Rund(w, r), Hinein(w), Vector3.one));
                n.versatz = new(w, 0);
                n.Kasten("wellblech", new(0, h / 2, -t / 2), new(b, h, t));
                n.Kasten("beton", new(0, .6f, .06f), new(b + .2f, 1.2f, .2f));
                // Sägezahndach
                int za = Mathf.RoundToInt(b / 9);
                for (int i = 0; i < za; i++)
                {
                    float x0 = -b / 2 + i * b / za, x1 = x0 + b / za;
                    n.Flaeche("wellblech", new(x0, h, 0), new(x0, h, -t), new(x1, h + 4, -t), new(x1, h + 4, 0), new Vector3(-4, b / za, 0).normalized);
                    n.Flaeche("licht_fenster", new(x1, h + .3f, -.3f), new(x1, h + 3.8f, -.3f), new(x1, h + 3.8f, -t + .3f), new(x1, h + .3f, -t + .3f), Vector3.right);
                    int k = n.Ecke(new(x0, h, 0), Vector3.forward), l = n.Ecke(new(x1, h + 4, 0), Vector3.forward), m = n.Ecke(new(x1, h, 0), Vector3.forward);
                    n.Dreieck("wellblech", k, m, l);
                }
                for (float x = -b / 2 + 2.5f; x < b / 2 - 2; x += 3.4f)
                {
                    bool an = z.Ja(.55f);
                    n.Kasten(an ? "licht_fenster" : "dunkel", new(x, h * .68f, .03f), new(2.3f, 2.2f, .06f));
                    for (int i = -1; i <= 1; i++) n.Kasten("rostig", new(x + i * .76f, h * .68f, .07f), new(.07f, 2.3f, .05f));
                    n.Kasten("rostig", new(x, h * .68f, .07f), new(2.4f, .07f, .05f));
                }
                n.Kasten("dunkel", new(b * .2f, 2.8f, .05f), new(6, 5.6f, .1f));
                n.Pop();
            }
            n.versatz = default;
            // Schlote mit Rauch
            foreach (var (w, r, h) in new[] { (330f, 158f, 46f), (338f, 164f, 40f), (60f, 168f, 52f), (128f, 172f, 44f), (232f, 170f, 48f), (285f, 160f, 38f) })
            {
                var p = Rund(w, r);
                n.Rohr("beton", p, p + Vector3.up * h, 2.6f, 1.7f, 18);
                for (int i = 0; i < 3; i++) n.Rohr("reifen_rot", p + Vector3.up * (h - 2 - i * 5), p + Vector3.up * (h - 4.4f - i * 5), 1.78f + i * .09f, 1.83f + i * .09f, 18);
                n.Kasten("licht_rot", p + new Vector3(1.8f, h, 0), new(.35f, .35f, .35f));
                Rauch(e, rauch, "derby_rauch", p + Vector3.up * h, 1);
            }
            // Gasbehälter, Förderband, Strommasten
            foreach (var (w, r) in new[] { (12f, 150f), (80f, 140f), (260f, 150f) })
            {
                var p = Rund(w, r);
                n.Rohr("rostig", p, p + Vector3.up * 17, 9, -1, 28, true);
                for (int i = 0; i < 4; i++) n.Rohr("stahl", p + Vector3.up * (3 + i * 4.2f), p + Vector3.up * (3.3f + i * 4.2f), 9.12f, -1, 28);
            }
            Gitter(n, "rostig", Rund(312, 92), Rund(318, 122, 22), 2.2f, 2.2f, 14, Vector3.up);
            Ding("Werk", e, n);
        }
        public static GameObject Rauch(Transform e, Mesh m, string stoff, Vector3 p, float g)
        {
            var o = Ding("Rauch", e, m, new[] { stoff }, p);
            o.transform.localScale = Vector3.one * g;
            var r = o.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
            return o;
        }
        /// Halden aus Schrott hinter der zweiten Reihe
        static void Berge(Transform e)
        {
            var z = new Zufall(77);
            var g = Leer("Halden", e);
            foreach (var (w, r, h) in new[] { (8f, 88f, 9f), (52f, 90f, 13f), (142f, 88f, 11f), (222f, 90f, 12f), (310f, 88f, 14f), (344f, 94f, 10f) })
            {
                var n = new Netz();
                float R = h * 1.35f;
                const int N = 620;
                for (int i = 0; i < N; i++)
                {
                    float a = i * 2.39996f, q = Mathf.Sqrt(i / (float)N), k = z.Z(.35f, 1.25f);
                    var p = new Vector3(Mathf.Cos(a) * q * R, (1 - q) * h + z.Z(-.45f, .3f), Mathf.Sin(a) * q * R);
                    n.versatz = new(i * .73f, i * .41f);
                    string stoff = z.Ja(.80f) ? z.Aus("rostig", "rostig", "derby_platte", "stahl", "riffel") : z.Aus("blech_rot", "blech_blau", "blech_grau", "blech_ocker", "blech_gruen");
                    n.Brocken(stoff, p, new(k * z.Z(.7f, 2.6f), k * z.Z(.12f, .5f), k * z.Z(.5f, 1.3f)), z.r);
                    if (i % 9 == 0) n.Rohr("rostig", p, p + new Vector3(z.Z(-1.6f, 1.6f), z.Z(.2f, 1.5f), z.Z(-1.6f, 1.6f)), z.Z(.03f, .09f), -1, 5);
                }
                var o = Ding("Halde", g, n, Rund(w, r));
                for (int i = 0; i < 18; i++) { float a = i * 2.4f + z.Z(-.4f, .4f), q = z.Z(.12f, .92f); Wrack(o.transform, z.I(1, 6), z.I(0, 3), new(Mathf.Cos(a) * q * R, (1 - q) * h + .2f, Mathf.Sin(a) * q * R), Quaternion.FromToRotation(Vector3.up, new Vector3(Mathf.Cos(a) * h, R, Mathf.Sin(a) * h).normalized) * Dreh(0, z.Z(0, 360), 0), z.Z(.5f, .95f)); }
            }
        }
        /// Silhouetten bis zum Horizont: Werke, Silos, Schlote, Hochspannung, dahinter flache Höhenzüge. Der Dunst macht daraus Schichten
        static void Ferne(Transform e)
        {
            var z = new Zufall(505);
            var n = new Netz();
            for (int i = 0; i < 90; i++)
            {
                float w = i * 4 + z.Z(-1.5f, 1.5f), r = z.Z(210, 430);
                n.Push(Matrix4x4.TRS(Rund(w, r, -1), Hinein(w) * Dreh(0, z.Z(-25, 25), 0), Vector3.one));
                n.versatz = new(i * 1.7f, 0);
                int art = z.I(0, 6);
                float b = z.Z(16, 52), h = z.Z(7, 19);
                if (art < 3)
                {
                    n.Kasten(art == 0 ? "beton" : "wellblech", new(0, h / 2, 0), new(b, h, z.Z(12, 24)));
                    if (art == 1) n.Kasten("wellblech", new(b * .22f, h * .8f, 0), new(b * .3f, h * 1.6f, 10));
                    for (float x = -b / 2 + 3; x < b / 2 - 2; x += 5) if (z.Ja(.35f)) n.Kasten("licht_fenster", new(x, h * .6f, 12.1f), new(2, 1.4f, .2f));
                }
                else if (art == 3) for (int k = 0; k < 4; k++) n.Rohr("beton", new((k - 1.5f) * 9, 0, 0), new((k - 1.5f) * 9, 26, 0), 4.2f, -1, 14, true);
                else if (art == 4) { n.Rohr("beton", default, new(0, z.Z(34, 62), 0), 2.6f, 1.5f, 10); n.Kasten("wellblech", new(12, 6, 0), new(22, 12, 14)); }
                else
                {
                    // Hochspannungsmast
                    Gitter(n, "rostig", default, new(0, 38, 0), 6, 1.2f, 7, Vector3.forward);
                    foreach (float y in new[] { 25f, 31f, 36f }) Rohre(n, "rostig", .18f, new(-8, y, 0), new(0, y + 1.2f, 0), new(8, y, 0));
                }
                n.Pop();
            }
            n.versatz = default;
            const int S = 120;
            for (int ring = 0; ring < 2; ring++)
            {
                float r = ring == 0 ? 640 : 980, hoch = ring == 0 ? 26 : 70;
                Vector3 P(int i, bool oben) { float w = i % S * 360f / S; return Rund(w, r + (oben ? 90 : 0), oben ? hoch * (.35f + .9f * Mathf.PerlinNoise(i % S * .31f + ring * 9, 2.5f + ring)) : -6); }
                for (int i = 0; i < S; i++) n.Flaeche("hofboden", P(i, false), P(i, true), P(i + 1, true), P(i + 1, false), (Hinein((i + .5f) * 360f / S) * Vector3.forward + Vector3.up * .5f).normalized);
            }
            Ding("Ferne", e, n).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
        /// Brennende Tonnen neben den Toren und auf der Mauer: warme Punkte im Bild
        static void Feuertonnen(Transform e)
        {
            var feuer = Lege(Requisiten.Feuer("Tonnenfeuer", 5, .7f, 1.5f, .16f, 4));
            var rauch = Lege(Requisiten.Rauch("Tonnenrauch", 14, .4f, 2.6f, 9, 3.4f, 7, .30f, 5, .1f));
            var n = new Netz();
            n.Rohr("rostig", new(0, 0, 0), new(0, .9f, 0), .30f, -1, 16);
            n.Rohr("dunkel", new(0, .7f, 0), new(0, .72f, 0), .29f, -1, 16, true);
            for (int i = 0; i < 8; i++) { float w = i * Mathf.PI / 4; n.Kasten("licht_rot", new(Mathf.Cos(w) * .302f, .25f, Mathf.Sin(w) * .302f), new(.05f, .07f, .05f)); }
            var tonne = Lege(n.AlsMesh("Feuertonne", out var mats));
            foreach (var t in arena.tore) for (int s = -1; s <= 1; s += 2)
            {
                var p = new Vector3(t.x, 5.2f, t.z) + Dreh(0, t.yaw, 0) * new Vector3(s * (t.breite / 2 + 2.2f), 0, -.8f);
                var o = Ding("Feuertonne", e, tonne, mats, p);
                var f = Ding("Flammen", o.transform, feuer, new[] { "derby_feuer" }, new(0, .75f, 0));
                f.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                Rauch(o.transform, rauch, "derby_dampf", new(0, 1.6f, 0), 1);
                DerbyLicht.Punkt(Leer("Schein", o.transform, new(0, 1.6f, 0)).gameObject, new Color(1, .48f, .16f), 5200, 14);
            }
        }
    }
}
