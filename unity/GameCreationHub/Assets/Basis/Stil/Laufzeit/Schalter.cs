using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.HighDefinition;

namespace Stil
{
    /// Schaltet im laufenden Spiel zwischen den Stilen um (Taste T). Einrichten mit StilBau.Baue(…) beim Szenenbau.
    ///   realistisch  kein Eingriff: keine Custom Passes, keine getauschten Materialien, Kamera wie gebaut
    ///   retro        PS1: grobe Bildpunkte, 15 Bit Farbe, wackelnde Ecken, schiefe Bilder, kurze Sicht, einfaches Licht
    ///   comic, neon  nur eine Rechnung über das fertige Bild
    public class Schalter : MonoBehaviour
    {
        public const string REALISTISCH = "realistisch", RETRO = "retro", COMIC = "comic", NEON = "neon";

        [Serializable] public struct Eintrag { public string id, name; }

        public Camera kamera;
        /// Name des Spiels, darunter merkt sich der Rechner die Wahl
        public string spiel = "spiel";
        public Eintrag[] stile = { new() { id = REALISTISCH, name = "Realistisch" } };
        /// Von StilBau angelegt und gespeichert, damit die Shader im fertigen Programm sind
        public Material retro, gelaende, bild;
        public Font schrift;

        [Header("Retro")]
        /// 270 = grob wie 1997 · 360 = Vorgabe, Gegner auf 50 m noch gut zu erkennen
        public int zeilen = 360;
        [Range(0, 1)] public float wackelStaerke = 1;
        /// Ab hier wackeln Ecken, ab hier ganz, ab hier ruhiger, ab hier still (Meter). Shooter: Waffe und Nahbereich bleiben ruhig
        public Vector4 wackeln = new(2.5f, 9, 14, 40);
        [Range(0, 1)] public float verzerrung = .7f;
        /// Anfang und Ende des Dunsts (Meter), Stärke, Helligkeit
        public Vector4 dunst = new(48, 135, 1, 1);
        /// Sättigung, Kontrast, Randabdunklung, Dithering
        public Vector4 ton = new(1.06f, 1.06f, .12f, 1);
        /// Neon im Freien: Laub beruhigen, Leuchtfarben behalten, Himmel dämpfen, hohes Gras nah vor der Kamera beruhigen (je 0…1). 0 = Stadt bei Nacht
        public Vector4 neon;
        public bool tasteT = true;
        /// Hinweis auf die Taste T auch in Menüs zeigen. Aus bei Spielen, in denen die Maus immer zu sehen ist oder unten rechts schon etwas steht
        public bool hinweisImMenue = true;
        /// Aus bei Spielen, die Taste und Stil selbst anzeigen: Dann erscheint der Hinweis gar nicht
        public bool hinweisZeigen = true;
        /// Alle paar Sekunden nachsehen, ob neue Flächen ohne Retro-Stoff da sind. Aus bei Szenen mit Zehntausenden Dingen: Dann meldet das Spiel sie selbst (Melde)
        public bool nachschauen = true;
        /// Ab so vielen Flächen wird hinter einem kurzen schwarzen Bild umgeräumt, Stück für Stück. Darunter geht es in einem Bild
        const int GROSS = 3000;
        /// Millisekunden je Bild: hinter dem Vorhang und beim Nachsehen im laufenden Spiel. Der GPU-Zeichner braucht für dieselben Flächen noch einmal etwa so lange
        const double STUECK = 10, NEBENBEI = .5;
        /// Einmal unsichtbar beim Laden zeichnen, damit der erste Druck auf T nicht ruckelt (nur im fertigen Programm)
        public bool vorwaermen = true;

        /// Kennung des laufenden Stils, auch ohne Schalter in der Szene gültig
        public static string Aktuell { get; private set; } = REALISTISCH;
        public static Schalter Da { get; private set; }
        public static event Action<string> Gewechselt;
        public static bool IstRetro => Aktuell == RETRO;
        static readonly Func<Renderer, bool> VORGABE = VorgabeFigur;
        /// Welche Flächen als Figur gelten (setzen sich vom Hintergrund ab). Spiele können das ersetzen
        public static Func<Renderer, bool> IstFigur = VORGABE;

