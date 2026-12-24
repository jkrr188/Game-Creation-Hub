using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Rallye
{
    /// Streckenrand: Leitplanken, Mauern und Schneewände genau dort, wo das Fahrwerk anstößt (Strecke.Planken), dazu Leitpfosten,
    /// Kurventafeln, Start- und Zielbogen, Absperrband, Zuschauer und auf Asphalt die Randlinien.
    public static partial class RallyeBild
    {
        // Ausschnitte in Texturen/schilder.png (1024²): x, y von unten, Breite, Höhe
        static readonly Rect PFEIL_R = Teil(0, 0, 256, 256), PFEIL_L = Teil(256, 0, 256, 256), GOLD = Teil(512, 0, 256, 256), BAND = Teil(768, 0, 256, 256);
        static readonly Rect START = Teil(0, 256, 1024, 128), ZIEL = Teil(0, 384, 1024, 128);
        static Rect Teil(int x, int y, int b, int h)
        {
            const float R = 1.5f; // etwas nach innen, damit kein Nachbar durchscheint
            return new Rect((x + R) / 1024, (1024 - y - h + R) / 1024, (b - 2 * R) / 1024, (h - 2 * R) / 1024);
        }

        static void Rand(Transform e, Strecke T, int v)
        {
            var bild = Stoffe.Tex(ORDNER + "/Texturen/schilder.png", klemmen: true);
            Stoffe.Lit("rallye_schilder", new Stoffe.Satz { farbe = bild }, 1, Color.white, 0, .5f, 1, x => x.SetFloat("_Metallic", 0));
            // Stoff und Band sieht man von beiden Seiten; die Rückseite bekommt gespiegelte Normalen
            Stoffe.Lit("rallye_stoffbahn", new Stoffe.Satz { farbe = bild }, 1, Color.white, 0, .25f, 1, x =>
            {
                x.SetFloat("_Metallic", 0);
                x.SetFloat("_DoubleSidedEnable", 1);
                x.SetFloat("_DoubleSidedNormalMode", 0);
            });
            Stoffe.Glatt("rallye_weiss", "#e9e9e4", .45f);
            Stoffe.Glatt("rallye_schwarz", "#17181a", .4f);
            Stoffe.Glatt("rallye_rot", "#c5251a", .45f);
            Stoffe.Glatt("rallye_holz", "#6d5a45", .2f);
            Stoffe.Glatt("rallye_zink", "#a4a9ad", .55f, .85f);
            Stoffe.Glatt("rallye_reflex", "#ff9a3c", .9f);
            Stoffe.Glatt("rallye_linie", "#dcdcd6", .35f);
            Stoffe.Lit("rallye_mauer", Stoffe.Bib("aussen", "steinmauer"), 2.2f, v == 1 ? new Color(1, .98f, .92f) : new Color(.62f, .62f, .58f), 0, .6f, 1.4f);
            if (v == 2) Stoffe.Lit("rallye_schneewand", Schnee, 2.8f, new Color(1.08f, 1.10f, 1.15f), 0, .45f, 1.1f);

            var o = new GameObject("Streckenrand").transform;
            o.SetParent(e, false);
            int nr = 0;
            foreach (var p in T.Planken) Schutz(o, T, p, v, nr++);
            Pfosten(o, T, v);
            Tafeln(o, T);
            Bogen(o, T, T.Start, START);
            Bogen(o, T, T.Ziel, ZIEL);
            if (v == 1) Linien(o, T);
            Leute(o, T);
        }

        static void Fertig(Transform e, Netz n, string name)
        {
            if (n.Ecken == 0) return;
            var m = Lege(n.AlsMesh(name, out var stoffe));
            Ding(name, e, m, stoffe.Select(Stoffe.Hol).ToArray());
        }

        /// Punkt am Straßenrand mit Querlage; hoch = über dem Gelände
        static Vector3 Neben(Strecke T, float s, float quer, float hoch = 0)
        {
            var p = T.Bei(s);
            float x = p.x + Mathf.Cos(p.yaw) * quer, z = p.z - Mathf.Sin(p.yaw) * quer;
            return new Vector3(x, T.Hoch(x, z) + hoch, z);
        }
        static Vector3 Quer(Strecke T, float s) { float y = T.Bei(s).yaw; return new Vector3(Mathf.Cos(y), 0, -Mathf.Sin(y)); }

        // ---------- Leitplanke, Mauer, Schneewand ----------
        static void Schutz(Transform e, Strecke T, Planke p, int v, int nr)
        {
            for (float s = p.von; s < p.bis - .5f; s += 60)
            {
                float bis = Mathf.Min(s + 60, p.bis);
                var n = new Netz();
                if (v == 2) Wall(n, T, p, s, bis, "rallye_schneewand", 1.25f, .95f, .22f);
                else if (v == 0 || nr % 3 == 2) Wall(n, T, p, s, bis, "rallye_mauer", .72f, .46f, .05f);
                else Leitplanke(n, T, p, s, bis);
                Fertig(e, n, $"Schutz {nr} · {s:0}");
            }
        }

        /// Längs gezogener Querschnitt mit unruhiger Oberfläche. Die Innenseite liegt genau auf Strecke.PlankeQuer
        static void Wall(Netz n, Strecke T, Planke p, float von, float bis, string stoff, float hoch, float dick, float rau)
        {
            // Querschnitt: Abstand von der Straße weg, Höhe
            var q = new Vector2[] { new(0, -.4f), new(0, hoch * .35f), new(.03f, hoch * .72f), new(dick * .18f, hoch * .96f), new(dick * .5f, hoch), new(dick * .85f,
                hoch * .94f), new(dick, hoch * .55f), new(dick * 1.1f, -.6f) };
            int zahl = Mathf.Max(1, Mathf.CeilToInt((bis - von) / .8f)), start = n.Ecken;
            var ecken = new Vector3[(zahl + 1) * q.Length];
            for (int i = 0; i <= zahl; i++)
            {
                float s = Mathf.Lerp(von, bis, i / (float)zahl), innen = Strecke.PlankeQuer(T.Bei(s));
                float ende = Mathf.Clamp01(Mathf.Min(s - p.von, p.bis - s) / 3 + .25f); // läuft an den Enden flach aus
                var fuss = Neben(T, s, p.seite * innen);
                var aus = Quer(T, s) * p.seite;
                for (int j = 0; j < q.Length; j++)
                {
                    float r = (Strecke.Rausch(s * 1.3f, j * 1.7f + p.von, 81) - .5f) * 2 * rau;
                    float h = q[j].y > 0 ? q[j].y * ende + r * (j > 1 ? .6f : .2f) + (Strecke.Rausch(s * .19f, p.von, 82) - .5f) * rau * 1.6f : q[j].y;
                    ecken[i * q.Length + j] = fuss + aus * (q[j].x + Mathf.Max(0, r) * .5f) + Vector3.up * h;
                }
            }
            float lang = 0;
            for (int i = 0; i <= zahl; i++)
            {
                float s = Mathf.Lerp(von, bis, i / (float)zahl);
                lang = 0;
                for (int j = 0; j < q.Length; j++)
                {
                    int k = i * q.Length + j;
                    if (j > 0) lang += (q[j] - q[j - 1]).magnitude;
                    Vector3 a = ecken[Mathf.Min(i + 1, zahl) * q.Length + j] - ecken[Mathf.Max(i - 1, 0) * q.Length + j];
                    Vector3 b = ecken[i * q.Length + Mathf.Min(j + 1, q.Length - 1)] - ecken[i * q.Length + Mathf.Max(j - 1, 0)];
                    n.Ecke(ecken[k], Vector3.Cross(a, b).normalized * p.seite, new Vector2(s, lang));
                }
            }
            for (int i = 0; i < zahl; i++) for (int j = 0; j < q.Length - 1; j++)
            {
                int a = start + i * q.Length + j, b = a + q.Length;
                if (p.seite > 0) { n.Dreieck(stoff, a, b, a + 1); n.Dreieck(stoff, a + 1, b, b + 1); }
                else { n.Dreieck(stoff, a, a + 1, b); n.Dreieck(stoff, a + 1, b + 1, b); }
            }
        }

        /// Verzinkte Leitplanke mit W-Profil auf Stahlpfosten
        static void Leitplanke(Netz n, Strecke T, Planke p, float von, float bis)
        {
            var q = new Vector2[] { new(.05f, .42f), new(0, .47f), new(0, .53f), new(.06f, .575f), new(0, .62f), new(0, .68f), new(.05f, .73f) };
            int zahl = Mathf.Max(1, Mathf.CeilToInt((bis - von) / 2));
            for (int i = 0; i < zahl; i++)
            {
                float s0 = Mathf.Lerp(von, bis, i / (float)zahl), s1 = Mathf.Lerp(von, bis, (i + 1f) / zahl);
                Vector3 A(float s, Vector2 w) => Neben(T, s, p.seite * Strecke.PlankeQuer(T.Bei(s))) + Quer(T, s) * p.seite * w.x + Vector3.up * w.y;
                var zur = -Quer(T, s0) * p.seite;
                for (int j = 0; j < q.Length - 1; j++)
                {
                    float dh = q[j + 1].y - q[j].y, dt = q[j + 1].x - q[j].x;
                    var nn = (zur * dh + Vector3.up * dt).normalized;
                    Vector3 a = A(s0, q[j]), b = A(s0, q[j + 1]), c = A(s1, q[j + 1]), d = A(s1, q[j]);
                    n.Flaeche("rallye_zink", a, b, c, d, nn);
                    var tiefer = -zur * .006f;
                    n.Flaeche("rallye_zink", a + tiefer, b + tiefer, c + tiefer, d + tiefer, -nn);
                }
                var fuss = Neben(T, s0, p.seite * (Strecke.PlankeQuer(T.Bei(s0)) + .12f));
                n.Push(fuss, T.Bei(s0).yaw * Mathf.Rad2Deg);
                n.Kasten("rallye_zink", new Vector3(0, .15f, 0), new Vector3(.10f, 1.1f, .06f), .008f);
                if (i % 6 == 0) n.Kasten("rallye_reflex", new Vector3(-p.seite * .135f, .575f, 0), new Vector3(.03f, .05f, .09f), .006f);
                n.Pop();
            }
        }

        // ---------- Leitpfosten ----------
        static void Pfosten(Transform e, Strecke T, int v)
        {
            var n = new Netz();
            if (v == 2)
            {   // Schneestangen: hoch, rot und schwarz geringelt
                n.Rohr("rallye_rot", new Vector3(0, -.4f, 0), new Vector3(0, 1.25f, 0), .026f, .024f, 8);
                n.Rohr("rallye_schwarz", new Vector3(0, 1.25f, 0), new Vector3(0, 1.55f, 0), .024f, .023f, 8);
                n.Rohr("rallye_rot", new Vector3(0, 1.55f, 0), new Vector3(0, 2.0f, 0), .023f, .021f, 8, true);
            }
            else
            {
                n.Kasten("rallye_weiss", new Vector3(0, .33f, 0), new Vector3(.12f, 1.0f, .07f), .02f);
                n.Kasten("rallye_schwarz", new Vector3(0, .70f, 0), new Vector3(.124f, .20f, .074f), .02f);
                n.Kasten("rallye_reflex", new Vector3(0, .70f, 0), new Vector3(.05f, .12f, .084f), .006f);
                n.Kasten("rallye_weiss", new Vector3(0, .855f, 0), new Vector3(.12f, .11f, .07f), .02f);
            }
            var m = Lege(n.AlsMesh("Leitpfosten", out var stoffe));
            var vorlage = Einfach("Leitpfosten", m, true, stoffe.Select(Stoffe.Hol).ToArray());
            var o = new GameObject("Leitpfosten").transform;
            o.SetParent(e, false);
            float schritt = v == 2 ? 16 : 25;
            int zahl = 0;
            for (float s = 8; s < T.L - 5; s += schritt) foreach (int seite in new[] { -1, 1 })
            {
                if (T.Planken.Any(p => p.seite == seite && s > p.von - 1 && s < p.bis + 1)) continue;
                var ort = Neben(T, s, seite * (T.Bei(s).breite / 2 + (v == 2 ? 1.5f : 1.15f)));
                if (T.Abstand(ort.x, ort.z) < T.Bei(s).breite / 2 + .8f) continue; // in Kehren nicht auf die andere Fahrbahn
                var g = (GameObject)PrefabUtility.InstantiatePrefab(vorlage, o);
                float schief = (Bewuchs.Zahl(zahl, seite, 61) - .5f) * 7;
                g.transform.SetPositionAndRotation(ort, Quaternion.Euler(schief, T.Bei(s).yaw * Mathf.Rad2Deg, schief * .6f));
                zahl++;
            }
        }

        // ---------- Kurventafeln ----------
        /// Außen an jeder engen Kurve stehen Pfeiltafeln, quer zur Anfahrt
        static void Tafeln(Transform e, Strecke T)
        {
            var n = new Netz();
            foreach (var k in T.Kurven.Where(k => k.grad <= 3))
            {
                int zahl = k.kehre ? 4 : k.grad <= 2 ? 3 : 2;
                for (int i = 0; i < zahl; i++)
                {
                    float s = k.s + k.laenge * (.30f + .5f * i / Mathf.Max(1, zahl - 1));
                    if (s > T.L - 5) continue;
                    var p = T.Bei(s);
                    var ort = Neben(T, s, -k.richtung * (p.breite / 2 + 3.4f));
                    if (T.Abstand(ort.x, ort.z) < p.breite / 2 + 2.6f) continue;
                    var kommt = Neben(T, Mathf.Max(0, s - 26), 0);
                    float yaw = Mathf.Atan2(ort.x - kommt.x, ort.z - kommt.z) * Mathf.Rad2Deg;
                    n.Push(ort, yaw);
                    n.Rohr("rallye_zink", new Vector3(0, -.3f, .03f), new Vector3(0, 1.62f, .03f), .024f, ecken: 8, kappen: true);
                    Schild(n, new Vector3(0, 1.32f, 0), .62f, .62f, k.richtung > 0 ? PFEIL_R : PFEIL_L);
                    n.Pop();
                }
            }
            Fertig(e, n, "Kurventafeln");
        }

        /// Blechtafel: vorn (Blick nach +Z) das Bild, hinten blankes Blech
        static void Schild(Netz n, Vector3 mitte, float b, float h, Rect bild)
        {
            Vector3 x = Vector3.right * b / 2, y = Vector3.up * h / 2, d = Vector3.forward * .012f;
            n.Flaeche("rallye_schilder", mitte - x - y, mitte - x + y, mitte + x + y, mitte + x - y, Vector3.back, bild);
            n.Flaeche("rallye_zink", mitte - x - y + d, mitte - x + y + d, mitte + x + y + d, mitte + x - y + d, Vector3.forward);
        }

        // ---------- Start und Ziel ----------
        static void Bogen(Transform e, Strecke T, float s, Rect schrift)
        {
            var p = T.Bei(s);
            var n = new Netz();
            float weit = p.breite / 2 + 1.7f, hoch = 4.4f;
            n.Push(new Vector3(p.x, p.y, p.z), p.yaw * Mathf.Rad2Deg);
            foreach (int seite in new[] { -1, 1 })
            {   // Gitterturm aus vier Rohren mit Schrägen
                for (int i = 0; i < 4; i++)
                {
                    Vector3 E(int k, float y) => new(seite * weit + ((k & 1) == 0 ? -.15f : .15f), y, (k & 2) == 0 ? -.15f : .15f);
                    n.Rohr("rallye_zink", E(i, -.8f), E(i, hoch + 1), .024f, ecken: 6);
                    int nach = new[] { 1, 3, 0, 2 }[i];
                    for (float y = 0; y < hoch + .8f; y += .5f) n.Rohr("rallye_zink", E(i, y), E(nach, y + .5f), .012f, ecken: 5);
                }
                n.Kasten("rallye_schwarz", new Vector3(seite * weit, .12f, 0), new Vector3(.8f, .35f, .8f), .03f);
                // Werbefahne am Turm
                n.Flaeche("rallye_stoffbahn", new(seite * weit - .36f, 1.0f, -.19f), new(seite * weit - .36f, 1.72f, -.19f), new(seite * weit + .36f, 1.72f, -.19f),
                    new(seite * weit + .36f, 1.0f, -.19f), Vector3.back, GOLD);
            }
            float u = hoch - .1f, o = hoch + .95f;
            foreach (int seite in new[] { -1, 1 })
            {   // Banner von beiden Seiten lesbar
                float x = weit * -seite, z = .17f * seite;
                n.Flaeche("rallye_schilder", new(x * -1, u, z), new(x * -1, o, z), new(x, o, z), new(x, u, z), Vector3.forward * seite, seite < 0 ? schrift : schrift);
            }
            n.Rohr("rallye_zink", new Vector3(-weit, o, 0), new Vector3(weit, o, 0), .035f, ecken: 8);
            n.Rohr("rallye_zink", new Vector3(-weit, u, 0), new Vector3(weit, u, 0), .035f, ecken: 8);
            n.Pop();
            Fertig(e, n, schrift == START ? "Startbogen" : "Zielbogen");
        }

        // ---------- Randlinien auf Asphalt ----------
        static void Linien(Transform e, Strecke T)
        {
            for (int s0 = 0; s0 < T.L - 2; s0 += 200)
            {
                var n = new Netz();
                foreach (int seite in new[] { -1, 1 })
                {
                    int vorher = -1;
                    for (int s = s0; s <= Mathf.Min(s0 + 200, (int)T.L - 1); s++)
                    {
                        float mitte = seite * (T.Bei(s).breite / 2 - .22f);
                        // Abgefahrene Stellen: Die Linie wird schmaler oder fehlt ganz
                        float da = Strecke.Rausch(s * .13f, seite * 7, 91), halb = .06f * Mathf.Clamp01((da - .16f) * 5);
                        int i = n.Ecke(Neben(T, s, mitte - halb, Landschaft.HUB + .008f), Vector3.up);
                        n.Ecke(Neben(T, s, mitte + halb, Landschaft.HUB + .008f), Vector3.up);
                        if (vorher >= 0) { n.Dreieck("rallye_linie", vorher, i, vorher + 1); n.Dreieck("rallye_linie", vorher + 1, i, i + 1); }
                        vorher = i;
                    }
                }
                Fertig(e, n, "Randlinie " + s0);
            }
        }

        // ---------- Absperrband und Zuschauer ----------
        /// Kleine Gruppen am Start, am Ziel, an den engsten Kurven und hinter der größten Kuppe, immer hinter rot-weißem Band
        static void Leute(Transform e, Strecke T)
        {
            var z = new Zufall(1700 + T.variante);
            var orte = new List<(float s, int seite, int zahl)> { (T.Start - 4, 1, 7), (T.Ziel + 8, -1, 8) };
            foreach (var k in T.Kurven.Where(k => k.s > 200 && k.s < T.Ziel - 150).OrderBy(k => k.radius).Take(4)) orte.Add((k.s + k.laenge * .5f, k.richtung, 6));
            if (T.Kuppen.Count > 0) { var k = T.Kuppen.OrderByDescending(x => x.h).First(); orte.Add((k.s + 18, 1, 6)); }

            var leute = new List<Zuschauer.Person>();
            var n = new Netz();
            foreach (var (mitte, wunsch, zahl) in orte)
            {
                // Seite ohne Felswand und Planke suchen: Der Boden soll neben der Straße halbwegs eben sein
                float s = Mathf.Clamp(mitte, 5, T.L - 6), rand = T.Bei(s).breite / 2 + 6;
                float Steil(int q) => Mathf.Abs(Neben(T, s, q * (rand + 1)).y - T.Bei(s).y) + (T.Planken.Any(p => p.seite == q && s > p.von - 6 && s < p.bis + 6) ? 2 : 0);
                int seite = Steil(wunsch) <= Steil(-wunsch) + .6f ? wunsch : -wunsch;
                if (Steil(seite) > 3.2f) continue;
                float halb = zahl * .75f;
                var alt = Vector3.zero;
                int teile = Mathf.CeilToInt(halb * 2 / 2.4f);
                for (int i = 0; i <= teile; i++)
                {
                    float w = Mathf.Clamp(s - halb + i * 2 * halb / teile, 1, T.L - 2);
                    var fuss = Neben(T, w, seite * rand);
                    n.Rohr("rallye_holz", fuss - Vector3.up * .3f, fuss + Vector3.up * 1.12f, .028f, .022f, 7, true);
                    var oben = fuss + Vector3.up * 1.0f;
                    if (i > 0) Bandstueck(n, alt, oben);
                    alt = oben;
                }
                int letzter = -1;
                for (int i = 0; i < zahl; i++)
                {
                    float w = s - halb + (i + .5f + z.Z(-.3f, .3f)) * 2 * halb / zahl;
                    w = Mathf.Clamp(w, 1, T.L - 2);
                    var ort = Neben(T, w, seite * (rand + .55f + z.Z(0, i % 3 == 2 ? 1.5f : .35f)));
                    if (T.Abstand(ort.x, ort.z) < T.Bei(w).breite / 2 + 5) continue;
                    if (T.Hindernisse.Any(h => (h.x - ort.x) * (h.x - ort.x) + (h.z - ort.z) * (h.z - ort.z) < 1.6f)) continue;
                    var zur = Neben(T, w, 0) - ort;
                    int wer;
                    do wer = z.I(0, 8); while (wer == letzter);
                    letzter = wer;
                    var haltung = (Zuschauer.Haltung)z.I(0, 6);
                    if (haltung == Zuschauer.Haltung.Gelaender) haltung = Zuschauer.Haltung.Haengend; // hinter Band lehnt sich keiner an
                    leute.Add(new Zuschauer.Person { ort = ort, yaw = Mathf.Atan2(zur.x, zur.z) + z.Z(-.25f, .25f), groesse = z.Z(.94f, 1.05f), koerper = wer, haltung = haltung });
                }
            }
            Fertig(e, n, "Absperrband");
            if (leute.Count == 0) return;

            string pfad = $"{Aus}/Texturen/zuschauer.png";
            if (!File.Exists(pfad))
            {
                var c = MotocrossZuschauer.Bild();
                int g = Mathf.RoundToInt(Mathf.Sqrt(c.Length));
                Schreibe(pfad, c, g, g, false);
            }
            var o = new GameObject("Zuschauer").AddComponent<Zuschauer>();
            o.transform.SetParent(e, false);
            o.stoff = Stoffe.Lit("zuschauer", new Stoffe.Satz { farbe = Stoffe.Tex(pfad, klemmen: true, strom: false) }, 1, Color.white, 0, .22f, 1, x => x.SetFloat("_Metallic", 0));
            o.koerper = MotocrossZuschauer.Koerper(Lege);
            o.leute = leute.ToArray();
            Debug.Log($"RALLYE Zuschauer: {leute.Count}");
        }

        /// Band hängt leicht durch; das Bild hat vier Streifenpaare je Ausschnitt
        static void Bandstueck(Netz n, Vector3 a, Vector3 b)
        {
            const int T = 4;
            var seit = Vector3.Cross(Vector3.up, (b - a).normalized);
            for (int i = 0; i < T; i++)
            {
                float u0 = i / (float)T, u1 = (i + 1f) / T;
                Vector3 P(float u) => Vector3.Lerp(a, b, u) + Vector3.down * (.12f * 4 * u * (1 - u));
                var h = Vector3.up * .035f;
                var r = new Rect(BAND.x + BAND.width * u0, BAND.y + BAND.height * .3f, BAND.width / T, BAND.height * .1f);
                n.Flaeche("rallye_stoffbahn", P(u0) - h, P(u0) + h, P(u1) + h, P(u1) - h, seit, r);
            }
        }
    }
}
