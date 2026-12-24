using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static Derby.DerbyTeile;

namespace Derby
{
    /// Die Arena nach arena.json: Schrottplatz im Abendrot. Boden, Mauer aus Schrott, Tore, Rampen, Fässer, Kisten, Schrotthaufen, Licht.
    /// Was hinter der Mauer steht (Tribünen, Kran, Presse, Hallen, Masten), baut DerbyKulisse.
    public static class DerbyBild
    {
        public static Arena arena;
        static readonly Mesh[] wrackNah = new Mesh[6], wrackFern = new Mesh[6];

        /// Himmelsrichtung in Grad (0 = Nord, 90 = Ost) und Abstand → Ort
        public static Vector3 Rund(float grad, float r, float y = 0) => new(Mathf.Sin(grad * Mathf.Deg2Rad) * r, y, Mathf.Cos(grad * Mathf.Deg2Rad) * r);
        /// Blick zur Mitte
        public static Quaternion Hinein(float grad) => Quaternion.Euler(0, grad + 180, 0);

        public static void Baue(Transform welt)
        {
            Bereit();
            arena = JsonUtility.FromJson<Arena>(File.ReadAllText(SPIEL + "/arena.json"));
            foreach (var t in Glb.Lies(MODELLE + "wracks.glb"))
            {
                int nr = t.name[5] - '0';
                (t.name.EndsWith("_fern") ? wrackFern : wrackNah)[nr] = Lege(t.mesh);
            }
            var fest = Leer("Arena", welt);
            Boden(fest);
            Mauer(fest);
            int nummer = 0;
            foreach (var t in arena.tore) Tor(fest, t, ++nummer);
            foreach (var r in arena.rampen) Rampe(fest, r);
            foreach (var f in arena.felsen) Haufen(fest, f);
            DerbyKulisse.Baue(fest);
            Fest(fest.gameObject);
            Dinge(Leer("Dinge", welt));
            DerbyKulisse.Bewegtes(Leer("Bewegtes", welt));
            DerbyLicht.Stimmungsvoll(welt);
            Debug.Log($"DERBY Arena: {welt.GetComponentsInChildren<MeshRenderer>(true).Length} Objekte");
        }

        // ---------- Boden ----------
        static void Boden(Transform e)
        {
            const float INNEN = 63, MASKE = 140;
            const int S = 96;
            float[] ringe = { 0, 6, 14, 24, 34, 44, 53, INNEN };
            var v = new List<Vector3> { Vector3.zero };
            var tri = new List<int>();
            for (int i = 1; i < ringe.Length; i++) for (int k = 0; k <= S; k++) v.Add(Rund(k * 360f / S, ringe[i]));
            for (int k = 0; k < S; k++) tri.AddRange(new[] { 0, 1 + k, 2 + k });
            for (int i = 1; i < ringe.Length - 1; i++) for (int k = 0; k < S; k++)
            {
                int a = 1 + (i - 1) * (S + 1) + k, b = a + S + 1;
                tri.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }
            Ding("Arenaboden", e, Flach("Arenaboden", v, tri, p => new Vector2(p.x / MASKE + .5f, p.z / MASKE + .5f)), new[] { "arenaboden" });

            // Hof drumherum: leicht wellig, läuft weit hinaus
            v = new();
            tri = new();
            float[] weit = { INNEN - .5f, 70, 80, 95, 115, 150, 210, 320, 700 };
            for (int i = 0; i < weit.Length; i++) for (int k = 0; k <= S; k++)
            {
                float w = k % S * 360f / S, h = i < 3 ? -.02f : (Mathf.PerlinNoise(i * .9f + 3, k % S * .37f) - .45f) * Mathf.Min(4, (weit[i] - 80) * .05f);
                v.Add(Rund(w, weit[i], h));
            }
            for (int i = 0; i < weit.Length - 1; i++) for (int k = 0; k < S; k++)
            {
                int a = i * (S + 1) + k, b = a + S + 1;
                tri.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }
            Ding("Hof", e, Flach("Hof", v, tri, p => new Vector2(p.x, p.z) / 16), new[] { "hofboden" });

            // Reifenspuren und Ölflecken als Decals: Bild 0 Kreisel, 1 Bremsspuren, 2 S-Kurve, 3 Öl
            var z = new Zufall(31);
            var spuren = Leer("Spuren", e);
            Rect[] bild = { new(0, .5f, .5f, .5f), new(.5f, .5f, .5f, .5f), new(0, 0, .5f, .5f), new(.5f, 0, .5f, .5f) };
            for (int i = 0; i < 40; i++)
            {
                int art = i % 5 == 4 ? 3 : i % 5 % 3;
                float g = art == 3 ? z.Z(3, 6.5f) : art == 0 ? z.Z(13, 19) : z.Z(15, 24);
                var p = Rund(z.Z(0, 360), Mathf.Sqrt(z.Z(.02f, 1)) * 50);
                DerbyDecal.Auf(spuren, "spuren", p, z.Z(0, 360), new Vector2(art == 0 || art == 3 ? g : g * .55f, g), bild[art], z.Z(.55f, 1));
            }
            foreach (var t in arena.tore) DerbyDecal.Auf(spuren, "spuren", new Vector3(t.x, 0, t.z) * .86f, t.yaw, new Vector2(9, 17), bild[1], 1);
        }
        static Mesh Flach(string name, List<Vector3> v, List<int> tri, System.Func<Vector3, Vector2> uv1)
        {
            var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(v);
            m.SetUVs(0, v.Select(p => new Vector2(p.x, p.z)).ToList());
            m.SetUVs(1, v.Select(uv1).ToList());
            m.SetColors(v.Select(_ => new Color32(255, 255, 255, 255)).ToList());
            m.subMeshCount = 1;
            m.SetTriangles(tri, 0);
            m.RecalculateNormals();
            m.RecalculateTangents();
            m.RecalculateBounds();
            return Lege(m);
        }

