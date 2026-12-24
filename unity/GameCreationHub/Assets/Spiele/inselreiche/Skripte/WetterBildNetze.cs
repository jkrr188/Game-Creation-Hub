using System;
using System.Collections.Generic;
using UnityEngine;
using Zufall = System.Random;

namespace Spiele.Inselreiche
{
    /// <summary>Feste Netze für die Wetter-Shader: Vierecke, deren Bewegung der Shader rechnet. uv0 = Ecke, uv1 = a, uv2 = b (siehe Resources/InselWetter).</summary>
    public sealed class WetterNetz
    {
        readonly List<Vector3> p = new List<Vector3>();
        readonly List<Vector2> e = new List<Vector2>();
        readonly List<Vector4> a = new List<Vector4>(), b = new List<Vector4>();
        readonly List<int> d = new List<int>();

        public int Ecke(Vector3 ort, Vector2 ecke, Vector4 a1, Vector4 b1) { p.Add(ort); e.Add(ecke); a.Add(a1); b.Add(b1); return p.Count - 1; }
        public void Dreieck(int i, int j, int k) { d.Add(i); d.Add(j); d.Add(k); }

        public void Viereck(Vector3 ort, Vector4 a1, Vector4 b1 = default)
        {
            int i = Ecke(ort, new Vector2(0, 0), a1, b1);
            Ecke(ort, new Vector2(1, 0), a1, b1); Ecke(ort, new Vector2(1, 1), a1, b1); Ecke(ort, new Vector2(0, 1), a1, b1);
            Dreieck(i, i + 2, i + 1); Dreieck(i, i + 3, i + 2);
        }

        public Mesh Fertig(string name, Mesh m = null)
        {
            if (m == null) m = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            m.Clear();
            if (p.Count > 65535) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(p); m.SetUVs(0, e); m.SetUVs(1, a); m.SetUVs(2, b); m.SetTriangles(d, 0, false);
            m.bounds = new Bounds(new Vector3(0f, 2f, 0f), new Vector3(30f, 14f, 30f)); // der Shader bewegt die Ecken, deshalb fest
            return m;
        }

        static float F(Zufall z, float von, float bis) => von + (bis - von) * (float)z.NextDouble();
        static Vector2 ImKreis(Zufall z) { float r = Mathf.Sqrt((float)z.NextDouble()), w = F(z, 0f, 6.28318f); return new Vector2(r * Mathf.Cos(w), r * Mathf.Sin(w)); }

        /// <summary>Wolken: am Rand dichter als über der Mitte. Je Ballen ein Viereck; mitten, ballen und tempo braucht das Sortieren.</summary>
        public static Mesh Wolken(int anzahl, int jeWolke, out Vector3[] mitten, out Vector3[] ballen, out float[] tempo)
        {
            Zufall z = new Zufall(77);
            WetterNetz n = new WetterNetz();
            mitten = new Vector3[anzahl * jeWolke]; ballen = new Vector3[anzahl * jeWolke]; tempo = new float[anzahl * jeWolke];
            for (int i = 0, k = 0; i < anzahl; i++)
            {
                // Goldener Winkel verteilt die ersten Wolken (kleine Schwelle) rundum gleichmäßig
                float schwelle = (float)i / anzahl, w = i * 2.39996f + F(z, -0.25f, 0.25f), r = i % 4 == 3 ? F(z, 1.2f, 4.6f) : F(z, 5.4f, 7.5f);
                Vector3 m = new Vector3(r * Mathf.Cos(w), F(z, 2.55f, 3.35f), r * Mathf.Sin(w));
                float g = F(z, 0.75f, 1.25f) * (i < anzahl / 3 ? 0.85f : 1.1f), v = F(z, 0.010f, 0.017f), lage = F(z, 0f, 3.14f);
                for (int j = 0; j < jeWolke; j++, k++)
                {
                    float x = j == 0 ? 0f : F(z, -1f, 1f), innen = 1f - Mathf.Abs(x);
                    Vector3 o = new Vector3(x * 0.80f, F(z, -0.08f, 0.10f) + 0.24f * innen * (float)z.NextDouble(), F(z, -0.42f, 0.42f) * (0.4f + 0.6f * innen)) * g;
                    o = Quaternion.Euler(0f, lage * Mathf.Rad2Deg, 0f) * o;
                    n.Viereck(m, new Vector4(o.x, o.y, o.z, g * (0.62f + 0.72f * innen * F(z, 0.7f, 1.1f))), new Vector4((float)z.NextDouble(), z.Next(4), schwelle, v));
                    mitten[k] = m; ballen[k] = o; tempo[k] = v;
                }
            }
            return n.Fertig("Wolken");
        }

