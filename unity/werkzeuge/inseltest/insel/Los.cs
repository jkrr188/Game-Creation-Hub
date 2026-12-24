// Insel ohne Unity: dotnet run -c Release -- <insel.json|-> <ziel.json>   schreibt Höhen, Untergrund, Plan und Netze für insel.cjs und prüft Zahlen
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Basis.Ton;
using Nachtflut;
using UnityEngine;

static class Los
{
    static int Main(string[] a)
    {
        int fehler = 0;
        void Pruefe(bool gut, string was) { Console.WriteLine((gut ? "ok   " : "FEHLT ") + was); if (!gut) fehler++; }
        var baeume = new List<Vector3>();
        if (a[0] != "-") foreach (var b in JsonDocument.Parse(File.ReadAllText(a[0])).RootElement.GetProperty("baeume").EnumerateArray())
            { var o = b.GetProperty("ort"); baeume.Add(new Vector3(o[0].GetSingle(), o[2].GetSingle(), b.GetProperty("groesse").GetSingle())); }

        float max = 0, steil = 0;
        for (float x = -27; x <= 27; x += .5f) for (float z = -27; z <= 27; z += .5f)
        {
            if (x * x + z * z > 27 * 27) continue;
            max = Mathf.Max(max, Mathf.Abs(InselForm.Hoehe(x, z)));
            steil = Mathf.Max(steil, 1 - InselForm.Normale(x, z).y);
        }
        Pruefe(max < .45f, $"Spielfeld fast eben: höchstens {max:0.00} m");
        Pruefe(steil < .1f, $"Neigung im Spielfeld höchstens {Math.Acos(1 - steil) * 57.3:0.0}°");
        float an = 0;
        foreach (var s in InselForm.SCHUPPEN) for (float w = 0; w < 6.28f; w += .3f) an = Mathf.Max(an, Mathf.Abs(InselForm.Hoehe(s.x + Mathf.Sin(w) * 3, s.y + Mathf.Cos(w) * 3)));
        Pruefe(an < .08f, $"Boden an den Schuppen: {an:0.000} m neben 0");
        float klein = 99, gross = 0;
        for (int w = 0; w < 360; w += 5) { float r = InselForm.Grenze(w); klein = Mathf.Min(klein, r); gross = Mathf.Max(gross, r); }
        Pruefe(klein > 30 && gross < 46, $"Grenze zwischen {klein:0.0} und {gross:0.0} m");
        Pruefe(InselForm.Hoehe(-1.95f, -30.6f) is > -.25f and < .1f, $"Übergang Strand zu Steg bei {InselForm.Hoehe(-1.95f, -30.6f):0.00} m");

        var plan = InselForm.Plan(baeume);
        Pruefe(plan.All(d => !(d.art != InselForm.Art.Farn && InselForm.WegAbstand(d.x, d.z) < .45f && d.x * d.x + d.z * d.z < 900)), "Wege frei");
        Console.WriteLine("     " + string.Join(", ", plan.GroupBy(d => d.art).Select(g => g.Key + " " + g.Count())));
        int gras = 0;
        for (int j = -60; j <= 60; j++) for (int i = -60; i <= 60; i++) { float x = i * .78f, z = j * .78f; if (x * x + z * z < 43 * 43 && InselForm.Zahl(i, j, 73) <= InselForm.Gras(x, z) * .95f) gras++; }
        Console.WriteLine($"     etwa {gras} Grasbüschel");

        // Klang: endlich, unter 1, kein Gleichanteil, Schleife ohne Sprung
        foreach (var (n, d) in new[] { ("Brecher", KuestenKlang.Brecher(1, 48000)), ("Böe", KuestenKlang.Boe(1, 48000)), ("Mastbrummen", KuestenKlang.Mastbrummen(48000)) })
        {
            float spitze = d.Max(x => Math.Abs(x)), mittel = d.Average(), eff = Mathf.Sqrt(d.Average(x => x * x));
            Pruefe(d.All(float.IsFinite) && spitze < .95f && Math.Abs(mittel) < .02f && eff > .03f, $"{n}: {d.Length / 48000f:0.0} s, Spitze {spitze:0.00}, mittel {eff:0.000}, Sprung am Ende {Math.Abs(d[^1] - d[0]):0.000}");
            if (a.Length > 2) Wav($"{a[2]}/{n}.wav", d);
        }

        // Netze: Flächen müssen nach außen zeigen (Umlaufsinn passt zur Normale)
        var netze = new Dictionary<string, object>();
        void Netz(string name, Netz q)
        {
            var m = InselTeile.AlsMesh(q, name, out var mats);
            int um = 0, alle = 0;
            foreach (var t in m.t) for (int i = 0; i < t.Count; i += 3)
            {
                Vector3 A = m.v[t[i]], c = Vector3.Cross(m.v[t[i + 1]] - A, m.v[t[i + 2]] - A);
                if (c.magnitude < 1e-7f) continue;
                alle++;
                if (Vector3.Dot(c, m.n[t[i]] + m.n[t[i + 1]] + m.n[t[i + 2]]) < 0) um++;
            }
            Pruefe(um == 0, $"{name}: {alle} Dreiecke, {um} verkehrt herum, Stoffe {string.Join(" ", mats)}");
            netze[name] = new { v = m.v.SelectMany(p => new[] { p.x, p.y, p.z }), n = m.n.SelectMany(p => new[] { p.x, p.y, p.z }), u = m.u.SelectMany(p => new[] { p.x, p.y }), t = m.t, mats };
        }
        Netz("mast", InselTeile.Mast(12));
        Netz("spitze", InselTeile.Spitze());
        for (int i = 0; i < 3; i++) { Netz("relais" + i, InselTeile.Relais(3.4f + i * 3, 12)); Netz("schuppen" + i, InselTeile.Schuppen(i)); }
        Netz("kiste", InselTeile.Kiste());
        Netz("batterie", InselTeile.Batterie());
        Netz("leuchtfeuer", InselTeile.Leuchtfeuer());
        Netz("laterne", InselTeile.Laterne());
        Netz("steg", InselTeile.Steg(-2.9f, -1, -30.4f, -35.3f));
        for (int i = 0; i < 4; i++) Netz("zaun" + i, InselTeile.Zaun(i));

        const int N = 416; const float WEIT = 52;
        var h = new float[(N + 1) * (N + 1)];
        var g2 = new List<float>();
        for (int j = 0; j <= N; j++) for (int i = 0; i <= N; i++)
        {
            float x = (i / (float)N * 2 - 1) * WEIT, z = (j / (float)N * 2 - 1) * WEIT;
            h[j * (N + 1) + i] = MathF.Round(InselForm.Hoehe(x, z), 3);
            var g = InselForm.Grund(x, z);
            foreach (float q in new[] { g.x, g.y, g.z }) g2.Add(MathF.Round(q, 2));
        }
        var busch = new List<float>();
        for (int j = -60; j <= 60; j++) for (int i = -60; i <= 60; i++)
        {
            float x = (i + InselForm.Zahl(i, j, 71) * .9f) * .78f, z = (j + InselForm.Zahl(i, j, 72) * .9f) * .78f, d = InselForm.Gras(x, z);
            if (x * x + z * z > 43 * 43 || InselForm.Zahl(i, j, 73) > d * .95f) continue;
            float gr = (.7f + .65f * InselForm.Zahl(i, j, 74) * (.6f + .6f * d)) * Mathf.Lerp(.55f, 1.15f, InselForm.Weich(.8f, 4, InselForm.WegAbstand(x, z)));
            busch.AddRange(new[] { x, InselForm.Hoehe(x, z) - .02f, z, InselForm.Zahl(i, j, 76) * 360, gr, (int)(InselForm.Zahl(i, j, 75) * 3) });
        }
        File.WriteAllText(a[1], JsonSerializer.Serialize(new { n = N, weit = WEIT, meer = InselForm.MEER, h, g = g2, netze, busch, schuppen = InselForm.SCHUPPEN.Select(s => new[] { s.x, s.y, s.z }), plan = plan.Select(d => new object[] { d.art.ToString(), d.form, d.x, d.y, d.z, d.yaw, d.groesse }) }));
        return fehler;
    }
    static void Wav(string p, float[] d)
    {
        using var w = new BinaryWriter(File.Create(p));
        w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + d.Length * 2); w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(48000); w.Write(96000); w.Write((short)2); w.Write((short)16); w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(d.Length * 2);
        foreach (float x in d) w.Write((short)(x * 32000));
    }
}
