using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

/// Macht Bilder oder misst die Bildrate, ohne dass jemand spielt.
///   -fotos <ordner> [-nur name,name]   PNG in 1920 × 1080 je Blickpunkt
///   -vergleich <datei>                  Bildzeit mit und ohne einzelne Effekte (nur im Programm)
///   -messen <datei>                     Bildzeiten je Blickpunkt, danach beenden
public class Fotograf : MonoBehaviour
{
    public static bool Aktiv { get; private set; }
    [Serializable] public struct Blick { public string name; public Vector3 ort; public Vector2 drehung; public float fov; }
    public static readonly Blick[] BLICKE =
    {
        new() { name = "start", ort = new(25.794f, 1.7f, -81.02f), drehung = new(0, 0), fov = 60 },
        new() { name = "mitte", ort = new(25.2f, 1.7f, -8f), drehung = new(-1, 3), fov = 60 },
        new() { name = "kreuzung", ort = new(23.6f, 1.7f, 20.5f), drehung = new(0, 20), fov = 60 },
        new() { name = "fassade", ort = new(24.5f, 1.7f, -50f), drehung = new(-14, -62), fov = 60 },
        new() { name = "auto", ort = new(25.6f, 1.5f, -69f), drehung = new(4, 14), fov = 42 },
        new() { name = "sued", ort = new(27f, 1.7f, 10f), drehung = new(-2, 184), fov = 60 },
        new() { name = "oben", ort = new(25.8f, 24f, -100f), drehung = new(16, 0), fov = 60 },
        new() { name = "loch", ort = new(27f, 1.7f, -38f), drehung = new(-12, 60), fov = 60 },
        new() { name = "wagen", ort = new(29.5f, 1.6f, 27.5f), drehung = new(2, 30), fov = 60 },
        new() { name = "gekippt", ort = new(26.5f, 1.7f, 79f), drehung = new(2, 0), fov = 60 },
        new() { name = "zimmer", ort = new(26.5f, 1.7f, 0f), drehung = new(-38, 62), fov = 45 },
        new() { name = "gehweg", ort = new(33.2f, 1.7f, -74f), drehung = new(38, 8), fov = 60 },
        new() { name = "wand", ort = new(30.5f, 1.7f, -64f), drehung = new(-6, 78), fov = 65 },
    };
    static string Arg(string n) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Los() { Aktiv = false; if (!FindAnyObjectByType<Rundgang>()) return; if (Arg("-fotos") == null && Arg("-messen") == null && Arg("-vergleich") == null) return; Aktiv = true; new GameObject("Fotograf").AddComponent<Fotograf>(); }

    IEnumerator Start()
    {
        QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; var cam = Camera.main; cam.transform.SetParent(null); var nur = Arg("-nur")?.Split(','); var liste = BLICKE.Where(b => nur == null || nur.Contains(b.name)).ToArray();
        var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); rt.Create(); cam.targetTexture = rt; bool hand = Application.isBatchMode; if (hand) cam.enabled = false; string ordner = Arg("-fotos"), mess = Arg("-messen"); int warte = int.Parse(Arg("-warte") ?? "70"); var zeilen = new List<string>();
        if (ordner != null) Directory.CreateDirectory(ordner);
        void Stell(Blick b) { cam.transform.SetPositionAndRotation(b.ort, Quaternion.Euler(b.drehung.x, b.drehung.y, 0)); cam.fieldOfView = b.fov; }
        // Ohne Fenster zeichnet Unity nicht von selbst (WaitForEndOfFrame kommt nie), dann Bild für Bild von Hand
        IEnumerator Bilder(int n) { for (int i = 0; i < n; i++) { yield return null; if (hand) cam.Render(); } }
        Stell(liste[0]); yield return Bilder(30);
        if (Arg("-vergleich") is string v)
        {
            var h = cam.GetComponent<HDAdditionalCameraData>(); var z = new List<string>(); var ft = new FrameTiming[1];
            IEnumerator Miss(string n) { yield return Bilder(45); double g = 0; int k = 0; for (int i = 0; i < 60; i++) { FrameTimingManager.CaptureFrameTimings(); yield return Bilder(1); if (FrameTimingManager.GetLatestTimings(1, ft) > 0 && ft[0].gpuFrameTime > 0) { g += ft[0].gpuFrameTime; k++; } } z.Add($"{n}: GPU {g / Mathf.Max(1, k):0.00} ms"); }
            foreach (var b in liste)
            {
                Stell(b); yield return Bilder(60); yield return Miss(b.name + " alles an");
                foreach (var f in new[] { FrameSettingsField.SSGI, FrameSettingsField.SSR, FrameSettingsField.Volumetrics, FrameSettingsField.ContactShadows, FrameSettingsField.SSAO, FrameSettingsField.Decals, FrameSettingsField.ShadowMaps, FrameSettingsField.TransparentObjects, FrameSettingsField.Postprocess, FrameSettingsField.OpaqueObjects })
                { bool alt = h.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)f]; h.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)f] = true; h.renderingPathCustomFrameSettings.SetEnabled(f, false); yield return Miss(b.name + " ohne " + f); h.renderingPathCustomFrameSettings.SetEnabled(f, true); h.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)f] = alt; }
            }
            File.WriteAllLines(v, z); liste = new Blick[0];
        }
        foreach (var b in liste)
        {
            Stell(b); yield return Bilder(warte); if (!hand) yield return new WaitForEndOfFrame();
            if (ordner != null) { var t = new Texture2D(1920, 1080, TextureFormat.RGB24, false); var alt = RenderTexture.active; RenderTexture.active = rt; t.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); RenderTexture.active = alt; File.WriteAllBytes(Path.Combine(ordner, b.name + ".png"), t.EncodeToPNG()); Destroy(t); Debug.Log("BILD " + b.name); }
            if (mess != null)
            {
                var dt = new List<float>(); var gpu = new List<double>(); var ft = new FrameTiming[1];
                for (float ende = Time.realtimeSinceStartup + 4; Time.realtimeSinceStartup < ende;) { cam.transform.Rotate(0, Mathf.Sin(Time.time * 2) * .15f, 0, Space.World); FrameTimingManager.CaptureFrameTimings(); yield return null; dt.Add(Time.unscaledDeltaTime * 1000); if (FrameTimingManager.GetLatestTimings(1, ft) > 0 && ft[0].gpuFrameTime > 0) gpu.Add(ft[0].gpuFrameTime); }
                dt.Sort(); var c = CultureInfo.InvariantCulture; string z = string.Format(c, "MESSUNG {0}: {1:0.0} Bilder/s, Mittel {2:0.00} ms, langsamstes 1 % {3:0.00} ms, GPU {4:0.00} ms, {5} Bilder", b.name, 1000 / dt.Average(), dt.Average(), dt[(int)(dt.Count * .99f)], gpu.Count > 0 ? gpu.Average() : 0, dt.Count); zeilen.Add(z); Debug.Log(z);
            }
        }
        if (mess != null) File.WriteAllLines(mess, zeilen.Prepend($"Karte: {SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceType}, {rt.width}×{rt.height}"));
#if UNITY_EDITOR
        UnityEditor.EditorApplication.Exit(0);
#else
        Application.Quit();
#endif
    }
}
