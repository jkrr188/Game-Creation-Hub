using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Unity.Profiling;
using Unity.Profiling.LowLevel;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;

/// Messen wie gespielt: „-messen <datei> -schirm“ zeichnet auf den Bildschirm statt in ein festes Full-HD-Bild, mit Anzeige und Auflösung des Fensters.
/// Dazu „-dauer 60“, „-event <id>“ für ein Rennen mit Gegnern, „-ego“, „-takt“ (lässt die Bildschirm-Synchronisation an) und „-aus …“ (MotocrossAbschalten.cs).
/// „-messenTeile“ schreibt daneben, was jeder Durchgang kostet: Mittel und langsamste Stelle. Das geht nur im Entwicklungsbau (MotocrossBau.ProgrammMessen)
public partial class Motocross
{
    const float ABSCHNITT = 25;
    struct Bildwert { public float s, bild, haupt, warten, zeichner, grafik; }
    class Zaehler { public string name; public bool grafik; public ProfilerRecorder r; public readonly List<float> w = new(); }

    /// Prozessor-Teile, die einzeln interessieren. Was es davon im Bau gibt, steht in der Liste neben der Messung
    static readonly string[] PROZESSOR =
    {
        "BehaviourUpdate", "LateBehaviourUpdate", "FixedBehaviourUpdate", "PreLateUpdate.ScriptRunBehaviourLateUpdate", "CoroutinesDelayedCalls",
        "Physics.Processing", "Physics.Simulate", "Physics.SyncColliderTransform", "Animators.Update", "MeshSkinning.Update", "ParticleSystem.Update", "UGUI.Rendering.RenderOverlays", "GUI.Repaint", "UIEvents.IMGUIRenderOverlays",
        "GC.Collect", "GC.Alloc", "RenderPipelineManager.DoRenderLoop_Internal()", "Inl_UpdateHDCamera", "Terrain.Heightmap.Render", "TerrainManager.CullAllTerrains", "Shadows.CullShadowCasters", "Culling", "SceneCulling", "CullScriptable",
        "Gfx.WaitForPresentOnGfxThread", "Gfx.WaitForGfxCommandsFromMainThread", "Gfx.PresentFrame", "Semaphore.WaitForSignal", "PostLateUpdate.FinishFrameRendering", "WaitForTargetFPS",
    };
    static readonly string[] ZAHLEN = { "Draw Calls Count", "SetPass Calls Count", "Batches Count", "Triangles Count", "Vertices Count", "Shadow Casters Count", "GC Allocated In Frame", "Video Memory Bytes", "Used Textures Bytes", "Render Textures Bytes", "Gfx Used Memory", "System Used Memory", "Total Used Memory" };

    /// „-linie <Name>“ im Freeride-Park: stellt das Motorrad an ihren Anfang, z. B. auf den Trail Wurzelgasse
    Linie AnLinie()
    {
        var l = T.frei && Arg("-linie") is { Length: > 0 } n ? System.Array.Find(T.linien, x => x.name == n) : null;
        if (l != null) { b.Aufsetzen(l.ab * Strecke.DS + 1, 6); b.prog = b.s; }
        return l;
    }

    /// Linien, die der Vorführ-Bot nacheinander fährt: die genannte, und beginnt dort ein Event, auch die weiteren bis zu dessen Ziel
    string[] vorLinien;
    int vorNr;
    partial void FahreLinie()
    {
        if (AnLinie() is not { } l) return;
        var e = System.Array.Find(Mx.ParkEvents.Alle, x => x.linie == l.name);
        vorLinien = e == null ? new[] { l.name } : e.dann.Prepend(l.name).ToArray();
        vorNr = 0;
        bot = new Bot(b) { linie = l, vollgas = .5f };
    }
    /// Wie die Fahrten in unity/werkzeuge/mxtest/Parktest.cs: vor der Abzweigung bremsen, in der Luft kein Gas. Am Ende rollt er aus
    partial void LinieWeiter(ref Steuer e)
    {
        if (vorLinien == null) return;
        if (bot.Rest < 8 && vorNr + 1 < vorLinien.Length)
        {
            string name = vorLinien[++vorNr];
            bot = new Bot(b) { linie = System.Array.Find(T.linien, x => x.name == name), vollgas = .5f };
            e = bot.Denk();
        }
        if (bot.Rest < 35 && b.tempo > 8 || bot.Rest < 8) e.gas = -1;
        if (!b.boden) e.gas = 0;
    }

