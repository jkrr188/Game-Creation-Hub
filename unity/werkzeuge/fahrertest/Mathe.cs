// Die Unity-Rechenhilfen, die Fahrer.cs, Motorrad.cs und das Fahrwerk brauchen (linkshändig wie Unity), dazu ein kleiner Transform-Baum
using System;
using System.Collections.Generic;

namespace UnityEngine.Rendering { public enum ShadowCastingMode { Off, On, TwoSided, ShadowsOnly } }
namespace UnityEngine
{
    public static class Mathf
    {
        public const float PI = (float)Math.PI, Deg2Rad = PI / 180, Rad2Deg = 180 / PI;
        public static float Abs(float a) => Math.Abs(a);
        public static int Abs(int a) => Math.Abs(a);
        public static float Sin(float a) => (float)Math.Sin(a);
        public static float Cos(float a) => (float)Math.Cos(a);
        public static float Tan(float a) => (float)Math.Tan(a);
        public static float Asin(float a) => (float)Math.Asin(a);
        public static float Acos(float a) => (float)Math.Acos(a);
        public static float Atan(float a) => (float)Math.Atan(a);
        public static float Atan2(float a, float b) => (float)Math.Atan2(a, b);
        public static float Sqrt(float a) => (float)Math.Sqrt(a);
        public static float Exp(float a) => (float)Math.Exp(a);
        public static float Pow(float a, float b) => (float)Math.Pow(a, b);
        public static float Floor(float a) => (float)Math.Floor(a);
        public static float Ceil(float a) => (float)Math.Ceiling(a);
        public static float Round(float a) => (float)Math.Round(a);
        public static int FloorToInt(float a) => (int)Math.Floor(a);
        public static int CeilToInt(float a) => (int)Math.Ceiling(a);
        public static int RoundToInt(float a) => (int)Math.Round(a);
        public static float Max(float a, float b) => a > b ? a : b;
        public static float Min(float a, float b) => a < b ? a : b;
        public static int Max(int a, int b) => a > b ? a : b;
        public static int Min(int a, int b) => a < b ? a : b;
        public static float Max(params float[] v) { float m = v[0]; foreach (var x in v) m = Max(m, x); return m; }
        public static float Min(params float[] v) { float m = v[0]; foreach (var x in v) m = Min(m, x); return m; }
        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
        public static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v;
        public static float Clamp01(float v) => Clamp(v, 0, 1);
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float LerpUnclamped(float a, float b, float t) => a + (b - a) * t;
        public static float InverseLerp(float a, float b, float v) => a == b ? 0 : Clamp01((v - a) / (b - a));
        public static float SmoothStep(float a, float b, float t) { t = Clamp01(t); return a + (b - a) * t * t * (3 - 2 * t); }
        public static float Sign(float a) => a < 0 ? -1 : 1;
        public static float Repeat(float t, float l) => Clamp(t - Floor(t / l) * l, 0, l);
        public static float DeltaAngle(float a, float b) { float d = Repeat(b - a, 360); return d > 180 ? d - 360 : d; }
        public static float LerpAngle(float a, float b, float t) => a + DeltaAngle(a, b) * Clamp01(t);
        public static float MoveTowards(float a, float b, float d) => Abs(b - a) <= d ? b : a + Sign(b - a) * d;
        public static bool Approximately(float a, float b) => Abs(b - a) < Max(1e-6f * Max(Abs(a), Abs(b)), 1e-44f * 8);
        /// Weiches Rauschen 0…1, nicht dieselben Zahlen wie Unity, aber gleich glatt
        public static float PerlinNoise(float x, float y)
        {
            static float Zahl(int a, int b) { uint h = (uint)(a * 374761393 + b * 668265263); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; }
            int i = FloorToInt(x), j = FloorToInt(y);
            float u = SmoothStep(0, 1, x - i), v = SmoothStep(0, 1, y - j);
            return Lerp(Lerp(Zahl(i, j), Zahl(i + 1, j), u), Lerp(Zahl(i, j + 1), Zahl(i + 1, j + 1), u), v);
        }
    }
    public struct Vector2 { public float x, y; public Vector2(float a, float b) { x = a; y = b; } public float magnitude => Mathf.Sqrt(x * x + y * y); }
    public struct Vector4 { public float x, y, z, w; public Vector4(float a, float b, float c, float d) { x = a; y = b; z = c; w = d; } }
    public partial struct Color { public float r, g, b, a; public Color(float r, float g, float b, float a = 1) { this.r = r; this.g = g; this.b = b; this.a = a; } }
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float a, float b, float c) { x = a; y = b; z = c; }
        public static Vector3 zero => default;
        public static Vector3 one => new(1, 1, 1);
        public static Vector3 up => new(0, 1, 0);
        public static Vector3 forward => new(0, 0, 1);
        public static Vector3 right => new(1, 0, 0);
        public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator -(Vector3 a) => new(-a.x, -a.y, -a.z);
        public static Vector3 operator *(Vector3 a, float k) => new(a.x * k, a.y * k, a.z * k);
        public static Vector3 operator *(float k, Vector3 a) => a * k;
        public static Vector3 operator /(Vector3 a, float k) => a * (1 / k);
        public float sqrMagnitude => x * x + y * y + z * z;
        public float magnitude => Mathf.Sqrt(sqrMagnitude);
        public Vector3 normalized { get { var m = magnitude; return m > 1e-5f ? this / m : default; } }
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static Vector3 Cross(Vector3 a, Vector3 b) => new(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => a + (b - a) * Mathf.Clamp01(t);
        public static Vector3 Scale(Vector3 a, Vector3 b) => new(a.x * b.x, a.y * b.y, a.z * b.z);
        public static Vector3 ClampMagnitude(Vector3 a, float m) => a.magnitude > m ? a.normalized * m : a;
        public static float Angle(Vector3 a, Vector3 b) => Mathf.Acos(Mathf.Clamp(Dot(a.normalized, b.normalized), -1, 1)) * Mathf.Rad2Deg;
    }
    public struct Quaternion
    {
        public float x, y, z, w;
        public Quaternion(float a, float b, float c, float d) { x = a; y = b; z = c; w = d; }
        public static Quaternion identity => new(0, 0, 0, 1);
        public static Quaternion operator *(Quaternion a, Quaternion b) => new(
            a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y, a.w * b.y + a.y * b.w + a.z * b.x - a.x * b.z,
            a.w * b.z + a.z * b.w + a.x * b.y - a.y * b.x, a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);
        public static Vector3 operator *(Quaternion q, Vector3 v) { var u = new Vector3(q.x, q.y, q.z); var t = Vector3.Cross(u, v) * 2; return v + t * q.w + Vector3.Cross(u, t); }
        public static Quaternion Inverse(Quaternion q) => new(-q.x, -q.y, -q.z, q.w);
        public Quaternion Normal() { float m = Mathf.Sqrt(x * x + y * y + z * z + w * w); return new(x / m, y / m, z / m, w / m); }
        public static Quaternion AngleAxis(float g, Vector3 a) { a = a.normalized; float s = Mathf.Sin(g * Mathf.Deg2Rad / 2); return new(a.x * s, a.y * s, a.z * s, Mathf.Cos(g * Mathf.Deg2Rad / 2)); }
        public static Quaternion Euler(float x, float y, float z) => AngleAxis(y, Vector3.up) * AngleAxis(x, Vector3.right) * AngleAxis(z, Vector3.forward);
        public static Quaternion Euler(Vector3 e) => Euler(e.x, e.y, e.z);
        public static float Angle(Quaternion a, Quaternion b) { float d = Math.Min(1, Math.Abs(a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w)); return Mathf.Acos(d) * 2 * Mathf.Rad2Deg; }
        public static Quaternion FromToRotation(Vector3 a, Vector3 b)
        {
            a = a.normalized; b = b.normalized; float d = Vector3.Dot(a, b);
            if (d < -.99999f) return AngleAxis(180, Vector3.Cross(a, Math.Abs(a.y) < .9f ? Vector3.up : Vector3.right));
            var c = Vector3.Cross(a, b); return new Quaternion(c.x, c.y, c.z, 1 + d).Normal();
        }
        public static Quaternion LookRotation(Vector3 f, Vector3 u = default)
        {
            if (u.sqrMagnitude < 1e-9f) u = Vector3.up;
            f = f.normalized; var r = Vector3.Cross(u, f).normalized; if (r.sqrMagnitude < .5f) return FromToRotation(Vector3.forward, f); u = Vector3.Cross(f, r);
            float t = r.x + u.y + f.z, s;
            if (t > 0) { s = Mathf.Sqrt(t + 1) * 2; return new((u.z - f.y) / s, (f.x - r.z) / s, (r.y - u.x) / s, s / 4); }
            if (r.x > u.y && r.x > f.z) { s = Mathf.Sqrt(1 + r.x - u.y - f.z) * 2; return new(s / 4, (u.x + r.y) / s, (f.x + r.z) / s, (u.z - f.y) / s); }
            if (u.y > f.z) { s = Mathf.Sqrt(1 + u.y - r.x - f.z) * 2; return new((u.x + r.y) / s, s / 4, (f.y + u.z) / s, (f.x - r.z) / s); }
            s = Mathf.Sqrt(1 + f.z - r.x - u.y) * 2; return new((f.x + r.z) / s, (f.y + u.z) / s, s / 4, (r.y - u.x) / s);
        }
        public static Quaternion Slerp(Quaternion a, Quaternion b, float t)
        {
            t = Mathf.Clamp01(t); float d = a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w; if (d < 0) { b = new(-b.x, -b.y, -b.z, -b.w); d = -d; }
            if (d > .9995f) return new Quaternion(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t, a.w + (b.w - a.w) * t).Normal();
            float w = Mathf.Acos(d), s = Mathf.Sin(w), p = Mathf.Sin((1 - t) * w) / s, q = Mathf.Sin(t * w) / s;
            return new(a.x * p + b.x * q, a.y * p + b.y * q, a.z * p + b.z * q, a.w * p + b.w * q);
        }
    }
    public class Object { public string name; public static implicit operator bool(Object o) => o != null; }
    public class Transform : Object
    {
        public T GetComponentInParent<T>(bool auchAus = false) where T : class => null; // das Bike ohne bewegliche Teile
        public Vector3 localPosition, localScale = Vector3.one;
        public Quaternion localRotation = Quaternion.identity;
        public Transform parent;
        public Transform root => parent ? parent.root : this;
        public Transform(string n = null, Transform eltern = null, Vector3 ort = default) { name = n; parent = eltern; localPosition = ort; }
        public Quaternion rotation { get => parent ? parent.rotation * localRotation : localRotation; set => localRotation = parent ? Quaternion.Inverse(parent.rotation) * value : value; }
        public Vector3 position { get => parent ? parent.TransformPoint(localPosition) : localPosition; set => localPosition = parent ? parent.InverseTransformPoint(value) : value; }
        public Vector3 TransformPoint(Vector3 p) { p = localPosition + localRotation * Vector3.Scale(localScale, p); return parent ? parent.TransformPoint(p) : p; }
        public Vector3 InverseTransformPoint(Vector3 p)
        {
            if (parent) p = parent.InverseTransformPoint(p);
            p = Quaternion.Inverse(localRotation) * (p - localPosition); return new(p.x / localScale.x, p.y / localScale.y, p.z / localScale.z);
        }
        public Vector3 TransformDirection(Vector3 v) => rotation * v;
        public Vector3 TransformVector(Vector3 v) => TransformPoint(v) - TransformPoint(default);
        public Vector3 InverseTransformDirection(Vector3 v) => Quaternion.Inverse(rotation) * v;
        public void SetPositionAndRotation(Vector3 p, Quaternion q) { rotation = q; position = p; }
        public void SetParent(Transform t, bool bleibt) { var p = position; var q = rotation; parent = t; if (bleibt) SetPositionAndRotation(p, q); }
    }
    public class Component : Object { public Transform transform = new(); }
    public class MonoBehaviour : Component { }
    public class Renderer : Component { public Rendering.ShadowCastingMode shadowCastingMode; public bool enabled; }
    public static class Debug { public static void Log(object o) => Console.WriteLine(o); public static void LogWarning(object o) => Console.WriteLine(o); }
    public static class Application { public static bool isEditor = true; public static void Quit() { } }
    public enum RuntimeInitializeLoadType { BeforeSceneLoad }
    public class RuntimeInitializeOnLoadMethodAttribute : Attribute { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType t) { } }
}
#if !KAMERA // kameratest übersetzt die echte Helmsicht
/// Nur die Maße aus Laufzeit/Helmsicht.cs, die der Fahrer in der Ego-Sicht braucht
public static class Helmsicht
{
    public static readonly UnityEngine.Vector3 AUGE = new(0, 1.60f, -.50f), SCHULTER = new(.19f, 1.16f, -.51f);
    public const float ROLL = .40f, AUSSEN = .16f;
    public static UnityEngine.Vector3 Versatz(float ducken, float quer, float kipp) => new(quer * .07f + UnityEngine.Mathf.Clamp(kipp, -1, 1) * AUSSEN, -ducken * .09f, ducken * .05f);
}
#endif
public class Schlamm : UnityEngine.MonoBehaviour { public void Fahre(float tempo, bool luft, float dt) { } } // Ersatz: hier gibt es keine Stoffe
public class Bikeleben : UnityEngine.MonoBehaviour { public float Zug(int s) => 0; public UnityEngine.Vector3 AmHebel(int s, UnityEngine.Vector3 p) => p; public void Zeige(Lage l, UnityEngine.Quaternion schwinge, float rollen, float dt) { } } // Ersatz: die Teile des Bikes gibt es hier nicht