        static readonly int RASTER = Shader.PropertyToID("_StilRaster"), WACKELN = Shader.PropertyToID("_StilWackeln"), FLAECHE = Shader.PropertyToID("_StilFlaeche");
        // Was Retro an der Kamera abschaltet. Ohne Bewegungsvektoren, weil die PS1-Flächen keinen Durchgang dafür haben
        static readonly FrameSettingsField[] AUS =
        {
            FrameSettingsField.SSR, FrameSettingsField.TransparentSSR, FrameSettingsField.SSGI, FrameSettingsField.SSAO, FrameSettingsField.ContactShadows, FrameSettingsField.Volumetrics,
            FrameSettingsField.MotionVectors, FrameSettingsField.ObjectMotionVectors, FrameSettingsField.TransparentsWriteMotionVector, FrameSettingsField.MotionBlur, FrameSettingsField.DepthOfField,
            FrameSettingsField.Bloom, FrameSettingsField.LensFlareScreenSpace, FrameSettingsField.ChromaticAberration, FrameSettingsField.LensDistortion, FrameSettingsField.Vignette, FrameSettingsField.FilmGrain,
        };

        StoffTausch tausch;
        CustomPassVolume bildVolumen, dunstVolumen;
        BildPass bildPass;
        DunstPass dunstPass;
        HDAdditionalCameraData kameraDaten;
        bool kameraGemerkt, altEigen;
        FrameSettings altWerte;
        FrameSettingsOverrideMask altMaske;
        HDAdditionalCameraData.AntialiasingMode altGlatt;
        Coroutine nachsehen;
        Vorhang vorhang;
        // Laufender Wechsel: alle Flächen, wie weit er ist, welche davon Figuren sind. liste null = nichts zu tun
        Renderer[] liste;
        int stelle;
        Func<Renderer, bool> figurFrage;
        readonly System.Diagnostics.Stopwatch takt = new();
        int altHoehe, altBreite;
        Hinweis hinweis;
        float zeigeBis;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Leeren() { Aktuell = REALISTISCH; Da = null; Gewechselt = null; IstFigur = VORGABE; }

        static bool VorgabeFigur(Renderer r) => r.GetComponentInParent<Kampf.Koerper>(true);

        string Schluessel => "stil." + spiel;
        public bool Erlaubt(string id) => Array.Exists(stile, s => s.id == id);
        public static string Name(string id)
        {
            if (Da) foreach (var s in Da.stile) if (s.id == id) return s.name;
            return id;
        }

        void Awake()
        {
            Da = this; Aktuell = REALISTISCH;
            if (!kamera) kamera = GetComponent<Camera>();
            if (!kamera) kamera = Camera.main;
        }

        IEnumerator Start()
        {
            // Bilder, Messungen und Prüfläufe sehen immer den gebauten Zustand. Mit „-stil retro“ geht auch dort ein anderer
            var worte = Environment.GetCommandLineArgs();
            int wo = Array.IndexOf(worte, "-stil");
            bool pruefung = Application.isBatchMode || Fotograf.Aktiv || Array.Exists(worte, w => w is "-fotos" or "-messen" or "-menue" or "-vergleich" or "-probe" or "-fahrtest" or "-hubPruefung");
            string wahl = wo >= 0 && wo + 1 < worte.Length ? worte[wo + 1] : pruefung ? REALISTISCH : PlayerPrefs.GetString(Schluessel, stile.Length > 0 ? stile[0].id : REALISTISCH);
            if (!Erlaubt(wahl)) wahl = REALISTISCH;
            if (vorwaermen && !pruefung && !Application.isEditor && wahl != RETRO && Erlaubt(RETRO))
            {
                var decke = gameObject.AddComponent<Vorhang>();
                yield return null;
                Wechsle(RETRO, false);
                yield return null; yield return null;
                Wechsle(REALISTISCH, false);
                yield return null;
                Destroy(decke);
            }
            Wechsle(wahl, false);
            if (pruefung && !Stilprobe.Aktiv || !tasteT || !hinweisZeigen || stile.Length < 2) yield break;
            hinweis = gameObject.AddComponent<Hinweis>();
            zeigeBis = Time.unscaledTime + 9;
        }

