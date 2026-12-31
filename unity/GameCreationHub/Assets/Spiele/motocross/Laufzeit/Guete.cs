using System;
using System.Collections.Generic;
using System.Reflection;
using Basis.Hub;
using Mx;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;

/// Hält die Bildrate, nur in Motocross: Ausgabe immer in der Auflösung des Monitors, gerechnet wird kleiner und mit STP hochgesetzt.
/// Misst die Grafikkarte und nimmt in ruhigen Schritten Schatten, Nebel, Grundlicht und Gras zurück oder wieder dazu.
/// Den gerechneten Anteil ändert die Regelung nur bei einem Schnitt (Neustart, Kamerawechsel), denn danach baut sich das Bild kurz neu auf.
///
/// Andere Dateien lesen: GrasDichte, GrasWeite, Schattenweite (alle 0…1), Stufe. Geaendert meldet Sprünge
public sealed class Guete : MonoBehaviour
{
    public enum Wahl { Schoen, Ausgewogen, Schnell }
    public static readonly string[] NAMEN = { "Schön", "Ausgewogen", "Schnell" };

    // ---------- Zahlen zum Nachstellen ----------
    /// punkte = so viele Bildpunkte rechnet die Karte (Millionen) · wenigste = weiter hinunter geht die Regelung nicht
    /// ziel = Grafikkarte in ms im Mittel · spitze = so lange darf sie an der langsamsten Stelle brauchen (16,7 ms = 60 Bilder/s) · von/bis = Stufen, die sie benutzen darf
    struct Plan { public float punkte, wenigste, ziel, spitze; public int von, bis; }
    static readonly Plan[] PLAENE =
    {
        new() { punkte = 2.07f, wenigste = 1.64f, ziel = 12, spitze = 16, von = 0, bis = 3 },     // auf 2560 × 1440: 75 % der Kante
        new() { punkte = 1.64f, wenigste = 1.28f, ziel = 9.6f, spitze = 14.5f, von = 1, bis = 5 }, // 67 %, gemessen kostet eine Million Punkte rund 1,8 ms
        new() { punkte = 1.23f, wenigste = 1.0f, ziel = 6.5f, spitze = 10, von = 3, bis = 5 },     // 58 %
    };
    /// schatten = Anteil der Schattenreichweite · stufen = Schattenstufen, 4 wie gebaut (wechselt nur beim Schnitt) · nebel, gi, ssr = Güte (2 wie eingestellt, 1 niedrig, 0 aus) · kontakt = Kontaktschatten
    struct Bild { public float schatten, dichte, weite; public int nebel, gi, ssr, stufen; public bool kontakt; }
    static readonly Bild[] STUFEN =
    {
        new() { schatten = 1, stufen = 4, dichte = 1, weite = 1, nebel = 2, gi = 2, ssr = 2, kontakt = true },
        new() { schatten = .85f, stufen = 4, dichte = .9f, weite = 1, nebel = 2, gi = 1, ssr = 1, kontakt = true },
        new() { schatten = .72f, stufen = 4, dichte = .8f, weite = .9f, nebel = 1, gi = 1, ssr = 1, kontakt = true },
        new() { schatten = .60f, stufen = 4, dichte = .65f, weite = .8f, nebel = 1, gi = 1, ssr = 0, kontakt = true },
        new() { schatten = .48f, stufen = 3, dichte = .5f, weite = .7f, nebel = 1, gi = 0, ssr = 0, kontakt = false },
        new() { schatten = .40f, stufen = 3, dichte = .4f, weite = .6f, nebel = 0, gi = 0, ssr = 0, kontakt = false },
    };
    /// Sekunden über dem Ziel bis zur nächsten Stufe · unter ZURUECK × Ziel, bis eine Stufe zurückkommt · Pause nach jedem Schritt
    const float ZUVIEL = 1.6f, LUFT = 12, PAUSE = 2.5f, ZURUECK = .74f;
    /// Die langsamste Stelle bleibt so viele Sekunden im Gedächtnis (rund eine Runde): Vorher kommt nichts zurück, sonst ruckelte es dort jede Runde
    const float MERKT = 100;

