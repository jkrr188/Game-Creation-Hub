using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Sternensprung
{
    /// Leuchtende Vierecke, Rausch- und Wolkenbilder, Lampen
    public static partial class SternBild
    {
        static Texture2D rauschen, ballen;
        static Mesh viereck;

        static void SchattenMaterialien()
        {
            viereck = null;
            rauschen = Bild("rauschen", 512, 512, (x, y) =>
            {
                float u = x / 512f, v = y / 512f;
                float bu = Rausch.Buckel(u, v, 5, 2) * .56f + Rausch.Buckel(u, v, 11, 4) * .28f + Rausch.Buckel(u, v, 23, 6) * .16f;
                return new Color(bu, Rausch.KachelFbm(u, v, 6, 6, 8), Rausch.KachelFbm(u, v, 3, 3, 12), 1);
            }, linear: true);
            ballen = Bild("ballen", 1024, 1024, Ballen, linear: true, klemmen: true);
            Material S(string n, float art, float dreht, string farbe, float hell, float deckt = 0, float weich = .4f, float licht = 0)
            {
                var m = Stoffe.Neu(n, "Sternensprung/Schein");
                m.SetTexture("_Bild", rauschen);
                var c = Stoffe.Hex(farbe).linear * hell;
                c.a = 1;
                m.SetColor("_Farbe", c);
                m.SetFloat("_Art", art);
                m.SetFloat("_Dreht", dreht);
                m.SetFloat("_Deckt", deckt);
                m.SetFloat("_Weich", weich);
                m.SetFloat("_Licht", licht);
                EditorUtility.SetDirty(m);
                return m;
            }
            S("st_portal", 2, 0, "#ffffff", 1.5f, .35f);
            S("st_schleier", 6, 0, "#ffffff", 1.1f, .55f, .1f);
            S("st_wasser", 3, 0, "#ffffff", 1, 1, 2, 1);
            S("st_strahl", 4, 0, "#ffd9a0", .11f, 0, 6);
            S("st_strahl_nacht", 4, 0, "#9fb8ff", .06f, 0, 6);
            S("st_funkeln", 1, 1, "#fff0c8", 2.4f);
            S("st_teil_funke", 1, 0, "#ffe9b0", 2.2f, 0, .1f);
            S("st_teil_schein", 0, 0, "#ffffff", 1.6f, 0, .1f);
            S("st_teil_ring", 5, 0, "#fff3dc", 1.1f, 0, .02f);
            var w = Stoffe.Neu("st_staub", "Basis/Staub");
            w.SetTexture("_Bild", ballen);
            w.SetColor("_Farbe", new Color(.96f, .9f, .84f));
            w.SetFloat("_Dichte", .85f);
            w.SetFloat("_Nah", .8f);
            w.SetFloat("_Glut", .6f);
            EditorUtility.SetDirty(w);
        }

        /// Vier Wolkenballen in einem Bild: RG = Wölbung, B = Dicke, A = Deckung
        static Color Ballen(int x, int y)
        {
            int feld = x / 512 + y / 512 * 2;
            float u = (x % 512 + .5f) / 256 - 1, v = (y % 512 + .5f) / 256 - 1;
            var kugeln = BALLEN[feld];
            float hoch = 0;
            Vector2 n = default;
            // Kugeln weich verschmelzen: Höhe über der Bildebene, Steigung daraus
            float H(float a, float b)
            {
                float s = 0;
                foreach (var k in kugeln)
                {
                    float d = 1 - ((a - k.x) * (a - k.x) + (b - k.y) * (b - k.y)) / (k.z * k.z);
                    if (d > 0) s += Mathf.Pow(Mathf.Sqrt(d) * k.z, 5);
                }
                float h = Mathf.Pow(s, .2f);
                return h * (1 + .5f * (Rausch.Fbm(new Vector3(a * 6 + feld * 9, b * 6, 2), 4) - .5f)) - .10f * Rausch.Fbm(new Vector3(a * 11, b * 11, 7 + feld), 3);
            }
            hoch = H(u, v);
            const float e = .012f;
            n = new Vector2(H(u - e, v) - H(u + e, v), H(u, v - e) - H(u, v + e)) / (2 * e);
            n /= Mathf.Sqrt(1 + n.sqrMagnitude);
            float rand = Mathf.Clamp01((1 - Mathf.Max(Mathf.Abs(u), Mathf.Abs(v))) * 9), a0 = Mathf.Clamp01((hoch - .03f) * 5.5f);
            return new Color(n.x * .5f + .5f, n.y * .5f + .5f, Mathf.Clamp01(hoch * 1.6f), a0 * a0 * (3 - 2 * a0) * rand);
        }
        static readonly Vector3[][] BALLEN = Enumerable.Range(0, 4).Select(f =>
        {
            var z = new Zufall(40 + f);
            return Enumerable.Range(0, 11).Select(i =>
            {
                float x = z.Z(-.6f, .6f), r = z.Z(.16f, .34f) * (1.15f - Mathf.Abs(x));
                return new Vector3(x, -.28f + z.Z(0, .5f) * (1 - Mathf.Abs(x) * 1.3f), r);
            }).ToArray();
        }).ToArray();

        // ---------- Vierecke ----------
        static Mesh Viereck()
        {
            if (viereck) return viereck;
            viereck = VierecksNetz("Viereck", new[] { (Vector3.zero, Vector3.right * .5f, Vector3.up * .5f, Color.white) });
            return viereck;
        }
        /// Vierecke aus Mitte und halben Achsen, UV 0…1, Farbe je Viereck
        static Mesh VierecksNetz(string n, IList<(Vector3 m, Vector3 x, Vector3 y, Color c)> l, float puffer = 0)
        {
            var v = new List<Vector3>();
            var u = new List<Vector2>();
            var c = new List<Color>();
            var t = new List<int>();
            foreach (var (m, x, y, f) in l)
            {
                int o = v.Count;
                v.AddRange(new[] { m - x - y, m + x - y, m + x + y, m - x + y });
                u.AddRange(new[] { new Vector2(0, 0), new(1, 0), new(1, 1), new(0, 1) });
                for (int i = 0; i < 4; i++) c.Add(f);
                t.AddRange(new[] { o, o + 2, o + 1, o, o + 3, o + 2 });
            }
            var q = new Mesh { name = n };
            q.SetVertices(v);
            q.SetUVs(0, u);
            q.SetColors(c);
            q.SetTriangles(t, 0);
            q.RecalculateNormals();
            q.RecalculateBounds();
            if (puffer > 0) { var b = q.bounds; b.Expand(puffer); q.bounds = b; }
            return Lege(q);
        }
        static Material ScheinStoff(string farbe, float hell)
        {
            string n = $"st_schein_{farbe.Trim('#')}_{Mathf.RoundToInt(hell * 100)}";
            if (Stoffe.Gibt(n)) return Stoffe.Hol(n);
            var m = Stoffe.Neu(n, "Sternensprung/Schein");
            m.SetTexture("_Bild", rauschen);
            var c = Stoffe.Hex(farbe).linear * hell;
            c.a = 1;
            m.SetColor("_Farbe", c);
            m.SetFloat("_Art", 0);
            m.SetFloat("_Dreht", 1);
            EditorUtility.SetDirty(m);
            return m;
        }
        static GameObject Leuchte(Transform e, string name, Vector3 p, Vector2 g, Material m)
        {
            // Tiefe 0,5: der Rahmen des Objekts bleibt auch gedreht groß genug
            var o = Setze(e, name, Viereck(), new[] { m }, false);
            o.transform.localPosition = p;
            o.transform.localScale = new(g.x, g.y, 1);
            var r = o.GetComponent<MeshRenderer>();
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return o;
        }
        static void Schein(Transform e, Vector3 p, float g, string farbe, float hell) => Leuchte(e, "Schein", p, new(g, g), ScheinStoff(farbe, hell));
        static void Funkeln(Transform e, float g) => Leuchte(e, "Funkeln", Vector3.zero, new(g * 3, g * 3), Stoffe.Hol("st_funkeln"));
        static GameObject SchattenViereck(Transform e, string n, Vector3 p, Vector2 g, string mat)
        {
            var netz = VierecksNetz(n, new[] { (Vector3.zero, Vector3.right * g.x / 2, Vector3.up * g.y / 2, Color.white) });
            var o = Setze(e, n, netz, new[] { Stoffe.Hol(mat) }, false);
            o.transform.localPosition = p;
            return o;
        }
        static void Lampe(GameObject o, Color c, float weit)
        {
            var hd = o.AddHDLight(LightType.Point);
            var l = o.GetComponent<Light>();
            l.color = c;
            l.lightUnit = LightUnit.Candela;
            l.intensity = 900;
            l.range = weit;
            l.shadows = LightShadows.None;
            hd.fadeDistance = 70;
        }
    }
}