        public static Mesh Fall(int anzahl)
        {
            Zufall z = new Zufall(5);
            WetterNetz n = new WetterNetz();
            for (int i = 0; i < anzahl; i++) { Vector2 k = ImKreis(z); n.Viereck(new Vector3(k.x, (float)i / anzahl, k.y), new Vector4((float)z.NextDouble(), F(z, 0.8f, 1.2f), F(z, 0.6f, 1.3f), (float)z.NextDouble())); }
            return n.Fertig("Fall");
        }

        public static Mesh Ringe(int anzahl)
        {
            Zufall z = new Zufall(9);
            WetterNetz n = new WetterNetz();
            for (int i = 0; i < anzahl; i++) n.Viereck(new Vector3(0f, (float)i / anzahl, 0f), new Vector4((float)z.NextDouble(), F(z, 0.7f, 1.3f), F(z, 0.10f, 0.26f), (float)z.NextDouble()));
            return n.Fertig("Ringe");
        }

        public static Mesh Nebellagen()
        {
            WetterNetz n = new WetterNetz();
            float[] hoehen = { 0.10f, 0.20f, 0.31f, 0.44f, 0.60f, 0.80f };
            for (int i = 0; i < hoehen.Length; i++)
            {
                Vector4 a1 = new Vector4(hoehen[i], 0.010f + 0.004f * i, 0.137f * i, 0f);
                int k = n.Ecke(new Vector3(-1, 0, -1), Vector2.zero, a1, default);
                n.Ecke(new Vector3(1, 0, -1), Vector2.right, a1, default); n.Ecke(new Vector3(1, 0, 1), Vector2.one, a1, default); n.Ecke(new Vector3(-1, 0, 1), Vector2.up, a1, default);
                n.Dreieck(k, k + 2, k + 1); n.Dreieck(k, k + 3, k + 2);
            }
            return n.Fertig("Nebel");
        }

        /// <summary>Kasten um das Brett, außen herum gewickelt (gezeichnet wird die Rückseite).</summary>
        public static Mesh Kasten(float halb, float unten, float oben)
        {
            WetterNetz n = new WetterNetz();
            for (int i = 0; i < 8; i++) n.Ecke(new Vector3((i & 1) == 0 ? -halb : halb, (i & 2) == 0 ? unten : oben, (i & 4) == 0 ? -halb : halb), Vector2.zero, default, default);
            int[] t = { 0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5 };
            for (int i = 0; i < t.Length; i += 3) n.Dreieck(t[i], t[i + 1], t[i + 2]);
            return n.Fertig("Kasten");
        }

        /// <summary>Leuchtpunkte an festen Orten (Glühwürmchen) oder im Kreis verteilt, wenn orte leer ist.</summary>
        public static Mesh Funken(int anzahl, float radius, float unten, float oben, float groesse, float tempo, IList<Vector3> orte = null, int saat = 3)
        {
            Zufall z = new Zufall(saat);
            WetterNetz n = new WetterNetz();
            for (int i = 0; i < anzahl; i++)
            {
                Vector2 k = ImKreis(z);
                Vector3 o = new Vector3(k.x * radius, F(z, unten, oben), k.y * radius);
                if (orte != null && orte.Count > 0) { Vector3 m = orte[i % orte.Count]; o = new Vector3(m.x + k.x * 0.7f, m.y + F(z, 0.30f, 0.65f), m.z + k.y * 0.7f); }
                n.Viereck(o, new Vector4((float)z.NextDouble(), (float)z.NextDouble(), groesse * F(z, 0.7f, 1.4f), tempo * F(z, 0.6f, 1.3f)));
            }
            return n.Fertig("Funken");
        }

        public static Mesh Tafel() { WetterNetz n = new WetterNetz(); n.Viereck(Vector3.zero, default); return n.Fertig("Zeichen"); }

