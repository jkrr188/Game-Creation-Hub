using System;
using System.IO;
using System.Globalization;
using System.Linq;
using UnityEngine;

/// dotnet run -c Release                Fahrtest aller drei Prüfungen
/// dotnet run -c Release -- strecke     Maße, Steigungen, Lücken im Gelände
/// dotnet run -c Release -- spur <0|1|2> <Reaktion ms, 0 = Bot> [von] [bis]   Verlauf einer Fahrt alle 0,1 s
/// dotnet run -c Release -- ansagen     Texte des Beifahrers (Eingabe für ../rallye-ansagen.py)
/// dotnet run -c Release -- geist       Bestzeit aufzeichnen, speichern, laden, vergleichen
/// dotnet run -c Release -- klang <0|1|2> <datei.wav>   40 s einer Fahrt als Ton, dazu Pegel und Spitze
/// dotnet run -c Release -- hoehen <ordner>   Höhenbild je Prüfung (PGM) zum Ansehen
static class Los
{
    static void Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        if (a.Length > 0 && a[0] == "strecke") { for (int v = 0; v < 3; v++) Pruefe(v); return; }
        if (a.Length > 0 && a[0] == "geist") { Geist(); return; }
        if (a.Length > 2 && a[0] == "klang") { Klang(int.Parse(a[1]), a[2]); return; }
        if (a.Length > 0 && a[0] == "ansagen") { foreach (var t in Enumerable.Range(0, 3).SelectMany(v => new Rallye.Strecke(v).Kurven).Select(Rallye.Ansagen.Text).Append(Rallye.Ansagen.SPRUNG).Append("Ziel").Append("Los").Append("Vorsicht").Distinct()) Console.WriteLine(Rallye.Ansagen.Datei(t) + "|" + t); return; }
        if (a.Length > 1 && a[0] == "hoehen") { for (int v = 0; v < 3; v++) Bild(v, a[1]); return; }
        if (a.Length > 2 && a[0] == "spur") { Spur(int.Parse(a[1]), float.Parse(a[2]), a.Length > 3 ? float.Parse(a[3]) : 0, a.Length > 4 ? float.Parse(a[4]) : 9999); return; }
        Console.WriteLine(Rallye.Fahrtest.Lauf(new Rallye.WagenWerte(), a.Length > 0 && int.TryParse(a[0], out int n) ? n : -1, a.Contains("lang")));
    }
    static void Pruefe(int v)
    {
        var uhr = System.Diagnostics.Stopwatch.StartNew(); var T = new Rallye.Strecke(v); double bau = uhr.Elapsed.TotalSeconds;
        float steil = T.pts.Max(p => Math.Abs(p.steigung)), lo = T.pts.Min(p => p.y), hi = T.pts.Max(p => p.y), naechste = 1e9f, sprung = 0, hang = 0, graben = 0;
        for (int i = 0; i < T.N; i += 3) for (int j = i + 90; j < T.N; j += 3) { float d = MathF.Sqrt((T.pts[i].x - T.pts[j].x) * (T.pts[i].x - T.pts[j].x) + (T.pts[i].z - T.pts[j].z) * (T.pts[i].z - T.pts[j].z)); if (d < naechste) naechste = d; }
        var r = new Random(1); string wo = ""; for (int n = 0; n < 200000; n++)
        {
            var p = T.pts[r.Next(T.N)]; float x = p.x + (float)(r.NextDouble() - .5) * 60, z = p.z + (float)(r.NextDouble() - .5) * 60, h = T.Hoch(x, z), w = MathF.Abs(T.Hoch(x + .05f, z + .03f) - h) / .058f;
            if (w > sprung) { sprung = w; wo = $"{T.Lage(x, z)}"; } if (w > 1.2f) graben++;
        }
        foreach (var p in T.pts) foreach (int q in new[] { -14, 14 }) { float x = p.x + MathF.Cos(p.yaw) * q, z = p.z - MathF.Sin(p.yaw) * q; hang += MathF.Abs(T.Hoch(x, z) - p.y); }
        Console.WriteLine($"{T.name}: {T.L:0} m, Wertung {T.Ziel - T.Start:0} m, Feld {T.Feld.width:0}×{T.Feld.height:0} m, Höhe {lo:0}…{hi:0} m, Steigung ≤ {steil * 100:0} %, Kurven {T.Kurven.Count} (Grade {string.Join(' ', T.Kurven.Select(k => (k.richtung < 0 ? "L" : "R") + k.grad + (k.kehre ? "K" : "") + (k.wird == "" ? "" : k.wird[0]) + (k.ueberKuppe ? "^" : "")))}), engster Abstand fremder Abschnitte {naechste:0.0} m, steilste Stelle {sprung:0.0} bei {wo}, steiler als 1,2: {graben / 2000:0.0} %, Hang ±14 m im Mittel {hang / T.N / 2:0.0} m, Planken {T.Planken.Count} ({T.Planken.Sum(p => p.bis - p.von):0} m), Hindernisse {T.Hindernisse.Count}, Bauzeit {bau:0.0} s");
    }
    static void Spur(int v, float ms, float von, float bis)
    {
        var T = new Rallye.Strecke(v); var f = new Rallye.Fahrwerk(T, new Rallye.WagenWerte()); var b = ms > 0 ? new Rallye.TastenMensch(f, ms, .75f, 7) : new Rallye.Bot(f);
        for (int n = 0; n < 60 * 300 && !f.imZiel; n++) { var e = b.Denk(); f.Schritt(e); if (n % 6 == 0 && f.s > von && f.s < bis) Console.WriteLine($"{f.zeit,6:0.0} s{f.s,5:0} quer {f.quer,5:0.0} {f.Tempo * 3.6f,4:0} km/h Taste {e.lenken,4:0.0} lenk {f.lenk * 57.3f,5:0.0} Drift {f.Drift * 57.3f,5:0.0} Gier {f.Gier,5:0.00} Bahn {T.Bei(f.s).k * f.Tempo,5:0.00} Gas {f.gas:0.0} Br {f.bremse:0.0} G{f.gang} {f.drehzahl:0} Nick {MathF.Asin(f.Vorn.y) * 57.3f:0.0} Weg {string.Join(' ', f.weg.Select(w => (w * 100).ToString("0")))} {(f.luft ? "LUFT" : "")}"); }
    }
    static void Geist()
    {
        var T = new Rallye.Strecke(1); var f = new Rallye.Fahrwerk(T, new Rallye.WagenWerte()); var b = new Rallye.Bot(f); var g = new Rallye.Geist(); var l = Rallye.Stand.Neu(); var orte = new System.Collections.Generic.List<(float t, float s, Vector3 o)>();
        while (!f.imZiel) { var e = b.Denk(); if (f.zeit > 30 && f.resets == 0) e.zuruecksetzen = true; f.Schritt(e); f.Schreibe(ref l); g.Merke(f.Gesamtzeit, f.s, l); orte.Add((f.Gesamtzeit, f.s, l.ort)); }
        string datei = Path.GetTempFileName(); g.Sichere(datei, f.Gesamtzeit); var h = Rallye.Geist.Lade(datei, T.L); float weit = 0, uhr = 0; long groesse = new FileInfo(datei).Length; File.Delete(datei);
        foreach (var (t, s, o) in orte) { if (h.Bei(t, out var q) && (t < 28 || t > 36)) weit = Math.Max(weit, (q.ort - o).magnitude); float z = h.ZeitBei(s); if (z >= 0 && (t < 28 || t > 40)) uhr = Math.Max(uhr, Math.Abs(z - t)); }
        Console.WriteLine($"Geist: {h.Bilder} Bilder, {groesse / 1000} kB, größte Abweichung {weit:0.00} m und {uhr:0.00} s (ein Zurücksetzen dabei), Zeit {h.Zeit:0.0} s");
    }
    static void Klang(int v, string datei)
    {
        const int R = 48000; var T = new Rallye.Strecke(v); var f = new Rallye.Fahrwerk(T, new Rallye.WagenWerte()); var b = new Rallye.TastenMensch(f, 180, .8f, 3); var m = new Rallye.WagenMischung(R) { Belag = v }; var o = new short[R * 40 * 2]; int i = 0; double q = 0; float spitze = 0; bool kaputt = false; f.Landung += k => m.Aufprall(k * .6f);
        for (int n = 0; n < 40 * 60; n++) { f.Schritt(b.Denk()); m.Drehzahl = f.drehzahl; m.Gas = f.gas; m.Tempo = f.Tempo; m.Schlupf = f.schlupf.Max(); m.Lader = f.ladedruck; m.Boden = !f.luft; m.Schaltet = f.schaltet > 0; m.Innen = n > 1200 ? 1 : 0; for (int k = 0; k < R / 60; k++) { m.Naechster(out float l, out float r); if (float.IsNaN(l)) kaputt = true; spitze = Math.Max(spitze, Math.Max(Math.Abs(l), Math.Abs(r))); q += l * l; o[i++] = (short)(l * 32000); o[i++] = (short)(r * 32000); } }
        using var w = new BinaryWriter(File.Create(datei)); w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + i * 2); w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(R); w.Write(R * 4); w.Write((short)4); w.Write((short)16); w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(i * 2); for (int k = 0; k < i; k++) w.Write(o[k]);
        Console.WriteLine($"Klang {T.name}: Pegel {Math.Sqrt(q / (i / 2)):0.000}, Spitze {spitze:0.00}{(kaputt ? ", KAPUTT (NaN)" : "")}");
    }
    static void Bild(int v, string ordner)
    {
        var T = new Rallye.Strecke(v); int w = (int)(T.Feld.width / 2), h = (int)(T.Feld.height / 2); var o = new byte[w * h * 3]; var sonne = new Vector3(-.5f, .7f, -.5f).normalized;
        for (int j = 0; j < h; j++) for (int i = 0; i < w; i++)
        {
            float x = T.Feld.x + i * 2, z = T.Feld.y + j * 2, a = T.Hoch(x, z); var n = new Vector3(a - T.Hoch(x + 1, z), 1, a - T.Hoch(x, z + 1)).normalized; float l = Math.Clamp(Vector3.Dot(n, sonne), 0, 1) * .8f + .2f; int c = ((h - 1 - j) * w + i) * 3; bool bahn = T.Abstand(x, z) < 3.8f;
            o[c] = (byte)(l * (bahn ? 255 : 120)); o[c + 1] = (byte)(l * (bahn ? 200 : 150)); o[c + 2] = (byte)(l * (bahn ? 120 : 100));
        }
        using var f = File.Create(Path.Combine(ordner, $"hoehe{v}.ppm")); f.Write(System.Text.Encoding.ASCII.GetBytes($"P6\n{w} {h}\n255\n")); f.Write(o);
    }
}
