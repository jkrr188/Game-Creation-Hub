using System.Collections.Generic;
using System.IO;
using System.Linq;
using Basis.Hub.Editor;
using Kampf;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

/// Baut Straßenrausch: Die Schauplätze s1–s3 kommen vom selben Bauer wie der Häuserkampf (Strasse), hier werden daraus drei eigene
/// Szenen mit eigenem Ablauf, eigenen Werten und knalligerem Bild.
///   Menü „Straßenrausch / Alles neu bauen“ oder Unity -batchmode -executeMethod StrassenrauschBau.Bauen -quit
///   Der Hub nennt mit „-hubSzenen s1,s3“ nur die veralteten
public static class StrassenrauschBau
{
    const string DATEN = "Assets/Daten/strassenrausch/", STRASSEN = "Assets/Daten/haeuserkampf/", AUS = "Assets/Erzeugt/strassenrausch";
    static readonly string[] IDS = { "s1", "s2", "s3" };
    static readonly string[] SZENEN = { Rausch.Schauplatz.S1, Rausch.Schauplatz.S2, Rausch.Schauplatz.S3 };

    [MenuItem("Straßenrausch/Alles neu bauen")]
    public static void Bauen()
    {
        Directory.CreateDirectory(AUS);
        var dran = Enumerable.Range(0, IDS.Length).Where(i => HubSzenenBau.Gewaehlt(IDS[i])).ToArray();
        Strasse.Vorbereiten("Netze_Rausch", dran.Length == IDS.Length); // eigene Netz-Datei: Die vom Häuserkampf bleibt heil
        try
        {
            foreach (int i in dran)
            {
                var uhr = System.Diagnostics.Stopwatch.StartNew();
                Strasse.Einsatz(IDS[i]);
                Umbauen(IDS[i]);
                EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), SZENEN[i]);
                Debug.Log($"RAUSCH {IDS[i]} fertig in {uhr.Elapsed.TotalSeconds:0} s: {SZENEN[i]}");
            }
        }
        finally
        {
            Strasse.Fertig();
            Liste(); // danach, Fertig trägt die Häuserkampf-Szenen ein
        }
        AssetDatabase.SaveAssets();
        if (File.Exists(SZENEN[0])) EditorSceneManager.OpenScene(SZENEN[0]);
    }
    static void Liste() => EditorBuildSettings.scenes = SZENEN.Where(File.Exists).Select(s => new EditorBuildSettingsScene(s, true)).ToArray();

    /// Aus der gebauten Häuserkampf-Szene wird Straßenrausch: gleicher Shooter, anderer Ablauf
    static void Umbauen(string id)
    {
        var alt = Object.FindFirstObjectByType<Haeuserkampf>();
        if (!alt) throw new System.InvalidOperationException("RAUSCH: Im Schauplatz " + id + " fehlt der Ablauf (Haeuserkampf)");
        var o = alt.gameObject;
        var neu = o.AddComponent<Strassenrausch>();
        neu.kamera = alt.kamera;
        neu.kaempfer = alt.kaempfer;
        neu.waffen = alt.waffen;
        neu.einsatz = alt.einsatz;
        neu.welt = alt.welt;
        neu.menueblicke = alt.menueblicke;
        Object.DestroyImmediate(alt);
        var d = o.GetComponent<KampfDaten>();
        d.missionen = Text(DATEN + "missionen.json");
        d.spieler = Text(DATEN + "spieler.json");
        d.strasse = Text(STRASSEN + "strasse-" + id + ".json");
        // Neon ist die erste Wahl, mit T geht es weiter zu Realistisch, Comic und Retro
        foreach (var s in Object.FindObjectsByType<Stil.Schalter>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(s.gameObject);
        StilBau.Baue(o.transform.root, neu.kamera, "strassenrausch", "neon", "realistisch", "comic", "retro");
        // Profile je Szene: Jeder Bau legt sie neu an, eine andere Szene würde ihres dabei verlieren
        Volumen(o.transform, "Knalliger", Grundlook(id), 2, 1);
        neu.rausch = Volumen(o.transform, "Rausch", Rauschlook(id), 3, 0);
    }
    static TextAsset Text(string pfad)
    {
        var t = AssetDatabase.LoadAssetAtPath<TextAsset>(pfad);
        if (!t) Debug.LogError("RAUSCH Daten fehlen: " + pfad);
        return t;
    }

    // ---------- Bild ----------
    static Volume Volumen(Transform eltern, string name, VolumeProfile profil, float rang, float gewicht)
    {
        var o = new GameObject(name);
        o.transform.SetParent(eltern, false);
        var v = o.AddComponent<Volume>();
        v.isGlobal = true;
        v.priority = rang;
        v.weight = gewicht;
        v.sharedProfile = profil;
        return v;
    }
    static VolumeProfile Profil(string name)
    {
        string pfad = $"{AUS}/{name}.asset";
        AssetDatabase.DeleteAsset(pfad);
        var v = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(v, pfad);
        return v;
    }
    /// Effekt anhängen, der nur überschreibt, was danach mit Override gesetzt wird
    static T Effekt<T>(VolumeProfile v) where T : VolumeComponent
    {
        var c = v.Add<T>(true);
        c.name = typeof(T).Name;
        AssetDatabase.AddObjectToAsset(c, v);
        foreach (var p in c.parameters) p.overrideState = false;
        return c;
    }
    /// Immer da: satte Farben, mehr Kontrast, Lichter glühen
    static VolumeProfile Grundlook(string id)
    {
        var v = Profil("Knalliger_" + id);
        var farbe = Effekt<ColorAdjustments>(v);
        farbe.saturation.Override(20);
        farbe.contrast.Override(14);
        var glut = Effekt<Bloom>(v);
        glut.intensity.Override(.26f);
        glut.scatter.Override(.66f);
        EditorUtility.SetDirty(v);
        return v;
    }
    /// Volle Stärke bei heißer Combo: Farben drehen auf, Farbsäume und leichter Zug zur Mitte
    static VolumeProfile Rauschlook(string id)
    {
        var v = Profil("Rausch_" + id);
        var farbe = Effekt<ColorAdjustments>(v);
        farbe.saturation.Override(48);
        farbe.contrast.Override(24);
        var glut = Effekt<Bloom>(v);
        glut.intensity.Override(.42f);
        var saum = Effekt<ChromaticAberration>(v);
        saum.intensity.Override(.38f);
        var linse = Effekt<LensDistortion>(v);
        linse.intensity.Override(-.14f);
        var rand = Effekt<Vignette>(v);
        rand.intensity.Override(.34f);
        EditorUtility.SetDirty(v);
        return v;
    }

    // ---------- Bilder und Programm ----------
    /// Unity -batchmode -executeMethod StrassenrauschBau.Bilder -fotos <ordner> (ohne -quit)
    public static void Bilder()
    {
        ShaderUtil.allowAsyncCompilation = false;
        Liste();
        EditorSceneManager.OpenScene(SZENEN[0]);
        EditorSettings.enterPlayModeOptionsEnabled = true;
        EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
        EditorApplication.EnterPlaymode();
    }

    /// Unity -batchmode -executeMethod StrassenrauschBau.Programm -quit → Build/strassenrausch
    public static void Programm()
    {
        const string ZIEL = "Build/strassenrausch/strassenrausch";
        if (!SZENEN.All(File.Exists)) Bauen();
        var o = new BuildPlayerOptions { scenes = SZENEN, locationPathName = ZIEL, target = BuildTarget.StandaloneLinux64, options = BuildOptions.None };
        var r = BuildPipeline.BuildPlayer(o);
        Debug.Log($"RAUSCH Programm: {r.summary.result}, {r.summary.totalSize / 1000000} MB, {r.summary.totalTime.TotalSeconds:0} s");
        if (r.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) { EditorApplication.Exit(1); return; }
        File.Copy("Assets/Spiele/strassenrausch/werte.json", Path.GetDirectoryName(ZIEL) + "/werte.json", true); // HubWerte liest sie neben dem Programm
    }
}
