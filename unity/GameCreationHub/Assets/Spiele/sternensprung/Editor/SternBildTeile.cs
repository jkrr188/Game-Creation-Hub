using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sternensprung
{
    /// Alle Bausteine außer Insel und Deko. Trittflächen liegen auf y = 0 und haben genau das Maß aus dem JSON;
    /// feste Teile sind warm (Stein, Gras, Holz), bewegte blau mit gelbem Rand, gefährliche rot, wacklige orange und gesprungen
    public static partial class SternBild
    {
        static Mesh sternNetz, muenzNetz;

        public static GameObject Baustein(Transform eltern, Baustein b)
        {
            Bereit();
            var o = b.art switch
            {
                "insel" => Insel(eltern, b),
                "block" => Block(eltern, b),
                "scheibe" => Scheibe(eltern, b),
                "bruecke" => Bruecke(eltern, b),
                "wackel" => Wackel(eltern, b),
                "trampolin" => Trampolin(eltern, b),
                "band" => Band(eltern, b),
                "stacheln" => Stacheln(eltern, b),
                "balken" => Balken(eltern, b),
                "checkpoint" => Checkpoint(eltern, b),
                "stern" => Stern(eltern),
                "muenze" => Muenze(eltern),
                "ziel" => Ziel(eltern),
                "deko" => Deko(eltern, b),
                _ => Block(eltern, b),
            };
            o.name = $"{b.art} {b.nr}";
            return o;
        }
        static bool Faehrt(Baustein b) => b.weg != null && b.weg.Length > 0 || b.dreh != 0;
        static Vector3 Mass(Baustein b, Vector3 sonst) => b.groesse.x > 0 ? b.groesse : sonst;

        static GameObject Block(Transform e, Baustein b)
        {
            var g = Mass(b, new(3, 1, 3));
            var z = new Zufall(77 + b.nr);
            var m = new Modell();
            var o = Leer(e, "Block");
            bool faehrt = Faehrt(b);
            if (b.mat == "holz") Bohlen(m, g, z);
            else if (b.mat == "fels") Wand(m, g, z);
            else if (faehrt || b.mat == "metall") Kachel(m, g);
            else Quader(m, g, b.gras, z);
            if (b.gras)
            {
                var gras = new Modell();
                Grasdecke(gras, m, g, z);
                Setze(o.transform, "Wiese", gras, false, true);
            }
            if (faehrt) Schwebekern(o.transform, m, -g.y, Mathf.Min(g.x, g.z) * .22f);
            Setze(o.transform, "Netz", m);
            return o;
        }

        /// Gemauerter Quader: vier Steine je Lage mit weichen Fugen
        static void Quader(Modell m, Vector3 g, bool gras, Zufall z)
        {
            int nx = Mathf.Max(1, Mathf.RoundToInt(g.x / 1.25f)), nz = Mathf.Max(1, Mathf.RoundToInt(g.z / 1.25f)), ny = Mathf.Max(1, Mathf.RoundToInt(g.y / .6f));
            m.Kissen("st_stein2", new(0, -g.y / 2 - .02f, 0), g - new Vector3(.1f, .1f, .1f), .05f);
            float hy = g.y / ny;
            for (int y = 0; y < ny; y++)
            {
                int kx = y % 2 == 1 && nx > 1 ? nx + 1 : nx;
                for (int i = 0; i < kx; i++) for (int k = 0; k < nz; k++)
                {
                    // Lagen gegeneinander versetzt, innen liegende Steine spart das Netz nicht ein (sind nur wenige)
                    float x0 = kx == nx ? i / (float)nx : Mathf.Max(0, (i - .5f) / nx), x1 = kx == nx ? (i + 1f) / nx : Mathf.Min(1, (i + .5f) / nx);
                    var gr = new Vector3((x1 - x0) * g.x - .025f, hy - .025f, g.z / nz - .025f);
                    var mitte = new Vector3(((x0 + x1) / 2 - .5f) * g.x, -hy * (y + .5f), ((k + .5f) / nz - .5f) * g.z);
                    // obere Lage bleibt eben und füllt genau das Maß
                    float s = z.Z(0, 50);
                    if (y == 0) { gr.y = hy; mitte.y = -hy / 2; }
                    int lage = y;
                    m.Kissen(z.Ja(.24f) ? "st_stein2" : "st_stein", mitte, gr, .09f, 3, p => lage == 0 && p.y > -.09f ? 0 : -.045f * Rausch.Drei(p.x * 2.2f + s, p.y * 2.2f, p.z * 2.2f));
                }
            }
        }

        /// Wiese auf einem Block: Polster mit überhängendem Rand, Trittfläche auf 0
        static void Grasdecke(Modell halme, Modell m, Vector3 g, Zufall z)
        {
            float dick = Mathf.Min(.24f, g.y * .4f);
            float s = z.Z(0, 40);
            m.Kissen("st_gras", new(0, -dick / 2 + .004f, 0), new(g.x + .1f, dick, g.z + .1f), .1f, 4, p => p.y > -dick * .5f ? 0 : .06f * (Rausch.Drei(p.x * 3 + s, 0, p.z * 3) - .3f));
            for (int i = 0; i < g.x * g.z * 9; i++) Bueschel(halme, new(z.Z(-.47f, .47f) * g.x, -.005f, z.Z(-.47f, .47f) * g.z), z, z.Z(.07f, .15f), 5, GRAESER[z.I(0, 5)]);
            Rand(halme, g, z);
            if (z.Ja(.7f)) for (int i = 0; i < 4; i++) Blume(halme, new(z.Z(-.42f, .42f) * g.x, 0, z.Z(-.42f, .42f) * g.z), z.Z(.7f, 1), z.Aus(F.Weiss, F.Gelb, F.Pink), z);
        }
        static void Rand(Modell halme, Vector3 g, Zufall z)
        {
            for (int seite = 0; seite < 4; seite++)
            {
                var aus = Quaternion.Euler(0, seite * 90, 0) * Vector3.forward;
                var quer = new Vector3(aus.z, 0, -aus.x);
                float lang = (seite % 2 == 0 ? g.x : g.z), weit = (seite % 2 == 0 ? g.z : g.x) / 2 + .03f;
                for (float t = -lang / 2; t < lang / 2; t += .035f)
                {
                    float h = z.Z(.12f, .3f) * (.6f + .8f * Rausch.Drei(t * 2.4f + seite * 9, g.x, 2));
                    halme.Halm("st_blatt", aus * (weit - z.Z(0, .05f)) + quer * t + Vector3.down * .04f, aus * z.Z(.05f, .11f) + Vector3.down * h * .5f, Vector3.down * h * .5f, quer * .02f, (aus + Vector3.up * 1.2f).normalized, U(GRAESER[z.I(0, 5)]));
                }
            }
        }

        static void Bohlen(Modell m, Vector3 g, Zufall z)
        {
            bool laengs = g.z >= g.x;
            float l = laengs ? g.z : g.x, q = laengs ? g.x : g.z;
            int n = Mathf.Max(3, Mathf.RoundToInt(l / .42f));
            m.Push(Vector3.zero, Quaternion.Euler(0, laengs ? 0 : 90, 0));
            for (int i = 0; i < n; i++)
            {
                float t = (i + .5f) / n * l - l / 2;
                Latte(m, i % 3 == 1 ? "st_holz2" : "st_holz", new(0, -.07f, t), new(q, .14f, l / n - .022f), z.Z(0, 9));
            }
            for (int s = -1; s <= 1; s += 2)
            {
                float d = Mathf.Max(.16f, g.y - .14f);
                m.Kissen("st_holz2", new(s * (q / 2 - .22f), -.14f - d / 2, 0), new(.24f, d, l - .2f), .05f, 2, null, (p, _) => new(p.z, p.x + p.y));
                for (int k = -1; k <= 1; k += 2) m.Kissen("st_kante", new(s * (q / 2 - .06f), -.1f, k * (l / 2 - .09f)), new(.16f, .24f, .22f), .04f);
            }
            m.Pop();
        }
        /// Eine Bohle quer zur Laufrichtung, Maserung entlang x
        static void Latte(Modell m, string mat, Vector3 p, Vector3 g, float s) =>
            m.Kissen(mat, p, g, .03f, 2, null, (q, n) => new Vector2(q.x + s * 3.1f, (Mathf.Abs(n.y) > .5f ? q.z : q.y) + s));

        /// Hohe Felswand für Wandsprünge: glatt zum Rutschen, mit waagrechten Schichten
        static void Wand(Modell m, Vector3 g, Zufall z)
        {
            int n = Mathf.Max(2, Mathf.RoundToInt(g.y / 1.15f));
            float y = 0;
            for (int i = 0; i < n; i++)
            {
                float h = g.y / n, s = z.Z(0, 60);
                float ein = i == 0 ? 0 : z.Z(.0f, .07f);
                m.Kissen(i % 4 == 2 ? "st_band" : i % 2 == 0 ? "st_fels" : "st_fels2", new(0, y - h / 2, 0), new(g.x - ein, h + .02f, g.z - ein), .13f, 3,
                    p => -.09f * Rausch.Fbm(new Vector3(p.x * 1.3f + s, p.y * 1.8f, p.z * 1.3f), 3));
                y -= h;
            }
        }

        /// Fliegende Kachel: blauer Lack, gelber Rand rundum, eingelegtes Muster
        static void Kachel(Modell m, Vector3 g)
        {
            float d = Mathf.Max(.2f, g.y);
            m.Kissen("st_kante", new(0, -.09f, 0), new(g.x, .18f, g.z), .07f, 4);
            m.Kissen("st_lack", new(0, -.085f, 0), new(g.x - .26f, .176f, g.z - .26f), .05f, 3);
            m.Kissen("st_lack", new(0, -.18f - (d - .18f) / 2, 0), new(g.x - .22f, d - .14f, g.z - .22f), .12f, 4);
            foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) m.Kugel("st_stahl", new(sx * (g.x / 2 - .3f), 0, sz * (g.z / 2 - .3f)), new(.05f, .012f, .05f), 10);
            Einlage(m, Mathf.Min(g.x, g.z) * .27f);
        }
        /// Flacher Stern in der Trittfläche
        static void Einlage(Modell m, float r)
        {
            m.Deckel("st_kante", .004f, 40, a => r * SternRand(a + Mathf.PI / 2, .5f), 1);
        }
        static void Schwebekern(Transform e, Modell m, float y, float r)
        {
            r = Mathf.Clamp(r, .16f, .42f);
            m.Dreh("st_kante", new Vector2[] { new(r * .6f, y - .16f), new(r * 1.2f, y - .1f), new(r * 1.25f, y + .06f) }, 20, null, null, 2);
            m.Dreh("st_kristall", new Vector2[] { new(.005f, y - .1f - r * 1.9f), new(r * .55f, y - .1f - r * .9f), new(r * .62f, y - .1f - r * .35f), new(r * .5f, y - .08f) }, 7);
            Schein(e, new(0, y - r * 1.1f, 0), r * 5, "#49d6ff", .5f);
        }

        static GameObject Scheibe(Transform e, Baustein b)
        {
            float r = b.r > 0 ? b.r : 1.8f, h = b.groesse.y > 0 ? b.groesse.y : .6f;
            var z = new Zufall(91 + b.nr);
            var m = new Modell();
            var o = Leer(e, "Scheibe");
            if (Faehrt(b) || b.mat == "metall")
            {
                m.Dreh("st_kante", new Vector2[] { new(r - .16f, -.2f), new(r - .02f, -.17f), new(r, -.09f), new(r - .03f, -.02f), new(r - .09f, 0), new(r - .15f, -.002f) }, 48, null, null, 2);
                m.Deckel("st_lack", -.002f, 48, _ => r - .14f, 2);
                m.Dreh("st_lack", new Vector2[] { new(.02f, -h - .02f), new(r * .45f, -h), new(r * .8f, -h * .72f), new(r - .1f, -.18f) }, 48, null, null, 4);
                Einlage(m, r * .5f);
                if (Faehrt(b)) Schwebekern(o.transform, m, -h + .02f, r * .24f);
            }
            else
            {
                float s = z.Z(0, 40);
                m.Dreh("st_stein", new Vector2[] { new(.02f, -h), new(r * .72f, -h), new(r * .9f, -h * .72f), new(r * .97f, -.12f), new(r * .9f, -.02f) }, 40, (a, y) => 1 - .06f * Rausch.Drei(Mathf.Cos(a) * 3 + s, y * 4, Mathf.Sin(a) * 3), null, 4);
                Fels(m, a => r, r, Mathf.Max(.8f, r * .9f), z, 1.6f);
                var gras = new Modell();
                Wiese(gras, _ => r, r, z);
                Setze(o.transform, "Wiese", gras, false, true);
            }
            Setze(o.transform, "Netz", m);
            return o;
        }

        static GameObject Bruecke(Transform e, Baustein b)
        {
            var z = new Zufall(33 + b.nr);
            var m = new Modell();
            float w = b.breite > 0 ? b.breite : 1.8f, l = b.bis.magnitude;
            var q = Quaternion.LookRotation(b.bis.normalized, Vector3.up);
            m.Push(Vector3.zero, q);
            int n = Mathf.Max(3, Mathf.RoundToInt(l / .38f));
            for (int i = 0; i < n; i++)
                m.Push(new(0, -.055f, (i + .5f) / n * l), Quaternion.Euler(0, z.Z(-1.6f, 1.6f), z.Z(-.6f, .6f))).Kissenlatte(i % 4 == 2 ? "st_holz2" : "st_holz", new(w + z.Z(-.03f, .06f), .11f, l / n - .035f), z.Z(0, 9)).Pop();
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * (w / 2 + .02f);
                Vector3 Seil(float t, float hoch, float tief) => new(x + s * .05f, hoch - tief * 4 * t * (1 - t), t * l);
                m.Schlauch("st_bunt", Enumerable.Range(0, 25).Select(i => Seil(i / 24f, .98f, Mathf.Min(.42f, l * .03f))).ToList(), _ => .036f, 7, (u, t) => P(F.Creme, .3f + .35f * Mathf.Abs(Mathf.Sin(u * 6.28f + t * l * 14))));
                m.Schlauch("st_bunt", new[] { new Vector3(x - s * .12f, -.13f, 0), new(x - s * .12f, -.13f, l) }, _ => .045f, 7, (_, _) => P(F.Creme, .35f));
                for (int i = 1; i < Mathf.RoundToInt(l / 1.1f); i++)
                {
                    float t = i / (float)Mathf.RoundToInt(l / 1.1f);
                    m.Schlauch("st_bunt", new[] { new Vector3(x - s * .1f, -.1f, t * l), Seil(t, .98f, Mathf.Min(.42f, l * .03f)) }, _ => .015f, 5, (_, _) => P(F.Creme, .45f));
                }
            }
            m.Pop();
            for (int k = 0; k < 2; k++) for (int s = -1; s <= 1; s += 2)
            {
                var p = b.bis * k + Quaternion.Euler(0, q.eulerAngles.y, 0) * new Vector3(s * (w / 2 + .09f), 0, 0);
                m.Dreh2("st_holz2", p, new Vector2[] { new(.1f, -.5f), new(.12f, 0), new(.1f, .6f), new(.105f, 1.05f), new(.13f, 1.08f), new(.13f, 1.15f), new(.004f, 1.2f) }, 12);
                m.Dreh2("st_bunt", p, new Vector2[] { new(.115f, .9f), new(.14f, .93f), new(.14f, 1), new(.115f, 1.03f) }, 12, P(F.Creme, .5f));
            }
            return Setze(e, "Brücke", m);
        }
        static Modell Kissenlatte(this Modell m, string mat, Vector3 g, float s) { Latte(m, mat, Vector3.zero, g, s); return m; }
        static void Dreh2(this Modell m, string mat, Vector3 p, Vector2[] profil, int seg, Vector2? u = null)
        {
            m.Push(p);
            m.Dreh(mat, profil, seg, null, u == null ? null : (_, _) => u.Value);
            m.Pop();
        }

        /// Gesprungene Lehmplatte aus einzelnen Scherben: sieht schon beim Anlaufen nach „hält nicht“ aus
        static GameObject Wackel(Transform e, Baustein b)
        {
            var g = Mass(b, new(2.6f, .6f, 2.6f));
            var z = new Zufall(61 + b.nr);
            var m = new Modell();
            // schiefes Gitter: Ecken innen verschoben, Außenkante bleibt genau auf Maß
            const int N = 3;
            var q = new Vector2[N + 1, N + 1];
            for (int i = 0; i <= N; i++) for (int k = 0; k <= N; k++)
                q[i, k] = new((i / (float)N - .5f + (i > 0 && i < N ? z.Z(-.09f, .09f) : 0)) * g.x, (k / (float)N - .5f + (k > 0 && k < N ? z.Z(-.09f, .09f) : 0)) * g.z);
            for (int i = 0; i < N; i++) for (int k = 0; k < N; k++)
            {
                Vector2 a = q[i, k], c = q[i + 1, k], d = q[i + 1, k + 1], f = q[i, k + 1], mi = (a + c + d + f) / 4;
                float h = g.y * z.Z(.6f, 1), s = z.Z(0, 9);
                // Scherbe: Kissen im Einheitsraum, auf das Viereck gezogen
                Vector3 Zieh(float u, float v, float y) { var p = Vector2.Lerp(Vector2.Lerp(a, c, u), Vector2.Lerp(f, d, u), v); p = Vector2.Lerp(p, mi, y < -.3f ? .22f : 0); return new(p.x, y * h, p.y); }
                float rx = .035f / Mathf.Max(.2f, (c - a).magnitude), rz = .035f / Mathf.Max(.2f, (f - a).magnitude);
                int R = 24, J = 6;
                Vector3 Form(int n, int j)
                {
                    float w = n % R / (float)R * 4;
                    int e0 = (int)w;
                    float t = w - e0, r = j == 1 || j == 5 ? .02f : 0;
                    Vector2 k0 = e0 switch { 0 => new(t, 0), 1 => new(1, t), 2 => new(1 - t, 1), _ => new(0, 1 - t) };
                    k0 = Vector2.Lerp(k0, new(.5f, .5f), .05f);
                    float y = j switch { 0 => 0, 1 => 0, 2 => -.09f, 3 => -.45f, 4 => -.85f, 5 => -1, _ => -1 };
                    float innen = j switch { 0 => 1, 1 => .05f, 5 => .2f, 6 => 1, _ => 0 };
                    k0 = Vector2.Lerp(k0, new(.5f, .5f), innen + r);
                    return Zieh(k0.x, k0.y, y);
                }
                m.Gitter("st_lehm", R, J, Form, (n, j) => { var p = Form(n, j); return new(p.x + s, p.z + (j > 1 ? p.y : 0)); }, true, p => p - new Vector3(mi.x, -h * .5f, mi.y));
            }
            // ein paar lose Bröckchen darunter
            for (int i = 0; i < 6; i++) { float k0 = z.Z(0, 9), r = z.Z(.05f, .13f); m.Kugel("st_lehm", new(z.Z(-.4f, .4f) * g.x, -g.y - z.Z(.1f, .5f), z.Z(-.4f, .4f) * g.z), Vector3.one * r, 8, d => .7f + .5f * Rausch.Drei(d * 2 + Vector3.one * k0)); }
            return Setze(e, "Wackelplatte", m);
        }

        static GameObject Trampolin(Transform e, Baustein b)
        {
            float r = b.r > 0 ? b.r : 1.1f;
            var o = Leer(e, "Trampolin");
            var m = new Modell();
            // Trommel mit rot-weißen Streifen und dickem Ring
            const int S = 16;
            for (int i = 0; i < S; i++)
            {
                float a0 = i * 6.2832f / S, a1 = (i + 1) * 6.2832f / S;
                m.Gitter(i % 2 == 0 ? "st_rot" : "st_weiss", 4, 6, (u, j) =>
                {
                    float a = Mathf.Lerp(a0, a1, u / 4f), t = j / 6f, k = r * (1.0f - .1f * Mathf.Sin(t * Mathf.PI));
                    return new(Mathf.Cos(a) * k, t * .34f, Mathf.Sin(a) * k);
                }, (u, j) => new(u, j), false, p => new Vector3(p.x, 0, p.z));
            }
            m.Schlauch("st_kante", Kreis(r * .97f, .36f, 49), _ => .085f, 10, null, false);
            m.Schlauch("st_kante", Kreis(r * 1.0f, .035f, 49), _ => .06f, 8, null, false);
            Setze(o.transform, "Trommel", m);
            var k = Leer(o.transform, "Kissen");
            k.transform.localPosition = new(0, .3f, 0);
            var p = new Modell();
            p.Dreh("st_gummi", new Vector2[] { new(r * .9f, .0f), new(r * .9f, .06f), new(r * .8f, .115f), new(r * .5f, .15f), new(.004f, .16f) }, 40, null, null, 4);
            p.Push(new(0, .148f, 0));
            p.Deckel("st_weiss", .004f, 50, a => r * .5f * SternRand(a + Mathf.PI / 2, .52f), 3, null, false, q => .012f - .05f * q.sqrMagnitude / (r * r));
            p.Pop();
            Setze(k.transform, "Polster", p);
            return o;
        }
        static List<Vector3> Kreis(float r, float y, int n) => Enumerable.Range(0, n).Select(i => new Vector3(Mathf.Cos(i * 6.28319f / (n - 1)) * r, y, Mathf.Sin(i * 6.28319f / (n - 1)) * r)).ToList();

        static GameObject Band(Transform e, Baustein b)
        {
            var g = Mass(b, new(2.4f, .5f, 8));
            var o = Leer(e, "Förderband");
            var m = new Modell();
            for (int s = -1; s <= 1; s += 2)
            {
                m.Kissen("st_lack", new(s * (g.x / 2 - .07f), -g.y / 2, 0), new(.14f, g.y, g.z), .06f, 3);
                m.Kissen("st_kante", new(s * (g.x / 2 - .07f), -.012f, 0), new(.12f, .05f, g.z - .1f), .02f, 2);
                for (float z = -g.z / 2 + .5f; z < g.z / 2; z += 1) m.Kugel("st_stahl", new(s * (g.x / 2 + .002f), -g.y * .5f, z), new(.03f, .07f, .07f), 10);
                m.Schlauch("st_stahl", new[] { new Vector3(-g.x / 2 + .1f, -g.y / 2, s * (g.z / 2 - g.y / 2)), new(g.x / 2 - .1f, -g.y / 2, s * (g.z / 2 - g.y / 2)) }, _ => g.y / 2 - .03f, 20);
            }
            m.Kissen("st_stein2", new(0, -g.y / 2, 0), new(g.x - .3f, g.y - .12f, g.z - g.y), .05f);
            Setze(o.transform, "Gestell", m);
            // Gurt läuft oben, um die Rollen und unten zurück; v zählt Meter in Laufrichtung (+z)
            var gurt = new Modell();
            float rr = g.y / 2 - .004f, lang = g.z - g.y, w = g.x / 2 - .15f;
            var weg = new List<(Vector3 p, float v)>();
            weg.Add((new(0, -.004f, -lang / 2), 0));
            weg.Add((new(0, -.004f, lang / 2), lang));
            for (int i = 1; i <= 10; i++) { float a = i * Mathf.PI / 10; weg.Add((new(0, -g.y / 2 + Mathf.Cos(a) * rr, lang / 2 + Mathf.Sin(a) * rr), lang + a * rr)); }
            weg.Add((new(0, -g.y / 2 - rr, -lang / 2), lang * 2 + Mathf.PI * rr));
            for (int i = 1; i <= 10; i++) { float a = Mathf.PI + i * Mathf.PI / 10; weg.Add((new(0, -g.y / 2 + Mathf.Cos(a) * rr, -lang / 2 + Mathf.Sin(a) * rr), lang * 2 + a * rr)); }
            gurt.Gitter("st_gurt", 1, weg.Count - 1, (i, j) => weg[j].p + Vector3.right * (i == 0 ? -w : w), (i, j) => new(i, weg[j].v), false, p => new Vector3(0, p.y + g.y / 2, Mathf.Abs(p.z) > lang / 2 ? p.z - Mathf.Sign(p.z) * lang / 2 : 0));
            Setze(o.transform, "Gurt", gurt);
            return o;
        }

        static GameObject Stacheln(Transform e, Baustein b)
        {
            var g = Mass(b, new(3, .2f, 3));
            var o = Leer(e, "Stachelfeld");
            var m = new Modell();
            m.Kissen("st_stein2", new(0, .09f, 0), new(g.x, .18f, g.z), .06f);
            m.Kissen("st_rot", new(0, .1f, 0), new(g.x - .16f, .2f, g.z - .16f), .04f);
            Setze(o.transform, "Sockel", m);
            var s = new Modell();
            int nx = Mathf.Max(1, Mathf.RoundToInt(g.x / .55f)), nz = Mathf.Max(1, Mathf.RoundToInt(g.z / .55f));
            for (int i = 0; i < nx; i++) for (int k = 0; k < nz; k++)
            {
                s.Push(new((i + .5f) / nx * g.x - g.x / 2, .19f, (k + .5f) / nz * g.z - g.z / 2));
                s.Dreh("st_rot", new Vector2[] { new(.19f, -.01f), new(.185f, .05f), new(.15f, .09f) }, 14, null, null, 2);
                s.Dreh("st_stahl", new Vector2[] { new(.15f, .06f), new(.1f, .26f), new(.045f, .5f), new(.002f, .62f) }, 14, null, null, 3);
                s.Pop();
            }
            Setze(o.transform, "Spitzen", s);
            return o;
        }

        static GameObject Balken(Transform e, Baustein b)
        {
            float l = b.laenge > 0 ? b.laenge : 7, h = b.hoehe > 0 ? b.hoehe : .9f;
            var o = Leer(e, "Drehbalken");
            var m = new Modell();
            m.Dreh("st_stein", new Vector2[] { new(.52f, 0), new(.52f, .1f), new(.36f, .2f), new(.27f, .45f), new(.27f, h - .2f), new(.34f, h - .13f), new(.34f, h - .05f) }, 28, null, null, 3);
            m.Schlauch("st_gold", Kreis(.31f, .3f, 33), _ => .04f, 8, null, false);
            Setze(o.transform, "Säule", m);
            var a = new Modell();
            int n = Mathf.Max(4, Mathf.RoundToInt(l / .6f));
            for (int i = 0; i < n; i++)
            {
                float x0 = i * l / n - l / 2, x1 = x0 + l / n;
                a.Schlauch(i % 2 == 0 ? "st_rot" : "st_weiss", new[] { new Vector3(x0 + .02f, h, 0), new((x0 + x1) / 2, h, 0), new(x1 - .02f, h, 0) }, t => .165f + .02f * Mathf.Sin(t * Mathf.PI), 18, null, false);
                float x = (x0 + x1) / 2;
                if (Mathf.Abs(x) < .45f) continue;
                for (int k = 0; k < 4; k++)
                {
                    var d = Quaternion.Euler(k * 90 + 45, 0, 0) * Vector3.up;
                    a.Schlauch("st_stahl", new[] { new Vector3(x, h, 0) + d * .15f, new Vector3(x, h, 0) + d * .34f }, t => .07f * (1 - t) + .004f, 8, null, false);
                }
            }
            for (int s = -1; s <= 1; s += 2) a.Kugel("st_rot", new(s * l / 2, h, 0), Vector3.one * .21f, 18);
            a.Kugel("st_gold", new(0, h, 0), new(.36f, .32f, .36f), 24);
            Setze(o.transform, "Arme", a);
            return o;
        }

        static GameObject Checkpoint(Transform e, Baustein b)
        {
            var o = Leer(e, "Checkpoint");
            var m = new Modell();
            m.Dreh("st_stein", new Vector2[] { new(.86f, 0), new(.86f, .07f), new(.8f, .13f), new(.72f, .15f), new(.004f, .16f) }, 36, null, null, 3);
            m.Schlauch("st_gold", Kreis(.62f, .155f, 41), _ => .022f, 6, null, false);
            m.Dreh("st_weiss", new Vector2[] { new(.11f, .14f), new(.085f, .22f), new(.055f, .3f), new(.05f, 2.7f), new(.004f, 2.72f) }, 14);
            for (int i = 0; i < 3; i++) m.Dreh("st_gold", new Vector2[] { new(.055f, .34f + i * .06f), new(.075f, .36f + i * .06f), new(.055f, .38f + i * .06f) }, 14);
            m.Push(new(0, 2.92f, 0), null, .52f);
            SternForm(m, "st_stern");
            m.Pop();
            Setze(o.transform, "Mast", m);
            var f = Leer(o.transform, "Fahne");
            f.transform.localPosition = new(.05f, .75f, 0);
            foreach (var (name, mat, an) in new[] { ("FahneAus", "st_stoff_aus", false), ("FahneAn", "st_stoff_an", true) })
            {
                var t = new Modell();
                // Wimpel mit Schwalbenschwanz und weichen Falten
                Vector3 Tuch(float u, float v)
                {
                    float welle = Mathf.Sin(u * 5.4f - v * .7f) * .085f * u, hoehe = Mathf.Lerp(.66f, .5f, u);
                    float ende = 1.12f - .2f * (1 - Mathf.Abs(v * 2 - 1));
                    return new(u * ende, .3f + (v - .5f) * hoehe - .05f * u * u, welle);
                }
                t.Gitter(mat, 22, 10, (i, j) => Tuch(i / 22f, j / 10f), (i, j) => new(i / 22f, j / 10f), false, _ => Vector3.back);
                foreach (int s in new[] { -1, 1 })
                {
                    float r = .15f;
                    t.Gitter("st_gold", 30, 1, (i, j) =>
                    {
                        float a = i % 30 * 6.2832f / 30, k = j * r * SternRand(a, .5f), u = (.42f + Mathf.Cos(a) * k) / 1.0f, v = .5f + Mathf.Sin(a) * k / .6f;
                        return Tuch(u, v) + new Vector3(0, 0, s * .008f);
                    }, (i, j) => Vector2.zero, true, _ => Vector3.forward * s);
                }
                Setze(f.transform, name, t).SetActive(!an);
            }
            return o;
        }

        // ---------- Sammeln ----------
        /// Umriss eines runden fünfzackigen Sterns, 0…1; Zacke bei a = 90°
        static float SternRand(float a, float tief)
        {
            float w = Mathf.Repeat(a - Mathf.PI / 2, Mathf.PI * 2 / 5) / (Mathf.PI * 2 / 5); // 0 = Zacke, .5 = Tal
            float t = Mathf.Abs(w - .5f) * 2; // 1 = Zacke
            float gerade = tief * Mathf.Cos(Mathf.PI / 5) / Mathf.Cos(Mathf.PI / 5 * 0) ;
            // Gerade zwischen Spitze (1) und Tal (tief) in Polarform, Spitzen gerundet
            float phi = (1 - t) * Mathf.PI / 5, x1 = 1, y1 = 0, x2 = tief * Mathf.Cos(Mathf.PI / 5), y2 = tief * Mathf.Sin(Mathf.PI / 5);
            float r = (x1 * y2 - x2 * y1) / (Mathf.Cos(phi) * (y2 - y1) + Mathf.Sin(phi) * (x1 - x2));
            float rund = .93f - .06f * phi * phi;
            return -Mathf.Log(Mathf.Exp(-r * 14) + Mathf.Exp(-rund * 14)) / 14 + gerade * 0;
        }
        /// Pummeliger Stern, 1 m breit, gewölbt mit weicher Kante, Vorderseite ±z
        static void SternForm(Modell m, string mat, float r = .5f, float dick = .17f)
        {
            const int N = 80, J = 14;
            for (int s = -1; s <= 1; s += 2)
                m.Gitter(mat, N, J, (i, j) =>
                {
                    float a = i % N * 6.28319f / N, t = j / (float)J, k = SternRand(a, .56f);
                    float hoch = Mathf.Pow(Mathf.Max(0, 1 - Mathf.Pow(t, 2.6f)), .5f) * Mathf.Lerp(1, .82f, t) * (.72f + .28f * (1 - t));
                    return new(Mathf.Cos(a) * k * r * t, Mathf.Sin(a) * k * r * t, s * hoch * dick);
                }, (i, j) => new(i, j), true, p => new Vector3(p.x * .01f, p.y * .01f, s));
        }
        static GameObject Stern(Transform e)
        {
            var o = Leer(e, "Stern");
            if (!sternNetz) { var m = new Modell(); SternForm(m, "st_stern"); sternNetz = Lege(m.AlsMesh("Stern", out _)); }
            Setze(o.transform, "Netz", sternNetz, new[] { Stoffe.Hol("st_stern") });
            o.AddComponent<SternMarke>();
            Schein(o.transform, Vector3.zero, 2.1f, "#ffc861", .5f);
            Funkeln(o.transform, .55f);
            return o;
        }
        static GameObject Muenze(Transform e)
        {
            var o = Leer(e, "Münze");
            if (!muenzNetz)
            {
                var m = new Modell();
                m.Push(Vector3.zero, Quaternion.Euler(90, 0, 0));
                m.Dreh("st_gold", new Vector2[] { new(.003f, -.026f), new(.22f, -.026f), new(.235f, -.045f), new(.28f, -.045f), new(.3f, -.02f), new(.3f, .02f), new(.28f, .045f), new(.235f, .045f), new(.22f, .026f), new(.003f, .026f) }, 40);
                m.Pop();
                SternForm(m, "st_gold", .16f, .05f);
                muenzNetz = Lege(m.AlsMesh("Münze", out _));
            }
            Setze(o.transform, "Netz", muenzNetz, new[] { Stoffe.Hol("st_gold") });
            return o;
        }

        static GameObject Ziel(Transform e)
        {
            var o = Leer(e, "Portal");
            var m = new Modell();
            var z = new Zufall(5);
            m.Dreh("st_stein", new Vector2[] { new(2.62f, 0), new(2.62f, .1f), new(2.5f, .16f), new(2.44f, .17f), new(2.42f, .26f), new(2.34f, .3f), new(.004f, .3f) }, 64, null, null, 2);
            m.Schlauch("st_gold", Kreis(2.1f, .3f, 65), _ => .035f, 6, null, false);
            // Pfeiler und Bogen aus Keilsteinen
            for (int s = -1; s <= 1; s += 2)
            {
                m.Kissen("st_stein2", new(s * 1.78f, .42f, 0), new(.92f, .26f, 1), .07f);
                for (int i = 0; i < 4; i++) { float k = z.Z(0, 40); m.Kissen(i % 2 == 0 ? "st_stein" : "st_stein2", new(s * 1.78f, .55f + .35f + i * .7f, 0), new(.7f - .03f * (i % 2), .69f, .76f - .03f * (i % 2)), .09f, 3, p => -.04f * Rausch.Drei(p * 2.4f + Vector3.one * k)); }
                m.Kissen("st_gold", new(s * 1.78f, 3.38f, 0), new(.86f, .12f, .92f), .05f);
                // Laternen
                m.Kugel("st_lampe", new(s * 1.78f, 1.95f, -.47f), new(.13f, .17f, .1f), 14);
                m.Schlauch("st_gold", Kreis(.15f, 0, 25).Select(p => new Vector3(s * 1.78f + p.x, 1.95f + p.z * 1.25f, -.43f)).ToList(), _ => .025f, 6, null, false);
                Schein(o.transform, new(s * 1.78f, 1.95f, -.6f), 1.5f, "#ffb347", .5f);
            }
            const int K = 11;
            for (int i = 0; i < K; i++)
            {
                float a0 = Mathf.PI * i / K, a1 = Mathf.PI * (i + 1) / K, vor = i == K / 2 ? .08f : 0, k = z.Z(0, 40);
                string mat = i == K / 2 ? "st_gold" : i % 2 == 0 ? "st_stein" : "st_stein2";
                // Keilstein: Kissen im Winkelraum, danach um die Mitte gebogen
                var teil = new Modell();
                teil.Kissen(mat, Vector3.zero, new((a1 - a0) * 1.8f - .02f, .66f + vor, .74f + vor), .08f, 3, null);
                m.Push(new Vector3(Mathf.Cos((a0 + a1) / 2) * 1.8f, 3.42f + Mathf.Sin((a0 + a1) / 2) * 1.8f, 0), Quaternion.Euler(0, 0, (a0 + a1) / 2 * Mathf.Rad2Deg - 90));
                m.Kissen(mat, Vector3.zero, new((a1 - a0) * 1.86f, .66f + vor, .74f + vor), .08f, 3);
                m.Pop();
            }
            foreach (float zz in new[] { -.36f, .36f }) m.Schlauch("st_gold", Enumerable.Range(0, 33).Select(i => new Vector3(Mathf.Cos(i * Mathf.PI / 32) * 1.5f, 3.42f + Mathf.Sin(i * Mathf.PI / 32) * 1.5f, zz)).ToList(), _ => .05f, 8);
            // Kristalle am Fuß, Stern obenauf, Efeu am Bogen
            for (int i = 0; i < 10; i++)
            {
                float a = (i < 5 ? 0 : Mathf.PI) + z.Z(-.5f, .5f), h = z.Z(.35f, .95f), q = z.Z(2.05f, 2.35f);
                m.Push(new(Mathf.Cos(a) * q, .24f, Mathf.Sin(a) * q), Quaternion.Euler(z.Z(-16, 16), z.Z(0, 360), z.Z(-16, 16)), h);
                m.Dreh("st_kristall", new Vector2[] { new(.1f, 0), new(.16f, .22f), new(.13f, .72f), new(.003f, 1.05f) }, 6);
                m.Pop();
            }
            m.Push(new(0, 5.98f, 0), null, 1.35f);
            SternForm(m, "st_stern");
            m.Pop();
            Schein(o.transform, new(0, 5.98f, 0), 3.4f, "#ffc861", .55f);
            var efeu = new Modell();
            for (int i = 0; i < 230; i++)
            {
                float a = z.Z(.05f, 1) * Mathf.PI * (z.Ja(.6f) ? .55f : 1), r = 1.8f + z.Z(.24f, .4f), g = z.Z(.13f, .22f);
                bool saeule = z.Ja(.45f);
                var p = saeule ? new Vector3(1.78f + z.Z(.3f, .42f), z.Z(1.2f, 3.6f), z.Z(-.42f, .42f)) : new Vector3(Mathf.Cos(a) * r, 3.42f + Mathf.Sin(a) * r, z.Z(-.42f, .42f));
                var aus = saeule ? Vector3.right : new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                aus = (aus + new Vector3(z.Z(-.5f, .5f), z.Z(-.5f, .5f), z.Z(-.8f, .8f))).normalized;
                efeu.Blatt("st_blatt", p, (Vector3.down * .8f + aus * .6f) * g, Vector3.Cross(aus, Vector3.down).normalized * g * .42f, (aus + Vector3.up * .5f).normalized, P(F.Ranke, .3f), P(z.Ja(.15f) ? F.Pink : F.Laub1, .9f));
            }
            Setze(o.transform, "Bogen", m);
            Setze(o.transform, "Efeu", efeu, false);
            var w = SchattenViereck(o.transform, "Wirbel", new(0, 2.42f, 0), new(3.5f, 3.5f), "st_portal");
            w.transform.localScale = Vector3.one;
            // zweite, stehende Schicht füllt das hohe Tor, der Wirbel dreht sich davor
            SchattenViereck(o.transform, "Schleier", new(0, 2.55f, .06f), new(3.1f, 4.7f), "st_schleier");
            var licht = Leer(o.transform, "Licht");
            licht.transform.localPosition = new(0, 2.4f, -1.4f);
            Lampe(licht, Stoffe.Hex("#8fd8ff"), 9);
            return o;
        }
    }
}
