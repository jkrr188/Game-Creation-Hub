using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Derby
{
    /// Prüfen ohne Mensch, alles über Startargumente:
    ///   -stufe 0|1|2                  Schwierigkeit
    ///   -fotos <ordner> [-nur a,b]    Computer spielt, Bilder an festen Zeitpunkten (1920 × 1080, ohne Anzeigen)
    ///   -messen <datei> [-tribuene]   Computer spielt 60 s in Echtzeit, Bildzeiten; mit -tribuene 25 s dicht vor den Leuten
    ///   -probe <bild.png>             Anzeigen fotografieren, dann Tastatur, Maus und Gamepad simulieren, Ergebnis als .txt
    ///   -vorfuehren                   Computer spielt, bis jemand eine Taste drückt
    public partial class Spiel
    {
        void Probelauf()
        {
            if (Arg("-fotos") is { Length: > 0 } o) StartCoroutine(Fotos(o));
            else if (Arg("-messen") is { Length: > 0 } m) StartCoroutine(Messen(m));
            else if (Arg("-probe") is { Length: > 0 } p) StartCoroutine(Probe(p));
        }

        static RenderTexture Ziel1080(Camera c)
        {
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.Create();
            c.targetTexture = rt;
            return rt;
        }

        struct Foto
        {
            public string name;
            /// Wann: erst wenn wahr, frühestens ab Sekunde
            public Func<Gefecht, bool> wenn;
            public float ab;
            public Blick blick;
            /// Feste Kamera neben dem Wagen (rechts, hoch, vor), sonst die Spielkamera
            public Vector3? neben;
            public float fov;
            /// Statt des Spielers einen anderen Wagen zeigen
            public Func<Gefecht, Wagen> auf;
            /// So viele Bilder danach noch weiterlaufen, damit Feuer und Funken stehen
            public int nach;
        }
        static readonly Foto[] FOTOS =
        {
            new Foto { name = "start", wenn = _ => true, ab = 1, blick = Blick.Verfolger },
            new Foto { name = "nah", wenn = _ => true, ab = 1.6f, neben = new Vector3(3.7f, 1.25f, 4.1f), fov = 42 },
            new Foto { name = "cockpit", wenn = g => g.Lebende > 0, ab = 4, blick = Blick.Cockpit },
            new Foto { name = "ramme", wenn = g => g.neu.Any(e => e.was == Was.Ramm && e.kraft > 11 && e.wagen.spieler), ab = 5, blick = Blick.Verfolger, nach = 6 },
            new Foto { name = "explosion", wenn = g => g.neu.Any(e => e.was == Was.Explosion && (e.ort - g.ich.f.p).magnitude < 26), ab = 9, blick = Blick.Verfolger, nach = 9 },
            new Foto { name = "gegner", wenn = g => g.wagen.Any(w => !w.spieler && w.lebt && !w.einfahrt && (w.f.p - g.ich.f.p).magnitude < 16), ab = 14, neben = new Vector3(-3.6f, 2.6f, 6.2f), fov = 55, auf = g => g.wagen.Where(w => !w.spieler && w.lebt && !w.einfahrt).OrderBy(w => (w.f.p - g.ich.f.p).sqrMagnitude).FirstOrDefault() },
            new Foto { name = "oben", wenn = g => g.Lebende > 2, ab = 20, blick = Blick.Oben },
            new Foto { name = "boss", wenn = g => g.wagen.Any(w => w.boss && w.lebt && !w.einfahrt && (w.f.p - g.ich.f.p).magnitude < 24), ab = 25, neben = new Vector3(-4.2f, 2.0f, 8.5f), fov = 50, nach = 2, auf = g => g.wagen.FirstOrDefault(w => w.boss) },
            new Foto { name = "panorama", wenn = _ => true, ab = 30, neben = new Vector3(-16, 14, -24), fov = 58 },
        };

        IEnumerator Fotos(string ordner)
        {
            foto = true;
            Directory.CreateDirectory(ordner);
            var nur = Arg("-nur")?.Split(',');
            var rt = Ziel1080(kamera);
            bool hand = Application.isBatchMode; // ohne Fenster zeichnet Unity nicht von selbst. Die Kamera bleibt an: Ohne Camera.main zeigt sich das Publikum nicht
            Time.captureDeltaTime = Gefecht.DT;
            regeln.stufe = 0;
            foreach (var f in FOTOS.Where(f => nur == null || nur.Contains(f.name)))
            {
                sicht.blick = f.blick;
                sicht.Neu();
                int warte = f.nach + 1, still = 0;
                bool da = false;
                // Zwei Minuten Spielzeit reichen für jeden Moment, sonst kommt das Bild trotzdem
                float grenze = G.zeit + 120;
                while (warte > 0)
                {
                    Rechne();
                    if (G.ich.lebt) G.ich.leben = Mathf.Max(G.ich.leben, 60);
                    if (!da && (G.zeit > grenze || G.zeit >= f.ab && f.wenn(G))) da = true;
                    if (da) warte--;
                    Zeichne(1, Gefecht.DT);
                    if (f.neben != null) Fest(f.neben.Value, f.fov, f.auf?.Invoke(G) ?? G.ich);
                    // Vor dem Moment nur jedes vierte Bild zeichnen, sonst dauert es ewig
                    if (!da && ++still % 4 != 0 && G.zeit > 3) continue;
                    yield return null;
                    if (hand) kamera.Render();
                }
                // Stehen lassen, bis Belichtung und Glättung ruhig sind
                for (int i = 0; i < 12; i++)
                {
                    Time.captureDeltaTime = .0001f;
                    yield return null;
                    if (hand) kamera.Render();
                }
                Time.captureDeltaTime = Gefecht.DT;
                if (!hand) yield return new WaitForEndOfFrame();
                var t = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                var alt = RenderTexture.active;
                RenderTexture.active = rt;
                t.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                RenderTexture.active = alt;
                File.WriteAllBytes(Path.Combine(ordner, f.name + ".png"), t.EncodeToPNG());
                Destroy(t);
                Debug.Log($"BILD {f.name} bei {G.zeit:0.0} s, Welle {G.welle}, {G.Lebende} Gegner, {G.ich.f.Tempo * 3.6f:0} km/h");
            }
            Beenden();
        }
        void Fest(Vector3 ab, float fov, Wagen wen)
        {
            var s = bilder[wen].zeig;
            var q = Quaternion.Euler(0, s.haltung.eulerAngles.y, 0);
            var o = s.ort + q * ab;
            float r = new Vector2(o.x, o.z).magnitude, R = arena.halbmesser - 1;
            if (r > R) { o.x *= R / r; o.z *= R / r; }
            o.y = Mathf.Max(o.y, G.F.Hoch(o.x, o.z) + .4f);
            kamera.transform.SetPositionAndRotation(o, Quaternion.LookRotation(s.ort + Vector3.up * .7f - o));
            kamera.fieldOfView = fov;
        }

        IEnumerator Messen(string datei)
        {
            foto = true;
            bool hand = Application.isBatchMode; // ohne Fenster von Hand zeichnen, sonst misst man nur die Rechenzeit
            if (!hand) QualitySettings.vSyncCount = 0; // ohne Fenster gibt es nichts zu takten, das Umschalten stürzt dort ab
            Application.targetFrameRate = -1;
            Ziel1080(kamera);
            regeln.stufe = 2; // viele Gegner auf einmal
            for (int i = 0; i < 90; i++) { vorrat.Fuelle(); Zeichne(1, .016f); yield return null; }
            var dt = new List<float>();
            var gpu = new List<double>();
            var ft = new FrameTiming[1];
            int hoechstens = 0;
            bool dicht = Arg("-tribuene") != null;
            while (G.zeit < (dicht ? 25 : 60))
            {
                float d = Mathf.Min(Time.unscaledDeltaTime, .1f);
                rest += d;
                vorrat.Fuelle();
                while (rest >= Gefecht.DT)
                {
                    rest -= Gefecht.DT;
                    Rechne();
                    if (G.ich.lebt) G.ich.leben = 100;
                }
                Zeichne(rest / Gefecht.DT, d);
                if (dicht)
                {   // dicht vor der Osttribüne hin und her, Blick auf die Leute
                    kamera.transform.SetPositionAndRotation(new Vector3(53, 1.7f, Mathf.Sin(G.zeit * .5f) * 13), Quaternion.Euler(-9, 90 + Mathf.Sin(G.zeit * .8f) * 35, 0));
                    kamera.fieldOfView = 62;
                }
                hoechstens = Mathf.Max(hoechstens, G.wagen.Count);
                if (hand) kamera.Render();
                FrameTimingManager.CaptureFrameTimings();
                yield return null;
                dt.Add(Time.unscaledDeltaTime * 1000);
                if (FrameTimingManager.GetLatestTimings(1, ft) > 0 && ft[0].gpuFrameTime is > 0 and < 1000) gpu.Add(ft[0].gpuFrameTime);
            }
            float mittel = dt.Average();
            dt.Sort();
            string z = string.Format(CultureInfo.InvariantCulture,
                "MESSUNG Schrott-Derby {0:0} s: {1:0.0} Bilder/s im Mittel, langsamstes 1 % {2:0.0} Bilder/s, GPU {3:0.00} ms, bis {4} Wagen, Welle {5}, {6}",
                G.zeit, 1000 / mittel, 1000 / dt[(int)(dt.Count * .99f)], gpu.Count > 0 ? gpu.Average() : 0, hoechstens, G.welle, SystemInfo.graphicsDeviceName);
            File.WriteAllText(datei, z);
            Debug.Log(z);
            Beenden();
        }

        IEnumerator Probe(string datei)
        {
            Application.runInBackground = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var k = InputSystem.AddDevice<Keyboard>();
            var p = InputSystem.AddDevice<Gamepad>();
            void Druck(params Key[] t) => InputSystem.QueueStateEvent(k, new KeyboardState(t));
            void Gib(float gas, float x) => InputSystem.QueueStateEvent(p, new GamepadState { rightTrigger = gas, leftStick = new Vector2(x, 0) });
            string Neben(string zusatz) => Path.GetFullPath(datei).Replace(".png", zusatz + ".png");
            var o = new List<string>();
            void Pruef(string n, bool ok, float w) => o.Add(FormattableString.Invariant($"PROBE {(ok ? "ok" : "FEHLER")} {n}: {w:0.0}"));

            yield return new WaitForSeconds(12);
            ScreenCapture.CaptureScreenshot(Neben("-gefecht"));
            yield return new WaitForSeconds(.5f);
            Pruef("Computer fährt und trifft (Geräusche)", klang.gespielt > 5, klang.gespielt);
            Pruef("Motor klingt (Pegel in %)", klang.motor.pegel > .0002f && klang.motor.spitze < 1, Mathf.Sqrt(klang.motor.pegel) * 100);
            Pruef("Gegner haben eigene Motoren (gerade zu hören)", klang.GegnerZuHoeren > 0, klang.GegnerZuHoeren);
            Pruef("Alle Fässer und Kisten verbunden", dinge.Count == G.dinge.Count, dinge.Count);
            Pruef("Jeder Wagen hat ein Modell", bilder.Values.All(b => b.bild), bilder.Count);
            Menue();
            yield return new WaitForSeconds(1.5f);
            ScreenCapture.CaptureScreenshot(Neben("-menue"));
            yield return new WaitForSeconds(.5f);
            knopf = 0;
            Druck(Key.Enter);
            yield return null;
            yield return null;
            Druck();
            Pruef("Enter startet das Gefecht", phase == Phase.Gefecht && bot == null, G.zeit);
            sicht.blick = Blick.Verfolger;
            Druck(Key.W);
            yield return new WaitForSeconds(1.2f);
            Pruef("W gibt Gas (km/h)", G.ich.f.Tempo > 6, G.ich.f.Tempo * 3.6f);
            float y = G.ich.f.Yaw;
            Druck(Key.W, Key.D);
            yield return new WaitForSeconds(.5f);
            Pruef("D lenkt nach rechts (Grad)", Mathf.DeltaAngle(y, G.ich.f.Yaw) > 4, Mathf.DeltaAngle(y, G.ich.f.Yaw));
            y = G.ich.f.Yaw;
            Druck(Key.W, Key.A, Key.Space);
            yield return new WaitForSeconds(.5f);
            Pruef("Handbremse reißt herum (Grad)", Mathf.DeltaAngle(y, G.ich.f.Yaw) < -20, Mathf.DeltaAngle(y, G.ich.f.Yaw));
            int schuss = klang.gespielt;
            Druck(Key.LeftShift);
            yield return new WaitForSeconds(.6f);
            Pruef("Shift feuert das MG (Geräusche)", klang.gespielt > schuss + 3, klang.gespielt - schuss);
            int r = G.ich.raketen;
            Druck(Key.E);
            yield return new WaitForSeconds(.2f);
            Druck();
            Pruef("E schießt eine Rakete", G.ich.raketen == r - 1, G.ich.raketen);
            Druck(Key.RightArrow);
            yield return new WaitForSeconds(.4f);
            Druck();
            Pruef("Pfeil schwenkt das Ziel (Grad)", zielWinkel > 15, zielWinkel);
            for (int i = 0; i < 2; i++)
            {
                Druck(Key.C);
                yield return null;
                yield return null;
                Druck();
                yield return new WaitForSeconds(.6f);
                ScreenCapture.CaptureScreenshot(Neben("-" + sicht.blick.ToString().ToLowerInvariant()));
                yield return new WaitForSeconds(.3f);
            }
            Pruef("C wechselt die Kamera", sicht.blick == Blick.Oben, (int)sicht.blick);
            Druck(Key.Escape);
            yield return null;
            yield return null;
            Druck();
            Pruef("Esc hält an", pause, Time.timeScale);
            yield return new WaitForSecondsRealtime(.3f);
            ScreenCapture.CaptureScreenshot(Neben("-pause"));
            yield return new WaitForSecondsRealtime(.3f);
            Los();
            sicht.blick = Blick.Verfolger;
            Gib(1, 0);
            yield return new WaitForSeconds(1.2f);
            Pruef("Gamepad gibt Gas (km/h)", G.ich.f.Tempo > 6, G.ich.f.Tempo * 3.6f);
            y = G.ich.f.Yaw;
            Gib(1, -1);
            yield return new WaitForSeconds(.5f);
            Gib(0, 0);
            Pruef("Gamepad lenkt nach links (Grad)", Mathf.DeltaAngle(y, G.ich.f.Yaw) < -4, Mathf.DeltaAngle(y, G.ich.f.Yaw));
            // Ergebnis-Tafel. bot gesetzt = es wird nichts gespeichert
            bot = new Pruefer(G);
            G.Schaden(G.ich, 999, null, false);
            foreach (var e in G.neu.ToArray()) if (e.was == Was.Spielende) Melde(e);
            yield return new WaitForSecondsRealtime(3.2f);
            Pruef("Ergebnis erscheint", phase == Phase.Ende, G.punkte);
            ScreenCapture.CaptureScreenshot(Neben("-ergebnis"));
            yield return new WaitForSecondsRealtime(.6f);
            foreach (var z in o) Debug.Log(z);
            File.WriteAllLines(Path.ChangeExtension(datei, ".txt"), o);
            Beenden();
        }

        static void Beenden()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#else
            Application.Quit();
#endif
        }
    }
}