        void Update()
        {
            if (liste == null && tasteT && stile.Length > 1 && Keyboard.current != null && Keyboard.current.tKey.wasPressedThisFrame)
            {
                Weiter();
                zeigeBis = Mathf.Max(zeigeBis, Time.unscaledTime + 3);
            }
            // In Menüs und Pausen ist die Maus zu sehen: Dort steht der Hinweis immer
            if (hinweis) hinweis.enabled = (hinweis.unten = hinweisImMenue && Cursor.visible) || Time.unscaledTime < zeigeBis;
            if (Aktuell == RETRO && kamera && (kamera.pixelHeight != altHoehe || kamera.pixelWidth != altBreite)) Raster();
        }

        /// Nächster erlaubter Stil
        public static void Weiter()
        {
            if (!Da || Da.stile.Length == 0) return;
            int i = Array.FindIndex(Da.stile, s => s.id == Aktuell);
            Setze(Da.stile[(i + 1) % Da.stile.Length].id);
        }

        public static void Setze(string id)
        {
            if (!Da) return;
            if (!Da.Erlaubt(id)) { Debug.LogWarning("STIL nicht erlaubt in dieser Szene: " + id); return; }
            Da.Wechsle(id, true);
        }

        void Wechsle(string id, bool merken)
        {
            if (merken) { PlayerPrefs.SetString(Schluessel, id); PlayerPrefs.Save(); }
            if (id == Aktuell) return;
            if (liste != null) Stueck(double.PositiveInfinity); // den laufenden Wechsel erst zu Ende bringen
            var uhr = System.Diagnostics.Stopwatch.StartNew();
            bool flaechen = Aktuell == RETRO || id == RETRO;
            Aktuell = id;
            Kamera(id);
            Durchgaenge(id);
            if (flaechen) Raeume(merken);
            Debug.Log($"STIL {id} in {uhr.Elapsed.TotalMilliseconds:0} ms, {tausch?.Zahl ?? 0} Retro-Materialien{(liste != null ? $", {liste.Length} Flächen folgen hinter dem Vorhang" : "")}");
            Gewechselt?.Invoke(id);
        }

