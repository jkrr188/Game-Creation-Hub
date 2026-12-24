using System.Collections.Generic;
using UnityEngine;

namespace Spiele.Inselreiche
{
    /// <summary>Kleiner Netzbaukasten für das Brett. Vorderseite ist, wo Cross(b-a, c-a) hinzeigt.</summary>
    public sealed class BrettNetz
    {
        public readonly List<Vector3> ecken = new List<Vector3>(), normalen = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<List<int>> teile = new List<List<int>>();
        /// <summary>Wird auf alle neuen Formen angewendet.</summary>
        public Matrix4x4 lage = Matrix4x4.identity;
        public int teil;

        public BrettNetz(int anzahl = 1) { for (int i = 0; i < anzahl; i++) teile.Add(new List<int>()); }
        List<int> Ziel { get { while (teile.Count <= teil) teile.Add(new List<int>()); return teile[teil]; } }
        public int Dreiecke { get { int n = 0; foreach (var t in teile) n += t.Count / 3; return n; } }

        public int Ecke(Vector3 p, Vector3 n, Vector2 u) { ecken.Add(p); normalen.Add(n); uv.Add(u); return ecken.Count - 1; }
        public void Dreieck(int a, int b, int c) { var z = Ziel; z.Add(a); z.Add(b); z.Add(c); }
        /// <summary>Dreieck, das sicher nach oben oder in Richtung der Normalen seiner ersten Ecke zeigt.</summary>
        public void DreieckRichtig(int a, int b, int c)
        {
            if (Vector3.Dot(Vector3.Cross(ecken[b] - ecken[a], ecken[c] - ecken[a]), normalen[a] + normalen[b] + normalen[c]) < 0f) Dreieck(a, c, b); else Dreieck(a, b, c);
        }

        /// <summary>Ebenes Vieleck (konvex) mit harter Kante; aussen = grobe Richtung der Vorderseite.</summary>
        public void Flaeche(Vector3 aussen, params Vector3[] p)
        {
            for (int i = 0; i < p.Length; i++) p[i] = lage.MultiplyPoint3x4(p[i]);
            aussen = lage.MultiplyVector(aussen);
            Vector3 n = Vector3.zero;
            for (int i = 2; i < p.Length; i++) n += Vector3.Cross(p[i - 1] - p[0], p[i] - p[0]);
            bool um = Vector3.Dot(n, aussen) < 0f;
            n = (um ? -n : n).normalized;
            Vector3 u = Mathf.Abs(n.y) > 0.9f ? Vector3.right : Vector3.Cross(Vector3.up, n).normalized, v = Vector3.Cross(n, u);
            int s = ecken.Count;
            foreach (Vector3 q in p) Ecke(q, n, new Vector2(Vector3.Dot(q, u), Vector3.Dot(q, v)));
            for (int i = 2; i < p.Length; i++) if (um) Dreieck(s, s + i, s + i - 1); else Dreieck(s, s + i - 1, s + i);
        }

        /// <summary>Beide Seiten sichtbar (Blätter, Tuch).</summary>
        public void Blatt(params Vector3[] p)
        {
            Vector3 n = Vector3.Cross(p[1] - p[0], p[2] - p[0]);
            Flaeche(n, (Vector3[])p.Clone());
            Flaeche(-n, (Vector3[])p.Clone());
        }

        public void Quader(Vector3 mitte, Vector3 g)
        {
            Vector3 h = g * 0.5f;
            for (int a = 0; a < 3; a++)
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 n = Vector3.zero, u = Vector3.zero, v = Vector3.zero;
                    n[a] = s; u[(a + 1) % 3] = h[(a + 1) % 3]; v[(a + 2) % 3] = h[(a + 2) % 3];
                    Vector3 m = mitte + Vector3.Scale(n, h);
                    Flaeche(n, m - u - v, m + u - v, m + u + v, m - u + v);
                }
        }

