// Schlanker Ersatz für die Unity-Klassen und die Nachbarklassen, die Schlacht, SchlachtLuft, Wuerfel und WuerfelBahn benutzen. Nichts wird gezeichnet, es zählt nur der Ablauf.
using System;
using System.Collections.Generic;
using Spiele.Meridian.Regeln;
namespace UnityEngine
{
    public static class Mathf
    {
        public const float PI = (float)Math.PI, Deg2Rad = PI / 180, Rad2Deg = 180 / PI;
        public static float Abs(float a) => Math.Abs(a); public static float Sin(float a) => MathF.Sin(a); public static float Cos(float a) => MathF.Cos(a); public static float Tan(float a) => MathF.Tan(a); public static float Sqrt(float a) => MathF.Sqrt(a); public static float Sign(float a) => a < 0 ? -1 : 1;
        public static float Max(float a, float b) => a > b ? a : b; public static float Min(float a, float b) => a < b ? a : b; public static int Max(int a, int b) => a > b ? a : b; public static int Min(int a, int b) => a < b ? a : b;
        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v; public static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v; public static float Clamp01(float v) => Clamp(v, 0, 1); public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float MoveTowards(float a, float b, float d) => Abs(b - a) <= d ? b : a + Sign(b - a) * d;
    }
    public struct Vector2 { public float x, y; public Vector2(float a, float b) { x = a; y = b; } }
    public struct Vector4 { public float x, y, z, w; public Vector4(float a, float b, float c, float d) { x = a; y = b; z = c; w = d; } public static Vector4 operator *(Vector4 a, float k) => new(a.x * k, a.y * k, a.z * k, a.w * k); public static Vector4 operator +(Vector4 a, Vector4 b) => new(a.x + b.x, a.y + b.y, a.z + b.z, a.w + b.w); }
    public struct Vector3
    {
        public float x, y, z; public Vector3(float a, float b, float c) { x = a; y = b; z = c; }
        public static Vector3 zero => default; public static Vector3 one => new(1, 1, 1); public static Vector3 up => new(0, 1, 0); public static Vector3 right => new(1, 0, 0);
        public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.x + b.x, a.y + b.y, a.z + b.z); public static Vector3 operator -(Vector3 a, Vector3 b) => new(a.x - b.x, a.y - b.y, a.z - b.z); public static Vector3 operator -(Vector3 a) => new(-a.x, -a.y, -a.z);
        public static Vector3 operator *(Vector3 a, float k) => new(a.x * k, a.y * k, a.z * k); public static Vector3 operator *(float k, Vector3 a) => a * k; public static Vector3 operator /(Vector3 a, float k) => a * (1 / k);
        public float sqrMagnitude => x * x + y * y + z * z; public float magnitude => MathF.Sqrt(sqrMagnitude); public Vector3 normalized { get { var m = magnitude; return m > 1e-5f ? this / m : default; } }
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z; public static Vector3 Cross(Vector3 a, Vector3 b) => new(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude; public static Vector3 LerpUnclamped(Vector3 a, Vector3 b, float t) => a + (b - a) * t; public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => LerpUnclamped(a, b, Mathf.Clamp01(t)); public static Vector3 Slerp(Vector3 a, Vector3 b, float t) => Lerp(a, b, t).normalized;
        public static Vector3 ProjectOnPlane(Vector3 v, Vector3 n) => n.sqrMagnitude < 1e-9f ? v : v - n * (Dot(v, n) / n.sqrMagnitude); public static float Angle(Vector3 a, Vector3 b) => MathF.Acos(Mathf.Clamp(Dot(a.normalized, b.normalized), -1, 1)) * Mathf.Rad2Deg;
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
        public static Color white => new(1, 1, 1); public static Color black => new(0, 0, 0); public Color linear => this; public static Color operator *(Color c, float k) => new(c.r * k, c.g * k, c.b * k, c.a * k); public static Color Lerp(Color a, Color b, float t) => a;
        public static implicit operator Vector4(Color c) => new(c.r, c.g, c.b, c.a);
    }
    public static class Random { public static System.Random z = new(1); public static float value => (float)z.NextDouble(); public static float Range(float a, float b) => a + (b - a) * value; public static int Range(int a, int b) => z.Next(a, b); public static Vector3 onUnitSphere => new Vector3(value - .5f, value - .5f, value - .49f).normalized; public static Vector3 insideUnitSphere => onUnitSphere * value; }
    public static class Time { public static float deltaTime = 1 / 60f, time; }
    public class Object { public string name = ""; public static void Destroy(Object o) { } public static T Instantiate<T>(T o, Transform eltern, bool welt) where T : Object => o is GameObject ? (T)(Object)new GameObject(o.name) : o; }
    public class Component : Object { public GameObject gameObject; public Transform transform => gameObject.transform; }
    public class MonoBehaviour : Component { public MonoBehaviour() { gameObject = new GameObject("Spiel"); } }
    public class Transform : Component
    {
        public Vector3 localPosition, localScale = Vector3.one, position; public Quaternion localRotation = Quaternion.identity; Transform eltern;
        public void SetParent(Transform t, bool welt) { eltern = t; } public Vector3 InverseTransformPoint(Vector3 p) => -(localPosition / localScale.x); // Bühne unter einer Kamera im Ursprung
        public void SetPositionAndRotation(Vector3 p, Quaternion q) { Pruefe(p); Pruefe(new Vector3(q.x + q.w, q.y, q.z)); position = p; } static void Pruefe(Vector3 p) { if (!float.IsFinite(p.x + p.y + p.z)) throw new Exception("Ort ist keine Zahl"); }
    }
    public class GameObject : Object
    {
        readonly Transform t; public bool activeSelf = true; public Transform transform => t; public bool activeInHierarchy => activeSelf; public GameObject(string n) { name = n; t = new Transform { gameObject = this, name = n }; }
        public void SetActive(bool an) { activeSelf = an; } public T[] GetComponentsInChildren<T>(bool alle) => new T[0];
    }
    public class Renderer : Component { public bool enabled; public Material sharedMaterial; public Material[] sharedMaterials = new Material[0]; public Rendering.ShadowCastingMode shadowCastingMode; public void SetPropertyBlock(MaterialPropertyBlock b, int i) { } }
    public class MeshRenderer : Renderer { public MeshRenderer() { gameObject = new GameObject("Bild"); } }
    public class Mesh : Object { } public class Texture : Object { }
    public class Material : Object { public Material(Material m) { } public bool HasProperty(int i) => false; public bool HasProperty(string i) => false; public Color GetColor(int i) => default; public void SetColor(string s, Color c) { } public void SetFloat(string s, float w) { } public void SetTexture(string s, Texture t) { } }
    public class MaterialPropertyBlock { public void Clear() { } public void SetColor(int i, Color c) { } public void SetVector(int i, Vector4 c) { } }
    public static class Shader { public static int PropertyToID(string s) => 0; }
    public class Camera : Component { public static Camera main; public float fieldOfView = 40; public Camera() { gameObject = new GameObject("Kamera"); transform.position = new Vector3(0, 0, -15); } }
    public enum RuntimeInitializeLoadType { SubsystemRegistration } public class RuntimeInitializeOnLoadMethodAttribute : Attribute { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType t) { } }
}
namespace UnityEngine.Rendering { public enum ShadowCastingMode { Off, On } }
namespace Spiele.Meridian
{
    using UnityEngine;
    public static class Mass { public const float Radius = 5, Wuerfel = .62f, Bunker = .16f, Hauptstadt = .46f; public static readonly Color Frei = Color.white, Gold = Color.white; public static readonly Color[] Licht = new Color[6], Karte = new Color[6]; }
    public class Katalog { public static Katalog Da; public GameObject wuerfel = new("w"), bunker = new("b"), hauptstadt = new("h"), flugzeug = new("f"), soldat = new("s"); public Material lackFrei; public Material[] lack = new Material[6]; public void Faerbe(GameObject g, int s) { } }
    public enum Ton { WuerfelRollen, WuerfelLiegt, Schuss, Kanone, Einschlag, Explosion, Fallen, Flugzeug, Truppe }
    public static class Klang { public static int toene; public static void Spiel(Ton t, float laut = 1, Vector3? ort = null) { toene++; } }
    public static class EffektFormen { public static Mesh Fleck, PlusEins, Mond, Schirm; }
    public static class Effekt
    {
        public static int schuesse, explosionen; public static Material ZeichenStoff = new(null), SchattenStoff = new(null);
        public static void Tint(Renderer r, Color c) { } public static MeshRenderer Teil(string n, Transform t, Mesh m, Material s) => new(); public static void Rauch(Vector3 o, Vector3 h, float g, float d) { } public static void Explosion(Vector3 o, Vector3 h, float g) { explosionen++; }
        public static void Schuss(Vector3 a, Vector3 b, Vector3 o, Color c, float d, bool s) { schuesse++; if (!float.IsFinite(a.x + b.x + o.x)) throw new Exception("Schuss ohne Ort"); }
    }
    public class Erde { public static Erde Da; public float Flach, Massstab = 1; public Vector3 Oben(int g) => new Vector3(MathF.Sin(g), .3f, -MathF.Cos(g)).normalized; public Vector3 Ort(int g, float h = 0) => Oben(g) * (5.05f + h); }
    public class Armeen { public static Armeen Da; public Dictionary<int, int> gefallen = new(); public List<Transform> Figuren(int g) => new() { new GameObject("soldat").transform, new GameObject("panzer").transform }; public void Falle(int g, int n, Vector3 w) { gefallen[g] = gefallen.GetValueOrDefault(g) + n; } }
    public class Oberflaeche { public static Oberflaeche Da; public Ereignis e; public int an, ab, aufrufe; public void Kampfstand(Ereignis e, int w, int an, int ab) { this.e = e; if (e == null) return; aufrufe++; this.an = an; this.ab = ab; if (w >= e.wuerfe.Count) throw new Exception("Wurf " + w); } }
}
