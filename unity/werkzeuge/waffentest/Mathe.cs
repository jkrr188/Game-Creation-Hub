// Unity-Rechenhilfen für den Waffentest (linkshändig wie Unity) und leere Hüllen, damit EgoRechnung.cs ohne Unity läuft
using System;
namespace UnityEngine
{
    public static class Mathf
    {
        public const float PI = (float)Math.PI, Deg2Rad = PI / 180, Rad2Deg = 180 / PI;
        public static float Abs(float a) => Math.Abs(a); public static float Sin(float a) => (float)Math.Sin(a); public static float Cos(float a) => (float)Math.Cos(a);
        public static float Atan2(float a, float b) => (float)Math.Atan2(a, b); public static float Sqrt(float a) => (float)Math.Sqrt(a); public static float Exp(float a) => (float)Math.Exp(a);
        public static float Pow(float a, float b) => (float)Math.Pow(a, b); public static float Max(float a, float b) => a > b ? a : b; public static float Min(float a, float b) => a < b ? a : b;
        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v; public static float Clamp01(float v) => Clamp(v, 0, 1);
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t); public static float Sign(float a) => a < 0 ? -1 : 1;
        public static int Max(int a, int b) => a > b ? a : b; public static int Min(int a, int b) => a < b ? a : b; public static int RoundToInt(float a) => (int)Math.Round(a);
        public static float MoveTowards(float a, float b, float d) => Abs(b - a) <= d ? b : a + Sign(b - a) * d; public static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v;
        public static float Repeat(float t, float l) => Clamp(t - (float)Math.Floor(t / l) * l, 0, l);
    }
    public struct Vector3
    {
        public float x, y, z; public Vector3(float a, float b, float c) { x = a; y = b; z = c; }
        public static Vector3 back => new(0, 0, -1); public static Vector3 up => new(0, 1, 0); public static Vector3 down => new(0, -1, 0); public static Vector3 forward => new(0, 0, 1); public static Vector3 right => new(1, 0, 0);
        public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.x + b.x, a.y + b.y, a.z + b.z); public static Vector3 operator -(Vector3 a, Vector3 b) => new(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator -(Vector3 a) => new(-a.x, -a.y, -a.z); public static Vector3 operator *(Vector3 a, float k) => new(a.x * k, a.y * k, a.z * k);
        public static Vector3 operator *(float k, Vector3 a) => a * k; public static Vector3 operator /(Vector3 a, float k) => a * (1 / k);
        public float sqrMagnitude => x * x + y * y + z * z; public float magnitude => Mathf.Sqrt(sqrMagnitude); public Vector3 normalized { get { var m = magnitude; return m > 1e-5f ? this / m : default; } }
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static Vector3 Cross(Vector3 a, Vector3 b) => new(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => a + (b - a) * Mathf.Clamp01(t);
    }
    public struct Quaternion
    {
        public float x, y, z, w; public Quaternion(float a, float b, float c, float d) { x = a; y = b; z = c; w = d; }
        public static Quaternion identity => new(0, 0, 0, 1);
        public static Quaternion operator *(Quaternion a, Quaternion b) => new(a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y, a.w * b.y + a.y * b.w + a.z * b.x - a.x * b.z, a.w * b.z + a.z * b.w + a.x * b.y - a.y * b.x, a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);
        public static Vector3 operator *(Quaternion q, Vector3 v) { var u = new Vector3(q.x, q.y, q.z); var t = Vector3.Cross(u, v) * 2; return v + t * q.w + Vector3.Cross(u, t); }
        public static Quaternion Inverse(Quaternion q) => new(-q.x, -q.y, -q.z, q.w);
        public Quaternion Normal() { float m = Mathf.Sqrt(x * x + y * y + z * z + w * w); return new(x / m, y / m, z / m, w / m); }
        public static Quaternion AngleAxis(float g, Vector3 a) { a = a.normalized; float s = Mathf.Sin(g * Mathf.Deg2Rad / 2); return new(a.x * s, a.y * s, a.z * s, Mathf.Cos(g * Mathf.Deg2Rad / 2)); }
        public static Quaternion Euler(float x, float y, float z) => AngleAxis(y, Vector3.up) * AngleAxis(x, Vector3.right) * AngleAxis(z, Vector3.forward);
        public static Quaternion FromToRotation(Vector3 a, Vector3 b)
        {
            a = a.normalized; b = b.normalized; float d = Vector3.Dot(a, b); if (d < -.99999f) return AngleAxis(180, Vector3.Cross(a, Math.Abs(a.y) < .9f ? Vector3.up : Vector3.right));
            var c = Vector3.Cross(a, b); return new Quaternion(c.x, c.y, c.z, 1 + d).Normal();
        }
        public static Quaternion LookRotation(Vector3 f, Vector3 u = default)
        {
            if (u.sqrMagnitude < 1e-9f) u = Vector3.up; f = f.normalized; var r = Vector3.Cross(u, f).normalized; if (r.sqrMagnitude < .5f) return FromToRotation(Vector3.forward, f); u = Vector3.Cross(f, r);
            float m00 = r.x, m01 = u.x, m02 = f.x, m10 = r.y, m11 = u.y, m12 = f.y, m20 = r.z, m21 = u.z, m22 = f.z, t = m00 + m11 + m22, s;
            if (t > 0) { s = Mathf.Sqrt(t + 1) * 2; return new((m21 - m12) / s, (m02 - m20) / s, (m10 - m01) / s, s / 4); }
            if (m00 > m11 && m00 > m22) { s = Mathf.Sqrt(1 + m00 - m11 - m22) * 2; return new(s / 4, (m01 + m10) / s, (m02 + m20) / s, (m21 - m12) / s); }
            if (m11 > m22) { s = Mathf.Sqrt(1 + m11 - m00 - m22) * 2; return new((m01 + m10) / s, s / 4, (m12 + m21) / s, (m02 - m20) / s); }
            s = Mathf.Sqrt(1 + m22 - m00 - m11) * 2; return new((m02 + m20) / s, (m12 + m21) / s, s / 4, (m10 - m01) / s);
        }
        public static Quaternion Slerp(Quaternion a, Quaternion b, float t)
        {
            t = Mathf.Clamp01(t); float d = a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w; if (d < 0) { b = new(-b.x, -b.y, -b.z, -b.w); d = -d; }
            if (d > .9995f) return new Quaternion(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t, a.w + (b.w - a.w) * t).Normal();
            float w = (float)Math.Acos(d), s = Mathf.Sin(w), p = Mathf.Sin((1 - t) * w) / s, q = Mathf.Sin(t * w) / s; return new(a.x * p + b.x * q, a.y * p + b.y * q, a.z * p + b.z * q, a.w * p + b.w * q);
        }
    }
    public struct Vector2 { public float x, y; public Vector2(float a, float b) { x = a; y = b; }
        public static Vector2 operator +(Vector2 a, Vector2 b) => new(a.x + b.x, a.y + b.y); public static Vector2 operator *(Vector2 a, float k) => new(a.x * k, a.y * k);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new(a.x - b.x, a.y - b.y);
    }
    public struct RaycastHit { }
    public class Object
    {
        public static T Instantiate<T>(T o, Vector3 p, Quaternion q, Transform e) => o;
        public static implicit operator bool(Object o) => o != null;
    }
    public class Component : Object { public Transform transform => null; public T GetComponent<T>() => default; }
    public class Transform : Component { }
    public class MonoBehaviour : Component { }
    public class GameObject : Object { public bool activeSelf { get; private set; } = true; public T GetComponent<T>() => default; public void SetActive(bool an) => activeSelf = an; }
    public static class Resources { public static T Load<T>(string p) => default; }
    public static class Debug { public static void LogError(object o) => Console.WriteLine(o); public static void LogWarning(object o) => Console.WriteLine(o); }
    public static class JsonUtility
    {
        static readonly Newtonsoft.Json.JsonSerializerSettings S = new() { ReferenceLoopHandling = Newtonsoft.Json.ReferenceLoopHandling.Ignore, ContractResolver = new Felder() };
        class Felder : Newtonsoft.Json.Serialization.DefaultContractResolver
        {
            protected override System.Collections.Generic.IList<Newtonsoft.Json.Serialization.JsonProperty> CreateProperties(Type t, Newtonsoft.Json.MemberSerialization m)
            {
                var l = base.CreateProperties(t, m);
                for (int i = l.Count - 1; i >= 0; i--) if (!l[i].Writable) l.RemoveAt(i);
                return l;
            }
        }
        public static string ToJson(object o) => Newtonsoft.Json.JsonConvert.SerializeObject(o, S);
        public static T FromJson<T>(string s) => Newtonsoft.Json.JsonConvert.DeserializeObject<T>(s, S);
    }
}
