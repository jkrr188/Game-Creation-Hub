using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
#if HUB_HDRP
using UnityEngine.Rendering.HighDefinition;
#endif

namespace Basis.Hub
{
    /// <summary>
    /// Der Hub startet das fertig gebaute Spiel mit "-hubPruefung &lt;ordner&gt;" und lässt es sich selbst prüfen:
    /// Bilder, Bildrate, Fehlermeldungen. Am Ende steht alles in spiel-bericht.json und das Spiel beendet sich.
    /// Ohne das Startargument passiert hier nichts.
    /// </summary>
    public sealed class HubPruefung : MonoBehaviour
    {
        const int MaxFehler = 20;
        const int MaxFotos = 8;
        const int MaxBreite = 1600;
        const int JpgGuete = 88;
        const int KleinBreite = 96, KleinHoehe = 54;
        const float StartBildSek = 2f;
        const float MessungAbSek = 3f;
        const int FotoBilder = 40;
        const float FotoSek = 1.2f;
        /// <summary>So lange darf der Hauptfaden stehen (erstes Bild: Shader laden).</summary>
        const double HaengtNachSek = 75;
        /// <summary>Zeit zusätzlich zur Prüfdauer, dann wird abgebrochen.</summary>
        const double ReserveSek = 120;

        /// <summary>Läuft gerade eine Prüfung? Schon in Awake richtig. Menüs dann überspringen, Autopilot an.</summary>
        public static bool Aktiv { get; private set; }

        /// <summary>Szene, die diese Prüfung zeigen soll (Kennung aus spiel.json "szenen"), oder null: Das Spiel sucht selbst eine aus.</summary>
        public static string Szene => Aktiv ? HubDatei.Argument("-hubSzene") : null;

        /// <summary>
        /// Startsignal für den Autopiloten, nach dem ersten Bild (etwa 2 s nach dem Laden).
        /// Wer sich erst danach anmeldet, prüft zusätzlich <see cref="Begonnen"/>.
        /// </summary>
        public static event Action Beginn;

        /// <summary>Beginn wurde schon gemeldet.</summary>
        public static bool Begonnen { get; private set; }

        [Serializable] class Bild { public string name; public string datei; }
        [Serializable] class Pixel { public string name; public float sd; public float dunkel; public float weiss; public int farben; }

        [Serializable]
        class Bericht
        {
            public bool ok;
            public string szene = "";
            public float ladeSek;
            public float fps;
            public float p95ms;
            public List<string> fehler = new List<string>();
            public int warnungen;
            public List<Bild> bilder = new List<Bild>();
            public List<Pixel> pixel = new List<Pixel>();
        }

        static readonly object Sperre = new object();
        static readonly System.Diagnostics.Stopwatch Uhr = new System.Diagnostics.Stopwatch();
        static Bericht bericht;
        static HashSet<string> gesehen;
        static string ordner;
        static float dauer = 12f;
        static bool kaputt;
        static int geschrieben;
        static long letztesBildMs;

        readonly List<float> zeiten = new List<float>(20000);
        bool messen;
        int auslassen;