        // ---------- Flächen ----------
        /// Alle Flächen auf den Stil Aktuell bringen. Kleine Szenen sofort, große hinter dem Vorhang: Halb umgeräumte Bilder sieht man nie
        void Raeume(bool vorhangErlaubt)
        {
            if (nachsehen != null) StopCoroutine(nachsehen);
            nachsehen = null;
            if (Aktuell == RETRO)
            {
                if (tausch == null) tausch = new StoffTausch(retro, gelaende); else tausch.Auffrischen();
                Raster();
                tausch.GelaendeHin();
                figurFrage = Figuren();
            }
            else tausch.GelaendeZurueck();
            liste = FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            stelle = 0;
            if (!vorhangErlaubt || liste.Length < GROSS || Application.isBatchMode || Fotograf.Aktiv) { Stueck(double.PositiveInfinity); return; }
            if (!vorhang || vorhang.Weg) vorhang = gameObject.AddComponent<Vorhang>();
            vorhang.Zu(() => liste != null && Stueck(STUECK));
        }
        /// Räumt höchstens so viele Millisekunden weiter. true = es bleibt etwas übrig
        bool Stueck(double ms)
        {
            bool hin = Aktuell == RETRO;
            takt.Restart();
            while (stelle < liste.Length)
            {
                var r = liste[stelle++];
                if (hin) tausch.Hin(r, figurFrage); else tausch.Zurueck(r);
                if (stelle % 64 == 0 && takt.Elapsed.TotalMilliseconds > ms) return true;
            }
            bool verteilt = ms < double.PositiveInfinity;
            liste = null; figurFrage = null;
            // Auch auf dem Rückweg einmal nachsehen, wenn er über mehrere Bilder lief: Das Spiel kann inzwischen eine Retro-Fläche kopiert haben
            if ((hin || verteilt) && isActiveAndEnabled) nachsehen = StartCoroutine(Nachsehen(hin));
            return false;
        }
        /// Die Frage „ist das eine Figur?“ für alle Flächen auf einmal: von den wenigen Figuren aus gesucht statt von jeder Pflanze nach oben
        static Func<Renderer, bool> Figuren()
        {
            if (IstFigur != VORGABE) return IstFigur;
            var menge = new HashSet<Renderer>();
            foreach (var k in FindObjectsByType<Kampf.Koerper>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                foreach (var r in k.GetComponentsInChildren<Renderer>(true)) menge.Add(r);
            return menge.Contains;
        }
        /// Was seit dem Wechsel dazugekommen ist und nicht gemeldet wurde: in kleinen Portionen, damit nichts ruckelt
        IEnumerator Nachsehen(bool hin)
        {
            var warte = new WaitForSecondsRealtime(.75f);
            do
            {
                yield return warte;
                var alle = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                // Schon die Liste zu holen kostet bei Zehntausenden Flächen einige Millisekunden, dann seltener
                warte.waitTime = alle.Length < GROSS ? .75f : 3;
                takt.Restart();
                for (int i = 0; i < alle.Length; i++)
                {
                    if (hin) tausch.Hin(alle[i], IstFigur); else tausch.Zurueck(alle[i]);
                    if (i % 32 != 31 || takt.Elapsed.TotalMilliseconds < NEBENBEI) continue;
                    yield return null;
                    takt.Restart();
                }
            }
            while (hin && nachschauen);
        }

        /// Frisch erzeugte Dinge (Gegner, Waffen, Trümmer) sofort in den laufenden Stil setzen. In allen anderen Stilen ohne Wirkung
        public static void Melde(GameObject o)
        {
            if (!Da || !o || Aktuell != RETRO) return;
            foreach (var r in o.GetComponentsInChildren<Renderer>(true)) Da.tausch.Hin(r, IstFigur);
        }
        /// Sichtbare Flächen, die nicht zum laufenden Stil passen: rosa, in Retro noch glatt, sonst noch grob. Für Prüfläufe
        public static string Reste(out int zahl)
        {
            var namen = new HashSet<string>();
            zahl = 0;
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!r.enabled || r is not (MeshRenderer or SkinnedMeshRenderer)) continue;
                foreach (var m in r.sharedMaterials)
                {
                    bool rosa = m && (!m.shader || m.shader.name == "Hidden/InternalErrorShader"), falsch = m && Da && (Aktuell == RETRO ? Da.tausch.Kopie(m, false) != m : Original(m) != m);
                    if (!rosa && !falsch) continue;
                    zahl++;
                    if (namen.Count < 6) namen.Add($"{r.name}/{m.name}{(rosa ? " ROSA" : "")}");
                }
            }
            return string.Join(", ", namen);
        }
        /// Für Zeichnen ohne Renderer (Graphics.RenderMesh…): das Material, das gerade gilt
        public static Material Stoff(Material m, bool figur = false) => Da && Aktuell == RETRO ? Da.tausch.Kopie(m, figur) : m;

        /// Gegenstück: das Original zu einer Retro-Kopie, sonst das Material selbst. Für Spiele, die ihre Materialien wiedererkennen müssen
        public static Material Original(Material m) => Da && Da.tausch?.Original(m) is { } o && o ? o : m;

        void Raster()
        {
            altBreite = kamera ? kamera.pixelWidth : Screen.width; altHoehe = kamera ? kamera.pixelHeight : Screen.height;
            int f = BildPass.Kante(altHoehe, zeilen);
            Shader.SetGlobalVector(RASTER, new Vector4(altBreite / (2f * f), altHoehe / (2f * f), wackelStaerke, f));
            Shader.SetGlobalVector(WACKELN, wackeln);
            Shader.SetGlobalVector(FLAECHE, new Vector4(verzerrung, 1.2f, .45f, 1.25f));
        }