    static string Z(string muster, params object[] w) => string.Format(CultureInfo.InvariantCulture, muster, w);
    static float Anteil(IEnumerable<float> w, float p) { var l = w.OrderBy(x => x).ToList(); return l.Count == 0 ? 0 : l[Mathf.Min(l.Count - 1, (int)(l.Count * p))]; }

    IEnumerator MessenAmSchirm(string datei)
    {
        if (!Application.isBatchMode) QualitySettings.vSyncCount = Hat("-takt") ? 1 : 0; // ohne Fenster gibt es nichts zu takten, das Umschalten stürzt dort ab
        Application.targetFrameRate = -1;
        kam.ego = Hat("-ego");
        // Mit -batchmode gibt es kein Fenster: „-bild 1920x1080“ legt fest, wie groß gezeichnet wird. Das stört niemanden am Rechner und reicht für die Kosten je Durchgang
        RenderTexture rt = null;
        if (Application.isBatchMode)
        {
            var groesse = (Arg("-bild") is { Length: > 0 } g ? g : "1920x1080").Split('x');
            rt = new RenderTexture(int.Parse(groesse[0]), int.Parse(groesse[1]), 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            kamera.targetTexture = rt;
            kamera.gameObject.AddComponent<Handbild>();
        }
        Weglassen(Arg("-aus") ?? "");
        if (AnLinie() is { } anfang) bot = new Bot(b) { linie = anfang };
        for (float t = 0; t < 6; t += Time.unscaledDeltaTime) { yield return null; } // Belichtung, Texturen, erste Shader
        if (!float.TryParse(Arg("-dauer"), NumberStyles.Float, CultureInfo.InvariantCulture, out float dauer)) dauer = 60;

        // „-film ordner -stelle 900“: 24 Bilder direkt hintereinander ab dieser Stelle, in fester Zeit. Zeigt Flackern und Sprünge in Schatten und Boden
        if (Arg("-film") is { Length: > 0 } film && rt)
        {
            Directory.CreateDirectory(film);
            if (float.TryParse(Arg("-stelle"), NumberStyles.Float, CultureInfo.InvariantCulture, out float von)) for (float bis = Time.realtimeSinceStartup + 120; (b.s < von || b.s > von + 40) && Time.realtimeSinceStartup < bis;) yield return null;
            Time.captureDeltaTime = 1 / 60f;
            for (int i = 0; i < 40; i++) { yield return null; }
            for (int i = 0; i < 24; i++) { yield return null; Schreibe(rt, $"{film}/{i:00}.png"); }
            Ende(); yield break;
        }
        var teile = Hat("-messenTeile") ? Zaehlwerke(datei) : new List<Zaehler>();
        yield return null;
        var werte = new List<Bildwert>(60000);
        foreach (var z in teile) z.w.Capacity = 16000;
        var ft = new FrameTiming[1];
        int gc = System.GC.CollectionCount(0);
        float ab = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup - ab < dauer)
        {
            if (bot is { linie: { rund: false }, Rest: < 8 }) bot = new Bot(b) { linie = AnLinie() }; // Ende der Linie: noch einmal von vorn
            FrameTimingManager.CaptureFrameTimings();
            yield return null;
            var w = new Bildwert { s = b.s, bild = Time.unscaledDeltaTime * 1000 };
            if (FrameTimingManager.GetLatestTimings(1, ft) > 0)
            {
                w.haupt = (float)ft[0].cpuMainThreadFrameTime;
                w.warten = (float)ft[0].cpuMainThreadPresentWaitTime;
                w.zeichner = (float)ft[0].cpuRenderThreadFrameTime;
                w.grafik = (float)ft[0].gpuFrameTime;
            }
            werte.Add(w);
            foreach (var z in teile) z.w.Add(z.r.Valid ? z.r.LastValue : 0);
        }
        gc = System.GC.CollectionCount(0) - gc;

        float Mittel(IEnumerable<Bildwert> l, System.Func<Bildwert, float> f) => l.Select(f).DefaultIfEmpty(0).Average();
        var bilder = werte.Select(w => w.bild).ToList();
        var zeilen = new List<string>
        {
            Z("MESSUNG {0} {1}, {2}×{3} {4}, Takt {5}, {6} Gegner, {7}, {8:0} s", T.id, kam.ego ? "Ego" : "Verfolger", rt ? rt.width : Screen.width, rt ? rt.height : Screen.height, rt ? "ohne Fenster" : Screen.fullScreenMode, QualitySettings.vSyncCount, feld?.alle.Count ?? 0, SystemInfo.graphicsDeviceName, dauer),
            Z("Bilder/s {0:0.0} im Mittel, langsamstes 1 % {1:0.0}, langsamstes 0,1 % {2:0.0}, längstes Bild {3:0.0} ms, Bilder über 25 ms {4}, {5} Bilder, Stürze {6}", 1000 / bilder.Average(), 1000 / Anteil(bilder, .99f), 1000 / Anteil(bilder, .999f), bilder.Max(), bilder.Count(x => x > 25), bilder.Count, b.stuerze),
            Z("Grafikkarte {0:0.00} ms (99 %: {1:0.00}), Hauptfaden {2:0.00} ms, dazu Warten auf die Karte {3:0.00} ms, Zeichenfaden {4:0.00} ms, Müllsammler {5}-mal", Mittel(werte, w => w.grafik), Anteil(werte.Select(w => w.grafik), .99f), Mittel(werte, w => w.haupt), Mittel(werte, w => w.warten), Mittel(werte, w => w.zeichner), gc),
        };
        var stellen = werte.GroupBy(w => (int)(w.s / ABSCHNITT)).Where(g => g.Count() >= 20).Select(g => (s: g.Key * ABSCHNITT, bild: Mittel(g, w => w.bild), grafik: Mittel(g, w => w.grafik), haupt: Mittel(g, w => w.haupt))).OrderByDescending(x => x.bild).ToList();
        foreach (var x in stellen.Take(4)) zeilen.Add(Z("Langsam bei {0:0}–{1:0} m: {2:0.0} ms ({3:0} Bilder/s), Grafikkarte {4:0.0} ms, Hauptfaden {5:0.0} ms", x.s, x.s + ABSCHNITT, x.bild, 1000 / x.bild, x.grafik, x.haupt));
        zeilen.Add(Z("Schattenlichter {0}, Lichter {1}, Himmel und Nebel wie gebaut", FindObjectsByType<Light>(FindObjectsSortMode.None).Count(l => l.isActiveAndEnabled && l.shadows != LightShadows.None), FindObjectsByType<Light>(FindObjectsSortMode.None).Count(l => l.isActiveAndEnabled)));
        if (teile.Count > 0 && stellen.Count > 0)
        {
            var dort = Enumerable.Range(0, werte.Count).Where(i => (int)(werte[i].s / ABSCHNITT) == (int)(stellen[0].s / ABSCHNITT)).ToList();
            foreach (bool grafik in new[] { true, false })
            {
                zeilen.Add(grafik ? "== Grafikkarte je Durchgang in ms (Mittel / langsamste Stelle). Verschachtelte zählen auch im äußeren mit" : "== Prozessor in ms (Mittel / langsamste Stelle)");
                foreach (var z in teile.Where(z => z.grafik == grafik && z.r.UnitType == ProfilerMarkerDataUnit.TimeNanoseconds).Select(z => (z.name, m: z.w.Average() / 1e6f, d: dort.Average(i => z.w[i]) / 1e6f)).Where(z => z.m > .01f || z.d > .01f).OrderByDescending(z => z.d)) zeilen.Add(Z("{0:0.00} / {1:0.00}  {2}", z.m, z.d, z.name));
            }
            zeilen.Add("== Zahlen (Mittel / langsamste Stelle / höchster Wert)");
            foreach (var z in teile.Where(z => !z.grafik && z.r.UnitType != ProfilerMarkerDataUnit.TimeNanoseconds)) zeilen.Add(Z("{0:0} / {1:0} / {2:0}  {3}", z.w.Average(), dort.Average(i => z.w[i]), z.w.Max(), z.name));
        }
        foreach (var z in teile) z.r.Dispose();
        // „-messenSchatten -stelle 1000“: nur Spielarten der Schatten, an einer festen Stelle
        bool schattenreihe = Hat("-messenSchatten"); float ort = float.TryParse(Arg("-stelle"), NumberStyles.Float, CultureInfo.InvariantCulture, out float fest) ? fest : stellen.Count > 0 ? stellen[0].s : -1;
        if ((schattenreihe || Hat("-messenTeile")) && ort >= 0) yield return MessenOhne(ort, rt, zeilen, schattenreihe);
        File.WriteAllLines(datei, zeilen);
        foreach (string z in zeilen.Take(8)) Debug.Log(z);
        Ende();
    }
    /// Alle Durchgänge, die ihre Zeit auf der Grafikkarte melden, dazu die Prozessor-Teile und Zahlen von oben
    static List<Zaehler> Zaehlwerke(string datei)
    {
        var alle = new List<ProfilerRecorderHandle>();
        ProfilerRecorderHandle.GetAvailable(alle);
        var o = new List<Zaehler>();
        var namen = new List<string> { $"Grafikkarten-Messung möglich: {SystemInfo.supportsGpuRecorder}, {alle.Count} Zählwerke" };
        foreach (var h in alle)
        {
            var d = ProfilerRecorderHandle.GetDescription(h);
            bool grafik = (d.Flags & MarkerFlags.SampleGPU) != 0;
            namen.Add($"{d.Category.Name}\t{d.Name}\t{d.UnitType}\t{d.Flags}");
            if (grafik) o.Add(new Zaehler { name = d.Name, grafik = true, r = new ProfilerRecorder(h, 1, ProfilerRecorderOptions.StartImmediately | ProfilerRecorderOptions.GpuRecorder | ProfilerRecorderOptions.SumAllSamplesInFrame) });
            if (System.Array.IndexOf(PROZESSOR, d.Name) >= 0 || System.Array.IndexOf(ZAHLEN, d.Name) >= 0 || d.Category == ProfilerCategory.Scripts && d.Name.EndsWith("() [Invoke]")) o.Add(new Zaehler { name = d.Name, r = new ProfilerRecorder(h, 1, ProfilerRecorderOptions.StartImmediately | ProfilerRecorderOptions.SumAllSamplesInFrame | ProfilerRecorderOptions.WrapAroundWhenCapacityReached) });
        }
        File.WriteAllLines(Path.ChangeExtension(datei, null) + "-namen.txt", namen);
        return o;
    }