        // ---------- Wracks ----------
        /// Schrottauto mit Fernstufe; platt = Höhe nach der Presse (1 = ganz)
        public static GameObject Wrack(Transform e, int nr, int ton, Vector3 p, Quaternion dreh, float platt = 1)
        {
            var o = Leer("Wrack", e, p, dreh);
            o.localScale = new Vector3(platt < 1 ? 1.06f : 1, platt, platt < 1 ? 1.03f : 1);
            string[] m = { $"wrack{nr}_{"abc"[ton % 3]}" };
            var a = Ding("nah", o, wrackNah[nr], m).GetComponent<MeshRenderer>();
            var b = Ding("fern", o, wrackFern[nr], m).GetComponent<MeshRenderer>();
            var l = o.gameObject.AddComponent<LODGroup>();
            l.SetLODs(new[] { new LOD(.09f, new Renderer[] { a }), new LOD(.006f, new Renderer[] { b }) });
            l.RecalculateBounds();
            return o.gameObject;
        }
        static readonly float[] HOCH = { 0, 1.28f, 1.21f, 1.45f, 1.45f, 1.35f };
        /// Turm aus gepressten Autos, liefert die Höhe
        public static float Pressstapel(Transform e, Vector3 p, float yaw, int n, Zufall z)
        {
            float y = p.y;
            for (int i = 0; i < n; i++)
            {
                int nr = z.I(1, 6);
                float s = z.Z(.27f, .42f);
                Wrack(e, nr, z.I(0, 3), new(p.x + z.Z(-.14f, .14f), y, p.z + z.Z(-.14f, .14f)), Dreh(z.Z(-1.5f, 1.5f), yaw + z.Z(-6, 6) + (z.Ja(.5f) ? 180 : 0), z.Z(-1.5f, 1.5f)), s);
                y += HOCH[nr] * s * .93f;
            }
            return y;
        }

        // ---------- Mauer ----------
        static bool Frei(float grad, float weit) => arena.tore.All(t => Mathf.Abs(Mathf.DeltaAngle(grad, Mathf.Atan2(t.x, t.z) * Mathf.Rad2Deg)) > weit);
        /// Himmelsrichtungen der Tribünen
        public static readonly float[] TRIBUENEN = { 90, 180, 270 };
        public static bool Tribuene(float grad, float halb) => TRIBUENEN.Any(t => Mathf.Abs(Mathf.DeltaAngle(grad, t)) < halb);

