using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// Kleiner Netz-Baukasten: sammelt Flächen je Material und macht daraus ein Mesh.
/// UV0 = Meter (Kastenprojektion), UV1 = Meter / 16 (für die großen Masken), Farbe = Gewicht der Masken.
public class Netz
{
    readonly List<Vector3> v = new(), n = new();
    readonly List<Vector2> uv = new(), uv1 = new();
    readonly List<Color32> c = new();
    readonly Dictionary<string, List<int>> dreiecke = new();
    public Matrix4x4 M = Matrix4x4.identity;
    readonly Stack<Matrix4x4> stapel = new();
    public Color32 farbe = new(255, 255, 255, 255);
    public Vector2 versatz;
    public int Ecken => v.Count;

    public void Push(Matrix4x4 m) { stapel.Push(M); M *= m; }
    public void Push(Vector3 p, float yaw = 0) => Push(Matrix4x4.TRS(p, Quaternion.Euler(0, yaw, 0), Vector3.one));
    public void Pop() => M = stapel.Pop();
    List<int> T(string mat) { if (!dreiecke.TryGetValue(mat, out var l)) dreiecke[mat] = l = new List<int>(); return l; }

    static Vector2 Kasten(Vector3 p, Vector3 nn)
    {
        float x = Mathf.Abs(nn.x), y = Mathf.Abs(nn.y), z = Mathf.Abs(nn.z);
        return y > .87f ? new Vector2(p.x, p.z) : x > z ? new Vector2(p.z * Mathf.Sign(nn.x), p.y) : new Vector2(-p.x * Mathf.Sign(nn.z), p.y);
    }
    public int Ecke(Vector3 p, Vector3 nn, Vector2? u = null)
    {
        var k = u ?? Kasten(p, nn) + versatz;
        v.Add(M.MultiplyPoint3x4(p)); n.Add(M.MultiplyVector(nn).normalized); uv.Add(k); uv1.Add((Kasten(p, nn) + new Vector2(versatz.x * 3.7f, 0)) / 16f); c.Add(farbe);
        return v.Count - 1;
    }
    public void Dreieck(string mat, int a, int b, int d) { var t = T(mat); t.Add(a); t.Add(b); t.Add(d); }

    /// Vier Ecken im Kreis; die Vorderseite zeigt nach nn.
    public void Flaeche(string mat, Vector3 a, Vector3 b, Vector3 d, Vector3 e, Vector3 nn, Rect? r = null)
    {
        Vector2? ua = null, ub = null, ud = null, ue = null;
        if (r is { } q) { ua = new Vector2(q.xMin, q.yMin); ub = new Vector2(q.xMin, q.yMax); ud = new Vector2(q.xMax, q.yMax); ue = new Vector2(q.xMax, q.yMin); }
        int i = Ecke(a, nn, ua), j = Ecke(b, nn, ub), k = Ecke(d, nn, ud), l = Ecke(e, nn, ue);
        if (Vector3.Dot(Vector3.Cross(b - a, d - a), nn) >= 0) { Dreieck(mat, i, j, k); Dreieck(mat, i, k, l); }
        else { Dreieck(mat, i, k, j); Dreieck(mat, i, l, k); }
    }
    /// Rechteck in der Fassadenebene z (Vorderseite +Z)
    public void Wand(string mat, float x0, float x1, float y0, float y1, float z)
    {
        if (x1 - x0 < 1e-4f || y1 - y0 < 1e-4f) return;
        Flaeche(mat, new(x1, y0, z), new(x1, y1, z), new(x0, y1, z), new(x0, y0, z), Vector3.forward);
    }

