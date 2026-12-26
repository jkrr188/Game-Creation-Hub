using System.Collections.Generic;
using UnityEngine;

namespace Spiele.Meridian
{
    /// <summary>Kleine Netze aus Code für Lichter, Zeichen und Fallschirme. Alles leuchtend Gezeichnete benutzt den Funken-Shader: u = 0,5 und v quer gibt weiche Streifen, u = v = 0,5 volle Flächen.</summary>
    public sealed class EffektFormen
    {
        readonly List<Vector3> orte = new List<Vector3>(), normalen = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<Color> farben = new List<Color>();
        readonly List<int> ecken = new List<int>();

        int Punkt(Vector3 p, Vector3 n, Vector2 u, Color c) { orte.Add(p); normalen.Add(n); uv.Add(u); farben.Add(c); return orte.Count - 1; }
        void Dreieck(int a, int b, int c) { ecken.Add(a); ecken.Add(b); ecken.Add(c); }
        void Viereck(int a, int b, int c, int d) { Dreieck(a, b, c); Dreieck(a, c, d); }

        Mesh Fertig(string name)
        {
            var m = new Mesh { name = name };
            m.SetVertices(orte); m.SetNormals(normalen); m.SetUVs(0, uv); m.SetColors(farben); m.SetTriangles(ecken, 0);
            m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }

        static readonly Vector2 Voll = new Vector2(0.5f, 0.5f);
        static Mesh fleck, spur, plusEins, mond, schirm;

        /// <summary>Quadrat 1 x 1 in der XY-Ebene, weicher runder Punkt.</summary>
        public static Mesh Fleck
        {
            get
            {
                if (fleck != null) return fleck;
                var f = new EffektFormen();
                int a = f.Punkt(new Vector3(-0.5f, -0.5f, 0), Vector3.back, Vector2.zero, Color.white);
                f.Punkt(new Vector3(-0.5f, 0.5f, 0), Vector3.back, Vector2.up, Color.white); f.Punkt(new Vector3(0.5f, 0.5f, 0), Vector3.back, Vector2.one, Color.white); f.Punkt(new Vector3(0.5f, -0.5f, 0), Vector3.back, Vector2.right, Color.white);
                f.Viereck(a, a + 1, a + 2, a + 3);
                return fleck = f.Fertig("Fleck");
            }
        }

        /// <summary>Leuchtspur: entlang +Z von 0 (aus) bis 1 (hell), 1 breit in X.</summary>
        public static Mesh Spur
        {
            get
            {
                if (spur != null) return spur;
                var f = new EffektFormen();
                const int teile = 8;
                for (int i = 0; i <= teile; i++)
                {
                    float t = (float)i / teile, b = 0.5f * Mathf.Lerp(0.45f, 1f, t);
                    var c = new Color(1, 1, 1, i == teile ? 0f : t * t);
                    f.Punkt(new Vector3(-b, 0, t), Vector3.up, new Vector2(0.5f, 0), c); f.Punkt(new Vector3(b, 0, t), Vector3.up, new Vector2(0.5f, 1), c);
                    if (i > 0) { int a = i * 2 - 2; f.Viereck(a, a + 2, a + 3, a + 1); }
                }
                return spur = f.Fertig("Leuchtspur");
            }
        }

        void Balken(float x0, float y0, float x1, float y1)
        {
            int a = Punkt(new Vector3(x0, y0, 0), Vector3.back, Voll, Color.white);
            Punkt(new Vector3(x0, y1, 0), Vector3.back, Voll, Color.white); Punkt(new Vector3(x1, y1, 0), Vector3.back, Voll, Color.white); Punkt(new Vector3(x1, y0, 0), Vector3.back, Voll, Color.white);
            Viereck(a, a + 1, a + 2, a + 3);
        }

        /// <summary>„+1“, 1 hoch, in der XY-Ebene, zum Betrachter bei -Z.</summary>
        public static Mesh PlusEins
        {
            get
            {
                if (plusEins != null) return plusEins;
                var f = new EffektFormen();
                f.Balken(-0.66f, -0.075f, -0.10f, 0.075f); f.Balken(-0.455f, 0.075f, -0.305f, 0.28f); f.Balken(-0.455f, -0.28f, -0.305f, -0.075f);
                f.Balken(0.28f, -0.5f, 0.46f, 0.5f);
                int a = f.Punkt(new Vector3(0.28f, 0.5f, 0), Vector3.back, Voll, Color.white);
                f.Punkt(new Vector3(0.28f, 0.30f, 0), Vector3.back, Voll, Color.white); f.Punkt(new Vector3(0.06f, 0.17f, 0), Vector3.back, Voll, Color.white); f.Punkt(new Vector3(0.06f, 0.34f, 0), Vector3.back, Voll, Color.white);
                f.Viereck(a, a + 1, a + 2, a + 3);
                return plusEins = f.Fertig("Plus eins");
            }
        }