        static void Mauer(Transform e)
        {
            var z = new Zufall(404);
            var g = Leer("Mauer", e);
            var leiste = LeitwandNetz();
            var reifen = ReifenwandNetz();
            const int N = 72;
            for (int i = 0; i < N; i++)
            {
                float w = i * 360f / N;
                if (!Frei(w, 4.6f)) continue;
                var p = Rund(w, arena.halbmesser);
                var dreh = Hinein(w);
                Ding("Leitwand", g, leiste.mesh, leiste.mats, p, dreh);
                int art = i % 9 is 2 or 6 ? 1 : i % 9 is 4 ? 2 : z.Ja(.5f) ? 0 : 3;
                bool niedrig = Tribuene(w, 17.5f);
                if (niedrig && art > 1) art = 0;
                var m = Leer("Abschnitt", g, Rund(w, arena.halbmesser + .55f), dreh);
                if (art == 1) Ding("Reifenwand", m, reifen.mesh, reifen.mats, new(0, 0, .02f));
                else if (art == 0) Blechwand(m, z, niedrig ? 2.35f : 2.9f, i);
                else if (art == 2) Container(m, new(0, 0, -1.25f), 90, z, z.I(0, 6));
                else for (int k = 0; k < 2; k++) { Wrack(m, z.I(1, 6), z.I(0, 3), new(z.Z(-.2f, .2f), .55f + k * 1.22f, -.95f), Dreh(0, 90 + z.Z(-5, 5) + (z.Ja(.5f) ? 180 : 0), z.Z(-3, 3)), k == 0 ? .86f : .95f); }
                if (art == 2 && z.Ja(.6f)) Wrack(m, z.I(1, 6), z.I(0, 3), new(z.Z(-.6f, .6f), 2.6f, -1.2f), Dreh(0, z.Z(60, 120), 0));
            }
            // Zweite Reihe dahinter: Containerstapel und Türme aus gepressten Autos
            for (float w = 3; w < 360; w += 6.4f)
            {
                if (!Frei(w, 9) || Tribuene(w, 21)) continue;
                var p = Rund(w, arena.halbmesser + 6.3f);
                if (z.Ja(.42f))
                {
                    int hoch = z.I(2, 4);
                    for (int k = 0; k < hoch; k++) Container(g, p + Vector3.up * 2.6f * k + Rund(w, z.Z(-.3f, .3f)), w + 90 + z.Z(-2.5f, 2.5f), z, z.I(0, 6));
                    if (z.Ja(.5f)) Wrack(g, z.I(1, 6), z.I(0, 3), p + Vector3.up * 2.6f * hoch, Dreh(0, w + z.Z(40, 140), 0));
                }
                else for (int k = -1; k <= 1; k += 2)
                {
                    var q = p + Hinein(w) * new Vector3(k * 1.75f, 0, z.Z(-.5f, .5f));
                    Pressstapel(g, q, w + z.Z(-10, 10), z.I(7, 13), z);
                }
            }
        }