    // ---------- Was andere lesen ----------
    public static Wahl Gewaehlt { get; private set; } = Wahl.Ausgewogen;
    /// 0 = alles an … 5
    public static int Stufe { get; private set; }
    /// Gerechneter Anteil in Prozent der Kantenlänge
    public static int Prozent { get; private set; } = 100;
    public static float GrasDichte { get; private set; } = 1;
    public static float GrasWeite { get; private set; } = 1;
    /// Gleitet langsam, damit die Grenze nicht springt
    public static float Schattenweite { get; private set; } = 1;
    /// Bei einem Schnitt oder nach einer neuen Wahl: Gras und anderes, das man springen sähe, jetzt anpassen
    public static event Action Geaendert;
    /// Setzt Motocross jedes Bild: Nur während der Fahrt wird geregelt
    public static bool faehrt;
    /// Beim Messen: Stufe und Auflösung bleiben, wie sie sind
    public static bool Fest;

    /// Nur zum Messen: erst fertig machen (Bewegungsunschärfe, Bloom), dann auf den Monitor hochsetzen. Spart Punkte, kann aber schmieren
    public static bool SpaetHoch { get => spaet; set { spaet = value; if (da) da.SetzeProzent(); } }

    static Guete da;
    static bool spaet;
    static int erzwungen;
    static float punkte;
    Volume wert;
    Camera kamera;
    GlobalIllumination gi;
    ScreenSpaceReflection ssr;
    Fog nebel;
    HDShadowSettings schatten;
    ContactShadows kontakt;
    Exposure licht;
    float lichtGrund, lodGrund = 1;
    /// Sekunden, bis geänderte Einstellungen ins Bild kommen: An einem Schieber gezogen, baut sich das Gras sonst bei jedem Schritt neu auf
    float neuIn;
    readonly Schattentakt takt = new();
    readonly Schattenwurf wurf = new();
    float schattenOrt = -1, glatt, kurz, schlimm, zuviel, luft, pause, sperre = 1, seitHoch = 99;
    Vector2Int groesse;
    readonly FrameTiming[] ft = new FrameTiming[1];
    bool passiv;

