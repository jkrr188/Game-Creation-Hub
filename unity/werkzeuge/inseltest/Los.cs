// Infizierte ohne Unity: misst Fußrutschen, Sprünge und Rechenzeit, schreibt Haltungen für figuren.cjs
// dotnet run -c Release -- <posen.json>
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Figur;
using UnityEngine;

static class Los
{
    static readonly string[] TYPEN = { "infiziert", "laeufer", "brocken" };
    const float DT = 1 / 60f;
    static Dictionary<string, Masse> M;

    static Masse Lade(string pfad)
    {
        var b = File.ReadAllBytes(pfad);
        var k = JsonDocument.Parse(Encoding.UTF8.GetString(b, 20, BitConverter.ToInt32(b, 12))).RootElement.GetProperty("nodes").EnumerateArray().ToDictionary(x => x.GetProperty("name").GetString());
        Vector3 V(string n) => k[n].TryGetProperty("translation", out var t) ? new(-t[0].GetSingle(), t[1].GetSingle(), t[2].GetSingle()) : default;
        Quaternion Q(string n) => k[n].TryGetProperty("rotation", out var t) ? new(t[0].GetSingle(), -t[1].GetSingle(), -t[2].GetSingle(), t[3].GetSingle()) : Quaternion.identity;
        var m = new Masse { griffL = V("griffL"), griffR = V("griffR"), griffDrehL = Q("griffL"), griffDrehR = Q("griffR"), augen = V("augen") };
        for (int i = 0; i < Masse.N; i++)
        {
            var n = ((K)i).ToString();
            m.ab[i] = V(char.ToLower(n[0]) + n[1..]);
            m.ort[i] = m.ab[i] + (i > 0 ? m.ort[Masse.ELTERN[i]] : default);
        }
        return m;
    }
    static InfiziertHaltung Neu(int typ, int saat) => new(M[TYPEN[typ]], (InfiziertHaltung.Art)typ, saat);
    static string Z(float a) => a.ToString("0.####", CultureInfo.InvariantCulture);

    static string Bild(int typ, int variante, InfiziertHaltung h, float x, float dreh)
    {
        var s = new StringBuilder($"{{\"typ\":\"{TYPEN[typ]}\",\"v\":{variante},\"x\":{Z(x)},\"dreh\":{Z(dreh)},\"k\":[");
        for (int i = 0; i < Masse.N; i++) { var o = h.ort[i]; var q = h.dreh[i]; s.Append($"[{Z(-o.x)},{Z(o.y)},{Z(o.z)},{Z(q.x)},{Z(-q.y)},{Z(-q.z)},{Z(q.w)}],"); }
        s.Length--;
        return s.Append("]}").ToString();
    }

    static void Main(string[] a)
    {
        string ordner = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../GameCreationHub/Assets/Basis/Figuren/Modelle/Infizierte"));
        M = TYPEN.ToDictionary(t => t, t => Lade($"{ordner}/{t}.glb"));
        int fehler = 0;
        Console.WriteLine("Rutschen des Ballens je Bodenkontakt (Mittel / größtes, cm), größter Sprung eines Knochens je Bild (cm), ungültige Zahlen");
        foreach (var (typ, v) in new[] { (0, .7f), (0, 1.6f), (0, 3f), (0, 4.5f), (1, 3.6f), (1, 4.9f), (2, 1.4f), (2, 2.8f), (0, -1f) })
        {
            var rutsch = new List<float>();
            float sprung = 0, tief = 1;
            string wo = "";
            int kaputt = 0;
            for (int saat = 1; saat <= 6; saat++)
            {
                var h = Neu(typ, saat * 17);
                var an = new Vector3?[2];
                var max = new float[2];
                var alt = new Vector3[Masse.N];
                float yaw = 0;
                for (int i = 0; i < 900; i++)
                {
                    float t = v < 0 ? 1.5f + 1.5f * Mathf.Sin(i * .03f) : v;
                    if (v < 0) yaw += 80 * DT * Mathf.Sin(i * .02f);
                    h.weltYaw = yaw;
                    h.tempo = Quaternion.Euler(0, yaw, 0) * Vector3.forward * t;
                    h.weltOrt += h.tempo * DT;
                    h.greifen = i > 500 ? 1 : 0;
                    h.ziel = h.weltOrt + Quaternion.Euler(0, yaw, 0) * new Vector3(.3f, 1.6f, 3);
                    if (i % 200 == 150) h.Zuck(i / 200 % 4, new Vector3(0, 0, -1), h.weltOrt + new Vector3(.1f, 1.2f, 0), 1);
                    if (i % 300 == 299) h.Greif();
                    h.Rechne(DT);
                    for (int k = 0; k < Masse.N; k++)
                    {
                        var o = h.ort[k];
                        if (float.IsNaN(o.x + o.y + o.z + h.dreh[k].w)) kaputt++;
                        if (i > 60 && (o - alt[k]).magnitude * 100 > sprung) { sprung = (o - alt[k]).magnitude * 100; wo = $"{(K)k} Bild {i}"; }
                        alt[k] = o;
                    }
                    if (i < 90) continue;
                    for (int f = 0; f < 2; f++)
                    {
                        var p = h.BallenWelt(f);
                        tief = Mathf.Min(tief, p.y);
                        if (h.AmBoden(f)) { an[f] ??= p; max[f] = Mathf.Max(max[f], new Vector3(p.x - an[f].Value.x, 0, p.z - an[f].Value.z).magnitude); }
                        else if (an[f] != null) { rutsch.Add(max[f] * 100); an[f] = null; max[f] = 0; }
                    }
                }
            }
            if (kaputt > 0 || rutsch.Average() > 2.5f) fehler++;
            Console.WriteLine($"{TYPEN[typ],-10} {(v < 0 ? "Kurven" : v + " m/s"),-8} {rutsch.Average():0.0} / {rutsch.Max():0.0}   Sprung {sprung:0.0} ({wo})   tiefster Ballen {tief * 100:0.0}   ungültig {kaputt}");
        }

        var viele = Enumerable.Range(0, 40).Select(i => Neu(i % 3, i)).ToArray();
        var uhr = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 1500; i++)
        {
            if (i == 500) uhr.Restart();
            foreach (var h in viele) { h.tempo = new Vector3(0, 0, 3); h.weltOrt += h.tempo * DT; h.ziel = new Vector3(3, 1, 500); h.greifen = .5f; h.Rechne(DT); }
        }
        Console.WriteLine($"Rechenzeit 40 Infizierte, alle jedes Bild: {uhr.Elapsed.TotalMilliseconds / 1000:0.000} ms (.NET)");

