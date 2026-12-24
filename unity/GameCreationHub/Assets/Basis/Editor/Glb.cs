using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

/// Liest GLB-Dateien ohne Zusatzpaket: je Knoten ein Mesh (Unity-Achsen), Materialnamen, eingebettete Bilder
public static class Glb
{
    public class Teil { public string name; public Mesh mesh; public string[] mats; }
    static (JObject j, byte[] b, int bin) Auf(string pfad) { var b = File.ReadAllBytes(pfad); int nj = BitConverter.ToInt32(b, 12); return (JObject.Parse(Encoding.UTF8.GetString(b, 20, nj)), b, 20 + nj + 8); }

    /// zusammen = alle Knoten in ein Mesh; wandel = Punkt umrechnen (Unity-Achsen, schon gespiegelt)
    public static List<Teil> Lies(string pfad, bool zusammen = false, Matrix4x4? wandel = null, Func<string, bool> weg = null)
    {
        var (j, b, bin) = Auf(pfad); var teile = new List<Teil>(); var W = wandel ?? Matrix4x4.identity; List<Vector3> v = new(), n = new(); List<Vector2> u = new(); var sub = new SortedDictionary<string, List<int>>();
        float[] Zahlen(int i, int k) { var a = j["accessors"][i]; var bv = j["bufferViews"][(int)a["bufferView"]]; int s = (int?)bv["byteStride"] ?? k * 4, o = bin + ((int?)bv["byteOffset"] ?? 0) + ((int?)a["byteOffset"] ?? 0), c = (int)a["count"]; var r = new float[c * k]; for (int q = 0; q < c; q++) for (int e = 0; e < k; e++) r[q * k + e] = BitConverter.ToSingle(b, o + q * s + e * 4); return r; }
        int[] Idx(int i) { var a = j["accessors"][i]; int ct = (int)a["componentType"], g = ct == 5125 ? 4 : ct == 5123 ? 2 : 1, o = bin + ((int?)j["bufferViews"][(int)a["bufferView"]]["byteOffset"] ?? 0) + ((int?)a["byteOffset"] ?? 0), c = (int)a["count"]; var r = new int[c]; for (int q = 0; q < c; q++) r[q] = g == 4 ? BitConverter.ToInt32(b, o + q * 4) : g == 2 ? BitConverter.ToUInt16(b, o + q * 2) : b[o + q]; return r; }
        void Fertig(string name)
        {
            if (v.Count == 0) return; var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, u); m.subMeshCount = sub.Count; int k = 0; foreach (var t in sub.Values) m.SetTriangles(t, k++, false); m.RecalculateTangents(); m.RecalculateBounds(); m.Optimize();
            teile.Add(new Teil { name = name, mesh = m, mats = sub.Keys.ToArray() }); v = new(); n = new(); u = new(); sub = new();
        }
        void Knoten(int i, Matrix4x4 M)
        {
            var k = j["nodes"][i]; var L = Matrix4x4.identity; if (k["matrix"] is JArray m) for (int q = 0; q < 16; q++) L[q % 4, q / 4] = (float)m[q];
            else L = Matrix4x4.TRS(k["translation"] is JArray t ? new((float)t[0], (float)t[1], (float)t[2]) : default, k["rotation"] is JArray r ? new((float)r[0], (float)r[1], (float)r[2], (float)r[3]) : Quaternion.identity, k["scale"] is JArray s ? new((float)s[0], (float)s[1], (float)s[2]) : Vector3.one); M *= L;
            if (k["mesh"] != null && weg?.Invoke((string)k["name"]) != true)
            {
                foreach (var p in j["meshes"][(int)k["mesh"]]["primitives"])
                {
                    string mat = p["material"] == null ? "fehlt" : (string)j["materials"][(int)p["material"]]["name"]; if (!sub.TryGetValue(mat, out var tri)) sub[mat] = tri = new(); int start = v.Count; var G = W * Matrix4x4.Scale(new(-1, 1, 1)) * M; var no = G.inverse.transpose; bool um = G.determinant < 0;
                    var P = Zahlen((int)p["attributes"]["POSITION"], 3); var N = Zahlen((int)p["attributes"]["NORMAL"], 3); var U = p["attributes"]["TEXCOORD_0"] is { } uq ? Zahlen((int)uq, 2) : null;
                    for (int q = 0; q < P.Length / 3; q++) { v.Add(G.MultiplyPoint3x4(new(P[q * 3], P[q * 3 + 1], P[q * 3 + 2]))); n.Add(no.MultiplyVector(new(N[q * 3], N[q * 3 + 1], N[q * 3 + 2])).normalized); u.Add(U != null ? new(U[q * 2], 1 - U[q * 2 + 1]) : new(v[^1].z + v[^1].x * .7f, v[^1].y + v[^1].x * .4f)); }
                    var ix = Idx((int)p["indices"]); for (int q = 0; q < ix.Length; q += 3) { tri.Add(start + ix[q]); tri.Add(start + ix[q + (um ? 2 : 1)]); tri.Add(start + ix[q + (um ? 1 : 2)]); }
                }
                if (!zusammen) Fertig((string)k["name"]);
            }
            if (k["children"] is JArray c) foreach (var q in c) Knoten((int)q, M);
        }
        foreach (var i in j["scenes"][(int?)j["scene"] ?? 0]["nodes"]) Knoten((int)i, Matrix4x4.identity); if (zusammen) Fertig(Path.GetFileNameWithoutExtension(pfad)); return teile;
    }
    // ---------- Figuren mit Knochen ----------
    public class Knoten { public string name; public int eltern = -1, netz = -1, haut = -1; public Vector3 ort; public Quaternion dreh = Quaternion.identity; }
    public class Modell
    {
        public Knoten[] knoten;
        /// Netze in der Reihenfolge der Datei, Materialnamen je Teilnetz
        public Mesh[] netze;
        public string[][] mats;
        /// Knochen der ersten Haut als Knotennummern; die Gewichte der Netze zählen in dieser Liste
        public int[] knochen = new int[0];
        public Knoten Hol(string name) => Array.Find(knoten, k => k.name == name);
        public int Nr(string name) => Array.FindIndex(knoten, k => k.name == name);
    }

    /// Liest Knotenbaum, Netze mit Haut (JOINTS_0 als ushort, WEIGHTS_0) und Bindelagen. Links/rechts wird wie bei Lies über X gespiegelt.
    /// Jedes Netz bleibt im Raum seines Knotens; Animationen und Skalierung der Knoten werden nicht gelesen
    public static Modell Haut(string pfad)
    {
        var (j, b, bin) = Auf(pfad);
        int Anfang(JToken a, out int zahl) { zahl = (int)a["count"]; var bv = j["bufferViews"][(int)a["bufferView"]]; return bin + ((int?)bv["byteOffset"] ?? 0) + ((int?)a["byteOffset"] ?? 0); }
        float[] F(int i, int k) { int o = Anfang(j["accessors"][i], out int c); var r = new float[c * k]; Buffer.BlockCopy(b, o, r, 0, r.Length * 4); return r; }
        int[] G(int i, int k)
        {
            var a = j["accessors"][i]; int o = Anfang(a, out int c); bool kurz = (int)a["componentType"] == 5123; var r = new int[c * k];
            for (int q = 0; q < r.Length; q++) r[q] = kurz ? BitConverter.ToUInt16(b, o + q * 2) : (int)BitConverter.ToUInt32(b, o + q * 4);
            return r;
        }
        var m = new Modell(); var n = (JArray)j["nodes"]; m.knoten = new Knoten[n.Count];
        for (int i = 0; i < n.Count; i++)
        {
            var x = new Knoten { name = (string)n[i]["name"], netz = (int?)n[i]["mesh"] ?? -1, haut = (int?)n[i]["skin"] ?? -1 };
            if (n[i]["translation"] is JArray t) x.ort = new(-(float)t[0], (float)t[1], (float)t[2]);
            if (n[i]["rotation"] is JArray r) x.dreh = new((float)r[0], -(float)r[1], -(float)r[2], (float)r[3]);
            m.knoten[i] = x;
        }
        for (int i = 0; i < n.Count; i++) if (n[i]["children"] is JArray c) foreach (var q in c) m.knoten[(int)q].eltern = i;
        var binde = new Matrix4x4[0];
        if (j["skins"] is JArray h && h.Count > 0)
        {
            m.knochen = h[0]["joints"].Select(q => (int)q).ToArray(); var z = F((int)h[0]["inverseBindMatrices"], 16); binde = new Matrix4x4[m.knochen.Length];
            var S = Matrix4x4.Scale(new(-1, 1, 1));
            for (int i = 0; i < binde.Length; i++) { var q = new Matrix4x4(); for (int e = 0; e < 16; e++) q[e % 4, e / 4] = z[i * 16 + e]; binde[i] = S * q * S; }
        }
        var netze = (JArray)j["meshes"]; m.netze = new Mesh[netze.Count]; m.mats = new string[netze.Count][];
        for (int i = 0; i < netze.Count; i++)
        {
            List<Vector3> v = new(), no = new(); List<Vector2> u = new(); List<BoneWeight> w = new(); var tri = new List<int[]>(); var mats = new List<string>();
            foreach (var p in netze[i]["primitives"])
            {
                var a = p["attributes"]; int start = v.Count; var P = F((int)a["POSITION"], 3); var N = F((int)a["NORMAL"], 3); var U = F((int)a["TEXCOORD_0"], 2); mats.Add((string)j["materials"][(int)p["material"]]["name"]);
                for (int q = 0; q < P.Length / 3; q++) { v.Add(new(-P[q * 3], P[q * 3 + 1], P[q * 3 + 2])); no.Add(new Vector3(-N[q * 3], N[q * 3 + 1], N[q * 3 + 2]).normalized); u.Add(new(U[q * 2], 1 - U[q * 2 + 1])); }
                if (a["JOINTS_0"] != null)
                {
                    var J = G((int)a["JOINTS_0"], 4); var W = F((int)a["WEIGHTS_0"], 4);
                    for (int q = 0; q < P.Length / 3; q++) w.Add(new BoneWeight { boneIndex0 = J[q * 4], boneIndex1 = J[q * 4 + 1], boneIndex2 = J[q * 4 + 2], boneIndex3 = J[q * 4 + 3], weight0 = W[q * 4], weight1 = W[q * 4 + 1], weight2 = W[q * 4 + 2], weight3 = W[q * 4 + 3] });
                }
                var ix = G((int)p["indices"], 1); for (int q = 0; q < ix.Length; q += 3) { int t = ix[q + 1]; ix[q] += start; ix[q + 1] = ix[q + 2] + start; ix[q + 2] = t + start; } tri.Add(ix);
            }
            var x = new Mesh { name = (string)netze[i]["name"], indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; x.SetVertices(v); x.SetNormals(no); x.SetUVs(0, u); x.subMeshCount = tri.Count;
            for (int q = 0; q < tri.Count; q++) x.SetTriangles(tri[q], q, false);
            if (w.Count == v.Count) { x.boneWeights = w.ToArray(); x.bindposes = binde; }
            x.RecalculateTangents(); x.RecalculateBounds(); m.netze[i] = x; m.mats[i] = mats.ToArray();
        }
        return m;
    }

    /// Eingebettetes Bild Nr. i als Datei ablegen (nur einmal)
    public static string Bild(string pfad, int i, string ziel) { if (!File.Exists(ziel)) { var (j, b, bin) = Auf(pfad); var bv = j["bufferViews"][(int)j["images"][i]["bufferView"]]; var d = new byte[(int)bv["byteLength"]]; Array.Copy(b, bin + ((int?)bv["byteOffset"] ?? 0), d, 0, d.Length); File.WriteAllBytes(ziel, d); UnityEditor.AssetDatabase.ImportAsset(ziel); } return ziel; }
}
