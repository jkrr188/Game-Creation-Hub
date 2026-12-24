// Winziger Unity-Ersatz: nur so viel, dass die Bau-Skripte des Derbys laufen und eine Szene aus Netzen, Lagen und Stoffen übrig bleibt
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace UnityEngine.Rendering { public enum IndexFormat { UInt16, UInt32 } public enum ShadowCastingMode { Off, On } public enum LightProbeUsage { Off } }
namespace UnityEngine
{
    using UnityEngine.Rendering;
    public class SerializeField : Attribute { }
    public class PreferBinarySerializationAttribute : Attribute { }
    public struct Vector2 { public float x, y; public Vector2(float a, float b) { x = a; y = b; } public static Vector2 one => new(1, 1); public float magnitude => Mathf.Sqrt(x * x + y * y); public float sqrMagnitude => x * x + y * y; public Vector2 normalized => this * (1 / Mathf.Max(magnitude, 1e-9f)); public static Vector2 operator +(Vector2 a, Vector2 b) => new(a.x + b.x, a.y + b.y); public static Vector2 operator -(Vector2 a, Vector2 b) => new(a.x - b.x, a.y - b.y); public static Vector2 operator *(Vector2 a, float k) => new(a.x * k, a.y * k); public static Vector2 operator /(Vector2 a, float k) => a * (1 / k); }
    public struct Vector3Int : IEquatable<Vector3Int> { public int x, y, z; public static Vector3Int RoundToInt(Vector3 v) => new() { x = (int)Math.Round(v.x), y = (int)Math.Round(v.y), z = (int)Math.Round(v.z) }; public bool Equals(Vector3Int o) => x == o.x && y == o.y && z == o.z; public override int GetHashCode() => HashCode.Combine(x, y, z); }
    public struct Vector4 { public float x, y, z, w; public Vector4(float a, float b, float c, float d) { x = a; y = b; z = c; w = d; } public static Vector4 operator +(Vector4 a, Vector4 b) => new(a.x + b.x, a.y + b.y, a.z + b.z, a.w + b.w); public static Vector4 operator -(Vector4 a, Vector4 b) => new(a.x - b.x, a.y - b.y, a.z - b.z, a.w - b.w); public static Vector4 operator *(float k, Vector4 a) => new(a.x * k, a.y * k, a.z * k, a.w * k); public static Vector4 operator *(Vector4 a, float k) => k * a; }
    public struct Rect { public float x, y, width, height; public Rect(float a, float b, float c, float d) { x = a; y = b; width = c; height = d; } public float xMin => x; public float yMin => y; public float xMax => x + width; public float yMax => y + height; public Vector2 size => new(width, height); public Vector2 position => new(x, y); public static Rect MinMaxRect(float a, float b, float c, float d) => new(a, b, c - a, d - b); }
    public struct Color { public float r, g, b, a; public Color(float r, float g, float b, float a = 1) { this.r = r; this.g = g; this.b = b; this.a = a; } public static Color white => new(1, 1, 1); public static Color operator *(Color c, float k) => new(c.r * k, c.g * k, c.b * k, c.a * k); }
    public struct Color32 { public byte r, g, b, a; public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; } }
    public struct Bounds { public Vector3 lo, hi; public Bounds(Vector3 m, Vector3 g) { lo = m - g / 2; hi = m + g / 2; } public Vector3 center => (lo + hi) / 2; public void Encapsulate(Bounds b) { lo = new(Mathf.Min(lo.x, b.lo.x), Mathf.Min(lo.y, b.lo.y), Mathf.Min(lo.z, b.lo.z)); hi = new(Mathf.Max(hi.x, b.hi.x), Mathf.Max(hi.y, b.hi.y), Mathf.Max(hi.z, b.hi.z)); } public void Expand(float a) { var q = new Vector3(a, a, a) / 2; lo -= q; hi += q; } public bool Contains(Vector3 p) => p.x >= lo.x && p.y >= lo.y && p.z >= lo.z && p.x <= hi.x && p.y <= hi.y && p.z <= hi.z; }
    public struct Matrix4x4
    {
        float[] m; float[] M => m ??= new float[16];   // spaltenweise wie Unity
        public float this[int z, int s] { get => M[s * 4 + z]; set { m = (float[])M.Clone(); m[s * 4 + z] = value; } }
        public static Matrix4x4 identity { get { var r = new Matrix4x4 { m = new float[16] }; r.m[0] = r.m[5] = r.m[10] = r.m[15] = 1; return r; } }
        public static Matrix4x4 TRS(Vector3 t, Quaternion q, Vector3 s) { var r = identity; Vector3 a = q * Vector3.right * s.x, b = q * Vector3.up * s.y, c = q * Vector3.forward * s.z; r.m = new[] { a.x, a.y, a.z, 0, b.x, b.y, b.z, 0, c.x, c.y, c.z, 0, t.x, t.y, t.z, 1 }; return r; }
        public static Matrix4x4 Scale(Vector3 s) => TRS(default, Quaternion.identity, s);
        public static Matrix4x4 operator *(Matrix4x4 a, Matrix4x4 b) { var r = new Matrix4x4 { m = new float[16] }; for (int s = 0; s < 4; s++) for (int z = 0; z < 4; z++) { float x = 0; for (int k = 0; k < 4; k++) x += a.M[k * 4 + z] * b.M[s * 4 + k]; r.m[s * 4 + z] = x; } return r; }
        public Vector3 MultiplyPoint3x4(Vector3 p) => new(M[0] * p.x + M[4] * p.y + M[8] * p.z + M[12], M[1] * p.x + M[5] * p.y + M[9] * p.z + M[13], M[2] * p.x + M[6] * p.y + M[10] * p.z + M[14]);
        public Vector3 MultiplyVector(Vector3 p) => new(M[0] * p.x + M[4] * p.y + M[8] * p.z, M[1] * p.x + M[5] * p.y + M[9] * p.z, M[2] * p.x + M[6] * p.y + M[10] * p.z);
        public float determinant { get { Vector3 a = new(M[0], M[1], M[2]), b = new(M[4], M[5], M[6]), c = new(M[8], M[9], M[10]); return Vector3.Dot(a, Vector3.Cross(b, c)); } }
        public Matrix4x4 transpose { get { var r = new Matrix4x4 { m = new float[16] }; for (int i = 0; i < 16; i++) r.m[i / 4 + i % 4 * 4] = M[i]; return r; } }
        public Matrix4x4 inverse { get { Vector3 a = new(M[0], M[1], M[2]), b = new(M[4], M[5], M[6]), c = new(M[8], M[9], M[10]), t = new(M[12], M[13], M[14]); float d = 1 / determinant; Vector3 x = Vector3.Cross(b, c) * d, y = Vector3.Cross(c, a) * d, z = Vector3.Cross(a, b) * d; return new Matrix4x4 { m = new[] { x.x, y.x, z.x, 0, x.y, y.y, z.y, 0, x.z, y.z, z.z, 0, -Vector3.Dot(x, t), -Vector3.Dot(y, t), -Vector3.Dot(z, t), 1 } }; } }
        public float[] Zahlen => (float[])M.Clone();
    }
    public class Object { public string name; public static implicit operator bool(Object o) => o is not null; public static T Instantiate<T>(T o) where T : Object => o is Mesh m ? (T)(Object)m.Kopie() : o; public static void Destroy(Object o) { } public static void DestroyImmediate(Object o) { } }
    public class ScriptableObject : Object { public static T CreateInstance<T>() where T : ScriptableObject, new() => new(); }
    public class Mesh : Object
    {
        public Vector3[] v = new Vector3[0], n = new Vector3[0]; public Vector2[] u = new Vector2[0], u1 = new Vector2[0]; public List<int[]> tri = new(); public IndexFormat indexFormat; public Bounds bounds; public bool isReadable => true;
        public Vector3[] vertices { get => (Vector3[])v.Clone(); set => v = (Vector3[])value.Clone(); } public Vector3[] normals { get => (Vector3[])n.Clone(); set => n = (Vector3[])value.Clone(); } public Vector2[] uv { get => u; set => u = value; }
        public int subMeshCount { get => tri.Count; set { while (tri.Count < value) tri.Add(new int[0]); while (tri.Count > value) tri.RemoveAt(tri.Count - 1); } }
        public void SetVertices(List<Vector3> l) => v = l.ToArray(); public void SetNormals(List<Vector3> l) => n = l.ToArray(); public void SetUVs(int k, List<Vector2> l) { if (k == 0) u = l.ToArray(); else u1 = l.ToArray(); } public void SetColors(List<Color32> l) { }
        public void SetTriangles(List<int> l, int i, bool b = true) => tri[i] = l.ToArray(); public void SetTriangles(int[] l, int i, bool b = true) => tri[i] = l;
        public BoneWeight[] boneWeights; public Matrix4x4[] bindposes;
        public void RecalculateNormals() { n = new Vector3[v.Length]; foreach (var t in tri) for (int i = 0; i < t.Length; i += 3) { var q = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]); n[t[i]] += q; n[t[i + 1]] += q; n[t[i + 2]] += q; } for (int i = 0; i < n.Length; i++) n[i] = n[i].normalized; }
        public void RecalculateTangents() { } public void RecalculateUVDistributionMetrics() { } public void Optimize() { } public void MarkDynamic() { }
        public void RecalculateBounds() { if (v.Length == 0) return; bounds = new Bounds(v[0], default); foreach (var p in v) bounds.Encapsulate(new Bounds(p, default)); }
        public Mesh Kopie() => new() { name = name, v = vertices, n = normals, u = u, u1 = u1, tri = tri, bounds = bounds };
    }
    public struct BoneWeight { public int boneIndex0, boneIndex1, boneIndex2, boneIndex3; public float weight0, weight1, weight2, weight3; }
    public class Texture : Object { public string pfad; } public class Texture2D : Texture { public Texture2D() { } public Texture2D(int w, int h, TextureFormat f, bool m) { } public void SetPixels32(Color32[] c) { } public byte[] EncodeToPNG() => new byte[1]; }
    public class Shader : Object { }
    public class Material : Object
    {
        public string shader; public Dictionary<string, float> f = new(); public Dictionary<string, Color> c = new(); public Dictionary<string, Texture> t = new(); public float kachel = 1; public bool enableInstancing; public (Stoffe.Satz s, float kachel, Color ton)[] schichten; public Texture2D maske;
        public void SetFloat(string n, float v) => f[n] = v; public void SetColor(string n, Color v) => c[n] = v; public Color GetColor(string n) => c.TryGetValue(n, out var x) ? x : Color.white; public void SetTexture(string n, Texture v) => t[n] = v;
    }
    public class MaterialPropertyBlock { public Color ton; public void SetColor(string n, Color c) => ton = c; }
    public class Component : Object
    {
        public GameObject gameObject; public Transform transform => gameObject.transform; public T GetComponent<T>() where T : Component => gameObject.GetComponent<T>();
        public T[] GetComponentsInChildren<T>(bool aus = false) where T : Component => gameObject.GetComponentsInChildren<T>(aus);
    }
    public class Behaviour : Component { } public class MonoBehaviour : Behaviour { }
    public class Renderer : Component { public bool enabled = true; public Material[] mats = new Material[0]; public Material[] sharedMaterials { get => mats; set => mats = value; } public Material sharedMaterial { get => mats[0]; set => mats = new[] { value }; } public ShadowCastingMode shadowCastingMode = ShadowCastingMode.On; public LightProbeUsage lightProbeUsage; public Bounds bounds; public Dictionary<int, Color> ton = new(); public void SetPropertyBlock(MaterialPropertyBlock b, int i) { if (b == null) ton.Remove(i); else ton[i] = b.ton; } }
    public class MeshRenderer : Renderer { } public class MeshFilter : Component { public Mesh sharedMesh; }
    public class ParticleSystem : Component { public struct EmitParams { public Vector3 position, velocity; public float startSize, startLifetime; public Color startColor; } public void Emit(EmitParams p, int n) { } }
    public struct LOD { public LOD(float f, Renderer[] r) { this.f = f; this.r = r; } public float f; public Renderer[] r; }
    public class LODGroup : Component { public void SetLODs(LOD[] l) { for (int i = 1; i < l.Length; i++) foreach (var r in l[i].r) r.gameObject.SetActive(false); } public void RecalculateBounds() { } }
    public class GameObject : Object
    {
        public Transform transform; public bool aktiv = true, isStatic; public List<Component> teile = new(); public GameObject(string n = "") { name = n; transform = new Transform { gameObject = this }; teile.Add(transform); }
        public T AddComponent<T>() where T : Component, new() { var c = new T { gameObject = this, name = name }; teile.Add(c); return c; } public T GetComponent<T>() where T : Component => teile.OfType<T>().FirstOrDefault(); public void SetActive(bool a) => aktiv = a; public bool activeSelf => aktiv;
        public T[] GetComponentsInChildren<T>(bool aus = false) where T : Component => transform.Alle(aus).SelectMany(t => t.gameObject.teile.OfType<T>()).ToArray();
    }
    public class Transform : Component, System.Collections.IEnumerable
    {
        public Transform parent; public List<Transform> kinder = new(); public Vector3 localPosition; public Vector3 localScale = new(1, 1, 1); public Quaternion localRotation = Quaternion.identity;
        public void SetParent(Transform p, bool bleib = true) { parent?.kinder.Remove(this); parent = p; p?.kinder.Add(this); }
        public IEnumerable<Transform> Alle(bool aus) { yield return this; foreach (var k in kinder.ToArray()) if (aus || k.gameObject.aktiv) foreach (var q in k.Alle(aus)) yield return q; }
        public Matrix4x4 localToWorldMatrix => (parent ? parent.localToWorldMatrix : Matrix4x4.identity) * Matrix4x4.TRS(localPosition, localRotation, localScale); public Matrix4x4 worldToLocalMatrix => localToWorldMatrix.inverse;
        public Vector3 position { get => localToWorldMatrix.MultiplyPoint3x4(default); set => localPosition = parent ? parent.worldToLocalMatrix.MultiplyPoint3x4(value) : value; } public Quaternion rotation { get => parent ? parent.rotation * localRotation : localRotation; set => localRotation = parent ? Quaternion.Inverse(parent.rotation) * value : value; }
        public Vector3 up => rotation * Vector3.up; public void SetPositionAndRotation(Vector3 p, Quaternion q) { position = p; rotation = q; } public Vector3 TransformDirection(Vector3 d) => rotation * d; public System.Collections.IEnumerator GetEnumerator() => kinder.GetEnumerator();
    }
    public static class Debug { public static void Log(object o) => Console.WriteLine(o); public static void LogError(object o) => Console.WriteLine("FEHLER " + o); }
    public static class Time { public static float time = 1, deltaTime = .016f; } public static class Physics { public static Vector3 gravity => new(0, -9.81f, 0); }
    public static class Random { static readonly System.Random r = new(3); public static float value => (float)r.NextDouble(); public static float Range(float a, float b) => a + value * (b - a); public static Vector3 insideUnitSphere => new Vector3(Range(-1, 1f), Range(-1, 1f), Range(-1, 1f)) * .57f; }
    public static class JsonUtility { public static T FromJson<T>(string s) => Newtonsoft.Json.JsonConvert.DeserializeObject<T>(s); }
    public static class Application { public static string dataPath => ""; }
}
namespace UnityEditor { using UnityEngine; public enum StaticEditorFlags { OccluderStatic = 1, OccludeeStatic = 2, ReflectionProbeStatic = 4 } public static class GameObjectUtility { public static void SetStaticEditorFlags(GameObject o, StaticEditorFlags f) { } } public static class AssetDatabase { public static bool Contains(Object o) => false; public static void AddObjectToAsset(Object a, Object b) { } public static void DeleteAsset(string p) { } public static void CreateAsset(Object o, string p) { } public static void ImportAsset(string p) { } } public static class EditorUtility { public static void SetDirty(Object o) { } } }