        /// <summary>Satteldach: First entlang X.</summary>
        public void Dach(Vector3 mitteUnten, float lang, float breit, float hoch)
        {
            Vector3 x = Vector3.right * lang * 0.5f, z = Vector3.forward * breit * 0.5f, f = Vector3.up * hoch, m = mitteUnten;
            Flaeche(new Vector3(0, 1, 1), m - x + z, m + x + z, m + x + f, m - x + f);
            Flaeche(new Vector3(0, 1, -1), m - x - z, m + x - z, m + x + f, m - x + f);
            Flaeche(Vector3.right, m + x - z, m + x + z, m + x + f);
            Flaeche(Vector3.left, m - x - z, m - x + z, m - x + f);
            Flaeche(Vector3.down, m - x - z, m + x - z, m + x + z, m - x + z);
        }

        /// <summary>Kegelstumpf mit weichem Mantel, oben = 0 gibt eine Spitze. achse = Richtung der Länge.</summary>
        public void Rund(Vector3 fuss, Vector3 kopf, float unten, float oben, int seiten = 10, bool deckel = true)
        {
            Vector3 a = (kopf - fuss).normalized, u = Vector3.Cross(a, Mathf.Abs(a.y) > 0.9f ? Vector3.forward : Vector3.up).normalized, v = Vector3.Cross(a, u);
            float hoch = (kopf - fuss).magnitude, neig = (unten - oben) / Mathf.Max(0.0001f, hoch);
            int s = ecken.Count;
            for (int i = 0; i <= seiten; i++)
            {
                float w = i * Mathf.PI * 2f / seiten;
                Vector3 r = u * Mathf.Cos(w) + v * Mathf.Sin(w), n = lage.MultiplyVector(r + a * neig).normalized;
                Ecke(lage.MultiplyPoint3x4(fuss + r * unten), n, new Vector2(w * unten, 0f));
                Ecke(lage.MultiplyPoint3x4(kopf + r * oben), n, new Vector2(w * unten, hoch));
            }
            for (int i = 0; i < seiten; i++)
            {
                int k = s + i * 2;
                DreieckRichtig(k, k + 1, k + 2);
                if (oben > 0.0001f) DreieckRichtig(k + 2, k + 1, k + 3);
            }
            if (!deckel) return;
            Kreis(fuss, u, v, unten, seiten, -a);
            if (oben > 0.0001f) Kreis(kopf, u, v, oben, seiten, a);
        }

        void Kreis(Vector3 m, Vector3 u, Vector3 v, float r, int seiten, Vector3 n)
        {
            var p = new Vector3[seiten];
            for (int i = 0; i < seiten; i++) { float w = i * Mathf.PI * 2f / seiten; p[i] = m + (u * Mathf.Cos(w) + v * Mathf.Sin(w)) * r; }
            Flaeche(n, p);
        }

        public void Kugel(Vector3 m, Vector3 r, int seiten = 10, int ringe = 6)
        {
            int s = ecken.Count;
            for (int j = 0; j <= ringe; j++)
                for (int i = 0; i <= seiten; i++)
                {
                    float w = i * Mathf.PI * 2f / seiten, h = j * Mathf.PI / ringe;
                    var n = new Vector3(Mathf.Sin(h) * Mathf.Cos(w), Mathf.Cos(h), Mathf.Sin(h) * Mathf.Sin(w));
                    Ecke(lage.MultiplyPoint3x4(m + Vector3.Scale(n, r)), lage.MultiplyVector(new Vector3(n.x / r.x, n.y / r.y, n.z / r.z)).normalized, new Vector2(w, h));
                }
            for (int j = 0; j < ringe; j++)
                for (int i = 0; i < seiten; i++)
                {
                    int a = s + j * (seiten + 1) + i, b = a + seiten + 1;
                    if (j > 0) DreieckRichtig(a, a + 1, b);
                    if (j < ringe - 1) DreieckRichtig(a + 1, b + 1, b);
                }
        }

