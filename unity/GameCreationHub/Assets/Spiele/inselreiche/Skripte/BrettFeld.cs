using System.Collections.Generic;
using Spiele.Inselreiche.Regeln;
using UnityEngine;

namespace Spiele.Inselreiche
{
    /// <summary>Ein Feld der Insel mit allem, was darauf steht, und seinem sichtbaren Stand.</summary>
    public sealed class BrettFeld
    {
        sealed class Pflanze
        {
            public Transform t; public Vector2 p; public float phase, ist, tempo, warte, gier; public bool halm, mitte, soll; public Renderer[] bilder; public Material[][] echt;
        }

        public sealed class Figur
        {
            public Transform t; public Vector3 soll; public float gier, phase; /// <summary>Eine Bewegung hat die Figur in der Hand.</summary>
            public bool gefuehrt;
        }

        public readonly Feld feld; public readonly Vector3 mitte;
        public readonly Transform wurzel, natur, aufbau;
        public readonly List<Figur> ritter = new List<Figur>();
        public readonly Mesh netz; public readonly MeshRenderer boden;
        readonly BrettLand land; readonly BrettStoffe st; readonly Material[] echtBoden, brandBoden;
        readonly List<Pflanze> pflanzen = new List<Pflanze>();
        readonly System.Random zufall;
        GameObject glut; Transform fluegel;
        string grenzKennung = "";

        // Sichtbarer Stand
        public int besitzer = -1, wunder, haeuser = 3, verbrannt; public Bauwerk bau; public bool hafen;
        public GameObject dorf, burg, hafenbau, wunderbau, fahne;
        public Transform tuch, tuchBurg;
        /// <summary>Höhe über der Ruhelage (Zeiger, Auftritt).</summary>
        public float hebung;

        float R(float a, float b) => a + (b - a) * (float)zufall.NextDouble();
        /// <summary>Blickrichtung zum eigenen Team: Team 0 sitzt im Süden.</summary>
        float Vorn => besitzer == 1 || (besitzer < 0 && feld.Z > 0.1f) ? Mathf.PI * 0.5f : -Mathf.PI * 0.5f;

        public BrettFeld(Feld f, BrettLand land, BrettStoffe st, Transform eltern)
        {
            feld = f; this.land = land; this.st = st; zufall = new System.Random(f.nummer * 131 + 7);
            mitte = new Vector3(f.X, 0f, f.Z);
            wurzel = new GameObject("Feld " + f.nummer + " " + f.land).transform;
            wurzel.SetParent(eltern, false); wurzel.localPosition = mitte;
            natur = new GameObject("Natur").transform; natur.SetParent(wurzel, false);
            aufbau = new GameObject("Aufbau").transform; aufbau.SetParent(wurzel, false);
            netz = st.Merke(land.Feldnetz(f).Mache("Brett Feld " + f.nummer));
            Katalog k = st.Katalog;
            Material sand = st.Wegsand, asche = st.Erstes(k.asche, k.fels);
            switch (f.land)
            {
                case Landschaft.Wald: echtBoden = new[] { st.Erstes(k.waldboden, k.wiese), st.Erstes(k.wiese, k.waldboden), sand }; break;
                case Landschaft.Korn: echtBoden = new[] { st.Boden("Kornboden", st.Erstes(k.acker), new Color(0.90f, 0.71f, 0.34f), new Color(0.72f, 0.51f, 0.22f), 0.7f), st.Boden("Stroh", st.Erstes(k.acker), new Color(0.95f, 0.82f, 0.50f), new Color(0.80f, 0.64f, 0.34f), 0.4f), sand }; break;
                case Landschaft.Fels: echtBoden = new[] { st.Boden("Heller Fels", st.Erstes(k.fels), new Color(0.80f, 0.80f, 0.82f), new Color(0.50f, 0.50f, 0.53f), 1.1f), st.Erstes(k.wiese), sand, st.Boden("Schnee", st.Erstes(k.strand), new Color(1f, 1f, 1f), new Color(0.90f, 0.94f, 1f), 0.25f, 0.35f) }; break;
                case Landschaft.Gold: echtBoden = new[] { st.Boden("Goldfels", st.Erstes(k.fels), new Color(0.72f, 0.50f, 0.24f), new Color(0.42f, 0.27f, 0.13f), 1.1f), st.Boden("Goldgrund", st.Erstes(k.goldboden, k.acker), new Color(0.94f, 0.61f, 0.15f), new Color(0.62f, 0.36f, 0.10f), 0.8f, 0.42f, 0.12f), sand }; break;
                default: echtBoden = new[] { asche, st.Erstes(k.fels), sand }; break;
            }
            brandBoden = new[] { asche, asche, sand, asche };
            boden = BrettStoffe.Teil("Boden", wurzel, netz, f.land == Landschaft.Fels || f.land == Landschaft.Gold || f.land == Landschaft.Drache, echtBoden);
            Bepflanze();
        }

        /// <summary>Punkt auf dem Gelände, relativ zur Feldmitte.</summary>
        public Vector3 Auf(float x, float z, float ueber = 0f) => new Vector3(x, land.Hoehe(x + feld.X, z + feld.Z) + ueber, z);
        Vector3 Auf(float winkel, float r, float ueber, bool _) => Auf(Mathf.Cos(winkel) * r, Mathf.Sin(winkel) * r, ueber);
        public Vector3 Welt(Vector3 lokal) => wurzel.TransformPoint(lokal);

