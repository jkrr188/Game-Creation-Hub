using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Mx;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// Bilder, Messung und Programm-Probe (Startschalter siehe Motocross.cs)
public partial class Motocross
{
    // ---------- Bilder an festen Stellen ----------
    /// Kamera: ab = fester Abstand (rechts, hoch, vor) bei fov > 0 · fov 0 = Verfolger · fov −1 = Ego
    struct Blick { public string name; public float s, fov; public Vector3 ab; }

    List<Blick> Blicke()
    {
        // Namen der Sprünge gelten nur für eine Strecke, Rollen für alle (siehe Streckenplan)
        float Bei(string rolle, float m) => T.Rolle(rolle).s + m;
        float kurve = T.pts.First(p => p.k != 0).s;
        var o = new List<Blick>();
        void Neu(string name, float s, float fov = 0, Vector3 ab = default) => o.Add(new Blick { name = name, s = s, fov = fov, ab = ab });
        Neu("start", T.Start + 14);
        Neu("sprung", Bei("tisch", 25), 42, new(7.5f, .2f, 5.5f));
        Neu("strecke", Bei("tisch", -8));
        Neu("anlieger", kurve + 16, 45, new(-5, 1.6f, 6));
        Neu("nah", T.Start + 34, 42, new(2.4f, .9f, 1.3f));
        Neu("landung", Bei("weit", 62));
        Neu("wellen", Bei("wellen", 12), 45, new(4.2f, .9f, 1.5f));
        Neu("sturz", Bei("klippe", 60), 62, new(6, 2.2f, 4));
        Neu("oben", Bei("erster", 26), 55, new(-26, 22, -34));
        Neu("hinten", T.Start + 30, 50, new(-1.6f, 1.5f, -2.6f));
        Neu("ego-ebene", Bei("gross", -22), -1);
        Neu("ego-sprung", Bei("klippe", 38), -1);
        Neu("ego-landung", Bei("klippe", 72), -1);
        Neu("ego-kurve", kurve + 20, -1);
        Neu("ego-wheelie", Bei("weit", -4), -1);
        Neu("ego-whip", Bei("tisch", 44), -1);
        Neu("whip", Bei("tisch", 44), 46, new(5.5f, .4f, 6.5f));
        return o;
    }

    RenderTexture Leinwand()
    {
        var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        rt.Create();
        kamera.targetTexture = rt;
        return rt;
    }
    IEnumerator Fotos(string ordner)
    {
        const int BILDER = 50;
        Directory.CreateDirectory(ordner);
        var nur = Arg("-nur")?.Split(',');
        var rt = Leinwand();
        bool hand = Application.isBatchMode;
        if (hand) kamera.enabled = false;
        Time.captureDeltaTime = Fahrwerk.DT;
        foreach (var v in Blicke().Where(v => nur == null || nur.Contains(v.name)).OrderBy(v => v.s))
        {
            kam.ego = v.fov < 0;
            // Erst im Kopf bis zur Stelle fahren und die Schritte zählen, dann noch einmal mit Bild
            NeuFuerBild();
            int bis = 0;
            while (bis < 7200 && b.prog < v.s) { b.Schritt(bot.Denk()); bis++; }
            NeuFuerBild();
            for (int i = 0; i < bis; i++)
            {
                eingriff = i > bis - 80 ? Kunststueck(v.name) : null;
                Rechne();
                if (v.name == "sturz" && i == bis - 32) b.Stuerzen("schief");
                if (i <= bis - BILDER)
                {
                    bild = nun;
                    if (i <= bis - 200) continue;
                    rad.Zeige(bild, Fahrwerk.DT);
                    fahrer.ego = kam.ego;
                    fahrer.Zeige(bild, Fahrwerk.DT);
                    kam.Zeige(bild, Fahrwerk.DT, false);
                    continue;
                }
                Zeichne(1, Fahrwerk.DT);
                Fest(v);
                yield return null;
                if (hand) kamera.Render();
            }
            // Steht das Bild, behielte die Haut sonst die letzte Bewegung und verwischte
            var haut = fahrer.GetComponentsInChildren<SkinnedMeshRenderer>();
            foreach (var r in haut) r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            for (int i = 0; i < 10; i++) // Belichtung und Glättung beruhigen
            {
                Fest(v);
                yield return null;
                if (hand) kamera.Render();
            }
            foreach (var r in haut) r.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
            if (!hand) yield return new WaitForEndOfFrame();
            Schreibe(rt, Path.Combine(ordner, v.name + ".png"));
            Debug.Log($"BILD {v.name} bei {b.s:0} m, {b.tempo * 3.6f:0} km/h, {(b.boden ? "Boden" : "Luft")}");
        }
        eingriff = null;
        Ende();
    }
    void NeuFuerBild()
    {
        b.Neustart();
        feld?.Neustart();
        rennen.Neustart();
        FliegenderStart();
        vor = nun = bild = Lage.Von(b);
        kam.Springe(bild, b.yaw);
        bot = new Bot(b);
    }
    Func<Steuer, Steuer> Kunststueck(string name)
    {
        if (name.EndsWith("whip")) return e => { if (!b.boden) e.lenken = 1; return e; };
        if (name == "ego-wheelie") return e => { e.zurueck = true; e.gas = 1; return e; };
        return null;
    }
    void Fest(Blick v) { if (v.fov > 0) kam.Fest(bild, v.ab, v.fov); }
    static void Schreibe(RenderTexture rt, string datei)
    {
        var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        var alt = RenderTexture.active;
        RenderTexture.active = rt;
        t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        RenderTexture.active = alt;
        File.WriteAllBytes(datei, t.EncodeToPNG());
        Destroy(t);
    }

