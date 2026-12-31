using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.Profiling;
using UnityEngine.Rendering;

/// Sammelt eine Messung: Bildzeiten, Grafikkarte, Hauptablauf nach Abschnitten, eigene Teile, Zähler und Speicher.
/// Läuft auch im normalen Programm. Nur die Zeit je HDRP-Durchgang braucht ein Programm mit „-mitprofil“ (MotocrossBau.Programm)
public sealed class Messgeraet : IDisposable
{
    const int PLATZ = 60000, LANGSAM = 8;
    static readonly CultureInfo KULTUR = CultureInfo.InvariantCulture;

    // ---------- Bildzeiten ----------
    readonly float[] dt = new float[PLATZ];
    readonly FrameTiming[] ft = new FrameTiming[1];
    int bilder, gpuBilder, muell;
    double summe, gpu, haupt, zeichner, warten;
    struct Ausreisser { public float ms, ort; public bool muell; }
    readonly Ausreisser[] langsam = new Ausreisser[LANGSAM];

    public int Bilder => bilder;
    public double Mittel => bilder > 0 ? summe / bilder : 0;
    public double Gpu => gpuBilder > 0 ? gpu / gpuBilder : 0;
    public double Haupt => gpuBilder > 0 ? haupt / gpuBilder : 0;
    public double Zeichner => gpuBilder > 0 ? zeichner / gpuBilder : 0;
    /// Bildzeit, die nur jedes hundertste Bild überschreitet
    public double Langsam1 { get; private set; }
    public double Laengstes { get; private set; }
    public int Ruckler { get; private set; }

    /// Einmal je Bild, ort = Meter auf der Strecke (für die Liste der längsten Bilder)
    public void Bild(float ort)
    {
        FrameTimingManager.CaptureFrameTimings();
        if (bilder >= PLATZ) return;
        float ms = Time.unscaledDeltaTime * 1000;
        dt[bilder++] = ms;
        summe += ms;
        int stand = GC.CollectionCount(0);
        MerkeLangsam(ms, ort, stand != muell);
        muell = stand;
        if (FrameTimingManager.GetLatestTimings(1, ft) > 0 && ft[0].gpuFrameTime > 0)
        {
            gpu += ft[0].gpuFrameTime;
            haupt += ft[0].cpuMainThreadFrameTime;
            zeichner += ft[0].cpuRenderThreadFrameTime;
            warten += ft[0].cpuMainThreadPresentWaitTime;
            gpuBilder++;
        }
        for (int i = 0; i < zaehler.Count; i++) if (zaehler[i].r.Valid) zaehler[i].summe += zaehler[i].r.LastValue;
        for (int i = 0; i < paesse.Count; i++) paesse[i].Lies();
    }
    void MerkeLangsam(float ms, float ort, bool gesammelt)
    {
        int k = 0;
        for (int i = 1; i < LANGSAM; i++) if (langsam[i].ms < langsam[k].ms) k = i;
        if (ms > langsam[k].ms) langsam[k] = new Ausreisser { ms = ms, ort = ort, muell = gesammelt };
    }

    // ---------- Zähler ----------
    class Zaehler { public string name; public double teiler; public ProfilerRecorder r; public double summe; }
    readonly List<Zaehler> zaehler = new();
    void Zaehle(ProfilerCategory art, string name, string anzeige, double teiler = 1)
    {
        var r = ProfilerRecorder.StartNew(art, name);
        if (r.Valid) zaehler.Add(new Zaehler { name = anzeige, teiler = teiler, r = r });
        else r.Dispose();
    }

    // ---------- HDRP-Durchgänge (nur Programm mit Profil) ----------
    class Pass
    {
        public string name;
        public Recorder r;
        public double gpu, cpu;
        public void Lies() { gpu += r.gpuElapsedNanoseconds * 1e-6; cpu += r.elapsedNanoseconds * 1e-6; }
    }
    readonly List<Pass> paesse = new();
    void SuchePaesse()
    {
        var art = typeof(UnityEngine.Rendering.HighDefinition.HDRenderPipeline).Assembly.GetType("UnityEngine.Rendering.HighDefinition.HDProfileId");
        if (art == null) return;
        foreach (string name in Enum.GetNames(art))
        {
            var r = Recorder.Get(name);
            if (!r.isValid) continue;
            r.enabled = true;
            paesse.Add(new Pass { name = name, r = r });
        }
    }

