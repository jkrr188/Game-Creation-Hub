using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Sternensprung
{
    /// Schwebende Inseln: weiche Wiese mit überhängenden Büscheln, geschichteter Fels, Wurzeln und Ranken. Dazu Bäume, Pilze, Blumen
    public static partial class SternBild
    {
        static GameObject Insel(Transform e, Baustein b)
        {
            var z = new Zufall(1000 + b.nr * 17);
            var o = Leer(e, "Insel");
            var boden = new Modell();
            Fels(boden, b.Rand, b.r, b.tiefe > 0 ? b.tiefe : b.r * .95f, z, 1);
            Wurzeln(boden, b, z);
            Setze(o.transform, "Boden", boden, true, true);
            var gras = new Modell();
            Wiese(gras, b.Rand, b.r, z);
            Setze(o.transform, "Wiese", gras, false, true);
            return o;
        }

        /// Deckel mit runder Kante, Erdschicht und Felszapfen. rand = Halbmesser je Winkel; die Trittfläche liegt genau auf y = 0
        static void Fels(Modell m, Func<float, float> rand, float r, float tiefe, Zufall z, float fein)
        {
            int N = Mathf.Clamp(Mathf.RoundToInt(r * 11 * fein), 24, 128);
            float s1 = z.Z(0, 90), s2 = z.Z(0, 6.28f);
            Vector3 K(float a, float k, float y) { float q = rand(a) * k; return new(Mathf.Cos(a) * q, y, Mathf.Sin(a) * q); }
            float A(int i) => i % N * Mathf.PI * 2 / N;
            float Tropf(float a) => .5f + .5f * Mathf.Sin(a * Mathf.Round(r * 2.3f) + s2 + 1.4f * Mathf.Sin(a * 5 + s1));

            // Wiese: eben bis zum Rand, dann rund hinunter und in weichen Zungen über die Erde
            m.Deckel("st_gras", 0, N, a => rand(a) * .978f, 4);
            m.Gitter("st_gras", N, 9, (i, j) =>
            {
                float a = A(i), t = j / 9f, w = Mathf.Min(1, t * 2.2f) * Mathf.PI / 2;
                float lang = .16f + .34f * Tropf(a) * Tropf(a);
                float unten = Mathf.Max(0, t - .45f) / .55f;
                float y = -.09f * (1 - Mathf.Cos(w)) - lang * unten;
                float k = rand(a) * .978f + Mathf.Sin(w) * (rand(a) * .022f + .03f) - .07f * unten * unten * unten;
                return new Vector3(Mathf.Cos(a) * k, y, Mathf.Sin(a) * k);
            }, (i, j) => new Vector2(A(i) * r, j * .07f), true, p => new Vector3(p.x, .3f, p.z));

            // Erde: ausgewaschen unter dem Gras, unten breiter
            m.Gitter("st_erde", N, 6, (i, j) =>
            {
                float a = A(i), t = j / 6f;
                float k = .985f - .035f * Mathf.Sin(t * Mathf.PI) - .02f * t + .03f * (Rausch.Drei(Mathf.Cos(a) * 3 + s1, t * 3, Mathf.Sin(a) * 3) - .5f);
                return K(a, k, -.1f - t * (.75f + .12f * Mathf.Sin(a * 5 + s2)));
            }, (i, j) => new Vector2(A(i) * r, j * .14f), true, p => new Vector3(p.x, 0, p.z));

            // Fels: Stufen mit Überhang, senkrechte Rippen, nach unten schmaler. Jede Schicht hat ihre eigene Farbe
            int lagen = Mathf.Clamp(Mathf.RoundToInt(tiefe / 1.15f), 4, 9);
            float dx = z.Z(-.13f, .13f) * tiefe, dz = z.Z(-.13f, .13f) * tiefe;
            Zapfen(m, N, lagen, tiefe, s1, (a, k, y, t) => K(a, k, y) + new Vector3(dx, 0, dz) * t * t, r, -.78f);

            // Kleinere Zapfen daneben machen die Unterseite lebendig
            int neben = Mathf.Clamp(Mathf.RoundToInt(r * .55f), 2, 6);
            for (int i = 0; i < neben; i++)
            {
                float a = i * 6.28f / neben + z.Z(-.4f, .4f), q = rand(a) * z.Z(.42f, .62f), rr = r * z.Z(.2f, .32f), tt = tiefe * z.Z(.38f, .62f), s = z.Z(0, 90);
                var mitte = new Vector3(Mathf.Cos(a) * q, 0, Mathf.Sin(a) * q);
                Zapfen(m, Mathf.Max(14, N / 3), Mathf.Max(3, lagen - 2), tt, s, (w, k, y, t) => mitte + new Vector3(Mathf.Cos(w) * rr * k, y, Mathf.Sin(w) * rr * k), rr, -1.1f);
            }
            // Brocken, die sich gelöst haben und mitschweben
            for (int i = 0; i < 3 + (int)(r * .5f); i++)
            {
                float a = z.Z(0, 6.28f), q = r * z.Z(.5f, 1.12f), g = z.Z(.12f, .42f), s = z.Z(0, 50);
                m.Kugel(i % 2 == 0 ? "st_fels" : "st_fels2", new(Mathf.Cos(a) * q, -tiefe * z.Z(.45f, 1.15f), Mathf.Sin(a) * q), new(g, g * z.Z(.8f, 1.5f), g), 10,
                    d => .72f + .5f * Rausch.Drei(d.x * 1.7f + s, d.y * 1.7f, d.z * 1.7f), d => Schraeg(d, g), Quaternion.Euler(z.Z(0, 360), z.Z(0, 360), 0));
            }
        }

        static void Zapfen(Modell m, int N, int lagen, float tiefe, float s, Func<float, float, float, float, Vector3> ort, float r, float oben)
        {
            const int J = 6;
            float Radius(float a, float t, float in01, int lage)
            {
                float k = Mathf.Pow(1 - t, .72f) * .96f;
                float c = Mathf.Cos(a), q = Mathf.Sin(a);
                float rippe = Rausch.Drei(c * 3.2f + s, t * 1.3f, q * 3.2f), block = Rausch.Drei(c * 7 + s, lage * 3.3f, q * 7);
                // jede Lage wölbt sich oben vor und zieht sich nach unten zurück
                float wulst = .08f * Mathf.Sin(Mathf.Pow(in01, .55f) * Mathf.PI) - .05f * in01;
                float form = k * (.76f + .36f * rippe + .08f * (Mathf.Round(block * 3) / 3 - .5f) + wulst * (1 - t * .5f));
                return Mathf.Clamp(form, .012f, .975f - .3f * t); // nie über die Wiese hinaus
            }
            // Grenzen zwischen den Lagen: verschieden dick und rundum leicht gewellt
            var grenze = new float[lagen + 1];
            for (int l = 1; l <= lagen; l++) grenze[l] = grenze[l - 1] + .55f + .9f * Rausch.Drei(l * 5.3f + s, 2, 7);
            float T(float a, int l) => l == 0 ? 0 : l == lagen ? .995f : grenze[l] / grenze[lagen] + .34f / lagen * (Rausch.Drei(Mathf.Cos(a) * 1.7f + s, l * 7, Mathf.Sin(a) * 1.7f) - .5f);
            for (int l = 0; l < lagen; l++)
            {
                string mat = l % 4 == 1 ? "st_band" : l % 2 == 0 ? "st_fels" : "st_fels2";
                int lage = l;
                (float k, float t) Punkt(int i, int j)
                {
                    // Ring 0 = Ende der Lage darüber: so bleibt jeder Absatz geschlossen
                    float a = i % N * Mathf.PI * 2 / N, u = j == 0 ? 0 : (j - 1) / (J - 1f), t = Mathf.Lerp(T(a, lage), T(a, lage + 1), u);
                    return (j == 0 && lage > 0 ? Radius(a, t, 1, lage - 1) : Radius(a, t, u, lage), t);
                }
                m.Gitter(mat, N, J, (i, j) => { var (k, t) = Punkt(i, j); return ort(i % N * Mathf.PI * 2 / N, k, oben - t * tiefe, t); },
                    (i, j) => { var (k, t) = Punkt(i, j); return new(i / (float)N * Mathf.Max(1, Mathf.Round(6.28f * r * .62f / 3.5f)) * 3.5f, t * tiefe - k * r); }, true, null, false);
            }
        }

        static void Wurzeln(Modell m, Baustein b, Zufall z)
        {
            int n = Mathf.RoundToInt(b.r * 2.2f);
            for (int i = 0; i < n; i++)
            {
                float a = z.Z(0, 6.28f), r = b.Rand(a) * .955f, lang = z.Z(.7f, 2.1f), dreh = z.Z(-.5f, .5f), s = z.Z(0, 9), dick = z.Z(.035f, .075f);
                var p = new List<Vector3>();
                for (int k = 0; k <= 9; k++)
                {
                    float t = k / 9f, w = a + dreh * t * lang / Mathf.Max(2, r) + .05f * Mathf.Sin(t * 7 + s), q = r + .16f * Mathf.Sin(t * 2.6f) - .75f * t * t * lang * .4f;
                    p.Add(new(Mathf.Cos(w) * q, -.42f - t * lang, Mathf.Sin(w) * q));
                }
                m.Schlauch("st_bunt", p, t => dick * (1.15f - t), 6, (u, t) => P(F.Wurzel, .35f + .5f * Mathf.Sin(u * 6.28f) * .5f + .2f * (1 - t)));
            }
            // Ranken mit Blättern
            for (int i = 0; i < n * .7f; i++)
            {
                float a = z.Z(0, 6.28f), r = b.Rand(a) + .05f, lang = z.Z(.8f, 2.8f), s = z.Z(0, 9);
                var p = new List<Vector3>();
                for (int k = 0; k <= 8; k++) { float t = k / 8f; p.Add(new(Mathf.Cos(a + .03f * Mathf.Sin(t * 5 + s)) * (r + .05f * Mathf.Sin(t * 3)), -.2f - t * lang,
                    Mathf.Sin(a + .03f * Mathf.Sin(t * 5 + s)) * r)); }
                m.Schlauch("st_bunt", p, t => .016f * (1.3f - t), 5, (_, _) => P(F.Ranke, .4f));
                var aus = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                for (float y = .1f; y < lang; y += .13f)
                {
                    float t = y / lang * 8;
                    var q = Vector3.Lerp(p[(int)t], p[Mathf.Min(8, (int)t + 1)], t - (int)t);
                    var richtung = Quaternion.Euler(0, z.Z(-80, 80), 0) * aus;
                    float g = z.Z(.12f, .2f) * (1.2f - .5f * y / lang);
                    m.Blatt("st_blatt", q, (richtung + Vector3.down * .7f) * g, Vector3.Cross(richtung, Vector3.up) * g * .36f, (aus + Vector3.up * .8f).normalized, P(F.Ranke,
                        .3f), P(z.Ja(.25f) ? F.Laub2 : F.Ranke, .95f));
                }
            }
        }

        /// Halme, Klee und Blumen. Kurz genug, dass die Trittfläche klar bleibt; am Rand hängen lange Büschel über
        static void Wiese(Modell m, Func<float, float> rand, float r, Zufall z)
        {
            int n = Mathf.RoundToInt(Mathf.PI * r * r * 19);
            for (int i = 0; i < n; i++)
            {
                float a = z.Z(0, 6.28f), k = Mathf.Sqrt(z.Z()) * .97f, q = rand(a) * k;
                var p = new Vector3(Mathf.Cos(a) * q, -.01f, Mathf.Sin(a) * q);
                float dichte = Rausch.Drei(p.x * .55f + 40, 3, p.z * .55f + r);
                if (dichte < .2f && k < .85f) continue;
                Bueschel(m, p, z, (.09f + .13f * dichte) * (k > .85f ? 1.35f : 1), 4, GRAESER[Mathf.Clamp((int)(dichte * 4.4f + z.Z(-.8f, .8f)), 0, 4)]);
            }
            int rundum = Mathf.RoundToInt(6.28f * r * 9);
            for (int i = 0; i < rundum; i++)
            {
                float a = i * 6.28f / rundum + z.Z(-.03f, .03f), q = rand(a);
                var aus = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var quer = new Vector3(-aus.z, 0, aus.x);
                float lang = z.Z(.2f, .46f) * (.65f + .7f * Rausch.Drei(aus.x * 6 + r, 1, aus.z * 6));
                float f = U(GRAESER[z.I(0, 5)]);
                for (int k = 0; k < 4; k++)
                {
                    var p = aus * (q - z.Z(.0f, .1f)) + quer * z.Z(-.09f, .09f) + Vector3.up * -.035f;
                    m.Halm("st_blatt", p, aus * z.Z(.10f, .2f) + Vector3.down * lang * .55f, Vector3.down * lang * .5f - aus * .02f, quer * .021f, (aus + Vector3.up * 1.1f).normalized, f);
                }
            }
            // Blumen stehen in Gruppen, jede Gruppe hat eine Farbe
            int gruppen = Mathf.RoundToInt(r * 1.1f);
            for (int g = 0; g < gruppen; g++)
            {
                float a = z.Z(0, 6.28f), q = rand(a) * z.Z(.35f, .88f);
                var mitte = new Vector3(Mathf.Cos(a) * q, 0, Mathf.Sin(a) * q);
                var f = BLUMEN[z.I(0, BLUMEN.Length)];
                for (int i = z.I(4, 10); i > 0; i--)
                {
                    var p = mitte + new Vector3(z.Z(-.7f, .7f), 0, z.Z(-.7f, .7f));
                    if (new Vector2(p.x, p.z).magnitude < rand(Mathf.Atan2(p.z, p.x)) * .94f) Blume(m, p, z.Z(.75f, 1.25f), f, z);
                }
            }
        }
        static void Bueschel(Modell m, Vector3 p, Zufall z, float h, int halme, F f)
        {
            float w = z.Z(0, 6.28f);
            for (int i = 0; i < halme; i++)
            {
                float a = w + i * 6.28f / halme + z.Z(-.3f, .3f), l = h * z.Z(.7f, 1.2f);
                var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                m.Halm("st_blatt", p + d * .03f, Vector3.up * l + d * l * .22f, d * l * .4f + Vector3.down * l * .1f, new Vector3(-d.z, 0, d.x) * (.008f + l * .035f),
                    (Vector3.up * 1.6f + d * .4f).normalized, U(f));
            }
        }
        static void Blume(Modell m, Vector3 p, float s, F f, Zufall z)
        {
            float h = .24f * s, w = z.Z(0, 6.28f);
            var kopf = p + new Vector3(z.Z(-.04f, .04f), h, z.Z(-.04f, .04f));
            m.Halm("st_blatt", p, kopf - p, Vector3.zero, Vector3.right * .008f, Vector3.up, U(F.Ranke));
            m.Blatt("st_blatt", p + Vector3.up * .02f, new Vector3(Mathf.Cos(w), .8f, Mathf.Sin(w)) * .1f * s, new Vector3(-Mathf.Sin(w), 0, Mathf.Cos(w)) * .025f, Vector3.up,
                P(F.Ranke, .3f), P(F.Laub1, .9f));
            int n = f == F.Weiss ? 8 : 5;
            float breit = n == 8 ? .02f : .034f;
            for (int i = 0; i < n; i++)
            {
                float a = w + i * 6.28f / n;
                var d = new Vector3(Mathf.Cos(a), .32f, Mathf.Sin(a));
                m.Blatt("st_blatt", kopf, d * .085f * s, new Vector3(-d.z, 0, d.x) * breit * s, (Vector3.up + d * .3f).normalized, P(f, .45f), P(f, .95f));
            }
            m.Kugel("st_bunt", kopf + Vector3.up * .012f * s, new Vector3(.026f, .018f, .026f) * s, 6, null, _ => P(f == F.Gelb ? F.Orange : F.Gelb, .8f));
        }

        // ---------- Deko ----------
        static GameObject Deko(Transform e, Baustein b)
        {
            var z = new Zufall(500 + b.nr * 31);
            var m = new Modell();
            var laub = new Modell();
            float s = b.s > 0 ? b.s : 1;
            switch (b.sorte)
            {
                case "fels": Stein(m, s, z); break;
                case "pilz": Pilz(m, Vector3.zero, s, z); Pilz(m, new(.34f * s, 0, .16f * s), s * .5f, z); Pilz(m, new(-.22f * s, 0, .3f * s), s * .36f, z); break;
                case "blumen": for (int i = 0; i < 16; i++) Blume(laub, new(z.Z(-1, 1) * s, 0, z.Z(-1, 1) * s), z.Z(.9f, 1.5f), BLUMEN[i / 5 % 6], z); break;
                default: Baum(m, laub, Vector3.zero, s, b.sorte, z, 1); break;
            }
            var o = Leer(e, "Deko " + b.sorte);
            if (m.Ecken > 0) Setze(o.transform, "Fest", m, true, true);
            if (laub.Ecken > 0) Setze(o.transform, "Laub", laub, true, true);
            return o;
        }

        /// Schräge Projektion für Steine: keine Pole, an denen die Textur zusammenläuft
        static Vector2 Schraeg(Vector3 d, float g) => new Vector2(d.x * 1.2f + d.z * .8f, d.y * 1.2f + d.z * .6f - d.x * .5f) * g;

        static void Stein(Modell m, float s, Zufall z)
        {
            for (int i = 0; i < 3; i++)
            {
                float g = s * (i == 0 ? .74f : z.Z(.24f, .4f)), a = z.Z(0, 6.28f), q = i == 0 ? 0 : s * .74f, k = z.Z(0, 60);
                // kantig-runder Findling: Kissen mit Beulen, jede Seite hat ihre eigene Textur
                m.Push(new(Mathf.Cos(a) * q, g * .36f, Mathf.Sin(a) * q), Quaternion.Euler(z.Z(-9, 9), z.Z(0, 360), z.Z(-9, 9)));
                m.Kissen(i == 1 ? "st_fels2" : "st_fels", Vector3.zero, new Vector3(1.75f, 1.35f, 1.55f) * g, g * .5f, 4, p => g * (.18f - .62f * Rausch.Fbm(p / g * 1.25f + Vector3.one * k, 3)));
                m.Pop();
            }
            // Mooskappe
            m.Kugel("st_gras", new(0, s * .52f, 0), new Vector3(.5f, .2f, .46f) * s, 14, d => .86f + .25f * Rausch.Drei(d * 2.4f), d => Schraeg(d, s * .6f));
        }

        static void Pilz(Modell m, Vector3 p, float s, Zufall z)
        {
            m.Push(p, Quaternion.Euler(z.Z(-7, 7), z.Z(0, 360), z.Z(-7, 7)), s);
            m.Dreh("st_bunt", new Vector2[] { new(.02f, -.02f), new(.13f, .0f), new(.105f, .16f), new(.085f, .32f), new(.1f, .42f) }, 14, null, (_, t) => P(F.Creme, .5f + .45f * t), 3);
            m.Dreh("st_glanz", new Vector2[] { new(.08f, .39f), new(.24f, .355f), new(.345f, .37f), new(.36f, .43f), new(.3f, .55f), new(.17f, .64f), new(.004f, .665f) }, 22, null,
                (_, t) => t < .3f ? P(F.Creme, .7f) : P(F.Pilz, .45f + .5f * t), 3);
            for (int i = 0; i < 9; i++)
            {
                float a = i * 2.4f, h = i == 0 ? 1 : .86f - .085f * i, q = Mathf.Sqrt(Mathf.Max(0, 1 - h * h));
                var n = new Vector3(Mathf.Cos(a) * q, h * .8f, Mathf.Sin(a) * q).normalized;
                var o = new Vector3(Mathf.Cos(a) * q * .335f, .42f + .235f * h, Mathf.Sin(a) * q * .335f);
                m.Kugel("st_glanz", o, new Vector3(.043f, .014f, .043f) * (i == 0 ? 1.5f : 1.1f - .04f * i), 8, null, _ => P(F.Weiss, .95f), Quaternion.FromToRotation(Vector3.up, n));
            }
            m.Pop();
        }

        /// Baum mit Stamm und wolkiger Krone aus vielen kleinen Blättern; die Normalen folgen der Kugel, dadurch wirkt sie weich
        static void Baum(Modell m, Modell laub, Vector3 fuss, float s, string sorte, Zufall z, float fein)
        {
            m.Push(fuss, null, s);
            laub.Push(fuss, null, s);
            int blaetter = Mathf.RoundToInt(900 * fein);
            if (sorte == "tanne")
            {
                m.Schlauch("st_bunt", new[] { new Vector3(0, -.1f, 0), new(.02f, .9f, 0), new(0, 3.6f, .02f) }, t => .2f - .15f * t, 9, (u, t) => P(F.Stamm, .3f + .4f * Mathf.Abs(Mathf.Sin(u * 9))));
                for (int i = 0; i < 5; i++)
                {
                    float t = i / 4f, y = 1.3f + i * .58f, r = Mathf.Lerp(1.22f, .34f, Mathf.Pow(t, .85f)), h = Mathf.Lerp(1.05f, .85f, t), w = z.Z(0, 6);
                    laub.Dreh("st_bunt", new Vector2[] { new(.05f, y + .05f), new(r * .8f, y - .02f), new(r * .92f, y + .1f), new(r * .55f, y + h * .5f), new(.02f, y + h) }, 18,
                        (a, _) => 1 + .09f * Mathf.Sin(a * 6 + w), (_, q) => P(F.Tanne, .1f + .5f * q), 3);
                    for (int k = 0; k < blaetter * .22f * (1.3f - t * .6f); k++)
                    {
                        float a = z.Z(0, 6.28f), q = Mathf.Pow(z.Z(), .7f);
                        var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                        var p = d * r * Mathf.Lerp(1, .12f, q) * z.Z(.92f, 1.04f) + Vector3.up * (y + .06f + q * h * .92f);
                        float l = z.Z(.2f, .32f) * (1.1f - .4f * t);
                        laub.Blatt("st_blatt", p, (d * .9f + Vector3.down * .55f) * l, new Vector3(-d.z, 0, d.x) * l * .2f, (d + Vector3.up * .75f).normalized, P(F.Tanne,
                            .25f + .3f * q), P(z.Ja(.5f) ? F.Tanne2 : F.Tanne, .6f + .35f * z.Z()));
                    }
                }
                m.Pop(); laub.Pop();
                return;
            }
            bool kirsche = sorte == "kirsche";
            F f1 = kirsche ? F.Bluete1 : z.Aus(F.Laub1, F.Laub2, F.Laub3), f2 = kirsche ? z.Aus(F.Bluete2, F.Bluete3) : f1 == F.Laub2 ? F.Laub1 : F.Laub2;
            float nx = z.Z(-.22f, .22f), nz = z.Z(-.22f, .22f);
            var gabel = new Vector3(nx, 1.95f, nz);
            m.Schlauch("st_bunt", new[] { new Vector3(0, -.15f, 0), new(nx * .1f, .45f, nz * .1f), new(nx * 1.4f, 1.25f, nz * 1.4f), gabel },
                t => t < .2f ? .3f - .5f * t : .2f - .05f * t, 11, (u, t) => P(F.Stamm, .3f + .22f * Mathf.Sin(u * 25) + .2f * t));
            for (int i = 0; i < 5; i++) // Wurzelfüße
            {
                float a = i * 1.257f + z.Z(-.2f, .2f);
                var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                m.Schlauch("st_bunt", new[] { d * .1f + Vector3.up * .32f, d * .28f + Vector3.up * .1f, d * .5f + Vector3.up * -.04f }, t => .1f - .06f * t, 7, (_, t) => P(F.Stamm, .5f - .3f * t));
            }
            var ballen = new List<(Vector3 p, float r)> { (new(nx, 3.0f, nz), .98f) };
            int n = 6;
            for (int i = 0; i < n; i++)
            {
                float a = i * 6.28f / n + z.Z(-.3f, .3f), q = z.Z(.62f, .9f), y = i % 2 == 0 ? z.Z(2.48f, 2.75f) : z.Z(3.15f, 3.45f);
                var p = new Vector3(nx + Mathf.Cos(a) * q, y, nz + Mathf.Sin(a) * q);
                ballen.Add((p, z.Z(.55f, .75f)));
                if (i % 2 == 0) m.Schlauch("st_bunt", new[] { gabel + Vector3.down * .25f, Vector3.Lerp(gabel, p, .5f) + Vector3.down * .1f, p }, t => .1f - .06f * t, 7, (_, t) => P(F.Stamm, .55f));
            }
            ballen.Add((new(nx + z.Z(-.2f, .2f), 3.8f, nz + z.Z(-.2f, .2f)), .6f));
            var kern = new Vector3(nx, 2.9f, nz);
            foreach (var (p, r) in ballen)
            {
                float k0 = z.Z(0, 40);
                laub.Kugel("st_bunt", p, new Vector3(r, r * .86f, r) * .88f, fein > .5f ? 14 : 9, d => .9f + .22f * Rausch.Drei(d.x * 2 + k0, d.y * 2, d.z * 2), d => P(f1,
                    .06f + .32f * Mathf.Clamp01(d.y * .5f + .5f)));
                for (int k = 0; k < blaetter * r * r * .82f; k++)
                {
                    float y = z.Z(-.8f, 1), a = z.Z(0, 6.28f), q = Mathf.Sqrt(1 - y * y);
                    var d = new Vector3(Mathf.Cos(a) * q, y, Mathf.Sin(a) * q);
                    var ort = p + Vector3.Scale(d, new(r, r * .87f, r)) * z.Z(.82f, 1.05f);
                    var nn = (d * .7f + (ort - kern).normalized * .8f).normalized;
                    var lang = (Vector3.Cross(d, new Vector3(z.Z(-1, 1), z.Z(-1, 1), z.Z(-1, 1))).normalized + d * .55f) * z.Z(.10f, .17f);
                    float hell = Mathf.Clamp01(.42f + .4f * nn.y + z.Z(-.2f, .2f));
                    var f = z.Ja(.3f) ? f2 : f1;
                    laub.Blatt("st_blatt", ort, lang, Vector3.Cross(lang, d).normalized * lang.magnitude * .3f, nn, P(f, hell * .7f), P(f, hell + .1f));
                }
            }
            m.Pop(); laub.Pop();
        }
    }
}
