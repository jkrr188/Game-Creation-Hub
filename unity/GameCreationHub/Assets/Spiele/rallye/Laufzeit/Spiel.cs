using System;
using System.IO;
using Basis.Hub;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Rallye
{
    /// Ablauf einer Wertungsprüfung: Menü → Countdown → Fahrt → Ergebnis. Eingabe → feste 1/60-s-Physik → Bild dazwischen gerechnet.
    /// Jede Prüfung ist eine eigene Szene (Feld variante), das Menü wechselt zwischen ihnen. Startargumente stehen in SpielProbe.cs
    public partial class Spiel : MonoBehaviour
    {
        enum Phase { Menue, Countdown, Fahrt, Ergebnis }
        public int variante; public Camera kamera; public Wagen wagen, geistWagen; public Wagenklang klang; public string[] szenen = new string[0];
        [NonSerialized] public WagenWerte werte = new(); // nicht in die Szene speichern, sonst gälten geänderte Vorgaben erst nach dem nächsten Szenenbau

        Strecke T; Fahrwerk f; Bot bot; Ansagen ansagen; Beifahrer beifahrer; Sicht sicht; Tempoplan plan; Phase phase; Stand vor = Stand.Neu(), nun = Stand.Neu(), bild = Stand.Neu();
        float rest, start, textZeit, textZeit2, hilfe = 10, uhr, menueUhr, ruettel, imZielSeit; bool pause, regler, foto, resetTaste, wertbar, fortgesetzt; string text = "", text2 = ""; Color textFarbe = Color.white; Steuer ein; Func<Steuer, Steuer> eingriff;
        Geist best, jetzt = new(); float bestzeit = -1; float[] bestZwischen = new float[2]; int stufe = 1, wahl; (int punkte, int sterne, bool zeitziel) ergebnis; bool rekord; float altBest;
        Kurve zeigt, danach; bool sprungNah; float sprungZeit;
        static bool sofortStart; // nach dem Szenenwechsel gleich losfahren

        static string Arg(string n) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, n); return i >= 0 ? i + 1 < a.Length ? a[i + 1] : "" : null; }
        static bool Pruefend => HubPruefung.Aktiv || Arg("-fotos") != null || Arg("-messen") != null || Arg("-probe") != null;
        /// Kennungen der drei Szenen für den Hub, wie in spiel.json „szenen“
        public static readonly string[] PRUEFUNGEN = { "kozji", "kehrenwand", "bijeli" };
        string Merk(string was) => "pass17-" + variante + "-" + was;
        /// Neues Fahrverhalten = neue Bestenliste: Alte Bestzeiten und Geister bleiben gespeichert, zählen aber nicht mehr. Bei der nächsten Änderung am Fahrwerk hochzählen
        const string FAHRGEFUEHL = "f2-";
        string GeistPfad => Path.Combine(Application.persistentDataPath, "rallye-geist-" + FAHRGEFUEHL + variante + ".bin");
        void Sag(string s, float t = 1.8f, Color? c = null) { text = s; textZeit = t; textFarbe = c ?? HELL; }

        void Awake()
        {
            if (Arg("-strecke") is { Length: > 0 } st && int.TryParse(st, out int soll) && soll != variante && soll >= 0 && soll < szenen.Length && !gewechselt) { gewechselt = true; Wechsle(soll, false); return; }
            if (Array.IndexOf(PRUEFUNGEN, HubPruefung.Szene) is >= 0 and var zeig && zeig != variante && !gewechselt) { gewechselt = true; Wechsle(zeig, false); return; }
            if (HubWeiter.Sieh(out Verlauf w) && w.variante != variante && w.variante >= 0 && w.variante < szenen.Length && !gewechselt) { gewechselt = true; Wechsle(w.variante, false); return; }
            T = new Strecke(variante); bool pruefung = HubPruefung.Aktiv, probe = Arg("-fotos") != null || Arg("-messen") != null || Arg("-probe") != null, vorfuehren = Arg("-vorfuehren") != null; wahl = variante;
            stufe = Mathf.Clamp(PlayerPrefs.GetInt("pass17-stufe", 1), 0, 2); if (!probe && !pruefung) foreach (var r in REGLER) if (PlayerPrefs.HasKey("pass17-r-" + r.key)) r.setz(werte, PlayerPrefs.GetFloat("pass17-r-" + r.key));
            VomHub(true); HubWerte.Geaendert += HubNeu; f = new Fahrwerk(T, werte); ansagen = new Ansagen(T); beifahrer = new Beifahrer(gameObject, T); Kurvenzeichen.Vorab(T.Kurven); sicht = new Sicht(transform, T, wagen ? wagen.transform : null); plan = new Tempoplan(T, f.Mu, werte.spitze, .8f, .6f);
            if (!probe && !pruefung) { bestzeit = PlayerPrefs.GetFloat(Merk(FAHRGEFUEHL + "best"), -1); for (int i = 0; i < 2; i++) bestZwischen[i] = PlayerPrefs.GetFloat(Merk(FAHRGEFUEHL + "sektor" + i), -1); sicht.blick = (Blick)Mathf.Clamp(PlayerPrefs.GetInt("pass17-kamera", 0), 0, 3); }
            best = probe || pruefung ? new Geist() : Geist.Lade(GeistPfad, T.L);
            f.Kontakt += k => { klang.Kontakt(); klang.Aufprall(k); sicht.Stoss(k * .7f); ruettel = 1; if (k > 7) beifahrer.Sag("Vorsicht", .5f); Sag($"Kontakt · Schaden {f.schaden:0} %", 1.1f, ORANGE); };
            f.Landung += k => { klang.Aufprall(k * .6f); sicht.Stoss(k); ruettel = Mathf.Max(ruettel, Mathf.Clamp01(k / 7)); if (f.weiteFlug > 12) Sag($"{f.weiteFlug:0} m geflogen", 1.2f); };
            f.Sektor += (n, t) => { float alt = bestZwischen[n - 1]; text2 = alt > 0 ? Wertung.Abstand(t - alt) + " s" : ""; textZeit2 = 3; Sag($"Sektor {n} · {Wertung.Uhr(t)}", 3, alt > 0 ? t <= alt ? GRUEN : ORANGE : HELL); };
            f.Zurueck += w => { Sag(w + " · +3 s", 1.8f, ORANGE); beifahrer.Still(); ansagen.Neustart(f.s); f.Schreibe(ref nun); Uebernimm(ref vor, nun); sicht.Zeige(nun, f.v, 0, kamera, 0, true); };
            f.Ziel += ImZiel; if (geistWagen) geistWagen.gameObject.SetActive(false); klang.belag = variante; if (probe || pruefung) AudioListener.volume = 0;
            if (probe || pruefung || vorfuehren) { bot = new Bot(f); Los(probe || pruefung ? 0 : 3); } else if (sofortStart) { sofortStart = false; Los(3); } else if (HubWeiter.Hole(out Verlauf da) && da.variante == variante) Fortsetzen(da); else Menue();
            if (!Pruefend) HubWeiter.Sichern = () => bot == null && phase is Phase.Countdown or Phase.Fahrt ? new Verlauf { variante = variante, s = f.s, zeit = f.zeit, strafe = f.strafe, schaden = f.schaden, kontakte = f.kontakte, resets = f.resets, zwischen = f.zwischen.ToArray() } : null;
        }
        static bool gewechselt;
        /// Fahrt nach dem Neuladen (F8): an derselben Stelle aus dem Stand weiter. Zählt nicht als Bestzeit
        [Serializable] class Verlauf { public int variante, kontakte, resets; public float s, zeit, strafe, schaden; public float[] zwischen; }
        void Fortsetzen(Verlauf a)
        {
            Los(3); wertbar = false; fortgesetzt = true; f.Setze(Mathf.Clamp(a.s, T.Start, T.Ziel - 5), 0); f.zeit = a.zeit; f.strafe = a.strafe; f.schaden = a.schaden; f.kontakte = a.kontakte; f.resets = a.resets; if (a.zwischen != null) f.zwischen.AddRange(a.zwischen);
            ansagen.Neustart(f.s); zeigt = ansagen.Aktuell(f.s); danach = zeigt != null ? ansagen.Danach(zeigt) : null; f.Schreibe(ref nun); Uebernimm(ref vor, nun); sicht.Zeige(nun, f.v, 0, kamera, 0, true);
        }
        void OnDestroy() { HubWerte.Geaendert -= HubNeu; }
        void OnDisable() => Gamepad.current?.SetMotorSpeeds(0, 0);
        void Start() { if (T != null) Probelauf(); }
        /// Fenster gewechselt: anhalten, sonst fährt der Wagen allein weiter
        void OnApplicationFocus(bool da)
        {
            if (!da && !pause && bot == null && phase is Phase.Countdown or Phase.Fahrt && !Pruefend) Halte();
        }
        void Halte() { pause = true; knopf = 0; }

        void Menue() { phase = Phase.Menue; pause = false; Gamepad.current?.SetMotorSpeeds(0, 0); menueUhr = 0; f.Neustart(); f.Schreibe(ref nun); Uebernimm(ref vor, nun); beifahrer.Still(); bot = null; if (geistWagen) geistWagen.gameObject.SetActive(false); }
        void Los(float countdown)
        {
            f.B = werte; f.Neustart(); f.Schreibe(ref nun); Uebernimm(ref vor, nun); phase = Phase.Countdown; start = countdown; pause = resetTaste = false; rest = 0; textZeit = textZeit2 = 0; hilfe = 10; imZielSeit = 0; wertbar = werte.Wertung; fortgesetzt = false; jetzt.Leer(); beifahrer.Still(); ansagen.Neustart(f.s); zeigt = T.Kurven[0]; danach = ansagen.Danach(zeigt); sicht.Zeige(nun, default, 0, kamera, 0, true);
            if (countdown <= 0) phase = Phase.Fahrt;
        }
        void ImZiel()
        {
            float zeit = f.Gesamtzeit; phase = Phase.Ergebnis; imZielSeit = 0; ergebnis = Wertung.Werte(T, stufe, zeit, f.kontakte); altBest = bestzeit; rekord = false; beifahrer.Sag("Ziel"); if (bot != null) return;
            if (wertbar && (bestzeit < 0 || zeit < bestzeit)) { rekord = bestzeit > 0; bestzeit = zeit; PlayerPrefs.SetFloat(Merk(FAHRGEFUEHL + "best"), zeit); for (int i = 0; i < 2 && i < f.zwischen.Count; i++) PlayerPrefs.SetFloat(Merk(FAHRGEFUEHL + "sektor" + i), bestZwischen[i] = f.zwischen[i]); best = jetzt.Kopie(); best.Sichere(GeistPfad, zeit); }
            if (ergebnis.sterne > PlayerPrefs.GetInt(Merk("sterne"), 0)) PlayerPrefs.SetInt(Merk("sterne"), ergebnis.sterne); PlayerPrefs.Save();
        }
        /// Andere Prüfung = andere Szene
        void Wechsle(int n, bool gleichLos)
        {
            if (n == variante && T != null) { if (gleichLos) Los(3); return; } if (n < 0 || n >= szenen.Length) return; sofortStart = gleichLos;
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(szenen[n], new LoadSceneParameters(LoadSceneMode.Single));
#else
            SceneManager.LoadScene(szenen[n]);
#endif
        }

        // ---------- Regler ----------
        struct Regler { public string name, key, einheit; public float min, max, faktor; public bool schalter; public Func<WagenWerte, float> hol; public Action<WagenWerte, float> setz; }
        static readonly Regler[] REGLER =
        {
            new() { name = "Tempo", key = "fahrt.spitze", einheit = "km/h", min = 15, max = 50, faktor = 3.6f, hol = w => w.spitze, setz = (w, v) => w.spitze = v },
            new() { name = "Reifenhaftung", key = "fahrt.haftung", einheit = "", min = 2, max = 9, faktor = 1, hol = w => w.haftung, setz = (w, v) => w.haftung = v },
            new() { name = "Stabilisierung", key = "fahrt.stabil", einheit = "%", min = 0, max = 1, faktor = 100, hol = w => w.stabil, setz = (w, v) => w.stabil = v },
            new() { name = "Lenkgefühl", key = "fahrt.lenkung", einheit = "%", min = .6f, max = 1.6f, faktor = 100, hol = w => w.lenkung, setz = (w, v) => w.lenkung = v },
            new() { name = "Kopfbewegung", key = "cockpit.kopf", einheit = "%", min = 0, max = 1.5f, faktor = 100, hol = w => w.kopf, setz = (w, v) => w.kopf = v },
            new() { name = "Sichtfeld", key = "cockpit.sicht", einheit = "°", min = 50, max = 80, faktor = 1, hol = w => w.sicht, setz = (w, v) => w.sicht = v },
            new() { name = "Stimme", key = "cockpit.stimme", einheit = "", min = 0, max = 1, faktor = 1, schalter = true, hol = w => w.stimme, setz = (w, v) => w.stimme = v },
        };
        readonly float[] hub = new float[REGLER.Length];
        void HubNeu() => VomHub(false);
        /// Regler aus dem Hub (werte.json, in Anzeige-Einheiten). Ein im Hub geänderter Wert schlägt den F2-Regler, sonst gilt F2
        void VomHub(bool erstes)
        {
            var std = new WagenWerte(); for (int i = 0; i < REGLER.Length; i++) { var r = REGLER[i]; float w = HubWerte.Zahl(r.key, r.hol(std) * r.faktor) / r.faktor; bool neu = erstes ? Mathf.Abs(w - r.hol(std)) > 1e-3f * r.max : w != hub[i]; hub[i] = w; if (!neu) continue; r.setz(werte, w); PlayerPrefs.DeleteKey("pass17-r-" + r.key); }
            if (!werte.Wertung) wertbar = false;
        }

        // ---------- Eingabe und Schritt ----------
        static float Achse(float v) { float x = Mathf.Clamp01((Mathf.Abs(v) - .12f) / .88f); return Mathf.Sign(v) * x * (.55f + .45f * x); }
        Steuer Eingabe()
        {
            var e = new Steuer(); if (Keyboard.current is { } k)
            {
                if (k.wKey.isPressed || k.upArrowKey.isPressed) e.gas += 1; if (k.sKey.isPressed || k.downArrowKey.isPressed) e.gas -= 1; if (k.dKey.isPressed || k.rightArrowKey.isPressed) e.lenken += 1; if (k.aKey.isPressed || k.leftArrowKey.isPressed) e.lenken -= 1;
                e.handbremse = k.spaceKey.isPressed; e.taste = true;
            }
            if (Gamepad.current is { } p)
            {
                float rt = p.rightTrigger.ReadValue(), lt = p.leftTrigger.ReadValue(), q = Achse(p.leftStick.ReadUnprocessedValue().x); if (rt > .04f || lt > .04f) { e.gas = lt > .04f ? -lt : rt; e.taste = false; } if (q != 0) { e.lenken = q; e.taste = false; } e.handbremse |= p.buttonSouth.isPressed;
            }
            return e;
        }
        static bool Taste(Func<Keyboard, bool> g) => Keyboard.current is { } k && g(k);
        static bool Pad(Func<Gamepad, bool> g) => Gamepad.current is { } p && g(p);

        void Update()
        {
            if (foto || T == null) return; float dt = Mathf.Min(Time.deltaTime, .1f); uhr += dt;
            if (Taste(x => x.f2Key.wasPressedThisFrame)) regler = !regler; if (Taste(x => x.cKey.wasPressedThisFrame) || Pad(x => x.buttonNorth.wasPressedThisFrame)) { sicht.blick = (Blick)(((int)sicht.blick + 1) % 4); PlayerPrefs.SetInt("pass17-kamera", (int)sicht.blick); sicht.Zeige(bild, f.v, 0, kamera, 0, true); Sag("Kamera: " + Sicht.NAMEN[(int)sicht.blick], .9f); }
            if (bot != null && !HubPruefung.Aktiv && Arg("-vorfuehren") != null && Taste(x => x.anyKey.wasPressedThisFrame)) { Menue(); return; }
            if (phase == Phase.Menue) MenueTasten(dt); else if (phase == Phase.Ergebnis) ErgebnisTasten(); else
            {
                if (Taste(x => x.escapeKey.wasPressedThisFrame || x.pKey.wasPressedThisFrame) || Pad(x => x.startButton.wasPressedThisFrame)) { if (pause) pause = false; else Halte(); }
                else if (pause) PauseTasten();
                // Zurücksetzen nur in der Fahrt: In Pause oder Countdown gedrückt, kostete es sonst danach 3 s Strafe
                else if (phase == Phase.Fahrt && (Taste(x => x.rKey.wasPressedThisFrame) || Pad(x => x.buttonEast.wasPressedThisFrame))) resetTaste = true;
                if (Taste(x => x.nKey.wasPressedThisFrame) || Pad(x => x.selectButton.wasPressedThisFrame)) Los(3);
            }
            Cursor.visible = pause || regler || phase == Phase.Menue || phase == Phase.Ergebnis; beifahrer.laut = werte.stimme > .5f ? 1 : 0; beifahrer.Schritt(pause); klang.laut = pause ? 0 : phase == Phase.Menue ? .35f : phase == Phase.Ergebnis ? .5f : beifahrer.Spricht ? .62f : .8f; // unter der Ansage wird der Motor etwas leiser
            if (pause) { Gamepad.current?.SetMotorSpeeds(0, 0); return; } if (phase == Phase.Menue) { MenueBild(dt); return; }
            ein = bot != null ? ein : Eingabe(); rest += dt; while (rest >= Fahrwerk.DT) { rest -= Fahrwerk.DT; Rechne(); } Zeichne(rest / Fahrwerk.DT, dt);
        }

        static void Uebernimm(ref Stand ziel, in Stand von) { var (a, b, c) = (ziel.federweg, ziel.raddreh, ziel.schlupf); ziel = von; for (int i = 0; i < 4; i++) { a[i] = von.federweg[i]; b[i] = von.raddreh[i]; c[i] = von.schlupf[i]; } ziel.federweg = a; ziel.raddreh = b; ziel.schlupf = c; }
        void Rechne()
        {
            if (phase == Phase.Countdown)
            {
                start -= Fahrwerk.DT; f.gas = Mathf.MoveTowards(f.gas, Mathf.Max(0, ein.gas), .08f); f.drehzahl += (Fahrwerk.LEERLAUF + f.gas * 4300 - f.drehzahl) * .08f; f.ladedruck += (f.gas * .5f - f.ladedruck) * .05f; f.Schreibe(ref nun); Uebernimm(ref vor, nun); if (start > 0) return; phase = Phase.Fahrt; Sag("LOS!", 1, GRUEN); beifahrer.Sag("Los", .5f); return;
            }
            Uebernimm(ref vor, nun); if (bot != null) ein = bot.Denk(); if (phase == Phase.Ergebnis) { ein = new Steuer { gas = f.Tempo > 1 ? -1 : 0, lenken = Mathf.Clamp(-f.quer * .15f, -1, 1) }; } if (eingriff != null) ein = eingriff(ein);
            ein.zuruecksetzen |= resetTaste && phase == Phase.Fahrt; resetTaste = false; f.Schritt(ein); f.Schreibe(ref nun); if (phase != Phase.Fahrt) return;
            jetzt.Merke(f.Gesamtzeit, f.s, nun); ansagen.Schritt(f.s, f.Tempo, Fahrwerk.DT); foreach (var k in ansagen.Neu) beifahrer.Sag(Ansagen.Text(k)); if (ansagen.NeuSprung != null) { beifahrer.Sag(Ansagen.SPRUNG, 1.2f); sprungNah = true; sprungZeit = 3; }
            zeigt = ansagen.Aktuell(f.s); danach = zeigt != null ? ansagen.Danach(zeigt) : null;
        }
        void Zeichne(float t, float dt)
        {
            Mische(t); if (wagen) wagen.Zeige(bild, sicht.Innen, dt); sicht.kopf = werte.kopf; sicht.winkel = werte.sicht; sicht.Zeige(bild, f.v, f.Gier, kamera, dt, false); GeistZeigen(dt); Toene(); textZeit -= dt; textZeit2 -= dt; sprungZeit -= dt; if (sprungZeit < 0) sprungNah = false; if (phase == Phase.Ergebnis) imZielSeit += dt; if (f.Tempo > 3) hilfe -= dt;
            ruettel = Mathf.Max(0, ruettel - dt * 4); if (Gamepad.current is { } p && bot == null) { if (phase == Phase.Ergebnis && f.Tempo < 1) { p.SetMotorSpeeds(0, 0); return; } float rutsch = Mathf.Max(bild.schlupf[2], bild.schlupf[3]); p.SetMotorSpeeds(Mathf.Clamp01(ruettel + rutsch * .3f), f.luft ? 0 : Mathf.Clamp01(.05f + rutsch * .4f + (variante == 0 ? .12f : .03f) * Mathf.Clamp01(f.Tempo / 30))); }
        }
        void Mische(float t)
        {
            var (a, b, c) = (bild.federweg, bild.raddreh, bild.schlupf); bild = nun; bild.federweg = a; bild.raddreh = b; bild.schlupf = c; bild.ort = Vector3.Lerp(vor.ort, nun.ort, t); bild.haltung = Quaternion.Slerp(vor.haltung, nun.haltung, t); bild.tempo = Mathf.Lerp(vor.tempo, nun.tempo, t); bild.lenk = Mathf.Lerp(vor.lenk, nun.lenk, t); bild.drehzahl = Mathf.Lerp(vor.drehzahl, nun.drehzahl, t);
            for (int i = 0; i < 4; i++) { a[i] = Mathf.Lerp(vor.federweg[i], nun.federweg[i], t); b[i] = Mathf.LerpAngle(vor.raddreh[i], nun.raddreh[i], t); c[i] = nun.schlupf[i]; }
        }
        void Toene()
        {
            klang.drehzahl = f.drehzahl; klang.gas = f.gas; klang.tempo = f.Tempo; klang.lader = f.ladedruck; klang.schlupf = Mathf.Max(Mathf.Max(f.schlupf[0], f.schlupf[1]), Mathf.Max(f.schlupf[2], f.schlupf[3])); klang.boden = !f.luft; klang.schaltet = f.schaltet > 0; klang.innen = sicht.blick == Blick.Cockpit ? 1 : sicht.blick == Blick.Haube ? .4f : 0;
        }
        void GeistZeigen(float dt)
        {
            if (!geistWagen) return; Stand g = default; bool da = phase == Phase.Fahrt && best.Da && best.Bei(f.Gesamtzeit, out g);
            da = da && (g.ort - bild.ort).sqrMagnitude > 49 && (g.ort - kamera.transform.position).sqrMagnitude > 20; // zu nah würde er nur die Sicht nehmen
            if (da) { if (!geistWagen.gameObject.activeSelf) geistWagen.gameObject.SetActive(true); geistWagen.Zeige(g, false, dt); }
            if (!da && geistWagen.gameObject.activeSelf) geistWagen.gameObject.SetActive(false);
        }
        /// Vorsprung gegen die Bestzeit an dieser Stelle (Sekunden, + = langsamer)
        float? GegenGeist() { if (!best.Da || phase != Phase.Fahrt || f.s < T.Start + 25) return null; float t = best.ZeitBei(f.s); return t < 0 ? null : f.Gesamtzeit - t; }
    }
}