    // ---------- Bildrate ----------
    IEnumerator Messen(string datei)
    {
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        var rt = Leinwand();
        Abschalten(Arg("-aus") ?? "");
        for (int i = 0; i < 60; i++) yield return null; // Belichtung und Laden abwarten
        if (!float.TryParse(Arg("-dauer"), NumberStyles.Float, CultureInfo.InvariantCulture, out float dauer)) dauer = 1e9f;
        float ab = Time.time;
        var dt = new List<float>();
        var gpu = new List<double>();
        var ft = new FrameTiming[1];
        bool fertig = false;
        b.Runde += _ => fertig = true;
        // Update läuft mit und rechnet das Spiel, hier wird nur gemessen
        while (!fertig && dt.Count < 60000 && Time.time - ab < dauer)
        {
            FrameTimingManager.CaptureFrameTimings();
            yield return null;
            dt.Add(Time.unscaledDeltaTime * 1000);
            if (FrameTimingManager.GetLatestTimings(1, ft) > 0 && ft[0].gpuFrameTime > 0) gpu.Add(ft[0].gpuFrameTime);
        }
        float mittel = dt.Average();
        dt.Sort();
        string z = string.Format(CultureInfo.InvariantCulture,
            "MESSUNG Runde {0:0.0} s: {1:0.0} Bilder/s im Mittel, langsamstes 1 % {2:0.0} Bilder/s, GPU {3:0.00} ms, {4} Bilder, Stürze {5}, {6}, {7}×{8}, {9} Gegner auf {10}",
            b.letzteRunde, 1000 / mittel, 1000 / dt[(int)(dt.Count * .99f)], gpu.Count > 0 ? gpu.Average() : 0, dt.Count, b.stuerze,
            SystemInfo.graphicsDeviceName, rt.width, rt.height, feld?.alle.Count ?? 0, T.id);
        File.WriteAllText(datei, z);
        Debug.Log(z);
        Ende();
    }

