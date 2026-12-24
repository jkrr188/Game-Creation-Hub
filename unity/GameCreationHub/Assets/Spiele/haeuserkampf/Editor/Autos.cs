using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

/// Liest die CC0-Autos (GLB) ohne Zusatzpaket ein, fasst sie nach Materialart zusammen und macht daraus heile,
/// zerschossene und ausgebrannte Fassungen. Markenlogos, Schriftzüge und Kennzeichen-Bilder fallen weg.
public static class Autos
{
    public class Teil { public string art; public List<Vector3> v = new(), n = new(); public List<int> t = new(); }

    static string Art(string m)
    {
        m = m.ToLowerInvariant();
        if (m.Contains("badge") || m.Contains("letter") || m.Contains("bulb") || m.Contains("gauges") || m.Contains("cluster")) return null;
        if (m.Contains("plate_blue")) return null;
        if (m.Contains("plate")) return "kennzeichen";
        if (m.Contains("paint")) return "lack";
        if (m.Contains("taillamp")) return "ruecklicht";
        if (m.Contains("headlamp") || m.Contains("lamp_lens")) return "scheinwerfer";
        if (m.Contains("mirror")) return "chrom";
        if (m.Contains("glass")) return "autoglas";
        if (m.Contains("amber")) return "blinker";
        if (m.Contains("tail_white")) return "scheinwerfer";
        if (m.Contains("red_lens") || m.Contains("tail")) return "ruecklicht";
        if (m.Contains("tire") || m.Contains("black_rubber")) return "reifen";
        if (m.Contains("chrome")) return "chrom";
        if (m.Contains("rim") && !m.Contains("trim") || m.Contains("wheel")) return "felge";
        if (m.Contains("seat") || m.Contains("interior") || m.Contains("dash") || m.Contains("carpet") || m.Contains("headliner") || m.Contains("knob")) return "innenraum";
        return "kunststoff"; // Gummi, Zierleisten, Grill, Unterboden, Stoßstangen
    }

    public static List<Teil> Lies(string pfad, float laenge, float breite)
    {
        var b = File.ReadAllBytes(pfad); int nj = BitConverter.ToInt32(b, 12); var j = JObject.Parse(Encoding.UTF8.GetString(b, 20, nj)); int bin = 20 + nj + 8;
        var teile = new Dictionary<string, Teil>();
        int Versatz(JToken a, out int schritt, int normal)
        {
            var bv = j["bufferViews"][(int)a["bufferView"]]; schritt = (int?)bv["byteStride"] ?? normal;
            return bin + ((int?)bv["byteOffset"] ?? 0) + ((int?)a["byteOffset"] ?? 0);
        }
        Vector3[] V3(int i) { var a = j["accessors"][i]; int o = Versatz(a, out int s, 12), n = (int)a["count"]; var r = new Vector3[n]; for (int k = 0; k < n; k++) r[k] = new(BitConverter.ToSingle(b, o + k * s), BitConverter.ToSingle(b, o + k * s + 4), BitConverter.ToSingle(b, o + k * s + 8)); return r; }
        int[] Idx(int i) { var a = j["accessors"][i]; int ct = (int)a["componentType"], g = ct == 5125 ? 4 : ct == 5123 ? 2 : 1; int o = Versatz(a, out _, g), n = (int)a["count"]; var r = new int[n]; for (int k = 0; k < n; k++) r[k] = g == 4 ? BitConverter.ToInt32(b, o + k * 4) : g == 2 ? BitConverter.ToUInt16(b, o + k * 2) : b[o + k]; return r; }
        void Knoten(int i, Matrix4x4 M)
        {
            var k = j["nodes"][i]; var L = Matrix4x4.identity;
            if (k["matrix"] is JArray m) for (int q = 0; q < 16; q++) L[q % 4, q / 4] = (float)m[q];
            else L = Matrix4x4.TRS(k["translation"] is JArray t ? new((float)t[0], (float)t[1], (float)t[2]) : default, k["rotation"] is JArray r ? new((float)r[0], (float)r[1], (float)r[2], (float)r[3]) : Quaternion.identity, k["scale"] is JArray s ? new((float)s[0], (float)s[1], (float)s[2]) : Vector3.one);
            M *= L;
            if (k["mesh"] != null) foreach (var p in j["meshes"][(int)k["mesh"]]["primitives"])
            {
                var art = Art((string)j["materials"][(int)p["material"]]["name"]); if (art == null) continue;
                if (!teile.TryGetValue(art, out var T)) teile[art] = T = new Teil { art = art };
                int start = T.v.Count; var no = M.inverse.transpose; bool um = M.determinant < 0;
                T.v.AddRange(V3((int)p["attributes"]["POSITION"]).Select(x => { x = M.MultiplyPoint3x4(x); x.x = -x.x; return x; })); // rechts- → linkshändig
                T.n.AddRange(V3((int)p["attributes"]["NORMAL"]).Select(x => { x = no.MultiplyVector(x).normalized; x.x = -x.x; return x; }));
                var ix = Idx((int)p["indices"]); for (int q = 0; q < ix.Length; q += 3) { T.t.Add(start + ix[q]); T.t.Add(start + ix[q + (um ? 1 : 2)]); T.t.Add(start + ix[q + (um ? 2 : 1)]); }
            }
            if (k["children"] is JArray c) foreach (var q in c) Knoten((int)q, M);
        }
        foreach (var i in j["scenes"][(int?)j["scene"] ?? 0]["nodes"]) Knoten((int)i, Matrix4x4.identity);

        // Ausrichten: Länge auf Z, Boden auf 0, Front nach +Z (Scheinwerfer liegen vorn), auf Zielmaß bringen
        var alle = teile.Values.SelectMany(x => x.v); var bb = new Bounds(alle.First(), Vector3.zero); foreach (var p in alle) bb.Encapsulate(p);
        bool quer = bb.size.x > bb.size.z; var f = teile["ruecklicht"].v.Aggregate(Vector3.zero, (a, x) => a + x) / teile["ruecklicht"].v.Count - bb.center;
        float dreh = quer ? (f.x > 0 ? -90 : 90) : (f.z > 0 ? 180 : 0); // Rücklichter müssen nach −Z
        var R = Quaternion.Euler(0, dreh, 0); if ((R * f).z > 0) R = Quaternion.Euler(0, dreh + 180, 0);
        float sl = laenge / Mathf.Max(bb.size.x, bb.size.z), sb = Mathf.Lerp(sl, breite / Mathf.Min(bb.size.x, bb.size.z), .6f);
        foreach (var T in teile.Values) for (int i = 0; i < T.v.Count; i++)
        {
            var p = R * (T.v[i] - new Vector3(bb.center.x, bb.min.y, bb.center.z)); T.v[i] = new(p.x * sb, p.y * sl, p.z * sl); T.n[i] = R * T.n[i];
        }
        Debug.Log($"STRASSE Auto {Path.GetFileName(pfad)}: {bb.size / 1f} → {string.Join(", ", teile.Values.Select(x => x.art + " " + x.t.Count / 3))}");
        return teile.Values.ToList();
    }

