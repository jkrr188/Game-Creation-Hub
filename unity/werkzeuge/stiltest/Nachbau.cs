// So viel Unity, wie StoffTausch.cs braucht, mit Zählern für die teuren Aufrufe. Null-Vergleich wie in Unity: Zerstörtes gilt als null
using System.Collections.Generic;

namespace UnityEngine
{
    public enum HideFlags { None, DontSave }
    public class Object
    {
        static int naechste;
        readonly int nummer = ++naechste;
        public bool tot;
        public string name = "";
        public HideFlags hideFlags;
        public static void Destroy(Object o) => o.tot = true;
        static bool Null(Object o) => o is null || o.tot;
        public static implicit operator bool(Object o) => !Null(o);
        public static bool operator ==(Object a, Object b) => Null(a) ? Null(b) : ReferenceEquals(a, b);
        public static bool operator !=(Object a, Object b) => !(a == b);
        public override bool Equals(object o) => o is Object b ? this == b : o is null && tot;
        public override int GetHashCode() => nummer;
    }
    public class Shader : Object
    {
        public static int namen;
        static readonly Dictionary<string, int> kennungen = new();
        readonly string text;
        public Shader(string text) => this.text = text;
        /// In Unity legt jedes Lesen einen neuen Text an
        public new string name { get { namen++; return text; } }
        public bool isSupported => true;
        public static int PropertyToID(string s) => kennungen.TryGetValue(s, out int n) ? n : kennungen[s] = kennungen.Count + 1;
    }
    public class Texture : Object { }
    public class Material : Object
    {
        readonly Dictionary<int, object> werte = new();
        public Shader shader;
        public string[] shaderKeywords = System.Array.Empty<string>();
        public bool enableInstancing;
        public int renderQueue = 2000;
        public Material(Shader s) => shader = s;
        public Material(Material m) { shader = m.shader; name = m.name; CopyPropertiesFromMaterial(m); }
        public void CopyPropertiesFromMaterial(Material m)
        {
            foreach (var (k, w) in m.werte) werte[k] = w;
            shaderKeywords = (string[])m.shaderKeywords.Clone();
            enableInstancing = m.enableInstancing; renderQueue = m.renderQueue;
        }
        public void EnableKeyword(string s) => shaderKeywords = new List<string>(shaderKeywords) { s }.ToArray();
        public bool HasFloat(string s) => werte.ContainsKey(Shader.PropertyToID(s));
        public bool HasTexture(string s) => HasFloat(s);
        public float GetFloat(string s) => GetFloat(Shader.PropertyToID(s));
        public float GetFloat(int n) => werte.TryGetValue(n, out var w) ? (float)w : -1;
        public Vector2 GetTextureScale(string s) => new(4, 4);
        public void SetFloat(string s, float w) => SetFloat(Shader.PropertyToID(s), w);
        public void SetFloat(int n, float w) => werte[n] = w;
        public void SetVector(int n, Vector4 w) => werte[n] = w;
        public override string ToString() => name;
        /// Alles, woran man eine Änderung am Original erkennt
        public string Abdruck()
        {
            var l = new List<string>();
            foreach (var (k, w) in werte) l.Add(k + "=" + w);
            l.Sort(System.StringComparer.Ordinal);
            return $"{shader.GetHashCode()} {string.Join(",", shaderKeywords)} {enableInstancing} {renderQueue} {string.Join(";", l)}";
        }
    }
    public struct Vector2 { public float x, y; public Vector2(float x, float y) { this.x = x; this.y = y; } }
    public struct Vector3 { public float x, y, z; public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; } }
    public struct Vector4
    {
        public float x, y, z, w;
        public float this[int i] { set { if (i == 0) x = value; else if (i == 1) y = value; else if (i == 2) z = value; else w = value; } }
        public override string ToString() => $"{x}/{y}/{z}/{w}";
    }
    public static class Mathf
    {
        public static float Abs(float a) => System.MathF.Abs(a);
        public static float Max(float a, float b) => System.MathF.Max(a, b);
        public static int Clamp(int a, int lo, int hi) => System.Math.Clamp(a, lo, hi);
        public static int RoundToInt(float a) => (int)System.MathF.Round(a);
        public static int ClosestPowerOfTwo(int a) => (int)System.MathF.Pow(2, System.MathF.Round(System.MathF.Log2(System.Math.Max(a, 1))));
    }
    public class Renderer : Object
    {
        public static int geholt, gesetzt;
        public Material[] stoffe = System.Array.Empty<Material>();
        public void GetSharedMaterials(List<Material> l) { geholt++; l.Clear(); l.AddRange(stoffe); }
        public void SetSharedMaterials(List<Material> l) { gesetzt++; stoffe = l.ToArray(); }
        /// Wie renderer.material: Das Spiel bekommt beim ersten Zugriff eine eigene Fassung
        public Material material => stoffe[0] = new Material(stoffe[0]);
    }
    public class MeshRenderer : Renderer { }
    public class SkinnedMeshRenderer : Renderer { }
    public class ParticleSystemRenderer : Renderer { }
    public class TerrainData : Object { public Vector3 size = new(500, 60, 500); public int alphamapLayers = 4; }
    public class Terrain : Object
    {
        public static Terrain[] activeTerrains = System.Array.Empty<Terrain>();
        public Material materialTemplate;
        public TerrainData terrainData = new();
        public float basemapDistance = 1000;
    }
}
namespace UnityEngine.Rendering
{
    public enum CullMode { Off, Front, Back }
    public enum RenderQueue { GeometryLast = 2500 }
}