        /// Betonleitwand 5,3 m, Vorderkante auf dem Mauerkreis, unten rot-weiß
        static (Mesh mesh, string[] mats) LeitwandNetz()
        {
            var n = new Netz();
            const float B = 2.66f;
            Vector2[] profil = { new(0, 0), new(0, .08f), new(-.10f, .32f), new(-.22f, .92f), new(-.42f, .92f) };
            // Profil zieht entlang X, x = Abstand nach vorn
            n.Profil("beton", profil, -B, B, 0, 0);
            for (int i = 0; i < 6; i++) n.Kasten(i % 2 == 0 ? "reifen_rot" : "reifen_weiss", new(-B + (i + .5f) * B / 3, .93f, -.32f), new(B / 3 - .01f, .10f, .24f), .012f);
            for (int s = -1; s <= 1; s += 2) n.Rohr("rostig", new(s * (B - .25f), .9f, -.36f), new(s * (B - .25f), 1.12f, -.36f), .02f);
            var m = Lege(n.AlsMesh("Leitwand", out var mats));
            return (m, mats);
        }
        /// Reifenstapel, oben bunt gestrichen
        static (Mesh mesh, string[] mats) ReifenwandNetz()
        {
            var n = new Netz();
            var z = new Zufall(12);
            for (int k = 0; k < 8; k++)
            {
                float x = -2.31f + k * .66f;
                int hoch = 8 + z.I(0, 3);
                for (int i = 0; i < hoch; i++) Reifen(n, i == hoch - 1 ? (k % 2 == 0 ? "reifen_rot" : "reifen_weiss") : "reifen_alt", new(x + z.Z(-.03f, .03f), .14f + i * .275f, -.36f + z.Z(-.03f, .03f)), z.Z(.31f, .34f), .27f, 11);
            }
            var m = Lege(n.AlsMesh("Reifenwand", out var mats));
            return (m, mats);
        }
        static readonly string[] BLECHE = { "blech_rot", "blech_blau", "blech_gruen", "blech_ocker", "blech_grau", "rostig" };
        /// Zusammengeschweißte Wand aus alten Blechen an Stahlpfosten, manchmal mit Banner
        static void Blechwand(Transform e, Zufall z, float hoch, int nr)
        {
            var n = new Netz();
            n.versatz = new(z.Z(0, 9), z.Z(0, 9));
            for (int i = 0; i <= 3; i++)
            {
                float x = -2.6f + i * 1.733f;
                n.Kasten("rostig", new(x, hoch * .5f + .1f, -.24f), new(.12f, hoch + .2f, .16f), .01f);
                n.Rohr("rostig", new(x, hoch * .8f, -.3f), new(x, 0, -1.7f), .045f);
            }
            for (float x = -2.65f; x < 2.5f;)
            {
                float b = Mathf.Min(z.Z(.75f, 1.6f), 2.66f - x), h = hoch + z.Z(-.25f, .45f);
                Platte(n, z.Aus("wellblech", "wellblech", "rostig", "derby_platte", "blech_rot", "blech_blau", "blech_grau", "blech_ocker", "riffel"), new(x + b / 2, h / 2 + .05f, -.12f + z.Z(-.03f, .03f)), new(b + .06f, h, .03f), Dreh(z.Z(-2, 1), 0, z.Z(-1.6f, 1.6f)), 3);
                x += b;
            }
            if (z.Ja(.55f)) Platte(n, z.Aus(BLECHE), new(z.Z(-1.6f, 1.6f), z.Z(1.2f, 1.9f), -.07f), new(z.Z(.7f, 1.3f), z.Z(.5f, .9f), .02f), Dreh(0, 0, z.Z(-12, 12)), 3);
            if (nr % 2 == 0) Tafel(n, "banner", (nr / 2 * 5 + 3) % 13, new(0, hoch * .68f, -.035f), 4.4f, 1.1f, Dreh(0, 0, z.Z(-1.5f, 1.5f)));
            for (float x = -2.4f; x < 2.5f; x += z.Z(.35f, .7f)) Stachel(n, new(x, hoch + .05f, -.24f), new(z.Z(-.3f, .3f), 1, .55f), z.Z(.3f, .55f), .03f);
            Ding("Blechwand", e, n);
        }

