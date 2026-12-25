using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Derby
{
    /// Baut die Szene des Schrott-Derbys und das Programm. Arena und Licht kommen aus DerbyBild.cs, die Wagen aus DerbyAutos.cs,
    /// hier entstehen Spiel, Kamera, Klang, Funken und Foto-Punkte
    public static class DerbyBau
    {
        public const string ORDNER = "Assets/Spiele/schrott-derby", AUS = "Assets/Erzeugt/schrott-derby";
        public const string SZENE = ORDNER + "/SchrottDerby.unity";
        static readonly string[] TYPEN = { "muscle", "pickup", "buggy", "bosstruck" };

        [MenuItem("Schrott-Derby/Szene neu bauen")]
        public static void Bauen()
        {
            var uhr = System.Diagnostics.Stopwatch.StartNew();
            Directory.CreateDirectory(AUS);
            Stimmung.Pipeline();
            Stoffe.Neustart(AUS, ORDNER + "/CC0");
            var szene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var welt = new GameObject("Schrott-Derby").transform;
            DerbyBild.Baue(welt);

            var daten = AssetDatabase.LoadAssetAtPath<TextAsset>(ORDNER + "/arena.json");
            var arena = JsonUtility.FromJson<Arena>(daten.text);
            var kamera = Kamera(welt, arena);
            StilBau.Baue(welt, kamera, "schrott-derby", "realistisch:Schrottplatz", "retro:Konsole 1997", "neon", "comic").neon = new(.6f, 1, 1);

            var o = new GameObject("Spiel");
            o.transform.SetParent(welt);
            var s = o.AddComponent<Spiel>();
            s.arenaDaten = daten;
            s.kamera = kamera;
            s.funken = DerbyFunken.Baue(welt);
            s.klang = Klang(welt);
            s.vorlagen = Wagen(welt);
            DerbyNeon.Baue(welt, arena, s.vorlagen);
            s.feld = welt.GetComponentsInChildren<Feldding>(true);
            int soll = arena.faesser.Length + arena.kisten.Length;
            if (s.feld.Length != soll) Debug.LogError($"DERBY {s.feld.Length} Fässer und Kisten in der Szene, {soll} in arena.json");

            FotoPunkte(welt, arena);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(szene, SZENE);
            Debug.Log($"DERBY fertig in {uhr.Elapsed.TotalSeconds:0.0} s");
        }

        static Camera Kamera(Transform welt, Arena a)
        {
            var o = new GameObject("Kamera") { tag = "MainCamera" };
            o.transform.SetParent(welt);
            var c = o.AddComponent<Camera>();
            c.nearClipPlane = .12f;
            c.farClipPlane = 3000;
            o.AddComponent<AudioListener>();
            Stimmung.Kamera(o);
            o.transform.position = new Vector3(a.start.x, 3, a.start.z - 8);
            return c;
        }

        static Derbyklang Klang(Transform welt)
        {
            var o = new GameObject("Klang");
            o.transform.SetParent(welt);
            var k = o.AddComponent<Derbyklang>();
            var m = new GameObject("Motor");
            m.transform.SetParent(o.transform);
            m.AddComponent<AudioSource>();
            k.motor = m.AddComponent<Motorquelle>();
            return k;
        }

        /// Je Typ eine abgeschaltete Vorlage. Der Name ist der Typ, danach sucht das Spiel
        static WagenbildVertrag[] Wagen(Transform welt)
        {
            var o = new GameObject("Vorlagen").transform;
            o.SetParent(welt);
            return TYPEN.Select(typ =>
            {
                WagenbildVertrag b = DerbyAutos.Baue(typ, o);
                b.name = typ;
                foreach (var f in b.GetComponentsInChildren<MeshFilter>(true))
                    if (f.sharedMesh && !f.sharedMesh.isReadable) Debug.LogWarning($"DERBY {typ}/{f.name}: Netz nicht lesbar, verbeult nicht");
                b.gameObject.SetActive(false);
                return b;
            }).ToArray();
        }

        /// Bilder für die Prüfung im Hub (höchstens sechs)
        static void FotoPunkte(Transform welt, Arena a)
        {
            var g = new GameObject("Foto-Punkte").transform;
            g.SetParent(welt);
            void P(string titel, Vector3 von, Vector3 auf, float winkel)
            {
                var o = new GameObject(titel).transform;
                o.SetParent(g);
                o.SetPositionAndRotation(von, Quaternion.LookRotation(auf - von));
                var f = o.gameObject.AddComponent<Basis.Hub.FotoPunkt>();
                f.titel = titel;
                f.blickwinkel = winkel;
            }
            var start = new Vector3(a.start.x, 0, a.start.z);
            var tor = new Vector3(a.tore[0].x, 0, a.tore[0].z);
            var rampe = new Vector3(a.rampen[0].x, 0, a.rampen[0].z);
            var fass = new Vector3(a.faesser[0].x, 0, a.faesser[0].z);
            P("Start", start + new Vector3(0, 2.8f, -8), start + new Vector3(0, 1, 14), 62);
            P("Rampe", rampe + new Vector3(-9, 1.6f, -12), rampe + new Vector3(0, 1.2f, 4), 58);
            P("Fässer", fass + new Vector3(5, 1.3f, -5), fass + Vector3.up * .5f, 52);
            P("Tor", tor * .72f + Vector3.up * 1.8f, tor + Vector3.up * 2, 60);
            P("Von oben", new Vector3(0, 46, -40), Vector3.zero, 62);
            P("Tribüne", new Vector3(-52, 9, -8), new Vector3(20, 0, 10), 64);
        }

        /// Bilder im Editor ohne Programm: Unity … -executeMethod Derby.DerbyBau.Bilder -fotos <ordner>
        public static void Bilder()
        {
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.OpenScene(SZENE);
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.EnterPlaymode();
        }
        public static void BauenUndProgramm() { Bauen(); Programm(); }
        public static void BauenUndBilder() { Bauen(); Bilder(); }

        /// Unity -batchmode -quit -executeMethod Derby.DerbyBau.Programm → Build/schrott-derby/schrott-derby
        public static void Programm()
        {
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { SZENE },
                locationPathName = "Build/schrott-derby/schrott-derby",
                target = BuildTarget.StandaloneLinux64,
                options = BuildOptions.None,
            });
            // Regler auch ohne Hub: HubWerte sucht werte.json neben dem Programm
            if (r.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded) File.Copy(ORDNER + "/werte.json", "Build/schrott-derby/werte.json", true);
            Debug.Log($"DERBY Programm: {r.summary.result}, {r.summary.totalSize / 1000000} MB, {r.summary.totalTime.TotalSeconds:0} s");
        }
    }
}
