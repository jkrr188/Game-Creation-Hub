// Prüft alle Haltungen des Publikums ohne Unity: dotnet run -c Release --project unity/werkzeuge/publikumtest -- [ausgabe.json]
// Je Figur und Bild: keine kaputten Zahlen, Knochenlängen bleiben, Füße stehen, Hände treffen sich beim Klatschen, nichts zuckt zwischen den Bildern.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Figur;
using Figuren;
using UnityEngine;

public static class Los
{
    static int fehler;
    static void Soll(bool gut, string text) { if (!gut) { fehler++; if (fehler < 40) Console.WriteLine("FEHLER " + text); } }

    public static int Main(string[] a)
    {
        string ordner = AppContext.BaseDirectory;
        while (!Directory.Exists(ordner + "/GameCreationHub")) ordner = Path.GetDirectoryName(ordner);
        ordner += "/GameCreationHub/Assets/Basis/Figuren/Modelle/Zivil";
        var aus = new Dictionary<string, object>();
        foreach (var datei in Directory.GetFiles(ordner, "*.glb").OrderBy(x => x))
        {
            string name = Path.GetFileNameWithoutExtension(datei);
            var (m, f) = Lies(datei);
            Vector3[] P = new Vector3[21];
            var W = new Quaternion[21];
            var saetze = new Dictionary<string, object>();
            float klatsch = 9, sprung = 0;
            foreach (Satz s in Enum.GetValues(typeof(Satz)))
            {
                int n = Posen.BILDER[(int)s];
                var bilder = new List<object>();
                Vector3 alt = default, erst = default;
                for (int i = 0; i < n; i++)
                {
                    float p = Posen.Anteil(s, i);
                    Posen.Rechne(m, Posen.Hole(m, f, s, p), P, W);
                    for (int k = 0; k < 21; k++)
                    {
                        Soll(!float.IsNaN(P[k].sqrMagnitude) && Mathf.Abs(W[k].x * W[k].x + W[k].y * W[k].y + W[k].z * W[k].z + W[k].w * W[k].w - 1) < .01f, $"{name} {s} {i}: Knochen {(K)k} kaputt");
                        int e = Masse.ELTERN[k];
                        if (e >= 0) Soll(Mathf.Abs((P[k] - P[e]).magnitude - m.ab[k].magnitude) < .002f, $"{name} {s} {i}: {(K)k} löst sich");
                    }
                    float boden = Posen.Sitzt(s) ? -.42f : 0;
                    foreach (var k in new[] { K.FussL, K.FussR }) Soll(Mathf.Abs(P[(int)k].y - m.ort[(int)k].y - boden) < .025f, $"{name} {s} {i}: Fuß nicht am Boden ({P[(int)k].y - m.ort[(int)k].y - boden:0.000})");
                    var hand = P[(int)K.HandR];
                    if (s == Satz.Klatschen) klatsch = Mathf.Min(klatsch, (hand - P[(int)K.HandL]).magnitude);
                    if (i == 0) erst = hand; else if (Posen.Schleife(s)) sprung = Mathf.Max(sprung, (hand - alt).magnitude);
                    alt = hand;
                    Posen.Ding(m, s, p, P, W, out var ort, out var dreh);
                    bilder.Add(new { p = P.SelectMany(q => new[] { q.x, q.y, q.z }).ToArray(), w = W.SelectMany(q => new[] { q.x, q.y, q.z, q.w }).ToArray(), ding = new[] { ort.x, ort.y, ort.z, dreh.x, dreh.y, dreh.z, dreh.w } });
                }
                if (Posen.Schleife(s)) sprung = Mathf.Max(sprung, (erst - alt).magnitude);
                saetze[s.ToString()] = bilder;
            }
            Soll(klatsch < .12f, $"{name}: Hände treffen sich nicht ({klatsch:0.00} m)");
            Soll(sprung < .25f, $"{name}: Hand springt zwischen zwei Bildern ({sprung:0.00} m)");
            Console.WriteLine($"{name,-9} Größe {m.augen.y + m.ort[4].y + .11f:0.00} m, Brust {f.brust:0.000}, Bauch {f.bauch:0.000}, Hüfte {f.huefte:0.000}, Klatschen {klatsch * 100:0} cm, größter Weg der Hand je Bild {sprung * 100:0} cm");
            aus[name] = saetze;
        }
        Console.WriteLine($"{Posen.GESAMT} Bilder je Figur");
        if (a.Length > 0) File.WriteAllText(a[0], JsonSerializer.Serialize(aus));
        Console.WriteLine(fehler == 0 ? "PUBLIKUM ok" : $"PUBLIKUM {fehler} Fehler");
        return fehler == 0 ? 0 : 1;
    }

    /// Knochenmaße und Umfang aus der GLB, gespiegelt wie in Glb.Haut
    static (Masse, Umfang) Lies(string pfad)
    {
        var b = File.ReadAllBytes(pfad);
        int nj = BitConverter.ToInt32(b, 12), bin = 28 + nj;
        using var d = JsonDocument.Parse(Encoding.UTF8.GetString(b, 20, nj));
        var j = d.RootElement;
        var m = new Masse();
        Vector3 Ort(string name)
        {
            var t = j.GetProperty("nodes").EnumerateArray().First(k => k.GetProperty("name").GetString() == name).GetProperty("translation");
            return new Vector3(-t[0].GetSingle(), t[1].GetSingle(), t[2].GetSingle());
        }
        for (int i = 0; i < 21; i++)
        {
            string n = ((K)i).ToString();
            m.ab[i] = Ort(char.ToLower(n[0]) + n.Substring(1));
            m.ort[i] = m.ab[i] + (i == 0 ? default : m.ort[Masse.ELTERN[i]]);
        }
        m.griffL = Ort("griffL"); m.griffR = Ort("griffR"); m.augen = Ort("augen");
        var u = new Umfang();
        foreach (var p in j.GetProperty("meshes")[0].GetProperty("primitives").EnumerateArray())
        {
            var at = p.GetProperty("attributes");
            int Anfang(string was) => bin + j.GetProperty("bufferViews")[j.GetProperty("accessors")[at.GetProperty(was).GetInt32()].GetProperty("bufferView").GetInt32()].GetProperty("byteOffset").GetInt32();
            int n = j.GetProperty("accessors")[at.GetProperty("POSITION").GetInt32()].GetProperty("count").GetInt32(), o = Anfang("POSITION"), jo = Anfang("JOINTS_0");
            for (int i = 0; i < n; i++)
            {
                var v = new Vector3(-BitConverter.ToSingle(b, o + i * 12), BitConverter.ToSingle(b, o + i * 12 + 4), BitConverter.ToSingle(b, o + i * 12 + 8));
                PosenMass.Miss(m, v, BitConverter.ToUInt16(b, jo + i * 8), ref u);
            }
        }
        return (m, u);
    }
}
