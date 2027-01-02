using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Derby
{
    /// Gemeinsames für Arena und Wagen: Netzlager, Stoffe, Schweißer-Werkzeug (Platten, Schrauben, Gitter, Ketten)
    public static class DerbyTeile
    {
        public const string SPIEL = "Assets/Spiele/schrott-derby", BILDER = SPIEL + "/Texturen/", MODELLE = SPIEL + "/Modelle/";
        static NetzLager lager;
        static readonly List<string> brennbar = new();

        /// Vor jedem Bau: legt Netzlager und Stoffe an, wenn sie zu diesem Durchgang noch fehlen
        public static void Bereit()
        {
            if (lager && Stoffe.Gibt("derby_platte")) return;
            Directory.CreateDirectory(Stoffe.Aus);
            string p = Stoffe.Aus + "/DerbyNetze.asset";
            AssetDatabase.DeleteAsset(p);
            lager = ScriptableObject.CreateInstance<NetzLager>();
            AssetDatabase.CreateAsset(lager, p);
            Material();
        }
        public static Mesh Lege(Mesh m)
        {
            if (AssetDatabase.Contains(m)) return m;
            if (m.uv.Length > 0) m.RecalculateUVDistributionMetrics();
            AssetDatabase.AddObjectToAsset(m, lager);
            return m;
        }
        public static Transform Leer(string n, Transform e, Vector3 ort = default, Quaternion? dreh = null)
        {
            var o = new GameObject(n).transform;
            o.SetParent(e, false);
            o.localPosition = ort;
            o.localRotation = dreh ?? Quaternion.identity;
            return o;
        }
        public static GameObject Ding(string n, Transform e, Mesh m, IEnumerable<string> mats, Vector3 ort = default, Quaternion? dreh = null)
        {
            var o = Leer(n, e, ort, dreh).gameObject;
            o.AddComponent<MeshFilter>().sharedMesh = m;
            o.AddComponent<MeshRenderer>().sharedMaterials = mats.Select(Stoffe.Hol).ToArray();
            return o;
        }
        public static GameObject Ding(string n, Transform e, Netz netz, Vector3 ort = default, Quaternion? dreh = null)
        {
            var m = Lege(netz.AlsMesh(n, out var mats));
            return Ding(n, e, m, mats, ort, dreh);
        }
        /// Fest stehende Kulisse. Ohne „Batching Static“: Das verträgt sich nicht mit HDRPs GPU-Zeichner und den Rauch-Shadern
        public static GameObject Fest(GameObject o)
        {
            const StaticEditorFlags f = StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;
            foreach (var t in o.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, f);
            return o;
        }

        // ---------- Stoffe ----------
        static Stoffe.Satz Satz(string n) => Stoffe.Modell(BILDER + n);
        static void Seiten(Material x) { x.SetFloat("_DoubleSidedEnable", 1); x.SetFloat("_DoubleSidedNormalMode", 1); }
        static Material Modell(string n, string bild, Color? ton = null, float glatt = 1, float nst = 1)
        {
            brennbar.Add(n);
            var s = Satz(bild);
            // Ausgebrannt: blanker, rußiger Rost statt Lack, innen und an den Reifen nur Ruß
            bool aussen = n.Contains("lack") || n.Contains("chrom");
            if (aussen) Stoffe.Lit(n + "_brand", Stoffe.Bib("aussen", "rost"), .34f, new Color(.40f, .33f, .30f), 0, .25f, 1.2f, Seiten);
            else Stoffe.Lit(n + "_brand", s, 1, new Color(.20f, .155f, .13f), 0, .22f, nst * 1.2f, Seiten);
            return Stoffe.Lit(n, s, 1, ton ?? Color.white, 0, glatt, nst, Seiten);
        }
        public static (Material[] heil, Material[] verbrannt) Brandpaare()
            => (brennbar.Select(Stoffe.Hol).ToArray(), brennbar.Select(n => Stoffe.Hol(n + "_brand")).ToArray());

        static void Material()
        {
            brennbar.Clear();
            var w = Color.white;
            Modell("muscle_lack", "muscle_lack", w, .92f);
            foreach (var n in new[] { "muscle_chrom", "muscle_innen", "muscle_reifen", "muscle_unten", "muscle_teile", "boss_chrom", "boss_raeder", "boss_teile", "boss_lack", "raeder" }) Modell(n, n);
            Modell("pickup_lack", "pickup", w, .9f);
            Modell("pickup_innen", "pickup_innen", w, .8f);
            Stoffe.Lit("glas_alt", new Stoffe.Satz { farbe = Stoffe.Tex(BILDER + "pickup_glas.png", klemmen: true) }, 1, w, 0, .85f, 1, x => { x.SetFloat("_Metallic", 0); Stoffe.Durchsichtig(x, 1); Seiten(x); });  // Staub und Risse, Deckung im Bild
            Stoffe.Glatt("glaskante", "#8fb5a4", .9f, 0, x => { Stoffe.Durchsichtig(x, .8f); Seiten(x); });
            Stoffe.Glatt("blinker", "#b8560c", .85f);
            Modell("buggy_lack", "buggy", w, .9f);
            for (int i = 1; i <= 5; i++)
            {
                var s = Satz("wrack" + i);
                Stoffe.Lit($"wrack{i}_a", s, 1, new Color(.92f, .88f, .84f), 0, .5f, 1, Seiten);
                Stoffe.Lit($"wrack{i}_b", s, 1, new Color(.86f, .58f, .42f), 0, .4f, 1, Seiten);
                Stoffe.Lit($"wrack{i}_c", s, 1, new Color(.56f, .62f, .66f), 0, .5f, 1, Seiten);
            }
            var rost = Stoffe.Bib("aussen", "rost");
            var blech = Satz("blech");
            Stoffe.Lit("derby_platte", rost, 1.7f, new Color(.42f, .38f, .36f), .08f, .58f, 1, x => x.SetFloat("_Metallic", .3f));
            Stoffe.Lit("rostig", rost, 2.3f, new Color(.60f, .50f, .44f), 0, .4f);
            Stoffe.Lit("riffel", Stoffe.Bib("stadt", "riffelblech"), 1.2f, new Color(.62f, .58f, .54f), .1f, .62f);
            Stoffe.Lit("stahl", Stoffe.Bib("innen", "metall_gebuerstet"), 1, new Color(.30f, .29f, .28f), .2f, .7f, .6f, x => x.SetFloat("_Metallic", .8f));
            foreach (var (n, f) in new[] { ("rot", "#a5331f"), ("blau", "#2c5570"), ("gruen", "#4c6242"), ("ocker", "#bd8430"), ("grau", "#8b8d8a"), ("weiss", "#cfc8b8") })
                Stoffe.Lit("blech_" + n, blech, 4, Stoffe.Hex(f), .05f, .62f);
            Stoffe.Lit("warn", new Stoffe.Satz { farbe = Stoffe.Tex(BILDER + "warn.jpg") }, 1.1f, w, 0, .35f);
            Stoffe.Lit("banner", new Stoffe.Satz { farbe = Stoffe.Tex(BILDER + "banner.jpg", klemmen: true) }, 1, w, 0, .22f, 1, Seiten);
            Stoffe.Lit("banner_licht", new Stoffe.Satz { farbe = Stoffe.Tex(BILDER + "banner.jpg", klemmen: true) }, 1, w, 0, .22f, 1, x => Stoffe.Leuchtet(x, Color.white, 2600, Stoffe.Tex(BILDER + "banner.jpg", klemmen: true)));
            Stoffe.Lit("anzeigen", new Stoffe.Satz { farbe = Stoffe.Tex(BILDER + "anzeigen.jpg", klemmen: true) }, 1, w, 0, .6f, 1, x => Stoffe.Leuchtet(x, new Color(1, .86f, .66f), 350, Stoffe.Tex(BILDER + "anzeigen.jpg", klemmen: true)));
            Stoffe.Lit("fass", new Stoffe.Satz { farbe = Stoffe.Tex(BILDER + "fass.jpg") }, 1, w, 0, .45f);
            Stoffe.Glatt("auspuff", "#8a7460", .62f, .95f);
            Stoffe.Glatt("schwarz", "#121213", .35f, .1f);
            Stoffe.Lit("gummi", Satz("muscle_reifen"), 1, new Color(.8f, .78f, .75f), 0, .3f);
            Stoffe.Lit("reifen_alt", default, 1, new Color(.045f, .043f, .042f), 0, .22f);
            Stoffe.Lit("reifen_rot", default, 1, new Color(.45f, .07f, .05f), 0, .25f);
            Stoffe.Lit("reifen_weiss", default, 1, new Color(.60f, .57f, .50f), 0, .25f);
            Stoffe.Lit("holz", Stoffe.Bib("aussen", "holz_fassade"), 1.2f, new Color(.80f, .66f, .50f), 0, .3f);
            Stoffe.Lit("beton", Stoffe.Bib("stadt", "beton_roh"), 2.4f, new Color(.50f, .475f, .45f), 0, .35f);
            Stoffe.Lit("wellblech", Stoffe.Bib("aussen", "wellblech"), 2.2f, new Color(.72f, .62f, .54f), 0, .5f);
            Stoffe.Lit("tuch", Stoffe.Bib("innen", "polsterstoff"), .6f, new Color(.20f, .18f, .16f), 0, .2f, 1, Seiten);
            Stoffe.Lit("leder", Stoffe.Bib("innen", "leder"), .5f, new Color(.32f, .23f, .16f), .1f, .45f);
            Stoffe.Glatt("helm", "#c8bfa8", .55f);
            Stoffe.Glatt("visier", "#0a0b0e", .92f);
            var glas = Stoffe.Glatt("glas", "#0b1014", .93f, 0, x => { Stoffe.Durchsichtig(x, .62f); Seiten(x); });
            foreach (var (n, f, deck) in new[] { ("klarglas", "#dfe6e6", .20f), ("rotglas", "#5a0604", .88f) }) Stoffe.Glatt(n, f, .93f, 0, x => { Stoffe.Durchsichtig(x, deck); Seiten(x); });  // Scheinwerfer, Rückleuchten
            Stoffe.Glatt("glas_hell", "#10161a", .93f, 0, x => { Stoffe.Durchsichtig(x, .34f); Seiten(x); });
            Stoffe.Glatt("lampen", "#e6d2a6", .9f, 0, x => { x.SetFloat("_Metallic", 0); Stoffe.Leuchtet(x, new Color(1, .72f, .38f), 1500); });
            Stoffe.Glatt("nadel", "#ff4a1c", .4f, 0, x => Stoffe.Leuchtet(x, new Color(1, .22f, .06f), 1800));
            Stoffe.Glatt("licht_weiss", "#fff2dc", .5f, 0, x => Stoffe.Leuchtet(x, new Color(1, .82f, .58f), 90000));
            Stoffe.Lit("handschuh", Stoffe.Bib("innen", "leder"), .06f, new Color(.09f, .085f, .08f), .1f, .4f);
            Stoffe.Lit("jacke", Stoffe.Bib("innen", "leder"), .09f, new Color(.42f, .26f, .15f), .1f, .4f);
            Stoffe.Fertig(Stoffe.Neu("spiegelbild", "HDRP/Unlit"));
            Stoffe.Glatt("ruecklicht", "#6a0c08", .85f, 0, x => { x.SetFloat("_Metallic", 0); Stoffe.Leuchtet(x, new Color(1, .06f, .03f), 5000); });
            Stoffe.Glatt("licht_rot", "#ff3018", .5f, 0, x => Stoffe.Leuchtet(x, new Color(1, .10f, .04f), 30000));
            Stoffe.Glatt("licht_fenster", "#ffcf8a", .5f, 0, x => Stoffe.Leuchtet(x, new Color(1, .60f, .26f), 5200));
            Stoffe.Glatt("birne", "#ffd9a0", .5f, 0, x => Stoffe.Leuchtet(x, new Color(1, .62f, .26f), 26000));
            Stoffe.Glatt("dunkel", "#0a0908", .15f);
            Stoffe.Glatt("rakete", "#7d2a1c", .5f, .1f);

            // Arenaboden: rissiger Asphalt, Öl, Kies, angewehter Sand nach Maske (140 × 140 m)
            var maske = Stoffe.Tex(BILDER + "arena_maske.png", linear: true, klemmen: true);
            Stoffe.Schichten("arenaboden", maske,
                (Stoffe.Bib("stadt", "asphalt_alt"), 5.5f, new Color(.66f, .60f, .55f), 0, .55f, 1.5f),
                (Stoffe.Bib("gelaende", "sand"), 3.4f, new Color(.80f, .62f, .46f), 0, .22f, 1.3f),
                (Stoffe.Bib("stadt", "strasse_flicken"), 4.5f, new Color(.24f, .215f, .20f), .15f, .66f, 1),
                (Stoffe.Bib("stadt", "kies_parkplatz"), 3.2f, new Color(.70f, .60f, .50f), 0, .3f, 1.4f));
            Stoffe.Lit("hofboden", Stoffe.Bib("gelaende", "erde_trocken"), 9, new Color(.44f, .37f, .32f), 0, .22f, 1);
            var spuren = Stoffe.Tex(BILDER + "spuren.png", klemmen: true);
            Stoffe.Decal("spuren", spuren, null, Color.white, .18f, .9f);

            Rauch("derby_rauch", new Color(.10f, .09f, .085f));
            Rauch("derby_dampf", new Color(.42f, .39f, .36f));
            var fe = Stoffe.Neu("derby_feuer", "Basis/Feuer");
            fe.SetTexture("_Bild", Stoffe.Tex("Assets/Spiele/haeuserkampf/Texturen/feuer.png", linear: true, klemmen: true));
            EditorUtility.SetDirty(fe);
        }
        static void Rauch(string n, Color c)
        {
            var x = Stoffe.Neu(n, "Basis/Rauch");
            x.SetTexture("_Bild", Stoffe.Tex("Assets/Spiele/haeuserkampf/Texturen/rauch.png", linear: true, klemmen: true));
            x.SetColor("_Farbe", c);
            EditorUtility.SetDirty(x);
        }

        // ---------- Werkzeug ----------
        public static Quaternion Dreh(float x, float y, float z) => Quaternion.Euler(x, y, z);
        /// Aufgeschweißte Platte: g = Breite, Höhe, Dicke (Vorderseite +Z), Schrauben am Rand
        public static void Platte(Netz n, string mat, Vector3 ort, Vector3 g, Quaternion dreh, int schrauben = 3)
        {
            n.Push(Matrix4x4.TRS(ort, dreh, Vector3.one));
            var alt = n.versatz;
            n.versatz = new Vector2(ort.x * 3.7f + ort.z * 1.3f, ort.y * 2.9f);
            n.Kasten(mat, default, g, .006f);
            n.versatz = alt;
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < schrauben; i++)
                {
                    float x = schrauben == 1 ? 0 : Mathf.Lerp(-g.x / 2 + .035f, g.x / 2 - .035f, i / (schrauben - 1f));
                    var p = new Vector3(x, s * (g.y / 2 - .035f), g.z / 2);
                    n.Rohr("stahl", p - Vector3.forward * .004f, p + Vector3.forward * .012f, .013f, .011f, 6, true);
                }
            n.Pop();
        }
        /// Rohrrahmen durch Punkte
        public static void Rohre(Netz n, string mat, float r, params Vector3[] p)
        {
            for (int i = 0; i < p.Length - 1; i++) n.Rohr(mat, p[i], p[i + 1], r, -1, 8, true);
        }
        /// Links und rechts gleich
        public static void Beide(System.Action<float> f) { f(-1); f(1); }
        public static void Stachel(Netz n, Vector3 p, Vector3 richtung, float l, float r = .035f) => n.Rohr("stahl", p, p + richtung.normalized * l, r, .003f, 6, true);
        /// Viereck a-b-d-e mit weichem Übergang: na an a und b, nb an d und e
        public static void Woelbung(Netz n, string mat, Vector3 a, Vector3 b, Vector3 d, Vector3 e, Vector3 na, Vector3 nb, Rect? r = null)
        {
            Vector2? U(float x, float y) => r is { } q ? new Vector2(q.x + q.width * x, q.y + q.height * y) : null;
            int i = n.Ecke(a, na, U(0, 0)), j = n.Ecke(b, na, U(0, 1)), k = n.Ecke(d, nb, U(1, 1)), l = n.Ecke(e, nb, U(1, 0));
            if (Vector3.Dot(Vector3.Cross(b - a, d - a), na + nb) >= 0) { n.Dreieck(mat, i, j, k); n.Dreieck(mat, i, k, l); }
            else { n.Dreieck(mat, i, k, j); n.Dreieck(mat, i, l, k); }
        }
        /// Reifen als Ring, Achse = Y
        public static void Reifen(Netz n, string mat, Vector3 m, float aussen, float hoch, int seg = 14)
        {
            float r = hoch / 2, R = aussen - r;
            var q = new[] { new Vector2(-.75f * r, -.55f * r), new Vector2(-.1f * r, -r), new Vector2(.75f * r, -.85f * r), new Vector2(r, 0), new Vector2(.75f * r, .85f * r), new Vector2(-.1f * r, r), new Vector2(-.75f * r, .55f * r) };
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2 / seg, b = (i + 1) * Mathf.PI * 2 / seg;
                Vector3 A = new(Mathf.Cos(a), 0, Mathf.Sin(a)), B = new(Mathf.Cos(b), 0, Mathf.Sin(b));
                for (int k = 0; k < q.Length - 1; k++)
                {
                    Vector3 P(Vector3 w, Vector2 s) => m + w * (R + s.x) + Vector3.up * s.y;
                    var d = q[k + 1] - q[k];
                    Vector3 na = (A * d.y - Vector3.up * d.x).normalized, nb = (B * d.y - Vector3.up * d.x).normalized;
                    Woelbung(n, mat, P(A, q[k]), P(A, q[k + 1]), P(B, q[k + 1]), P(B, q[k]), na, nb);
                }
            }
        }
        /// Ausschnitt eines Banners (0 … 15) aus der Tafel
        public static Rect Banner(int i) => new(i % 2 * .5f + .002f, 1 - (i / 2 + 1) / 8f + .002f, .496f, 1 / 8f - .004f);
        /// Bannerfläche: Mitte, Breite, Höhe, Vorderseite nach vorn (+Z der Drehung)
        public static void Tafel(Netz n, string mat, int nr, Vector3 m, float b, float h, Quaternion dreh)
        {
            n.Push(Matrix4x4.TRS(m, dreh, Vector3.one));
            var r = Banner(nr);
            // von vorn gesehen liegt links bei +X
            var spiegel = new Rect(r.xMax, r.yMin, -r.width, r.height);
            n.Flaeche(mat, new(-b / 2, -h / 2, 0), new(-b / 2, h / 2, 0), new(b / 2, h / 2, 0), new(b / 2, -h / 2, 0), Vector3.forward, spiegel);
            n.Pop();
        }
    }
}
