using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Sternensprung
{
    /// Prüfen ohne Mensch, alles über Startargumente:
    ///   -level inseln|wolken|turm|finale   womit es losgeht
    ///   -fotos <ordner> [-nur a,b]         der Bot spielt alle Level, Bilder an festen Stellen (1920 × 1080), dazu Menü und Nahaufnahmen von Pip
    ///   -messen <datei>                    der Bot spielt alle Level in Echtzeit, Bildzeiten je Level
    ///   -probe <bild.png>                  Anzeigen fotografieren, Tastatur und Gamepad nachspielen; Prüfzeilen in <bild>.txt
    ///   -vorfuehren                        der Bot spielt das gewählte Level
    public partial class Spiel
    {
        void Probelauf()
        {
            if (Arg("-fotos") is { Length: > 0 } o) StartCoroutine(Fotos(o));
            else if (Arg("-messen") is { Length: > 0 } m) StartCoroutine(Messen(m));
            else if (Arg("-probe") is { Length: > 0 } p) StartCoroutine(Probe(p));
            else if (Arg("-vorfuehren") != null) Vorspielen();
        }
        static RenderTexture Ziel1080(Camera c)
        {
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.Create(); c.targetTexture = rt; return rt;
        }

        IEnumerator Fotos(string ordner)
        {
            bild = true; Directory.CreateDirectory(ordner);
            var nur = Arg("-nur")?.Split(','); var rt = Ziel1080(kamera); bool hand = Application.isBatchMode;
            if (hand) kamera.enabled = false;
            Time.captureDeltaTime = Held.DT;
            bool Will(string n) => nur == null || nur.Any(x => n.Contains(x));
            IEnumerator Warte(int n, Action je) { for (int i = 0; i < n; i++) { je?.Invoke(); yield return null; if (hand) kamera.Render(); } }
            for (int l = 0; l < level.Length; l++)
            {
                string id = level[l].id;
                if (Arg("-level") is { Length: > 0 } eins && eins != id) continue;
                Waehle(l);
                if (Will(id + "-start"))
                {
                    yield return Warte(70, () => { for (int k = 0; k < 1; k++) Rechne(); Zeichne(1, Held.DT); });
                    Knips(rt, ordner, id + "-start");
                }
                Vorspielen(); int alle = vorspiel.Count - 45; var stellen = Stellen(vorspiel, alle);
                for (int s = 0; s < stellen.Count; s++)
                {
                    var (name, bei) = stellen[s];
                    if (!Will($"{id}-{name}")) continue;
                    while (vorspielBei < bei - 60 && !lauf.fertig) { Rechne(); Zeichne(1, Held.DT); }
                    yield return Warte(Mathf.Max(1, bei - vorspielBei), () => { Rechne(); Zeichne(1, Held.DT); });
                    if (name.StartsWith("nah"))
                    {
                        // vor der Figur, leicht von unten
                        var p = pip.transform; var ort = p.position + p.rotation * new Vector3(1.1f, .8f, 2.6f);
                        yield return Warte(6, () => { kamera.transform.SetPositionAndRotation(ort, Quaternion.LookRotation(p.position + Vector3.up * .75f - ort)); kamera.fieldOfView = 38; });
                    }
                    Knips(rt, ordner, $"{id}-{name}");
                }
            }
            Ende();
        }
        /// Sieben Stellen gleichmäßig über den Lauf, dazu eine Nahaufnahme im Laufen und eine im Sprung
        static List<(string, int)> Stellen(List<Eingabe> e, int alle)
        {
            var o = new List<(string, int)>();
            for (int i = 0; i < 7; i++) o.Add(((i + 1).ToString(), 40 + (alle - 60) * (i + 1) / 8));
            int sprung = e.FindIndex(alle / 3, x => x.springen);
            o.Add(("nah-lauf", 45)); if (sprung > 0) o.Add(("nah-sprung", sprung + 14));
            return o.OrderBy(x => x.Item2).ToList();
        }
        void Knips(RenderTexture rt, string ordner, string name)
        {
            var t = new Texture2D(1920, 1080, TextureFormat.RGB24, false); var alt = RenderTexture.active;
            RenderTexture.active = rt; t.ReadPixels(new(0, 0, 1920, 1080), 0, 0); RenderTexture.active = alt;
            File.WriteAllBytes(Path.Combine(ordner, name + ".png"), t.EncodeToPNG()); Destroy(t);
            var p = lauf.held.pos;
            Debug.Log(FormattableString.Invariant($"BILD {name} bei {p.x:0.0}/{p.y:0.0}/{p.z:0.0}, {lauf.sterne} Sterne, {(lauf.held.amBoden ? "Boden" : "Luft")}"));
        }

        IEnumerator Messen(string datei)
        {
            bild = true; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; Ziel1080(kamera);
            var zeilen = new List<string>(); var ft = new FrameTiming[1];
            for (int l = 0; l < level.Length; l++)
            {
                Waehle(l); Vorspielen();
                for (int i = 0; i < 90; i++) { Zeichne(1, .016f); yield return null; }
                var dt = new List<float>(); var gpu = new List<double>();
                while (!lauf.fertig && dt.Count < 60000 && vorspielBei < vorspiel.Count)
                {
                    Laufe(Mathf.Min(Time.unscaledDeltaTime, .1f)); FrameTimingManager.CaptureFrameTimings();
                    yield return null;
                    dt.Add(Time.unscaledDeltaTime * 1000);
                    if (FrameTimingManager.GetLatestTimings(1, ft) > 0 && ft[0].gpuFrameTime is > 0 and < 1000) gpu.Add(ft[0].gpuFrameTime);
                }
                float mittel = dt.Average(); dt.Sort();
                zeilen.Add(string.Format(CultureInfo.InvariantCulture, "MESSUNG {0} {1:0.0} s: {2:0.0} Bilder/s im Mittel, langsamstes 1 % {3:0.0} Bilder/s, GPU {4:0.00} ms, {5}, Portal {6}", level[l].name, lauf.zeit,
                    1000 / mittel, 1000 / dt[Mathf.Min(dt.Count - 1, (int)(dt.Count * .99f))], gpu.Count > 0 ? gpu.Average() : 0, SystemInfo.graphicsDeviceName, lauf.fertig ? "erreicht" : "NICHT erreicht"));
                Debug.Log(zeilen[^1]);
            }
            File.WriteAllLines(datei, zeilen); Ende();
        }

        IEnumerator Probe(string datei)
        {
            Application.runInBackground = true; InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var k = InputSystem.AddDevice<Keyboard>(); var g = InputSystem.AddDevice<Gamepad>(); var o = new List<string>();
            void Druck(params Key[] t) => InputSystem.QueueStateEvent(k, new KeyboardState(t));
            void Pruef(string n, bool ok, float w) { o.Add(FormattableString.Invariant($"PROBE {(ok ? "ok" : "FEHLER")} {n}: {w:0.00}")); Debug.Log(o[^1]); }
            void Schuss(string zusatz) => ScreenCapture.CaptureScreenshot(Path.GetFullPath(datei).Replace(".png", zusatz + ".png"));
            WaitForSeconds S(float s) => new(s);
            IEnumerator Tipp(Key t) { Druck(t); yield return null; yield return null; Druck(); yield return null; }
            yield return S(2); Schuss("-menue"); yield return S(.5f);
            Pruef("Musik (Pegel in %)", klang.pegel > 1e-6f && klang.spitze < 1, Mathf.Sqrt(klang.pegel) * 100);
            int alt = nr; yield return Tipp(Key.RightArrow); Pruef("Pfeil wählt das nächste Level", nr != alt, nr); yield return Tipp(Key.LeftArrow);
            yield return S(.3f); yield return Tipp(Key.Enter); Pruef("Enter startet den Lauf", phase == Phase.Lauf, (int)phase); yield return S(.5f);
            var a = lauf.held.pos; Druck(Key.W); yield return S(.35f); Druck(); Pruef("W läuft nach vorn (m)", lauf.held.pos.z - a.z > 1, lauf.held.pos.z - a.z);
            yield return S(.4f); Los(); yield return S(.3f); a = lauf.held.pos; Druck(Key.D); yield return S(.3f); Druck(); Pruef("D läuft nach rechts (m)", lauf.held.pos.x - a.x > .8f, lauf.held.pos.x - a.x);
            Los(); yield return S(.3f); a = lauf.held.pos; float hoch = 0; Druck(Key.Space); for (float t = 0; t < .4f; t += Time.deltaTime) { hoch = Mathf.Max(hoch, lauf.held.pos.y - a.y); yield return null; } Druck();
            Pruef("Leertaste springt (m)", hoch > 1.8f, hoch); yield return null; yield return null; int sp = lauf.held.luftSpruenge; Druck(Key.Space); yield return null; yield return S(.05f); Druck();
            Pruef("noch einmal = Doppelsprung", lauf.held.luftSpruenge < sp || lauf.held.salto >= 0, lauf.held.luftSpruenge); yield return S(.1f); yield return Tipp(Key.C); Pruef("C stampft", lauf.held.stampf > 0 || lauf.held.amBoden, lauf.held.stampf);
            yield return S(.8f); yield return Tipp(Key.LeftShift); Pruef("Umschalt = Dash (m/s)", lauf.held.Laufen > 9, lauf.held.Laufen); yield return S(.3f);
            Schuss("-spiel"); yield return S(.4f); Los(); yield return S(.3f);
            a = lauf.held.pos; InputSystem.QueueStateEvent(g, new GamepadState { leftStick = new(0, 1) }); yield return S(.35f); InputSystem.QueueStateEvent(g, new GamepadState()); Pruef("Gamepad läuft (m)", lauf.held.pos.z - a.z > 1, lauf.held.pos.z - a.z);
            yield return S(.4f); InputSystem.QueueStateEvent(g, new GamepadState().WithButton(GamepadButton.South)); yield return S(.15f); InputSystem.QueueStateEvent(g, new GamepadState()); Pruef("Gamepad springt (m)", !lauf.held.amBoden, lauf.held.pos.y - a.y);
            yield return S(.8f); yield return Tipp(Key.Escape); Pruef("Esc macht Pause", pause, pause ? 1 : 0); yield return S(.2f); Schuss("-pause"); yield return S(.4f); yield return Tipp(Key.Escape);
            yield return Tipp(Key.F2); Pruef("F2 öffnet die Regler", regler, regler ? 1 : 0); yield return S(.2f); Schuss("-regler"); yield return S(.4f); regler = false;
            // Absturz, Checkpoint, dann der Bot bis zum Portal
            lauf.held.Setze(new Vector3(60, level[nr].tief + 1, 0), 0); yield return S(1.4f); Pruef("Absturz führt zurück an den Start (m)", !lauf.tot && lauf.stuerze == 1 && (lauf.held.pos - level[nr].start).magnitude < 1, lauf.stuerze);
            Vorspielen(); float bis = Time.realtimeSinceStartup + 70; while (!lauf.fertig && Time.realtimeSinceStartup < bis) yield return null; Pruef("Bot erreicht das Portal (s)", lauf.fertig && lauf.stuerze == 0, lauf.zeit);
            yield return S(4.5f); Schuss("-ergebnis"); yield return S(.6f);
            File.WriteAllLines(Path.ChangeExtension(datei, ".txt"), o); Ende();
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
