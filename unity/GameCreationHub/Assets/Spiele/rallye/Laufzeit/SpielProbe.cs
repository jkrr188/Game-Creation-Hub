using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Rallye
{
    /// Prüfen ohne Mensch, alles über Startargumente:
    ///   -strecke 0|1|2                welche Prüfung
    ///   -rallyetest <datei>           nur rechnen (Fahrtest.cs)
    ///   -fotos <ordner> [-nur a,b]    Bot fährt, Bilder an festen Stellen (1920 × 1080)
    ///   -messen <datei>               Bot fährt die Prüfung in Echtzeit, Bildzeiten
    ///   -probe <bild.png>             Anzeigen fotografieren, dann Tastatur und Gamepad simulieren
    ///   -vorfuehren                   Bot fährt, bis jemand eine Taste drückt
    public partial class Spiel
    {
        void Probelauf()
        {
            if (Arg("-rallyetest") is { Length: > 0 } t) { File.WriteAllText(t, Fahrtest.Lauf(new WagenWerte())); Ende(); }
            else if (Arg("-fotos") is { Length: > 0 } o) StartCoroutine(Fotos(o)); else if (Arg("-messen") is { Length: > 0 } m) StartCoroutine(Messen(m)); else if (Arg("-probe") is { Length: > 0 } p) StartCoroutine(Probe(p));
        }

        /// Name, Streckenmeter, Kamera. ab != null: feste Kamera neben dem Wagen (rechts, hoch, vor)
        List<(string name, float s, Blick blick, Vector3? ab, float fov)> Blicke()
        {
            var eng = T.Kurven.OrderBy(k => k.radius).First(); var weit = T.Kurven.Where(k => k.grad >= 3 && k.s > 300).First(); var sprung = T.Kuppen.OrderByDescending(k => k.h).First(); float M(Kurve k) => k.s + k.laenge * .55f;
            return new() { ("start", T.Start + 25, Blick.Verfolger, null, 0), ("cockpit", T.Start + 70, Blick.Cockpit, null, 0), ("cockpit-kurve", M(weit), Blick.Cockpit, null, 0), ("cockpit-eng", M(eng), Blick.Cockpit, null, 0), ("verfolger-kurve", M(weit), Blick.Verfolger, null, 0), ("haube", weit.s - 20, Blick.Haube, null, 0), ("weit", eng.s, Blick.Weit, null, 0),
                ("sprung", sprung.s + 9, Blick.Verfolger, new Vector3(5.5f, .9f, 6.5f), 42), ("nah", M(eng), Blick.Verfolger, new Vector3(-3.6f, 1.1f, 4.4f), 40), ("seite", M(weit), Blick.Verfolger, new Vector3(4.6f, 1.0f, .4f), 44), ("panorama", eng.s - 40, Blick.Verfolger, new Vector3(-16, 13, -26), 55), ("leute", T.Kurven.Where(k => k.s > 200 && k.s < T.Ziel - 150).OrderBy(k => k.radius).First() is var lk ? lk.s + lk.laenge * .5f + 4 : 0, Blick.Verfolger, new Vector3(-lk.richtung * 4, 1.5f, 1), 60), ("ziel", T.Ziel - 30, Blick.Verfolger, null, 0) };
        }
        static RenderTexture Ziel1080(Camera c) { var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); rt.Create(); c.targetTexture = rt; return rt; }

        IEnumerator Fotos(string ordner)
        {
            foto = true; Directory.CreateDirectory(ordner); var nur = Arg("-nur")?.Split(','); var rt = Ziel1080(kamera); bool hand = Application.isBatchMode; if (hand) kamera.enabled = false; Time.captureDeltaTime = Fahrwerk.DT; const int ZEIGEN = 50;
            foreach (var v in Blicke().Where(v => nur == null || nur.Contains(v.name)).OrderBy(v => v.s))
            {
                // Erst zählen, wie viele Schritte es bis dorthin sind, dann dieselbe Fahrt noch einmal und das Ende zeigen
                sicht.blick = v.blick; bot = new Bot(f); Los(0); int bis = 0; while (bis < 60 * 300 && f.s < v.s) { f.Schritt(bot.Denk()); bis++; } bot = new Bot(f); Los(0);
                for (int i = 0; i < bis; i++) { Rechne(); if (i < bis - 200) continue; Zeichne(1, Fahrwerk.DT); if (i < bis - ZEIGEN) continue; Fest(v.ab, v.fov); yield return null; if (hand) { ReflectionProbe.UpdateCachedState(); kamera.Render(); } }
                for (int i = 0; i < 10; i++) { Fest(v.ab, v.fov); yield return null; if (hand) { ReflectionProbe.UpdateCachedState(); kamera.Render(); } } if (!hand) yield return new WaitForEndOfFrame(); // Belichtung und Glättung beruhigen
                var t = new Texture2D(1920, 1080, TextureFormat.RGB24, false); var alt = RenderTexture.active; RenderTexture.active = rt; t.ReadPixels(new(0, 0, 1920, 1080), 0, 0); RenderTexture.active = alt; File.WriteAllBytes(Path.Combine(ordner, $"{variante}-{v.name}.png"), t.EncodeToPNG()); Destroy(t); Debug.Log($"BILD {variante}-{v.name} bei {f.s:0} m, {f.Tempo * 3.6f:0} km/h, {(f.luft ? "Luft" : "Boden")}");
            }
            Ende();
        }
        void Fest(Vector3? ab, float fov) { if (ab == null) return; var q = Quaternion.Euler(0, bild.haltung.eulerAngles.y, 0); var o = bild.ort + q * ab.Value; o.y = Mathf.Max(o.y, T.Hoch(o.x, o.z) + .35f); kamera.transform.SetPositionAndRotation(o, Quaternion.LookRotation(bild.ort + Vector3.up * .7f - o)); kamera.fieldOfView = fov; }

        IEnumerator Messen(string datei)
        {
            foto = true; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; Ziel1080(kamera); for (int i = 0; i < 60; i++) { Zeichne(1, .016f); yield return null; } var dt = new List<float>(); var gpu = new List<double>(); var ft = new FrameTiming[1]; rest = 0;
            while (!f.imZiel && dt.Count < 120000) { float d = Mathf.Min(Time.unscaledDeltaTime, .1f); rest += d; while (rest >= Fahrwerk.DT) { rest -= Fahrwerk.DT; Rechne(); } Zeichne(rest / Fahrwerk.DT, d); FrameTimingManager.CaptureFrameTimings(); yield return null; dt.Add(Time.unscaledDeltaTime * 1000); if (FrameTimingManager.GetLatestTimings(1, ft) > 0 && ft[0].gpuFrameTime is > 0 and < 1000) gpu.Add(ft[0].gpuFrameTime); }
            float mittel = dt.Average(); dt.Sort(); string z = string.Format(CultureInfo.InvariantCulture, "MESSUNG {0} {1:0.0} s: {2:0.0} Bilder/s im Mittel, langsamstes 1 % {3:0.0} Bilder/s, GPU {4:0.00} ms, Kontakte {5}, zurückgesetzt {6}, {7}", T.name, f.Gesamtzeit, 1000 / mittel, 1000 / dt[(int)(dt.Count * .99f)], gpu.Count > 0 ? gpu.Average() : 0, f.kontakte, f.resets, SystemInfo.graphicsDeviceName); File.WriteAllText(datei, z); Debug.Log(z); Ende();
        }

        IEnumerator Probe(string datei)
        {
            Application.runInBackground = true; InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; var k = InputSystem.AddDevice<Keyboard>(); var g = InputSystem.AddDevice<Gamepad>(); void Druck(params Key[] t) => InputSystem.QueueStateEvent(k, new KeyboardState(t)); void Gib(float gas, float x) => InputSystem.QueueStateEvent(g, new GamepadState { rightTrigger = gas, leftStick = new(x, 0) });
            var o = new List<string>(); void Pruef(string n, bool ok, float w) => o.Add(FormattableString.Invariant($"PROBE {(ok ? "ok" : "FEHLER")} {n}: {w:0.0}")); string Neben(string zusatz) => Path.GetFullPath(datei).Replace(".png", zusatz + ".png"); float Kurs() { var v = f.Vorn; return Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg; }
            yield return new WaitForSeconds(9); yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Neben("-fahrt")); yield return new WaitForSeconds(.6f); Pruef("Klang (Pegel in %)", klang.pegel > .0004f && klang.spitze < 1, Mathf.Sqrt(klang.pegel) * 100); Pruef("Bot fährt (km/h)", f.Tempo > 5, f.Tempo * 3.6f); Pruef("Beifahrer spricht (Ansagen)", beifahrer.gesprochen > 0, beifahrer.gesprochen);
            // Pause mitten im Satz: Der Beifahrer verstummt, danach kommt der Rest, und die nächste Ansage fällt nicht aus
            for (float t = 0; t < 12 && !beifahrer.Spricht; t += Time.deltaTime) yield return null; int satz = beifahrer.gesprochen; bool mitten = beifahrer.Spricht; Halte(); yield return null; yield return null; bool still = !beifahrer.Toent; float s0 = f.s; yield return new WaitForSeconds(3); bool steht = Mathf.Abs(f.s - s0) < .1f && beifahrer.gesprochen == satz && beifahrer.Spricht; pause = false; yield return null; yield return null; bool weiter = beifahrer.Toent;
            Pruef("Pause mitten in der Ansage: still, danach geht der Satz weiter", mitten && still && steht && weiter, (mitten ? 1000 : 0) + (still ? 100 : 0) + (steht ? 10 : 0) + (weiter ? 1 : 0)); for (float t = 0; t < 15 && beifahrer.gesprochen == satz; t += Time.deltaTime) yield return null; Pruef("Nach der Pause kommt die nächste Ansage", beifahrer.gesprochen > satz, beifahrer.gesprochen);
            Menue(); yield return new WaitForSeconds(1.2f); ScreenCapture.CaptureScreenshot(Neben("-menue")); yield return new WaitForSeconds(.5f); Druck(Key.Enter); yield return null; yield return null; Druck(); Pruef("Enter startet den Countdown", phase == Phase.Countdown, start); yield return new WaitForSeconds(3.3f);
            Druck(Key.W); yield return new WaitForSeconds(2f); Pruef("Taste W gibt Gas (km/h)", f.Tempo > 8, f.Tempo * 3.6f); float y = Kurs(); Druck(Key.W, Key.D); yield return new WaitForSeconds(.4f); Pruef("Taste D lenkt nach rechts (Grad)", Mathf.DeltaAngle(y, Kurs()) > 1.5f, Mathf.DeltaAngle(y, Kurs())); float v0 = f.Tempo; Druck(Key.S); yield return new WaitForSeconds(.5f); Pruef("Taste S bremst (km/h)", f.Tempo < v0 - 2, f.Tempo * 3.6f);
            Druck(Key.R); yield return new WaitForSeconds(.2f); Druck(); Pruef("Taste R setzt zurück (Strafe s)", f.strafe >= 3 && Mathf.Abs(f.quer) < 1.5f, f.strafe); var alt = sicht.blick; Druck(Key.C); yield return null; yield return null; Druck(); Pruef("Taste C wechselt die Kamera", sicht.blick != alt, (int)sicht.blick); Druck(Key.F2); yield return null; yield return null; Druck(); Pruef("F2 öffnet Regler", regler, regler ? 1 : 0); yield return new WaitForSeconds(.3f); ScreenCapture.CaptureScreenshot(Neben("-regler")); yield return new WaitForSeconds(.4f); regler = false;
            Los(0); Gib(1, 0); yield return new WaitForSeconds(2f); Pruef("Gamepad gibt Gas (km/h)", f.Tempo > 8, f.Tempo * 3.6f); y = Kurs(); Gib(1, -1); yield return new WaitForSeconds(.4f); Pruef("Gamepad lenkt nach links (Grad)", Mathf.DeltaAngle(y, Kurs()) < -1.5f, Mathf.DeltaAngle(y, Kurs())); Gib(0, 0);
            // Ergebnis-Tafel: kurz vor das Ziel setzen und hineinfahren. Gespeichert wird dabei nichts
            bot = new Bot(f); f.Setze(T.Ziel - 40, 20); f.zwischen.Clear(); f.zwischen.Add(41); f.zwischen.Add(83); yield return new WaitForSeconds(5.5f); Pruef("Ergebnis erscheint", phase == Phase.Ergebnis, ergebnis.punkte); ScreenCapture.CaptureScreenshot(Neben("-ergebnis")); yield return new WaitForSeconds(.5f); foreach (var z in o) Debug.Log(z); File.WriteAllLines(Path.ChangeExtension(datei, ".txt"), o); Ende();
        }
        static void Ende()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#else
            Application.Quit();
#endif
        }
    }
}