        // ---------- Natur ----------

        void Bepflanze()
        {
            Katalog k = st.Katalog; int nr = feld.nummer;
            switch (feld.land)
            {
                case Landschaft.Wald:
                {
                    int ziel = 34, n = 0; var da = new List<Vector2>();
                    bool laub = nr % 3 == 1;
                    for (int v = 0; v < 900 && n < ziel; v++)
                    {
                        Vector2 p = Streu(0.13f); bool nah = false;
                        foreach (Vector2 q in da) nah |= (q - p).sqrMagnitude < 0.0155f;
                        if (nah) continue;
                        da.Add(p); n++;
                        bool l = zufall.NextDouble() < (laub ? 0.7 : 0.22);
                        GameObject vor = BrettStoffe.Waehle(l ? k.laubbaeume : k.nadelbaeume, zufall.Next(0, 99));
                        if (vor == null) vor = BrettStoffe.Waehle(l ? k.nadelbaeume : k.laubbaeume, zufall.Next(0, 99));
                        Pflanz(st.Stelle(l ? "Laubbaum" : "Nadelbaum", vor, l ? (System.Func<BrettNetz>)BrettFormen.Laubbaum : BrettFormen.Nadelbaum, natur, Auf(p.x, p.y, -0.008f), R(0f, 360f), Mass.Baum * R(0.68f, 1.08f), 0.34f, -1, true, true), p, false);
                    }
                    Buesche(5, 0.42f); Steine(2, 0.05f, 0.09f);
                    break;
                }
                case Landschaft.Korn:
                {
                    float w = BrettLand.Furche(feld); GameObject vor = k.getreide;
                    float teil = 0.24f, mal = 1f, rand = 0.19f;
                    if (vor != null) { Vector3 g = st.Groesse(vor); mal = Mathf.Clamp(0.15f / Mathf.Max(0.01f, g.y), 0.05f, 20f); teil = Mathf.Clamp(Mathf.Max(g.x, g.z) * mal * 0.58f, 0.2f, 0.34f); rand = 0.1f + Mathf.Max(g.x, g.z) * mal * 0.36f; }
                    var gold = new[] { st.Farbstoff(new Color(1f, 0.84f, 0.30f), 0.28f, 0f), st.Farbstoff(new Color(1f, 0.77f, 0.20f), 0.28f, 0f), st.Farbstoff(new Color(1f, 0.90f, 0.46f), 0.28f, 0f) };
                    int n = Mathf.CeilToInt(0.9f / teil); Vector2 a = new Vector2(Mathf.Cos(w), Mathf.Sin(w)), b = new Vector2(-a.y, a.x);
                    for (int j = -n; j <= n; j++)
                        for (int i = -n; i <= n; i++)
                        {
                            Vector2 p = a * ((i + (j & 1) * 0.5f) * teil) + b * (j * teil);
                            if (Innen(p) < rand) continue;
                            int art = zufall.Next(0, 3);
                            var o = st.Stelle("Halme " + art, vor, () => BrettFormen.Halme(art), natur, Auf(p.x, p.y, -0.006f), -w * Mathf.Rad2Deg + (vor != null && zufall.Next(0, 2) == 0 ? 180f : 0f), vor != null ? 0.15f * R(0.92f, 1.1f) : 0f, 0f, -1, false, true);
                            BrettStoffe.Ueberzieh(o, gold[zufall.Next(0, 3)]);
                            Pflanz(o, p, true);
                        }
                    if (nr % 2 == 0 || feld.heimat)
                    {
                        float s = feld.Z > 0f ? 1f : -1f, x = nr % 4 < 2 ? 0.56f : -0.56f; muehle = new Vector2(x, s * -0.1f);
                        GameObject m = st.Stelle("Muehle", k.muehle, BrettFormen.Muehle, natur, Auf(x, s * -0.1f), s > 0f ? 0f : 180f, 0.52f, 0.5f, -1);
                        fluegel = Suche(m.transform, "fluegel", "flügel", "fluegel", "rotor", "wing", "blade", "rad");
                        if (fluegel == null && k.muehle == null)
                        {
                            GameObject kreuz = st.Stelle("Fluegel", null, BrettFormen.Fluegel, m.transform, new Vector3(0f, 0.40f, 0.135f), 0f, 0f, 0f, -1);
                            fluegel = kreuz.transform;
                        }
                        foreach (Pflanze h in pflanzen) if ((h.p - new Vector2(x, s * -0.1f)).magnitude < 0.2f) h.phase = -1f;
                        pflanzen.RemoveAll(h => { if (h.phase >= 0f) return false; Object.Destroy(h.t.gameObject); return true; });
                    }
                    break;
                }
                case Landschaft.Fels:
                    Pflanz(st.Stelle("Berg", BrettStoffe.Waehle(k.berge, nr), () => BrettFormen.Felsen(2), natur, Auf(0f, 0f, -0.03f), R(0f, 360f), k.berge != null && k.berge.Length > 0 ? 0.95f : 0.34f, 0.80f, -1, true, true), Vector2.zero, false);
                    Steine(9, 0.05f, 0.13f); Buesche(5, 0.4f);
                    for (int i = 0; i < 5; i++) { float w = R(0f, 6.28f); var p = new Vector2(Mathf.Cos(w), Mathf.Sin(w)) * R(0.45f, 0.66f); if (land.Hoehe(p.x + feld.X, p.y + feld.Z) < Mass.Land + 0.09f) Pflanz(st.Stelle("Nadelbaum", BrettStoffe.Waehle(k.nadelbaeume, i), BrettFormen.Nadelbaum, natur, Auf(p.x, p.y, -0.008f), R(0f, 360f), R(0.2f, 0.32f), 0.25f, -1, true, true), p, false); }
                    break;
                case Landschaft.Gold:
                    st.Stelle("Mine", k.mine, BrettFormen.Mine, natur, Auf(0.55f, -0.34f), 172f, 0.34f, 0.34f, -1);
                    st.Stelle("Mine", k.mine, BrettFormen.Mine, natur, Auf(-0.55f, 0.34f), -8f, 0.34f, 0.34f, -1);
                    Klumpen(Vector2.zero, 0.21f, true); Klumpen(new Vector2(0.30f, 0.52f), 0.085f, true); Klumpen(new Vector2(-0.30f, -0.52f), 0.085f, true); Klumpen(new Vector2(0.70f, 0.18f), 0.07f, false); Klumpen(new Vector2(-0.70f, -0.18f), 0.07f, false);
                    Adern(); Steine(4, 0.04f, 0.08f);
                    break;
                case Landschaft.Drache: Lava(); Steine(8, 0.04f, 0.09f); break;
            }
        }

