using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rallye
{
    /// Baut die drei Szenen von Pass 17 und das Programm. Landschaft und Wagen kommen aus RallyeBild.cs und RallyeAuto.cs,
    /// hier entstehen Spiel, Kamera, Klang, Geist und Foto-Punkte. Jede Prüfung ist eine eigene Szene und hat ihren eigenen Ordner für Erzeugtes
    public static class RallyeBau
    {
        public const string ORDNER = "Assets/Spiele/rallye", Erzeugt = "Assets/Erzeugt/rallye";
        public static readonly string[] SZENEN = { ORDNER + "/Rallye.unity", ORDNER + "/Rallye-Kehrenwand.unity", ORDNER + "/Rallye-Bijeli.unity" };
        public static string Aus(int v) => $"{Erzeugt}/{v}";

        [MenuItem("Rallye/Alle drei Prüfungen neu bauen")]
        public static void Bauen() { for (int v = 0; v < 3; v++) if (Basis.Hub.Editor.HubSzenenBau.Gewaehlt(Spiel.PRUEFUNGEN[v])) Szene(v); EditorSceneManager.OpenScene(SZENEN[0]); }
        [MenuItem("Rallye/Nur Kozji Pass (Schotter)")] public static void Bauen0() => Szene(0);
        [MenuItem("Rallye/Nur Kehrenwand (Asphalt)")] public static void Bauen1() => Szene(1);
        [MenuItem("Rallye/Nur Bijeli Vrh (Schnee)")] public static void Bauen2() => Szene(2);

        static void Szene(int v)
        {
            var uhr = System.Diagnostics.Stopwatch.StartNew(); string aus = Aus(v); Directory.CreateDirectory(aus); Stimmung.Pipeline(); Stoffe.Neustart(aus, ORDNER + "/CC0");
            var szene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); var T = new Strecke(v); var welt = new GameObject("Pass 17 · " + T.name).transform;
            RallyeBild.Baue(welt, T, v); var wagen = RallyeAuto.Baue(welt); wagen.name = "Wagen"; var fuss = T.Ort(T.Start, 0, out float yaw); wagen.transform.SetPositionAndRotation(fuss, Quaternion.Euler(0, yaw * Mathf.Rad2Deg, 0));
            if (!Object.FindAnyObjectByType<Volume>()) Licht(welt, v, aus); // bringt die Landschaft ihr eigenes Licht mit, bleibt es dabei
            Ablauf(welt, T, v, wagen, Geist(welt, wagen)); FotoPunkte(welt, T, wagen.transform); AssetDatabase.SaveAssets(); EditorSceneManager.SaveScene(szene, SZENEN[v]); Debug.Log($"RALLYE {T.name} fertig in {uhr.Elapsed.TotalSeconds:0.0} s, {T.Ziel - T.Start:0} m");
        }

        /// Rückfall-Licht aus der gemeinsamen Stimmung: Morgen, Nachmittag, klarer Wintertag
        static void Licht(Transform w, int v, string aus)
        {
            Stimmung.Baue(w, aus, v switch
            {
                0 => new() { sonne = new(17, 62, 0), farbe = new(1, .82f, .62f), lux = 42000, himmel = 6500, sicht = 800, nebelboden = -60, nebelhoehe = 90, waerme = 5, schatten = 170, belichtung = .35f, hell = new(10.2f, 13.4f) },
                1 => new() { sonne = new(17, -120, 0), farbe = new(1, .85f, .68f), lux = 48000, himmel = 7500, sicht = 1400, nebelboden = -10, nebelhoehe = 160, waerme = 4, schatten = 170, belichtung = .3f, hell = new(10.4f, 13.8f) },
                _ => new() { sonne = new(17, 28, 0), farbe = new(1, .90f, .80f), lux = 44000, himmel = 9000, sicht = 700, nebelboden = -20, nebelhoehe = 120, waerme = -4, schatten = 170, belichtung = .1f, hell = new(11.2f, 14.6f) },
            });
        }

        /// Zweiter Wagen als durchscheinender Geist der Bestzeit, ohne Schatten, Licht und Teilchen
        static Wagen Geist(Transform w, Wagen wagen)
        {
            var m = Stoffe.Neu("geist", "HDRP/Lit"); m.SetColor("_BaseColor", new Color(.55f, .85f, 1, .20f)); m.SetFloat("_Smoothness", .55f); m.SetFloat("_Metallic", 0); Stoffe.Durchsichtig(m, .20f); Stoffe.Fertig(m);
            var g = Object.Instantiate(wagen, w); g.name = "Geist"; foreach (var p in g.GetComponentsInChildren<ParticleSystem>(true)) p.gameObject.SetActive(false); foreach (var l in g.GetComponentsInChildren<Light>(true)) l.gameObject.SetActive(false); foreach (var a in g.GetComponentsInChildren<AudioSource>(true)) a.enabled = false; foreach (var s in g.GetComponentsInChildren<ReflectionProbe>(true)) s.gameObject.SetActive(false);
            foreach (var r in g.GetComponentsInChildren<Renderer>(true)) { r.sharedMaterials = r.sharedMaterials.Select(_ => m).ToArray(); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
            g.gameObject.SetActive(false); return g;
        }

        static void Ablauf(Transform w, Strecke T, int v, Wagen wagen, Wagen geist)
        {
            var k = new GameObject("Kamera") { tag = "MainCamera" }; k.transform.SetParent(w); var c = k.AddComponent<Camera>(); c.nearClipPlane = .08f; c.farClipPlane = 6000; k.AddComponent<AudioListener>(); Stimmung.Kamera(k); var p = T.Ort(T.Start - 8, 1.5f, out _) + Vector3.up * 2; k.transform.SetPositionAndRotation(p, Quaternion.LookRotation(T.Ort(T.Start + 6, 0, out _) + Vector3.up - p));
            StilBau.Baue(w, c, "rallye", "realistisch:Werks-Rallye", "retro:32-Bit Rallye", "neon", "comic").neon = new(.9f, 1, 1);
            foreach (int seite in new[] { -1, 1 })
                StilBau.Leuchtspur(w, "Leuchtspur " + (seite < 0 ? "links" : "rechts"), T.pts.Select(o => T.Ort(o.s, seite * (o.breite / 2 + .15f), out _)).ToList(), seite < 0);
            float spur = Masse.SPUR / 2 + Wagen.AUSSEN, heck = -Masse.HINTEN - .15f; // Lichtbahnen hinter den Hinterrädern
            StilNeon.Bahn(wagen, new Color(1, .62f, .05f), .15f, .12f, new Vector3(-spur, .04f, heck), new Vector3(spur, .04f, heck)).nurVorwaerts = true;
            var s = new GameObject("Spiel"); s.transform.SetParent(w); s.AddComponent<AudioSource>(); var klang = s.AddComponent<Wagenklang>(); var m = s.AddComponent<Spiel>(); m.variante = v; m.kamera = c; m.wagen = wagen; m.geistWagen = geist; m.klang = klang; m.szenen = SZENEN.ToArray();
        }

        /// Bilder für die Prüfung im Hub (höchstens acht), zwei davon fahren nah am Auto mit
        static void FotoPunkte(Transform w, Strecke T, Transform auto)
        {
            var g = new GameObject("Foto-Punkte").transform; g.SetParent(w); var eng = T.Kurven.OrderBy(k => k.radius).First(); var sprung = T.Kuppen.OrderByDescending(k => k.h).First(); var weit = T.Kurven.First(k => k.grad >= 3 && k.s > 300);
            Vector3 Ort(float s, float quer, float hoch) { var p = T.Ort(Mathf.Clamp(s, 0, T.L - 1), quer, out _); return p + Vector3.up * hoch; }
            void P(string titel, Vector3 von, Vector3 auf, float winkel) { var o = new GameObject(titel).transform; o.SetParent(g); o.SetPositionAndRotation(von, Quaternion.LookRotation(auf - von)); var f = o.gameObject.AddComponent<Basis.Hub.FotoPunkt>(); f.titel = titel; f.blickwinkel = winkel; }
            P("Start", Ort(T.Start - 9, 3, 1.7f), Ort(T.Start + 16, -.5f, 1.2f), 56); P("Fahrersicht", Ort(weit.s - 30, 0, 1.2f), Ort(weit.s + 8, 0, .8f), 62); P("Engste Kurve", Ort(eng.s - 14, eng.richtung * 2, 2.2f), Ort(eng.s + eng.laenge * .6f, 0, .5f), 64); P("Sprungkuppe", Ort(sprung.s + 34, 4.5f, 1.3f), Ort(sprung.s, 0, 1), 46); P("Panorama", Ort(eng.s - 50, 0, 22), Ort(eng.s + 60, 0, 0), 62); P("Ziel", Ort(T.Ziel - 34, -2.5f, 1.8f), Ort(T.Ziel + 6, 0, 1.6f), 54);
            void Nah(string titel, Vector3 von, Vector3 auf, float winkel) { P(titel, auto.TransformPoint(von), auto.TransformPoint(auf), winkel); g.GetChild(g.childCount - 1).SetParent(auto, true); }
            Nah("Auto vorn", new(-2.9f, 1.25f, 4.1f), new(0, .55f, .2f), 40); Nah("Auto hinten", new(2.7f, 1.4f, -4.3f), new(0, .6f, -.2f), 40);
        }

        /// Bilder im Editor ohne Programm: Szene wählen mit -strecke 0|1|2
        public static void Bilder()
        {
            ShaderUtil.allowAsyncCompilation = false; var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-strecke"), v = i >= 0 && i + 1 < a.Length && int.TryParse(a[i + 1], out int n) ? Mathf.Clamp(n, 0, 2) : 0;
            EditorSceneManager.OpenScene(SZENEN[v]); EditorSettings.enterPlayModeOptionsEnabled = true; EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload; EditorApplication.EnterPlaymode();
        }
        public static void BauenUndProgramm() { Bauen(); Programm(); }
        public static void BauenUndBilder() { Bauen(); Bilder(); }
        /// Unity -batchmode -quit -executeMethod Rallye.RallyeBau.Programm → Build/rallye/rallye
        public static void Programm()
        {
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = SZENEN, locationPathName = "Build/rallye/rallye", target = BuildTarget.StandaloneLinux64, options = BuildOptions.None }); Debug.Log($"RALLYE Programm: {r.summary.result}, {r.summary.totalSize / 1000000} MB, {r.summary.totalTime.TotalSeconds:0} s");
        }
    }
}
