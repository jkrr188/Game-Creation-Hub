// Die paar Unity-Rechenhilfen, die Hirn, Fuehrung und Taktik brauchen. Alles andere sind leere Hüllen, damit Vertrag.cs übersetzt
using System;

namespace UnityEngine
{
    public static class Mathf
    {
        public const float PI = (float)Math.PI, Deg2Rad = PI / 180, Rad2Deg = 180 / PI;
        public static float Abs(float a) => Math.Abs(a);
        public static float Atan2(float a, float b) => (float)Math.Atan2(a, b);
        public static float Sin(float a) => (float)Math.Sin(a);
        public static float Cos(float a) => (float)Math.Cos(a);
        public static float Sqrt(float a) => (float)Math.Sqrt(a);
        public static float Exp(float a) => (float)Math.Exp(a);
        public static float Floor(float a) => (float)Math.Floor(a);
        public static int FloorToInt(float a) => (int)Math.Floor(a);
        public static int CeilToInt(float a) => (int)Math.Ceiling(a);
        public static float Min(float a, float b) => a < b ? a : b;
        public static int Min(int a, int b) => a < b ? a : b;
        public static float Max(float a, float b) => a > b ? a : b;
        public static int Max(int a, int b) => a > b ? a : b;
        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
        public static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v;
        public static float Clamp01(float v) => v < 0 ? 0 : v > 1 ? 1 : v;
    }
    public struct Vector2 { public float x, y; }
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float a, float b, float c) { x = a; y = b; z = c; }
        public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator *(Vector3 a, float b) => new(a.x * b, a.y * b, a.z * b);
        public float magnitude => Mathf.Sqrt(x * x + y * y + z * z);
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude;
    }
    public struct Quaternion { public static Quaternion Euler(float x, float y, float z) => default; }
    public struct RaycastHit { }
    public class Object { public static T Instantiate<T>(T o, Vector3 p, Quaternion q, Transform e) => o; public static bool operator !(Object o) => o == null; }
    public class Component : Object { public Transform transform => null; public T GetComponent<T>() => default; }
    public class Transform : Component { }
    public class MonoBehaviour : Component { }
    public class GameObject : Component { }
    public static class Resources { public static T Load<T>(string p) => default; }
    public static class Debug { public static void LogError(object o) => Console.WriteLine(o); }
}