        // ---------- Start ----------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Vorbereiten()
        {
            Aktiv = false;
            Begonnen = false;
            Beginn = null;
            if (Application.isEditor) return;
            string ziel = HubDatei.Argument("-hubPruefung");
            if (string.IsNullOrEmpty(ziel)) return;

            Aktiv = true;
            ordner = Path.GetFullPath(ziel);
            if (float.TryParse(HubDatei.Argument("-hubDauer"), NumberStyles.Float, CultureInfo.InvariantCulture, out float d))
                dauer = Mathf.Clamp(d, 5f, 600f);
            bericht = new Bericht();
            gesehen = new HashSet<string>();
            kaputt = false;
            geschrieben = 0;
            Uhr.Restart();
            Application.logMessageReceived += Meldung;
            Application.runInBackground = true;
            Debug.developerConsoleEnabled = false;
            new Thread(Wachhund) { IsBackground = true, Name = "Hub Wachhund" }.Start();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Anlegen()
        {
            if (!Aktiv) return;
            var go = new GameObject("Hub Pruefung") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            go.AddComponent<HubPruefung>();
        }

        static void Meldung(string text, string spur, LogType art)
        {
            if (art == LogType.Log) return;
            lock (Sperre)
            {
                if (art == LogType.Warning) { bericht.warnungen++; return; }
                if (art == LogType.Exception) kaputt = true;
                string zeile = "";
                if (!string.IsNullOrEmpty(spur))
                    zeile = spur.Split('\n').Select(s => s.Trim()).FirstOrDefault(s => s.Length > 0) ?? "";
                Merke(zeile.Length > 0 ? text.Trim() + " · " + zeile : text.Trim());
            }
        }

        static void Merke(string fehler)
        {
            if (bericht.fehler.Count >= MaxFehler || !gesehen.Add(fehler)) return;
            bericht.fehler.Add(fehler);
        }

        // ---------- Ablauf ----------

        void Start()
        {
            StartCoroutine(Ablauf());
        }

        void Update()
        {
            Interlocked.Exchange(ref letztesBildMs, Uhr.ElapsedMilliseconds);
            if (!messen) return;
            if (auslassen > 0) { auslassen--; return; }
            zeiten.Add(Time.unscaledDeltaTime);
        }

        void LateUpdate()
        {
            // Spiele stellen das gern selbst um; für die Messung zählt die ungebremste Bildrate.
            if (QualitySettings.vSyncCount != 0) QualitySettings.vSyncCount = 0;
            if (Application.targetFrameRate != -1) Application.targetFrameRate = -1;
            // Die Prüfung läuft neben der Arbeit: Maus nie festhalten, kein Ton.
            if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
            if (!Cursor.visible) Cursor.visible = true;
            AudioListener.volume = 0f;
        }

        IEnumerator Ablauf()
        {
            yield return Sicher("Spiel", Spielen());
            messen = false;
            yield return Sicher("Fotos", Fotos());
            Fertig();
            Application.Quit(0);
        }

        /// <summary>Führt einen Schritt aus; wirft er, steht das im Bericht und es geht weiter.</summary>
        static IEnumerator Sicher(string name, IEnumerator schritt)
        {
            // Unter-Abläufe hier selbst abarbeiten, sonst fängt niemand ihre Fehler.
            var stapel = new Stack<IEnumerator>();
            stapel.Push(schritt);
            while (stapel.Count > 0)
            {
                object jetzt;
                try
                {
                    if (!stapel.Peek().MoveNext()) { stapel.Pop(); continue; }
                    jetzt = stapel.Peek().Current;
                }
                catch (Exception e)
                {
                    lock (Sperre) { kaputt = true; Merke("Prüfung, Schritt " + name + ": " + e.GetType().Name + ": " + e.Message); }
                    // Angefangene Schritte aufräumen (finally).
                    foreach (IEnumerator offen in stapel) (offen as IDisposable)?.Dispose();
                    yield break;
                }
                if (jetzt is IEnumerator unter) { stapel.Push(unter); continue; }
                yield return jetzt;
            }
        }

        IEnumerator Spielen()
        {
            Directory.CreateDirectory(ordner);
            lock (Sperre)
            {
                bericht.ladeSek = Runde(Time.realtimeSinceStartup, 2);
                bericht.szene = SceneManager.GetActiveScene().name;
            }
            while (!SplashScreen.isFinished && Time.realtimeSinceStartup < 20f) yield return null;
            for (int i = 0; i < 5; i++) yield return null;

            float t0 = Time.realtimeSinceStartup;
            yield return Bis(t0 + StartBildSek);
            yield return Knipse("start");

            Begonnen = true;
            if (Beginn != null)
                foreach (Delegate d in Beginn.GetInvocationList())
                {
                    try { ((Action)d)(); }
                    catch (Exception e) { Debug.LogException(e); }
                }

            yield return Bis(t0 + MessungAbSek);
            messen = true;
            yield return Bis(t0 + dauer * 0.5f);
            yield return Knipse("spiel");
            yield return Bis(t0 + dauer - 0.4f);
            yield return Knipse("mitte");
        }

        static IEnumerator Bis(float zeit)
        {
            while (Time.realtimeSinceStartup < zeit) yield return null;
        }

        IEnumerator Fotos()
        {
            FotoPunkt[] punkte = FindObjectsByType<FotoPunkt>(FindObjectsSortMode.None)
                .OrderBy(p => p.transform.GetSiblingIndex())
                .ThenBy(p => p.titel, StringComparer.Ordinal)
                .Take(MaxFotos).ToArray();
            if (punkte.Length == 0) yield break;

            Camera vorlage = Camera.main;
            if (vorlage == null) vorlage = Camera.allCameras.FirstOrDefault(c => c.targetTexture == null);
            if (vorlage == null) throw new InvalidOperationException("keine Kamera in der Szene");

            // Anzeigen des Spiels ausblenden, damit man die Szene sieht.
            foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.isRootCanvas && c.renderMode != RenderMode.WorldSpace) c.enabled = false;

            var namen = new HashSet<string>();
            foreach (FotoPunkt p in punkte)
            {
                if (p == null) continue;
                string name = "foto-" + DateiName(p.titel);
                string einmalig = name;
                for (int n = 2; !namen.Add(einmalig); n++) einmalig = name + "-" + n;

                // Für jeden Punkt eine frische Kamera: kein Nachziehen von Belichtung und Kantenglättung.
                // Die Spielkamera bleibt an (Spiele greifen auf Camera.main zu), die Foto-Kamera liegt darüber.
                Camera kamera = Kopie(vorlage, p);
                try
                {
                    float ende = Time.realtimeSinceStartup + FotoSek;
                    float schluss = ende + 6f;
                    for (int i = 0; (i < FotoBilder || Time.realtimeSinceStartup < ende) && Time.realtimeSinceStartup < schluss; i++)
                        yield return null;
                    yield return Knipse(einmalig);
                }
                finally
                {
                    if (kamera != null) Destroy(kamera.gameObject);
                }
            }
        }