        static Transform Suche(Transform t, params string[] namen)
        {
            foreach (Transform c in t.GetComponentsInChildren<Transform>(true)) { string n = c.name.ToLowerInvariant(); if (c != t) foreach (string s in namen) if (n.Contains(s)) return c; }
            return null;
        }

        /// <summary>Abstand vom Rand, 0.866 in der Mitte.</summary>
        static float Innen(Vector2 p) => BrettLand.Kante - Mathf.Max(Mathf.Abs(p.y), Mathf.Abs(p.x) * 0.8660254f + Mathf.Abs(p.y) * 0.5f);
        Vector2 Streu(float rand) { for (int i = 0; i < 50; i++) { var p = new Vector2(R(-1f, 1f), R(-0.87f, 0.87f)); if (Innen(p) > rand) return p; } return Vector2.zero; }

        void Pflanz(GameObject g, Vector2 p, bool halm)
        {
            var bilder = g.GetComponentsInChildren<Renderer>(true); var echt = new Material[bilder.Length][];
            for (int i = 0; i < echt.Length; i++) echt[i] = bilder[i].sharedMaterials;
            pflanzen.Add(new Pflanze { t = g.transform, p = p, halm = halm, mitte = p.sqrMagnitude < 0.0001f, phase = R(0f, 1f), ist = 1f, soll = true, gier = g.transform.localEulerAngles.y, bilder = bilder, echt = echt });
        }

        void Buesche(int zahl, float abR)
        {
            for (int i = 0; i < zahl; i++)
            {
                Vector2 p = Streu(0.12f); if (p.magnitude < abR || land.Hoehe(p.x + feld.X, p.y + feld.Z) > Mass.Land + 0.1f) continue;
                Pflanz(st.Stelle("Busch", BrettStoffe.Waehle(st.Katalog.buesche, i), BrettFormen.Busch, natur, Auf(p.x, p.y, -0.006f), R(0f, 360f), R(0.06f, 0.1f), 0.2f, -1, true, true), p, false);
            }
        }

        void Steine(int zahl, float von, float bis)
        {
            for (int i = 0; i < zahl; i++)
            {
                Vector2 p = Streu(0.1f); if (p.magnitude < 0.44f) continue;
                int art = i % 3;
                Pflanz(st.Stelle("Felsen " + art, BrettStoffe.Waehle(st.Katalog.felsen, i), () => BrettFormen.Felsen(art), natur, Auf(p.x, p.y, -0.015f), R(0f, 360f), R(von, bis), 0.22f, -1, true, true), p, false);
            }
        }

        /// <summary>Haufen aus runden Goldklumpen. weicht = macht Platz für Bauten und Ritter.</summary>
        void Klumpen(Vector2 p, float r, bool weicht)
        {
            int art = Mathf.RoundToInt(r * 1000f);
            GameObject g = st.Stelle("Klumpen " + art, null, () =>
            {
                var b = new BrettNetz(12) { teil = (int)Stoffart.Gold }; var z = new System.Random(art);
                for (int i = 0; i < 11; i++)
                {
                    float w = i * 2.4f, a = i == 0 ? 0f : 0.75f * Mathf.Sqrt(i / 11f), d = (i == 0 ? 0.62f : 0.42f - 0.02f * i) * (0.85f + 0.3f * (float)z.NextDouble());
                    b.lage = Matrix4x4.TRS(new Vector3(Mathf.Cos(w) * a, d * 0.35f, Mathf.Sin(w) * a) * r, Quaternion.Euler(z.Next(0, 90), z.Next(0, 360), z.Next(0, 90)), Vector3.one);
                    b.Kugel(Vector3.zero, new Vector3(d, d * 0.72f, d * 0.88f) * r, 7, 5);
                }
                b.lage = Matrix4x4.identity; return b;
            }, natur, Auf(p.x, p.y, -0.01f), R(0f, 360f), 0f, 0f, -1);
            if (weicht) Pflanz(g, p, false);
        }