        /// <summary>Band zwischen zwei gleich langen Punktreihen, Vorderseite oben, dazu die Rückseite, wenn beide = true.</summary>
        public void Band(IList<Vector3> links, IList<Vector3> rechts, bool zu, bool beide = false)
        {
            int n = links.Count, s = ecken.Count;
            float weg = 0f;
            for (int i = 0; i < n; i++)
            {
                if (i > 0) weg += (links[i] - links[i - 1]).magnitude;
                Ecke(links[i], Vector3.up, new Vector2(weg, 0f)); Ecke(rechts[i], Vector3.up, new Vector2(weg, 1f));
            }
            for (int i = 0; i < (zu ? n : n - 1); i++)
            {
                int a = s + i * 2, b = s + (i + 1) % n * 2;
                Viereck(a, a + 1, b + 1, b, beide);
            }
        }

        void Viereck(int a, int b, int c, int d, bool beide)
        {
            int z = Ziel.Count;
            DreieckRichtig(a, b, c); DreieckRichtig(a, c, d);
            if (!beide) return;
            int e = Ziel.Count;
            for (int i = z; i < e; i += 3) Dreieck(Ziel[i], Ziel[i + 2], Ziel[i + 1]);
        }

        public Mesh Mache(string name, bool tangenten = true, bool dynamisch = false)
        {
            var m = new Mesh { name = name };
            if (ecken.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            if (dynamisch) m.MarkDynamic();
            m.SetVertices(ecken); m.SetNormals(normalen); m.SetUVs(0, uv);
            m.subMeshCount = teile.Count;
            for (int i = 0; i < teile.Count; i++) m.SetTriangles(teile[i], i, false);
            m.RecalculateBounds();
            if (tangenten && ecken.Count > 0) m.RecalculateTangents();
            return m;
        }

        // ---------- Rauschen ----------

        static float Streu(int x, int y, int s)
        {
            unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + s * 1274126177); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777215f; }
        }

        /// <summary>Weiches Rauschen von -1 bis 1.</summary>
        public static float Rausch(float x, float y, int s = 0)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * fx * (fx * (fx * 6f - 15f) + 10f); fy = fy * fy * fy * (fy * (fy * 6f - 15f) + 10f);
            float a = Streu(ix, iy, s), b = Streu(ix + 1, iy, s), c = Streu(ix, iy + 1, s), d = Streu(ix + 1, iy + 1, s);
            return (a + (b - a) * fx + (c - a) * fy + (a - b - c + d) * fx * fy) * 2f - 1f;
        }

        public static float Rausch3(float x, float y, int s = 0) => (Rausch(x, y, s) + 0.5f * Rausch(x * 2.03f + 7.1f, y * 2.03f - 3.3f, s + 1) + 0.25f * Rausch(x * 4.1f - 1.7f, y * 4.1f + 9.2f, s + 2)) / 1.75f;
        /// <summary>Kachelndes Rauschen -1 bis 1: u, v von 0 bis 1, zahl = Zellen je Kachel.</summary>
        public static float Kachel(float u, float v, int zahl, int s)
        {
            float x = u * zahl, y = v * zahl; int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y); float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            int x0 = (ix % zahl + zahl) % zahl, y0 = (iy % zahl + zahl) % zahl, x1 = (x0 + 1) % zahl, y1 = (y0 + 1) % zahl;
            float a = Streu(x0, y0, s), b = Streu(x1, y0, s), c = Streu(x0, y1, s), d = Streu(x1, y1, s);
            return (a + (b - a) * fx + (c - a) * fy + (a - b - c + d) * fx * fy) * 2f - 1f;
        }

        /// <summary>Scharfe Grate, 0 bis 1.</summary>
        public static float Grat(float x, float y, int s = 0) { float a = 1f - Mathf.Abs(Rausch(x, y, s)), b = 1f - Mathf.Abs(Rausch(x * 2.1f + 5f, y * 2.1f, s + 3)); return (a * a + 0.5f * b * b) / 1.5f; }

        public static float Weich(float von, float bis, float x) { float t = Mathf.Clamp01((x - von) / (bis - von)); return t * t * (3f - 2f * t); }
    }
}