    // ---------- Hauptablauf: eine Uhr zwischen allen Schritten von Unity ----------
    PlayerLoopSystem vorher;
    string[] schritte;
    long[] schrittzeit;
    long zuletzt, bildBeginn, hdrp;
    void UhrenEinbauen()
    {
        vorher = PlayerLoop.GetCurrentPlayerLoop();
        var neu = vorher;
        neu.subSystemList = (PlayerLoopSystem[])vorher.subSystemList.Clone();
        var namen = new List<string>();
        for (int i = 0; i < neu.subSystemList.Length; i++)
        {
            var abschnitt = neu.subSystemList[i];
            var kinder = new List<PlayerLoopSystem> { new() { type = typeof(Messgeraet), updateDelegate = () => zuletzt = Stopwatch.GetTimestamp() } };
            foreach (var kind in abschnitt.subSystemList ?? Array.Empty<PlayerLoopSystem>())
            {
                kinder.Add(kind);
                int n = namen.Count;
                namen.Add(abschnitt.type?.Name + "." + kind.type?.Name);
                kinder.Add(new() { type = typeof(Messgeraet), updateDelegate = () => Takt(n) });
            }
            abschnitt.subSystemList = kinder.ToArray();
            neu.subSystemList[i] = abschnitt;
        }
        schritte = namen.ToArray();
        schrittzeit = new long[schritte.Length];
        PlayerLoop.SetPlayerLoop(neu);
        RenderPipelineManager.beginContextRendering += BildBeginnt;
        RenderPipelineManager.endContextRendering += BildFertig;
    }
    void Takt(int n)
    {
        long jetzt = Stopwatch.GetTimestamp();
        schrittzeit[n] += jetzt - zuletzt;
        zuletzt = jetzt;
    }
    void BildBeginnt(ScriptableRenderContext _, List<Camera> __) => bildBeginn = Stopwatch.GetTimestamp();
    void BildFertig(ScriptableRenderContext _, List<Camera> __) => hdrp += Stopwatch.GetTimestamp() - bildBeginn;

    // ---------- Ablauf ----------
    public Messgeraet(bool genau)
    {
        if (!genau) return;
        SuchePaesse();
        Zaehle(ProfilerCategory.Render, "Draw Calls Count", "Zeichenaufrufe");
        Zaehle(ProfilerCategory.Render, "Batches Count", "Bündel");
        Zaehle(ProfilerCategory.Render, "SetPass Calls Count", "Materialwechsel");
        Zaehle(ProfilerCategory.Render, "Triangles Count", "Dreiecke (Tsd., ohne GPU-Zeichner)", 1e3);
        Zaehle(ProfilerCategory.Render, "Shadow Casters Count", "Schattenwerfer");
        Zaehle(ProfilerCategory.Render, "Visible Skinned Meshes Count", "sichtbare Häute");
        Zaehle(ProfilerCategory.Render, "Used Textures Bytes", "Texturen (MB)", 1048576);
        Zaehle(ProfilerCategory.Render, "Render Textures Bytes", "Rechenbilder (MB)", 1048576);
        Zaehle(ProfilerCategory.Render, "Used Buffers Bytes", "Puffer (MB)", 1048576);
        Zaehle(ProfilerCategory.Memory, "Gfx Used Memory", "Grafik (MB)", 1048576);
        Zaehle(ProfilerCategory.Memory, "Total Used Memory", "Arbeitsspeicher (MB)", 1048576);
        Zaehle(ProfilerCategory.Memory, "GC Allocated In Frame", "neuer Speicher je Bild (KB)", 1024);
        UhrenEinbauen();
        Messuhr.An = true;
        Leeren();
    }
    public void Leeren()
    {
        bilder = gpuBilder = 0;
        summe = gpu = haupt = zeichner = warten = 0;
        hdrp = 0;
        muell = GC.CollectionCount(0);
        Array.Clear(langsam, 0, LANGSAM);
        if (schrittzeit != null) Array.Clear(schrittzeit, 0, schrittzeit.Length);
        foreach (var z in zaehler) z.summe = 0;
        foreach (var p in paesse) p.gpu = p.cpu = 0;
        Messuhr.Leeren();
    }
    /// Nach dem letzten Bild: rechnet Langsam1, Laengstes, Ruckler
    public void Auswerten()
    {
        if (bilder == 0) return;
        Array.Sort(dt, 0, bilder);
        Langsam1 = dt[Mathf.Min(bilder - 1, (int)(bilder * .99f))];
        Laengstes = dt[bilder - 1];
        Ruckler = 0;
        for (int i = bilder - 1; i >= 0 && dt[i] > 40; i--) Ruckler++;
    }
    public void Dispose()
    {
        Messuhr.An = false;
        foreach (var z in zaehler) z.r.Dispose();
        foreach (var p in paesse) p.r.enabled = false;
        if (schritte == null) return;
        PlayerLoop.SetPlayerLoop(vorher);
        RenderPipelineManager.beginContextRendering -= BildBeginnt;
        RenderPipelineManager.endContextRendering -= BildFertig;
        schritte = null;
    }

