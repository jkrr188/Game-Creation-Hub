using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Stil
{
    /// Prüflauf für jedes Spiel mit Stilen: „-stilprobe ordner“, dazu ein Schalter, mit dem das Spiel von selbst läuft (-vorfuehren, -probe x.png).
    /// Geht alle Stile reihum durch und zurück zum ersten. Je Stil zwei Bilder, Dauer des Wechsels, Bildrate und ob Flächen übrig geblieben sind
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
            var zeilen = new List<string>();
            var folge = Schalter.Da ? Schalter.Da.stile.Select(s => s.id).ToList() : new List<string>();
            if (folge.Count == 0) zeilen.Add("PROBE FEHLER kein Schalter in der Szene");
            else folge.Add(folge[0]);
            for (int n = 0; n < folge.Count; n++)
            {
                string id = folge[n], bild = Path.Combine(ordner, n < folge.Count - 1 ? id : "zurueck");
                Schalter.Setze(id);
                float ruck = 0;
                for (float bis = Time.realtimeSinceStartup + RUHE; Time.realtimeSinceStartup < bis;) { yield return Frei(); ruck = Mathf.Max(ruck, Time.unscaledDeltaTime); }
                ScreenCapture.CaptureScreenshot(bild + "-1.png");
                for (int i = 0; i < 20; i++) yield return Frei(); // das Speichern des Bildes nicht mitmessen
                var dt = new List<float>();
                for (float bis = Time.realtimeSinceStartup + MESSEN; Time.realtimeSinceStartup < bis;) { yield return Frei(); dt.Add(Time.unscaledDeltaTime * 1000); }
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
