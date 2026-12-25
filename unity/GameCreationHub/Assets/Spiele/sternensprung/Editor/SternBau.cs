using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Sternensprung
{
    /// Baut die Szene von Sternensprung und das Programm. Alle Level liegen in einer Szene, jedes in seiner eigenen Welt mit eigenem
    /// Licht und Himmel; das Spiel zeigt immer nur eine. Aussehen kommt aus SternBild*.cs, die Level aus Assets/Daten/sternensprung
    public static class SternBau
    {
        const string ORDNER = "Assets/Spiele/sternensprung", DATEN = "Assets/Daten/sternensprung", AUS = "Assets/Erzeugt/sternensprung";
        const string SZENE = ORDNER + "/Sternensprung.unity";
        static readonly string[] LEVEL = { "inseln", "wolken", "turm", "finale" };

        [MenuItem("Sternensprung/Alles neu bauen")]
        public static void Bauen()
        {
            var uhr = System.Diagnostics.Stopwatch.StartNew();
            Directory.CreateDirectory(AUS);
            Stimmung.Pipeline();
            Stoffe.Neustart(AUS, ORDNER + "/CC0");
            var szene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var wurzel = new GameObject("Sternensprung").transform;
            var welten = LEVEL.Where(id => File.Exists($"{DATEN}/{id}.json")).Select(id => Welt(wurzel, id)).ToArray();
            SternBild.Effekte();
            Spiel(wurzel, welten);
            SternNeon.Baue(welten);
            FotoPunkte(wurzel, welten);
            for (int i = 0; i < welten.Length; i++) welten[i].gameObject.SetActive(i == 0);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(szene, SZENE);
            Debug.Log($"STERN fertig in {uhr.Elapsed.TotalSeconds:0.0} s, {welten.Length} Level, {welten.Sum(w => w.teile.Length)} Bausteine");
        }

        static LevelWelt Welt(Transform wurzel, string id)
        {
            var o = new GameObject("Welt " + id);
            o.transform.SetParent(wurzel, false);
            var w = o.AddComponent<LevelWelt>();
            w.daten = AssetDatabase.LoadAssetAtPath<TextAsset>($"{DATEN}/{id}.json");
            var l = w.Lies();
            // Beide Bauten dürfen eigene Dateien anlegen; das Licht bekommt je Level einen eigenen Ordner
            SternBild.Welt(o.transform, l);
            if (!o.GetComponentInChildren<Volume>(true)) Licht(o.transform, l);
            var teile = new GameObject("Bausteine").transform;
            teile.SetParent(o.transform, false);
            w.teile = new Transform[l.teile.Length];
            foreach (var b in l.teile)
            {
                var g = SternBild.Baustein(teile, b);
                if (!g) { Debug.LogError($"STERN kein Bild für {b.art} {b.nr}"); continue; }
                g.name = $"{b.art} {b.nr}";
                g.transform.SetPositionAndRotation(b.pos, Quaternion.Euler(0, b.gier, 0));
                w.teile[b.nr] = g.transform;
                if (b.Bewegt || b.art is "stern" or "muenze" or "trampolin") Beweglich(g);
            }
            return w;
        }
        /// Bewegte Teile dürfen nicht als feste Kulisse zusammengefasst werden
        static void Beweglich(GameObject g)
        {
            foreach (var t in g.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            foreach (var r in g.GetComponentsInChildren<MeshRenderer>(true)) r.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
        }

        /// Rückfall-Licht aus der gemeinsamen Stimmung, falls SternBild keins gebaut hat
        static void Licht(Transform w, Level l)
        {
            string aus = $"{AUS}/{l.id}";
            Directory.CreateDirectory(aus); AssetDatabase.Refresh();
            Stimmung.Baue(w, aus, l.stimmung == "mittag"
                ? new() { sonne = new(42, 140, 0), farbe = new(1, .95f, .86f), lux = 60000, himmel = 9000, sicht = 900, nebelboden = -40, nebelhoehe = 60, schatten = 90, hell = new(11, 14) }
                : new() { sonne = new(16, -150, 0), farbe = new(1, .70f, .48f), lux = 36000, himmel = 5000, sicht = 700, nebelboden = -40, nebelhoehe = 60, schatten = 90, hell = new(9.8f, 13) });
        }

        static void Spiel(Transform w, LevelWelt[] welten)
        {
            var l = welten[0].Lies();
            var k = new GameObject("Kamera") { tag = "MainCamera" };
            k.transform.SetParent(w, false);
            var c = k.AddComponent<Camera>();
            c.nearClipPlane = .1f; c.farClipPlane = 4000;
            k.AddComponent<AudioListener>();
            Stimmung.Kamera(k);
            k.transform.SetPositionAndRotation(l.start + new Vector3(0, 3, -8), Quaternion.Euler(10, 0, 0));
            StilBau.Baue(w, c, "sternensprung", "realistisch:Trickfilm", "retro:64-Bit Hüpfspiel", "neon", "comic").neon = new(.6f, 1, 1);

            var o = new GameObject("Spiel");
            o.transform.SetParent(w, false);
            o.AddComponent<AudioSource>().playOnAwake = false;
            var s = o.AddComponent<Spiel>();
            s.klang = o.AddComponent<Sternklang>();
            s.kamera = c;
            s.welten = welten;
            var e = new GameObject("Effekte");
            e.transform.SetParent(w, false);
            s.effekte = e.AddComponent<Effekte>();
            s.pip = Pip(w, "Pip");
            s.geistPip = Geist(w);
            s.fleck = Fleck(w);
            if (s.pip) s.pip.transform.position = l.start;
        }
        static PipBild Pip(Transform w, string name)
        {
            var g = SternBild.Pip(w);
            if (!g) { Debug.LogError("STERN Pip fehlt"); return null; }
            g.name = name;
            Beweglich(g);
            return g.GetComponentInChildren<PipBild>(true);
        }
        /// Zweiter Pip, durchscheinend und ohne Schatten: der Geist der Bestzeit
        static PipBild Geist(Transform w)
        {
            var g = Pip(w, "Geist");
            if (!g) return null;
            var m = Stoffe.Neu("st_geist", "HDRP/Lit");
            m.SetColor("_BaseColor", new Color(.55f, .86f, 1, .26f)); m.SetFloat("_Smoothness", .6f); m.SetFloat("_Metallic", 0);
            Stoffe.Durchsichtig(m, .26f);
            Stoffe.Fertig(m);
            foreach (var r in g.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterials = r.sharedMaterials.Select(_ => m).ToArray();
                r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            }
            foreach (var x in g.GetComponentsInChildren<Light>(true)) x.enabled = false;
            g.gameObject.SetActive(false);
            return g;
        }
        /// Runder Schatten-Punkt, der wie ein Aufkleber auf Boden und Gras liegt
        static DecalProjector Fleck(Transform w)
        {
            const int N = 128;
            string p = AUS + "/Texturen/fleck.png";
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false);
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float d = new Vector2((x + .5f) / N * 2 - 1, (y + .5f) / N * 2 - 1).magnitude, a = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(.45f, .98f, d));
                t.SetPixel(x, y, new Color(1, 1, 1, a));
            }
            t.Apply();
            File.WriteAllBytes(p, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(p);
            var m = Stoffe.Decal("st_fleck", Stoffe.Tex(p, klemmen: true, max: 128, strom: false), null, new Color(.05f, .04f, .10f), -1, .72f);
            var o = new GameObject("Schattenpunkt");
            o.transform.SetParent(w, false);
            o.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            var d2 = o.AddComponent<DecalProjector>();
            d2.material = m; d2.size = new Vector3(1.1f, 1.1f, .6f); d2.pivot = Vector3.zero; d2.fadeFactor = 1; d2.drawDistance = 120;
            d2.startAngleFade = 70; d2.endAngleFade = 100;
            return d2;
        }

        /// Bilder für die Prüfung im Hub (höchstens sechs). Der Hub startet mit dem zweiten Level (siehe Spiel.Awake)
        static void FotoPunkte(Transform w, LevelWelt[] welten)
        {
            var l = welten[Mathf.Min(1, welten.Length - 1)].Lies();
            var g = new GameObject("Foto-Punkte").transform;
            g.SetParent(w, false);
            var inseln = l.teile.Where(b => b.art == "insel").ToArray();
            void P(string titel, Vector3 von, Vector3 auf, float winkel)
            {
                var o = new GameObject(titel).transform;
                o.SetParent(g, false); o.SetPositionAndRotation(von, Quaternion.LookRotation(auf - von));
                var f = o.gameObject.AddComponent<Basis.Hub.FotoPunkt>(); f.titel = titel; f.blickwinkel = winkel;
            }
            for (int i = 0; i < 4; i++)
            {
                var a = inseln[i * (inseln.Length - 1) / 4]; var b = inseln[Mathf.Min(inseln.Length - 1, i * (inseln.Length - 1) / 4 + 1)];
                P($"Insel {i + 1}", a.pos + new Vector3(i % 2 == 0 ? 6 : -6, 4.5f, -a.r - 5), Vector3.Lerp(a.pos, b.pos, .6f), 58);
            }
            var ziel = l.teile.First(b => b.art == "ziel").pos;
            P("Portal", ziel + new Vector3(5, 2.4f, -9), ziel + Vector3.up * 2, 48);
            P("Überblick", l.mitte + new Vector3(l.ausdehnung.z * .42f, l.ausdehnung.y + 34, -l.ausdehnung.z * .42f), l.mitte, 62);
        }

        /// Bilder im Editor ohne Programm: der Bot spielt, -fotos <ordner> [-level wolken] [-nur nah]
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
        /// Unity -batchmode -quit -executeMethod Sternensprung.SternBau.Programm → Build/sternensprung/sternensprung
        public static void Programm()
        {
            const string ZIEL = "Build/sternensprung/sternensprung";
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { SZENE }, locationPathName = ZIEL, target = BuildTarget.StandaloneLinux64, options = BuildOptions.None });
            // Regler: Das Programm liest werte.json neben sich
            if (r.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded) File.Copy(ORDNER + "/werte.json", "Build/sternensprung/werte.json", true);
            Debug.Log($"STERN Programm: {r.summary.result}, {r.summary.totalSize / 1000000} MB, {r.summary.totalTime.TotalSeconds:0} s");
        }
    }
}