    /// -aus schatten,nebel,gi,spiegel,gras,natur,publikum: Teile weglassen, um zu sehen, was sie kosten. -dauer <s>: kürzer als eine Runde messen
    static void Abschalten(string was)
    {
        if (was == "") return;
        var v = new GameObject("Abgeschaltet").AddComponent<UnityEngine.Rendering.Volume>();
        v.isGlobal = true;
        v.priority = 99;
        var p = v.profile = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
        UnityEngine.Rendering.HighDefinition.HDShadowSettings Schatten() => p.TryGet<UnityEngine.Rendering.HighDefinition.HDShadowSettings>(out var s) ? s : p.Add<UnityEngine.Rendering.HighDefinition.HDShadowSettings>();
        foreach (string w in was.Split(','))
        {
            if (w == "schatten") foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) l.shadows = LightShadows.None;
            if (w == "nebel") p.Add<UnityEngine.Rendering.HighDefinition.Fog>().enableVolumetricFog.Override(false);
            if (w == "gi") p.Add<UnityEngine.Rendering.HighDefinition.GlobalIllumination>().enable.Override(false);
            if (w == "spiegel") p.Add<UnityEngine.Rendering.HighDefinition.ScreenSpaceReflection>().enabled.Override(false);
            if (w is "s1024" or "s2048") foreach (var l in FindObjectsByType<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>(FindObjectsSortMode.None)) l.SetShadowResolution(int.Parse(w[1..]));
            if (w is "k1" or "k2") Schatten().cascadeShadowSplitCount.Override(w[1] - '0');
            if (w is "w40" or "w60") Schatten().maxShadowDistance.Override(int.Parse(w[1..]));
            if (w == "bodenschatten" && Terrain.activeTerrain) Terrain.activeTerrain.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (w == "kontakt") p.Add<UnityEngine.Rendering.HighDefinition.ContactShadows>().enable.Override(false);
            if (w == "gras" && Terrain.activeTerrain) Terrain.activeTerrain.detailObjectDistance = 0;
            if (w == "natur") FindAnyObjectByType<Natur>()?.gameObject.SetActive(false);
            if (w == "publikum") foreach (var o in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)) if (o.GetType().Name == "Publikum") o.gameObject.SetActive(false);
        }
    }

    // ---------- Programm-Probe ----------
    Keyboard tastatur;
    Gamepad pad;
    readonly List<string> befund = new();
    void Geraete()
    {
        Application.runInBackground = true;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        tastatur = InputSystem.AddDevice<Keyboard>();
        pad = InputSystem.AddDevice<Gamepad>();
    }
    void Druck(params Key[] t) => InputSystem.QueueStateEvent(tastatur, new KeyboardState(t));
    void Pad(float gas, float x) => InputSystem.QueueStateEvent(pad, new GamepadState { rightTrigger = gas, leftStick = new(x, 0) });
    /// Taste kurz antippen, danach ist sie wieder los
    IEnumerator Tipp(Key t)
    {
        Druck(t);
        yield return null;
        yield return null;
        Druck();
        yield return null;
        yield return null;
    }
    void Pruef(string name, bool ok, float wert) => befund.Add(FormattableString.Invariant($"PROBE {(ok ? "ok" : "FEHLER")} {name}: {wert:0.0}"));
    static IEnumerator Bild(string datei)
    {
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(datei));
        yield return new WaitForSeconds(.4f);
    }
    static string Neben(string datei, string zusatz) => Path.ChangeExtension(datei, null) + "-" + zusatz + ".png";
    float Drehung(float von) => Mathf.DeltaAngle(von * Mathf.Rad2Deg, b.yaw * Mathf.Rad2Deg);

    IEnumerator Probe(string datei)
    {
        Geraete();
        yield return new WaitForSeconds(11);
        yield return Bild(datei);
        Pruef("Motorklang (Pegel in %)", klang.pegel > .0004f && klang.spitze < 1, Mathf.Sqrt(klang.pegel) * 100);
        Pruef("Bot fährt (km/h)", b.tempo > 5, b.tempo * 3.6f);
        yield return ProbeTasten(datei);
        yield return ProbeMenue(datei);
        yield return ProbeEvents(datei);
        if (T.id == "heide") yield return ProbeWechsel();
        Schluss(datei);
    }
    void Schluss(string datei)
    {
        foreach (string z in befund) Debug.Log(z);
        File.WriteAllLines(Path.ChangeExtension(datei, ".txt"), befund);
        Ende();
    }
    IEnumerator ProbeTasten(string datei)
    {
        bot = null;
        yield return Tipp(Key.N);
        Pruef("Neustart steht", b.tempo < .5f, b.tempo);
        yield return new WaitForSeconds(3.2f);
        Druck(Key.W);
        yield return new WaitForSeconds(1.6f);
        Pruef("Taste W gibt Gas (km/h)", b.tempo > 8, b.tempo * 3.6f);
        float y = b.yaw;
        Druck(Key.W, Key.D);
        yield return new WaitForSeconds(.5f);
        Pruef("Taste D lenkt nach rechts (Grad)", Drehung(y) > 2, Drehung(y));
        float v = b.tempo;
        Druck(Key.S);
        yield return new WaitForSeconds(.5f);
        Pruef("Taste S bremst (km/h)", b.tempo < v - 3, b.tempo * 3.6f);
        Druck(Key.R);
        yield return new WaitForSeconds(.2f);
        Druck();
        Pruef("Taste R setzt zurück (Abstand zur Mitte m)", T.lat[T.Zelle(b.x, b.z)] < 2, T.lat[T.Zelle(b.x, b.z)]);
        yield return Tipp(Key.F2);
        Pruef("F2 öffnet Regler", regler, regler ? 1 : 0);
        yield return new WaitForSeconds(.2f);
        yield return Bild(Neben(datei, "regler"));
        regler = false;

        Neustart();
        yield return new WaitForSeconds(3.2f);
        Pad(1, 0);
        yield return new WaitForSeconds(1.6f);
        Pruef("Gamepad gibt Gas (km/h)", b.tempo > 8, b.tempo * 3.6f);
        y = b.yaw;
        Pad(1, -1);
        yield return new WaitForSeconds(.5f);
        Pruef("Gamepad lenkt nach links (Grad)", Drehung(y) < -2, Drehung(y));
        Pad(0, 0);
        yield return null;
    }
    /// Nur mit Tasten: Pause → Menü → Karriere → erstes Event
    IEnumerator ProbeMenue(string datei)
    {
        yield return Tipp(Key.Escape);
        Pruef("Esc öffnet die Pause", menue.seite == Menue.Seite.Pause, (int)menue.seite);
        float s = b.gesamt;
        yield return new WaitForSeconds(.4f);
        Pruef("Pause hält das Spiel an", b.gesamt == s, b.gesamt - s);
        for (int i = 0; i < 3; i++) yield return Tipp(Key.DownArrow);
        yield return Tipp(Key.Enter);
        Pruef("Zum Menü", imMenue && menue.seite == Menue.Seite.Frei, (int)menue.seite);
        yield return Tipp(Key.Escape);
        yield return Bild(Neben(datei, "menue"));
        menue.Waehle(Eigenes); // auf der geladenen Strecke bleiben: Ein Szenenwechsel finge die Probe von vorn an
        yield return Tipp(Key.Enter);
        Pruef("Enter öffnet die Karriere", menue.seite == Menue.Seite.Karriere, (int)menue.seite);
        yield return Tipp(Key.LeftArrow);
        Pruef("Pfeil links wählt Rookie", menue.stand.stufe == 0, menue.stand.stufe);
        yield return Bild(Neben(datei, "karriere"));
        if (menue.stand.Offen(Eigenes)) yield return Tipp(Key.Enter); else Starte(Eigenes);
        Pruef("Das Event startet, Gegner", !imMenue && rennen?.lauf == Eigenes, feld?.alle.Count ?? 0);
        yield return new WaitForSeconds(1);
        yield return Bild(Neben(datei, "ampel"));
    }
    /// Ein ganzes Rennen, K.o., Geist und Sturmfront mit Bot im Zeitraffer, auf der geladenen Strecke
    IEnumerator ProbeEvents(string datei)
    {
        var l = Eigenes;
        yield return Raffe(l, 14, null);
        yield return Bild(Neben(datei, "rennen"));
        yield return Raffe(null, 420, null);
        Pruef("Rennen beendet, Platz", rennen.ergebnis is { geschafft: true }, rennen.ergebnis?.platz ?? 0);
        ZeigeErgebnis();
        yield return null;
        yield return Bild(Neben(datei, "ergebnis"));
        Pruef("Sterne eingetragen", menue.stand.Geschafft(l), menue.stand.Von(l).sterne);

        var ko = Hier("ko");
        yield return Raffe(ko, 700, null);
        Pruef("K.o. entschieden, Runde", rennen.ergebnis != null, rennen.ergebnis?.runde ?? 0);
        yield return Raffe(ko, 700, t => t > 5);
        Pruef("K.o.: Wer steht, fliegt in Runde 1 raus", rennen.ergebnis is { geschafft: false, runde: 1 }, rennen.ergebnis?.runde ?? 0);

        if (File.Exists(GeistDatei)) File.Delete(GeistDatei);
        var geist = Hier("geist");
        yield return Raffe(geist, 240, null);
        Pruef("Geist gespeichert (Zeit s)", File.Exists(GeistDatei), rennen.zeit);
        yield return Raffe(geist, 12, null);
        rennen.geist?.Neustart();
        Pruef("Geist fährt mit", geistFahrer != null && rennen.geist.Da, rennen.geist?.Zahl ?? 0);
        yield return Bild(Neben(datei, "geist"));
        yield return Raffe(null, 240, null);
        Pruef("Abstand zum Geist (s)", rennen.ergebnis?.geist != null, rennen.ergebnis?.geist ?? 0);

        var front = Hier("lawine");
        yield return Raffe(front, 0, null);
        yield return new WaitForSeconds(1.2f);
        yield return Bild(Neben(datei, "front"));
        yield return Raffe(null, 200, null);
        Pruef("Vor der Sturmfront entkommen, knappster Abstand (m)", rennen.ergebnis is { geschafft: true }, rennen.ergebnis?.knapp ?? 0);
        yield return Raffe(front, 200, t => t > 6);
        Pruef("Wer steht, wird eingeholt nach (s)", rennen.ergebnis is { geschafft: false }, rennen.zeit);
        yield return new WaitForSeconds(.8f);
        yield return Bild(Neben(datei, "eingeholt"));
        bot = null;
        ZumMenue();
        yield return null;
        Pruef("Zurück im Menü", imMenue, menue.stand.Sterne);
    }
    Lauf Eigenes => Array.Find(Kampagne.Alle, l => l.strecke == T.id && l.modus == Modus.Rennen);

    static List<string> vorWechsel;
    /// „Nächstes Event“ auf der Ergebnisseite lädt die Szene der nächsten Strecke, dort schließt ProbeNachWechsel den Bericht ab
    IEnumerator ProbeWechsel()
    {
        yield return Raffe(Eigenes, 420, null);
        ZeigeErgebnis();
        yield return new WaitForSeconds(1);
        vorWechsel = befund;
        yield return Tipp(Key.Enter);
        yield return new WaitForSeconds(25);
        vorWechsel = null;
        Pruef("Nächstes Event lädt die nächste Strecke", false, 0);
    }
    IEnumerator ProbeNachWechsel(string datei)
    {
        befund.AddRange(vorWechsel);
        vorWechsel = null;
        yield return new WaitForSeconds(6);
        Pruef("Nächstes Event lädt die nächste Strecke, Gegner", T.id == "grube" && rennen is { phase: Phase.Fahrt }, feld?.alle.Count ?? 0);
        yield return Bild(Neben(datei, "wechsel"));
        Schluss(datei);
    }
    /// Event aus der Karriere, aber auf der Strecke, die gerade geladen ist
    Lauf Hier(string id)
    {
        var l = Kampagne.Finde(id);
        return new Lauf { id = l.id + "-probe", name = l.name, strecke = T.id, modus = l.modus, runden = l.runden, gegner = l.gegner, perfekt = l.perfekt, par = l.par, ziel = l.ziel, text = l.text };
    }
    /// Startet das Event (null = läuft schon) und rechnet bis zur Rennzeit bis oder ins Ziel, 600 Schritte je Bild
    IEnumerator Raffe(Lauf l, float bis, Func<float, bool> steht)
    {
        if (l != null)
        {
            bot = bis > 0 ? new Bot(b) : null; // ohne Bot läuft die Ampel
            Starte(l);
        }
        bot ??= new Bot(b);
        eingriff = steht == null ? null : e => steht(rennen.zeit) ? new Steuer { gas = -1 } : e;
        if (bis > 0) FliegenderStartFallsNoetig();
        while (rennen.phase != Phase.Ziel && rennen.zeit < bis)
        {
            for (int i = 0; i < 600 && rennen.phase != Phase.Ziel && rennen.zeit < bis; i++) Rechne();
            yield return null;
        }
        eingriff = null;
    }
    void FliegenderStartFallsNoetig() { if (rennen.phase == Phase.Start) FliegenderStart(); }

    // ---------- Bilder aller Menüseiten ----------
    IEnumerator MenueBilder(string datei)
    {
        yield return new WaitForSeconds(4);
        yield return Bild(datei);
        menue.Oeffne(Menue.Seite.Karriere);
        yield return new WaitForSeconds(2);
        yield return Bild(Neben(datei, "karriere"));
        menue.Oeffne(Menue.Seite.Frei);
        yield return new WaitForSeconds(2);
        yield return Bild(Neben(datei, "frei"));
        yield return Raffe(Kampagne.Finde("gipfel"), 20, null);
        menue.Oeffne(Menue.Seite.Pause);
        yield return new WaitForSeconds(.5f);
        yield return Bild(Neben(datei, "pause"));
        menue.Oeffne(Menue.Seite.Keine);
        yield return Raffe(null, 420, null);
        ZeigeErgebnis();
        yield return new WaitForSeconds(.5f);
        yield return Bild(Neben(datei, "ergebnis"));
        Ende();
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