        /// <summary>Breite Goldadern und Kristalle in den Felsen der Mine, ein Teil funkelt.</summary>
        void Adern()
        {
            var b = new BrettNetz(2);
            for (int i = 0; i < 900; i++)
            {
                Vector2 p = Streu(0.13f); Vector3 o = Auf(p.x, p.y);
                if (o.y < Mass.Land + 0.06f) continue;
                // Adern sind Streifen im Rauschen, darin sitzen die Kristalle dicht
                if (Mathf.Abs(BrettNetz.Rausch(p.x * 4.2f + feld.nummer, p.y * 4.2f, 61)) > 0.13f && zufall.NextDouble() > 0.02) continue;
                Vector3 n = (land.Normale(p.x + feld.X, p.y + feld.Z) + new Vector3(R(-0.5f, 0.5f), R(-0.2f, 0.4f), R(-0.5f, 0.5f))).normalized; float l = R(0.03f, 0.075f), d = R(0.016f, 0.034f);
                b.teil = i % 9 == 0 ? 1 : 0; if (b.teil == 1) { l *= 0.7f; d *= 0.6f; }
                b.Rund(o - n * 0.012f, o + n * l * 0.5f, d, d * 0.9f, 5, false); b.Rund(o + n * l * 0.5f, o + n * l, d * 0.9f, 0f, 5, false);
            }
            if (b.ecken.Count == 0) return;
            Material funkel = st.Merke(st.Licht(new Color(1f, 0.72f, 0.22f), 900f, 0.9f, 0f));
            BrettStoffe.Teil("Goldadern", natur, st.Merke(b.Mache("Brett Goldadern")), true, st.Art(Stoffart.Gold, 0), funkel != null ? funkel : st.Art(Stoffart.Gold, 0));
        }

        /// <summary>Lavasee im Krater und glühende Risse den Hang hinunter.</summary>
        void Lava()
        {
            var b = new BrettNetz(); const int n = 28;
            float y = land.Hoehe(feld.X, feld.Z) + 0.045f; int m = b.Ecke(new Vector3(0f, y, 0f), Vector3.up, Vector2.zero);
            for (int i = 0; i < n; i++) { float w = i * Mathf.PI * 2f / n; b.Ecke(new Vector3(Mathf.Cos(w) * 0.155f, y, Mathf.Sin(w) * 0.155f), Vector3.up, Vector2.zero); }
            for (int i = 0; i < n; i++) b.DreieckRichtig(m, m + 1 + i, m + 1 + (i + 1) % n);
            for (int r = 0; r < 7; r++)
            {
                float w = r * Mathf.PI * 2f / 7f + R(-0.25f, 0.25f), lang = R(0.5f, 0.74f); var l = new List<Vector3>(); var q = new List<Vector3>();
                for (int i = 0; i <= 26; i++)
                {
                    float t = i / 26f, a = Mathf.Lerp(0.2f, lang, t); w += 0.05f * BrettNetz.Rausch(t * 9f, r * 5f, 63); float d = 0.013f * (1f - t * 0.85f) * (1f + 0.6f * BrettNetz.Rausch(t * 14f, r * 3f, 65)) / a;
                    l.Add(Auf(w - d, a, 0.007f, true)); q.Add(Auf(w + d, a, 0.007f, true));
                }
                b.Band(l, q, false);
            }
            lava = st.Merke(st.Licht(new Color(1f, 0.27f, 0.05f), 2600f, 0.95f, 0f));
            BrettStoffe.Teil("Lava", natur, st.Merke(b.Mache("Brett Lava")), false, lava);
        }
        Material lava, glutStoff;

        /// <summary>Wo gebaut ist oder Ritter stehen, weichen Bäume und Halme.</summary>
        public void Raeume()
        {
            var weg = new List<Vector3>(); float vorn = Mathf.Sin(Vorn);
            foreach (Figur r in ritter) weg.Add(new Vector3(r.soll.x, 0.25f, r.soll.z));
            if (fahne != null) weg.Add(new Vector3(fahne.transform.localPosition.x, 0.14f, fahne.transform.localPosition.z));
            if (wunder > 0) { Vector3 w = WunderOrt; weg.Add(new Vector3(w.x, 0.27f, w.z)); }
            if (bau == Bauwerk.Burg) { Vector3 h = BurgOrt; weg.Add(new Vector3(h.x, 0.56f, h.z)); }
            if (bau == Bauwerk.Dorf) for (int i = 0; i < haeuser && i < Plaetze.Count; i++) weg.Add(new Vector3(Plaetze[i].x, 0.25f, Plaetze[i].y));
            // Zwischen Bau und Spieler bleibt die Sicht frei
            bool sicht = bau != Bauwerk.Nichts || ritter.Count > 0;
            if (hafen) { Vector2 h = BrettLand.Aussen(HafenKante) * 0.8f; weg.Add(new Vector3(h.x, 0.2f, h.y)); }
            foreach (Pflanze p in pflanzen)
            {
                bool da = !(verbrannt > 0 && p.halm) && !(sicht && p.p.y * vorn > 0.10f && Mathf.Abs(p.p.x) < 0.56f) && !(sicht && p.mitte);
                foreach (Vector3 w in weg) if (da && (p.p.x - w.x) * (p.p.x - w.x) + (p.p.y - w.z) * (p.p.y - w.z) < (w.y + (p.halm ? 0.05f : 0f)) * (w.y + (p.halm ? 0.05f : 0f))) da = false;
                p.soll = da;
            }
        }