    /// Kasten mit gebrochenen Kanten: fängt Licht an den Kanten, wirkt nicht wie Pappe.
    public void Kasten(string mat, Vector3 m, Vector3 g, float f = 0)
    {
        var h = g / 2; f = Mathf.Min(f, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * .9f);
        for (int a = 0; a < 3; a++) for (int s = -1; s <= 1; s += 2)
        {
            int b = (a + 1) % 3, d = (a + 2) % 3; Vector3 nn = default, p = default; nn[a] = s; p[a] = s * h[a];
            Vector3 P(int i, int j) { var q = p; q[b] = i * (h[b] - f); q[d] = j * (h[d] - f); return m + q; }
            Flaeche(mat, P(-1, -1), P(-1, 1), P(1, 1), P(1, -1), nn);
            if (f <= 0) continue;
            for (int t = -1; t <= 1; t += 2)
            {   // Kante zwischen Achse a (s) und b (t)
                Vector3 e0 = default, e1 = default; e0[a] = s * h[a]; e0[b] = t * (h[b] - f); e1[a] = s * (h[a] - f); e1[b] = t * h[b];
                var k0 = e0; var k1 = e1; k0[d] = -(h[d] - f); k1[d] = k0[d]; var l0 = e0; var l1 = e1; l0[d] = h[d] - f; l1[d] = l0[d];
                Vector3 en = default; en[a] = s; en[b] = t; Flaeche(mat, m + k0, m + l0, m + l1, m + k1, en.normalized);
            }
        }
        if (f > 0) for (int i = 0; i < 8; i++)
        {
            var s = new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1); var nn = s.normalized;
            Vector3 q0 = Vector3.Scale(s, new(h.x, h.y - f, h.z - f)), q1 = Vector3.Scale(s, new(h.x - f, h.y, h.z - f)), q2 = Vector3.Scale(s, new(h.x - f, h.y - f, h.z));
            int a = Ecke(m + q0, nn), b = Ecke(m + q1, nn), d = Ecke(m + q2, nn);
            if (Vector3.Dot(Vector3.Cross(q1 - q0, q2 - q0), nn) >= 0) Dreieck(mat, a, b, d); else Dreieck(mat, a, d, b);
        }
    }

    /// Gesims: Profil (x = Abstand vor der Wand, y = Höhe), von unten nach oben, entlang X gezogen, mit Kappen
    public void Profil(string mat, Vector2[] p, float x0, float x1, float y, float z, bool kappen = true)
    {
        for (int i = 0; i < p.Length - 1; i++)
        {
            Vector2 a = p[i], b = p[i + 1], d = b - a; if (d.sqrMagnitude < 1e-8f) continue;
            var nn = new Vector3(0, -d.x, d.y).normalized;
            Flaeche(mat, new(x1, y + a.y, z + a.x), new(x1, y + b.y, z + b.x), new(x0, y + b.y, z + b.x), new(x0, y + a.y, z + a.x), nn);
        }
        if (!kappen) return;
        for (int s = -1; s <= 1; s += 2)
        {
            float x = s < 0 ? x0 : x1; var nn = new Vector3(s, 0, 0); float ym = (p[0].y + p[^1].y) / 2; int m = Ecke(new(x, y + ym, z), nn);
            for (int i = 0; i < p.Length - 1; i++)
            {
                Vector3 a = new(x, y + p[i].y, z + p[i].x), b = new(x, y + p[i + 1].y, z + p[i + 1].x); int ia = Ecke(a, nn), ib = Ecke(b, nn);
                if (Vector3.Dot(Vector3.Cross(a - new Vector3(x, y + ym, z), b - a), nn) >= 0) Dreieck(mat, m, ia, ib); else Dreieck(mat, m, ib, ia);
            }
        }
    }

    /// Rohr/Stange zwischen zwei Punkten (r0 → r1), glatt schattiert
    public void Rohr(string mat, Vector3 a, Vector3 b, float r0, float r1 = -1, int ecken = 8, bool kappen = false)
    {
        if (r1 < 0) r1 = r0; var d = (b - a).normalized; var s = Vector3.Cross(d, Mathf.Abs(d.y) > .9f ? Vector3.right : Vector3.up).normalized; var t = Vector3.Cross(d, s);
        float l = Vector3.Distance(a, b); int start = v.Count;
        for (int i = 0; i <= ecken; i++)
        {
            float w = i * Mathf.PI * 2 / ecken; var nn = s * Mathf.Cos(w) + t * Mathf.Sin(w); float u = i / (float)ecken * Mathf.PI * 2 * Mathf.Max(r0, .02f);
            Ecke(a + nn * r0, nn, new(u, 0)); Ecke(b + nn * r1, nn, new(u, l));
        }
        for (int i = 0; i < ecken; i++) { int k = start + i * 2; Dreieck(mat, k, k + 2, k + 1); Dreieck(mat, k + 2, k + 3, k + 1); }
        if (!kappen) return;
        foreach (var (p, nn, r) in new[] { (a, -d, r0), (b, d, r1) })
        {
            int m = Ecke(p, nn); for (int i = 0; i <= ecken; i++) { float w = i * Mathf.PI * 2 / ecken; Ecke(p + (s * Mathf.Cos(w) + t * Mathf.Sin(w)) * r, nn); }
            for (int i = 1; i <= ecken; i++) if (nn == d) Dreieck(mat, m, m + i, m + i + 1); else Dreieck(mat, m, m + i + 1, m + i);
        }
    }

    /// Unregelmäßiger Brocken (Betonstück, Putz, Ziegelrest)
    public void Brocken(string mat, Vector3 p, Vector3 g, System.Random r)
    {
        float Z(float a, float b) => a + (float)r.NextDouble() * (b - a);
        var e = new Vector3[8]; for (int i = 0; i < 8; i++) e[i] = Vector3.Scale(new Vector3((i & 1) - .5f, ((i & 2) >> 1) - .5f, ((i & 4) >> 2) - .5f), g) + Vector3.Scale(new Vector3(Z(-.25f, .25f), Z(-.25f, .25f), Z(-.25f, .25f)), g);
        Push(Matrix4x4.TRS(p, Quaternion.Euler(Z(-25, 25), Z(0, 360), Z(-25, 25)), Vector3.one));
        foreach (var q in new[] { new[] { 0, 2, 3, 1 }, new[] { 4, 6, 7, 5 }, new[] { 0, 4, 6, 2 }, new[] { 1, 5, 7, 3 }, new[] { 0, 1, 5, 4 }, new[] { 2, 3, 7, 6 } })
        {
            var mitte = (e[q[0]] + e[q[1]] + e[q[2]] + e[q[3]]) / 4;
            for (int k = 0; k < 2; k++)
            {
                Vector3 a = e[q[0]], b = e[q[k + 1]], d = e[q[k + 2]], nn = Vector3.Cross(b - a, d - a).normalized; bool um = Vector3.Dot(nn, mitte) < 0; if (um) nn = -nn;
                int i0 = Ecke(a, nn), i1 = Ecke(b, nn), i2 = Ecke(d, nn); if (um) Dreieck(mat, i0, i2, i1); else Dreieck(mat, i0, i1, i2);
            }
        }
        Pop();
    }

    public Mesh AlsMesh(string name, out string[] mats)
    {
        var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetUVs(1, uv1); m.SetColors(c);
        mats = new string[dreiecke.Count]; m.subMeshCount = dreiecke.Count; int i = 0;
        foreach (var (k, t) in dreiecke) { mats[i] = k; m.SetTriangles(t, i++, false); }
        m.RecalculateBounds(); m.RecalculateTangents(); return m;
    }
}

/// Zufall mit festem Startwert, damit jeder Bau gleich aussieht
public class Zufall
{
    public readonly System.Random r; public Zufall(int s) => r = new System.Random(s);
    public float Z(float a = 0, float b = 1) => a + (float)r.NextDouble() * (b - a);
    public int I(int a, int b) => r.Next(a, b);
    public bool Ja(float p) => r.NextDouble() < p;
    public T Aus<T>(params T[] l) => l[r.Next(l.Length)];
}