/// Gleiche Aufrufe wie Basis/Editor/Stoffe.cs, merkt sich nur Farben, Texturen und Kachelgröße
public static class Stoffe
{
    public struct Satz { public UnityEngine.Texture2D farbe, normal, maske; }
    public static readonly Dictionary<string, UnityEngine.Material> m = new(); public static string Aus = Los.KRATZ + "/Erzeugt";
    static UnityEngine.Texture2D B(string p) => new() { pfad = p };
    public static UnityEngine.Color Hex(string h) { int k = Convert.ToInt32(h.Substring(1), 16); float L(int x) => (float)Math.Pow((x & 255) / 255f, 1); return new(L(k >> 16), L(k >> 8), L(k)); }
    public static UnityEngine.Material Hol(string n) { if (m.TryGetValue(n, out var x)) return x; Console.WriteLine("FEHLER Material fehlt: " + n); return m[n] = Glatt(n, "#ff00ff", 0); }
    public static bool Gibt(string n) => m.ContainsKey(n);
    public static UnityEngine.Texture2D Tex(string p, bool normal = false, bool linear = false, bool klemmen = false, int max = 2048, bool strom = true) { if (!File.Exists(p)) Console.WriteLine("FEHLER Textur fehlt: " + p); return B(p); }
    public static Satz Bib(string g, string id) { string o = $"../../../../assets/library/{g}/{id}/"; if (!File.Exists(o + "color.jpg")) Console.WriteLine("FEHLER Bib: " + o); return new Satz { farbe = B(o + "color.jpg"), normal = B(o + "normal.jpg"), maske = B(o + "rough.jpg") }; }
    public static Satz Modell(string p, string g = "2k", bool blatt = false) => new() { farbe = Tex($"{p}_farbe_{g}.jpg"), normal = Tex($"{p}_nor_gl_{g}.jpg"), maske = Tex($"{p}_arm_{g}.jpg") };
    public static UnityEngine.Material Neu(string n, string shader) => m[n] = new UnityEngine.Material { name = n, shader = shader };
    public static UnityEngine.Material Lit(string n, Satz s, float kachel, UnityEngine.Color? ton = null, float g0 = 0, float g1 = 1, float nst = 1, Action<UnityEngine.Material> mehr = null) { var x = Neu(n, "HDRP/Lit"); x.SetColor("_BaseColor", ton ?? UnityEngine.Color.white); x.SetFloat("g0", g0); x.SetFloat("g1", g1); x.SetFloat("nst", nst); x.kachel = kachel; if (s.farbe) x.SetTexture("farbe", s.farbe); if (s.normal) x.SetTexture("normal", s.normal); if (s.maske) x.SetTexture("maske", s.maske); mehr?.Invoke(x); return x; }
    public static UnityEngine.Material Glatt(string n, string farbe, float glatt, float metall = 0, Action<UnityEngine.Material> mehr = null) => Lit(n, default, 1, Hex(farbe), 0, glatt, 1, x => { x.SetFloat("_Metallic", metall); mehr?.Invoke(x); });
    public static UnityEngine.Material Schichten(string n, UnityEngine.Texture2D maske, params (Satz s, float kachel, UnityEngine.Color ton, float g0, float g1, float nst)[] l) { var x = Neu(n, "HDRP/LayeredLit"); x.maske = maske; x.schichten = l.Select(q => (q.s, q.kachel, q.ton)).ToArray(); return x; }
    public static UnityEngine.Material Decal(string n, UnityEngine.Texture2D farbe, UnityEngine.Texture2D normal, UnityEngine.Color ton, float glatt = -1, float a = 1) { var x = Neu(n, "Decal"); x.SetTexture("farbe", farbe); x.SetFloat("_Alpha", a); return x; }
    public static void Durchsichtig(UnityEngine.Material x, float a) => x.SetFloat("_Alpha", a);
    public static void Leuchtet(UnityEngine.Material x, UnityEngine.Color c, float nits, UnityEngine.Texture t = null) { x.SetColor("_Emissive", c); x.SetFloat("_Nits", nits); if (t) x.SetTexture("leucht", t); }
}