    /// Fährt noch einmal zur langsamsten Stelle, hält das Spiel dort an und lässt nacheinander je einen Teil weg. Der Unterschied ist, was er wirklich kostet,
    /// auch da, wo die Grafikkarte ihre Zeiten nicht einzeln meldet
    IEnumerator MessenOhne(float stelle, RenderTexture rt, List<string> zeilen, bool nurSchatten)
    {
        float bis = Time.realtimeSinceStartup + 120;
        while ((b.s < stelle || b.s > stelle + ABSCHNITT || !b.boden) && Time.realtimeSinceStartup < bis)
        {
            if (bot is { linie: { rund: false }, Rest: < 8 }) bot = new Bot(b) { linie = AnLinie() };
            yield return null;
        }
        enabled = false; // Motocross.Update steht, Bild und Kamera bleiben
        IEnumerator Miss(float dauer, System.Action<float, float> fertig)
        {
            for (int i = 0; i < 25; i++) { yield return null; }
            var ft = new FrameTiming[1]; float ab = Time.realtimeSinceStartup, grafik = 0; int n = 0;
            while (Time.realtimeSinceStartup - ab < dauer) { FrameTimingManager.CaptureFrameTimings(); yield return null; n++; if (FrameTimingManager.GetLatestTimings(1, ft) > 0) grafik += (float)ft[0].gpuFrameTime; }
            fertig((Time.realtimeSinceStartup - ab) * 1000 / n, grafik / n);
        }
        IEnumerable<GameObject> Alle(System.Func<GameObject, bool> f) => FindObjectsByType<Transform>(FindObjectsSortMode.None).Select(t => t.gameObject).Where(f);
        System.Action Weg(IEnumerable<GameObject> was) { var l = was.Where(o => o.activeInHierarchy).ToList(); foreach (var o in l) o.SetActive(false); return () => { foreach (var o in l) if (o) o.SetActive(true); }; }
        System.Action Aus(string was) => Weglassen(was);
        System.Action OhneSchatten(IEnumerable<GameObject> was)
        {
            var l = was.SelectMany(o => o.GetComponentsInChildren<Renderer>()).Where(r => r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.On).ToList();
            // Bäume werfen ihren Schatten über eigene, sonst unsichtbare Netze
            var nur = was.SelectMany(o => o.GetComponentsInChildren<Renderer>()).Where(r => r.enabled && r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly).ToList();
            foreach (var r in l) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (var r in nur) r.enabled = false;
            return () => { foreach (var r in l) if (r) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; foreach (var r in nur) if (r) r.enabled = true; };
        }
        bool Heisst(GameObject o, params string[] w) => w.Any(x => o.name.StartsWith(x, System.StringComparison.OrdinalIgnoreCase)) && o.GetComponentInParent<Natur>();
        var licht = FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.shadows != LightShadows.None).ToList();
        var boden = Terrain.activeTerrain;
        var teile = new List<(string name, System.Func<System.Action> weg)>
        {
            ("alle Schatten", () => { foreach (var l in licht) l.shadows = LightShadows.None; return () => { foreach (var l in licht) l.shadows = LightShadows.Soft; }; }),
            ("Schatten der Fahrbahn", () => { var n = FindFirstObjectByType<BodenNetz>(); return n ? OhneSchatten(new[] { n.gameObject }) : null; }),
            ("Schatten der Pflanzen", () => natur ? OhneSchatten(new[] { natur.gameObject }) : null),
            ("Schattenweite 60 m", () => Aus("w60")), ("Schattentakt (ohne ihn, also mehr)", () => Aus("schattentakt")), ("Kleinschatten auch fern (also mehr)", () => Aus("kleinschatten")), ("Schattenkarte 2048", () => Aus("s2048")),
            ("Nebel mit Tiefe", () => Aus("nebel")), ("Umgebungslicht (SSGI)", () => Aus("gi")), ("Spiegelungen (SSR)", () => Aus("spiegel")), ("Kontaktschatten", () => Aus("kontakt")),
            ("Kontaktlicht (SSAO)", () => Aus("ao")), ("Nachbearbeitung (Bloom, Körnung, Rand)", () => Aus("nach")),
            ("alle Pflanzen und Felsen", () => natur ? Weg(new[] { natur.gameObject }) : null),
            ("Fichten und Kiefern", () => Weg(Alle(o => Heisst(o, "fichte", "kiefer")))), ("Farne", () => Weg(Alle(o => Heisst(o, "fern_", "farn")))), ("Baumfüße", () => Weg(Alle(o => Heisst(o, "wurzeln")))),
            ("liegende Stämme und Stümpfe", () => Weg(Alle(o => Heisst(o, "baumst", "totholz", "wurzelst")))), ("Felsen", () => Weg(Alle(o => Heisst(o, "rock_", "fels")))), ("Büsche", () => Weg(Alle(o => Heisst(o, "busch")))),
            ("Reifenstapel", () => Weg(Alle(o => o.name == "Reifenstapel"))), ("Zuschauer", () => Weg(Alle(o => o.name is "Zuschauer" || o.GetComponent("Publikum")))),
            ("Gegner", () => feld == null ? null : Weg(Alle(o => o.GetComponent<Motorrad>() && o != rad.gameObject))), ("eigenes Bike und Fahrer", () => Weg(new[] { rad.gameObject })),
            ("Gras auf dem Gelände", () => { if (!boden) return null; float d = boden.detailObjectDistance; boden.detailObjectDistance = 0; return () => boden.detailObjectDistance = d; }),
            ("ganzes Gelände", () => { if (!boden) return null; boden.enabled = false; return () => boden.enabled = true; }),
            ("Detailstufen früher (LOD-Faktor 1 statt 1,5)", () => { float l = QualitySettings.lodBias; QualitySettings.lodBias = 1; return () => QualitySettings.lodBias = l; }),
            ("Netz-Detailstufen gröber (Schwelle 4 statt 1,5)", () => { float l = QualitySettings.meshLodThreshold; QualitySettings.meshLodThreshold = 4; return () => QualitySettings.meshLodThreshold = l; }),
            ("drei Viertel der Bildpunkte (halbe Breite und Höhe)", () => { if (!rt) return null; var klein = new RenderTexture(rt.width / 2, rt.height / 2, 24, rt.format, RenderTextureReadWrite.sRGB); kamera.targetTexture = klein; return () => { kamera.targetTexture = rt; klein.Release(); }; }),
        };
        if (nurSchatten)
        {
            var nur = teile.Take(3).ToList(); // alle Schatten, Fahrbahn, Pflanzen
            foreach (string w in "k3,k2,s4096,s1024,w60,w90,w120,schattentakt,kleinschatten,k3+w120,k3+w90,k3+w90+s1024".Split(',')) { string name = w; nur.Add((name, () => Aus(name.Replace('+', ',')))); }
            // Das Spiel steht: Die Stücke der Fahrbahn bleiben, wie sie sind
            foreach (float m in new[] { 15f, 30f, 60f }) { float weit = m; nur.Add((Z("Fahrbahn wirft nur bis {0:0} m Schatten", weit), () => { var n = FindFirstObjectByType<BodenNetz>(); return n ? OhneSchatten(n.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled && r.bounds.SqrDistance(kamera.transform.position) > weit * weit).Select(r => r.gameObject)) : null; })); }
            teile = nur;
        }
        float voll = 0, vollGrafik = 0; int jeWieviel = nurSchatten ? 1 : 5; float dauer = nurSchatten ? 2.5f : 1.5f;
        zeilen.Add(Z("== Was ein Teil an der langsamsten Stelle kostet: Spiel steht bei {0:0} m, je Teil einmal weggelassen", b.s));
        var o = new List<(float ms, string text)>();
        foreach (var (name, weg) in teile)
        {
            if (o.Count % jeWieviel == 0) yield return Miss(dauer, (a, g) => { voll = a; vollGrafik = g; }); // zwischendurch neu messen: Die Karte taktet mit der Wärme
            var zurueck = weg();
            if (zurueck == null) continue;
            float ms = 0, grafik = 0;
            yield return Miss(dauer, (a, g) => { ms = a; grafik = g; });
            zurueck();
            for (int i = 0; i < 5; i++) { yield return null; }
            o.Add((voll - ms, Z("{0:0.00} ms von {1:0.0} (Grafikkarte {2:0.00})  {3}", voll - ms, voll, vollGrafik - grafik, name)));
        }
        zeilen.AddRange(o.OrderByDescending(x => x.ms).Select(x => x.text));
    }

    /// „-fotos ordner -punkte“: dazu die festen Kamerapunkte der Hub-Prüfung (Editor/MotocrossFotos.cs), hier alle und nicht nur sechs
    IEnumerator Fotopunkte(RenderTexture rt, string ordner, bool hand)
    {
        NeuFuerBild();
        kam.ego = fahrer.ego = false; // sonst fehlt dem Fahrer der Oberkörper
        foreach (var p in FindObjectsByType<Basis.Hub.FotoPunkt>(FindObjectsSortMode.None).OrderBy(p => p.transform.GetSiblingIndex()))
        {
            for (int i = 0; i < 60; i++) // Texturen, Belichtung und Glättung beruhigen
            {
                Zeichne(1, Fahrwerk.DT);
                kamera.transform.SetPositionAndRotation(p.transform.position, p.transform.rotation);
                kamera.fieldOfView = p.blickwinkel > 1 ? p.blickwinkel : 60;
                yield return null;
            }
            if (!hand) yield return new WaitForEndOfFrame();
            Schreibe(rt, Path.Combine(ordner, "punkt-" + p.titel.ToLowerInvariant().Replace(' ', '-') + ".png"));
        }
    }
}
