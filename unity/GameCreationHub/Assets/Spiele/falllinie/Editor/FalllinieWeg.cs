using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Falllinie
{
    /// Alles Selbstgebaute am Weg: Holzstege, Baumstämme an den Kanten, Tore, Start- und Zielbogen, Absperrband, Wurzeln, Steine.
    /// Reine Netze in Weltkoordinaten, in Stücke von 70 m geteilt, damit nur gezeichnet wird, was zu sehen ist
    public static class FalllinieWeg
    {
        public const float STUECK = 70;
        /// Felder in fahne.jpg (von unten): Band, Torfahne, Ziel, Start
        static readonly Rect BAND = new(0, .01f, 1, .23f), TORFAHNE = new(0, .26f, .22f, .23f), ZIEL = new(0, .5f, 1, .25f), START = new(0, .75f, 1, .25f);

        static Vector3 V(float x, float y, float z) => new(x, y, z);

        /// Sammelt je Wegstück ein eigenes Netz
        public class Sammler
        {
            readonly Dictionary<int, Bauteil> d = new();
            readonly float stueck;
            /// > 0: ab dieser Entfernung in Metern ausblenden
            public readonly float nurNah;
            public Sammler(float stueck = STUECK, float nurNah = 0) { this.stueck = stueck; this.nurNah = nurNah; }
            public Bauteil Bei(float s)
            {
                int k = Mathf.FloorToInt(s / stueck);
                if (!d.TryGetValue(k, out var b)) d[k] = b = new Bauteil();
                return b;
            }
            public IEnumerable<(int nr, Bauteil teil)> Alle => d.OrderBy(q => q.Key).Where(q => !q.Value.Leer).Select(q => (q.Key, q.Value));
        }

        /// Lage quer zum Weg: Ort auf dem Boden, x nach rechts, z entlang des Wegs
        static Matrix4x4 Lage(Strecke T, float s, float quer, float hoch = 0)
        {
            var p = T.Ort(s, quer, out float yaw);
            return Matrix4x4.TRS(p + Vector3.up * hoch, Quaternion.Euler(0, yaw * Mathf.Rad2Deg, 0), Vector3.one);
        }

        public static IEnumerable<(string name, bool schatten, Sammler s)> Baue(Strecke T)
        {
            yield return ("Holz", true, Holz(T));
            yield return ("Tore", true, Tore(T));
            yield return ("Absperrung", false, Absperrung(T));
            yield return ("Wurzeln", false, Wurzeln(T));
            yield return ("Steine", true, Steine(T));
            yield return ("Kleinkram", false, Kleinkram(T));
        }

        // ---------- Holz ----------
        /// Unter einem Steg liegt das Gelände tiefer, damit er wirklich wie eine Brücke steht
        public static bool UnterSteg(Strecke T, float s, float quer, out float boden)
        {
            boden = 0;
            var t = T.Bei(s);
            if (t == null || t.art != "northshore" || s < t.s + .4f || s > t.Kante - .1f) return false;
            float halb = T.pts[T.Index(s)].breite / 2;
            if (Mathf.Abs(quer) > halb + .12f) return false;
            boden = Mathf.Min(T.Ort(s, halb + .5f, out _).y, T.Ort(s, -halb - .5f, out _).y) - .06f;
            float deck = T.Ort(s, quer, out _).y;
            boden = Mathf.Min(boden, deck - .07f);
            return true;
        }

        static Sammler Holz(Strecke T)
        {
            var o = new Sammler();
            var z = new Zufall(71);
            foreach (var t in T.Teile)
            {
                if (t.art == "northshore") Steg(T, t, o, z);
                if (t.art == "drop" || t.art == "double") Kante(T, t, o, z);
            }
            // Einzelne quer liegende Hölzer als Stufen auf steilen Geraden
            for (float s = T.Start + 20; s < T.Ziel - 30; s += 23)
            {
                var p = T.pts[T.Index(s)];
                if (Mathf.Abs(p.k) > .01f || p.steigung > -.17f || T.Bei(s, 8, 8) != null || z.Ja(.35f)) continue;
                Stamm(o.Bei(s), T, s, -p.breite / 2 - .3f, p.breite / 2 + .3f, .055f, -.035f, z);
            }
            return o;
        }

        static void Stamm(Bauteil b, Strecke T, float s, float q0, float q1, float r, float hoch, Zufall z)
        {
            var a = T.Ort(s + z.Z(-.1f, .1f), q0, out _) + Vector3.up * hoch;
            var e = T.Ort(s + z.Z(-.1f, .1f), q1, out _) + Vector3.up * hoch;
            var mitte = T.Ort(s, (q0 + q1) / 2, out _) + Vector3.up * hoch;
            b.Schlauch("rinde", new[] { a, mitte, e }, new[] { r * z.Z(.9f, 1.1f), r, r * z.Z(.85f, 1) }, 10, 4);
        }

        static void Steg(Strecke T, Teil t, Sammler o, Zufall z)
        {
            const float BRETT = .175f, LUFT = .012f;
            float Halb(float s) => T.pts[T.Index(s)].breite / 2 + .06f;
            // Oberfläche des Stegs; am Rand geht es im Gelände steil hinunter, das Brett läuft dort gerade weiter
            Vector3 Deck(float s, float quer)
            {
                float innen = T.pts[T.Index(s)].breite / 2 - .08f, y = T.Ort(s, Mathf.Clamp(quer, -innen, innen), out _).y;
                var p = T.Ort(s, quer, out _);
                return V(p.x, y, p.z);
            }
            for (float s = t.s + .05f; s < t.Kante; s += BRETT + LUFT)
            {
                // Jedes Brett folgt in drei Stücken der leichten Mulde, damit das Rad genau darauf rollt
                var b = o.Bei(s);
                float halb = Halb(s), links = -halb - z.Z(0, .09f), rechts = halb + z.Z(0, .09f), kippe = z.Z(-.5f, .5f);
                int reihe = z.I(0, 13);
                var q = new[] { links, -halb * .4f, halb * .4f, rechts };
                for (int i = 0; i < 3; i++)
                {
                    var a = Deck(s, q[i]);
                    var e = Deck(s, q[i + 1]);
                    var vor = Deck(s + .1f, (q[i] + q[i + 1]) / 2) - Deck(s - .1f, (q[i] + q[i + 1]) / 2);
                    var x = (e - a).normalized;
                    var rauf = Vector3.Cross(vor, x).normalized;
                    var M = Matrix4x4.TRS((a + e) / 2 - rauf * .016f, Quaternion.LookRotation(Vector3.Cross(x, rauf), rauf) * Quaternion.Euler(kippe, 0, 0), Vector3.one);
                    b.Brett("bretter", M, V((e - a).magnitude + .004f, .040f, BRETT), reihe);
                }
            }
            // Längsträger und Pfosten mit Kreuzstreben
            for (float s = t.s + .5f; s < t.Kante - .4f; s += 1.6f)
            {
                var b = o.Bei(s);
                float s2 = Mathf.Min(s + 1.6f, t.Kante - .1f), halb = Halb(s) - .16f;
                foreach (int q in new[] { -1, 1 })
                {
                    var a = Deck(s, q * halb) + Vector3.down * .105f;
                    var e = Deck(s2, q * (Halb(s2) - .16f)) + Vector3.down * .105f;
                    b.Schlauch("rinde", new[] { a, (a + e) / 2, e }, new[] { .062f, .064f, .060f }, 10, 2);
                    UnterSteg(T, s, q * halb, out float boden);
                    if (a.y - boden < .12f) continue;
                    b.Schlauch("rinde", new[] { V(a.x, boden - .35f, a.z), V(a.x, a.y + .02f, a.z) }, new[] { .066f, .058f }, 10, 1);
                    if (q > 0 && a.y - boden > .45f)
                    {
                        var g = Deck(s, -halb);
                        b.Schlauch("rinde", new[] { V(a.x, boden + .10f, a.z), V(g.x, g.y - .16f, g.z) }, new[] { .032f, .030f }, 8, 1);
                    }
                }
            }
        }

        /// Absprungkante an Drops und Doubles: Rundhölzer übereinander, mit Pflöcken
        static void Kante(Strecke T, Teil t, Sammler o, Zufall z)
        {
            float halb = T.pts[T.Index(t.Kante)].breite / 2 + .15f, s = t.Kante;
            var b = o.Bei(s);
            float oben = T.Ort(s - .1f, 0, out _).y;
            for (int i = 0; i < 4; i++)
            {
                float r = z.Z(.075f, .10f), y = -.085f - i * .165f;
                var a = T.Ort(s + .10f + i * .05f, -halb - z.Z(0, .25f), out _);
                var e = T.Ort(s + .10f + i * .05f, halb + z.Z(0, .25f), out _);
                a.y = e.y = oben + y;
                b.Schlauch("rinde", new[] { a, (a + e) / 2 + Vector3.down * .01f, e }, new[] { r, r * .95f, r * .88f }, 12, 3);
            }
            foreach (float q in new[] { -.86f, -.28f, .34f, .88f })
            {
                var p = T.Ort(s + .30f, q * halb, out _);
                b.Schlauch("rinde", new[] { V(p.x, oben - 1.1f, p.z), V(p.x, oben - .06f, p.z) }, new[] { .05f, .045f }, 9, 1);
            }
        }

        // ---------- Tore, Start, Ziel ----------
        static Sammler Tore(Strecke T)
        {
            var o = new Sammler();
            int nr = 0;
            foreach (var t in T.Tore)
            {
                float halb = T.pts[T.Index(t.s)].breite * .31f + .12f, w = nr++ * 1.7f;
                foreach (int q in new[] { -1, 1 })
                {
                    // Biegsame Stange mit Fahne, die nach außen weht: Die Durchfahrt bleibt frei
                    var L = Lage(T, t.s, t.quer + q * halb);
                    var b = o.Bei(t.s);
                    b.Schlauch("torstange", new[] { L.MultiplyPoint3x4(V(0, -.2f, 0)), L.MultiplyPoint3x4(V(0, .8f, 0)), L.MultiplyPoint3x4(V(q * .03f, 1.75f, .02f)) }, new[] { .017f, .015f, .011f }, 8, 3);
                    Vector3 a = L.MultiplyPoint3x4(V(q * .012f, .95f, 0)), e = L.MultiplyPoint3x4(V(q * .62f, .93f, -.05f));
                    b.Tuch("fahne", a, e, L.MultiplyVector(V(q * .015f, .72f, 0)), TORFAHNE, 8, u => .035f * u * Mathf.Sin(u * 7 + w));
                }
            }
            Bogen(T, T.Start + 3, START, o);
            Bogen(T, T.Ziel, ZIEL, o);
            return o;
        }

        /// Bogen aus Rundhölzern mit Banner quer über dem Weg. Die Pfosten stehen auch in Wald.Pfosten (feste Hindernisse)
        static void Bogen(Strecke T, float s, Rect bild, Sammler o)
        {
            var b = o.Bei(s);
            float halb = T.pts[T.Index(s)].breite / 2 + 1.45f;
            var L = Lage(T, s, 0);
            float hoch = 3.7f;
            foreach (int q in new[] { -1, 1 })
            {
                var fuss = T.Ort(s, q * halb, out _);
                var kopf = L.MultiplyPoint3x4(V(q * halb, hoch + .25f, 0));
                b.Schlauch("rinde", new[] { fuss + Vector3.down * .5f, (fuss + kopf) / 2, kopf }, new[] { .125f, .115f, .105f }, 14, 4);
                // Strebe schräg nach außen
                var aussen = T.Ort(s - .2f, q * (halb + .85f), out _);
                b.Schlauch("rinde", new[] { aussen + Vector3.down * .3f, L.MultiplyPoint3x4(V(q * (halb + .05f), 1.9f, 0)) }, new[] { .06f, .05f }, 10, 1);
                b.Schlauch("rinde", new[] { L.MultiplyPoint3x4(V(q * (halb - .05f), hoch - .95f, 0)), L.MultiplyPoint3x4(V(q * (halb - .95f), hoch, 0)) }, new[] { .05f, .05f }, 10, 1);
            }
            foreach (float y in new[] { hoch, hoch - 1.02f })
                b.Schlauch("rinde", new[] { L.MultiplyPoint3x4(V(-halb - .35f, y, .02f)), L.MultiplyPoint3x4(V(0, y - .02f, .02f)), L.MultiplyPoint3x4(V(halb + .35f, y + .02f, .02f)) }, new[] { y == hoch ? .085f : .05f }, 12, 4);
            float br = Mathf.Min(halb - .15f, 3.8f);
            b.Tuch("fahne", L.MultiplyPoint3x4(V(-br, hoch - .95f, -.10f)), L.MultiplyPoint3x4(V(br, hoch - .95f, -.10f)), Vector3.up * .88f, bild, 16, u => .02f * Mathf.Sin(u * 17));
        }

        // ---------- Absperrband ----------
        /// Außen an den Kurven, an Start und Ziel: dünne Holzpflöcke mit rot-weißem Band
        static Sammler Absperrung(Strecke T)
        {
            var o = new Sammler();
            var z = new Zufall(72);
            const float WEIT = 2.6f;
            foreach (int q in new[] { -1, 1 })
            {
                Vector3? vorher = null;
                for (float s = 1; s < T.L - 2; s += WEIT)
                {
                    var p = T.pts[T.Index(s)];
                    bool kurve = Mathf.Abs(p.k) > .022f && p.k * q < 0, fest = s < T.Start + 24 || s > T.Ziel - 34 && s < T.Ziel + 26;
                    if (!kurve && !fest) { vorher = null; continue; }
                    float quer = q * (p.breite / 2 + (kurve ? 2.55f : 2.1f));
                    var fuss = T.Ort(s, quer, out float yaw);
                    if (T.Abstand(fuss.x, fuss.z) < p.breite / 2 + 1.3f) { vorher = null; continue; } // andere Kehre zu nah
                    var kopf = fuss + V(z.Z(-.05f, .05f), z.Z(1.02f, 1.12f), z.Z(-.05f, .05f));
                    var b = o.Bei(s);
                    b.Schlauch("pflock", new[] { fuss + Vector3.down * .2f, kopf }, new[] { .024f, .021f }, 6, 1);
                    var hier = kopf + Vector3.down * .17f;
                    if (vorher is { } v)
                    {
                        float w = z.Z(0, 6);
                        var bild = new Rect(0, BAND.y, .5f, BAND.height);
                        b.Tuch("fahne", v, hier, Vector3.up * .075f, bild, 6, u => .018f * Mathf.Sin(u * 9 + w) * Mathf.Sin(u * Mathf.PI), .07f);
                    }
                    vorher = hier;
                }
            }
            return o;
        }

        // ---------- Wurzeln ----------
        /// Quer über den Weg, wo die Strecke Wurzeln ansagt, dazu Wurzelfinger an den Bäumen neben dem Weg
        static Sammler Wurzeln(Strecke T)
        {
            var o = new Sammler();
            var z = new Zufall(73);
            foreach (var t in T.Teile)
            {
                if (t.art != "wurzeln") continue;
                for (float s = t.s; s < t.ende; s += z.Z(.45f, .95f))
                {
                    float halb = T.pts[T.Index(s)].breite / 2;
                    int seite = z.Ja(.5f) ? 1 : -1;
                    float von = seite * (halb + z.Z(.2f, 1.3f)), bis = -seite * halb * z.Z(-.3f, 1.35f);
                    Strang(o.Bei(s), T, s, von, s + z.Z(-1.2f, 1.6f), bis, z.Z(.026f, .058f), z, z.Ja(.6f) ? 2 : 1);
                }
            }
            foreach (var p in Wald.Von(T).alle)
            {
                if (p.art != Gewaechs.Fichte || p.weit || p.form > 1) continue;
                if (!T.Lage(p.x, p.z, out float s, out float quer)) continue;
                float rand = Mathf.Abs(quer) - T.pts[T.Index(s)].breite / 2;
                if (rand > 4.5f) continue;
                int n = z.I(3, 6);
                float w0 = z.Z(0, 6.28f);
                for (int i = 0; i < n; i++)
                {
                    float w = w0 + i * 6.28f / n + z.Z(-.4f, .4f), lang = z.Z(.7f, 1.7f), dick = .062f * p.groesse;
                    var bahn = new List<Vector3>();
                    for (int k = 0; k <= 5; k++)
                    {
                        float r = .24f * p.groesse + k / 5f * lang, a = w + Mathf.Sin(k * 1.3f + i) * .16f, x = p.x + Mathf.Sin(a) * r, y = p.z + Mathf.Cos(a) * r;
                        bahn.Add(V(x, T.Hoch(x, y) + (k == 0 ? .10f : k == 5 ? -.05f : .012f), y));
                    }
                    o.Bei(s).Schlauch("rinde", bahn.ToArray(), new[] { dick * 1.5f, dick, dick * .8f, dick * .6f, dick * .4f, dick * .2f }, 7, 2);
                }
            }
            return o;
        }

        static void Strang(Bauteil b, Strecke T, float s0, float q0, float s1, float q1, float r, Zufall z, int aeste)
        {
            const int N = 9;
            var bahn = new Vector3[N + 1];
            var dick = new float[N + 1];
            float w = z.Z(0, 6), w2 = z.Z(0, 6);
            for (int i = 0; i <= N; i++)
            {
                float u = i / (float)N;
                float s = Mathf.Lerp(s0, s1, u) + .13f * Mathf.Sin(u * 7 + w), q = Mathf.Lerp(q0, q1, u) + .06f * Mathf.Sin(u * 11 + w2);
                dick[i] = r * (1.15f - .75f * u) * (1 + .12f * Mathf.Sin(u * 23 + w));
                // schaut meist nur zur Hälfte heraus und taucht zwischendurch ab
                bahn[i] = T.Ort(s, q, out _) + Vector3.up * (dick[i] * (.25f + .5f * Mathf.Sin(u * 5 + w2)) - (i == N ? .05f : 0));
            }
            b.Schlauch("rinde", bahn, dick, 8, 3, .8f, Vector3.up);
            if (aeste < 2) return;
            int bei = z.I(3, 6);
            float um = Mathf.Lerp(q0, q1, bei / (float)N);
            Strang(b, T, Mathf.Lerp(s0, s1, bei / (float)N), um, s1 + z.Z(.5f, 1.3f) * (z.Ja(.5f) ? 1 : -1), q1 * z.Z(.6f, 1), r * .6f, z, 1);
        }

        // ---------- Steine ----------
        /// Steinfelder: flache, halb eingegrabene Brocken auf dem Weg; dazu kleine Steine an den Wegrändern
        static Sammler Steine(Strecke T)
        {
            var o = new Sammler();
            var z = new Zufall(74);
            foreach (var t in T.Teile)
            {
                if (t.art != "steinfeld") continue;
                for (float s = t.s; s < t.ende; s += .16f)
                {
                    float halb = T.pts[T.Index(s)].breite / 2, r = z.Z(.09f, .30f);
                    float quer = z.Z(-halb, halb) * 1.15f;
                    Stein(o.Bei(s), T, s, quer, r, z.Z(.025f, .065f), z);
                }
            }
            for (float s = 2; s < T.L - 2; s += .55f)
            {
                float halb = T.pts[T.Index(s)].breite / 2;
                if (T.Bei(s) is { art: "northshore" }) continue;
                int q = z.Ja(.5f) ? 1 : -1;
                float r = .03f + .11f * Mathf.Pow(z.Z(), 3);
                Stein(o.Bei(s), T, s, q * (halb + z.Z(-.35f, .75f)), r, r * .55f, z);
            }
            return o;
        }

        // ---------- Zapfen und Zweige ----------
        /// Liegt nur am Rand, die Fahrlinie bleibt frei. Billige kleine Netze, die nach 45 m wegfallen
        static Sammler Kleinkram(Strecke T)
        {
            var o = new Sammler(FalllinieBoden.KLEIN, 45);
            var z = new Zufall(75);
            for (float s = 2; s < T.L - 2; s += .7f)
            {
                if (T.Bei(s, 1, 1) is { art: "northshore" }) continue;
                float halb = T.pts[T.Index(s)].breite / 2, quer = (z.Ja(.5f) ? 1 : -1) * (halb + z.Z(-.45f, 1.7f));
                var p = T.Ort(s, quer, out _);
                if (z.Ja(.62f))
                {   // Fichtenzapfen, 8 bis 13 cm lang, liegt auf der Seite
                    float lang = z.Z(.040f, .065f), dick = lang * z.Z(.28f, .36f);
                    o.Bei(s).Kugel("zapfen", p + Vector3.up * dick * .7f, V(dick, lang, dick), Quaternion.Euler(z.Z(78, 102), z.Z(0, 360), 0), 6);
                    continue;
                }
                float w = z.Z(0, 6.28f), l = z.Z(.12f, .42f), r = z.Z(.004f, .011f), krumm = z.Z(-.06f, .06f);
                Vector3 Auf(float t, float seite)
                {
                    float x = p.x + Mathf.Sin(w) * l * t + Mathf.Cos(w) * seite, y = p.z + Mathf.Cos(w) * l * t - Mathf.Sin(w) * seite;
                    return V(x, T.Hoch(x, y) + r * .7f, y);
                }
                o.Bei(s).Schlauch("rinde", new[] { Auf(-1, 0), Auf(0, krumm), Auf(1, 0) }, new[] { r, r * .85f, r * .45f }, 5, 2);
            }
            return o;
        }

        /// ragt = Meter, die der Stein aus dem Boden schaut
        static void Stein(Bauteil b, Strecke T, float s, float quer, float r, float ragt, Zufall z)
        {
            var p = T.Ort(s, quer, out _);
            float flach = z.Z(.45f, .75f), saat = z.Z(0, 40);
            int seg = r > .1f ? 9 : 6;
            b.Brocken("fels", p + Vector3.up * (ragt - r * flach), new Vector3(r * z.Z(.8f, 1.25f), r * flach, r), Quaternion.Euler(z.Z(-10, 10), z.Z(0, 360), z.Z(-10, 10)), seg, saat);
        }
    }
}
