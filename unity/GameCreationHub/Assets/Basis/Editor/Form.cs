using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

/// Runde Formen aus Querschnitten (Körperteile, Kunststoff): glatt schattiert, UV = Winkel × Höhe
public class Form
{
    readonly List<Vector3> v = new(); readonly List<Vector2> uv = new(); readonly Dictionary<string, List<int>> t = new();
    List<int> T(string m) { if (!t.TryGetValue(m, out var l)) t[m] = l = new(); return l; }
    static Vector4 Kurve(Vector4 a, Vector4 b, Vector4 c, Vector4 d, float q) => .5f * (2 * b + (c - a) * q + (2 * a - 5 * b + 4 * c - d) * q * q + (3 * b - a - 3 * c + d) * q * q * q);

    /// ringe: Höhe y, Halbmesser x, Halbmesser z, Versatz z. fein = Zwischenringe, eckig = 2 rund … 4 kastig
    public Form Loft(string mat, Vector4[] ringe, int seg = 20, int fein = 3, Matrix4x4? M = null, float eckig = 2, bool zu = true)
    {
        var m = M ?? Matrix4x4.identity; var r = new List<Vector4>(); int n = ringe.Length; Vector4 R(int i) => ringe[Mathf.Clamp(i, 0, n - 1)];
        for (int i = 0; i < n - 1; i++) for (int k = 0; k < fein; k++) r.Add(Kurve(R(i - 1), R(i), R(i + 1), R(i + 2), k / (float)fein)); r.Add(ringe[^1]);
        if (zu) { var a = r[0]; var b = r[^1]; float da = Mathf.Min(a.y, a.z) * .45f, db = Mathf.Min(b.y, b.z) * .45f; r.InsertRange(0, new[] { new Vector4(a.x - da, .001f, .001f, a.w), new(a.x - da * .8f, a.y * .55f, a.z * .55f, a.w), new(a.x - da * .35f, a.y * .87f, a.z * .87f, a.w) }); r.AddRange(new[] { new Vector4(b.x + db * .35f, b.y * .87f, b.z * .87f, b.w), new(b.x + db * .8f, b.y * .55f, b.z * .55f, b.w), new(b.x + db, .001f, .001f, b.w) }); }
        int o = v.Count; float y0 = r[0].x, y1 = r[^1].x;
        foreach (var q in r) for (int i = 0; i <= seg; i++) { float w = i * Mathf.PI * 2 / seg, c = Mathf.Cos(w), s = Mathf.Sin(w), e = 2 / eckig; v.Add(m.MultiplyPoint3x4(new(Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), e) * Mathf.Max(0, q.y), q.x, Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), e) * Mathf.Max(0, q.z) + q.w))); uv.Add(new(i / (float)seg, (q.x - y0) / (y1 - y0))); }
        var l = T(mat); bool um = m.determinant < 0; for (int j = 0; j < r.Count - 1; j++) for (int i = 0; i < seg; i++) { int a = o + j * (seg + 1) + i, b = a + 1, c = a + seg + 1, d = c + 1; if (um) l.AddRange(new[] { a, b, c, b, d, c }); else l.AddRange(new[] { a, c, b, b, c, d }); }
        return this;
    }
    public Form Kugel(string mat, Vector3 ort, Vector3 r, Quaternion? dreh = null, int seg = 20) { var k = new Vector4[9]; for (int i = 0; i < 9; i++) { float w = Mathf.PI * i / 8, s = Mathf.Max(.004f, Mathf.Sin(w)); k[i] = new(-Mathf.Cos(w) * r.y, s * r.x, s * r.z, 0); } return Loft(mat, k, seg, 2, Matrix4x4.TRS(ort, dreh ?? Quaternion.identity, Vector3.one), 2, false); }
    /// Schlauch durch Punkte (Finger, Lenker, Rohre)
    public Form Schlauch(string mat, float r, params Vector3[] p)
    {
        for (int i = 0; i < p.Length - 1; i++) { var d = p[i + 1] - p[i]; Loft(mat, new[] { new Vector4(0, r, r, 0), new(d.magnitude, r, r, 0) }, 10, 1, Matrix4x4.TRS(p[i], Quaternion.FromToRotation(Vector3.up, d), Vector3.one)); } return this;
    }
    public Form Kasten(string mat, Vector3 ort, Vector3 g, Quaternion? dreh = null, float eckig = 6) => Loft(mat, new[] { new Vector4(-g.y / 2, g.x / 2, g.z / 2, 0), new(g.y / 2, g.x / 2, g.z / 2, 0) }, 24, 1, Matrix4x4.TRS(ort, dreh ?? Quaternion.identity, Vector3.one), eckig);
    public Mesh AlsMesh(string name, out string[] mats)
    {
        var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.SetVertices(v); m.SetUVs(0, uv); m.subMeshCount = t.Count; mats = t.Keys.ToArray(); int i = 0; foreach (var l in t.Values) m.SetTriangles(l, i++, false);
        m.RecalculateNormals(); // Naht (erster/letzter Punkt je Ring) glätten
        var n = m.normals; var gleich = new Dictionary<Vector3Int, Vector3>(); Vector3Int S(Vector3 p) => Vector3Int.RoundToInt(p * 20000); for (int k = 0; k < n.Length; k++) { gleich.TryGetValue(S(v[k]), out var q); gleich[S(v[k])] = q + n[k]; } for (int k = 0; k < n.Length; k++) n[k] = gleich[S(v[k])].normalized; m.normals = n; m.RecalculateTangents(); m.RecalculateBounds(); return m;
    }
}