        static readonly Dictionary<int, (Mesh, string[])> containerNetze = new();
        /// Seecontainer 6,06 × 2,59 × 2,44 mit echten Sicken; yaw = Richtung der langen Achse
        public static void Container(Transform e, Vector3 p, float yaw, Zufall z, int farbe)
        {
            farbe = Mathf.Min(farbe, BLECHE.Length - 1);
            if (!containerNetze.TryGetValue(farbe, out var c) || !c.Item1)
            {
                var n = new Netz();
                n.versatz = new(farbe * 1.37f, farbe * .7f);
                string f = BLECHE[farbe];
                const float L = 6.06f, H = 2.59f, B = 2.44f;
                n.Kasten(f, new(0, H - .06f, 0), new(B - .06f, .05f, L - .06f));
                n.Kasten("dunkel", new(0, .10f, 0), new(B - .06f, .08f, L - .06f));
                Beide(s =>
                {
                    // Seiten: Trapezsicken
                    const int K = 22;
                    float t = (L - .3f) / K, x = s * (B / 2 - .05f);
                    var a = new Vector3(s, 0, 0);
                    for (int i = 0; i < K; i++)
                    {
                        float q = -L / 2 + .15f + i * t, tief = s * -.036f;
                        Vector3 P(float dz, float dx, float y) => new(x + dx, y, q + dz);
                        float u = .16f, o = H - .12f;
                        n.Flaeche(f, P(0, 0, u), P(0, 0, o), P(t * .34f, 0, o), P(t * .34f, 0, u), a);
                        n.Flaeche(f, P(t * .34f, 0, u), P(t * .34f, 0, o), P(t * .5f, tief, o), P(t * .5f, tief, u), new Vector3(s, 0, .75f).normalized);
                        n.Flaeche(f, P(t * .5f, tief, u), P(t * .5f, tief, o), P(t * .84f, tief, o), P(t * .84f, tief, u), a);
                        n.Flaeche(f, P(t * .84f, tief, u), P(t * .84f, tief, o), P(t, 0, o), P(t, 0, u), new Vector3(s, 0, -.75f).normalized);
                    }
                    n.Kasten(f, new(s * (B / 2 - .05f), .09f, 0), new(.1f, .16f, L), .01f);
                    n.Kasten(f, new(s * (B / 2 - .05f), H - .06f, 0), new(.1f, .11f, L), .01f);
                    foreach (int k in new[] { -1, 1 }) n.Kasten(f, new(s * (B / 2 - .07f), H / 2, k * (L / 2 - .07f)), new(.15f, H, .15f), .012f);
                    // Türen vorn, glatte Wand hinten
                    n.Kasten(f, new(s * .56f, H / 2, L / 2 - .06f), new(1.08f, H - .22f, .05f), .01f);
                    foreach (float q in new[] { .32f, .82f }) n.Rohr("stahl", new(s * q, .12f, L / 2 - .01f), new(s * q, H - .1f, L / 2 - .01f), .022f, -1, 6);
                });
                n.Kasten(f, new(0, H / 2, -L / 2 + .06f), new(B - .2f, H - .16f, .05f), .01f);
                c = (Lege(n.AlsMesh("Container " + f, out var mats)), mats);
                containerNetze[farbe] = c;
            }
            Ding("Container", e, c.Item1, c.Item2, p, Dreh(0, yaw + (z.Ja(.5f) ? 180 : 0), 0));
        }

