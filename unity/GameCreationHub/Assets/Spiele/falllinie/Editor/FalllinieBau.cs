using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Falllinie
{
    /// Baut die Szene der Falllinie neu: drei Abfahrten (Gelände, Weg und Wald aus FalllinieBild), Rad mit Fahrer, Geist, Kamera, Staub, Spiel.
    /// Unity -batchmode -quit -projectPath . -executeMethod Falllinie.FalllinieBau.Bauen
    public static class FalllinieBau
    {
        public const string Spielordner = "Assets/Spiele/falllinie", Aus = "Assets/Erzeugt/falllinie", Szene = Spielordner + "/Falllinie.unity";

        [MenuItem("Falllinie/Strecken neu bauen")]
        public static void Bauen()
        {
            var uhr = System.Diagnostics.Stopwatch.StartNew(); Directory.CreateDirectory(Aus + "/Natur"); Stimmung.Pipeline(); Stoffe.Neustart(Aus, Spielordner + "/CC0"); FalllinieBild.Material();
            var szene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); var wurzel = new GameObject("Falllinie").transform; var welten = new GameObject[3];
            for (int v = 0; v < 3; v++)
            {
                var T = new Strecke(v); var welt = new GameObject("Welt " + Strecke.NAMEN[v]).transform; welt.SetParent(wurzel, false); welten[v] = welt.gameObject; Leuchtspuren(welt, T);
                FalllinieBild.Baue(welt, T, v); FalllinieLeute.Baue(welt, T); if (v == 0) FotoPunkte(welt, T);
                welt.gameObject.SetActive(v == 0); // immer nur eine Welt an, Spiel.cs schaltet um
                Debug.Log($"FALLLINIE {Strecke.NAMEN[v]}: {T.L:0} m, {T.Hoehenmeter:0} Höhenmeter, nach {uhr.Elapsed.TotalSeconds:0.0} s");
            }
            var rad = FalllinieRad.Baue(wurzel); FalllinieLeute.Schaut(wurzel, rad.transform); var geist = Geist(wurzel); Aufbau(wurzel, rad, geist, welten);
            AssetDatabase.SaveAssets(); EditorSceneManager.SaveScene(szene, Szene); Debug.Log($"FALLLINIE fertig in {uhr.Elapsed.TotalSeconds:0.0} s");
        }

        /// Zweites Rad für die eigene Bestzeit: durchscheinend, ohne Schatten
        static Rad Geist(Transform w)
        {
            var m = Stoffe.Neu("geist", "HDRP/Lit"); m.SetColor("_BaseColor", new Color(.45f, .8f, 1)); m.SetFloat("_Smoothness", .3f); Stoffe.Durchsichtig(m, .22f); Stoffe.Leuchtet(m, new Color(.35f, .75f, 1), 900); Stoffe.Fertig(m);
            var r = FalllinieRad.Baue(w); r.name = "Geist";
            foreach (var d in r.GetComponentsInChildren<Renderer>(true))
            {
                var s = new Material[d.sharedMaterials.Length]; for (int i = 0; i < s.Length; i++) s[i] = m;
                d.sharedMaterials = s; d.shadowCastingMode = ShadowCastingMode.Off; d.receiveShadows = false; d.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            }
            r.gameObject.SetActive(false); return r;
        }

        /// Sonne und Himmel bringt jede Welt selbst mit (FalllinieBild.Baue), hier nur Kamera, Staub und Spiel
        static void Aufbau(Transform w, Rad rad, Rad geist, GameObject[] welten)
        {
            var k = new GameObject("Kamera") { tag = "MainCamera" }; k.transform.SetParent(w); var c = k.AddComponent<Camera>(); c.nearClipPlane = .08f; c.farClipPlane = 4000; k.AddComponent<AudioListener>(); Stimmung.Kamera(k);
            StilBau.Baue(w, c, "falllinie", "realistisch:Bergwald", "retro:32-Bit Abfahrt", "neon", "comic").neon = new(.95f, 1, 1); // Laub leuchtet kaum, sonst geht der Weg unter
            StilNeon.Bahn(rad, new Color(1, .62f, .05f), .24f, .11f, new Vector3(0, .03f, Rad.HINTEN.z)); // Lichtbahn am Hinterrad
            var s = new GameObject("Spiel"); s.transform.SetParent(w); s.AddComponent<AudioSource>(); var klang = s.AddComponent<Klang>(); var m = s.AddComponent<Spiel>();
            m.rad = rad; m.geistRad = geist; m.kamera = c; m.klang = klang; m.welten = welten; m.wirbel = FalllinieBild.Wirbel(w, c);
        }

        /// Wegränder für den Stil Neon. Etwas außerhalb, weil der Weg an Sprüngen breiter wird
        static void Leuchtspuren(Transform welt, Strecke T)
        {
            foreach (int seite in new[] { -1, 1 })
            {
                var punkte = new List<Vector3>();
                for (int i = 0; i < T.N; i += 2) punkte.Add(T.Ort(T.pts[i].s, seite * (T.pts[i].breite / 2 + .55f), out _));
                StilBau.Leuchtspur(welt, "Leuchtspur " + (seite < 0 ? "links" : "rechts"), punkte, seite < 0, .16f);
            }
        }

        /// Bilder für die Prüfung im Hub: Ort und Ziel als Meter entlang des Wegs, quer und über dem Boden
        static void FotoPunkte(Transform w, Strecke T)
        {
            var g = new GameObject("Foto-Punkte").transform; g.SetParent(w, false); float Bei(string n) => T.Teile.Find(t => t.name == n).s; Vector3 Ort(float s, float quer, float hoch) => T.Ort(s, quer, out _) + Vector3.up * hoch;
            void P(string titel, Vector3 von, Vector3 auf, float winkel) { var o = new GameObject(titel).transform; o.SetParent(g, false); o.SetPositionAndRotation(von, Quaternion.LookRotation(auf - von)); var f = o.gameObject.AddComponent<Basis.Hub.FotoPunkt>(); f.titel = titel; f.blickwinkel = winkel; }
            P("Start", Ort(T.Start + 1, -1, 1.7f), Ort(T.Start + 30, 0, 1), 62); P("Lichtung", Ort(Bei("Lichtung") - 8, 4, 2), Ort(Bei("Lichtung") + 18, 0, 1.2f), 60);
            P("Anlieger", Ort(Bei("Anlieger 2") - 6, 0, 1.8f), Ort(Bei("Anlieger 2") + 22, 0, .8f), 64); P("Holzsteg", Ort(Bei("Holzsteg") - 7, 2.4f, 1.6f), Ort(Bei("Holzsteg") + 14, 0, 1), 60); P("Ziel", Ort(T.Ziel - 26, 1.5f, 1.8f), Ort(T.Ziel + 4, 0, 1.8f), 60);
        }

        public static void Bilder()
        {
            ShaderUtil.allowAsyncCompilation = false; EditorSceneManager.OpenScene(Szene); EditorSettings.enterPlayModeOptionsEnabled = true; EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload; EditorApplication.EnterPlaymode();
        }
        public static void BauenUndProgramm() { Bauen(); Programm(); }
        public static void BauenUndBilder() { Bauen(); Bilder(); }
        /// → Build/falllinie/falllinie
        public static void Programm()
        {
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Szene }, locationPathName = "Build/falllinie/falllinie", target = BuildTarget.StandaloneLinux64, options = BuildOptions.None });
            Debug.Log($"FALLLINIE Programm: {r.summary.result}, {r.summary.totalSize / 1000000} MB, {r.summary.totalTime.TotalSeconds:0} s");
        }
        public static void Rechnen() { foreach (var z in Fahrtest.Voll().Split('\n')) Debug.Log("FALLLINIE " + z); }
    }
}
