using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sternensprung
{
    /// Weiches, fest gesätes Rauschen für Formen und gemalte Bilder
    public static class Rausch
    {
        static float H(int x, int y, int z)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffffff) / 16777215f;
            }
        }
        static float W(float t) => t * t * (3 - 2 * t);
        /// 0…1, Gitter 1 m
        public static float Drei(float x, float y, float z)
        {
            int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y), k = Mathf.FloorToInt(z);
            float u = W(x - i), v = W(y - j), w = W(z - k);
            float L(int a, int b) => Mathf.Lerp(H(i, j + a, k + b), H(i + 1, j + a, k + b), u);
            return Mathf.Lerp(Mathf.Lerp(L(0, 0), L(1, 0), v), Mathf.Lerp(L(0, 1), L(1, 1), v), w);
        }
        public static float Drei(Vector3 p) => Drei(p.x, p.y, p.z);
        /// Mehrere Größen übereinander, 0…1
        public static float Fbm(Vector3 p, int n = 4)
        {
            float s = 0, a = .5f, g = 0;
            for (int i = 0; i < n; i++) { s += Drei(p) * a; g += a; a *= .5f; p = p * 2.03f + new Vector3(17.1f, 3.7f, 9.2f); }
            return s / g;
        }
        /// Kachelbar: u, v in 0…1, f = Zellen je Kachel
        public static float Kachel(float u, float v, int f, int s = 0)
        {
            float x = u * f, y = v * f;
            int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y);
            float a = W(x - i), b = W(y - j);
            int M(int q) => ((q % f) + f) % f;
            return Mathf.Lerp(Mathf.Lerp(H(M(i), M(j), s), H(M(i + 1), M(j), s), a), Mathf.Lerp(H(M(i), M(j + 1), s), H(M(i + 1), M(j + 1), s), a), b);
        }
        public static float KachelFbm(float u, float v, int f, int n, int s = 0)
        {
            float w = 0, a = .5f, g = 0;
            for (int i = 0; i < n; i++) { w += Kachel(u, v, f, s + i * 31) * a; g += a; a *= .5f; f *= 2; }
            return w / g;
        }
        /// Runde Buckel, kachelbar: 1 in der Mitte einer Zelle, 0 am Rand
        public static float Buckel(float u, float v, int f, int s = 0)
        {
            float x = u * f, y = v * f, d = 9;
            int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y);
            int M(int q) => ((q % f) + f) % f;
            for (int a = -1; a < 2; a++) for (int b = -1; b < 2; b++)
            {
                float px = i + a + H(M(i + a), M(j + b), s) - x, py = j + b + H(M(i + a), M(j + b), s + 7) - y;
                d = Mathf.Min(d, px * px + py * py);
            }
            return Mathf.Clamp01(1 - d);
        }
    }

    /// Netz-Baukasten für runde, weiche Formen: Gitter, Kugel, Schlauch, Drehkörper, Kissenkasten. Dreiecke je Material, Normalen immer glatt.
    /// UV0 = Meter oder Platz auf der Farbpalette, UV1 = Meter für die großen Farbflecken
    public class Modell
    {
        readonly List<Vector3> v = new(), n = new();
        readonly List<Vector2> uv = new(), uv1 = new();
        readonly Dictionary<string, List<int>> t = new();
        readonly Stack<Matrix4x4> stapel = new();
        public Matrix4x4 M = Matrix4x4.identity;
        public int Ecken => v.Count;
        public int Dreiecke => t.Values.Sum(l => l.Count) / 3;

        public Modell Push(Vector3 p, Quaternion? d = null, float s = 1) => Push(p, d, Vector3.one * s);
        public Modell Push(Vector3 p, Quaternion? d, Vector3 s)
        {
            stapel.Push(M);
            M *= Matrix4x4.TRS(p, d ?? Quaternion.identity, s);
            return this;
        }
        public Modell Pop() { M = stapel.Pop(); return this; }

        List<int> T(string mat) { if (!t.TryGetValue(mat, out var l)) t[mat] = l = new(); return l; }
        public int Ecke(Vector3 p, Vector3 nn, Vector2 u)
        {
            var q = M.MultiplyPoint3x4(p);
            v.Add(q);
            n.Add(Normale(nn));
            uv.Add(u);
            uv1.Add(new Vector2(q.x + q.z * .37f, q.z - q.x * .21f + q.y * .9f));
            return v.Count - 1;
        }
        // Normale mit der Umkehr-Transponierten, damit gestauchte Kugeln richtig leuchten
        Vector3 Normale(Vector3 a)
        {
            Vector3 x = M.GetColumn(0), y = M.GetColumn(1), z = M.GetColumn(2);
            var r = Vector3.Cross(y, z) * a.x + Vector3.Cross(z, x) * a.y + Vector3.Cross(x, y) * a.z;
            return (Vector3.Dot(Vector3.Cross(x, y), z) < 0 ? -r : r).normalized;
        }
        public void Dreieck(string mat, int a, int b, int c)
        {
            var l = T(mat);
            // Vorderseite zeigt immer zur Normale
            if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), n[a] + n[b] + n[c]) >= 0) { l.Add(a); l.Add(b); l.Add(c); }
            else { l.Add(a); l.Add(c); l.Add(b); }
        }
        public void Viereck(string mat, int a, int b, int c, int d) { Dreieck(mat, a, b, c); Dreieck(mat, a, c, d); }

        /// Fläche aus (nu+1) × (nv+1) Punkten; rund = u schließt sich, ring = v schließt sich. aussen: Punkt, von dem die Normalen wegzeigen, sonst um = umdrehen
        public void Gitter(string mat, int nu, int nv, Func<int, int, Vector3> p, Func<int, int, Vector2> u, bool rund = false, Func<Vector3, Vector3> aussen = null,
            bool um = false, bool ring = false)
        {
            var q = new Vector3[nu + 1, nv + 1];
            var m = new Vector3[nu + 1, nv + 1];
            for (int j = 0; j <= nv; j++) for (int i = 0; i <= nu; i++) q[i, j] = p(i, j);
            for (int j = 0; j < nv; j++) for (int i = 0; i < nu; i++)
            {
                var f = Vector3.Cross(q[i + 1, j + 1] - q[i, j], q[i, j + 1] - q[i + 1, j]);
                m[i, j] += f; m[i + 1, j] += f; m[i, j + 1] += f; m[i + 1, j + 1] += f;
            }
            if (rund) for (int j = 0; j <= nv; j++) m[0, j] = m[nu, j] = m[0, j] + m[nu, j];
            if (ring) for (int i = 0; i <= nu; i++) m[i, 0] = m[i, nv] = m[i, 0] + m[i, nv];
            int o = v.Count;
            for (int j = 0; j <= nv; j++) for (int i = 0; i <= nu; i++)
            {
                var nn = m[i, j];
                if (nn.sqrMagnitude < 1e-14f) nn = m[Mathf.Min(nu, i + 1), Mathf.Clamp(j == 0 ? 1 : j - 1, 0, nv)];
                if (aussen != null ? Vector3.Dot(nn, aussen(q[i, j])) < 0 : um) nn = -nn;
                Ecke(q[i, j], nn.normalized, u(i, j));
            }
            int R = nu + 1;
            for (int j = 0; j < nv; j++) for (int i = 0; i < nu; i++) { int a = o + j * R + i; Viereck(mat, a, a + 1, a + R + 1, a + R); }
        }

        /// Kugel; beule verformt den Halbmesser (Richtung → Faktor), uv = fester Platz auf der Palette oder Meter
        public void Kugel(string mat, Vector3 p, Vector3 r, int seg = 16, Func<Vector3, float> beule = null, Func<Vector3, Vector2> u = null, Quaternion? dreh = null)
        {
            int h = Mathf.Max(4, seg / 2);
            Push(p, dreh, r);
            Vector3 D(int i, int j)
            {
                float a = i % seg * Mathf.PI * 2 / seg, b = Mathf.PI * j / h;
                return new Vector3(Mathf.Cos(a) * Mathf.Sin(b), -Mathf.Cos(b), Mathf.Sin(a) * Mathf.Sin(b));
            }
            Gitter(mat, seg, h, (i, j) => { var d = D(i, j); return beule == null ? d : d * beule(d); },
                (i, j) => u != null ? u(D(i, j)) : new Vector2(i / (float)seg * 6.28f * r.x, j / (float)h * 3.14f * r.y), true, q => q);
            Pop();
        }

        /// Schlauch durch Punkte mit Halbmesser je Punkt, runde Enden
        public void Schlauch(string mat, IList<Vector3> p, Func<float, float> r, int seg = 8, Func<float, float, Vector2> u = null, bool enden = true, Vector3? oben = null, float flach = 1)
        {
            int N = p.Count;
            var punkte = new List<(Vector3 m, float r, float t, float l)>();
            float lang = 0;
            bool ring = (p[0] - p[N - 1]).sqrMagnitude < 1e-7f; // Anfang = Ende: ohne Naht schließen
            enden &= !ring;
            for (int i = 0; i < N; i++)
            {
                if (i > 0) lang += (p[i] - p[i - 1]).magnitude;
                punkte.Add((p[i], r(i / (N - 1f)), i / (N - 1f), lang));
            }
            if (enden)
            {
                Vector3 a = (p[0] - p[1]).normalized, b = (p[N - 1] - p[N - 2]).normalized;
                float ra = punkte[0].r, rb = punkte[N - 1].r;
                punkte[0] = (p[0], ra, 0, 0);
                punkte.Insert(0, (p[0] + a * ra * .7f, ra * .7f, 0, 0));
                punkte.Insert(0, (p[0] + a * ra, ra * .02f, 0, 0));
                punkte.Add((p[N - 1] + b * rb * .7f, rb * .7f, 1, lang));
                punkte.Add((p[N - 1] + b * rb, rb * .02f, 1, lang));
            }
            int K = punkte.Count;
            var x = new Vector3[K];
            var z = new Vector3[K];
            var vor = oben ?? (Mathf.Abs((p[1] - p[0]).normalized.y) > .9f ? Vector3.forward : Vector3.up);
            for (int i = 0; i < K; i++)
            {
                var d = ring && (i == 0 || i == K - 1) ? (p[1] - p[N - 2]).normalized : (punkte[Mathf.Min(K - 1, i + 1)].m - punkte[Mathf.Max(0, i - 1)].m).normalized;
                var s = Vector3.Cross(d, vor);
                if (s.sqrMagnitude < 1e-6f) s = Vector3.Cross(d, Vector3.right);
                x[i] = s.normalized;
                z[i] = Vector3.Cross(x[i], d).normalized;
                vor = z[i];
            }
            Gitter(mat, seg, K - 1, (i, j) =>
            {
                float a = i % seg * Mathf.PI * 2 / seg;
                return punkte[j].m + (x[j] * Mathf.Cos(a) + z[j] * Mathf.Sin(a) * flach) * punkte[j].r;
            }, (i, j) => u != null ? u(i / (float)seg, punkte[j].t) : new Vector2(i / (float)seg * 6.28f * Mathf.Max(.05f, punkte[j].r), punkte[j].l), true, null, true, ring);
        }

        /// Drehkörper um y: profil (x = Halbmesser, y = Höhe) von unten nach oben; form verändert den Halbmesser je Winkel
        public void Dreh(string mat, Vector2[] profil, int seg = 32, Func<float, float, float> form = null, Func<float, float, Vector2> u = null, int fein = 1)
        {
            var q = new List<Vector2>();
            for (int i = 0; i < profil.Length - 1; i++) for (int k = 0; k < fein; k++) q.Add(Kurve(profil, i, k / (float)fein));
            q.Add(profil[^1]);
            var l = new float[q.Count];
            for (int i = 1; i < l.Length; i++) l[i] = l[i - 1] + (q[i] - q[i - 1]).magnitude;
            float rm = q.Max(a => a.x);
            Gitter(mat, seg, q.Count - 1, (i, j) =>
            {
                float a = i % seg * Mathf.PI * 2 / seg, r = q[j].x * (form?.Invoke(a, q[j].y) ?? 1);
                return new Vector3(Mathf.Cos(a) * r, q[j].y, Mathf.Sin(a) * r);
            }, (i, j) => u != null ? u(i / (float)seg, j / (q.Count - 1f)) : new Vector2(i / (float)seg * 6.28f * rm, l[j]), true, null, true);
        }
        static Vector2 Kurve(Vector2[] p, int i, float t)
        {
            Vector2 R(int k) => p[Mathf.Clamp(k, 0, p.Length - 1)];
            Vector2 a = R(i - 1), b = R(i), c = R(i + 1), d = R(i + 2);
            return (b * 2 + (c - a) * t + (a * 2 - b * 5 + c * 4 - d) * (t * t) + (b * 3 - a - c * 3 + d) * (t * t * t)) * .5f;
        }

        /// Scheibe in der Ebene y = h (Deckel), Rand je Winkel
        public void Deckel(string mat, float h, int seg, Func<float, float> r, int ringe = 1, Func<Vector3, Vector2> u = null, bool unten = false, Func<Vector3, float> hoch = null)
        {
            Gitter(mat, seg, ringe, (i, j) =>
            {
                float a = i % seg * Mathf.PI * 2 / seg, k = r(a) * j / ringe;
                var p = new Vector3(Mathf.Cos(a) * k, h, Mathf.Sin(a) * k);
                if (hoch != null) p.y += hoch(p);
                return p;
            }, (i, j) =>
            {
                float a = i % seg * Mathf.PI * 2 / seg, k = r(a) * j / ringe;
                var p = new Vector3(Mathf.Cos(a) * k, h, Mathf.Sin(a) * k);
                return u?.Invoke(p) ?? new Vector2(p.x, p.z);
            }, true, _ => unten ? Vector3.down : Vector3.up);
        }

        /// Kasten mit rund gezogenen Kanten; Außenmaß = g. beule verschiebt entlang der Normale (Meter)
        public void Kissen(string mat, Vector3 m, Vector3 g, float f, int teile = 3, Func<Vector3, float> beule = null, Func<Vector3, Vector3, Vector2> u = null)
        {
            var h = g / 2;
            f = Mathf.Min(f, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * .98f);
            // Stützstellen je Achse: dicht an der Kante, dazwischen gleichmäßig
            float[] S(float l, int mitte)
            {
                var s = new List<float>();
                for (int i = 0; i <= teile; i++) s.Add(-l + f * (1 - Mathf.Cos(i / (float)teile * Mathf.PI / 2)));
                for (int i = 1; i < mitte; i++) s.Add(Mathf.Lerp(-l + f, l - f, i / (float)mitte));
                for (int i = teile; i >= 0; i--) s.Add(l - f * (1 - Mathf.Cos(i / (float)teile * Mathf.PI / 2)));
                return s.ToArray();
            }
            int Mitte(float l) => beule == null ? 1 : Mathf.Clamp(Mathf.CeilToInt(l / .28f), 1, 60);
            for (int a = 0; a < 3; a++) for (int s = -1; s <= 1; s += 2)
            {
                int b = (a + 1) % 3, c = (a + 2) % 3;
                float[] sb = S(h[b], Mitte(g[b])), sc = S(h[c], Mitte(g[c]));
                int o = v.Count, R = sb.Length;
                foreach (float y in sc) foreach (float x in sb)
                {
                    Vector3 p = default;
                    p[a] = s * h[a]; p[b] = x; p[c] = y;
                    var kern = new Vector3(Mathf.Clamp(p.x, -h.x + f, h.x - f), Mathf.Clamp(p.y, -h.y + f, h.y - f), Mathf.Clamp(p.z, -h.z + f, h.z - f));
                    var nn = (p - kern).normalized;
                    var q = kern + nn * f;
                    var nb = nn;
                    if (beule != null)
                    {
                        const float e = .03f;
                        float b0 = beule(m + q);
                        var gr = new Vector3(beule(m + q + Vector3.right * e) - b0, beule(m + q + Vector3.up * e) - b0, beule(m + q + Vector3.forward * e) - b0) / e;
                        nb = (nn - (gr - nn * Vector3.Dot(gr, nn))).normalized;
                        q += nn * b0;
                    }
                    var w = u?.Invoke(m + q, nn) ?? (a == 1 ? new Vector2(p.x + m.x, p.z + m.z) : a == 0 ? new Vector2(p.z + m.z, p.y + m.y) : new Vector2(p.x + m.x, p.y + m.y));
                    Ecke(m + q, nb, w);
                }
                for (int j = 0; j < sc.Length - 1; j++) for (int i = 0; i < R - 1; i++) { int e = o + j * R + i; Viereck(mat, e, e + 1, e + R + 1, e + R); }
            }
        }

        /// Blatt aus zwei Dreiecken mit Knick; nn = weiche Normale der ganzen Pflanze
        public void Blatt(string mat, Vector3 p, Vector3 lang, Vector3 quer, Vector3 nn, Vector2 u0, Vector2 u1)
        {
            u0.x = u1.x; // in einer Spalte der Palette bleiben
            int a = Ecke(p, nn, u0), b = Ecke(p + lang * .5f + quer, nn, (u0 + u1) / 2), c = Ecke(p + lang, nn, u1), d = Ecke(p + lang * .5f - quer, nn, (u0 + u1) / 2);
            Viereck(mat, a, b, c, d);
        }
        /// Halm: schmal, nach oben spitz, mit Biegung
        public void Halm(string mat, Vector3 p, Vector3 hoch, Vector3 bieg, Vector3 quer, Vector3 nn, float farbe)
        {
            int a = Ecke(p - quer, nn, new(farbe, .22f)), b = Ecke(p + quer, nn, new(farbe, .22f));
            int c = Ecke(p + hoch * .55f + bieg * .3f - quer * .7f, nn, new(farbe, .6f)), d = Ecke(p + hoch * .55f + bieg * .3f + quer * .7f, nn, new(farbe, .6f));
            int e = Ecke(p + hoch + bieg, nn, new(farbe, .88f));
            Viereck(mat, a, b, d, c);
            Dreieck(mat, c, d, e);
        }

        public Mesh AlsMesh(string name, out string[] mats, bool tangenten = true)
        {
            var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetUVs(1, uv1);
            mats = t.Keys.ToArray();
            m.subMeshCount = mats.Length;
            int i = 0;
            foreach (var l in t.Values) m.SetTriangles(l, i++, false);
            m.RecalculateBounds();
            if (tangenten) m.RecalculateTangents();
            return m;
        }
    }

    /// Durchgehende Haut aus weich verschmolzenen Körpern: Abstandsfunktion → glattes Netz (Naive Surface Nets)
    public static class Haut
    {
        public static float Kugel(Vector3 p, Vector3 m, Vector3 r)
        {
            var q = p - m;
            float k0 = new Vector3(q.x / r.x, q.y / r.y, q.z / r.z).magnitude, k1 = new Vector3(q.x / (r.x * r.x), q.y / (r.y * r.y), q.z / (r.z * r.z)).magnitude;
            return k1 < 1e-5f ? -Mathf.Min(r.x, Mathf.Min(r.y, r.z)) : k0 * (k0 - 1) / k1;
        }
        public static float Kapsel(Vector3 p, Vector3 a, Vector3 b, float ra, float rb)
        {
            var d = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, d) / Vector3.Dot(d, d));
            return (p - a - d * t).magnitude - Mathf.Lerp(ra, rb, t);
        }
        public static float Weich(float a, float b, float k)
        {
            float h = Mathf.Max(k - Mathf.Abs(a - b), 0) / k;
            return Mathf.Min(a, b) - h * h * k * .25f;
        }
        public static Vector3 Steigung(Func<Vector3, float> f, Vector3 p, float e = .004f) => new Vector3(
            f(p + Vector3.right * e) - f(p - Vector3.right * e), f(p + Vector3.up * e) - f(p - Vector3.up * e), f(p + Vector3.forward * e) - f(p - Vector3.forward * e)).normalized;

        public static (List<Vector3> v, List<Vector3> n, List<int> t) Netz(Func<Vector3, float> f, Vector3 von, Vector3 bis, float zelle)
        {
            int X = Mathf.CeilToInt((bis.x - von.x) / zelle), Y = Mathf.CeilToInt((bis.y - von.y) / zelle), Z = Mathf.CeilToInt((bis.z - von.z) / zelle);
            var w = new float[X + 1, Y + 1, Z + 1];
            Vector3 P(int x, int y, int z) => von + new Vector3(x, y, z) * zelle;
            for (int x = 0; x <= X; x++) for (int y = 0; y <= Y; y++) for (int z = 0; z <= Z; z++) w[x, y, z] = f(P(x, y, z));
            var nr = new int[X, Y, Z];
            List<Vector3> v = new(), n = new();
            var t = new List<int>();
            for (int x = 0; x < X; x++) for (int y = 0; y < Y; y++) for (int z = 0; z < Z; z++)
            {
                nr[x, y, z] = -1;
                Vector3 s = default;
                int k = 0;
                void Kante(int a, int b, int c, int d, int e, int g)
                {
                    float p = w[x + a, y + b, z + c], q = w[x + d, y + e, z + g];
                    if (p < 0 == q < 0) return;
                    s += Vector3.Lerp(P(x + a, y + b, z + c), P(x + d, y + e, z + g), p / (p - q));
                    k++;
                }
                for (int a = 0; a < 2; a++) for (int b = 0; b < 2; b++) { Kante(0, a, b, 1, a, b); Kante(a, 0, b, a, 1, b); Kante(a, b, 0, a, b, 1); }
                if (k == 0) continue;
                var m = s / k;
                var nn = Steigung(f, m);
                m -= nn * f(m);
                nr[x, y, z] = v.Count;
                v.Add(m);
                n.Add(nn);
            }
            void Q(int a, int b, int c, int d, bool um)
            {
                if (a < 0 || b < 0 || c < 0 || d < 0) return;
                if (um) t.AddRange(new[] { a, c, b, a, d, c }); else t.AddRange(new[] { a, b, c, a, c, d });
            }
            for (int x = 1; x < X; x++) for (int y = 1; y < Y; y++) for (int z = 1; z < Z; z++)
            {
                bool i = w[x, y, z] < 0;
                if (i != w[x + 1, y, z] < 0) Q(nr[x, y - 1, z - 1], nr[x, y, z - 1], nr[x, y, z], nr[x, y - 1, z], !i);
                if (i != w[x, y + 1, z] < 0) Q(nr[x - 1, y, z - 1], nr[x - 1, y, z], nr[x, y, z], nr[x, y, z - 1], !i);
                if (i != w[x, y, z + 1] < 0) Q(nr[x - 1, y - 1, z], nr[x, y - 1, z], nr[x, y, z], nr[x - 1, y, z], !i);
            }
            // Drehsinn an der Normale ausrichten
            for (int i = 0; i < t.Count; i += 3)
                if (Vector3.Dot(Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]), n[t[i]] + n[t[i + 1]] + n[t[i + 2]]) < 0) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
            return (v, n, t);
        }
    }
}
