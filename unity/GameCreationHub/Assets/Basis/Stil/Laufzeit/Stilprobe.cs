using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Stil
{
    /// Prüflauf für jedes Spiel mit Stilen: „-stilprobe ordner“, dazu ein Schalter, mit dem das Spiel von selbst läuft (-vorfuehren, -probe x.png).
    /// Geht alle Stile reihum durch und zurück zum ersten. Je Stil zwei Bilder, Dauer des Wechsels, Bildrate und ob Flächen übrig geblieben sind
    /// „-stilfolge neon,comic“ nimmt nur diese Stile. Langsame Bilder (über 25 ms) stehen mit Zeitpunkt und Speicherbereinigung im Log
    public class Stilprobe : MonoBehaviour
    {
        const float RUHE = 1.2f, MESSEN = 4;
        static string ordner;
        /// Läuft gerade eine Stilprobe? Dann zeigt Schalter auch den Hinweis auf T
        public static bool Aktiv => ordner != null;

        static string Arg(string name) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Los()
        {
            ordner = Application.isEditor ? null : Arg("-stilprobe");
            if (ordner == null) return;
            Directory.CreateDirectory(ordner);
            var o = new GameObject("Stilprobe");
            DontDestroyOnLoad(o);
            o.AddComponent<Stilprobe>();
        }

        IEnumerator Start()
        {
            Application.runInBackground = true;
            if (!float.TryParse(Arg("-stilwarten"), NumberStyles.Float, CultureInfo.InvariantCulture, out float warten)) warten = 10;
            yield return new WaitForSecondsRealtime(warten);
            if (Environment.GetCommandLineArgs().Contains("-stilpause")) // Esc drücken und die Pause in allen Stilen zeigen
            {
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                var tastatur = InputSystem.AddDevice<Keyboard>();
                InputSystem.QueueStateEvent(tastatur, new KeyboardState(Key.Escape));
                yield return null; yield return null;
                InputSystem.QueueStateEvent(tastatur, new KeyboardState());
                yield return new WaitForSecondsRealtime(1);
            }
            var zeilen = new List<string>();
            var folge = Arg("-stilfolge") is { Length: > 0 } nur ? nur.Split(',').ToList() : Schalter.Da ? Schalter.Da.stile.Select(s => s.id).ToList() : new List<string>();
            if (folge.Count == 0) zeilen.Add("PROBE FEHLER kein Schalter in der Szene");
            else if (Arg("-stilfolge") == null) folge.Add(folge[0]);
            for (int n = 0; n < folge.Count; n++)
            {
                string id = folge[n], bild = Path.Combine(ordner, n == 0 || id != folge[0] ? id : "zurueck");
                Schalter.Setze(id);
                float ruck = 0;
                for (float bis = Time.realtimeSinceStartup + RUHE; Time.realtimeSinceStartup < bis;) { yield return Frei(); ruck = Mathf.Max(ruck, Time.unscaledDeltaTime); }
                ScreenCapture.CaptureScreenshot(bild + "-1.png");
                for (int i = 0; i < 20; i++) yield return Frei(); // das Speichern des Bildes nicht mitmessen
                var dt = new List<float>();
                int muell = GC.CollectionCount(0);
                for (float bis = Time.realtimeSinceStartup + MESSEN; Time.realtimeSinceStartup < bis;) 
                {
                    yield return Frei();
                    dt.Add(Time.unscaledDeltaTime * 1000);
                    if (dt[^1] > 25) Debug.Log($"LANGSAM {id} bei {Time.timeSinceLevelLoad:0.00} s: {dt[^1]:0} ms{(GC.CollectionCount(0) != muell ? ", Speicherbereinigung" : "")}");
                    muell = GC.CollectionCount(0);
                }
                ScreenCapture.CaptureScreenshot(bild + "-2.png");
                for (int i = 0; i < 20; i++) yield return Frei();
                string rest = Schalter.Reste(out int zahl);
                float mittel = dt.Average();
                dt.Sort();
                zeilen.Add(string.Format(CultureInfo.InvariantCulture, "PROBE {0} Stil {1}: {2:0.0} Bilder/s, langsamstes 1 % {3:0.0}, längstes Bild beim Wechsel {4:0} ms, falsche Flächen {5} {6}",
                    Schalter.Aktuell == id && zahl == 0 ? "ok" : "FEHLER", id, 1000 / mittel, 1000 / dt[(int)(dt.Count * .99f)], ruck * 1000, zahl, rest));
                Debug.Log(zeilen[^1]);
            }
            File.WriteAllLines(Path.Combine(ordner, "stile.txt"), zeilen);
            Application.Quit();
        }
        /// Ein Bild weiter, ohne Bremse. Spiele stellen die Bildrate beim Laden selbst ein
        static object Frei()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            return null;
        }
    }
}
