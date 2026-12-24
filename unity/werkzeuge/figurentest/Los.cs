// Figurentest ohne Unity: misst das Fußrutschen und schreibt Haltungen für die Bilderreihe (ansehen mit bilder.cjs)
// dotnet run -c Release -- <Modelle-Ordner> <aus.json>
using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq; using System.Text; using System.Text.Json; using Figur; using UnityEngine;
static class Los
{
    static readonly string[] TYPEN = { "soldat", "sturm", "schwer", "schild", "schuetze", "infiziert" };
    static readonly Dictionary<string, string> WAFFE = new() { ["soldat"] = "gewehr", ["sturm"] = "mp", ["schwer"] = "mg", ["schild"] = "pistole", ["schuetze"] = "langgewehr", ["infiziert"] = null };
    static JsonElement Kopf(string p) { var b = File.ReadAllBytes(p); int n = BitConverter.ToInt32(b, 12); return JsonDocument.Parse(Encoding.UTF8.GetString(b, 20, n)).RootElement; }
    static Vector3 V(JsonElement k) => k.TryGetProperty("translation", out var t) ? new(-t[0].GetSingle(), t[1].GetSingle(), t[2].GetSingle()) : default;
    static Quaternion Q(JsonElement k) => k.TryGetProperty("rotation", out var t) ? new(t[0].GetSingle(), -t[1].GetSingle(), -t[2].GetSingle(), t[3].GetSingle()) : Quaternion.identity;
    static Masse Lade(string ordner, string typ, JsonElement waffen)
    {
        var k = Kopf($"{ordner}/{typ}.glb").GetProperty("nodes").EnumerateArray().ToDictionary(x => x.GetProperty("name").GetString()); var m = new Masse();
        for (int i = 0; i < Masse.N; i++) { var n = ((K)i).ToString(); m.ab[i] = V(k[char.ToLower(n[0]) + n[1..]]); m.ort[i] = m.ab[i] + (i > 0 ? m.ort[Masse.ELTERN[i]] : default); }
        m.griffL = V(k["griffL"]); m.griffR = V(k["griffR"]); m.griffDrehL = Q(k["griffL"]); m.griffDrehR = Q(k["griffR"]); m.augen = V(k["augen"]);
        var w = WAFFE[typ]; m.art = w == null ? Waffenart.Keine : w == "pistole" ? Waffenart.Pistole : Waffenart.Gewehr; m.schild = typ == "schild";
        if (w != null) { var a = waffen.GetProperty("nodes").EnumerateArray().ToArray(); var e = a.First(x => x.GetProperty("name").GetString() == w); foreach (var c in e.GetProperty("children").EnumerateArray()) { var q = a[c.GetInt32()]; if (q.GetProperty("name").GetString() == "vorn") m.vorn = V(q); if (q.GetProperty("name").GetString() == "magazin") m.magazin = V(q); } m.stuetze = Stuetze(w); m.visier = w == "langgewehr" ? .112f : w == "mg" ? .10f : .098f; }
        return m;
    }
    static float Stuetze(string w) => w switch { "mp" => -.268f, "mg" => -.283f, "langgewehr" => -.310f, _ => -.260f };
    static string Z(float a) => a.ToString("0.####", CultureInfo.InvariantCulture);
    static string Bild(string typ, Haltung h, float x)
    {
        var s = new StringBuilder($"{{\"typ\":\"{typ}\",\"waffe\":\"{WAFFE[typ]}\",\"schild\":{(h.schildDa ? "true" : "false")},\"x\":{Z(x)},\"k\":["); var W = Quaternion.Euler(0, h.weltYaw, 0);
        void E(Vector3 o, Quaternion q) { o = W * o + new Vector3(0, h.weltOrt.y, 0); q = W * q; s.Append($"[{Z(-o.x)},{Z(o.y)},{Z(o.z)},{Z(q.x)},{Z(-q.y)},{Z(-q.z)},{Z(q.w)}],"); }
        for (int i = 0; i < Masse.N; i++) E(h.ort[i], h.dreh[i]); E(h.waffeOrt, h.waffeDreh); E(h.schildOrt, h.schildDreh); s.Length--; return s.Append("]}").ToString();
    }
    static void Main(string[] a)
    {
        var waffen = Kopf(a[0] + "/waffen.glb"); var M = TYPEN.ToDictionary(t => t, t => Lade(a[0], t, waffen)); const float DT = 1 / 60f;
        Haltung Neu(string t) => new(M[t]) { schildDa = t == "schild", infiziert = t == "infiziert" };
        // ---------- Rutschen ----------
        Console.WriteLine("Rutschen des Ballens je Bodenkontakt in cm (Mittel / größtes), größter Sprung des Beckens je Bild in cm");
        foreach (var (typ, zv) in new[] { ("soldat", true), ("schwer", true), ("infiziert", false) }) foreach (var (v, w) in new[] { (1.2f, 0f), (2.5f, 0f), (3.7f, 0f), (5.9f, 0f), (2.5f, 90f), (3.7f, 90f), (2.5f, 180f), (3.7f, 135f), (3.7f, 999f) })
        {
            var h = Neu(typ); var l = new List<float>(); var an = new Vector3?[2]; var max = new float[2]; float sprung = 0; Vector3 vb = default; float yaw = 0; int tief = 0;
            for (int i = 0; i < 900; i++)
            {
                if (w > 900) yaw += 70 * DT * Mathf.Sin(i * .02f); var d = Quaternion.Euler(0, yaw + (w > 900 ? 0 : w), 0) * Vector3.forward * v; h.tempo = d; h.weltOrt += d * DT; h.weltYaw = yaw; h.ziel = zv ? h.weltOrt + Quaternion.Euler(0, yaw, 0) * new Vector3(0, 1.4f, 20) : null; h.Rechne(DT); if (i < 120) continue;
                var b = h.ort[0]; if (i > 121) sprung = Mathf.Max(sprung, Mathf.Abs(b.y - vb.y)); vb = b;
                for (int f = 0; f < 2; f++) { var p = h.BallenWelt(f); if (p.y < .018f * M[typ].ort[16].y / .028f - .004f) tief++; bool auf = h.AmBoden(f) && h.Heben(f) > -1; if (auf) { an[f] ??= p; max[f] = Mathf.Max(max[f], new Vector3(p.x - an[f].Value.x, 0, p.z - an[f].Value.z).magnitude); } else if (an[f] != null) { l.Add(max[f] * 100); an[f] = null; max[f] = 0; } }
            }
            Console.WriteLine($"{typ,-10} {v} m/s {(w > 900 ? "Kurven" : w + "°"),-7} {l.Average():0.0} / {l.Max():0.0} cm, {l.Count} Schritte, Becken {sprung * 100:0.0} cm, unter dem Boden {tief} Bilder");
        }
        // ---------- Zeit ----------
        var viele = Enumerable.Range(0, 16).Select(i => Neu(TYPEN[i % 5])).ToArray(); var uhr = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 6000; i++) { if (i == 1000) uhr.Restart(); foreach (var h in viele) { h.tempo = new Vector3(0, 0, 3); h.weltOrt += h.tempo * DT; h.ziel = new Vector3(3, 1, 500); h.Rechne(DT); } } Console.WriteLine($"Rechenzeit 16 Figuren: {uhr.Elapsed.TotalMilliseconds / 5000:0.000} ms je Bild (.NET)");
        // ---------- Haltungen ----------
        var aus = new StringBuilder("{");
        void Reihe(string name, IEnumerable<(string typ, Action<Haltung, float> stell, float sek)> l) { aus.Append($"\"{name}\":["); int n = 0; var li = l.ToList(); foreach (var (t, st, sek) in li) { var h = Neu(t); float z = 0; while (z < sek) { st(h, z); h.weltOrt += h.tempo * DT; h.Rechne(DT); z += DT; } aus.Append(Bild(t, h, (n++ - (li.Count - 1) / 2f) * 1.25f)).Append(','); } aus.Length--; aus.Append("],"); }
        void Ziel(Haltung h, float yaw = 0, float y = 1.35f) => h.ziel = h.weltOrt + Quaternion.Euler(0, h.weltYaw + yaw, 0) * new Vector3(0, y, 12);
        Reihe("zielen", TYPEN.Select(t => (t, (Action<Haltung, float>)((h, z) => Ziel(h)), 2f)));
        Reihe("locker", TYPEN.Select(t => (t, (Action<Haltung, float>)((h, z) => { }), 2f)));
        Reihe("hocke", TYPEN.Take(5).Select(t => (t, (Action<Haltung, float>)((h, z) => { h.hocke = 1; Ziel(h, 0, 1.2f); }), 2.5f)));
        foreach (var (n, v, w) in new[] { ("lauf", 3.7f, 0f), ("gang", 1.4f, 0f), ("seit", 2.5f, 90f), ("rueck", 2.5f, 180f) }) Reihe(n, Enumerable.Range(0, 8).Select(i => ("soldat", (Action<Haltung, float>)((h, z) => { h.tempo = Quaternion.Euler(0, w, 0) * Vector3.forward * v; Ziel(h); }), 3 + i / 8f / Haltung.Takt(v))));
        Reihe("sprint", TYPEN.Select((t, i) => (t, (Action<Haltung, float>)((h, z) => h.tempo = new Vector3(0, 0, 5.8f)), 3 + i * .09f)));
        Reihe("laden", new[] { .1f, .25f, .4f, .55f, .68f, .9f }.Select(q => ("soldat", (Action<Haltung, float>)((h, z) => { Ziel(h); if (z >= 1 && z < 1 + DT) h.Lade(2); }), 1 + q * 2)));
        Reihe("wurf", new[] { .2f, .36f, .46f, .56f, .7f, .9f }.Select(q => ("sturm", (Action<Haltung, float>)((h, z) => { Ziel(h); if (z >= 1 && z < 1 + DT) h.Wirf(1); }), 1 + q)));
        (string, Action<Haltung, float>, float) T(string t, int zone, Vector3 r, Vector3 o) => (t, (h, z) => { Ziel(h); if (z >= 1 && z < 1 + DT) h.Zuck(zone, r, h.weltOrt + o, 1); }, 1.1f);
        Reihe("treffer", new[] { T("soldat", 0, new(0, 0, -1), new(.1f, 1.3f, .1f)), T("soldat", 1, new(0, 0, -1), new(0, 1.65f, .1f)), T("soldat", 2, new(0, 0, -1), new(-.3f, 1.3f, .1f)), T("soldat", 3, new(0, 0, -1), new(.1f, .5f, .1f)), T("soldat", 0, new(1, 0, 0), new(-.1f, 1.3f, .1f)), T("schild", 4, new(0, 0, -1), new(0, 1.1f, .4f)) });
        Reihe("sonst", new (string, Action<Haltung, float>, float)[] { ("soldat", (h, z) => { h.lehnen = 1; Ziel(h); }, 2), ("soldat", (h, z) => { h.lehnen = -1; Ziel(h); }, 2), ("soldat", (h, z) => { h.hocke = 1; h.blind = 1; Ziel(h); }, 2), ("schild", (h, z) => { h.offen = 1; Ziel(h); }, 2), ("schild", (h, z) => { h.schildDa = false; Ziel(h); }, 2), ("schuetze", (h, z) => Ziel(h, 60, 4), 2), ("schild", (h, z) => { h.hocke = 1; h.tempo = new(0, 0, 1.4f); Ziel(h); }, 2.4f) });
        aus.Length--; File.WriteAllText(a[1], aus.Append('}').ToString());
    }
}
