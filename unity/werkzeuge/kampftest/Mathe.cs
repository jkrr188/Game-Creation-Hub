// Die Unity-Hüllen, die Köpfe, Einsatz und Missionen brauchen: Rechnen echt, Zeichnen und Ton leer.
// Physics fragt die Straße des laufenden Tests (Szene.str). Komponenten laufen über Szene.Bild()
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace UnityEngine
{
    public static class Mathf
    {
        public const float PI = (float)Math.PI, Deg2Rad = PI / 180, Rad2Deg = 180 / PI;
        public static float Abs(float a) => Math.Abs(a);
        public static float Sign(float a) => a < 0 ? -1 : 1;
        public static float Atan2(float a, float b) => (float)Math.Atan2(a, b);
        public static float Sin(float a) => (float)Math.Sin(a);
        public static float Cos(float a) => (float)Math.Cos(a);
        public static float Sqrt(float a) => (float)Math.Sqrt(a);
        public static float Exp(float a) => (float)Math.Exp(a);
        public static float Floor(float a) => (float)Math.Floor(a);
        public static int FloorToInt(float a) => (int)Math.Floor(a);
        public static int CeilToInt(float a) => (int)Math.Ceiling(a);
        public static int RoundToInt(float a) => (int)Math.Round(a);
        public static float Min(float a, float b) => a < b ? a : b;
        public static int Min(int a, int b) => a < b ? a : b;
        public static int Min(params int[] v) => v.Min();
        public static float Max(float a, float b) => a > b ? a : b;
        public static int Max(int a, int b) => a > b ? a : b;
        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
        public static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v;
        public static float Clamp01(float v) => v < 0 ? 0 : v > 1 ? 1 : v;
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static bool Approximately(float a, float b) => Math.Abs(a - b) < 1e-6f;
        public static float PerlinNoise(float x, float y) => .5f;
    }
    public struct Vector2
    {
        public float x, y;
        public Vector2(float a, float b) { x = a; y = b; }
        public float magnitude => Mathf.Sqrt(x * x + y * y);
        public static float Distance(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y).magnitude;
    }
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float a, float b, float c) { x = a; y = b; z = c; }
        public static readonly Vector3 zero = default, one = new(1, 1, 1), up = new(0, 1, 0), down = new(0, -1, 0), forward = new(0, 0, 1), back = new(0, 0, -1), left = new(-1, 0, 0), right = new(1, 0, 0);
        public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator -(Vector3 a) => new(-a.x, -a.y, -a.z);
        public static Vector3 operator *(Vector3 a, float b) => new(a.x * b, a.y * b, a.z * b);
        public static Vector3 operator *(float b, Vector3 a) => a * b;
        public static Vector3 operator /(Vector3 a, float b) => a * (1 / b);
        public float magnitude => Mathf.Sqrt(x * x + y * y + z * z);
        public Vector3 normalized { get { float m = magnitude; return m > 1e-6f ? this / m : zero; } }
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude;
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => a + (b - a) * Mathf.Clamp01(t);
        public override string ToString() => FormattableString.Invariant($"({x:F1}, {y:F1}, {z:F1})");
    }
    /// Nur die Drehung um die Hochachse
    public struct Quaternion
    {
        public float yaw;
        public static Quaternion identity => default;
        public static Quaternion Euler(float x, float y, float z) => new() { yaw = y };
        public static Quaternion Euler(Vector3 w) => Euler(w.x, w.y, w.z);
        public Vector3 eulerAngles => new(0, yaw, 0);
        /// Nur um die Hochachse, wie die Karte es braucht
        public static Vector3 operator *(Quaternion q, Vector3 v)
        {
            float s = Mathf.Sin(q.yaw * Mathf.Deg2Rad), c = Mathf.Cos(q.yaw * Mathf.Deg2Rad);
            return new(v.x * c + v.z * s, v.y, v.z * c - v.x * s);
        }
    }
    public struct Color
    {
        public float r, g, b, a;
        public Color(float x, float y, float z, float w = 1) { r = x; g = y; b = z; a = w; }
        public static Color black => new(0, 0, 0);
        public static Color operator *(Color c, float f) => new(c.r * f, c.g * f, c.b * f, c.a * f);
    }
    public struct Bounds
    {
        public Vector3 min, max;
        public Vector3 center => (min + max) / 2;
        public Vector3 size => max - min;
        public void SetMinMax(Vector3 a, Vector3 b) { min = a; max = b; }
    }

    // ---------- Szene ----------
    [AttributeUsage(AttributeTargets.All)] public class DefaultExecutionOrder : Attribute { public DefaultExecutionOrder(int n) { } }
    [AttributeUsage(AttributeTargets.All)] public class RequireComponent : Attribute { public RequireComponent(Type a, Type b = null) { } }
    public enum RuntimeInitializeLoadType { SubsystemRegistration, BeforeSceneLoad }
    [AttributeUsage(AttributeTargets.Method)] public class RuntimeInitializeOnLoadMethod : Attribute { public RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType t) { } }
    public enum FindObjectsSortMode { None }
    public enum PrimitiveType { Cube, Sphere, Cylinder }
    public class Object
    {
        public string name = "";
        public bool weg;
        public static implicit operator bool(Object o) => o is { weg: false };
        public static T Instantiate<T>(T o, Vector3 p, Quaternion q, Transform e) => o;
        public static void Destroy(Object o) => Szene.Entferne(o);
        public static T[] FindObjectsByType<T>(FindObjectsSortMode m) where T : Component => Szene.alle.OfType<T>().ToArray();
    }
    public class Component : Object
    {
        public GameObject gameObject;
        public Transform transform => gameObject.transform;
        public T GetComponent<T>() where T : class => gameObject.GetComponent<T>();
        public T GetComponentInChildren<T>() where T : class => gameObject.GetComponent<T>();
        public T[] GetComponentsInChildren<T>(bool auch = false) => gameObject.teile.OfType<T>().ToArray();
    }
    public class Transform : Component
    {
        public Vector3 position, localPosition, localScale;
        public Quaternion rotation, localRotation;
        public Vector3 eulerAngles => rotation.eulerAngles;
        public void SetParent(Transform t, bool welt = true) { }
        public void SetPositionAndRotation(Vector3 p, Quaternion q) { position = p; rotation = q; }
        public Vector3 TransformPoint(Vector3 p) => position + p;
    }
    public class MonoBehaviour : Component { }
    public sealed class GameObject : Object
    {
        public readonly List<Component> teile = new();
        public readonly Transform transform;
        public GameObject() : this("") { }
        public GameObject(string n) { name = n; transform = new Transform { gameObject = this }; }
        public static GameObject CreatePrimitive(PrimitiveType t) { var o = new GameObject(); o.AddComponent<MeshRenderer>(); return o; }
        public T AddComponent<T>() where T : Component, new() { var t = new T { gameObject = this }; teile.Add(t); Szene.Neu(t); return t; }
        public T GetComponent<T>() where T : class => teile.OfType<T>().FirstOrDefault();
        public T GetComponentInChildren<T>() where T : class => GetComponent<T>();
        public void SetActive(bool an) { }
    }
    /// Ruft Update wie Unity auf und beantwortet Physics
    public static class Szene
    {
        internal static global::Strasse str;
        public static readonly List<Component> alle = new();
        static readonly Dictionary<Type, MethodInfo[]> methoden = new();
        static MethodInfo M(Component c, int i)
        {
            const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            if (!methoden.TryGetValue(c.GetType(), out var m)) methoden[c.GetType()] = m = new[] { "Awake", "Update", "OnDestroy" }.Select(n => c.GetType().GetMethod(n, F)).ToArray();
            return m[i];
        }
        public static void Rufe(Component c, int i) => M(c, i)?.Invoke(c, null);
        public static void Neu(Component c) { alle.Add(c); if (c is not Kampf.KampfDaten) Rufe(c, 0); }
        public static void Entferne(Object o)
        {
            if (o == null || o.weg) return;
            o.weg = true;
            if (o is GameObject g) foreach (var t in g.teile) Entferne(t);
            if (o is Component c && alle.Remove(c)) Rufe(c, 2);
        }
        public static void Bild(float dt)
        {
            Time.deltaTime = dt;
            for (int i = 0; i < alle.Count; i++) if (alle[i] is MonoBehaviour) Rufe(alle[i], 1);
        }
        public static void Leere() { foreach (var c in alle.ToArray()) Entferne(c); alle.Clear(); }
    }
    public struct RaycastHit { public Vector3 point; }
    public enum QueryTriggerInteraction { Ignore }
    public static class Physics
    {
        /// Boden der Teststraße: 0, im begehbaren Haus die Etage unter dem Punkt (Einsatz.Boden fragt aus 3 m Höhe)
        public static RaycastHit[] RaycastAll(Vector3 o, Vector3 r, float weit, int maske, QueryTriggerInteraction q) => new[] { new RaycastHit { point = new(o.x, Szene.str.Hoehe(new(o.x, o.y - 3, o.z)), o.z) } };
        public static bool Linecast(Vector3 a, Vector3 b, int maske, QueryTriggerInteraction q) => !Szene.str.Sicht(a, b);
    }
    public static class Time { public static float deltaTime, time; }
    public static class Random { public static float value => .5f; }
    public static class Resources { public static Func<GameObject> vorlage; public static T Load<T>(string p) where T : class => vorlage?.Invoke() as T; }
    public static class Application { public static string persistentDataPath = "/tmp"; }
    public class TextAsset : Object { public string text; }
    public static class Debug
    {
        public static readonly List<string> meldungen = new();
        public static void LogError(object o) { meldungen.Add("FEHLER " + o); Console.WriteLine(o); }
        public static void LogWarning(object o) => meldungen.Add("" + o);
    }

    // ---------- Aussehen und Ton: leer ----------
    public class Collider : Component { }
    public class Material : Object { public Material() { } public Material(Material m) { } public void SetColor(string n, Color c) { } public void SetFloat(string n, float f) { } }
    public class Mesh : Object { public Vector3[] vertices, normals; public Vector2[] uv; public int[] triangles; public void RecalculateBounds() { } }
    public class MeshFilter : Component { public Mesh sharedMesh; }
    public class Renderer : Component { public Material sharedMaterial; public Material[] sharedMaterials; public bool enabled; public Rendering.ShadowCastingMode shadowCastingMode; }
    public class MeshRenderer : Renderer { }
    public class Light : Component { public float intensity; }
    public class AudioClip : Object { }
    public enum AudioRolloffMode { Linear }
    public static class AudioSettings { public static int outputSampleRate = 48000; }
    public class AudioSource : Component
    {
        public bool playOnAwake;
        public float spatialBlend, dopplerLevel, minDistance, maxDistance, pitch, volume;
        public AudioRolloffMode rolloffMode;
        public AudioClip clip;
        public int gespielt;
        public void Play() => gespielt++;
    }
}
namespace UnityEngine.Rendering { public enum ShadowCastingMode { Off } }
namespace UnityEngine.AI
{
    public struct NavMeshHit { public Vector3 position; }
    public static class NavMesh
    {
        public const int AllAreas = -1;
        public static bool SamplePosition(Vector3 p, out NavMeshHit t, float weit, int maske) { bool da = Szene.str.Boden(p, weit, out var o); t = new NavMeshHit { position = o }; return da; }
    }
}
namespace Stil { public static class Schalter { public static void Melde(UnityEngine.GameObject o) { } } }
namespace Kampf
{
    using UnityEngine;
    /// Stellvertreter: dieselben Fragen wie in Unity, beantwortet von der Teststraße
    public class UnityUmwelt : IUmwelt
    {
        public bool netz;
        static IUmwelt S => Szene.str;
        public bool Sicht(Vector3 a, Vector3 b) => S.Sicht(a, b);
        public bool Weg(Vector3 a, Vector3 b, Vector3[] e, out int n) => S.Weg(a, b, e, out n);
        public bool Rand(Vector3 a, Vector3 b, out Vector3 o, out Vector3 n) => S.Rand(a, b, out o, out n);
        public bool Boden(Vector3 p, float w, out Vector3 o) => S.Boden(p, w, out o);
        public float Hoehe(Vector3 p) => Szene.str.Hoehe(p);
    }
    public class Regie { public static Regie eins; public Fuehrung Fuehrung; public static Regie Hol() => eins; }
    public class Schrittklang { public static AudioClip Clip(string n, float[] d, int k) => new(); }
}
