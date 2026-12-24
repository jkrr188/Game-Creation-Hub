// Baut Arena oder Wagen und schreibt szene.json + szene.bin. Aufruf aus diesem Ordner:
//   dotnet run -c Release -- <Kratzordner> arena | reihe | muscle | muscle-beule | muscle-wrack | muscle-innen …
//   node bilder.cjs <Kratzordner> <Bildname> x,y,z,zielx,ziely,zielz,brennweite …
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Derby;
using Newtonsoft.Json;
using UnityEngine;

public static class Los
{
    public static string KRATZ = "/tmp";
    static readonly List<(Vector3 p, float yaw, Vector2 g, Rect b, float a)> aufkleber = new();
    public static List<Zuschauer.Person> leute = new();
    public static List<(Vector3 p, Vector3 ziel)> flut = new();
    public static void Aufkleber(Vector3 p, float yaw, Vector2 g, Rect b, float a) => aufkleber.Add((p, yaw, g, b, a));

    public static void Main(string[] a)
    {
        KRATZ = Path.GetFullPath(a[0]);
        Directory.CreateDirectory(KRATZ + "/Erzeugt/Texturen");
        if (!Directory.Exists("Assets")) Directory.CreateSymbolicLink("Assets", Path.GetFullPath("../../../GameCreationHub/Assets"));
        // Bib() sucht assets/library relativ zum Aufrufordner
        Stoffe.Glatt("fehlt", "#ff00ff", 0);
        var welt = new GameObject("Welt").transform;
        var was = a[1];
        if (was == "arena")
        {
            DerbyBild.Baue(welt);
            int i = 0;
            foreach (var (typ, x, z, yaw) in new[] { ("muscle", 0f, -42f, 0f), ("pickup", 6f, -29f, 200f), ("buggy", -7f, -27f, 150f), ("bosstruck", 9f, -4f, 195f), ("pickup", -14f, 2f, 170f) }) Stelle(typ, welt, new(x, 0, z), yaw, i++);
        }
        else if (was == "reihe")
        {
            int i = 0;
            foreach (var typ in new[] { "muscle", "pickup", "buggy", "bosstruck" }) { Stelle(typ, welt, new(i * 4.2f, 0, 0), 0, i); i++; }
        }
        else
        {
            var t = was.Split('-');
            var w = Stelle(t[0], welt, default, 0, 0);
            if (t.Length > 1 && t[1] == "beule") { w.Beule(new(.9f, .7f, 1.9f), .7f); w.Beule(new(-1, .8f, .1f), .55f); w.Beule(new(.7f, .8f, -2), .8f); }
            if (t.Length > 1 && t[1] == "wrack") w.Wrack();
            if (t.Length > 1 && t[1] == "innen") { var s = Stand.Neu(); s.innen = true; s.lenk = 6; s.tempo = 30; s.drehzahl = .6f; w.Zeige(s, .016f); }
        }
        Schreibe(welt);
    }
    static Wagenbild Stelle(string typ, Transform welt, Vector3 p, float yaw, int saat)
    {
        var w = DerbyAutos.Baue(typ, welt);
        w.Lack(saat);
        var s = Stand.Neu();
        s.ort = p;
        s.haltung = Quaternion.Euler(0, yaw, 0);
        s.lenk = 14;
        s.turm = 8;
        w.Zeige(s, .016f);
        int tri = w.GetComponentsInChildren<MeshFilter>().Sum(f => f.sharedMesh.tri.Sum(t => t.Length / 3)), teile = w.GetComponentsInChildren<MeshRenderer>().Sum(r => r.sharedMaterials.Length);
        var alle = w.GetComponentsInChildren<MeshFilter>().SelectMany(f => { var m = w.transform.worldToLocalMatrix * f.transform.localToWorldMatrix; return f.sharedMesh.v.Select(m.MultiplyPoint3x4); }).ToList();
        Console.WriteLine($"{typ}: {tri} Dreiecke, {teile} Zeichenaufrufe, x {alle.Min(q => q.x):0.00}…{alle.Max(q => q.x):0.00}, y {alle.Min(q => q.y):0.00}…{alle.Max(q => q.y):0.00}, z {alle.Min(q => q.z):0.00}…{alle.Max(q => q.z):0.00}, mg {(w.mg ? "ja" : "nein")}, Raketen {(w.raketen ? "ja" : "nein")}, lose Teile {w.teile.Length}");
        return w;
    }