        /// <summary>Alles Grün auf einmal: 0 = verschwunden, 1 = da. Von 0 wächst es von selbst wieder.</summary>
        public void Gruen(float ist, bool wachsen) { foreach (Pflanze p in pflanzen) { p.ist = p.soll ? ist : 0f; p.tempo = 0f; p.warte = wachsen && ist <= 0f ? p.phase * 0.55f : 0f; if (p.t != null) { p.t.localScale = Vector3.one * Mathf.Max(0.001f, p.ist); p.t.gameObject.SetActive(p.ist > 0.01f); } } gruenHalt = !wachsen; }
        bool gruenHalt;

        // ---------- Bauten ----------

        Vector2 muehle = new Vector2(9f, 9f); List<Vector2> plaetze; float plaetzeVorn;

        /// <summary>Freie Hausplätze von der Mitte nach hinten; vorn stehen die Ritter. Zwischen Felsen ist es enger.</summary>
        List<Vector2> Plaetze
        {
            get
            {
                float v = Mathf.Sin(Vorn); if (plaetze != null && plaetzeVorn == v) return plaetze;
                plaetzeVorn = v; plaetze = new List<Vector2>();
                bool eng = feld.land == Landschaft.Fels || feld.land == Landschaft.Gold;
                // x = zur Seite, y = nach vorn zum Spieler
                Vector2[] wahl = eng ? new[] { new Vector2(-0.18f, 0.05f), new Vector2(0.18f, -0.02f), new Vector2(-0.17f, -0.32f), new Vector2(0.19f, -0.38f), new Vector2(-0.12f, -0.66f) }
                    : new[] { new Vector2(0f, 0.04f), new Vector2(-0.38f, -0.06f), new Vector2(0.38f, -0.06f), new Vector2(-0.19f, -0.36f), new Vector2(0.20f, -0.38f), new Vector2(-0.54f, -0.36f), new Vector2(0.55f, -0.36f), new Vector2(0f, -0.66f) };
                foreach (Vector2 p in wahl) { var q = new Vector2(p.x, p.y * v); if ((q - muehle).magnitude > 0.36f && plaetze.Count < 7) plaetze.Add(q); }
                return plaetze;
            }
        }

        Vector3 HausOrt(int i) { Vector2 p = Plaetze[Mathf.Clamp(i, 0, Plaetze.Count - 1)]; return Auf(p.x, p.y, -0.004f); }
        public Vector3 BurgOrt => Auf(0f, -0.21f * Mathf.Sin(Vorn));
        /// <summary>Neben der Burg, auf der Seite ohne Mühle.</summary>
        Vector3 WunderOrt => Auf(muehle.x > 0f && muehle.x < 5f ? -0.60f : 0.60f, 0.22f * Mathf.Sin(Vorn));

        static void Weg(ref GameObject g) { if (g != null) { g.SetActive(false); Object.Destroy(g); } g = null; }

        public GameObject BaueDorf(Transform eltern, int team, int zahl)
        {
            var g = new GameObject("Dorf"); g.transform.SetParent(eltern, false);
            for (int i = 0; i < zahl && i < Plaetze.Count; i++) BaueHaus(g.transform, team, i);
            if (st.Lampe != null)
            {
                var b = new BrettNetz(12); (Mesh n, Stoffart[] a) = st.Form("Laterne", () => { b.teil = (int)Stoffart.Holz; b.Rund(Vector3.zero, new Vector3(0, 0.2f, 0), 0.011f, 0.008f, 6); b.teil = (int)Stoffart.Licht; b.Kugel(new Vector3(0, 0.215f, 0), new Vector3(0.022f, 0.028f, 0.022f), 8, 6); return b; });
                for (int i = 0; i < 2; i++) { var r = BrettStoffe.Teil("Laterne", g.transform, n, false, st.Art(a[0], team), st.Art(a[a.Length - 1], team)); r.transform.localPosition = Auf(i == 0 ? -0.21f : 0.24f, (i == 0 ? 0.24f : 0.20f) * Mathf.Sin(Vorn)); }
            }
            return g;
        }

        GameObject BaueHaus(Transform eltern, int team, int i)
        {
            Vector3 p = HausOrt(i); int art = (feld.nummer + i) % 3; float gier = 90f - Vorn * Mathf.Rad2Deg + (i * 37 % 5 - 2) * 13f + p.x * 40f * -Mathf.Sin(Vorn);
            return st.Stelle("Haus " + art, BrettStoffe.Waehle(st.Katalog.haeuser, feld.nummer + i), () => BrettFormen.Haus(art), eltern, p, gier, Mass.Haus * 1.65f * (1f - 0.05f * (i % 3)), 0.37f, team, true, true);
        }

        public GameObject BaueBurg(Transform eltern, int team)
        {
            return st.Stelle("Burg", st.Katalog.burg, BrettFormen.Burg, eltern, BurgOrt, 90f - Vorn * Mathf.Rad2Deg, Mass.Burg * 1.25f, 1.05f, team, true, true);
        }

        public GameObject BaueWunder(Transform eltern, int team, int stufe)
        {
            GameObject[] v = st.Katalog.wunder; GameObject w = v != null && v.Length > 0 ? v[Mathf.Clamp(stufe - 1, 0, v.Length - 1)] : null;
            return st.Stelle("Wunder " + stufe, w, () => BrettFormen.Wunder(stufe), eltern, WunderOrt, 90f - Vorn * Mathf.Rad2Deg, w != null ? 0f : new[] { 0.375f, 0.7f, 0.98f }[Mathf.Clamp(stufe - 1, 0, 2)], 0.44f, team);
        }