        /// <summary>Mondsichel, 1 hoch, in der XY-Ebene.</summary>
        public static Mesh Mond
        {
            get
            {
                if (mond != null) return mond;
                var f = new EffektFormen();
                const int teile = 24;
                // Zwei Kreisbögen durch dieselben Spitzen, der innere mit versetzter Mitte
                const float auf = 125f * Mathf.Deg2Rad, versatz = 0.2f;
                float sx = -Mathf.Cos(auf) * 0.5f - versatz, sy = Mathf.Sin(auf) * 0.5f, r = Mathf.Sqrt(sx * sx + sy * sy), innenAuf = Mathf.Atan2(sy, -sx);
                for (int i = 0; i <= teile; i++)
                {
                    float t = (float)i / teile * 2f - 1f;
                    f.Punkt(new Vector3(-Mathf.Cos(t * auf), Mathf.Sin(t * auf), 0) * 0.5f, Vector3.back, Voll, Color.white);
                    f.Punkt(new Vector3(versatz - Mathf.Cos(t * innenAuf) * r, Mathf.Sin(t * innenAuf) * r, 0), Vector3.back, Voll, Color.white);
                    if (i > 0) { int a = i * 2 - 2; f.Viereck(a, a + 2, a + 3, a + 1); }
                }
                return mond = f.Fertig("Mond");
            }
        }

        /// <summary>Fallschirm mit Leinen. Der Mann hängt am Ursprung, die Kappe sitzt 1 darüber und ist 1 breit. Von beiden Seiten sichtbar.</summary>
        public static Mesh Schirm
        {
            get
            {
                if (schirm != null) return schirm;
                var f = new EffektFormen();
                const int bahnen = 16, stufen = 5;
                for (int seite = 0; seite < 2; seite++)
                {
                    int start = f.orte.Count;
                    for (int s = 0; s <= stufen; s++)
                        for (int b = 0; b <= bahnen; b++)
                        {
                            float hoch = s / (float)stufen * Mathf.PI * 0.5f, w = b * Mathf.PI * 2f / bahnen, bausch = 0.5f * (b % 2 == 0 ? 0.94f : 1f);
                            var aus = new Vector3(Mathf.Cos(w) * Mathf.Cos(hoch), Mathf.Sin(hoch), Mathf.Sin(w) * Mathf.Cos(hoch));
                            f.Punkt(new Vector3(aus.x * bausch, 0.86f + aus.y * 0.3f, aus.z * bausch), seite == 0 ? aus : -aus, Voll, Color.white);
                        }
                    for (int s = 0; s < stufen; s++)
                        for (int b = 0; b < bahnen; b++)
                        {
                            int a = start + s * (bahnen + 1) + b, c = a + bahnen + 1;
                            if (seite == 0) f.Viereck(a, c, c + 1, a + 1); else f.Viereck(a, a + 1, c + 1, c);
                        }
                }
                for (int b = 0; b < 8; b++)
                {
                    float w = b * Mathf.PI * 0.25f;
                    var rand = new Vector3(Mathf.Cos(w) * 0.47f, 0.86f, Mathf.Sin(w) * 0.47f);
                    Vector3 quer = new Vector3(-Mathf.Sin(w), 0, Mathf.Cos(w)) * 0.008f, n = new Vector3(Mathf.Cos(w), 0, Mathf.Sin(w));
                    int a = f.Punkt(rand - quer, n, Voll, Color.white);
                    f.Punkt(rand + quer, n, Voll, Color.white); f.Punkt(new Vector3(0, 0.16f, 0) + quer, n, Voll, Color.white); f.Punkt(new Vector3(0, 0.16f, 0) - quer, n, Voll, Color.white);
                    f.Viereck(a, a + 1, a + 2, a + 3); f.Viereck(a, a + 3, a + 2, a + 1);
                }
                return schirm = f.Fertig("Fallschirm");
            }
        }
    }
}