    static void Schreibe(Transform welt)
    {
        var bin = new BinaryWriter(File.Create(KRATZ + "/szene.bin"));
        var netze = new Dictionary<Mesh, int>();
        var jn = new List<object>();
        var stoffe = new Dictionary<string, int>();
        var js = new List<object>();
        var ding = new List<object>();
        int Netz(Mesh m)
        {
            if (netze.TryGetValue(m, out var k)) return k;
            long o = bin.BaseStream.Position;
            for (int i = 0; i < m.v.Length; i++)
            {
                var u = i < m.u.Length ? m.u[i] : default;
                var u1 = i < m.u1.Length ? m.u1[i] : default;
                var n = i < m.n.Length ? m.n[i] : Vector3.up;
                foreach (var x in new[] { -m.v[i].x, m.v[i].y, m.v[i].z, -n.x, n.y, n.z, u.x, u.y, u1.x, u1.y }) bin.Write(x);
            }
            long oi = bin.BaseStream.Position;
            var g = new List<int[]>();
            int start = 0;
            foreach (var t in m.tri)
            {
                for (int i = 0; i < t.Length; i += 3) { bin.Write(t[i]); bin.Write(t[i + 2]); bin.Write(t[i + 1]); }
                g.Add(new[] { start, t.Length });
                start += t.Length;
            }
            jn.Add(new { name = m.name, ecken = o, zahl = m.v.Length, idx = oi, teile = g });
            return netze[m] = jn.Count - 1;
        }
        int Stoff(Material m, Color? ton)
        {
            string s = m.name + (ton is { } c ? $"#{c.r:0.00},{c.g:0.00},{c.b:0.00}" : "");
            if (stoffe.TryGetValue(s, out var k)) return k;
            float F(string n, float d) => m.f.TryGetValue(n, out var x) ? x : d;
            string T(string n) => m.t.TryGetValue(n, out var x) ? Path.GetFullPath(((Texture2D)x).pfad) : null;
            var b = ton ?? m.GetColor("_BaseColor");
            var e = m.GetColor("_Emissive");
            js.Add(new { name = m.name, shader = m.shader, farbe = new[] { b.r, b.g, b.b }, kachel = m.kachel, map = T("farbe"), normal = T("normal"), maske = T("maske"), g0 = F("g0", 0), g1 = F("g1", .5f), metall = F("_Metallic", 0), nst = F("nst", 1), alpha = F("_Alpha", 1), beidseitig = F("_DoubleSidedEnable", 0), leucht = new[] { e.r, e.g, e.b }, nits = F("_Nits", 0), leuchtbild = T("leucht"), bodenmaske = m.maske ? Path.GetFullPath(m.maske.pfad) : null, schichten = m.schichten?.Select(q => new { map = Path.GetFullPath(q.s.farbe.pfad), q.kachel, ton = new[] { q.ton.r, q.ton.g, q.ton.b } }) });
            return stoffe[s] = js.Count - 1;
        }
        var S = Matrix4x4.Scale(new(-1, 1, 1));
        long tri = 0;
        int rufe = 0;
        foreach (var t in welt.Alle(false))
        {
            var f = t.gameObject.GetComponent<MeshFilter>();
            var r = t.gameObject.GetComponent<MeshRenderer>();
            if (!f || !r || !r.enabled || !f.sharedMesh) continue;
            ding.Add(new { netz = Netz(f.sharedMesh), m = (S * t.localToWorldMatrix * S).Zahlen, stoffe = r.mats.Select((m, i) => Stoff(m, r.ton.TryGetValue(i, out var c) ? c : null)).ToArray() });
            tri += f.sharedMesh.tri.Sum(q => q.Length / 3);
            rufe += r.mats.Length;
        }
        bin.Close();
        Console.WriteLine($"Szene: {ding.Count} Dinge, {tri} Dreiecke (alles nah), {rufe} Teilnetze, {js.Count} Stoffe, {netze.Count} Netze, {new FileInfo(KRATZ + "/szene.bin").Length / 1000000} MB");
        File.WriteAllText(KRATZ + "/szene.json", JsonConvert.SerializeObject(new { netze = jn, stoffe = js, dinge = ding, aufkleber = aufkleber.Select(q => new { p = new[] { q.p.x, q.p.y, q.p.z }, q.yaw, g = new[] { q.g.x, q.g.y }, b = new[] { q.b.x, q.b.y, q.b.width, q.b.height }, q.a }), leute = leute.Select(q => new { p = new[] { q.ort.x, q.ort.y, q.ort.z }, q.yaw, sitzt = q.haltung == Zuschauer.Haltung.Sitzen }), flut = flut.Select(q => new { p = new[] { q.p.x, q.p.y, q.p.z }, z = new[] { q.ziel.x, q.ziel.y, q.ziel.z } }), spuren = Path.GetFullPath("Assets/Spiele/schrott-derby/Texturen/spuren.png"), sonne = new[] { DerbyLicht.SONNE.x, DerbyLicht.SONNE.y } }));
    }
}
