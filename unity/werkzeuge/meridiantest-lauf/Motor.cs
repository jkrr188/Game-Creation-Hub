// Kleiner bewegter Nachbau von Unity: Objekte, Awake/Start/Update/LateUpdate, Coroutinen, Netze, Lagen. So läuft der echte Spielablauf von Meridian ohne Unity.
// Gezeichnet wird nichts, Los.cs schreibt auf Wunsch die Szene als Datei für szene.py (Blender).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;

namespace UnityEngine
{
    public class RuntimeInitializeOnLoadMethodAttribute : Attribute { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType t) { } }
    public enum RuntimeInitializeLoadType { SubsystemRegistration }
    public class SerializeField : Attribute { } public class HeaderAttribute : Attribute { public HeaderAttribute(string s) { } }
    public class DefaultExecutionOrder : Attribute { public int order; public DefaultExecutionOrder(int o) { order = o; } }
    public static class Mathf
    {
        public const float PI = (float)Math.PI, Deg2Rad = PI / 180, Rad2Deg = 180 / PI;
        public static float Abs(float a) => Math.Abs(a); public static int Abs(int a) => Math.Abs(a); public static float Sin(float a) => MathF.Sin(a); public static float Cos(float a) => MathF.Cos(a); public static float Tan(float a) => MathF.Tan(a); public static float Atan2(float a, float b) => MathF.Atan2(a, b); public static float Acos(float a) => MathF.Acos(a); public static float Sqrt(float a) => MathF.Sqrt(a); public static float Sign(float a) => a < 0 ? -1 : 1; public static float Exp(float a) => MathF.Exp(a); public static float Pow(float a, float b) => MathF.Pow(a, b); public static float Round(float a) => MathF.Round(a);
        public static float Max(float a, float b) => a > b ? a : b; public static float Min(float a, float b) => a < b ? a : b; public static int Max(int a, int b) => a > b ? a : b; public static int Min(int a, int b) => a < b ? a : b;
        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v; public static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v; public static float Clamp01(float v) => Clamp(v, 0, 1); public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t); public static float InverseLerp(float a, float b, float v) => a == b ? 0 : Clamp01((v - a) / (b - a));
        public static float MoveTowards(float a, float b, float d) => Abs(b - a) <= d ? b : a + Sign(b - a) * d; public static float SmoothStep(float a, float b, float t) { t = Clamp01(t); t = t * t * (3 - 2 * t); return a + (b - a) * t; }
        public static float Repeat(float t, float l) => Clamp(t - MathF.Floor(t / l) * l, 0f, l); public static float DeltaAngle(float a, float b) { float d = Repeat(b - a, 360f); return d > 180f ? d - 360f : d; }
        public static int RoundToInt(float v) => (int)MathF.Round(v); public static int FloorToInt(float v) => (int)MathF.Floor(v); public static int CeilToInt(float v) => (int)MathF.Ceiling(v); public static float PerlinNoise(float a, float b) => .5f + .4f * MathF.Sin(a * 1.7f + b * 2.3f);
    }
    public struct Vector2
    {
        public float x, y; public Vector2(float a, float b) { x = a; y = b; } public static Vector2 zero => default; public static Vector2 one => new(1, 1); public static Vector2 up => new(0, 1); public static Vector2 right => new(1, 0); public float sqrMagnitude => x * x + y * y; public float magnitude => MathF.Sqrt(sqrMagnitude); public Vector2 normalized { get { float m = magnitude; return m > 1e-5f ? this * (1 / m) : default; } }
        public static Vector2 operator +(Vector2 a, Vector2 b) => new(a.x + b.x, a.y + b.y); public static Vector2 operator -(Vector2 a, Vector2 b) => new(a.x - b.x, a.y - b.y); public static Vector2 operator *(Vector2 a, float k) => new(a.x * k, a.y * k); public static Vector2 Lerp(Vector2 a, Vector2 b, float t) => a + (b - a) * Mathf.Clamp01(t);
        public static implicit operator Vector2(Vector3 v) => new(v.x, v.y);
    }
    public struct Vector2Int { public int x, y; public Vector2Int(int a, int b) { x = a; y = b; } }
    public struct Vector4 { public float x, y, z, w; public Vector4(float a, float b, float c, float d) { x = a; y = b; z = c; w = d; } public static Vector4 operator *(Vector4 a, float k) => new(a.x * k, a.y * k, a.z * k, a.w * k); public static Vector4 operator +(Vector4 a, Vector4 b) => new(a.x + b.x, a.y + b.y, a.z + b.z, a.w + b.w); }
    public struct Vector3
    {
        public float x, y, z; public Vector3(float a, float b, float c = 0) { x = a; y = b; z = c; }
        public static Vector3 zero => default; public static Vector3 one => new(1, 1, 1); public static Vector3 up => new(0, 1, 0); public static Vector3 right => new(1, 0, 0); public static Vector3 forward => new(0, 0, 1); public static Vector3 back => new(0, 0, -1);
        public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.x + b.x, a.y + b.y, a.z + b.z); public static Vector3 operator -(Vector3 a, Vector3 b) => new(a.x - b.x, a.y - b.y, a.z - b.z); public static Vector3 operator -(Vector3 a) => new(-a.x, -a.y, -a.z);
        public static Vector3 operator *(Vector3 a, float k) => new(a.x * k, a.y * k, a.z * k); public static Vector3 operator *(float k, Vector3 a) => a * k; public static Vector3 operator /(Vector3 a, float k) => a * (1 / k); public static bool operator ==(Vector3 a, Vector3 b) => (a - b).sqrMagnitude < 1e-10f; public static bool operator !=(Vector3 a, Vector3 b) => !(a == b); public override bool Equals(object o) => o is Vector3 v && v == this; public override int GetHashCode() => 0;
        public float sqrMagnitude => x * x + y * y + z * z; public float magnitude => MathF.Sqrt(sqrMagnitude); public Vector3 normalized { get { var m = magnitude; return m > 1e-5f ? this / m : default; } } public void Normalize() { this = normalized; }
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z; public static Vector3 Cross(Vector3 a, Vector3 b) => new(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude; public static Vector3 LerpUnclamped(Vector3 a, Vector3 b, float t) => a + (b - a) * t; public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => LerpUnclamped(a, b, Mathf.Clamp01(t)); public static Vector3 Slerp(Vector3 a, Vector3 b, float t) => Lerp(a, b, t).normalized;
        public static Vector3 ProjectOnPlane(Vector3 v, Vector3 n) => n.sqrMagnitude < 1e-9f ? v : v - n * (Dot(v, n) / n.sqrMagnitude); public static float Angle(Vector3 a, Vector3 b) => MathF.Acos(Mathf.Clamp(Dot(a.normalized, b.normalized), -1, 1)) * Mathf.Rad2Deg;
        public bool Heil => float.IsFinite(x + y + z);
    }
    public struct Quaternion
    {
        public float x, y, z, w; public Quaternion(float a, float b, float c, float d) { x = a; y = b; z = c; w = d; }
        public static Quaternion identity => new(0, 0, 0, 1);
        public static Quaternion operator *(Quaternion a, Quaternion b) => new(a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y, a.w * b.y + a.y * b.w + a.z * b.x - a.x * b.z, a.w * b.z + a.z * b.w + a.x * b.y - a.y * b.x, a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);
        public static Vector3 operator *(Quaternion q, Vector3 v) { var u = new Vector3(q.x, q.y, q.z); var t = Vector3.Cross(u, v) * 2; return v + t * q.w + Vector3.Cross(u, t); }
        public static Quaternion Inverse(Quaternion q) => new(-q.x, -q.y, -q.z, q.w);
        Quaternion Normal() { float m = MathF.Sqrt(x * x + y * y + z * z + w * w); return new(x / m, y / m, z / m, w / m); }
        public static Quaternion AngleAxis(float g, Vector3 a) { a = a.normalized; float s = MathF.Sin(g * Mathf.Deg2Rad / 2); return new(a.x * s, a.y * s, a.z * s, MathF.Cos(g * Mathf.Deg2Rad / 2)); }
        public static Quaternion Euler(float x, float y, float z) => AngleAxis(y, Vector3.up) * AngleAxis(x, Vector3.right) * AngleAxis(z, new Vector3(0, 0, 1));
        public static Quaternion FromToRotation(Vector3 a, Vector3 b)
        {
            a = a.normalized; b = b.normalized; float d = Vector3.Dot(a, b); if (d < -.99999f) return AngleAxis(180, Vector3.Cross(a, Math.Abs(a.y) < .9f ? Vector3.up : Vector3.right));
            var c = Vector3.Cross(a, b); return new Quaternion(c.x, c.y, c.z, 1 + d).Normal();
        }
        public static Quaternion LookRotation(Vector3 f) => LookRotation(f, Vector3.up);
        public static Quaternion LookRotation(Vector3 f, Vector3 u)
        {
            f = f.normalized; if (f.sqrMagnitude < .5f) return identity; var r = Vector3.Cross(u, f).normalized; if (r.sqrMagnitude < .5f) return FromToRotation(new Vector3(0, 0, 1), f); u = Vector3.Cross(f, r);
            float m00 = r.x, m01 = u.x, m02 = f.x, m10 = r.y, m11 = u.y, m12 = f.y, m20 = r.z, m21 = u.z, m22 = f.z, t = m00 + m11 + m22, s;
            if (t > 0) { s = MathF.Sqrt(t + 1) * 2; return new((m21 - m12) / s, (m02 - m20) / s, (m10 - m01) / s, s / 4); }
            if (m00 > m11 && m00 > m22) { s = MathF.Sqrt(1 + m00 - m11 - m22) * 2; return new(s / 4, (m01 + m10) / s, (m02 + m20) / s, (m21 - m12) / s); }
            if (m11 > m22) { s = MathF.Sqrt(1 + m11 - m00 - m22) * 2; return new((m01 + m10) / s, s / 4, (m12 + m21) / s, (m02 - m20) / s); }
            s = MathF.Sqrt(1 + m22 - m00 - m11) * 2; return new((m02 + m20) / s, (m12 + m21) / s, s / 4, (m10 - m01) / s);
        }
        public static Quaternion Slerp(Quaternion a, Quaternion b, float t)
        {
            t = Mathf.Clamp01(t); float d = a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w; if (d < 0) { b = new(-b.x, -b.y, -b.z, -b.w); d = -d; }
            float p = 1 - t, q = t; if (d < .9995f) { float w = MathF.Acos(d), s = MathF.Sin(w); p = MathF.Sin(p * w) / s; q = MathF.Sin(q * w) / s; }
            return new Quaternion(a.x * p + b.x * q, a.y * p + b.y * q, a.z * p + b.z * q, a.w * p + b.w * q).Normal();
        }
    }
    public struct Color
    {
        public float r, g, b, a; public Color(float r, float g, float b, float a = 1) { this.r = r; this.g = g; this.b = b; this.a = a; }
        static float L(float c) => c <= .04045f ? c / 12.92f : MathF.Pow((c + .055f) / 1.055f, 2.4f); public Color linear => new(L(r), L(g), L(b), a);
        public static Color white => new(1, 1, 1); public static Color black => new(0, 0, 0); public static Color clear => new(0, 0, 0, 0); public static Color operator *(Color c, float k) => new(c.r * k, c.g * k, c.b * k, c.a * k); public static Color operator +(Color a, Color b) => new(a.r + b.r, a.g + b.g, a.b + b.b, a.a + b.a);
        public static Color Lerp(Color a, Color b, float t) { t = Mathf.Clamp01(t); return a * (1 - t) + b * t; } public static bool operator ==(Color a, Color b) => Math.Abs(a.r - b.r) + Math.Abs(a.g - b.g) + Math.Abs(a.b - b.b) + Math.Abs(a.a - b.a) < 1e-5f; public static bool operator !=(Color a, Color b) => !(a == b); public override bool Equals(object o) => o is Color c && c == this; public override int GetHashCode() => 0;
        public static implicit operator Vector4(Color c) => new(c.r, c.g, c.b, c.a);
    }
    public static class Random { public static System.Random z = new(1); public static float value => (float)z.NextDouble(); public static float Range(float a, float b) => a + (b - a) * value; public static int Range(int a, int b) => z.Next(a, b); public static Vector3 onUnitSphere => new Vector3(value - .5f, value - .5f, value - .49f).normalized; public static Vector3 insideUnitSphere => onUnitSphere * value; }
    public static class Time { public static float deltaTime = 1 / 30f, time, unscaledTime, unscaledDeltaTime = 1 / 30f, timeScale = 1, realtimeSinceStartup; }

    public class Object
    {
        public string name = ""; public static void Destroy(Object o, float t = 0) { if (o is GameObject g) { g.transform.SetParent(null, false); g.SetActive(false); } } public static implicit operator bool(Object o) => o != null;
        public static T FindAnyObjectByType<T>() where T : class => Motor.alle.OfType<T>().FirstOrDefault();
        public static GameObject Instantiate(GameObject o, Transform eltern = null, bool welt = false) { var g = Kopie(o); if (eltern != null) g.transform.SetParent(eltern, false); return g; }
        static GameObject Kopie(GameObject o)
        {
            var g = new GameObject(o.name) { modell = o.modell, activeSelf = o.activeSelf };
            g.transform.localPosition = o.transform.localPosition; g.transform.localRotation = o.transform.localRotation; g.transform.localScale = o.transform.localScale;
            foreach (Component c in o.teile) if (c is MeshRenderer r) { var n = g.AddComponent<MeshRenderer>(); n.sharedMaterials = (Material[])r.sharedMaterials.Clone(); }
            foreach (Transform k in o.transform.kinder) Kopie(k.gameObject).transform.SetParent(g.transform, false);
            return g;
        }
    }
    public class Component : Object { public GameObject gameObject; public Transform transform => gameObject.transform; public T GetComponent<T>() where T : class => gameObject.GetComponent<T>(); }
    public class Coroutine { public Stack<IEnumerator> stapel = new(); public float bis; public bool fertig; public MonoBehaviour wer; public Coroutine wartet; }
    public class WaitForSeconds { public float s; public WaitForSeconds(float x) { s = x; } } public class WaitForEndOfFrame { }
    public class MonoBehaviour : Component { public bool enabled = true; public Coroutine StartCoroutine(IEnumerator e) => Motor.Beginne(this, e); public void StopAllCoroutines() { foreach (var c in Motor.laeufe) if (c.wer == this) c.fertig = true; } public void StopCoroutine(Coroutine c) { if (c != null) c.fertig = true; } }
    public class ScriptableObject : Object { public static T CreateInstance<T>() where T : new() => new T(); }

    public class Transform : Component
    {
        Vector3 lp, ls = Vector3.one; Quaternion lr = Quaternion.identity; Transform eltern; public readonly List<Transform> kinder = new();
        static void P(Vector3 v) { if (!v.Heil) throw new Exception("Ort ist keine Zahl"); }
        public Vector3 localPosition { get => lp; set { P(value); lp = value; } } public Vector3 localScale { get => ls; set { P(value); ls = value; } } public Quaternion localRotation { get => lr; set { P(new(value.x + value.w, value.y, value.z)); lr = value; } }
        public Transform parent => eltern; public void SetParent(Transform t, bool welt = true) { Vector3 p = position; Quaternion q = rotation; eltern?.kinder.Remove(this); eltern = t; t?.kinder.Add(this); if (welt) { position = p; rotation = q; } }
        public Vector3 position { get => eltern == null ? lp : eltern.TransformPoint(lp); set => localPosition = eltern == null ? value : eltern.InverseTransformPoint(value); } public Quaternion rotation { get => eltern == null ? lr : eltern.rotation * lr; set => localRotation = eltern == null ? value : Quaternion.Inverse(eltern.rotation) * value; }
        public Vector3 up => rotation * Vector3.up; public Vector3 right => rotation * Vector3.right; public Vector3 forward => rotation * Vector3.forward; public Vector3 lossyScale => eltern == null ? ls : Mal(eltern.lossyScale, ls); static Vector3 Mal(Vector3 a, Vector3 b) => new(a.x * b.x, a.y * b.y, a.z * b.z);
        public Vector3 TransformPoint(Vector3 p) { Vector3 q = lr * Mal(ls, p) + lp; return eltern == null ? q : eltern.TransformPoint(q); }
        public Vector3 InverseTransformPoint(Vector3 p) { if (eltern != null) p = eltern.InverseTransformPoint(p); Vector3 q = Quaternion.Inverse(lr) * (p - lp); return new(q.x / ls.x, q.y / ls.y, q.z / ls.z); }
        public Vector3 InverseTransformDirection(Vector3 d) => Quaternion.Inverse(rotation) * d; public Vector3 TransformDirection(Vector3 d) => rotation * d; public void SetPositionAndRotation(Vector3 p, Quaternion q) { position = p; rotation = q; }
    }
    public class GameObject : Object
    {
        public static readonly List<GameObject> welt = new(); public string modell; public readonly List<Component> teile = new(); readonly Transform t; public bool activeSelf = true; public Transform transform => t; public bool activeInHierarchy => activeSelf && (t.parent == null || t.parent.gameObject.activeInHierarchy);
        public GameObject(string n = "") { name = n; t = new Transform { gameObject = this, name = n }; welt.Add(this); }
        public void SetActive(bool an) { activeSelf = an; } public static GameObject Find(string n) => null;
        public T AddComponent<T>() where T : Component { var c = (T)Activator.CreateInstance(typeof(T)); c.gameObject = this; c.name = name; teile.Add(c); Motor.Neu(c); return c; }
        public T GetComponent<T>() where T : class => typeof(T) == typeof(Transform) ? (T)(object)t : teile.OfType<T>().FirstOrDefault();
        public T[] GetComponentsInChildren<T>(bool alle = false) where T : class { var l = new List<T>(); void G(GameObject g) { l.AddRange(g.teile.OfType<T>()); foreach (Transform k in g.transform.kinder) G(k.gameObject); } G(this); return l.ToArray(); }
    }
    public class MeshFilter : Component { public Mesh sharedMesh; }
    public class Renderer : Component
    {
        public bool enabled = true; public Material[] sharedMaterials = new Material[1]; public Material sharedMaterial { get => sharedMaterials[0]; set => sharedMaterials = new[] { value }; } public Rendering.ShadowCastingMode shadowCastingMode; public bool receiveShadows; public Rendering.LightProbeUsage lightProbeUsage; public Rendering.ReflectionProbeUsage reflectionProbeUsage; public MotionVectorGenerationMode motionVectorGenerationMode;
        public readonly Dictionary<int, Dictionary<int, object>> block = new(); public void SetPropertyBlock(MaterialPropertyBlock b) => block[-1] = new(b.w); public void SetPropertyBlock(MaterialPropertyBlock b, int i) => block[i] = b == null ? new() : new(b.w);
    }
    public class MeshRenderer : Renderer { } public enum MotionVectorGenerationMode { Camera, Object, ForceNoMotion }
    public class Texture : Object { } public class Texture2D : Texture { }
    public class Mesh : Object
    {
        public Vector3[] v = new Vector3[0], n = new Vector3[0]; public Vector2[] u = new Vector2[0]; public List<int[]> t = new() { new int[0] }; public Rendering.IndexFormat indexFormat; public int subMeshCount { get => t.Count; set { while (t.Count < value) t.Add(new int[0]); while (t.Count > value) t.RemoveAt(t.Count - 1); } }
        public void MarkDynamic() { } public void Clear() { v = n = new Vector3[0]; u = new Vector2[0]; t = new() { new int[0] }; } static void P(IEnumerable<Vector3> x) { foreach (var p in x) if (!p.Heil) throw new Exception("Netz enthält keine Zahl"); }
        public void SetVertices(Vector3[] x) { P(x); v = (Vector3[])x.Clone(); } public void SetVertices(List<Vector3> x) => SetVertices(x.ToArray()); public void SetNormals(Vector3[] x) { P(x); if (x.Length != v.Length) throw new Exception("Normalen passen nicht"); n = (Vector3[])x.Clone(); } public void SetNormals(List<Vector3> x) => SetNormals(x.ToArray()); public void SetTangents(Vector4[] x) { } public void SetColors(List<Color> c) { }
        public void SetUVs(int i, List<Vector2> x) { u = x.ToArray(); } public void SetUVs(int i, List<Vector4> x) { if (x.Count != v.Length) throw new Exception("UV passen nicht"); u = x.Select(a => new Vector2(a.x, a.y)).ToArray(); }
        public void SetTriangles(int[] x, int s, bool b = true) { if (x.Length % 3 != 0 || x.Any(i => i < 0 || i >= v.Length)) throw new Exception("Dreieck zeigt ins Leere"); if (indexFormat == Rendering.IndexFormat.UInt16 && v.Length > 65535) throw new Exception("Netz zu groß: " + name); t[s] = (int[])x.Clone(); } public void SetTriangles(List<int> x, int s, bool b = true) => SetTriangles(x.ToArray(), s);
        public void RecalculateNormals() { n = new Vector3[v.Length]; } public void RecalculateBounds() { } public void RecalculateTangents() { } public Bounds bounds;
        public Vector3[] vertices { get => v; set => SetVertices(value); } public Vector3[] normals { get => n; set => n = value; } public Vector2[] uv { get => u; set => u = value; } public int[] triangles { get => t[0]; set => t[0] = value; } public Color[] colors; public void UploadMeshData(bool b) { }
    }
    public struct Bounds { public Bounds(Vector3 a, Vector3 b) { } }
    public class Material : Object
    {
        public Dictionary<int, object> w = new(); public Material() { } public Material(Material m) { name = m.name; w = new(m.w); } public int renderQueue; public bool HasProperty(int i) => true; public bool HasProperty(string i) => true;
        public Color GetColor(int i) => w.TryGetValue(i, out var o) ? (Color)o : Color.white; public Color GetColor(string s) => GetColor(Shader.PropertyToID(s)); public void SetColor(int i, Color c) => w[i] = c; public void SetColor(string s, Color c) => SetColor(Shader.PropertyToID(s), c); public void SetFloat(int i, float f) => w[i] = f; public void SetFloat(string s, float f) => SetFloat(Shader.PropertyToID(s), f); public void SetTexture(string s, Texture t) { }
    }
    public class MaterialPropertyBlock { public Dictionary<int, object> w = new(); public void Clear() => w.Clear(); public void SetColor(int i, Color c) => w[i] = c; public void SetFloat(int i, float c) => w[i] = c; public void SetVector(int i, Vector4 c) => w[i] = c; }
    public static class Shader { public static readonly List<string> namen = new(); public static int PropertyToID(string s) { int i = namen.IndexOf(s); if (i < 0) { i = namen.Count; namen.Add(s); } return i; } }
    public class Light : Component { public float intensity; }
    public struct Ray { public Vector3 origin, direction; }
    public class Camera : Component
    {
        public static Camera main; public float fieldOfView = 40;
        public Vector3 WorldToViewportPoint(Vector3 p) { Vector3 q = Quaternion.Inverse(transform.rotation) * (p - transform.position); float h = MathF.Tan(fieldOfView * Mathf.Deg2Rad / 2), b = h * Screen.width / Screen.height; return new(.5f + q.x / q.z / b / 2, .5f + q.y / q.z / h / 2, q.z); }
        public Ray ScreenPointToRay(Vector3 m) { float h = MathF.Tan(fieldOfView * Mathf.Deg2Rad / 2), b = h * Screen.width / Screen.height; return new Ray { origin = transform.position, direction = (transform.rotation * new Vector3((m.x / Screen.width * 2 - 1) * b, (m.y / Screen.height * 2 - 1) * h, 1)).normalized }; }
    }
    public static class Screen { public static int width = 1920, height = 1080; }
    public enum KeyCode { None, Escape, Space, Return, KeypadEnter, Backspace, A, D, W, S, M, C, Z, LeftArrow, RightArrow, UpArrow, DownArrow, Alpha1 = 49, Keypad1 = 257 }
    public static class Input
    {
        public static KeyCode Taste, Gehalten; public static Vector3 mousePosition; public static Vector2 mouseScrollDelta; public static bool[] unten = new bool[3], jetzt = new bool[3], auf = new bool[3];
        public static bool GetKeyDown(KeyCode k) => Taste == k && k != 0; public static bool GetKey(KeyCode k) => Gehalten == k && k != 0; public static bool GetMouseButton(int i) => unten[i]; public static bool GetMouseButtonDown(int i) => jetzt[i]; public static bool GetMouseButtonUp(int i) => auf[i];
    }
    public class TextAsset : Object { public byte[] bytes; }
    public static class Resources
    {
        public static string Ordner; public static HashSet<string> Fehlt = new(); public static T Load<T>(string p) where T : class
        {
            if (typeof(T) == typeof(TextAsset)) return (T)(object)new TextAsset { bytes = System.IO.File.ReadAllBytes(Ordner + "/" + p + ".bytes") }; if (typeof(T) != typeof(Texture2D)) return null; if (!System.IO.File.Exists(Ordner + "/" + p + ".png")) Fehlt.Add(p); return (T)(object)new Texture2D { name = p.Substring(p.IndexOf('/') + 1) };
        }
    }
    public static class PlayerPrefs { public static float GetFloat(string k, float v) => v; public static void SetFloat(string k, float v) { } public static void Save() { } }
    public enum LogType { Error, Assert, Warning, Log, Exception }
    public static class Debug { public static int fehler; public static void Log(object o) { } public static void LogWarning(object o) => Console.WriteLine("WARNUNG " + o); public static void LogError(object o) { fehler++; Console.WriteLine("FEHLER " + o); } }
    public static class QualitySettings { public static int vSyncCount; }
    public static class Application { public static string persistentDataPath = "/tmp/meridian-lauf"; public static void Quit() { } }
    public static class JsonUtility { static readonly JsonSerializerOptions o = new() { IncludeFields = true, IgnoreReadOnlyProperties = true, IgnoreReadOnlyFields = false }; public static string ToJson(object x) => JsonSerializer.Serialize(x, x.GetType(), o); public static T FromJson<T>(string s) => JsonSerializer.Deserialize<T>(s, o); }

    /// <summary>Takt: Start, Update, Coroutinen, LateUpdate in der Reihenfolge von Unity.</summary>
    public static class Motor
    {
        public static readonly List<object> alle = new(); static readonly List<MonoBehaviour> neu = new(), lebend = new(); public static readonly List<Coroutine> laeufe = new();
        static void Ruf(object o, string m) { const BindingFlags f = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly; try { o.GetType().GetMethod(m, f, Type.EmptyTypes)?.Invoke(o, null); } catch (TargetInvocationException e) { System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw(); } }
        static int Rang(object o) => o.GetType().GetCustomAttribute<DefaultExecutionOrder>()?.order ?? 0;
        public static void Neu(Component c) { alle.Add(c); if (c is MonoBehaviour m) { Ruf(m, "Awake"); neu.Add(m); } }
        public static Coroutine Beginne(MonoBehaviour w, IEnumerator e) { var c = new Coroutine { wer = w }; c.stapel.Push(e); laeufe.Add(c); Schritt(c); return c; }
        static void Schritt(Coroutine c)
        {
            if (c.fertig || Time.time < c.bis || c.wartet != null && !c.wartet.fertig) return; c.wartet = null;
            while (c.stapel.Count > 0 && !c.fertig)
            {
                IEnumerator e = c.stapel.Peek(); if (!e.MoveNext()) { if (c.stapel.Count > 0 && c.stapel.Peek() == e) c.stapel.Pop(); continue; }
                if (e.Current is IEnumerator tief) { c.stapel.Push(tief); continue; } if (e.Current is WaitForSeconds w) c.bis = Time.time + w.s; if (e.Current is Coroutine d) c.wartet = d; return;
            }
            c.fertig = true;
        }
        public static void Bild(float dt)
        {
            Time.unscaledDeltaTime = dt; Time.unscaledTime += dt; Time.realtimeSinceStartup += dt; Time.deltaTime = dt * Time.timeScale; Time.time += Time.deltaTime;
            foreach (MonoBehaviour m in neu.OrderBy(Rang).ToArray()) { neu.Remove(m); lebend.Add(m); Ruf(m, "Start"); }
            var reihe = lebend.OrderBy(Rang).ToArray(); foreach (var m in reihe) if (m.enabled && m.gameObject.activeInHierarchy) Ruf(m, "Update");
            foreach (Coroutine c in laeufe.ToArray()) Schritt(c); laeufe.RemoveAll(c => c.fertig); UIElements.Plan.Schritt();
            foreach (var m in reihe) if (m.enabled && m.gameObject.activeInHierarchy) Ruf(m, "LateUpdate");
            Input.Taste = KeyCode.None; for (int i = 0; i < 3; i++) Input.jetzt[i] = Input.auf[i] = false;
        }
    }
}
namespace UnityEngine.EventSystems { public class EventSystem : Component { } public class StandaloneInputModule : Component { } }
namespace UnityEngine.Rendering
{
    public enum ShadowCastingMode { Off, On } public enum IndexFormat { UInt16, UInt32 } public enum LightProbeUsage { Off, BlendProbes } public enum ReflectionProbeUsage { Off, BlendProbes }
    public class Profil { public bool TryGet<T>(out T x) where T : new() { x = new T(); return true; } } public class Volume : Component { public Profil profile = new(); }
}
namespace UnityEngine.Rendering.HighDefinition { public class Wert { public void Override(float f) { if (!float.IsFinite(f)) throw new Exception("Schärfe ist keine Zahl"); } } public class DepthOfField { public Wert nearFocusStart = new(), nearFocusEnd = new(), farFocusStart = new(), farFocusEnd = new(); } }
namespace Basis.Hub
{
    public static class HubWerte { public static float Zahl(string k, float v) => v; }
    public static class HubWeiter { public static Func<object> Sichern; public static bool Hole<T>(out T x) { x = default; return false; } }
    public static class HubPruefung { public static bool Aktiv, Begonnen; public static event Action Beginn; public static void Los() => Beginn?.Invoke(); }
}
namespace Stil { public static class Stilprobe { public static bool Aktiv; } public static class Schalter { public static event Action<string> Gewechselt; public static string Name(string s) => s; public static void Wechsle(string s) => Gewechselt?.Invoke(s); } }
namespace Spiele.Meridian
{
    using UnityEngine;
    public sealed class MeridianProbe : MonoBehaviour { public static string Ordner; public static string Anhang => "-probe"; }
    public static class Klang { public static readonly Dictionary<Ton, int> gespielt = new(); public static void Spiel(Ton t, float laut = 1f, Vector3? ort = null) { gespielt[t] = gespielt.GetValueOrDefault(t) + 1; if (ort.HasValue && !ort.Value.Heil) throw new Exception("Ton ohne Ort"); } public static void Musik(int s) { } public static float LautMusik = .6f, LautTon = .8f; }
    /// <summary>Merkt sich nur, was wo gezeigt würde.</summary>
    public static class Effekt
    {
        public static int zahl; static void P(params Vector3[] p) { zahl++; foreach (var v in p) if (!v.Heil) throw new Exception("Effekt ohne Ort"); }
        public static void Funken(Vector3 ort, Color farbe, int zahl, float tempo, float dauer) => P(ort); public static void Explosion(Vector3 ort, Vector3 oben, float g) => P(ort, oben); public static void Schuss(Vector3 von, Vector3 nach, Vector3 oben, Color f, float d, bool s) => P(von, nach, oben); public static void Rauch(Vector3 ort, Vector3 oben, float g, float d) => P(ort, oben); public static void Vulkan(Vector3 ort, Vector3 oben, float d) => P(ort, oben); public static void Feuerwerk(Vector3 ort, Vector3 oben, Color f) => P(ort, oben); public static void Raeume() { }
        public static Material ZeichenStoff = new() { name = "funken" }, SchattenStoff = new() { name = "schatten" }; static readonly int Farbe = Shader.PropertyToID("_Farbe");
        public static void Tint(Renderer r, Color f) { if (r == null) return; if (!float.IsFinite(f.r + f.g + f.b + f.a)) throw new Exception("Farbe ist keine Zahl"); var b = new MaterialPropertyBlock(); b.SetColor(Farbe, f); r.SetPropertyBlock(b); }
        public static MeshRenderer Teil(string name, Transform eltern, Mesh netz, Material stoff) { var g = new GameObject(name); g.transform.SetParent(eltern, false); g.AddComponent<MeshFilter>().sharedMesh = netz; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = stoff; return r; }
    }
}
