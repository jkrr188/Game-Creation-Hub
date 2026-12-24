using System.Collections.Generic;
using UnityEngine;

namespace Spiele.Inselreiche
{
    /// <summary>Kleiner Sammler für Netze aus Code: Prismen, Schläuche, Bänder, Ringe.</summary>
    public sealed class EffektNetz
    {
        readonly List<Vector3> orte = new List<Vector3>(), normalen = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<Color> farben = new List<Color>();
        readonly List<int> ecken = new List<int>();
        /// <summary>Wird auf alles angewendet, was danach dazukommt.</summary>
        public Matrix4x4 lage = Matrix4x4.identity;

        public int Punkt(Vector3 p, Vector3 n, Vector2 u, Color c)
        {
            orte.Add(lage.MultiplyPoint3x4(p)); normalen.Add(lage.inverse.transpose.MultiplyVector(n).normalized); uv.Add(u); farben.Add(c);
            return orte.Count - 1;
        }

        public void Dreieck(int a, int b, int c) { ecken.Add(a); ecken.Add(b); ecken.Add(c); }
        public void Viereck(int a, int b, int c, int d) { Dreieck(a, b, c); Dreieck(a, c, d); }

        /// <summary>Flaches Dreieck mit eigener Normale; außen gibt an, wohin die Vorderseite zeigt.</summary>
        public void Flach(Vector3 a, Vector3 b, Vector3 c, Vector3 aussen)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(n, aussen) < 0f) { Vector3 t = b; b = c; c = t; n = -n; }
            n = n.normalized;
            Dreieck(Punkt(a, n, new Vector2(a.x, a.z), Color.white), Punkt(b, n, new Vector2(b.x, b.z), Color.white), Punkt(c, n, new Vector2(c.x, c.z), Color.white));
        }

        /// <summary>Körper über einem Umriss in der XZ-Ebene: Seitenwand bis rand, oben ein flaches Dach mit der Spitze bei mitte (Facetten fangen Licht).</summary>
        public void Koerper(Vector2[] umriss, float rand, float spitze, Vector2? mitte = null)
        {
            Vector2 m = Vector2.zero;
            foreach (Vector2 p in umriss) m += p / umriss.Length;
            if (mitte.HasValue) m = mitte.Value;
            var s = new Vector3(m.x, spitze, m.y);
            for (int i = 0; i < umriss.Length; i++)
            {
                Vector2 a = umriss[i], b = umriss[(i + 1) % umriss.Length];
                Vector3 a0 = new Vector3(a.x, 0, a.y), b0 = new Vector3(b.x, 0, b.y), a1 = a0 + Vector3.up * rand, b1 = b0 + Vector3.up * rand;
                Vector2 q = (a + b) * 0.5f - m;
                var aus = new Vector3(q.x, 0, q.y);
                Flach(a0, b0, b1, aus); Flach(a0, b1, a1, aus);
                Flach(a1, b1, s, Vector3.up);
            }
        }

        /// <summary>Schlauch mit ovalem Querschnitt entlang der Punkte. dick = Halbachsen je Punkt (quer, hoch).</summary>
        public void Schlauch(Vector3[] weg, Vector2[] dick, int seiten = 14, Vector3? oben = null)
        {
            int start = orte.Count;
            Vector3 auf = oben ?? Vector3.up;
            for (int i = 0; i < weg.Length; i++)
            {
                Vector3 v = (weg[Mathf.Min(i + 1, weg.Length - 1)] - weg[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 r = Vector3.Cross(auf, v);
                r = r.sqrMagnitude < 1e-5f ? Vector3.right : r.normalized;
                Vector3 h = Vector3.Cross(v, r);
                for (int k = 0; k <= seiten; k++)
                {
                    float w = k * Mathf.PI * 2f / seiten;
                    Vector3 d = r * (Mathf.Cos(w) * dick[i].x) + h * (Mathf.Sin(w) * dick[i].y);
                    Vector3 n = r * (Mathf.Cos(w) * dick[i].y) + h * (Mathf.Sin(w) * dick[i].x);
                    Punkt(weg[i] + d, n.sqrMagnitude < 1e-8f ? v : n, new Vector2((float)k / seiten, i * 0.35f), Color.white);
                }
            }
            for (int i = 0; i < weg.Length - 1; i++)
                for (int k = 0; k < seiten; k++)
                {
                    int a = start + i * (seiten + 1) + k;
                    Viereck(a, a + 1, a + seiten + 2, a + seiten + 1);
                }
        }

        /// <summary>Weicher Lichtstreifen für den Funken-Shader: u bleibt 0,5, v läuft quer. blick = Richtung zur Kamera.</summary>
        public void Band(IList<Vector3> weg, float breite, Vector3 blick, Color farbe)
        {
            int start = orte.Count;
            for (int i = 0; i < weg.Count; i++)
            {
                Vector3 v = weg[Mathf.Min(i + 1, weg.Count - 1)] - weg[Mathf.Max(i - 1, 0)];
                Vector3 q = Vector3.Cross(v, blick).normalized * (breite * 0.5f);
                Punkt(weg[i] - q, blick, new Vector2(0.5f, 0f), farbe); Punkt(weg[i] + q, blick, new Vector2(0.5f, 1f), farbe);
            }
            for (int i = 0; i < weg.Count - 1; i++) { int a = start + i * 2; Viereck(a, a + 1, a + 3, a + 2); }
        }

        /// <summary>Lichtring zwischen zwei Kreisen; v0 und v1 = Lage im weichen Punkt (0 und 1 = dunkel, 0,5 = hell). farbe je Winkel (Radiant).</summary>
        public void Kreis(float r0, float y0, float v0, float r1, float y1, float v1, System.Func<float, Color> farbe, int teile = 96)
        {
            int start = orte.Count;
            for (int i = 0; i <= teile; i++)
            {
                float w = i * Mathf.PI * 2f / teile;
                var d = new Vector3(Mathf.Cos(w), 0, Mathf.Sin(w));
                Color c = farbe(w);
                Punkt(d * r0 + Vector3.up * y0, Vector3.up, new Vector2(0.5f, v0), c); Punkt(d * r1 + Vector3.up * y1, Vector3.up, new Vector2(0.5f, v1), c);
            }
            for (int i = 0; i < teile; i++) { int a = start + i * 2; Viereck(a, a + 2, a + 3, a + 1); }
        }

        public Mesh Fertig(string name)
        {
            var m = new Mesh { name = name };
            if (orte.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(orte); m.SetNormals(normalen); m.SetUVs(0, uv); m.SetColors(farben); m.SetTriangles(ecken, 0);
            m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }
    }
}
