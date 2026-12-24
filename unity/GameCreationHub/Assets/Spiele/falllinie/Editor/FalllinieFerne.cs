using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Falllinie
{
    /// Alles hinter dem Gelände: der Berghang bis 2,2 km (Wald als Wipfelfläche), das Tal im Norden und drei Bergketten dahinter.
    /// Reine Rechnung; Licht und Dunst kommen echt aus der Stimmung, deshalb passt die Ferne zu jeder Tageszeit
    public static class FalllinieFerne
    {
        public const int KETTEN = 3, BREIT = 4096, HOCH = 256, SPALTEN = 512, REIHEN = 34;
        const float RASTER = 28, WEIT = 2200;
        /// Fußbreite, Abstand des Kamms, Höhe über dem Tal, Größe der Gipfel, Waldgrenze (Meter)
        static readonly (float fuss, float kamm, float hoch, float welle, float wald)[] K =
        {
            (650, 2450, 430, 620, 900), (800, 3050, 820, 900, 560), (900, 3700, 1250, 1250, 430),
        };

        /// Talboden: ein Stück unter dem Ziel
        public static float Tal(Strecke T) => T.pts[T.Index(T.Ziel)].y - 48;

        static float Rand(Strecke T, float x, float z)
        {
            var f = T.Feld;
            return Mathf.Max(Mathf.Max(f.x - x, x - f.x - f.width), Mathf.Max(f.y - z, z - f.y - f.height));
        }

        /// Der Hang außerhalb: nach unten läuft er in den Talboden aus, nach oben und zur Seite in runde Rücken
        public static float Hang(Strecke T, float x, float z)
        {
            float tal = Tal(T), r = Rand(T, x, z), h = T.Hoch(x, z) - tal, weg = Mathf.Clamp01(r / 700);
            float ruecken = 400 + 170 * (Strecke.Rausch(x * .0016f, z * .0016f, 51) - .5f) * 2;
            if (h > 0) h = ruecken * (1 - Mathf.Exp(-h / ruecken)) * Mathf.Lerp(1, 1.12f, weg) + (h - ruecken * (1 - Mathf.Exp(-h / ruecken))) * (1 - weg) * (r <= 0 ? 1 : Mathf.Exp(-r / 60));
            h = h > 24 ? h : 24 * Mathf.Exp((h - 24) / 24); // weicher Übergang in den Talboden
            h += weg * 60 * (Strecke.Rausch(x * .004f, z * .004f, 52) - .5f) + weg * 16 * (Strecke.Rausch(x * .013f, z * .013f, 53) - .5f);
            return tal + Mathf.Max(h, 6); // nie unter den Fuß der ersten Bergkette
        }

        public static Mesh HangNetz(Strecke T)
        {
            var f = T.Feld;
            float x0 = f.x + f.width / 2 - WEIT, z0 = f.y + f.height / 2 - WEIT;
            int n = Mathf.CeilToInt(2 * WEIT / RASTER);
            var v = new Vector3[(n + 1) * (n + 1)];
            var u = new Vector2[v.Length];
            Parallel.For(0, n + 1, j =>
            {
                for (int i = 0; i <= n; i++)
                {
                    float x = x0 + i * RASTER, z = z0 + j * RASTER, r = Rand(T, x, z);
                    // unter dem echten Gelände tief versenkt, draußen auf Wipfelhöhe
                    float h = r < 2 ? T.Hoch(x, z) - 5 : Hang(T, x, z) - 1.5f + 11 * Mathf.Clamp01((r - Wald.AUSSEN + 26) / 45);
                    v[j * (n + 1) + i] = new Vector3(x, h, z);
                    u[j * (n + 1) + i] = new Vector2(x, z);
                }
            });
            var t = new List<int>();
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    int a = j * (n + 1) + i;
                    var m = (v[a] + v[a + n + 2]) / 2;
                    if (Rand(T, m.x, m.z) < -RASTER * 1.6f) continue;
                    t.AddRange(new[] { a, a + n + 1, a + 1, a + 1, a + n + 1, a + n + 2 });
                }
            return Netz("Hang", v, u, t);
        }

        static Mesh Netz(string name, Vector3[] v, Vector2[] u, List<int> t)
        {
            var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.vertices = v;
            m.uv = u;
            m.triangles = t.ToArray();
            m.RecalculateNormals();
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        // ---------- Bergketten ----------
        static float Grat(float x, float z, int s, int oktaven)
        {
            float v = 0, a = .5f, w = 1;
            for (int i = 0; i < oktaven; i++)
            {
                float n = 1 - Mathf.Abs(Strecke.Rausch(x, z, s + i) * 2 - 1);
                n *= n * w;
                w = Mathf.Clamp01(n * 1.6f);
                v += n * a;
                a *= .5f;
                x = x * 2.03f + 17;
                z = z * 2.03f + 9;
            }
            return v;
        }

        /// Höhe über dem Talboden; t = 0 am Fuß, 1 am Kamm, darüber die Rückseite
        static float Hoehe(int k, float w, float t)
        {
            var q = K[k];
            float r = q.kamm + (t - 1) * q.fuss, x = Mathf.Sin(w) * r, z = Mathf.Cos(w) * r;
            float vx = (Strecke.Rausch(x / 520, z / 520, 70 + k) - .5f) * 300, vz = (Strecke.Rausch(x / 520, z / 520, 80 + k) - .5f) * 300;
            float gross = Strecke.Rausch(x / 1700 + k * 5, z / 1700, 60 + k), grat = Grat((x + vx) / q.welle, (z + vz) / q.welle, 30 + k * 10, 6);
            float huelle = t <= 1 ? Mathf.Pow(Mathf.Max(0, t), 1.2f) : 1 - (t - 1) * 1.5f;
            // Genau im Norden steht der Talausgang etwas offener, dort sieht man am weitesten
            float offen = Mathf.Lerp(.55f, 1, Wald.Weich(6, 40, Mathf.Abs(Mathf.DeltaAngle(w * Mathf.Rad2Deg, 8))));
            return q.hoch * huelle * (.26f + .55f * gross + (k == 0 ? .5f : .95f) * grat) * (k == 0 ? offen : 1);
        }

        static float Zeile(float v) => v < .88f ? v / .88f : 1 + (v - .88f) / .12f * .25f;

        public static Mesh Kette(Strecke T, int k)
        {
            var f = T.Feld;
            float cx = f.x + f.width / 2, cz = f.y + f.height / 2, tal = Tal(T);
            var v = new Vector3[(SPALTEN + 1) * REIHEN];
            var u = new Vector2[v.Length];
            Parallel.For(0, SPALTEN + 1, i =>
            {
                float w = i % SPALTEN * 2 * Mathf.PI / SPALTEN;
                for (int j = 0; j < REIHEN; j++)
                {
                    float hoch = j / (REIHEN - 1f), s = Zeile(hoch), r = K[k].kamm + (s - 1) * K[k].fuss;
                    v[i * REIHEN + j] = new Vector3(cx + Mathf.Sin(w) * r, tal - (j == 0 ? 60 : 0) + Hoehe(k, w, s), cz + Mathf.Cos(w) * r);
                    u[i * REIHEN + j] = new Vector2(i / (float)SPALTEN, hoch);
                }
            });
            var t = new List<int>();
            for (int i = 0; i < SPALTEN; i++)
                for (int j = 0; j < REIHEN - 1; j++)
                {
                    int a = i * REIHEN + j, b = a + REIHEN;
                    t.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 }); // Vorderseite zeigt zur Strecke
                }
            return Netz("Bergkette " + (k + 1), v, u, t);
        }

        /// Farbe der Kette: unten Wald, darüber Almwiesen und Fels, oben Schneereste
        public static Color32[] Bild(int k)
        {
            var q = K[k];
            var h = new float[HOCH, BREIT + 1];
            Parallel.For(0, BREIT + 1, i => { for (int j = 0; j < HOCH; j++) h[j, i] = Hoehe(k, i * 2 * Mathf.PI / BREIT, Zeile(j / (HOCH - 1f))); });
            var o = new Color32[BREIT * HOCH];
            Parallel.For(0, HOCH, j =>
            {
                for (int i = 0; i < BREIT; i++)
                {
                    float w = i * 2 * Mathf.PI / BREIT, s = Zeile(j / (HOCH - 1f)), r = q.kamm + (s - 1) * q.fuss, x = Mathf.Sin(w) * r, z = Mathf.Cos(w) * r, y = h[j, i];
                    int j0 = Mathf.Max(0, j - 1), j1 = Mathf.Min(HOCH - 1, j + 1);
                    float dr = (h[j1, i] - h[j0, i]) / ((Zeile(j1 / (HOCH - 1f)) - Zeile(j0 / (HOCH - 1f))) * q.fuss), da = (h[j, i + 1] - h[j, i]) / (2 * Mathf.PI * r / BREIT);
                    float steil = 1 - 1 / Mathf.Sqrt(1 + dr * dr + da * da);
                    float fleck = Strecke.Rausch(x / 170, z / 170, 91), fein = Strecke.Rausch(x / 23, z / 23, 92), krone = Strecke.Rausch(x / 9, z / 9 + y / 9, 93);
                    float grenze = q.wald + (fleck - .5f) * 380 + (fein - .5f) * 130 - steil * 260;
                    float wald = 1 - Wald.Weich(grenze - 30, grenze + 45, y + (krone - .5f) * 50);
                    wald *= 1 - .85f * Wald.Weich(.60f, .68f, fleck * .7f + fein * .3f) * (1 - Wald.Weich(.25f, .5f, steil));
                    float fels = Mathf.Max(Wald.Weich(.24f, .42f, steil + (fein - .5f) * .25f), Wald.Weich(grenze + 90, grenze + 260, y + (fein - .5f) * 120));
                    var c = Color.Lerp(new Color(.115f, .135f, .055f), new Color(.24f, .23f, .215f) * (.72f + .56f * fein), fels);
                    c = Color.Lerp(c, new Color(.030f, .050f, .024f) * (.45f + 1.1f * krone), wald);
                    if (k > 0) c = Color.Lerp(c, new Color(.66f, .69f, .74f), Wald.Weich(700, 860, y + (fleck - .5f) * 330 + (fein - .5f) * 150) * (1 - Wald.Weich(.34f, .52f, steil)) * .9f);
                    c *= Mathf.Clamp(1 + .35f * (Strecke.Rausch(x / 60, z / 60 + y / 40, 94) - .5f), .7f, 1.2f);
                    float P(float e) => Mathf.Pow(Mathf.Clamp01(e), 1 / 2.2f);
                    o[j * BREIT + i] = new Color(P(c.r), P(c.g), P(c.b), 1);
                }
            });
            return o;
        }
    }
}
