using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sternensprung
{
    /// Himmel, Licht, Wolkenmeer und Ferne je Stimmung: abendrot (goldener Abend), mittag (hohe weiße Wolken),
    /// daemmerung (Sturm mit warmem Streifen am Horizont), sternennacht (Mond und Milchstraße). Der Himmel wird als HDR gerechnet
    public static partial class SternBild
    {
        class Laune
        {
            public Vector3 sonne;                  // Höhe, Richtung wie Quaternion.Euler
            public string licht, oben, mitte, saum, unten, wolkeHell, wolkeDunkel, dunst, meer, meerTief;
            public float lux, himmel, sicht, waerme, belichtung, kontrast, saettigung, menge, scheibe, glut, voegel;
            public Vector2 hell;
            /// Licht in den Schatten, 1 = wie gerechnet
            public float schattenlicht;
            public bool nacht, sturm;
            /// Farben des Himmels, linear; vorab gerechnet, weil die Zeilen auf allen Kernen laufen
            public Color fOben, fMitte, fSaum, fUnten, fSonne, fHell, fDunkel;
            public void Farben()
            {
                Color L(string h) => Stoffe.Hex(h).linear;
                fOben = L(oben); fMitte = L(mitte); fSaum = L(saum); fUnten = L(unten); fSonne = L(licht); fHell = L(wolkeHell); fDunkel = L(wolkeDunkel);
            }
        }
        static Laune Stimmungen(string s) => s switch
        {
            "mittag" => new()
            {
                sonne = new(47, 218, 0), licht = "#fff0d6", oben = "#2f8af0", mitte = "#8fd2fb", saum = "#dcefF6", unten = "#cfe2ee", wolkeHell = "#ffffff", wolkeDunkel = "#9db8d6",
                dunst = "#dcebf6", meer = "#ffffff", meerTief = "#6f9fe0", lux = 72000, himmel = 23000, sicht = 1500, waerme = 3, belichtung = .3f, kontrast = 13, saettigung = 16,
                menge = .50f, scheibe = 60, glut = .5f, hell = new(12.6f, 14.6f), voegel = 9,
            },
            "daemmerung" => new()
            {
                sonne = new(13, 236, 0), licht = "#ffc7a4", oben = "#1f2450", mitte = "#5a4680", saum = "#f0805a", unten = "#5a4a78", wolkeHell = "#c4687a", wolkeDunkel = "#2a2648",
                dunst = "#9c98c0", meer = "#d2cbe6", meerTief = "#4a4a88", lux = 13000, himmel = 5600, sicht = 900, waerme = 0, belichtung = .75f, kontrast = 7, saettigung = 10,
                menge = .66f, scheibe = 22, glut = .8f, hell = new(9, 11.4f), sturm = true, schattenlicht = 1.7f, voegel = 5,
            },
            "sternennacht" => new()
            {
                sonne = new(36, 206, 0), licht = "#b8ccff", oben = "#070d2c", mitte = "#16285e", saum = "#4a63a8", unten = "#243566", wolkeHell = "#7f96d8", wolkeDunkel = "#121a40",
                dunst = "#6a82c8", meer = "#c4d2ff", meerTief = "#1c2a66", lux = 1100, himmel = 420, sicht = 900, waerme = -8, belichtung = .8f, kontrast = 5, saettigung = 8,
                menge = .36f, scheibe = 40, glut = .35f, hell = new(5.6f, 7.4f), nacht = true, voegel = 0,
            },
            _ => new()
            {
                sonne = new(19, 226, 0), licht = "#ffdcb4", oben = "#3f6fd2", mitte = "#f29a9c", saum = "#ffbd78", unten = "#f0b6a0", wolkeHell = "#ffd9a6", wolkeDunkel = "#a8688f",
                dunst = "#fbdccb", meer = "#fff4ea", meerTief = "#a889b4", lux = 38000, himmel = 9500, sicht = 1100, waerme = 0, belichtung = .45f, kontrast = 8, saettigung = 12,
                menge = .52f, scheibe = 60, glut = 1.2f, hell = new(10.6f, 13), schattenlicht = 1.35f, voegel = 11,
            },
        };

        public static void Welt(Transform welt, Level l)
        {
            Bereit();
            var L = Stimmungen(l.stimmung);
            string aus = $"{Stoffe.Aus}/{l.id}";
            Directory.CreateDirectory(aus);
            string bild = $"{aus}/himmel.hdr";
            File.WriteAllBytes(bild, HimmelBild(L, 2048, 1024));
            AssetDatabase.Refresh(); // Ordner und Bild bekannt machen, bevor Stimmung dort speichert
            float meer = l.tief - 16;
            Stimmung.Baue(welt, aus, new()
            {
                bild = bild, sonne = L.sonne, farbe = Stoffe.Hex(L.licht), lux = L.lux, himmel = L.himmel, sicht = L.sicht, nebelboden = meer - 4, nebelhoehe = 70, schattenlicht = L.schattenlicht > 0 ? L.schattenlicht : 1,
                waerme = L.waerme, schatten = 130, belichtung = L.belichtung, hell = L.hell, dunst = Stoffe.Hex(L.dunst), dunstlicht = Stoffe.Hex(L.dunst), kontrast = L.kontrast,
                    saettigung = L.saettigung,
            });
            var o = Leer(welt, "Kulisse").transform;
            var z = new Zufall(l.id.Sum(c => c) + 3);
            WolkenDecke(o, l, L, meer);
            WolkenBallen(o, l, L, meer, z);
            Ferne(o, l, L, meer, z);
            Strahlen(o, l, L, z);
            Voegel(o, l, L, z);
            if (L.nacht || L.sturm) Laternen(o, l, L, z);
        }

        // ---------- Himmel ----------
        /// Gemalter Himmel, Sonne in der Bildmitte (u = 0,5). Zeilen von oben nach unten
        static Color Himmel(Laune L, float u, float v)
        {
            float hoch = (.5f - v) * Mathf.PI, seite = (u - .5f) * Mathf.PI * 2; // Höhe und Abstand zur Sonne
            var d = new Vector3(Mathf.Sin(seite) * Mathf.Cos(hoch), Mathf.Sin(hoch), Mathf.Cos(seite) * Mathf.Cos(hoch));
            float sh = L.sonne.x * Mathf.Deg2Rad;
            var s = new Vector3(0, Mathf.Sin(sh), Mathf.Cos(sh));
            float nah = Mathf.Clamp01(Vector3.Dot(d, s)), winkel = Mathf.Acos(Mathf.Min(1, nah));
            Color oben = L.fOben, mitte = L.fMitte, saum = L.fSaum, unten = L.fUnten, sonne = L.fSonne;
            // Verlauf: Saum am Horizont, zur Sonne hin breiter und heller
            float zur = Mathf.Pow(Mathf.Cos(seite) * .5f + .5f, 2), y = Mathf.Max(0, d.y);
            float a = Mathf.Exp(-y * Mathf.Lerp(9, 4.2f, zur)), b = Mathf.Exp(-y * Mathf.Lerp(3.2f, 1.9f, zur));
            var c = Color.Lerp(Color.Lerp(oben, mitte, b), saum, a * Mathf.Lerp(.75f, 1, zur));
            c *= .8f + .7f * zur * b;
            c += sonne * (L.glut * (.9f * Mathf.Pow(nah, 14) + 2.2f * Mathf.Pow(nah, 160)));
            if (L.nacht && d.y > -.02f) c += Sterne(d, y);
            // Wolken auf einer gedachten Decke, zum Horizont hin flach
            if (d.y > .012f)
            {
                float q = 1 / (d.y + .13f);
                var p = new Vector3(d.x * q * 1.15f + 7, .3f, d.z * q * .8f + 3);
                float w = Rausch.Fbm(p, 6) + .28f * (Rausch.Fbm(p * .35f + Vector3.one * 9, 3) - .5f);
                float schwelle = Mathf.Lerp(.68f, .36f, L.menge), dicht = Mathf.Clamp01((w - schwelle) * 5.5f);
                if (dicht > 0)
                {
                    var zu = (s - d).normalized;
                    float w2 = Rausch.Fbm(p + new Vector3(zu.x, 0, zu.z) * .16f - Vector3.up * .05f, 5);
                    float licht = Mathf.Clamp01(.55f + (w - w2) * 5 - dicht * .28f), rand = (1 - dicht) * dicht * 4;
                    var f = Color.Lerp(L.fDunkel, L.fHell, licht) * (.75f + .9f * zur) + sonne * (rand * Mathf.Pow(nah, 5) * L.glut * 1.7f);
                    float weg = Mathf.Clamp01((d.y - .012f) * 9);
                    c = Color.Lerp(c, f, dicht * (.45f + .55f * weg) * Mathf.Clamp01((d.y - .012f) * 26) * .94f);
                }
            }
            // Scheibe der Sonne oder des Mondes, immer der hellste Punkt
            float halb = L.nacht ? .062f : .024f;
            if (winkel < halb)
            {
                float t = winkel / halb;
                if (L.nacht)
                {
                    float krater = Rausch.Fbm(new Vector3((d.x - s.x) * 60, (d.y - s.y) * 60, 4), 4);
                    c = Color.Lerp(new Color(1, .98f, .9f), new Color(.72f, .78f, .95f), krater * 1.1f) * (6.5f * (1 - .25f * t * t)) + Color.white * (t < .06f ? L.scheibe : 0);
                }
                else c = sonne * L.scheibe * (1.15f - .3f * t * t);
            }
            // unter dem Horizont: Dunst über dem Wolkenmeer
            if (d.y < 0) c = Color.Lerp(saum * (.8f + .7f * zur), unten * .85f, Mathf.Clamp01(-d.y * 5));
            c.a = 1;
            return c;
        }
        static Color Sterne(Vector3 d, float y)
        {
            Color c = Color.black;
            float band = Mathf.Exp(-Mathf.Pow(Vector3.Dot(d, new Vector3(.62f, .5f, -.6f).normalized) * 4.2f, 2));
            float nebel = Rausch.Fbm(d * 5 + Vector3.one * 20, 5);
            c += new Color(.20f, .22f, .52f) * (band * nebel * nebel * 1.5f) + new Color(.46f, .22f, .5f) * (band * Mathf.Pow(Rausch.Fbm(d * 9 + Vector3.one * 5, 4), 4) * 2.4f);
            foreach (var (f, teil, hell) in new[] { (150f, .985f, 2.6f), (70f, .986f, 6.5f) })
            {
                var q = d * f;
                var i = new Vector3(Mathf.Floor(q.x), Mathf.Floor(q.y), Mathf.Floor(q.z));
                float h = Rausch.Drei(i + Vector3.one * 100);
                if (h < teil - band * .025f) continue;
                var m = i + new Vector3(.3f + .4f * Rausch.Drei(i + Vector3.one * 7), .3f + .4f * Rausch.Drei(i * 1f + Vector3.one * 31), .3f + .4f * Rausch.Drei(i + Vector3.one * 53));
                float r = (q - m).magnitude, ton = Rausch.Drei(i + Vector3.one * 71);
                c += Color.Lerp(new Color(1, .82f, .6f), new Color(.65f, .8f, 1), ton) * (hell * Mathf.Pow(Mathf.Clamp01(1 - r * 2.3f), 2) * Mathf.Clamp01(y * 8));
            }
            return c;
        }

        /// Radiance-HDR mit Lauflängen-Kopf je Zeile (dieses Format liest auch Stimmung.SonneImHimmel)
        static byte[] HimmelBild(Laune L, int w, int h)
        {
            L.Farben();
            var kopf = System.Text.Encoding.ASCII.GetBytes($"#?RADIANCE\nFORMAT=32-bit_rle_rgbe\n\n-Y {h} +X {w}\n");
            int bloecke = (w + 127) / 128, zeile = 4 + 4 * (w + bloecke);
            var o = new byte[kopf.Length + zeile * h];
            Array.Copy(kopf, o, kopf.Length);
            System.Threading.Tasks.Parallel.For(0, h, y =>
            {
                int a = kopf.Length + y * zeile;
                o[a] = o[a + 1] = 2;
                o[a + 2] = (byte)(w >> 8);
                o[a + 3] = (byte)(w & 255);
                a += 4;
                for (int k = 0; k < 4; k++) for (int b = 0; b < bloecke; b++) o[a + k * (w + bloecke) + b * 129] = (byte)Mathf.Min(128, w - b * 128);
                for (int x = 0; x < w; x++)
                {
                    var c = Himmel(L, (x + .5f) / w, (y + .5f) / h);
                    float g = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                    if (g < 1e-6f) continue;
                    int e = Mathf.FloorToInt(Mathf.Log(g, 2)) + 1, q = a + x + x / 128 + 1;
                    float m = 256 / Mathf.Pow(2, e);
                    o[q] = (byte)Mathf.Clamp(c.r * m, 0, 255);
                    o[q + w + bloecke] = (byte)Mathf.Clamp(c.g * m, 0, 255);
                    o[q + 2 * (w + bloecke)] = (byte)Mathf.Clamp(c.b * m, 0, 255);
                    o[q + 3 * (w + bloecke)] = (byte)(e + 128);
                }
            });
            return o;
        }

        // ---------- Wolken ----------
        static void WolkenDecke(Transform e, Level l, Laune L, float hoehe)
        {
            var m = Stoffe.Neu("st_meer_" + l.id, "Sternensprung/Wolken");
            m.SetTexture("_Bild", rauschen);
            m.SetFloat("_Meer", 1);
            m.SetColor("_Farbe", Stoffe.Hex(L.meer));
            m.SetColor("_Schatten", Stoffe.Hex(L.meerTief));
            m.SetFloat("_Dick", L.sturm ? 26 : 19);
            m.SetFloat("_Weit", 1500);
            m.SetFloat("_Weich", 5);
            m.renderQueue = 2940; // vor allen anderen durchsichtigen Dingen, die schweben immer darüber
            EditorUtility.SetDirty(m);
            const float R = 1500;
            var netz = VierecksNetz("Wolkenmeer", new[] { (Vector3.zero, Vector3.right * R, Vector3.forward * R, Color.white) });
            var o = Setze(e, "Wolkenmeer", netz, new[] { m }, false);
            o.transform.position = new(l.mitte.x, hoehe, l.mitte.z);
        }
        /// Wolkenballen zwischen Inseln und Meer und weit draußen als Türme
        static void WolkenBallen(Transform e, Level l, Laune L, float meer, Zufall z)
        {
            var m = Stoffe.Neu("st_ballen_" + l.id, "Sternensprung/Wolken");
            m.SetTexture("_Bild", ballen);
            m.SetFloat("_Meer", 0);
            m.SetColor("_Farbe", Stoffe.Hex(L.meer));
            m.SetColor("_Schatten", Stoffe.Hex(L.meerTief));
            m.SetFloat("_Weich", 6);
            m.SetFloat("_Glut", .45f);
            EditorUtility.SetDirty(m);
            for (int g = 0; g < 4; g++)
            {
                var v = new List<Vector3>(); var u = new List<Vector2>(); var ecke = new List<Vector2>(); var c = new List<Color>(); var t = new List<int>();
                for (int i = 0; i < 13; i++)
                {
                    bool turm = i > 7;
                    float a = z.Z(0, 6.28f), q = turm ? z.Z(230, 520) : z.Z(38, 130);
                    var p = new Vector3(Mathf.Cos(a) * (q + l.ausdehnung.x / 2), 0, Mathf.Sin(a) * (q + l.ausdehnung.z / (turm ? 2 : 2.6f)));
                    p.y = turm ? meer + z.Z(18, 62) - l.mitte.y : Mathf.Lerp(meer - l.mitte.y + 8, l.ausdehnung.y * .5f, z.Z()) - 6;
                    float s = turm ? z.Z(70, 140) : z.Z(11, 24);
                    int n = turm ? 5 : 4;
                    for (int k = 0; k < n; k++)
                    {
                        int f = z.I(0, 4), o = v.Count;
                        float gr = s * z.Z(.55f, 1), w = z.Ja(.5f) ? 1 : -1;
                        var mitte = p + new Vector3(z.Z(-.6f, .6f) * s, z.Z(-.16f, .22f) * s, z.Z(-.6f, .6f) * s);
                        Vector2 u0 = new(f % 2 * .5f, f / 2 * .5f);
                        foreach (var (x, y) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
                        {
                            v.Add(mitte);
                            ecke.Add(new Vector2(x, y * .8f) * gr * .5f);
                            u.Add(u0 + new Vector2((x + 1) * .25f, (y + 1) * .25f));
                            c.Add(new Color(1, 1, 1, turm ? .8f : .72f));
                        }
                        t.AddRange(new[] { o, o + 2, o + 1, o, o + 3, o + 2 });
                    }
                }
                var netz = new Mesh { name = "Wolken" };
                netz.SetVertices(v);
                netz.SetUVs(0, u);
                netz.SetUVs(1, ecke);
                netz.SetColors(c);
                netz.SetTriangles(t, 0);
                netz.RecalculateNormals();
                netz.RecalculateBounds();
                var b = netz.bounds;
                b.Expand(150);
                netz.bounds = b;
                var w2 = Setze(e, "Wolken", Lege(netz), new[] { m }, false);
                w2.transform.position = l.mitte;
                var tr = w2.AddComponent<Treiben>();
                tr.wind = new Vector3(.5f + g * .22f, 0, .18f) * (L.sturm ? 2.6f : 1);
                tr.strecke = 90;
            }
        }

        // ---------- Ferne ----------
        static void Ferne(Transform e, Level l, Laune L, float meer, Zufall z)
        {
            int n = 9;
            for (int i = 0; i < n; i++)
            {
                // zwei Kränze: nahe kleine Inseln zum Greifen, ferne große im Dunst
                bool nah = i % 3 == 0;
                float a = i * 6.28f / n + z.Z(-.25f, .25f), q = nah ? z.Z(48, 75) : z.Z(130, 290), r = nah ? z.Z(5, 8) : z.Z(15, 30);
                var p = l.mitte + new Vector3(Mathf.Cos(a) * (q + l.ausdehnung.x / 2), 0, Mathf.Sin(a) * (q + l.ausdehnung.z / 2));
                p.y = l.mitte.y + z.Z(-16, nah ? 6 : 24);
                float tiefe = r * z.Z(1.1f, 1.5f), p1 = z.Z(0, 6), p2 = z.Z(0, 6);
                float Rand(float w) => r * (1 + .10f * Mathf.Sin(w * 2 + p1) + .06f * Mathf.Sin(w * 5 + p2));
                var o = Leer(e, "Ferne Insel").transform;
                o.position = p;
                var m = new Modell();
                var laub = new Modell();
                Fels(m, Rand, r, tiefe, z, nah ? .8f : .42f);
                string baum = L.sturm ? "tanne" : "rund";
                for (int k = 0; k < (nah ? 4 : 13); k++)
                {
                    float w = z.Z(0, 6.28f), t = Rand(w) * z.Z(.15f, .8f);
                    Baum(m, laub, new(Mathf.Cos(w) * t, 0, Mathf.Sin(w) * t), nah ? z.Z(.8f, 1.3f) : z.Z(1.5f, 2.7f), z.Ja(.28f) ? "kirsche" : z.Ja(.3f) ? "tanne" : baum, z, nah ? .6f : .16f);
                }
                if (!nah) Huegel(m, r, z);
                Setze(o, "Fels", m, true);
                Setze(o, "Laub", laub, true);
                if (!nah || i == 3)
                {
                    // Wasserfall an der Seite, die zum Spielfeld zeigt
                    var hin = l.mitte - p;
                    float w = Mathf.Atan2(hin.z, hin.x) + z.Z(-.5f, .5f), breit = r * z.Z(.16f, .24f), fall = Mathf.Min(p.y - meer - 4, r * 3.4f);
                    Wasserfall(o, w, Rand(w), breit, fall);
                }
                var tr = o.gameObject.AddComponent<Treiben>();
                tr.hub = nah ? .7f : 1.4f;
                tr.dauer = z.Z(11, 19);
            }
        }
        static void Huegel(Modell m, float r, Zufall z)
        {
            for (int i = 0; i < 3; i++)
            {
                float w = z.Z(0, 6.28f), q = r * z.Z(.2f, .45f), g = r * z.Z(.22f, .36f), s = z.Z(0, 50);
                m.Kugel(i == 0 ? "st_fels" : "st_gras", new(Mathf.Cos(w) * q, -g * .12f, Mathf.Sin(w) * q), new(g, g * (i == 0 ? 1.5f : .7f), g), 20,
                    d => .74f + .42f * Rausch.Fbm(d * 1.7f + Vector3.one * s, 3));
            }
        }
        static void Wasserfall(Transform e, float w, float r, float breit, float fall)
        {
            var aus = new Vector3(Mathf.Cos(w), 0, Mathf.Sin(w));
            var quer = new Vector3(-aus.z, 0, aus.x);
            const int N = 20;
            for (int lage = 0; lage < 2; lage++)
            {
                var v = new List<Vector3>(); var u = new List<Vector2>(); var c = new List<Color>(); var t = new List<int>();
                for (int i = 0; i <= N; i++)
                {
                    float k = i / (float)N, weit = r - 1.2f + Mathf.Sqrt(k) * (2.2f + breit * .8f) + lage * .4f, tief = k < .05f ? 0 : (k - .05f) / .95f;
                    var m = aus * weit + Vector3.up * (.12f - tief * tief * fall * .35f - tief * fall * .65f);
                    float b = breit * (1 + k * .5f - lage * .3f);
                    for (int s = -1; s <= 1; s++)
                    {
                        v.Add(m + quer * s * b + aus * (s == 0 ? .35f : 0));
                        u.Add(new(s * .5f + .5f, 1 - k));
                        c.Add(new Color(1, 1, 1, lage == 0 ? 1 : .6f));
                    }
                    if (i == N) continue;
                    int o = i * 3;
                    foreach (int s in new[] { 0, 1 }) t.AddRange(new[] { o + s, o + s + 1, o + s + 4, o + s, o + s + 4, o + s + 3 });
                }
                var netz = new Mesh { name = "Wasserfall" };
                netz.SetVertices(v);
                netz.SetUVs(0, u);
                netz.SetColors(c);
                netz.SetTriangles(t, 0);
                netz.RecalculateNormals();
                netz.RecalculateBounds();
                Setze(e, "Wasserfall", Lege(netz), new[] { Stoffe.Hol("st_wasser") }, false);
            }
            // Bach auf der Wiese
            var bach = new Modell();
            bach.Gitter("st_kristall", 4, 6, (i, j) => aus * (r * (.35f + .62f * j / 6f)) + quer * ((i / 4f - .5f) * 2 * breit * (.4f + .5f * j / 6f) + Mathf.Sin(j * .9f) * breit * .4f * (1 - j / 6f)) + Vector3.up * .05f, (i, j) => new(i, j), false, _ => Vector3.up);
            Setze(e, "Bach", bach, false);
        }

        /// Weiche Lichtbahnen schräg durch die Inselkette
        static void Strahlen(Transform e, Level l, Laune L, Zufall z)
        {
            var d = Quaternion.Euler(L.sonne) * Vector3.forward;
            if (L.sonne.x < 25) d = Quaternion.Euler(27, L.sonne.y, 0) * Vector3.forward;
            var quer = Vector3.Cross(d, Vector3.up).normalized;
            var teile = new List<(Vector3, Vector3, Vector3, Color)>();
            for (int i = 0; i < 6; i++)
            {
                var m = new Vector3(z.Z(-.8f, .8f) * (l.ausdehnung.x + 40), z.Z(-6, 16), z.Z(-.55f, .6f) * (l.ausdehnung.z + 30));
                float lang = z.Z(38, 62), breit = z.Z(6, 14);
                teile.Add((m, quer * breit, -d * lang, new Color(1, 1, 1, z.Z(.5f, 1))));
            }
            var o = Setze(e, "Lichtstrahlen", VierecksNetz("Lichtstrahlen", teile), new[] { Stoffe.Hol(L.nacht ? "st_strahl_nacht" : "st_strahl") }, false);
            o.transform.position = l.mitte;
        }

        static void Voegel(Transform e, Level l, Laune L, Zufall z)
        {
            int n = (int)L.voegel;
            if (n == 0) return;
            var schwarm = Leer(e, "Vögel");
            schwarm.transform.position = l.mitte + Vector3.up * (l.ausdehnung.y * .5f + 9);
            var s = schwarm.AddComponent<Vogelschwarm>();
            s.radius = Mathf.Max(34, l.ausdehnung.x * .5f + 26);
            var rumpf = new Modell();
            rumpf.Kugel("st_bunt", Vector3.zero, new(.075f, .07f, .24f), 12, null, d => P(F.Weiss, .5f + .4f * d.y));
            rumpf.Kugel("st_bunt", new(0, .03f, .23f), new(.055f, .05f, .07f), 10, null, _ => P(F.Weiss, .85f));
            rumpf.Schlauch("st_bunt", new[] { new Vector3(0, .02f, .28f), new(0, .005f, .37f) }, t => .02f * (1 - t) + .003f, 6, (_, _) => P(F.Orange, .7f));
            rumpf.Blatt("st_blatt", new(0, 0, -.18f), new(0, .01f, -.24f), new(.08f, 0, 0), Vector3.up, P(F.Weiss, .6f), P(F.Dunkel, .8f));
            var netz = Lege(rumpf.AlsMesh("Vogel", out var mats));
            Mesh Fluegel(int seite)
            {
                var m = new Modell();
                m.Gitter("st_blatt", 8, 3, (i, j) =>
                {
                    float t = i / 8f, x = t * .62f, breit = .15f * (1 - t * t * .82f), z0 = .06f * Mathf.Sin(t * 2.4f) - .16f * t * t;
                    return new(seite * x, .05f * Mathf.Sin(t * Mathf.PI), z0 + (.5f - j / 3f) * breit * 2 * .8f);
                }, (i, j) => P(i > 6 ? F.Dunkel : F.Weiss, .85f - .12f * j), false, _ => Vector3.up);
                return Lege(m.AlsMesh("Flügel", out _));
            }
            Mesh li = Fluegel(-1), re = Fluegel(1);
            var stoff = new[] { Stoffe.Hol("st_blatt") };
            s.voegel = Enumerable.Range(0, n).Select(i =>
            {
                var v = Leer(schwarm.transform, "Vogel").transform;
                Setze(v, "links", li, stoff);
                Setze(v, "rechts", re, stoff);
                Setze(v, "Rumpf", netz, mats.Select(Stoffe.Hol).ToArray());
                v.localScale = Vector3.one * z.Z(1.3f, 1.8f);
                s.Setze(v, i, 0);
                return v;
            }).ToArray();
        }

        /// Schwebende Papierlaternen für Dämmerung und Nacht
        static void Laternen(Transform e, Level l, Laune L, Zufall z)
        {
            var m = new Modell();
            m.Dreh("st_lampe", new Vector2[] { new(.16f, -.3f), new(.27f, -.12f), new(.3f, .08f), new(.24f, .27f), new(.12f, .34f) }, 20, null, null, 3);
            m.Schlauch("st_gold", Kreis(.17f, -.31f, 21), _ => .018f, 6, null, false);
            m.Dreh("st_gold", new Vector2[] { new(.15f, .32f), new(.13f, .38f), new(.004f, .42f) }, 16);
            var netz = Lege(m.AlsMesh("Laterne", out var mats));
            var stoffe = mats.Select(Stoffe.Hol).ToArray();
            for (int i = 0; i < 26; i++)
            {
                float a = z.Z(0, 6.28f), q = z.Z(9, 34);
                var p = l.mitte + new Vector3(Mathf.Cos(a) * (q + l.ausdehnung.x * .5f), z.Z(-.5f, .7f) * l.ausdehnung.y + 2, (z.Z() - .5f) * (l.ausdehnung.z + 30));
                var o = Setze(e, "Laterne", netz, stoffe, false);
                o.transform.position = p;
                o.transform.localScale = Vector3.one * z.Z(.9f, 1.7f);
                Schein(o.transform, Vector3.zero, 2.6f, "#ffb35a", .55f);
                var t = o.AddComponent<Treiben>();
                t.hub = .5f;
                t.dauer = z.Z(5, 10);
                t.dreh = z.Z(-12, 12);
            }
        }
    }
}