    // ---------- Aufbau ----------
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Anlegen()
    {
        da = null;
        erzwungen = 0;
        Fest = bremst = spaet = false;
        if (!FindAnyObjectByType<Motocross>()) return;
        var o = new GameObject("Bildgüte");
        DontDestroyOnLoad(o);
        da = o.AddComponent<Guete>();
    }
    static bool Hat(string n) => Array.IndexOf(Environment.GetCommandLineArgs(), n) >= 0;
    static string Arg(string n)
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, n);
        return i >= 0 && i + 1 < a.Length ? a[i + 1] : "";
    }
    void Awake()
    {
        // Bilder in voller Güte und ohne Regelung, außer man bestellt eine Größe wie im Spiel
        passiv = Application.isEditor || Hat("-fotos") && !Hat("-bild") || Hat("-stiltest");
        bool pruefung = HubPruefung.Aktiv || Hat("-messen") || Hat("-fotos") || Hat("-probe") || Hat("-menue") || Hat("-stiltest");
        int w = (int)Wahl.Ausgewogen;
        if (!pruefung) w = PlayerPrefs.GetInt("mx2-bild", w);
        int bestellt = Array.IndexOf(new[] { "schoen", "ausgewogen", "schnell" }, Arg("-guete").ToLowerInvariant());
        if (bestellt >= 0) w = bestellt;
        Fest = bestellt >= 0 || Hat("-reihe") || Hat("-fotos");
        Gewaehlt = (Wahl)Mathf.Clamp(w, 0, 2);
        Stufe = passiv ? 0 : PLAENE[(int)Gewaehlt].von;
        punkte = PLAENE[(int)Gewaehlt].punkte;

        wert = gameObject.AddComponent<Volume>();
        wert.isGlobal = true;
        wert.priority = 40;
        var p = wert.profile = ScriptableObject.CreateInstance<VolumeProfile>();
        gi = p.Add<GlobalIllumination>();
        ssr = p.Add<ScreenSpaceReflection>();
        nebel = p.Add<Fog>();
        schatten = p.Add<HDShadowSettings>();
        kontakt = p.Add<ContactShadows>();
        licht = p.Add<Exposure>();
        lodGrund = QualitySettings.lodBias;

        if (!pruefung && !Application.isEditor) Fenster();
        if (!Application.isEditor)
        {
            // Angemeldet nach HubAufloesung, läuft also danach und hat das letzte Wort
            Application.onBeforeRender += VorDemBild;
            RenderPipelineManager.beginContextRendering += KamerasEinstellen;
        }
        // Hier fällt nichts nach den Regeln von PhysX: Die Welt muss nicht 50-mal je Sekunde durchgerechnet werden
        if (!Application.isEditor) Physics.simulationMode = SimulationMode.Script;
        Uebernimm(true);
        SceneManager.sceneLoaded += NeueSzene;
        Einstellungen.Geaendert += Eingestellt;
    }
    /// Der Spieler hat etwas verstellt (MenueEinstellungen.cs)
    void Eingestellt()
    {
        neuIn = .12f;
        Hell();
    }
    /// Helligkeit in Blendenstufen, zur Belichtung der Szene dazu. Wer nichts einstellt, bekommt genau die der Szene
    void Hell()
    {
        float h = passiv ? 0 : Einstellungen.Helligkeit.Zahl;
        h -= dunkler;
        Setze(licht.compensation, lichtGrund + h, h != 0);
    }
    static float dunkler;
    /// Das ganze Bild um so viele Blendenstufen dunkler, 0 = wie die Szene
    public static void Dunkler(float stufen)
    {
        if (dunkler == stufen) return;
        dunkler = stufen;
        if (da) da.Hell();
    }
    /// Die Bäume stellt Motocross.Awake auf, Start läuft danach
    void Start() { if (gesammelt != SceneManager.GetActiveScene()) Szene(); }
    void NeueSzene(Scene s, LoadSceneMode m)
    {
        dunkler = 0; // eine frische Szene beginnt nie in der Werkstatt
        Szene();
    }
    /// Wechselt die erste Szene sofort weiter, kommt NeueSzene vor Start: Ein zweites Sammeln fände nur noch, was gerade nah genug ist, und der Rest würfe nie mehr Schatten
    Scene gesammelt;
    void Szene()
    {
        kamera = Camera.main;
        if (Application.isEditor || !kamera) return;
        gesammelt = SceneManager.GetActiveScene();
        wurf.Sammle(Grundwert<HDShadowSettings>()?.maxShadowDistance.value ?? 0);
        takt.Neu();
        lichtGrund = Grundwert<Exposure>()?.compensation.value ?? 0;
        Hell();
    }
    void OnDestroy()
    {
        Einstellungen.Geaendert -= Eingestellt;
        SceneManager.sceneLoaded -= NeueSzene;
        Application.onBeforeRender -= VorDemBild;
        RenderPipelineManager.beginContextRendering -= KamerasEinstellen;
    }

    // ---------- Fenster ----------
    static int versuche, hertz = 144;
    static bool bremst;
    /// Der Hub baut ein Fenster mit 1600 × 900, und Unity merkt sich danach die letzte Größe: So lief das Spiel in 1920 × 1080 auf einem 1440p-Monitor.
    /// Deshalb hier: ganzer Bildschirm in seiner echten Auflösung. F11 wechselt ins Fenster und zurück, das bleibt gemerkt
    static void Fenster()
    {
        // Ab Werk ohne Warten auf den Monitor: Mit 144 Hz und VSync fiele jedes Bild über 6,9 ms gleich auf 72 Bilder/s
        QualitySettings.vSyncCount = Einstellungen.VSync.Stufe;
        hertz = Mathf.Max(60, Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value));
        bremst = true;
        versuche = 0;
        if (Hat("-screen-width") || Hat("-screen-fullscreen")) return;
        if (PlayerPrefs.GetInt("mx2-vollbild", 1) == 1) Vollbild();
    }
    static Vector2Int Monitor()
    {
        var d = Screen.mainWindowDisplayInfo;
        return d.width > 0 && d.height > 0 ? new(d.width, d.height) : new(Display.main.systemWidth, Display.main.systemHeight);
    }
    static void Vollbild()
    {
        var m = Monitor();
        if (m.x < 640 || Screen.fullScreen && Screen.width == m.x && Screen.height == m.y) return;
        Debug.Log($"GÜTE Vollbild {m.x} × {m.y}, vorher {Screen.width} × {Screen.height}");
        Screen.SetResolution(m.x, m.y, FullScreenMode.FullScreenWindow);
    }
    static bool will;
    static float willSeit = -9;
    /// Füllt das Spiel den Bildschirm? Setzen stellt um und merkt es sich
    public static bool Voll
    {
        get => Time.unscaledTime - willSeit < 1.5f ? will : Screen.fullScreen; // Umschalten dauert ein paar Bilder
        set { if (value != Voll && !Application.isEditor) Umschalten(value); }
    }
    static void Umschalten(bool voll)
    {
        (will, willSeit) = (voll, Time.unscaledTime);
        PlayerPrefs.SetInt("mx2-vollbild", voll ? 1 : 0);
        var m = Monitor();
        if (voll) Vollbild(); else Screen.SetResolution(m.x * 3 / 4, m.y * 3 / 4, FullScreenMode.Windowed);
    }

    // ---------- Von außen ----------
    public static void Waehle(Wahl w)
    {
        Gewaehlt = w;
        PlayerPrefs.SetInt("mx2-bild", (int)w);
        punkte = PLAENE[(int)w].punkte;
        Stufe = PLAENE[(int)w].von;
        if (da) da.Uebernimm(true);
    }
    /// Neustart, Kamerawechsel, Sturz im Kopf: Jetzt fällt ein Sprung im Bild nicht auf
    public static void Schnitt() { if (da) da.Uebernimm(true); }
    /// Nur zum Messen: fester Anteil, 0 = wieder die Regelung
    public static void Erzwinge(int prozent) { erzwungen = prozent; if (da) da.SetzeProzent(); }
    public static string Text() => $"{NAMEN[(int)Gewaehlt]}, Stufe {Stufe}{(Fest ? " (fest)" : "")}, gerechnet {Prozent} %";

    // ---------- Regelung ----------
    void Update()
    {
        if (Keyboard.current is { } k && k.f11Key.wasPressedThisFrame && !Application.isEditor) Voll = !Voll;
        float dt = Time.unscaledDeltaTime;
        if (bremst)
        {
            int rate = Einstellungen.RATEN[Mathf.Clamp(Einstellungen.Rate.Stufe, 0, Einstellungen.RATEN.Length - 1)], grenze = rate == 0 ? hertz : rate;
            if (!faehrt) grenze = grenze < 0 ? 72 : Mathf.Min(grenze, 72); // im Menü bleibt der Laptop leise
            Application.targetFrameRate = grenze;
            // Mit VSync gilt targetFrameRate nicht: dann jedes zweite bis vierte Bild des Monitors, so bleibt es unter der Grenze
            QualitySettings.vSyncCount = !Einstellungen.VSync.An ? 0 : grenze < 0 ? 1 : Mathf.Clamp(Mathf.CeilToInt(hertz / (grenze + 1f)), 1, 4);
        }
        if (neuIn > 0 && (neuIn -= dt) <= 0) Uebernimm(true);
        Gleite(dt);
        if (kamera && !Application.isEditor) wurf.Bild(kamera.transform.position);
        if (passiv || Fest || !faehrt || dt > .25f) return;
        FrameTimingManager.CaptureFrameTimings();
        // Meldet die Karte ihre Zeit nicht (manche Treiber unter Vulkan), zählt das ganze Bild
        float ms = FrameTimingManager.GetLatestTimings(1, ft) > 0 && ft[0].gpuFrameTime > 0 ? (float)ft[0].gpuFrameTime : dt * 1000;
        glatt = glatt <= 0 ? ms : Mathf.Lerp(glatt, Mathf.Min(ms, glatt * 3), 1 - Mathf.Exp(-dt / .7f)); // einzelne Hänger zählen kaum
        kurz = kurz <= 0 ? ms : Mathf.Lerp(kurz, Mathf.Min(ms, kurz * 2), 1 - Mathf.Exp(-dt / .12f));
        seitHoch += dt;
        if ((pause -= dt) > 0) return;
        schlimm = kurz > schlimm ? kurz : Mathf.Lerp(schlimm, kurz, 1 - Mathf.Exp(-dt / MERKT));

        var plan = PLAENE[(int)Gewaehlt];
        bool spitze = kurz > plan.spitze;
        zuviel = spitze || glatt > plan.ziel ? zuviel + dt * (spitze ? 5 : glatt > plan.ziel * 1.3f ? 2 : 1) : Mathf.Max(0, zuviel - dt * 2);
        luft = glatt < plan.ziel * ZURUECK && schlimm < plan.spitze * .85f ? luft + dt : 0;
        if (zuviel > ZUVIEL)
        {
            if (seitHoch < 20) sperre = Mathf.Min(8, sperre * 2); // war eben erst dazugekommen: nächstes Mal länger warten
            if (Stufe < plan.bis) { Stufe++; Uebernimm(false); }
            else if (punkte > plan.wenigste) punkte = Mathf.Max(plan.wenigste, punkte * .88f); // ab dem nächsten Schnitt
            (zuviel, luft, pause) = (0, 0, PAUSE);
            if (glatt > plan.ziel * 1.6f && Stufe >= plan.bis) Uebernimm(true); // deutlich zu langsam: lieber einmal kurz weich als ruckeln
        }
        else if (luft > LUFT * sperre)
        {
            if (punkte < plan.punkte) punkte = Mathf.Min(plan.punkte, punkte / .88f);
            else if (Stufe > plan.von) { Stufe--; seitHoch = 0; Uebernimm(false); }
            (zuviel, luft, pause) = (0, 0, PAUSE);
        }
    }
    /// Schattengrenze wandert höchstens ein Fünfundzwanzigstel je Sekunde
    void Gleite(float dt)
    {
        float soll = STUFEN[Stufe].schatten * (passiv ? 1 : Einstellungen.SCHATTEN[Mathf.Clamp(Einstellungen.Schatten.Stufe, 0, 2)]);
        if (Schattenweite == soll && schattenOrt >= 0) return;
        if (schattenOrt < 0)
        {
            Schattenweite = soll;
            schattenOrt = Grundwert<HDShadowSettings>()?.maxShadowDistance.value ?? 0;
        }
        Schattenweite = Mathf.MoveTowards(Schattenweite, soll, dt * .04f);
        schatten.maxShadowDistance.value = schattenOrt * Schattenweite;
        schatten.maxShadowDistance.overrideState = Schattenweite < 1 && schattenOrt > 0;
    }

    /// schnitt = das Bild springt gerade ohnehin: Auflösung und Gras dürfen mit
    void Uebernimm(bool schnitt)
    {
        var s = STUFEN[Stufe];
        const int NIEDRIG = (int)ScalableSettingLevelParameter.Level.Low;
        Setze(gi.enable, true, Gewaehlt == Wahl.Schoen && s.gi > 0); // MotocrossLicht baut ohne SSGI
        Setze(gi.quality, NIEDRIG, s.gi == 1);
        Setze(ssr.enabled, false, s.ssr == 0);
        Setze(ssr.quality, NIEDRIG, s.ssr == 1);
        Setze(nebel.enableVolumetricFog, false, s.nebel == 0);
        Setze(nebel.quality, NIEDRIG, s.nebel == 1);
        Setze(kontakt.enable, false, !s.kontakt);
        if (!schnitt) return;
        schattenOrt = -1;
        Gleite(0);
        SetzeProzent();
        Sparen();
        Setze(schatten.cascadeShadowSplitCount, s.stufen, s.stufen < 4);
        (glatt, kurz, zuviel, pause) = (0, 0, 0, Mathf.Max(pause, 1.5f)); // die ersten Bilder nach einem Schnitt sagen nichts
        takt.Neu();
        if (kamera) wurf.Alle(kamera.transform.position);
        float sicht = passiv ? 1 : Einstellungen.Weite.Zahl;
        QualitySettings.lodBias = lodGrund * sicht; // Bäume und Büsche wechseln früher auf einfachere Fassungen und verschwinden früher
        s.dichte *= passiv ? 1 : Einstellungen.Gras.Zahl;
        s.weite *= sicht;
        if (GrasDichte == s.dichte && GrasWeite == s.weite) return;
        (GrasDichte, GrasWeite) = (s.dichte, s.weite);
        (Gras.Dichte, Gras.Weite) = (s.dichte, s.weite);
        Rasen();
        Geaendert?.Invoke();
    }
    /// Gras, das am Gelände von Unity hängt. Baut die Kacheln neu auf, deshalb nur bei einem Schnitt
    readonly Dictionary<Terrain, (float dichte, float weite)> rasen = new();
    void Rasen()
    {
        foreach (var t in Terrain.activeTerrains)
        {
            if (!rasen.TryGetValue(t, out var voll)) rasen[t] = voll = (t.detailObjectDensity, t.detailObjectDistance);
            t.detailObjectDensity = voll.dichte * GrasDichte;
            t.detailObjectDistance = voll.weite * GrasWeite;
        }
    }
    /// Durchgänge, für die es in Motocross kein Material gibt. Lichtbrechung allein kostet jedes Bild einen zweiten Satz verkleinerter Bilder
    static readonly FrameSettingsField[] UNNOETIG =
    {
        FrameSettingsField.Refraction, FrameSettingsField.Distortion, FrameSettingsField.RoughDistortion, FrameSettingsField.TransparentSSR,
        FrameSettingsField.PlanarProbe, FrameSettingsField.Water,
    };
    void Sparen()
    {
        if (!kamera || !kamera.TryGetComponent<HDAdditionalCameraData>(out var hd) || !hd.customRenderingSettings) return;
        foreach (var f in UNNOETIG)
        {
            hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)f] = true;
            hd.renderingPathCustomFrameSettings.SetEnabled(f, false);
        }
    }
    static void Setze<T>(VolumeParameter<T> p, T wert, bool gilt)
    {
        p.value = wert;
        p.overrideState = gilt;
    }
    readonly List<Volume> alle = new();
    /// Wert der Szene ohne die eigenen Eingriffe: das oberste andere Volume, das ihn setzt
    T Grundwert<T>() where T : VolumeComponent
    {
        T best = null;
        float rang = float.MinValue;
        alle.Clear();
        alle.AddRange(FindObjectsByType<Volume>(FindObjectsSortMode.None));
        foreach (var v in alle)
        {
            if (v == wert || !v.isGlobal || v.weight <= 0 || v.priority < rang || !v.sharedProfile || !v.sharedProfile.TryGet<T>(out var c)) continue;
            bool setzt = false;
            foreach (var p in c.parameters) setzt |= p.overrideState;
            if (setzt) (best, rang) = (c, v.priority);
        }
        return best;
    }

    // ---------- Gerechneter Anteil ----------
    /// Der öffentliche Weg baut HDRP jedes Mal ganz neu auf (Hänger). Das Feld selbst zu ändern reicht: HDRP liest es in jedem Bild
    static readonly FieldInfo FELD = typeof(HDRenderPipelineAsset).GetField("m_RenderPipelineSettings", BindingFlags.Instance | BindingFlags.NonPublic);

    void VorDemBild()
    {
        if (Screen.width == groesse.x && Screen.height == groesse.y) return;
        groesse = new(Screen.width, Screen.height);
        SetzeProzent();
        // Wer mit Alt+Enter ins Vollbild geht, bekommt die alte Fenstergröße hochgezogen: auf die echte stellen
        if (Screen.fullScreen && !Hat("-screen-width") && !HubPruefung.Aktiv && versuche++ < 3) Vollbild();
    }
    void KamerasEinstellen(ScriptableRenderContext _, List<Camera> kameras)
    {
        if (kamera && !Application.isEditor) takt.VorDemBild(kamera, kameras.Count == 1 && kameras[0] == kamera && !HubPruefung.Aktiv);
        foreach (var k in kameras)
            if (k && k.cameraType == CameraType.Game && k.TryGetComponent<HDAdditionalCameraData>(out var hd)) hd.allowDynamicResolution = Prozent < 100;
    }
    void SetzeProzent()
    {
        if (!kamera) kamera = Camera.main;
        if (Application.isEditor || GraphicsSettings.currentRenderPipeline is not HDRenderPipelineAsset datei) return;
        var ziel = kamera ? kamera.targetTexture : null;
        float bild = (ziel ? (float)ziel.width * ziel.height : (float)Screen.width * Screen.height) * 1e-6f;
        int soll = Mathf.RoundToInt(100 * Mathf.Sqrt(punkte / Mathf.Max(.1f, bild)));
        if (Einstellungen.Schaerfe.Stufe > 0) soll = Einstellungen.SCHAERFEN[Mathf.Clamp(Einstellungen.Schaerfe.Stufe, 0, Einstellungen.SCHAERFEN.Length - 1)]; // fest eingestellt: Die Regelung nimmt nur noch die Stufen zurück
        if (int.TryParse(Arg("-hubSchaerfe"), out int fest) && fest > 0) soll = fest;
        if (erzwungen > 0) soll = erzwungen;
        if (passiv && erzwungen <= 0) soll = 100;
        soll = soll >= 95 ? 100 : Mathf.Max(50, soll);

        var alles = datei.currentPlatformRenderPipelineSettings;
        var w = alles.dynamicResolutionSettings;
        Prozent = soll;
        var wann = spaet ? DynamicResolutionHandler.UpsamplerScheduleType.AfterPost : DynamicResolutionHandler.UpsamplerScheduleType.BeforePost;
        if (w.STPInjectionPoint == wann && w.enabled == soll < 100 && w.forceResolution && Mathf.Approximately(w.forcedPercentage, soll)) return;
        w.STPInjectionPoint = wann;
        w.enabled = soll < 100;
        w.forceResolution = true; // sonst schaltet HDRP STP unter Linux ab
        w.forcedPercentage = soll;
        w.minPercentage = Mathf.Min(w.minPercentage, soll);
        w.dynResType = DynamicResolutionType.Software;
        w.useMipBias = true;
        alles.dynamicResolutionSettings = w;
        if (FELD != null) FELD.SetValue(datei, alles); else datei.currentPlatformRenderPipelineSettings = alles;
        Debug.Log("GÜTE " + Text());
    }
}