        // ---------- Haltungen für die Bilder ----------
        var aus = new StringBuilder("{");
        void Reihe(string name, int zahl, Func<int, int> typ, Action<InfiziertHaltung, int, float> stell, Func<int, float> sek, float dreh = 0, float abstand = 1.25f)
        {
            aus.Append($"\"{name}\":[");
            for (int n = 0; n < zahl; n++)
            {
                var h = Neu(typ(n), 31 + n * 7);
                for (float z = 0; z < sek(n); z += DT) { stell(h, n, z); h.weltOrt += h.tempo * DT; h.Rechne(DT); }
                aus.Append(Bild(typ(n), n % 3, h, (n - (zahl - 1) / 2f) * abstand, dreh)).Append(',');
            }
            aus.Length--;
            aus.Append("],");
        }
        Vector3 Vorn(InfiziertHaltung h, float weit = 2) => h.weltOrt + new Vector3(0, 1.6f, weit);
        Reihe("stehen", 9, n => n / 3, (h, n, z) => { }, n => 3 + n * .3f);
        Reihe("schlurfen", 9, n => n < 7 ? 0 : 2, (h, n, z) => h.tempo = new Vector3(0, 0, 1.1f), n => 4 + n * .13f, 45);
        Reihe("rennen", 9, n => n < 3 ? 0 : n < 7 ? 1 : 2, (h, n, z) => { h.tempo = new Vector3(0, 0, n < 3 ? 3.7f : n < 7 ? 4.9f : 3); h.ziel = Vorn(h, 8); }, n => 3 + n * .09f, 45);
        Reihe("greifen", 9, n => n / 3, (h, n, z) => { h.tempo = new Vector3(0, 0, n % 3 == 0 ? 0 : 2.4f); h.greifen = 1; h.ziel = Vorn(h); }, n => 3 + n * .21f, 25);
        Reihe("schlag", 8, n => n % 2 == 0 ? 0 : 2, (h, n, z) => { h.greifen = 1; h.ziel = Vorn(h, 1.2f); if (z >= 2 && z < 2 + DT) h.Greif(); }, n => 2 + n * .09f, 45);
        Reihe("treffer", 8, n => n / 3, (h, n, z) => { h.tempo = new Vector3(0, 0, 1.5f); h.ziel = Vorn(h, 6); if (z >= 2 && z < 2 + DT) h.Zuck(n % 4, new Vector3(0, 0, -1), h.weltOrt + new Vector3(n % 2 == 0 ? .15f : -.15f, 1.2f, .1f), 1.2f); }, n => 2.13f, 25);
        Reihe("sturz", 8, n => 0, (h, n, z) => { if (z >= 1 && z < 1 + DT) h.Stuerze(new Vector3(0, 0, -1), .5f); }, n => 1.08f + n * .13f, 60, 1.5f);
        Reihe("hochrappeln", 9, n => 0, (h, n, z) => { if (z == 0) h.Beginne(.3f); }, n => .4f + n * .225f, 60, 1.4f);
        Reihe("klettern", 5, n => n % 3, (h, n, z) => h.klettern = Mathf.Clamp01(z * 3), n => .6f + n * .12f, 60, 1.6f);
        aus.Length--;
        if (a.Length > 0) File.WriteAllText(a[0], aus.Append('}').ToString());
        Environment.Exit(fehler > 0 ? 1 : 0);
    }
}