        // ---------- Tore ----------
        static void Tor(Transform e, Platz t, int nr)
        {
            // +Z zeigt in die Arena, der Gang liegt bei −Z
            var o = Leer("Tor " + nr, e, new(t.x, 0, t.z), Dreh(0, t.yaw, 0));
            var z = new Zufall(90 + nr);
            float b = t.breite / 2, h = t.hoehe;
            for (int s = -1; s <= 1; s += 2)
                for (int k = 0; k < 2; k++)
                    for (int y = 0; y < 2; y++) Container(o, new(s * (b + 1.35f), y * 2.6f, -3.4f - k * 6.15f), 0, z, (nr + k + y * 2) % 6);
            var n = new Netz();
            n.Kasten("wellblech", new(0, h + .12f, -7.2f), new(t.breite + .4f, .12f, 13.6f));
            for (int i = 0; i < 5; i++) n.Kasten("rostig", new(0, h - .05f, -1.6f - i * 2.8f), new(t.breite + .2f, .28f, .22f), .015f);
            n.Kasten("dunkel", new(0, h / 2, -13.9f), new(t.breite + .4f, h + .2f, .1f));
            n.Kasten("licht_rot", new(0, h - .45f, -13.8f), new(1.6f, .10f, .05f));
            // Rahmen: Träger mit Warnstreifen, Querbalken, Schild
            Beide(s =>
            {
                n.Kasten("rostig", new(s * (b + .28f), h / 2 + .3f, .05f), new(.5f, h + .6f, .5f), .03f);
                n.Kasten("warn", new(s * (b + .28f), 1.25f, .06f), new(.54f, 2.1f, .54f), .02f);
                Rohre(n, "rostig", .07f, new(s * (b + .3f), h + .5f, .1f), new(s * (b + 1.9f), 0, 1.0f - .9f));
                n.Kasten("schwarz", new(s * (b + .28f), h + .75f, .05f), new(.2f, .16f, .2f), .02f);
                for (int i = 0; i < 4; i++) Stachel(n, new(s * (b + .28f), 2.6f + i * .4f, .3f), new(s * -.15f, .1f, 1), .5f, .05f);
            });
            n.Kasten("rostig", new(0, h + .32f, .05f), new(t.breite + 1.6f, .55f, .45f), .03f);
            Tafel(n, "banner_licht", 13, new(0, h + 1.15f, .16f), 4.6f, 1.15f, Quaternion.identity);
            n.Kasten("dunkel", new(0, h + 1.15f, .06f), new(4.8f, 1.3f, .16f), .02f);
            Beide(s => Rohre(n, "rostig", .05f, new(s * 2.1f, h + .5f, -.1f), new(s * 2.1f, h + 2.0f, -.1f), new(s * 2.8f, h + .3f, -1.2f)));
            Ding("Rahmen", o, n);
            Wrack(o, 1 + nr % 5, nr, new(0, h + 1.9f, -.6f), Dreh(-7, nr * 9 - 20, 4));
            // Kettenvorhang: beginnt hinter dem Balken, hängt fast bis zum Boden
            n = new Netz();
            for (float x = -b + .12f; x < b; x += .21f)
            {
                float unten = z.Z(.25f, .9f), schief = z.Z(-.03f, .03f);
                int i = 0;
                for (float y = h; y > unten; y -= .15f, i++)
                {
                    var p = new Vector3(x + schief * (h - y) * .4f, y - .075f, -.25f + schief);
                    if (i % 2 == 0) n.Kasten("stahl", p, new(.075f, .17f, .022f), .006f); else n.Kasten("rostig", p, new(.022f, .17f, .075f), .006f);
                }
            }
            Ding("Kettenvorhang", o, n);
        }

        // ---------- Rampen ----------
        static void Rampe(Transform e, Platz r)
        {
            var o = Leer("Rampe", e, new(r.x, 0, r.z), Dreh(0, r.yaw, 0));
            var n = new Netz();
            float b = r.breite / 2, l = r.laenge / 2, h = r.hoehe;
            float Y(float z) => (z + l) / r.laenge * h;
            var auf = new Vector3(0, r.laenge, -h).normalized;
            // Fahrbahn aus vier Blechbahnen, Oberkante genau auf dem Keil
            for (int i = 0; i < 4; i++)
            {
                float x0 = -b + .22f + i * (r.breite - .44f) / 4, x1 = x0 + (r.breite - .44f) / 4 - .02f;
                n.versatz = new(i * .37f, i * .9f);
                for (int k = 0; k < 4; k++)
                {
                    float z0 = -l + k * r.laenge / 4, z1 = z0 + r.laenge / 4 - .015f;
                    n.Flaeche((i + k) % 5 == 0 ? "derby_platte" : "riffel", new(x0, Y(z0), z0), new(x0, Y(z1), z1), new(x1, Y(z1), z1), new(x1, Y(z0), z0), auf);
                }
            }
            n.versatz = default;
            Beide(s =>
            {
                // Randstreifen gelb-schwarz, damit man die Rampe bei Tempo sieht
                float x0 = s * (b - .22f), x1 = s * b;
                n.Flaeche("warn", new(x0, Y(-l), -l), new(x0, h, l), new(x1, h, l), new(x1, Y(-l), -l), auf);
                n.Flaeche("warn", new(x1, 0, -l), new(x1, h, l), new(x1, h - .32f, l), new(x1, 0, -l + .32f / h * r.laenge), new(s, 0, 0));
                for (int i = 1; i <= 4; i++)
                {
                    float q = -l + i * r.laenge / 4 - .1f;
                    n.Kasten("rostig", new(s * (b - .12f), Y(q) / 2 - .02f, q), new(.12f, Y(q) - .05f, .12f), .01f);
                    if (i > 1) n.Rohr("rostig", new(s * (b - .12f), .05f, q - r.laenge / 4), new(s * (b - .12f), Y(q) - .1f, q), .035f);
                }
            });
            n.Kasten("warn", new(0, h - .14f, l + .015f), new(r.breite, .28f, .05f), .01f);
            for (int i = 0; i < 4; i++) n.Kasten("rostig", new(0, Y(-l + (i + 1) * r.laenge / 4 - .1f) - .10f, -l + (i + 1) * r.laenge / 4 - .1f), new(r.breite - .1f, .12f, .10f));
            // darunter gestapelte Reifen
            var z = new Zufall((int)(r.x * 7 + r.z));
            for (float x = -b + .7f; x < b - .4f; x += .78f) for (int i = 0; i < 5; i++) Reifen(n, "reifen_alt", new(x + z.Z(-.05f, .05f), .14f + i * .27f, l - .55f + z.Z(-.06f, .06f)), .35f, .26f, 11);
            Ding("Keil", o, n);
            var p = Ding("Pfeile", o, Pfeile(r, Y, auf), new Vector3(0, .012f, 0));
        }
        /// Zwei große Winkel in Fahrtrichtung, aufgemalt
        static Netz Pfeile(Platz r, System.Func<float, float> Y, Vector3 auf)
        {
            var n = new Netz();
            for (int i = 0; i < 2; i++)
            {
                float q = -1.8f + i * 2.2f;
                foreach (int s in new[] { -1, 1 })
                {
                    Vector3 P(float x, float z) => new(s * x, Y(z), z);
                    n.Flaeche("reifen_weiss", P(0, q + 1.1f), P(0, q + 1.7f), P(1.5f, q + .4f), P(1.5f, q - .2f), auf);
                }
            }
            return n;
        }