        static Camera Kopie(Camera vorlage, FotoPunkt punkt)
        {
            var go = new GameObject("Hub Foto");
            var kamera = go.AddComponent<Camera>();
            kamera.CopyFrom(vorlage);
#if HUB_HDRP
            var hd = go.AddComponent<HDAdditionalCameraData>();
            if (vorlage.TryGetComponent(out HDAdditionalCameraData alt)) alt.CopyTo(hd);
            hd.volumeAnchorOverride = null;
#endif
            kamera.targetTexture = null;
            kamera.rect = new Rect(0f, 0f, 1f, 1f);
            kamera.depth = vorlage.depth + 50f;
            if (punkt.blickwinkel > 1f) kamera.fieldOfView = punkt.blickwinkel;
            // Hängt der Punkt an etwas, das fährt, fährt die Kamera mit
            go.transform.SetPositionAndRotation(punkt.transform.position, punkt.transform.rotation);
            go.transform.SetParent(punkt.transform, true);
            return kamera;
        }

        // ---------- Bilder ----------

        IEnumerator Knipse(string name)
        {
            yield return new WaitForEndOfFrame();
            Texture2D bild = ScreenCapture.CaptureScreenshotAsTexture();
            if (bild == null) throw new InvalidOperationException("kein Bildschirmfoto möglich");
            try
            {
                // Rohe Farbwerte selbst verkleinern: kein Umweg über die Grafikkarte, keine Farbraum-Fehler.
                Color32[] voll = bild.GetPixels32();
                int b = bild.width, h = bild.height;
                int zb = Mathf.Min(b, MaxBreite), zh = Mathf.Max(1, Mathf.RoundToInt(h * (zb / (float)b)));
                Color32[] klein = zb == b ? voll : Verkleinere(voll, b, h, zb, zh);

                var aus = new Texture2D(zb, zh, TextureFormat.RGB24, false);
                aus.SetPixels32(klein);
                aus.Apply(false);
                byte[] jpg = aus.EncodeToJPG(JpgGuete);
                Destroy(aus);

                string datei = name + ".jpg";
                File.WriteAllBytes(Path.Combine(ordner, datei), jpg);
                Pixel werte = Auswerten(name, Verkleinere(voll, b, h, KleinBreite, KleinHoehe));
                lock (Sperre)
                {
                    bericht.bilder.Add(new Bild { name = name, datei = datei });
                    bericht.pixel.Add(werte);
                }
            }
            finally
            {
                Destroy(bild);
                auslassen = 3;
            }
        }

        internal static Color32[] Verkleinere(Color32[] q, int b, int h, int zb, int zh)
        {
            var z = new Color32[zb * zh];
            for (int y = 0; y < zh; y++)
            {
                int y0 = (int)((long)y * h / zh), y1 = Mathf.Max(y0 + 1, (int)((long)(y + 1) * h / zh));
                for (int x = 0; x < zb; x++)
                {
                    int x0 = (int)((long)x * b / zb), x1 = Mathf.Max(x0 + 1, (int)((long)(x + 1) * b / zb));
                    int r = 0, g = 0, bl = 0, n = 0;
                    for (int j = y0; j < y1 && j < h; j++)
                        for (int i = x0; i < x1 && i < b; i++)
                        {
                            Color32 c = q[j * b + i];
                            r += c.r; g += c.g; bl += c.b; n++;
                        }
                    if (n == 0) n = 1;
                    z[y * zb + x] = new Color32((byte)(r / n), (byte)(g / n), (byte)(bl / n), 255);
                }
            }
            return z;
        }

