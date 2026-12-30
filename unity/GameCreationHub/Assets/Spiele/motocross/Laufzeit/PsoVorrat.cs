using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.SceneManagement;

/// Gegen Hänger, wenn etwas zum ersten Mal ins Bild kommt: Die Grafikkarte übersetzt dann erst seinen fertigen Zustand (PSO).
/// Einmal je Strecke aufnehmen, danach wird die Liste beim Laden im Hintergrund vorbereitet.
///   Aufnehmen (nur Programm mit Profil): motocross -event gipfel -messen m.txt -psospur <ordner>  → <ordner>/<Szene>.graphicsstate
///   Benutzen: die Datei nach Assets/Spiele/motocross/Resources/Pso/ legen und neu bauen. Fehlt sie, passiert nichts
public static class PsoVorrat
{
    /// So viele Zustände je Bild, damit das Laden nicht selbst ruckelt
    const int JE_BILD = 24;
    static GraphicsStateCollection spur;
    static string ordner;

    class Laeufer : MonoBehaviour { }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Beginne()
    {
        if (Application.isEditor || !UnityEngine.Object.FindAnyObjectByType<Motocross>()) return;
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, "-psospur");
        if (i >= 0 && i + 1 < a.Length)
        {
            ordner = a[i + 1];
            spur = new GraphicsStateCollection();
            if (!spur.BeginTrace()) Debug.LogWarning("PSO Aufnehmen geht nur im Programm mit Profil (MotocrossBau.Programm -mitprofil)");
            Application.quitting += Sichere;
            return;
        }
        var o = new GameObject("Vorrat");
        UnityEngine.Object.DontDestroyOnLoad(o);
        var laeufer = o.AddComponent<Laeufer>();
        void Neu(string szene) => laeufer.StartCoroutine(Waerme(szene));
        SceneManager.sceneLoaded += (s, _) => Neu(s.name);
        Neu(SceneManager.GetActiveScene().name);
    }
    static IEnumerator Waerme(string szene)
    {
        var liste = Resources.Load<GraphicsStateCollection>("Pso/" + szene);
        if (!liste || liste.graphicsDeviceType != SystemInfo.graphicsDeviceType) yield break;
        float seit = Time.realtimeSinceStartup;
        int zahl = liste.totalGraphicsStateCount;
        while (!liste.isWarmedUp && Time.realtimeSinceStartup - seit < 60)
        {
            var arbeit = liste.WarmUpProgressively(JE_BILD);
            yield return null;
            while (!arbeit.IsCompleted) yield return null;
            arbeit.Complete();
        }
        Debug.Log($"PSO {szene}: {liste.completedWarmupCount} von {zahl} Zuständen vorbereitet in {Time.realtimeSinceStartup - seit:0.0} s");
    }
    static void Sichere()
    {
        if (spur == null || !spur.isTracing) return;
        spur.EndTrace();
        Directory.CreateDirectory(ordner);
        string datei = Path.Combine(ordner, SceneManager.GetActiveScene().name + ".graphicsstate");
        Debug.Log($"PSO Spur mit {spur.totalGraphicsStateCount} Zuständen: {(spur.SaveToFile(datei) ? datei : "ließ sich nicht schreiben")}");
    }
}
