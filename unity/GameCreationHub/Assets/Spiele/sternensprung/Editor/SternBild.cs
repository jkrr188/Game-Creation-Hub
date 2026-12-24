using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sternensprung
{
    /// Aussehen von „Sternensprung“: warmer Animationsfilm. Hier stehen Farben, Materialien und die gemeinsamen Helfer,
    /// Bausteine in SternBildInsel/-Teile, Figur in SternBildPip, Himmel und Ferne in SternBildWelt, Teilchen in SternBildEffekte.
    /// Voraussetzung wie bei allen Spielen: Stoffe.Neustart(…) lief vorher
    public static partial class SternBild
    {
        const string ORDNER = "Assets/Spiele/sternensprung";
        /// Farben der Palette (Spalten). Unten in jeder Spalte dunkel, oben hell: so bekommt jedes Blatt einen Verlauf
        enum F
        {
            Gras1, Gras2, Gras3, GrasGelb, Laub1, Laub2, Laub3, Tanne, Bluete1, Bluete2, Bluete3, Stamm, Wurzel, Ranke, Weiss, Creme,
            Gelb, Orange, Rot, Pink, Lila, Blau, Tuerkis, Pilz, Gold, Dunkel, Stein, Mond, Tanne2, Moos, Herbst, Schwarz
        }
        static readonly (string dunkel, string hell)[] FARBEN =
        {
            ("#2f7a30", "#97d84c"), ("#377f30", "#b2e256"), ("#2b7038", "#7acb58"), ("#5a8a2a", "#e6e46c"), ("#1d5a34", "#74c94e"), ("#2c6a2a", "#a3d84f"), ("#154a33", "#4fae58"),
                ("#0f3d38", "#3f9a6a"),
            ("#b8487a", "#ffc3d8"), ("#a83c7c", "#ff9fc6"), ("#c4617e", "#ffe0e6"), ("#4a2a1c", "#a8714a"), ("#573522", "#b98a5c"), ("#27592a", "#7fbf4e"), ("#cfc3b6", "#fffaf0"),
                ("#c79a6a", "#ffe9c6"),
            ("#e09a12", "#ffe45c"), ("#c8501a", "#ffad4a"), ("#8f1f28", "#ff5a4c"), ("#a82a6a", "#ff86b8"), ("#54309a", "#b795ff"), ("#1f4aa8", "#6cc0ff"), ("#0f7a86", "#7af0dc"),
                ("#9c1f2e", "#ff6a4e"),
            ("#a8660e", "#ffd75a"), ("#241a2c", "#4a3a52"), ("#7d6a66", "#dccbb6"), ("#8a9cc8", "#f4f6ff"), ("#17513f", "#6fc07c"), ("#33591f", "#9dbb45"), ("#a84a18", "#ffc04a"),
                ("#0b0a10", "#2a2732"),
        };
        static float U(F f) => ((int)f + .5f) / 32;
        static Vector2 P(F f, float hell = .8f) => new(U(f), Mathf.Clamp(hell, .03f, .97f));
        static readonly F[] GRAESER = { F.Gras1, F.Gras2, F.Gras1, F.Gras3, F.GrasGelb };
        static readonly F[] BLUMEN = { F.Weiss, F.Gelb, F.Pink, F.Lila, F.Orange, F.Blau };

        static NetzLager lager;
        static int laufend;

        // ---------- Materialien ----------
        /// Beim ersten Aufruf nach Stoffe.Neustart alles anlegen
        static void Bereit()
        {
            if (Stoffe.Gibt("st_bunt") && lager) return;
            string p = $"{Stoffe.Aus}/Netze/sternbild.asset";
            AssetDatabase.DeleteAsset(p);
            lager = ScriptableObject.CreateInstance<NetzLager>();
            AssetDatabase.CreateAsset(lager, p);
            laufend = 0;
            sternNetz = muenzNetz = null;

            var pal = Bild("palette", 512, 64, (x, y) =>
            {
                var (a, b) = FARBEN[x / 16];
                return Color.Lerp(Stoffe.Hex(a), Stoffe.Hex(b), Mathf.Pow((y + .5f) / 64, .8f));
            }, klemmen: true);
            var bunt = new Stoffe.Satz { farbe = pal };
            Stoffe.Lit("st_bunt", bunt, 1, Color.white, 0, .28f);
            Stoffe.Lit("st_glanz", bunt, 1, Color.white, 0, .82f, 1, m => { m.SetFloat("_CoatMask", .6f); });
            Stoffe.Lit("st_blatt", bunt, 1, Color.white, 0, .22f, 1, m =>
            {
                m.SetFloat("_DoubleSidedEnable", 1);
                m.SetFloat("_DoubleSidedNormalMode", 2);
            });

            var fleck = Bild("flecken", 512, 512, (x, y) => // R = Helligkeit, G und A = Normale (flach), B = Glätte
            {
                float u = x / 512f, v = y / 512f, h = Rausch.KachelFbm(u, v, 5, 5, 3) * .7f + Rausch.Buckel(u, v, 9, 5) * .3f;
                return new Color(Mathf.Clamp01(.5f + (h - .5f) * .9f), .5f, .5f, .5f);
            }, linear: true);

            Gemalt("st_gras", "#3d8f35", "#93cf48", "#d9dd5c", "gelaende", "gras_kurz", 2.6f, .28f, .9f, fleck);
            Gemalt("st_erde", "#5f3524", "#9a5f3b", "#c98a56", "gelaende", "erde_trocken", 2, .22f, 1.2f, fleck);
            Gemalt("st_fels", "#7d5a57", "#b98872", "#e6bd98", "gelaende", "fels", 3.5f, .3f, 1.4f, fleck);
            Gemalt("st_fels2", "#66474e", "#94706e", "#bd968a", "gelaende", "fels", 3.1f, .3f, 1.4f, fleck);
            Gemalt("st_band", "#c08a66", "#e8c096", "#fbe3bd", "gelaende", "fels", 2.2f, .35f, 1, fleck);
            Gemalt("st_stein", "#a99480", "#d8c6ab", "#f3e7cf", "stadt", "beton_roh", 2.4f, .42f, .8f, fleck);
            Gemalt("st_stein2", "#7a6a72", "#a08f90", "#c4b3a8", "stadt", "beton_roh", 2.1f, .4f, .9f, fleck);
            Gemalt("st_lehm", "#b0582c", "#e88f4c", "#ffc67e", "gelaende", "lehm_rissig", 1.6f, .3f, 1.5f, fleck);
            Holz("st_holz", "laminat", "#ffd6a0");
            Holz("st_holz2", "eiche_dielen", "#f2b78a");

            Stoffe.Glatt("st_lack", "#3f86d8", .72f, 0, m => { m.SetFloat("_CoatMask", .9f); });
            Stoffe.Glatt("st_kante", "#ffb81f", .68f, 0, m => { m.SetFloat("_CoatMask", .7f); });
            Stoffe.Glatt("st_gold", "#ffc24a", .8f, 1);
            Stoffe.Glatt("st_stahl", "#cdd4dc", .84f, 1);
            Stoffe.Glatt("st_rot", "#e2342f", .62f, 0, m => { m.SetFloat("_CoatMask", .6f); });
            Stoffe.Glatt("st_weiss", "#f6efe2", .5f);
            Stoffe.Glatt("st_gummi", "#ff4f8b", .6f, 0, m => { m.SetFloat("_CoatMask", .5f); });
            Stoffe.Glatt("st_stoff_aus", "#efe4cf", .2f, 0, Doppelt);
            Stoffe.Glatt("st_stoff_an", "#2fd07a", .25f, 0, m => { Doppelt(m); Glimmt(m, "#2fd07a", .25f); });
            Stoffe.Glatt("st_stern", "#ffc21a", .78f, .25f, m => { m.SetFloat("_CoatMask", .8f); Glimmt(m, "#ff9d0a", .42f); });
            Stoffe.Glatt("st_kristall", "#6fe9ff", .92f, 0, m => { m.SetFloat("_CoatMask", 1); Glimmt(m, "#33cfff", .75f); });
            Stoffe.Glatt("st_lampe", "#ffd68a", .6f, 0, m => { Glimmt(m, "#ffb347", 2.4f); });
            Stoffe.Lit("st_gurt", new Stoffe.Satz { farbe = Bild("gurt", 256, 256, Pfeil) }, 1, Color.white, 0, .45f);
            SchattenMaterialien();
        }
        static void Doppelt(Material m) { m.SetFloat("_DoubleSidedEnable", 1); m.SetFloat("_DoubleSidedNormalMode", 0); }
        /// Eigenes Leuchten, das bei jeder Belichtung gleich hell bleibt (Gewicht 0 = schon belichtet)
        static void Glimmt(Material m, string farbe, float staerke)
        {
            m.SetFloat("_UseEmissiveIntensity", 0);
            m.SetColor("_EmissiveColor", Stoffe.Hex(farbe).linear * staerke);
            m.SetFloat("_EmissiveExposureWeight", 0);
        }
        /// Gemalte Farbe aus drei Tönen, feine Oberfläche aus der Textur-Bibliothek, große Flecken über UV1
        static void Gemalt(string n, string dunkel, string mittel, string hell, string gruppe, string id, float kachel, float glatt, float normal, Texture2D fleck)
        {
            Color a = Stoffe.Hex(dunkel), b = Stoffe.Hex(mittel), c = Stoffe.Hex(hell);
            int s = n.Sum(q => q);
            var bild = Bild(n, 512, 512, (x, y) =>
            {
                float u = x / 512f, v = y / 512f;
                float w = Rausch.KachelFbm(u, v, 6, 5, s) * .75f + Rausch.Buckel(u + .03f * Rausch.Kachel(u, v, 8, s), v, 14, s) * .25f;
                w = Mathf.Clamp01((w - .5f) * 1.9f + .5f);
                return w < .5f ? Color.Lerp(a, b, w * 2) : Color.Lerp(b, c, w * 2 - 1);
            });
            var satz = Stoffe.Bib(gruppe, id);
            satz.farbe = bild;
            Stoffe.Lit(n, satz, kachel, Color.white, glatt * .35f, glatt * 1.5f, normal, m =>
            {
                m.SetFloat("_Metallic", 0);
                m.SetTexture("_DetailMap", fleck);
                m.SetTextureScale("_DetailMap", Vector2.one / 11);
                m.SetFloat("_LinkDetailsWithBase", 0);
                m.SetFloat("_UVDetail", 1);
                m.SetColor("_UVDetailsMappingMask", new Color(0, 1, 0, 0));
                m.SetFloat("_DetailAlbedoScale", .9f);
                m.SetFloat("_DetailNormalScale", 0);
                m.SetFloat("_DetailSmoothnessScale", 0);
            });
        }
        static void Holz(string n, string id, string ton) => Stoffe.Lit(n, Stoffe.Bib("innen", id), 1.7f, Stoffe.Hex(ton), .1f, .6f, 1.2f, m => m.SetFloat("_Metallic", 0));

        /// Laufband: dunkler Gummi mit runden gelben Pfeilen in Richtung +v
        static Color Pfeil(int x, int y)
        {
            float u = Mathf.Abs(x / 255f - .5f) * 2, v = Mathf.Repeat(y / 256f + u * .32f, 1);
            float a = Mathf.Clamp01((.13f - Mathf.Abs(v - .55f)) * 28) * Mathf.Clamp01((.74f - u) * 24);
            float rille = .9f + .1f * Mathf.Sin(y / 256f * Mathf.PI * 2 * 12);
            return Color.Lerp(Stoffe.Hex("#2b2838") * rille, Stoffe.Hex("#ffc42e"), a);
        }

        /// Bild rechnen und als PNG neben die Materialien legen
        static Texture2D Bild(string n, int w, int h, System.Func<int, int, Color> f, bool linear = false, bool klemmen = false)
        {
            string p = $"{Stoffe.Aus}/Texturen/st_{n.Replace("st_", "")}.png";
            var c = new Color32[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) c[y * w + x] = f(x, y);
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false, linear);
            t.SetPixels32(c);
            File.WriteAllBytes(p, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(p);
            return Stoffe.Tex(p, linear: linear, klemmen: klemmen, strom: false);
        }

        // ---------- Netze in die Szene ----------
        static Mesh Lege(Mesh m)
        {
            m.name = $"{m.name} {laufend++}";
            AssetDatabase.AddObjectToAsset(m, lager);
            return m;
        }
        static GameObject Setze(Transform e, string name, Modell m, bool schatten = true, bool fest = false)
        {
            var netz = Lege(m.AlsMesh(name, out var mats));
            return Setze(e, name, netz, mats.Select(Stoffe.Hol).ToArray(), schatten, fest);
        }
        static GameObject Setze(Transform e, string name, Mesh netz, Material[] mats, bool schatten = true, bool fest = false)
        {
            var o = Leer(e, name);
            o.AddComponent<MeshFilter>().sharedMesh = netz;
            var r = o.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            r.shadowCastingMode = schatten ? ShadowCastingMode.On : ShadowCastingMode.Off;
            // Kulisse: feste Teile dürfen zusammengefasst und verdeckt weggelassen werden
            if (fest) GameObjectUtility.SetStaticEditorFlags(o, StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
            return o;
        }
        static GameObject Leer(Transform e, string name)
        {
            var o = new GameObject(name);
            o.transform.SetParent(e, false);
            return o;
        }
    }
}
