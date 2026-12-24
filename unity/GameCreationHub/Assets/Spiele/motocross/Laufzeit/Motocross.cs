using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Basis.Hub;
using UnityEngine;
using UnityEngine.InputSystem;

/// Spielablauf: Eingabe → feste 1/60-s-Physik → Bild dazwischen gerechnet. Kamera, Rundenzeit, Anzeigen, Regler (F2).
///   -fahrtest <datei>            nur rechnen (Fahrtest.cs)
///   -fotos <ordner> [-nur a,b]   Bot fährt, Bilder an festen Stellen (1920 × 1080)
///   -messen <datei>              Bot fährt eine Runde in Echtzeit, Bildzeiten
///   -probe <bild.png>            Programm-Probe: Bild mit Anzeigen, dann Tastatur und Gamepad simuliert
///   -vorfuehren                  Bot fährt, bis jemand eine Taste drückt
public class Motocross : MonoBehaviour
{
    public Motorrad rad; public Fahrer fahrer; public Camera kamera; public Motorklang klang; public ParticleSystem staub, brocken; public Natur natur; public MotorradWerte werte = new();
    Strecke T; Fahrwerk b; Bot bot; Lage vor, nun, bild; float rest, start = 3; bool pause, regler, ego, foto, resetTaste; string text = ""; float textZeit, hilfe = 9; bool warEgo; Vector3 kOrt, kBlick; float kYaw, wackel, kHoehe; Steuer ein; Helmsicht helm; Func<Steuer, Steuer> eingriff;
    struct Regler { public string name, key, einheit; public float min, max, faktor; public Func<MotorradWerte, float> hol; public Action<MotorradWerte, float> setz; }
    static readonly Regler[] REGLER =
    {
        new() { name = "Leistung", key = "motor.leistung", einheit = "PS", min = 6, max = 45, faktor = 2, hol = w => w.leistung, setz = (w, v) => w.leistung = v }, new() { name = "Spitze", key = "motor.spitze", einheit = "km/h", min = 15, max = 60, faktor = 3.6f, hol = w => w.spitze, setz = (w, v) => w.spitze = v },
        new() { name = "Gewicht", key = "motor.gewicht", einheit = "kg", min = 90, max = 300, faktor = 1, hol = w => w.gewicht, setz = (w, v) => w.gewicht = v }, new() { name = "Bremse", key = "fahrwerk.bremse", min = 6, max = 45, faktor = 1, hol = w => w.bremse, setz = (w, v) => w.bremse = v },
        new() { name = "Grip", key = "fahrwerk.grip", min = 4, max = 30, faktor = 1, hol = w => w.grip, setz = (w, v) => w.grip = v }, new() { name = "Lenkung", key = "fahrwerk.lenkung", min = .6f, max = 3.5f, faktor = 1, hol = w => w.lenkung, setz = (w, v) => w.lenkung = v },
        new() { name = "Schwerkraft", key = "luft.schwerkraft", einheit = "m/s²", min = 1.6f, max = 20, faktor = 1, hol = w => w.schwerkraft, setz = (w, v) => w.schwerkraft = v }, new() { name = "Rotation in der Luft", key = "luft.nicken", min = 2, max = 20, faktor = 1, hol = w => w.luftNicken, setz = (w, v) => w.luftNicken = v },
        new() { name = "Whip", key = "luft.whip", min = 1, max = 12, faktor = 1, hol = w => w.luftDrehen, setz = (w, v) => w.luftDrehen = v }, new() { name = "Landehilfe", key = "luft.landehilfe", min = 0, max = 6, faktor = 1, hol = w => w.landehilfe, setz = (w, v) => w.landehilfe = v },
        new() { name = "Blickwinkel (Ego)", key = "kamera.sicht", einheit = "°", min = 55, max = 95, faktor = 1, hol = w => w.sicht, setz = (w, v) => w.sicht = v }, new() { name = "Kameraeffekte (Ego)", key = "kamera.effekte", einheit = "%", min = 0, max = 1, faktor = 100, hol = w => w.effekte, setz = (w, v) => w.effekte = v },
    };
    static string Arg(string n) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, n); return i >= 0 ? i + 1 < a.Length ? a[i + 1] : "" : null; }
    static string Zeit(float t) => string.Format(CultureInfo.InvariantCulture, "{0}:{1:00.00}", (int)(t / 60), t % 60).Replace('.', ',');
    void Sag(string s, float t = 1.6f) { text = s; textZeit = t; }

    void Awake()
    {
        T = new Strecke(); bool test = Arg("-fotos") != null || Arg("-messen") != null, pruefung = HubPruefung.Aktiv; if (!test && !pruefung && Arg("-probe") == null) for (int i = 0; i < REGLER.Length; i++) { string k = "mx2-" + REGLER[i].name; if (PlayerPrefs.HasKey(k)) REGLER[i].setz(werte, PlayerPrefs.GetFloat(k)); }
        VomHub(true); HubWerte.Geaendert += HubNeu;
        b = new Fahrwerk(T, werte) { bestzeit = PlayerPrefs.GetFloat("mx2-bestzeit", 0) };
        if (natur) natur.Pflanze(T, b.baeume); else b.baeume.AddRange(new Bewuchs(T).Hindernisse());
        b.Sturz += w => { klang.Sturz(); wackel = ruettel = 1; Sag(w switch { "wand" => "Zu kurz gesprungen", "baum" => "Hindernis getroffen", "trick" => "Trick zu spät beendet", "überschlag" => "Nach hinten übergeschlagen", _ => "Sturz!" }); Wolke(30, 3); };
        b.Landung += s => { fahrer.Aufprall(s.aufprall); helm.Stoss(s.aufprall); ruettel = Mathf.Max(ruettel, Mathf.Clamp01(s.aufprall / 9)); klang.Aufprall(s.aufprall); wackel = Mathf.Max(wackel, s.aufprall / 26); Wolke(6 + (int)(s.aufprall * 1.6f), 2); if (s.zeit > .6f) Sag($"{s.weite:0} m" + (s.name.Contains(" · ") ? s.name[s.name.IndexOf(" · ")..] : "") + (s.note == 2 ? " · perfekt!" : s.daneben < 0 ? " · zu kurz" : s.daneben > 0 ? " · zu weit" : s.note == 0 ? " · hart" : "")); };
        b.Runde += t => { bool neu = Mathf.Approximately(b.bestzeit, t); Sag(neu ? "Neue Bestzeit! " + Zeit(t) : "Runde " + Zeit(t), 3); if (neu && !test && bot == null) { PlayerPrefs.SetFloat("mx2-bestzeit", t); PlayerPrefs.Save(); } };
        helm = new Helmsicht(transform); ego = !test && !pruefung && Arg("-probe") == null && PlayerPrefs.GetInt("mx2-ego", 0) == 1; vor = nun = bild = Lage.Von(b); kYaw = b.yaw; if (Arg("-vorfuehren") != null || Arg("-probe") != null || test || pruefung) { bot = new Bot(b); start = 0; } if (test || Arg("-probe") != null) AudioListener.volume = 0; if (test) { foto = true; hilfe = 0; b.bestzeit = 0; }
    }
    // Regler aus dem Hub (werte.json, in Anzeige-Einheiten). Ein im Hub geänderter Wert schlägt den F2-Regler, sonst gilt F2
    readonly float[] hub = new float[REGLER.Length];
    void HubNeu() => VomHub(false);
    void VomHub(bool start)
    {
        var std = new MotorradWerte(); for (int i = 0; i < REGLER.Length; i++) { var r = REGLER[i]; float w = HubWerte.Zahl(r.key, r.hol(std) * r.faktor) / r.faktor; bool neu = start ? Mathf.Abs(w - r.hol(std)) > 1e-3f * r.max : w != hub[i]; hub[i] = w; if (!neu) continue; r.setz(werte, w); PlayerPrefs.DeleteKey("mx2-" + r.name); }
    }
    void OnDestroy() => HubWerte.Geaendert -= HubNeu;
    void Start() { Kamera(1, true); if (Arg("-fotos") is { Length: > 0 } o) StartCoroutine(Fotos(o)); else if (Arg("-probe") is { Length: > 0 } pr) StartCoroutine(Probe(pr)); else if (Arg("-messen") is { Length: > 0 } m) StartCoroutine(Messen(m)); }

    Steuer Eingabe()
    {
        var e = new Steuer(); if (Keyboard.current is { } k)
        {
            if (k.wKey.isPressed || k.upArrowKey.isPressed) e.gas += 1; if (k.sKey.isPressed || k.downArrowKey.isPressed) e.gas -= 1; if (k.dKey.isPressed || k.rightArrowKey.isPressed) e.lenken += 1; if (k.aKey.isPressed || k.leftArrowKey.isPressed) e.lenken -= 1;
            e.zurueck = k.shiftKey.isPressed; e.handbremse = k.spaceKey.isPressed; e.hinten = k.xKey.isPressed; e.scrub = k.gKey.isPressed; e.trick = k.eKey.isPressed; if (k.qKey.isPressed) e.gewicht += 1; if (k.fKey.isPressed) e.gewicht -= 1;
        }
        if (Gamepad.current is { } p)
        {
            static float Achse(float v) { float x = Mathf.Clamp01((Mathf.Abs(v) - .13f) / .87f); return Mathf.Sign(v) * x * (.58f + .42f * x); } var s = p.leftStick.ReadUnprocessedValue(); float rt = p.rightTrigger.ReadValue(), lt = p.leftTrigger.ReadValue(), q = Achse(s.x);
            if (rt > .04f || lt > .04f) { e.gas = lt > .04f ? -lt : rt; e.lt = lt; e.pad = true; } if (q != 0) e.lenken = q; var g = p.rightStick.ReadUnprocessedValue(); if (Achse(g.y) != 0) { e.gewicht = -Achse(g.y); e.pad = true; } if (Achse(g.x) != 0) { e.gewichtQuer = Achse(g.x); e.pad = true; } if (q != 0) e.pad = true; e.hinten |= p.rightShoulder.isPressed; e.kupplung = p.leftShoulder.isPressed; e.trick |= p.buttonSouth.isPressed; e.scrub |= p.buttonWest.isPressed;
        }
        return e;
    }
    void Update()
    {
        if (foto) return; var k = Keyboard.current; var p = Gamepad.current; bool Taste(Func<Keyboard, bool> f) => k != null && f(k); bool Knopf(Func<Gamepad, bool> f) => p != null && f(p);
        if (Taste(x => x.escapeKey.wasPressedThisFrame || x.pKey.wasPressedThisFrame) || Knopf(x => x.startButton.wasPressedThisFrame)) pause = !pause; if (Taste(x => x.f2Key.wasPressedThisFrame)) regler = !regler; if (Taste(x => x.cKey.wasPressedThisFrame) || Knopf(x => x.buttonNorth.wasPressedThisFrame)) { ego = !ego; PlayerPrefs.SetInt("mx2-ego", ego ? 1 : 0); Kamera(1, true); }
        if (Taste(x => x.backspaceKey.wasPressedThisFrame || x.nKey.wasPressedThisFrame) || Knopf(x => x.selectButton.wasPressedThisFrame)) Neustart(); if (Taste(x => x.rKey.wasPressedThisFrame) || Knopf(x => x.buttonEast.wasPressedThisFrame)) resetTaste = true; if (bot != null && Taste(x => x.anyKey.wasPressedThisFrame)) { bot = null; Neustart(); }
        Cursor.visible = pause || regler; klang.laut = pause ? 0 : .8f; if (pause) return; float dt = Mathf.Min(Time.deltaTime, .1f); ein = bot?.Denk() ?? Eingabe();
        rest += dt; while (rest >= Fahrwerk.DT) { rest -= Fahrwerk.DT; Rechne(); } Zeichne(rest / Fahrwerk.DT, dt);
    }
    void Neustart() { float bz = b.bestzeit; b.Neustart(); b.bestzeit = bz; vor = nun = Lage.Von(b); start = 3; textZeit = 0; kYaw = b.yaw; Kamera(1, true); }
    void Rechne()
    {
        vor = nun; if (start > 0) { float a = Mathf.Ceil(start); start -= Fahrwerk.DT; if (start <= 0) Sag("LOS!", 1); b.drehzahl = Mathf.Lerp(b.drehzahl, .2f + .6f * Mathf.Max(0, ein.gas), .1f); return; }
        if (bot != null) ein = bot.Denk(); if (eingriff != null) ein = eingriff(ein); ein.zuruecksetzen = resetTaste; resetTaste = false; b.Schritt(ein); nun = Lage.Von(b);
        if (b.boden && b.sturz <= 0) { var hinten = new Vector3(b.x - Mathf.Sin(b.yaw) * .85f, b.y + .08f, b.z - Mathf.Cos(b.yaw) * .85f); float n = (b.gas * b.gas * .5f + b.schlupf * 2.4f + b.brems * .25f) * Mathf.Clamp01(b.tempo / 8); if (UnityEngine.Random.value < n) Spritz(hinten, 1 + (int)(n * 2)); }
    }
    void Spritz(Vector3 o, int n)
    {
        if (!staub) return; var rueck = new Vector3(-Mathf.Sin(b.yaw), 0, -Mathf.Cos(b.yaw)); staub.Emit(new ParticleSystem.EmitParams { position = o, velocity = new Vector3(b.vx, 0, b.vz) * .25f + rueck * 1.5f + Vector3.up * .8f + UnityEngine.Random.insideUnitSphere * .8f, startSize = UnityEngine.Random.Range(.5f, 1.1f), startLifetime = UnityEngine.Random.Range(.9f, 1.8f) }, 1);
        for (int i = 0; i < n * 2; i++) brocken.Emit(new ParticleSystem.EmitParams { position = o, velocity = new Vector3(b.vx, 0, b.vz) * .35f + rueck * UnityEngine.Random.Range(3f, 8f) * (.3f + b.gas) + Vector3.up * UnityEngine.Random.Range(1.5f, 5f) + UnityEngine.Random.insideUnitSphere * 1.6f, startSize = UnityEngine.Random.Range(.012f, .05f) * (UnityEngine.Random.value < .1f ? 1.8f : 1), startLifetime = 1.1f }, 1);
    }
    void Wolke(int n, float k) { if (!staub) return; for (int i = 0; i < n; i++) { var r = UnityEngine.Random.insideUnitCircle; staub.Emit(new ParticleSystem.EmitParams { position = new(b.x + r.x * .6f, b.y + .15f, b.z + r.y * .6f), velocity = new Vector3(b.vx * .35f + r.x * k * 1.4f, .5f, b.vz * .35f + r.y * k * 1.4f), startSize = UnityEngine.Random.Range(.7f, 1.5f), startLifetime = UnityEngine.Random.Range(.9f, 2f) }, 1); } }
    void Zeichne(float t, float dt)
    {
        bild = Lage.Zwischen(vor, nun, t); rad.Zeige(bild, dt); fahrer.ego = ego; fahrer.Zeige(bild, dt); Kamera(dt, false); Ruetteln(dt); wackel = Mathf.Max(0, wackel - dt * 2.5f); textZeit -= dt; hilfe -= dt * (b.tempo > 3 ? 1 : 0);
        klang.drehzahl = b.drehzahl; klang.gas = b.gas; klang.tempo = Mathf.Abs(b.tempo); klang.schlupf = b.schlupf; klang.boden = b.boden; klang.schaltet = b.Schaltet;
    }
    /// Gamepad: feines Kribbeln von Motor und Boden, kräftiger Schlag bei der Landung
    float ruettel; void Ruetteln(float dt) { ruettel = Mathf.Max(0, ruettel - dt * 4); if (Gamepad.current is { } p && bot == null) p.SetMotorSpeeds(pause ? 0 : Mathf.Clamp01(ruettel + (b.boden ? b.schlupf * .5f : 0)), pause || !b.boden ? 0 : .04f + .10f * Mathf.Clamp01(b.tempo / 30) * b.gas); }
    void OnDisable() => Gamepad.current?.SetMotorSpeeds(0, 0);
    void Kamera(float dt, bool sofort)
    {
        var l = bild; float F(float k) => sofort ? 1 : 1 - Mathf.Exp(-dt * k); float v = Mathf.Abs(l.tempo), ziel = l.sturz ? kYaw * Mathf.Rad2Deg : (l.yaw - l.whip) * Mathf.Rad2Deg; kYaw = Mathf.LerpAngle(kYaw * Mathf.Rad2Deg, ziel, F(6.5f)) * Mathf.Deg2Rad; kHoehe = sofort ? l.ort.y : Mathf.Lerp(kHoehe, l.ort.y, F(l.luft ? 7 : 11));
        var vorn = new Vector3(Mathf.Sin(kYaw), 0, Mathf.Cos(kYaw)); var rauf = Vector3.up; float zit = wackel * wackel * .22f; var z = new Vector3(Mathf.PerlinNoise(Time.time * 23, 1) - .5f, Mathf.PerlinNoise(2, Time.time * 27) - .5f, 0) * zit;
        helm.effekte = werte.effekte; helm.winkel = werte.sicht; if (ego && !l.sturz) { helm.Zeige(rad.koerper, l, kamera, dt, sofort || !warEgo); warEgo = true; return; } if (warEgo) { warEgo = false; helm.Aus(); kamera.fieldOfView = 58 + v * .5f; }
        float ab = 4.1f + v * .035f + (l.luft ? .5f : 0); var fuss = new Vector3(l.ort.x, kHoehe, l.ort.z); if (l.sturz) fuss = Vector3.Lerp(fuss, l.fahrer, .5f); kOrt = fuss - vorn * ab + rauf * 1.75f; float boden = T.Sicht(kOrt.x, kOrt.z) + .7f; if (kOrt.y < boden) kOrt.y = boden;
        for (int i = 1; i < 6; i++) { var q = Vector3.Lerp(fuss + rauf * 1.2f, kOrt, i / 6f); float h = T.Sicht(q.x, q.z) + .35f - q.y; if (h > 0) kOrt.y += h * 6f / i; } kBlick = fuss + vorn * (2.5f + v * .12f) + rauf * 1.05f; kamera.transform.position = kOrt + z; kamera.transform.rotation = Quaternion.LookRotation(kBlick + z * .5f - kamera.transform.position, Quaternion.Euler(0, 0, l.luft ? 0 : l.kipp * 10) * Vector3.up);
        kamera.fieldOfView = Mathf.Lerp(kamera.fieldOfView, 58 + v * .5f, F(4));
    }

    // ---------- Anzeigen ----------
    GUIStyle gross, mittel, klein, rechts; Texture2D weiss;
    void Kasten(Rect r, Color c) { GUI.color = c; GUI.DrawTexture(r, weiss); GUI.color = Color.white; }
    void Schrift(Rect r, string s, GUIStyle g, Color c) { g.normal.textColor = new Color(0, 0, 0, c.a * .55f); GUI.Label(new(r.x + 2, r.y + 2, r.width, r.height), s, g); g.normal.textColor = c; GUI.Label(r, s, g); }
    void OnGUI()
    {
        if (foto) return; weiss ??= Texture2D.whiteTexture; gross ??= new(GUI.skin.label) { fontSize = 84, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter }; mittel ??= new(GUI.skin.label) { fontSize = 38, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter }; klein ??= new(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleLeft }; rechts ??= new(GUI.skin.label) { fontSize = 92, fontStyle = FontStyle.Bold, alignment = TextAnchor.LowerRight };
        float s = Screen.height / 1080f, B = Screen.width / s; GUI.matrix = Matrix4x4.Scale(new(s, s, 1)); var gelb = new Color(1, .72f, .13f); var hell = new Color(.97f, .97f, .95f); var matt = new Color(.97f, .97f, .95f, .72f);
        Kasten(new(40, 36, 300, 118), new(0, 0, 0, .38f)); Kasten(new(40, 36, 6, 118), gelb); klein.fontSize = 44; Schrift(new(62, 42, 270, 56), Zeit(start > 0 ? 0 : b.rundenzeit), klein, hell); klein.fontSize = 21; Schrift(new(62, 94, 270, 28), "Runde " + b.runde + (b.rundeGueltig ? "" : " · zählt nicht"), klein, matt); Schrift(new(62, 120, 270, 28), "Bestzeit " + (b.bestzeit > 0 ? Zeit(b.bestzeit) : "–"), klein, matt);
        Schrift(new(B - 460, 900, 330, 110), Mathf.RoundToInt(Mathf.Abs(b.tempo) * 3.6f).ToString(), rechts, hell); Schrift(new(B - 122, 948, 90, 40), "km/h", klein, matt); Schrift(new(B - 122, 918, 90, 40), "Gang " + b.gang, klein, matt); Kasten(new(B - 340, 1014, 300, 9), new(0, 0, 0, .45f)); Kasten(new(B - 340, 1014, 300 * b.drehzahl, 9), b.drehzahl > .9f ? new Color(1, .3f, .15f) : gelb);
        if (start > 0 && !pause) Schrift(new(B / 2 - 300, 300, 600, 140), Mathf.CeilToInt(start).ToString(), gross, gelb); if (textZeit > 0) Schrift(new(B / 2 - 600, 210, 1200, 70), text, mittel, new Color(hell.r, hell.g, hell.b, Mathf.Clamp01(textZeit * 3)));
        if (hilfe > 0 && !pause) { Kasten(new(B / 2 - 640, 930, 1130, 96), new(0, 0, 0, .38f)); Schrift(new(B / 2 - 620, 936, 1100, 40), "W Gas · S Bremse · A/D lenken · Shift zurücklehnen · Leertaste Handbremse", klein, hell); Schrift(new(B / 2 - 620, 976, 1100, 40), "In der Luft: W/S drehen, A/D Whip, E Trick · R zurücksetzen · N Neustart · C Kamera", klein, matt); }
        if (pause) { Kasten(new(0, 0, B, 1080), new(0, 0, 0, .55f)); Schrift(new(B / 2 - 400, 330, 800, 120), "Pause", gross, hell); if (Knopf(new(B / 2 - 170, 490, 340, 60), "Weiter")) pause = false; if (Knopf(new(B / 2 - 170, 565, 340, 60), "Neustart")) { pause = false; Neustart(); } if (Knopf(new(B / 2 - 170, 640, 340, 60), "Regler (F2)")) { pause = false; regler = true; } if (Knopf(new(B / 2 - 170, 715, 340, 60), "Beenden")) Application.Quit(); }
        if (regler) Regeln(B, hell, matt);
    }
    bool Knopf(Rect r, string s) { bool d = r.Contains(Event.current.mousePosition); Kasten(r, d ? new(1, .72f, .13f, .95f) : new(.12f, .13f, .15f, .92f)); mittel.fontSize = 26; Schrift(r, s, mittel, d ? new(.08f, .08f, .1f) : Color.white); mittel.fontSize = 38; return GUI.Button(r, GUIContent.none, GUIStyle.none); }
    void Regeln(float B, Color hell, Color matt)
    {
        var f = new Rect(B - 480, 40, 440, 120 + REGLER.Length * 62); Kasten(f, new(.06f, .07f, .08f, .88f)); Schrift(new(f.x + 24, f.y + 12, 380, 40), "Regler (F2 schließt)", klein, hell); var std = new MotorradWerte();
        for (int i = 0; i < REGLER.Length; i++) { var r = REGLER[i]; float y = f.y + 60 + i * 62, w = r.hol(werte), n; Schrift(new(f.x + 24, y, 390, 28), $"{r.name}: {(r.faktor * w).ToString(r.max * r.faktor > 40 ? "0" : "0.0")} {r.einheit}", klein, Mathf.Approximately(w, r.hol(std)) ? matt : hell); n = GUI.HorizontalSlider(new(f.x + 24, y + 32, 390, 20), w, r.min, r.max); if (n != w) { r.setz(werte, n); PlayerPrefs.SetFloat("mx2-" + r.name, n); } }
        if (Knopf(new(f.x + 24, f.yMax - 56, 390, 42), "Standard")) foreach (var r in REGLER) { r.setz(werte, r.hol(std)); PlayerPrefs.DeleteKey("mx2-" + r.name); }
    }

    // ---------- Bilder und Messung ----------
    // name, Strecken-Meter (oder Sprung + Meter), Kamera: Verfolger, fester Abstand (rechts, hoch, vor) oder Ego (fov = −1)
    (string name, float s, Vector3 ab, float fov)[] Blicke()
    {
        float Bei(string n, float m) => T.teile.Find(f => f.name == n).s + m; return new[]
        {
            ("start", T.Start + 14, Vector3.zero, 0f), ("sprung", Bei("Whip-Table", 25), new Vector3(7.5f, .2f, 5.5f), 42f), ("strecke", Bei("Whip-Table", -8), Vector3.zero, 0f), ("anlieger", T.pts.First(p => p.k != 0).s + 16, new Vector3(-5, 1.6f, 6), 45f),
            ("nah", T.Start + 34, new Vector3(2.4f, .9f, 1.3f), 42f), ("landung", Bei("Weitsprung", 62), Vector3.zero, 0f), ("wellen", Bei("Waschbrett", 12), new Vector3(4.2f, .9f, 1.5f), 45f), ("sturz", Bei("Klippe", 60), new Vector3(6f, 2.2f, 4f), 62f), ("oben", Bei("Holeshot", 26), new Vector3(-26, 22, -34), 55f), ("hinten", T.Start + 30, new Vector3(-1.6f, 1.5f, -2.6f), 50f),
            ("ego-ebene", Bei("Vollgas-Sprung", -22), Vector3.zero, -1f), ("ego-sprung", Bei("Klippe", 38), Vector3.zero, -1f), ("ego-landung", Bei("Klippe", 72), Vector3.zero, -1f), ("ego-kurve", T.pts.First(p => p.k != 0).s + 20, Vector3.zero, -1f), ("ego-wheelie", Bei("Weitsprung", -4), Vector3.zero, -1f), ("ego-whip", Bei("Whip-Table", 44), Vector3.zero, -1f), ("whip", Bei("Whip-Table", 44), new Vector3(5.5f, .4f, 6.5f), 46f),
        };
    }
    IEnumerator Fotos(string ordner)
    {
        Directory.CreateDirectory(ordner); var nur = Arg("-nur")?.Split(','); var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); rt.Create(); kamera.targetTexture = rt; bool hand = Application.isBatchMode; if (hand) kamera.enabled = false; Time.captureDeltaTime = Fahrwerk.DT;
        foreach (var v in Blicke().Where(v => nur == null || nur.Contains(v.name)).OrderBy(v => v.s))
        {
            const int BILDER = 50; ego = v.fov < 0; b.Neustart(); vor = nun = bild = Lage.Von(b); kYaw = b.yaw; Kamera(1, true); var spur = new List<float>(); for (int i = 0; i < 7200 && (b.s > T.L - 60 ? b.s - T.L : b.s) < v.s; i++) { b.Schritt(bot.Denk()); spur.Add(b.s); } int bis = spur.Count; b.Neustart(); bot = new Bot(b);
            for (int i = 0; i < bis; i++) { bool ende = i > bis - 80; eingriff = !ende ? null : v.name.EndsWith("whip") ? e => { if (!b.boden) e.lenken = 1; return e; } : v.name == "ego-wheelie" ? e => { e.zurueck = true; e.gas = 1; return e; } : null; Rechne(); if (v.name == "sturz" && i == bis - 32) b.Stuerzen("schief"); bool zeig = i > bis - BILDER; if (!zeig) { bild = nun; if (i > bis - 200) { rad.Zeige(bild, Fahrwerk.DT); fahrer.ego = ego; fahrer.Zeige(bild, Fahrwerk.DT); Kamera(Fahrwerk.DT, false); } continue; } Zeichne(1, Fahrwerk.DT); Fest(v); yield return null; if (hand) kamera.Render(); }
            for (int i = 0; i < 10; i++) { Fest(v); yield return null; if (hand) kamera.Render(); } if (!hand) yield return new WaitForEndOfFrame(); // Belichtung und Glättung beruhigen
            var t = new Texture2D(1920, 1080, TextureFormat.RGB24, false); var alt = RenderTexture.active; RenderTexture.active = rt; t.ReadPixels(new(0, 0, 1920, 1080), 0, 0); RenderTexture.active = alt; File.WriteAllBytes(Path.Combine(ordner, v.name + ".png"), t.EncodeToPNG()); Destroy(t); Debug.Log($"BILD {v.name} bei {b.s:0} m, {b.tempo * 3.6f:0} km/h, {(b.boden ? "Boden" : "Luft")}");
        }
        eingriff = null; Ende();
    }
    void Fest((string name, float s, Vector3 ab, float fov) v) { if (v.fov <= 0) return; var q = Quaternion.Euler(0, (bild.yaw - bild.whip) * Mathf.Rad2Deg, 0); var o = bild.ort + q * v.ab; if (o.y < T.Sicht(o.x, o.z) + .3f) o.y = T.Sicht(o.x, o.z) + .3f; kamera.transform.SetPositionAndRotation(o, Quaternion.LookRotation(bild.ort + Vector3.up * .85f - o)); kamera.fieldOfView = v.fov; }
    IEnumerator Messen(string datei)
    {
        QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); rt.Create(); kamera.targetTexture = rt; for (int i = 0; i < 60; i++) { Zeichne(1, .016f); yield return null; }
        var dt = new List<float>(); var gpu = new List<double>(); var ft = new FrameTiming[1]; bool fertig = false; b.Runde += _ => fertig = true; while (!fertig && dt.Count < 60000) { float d = Mathf.Min(Time.unscaledDeltaTime, .1f); rest += d; while (rest >= Fahrwerk.DT) { rest -= Fahrwerk.DT; Rechne(); } Zeichne(rest / Fahrwerk.DT, d); FrameTimingManager.CaptureFrameTimings(); yield return null; dt.Add(Time.unscaledDeltaTime * 1000); if (FrameTimingManager.GetLatestTimings(1, ft) > 0 && ft[0].gpuFrameTime > 0) gpu.Add(ft[0].gpuFrameTime); }
        float mittel = dt.Average(); dt.Sort(); var c = CultureInfo.InvariantCulture; string z = string.Format(c, "MESSUNG Runde {0:0.0} s: {1:0.0} Bilder/s im Mittel, langsamstes 1 % {2:0.0} Bilder/s, GPU {3:0.00} ms, {4} Bilder, Stürze {5}, {6}, {7}×{8}", b.letzteRunde, 1000 / mittel, 1000 / dt[(int)(dt.Count * .99f)], gpu.Count > 0 ? gpu.Average() : 0, dt.Count, b.stuerze, SystemInfo.graphicsDeviceName, rt.width, rt.height); File.WriteAllText(datei, z); Debug.Log(z); Ende();
    }
    IEnumerator Probe(string datei)
    {
        Application.runInBackground = true; InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; var k = InputSystem.AddDevice<Keyboard>(); var g = InputSystem.AddDevice<Gamepad>(); void Druck(params Key[] t) => InputSystem.QueueStateEvent(k, new UnityEngine.InputSystem.LowLevel.KeyboardState(t)); void Pad(float gas, float x) => InputSystem.QueueStateEvent(g, new UnityEngine.InputSystem.LowLevel.GamepadState { rightTrigger = gas, leftStick = new(x, 0) });
        var o = new List<string>(); void Pruef(string n, bool ok, float w) => o.Add(FormattableString.Invariant($"PROBE {(ok ? "ok" : "FEHLER")} {n}: {w:0.0}")); yield return new WaitForSeconds(11); yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.GetFullPath(datei)); yield return new WaitForSeconds(.6f); Pruef("Motorklang (Pegel in %)", klang.pegel > .0004f && klang.spitze < 1, Mathf.Sqrt(klang.pegel) * 100); Pruef("Bot fährt (km/h)", b.tempo > 5, b.tempo * 3.6f);
        Druck(Key.N); yield return null; yield return null; Druck(); bot = null; Neustart(); Pruef("Neustart steht", b.tempo < .5f, b.tempo); yield return new WaitForSeconds(3.2f); Druck(Key.W); yield return new WaitForSeconds(1.6f); Pruef("Taste W gibt Gas (km/h)", b.tempo > 8, b.tempo * 3.6f); float y = b.yaw; Druck(Key.W, Key.D); yield return new WaitForSeconds(.5f); Pruef("Taste D lenkt nach rechts (Grad)", Mathf.DeltaAngle(y * 57.3f, b.yaw * 57.3f) > 2, Mathf.DeltaAngle(y * 57.3f, b.yaw * 57.3f)); float v = b.tempo; Druck(Key.S); yield return new WaitForSeconds(.5f); Pruef("Taste S bremst (km/h)", b.tempo < v - 3, b.tempo * 3.6f);
        Druck(Key.R); yield return new WaitForSeconds(.2f); Druck(); Pruef("Taste R setzt zurück (Abstand zur Mitte m)", Mathf.Abs(T.lat[T.Zelle(b.x, b.z)]) < 2, T.lat[T.Zelle(b.x, b.z)]); Druck(Key.F2); yield return null; yield return null; Pruef("F2 öffnet Regler", regler, regler ? 1 : 0); Druck(); yield return new WaitForSeconds(.3f); ScreenCapture.CaptureScreenshot(Path.GetFullPath(datei).Replace(".png", "-regler.png")); yield return new WaitForSeconds(.3f); regler = false;
        Neustart(); yield return new WaitForSeconds(3.2f); Pad(1, 0); yield return new WaitForSeconds(1.6f); Pruef("Gamepad gibt Gas (km/h)", b.tempo > 8, b.tempo * 3.6f); y = b.yaw; Pad(1, -1); yield return new WaitForSeconds(.5f); Pruef("Gamepad lenkt nach links (Grad)", Mathf.DeltaAngle(y * 57.3f, b.yaw * 57.3f) < -2, Mathf.DeltaAngle(y * 57.3f, b.yaw * 57.3f)); foreach (var z in o) Debug.Log(z); File.WriteAllLines(Path.ChangeExtension(datei, ".txt"), o); Ende();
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
