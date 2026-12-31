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
    /// Kamera: ab = fester Abstand (rechts, hoch, vor) bei fov > 0 · fov 0 = Verfolger · fov −1 = Ego · fov −2 = steil auf den Boden 2 m vor dem Vorderrad
    struct Blick { public string name; public float s, fov; public Vector3 ab; }

    List<Blick> Blicke()
    {
        if (T.frei && Arg("-linie") is { Length: > 0 }) // Meter ab dem Anfang der Linie
            return new() { new() { name = "ego", s = 95, fov = -1 }, new() { name = "verfolger", s = 95 }, new() { name = "boden", s = 95, fov = -2 }, new() { name = "seite", s = 95, fov = 45, ab = new(3.2f, 1.1f, 2.6f) } };
        if (Hat("-stuerze")) return Sturzblicke();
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
        Neu("oben", Bei("erster", 26), 55, Freiblick(Bei("erster", 26), new(-26, 22, -34)));
        Neu("hinten", T.Start + 30, 50, new(-1.6f, 1.5f, -2.6f));
        Neu("ego-ebene", Ebene(), -1);
        Neu("ego-sprung", Bei("klippe", 38), -1);
        Neu("ego-landung", Bei("klippe", 72), -1);
        Neu("ego-kurve", kurve + 20, -1);
        Neu("ego-wheelie", Bei("weit", -4), -1);
        Neu("ego-whip", Bei("tisch", 44), -1);
        Neu("whip", Bei("tisch", 44), 46, new(5.5f, .4f, 6.5f));
        Neu("boden", Bei("gross", -22), -2);
        return o;
    }

    /// „-fotos ordner -stuerze“: jede Sturzart nach 24, 60, 110 und 200 Schritten, dazu aus der Ego-Sicht. Name: sturz-Grund-Schritte
    List<Blick> Sturzblicke()
    {
        var o = new List<Blick>();
        float s = T.Rolle("tisch").s - 30;
        foreach (string grund in new[] { "wackeln", "front", "hart", "überschlag" })
        {
            foreach (int n in new[] { 24, 60, 110, 200 }) o.Add(new Blick { name = $"sturz-{grund}-{n}", s = s, fov = 50, ab = new(4.6f, 1.7f, 3.2f) });
            foreach (int n in new[] { 40, 160 }) o.Add(new Blick { name = $"sturz-{grund}-{n}-ego", s = s, fov = -1 });
        }
        return o;
    }
    /// Der Grund und wie viele Schritte das Foto danach kommt
    static (string grund, int schritte) Sturzfoto(string name)
    {
        var t = name.Split('-');
        return t[0] != "sturz" ? (null, 0) : t.Length < 3 ? ("schief", 32) : (t[1], int.Parse(t[2]));
    }

    /// Abstand der Kamera so verschieben, dass kein Baum vor dem Motorrad steht
    Vector3 Freiblick(float s, Vector3 ab)
    {
        var p = T.Ort(s, 0, out float yaw);
        float si = Mathf.Sin(yaw), co = Mathf.Cos(yaw);
        Vector3 von = new(p.x + co * ab.x + si * ab.z, p.y + ab.y, p.z - si * ab.x + co * ab.z);
        var d = Sichtfeld.Ausweichen(T, Bewuchs.Von(T), von, p + Vector3.up * .85f) - p;
        return new(co * d.x - si * d.z, d.y, si * d.x + co * d.z);
    }

    /// Die ebenste gerade Stelle, von 50 m davor (kein Sprung mehr in der Luft) bis 30 m danach: Nur dort zeigt die Ego-Sicht, ob der Horizont richtig sitzt
    float Ebene()
    {
        float bester = T.Start + 80, wenig = 1e9f;
        for (float s = T.Start + 80; s < T.L - 60; s += 4)
        {
            float wellig = 0, vorher = float.NaN;
            bool gerade = true;
            for (float d = -50; d <= 30 && gerade; d += 2)
            {
                var o = T.Ort(T.Vor(s, d), 0, out _);
                float y = T.Sicht(o.x, o.z);
                if (d > -50) wellig += Mathf.Abs(y - vorher);
                vorher = y;
                gerade = T.pts[T.Index(T.Vor(s, d))].k == 0;
            }
            if (gerade && wellig < wenig) (bester, wenig) = (s, wellig);
        }
        return bester;
    }

    /// Größe mit „-bild 2560x1440“, sonst die genannte
    RenderTexture Leinwand(int breite = 1920, int hoehe = 1080)
    {
        var groesse = (Arg("-bild") ?? "").Split('x');
        if (groesse.Length == 2 && int.TryParse(groesse[0], out int x) && int.TryParse(groesse[1], out int y)) (breite, hoehe) = (x, y);
        var rt = new RenderTexture(breite, hoehe, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        rt.Create();
        kamera.targetTexture = rt;
        return rt;
    }
    IEnumerator Fotos(string ordner)
    {
        Weglassen(Arg("-ohne") ?? "");
        const int BILDER = 50;
        Directory.CreateDirectory(ordner);
        var nur = Arg("-nur")?.Split(',');
        var rt = Leinwand();
        bool hand = Application.isBatchMode;
        if (hand) kamera.gameObject.AddComponent<Handbild>();
        Time.captureDeltaTime = Fahrwerk.DT;
        IEnumerator film = null;
        Film(ordner, rt, ref film);
        if (film != null) { yield return film; Ende(); yield break; }
        foreach (var blick in Blicke().Where(v => nur == null || nur.Contains(v.name)).OrderBy(v => v.s))
        {
            var v = blick;
            kam.ego = v.fov == -1;
            // Erst im Kopf bis zur Stelle fahren und die Schritte zählen, dann noch einmal mit Bild
            NeuFuerBild();
            int bis = 0;
            bool linie = bot.linie != null; // abseits der Runde zählt prog nicht
            if (linie) v.s += b.s;
            while (bis < 7200 && (linie ? b.s : b.prog) < v.s) { b.Schritt(bot.Denk()); bis++; }
            NeuFuerBild();
            var fall = Sturzfoto(v.name);
            if (Hat("-stuerze")) bis += fall.schritte;
            for (int i = 0; i < bis; i++)
            {
                eingriff = i > bis - 80 ? Kunststueck(v.name) : null;
                Rechne();
                if (fall.grund != null && i == bis - fall.schritte) b.Stuerzen(fall.grund);
                if (i <= bis - Mathf.Max(BILDER, fall.schritte + 10))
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
            }
            // Steht das Bild, behielte die Haut sonst die letzte Bewegung und verwischte
            var haut = fahrer.GetComponentsInChildren<SkinnedMeshRenderer>();
            foreach (var r in haut) r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            for (int i = 0; i < 10; i++) // Belichtung und Glättung beruhigen
            {
                Fest(v);
                yield return null;
            }
            if (!hand) yield return new WaitForEndOfFrame();
            Schreibe(rt, Path.Combine(ordner, v.name + ".png"));
            if (Hat("-stile")) yield return InAllenStilen(rt, Path.Combine(ordner, v.name), v);
            foreach (var r in haut) r.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
            Debug.Log($"BILD {v.name} bei {b.s:0} m, {b.tempo * 3.6f:0} km/h, {(b.boden ? "Boden" : "Luft")}");
        }
        eingriff = null;
        if (Hat("-punkte")) yield return Fotopunkte(rt, ordner, hand);
        Ende();
    }
    // Stürze in Bewegung, umgesetzt in MotocrossFilm.cs. Fehlt im Rechentest
    partial void Film(string ordner, RenderTexture rt, ref IEnumerator ablauf);
    /// „-fotos ordner -stile“: dasselbe stehende Bild noch einmal in jedem anderen Stil
    IEnumerator InAllenStilen(RenderTexture rt, string datei, Blick v)
    {
        for (int n = 1; ; n++)
        {
            string name = null;
            SetzeStil(n, ref name);
            for (int i = 0; i < 40; i++) { Fest(v); yield return null; } // Retro räumt über mehrere Bilder um
            if (name == null) yield break;
            yield return new WaitForEndOfFrame();
            Schreibe(rt, datei + "-" + name + ".png");
        }
    }
    void NeuFuerBild()
    {
        b.Neustart();
        feld?.Neustart();
        rennen.Neustart();
        FliegenderStart();
        var linie = AnLinie();
        vor = nun = bild = Lage.Von(b);
        kam.Springe(bild, b.yaw);
        bot = new Bot(b) { linie = linie };
    }
    Func<Steuer, Steuer> Kunststueck(string name)
    {
        if (name.EndsWith("whip")) return e => { if (!b.boden) e.lenken = 1; return e; };
        if (name == "ego-wheelie") return e => { e.zurueck = true; e.gas = 1; return e; };
        return null;
    }
    void Fest(Blick v) { if (v.fov > 0) kam.Fest(bild, v.ab, v.fov); else if (v.fov == -2) kam.Boden(bild); }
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
    // Umgesetzt in MotocrossMessen.cs: Einzelheiten und Messreihe. Fehlt im Rechentest
    partial void MessBeginn();
    partial void MessBild();
    partial void MessEnde(string datei, string zeile);
    partial void MessReihe(string datei, ref IEnumerator ablauf);

    IEnumerator Messen(string datei)
    {
        if (Hat("-schirm")) { yield return MessenAmSchirm(datei); yield break; }
        if (Application.isBatchMode) kamera.gameObject.AddComponent<Handbild>(); // ohne Fenster stürzt das Umstellen der Synchronisation ab
        else { QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; }
        var rt = Leinwand(2560, 1440); // so viel wie der Monitor, auch wenn das Fenster kleiner ist
        Guete.Schnitt();
        Weglassen(Arg("-ohne") ?? Arg("-aus") ?? "");
        for (int i = 0; i < 60; i++) yield return null; // Belichtung und Laden abwarten
        IEnumerator reihe = null;
        MessReihe(datei, ref reihe);
        if (reihe != null)
        {
            yield return reihe;
            Ende();
            yield break;
        }
        if (!float.TryParse(Arg("-dauer"), NumberStyles.Float, CultureInfo.InvariantCulture, out float dauer)) dauer = 1e9f;
        float ab = Time.time;
        var dt = new List<float>(60000);
        var gpu = new List<double>(60000);
        var ft = new FrameTiming[1];
        bool fertig = false;
        b.Runde += _ => fertig = true;
        MessBeginn();
        // Update läuft mit und rechnet das Spiel, hier wird nur gemessen
        while (!fertig && dt.Count < 60000 && Time.time - ab < dauer)
        {
            yield return null;
            MessBild();
            dt.Add(Time.unscaledDeltaTime * 1000);
            if (FrameTimingManager.GetLatestTimings(1, ft) > 0 && ft[0].gpuFrameTime > 0) gpu.Add(ft[0].gpuFrameTime);
        }
        float mittel = dt.Average();
        dt.Sort();
        string z = string.Format(CultureInfo.InvariantCulture,
            "MESSUNG Runde {0:0.0} s: {1:0.0} Bilder/s im Mittel, langsamstes 1 % {2:0.0} Bilder/s, längstes Bild {11:0} ms, GPU {3:0.00} ms, {4} Bilder, Stürze {5}, {6}, {7}×{8}, {9} Gegner auf {10}",
            b.letzteRunde, 1000 / mittel, 1000 / dt[(int)(dt.Count * .99f)], gpu.Count > 0 ? gpu.Average() : 0, dt.Count, b.stuerze,
            SystemInfo.graphicsDeviceName, rt.width, rt.height, feld?.alle.Count ?? 0, T.id, dt[^1]);
        File.WriteAllText(datei, z);
        MessEnde(datei, z);
        Debug.Log(z);
        Ende();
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
    /// Im Probelauf ohne Fenster auf eine eigene Leinwand zeichnen: Ohne sie stürzt Unity beim ersten Bild ab
    void OhneFenster() { if (Application.isBatchMode) { Leinwand(); kamera.gameObject.AddComponent<Handbild>(); } }
    static IEnumerator Bild(string datei)
    {
        if (Application.isBatchMode) { yield return new WaitForSeconds(.4f); yield break; } // ohne Fenster gibt es keinen Bildschirm zum Fotografieren, das Spiel stürzte dabei ab
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.GetFullPath(datei));
        yield return new WaitForSeconds(.4f);
    }
    static string Neben(string datei, string zusatz) => Path.ChangeExtension(datei, null) + "-" + zusatz + ".png";
    float Drehung(float von) => Mathf.DeltaAngle(von * Mathf.Rad2Deg, b.yaw * Mathf.Rad2Deg);

    IEnumerator Probe(string datei)
    {
        OhneFenster();
        Geraete();
        yield return new WaitForSeconds(11);
        yield return Bild(datei);
        Pruef("Motorklang (Pegel in %)", klang.pegel > .0004f && klang.spitze < 1, Mathf.Sqrt(klang.pegel) * 100);
        Pruef("Bot fährt (km/h)", b.tempo > 5, b.tempo * 3.6f);
        yield return ProbeTasten(datei);
        bool fenster = !Application.isBatchMode; // das Menü lebt in OnGUI, und das ruft Unity ohne Fenster nie auf
        if (!fenster) befund.Add("PROBE ausgelassen Menü und Streckenwechsel: kein Fenster");
        if (T.frei) { yield return ProbeRunde(); Schluss(datei); yield break; } // der Park hat keine Events der Karriere
        if (fenster) yield return ProbeMenue(datei);
        yield return ProbeEvents(datei);
        if (T.id == "heide" && fenster) yield return ProbeWechsel();
        Schluss(datei);
    }
    /// Im Freeride-Park fährt der Bot eine Minute: Er muss vorankommen und darf nirgends hängen bleiben
    IEnumerator ProbeRunde()
    {
        Neustart();
        bot = new Bot(b);
        float steht = 0, laengste = 0, weg = 0, luft = 0;
        var war = new Vector2(b.x, b.z);
        for (float t = 0; t < 60; t += Time.deltaTime)
        {
            yield return null;
            var ist = new Vector2(b.x, b.z);
            float d = (ist - war).magnitude;
            war = ist;
            if (d < 30) weg += d; // Zurücksetzen zählt nicht
            if (!b.boden) luft += Time.deltaTime;
            steht = b.tempo < 1 ? steht + Time.deltaTime : 0;
            if (t > 5) laengste = Mathf.Max(laengste, steht);
        }
        Pruef("Freie Fahrt, Weg in einer Minute (m)", weg > 400, weg);
        Pruef("Bleibt nicht hängen, längster Halt (s)", laengste < 4, laengste);
        Pruef("Springt, Zeit in der Luft (s)", luft > 1, luft);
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
        Pruef("Taste R setzt zurück (Abstand zur Mitte m)", T.frei || Mathf.Abs(T.lat[T.Zelle(b.x, b.z)]) < 2, T.lat[T.Zelle(b.x, b.z)]); // im Park spult R zurück, wo auch immer man fuhr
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
        for (int i = 0; i < 4; i++) yield return Tipp(Key.DownArrow); // beim freien Fahren steht die Werkstatt dazwischen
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
        OhneFenster();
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
        menue.OeffneGarage();
        yield return new WaitForSeconds(1.5f);
        yield return Bild(Neben(datei, "garage"));
        menue.Blaettere(1);
        yield return new WaitForSeconds(1.5f);
        yield return Bild(Neben(datei, "tuning"));
        // Von den Paketen hinunter zu den Reifen und dort das zweite Teil: Die Kamera fährt hin
        for (int i = 0; i < 6; i++) { menue.Tasten(0, 1, false, false); yield return null; }
        menue.Tasten(1, 0, false, false);
        yield return new WaitForSeconds(2.5f);
        yield return Bild(Neben(datei, "teil"));
        menue.Blaettere(1);
        yield return new WaitForSeconds(1);
        menue.Tasten(1, 0, false, false);
        yield return new WaitForSeconds(2);
        yield return Bild(Neben(datei, "outfit"));
        menue.Oeffne(Menue.Seite.Start);
        yield return null;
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
