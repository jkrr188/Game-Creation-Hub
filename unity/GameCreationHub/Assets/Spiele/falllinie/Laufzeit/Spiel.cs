using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Basis.Hub;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Falllinie
{
    /// Spielablauf: Menü → Countdown → Abfahrt → Ergebnis. Eingabe → feste 1/60-s-Physik → Bild dazwischen gerechnet.
    ///   -mtbtest <datei>             nur rechnen (Fahrtest.cs)
    ///   -fotos <ordner> [-nur a,b]   Bot fährt, Bilder an festen Stellen (1920 × 1080)
    ///   -messen <datei>              Bot fährt jede Strecke in Echtzeit, Bildzeiten
    ///   -probe <bild.png>            Bild mit Anzeigen, dann Tastatur und Gamepad simuliert
    ///   -vorfuehren                  Bot fährt, bis jemand eine Taste drückt
    public class Spiel : MonoBehaviour
    {
        enum Phase { Menue, Fahrt, Ergebnis }

        public Rad rad, geistRad;
        public Camera kamera;
        public Klang klang;
        public Wirbel wirbel;
        /// Je Abfahrt eine fertige Welt; nur die gewählte ist eingeschaltet
        public GameObject[] welten;
        public Werte werte = new();

        readonly Strecke[] strecken = new Strecke[3];
        readonly List<Vector4>[] waelder = new List<Vector4>[3];
        Strecke T; Fahrwerk b; Bot bot; Linse linse; Geist geist = new(), spur = new();
        Phase phase = Phase.Menue; int variante, stufe = 1, wahl; bool pause, regler, ego, foto, geistAn = true, resetTaste, neueBestzeit;
        Stand vor, nun, bild; float rest, start, text2Zeit, textZeit, hilfe = 14, fahrzeit, seitZiel; string text = "", text2 = ""; bool gut;
        float kYaw, kHoehe, wackel, ruettel; Steuer ein; Func<Steuer, Steuer> eingriff;

        // ---------- Regler ----------
        struct Regler { public string name, key, einheit; public float min, max, faktor; public Func<Werte, float> hol; public Action<Werte, float> setz; }
        static readonly Regler[] REGLER =
        {
            new() { name = "Tempo", key = "fahrt.tempo", einheit = "km/h", min = 15, max = 35, faktor = 3.6f, hol = w => w.spitze, setz = (w, v) => w.spitze = v },
            new() { name = "Antritt", key = "fahrt.antritt", min = 3, max = 9, faktor = 1, hol = w => w.antritt, setz = (w, v) => w.antritt = v },
            new() { name = "Bremse", key = "fahrt.bremse", min = 5, max = 20, faktor = 1, hol = w => w.bremse, setz = (w, v) => w.bremse = v },
            new() { name = "Seitenhalt", key = "fahrt.grip", min = 5, max = 22, faktor = 1, hol = w => w.grip, setz = (w, v) => w.grip = v },
            new() { name = "Lenkung", key = "fahrt.lenkung", min = 1, max = 3.5f, faktor = 1, hol = w => w.lenkung, setz = (w, v) => w.lenkung = v },
            new() { name = "Pumpen", key = "fahrt.pumpen", min = 0, max = 2, faktor = 1, hol = w => w.pumpen, setz = (w, v) => w.pumpen = v },
            new() { name = "Absprung", key = "sprung.kraft", einheit = "m/s", min = 2, max = 7, faktor = 1, hol = w => w.sprung, setz = (w, v) => w.sprung = v },
            new() { name = "Whip", key = "sprung.whip", min = 2, max = 14, faktor = 1, hol = w => w.whip, setz = (w, v) => w.whip = v },
            new() { name = "Landehilfe", key = "sprung.landehilfe", min = 0, max = 6, faktor = 1, hol = w => w.landehilfe, setz = (w, v) => w.landehilfe = v },
            new() { name = "Blickwinkel (Ego)", key = "kamera.sicht", einheit = "°", min = 55, max = 95, faktor = 1, hol = w => w.sicht, setz = (w, v) => w.sicht = v },
            new() { name = "Kameraeffekte", key = "kamera.effekte", einheit = "%", min = 0, max = 1, faktor = 100, hol = w => w.effekte, setz = (w, v) => w.effekte = v },
        };
        static string Merk(Regler r) => "falllinie-regler-" + r.key;
        // Ein im Hub geänderter Wert schlägt den F2-Regler, sonst gilt F2
        readonly float[] hub = new float[REGLER.Length];
        void HubNeu() => VomHub(false);
        void VomHub(bool anfang)
        {
            var std = new Werte();
            for (int i = 0; i < REGLER.Length; i++)
            {
                var r = REGLER[i]; float w = HubWerte.Zahl(r.key, r.hol(std) * r.faktor) / r.faktor; bool neu = anfang ? Mathf.Abs(w - r.hol(std)) > 1e-3f * r.max : w != hub[i];
                hub[i] = w; if (!neu) continue; r.setz(werte, w); PlayerPrefs.DeleteKey(Merk(r));
            }
        }

        static string Arg(string n) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, n); return i >= 0 ? i + 1 < a.Length ? a[i + 1] : "" : null; }
        static string Zeit(float t) => string.Format(CultureInfo.InvariantCulture, "{0}:{1:00.00}", (int)(t / 60), Mathf.Floor(t % 60 * 100) / 100).Replace('.', ',');
        void Sag(string s, float t = 1.6f) { text = s; textZeit = t; }

        // ---------- Aufbau ----------
        bool automatik; // Bilder, Messung, Probe oder Hub-Prüfung: kein Menü, Bot fährt, nichts speichern
        void Awake()
        {
            automatik = Arg("-fotos") != null || Arg("-messen") != null || Arg("-probe") != null || HubPruefung.Aktiv; bool vorfuehren = Arg("-vorfuehren") != null;
            if (!automatik) foreach (var r in REGLER) if (PlayerPrefs.HasKey(Merk(r))) r.setz(werte, PlayerPrefs.GetFloat(Merk(r)));
            VomHub(true); HubWerte.Geaendert += HubNeu; linse = new Linse(transform); stufe = Kampagne.Stufe; geistAn = PlayerPrefs.GetInt("falllinie-geist", 1) == 1;
            ego = !automatik && PlayerPrefs.GetInt("falllinie-ego", 0) == 1; if (geistRad) geistRad.gameObject.SetActive(false);
            if (Arg("-fotos") != null || Arg("-messen") != null || Arg("-probe") != null) AudioListener.volume = 0;
            Lade(automatik ? 0 : Mathf.Clamp(PlayerPrefs.GetInt("falllinie-strecke", 0), 0, 2)); wahl = variante;
            if (automatik || vorfuehren) { Los(); bot = new Bot(b); start = 0; hilfe = 0; }
            else if (HubWeiter.Hole(out Verlauf da)) Fortsetzen(da);
            if (!automatik) HubWeiter.Sichern = () => bot == null && phase == Phase.Fahrt && !b.imZiel ? new Verlauf { variante = variante, s = b.s, zeit = b.zeit, punkte = b.punkte, strafe = b.strafe, flugzeit = b.flugzeit, fahrzeit = fahrzeit, tor = b.tor, verpasst = b.verpasst, stuerze = b.stuerze, resets = b.resets } : null;
        }
        /// Abfahrt nach dem Neuladen (F8): an derselben Stelle aus dem Stand weiter. Zählt nicht als Bestzeit
        [Serializable] class Verlauf { public int variante, tor, verpasst, stuerze, resets; public float s, zeit, punkte, strafe, flugzeit, fahrzeit; }
        bool fortgesetzt;
        void Fortsetzen(Verlauf a)
        {
            wahl = Mathf.Clamp(a.variante, 0, 2); Los(); fortgesetzt = true; b.Setze(Mathf.Clamp(a.s, T.Start, T.Ziel - 5), 0); b.zeit = a.zeit; b.punkte = a.punkte; b.strafe = a.strafe; b.flugzeit = a.flugzeit; b.tor = Mathf.Min(a.tor, T.Tore.Count);
            b.verpasst = a.verpasst; b.stuerze = a.stuerze; b.resets = a.resets; fahrzeit = a.fahrzeit; vor = nun = bild = Bild(); kYaw = b.yaw; Kamera(1, true);
        }
        void Start()
        {
            Kamera(1, true); if (Arg("-fotos") is { Length: > 0 } o) StartCoroutine(Fotos(o)); else if (Arg("-probe") is { Length: > 0 } p) StartCoroutine(Probe(p)); else if (Arg("-messen") is { Length: > 0 } m) StartCoroutine(Messen(m));
        }
        void OnDestroy() => HubWerte.Geaendert -= HubNeu;
        void OnDisable() => Gamepad.current?.SetMotorSpeeds(0, 0);
        /// Fenster gewechselt: anhalten, sonst rollt das Rad allein weiter
        void OnApplicationFocus(bool da) { if (!da && !pause && phase == Phase.Fahrt && bot == null && !automatik) Halte(); }
        void Halte() { pause = true; knopf = 0; }

        /// Welt einschalten, Strecke rechnen (einmal etwa 0,1 s) und das Rad an den Start stellen. Dahinter fährt im Menü der Bot
        void Lade(int v)
        {
            variante = v; T = strecken[v] ??= new Strecke(v); for (int i = 0; i < welten.Length; i++) if (welten[i]) welten[i].SetActive(i == v);
            b = new Fahrwerk(T, werte); b.hindernisse.AddRange(waelder[v] ??= Wald.Hindernisse(T)); Verbinde(); bot = new Bot(b); geist = Geist.Lade(v); Stelle();
        }
        void Verbinde()
        {
            b.Sturz += w =>
            {
                klang.Sturz(); wackel = ruettel = 1; if (phase != Phase.Fahrt) return;
                Sag(w switch { "wand" => "Zu kurz gesprungen", "baum" => "Baum erwischt", "überschlag" => "Über den Lenker! Weniger Vorderbremse", "hart" => "Zu hart gelandet", _ => "Sturz!" });
            };
            b.Zurueckgesetzt += () => { vor = nun = bild = Bild(); kYaw = b.yaw; Kamera(1, true); if (phase == Phase.Fahrt && b.stuerze == 0) Sag("Zurück auf den Weg, +2 s"); };
            b.Landung += q =>
            {
                klang.Aufprall(q.aufprall); ruettel = Mathf.Max(ruettel, Mathf.Clamp01(q.aufprall / 8)); wackel = Mathf.Max(wackel, q.aufprall / 22); if (phase != Phase.Fahrt || q.zeit < .4f) return;
                Figuren.Publikum.Jubel(rad.transform.position, .35f + .12f * q.zeit);
                string wie = q.note == 2 ? "sauber" : q.daneben < 0 ? "zu kurz" : q.daneben > 0 ? "zu weit" : q.note == 1 ? "" : "harte Landung", art = q.name.Contains(" · ") ? q.name[(q.name.IndexOf(" · ") + 3)..] + " · " : "";
                Sag($"{art}{q.zeit.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',')} s Airtime{(wie != "" ? " · " + wie : "")}{(q.punkte > 0 ? "  +" + q.punkte : "")}");
            };
            b.TorDurch += durch =>
            {
                spur.tore.Add(fahrzeit); if (phase != Phase.Fahrt) return; klang.Glocke(durch ? 988 : 311, .5f); gut = durch; text2Zeit = 1.8f; text2 = durch ? "Tor  +150" : "Tor verpasst  +2 s";
                int i = spur.tore.Count - 1; if (geist.Da && !fortgesetzt && i < geist.tore.Count) { float d = fahrzeit - geist.tore[i]; text2 += $"   {(d < 0 ? "−" : "+")}{Mathf.Abs(d).ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',')} s"; }
            };
            b.Ziel += Angekommen;
        }
        Stand Bild() { var s = b.Bild(); s.effekte = werte.effekte; return s; }
        void Stelle() { fortgesetzt = false; b.Neustart(); spur.Leeren(); fahrzeit = rest = seitZiel = 0; vor = nun = bild = Bild(); kYaw = b.yaw; Kamera(1, true); }
        void Los()
        {
            if (wahl != variante) Lade(wahl); phase = Phase.Fahrt; bot = null; pause = false; start = 3; textZeit = text2Zeit = 0; Stelle(); if (automatik) return; PlayerPrefs.SetInt("falllinie-strecke", variante); klang.Glocke(440);
        }
        void InsMenue() { phase = Phase.Menue; pause = regler = false; Gamepad.current?.SetMotorSpeeds(0, 0); wahl = variante; Stelle(); bot = new Bot(b); textZeit = text2Zeit = 0; }
        void Angekommen()
        {
            if (phase != Phase.Fahrt) return; seitZiel = 0; klang.Glocke(1318, .8f); neueBestzeit = false; Sag("Ziel!", 2);
            if (bot != null || automatik || fortgesetzt) return;
            neueBestzeit = Kampagne.Melde(variante, stufe, b.zeit, b.punkte); klang.Jubel(neueBestzeit ? 1 : .6f); if (neueBestzeit) { spur.Speichere(variante); }
        }

        // ---------- Eingabe ----------
        Steuer Eingabe()
        {
            var e = new Steuer();
            if (Keyboard.current is { } k)
            {
                if (k.wKey.isPressed || k.upArrowKey.isPressed) e.gas += 1; if (k.sKey.isPressed || k.downArrowKey.isPressed) e.gas -= 1;
                if (k.dKey.isPressed || k.rightArrowKey.isPressed) e.lenken += 1; if (k.aKey.isPressed || k.leftArrowKey.isPressed) e.lenken -= 1;
                if (k.qKey.isPressed) e.gewicht += 1; if (k.eKey.isPressed) e.gewicht -= 1; if (k.fKey.isPressed) e.vorn = 1; e.springen = k.spaceKey.isPressed; e.pumpen = k.shiftKey.isPressed;
            }
            if (Gamepad.current is { } p)
            {   // linker Stick lenkt, rechter verlagert das Gewicht
                static float Achse(float v) { float x = Mathf.Clamp01((Mathf.Abs(v) - .13f) / .87f); return Mathf.Sign(v) * x * (.58f + .42f * x); }
                float rt = p.rightTrigger.ReadValue(), lt = p.leftTrigger.ReadValue(), q = Achse(p.leftStick.ReadUnprocessedValue().x); var g = p.rightStick.ReadUnprocessedValue();
                if (rt > .04f || lt > .04f) { e.gas = lt > .04f ? -lt : rt; e.pad = true; } if (q != 0) { e.lenken = q; e.pad = true; }
                if (Achse(g.y) != 0) { e.gewicht = -Achse(g.y); e.pad = true; } if (Achse(g.x) != 0) { e.gewichtQuer = Achse(g.x); e.pad = true; }
                if (p.leftShoulder.isPressed) e.vorn = 1; e.pumpen |= p.rightShoulder.isPressed; e.springen |= p.buttonSouth.isPressed;
            }
            return e;
        }
        static bool Taste(Func<Keyboard, bool> f) => Keyboard.current is { } k && f(k);
        static bool Pad(Func<Gamepad, bool> f) => Gamepad.current is { } p && f(p);

        void Update()
        {
            if (foto) return;
            if (phase == Phase.Menue) MenueTasten(); else FahrtTasten();
            Cursor.visible = pause || regler || phase != Phase.Fahrt; klang.Publikum(b.s > T.Ziel - 60 ? Mathf.Clamp01((b.s - T.Ziel + 60) / 60) : 0);
            if (pause) { klang.Zeige(b, ego, 0, 0); Gamepad.current?.SetMotorSpeeds(0, 0); return; }
            float dt = Mathf.Min(Time.deltaTime, .1f); ein = bot != null ? default : Eingabe(); rest += dt; while (rest >= Fahrwerk.DT) { rest -= Fahrwerk.DT; Rechne(); } Zeichne(rest / Fahrwerk.DT, dt);
        }
        void MenueTasten()
        {
            if (Taste(k => k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame) || Pad(p => p.dpad.left.wasPressedThisFrame)) Waehle(wahl + 2);
            if (Taste(k => k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame) || Pad(p => p.dpad.right.wasPressedThisFrame)) Waehle(wahl + 1);
            if (Taste(k => k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) || Pad(p => p.dpad.up.wasPressedThisFrame)) Stufe(Mathf.Min(2, stufe + 1));
            if (Taste(k => k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) || Pad(p => p.dpad.down.wasPressedThisFrame)) Stufe(Mathf.Max(0, stufe - 1));
            if (Taste(k => k.f2Key.wasPressedThisFrame)) regler = !regler; if (Taste(k => k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame) || Pad(p => p.buttonSouth.wasPressedThisFrame)) Los();
        }
        void Waehle(int v) { wahl = v % 3; Lade(wahl); textZeit = 0; }
        void Stufe(int s) { stufe = s; Kampagne.Stufe = s; }
        void FahrtTasten()
        {
            if (bot != null && !automatik && Taste(k => k.anyKey.wasPressedThisFrame)) { Los(); return; }
            if (phase == Phase.Ergebnis)
            {
                // Wer im Ziel noch lenkt oder springt, soll das Ergebnis nicht gleich wegdrücken
                if (seitZiel < 2.6f) return;
                if (Taste(k => k.enterKey.wasPressedThisFrame || k.nKey.wasPressedThisFrame) || Pad(p => p.buttonSouth.wasPressedThisFrame)) { Los(); return; }
                if (Taste(k => k.escapeKey.wasPressedThisFrame) || Pad(p => p.buttonEast.wasPressedThisFrame)) { InsMenue(); return; }
                if (Taste(k => k.rightArrowKey.wasPressedThisFrame) || Pad(p => p.dpad.right.wasPressedThisFrame)) { Naechste(); return; }
            }
            else if (Taste(k => k.escapeKey.wasPressedThisFrame || k.pKey.wasPressedThisFrame) || Pad(p => p.startButton.wasPressedThisFrame)) { if (pause) pause = false; else Halte(); }
            else if (pause) { PauseTasten(); if (phase == Phase.Menue) return; }
            if (Taste(k => k.f2Key.wasPressedThisFrame)) regler = !regler;
            if (Taste(k => k.cKey.wasPressedThisFrame) || Pad(p => p.buttonNorth.wasPressedThisFrame)) { ego = !ego; PlayerPrefs.SetInt("falllinie-ego", ego ? 1 : 0); Zeichne(rest / Fahrwerk.DT, 0); Kamera(1, true); }
            if (Taste(k => k.gKey.wasPressedThisFrame)) { geistAn = !geistAn; PlayerPrefs.SetInt("falllinie-geist", geistAn ? 1 : 0); Sag(geistAn ? "Geist an" : "Geist aus", 1); }
            if (Taste(k => k.backspaceKey.wasPressedThisFrame || k.nKey.wasPressedThisFrame) || Pad(p => p.selectButton.wasPressedThisFrame)) Los();
            // In der Pause gedrückt, kostete es sonst nach „Weiter“ 2 s Strafe
            if (!pause && (Taste(k => k.rKey.wasPressedThisFrame) || Pad(p => p.buttonEast.wasPressedThisFrame))) resetTaste = true;
        }

        // ---------- Rechnen und Zeigen ----------
        void Rechne()
        {
            vor = nun;
            if (phase == Phase.Fahrt && start > 0) { float a = Mathf.Ceil(start); start -= Fahrwerk.DT; if (start <= 0) { Sag("LOS!", 1); klang.Glocke(880, .8f); } else if (Mathf.Ceil(start) < a) klang.Glocke(440); resetTaste = false; return; }
            var e = bot?.Denk() ?? ein; if (eingriff != null) e = eingriff(e); e.zuruecksetzen = resetTaste && phase == Phase.Fahrt; resetTaste = false; b.Schritt(e); nun = Bild();
            if (!b.imZiel) { spur.Merke(b); fahrzeit += Fahrwerk.DT; return; }
            seitZiel += Fahrwerk.DT; if (phase == Phase.Menue) { if (seitZiel > 1) Stelle(); } else if (phase == Phase.Fahrt && seitZiel > 1.8f) { if (bot != null) { if (!foto) { Stelle(); bot = new Bot(b); } } else phase = Phase.Ergebnis; }
        }
        void Zeichne(float t, float dt)
        {
            bild = Stand.Zwischen(vor, nun, t); bool sicht = ego && phase != Phase.Menue; rad.Zeige(bild, sicht, dt); Kamera(dt, false); if (wirbel) wirbel.Zeige(bild, T, dt);
            bool g = geistRad && geistAn && geist.Da && phase == Phase.Fahrt && start <= 0 && bot == null && fahrzeit < geist.Dauer; if (geistRad && geistRad.gameObject.activeSelf != g) geistRad.gameObject.SetActive(g);
            if (g) { var s = geist.Bei(fahrzeit); if ((s.ort - bild.ort).sqrMagnitude > 4 || !sicht) geistRad.Zeige(s, false, dt); else geistRad.gameObject.SetActive(false); }
            klang.Zeige(b, sicht, phase == Phase.Menue ? .25f : .8f, dt); wackel = Mathf.Max(0, wackel - dt * 2.5f); textZeit -= dt; text2Zeit -= dt; if (phase == Phase.Fahrt) hilfe -= dt;
            ruettel = Mathf.Max(0, ruettel - dt * 4); if (Gamepad.current is { } p && bot == null) p.SetMotorSpeeds(Mathf.Clamp01(ruettel + (b.boden ? b.rau * .25f * Mathf.Clamp01(b.tempo / 10) : 0)), b.boden ? .05f * Mathf.Clamp01(b.tempo / 15) : 0);
        }
        void Kamera(float dt, bool sofort)
        {
            var l = bild; float F(float k) => sofort ? 1 : 1 - Mathf.Exp(-dt * k); float v = Mathf.Abs(l.tempo); var vorn = l.haltung * Vector3.forward;
            // Blickrichtung = Fahrtrichtung: Im Whip schwingt das Rad vor der ruhigen Kamera
            float yaw = Mathf.Atan2(vorn.x, vorn.z) - l.whip, ziel = l.sturz ? kYaw : yaw; kYaw = Mathf.LerpAngle(kYaw * Mathf.Rad2Deg, ziel * Mathf.Rad2Deg, F(6)) * Mathf.Deg2Rad; kHoehe = sofort ? l.ort.y : Mathf.Lerp(kHoehe, l.ort.y, F(l.luft ? 8 : 13));
            float fx = werte.effekte; linse.Zeige(fx, Mathf.Clamp01((v - 9) / 13), ego && phase != Phase.Menue);
            if (ego && phase != Phase.Menue && rad.Auge) { kamera.transform.SetPositionAndRotation(rad.Auge.position, rad.Auge.rotation); kamera.fieldOfView = sofort ? werte.sicht : Mathf.Lerp(kamera.fieldOfView, werte.sicht + 6 * fx * Mathf.Clamp01((v - 9) / 13), F(4)); return; }
            var r = new Vector3(Mathf.Sin(kYaw), 0, Mathf.Cos(kYaw)); var fuss = new Vector3(l.ort.x, kHoehe, l.ort.z); if (l.sturz) fuss = Vector3.Lerp(fuss, l.fahrer, .5f);
            float gefaelle = T.pts[T.Index(b.s)].steigung, ab = 3.7f + v * .045f + (l.luft ? .4f : 0); var ort = fuss - r * ab + Vector3.up * (1.75f - Mathf.Clamp(gefaelle, -.4f, .1f) * ab * .6f);
            float boden = T.Hoch(ort.x, ort.z) + .7f; if (ort.y < boden) ort.y = boden;
            for (int i = 1; i < 6; i++) { var q = Vector3.Lerp(fuss + Vector3.up * 1.2f, ort, i / 6f); float h = T.Hoch(q.x, q.z) + .35f - q.y; if (h > 0) ort.y += h * 6f / i; }
            float zit = wackel * wackel * .30f * fx, zt = Time.time; var z = new Vector3(Mathf.PerlinNoise(zt * 23, 1) - .5f, Mathf.PerlinNoise(2, zt * 27) - .5f, 0) * zit;
            var blick = fuss + r * (3 + v * .16f) + Vector3.up * (1.0f + Mathf.Clamp(gefaelle, -.4f, .1f) * (3 + v * .16f) * .7f);
            kamera.transform.SetPositionAndRotation(ort + z, Quaternion.LookRotation(blick + z * .5f - ort, Quaternion.Euler(0, 0, l.luft ? 0 : l.kipp * 8 * fx) * Vector3.up)); kamera.fieldOfView = sofort ? 60 + v * .6f : Mathf.Lerp(kamera.fieldOfView, 60 + v * .6f, F(4));
        }

        // ---------- Anzeigen ----------
        static readonly Color GELB = new(1, .72f, .13f), HELL = new(.97f, .97f, .95f), MATT = new(.97f, .97f, .95f, .74f), GRUEN = new(.55f, .9f, .45f), ROT = new(1, .42f, .3f), DUNKEL = new(.05f, .07f, .07f, .62f);
        GUIStyle stil;
        void Kasten(Rect r, Color c) { if (Stil.Kleid.Flaeche(r, c)) return; GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = Color.white; }
        void Schrift(float x, float y, float w, float h, string s, int groesse, Color c, TextAnchor wo = TextAnchor.MiddleLeft, bool fett = false, bool umbruch = false)
        {
            stil ??= new GUIStyle(GUI.skin.label); stil.fontSize = groesse; stil.alignment = wo; stil.fontStyle = fett ? FontStyle.Bold : FontStyle.Normal; stil.wordWrap = umbruch; if (Stil.Kleid.Text(new Rect(x, y, w, h), s, stil, c)) return;
            void Mal(float d, Color f) { stil.normal.textColor = stil.hover.textColor = f; GUI.Label(new Rect(x + d, y + d, w, h), s, stil); }
            Mal(2, new Color(0, 0, 0, c.a * .55f)); Mal(0, c);
        }
        bool Knopf(Rect r, string s, bool an = false)
        {
            bool d = an || r.Contains(Event.current.mousePosition); Kasten(r, d ? new Color(1, .72f, .13f, .95f) : new Color(.12f, .14f, .14f, .92f)); Schrift(r.x, r.y, r.width, r.height, s, 25, d ? new Color(.08f, .08f, .1f) : Color.white, TextAnchor.MiddleCenter, true);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }
        void OnGUI()
        {
            if (foto) return; float s = Screen.height / 1080f, B = Screen.width / s; GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
            if (phase == Phase.Menue) Menue(B); else if (phase == Phase.Ergebnis) Ergebnis(B); else Fahrtanzeige(B);
            if (pause && phase == Phase.Fahrt) Pause(B); if (regler) Regeln(B);
        }
        void Fahrtanzeige(float B)
        {
            Kasten(new Rect(40, 36, 330, 150), DUNKEL); Kasten(new Rect(40, 36, 6, 150), GELB); Schrift(62, 40, 300, 60, Zeit(b.zeit), 46, HELL, fett: true);
            Schrift(62, 94, 300, 28, $"Tor {b.tor} / {T.Tore.Count}" + (b.verpasst > 0 ? $" · {b.verpasst} verpasst" : ""), 21, MATT); Schrift(62, 122, 300, 28, $"{b.punkte:0} Punkte", 21, MATT);
            float best = automatik ? 0 : Kampagne.Bestzeit(variante); Schrift(62, 150, 300, 28, best > 0 ? "Bestzeit " + Zeit(best) : "Sollzeit " + Zeit(Kampagne.Sollzeit(variante, stufe)), 21, MATT);
            Schrift(B - 470, 890, 330, 120, Mathf.RoundToInt(Mathf.Abs(b.tempo) * 3.6f).ToString(), 92, HELL, TextAnchor.LowerRight, true); Schrift(B - 130, 950, 100, 40, "km/h", 22, MATT);
            // Verlauf: Start oben, Ziel unten, dazu Tore, eigener Stand und Geist
            float x = B - 58, y0 = 60, h = 420; float Y(float w) => y0 + h * Mathf.Clamp01((w - T.Start) / (T.Ziel - T.Start)); Kasten(new Rect(x, y0, 5, h), new Color(0, 0, 0, .45f)); Kasten(new Rect(x, y0, 5, Y(b.s) - y0), GELB);
            foreach (var t in T.Tore) Kasten(new Rect(x - 5, Y(t.s) - 1, 15, 3), t.s < b.s ? GELB : MATT);
            if (geistRad && geistRad.gameObject.activeSelf && T.Lage(geistRad.transform.position.x, geistRad.transform.position.z, out float gs, out _)) Kasten(new Rect(x - 9, Y(gs) - 4, 9, 9), new Color(.5f, .85f, 1, .9f)); Kasten(new Rect(x - 7, Y(b.s) - 7, 19, 14), HELL);
            if (b.laden > 0) { Kasten(new Rect(B / 2 - 90, 1010, 180, 8), new Color(0, 0, 0, .45f)); Kasten(new Rect(B / 2 - 90, 1010, 180 * b.laden, 8), GELB); }
            if (start > 0 && !pause) Schrift(B / 2 - 300, 300, 600, 140, Mathf.CeilToInt(start).ToString(), 96, GELB, TextAnchor.MiddleCenter, true);
            if (textZeit > 0) Schrift(B / 2 - 600, 200, 1200, 60, text, 38, new Color(HELL.r, HELL.g, HELL.b, Mathf.Clamp01(textZeit * 3)), TextAnchor.MiddleCenter, true);
            if (text2Zeit > 0) { var c = gut ? GRUEN : ROT; c.a = Mathf.Clamp01(text2Zeit * 3); Schrift(B / 2 - 600, 262, 1200, 44, text2, 28, c, TextAnchor.MiddleCenter, true); }
            if (hilfe <= 0 || pause || bot != null) return; Kasten(new Rect(B / 2 - 560, 880, 960, 124), DUNKEL);
            Schrift(B / 2 - 536, 886, 930, 38, "W treten · S bremsen · A/D lenken · Leertaste halten und loslassen: Absprung", 22, HELL);
            Schrift(B / 2 - 536, 922, 930, 38, "Umschalt drücken, wo es in Wellen hinuntergeht: Pumpen · in der Luft A/D Whip, W/S Nase", 22, MATT); Schrift(B / 2 - 536, 958, 930, 38, "R zurücksetzen (+2 s) · N Neustart · C Ego-Sicht · G Geist · F2 Regler", 22, MATT);
        }
        void Sterne(float x, float y, int zahl, float g = 30) { for (int i = 0; i < 3; i++) Schrift(x + i * g * 1.15f, y, g * 1.6f, g * 1.4f, "★", (int)g, i < zahl ? GELB : new Color(1, 1, 1, .22f)); }
        void Menue(float B)
        {
            Kasten(new Rect(0, 0, B, 1080), new Color(0, 0, 0, .22f)); Schrift(90, 84, 900, 120, "Falllinie", 96, HELL, fett: true); Schrift(96, 190, 900, 40, "Drei Abfahrten durch den Bergwald", 26, MATT); float w = 480, x0 = 90;
            for (int i = 0; i < 3; i++)
            {
                var r = new Rect(x0 + i * (w + 24), 560, w, 330); bool an = i == wahl; Kasten(r, new Color(.05f, .07f, .07f, an ? .84f : .6f)); Kasten(new Rect(r.x, r.y, r.width, an ? 6 : 2), an ? GELB : MATT); var t = strecken[i];
                Schrift(r.x + 24, r.y + 18, w - 48, 48, Strecke.NAMEN[i], 34, HELL, fett: true); Schrift(r.x + 24, r.y + 62, w - 48, 32, Kampagne.ORT[i] + (t != null ? $" · {t.L:0} m, {t.Hoehenmeter:0} hm" : ""), 19, MATT); Schrift(r.x + 24, r.y + 100, w - 48, 110, Kampagne.TEXT[i], 21, HELL, TextAnchor.UpperLeft, false, true);
                float best = Kampagne.Bestzeit(i); Schrift(r.x + 24, r.y + 214, w - 48, 30, $"Sollzeit {Zeit(Kampagne.Sollzeit(i, stufe))} · Punktziel {Kampagne.PUNKTE[i]}", 20, MATT); Schrift(r.x + 24, r.y + 244, w - 48, 30, best > 0 ? $"Bestzeit {Zeit(best)} · {Kampagne.BestePunkte(i)} Punkte" : "Noch nicht gefahren", 20, MATT); Sterne(r.x + 22, r.y + 278, Kampagne.BesteSterne(i, stufe));
                // Die Regler-Tafel liegt über der dritten Karte: Solange sie offen ist, gehört der Klick ihr
                if (!regler && GUI.Button(r, GUIContent.none, GUIStyle.none)) { if (an) Los(); else Waehle(i); }
            }
            for (int i = 0; i < 3; i++) if (Knopf(new Rect(x0 + i * 160, 920, 150, 56), Kampagne.STUFEN[i], i == stufe)) Stufe(i);
            if (Knopf(new Rect(x0 + 2 * (w + 24) + w - 320, 920, 320, 56), "Abfahrt starten")) Los(); if (Knopf(new Rect(x0 + w + 24 + 100, 920, 190, 56), "Regler (F2)", regler)) regler = !regler; if (Knopf(new Rect(x0 + w + 24 + 304, 920, 150, 56), "Beenden")) Application.Quit();
            Schrift(x0, 990, 1200, 34, "Pfeiltasten wählen Strecke und Stufe, Eingabe startet", 20, MATT);
        }
        void Ergebnis(float B)
        {
            var r = new Rect(B / 2 - 380, 200, 760, 640); Kasten(r, new Color(.05f, .07f, .07f, .86f)); Kasten(new Rect(r.x, r.y, r.width, 6), GELB); int st = Kampagne.Sterne(variante, stufe, b.zeit, b.punkte); float soll = Kampagne.Sollzeit(variante, stufe);
            Schrift(r.x, r.y + 26, r.width, 60, Strecke.NAMEN[variante] + " · " + Kampagne.STUFEN[stufe], 26, MATT, TextAnchor.MiddleCenter); Schrift(r.x, r.y + 78, r.width, 90, Zeit(b.zeit), 78, HELL, TextAnchor.MiddleCenter, true);
            Schrift(r.x, r.y + 166, r.width, 36, neueBestzeit ? "Neue Bestzeit!" : "Bestzeit " + Zeit(Kampagne.Bestzeit(variante)), 24, neueBestzeit ? GELB : MATT, TextAnchor.MiddleCenter); Sterne(r.x + r.width / 2 - 104, r.y + 208, st, 60);
            float weit = b.fluege.Count > 0 ? b.fluege.Max(f => f.weite) : 0; int sauber = b.fluege.Count(f => f.note == 2);
            string[] n = { "Im Ziel", "Sollzeit " + Zeit(soll), "Punktziel " + Kampagne.PUNKTE[variante], "Tore", "Airtime", "Stürze" };
            string[] w = { "geschafft", b.zeit <= soll ? "geschafft" : "+" + Zeit(b.zeit - soll), $"{b.punkte:0}", $"{T.Tore.Count - b.verpasst} von {T.Tore.Count}" + (b.strafe > 0 ? $", Strafe {b.strafe:0} s" : ""), $"{b.flugzeit:0} s, max. {weit:0} m, {sauber}× sauber", b.stuerze.ToString() };
            bool[] ok = { true, b.zeit <= soll, b.punkte >= Kampagne.PUNKTE[variante], b.verpasst == 0, true, b.stuerze == 0 };
            for (int i = 0; i < n.Length; i++) { float y = r.y + 318 + i * 36; Schrift(r.x + 70, y, 300, 34, n[i], 22, MATT); Schrift(r.x + 330, y, r.width - 400, 34, w[i], 22, ok[i] ? HELL : ROT, TextAnchor.MiddleRight); }
            if (Knopf(new Rect(r.x + 40, r.yMax - 82, 216, 56), "Nochmal (N)")) Los(); if (Knopf(new Rect(r.x + 272, r.yMax - 82, 216, 56), "Nächste (→)")) Naechste(); if (Knopf(new Rect(r.x + 504, r.yMax - 82, 216, 56), "Menü (Esc)")) InsMenue();
        }
        void Naechste() { wahl = (variante + 1) % 3; Los(); }
        static readonly string[] PAUSE = { "Weiter", "Neustart", "Regler (F2)", "Streckenwahl", "Beenden" };
        int knopf;
        void PauseTasten()
        {
            if (Taste(k => k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) || Pad(p => p.dpad.down.wasPressedThisFrame)) knopf = (knopf + 1) % PAUSE.Length;
            if (Taste(k => k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) || Pad(p => p.dpad.up.wasPressedThisFrame)) knopf = (knopf + PAUSE.Length - 1) % PAUSE.Length;
            if (Taste(k => k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame) || Pad(p => p.buttonSouth.wasPressedThisFrame)) PauseTat(knopf);
        }
        void PauseTat(int i)
        {
            if (i == 0) pause = false;
            else if (i == 1) Los();
            else if (i == 2) { pause = false; regler = !regler; }
            else if (i == 3) InsMenue();
            else Application.Quit();
        }
        void Pause(float B)
        {
            Kasten(new Rect(0, 0, B, 1080), new Color(0, 0, 0, .55f));
            Schrift(B / 2 - 400, 300, 800, 120, "Pause", 84, HELL, TextAnchor.MiddleCenter, true);
            for (int i = 0; i < PAUSE.Length; i++) if (Knopf(new Rect(B / 2 - 170, 460 + i * 75, 340, 60), PAUSE[i], i == knopf)) PauseTat(i);
        }
        void Regeln(float B)
        {
            var f = new Rect(B - 480, 40, 440, 120 + REGLER.Length * 62); Kasten(f, new Color(.06f, .07f, .08f, .9f)); Schrift(f.x + 24, f.y + 12, 380, 40, "Regler (F2 schließt)", 24, HELL); var std = new Werte();
            for (int i = 0; i < REGLER.Length; i++)
            {
                var r = REGLER[i]; float y = f.y + 60 + i * 62, w = r.hol(werte); Schrift(f.x + 24, y, 390, 28, $"{r.name}: {(r.faktor * w).ToString(r.max * r.faktor > 40 ? "0" : "0.0").Replace('.', ',')} {r.einheit}", 21, Mathf.Approximately(w, r.hol(std)) ? MATT : HELL);
                float n = GUI.HorizontalSlider(new Rect(f.x + 24, y + 32, 390, 20), w, r.min, r.max); if (n != w) { r.setz(werte, n); PlayerPrefs.SetFloat(Merk(r), n); }
            }
            if (Knopf(new Rect(f.x + 24, f.yMax - 56, 390, 42), "Standard")) foreach (var r in REGLER) { r.setz(werte, r.hol(std)); PlayerPrefs.DeleteKey(Merk(r)); }
        }

        // ---------- Bilder und Messung ----------
        /// Stelle: Strecke, Meter (oder Teil + Meter), Kamera: 0 = Verfolger, −1 = Ego, sonst fester Abstand (rechts, hoch, vor) mit diesem Blickwinkel
        struct Blick { public string name; public int v; public float s; public Vector3 ab; public float fov; }
        static List<Blick> Blicke(Func<int, Strecke> hol)
        {
            var o = new List<Blick>(); void B(string n, int v, string teil, float m, float fov = 0, float x = 0, float y = 0, float z = 0) { var t = hol(v); o.Add(new Blick { name = n, v = v, s = (teil == null ? t.Start : t.Teile.Find(q => q.name == teil).s) + m, fov = fov, ab = new Vector3(x, y, z) }); }
            B("start", 0, null, 12); B("anlieger", 0, "Anlieger 2", 20, 50, 3.6f, 1.5f, 6); B("sprung", 0, "Lichtung", 17, 44, 6.5f, .1f, 5); B("holzsteg", 0, "Holzsteg", 12, 55, 5, 1.2f, 4); B("nah", 0, "Pumptrack", -6, 42, 2.2f, .8f, 1.4f); B("oben", 0, "Hangsprung", 6, 60, -2.5f, 4.5f, -8); B("ziel", 0, "Zielsprung", 48);
            B("ego-ebene", 0, "Pumptrack", -8, -1); B("ego-kurve", 0, "Anlieger 4", 20, -1); B("ego-sprung", 0, "Waldrand", 16, -1); B("ego-landung", 0, "Waldrand", 29, -1);
            B("kehre", 1, "Anlieger 3", 12); B("wurzeln", 1, "Wurzelteppich", 12, 48, 3.6f, 1, 3); B("steinfeld", 1, "Felsband", 10); B("ego-kehre", 1, "Anlieger 5", 12, -1);
            B("doppel", 2, "Doppeldecker", 18, 50, 8, .5f, 6); B("whip", 2, "Whip-Table", 20, 46, 5, .4f, 6); B("ego-whip", 2, "Whip-Table", 20, -1); B("kanzel", 2, "Kanzel", 19, 52, -6, -.6f, 7); B("sturz", 2, "Rhythmus drei", 44, 60, 5, 2, 4); return o;
        }
        IEnumerator Fotos(string ordner)
        {
            Directory.CreateDirectory(ordner); var nur = Arg("-nur")?.Split(','); foto = true; var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); rt.Create(); kamera.targetTexture = rt; bool hand = Application.isBatchMode; if (hand) kamera.enabled = false; Time.captureDeltaTime = Fahrwerk.DT;
            foreach (var v in Blicke(i => strecken[i] ??= new Strecke(i)).Where(v => nur == null || nur.Contains(v.name)).OrderBy(v => v.v).ThenBy(v => v.s))
            {
                if (variante != v.v) { Lade(v.v); wahl = v.v; for (int i = 0; i < 20; i++) { yield return null; if (hand) kamera.Render(); } } // neue Welt: Texturen und Bewuchs nachladen lassen
                phase = Phase.Fahrt; start = 0; ego = v.fov < 0; eingriff = null; b.Neustart(); bot = new Bot(b); int bis = 0; while (bis < 60 * 200 && b.s < v.s && !b.imZiel) { b.Schritt(bot.Denk()); bis++; }
                Stelle(); start = 0; bot = new Bot(b);
                for (int i = 0; i < bis; i++)
                {
                    if (i > bis - 80 && v.name.EndsWith("whip")) eingriff = e => { if (!b.boden) e.lenken = 1; return e; }; Rechne(); if (v.name == "sturz" && i == bis - 32) b.Stuerzen("schief");
                    if (i < bis - 200) continue; Zeichne(1, Fahrwerk.DT); Fest(v); if (i < bis - 50) continue; yield return null; if (hand) kamera.Render();
                }
                var haut = rad.GetComponentsInChildren<SkinnedMeshRenderer>(true); foreach (var r in haut) r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion; // steht das Bild, behielte die Haut sonst die letzte Bewegung und verwischte
                for (int i = 0; i < 12; i++) { Fest(v); yield return null; if (hand) kamera.Render(); } foreach (var r in haut) r.motionVectorGenerationMode = MotionVectorGenerationMode.Object; if (!hand) yield return new WaitForEndOfFrame();
                var t = new Texture2D(1920, 1080, TextureFormat.RGB24, false); var alt = RenderTexture.active; RenderTexture.active = rt; t.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); RenderTexture.active = alt; File.WriteAllBytes(Path.Combine(ordner, v.name + ".png"), t.EncodeToPNG()); Destroy(t);
                Debug.Log($"BILD {v.name} auf {Strecke.NAMEN[variante]} bei {b.s:0} m, {b.tempo * 3.6f:0} km/h, {(b.boden ? "Boden" : "Luft")}");
            }
            eingriff = null; Ende();
        }
        void Fest(Blick v)
        {
            if (v.fov <= 0) return; var vorn = bild.haltung * Vector3.forward; var q = Quaternion.Euler(0, (Mathf.Atan2(vorn.x, vorn.z) - bild.whip) * Mathf.Rad2Deg, 0); var o = bild.ort + q * v.ab; o.y = Mathf.Max(o.y, T.Hoch(o.x, o.z) + .3f);
            kamera.transform.SetPositionAndRotation(o, Quaternion.LookRotation(bild.ort + Vector3.up * .9f - o)); kamera.fieldOfView = v.fov;
        }
        IEnumerator Messen(string datei)
        {
            foto = true; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); rt.Create(); kamera.targetTexture = rt; var o = new List<string>(); var ft = new FrameTiming[1];
            for (int v = 0; v < 3; v++)
            {
                Lade(v); phase = Phase.Fahrt; start = 0; for (int i = 0; i < 90; i++) { Zeichne(1, .016f); yield return null; }
                var dt = new List<float>(); var gpu = new List<double>(); rest = 0;
                while (!b.imZiel && dt.Count < 60000 && !(Arg("-kurz") != null && b.zeit > 20))
                {
                    float d = Mathf.Min(Time.unscaledDeltaTime, .1f); rest += d; while (rest >= Fahrwerk.DT) { rest -= Fahrwerk.DT; Rechne(); } Zeichne(rest / Fahrwerk.DT, d); FrameTimingManager.CaptureFrameTimings(); yield return null;
                    dt.Add(Time.unscaledDeltaTime * 1000); if (FrameTimingManager.GetLatestTimings(1, ft) > 0 && ft[0].gpuFrameTime is > 0 and < 1000) gpu.Add(ft[0].gpuFrameTime);
                }
                float mittel = dt.Average(); dt.Sort(); o.Add(string.Format(CultureInfo.InvariantCulture, "MESSUNG {0} {1:0.0} s: {2:0.0} Bilder/s im Mittel, langsamstes 1 % {3:0.0} Bilder/s, GPU {4:0.00} ms, {5} Bilder, Stürze {6}, {7}", Strecke.NAMEN[v], b.zeit, 1000 / mittel, 1000 / dt[(int)(dt.Count * .99f)], gpu.Count > 0 ? gpu.Average() : 0, dt.Count, b.stuerze, SystemInfo.graphicsDeviceName)); Debug.Log(o[^1]);
            }
            o.Add("MESSUNG " + BodenScharf.Stand()); Debug.Log(o[^1]);
            File.WriteAllLines(datei, o); Ende();
        }
        IEnumerator Probe(string datei)
        {
            Application.runInBackground = true; InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; var k = InputSystem.AddDevice<Keyboard>(); var g = InputSystem.AddDevice<Gamepad>(); string bildname = Path.GetFullPath(datei);
            void Druck(params Key[] t) => InputSystem.QueueStateEvent(k, new UnityEngine.InputSystem.LowLevel.KeyboardState(t)); void Pad(float gas, float x) => InputSystem.QueueStateEvent(g, new UnityEngine.InputSystem.LowLevel.GamepadState { rightTrigger = gas, leftStick = new Vector2(x, 0) });
            var o = new List<string>(); void Pruef(string n, bool ok, float w) => o.Add(FormattableString.Invariant($"PROBE {(ok ? "ok" : "FEHLER")} {n}: {w:0.0}")); float Dreh(float y) => Mathf.DeltaAngle(y * 57.3f, b.yaw * 57.3f);
            yield return new WaitForSeconds(11); yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(bildname); yield return new WaitForSeconds(.6f); Pruef("Klang (Pegel in %)", klang.pegel > 1e-6f && klang.spitze <= 1, Mathf.Sqrt(klang.pegel) * 100); Pruef("Bot fährt (km/h)", b.tempo > 5, b.tempo * 3.6f);
            Los(); Pruef("Neustart steht", b.tempo < .5f, b.tempo); yield return new WaitForSeconds(3.2f); Druck(Key.W); yield return new WaitForSeconds(2); Pruef("Taste W tritt (km/h)", b.tempo > 5, b.tempo * 3.6f); float y = b.yaw; Druck(Key.W, Key.D); yield return new WaitForSeconds(.4f); Pruef("Taste D lenkt nach rechts (Grad)", Dreh(y) > 2, Dreh(y));
            Druck(Key.Space); yield return new WaitForSeconds(.4f); Druck(); yield return new WaitForSeconds(.15f); Pruef("Leertaste springt", !b.boden, b.boden ? 0 : 1); Los(); yield return new WaitForSeconds(3.2f); Druck(Key.W); yield return new WaitForSeconds(2); float v = b.tempo; Druck(Key.S); yield return new WaitForSeconds(.5f); Pruef("Taste S bremst (km/h)", b.tempo < v - 2, b.tempo * 3.6f);
            Druck(Key.R); yield return new WaitForSeconds(.2f); Druck(); Pruef("Taste R setzt zurück (Abstand zur Mitte m)", Mathf.Abs(b.quer) < 1, b.quer); Druck(Key.F2); yield return null; yield return null; Pruef("F2 öffnet Regler", regler, regler ? 1 : 0); Druck(); yield return new WaitForSeconds(.3f); ScreenCapture.CaptureScreenshot(bildname.Replace(".png", "-regler.png")); yield return new WaitForSeconds(.3f); regler = false;
            Los(); yield return new WaitForSeconds(3.2f); Pad(1, 0); yield return new WaitForSeconds(2); Pruef("Gamepad tritt (km/h)", b.tempo > 5, b.tempo * 3.6f); y = b.yaw; Pad(1, -1); yield return new WaitForSeconds(.4f); Pruef("Gamepad lenkt nach links (Grad)", Dreh(y) < -2, Dreh(y)); Pad(0, 0);
            InsMenue(); yield return new WaitForSeconds(2); ScreenCapture.CaptureScreenshot(bildname.Replace(".png", "-menue.png")); yield return new WaitForSeconds(.3f); phase = Phase.Ergebnis; yield return new WaitForSeconds(.5f); ScreenCapture.CaptureScreenshot(bildname.Replace(".png", "-ergebnis.png")); yield return new WaitForSeconds(.5f);
            foreach (var z in o) Debug.Log(z); File.WriteAllLines(Path.ChangeExtension(datei, ".txt"), o); Ende();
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