        /// <summary>Kante des Hafens: zum offenen Wasser, möglichst weit weg von den Rittern.</summary>
        public int HafenKante
        {
            get
            {
                int best = -1; float wert = -99f;
                for (int i = 0; i < 6; i++)
                {
                    Feld n = land.Nachbar(feld, i); if (n != null && n.Fest) continue;
                    Vector2 a = BrettLand.Aussen(i); float w = (a.x * feld.X + a.y * feld.Z) * 0.3f;
                    // Weit draußen soll kein anderes Land stehen
                    w += Mathf.Min(1.2f, land.Weite(feld.X + a.x * 1.9f, feld.Z + a.y * 1.9f)) * 2f - Mathf.Abs(a.y) * 0.4f;
                    if (w > wert) { wert = w; best = i; }
                }
                return Mathf.Max(0, best);
            }
        }

        public GameObject BaueHafen(Transform eltern, int team)
        {
            Vector2 a = BrettLand.Aussen(HafenKante); float d = BrettLand.Kante; int i = 0;
            while (i++ < 30 && land.Hoehe(feld.X + a.x * d, feld.Z + a.y * d) > 0.035f) d += 0.02f;
            return st.Stelle("Hafen", st.Katalog.hafen, BrettFormen.Hafen, eltern, new Vector3(a.x * (d - 0.06f), Mass.Meer + 0.015f, a.y * (d - 0.06f)), Mathf.Atan2(a.x, a.y) * Mathf.Rad2Deg, 0f, 0.95f, team);
        }

        /// <summary>Spielfigur auf rundem Sockel in kräftiger Teamfarbe, aus Spielerabstand gut zu zählen.</summary>
        public GameObject BaueRitter(Transform eltern, int team)
        {
            GameObject g = st.Stelle("Ritter", st.Katalog.ritter, BrettFormen.Ritter, eltern, Vector3.zero, 0f, Mass.Ritter * 1.6f, 0.44f, team, true, true);
            foreach (Transform t in g.transform) t.localPosition += Vector3.up * 0.045f;
            (Mesh n, _) = st.Form("Sockel", () => { var b = new BrettNetz(12) { teil = (int)Stoffart.Team }; b.Rund(new Vector3(0f, -0.02f, 0f), new Vector3(0f, 0.042f, 0f), 0.158f, 0.152f, 28); b.Rund(new Vector3(0f, 0.042f, 0f), new Vector3(0f, 0.056f, 0f), 0.152f, 0.136f, 28); b.teil = (int)Stoffart.Gold; b.Rund(new Vector3(0f, 0.034f, 0f), new Vector3(0f, 0.044f, 0f), 0.160f, 0.160f, 28); return b; });
            BrettStoffe.Teil("Sockel", g.transform, n, true, st.Art(Stoffart.Gold, team), st.Fahne(team));
            return g;
        }

        public GameObject BaueFahne(Transform eltern, int team, Mesh stoffbahn, out Transform bahn, float gross = 1f)
        {
            GameObject g = st.Stelle("Stange", null, () => BrettFormen.Stange(0.36f), eltern, Vector3.zero, 0f, 0f, 0f, team);
            var r = BrettStoffe.Teil("Tuch", g.transform, stoffbahn, true, st.Fahne(team));
            r.transform.localPosition = new Vector3(0.008f, 0.345f, 0f);
            bahn = r.transform; g.transform.localScale = Vector3.one * gross;
            return g;
        }

        public const float FahneGross = 1.9f;
        public Vector3 FahnenOrt => Auf(-0.44f, 0.42f * Mathf.Sin(Vorn));

        // ---------- Stand setzen ----------

        public void SetzeBesitzer(int team, Mesh stoffbahn)
        {
            if (team == besitzer) return;
            besitzer = team; int r = ritter.Count, w = wunder; bool h = hafen; Bauwerk b = bau;
            Weg(ref dorf); Weg(ref burg); Weg(ref hafenbau); Weg(ref wunderbau); Weg(ref fahne); tuch = tuchBurg = null;
            SetzeRitter(0); bau = Bauwerk.Nichts; wunder = 0; hafen = false;
            if (team < 0) { Raeume(); return; }
            SetzeBau(b, stoffbahn); SetzeWunder(w); SetzeHafen(h); SetzeRitter(r);
        }

        public void SetzeBau(Bauwerk b, Mesh stoffbahn)
        {
            if (b != bau || (b == Bauwerk.Dorf && dorf == null) || (b == Bauwerk.Burg && burg == null))
            {
                bau = b; Weg(ref dorf); Weg(ref burg); tuchBurg = null;
                if (b == Bauwerk.Dorf) dorf = BaueDorf(aufbau, besitzer, haeuser);
                if (b == Bauwerk.Burg)
                {
                    burg = BaueBurg(aufbau, besitzer);
                    float hoch = BrettStoffe.Hoch(burg);
                    GameObject f = BaueFahne(burg.transform, besitzer, stoffbahn, out tuchBurg, 1.35f); f.transform.localPosition = new Vector3(0f, hoch - 0.08f, 0f);
                }
            }
            bool flagge = bau == Bauwerk.Nichts && besitzer >= 0;
            if (!flagge) { Weg(ref fahne); tuch = null; }
            else if (fahne == null) { fahne = BaueFahne(aufbau, besitzer, stoffbahn, out tuch, FahneGross); fahne.transform.localPosition = FahnenOrt; }
            Raeume();
        }