        // ---------- Schrotthaufen ----------
        /// Prallkörper: Betonbrocken, gepresste Würfel, Motorblöcke, Moniereisen. r = Halbmesser, hoehe = Höhe
        static void Haufen(Transform e, Platz f)
        {
            var o = Leer("Schrotthaufen", e, new(f.x, 0, f.z), Dreh(0, f.yaw, 0));
            var z = new Zufall((int)(f.x * 13 + f.z * 7));
            var n = new Netz();
            float r = f.r;
            for (int i = 0; i < 46; i++)
            {
                // Spirale von innen nach außen: innen hoch und grob, außen klein
                float t = i / 46f, w = i * 2.4f, q = r * Mathf.Sqrt(t) * .92f, g = Mathf.Lerp(.62f, .26f, t) * r * z.Z(.6f, 1.15f);
                n.versatz = new(i * .53f, i * .29f);
                n.Brocken(i % 7 == 3 ? "rostig" : i % 11 == 5 ? "derby_platte" : "beton", new(Mathf.Cos(w) * q, (1 - t) * f.hoehe * .52f + g * .15f, Mathf.Sin(w) * q), new Vector3(z.Z(.8f, 1.5f), z.Z(.45f, .8f), z.Z(.8f, 1.3f)) * g, z.r);
            }
            for (int i = 0; i < 9; i++)
            {
                float w = z.Z(0, 6.28f);
                Vector3 a = new(Mathf.Cos(w) * r * .4f, f.hoehe * z.Z(.3f, .7f), Mathf.Sin(w) * r * .4f), c = a + new Vector3(Mathf.Cos(w) * z.Z(.2f, .6f), z.Z(.4f, .9f), Mathf.Sin(w) * z.Z(.2f, .6f));
                Rohre(n, "rostig", .018f, a, c, c + new Vector3(z.Z(-.3f, .3f), z.Z(-.1f, .3f), z.Z(-.3f, .3f)));
            }
            for (int i = 0; i < 70; i++) { float w = z.Z(0, 6.28f), q = r * z.Z(.8f, 1.3f), g = z.Z(.05f, .20f); n.Brocken(i % 4 == 0 ? "rostig" : "beton", new(Mathf.Cos(w) * q, g * .25f, Mathf.Sin(w) * q), new(g, g * .7f, g), z.r); }
            Ding("Brocken", o, n);
            Wrack(o, 1 + z.I(0, 5), z.I(0, 3), new(0, f.hoehe * .42f, 0), Dreh(z.Z(-16, 16), z.Z(0, 360), z.Z(-14, 14)), .42f).transform.localScale = new Vector3(.95f, .62f, .70f) * (r / 1.8f);
        }

