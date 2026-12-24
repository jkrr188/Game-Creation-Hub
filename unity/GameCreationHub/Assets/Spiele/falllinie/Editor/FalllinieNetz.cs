using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Falllinie
{
    /// Baukasten für die Netze von Rad und Fahrer: Rohre aus Querschnitten, Platten, Schläuche, Drehkörper, Bleche.
    /// Aus dem Motocross-Fahrer weitergeführt. „knochen“ sagt für jeden Punkt: Knochen a, Knochen b, Anteil b
    public class Bauteil
    {
        public Func<Vector3, (int a, int b, float t)> knochen;
        /// Jeder Punkt wird vor dem Ablegen hiermit verschoben (praktisch, um am Rad in Radkoordinaten zu bauen)
        public Vector3 ursprung;
        readonly List<Vector3> v = new();
        readonly List<Vector2> uv = new();
        readonly List<BoneWeight> g = new();
        readonly Dictionary<string, List<int>> t = new();
        public int Dreiecke => t.Values.Sum(l => l.Count) / 3;
        public bool Leer => t.Count == 0;

        static Vector4 Kurve(Vector4 a, Vector4 b, Vector4 c, Vector4 d, float q)
            => .5f * (2 * b + (c - a) * q + (2 * a - 5 * b + 4 * c - d) * q * q + (3 * b - a - 3 * c + d) * q * q * q);

        static Vector4 Ring(Vector4[] r, float y)
        {
            int i = 0;
            while (i < r.Length - 2 && y > r[i + 1].x) i++;
            Vector4 A(int k) => r[Mathf.Clamp(k, 0, r.Length - 1)];
            var q = Kurve(A(i - 1), A(i), A(i + 1), A(i + 2), Mathf.Clamp01((y - r[i].x) / (r[i + 1].x - r[i].x)));
            q.x = y;
            return q;
        }

        static Vector3 Punkt(Vector4 q, float eckig, float w)
        {
            float c = Mathf.Cos(w), s = Mathf.Sin(w), e = 2 / eckig;
            float x = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), e) * q.y;
            float z = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), e) * q.z + q.w;
            return new Vector3(x, q.x, z);
        }

        List<int> Liste(string mat)
        {
            if (!t.TryGetValue(mat, out var l)) t[mat] = l = new List<int>();
            return l;
        }

        int Ecke(Vector3 p, Vector2 u)
        {
            p -= ursprung;
            v.Add(p);
            uv.Add(u);
            if (knochen != null)
            {
                var (a, b, k) = knochen(p);
                k = Mathf.Clamp01(k);
                g.Add(new BoneWeight
                {
                    boneIndex0 = k > .5f ? b : a, weight0 = Mathf.Max(k, 1 - k),
                    boneIndex1 = k > .5f ? a : b, weight1 = Mathf.Min(k, 1 - k),
                });
            }
            return v.Count - 1;
        }

        void Gitter(string mat, int nu, int nv, bool um, Func<int, int, (Vector3, Vector2)> f)
        {
            int o = v.Count;
            for (int j = 0; j <= nv; j++)
                for (int i = 0; i <= nu; i++) { var (p, u) = f(i, j); Ecke(p, u); }
            var l = Liste(mat);
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    int a = o + j * (nu + 1) + i, b = a + 1, c = a + nu + 1, d = c + 1;
                    if (um) l.AddRange(new[] { a, b, c, b, d, c });
                    else l.AddRange(new[] { a, c, b, b, c, d });
                }
        }

        /// ringe: Höhe y, Halbmesser x, Halbmesser z, Versatz z. schritt = Abstand der Zwischenringe,
        /// falte = Beule nach außen in Metern (Winkel, Höhe), eckig = 2 rund … 6 kastig
        public Bauteil Rohr(string mat, Vector4[] ringe, int seg, float schritt, Matrix4x4? M = null, float eckig = 2, bool zu = true,
            Func<float, float, float> falte = null, Rect? bild = null)
        {
            var m = M ?? Matrix4x4.identity;
            var b = bild ?? new Rect(0, 0, 1, 1);
            float y0 = ringe[0].x, y1 = ringe[^1].x;
            int n = Mathf.Max(2, Mathf.CeilToInt((y1 - y0) / schritt));
            var r = new List<Vector4>();
            for (int i = 0; i <= n; i++) r.Add(Ring(ringe, Mathf.Lerp(y0, y1, i / (float)n)));
            if (zu)
            {
                var a = r[0];
                var e = r[^1];
                float da = Mathf.Min(a.y, a.z) * .45f, de = Mathf.Min(e.y, e.z) * .45f;
                r.InsertRange(0, new[]
                {
                    new Vector4(a.x - da, .0003f, .0003f, a.w), new Vector4(a.x - da * .8f, a.y * .55f, a.z * .55f, a.w),
                    new Vector4(a.x - da * .35f, a.y * .87f, a.z * .87f, a.w),
                });
                r.AddRange(new[]
                {
                    new Vector4(e.x + de * .35f, e.y * .87f, e.z * .87f, e.w), new Vector4(e.x + de * .8f, e.y * .55f, e.z * .55f, e.w),
                    new Vector4(e.x + de, .0003f, .0003f, e.w),
                });
            }
            Gitter(mat, seg, r.Count - 1, m.determinant < 0, (i, j) =>
            {
                float w = i % seg * Mathf.PI * 2 / seg;
                var q = r[j];
                if (falte != null && q.x >= y0 && q.x <= y1) { float d = falte(w, q.x); q.y += d; q.z += d; }
                float hoch = Mathf.Clamp01((q.x - y0) / (y1 - y0));
                return (m.MultiplyPoint3x4(Punkt(q, eckig, w)), new Vector2(b.x + b.width * i / seg, b.y + b.height * hoch));
            });
            return this;
        }

        /// Gewölbte Platte auf einem Rohr: Mitte (Winkel, Höhe), halbe Breite im Winkel, halbe Höhe, Abstand vom Rohr
        public Bauteil Platte(string mat, Vector4[] ringe, float eckig, float winkel, float breite, float mitte, float hoch, float dick,
            Matrix4x4? M = null, Rect? bild = null)
        {
            const int NU = 16, NV = 10;
            var m = M ?? Matrix4x4.identity;
            var B = bild ?? new Rect(0, 0, 1, 1);
            float y0 = ringe[0].x, y1 = ringe[^1].x;
            static float Rand(float k) { k = k * 2 - 1; return Mathf.Sign(k) * (1 - Mathf.Pow(1 - Mathf.Abs(k), 1.7f)); }
            Gitter(mat, NU, NV, m.determinant < 0, (i, j) =>
            {
                float a = Rand(i / (float)NU), b = Rand(j / (float)NV), e = Mathf.Max(Mathf.Abs(a), Mathf.Abs(b));
                float h = dick * Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow(e, 9))) - .003f;
                float w = winkel + breite * a * Mathf.Sqrt(1 - .30f * b * b), y = mitte + hoch * b * Mathf.Sqrt(1 - .30f * a * a);
                var q = Ring(ringe, y);
                q.y += h;
                q.z += h;
                var u = new Vector2(Mathf.Repeat(w / (Mathf.PI * 2), 1), B.y + B.height * (y - y0) / (y1 - y0));
                return (m.MultiplyPoint3x4(Punkt(q, eckig, w)), u);
            });
            return this;
        }

        /// Runder Schlauch durch Punkte mit eigenem Halbmesser je Punkt (Finger, Rohre, Züge). fein = Zwischenpunkte je Stück.
        /// flach < 1 drückt den Querschnitt in Richtung „quer“ zusammen (hydrogeformte Rohre)
        public Bauteil Schlauch(string mat, Vector3[] p, float[] r, int seg = 12, int fein = 4, float flach = 1, Vector3? quer = null)
        {
            var o = new List<Vector4>();
            Vector4 A(int k) { k = Mathf.Clamp(k, 0, p.Length - 1); return new Vector4(p[k].x, p[k].y, p[k].z, r[Mathf.Min(k, r.Length - 1)]); }
            for (int i = 0; i < p.Length - 1; i++)
                for (int k = 0; k < fein; k++) o.Add(Kurve(A(i - 1), A(i), A(i + 1), A(i + 2), k / (float)fein));
            o.Add(A(p.Length - 1));
            Vector3 P(int i) { var q = o[Mathf.Clamp(i, 0, o.Count - 1)]; return new Vector3(q.x, q.y, q.z); }
            var dreh = new List<Quaternion>();
            var alt = Quaternion.FromToRotation(Vector3.up, P(1) - P(0));
            for (int i = 0; i < o.Count; i++)
            {
                alt = Quaternion.FromToRotation(alt * Vector3.up, P(i + 1) - P(i - 1)) * alt;
                dreh.Add(alt);
            }
            int n = o.Count;
            float laenge = 0;
            var weg = new float[n];
            for (int i = 1; i < n; i++) weg[i] = laenge += Vector3.Distance(P(i), P(i - 1));
            var qu = (quer ?? Vector3.right).normalized;
            // vorn und hinten je zwei Kappenringe
            Gitter(mat, seg, n + 3, false, (i, j) =>
            {
                int k = Mathf.Clamp(j - 2, 0, n - 1);
                float w = i % seg * Mathf.PI * 2 / seg;
                float rr = o[k].w * (j == 0 || j == n + 3 ? .01f : j == 1 || j == n + 2 ? .72f : 1);
                float vor = (j == 0 ? -.92f : j == 1 ? -.62f : j == n + 2 ? .62f : j == n + 3 ? .92f : 0) * Mathf.Min(1, .5f + .5f * flach);
                var ab = dreh[k] * new Vector3(Mathf.Cos(w) * rr, vor * o[k].w, Mathf.Sin(w) * rr);
                ab -= qu * (Vector3.Dot(ab, qu) * (1 - flach));
                return (P(k) + ab, new Vector2(i / (float)seg, weg[k]));
            });
            return this;
        }

        public Bauteil Stab(string mat, Vector3 a, Vector3 b, float r0, float r1 = -1, int seg = 12)
            => Schlauch(mat, new[] { a, b }, new[] { r0, r1 < 0 ? r0 : r1 }, seg, 1);

        /// Drehkörper um die x-Achse: profil = (x, Halbmesser). Außen liegt dort, wo x beim Weiterlaufen wächst
        public Bauteil Dreh(string mat, Vector2[] profil, int seg, Vector3 mitte, bool spiegeln = false, float kachel = 1)
        {
            Gitter(mat, seg, profil.Length - 1, spiegeln, (i, j) =>
            {
                float w = i % seg * Mathf.PI * 2 / seg;
                var q = profil[j];
                var p = new Vector3(spiegeln ? -q.x : q.x, Mathf.Sin(w) * q.y, Mathf.Cos(w) * q.y);
                return (mitte + p, new Vector2(i / (float)seg * kachel, j / (profil.Length - 1f)));
            });
            return this;
        }

        /// Teil eines Drehkörpers, Winkel in Grad (0 = vorn, 90 = oben)
        public Bauteil Bogen(string mat, Vector2[] profil, int seg, Vector3 mitte, float von, float bis, bool um)
        {
            Gitter(mat, seg, profil.Length - 1, um, (i, j) =>
            {
                float w = Mathf.Lerp(von, bis, i / (float)seg) * Mathf.Deg2Rad;
                var q = profil[j];
                return (mitte + new Vector3(q.x, Mathf.Sin(w) * q.y, Mathf.Cos(w) * q.y), new Vector2(i / (float)seg, j / (profil.Length - 1f)));
            });
            return this;
        }

        /// Ausgeschnittenes Blech in der Seitenansicht: umriss = (z, y) rundum (von der Mitte aus überall sichtbar), Dicke von x0 bis x1, fase = gebrochene Kante
        public Bauteil Blech(string mat, Vector2[] umriss, float x0, float x1, float fase = 0)
        {
            var m = umriss.Aggregate(default(Vector2), (a, b) => a + b) / umriss.Length;
            float fl = 0;
            for (int i = 0; i < umriss.Length; i++)
            {
                var a = umriss[i] - m;
                var b = umriss[(i + 1) % umriss.Length] - m;
                fl += a.x * b.y - a.y * b.x;
            }
            var u = fl > 0 ? umriss : umriss.Reverse().ToArray();
            int n = u.Length;
            Vector3 P(int i, float x, float ein)
            {
                var q = u[(i % n + n) % n];
                var nach = m - q;
                q += nach.normalized * Mathf.Min(ein, nach.magnitude);
                return new Vector3(x, q.y, q.x);
            }
            var l = Liste(mat);
            foreach (int s in new[] { -1, 1 })
            {
                float x = s < 0 ? x0 : x1;
                int o = Ecke(new Vector3(x, m.y, m.x), m);
                for (int i = 0; i <= n; i++) { var p = P(i, x, fase); Ecke(p, new Vector2(p.z, p.y)); }
                for (int i = 1; i <= n; i++) l.AddRange(s > 0 ? new[] { o, o + i + 1, o + i } : new[] { o, o + i, o + i + 1 });
            }
            var streifen = fase > 0
                ? new[] { (x0, fase, x0 + fase, 0f), (x0 + fase, 0f, x1 - fase, 0f), (x1 - fase, 0f, x1, fase) }
                : new[] { (x0, 0f, x1, 0f) };
            foreach (var (xa, ea, xb, eb) in streifen)
                for (int i = 0; i < n; i++)
                {
                    int a = Ecke(P(i, xa, ea), new Vector2(0, 0)), b = Ecke(P(i + 1, xa, ea), new Vector2(.02f, 0));
                    int c = Ecke(P(i, xb, eb), new Vector2(0, .02f)), d = Ecke(P(i + 1, xb, eb), new Vector2(.02f, .02f));
                    l.AddRange(new[] { a, c, b, b, c, d });
                }
            return this;
        }

        /// Kasten mit offenem Boden, oben schmaler (Reifenstollen). halb = halbe Größe, y zeigt nach außen
        public Bauteil Stollen(string mat, Matrix4x4 M, Vector3 halb, float oben)
        {
            Vector3 E(int x, int y, int z) => M.MultiplyPoint3x4(new Vector3(x * halb.x * (y > 0 ? oben : 1), y * halb.y, z * halb.z * (y > 0 ? oben : 1)));
            void Flaeche(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i = Ecke(a, new Vector2(0, 0));
                Ecke(b, new Vector2(0, .02f));
                Ecke(c, new Vector2(.02f, .02f));
                Ecke(d, new Vector2(.02f, 0));
                Liste(mat).AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            Flaeche(E(-1, 1, -1), E(-1, 1, 1), E(1, 1, 1), E(1, 1, -1));
            Flaeche(E(-1, -1, -1), E(-1, 1, -1), E(1, 1, -1), E(1, -1, -1));
            Flaeche(E(1, -1, 1), E(1, 1, 1), E(-1, 1, 1), E(-1, -1, 1));
            Flaeche(E(1, -1, -1), E(1, 1, -1), E(1, 1, 1), E(1, -1, 1));
            Flaeche(E(-1, -1, 1), E(-1, 1, 1), E(-1, 1, -1), E(-1, -1, -1));
            return this;
        }

        public Bauteil Kasten(string mat, Vector3 ort, Vector3 gr, Quaternion? dreh = null, float eckig = 6)
        {
            var r = new[] { new Vector4(-gr.y / 2, gr.x / 2, gr.z / 2), new Vector4(gr.y / 2, gr.x / 2, gr.z / 2) };
            return Rohr(mat, r, 24, 1, Matrix4x4.TRS(ort, dreh ?? Quaternion.identity, Vector3.one), eckig);
        }

        /// Brett oder Balken mit harten Kanten: Länge entlang x, UV in Metern. reihe schiebt das Bild, damit jedes Brett anders aussieht
        public Bauteil Brett(string mat, Matrix4x4 M, Vector3 gr, int reihe = 0)
        {
            var h = gr / 2;
            float versatz = reihe * .1923f;
            for (int a = 0; a < 3; a++)
                foreach (int s in new[] { -1, 1 })
                {
                    int b = (a + 1) % 3, c = (a + 2) % 3;
                    Vector3 P(int i, int j) { Vector3 q = default; q[a] = s * h[a]; q[b] = i * h[b]; q[c] = j * h[c]; return q; }
                    Vector2 U(Vector3 q) => a == 0 ? new Vector2(q.z, q.y + versatz) : new Vector2(q.x + reihe * .37f, (a == 1 ? q.z : q.y) + versatz);
                    var e = new[] { P(-1, -1), P(1, -1), P(1, 1), P(-1, 1) };
                    int o = v.Count;
                    foreach (var q in e) Ecke(M.MultiplyPoint3x4(q), U(q));
                    Liste(mat).AddRange(s > 0 ? new[] { o, o + 1, o + 2, o, o + 2, o + 3 } : new[] { o, o + 2, o + 1, o, o + 3, o + 2 });
                }
            return this;
        }

        /// Rechteckiges Tuch, von beiden Seiten zu sehen. bild = Ausschnitt der Textur, welle(u) = Ausschlag quer zum Tuch
        public Bauteil Tuch(string mat, Vector3 a, Vector3 b, Vector3 hoch, Rect bild, int nu, Func<float, float> welle = null, float hang = 0)
        {
            var quer = Vector3.Cross(hoch, b - a).normalized;
            foreach (bool um in new[] { false, true })
                Gitter(mat, nu, 1, um, (i, j) =>
                {
                    float u = i / (float)nu;
                    var p = Vector3.Lerp(a, b, u) + hoch * j + Vector3.down * (hang * 4 * u * (1 - u));
                    p += quer * ((welle?.Invoke(u) ?? 0) + (um ? .002f : -.002f));
                    return (p, new Vector2(bild.x + bild.width * (um ? 1 - u : u), bild.y + bild.height * j));
                });
            return this;
        }

        public Bauteil Kugel(string mat, Vector3 ort, Vector3 r, Quaternion? dreh = null, int seg = 14)
        {
            var M = Matrix4x4.TRS(ort, dreh ?? Quaternion.identity, Vector3.one);
            int n = seg * 2 / 3;
            Gitter(mat, seg, n, false, (i, j) =>
            {
                float a = Mathf.PI * j / n, w = i % seg * 2 * Mathf.PI / seg, s = Mathf.Max(.008f, Mathf.Sin(a));
                var p = new Vector3(Mathf.Cos(w) * s * r.x, -Mathf.Cos(a) * r.y, Mathf.Sin(w) * s * r.z);
                return (M.MultiplyPoint3x4(p), new Vector2(i / (float)seg, j / (float)n));
            });
            return this;
        }

        /// Unregelmäßiger Stein: Kugel mit Dellen, unten offen. UV in Metern
        public Bauteil Brocken(string mat, Vector3 ort, Vector3 r, Quaternion dreh, int seg, float saat)
        {
            int n = Mathf.Max(3, seg / 2);
            Gitter(mat, seg, n, false, (i, j) =>
            {
                float a = Mathf.PI * (.42f + .58f * j / n), w = i % seg * 2 * Mathf.PI / seg, s = Mathf.Max(.02f, Mathf.Sin(a));
                var p = new Vector3(Mathf.Cos(w) * s, -Mathf.Cos(a), Mathf.Sin(w) * s);
                float beule = .74f + .52f * Mathf.PerlinNoise(p.x * 1.4f + saat, p.z * 1.4f + p.y * 1.1f + saat * .7f);
                var q = ort + dreh * Vector3.Scale(p, r * (j == n ? .74f + .52f * Mathf.PerlinNoise(saat, saat * .7f + 1.1f) : beule));
                return (q, new Vector2(q.x + q.y * .5f, q.z + q.y * .5f));
            });
            return this;
        }

        /// Fertiges Netz (Glb-Modell) mit in dieses Teil nehmen
        public Bauteil Dazu(string mat, Mesh q, Matrix4x4 M)
        {
            int o = v.Count;
            var ev = q.vertices;
            var eu = q.uv;
            for (int i = 0; i < ev.Length; i++) Ecke(M.MultiplyPoint3x4(ev[i]), i < eu.Length ? eu[i] : default);
            Liste(mat).AddRange(q.triangles.Select(i => i + o));
            return this;
        }

        /// Normalen: Ecken am selben Ort werden geglättet, wenn ihre Flächen weniger als etwa 50° auseinanderliegen. Harte Kanten bleiben hart
        public Mesh AlsMesh(string name, out string[] mats)
        {
            var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.subMeshCount = t.Count;
            mats = t.Keys.ToArray();
            int i = 0;
            foreach (var l in t.Values) m.SetTriangles(l, i++, false);
            if (knochen != null) m.boneWeights = g.ToArray();
            m.RecalculateNormals();
            var n = m.normals;
            var neu = new Vector3[n.Length];
            var gleich = new Dictionary<Vector3Int, List<int>>();
            for (int k = 0; k < n.Length; k++)
            {
                var s = Vector3Int.RoundToInt(v[k] * 20000);
                if (!gleich.TryGetValue(s, out var l)) gleich[s] = l = new List<int>();
                l.Add(k);
            }
            foreach (var l in gleich.Values)
                foreach (int a in l)
                {
                    var summe = Vector3.zero;
                    foreach (int b in l) if (Vector3.Dot(n[a], n[b]) > .64f) summe += n[b];
                    neu[a] = summe.sqrMagnitude > 1e-8f ? summe.normalized : Vector3.up;
                }
            m.normals = neu;
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }
    }
}