    static float Rausch(Vector3 p) => Mathf.PerlinNoise(p.x * 1.3f + 7, p.z * 1.3f + p.y * .9f + 3) - .5f;

    /// zustand: 0 = heil, 1 = zerschossen (Scheiben gesplittert, platter Reifen), 2 = ausgebrannt
    public static Mesh Baue(List<Teil> teile, string name, int zustand, int saat, out string[] mats)
    {
        var z = new Zufall(saat); var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var sub = new SortedDictionary<string, List<int>>();
        var beulen = Enumerable.Range(0, zustand == 2 ? 9 : zustand == 1 ? 3 : 0).Select(_ => new Vector4(z.Z(-.9f, .9f), z.Z(.5f, 1.4f), z.Z(-2.1f, 2.1f), z.Z(.3f, .7f))).ToArray();
        float neig = zustand == 0 ? 0 : z.Z(-1.6f, 1.6f);
        // Lack und Räder haben gemalte Bilder: Der Lack ist wie ein Bastelbogen abgewickelt (siehe werkzeuge/autolack), das Rad liegt um seine Achse
        var stahl = teile.First(x => x.art == "felge"); var gummi = teile.FirstOrDefault(x => x.art == "reifen"); var achse = new Vector3[2]; float radius = .3f;
        for (int h = 0; h < 2; h++)
        {
            var q = stahl.v.Where(x => x.z > 0 == (h > 0)).ToArray(); if (q.Length == 0) continue; float y0 = q.Min(x => x.y), y1 = q.Max(x => x.y); var a = achse[h] = new(0, (y0 + y1) / 2, (q.Min(x => x.z) + q.Max(x => x.z)) / 2);
            radius = (y1 - y0) / 2 / .65f; if (gummi != null) foreach (var p in gummi.v) { float r = new Vector2(p.y - a.y, p.z - a.z).magnitude; if (r < .4f) radius = Mathf.Max(radius, r); }
        }
        var huelle = teile.First(x => x.art == "lack"); float hinten = huelle.v.Min(x => x.z), vorn = huelle.v.Max(x => x.z), halb = huelle.v.Max(x => Mathf.Abs(x.x));
        float Lang(float q) => q < achse[0].z ? .2f * Mathf.InverseLerp(hinten, achse[0].z, q) : q > achse[1].z ? .8f + .2f * Mathf.InverseLerp(achse[1].z, vorn, q) : .2f + .6f * Mathf.InverseLerp(achse[0].z, achse[1].z, q);
        Vector2 Bogen(Vector3 p, int seite)
        {
            float y = Mathf.Clamp(p.y, .01f, 1.59f), quer = Mathf.Clamp(p.x / halb, -1, 1) * .49f + .5f;
            return seite switch { 0 => new(1 - Lang(p.z), y / 6), 1 => new(Lang(p.z), (1.6f + y) / 6), 2 => new(Lang(p.z), (3.2f + 1.8f * (1 - quer)) / 6), 3 => new(.5f * (1 - quer), (5 + Mathf.Clamp(p.y, .01f, .99f)) / 6), _ => new(.5f + .5f * quer, (5 + Mathf.Clamp(p.y, .01f, .99f)) / 6) };
        }
        foreach (var T0 in teile)
        {
            var T = T0; var art = T.art; Vector2[] eigen = null;
            if (zustand < 2 && art == "lack")
            {   // Jedes Dreieck gehört zu genau einer Seite des Bogens, an den Kanten werden die Ecken verdoppelt
                var neu = new Teil { art = art }; var wo = new Dictionary<(int, int), int>(); var bild = new List<Vector2>();
                for (int i = 0; i < T0.t.Count; i += 3)
                {
                    var q = T0.n[T0.t[i]] + T0.n[T0.t[i + 1]] + T0.n[T0.t[i + 2]]; float ax = Mathf.Abs(q.x), ay = Mathf.Abs(q.y) * 1.1f, az = Mathf.Abs(q.z); int s = ay > ax && ay > az ? 2 : az > ax ? (q.z > 0 ? 3 : 4) : q.x > 0 ? 1 : 0;
                    for (int c = 0; c < 3; c++) { int e = T0.t[i + c]; if (!wo.TryGetValue((e, s), out int x)) { wo[(e, s)] = x = neu.v.Count; neu.v.Add(T0.v[e]); neu.n.Add(T0.n[e]); bild.Add(Bogen(T0.v[e], s)); } neu.t.Add(x); }
                }
                T = neu; eigen = bild.ToArray();
            }
            else if (zustand < 2 && art is ("reifen" or "felge")) eigen = T.v.Select(p => { var a = achse[p.z > 0 ? 1 : 0]; return new Vector2(.5f + (p.z - a.z) / (2 * radius), .5f + (p.y - a.y) / (2 * radius)); }).ToArray();
            if (zustand == 2) { if (art is "autoglas" or "scheinwerfer" or "ruecklicht" or "blinker" or "reifen" or "kennzeichen") continue; art = art is "lack" or "felge" or "chrom" ? "brandblech" : "verkohlt"; }
            else if (zustand == 1 && art == "autoglas") art = "autoglas_kaputt";
            if (eigen != null && art is ("reifen" or "felge")) art = "auto_" + art;
            if (!sub.TryGetValue(art, out var tri)) sub[art] = tri = new(); int o = v.Count;
            for (int i = 0; i < T.v.Count; i++)
            {
                var p = T.v[i];
                foreach (var b in beulen) { float d = Vector3.Distance(p, new(b.x, b.y, b.z)) / b.w; if (d < 1 && p.y > .35f) p -= (zustand == 2 ? .15f : .06f) * (1 - d * d) * (1 - d * d) * new Vector3(Mathf.Sign(b.x) * .5f, 1, 0); }
                if (zustand == 2) { p.y = p.y * .97f - .11f * Mathf.Clamp01(p.y * 3); p += new Vector3(1, .6f, .5f) * (Rausch(p * 1.7f) * .035f * Mathf.Clamp01(p.y - .4f)); }
                if (zustand > 0) p = Quaternion.Euler(neig * .5f, 0, neig) * p + Vector3.down * .02f;
                v.Add(p); n.Add(T.n[i]); var q = T.n[i];
                uv.Add(eigen != null ? eigen[i] : Mathf.Abs(q.y) > .7f ? new(p.x, p.z) : Mathf.Abs(q.x) > .6f ? new(p.z, p.y) : new(p.x, p.y));
            }
            tri.AddRange(T.t.Select(x => x + o));
        }
        var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.subMeshCount = sub.Count; mats = sub.Keys.ToArray();
        int k = 0; foreach (var t in sub.Values) m.SetTriangles(t, k++, false);
        m.RecalculateBounds(); m.RecalculateTangents(); MeshUtility.Optimize(m);
        try { MeshLodUtility.GenerateMeshLods(m, 6); } catch (Exception e) { Debug.LogWarning("STRASSE LOD fehlt: " + e.Message); }
        return m;
    }
}