        // ---------- Fässer und Kisten ----------
        static void Dinge(Transform e)
        {
            var n = new Netz();
            const float R = .43f, H = .55f;
            // Mantel mit Sicken, Bild läuft einmal herum
            (float y, float r)[] mantel = { (-H, R * .97f), (-H + .04f, R * 1.03f), (-H + .07f, R), (-.20f, R), (-.18f, R * 1.035f), (-.16f, R), (.16f, R), (.18f, R * 1.035f), (.20f, R), (H - .07f, R), (H - .04f, R * 1.03f), (H, R * .97f) };
            const int S = 22;
            for (int k = 0; k < mantel.Length - 1; k++) for (int i = 0; i < S; i++)
            {
                float a = i * Mathf.PI * 2 / S, b = (i + 1) * Mathf.PI * 2 / S;
                Vector3 P(float w, (float y, float r) q) => new(Mathf.Cos(w) * q.r, q.y, Mathf.Sin(w) * q.r);
                Vector3 na = new(Mathf.Cos(a), 0, Mathf.Sin(a)), nb = new(Mathf.Cos(b), 0, Mathf.Sin(b));
                Woelbung(n, "fass", P(b, mantel[k]), P(b, mantel[k + 1]), P(a, mantel[k + 1]), P(a, mantel[k]), nb, na, Rect.MinMaxRect(1 - (i + 1f) / S, (mantel[k].y + H) / (2 * H), 1 - i / (float)S, (mantel[k + 1].y + H) / (2 * H)));
            }
            n.Rohr("derby_platte", new(0, H - .035f, 0), new(0, H - .03f, 0), R * .97f, -1, S, true);
            n.Rohr("stahl", new(.22f, H - .03f, 0), new(.22f, H - .01f, 0), .045f, -1, 10, true);
            var fass = Lege(n.AlsMesh("Fass", out var fm));
            for (int i = 0; i < arena.faesser.Length; i++) Setze("Fass " + i, fass, fm, arena.faesser[i], H, Dingart.Fass, i, i * 47);

            n = new Netz();
            const float K = .6f;
            for (int a = 0; a < 3; a++) for (int s = -1; s <= 1; s += 2)
            {
                var dreh = a == 0 ? Dreh(0, s * 90, 0) : a == 1 ? Dreh(s * -90, 0, 0) : Dreh(0, s > 0 ? 0 : 180, 0);
                n.Push(Matrix4x4.TRS(default, dreh, Vector3.one));
                for (int i = 0; i < 5; i++) { n.versatz = new(i * .31f + a, i * .77f + s); n.Kasten("holz", new(0, -.44f + i * .22f, K - .05f), new(1.12f, .205f, .03f), .006f); }
                n.versatz = new(a, 3 + s);
                Beide(q => { n.Kasten("holz", new(q * .53f, 0, K - .015f), new(.13f, 1.19f, .03f), .006f); n.Kasten("holz", new(0, q * .53f, K - .016f), new(.94f, .13f, .028f), .006f); });
                n.Push(Matrix4x4.TRS(new(0, 0, K - .018f), Dreh(0, 0, 45), Vector3.one));
                n.Kasten("holz", default, new(1.28f, .12f, .024f), .006f);
                n.Pop();
                Beide(q => Beide(p => n.Kasten("derby_platte", new(q * .54f, p * .54f, K), new(.12f, .12f, .012f), .003f)));
                n.Pop();
            }
            var kiste = Lege(n.AlsMesh("Kiste", out var km));
            for (int i = 0; i < arena.kisten.Length; i++) Setze("Kiste " + i, kiste, km, arena.kisten[i], K, Dingart.Kiste, i, arena.kisten[i].yaw);

            void Setze(string name, Mesh m, string[] mats, Platz p, float y, Dingart art, int nr, float yaw)
            {
                var o = Ding(name, e, m, mats, new(p.x, y, p.z), Dreh(0, yaw, 0));
                var d = o.AddComponent<Feldding>();
                d.art = art;
                d.nummer = nr;
            }
        }
    }
}