        /// <summary>Ein Häuschen mehr, wenn noch Platz ist. Liefert das neue Haus oder null.</summary>
        public GameObject Wachse()
        {
            if (bau != Bauwerk.Dorf || dorf == null || haeuser >= Plaetze.Count || verbrannt > 0) return null;
            GameObject h = BaueHaus(dorf.transform, besitzer, haeuser++); Raeume(); return h;
        }

        public void SetzeWunder(int stufe)
        {
            if (stufe == wunder && (stufe == 0) == (wunderbau == null)) return;
            wunder = stufe; Weg(ref wunderbau);
            if (stufe > 0) wunderbau = BaueWunder(aufbau, besitzer, stufe);
            Raeume();
        }

        public void SetzeHafen(bool an)
        {
            if (an == hafen && an == (hafenbau != null)) return;
            hafen = an; Weg(ref hafenbau);
            if (an) hafenbau = BaueHafen(aufbau, besitzer);
            Raeume();
        }

        public Figur NeuerRitter()
        {
            GameObject g = BaueRitter(aufbau, besitzer);
            var r = new Figur { t = g.transform, phase = R(0f, 6.28f), gier = 90f - Vorn * Mathf.Rad2Deg };
            ritter.Add(r); Ordne();
            r.t.localPosition = r.soll; r.t.localRotation = Quaternion.Euler(0f, r.gier, 0f);
            return r;
        }

        public void SetzeRitter(int zahl)
        {
            while (ritter.Count > zahl) { Transform t = ritter[ritter.Count - 1].t; ritter.RemoveAt(ritter.Count - 1); if (t != null) { t.gameObject.SetActive(false); Object.Destroy(t.gameObject); } }
            while (ritter.Count < zahl) NeuerRitter();
            foreach (Figur r in ritter) { r.gefuehrt = false; if (r.t != null) r.t.localScale = Vector3.one; }
            Ordne();
        }

        /// <summary>Bis drei Ritter in einer Reihe vor dem Bau, bei vier und fünf stehen zwei auf Lücke dahinter.</summary>
        public Vector3 RitterOrt(int i, int n)
        {
            int vorn = n <= 3 ? n : n == 4 ? 2 : 3; bool hinten = i >= vorn; int j = hinten ? i - vorn : i, m = hinten ? n - vorn : vorn; float v = Mathf.Sin(Vorn);
            return Auf((j - (m - 1) * 0.5f) * (n == 4 && hinten ? 0.68f : 0.35f), (n <= 3 ? 0.54f : hinten ? 0.38f : 0.64f) * v);
        }

        /// <summary>Stellt die Ritter im Halbkreis vor der Mitte auf.</summary>
        public void Ordne() { for (int i = 0; i < ritter.Count; i++) ritter[i].soll = RitterOrt(i, ritter.Count); Raeume(); }

        public void BlickeZu(Vector3? ziel)
        {
            foreach (Figur r in ritter)
            {
                Vector3 d = ziel.HasValue ? ziel.Value - (mitte + r.soll) : new Vector3(Mathf.Cos(Vorn), 0f, Mathf.Sin(Vorn));
                r.gier = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            }
        }

        public void SetzeBrand(int runden)
        {
            bool war = verbrannt > 0, ist = runden > 0; verbrannt = runden;
            if (war == ist) return;
            boden.sharedMaterials = ist ? brandBoden : echtBoden;
            Material kohle = ist ? st.Art(Stoffart.Dunkel, 0) : null;
            foreach (Pflanze p in pflanzen)
                for (int i = 0; i < p.bilder.Length; i++)
                {
                    if (p.bilder[i] == null) continue;
                    if (!ist) { p.bilder[i].sharedMaterials = p.echt[i]; continue; }
                    var m = new Material[p.echt[i].Length]; for (int q = 0; q < m.Length; q++) m[q] = kohle; p.bilder[i].sharedMaterials = m;
                }
            Weg(ref glut);
            if (ist) glut = MacheGlut();
            Raeume();
        }

        GameObject MacheGlut()
        {
            var b = new BrettNetz();
            for (int r = 0; r < 26; r++)
            {
                Vector2 p = Streu(0.12f); float w = R(0f, 6.28f), lang = R(0.08f, 0.24f); var l = new List<Vector3>(); var q = new List<Vector3>();
                for (int i = 0; i <= 8; i++)
                {
                    float t = i / 8f, d = 0.011f * Mathf.Sin(t * Mathf.PI) + 0.0008f; w += R(-0.55f, 0.55f); var v = new Vector2(Mathf.Cos(w), Mathf.Sin(w)); p += v * lang / 8f;
                    if (Innen(p) < 0.08f) break;
                    l.Add(Auf(p.x - v.y * d, p.y + v.x * d, 0.006f)); q.Add(Auf(p.x + v.y * d, p.y - v.x * d, 0.006f));
                }
                if (l.Count > 2) b.Band(l, q, false);
            }
            if (glutStoff == null) glutStoff = st.Merke(st.Licht(new Color(1f, 0.30f, 0.06f), 2200f, 0.9f, 0f));
            return BrettStoffe.Teil("Glut", wurzel, st.Merke(b.Mache("Brett Glut")), false, glutStoff).gameObject;
        }

