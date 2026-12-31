using System.Globalization;
using System.IO;
using UnityEngine;
using Basis.Hub;

/// Läuft nur im Prüflauf des Hubs: trennt die Bildzeit in Prozessor und Grafikkarte und schreibt beides neben den Bericht (bildzeit.txt).
/// So sieht man, welche Seite bremst, wenn die Bildrate zu niedrig ist
public class Bildzeit : MonoBehaviour
{
    const float AB = 4, BIS = 11;
    readonly FrameTiming[] ft = new FrameTiming[1];
    double haupt, zeichner, grafik, bild;
    int zahl;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Anlegen()
    {
        if (!HubPruefung.Aktiv || !FindAnyObjectByType<Motocross>()) return;
        var o = new GameObject("Bildzeit"); // bleibt beim Wechsel von der ersten Szene in den Park bestehen
        DontDestroyOnLoad(o);
        o.AddComponent<Bildzeit>();
    }
    void Update()
    {
        FrameTimingManager.CaptureFrameTimings();
        float t = Time.timeSinceLevelLoad;
        if (t < AB || FrameTimingManager.GetLatestTimings(1, ft) == 0) return;
        if (t < BIS)
        {
            haupt += ft[0].cpuMainThreadFrameTime;
            zeichner += ft[0].cpuRenderThreadFrameTime;
            grafik += ft[0].gpuFrameTime;
            bild += ft[0].cpuFrameTime;
            zahl++;
            return;
        }
        enabled = false;
        string ordner = "";
        var a = System.Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < a.Length; i++) if (a[i] == "-hubPruefung") ordner = a[i + 1];
        if (zahl == 0 || ordner == "") return;
        string z = string.Format(CultureInfo.InvariantCulture, "Bild {0:0.0} ms, Spiel {1:0.0} ms, Zeichner {2:0.0} ms, Grafikkarte {3:0.0} ms ({4} Bilder, {5}×{6})", bild / zahl, haupt / zahl, zeichner / zahl, grafik / zahl, zahl, Screen.width, Screen.height);
        try { File.WriteAllText(Path.Combine(ordner, "bildzeit.txt"), z); } catch (IOException e) { Debug.Log("BILDZEIT " + e.Message); }
    }
}
