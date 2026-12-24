// Die Unity-Rechenhilfen, die Netz, InselForm und InselTeile brauchen (gleiche Achsen und Drehsinne wie Unity)
using System;
using System.Collections.Generic;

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
        public static float Min(float a, float b) => a < b ? a : b;
        public static float Max(float a, float b) => a > b ? a : b;
        public static float Sign(float a) => a < 0 ? -1 : 1;
        public static float Clamp01(float v) => v < 0 ? 0 : v > 1 ? 1 : v;
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
    }
    public struct Vector2
    {
        public float x, y;
        public Vector2(float a, float b) { x = a; y = b; }
        public static Vector2 operator +(Vector2 a, Vector2 b) => new(a.x + b.x, a.y + b.y);
        public static Vector2 operator /(Vector2 a, float b) => new(a.x / b, a.y / b);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new(a.x - b.x, a.y - b.y);
        public float sqrMagnitude => x * x + y * y;
    }
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float a, float b, float c) { x = a; y = b; z = c; }
        public float this[int i] { get => i == 0 ? x : i == 1 ? y : z; set { if (i == 0) x = value; else if (i == 1) y = value; else z = value; } }
        public static Vector3 up => new(0, 1, 0); public static Vector3 down => new(0, -1, 0); public static Vector3 one => new(1, 1, 1);
        public static Vector3 forward => new(0, 0, 1); public static Vector3 right => new(1, 0, 0);
        public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator -(Vector3 a) => new(-a.x, -a.y, -a.z);
        public static Vector3 operator *(Vector3 a, float b) => new(a.x * b, a.y * b, a.z * b);
        public static Vector3 operator *(float b, Vector3 a) => a * b;
        public static Vector3 operator /(Vector3 a, float b) => a * (1 / b);
        public static bool operator ==(Vector3 a, Vector3 b) => (a - b).sqrMagnitude < 1e-10f;
        public static bool operator !=(Vector3 a, Vector3 b) => !(a == b);
        public override bool Equals(object o) => o is Vector3 v && v == this;
        public override int GetHashCode() => 0;
        public float sqrMagnitude => x * x + y * y + z * z;
        public float magnitude => Mathf.Sqrt(sqrMagnitude);
        public Vector3 normalized { get { float m = magnitude; return m > 1e-5f ? this / m : default; } }
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static Vector3 Cross(Vector3 a, Vector3 b) => new(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude;
        public static Vector3 Scale(Vector3 a, Vector3 b) => new(a.x * b.x, a.y * b.y, a.z * b.z);
    }
    public struct Vector4 { public float x, y, z, w; }
    /// Drehung als Matrix genügt hier: Euler wie in Unity, zuerst Z, dann X, dann Y
    public struct Quaternion
    {
        public Vector3 X, Y, Z;
        public static Quaternion identity => Euler(0, 0, 0);
        public static Quaternion Euler(float a, float b, float c)
        {
            float d = Mathf.Deg2Rad, sx = Mathf.Sin(a * d), cx = Mathf.Cos(a * d), sy = Mathf.Sin(b * d), cy = Mathf.Cos(b * d), sz = Mathf.Sin(c * d), cz = Mathf.Cos(c * d);
            Vector3 D(Vector3 v)
            {
                v = new(v.x * cz - v.y * sz, v.x * sz + v.y * cz, v.z);
                v = new(v.x, v.y * cx - v.z * sx, v.y * sx + v.z * cx);
                return new(v.x * cy + v.z * sy, v.y, -v.x * sy + v.z * cy);
            }
            return new Quaternion { X = D(Vector3.right), Y = D(Vector3.up), Z = D(Vector3.forward) };
        }
    }
    public struct Matrix4x4
    {
        Vector3 a, b, c, o;
        public static Matrix4x4 identity => new() { a = Vector3.right, b = Vector3.up, c = Vector3.forward };
        public static Matrix4x4 TRS(Vector3 p, Quaternion q, Vector3 s) => new() { a = q.X * s.x, b = q.Y * s.y, c = q.Z * s.z, o = p };
        public Vector3 MultiplyVector(Vector3 v) => a * v.x + b * v.y + c * v.z;
        public Vector3 MultiplyPoint3x4(Vector3 v) => MultiplyVector(v) + o;
        public static Matrix4x4 operator *(Matrix4x4 m, Matrix4x4 n) => new() { a = m.MultiplyVector(n.a), b = m.MultiplyVector(n.b), c = m.MultiplyVector(n.c), o = m.MultiplyPoint3x4(n.o) };
    }
    public struct Color32 { public byte r, g, b, a; public Color32(byte x, byte y, byte z, byte w) { r = x; g = y; b = z; a = w; } }
    public struct Rect { public float xMin, yMin, xMax, yMax; public Rect(float x, float y, float b, float h) { xMin = x; yMin = y; xMax = x + b; yMax = y + h; } }
    public class Mesh
    {
        public string name; public Rendering.IndexFormat indexFormat; public int subMeshCount;
        public List<Vector3> v, n; public List<Vector2> u; public List<List<int>> t = new();
        public Vector2[] uv { get => u.ToArray(); set => u = new List<Vector2>(value); }
        public int[] GetTriangles(int k) => t[k].ToArray();
        public void SetVertices(List<Vector3> l) => v = l; public void SetNormals(List<Vector3> l) => n = l; public void SetUVs(int k, List<Vector2> l) { if (k == 0) u = l; }
        public void SetColors(List<Color32> l) { } public void SetTriangles(List<int> l, int k, bool g) => t.Add(l); public void RecalculateBounds() { } public void RecalculateTangents() { }
    }
}
namespace UnityEngine.Rendering { public enum IndexFormat { UInt16, UInt32 } }