        public static Mesh Moewen(int anzahl)
        {
            Zufall z = new Zufall(21);
            WetterNetz n = new WetterNetz();
            for (int i = 0; i < anzahl; i++)
            {
                float g = F(z, 0.9f, 1.15f), richtung = i % 3 == 2 ? -1f : 1f;
                Vector4 bahn = new Vector4(F(z, 1.6f, 3.4f), F(z, 1.9f, 2.9f), (float)z.NextDouble(), richtung * F(z, 0.22f, 0.36f));
                float mw = i * 2.4f, mx = 3.2f * Mathf.Cos(mw), mz = 3.2f * Mathf.Sin(mw), s = (float)z.NextDouble();
                float[] x = { 0f, 0.05f, 0.10f, 0.15f, 0.19f }, vorn = { 0.030f, 0.036f, 0.034f, 0.016f, -0.022f }, hinten = { -0.030f, -0.024f, -0.016f, -0.018f, -0.030f }, hell = { 1f, 0.95f, 0.80f, 0.62f, 0.16f };
                foreach (int seite in new[] { -1, 1 })
                    for (int k = 0; k < x.Length; k++)
                    {
                        Vector4 b1 = new Vector4(mx, mz, hell[k], s);
                        int e0 = n.Ecke(new Vector3(seite * x[k], 0f, vorn[k]) * g, Vector2.zero, bahn, b1);
                        n.Ecke(new Vector3(seite * x[k], 0f, hinten[k]) * g, Vector2.zero, bahn, b1);
                        if (k > 0) { n.Dreieck(e0 - 2, e0, e0 - 1); n.Dreieck(e0 - 1, e0, e0 + 1); }
                    }
                Vector4 r = new Vector4(mx, mz, 1f, s), u = new Vector4(mx, mz, 0.55f, s); // Rumpf mit Schwanz und Kopf
                int v = n.Ecke(new Vector3(0f, 0.002f, 0.085f) * g, Vector2.zero, bahn, r), l = n.Ecke(new Vector3(-0.013f, 0f, 0.02f) * g, Vector2.zero, bahn, u), o = n.Ecke(new Vector3(0f, 0.016f, 0.02f) * g, Vector2.zero, bahn, r);
                int re = n.Ecke(new Vector3(0.013f, 0f, 0.02f) * g, Vector2.zero, bahn, u), h = n.Ecke(new Vector3(0f, 0.002f, -0.085f) * g, Vector2.zero, bahn, u), un = n.Ecke(new Vector3(0f, -0.014f, 0.02f) * g, Vector2.zero, bahn, u);
                n.Dreieck(v, l, o); n.Dreieck(v, o, re); n.Dreieck(h, l, o); n.Dreieck(h, o, re); n.Dreieck(v, l, un); n.Dreieck(v, un, re); n.Dreieck(h, l, un); n.Dreieck(h, un, re);
            }
            return n.Fertig("Möwen");
        }

        /// <summary>Leuchtband durch die Punkte, hell = Helligkeit des ganzen Bands. weg = vorher und nachher auf dem Weg 0 bis 1.</summary>
        public void Band(IList<Vector3> punkte, float breite, float hell, float wegVon = 0f, float wegBis = 1f)
        {
            for (int i = 0; i < punkte.Count; i++)
            {
                Vector3 r = (punkte[Mathf.Min(i + 1, punkte.Count - 1)] - punkte[Mathf.Max(i - 1, 0)]).normalized;
                float w = Mathf.Lerp(wegVon, wegBis, i / (float)(punkte.Count - 1));
                Vector4 a1 = new Vector4(r.x, r.y, r.z, breite), b1 = new Vector4(hell, 0f, 0f, 0f);
                int k = Ecke(punkte[i], new Vector2(-1f, w), a1, b1);
                Ecke(punkte[i], new Vector2(1f, w), a1, b1);
                if (i > 0) { Dreieck(k - 2, k, k - 1); Dreieck(k - 1, k, k + 1); }
            }
        }

        /// <summary>Zackiger Weg durch fortgesetztes Halbieren.</summary>
        public static List<Vector3> Zacken(Vector3 von, Vector3 bis, float weite, int stufen)
        {
            List<Vector3> l = new List<Vector3> { von, bis };
            for (int s = 0; s < stufen; s++, weite *= 0.52f)
                for (int i = l.Count - 2; i >= 0; i--) l.Insert(i + 1, (l[i] + l[i + 1]) * 0.5f + Vector3.Scale(UnityEngine.Random.insideUnitSphere, new Vector3(1f, 0.35f, 1f)) * weite);
            return l;
        }

        /// <summary>Blitz mit Seitenästen von der Wolke zum Ziel.</summary>
        public static Mesh Blitz(Vector3 von, Vector3 bis, Mesh m)
        {
            WetterNetz n = new WetterNetz();
            List<Vector3> haupt = Zacken(von, bis, 0.42f, 5);
            n.Band(haupt, 0.085f, 1f);
            for (int i = 0; i < 4; i++)
            {
                Vector3 ab = haupt[UnityEngine.Random.Range(haupt.Count / 6, haupt.Count * 3 / 4)], r = (bis - von).normalized * 0.7f + UnityEngine.Random.insideUnitSphere * 0.9f;
                n.Band(Zacken(ab, ab + r * UnityEngine.Random.Range(0.5f, 1.1f), 0.2f, 4), 0.045f, 0.45f);
            }
            return n.Fertig("Blitz", m);
        }

        public static Mesh Schnuppe(Vector3 von, Vector3 bis, Mesh m)
        {
            List<Vector3> l = new List<Vector3>();
            for (int i = 0; i <= 40; i++) { float t = i / 40f; l.Add(Vector3.Lerp(von, bis, t) + Vector3.up * (1.1f * t * (1f - t))); }
            WetterNetz n = new WetterNetz();
            n.Band(l, 0.075f, 1f);
            return n.Fertig("Sternschnuppe", m);
        }
    }
}