        public const int SaumTeile = 4;
        readonly List<GameObject> grenzTeile = new List<GameObject>();

        /// <summary>Grenzlinie und weicher Saum neu, wenn sich hier oder nebenan der Besitzer geändert hat.</summary>
        public void ZeichneGrenze(System.Func<Feld, int> besitz, Material[] linie, Material[,] saum)
        {
            string kennung = besitzer.ToString();
            for (int i = 0; i < 6; i++) { Feld n = land.Nachbar(feld, i); kennung += n != null && n.Fest && besitz(n) == besitzer ? "1" : "0"; }
            if (kennung == grenzKennung) return;
            grenzKennung = kennung;
            foreach (GameObject g in grenzTeile) if (g != null) { Object.Destroy(g.GetComponent<MeshFilter>().sharedMesh); Object.Destroy(g); }
            grenzTeile.Clear();
            if (besitzer < 0) return;
            bool Gleich(int i) => kennung[kennung.Length - 6 + i] == '1';
            void Dazu(string name, BrettNetz b, Material m) { if (b.ecken.Count > 0) grenzTeile.Add(BrettStoffe.Teil(name, wurzel, st.Merke(b.Mache("Brett " + name)), false, m).gameObject); }
            Dazu("Grenze", land.Grenze(feld, Gleich, 0.115f, 0.068f, 0.034f, true), linie[besitzer]);
            for (int i = 0; i < SaumTeile; i++) Dazu("Saum", land.Grenze(feld, Gleich, 0.115f + 0.065f * (i + 1), 0.115f + 0.065f * i, feld.land == Landschaft.Korn ? 0.05f : 0.024f, false), saum[besitzer, i]);
        }

        // ---------- Bewegung ----------

        public void Tick(float zeit, float dt, int bild)
        {
            Vector3 lage = mitte; lage.y = hebung; wurzel.localPosition = lage;
            if (fluegel != null) fluegel.Rotate(0f, 0f, 38f * dt, Space.Self);
            float wind = 1f + 0.5f * Mathf.Sin(zeit * 0.37f + feld.X * 0.4f);
            for (int i = 0; i < pflanzen.Count; i++)
            {
                Pflanze p = pflanzen[i]; if (p.t == null) continue;
                float ziel = p.soll && !gruenHalt ? 1f : p.soll ? p.ist : 0f;
                if (p.warte > 0f) { p.warte -= dt; continue; }
                if (p.ist != ziel || p.tempo != 0f)
                {
                    // Federnd wachsen, zügig verschwinden
                    float s = Mathf.Min(dt, 0.033f);
                    if (ziel > 0f) { p.tempo += ((ziel - p.ist) * (90f + 80f * p.phase) - p.tempo * 11f) * s; p.ist += p.tempo * s; if (Mathf.Abs(ziel - p.ist) < 0.004f && Mathf.Abs(p.tempo) < 0.05f) { p.ist = ziel; p.tempo = 0f; } }
                    else { p.tempo = 0f; p.ist = Mathf.Max(0f, p.ist - s * 3.5f); }
                    bool an = p.ist > 0.01f; if (p.t.gameObject.activeSelf != an) p.t.gameObject.SetActive(an);
                    p.t.localScale = Vector3.one * Mathf.Max(0.001f, p.ist);
                }
                else if (((i + bild) & 1) != 0) continue;
                if (p.ist <= 0.01f || verbrannt > 0) continue;
                // Böen laufen von West nach Ost über die Insel
                float w = zeit * 1.7f - (feld.X + p.p.x) * 1.3f - (feld.Z + p.p.y) * 0.5f + p.phase * 0.8f, a = (Mathf.Sin(w) + 0.35f * Mathf.Sin(w * 2.7f + p.phase * 6f)) * wind;
                p.t.localRotation = Quaternion.AngleAxis(a * (p.halm ? 5.5f : 1.5f) + (p.halm ? 3f : 0f), new Vector3(0.25f, 0f, -1f)) * Quaternion.Euler(0f, p.gier, 0f);
            }
            foreach (Figur r in ritter)
            {
                if (r.t == null || r.gefuehrt) continue;
                Vector3 d = r.soll - r.t.localPosition; float eile = 1f - Mathf.Exp(-9f * dt);
                r.t.localPosition += d * eile;
                r.phase += dt;
                r.t.localRotation = Quaternion.Slerp(r.t.localRotation, Quaternion.Euler(0f, r.gier, 0f), 1f - Mathf.Exp(-5f * dt)) * Quaternion.Euler(0f, 0f, 0.02f * Mathf.Sin(r.phase * 1.3f));
                float atem = 0.011f * Mathf.Sin(r.phase * 2.1f);
                r.t.localScale = new Vector3(1f - atem * 0.5f, 1f + atem, 1f - atem * 0.5f);
            }
            if (lava != null) lava.SetFloat("_Staerke", 2300f + 500f * Mathf.Sin(zeit * 1.1f) + 260f * Mathf.Sin(zeit * 3.7f));
            if (glutStoff != null && verbrannt > 0) glutStoff.SetFloat("_Staerke", 1700f + 700f * Mathf.Sin(zeit * 1.6f + feld.nummer) + 250f * Mathf.Sin(zeit * 5.3f));
        }
    }
}