        static Pixel Auswerten(string name, Color32[] p)
        {
            double summe = 0, quadrate = 0;
            int dunkel = 0, weiss = 0;
            var farben = new HashSet<int>();
            foreach (Color32 c in p)
            {
                double l = 0.2126 * c.r + 0.7152 * c.g + 0.0722 * c.b;
                summe += l;
                quadrate += l * l;
                if (l < 12) dunkel++;
                if (l > 245) weiss++;
                farben.Add((c.r >> 4) << 8 | (c.g >> 4) << 4 | c.b >> 4);
            }
            double mittel = summe / p.Length;
            return new Pixel
            {
                name = name,
                sd = Runde((float)Math.Sqrt(Math.Max(0, quadrate / p.Length - mittel * mittel)), 2),
                dunkel = Runde(dunkel / (float)p.Length, 4),
                weiss = Runde(weiss / (float)p.Length, 4),
                farben = farben.Count,
            };
        }

        public static string DateiName(string titel)
        {
            var b = new StringBuilder();
            foreach (char c in (titel ?? "").ToLowerInvariant())
            {
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_') b.Append(c);
                else if (c == 'ä') b.Append("ae");
                else if (c == 'ö') b.Append("oe");
                else if (c == 'ü') b.Append("ue");
                else if (c == 'ß') b.Append("ss");
                else if (b.Length > 0 && b[b.Length - 1] != '-') b.Append('-');
            }
            string s = b.ToString().Trim('-');
            if (s.Length > 40) s = s.Substring(0, 40).Trim('-');
            return s.Length > 0 ? s : "ansicht";
        }

        // ---------- Bericht ----------

        void Fertig()
        {
            float fps = 0f, p95 = 0f;
            if (zeiten.Count > 0)
            {
                fps = zeiten.Count / Mathf.Max(1e-6f, zeiten.Sum());
                zeiten.Sort();
                p95 = zeiten[Mathf.Clamp(Mathf.CeilToInt(zeiten.Count * 0.95f) - 1, 0, zeiten.Count - 1)] * 1000f;
            }
            lock (Sperre)
            {
                bericht.fps = Runde(fps, 1);
                bericht.p95ms = Runde(p95, 2);
            }
            Schreibe(null);
        }

        static void Schreibe(string abbruch)
        {
            if (Interlocked.Exchange(ref geschrieben, 1) == 1) return;
            string json;
            lock (Sperre)
            {
                if (abbruch != null) { kaputt = true; bericht.fehler.Insert(0, abbruch); }
                bericht.ok = !kaputt;
                json = JsonUtility.ToJson(bericht, true);
            }
            try { HubDatei.SchreibeAtomar(Path.Combine(ordner, "spiel-bericht.json"), json); }
            catch (Exception e) { Console.Error.WriteLine("Hub-Bericht nicht geschrieben: " + e.Message); }
        }

        static float Runde(float w, int stellen)
        {
            return float.IsNaN(w) || float.IsInfinity(w) ? 0f : (float)Math.Round(w, stellen);
        }

        /// <summary>Eigener Faden: greift auch, wenn das Spiel in einer Endlosschleife steckt oder sich nicht beendet.</summary>
        static void Wachhund()
        {
            double nachBericht = -1;
            while (true)
            {
                Thread.Sleep(500);
                double jetzt = Uhr.Elapsed.TotalSeconds;
                if (Volatile.Read(ref geschrieben) == 1)
                {
                    if (nachBericht < 0) nachBericht = jetzt;
                    if (jetzt - nachBericht > 6) System.Diagnostics.Process.GetCurrentProcess().Kill();
                    continue;
                }
                double stille = jetzt - Interlocked.Read(ref letztesBildMs) / 1000.0;
                if (stille > HaengtNachSek)
                    Schreibe("Das Spiel hängt: seit " + (int)stille + " Sekunden kein neues Bild.");
                else if (jetzt > dauer + ReserveSek)
                    Schreibe("Die Prüfung hat zu lange gedauert und wurde abgebrochen.");
            }
        }
    }
}