    // ---------- Text ----------
    static string Z(double v, string art = "0.00") => v.ToString(art, KULTUR);
    /// Eine Zeile: Bilder/s, 1 %, längstes, Ruckler, Karte, Prozessor
    public string Zeile() => $"{Z(1000 / Mittel, "0.0"),6} Bilder/s · 1 % {Z(1000 / Langsam1, "0.0"),5} · längstes {Z(Laengstes, "0.0"),5} ms · Ruckler {Ruckler,2} · "
        + $"Karte {Z(Gpu),5} ms · Hauptablauf {Z(Haupt),5} ms · Zeichner {Z(Zeichner),5} ms";

    public string Bericht()
    {
        var s = new StringBuilder();
        double je = Math.Max(1, bilder), ms = 1000.0 / Stopwatch.Frequency / je;
        s.AppendLine(Zeile());
        s.AppendLine($"Warten auf die Anzeige {Z(gpuBilder > 0 ? warten / gpuBilder : 0)} ms · HDRP zeichnet auf {Z(hdrp * ms)} ms · {bilder} Bilder");
        s.AppendLine("\n== Längste Bilder (Meter auf der Strecke, * = Müllabfuhr)");
        Array.Sort(langsam, (a, b) => b.ms.CompareTo(a.ms));
        foreach (var l in langsam) if (l.ms > 0) s.AppendLine($"{Z(l.ms, "0.0"),7} ms bei {Z(l.ort, "0"),5} m{(l.muell ? " *" : "")}");
        s.AppendLine("\n== Eigene Teile auf dem Prozessor (ms je Bild)");
        for (int i = 0; i < (int)Messuhr.Teil.Zahl; i++) s.AppendLine($"{Z(Messuhr.Millisekunden((Messuhr.Teil)i) / je),7}  {(Messuhr.Teil)i}");
        s.AppendLine("\n== Hauptablauf von Unity (ms je Bild, ab 0,02)");
        var reihe = new List<int>();
        for (int i = 0; schritte != null && i < schritte.Length; i++) if (schrittzeit[i] * ms >= .02) reihe.Add(i);
        reihe.Sort((a, b) => schrittzeit[b].CompareTo(schrittzeit[a]));
        foreach (int i in reihe) s.AppendLine($"{Z(schrittzeit[i] * ms),7}  {schritte[i]}");
        s.AppendLine("\n== Zähler (Mittel je Bild)");
        foreach (var z in zaehler) s.AppendLine($"{Z(z.summe / je / z.teiler, "0.#"),9}  {z.name}");
        s.AppendLine("\n== HDRP-Durchgänge (ms je Bild: Karte / Prozessor)");
        paesse.Sort((a, b) => (b.gpu + b.cpu * .01).CompareTo(a.gpu + a.cpu * .01));
        int da = 0;
        foreach (var p in paesse) if (p.gpu / je >= .01 || p.cpu / je >= .02) { s.AppendLine($"{Z(p.gpu / je),7} / {Z(p.cpu / je),5}  {p.name}"); da++; }
        if (da == 0) s.AppendLine("fehlen: nur im Programm mit Profil (MotocrossBau.Programm … -mitprofil)");
        return s.ToString();
    }

    /// Belegter Grafikspeicher, Takt, Leistung und Temperatur laut Treiber. Dauert etwa 50 ms, also nur nach der Messung
    public static string Karte()
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("nvidia-smi", "--query-gpu=memory.used,clocks.gr,power.draw,temperature.gpu,utilization.gpu --format=csv,noheader")
                { RedirectStandardOutput = true, UseShellExecute = false });
            string text = p.StandardOutput.ReadToEnd().Trim();
            p.WaitForExit(2000);
            return "Speicher, Takt, Leistung, Temperatur, Auslastung: " + text;
        }
        catch (Exception e) { return "nvidia-smi: " + e.Message; }
    }
}