        // ---------- Kamera ----------
        void Kamera(string id)
        {
            if (kameraGemerkt && kameraDaten)
            {
                kameraDaten.customRenderingSettings = altEigen;
                kameraDaten.renderingPathCustomFrameSettings = altWerte;
                kameraDaten.renderingPathCustomFrameSettingsOverrideMask = altMaske;
                kameraDaten.antialiasing = altGlatt;
            }
            kameraGemerkt = false;
            if (id == REALISTISCH || !kamera || !kamera.TryGetComponent(out kameraDaten)) return;
            altEigen = kameraDaten.customRenderingSettings;
            altWerte = kameraDaten.renderingPathCustomFrameSettings;
            altMaske = kameraDaten.renderingPathCustomFrameSettingsOverrideMask;
            altGlatt = kameraDaten.antialiasing;
            kameraGemerkt = true;
            kameraDaten.customRenderingSettings = true;
            Feld(FrameSettingsField.CustomPass, true);
            if (id != RETRO)
            {
                // TAA zittert mit dem Bild, die Tuschekanten würden mitzittern
                kameraDaten.antialiasing = HDAdditionalCameraData.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                return;
            }
            kameraDaten.antialiasing = HDAdditionalCameraData.AntialiasingMode.None;
            foreach (var x in AUS) Feld(x, false);
        }
        void Feld(FrameSettingsField x, bool an)
        {
            kameraDaten.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)x] = true;
            kameraDaten.renderingPathCustomFrameSettings.SetEnabled(x, an);
        }
        /// Wechselt das Spiel seine Kamera, hier melden
        public static void NeueKamera(Camera k)
        {
            if (!Da || Da.kamera == k) return;
            string id = Aktuell;
            Da.Kamera(REALISTISCH); Da.kamera = k; Da.Kamera(id); Da.Durchgaenge(id);
            if (id == RETRO) Da.Raster();
        }

        // ---------- Rechnungen über das Bild ----------
        CustomPassVolume Volumen(string name, CustomPassInjectionPoint wann, CustomPass pass)
        {
            var o = new GameObject(name) { hideFlags = HideFlags.DontSave };
            o.transform.SetParent(transform, false);
            var v = o.AddComponent<CustomPassVolume>();
            v.injectionPoint = wann; v.isGlobal = true;
            pass.name = name; pass.targetColorBuffer = CustomPass.TargetBuffer.Camera; pass.targetDepthBuffer = CustomPass.TargetBuffer.None; pass.clearFlags = UnityEngine.Rendering.ClearFlag.None;
            v.customPasses.Add(pass);
            return v;
        }
        void Durchgaenge(string id)
        {
            if (id != REALISTISCH && !bildVolumen && bild && bild.shader.isSupported)
            {
                bildVolumen = Volumen("Stil Bild", CustomPassInjectionPoint.AfterPostProcess, bildPass = new BildPass { stoff = bild });
                dunstVolumen = Volumen("Stil Dunst", CustomPassInjectionPoint.AfterOpaqueAndSky, dunstPass = new DunstPass { stoff = bild });
            }
            if (!bildVolumen) return;
            bildVolumen.targetCamera = dunstVolumen.targetCamera = kamera;
            bildPass.durchgang = id == COMIC ? 1 : id == NEON ? 2 : 0;
            bildPass.zeilen = id == RETRO ? zeilen : 0;
            bildPass.ton = id == COMIC ? new Vector4(1.3f, 1.08f, .1f, 0) : ton;
            bildPass.neon = neon;
            dunstPass.werte = dunst;
            bildVolumen.gameObject.SetActive(id != REALISTISCH);
            dunstVolumen.gameObject.SetActive(id == RETRO);
        }

        void OnDestroy()
        {
            if (Da != this) return;
            if (Aktuell == RETRO || liste != null)
            {
                // Beim Szenenwechsel gehen die Flächen dieser Szene mit unter. Zurück müssen nur die, die ihn überleben
                var szene = gameObject.scene;
                bool bleibt = szene.isLoaded;
                foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (bleibt || r.gameObject.scene != szene) tausch.Zurueck(r);
                tausch.GelaendeZurueck();
            }
            liste = null;
            if (vorhang) Destroy(vorhang);
            Kamera(REALISTISCH);
            tausch?.Wegwerfen();
            Da = null; Aktuell = REALISTISCH;
        }
    }
}
