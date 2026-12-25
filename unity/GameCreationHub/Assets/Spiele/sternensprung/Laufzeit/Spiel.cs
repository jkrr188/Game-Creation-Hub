using System;
using System.IO;
using Basis.Hub;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.HighDefinition;

namespace Sternensprung
{
    /// Ablauf: Menü → Lauf → Ergebnis. Eingabe → feste 1/60-s-Schritte (Lauf) → Bild dazwischen gerechnet.
    /// Alle Level liegen in einer Szene, sichtbar ist immer nur das gewählte. Anzeige in SpielAnzeige.cs, Prüfläufe in SpielProbe.cs
    public partial class Spiel : MonoBehaviour
    {
        enum Phase { Menue, Lauf, Ergebnis }

        public Camera kamera;
        public LevelWelt[] welten = new LevelWelt[0];
        public PipBild pip, geistPip;
        public DecalProjector fleck;
        public Sternklang klang;
        public Effekte effekte;

        readonly HeldWerte werte = new();
        Level[] level;
        Lauf lauf;
        readonly Sicht sicht = new();
        Phase phase;
        int nr;
        bool pause, regler, bild, wertbar, zurueckTaste;
        float rest, uhr, zeitlupe = 1, zeitlupeRest, ruettel, stoppRest, schrittWeg, ruhe, blende, ergebnisZeit, hinweis = 9, naechsteRakete;
        Vector3 vorPos; float vorGier, vorHub, neigung, altGier;
        HeldStand stand;
        Eingabe ein;
        Geist geist, spur = new();
        float bestzeit = -1, altBest = -1; int raketen; bool rekord;
        System.Collections.Generic.List<Eingabe> vorspiel; int vorspielBei;

        static string Arg(string n) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, n); return i >= 0 ? i + 1 < a.Length ? a[i + 1] : "" : null; }
        static bool Pruefung => HubPruefung.Aktiv || Arg("-fotos") != null || Arg("-messen") != null || Arg("-probe") != null;
        string Merk(int i, string was) => $"stern-{level[i].id}-{was}";
        string GeistPfad => Path.Combine(Application.persistentDataPath, $"sternensprung-geist-{level[nr].id}.json");

        void Awake()
        {
            level = Array.ConvertAll(welten, w => w.Lies());
            if (!Pruefung) foreach (var r in REGLER) if (PlayerPrefs.HasKey("stern-r-" + r.key)) r.setz(werte, PlayerPrefs.GetFloat("stern-r-" + r.key));
            VomHub(true);
            HubWerte.Geaendert += HubNeu;
            int start = Arg("-level") is { Length: > 0 } s ? Array.FindIndex(level, l => l.id == s) : -1;
            if (start < 0) start = Pruefung ? Mathf.Min(1, level.Length - 1) : Mathf.Clamp(PlayerPrefs.GetInt("stern-level", 0), 0, level.Length - 1);
            stand.flip = -1;
            Waehle(start);
            if (HubPruefung.Aktiv) Vorspielen();
            else if (HubWeiter.Hole(out Verlauf da) && Array.FindIndex(level, l => l.id == da.level) is >= 0 and var bei) Fortsetzen(bei, da);
            if (!Pruefung) HubWeiter.Sichern = Verlaufen;
        }
        /// Lauf nach dem Neuladen (F8): am letzten Halt weiter, mit allem Gesammelten. Zählt nicht als Bestzeit
        [Serializable] class Verlauf { public string level; public Vector3 halt; public float gier, zeit; public int checkpoint, stuerze; public int[] geholt; }
        Vector3 halt;
        object Verlaufen()
        {
            if (phase != Phase.Lauf || lauf.fertig || vorspiel != null) return null;
            var geholt = new System.Collections.Generic.List<int>();
            for (int i = 0; i < lauf.funde.Count; i++) if (lauf.funde[i].weg) geholt.Add(i);
            return new Verlauf { level = level[nr].id, halt = halt, gier = lauf.held.gier, zeit = lauf.zeit, checkpoint = lauf.checkpoint, stuerze = lauf.stuerze, geholt = geholt.ToArray() };
        }
        void Fortsetzen(int i, Verlauf a)
        {
            Waehle(i); Los(); wertbar = false;
            // Fahrende Plattformen dorthin bringen, wo sie waren, sonst steht Pip in der Luft
            for (float t = 0; t < Mathf.Min(a.zeit, 600); t += Held.DT) lauf.welt.Schritt(Held.DT, werte.plattformTempo);
            foreach (int k in a.geholt ?? new int[0])
            {
                if (k >= lauf.funde.Count) continue;
                var f = lauf.funde[k]; f.weg = true; f.t = 9;
                if (f.stern) lauf.sterne++; else lauf.muenzen++;
            }
            lauf.zeit = a.zeit; lauf.stuerze = a.stuerze; lauf.checkpoint = Mathf.Min(a.checkpoint, lauf.checkpoints.Count - 1); lauf.schutz = 1.5f;
            lauf.held.Setze(a.halt + Vector3.up * .1f, a.gier); halt = a.halt; vorPos = lauf.held.pos; vorGier = altGier = a.gier; sicht.Springe(a.gier);
        }
        void Start() => Probelauf();
        void OnDestroy() => HubWerte.Geaendert -= HubNeu;
        void OnDisable() { Gamepad.current?.SetMotorSpeeds(0, 0); Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }

        /// Fenster gewechselt: anhalten, sonst läuft die Uhr weiter und Pip steht in der Gefahr
        void OnApplicationFocus(bool da)
        {
            if (!da && !pause && phase == Phase.Lauf && !lauf.fertig && vorspiel == null && !Pruefung) { pause = true; auswahl = 0; }
        }

        // ---------- Level und Ablauf ----------
        /// Level zeigen und ins Menü gehen
        void Waehle(int i)
        {
            bool neu = nr != i || lauf == null;
            LaubZurueck();
            nr = i;
            for (int k = 0; k < welten.Length; k++) if (welten[k].gameObject.activeSelf != (k == i)) welten[k].gameObject.SetActive(k == i);
            if (neu && Stil.Schalter.Aktuell != Stil.Schalter.REALISTISCH) Stil.Schalter.Melde(welten[i].gameObject);
            if (!Pruefung) PlayerPrefs.SetInt("stern-level", i);
            Neu(); phase = Phase.Menue; menueUhr = 0;
        }
        void Neu()
        {
            lauf = new Lauf(level[nr], werte);
            lauf.Ereignis += Ereignis;
            bestzeit = Pruefung ? -1 : PlayerPrefs.GetFloat(Merk(nr, "best"), -1);
            geist = Pruefung ? null : LadeGeist();
            spur = new Geist();
            halt = vorPos = lauf.held.pos; vorGier = altGier = lauf.held.gier; vorHub = 0;
            sicht.Springe(level[nr].startGier * Mathf.Deg2Rad);
            pause = false; rest = 0; zeitlupe = 1; zeitlupeRest = stoppRest = ruettel = 0; ergebnisZeit = 0; textZeit = 0; hinweis = 9; vorspiel = null; raketen = 0;
            wertbar = werte.Wertung();
        }
        /// Bild, in dem eine Menütaste gedrückt wurde: dieselbe Leertaste soll nicht gleich springen
        int menueBild = -1;
        void Los() { menueBild = Time.frameCount; Neu(); phase = Phase.Lauf; klang.Spiele("klick"); Sag($"Hol alle {lauf.sterneGesamt} Sterne, dann ab ins Portal!", 2.6f); }
        /// Der Bot spielt (Hub-Prüfung, Fotos, Messung)
        void Vorspielen()
        {
            Neu(); phase = Phase.Lauf; hinweis = 0;
            vorspiel = Bot.Rechne(level[nr], new HeldWerte()).eingaben; vorspielBei = 0;
        }
        Geist LadeGeist()
        {
            try { return File.Exists(GeistPfad) ? JsonUtility.FromJson<Geist>(File.ReadAllText(GeistPfad)) : null; }
            catch (Exception e) { Debug.LogWarning("Geist nicht lesbar: " + e.Message); return null; }
        }
        void ImZiel()
        {
            phase = Phase.Ergebnis; ergebnisZeit = 0; altBest = bestzeit; rekord = false;
            zeitlupe = .35f; zeitlupeRest = .5f; raketen = 7; naechsteRakete = .3f;
            if (vorspiel != null || Pruefung) return;
            if (wertbar && (bestzeit < 0 || lauf.zeit < bestzeit))
            {
                rekord = bestzeit > 0; bestzeit = lauf.zeit; spur.zeit = bestzeit;
                PlayerPrefs.SetFloat(Merk(nr, "best"), bestzeit);
                try { File.WriteAllText(GeistPfad, JsonUtility.ToJson(spur)); } catch (IOException e) { Debug.LogWarning("Geist nicht gespeichert: " + e.Message); }
            }
            PlayerPrefs.SetInt(Merk(nr, "sterne"), Mathf.Max(lauf.sterne, PlayerPrefs.GetInt(Merk(nr, "sterne"), 0)));
            PlayerPrefs.Save();
        }

        void Ereignis(string was, Vector3 ort, float wert)
        {
            if (phase == Phase.Menue) return;
            klang.Spiele(was, wert);
            effekte.Spiele(was, ort, wert);
            switch (was)
            {
                case "stern": stoppRest = .06f; sternSprung = 1; break;
                case "alleSterne": Gross("Alle Sterne!"); break;
                case "checkpoint": Gross($"Checkpoint {wert:0}/{lauf.checkpoints.Count}"); break;
                case "stampf": ruettel = 1; stoppRest = .04f; break;
                case "landen": if (wert > 18) ruettel = Mathf.Max(ruettel, .3f); break;
                case "stachel": ruettel = .8f; Sag("Autsch!", .9f); break;
                case "absturz": Sag("Plumps!", .9f); break;
                case "zurueck": sicht.Springe(lauf.held.gier); vorPos = lauf.held.pos; vorGier = altGier = lauf.held.gier; break;
                case "ziel": ImZiel(); break;
            }
        }

        // ---------- Regler (Schlüssel und Grenzen wie huepfSetup im Browser) ----------
        struct Regler { public string name, key, einheit; public float min, max, faktor; public bool schalter; public Func<HeldWerte, float> hol; public Action<HeldWerte, float> setz; }
        static float Zahl(bool b) => b ? 1 : 0;
        static readonly Regler[] REGLER =
        {
            new() { name = "Sprunghöhe", key = "player.jumpHeight", einheit = "m", min = 1, max = 6, faktor = 1, hol = w => w.sprung, setz = (w, v) => w.sprung = v },
            new() { name = "Doppelsprung", key = "player.doubleJump", einheit = "", min = 0, max = 1, faktor = 1, schalter = true, hol = w => Zahl(w.doppel), setz = (w, v) => w.doppel = v > .5f },
            new() { name = "Schwerkraft", key = "player.gravity", einheit = "m/s²", min = 10, max = 70, faktor = 1, hol = w => w.schwerkraft, setz = (w, v) => w.schwerkraft = v },
            new() { name = "Kanten-Gnade", key = "player.coyote", einheit = "ms", min = 0, max = .3f, faktor = 1000, hol = w => w.gnade, setz = (w, v) => w.gnade = v },
            new() { name = "Tempo", key = "player.speed", einheit = "km/h", min = 3, max = 16, faktor = 3.6f, hol = w => w.speed, setz = (w, v) => w.speed = v },
            new() { name = "Antritt", key = "player.accel", einheit = "m/s²", min = 10, max = 160, faktor = 1, hol = w => w.accel, setz = (w, v) => w.accel = v },
            new() { name = "Luft-Lenkung", key = "player.airControl", einheit = "%", min = 0, max = 1, faktor = 100, hol = w => w.luft, setz = (w, v) => w.luft = v },
            new() { name = "Dash", key = "player.dash", einheit = "km/h", min = 0, max = 35, faktor = 3.6f, hol = w => w.dash, setz = (w, v) => w.dash = v },
            new() { name = "Kamera-Abstand", key = "cam.distance", einheit = "m", min = 3, max = 16, faktor = 1, hol = w => w.abstand, setz = (w, v) => w.abstand = v },
            new() { name = "Kamera-Höhe", key = "cam.height", einheit = "m", min = .3f, max = 8, faktor = 1, hol = w => w.hoehe, setz = (w, v) => w.hoehe = v },
            new() { name = "Nachführen", key = "cam.align", einheit = "%", min = 0, max = 1, faktor = 100, hol = w => w.nachfuehren, setz = (w, v) => w.nachfuehren = v },
            new() { name = "Plattform-Tempo", key = "world.platformSpeed", einheit = "%", min = 0, max = 3, faktor = 100, hol = w => w.plattformTempo, setz = (w, v) => w.plattformTempo = v },
            new() { name = "Gefahren", key = "world.hazards", einheit = "", min = 0, max = 1, faktor = 1, schalter = true, hol = w => Zahl(w.gefahren), setz = (w, v) => w.gefahren = v > .5f },
        };
        readonly float[] hub = new float[REGLER.Length];
        float maus = 1, musik = .5f; bool geistAn = true;
        void HubNeu() => VomHub(false);
        /// werte.json in Anzeige-Einheiten. Ein im Hub geänderter Wert schlägt den F2-Regler, sonst gilt F2
        void VomHub(bool erstes)
        {
            var std = new HeldWerte();
            for (int i = 0; i < REGLER.Length; i++)
            {
                var r = REGLER[i]; float w = HubWerte.Zahl(r.key, r.hol(std) * r.faktor) / r.faktor;
                bool neu = erstes ? Mathf.Abs(w - r.hol(std)) > 1e-3f * r.max : Mathf.Abs(w - hub[i]) > 1e-6f;
                hub[i] = w;
                if (!neu) continue;
                r.setz(werte, w); PlayerPrefs.DeleteKey("stern-r-" + r.key);
            }
            if (!werte.Wertung()) wertbar = false;
            maus = HubWerte.Zahl("spiel.maus", 100) / 100; musik = HubWerte.Zahl("spiel.musik", 50) / 100; geistAn = HubWerte.An("world.ghost", true);
        }

        // ---------- Eingabe ----------
        static bool Taste(Func<Keyboard, bool> g) => Keyboard.current is { } k && g(k);
        static bool Pad(Func<Gamepad, bool> g) => Gamepad.current is { } p && g(p);
        static Vector2 Achse(Vector2 v) { float l = v.magnitude; return l < .15f ? Vector2.zero : v / l * Mathf.Clamp01((l - .15f) / .8f); }

        /// Tasten dieses Bildes einsammeln. Gedrücktes bleibt gemerkt, bis ein Schritt es abgeholt hat
        void Lies()
        {
            var v = Vector2.zero; bool halten = false;
            if (Keyboard.current is { } k)
            {
                v.x = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1 : 0) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1 : 0);
                v.y = (k.wKey.isPressed || k.upArrowKey.isPressed ? 1 : 0) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1 : 0);
                halten = k.spaceKey.isPressed;
                ein.springen |= k.spaceKey.wasPressedThisFrame;
                ein.dash |= k.leftShiftKey.wasPressedThisFrame || k.rightShiftKey.wasPressedThisFrame;
                ein.stampfen |= k.cKey.wasPressedThisFrame || k.leftCtrlKey.wasPressedThisFrame;
                zurueckTaste |= k.rKey.wasPressedThisFrame;
            }
            if (Mouse.current is { } m && Cursor.lockState == CursorLockMode.Locked)
            {
                ein.dash |= m.rightButton.wasPressedThisFrame;
            }
            if (Gamepad.current is { } p)
            {
                var s = Achse(p.leftStick.ReadUnprocessedValue()); if (s != Vector2.zero) v = s;
                halten |= p.buttonSouth.isPressed;
                ein.springen |= p.buttonSouth.wasPressedThisFrame;
                ein.dash |= p.buttonWest.wasPressedThisFrame || p.rightShoulder.wasPressedThisFrame || p.rightTrigger.wasPressedThisFrame;
                ein.stampfen |= p.buttonEast.wasPressedThisFrame || p.leftTrigger.wasPressedThisFrame || p.leftShoulder.wasPressedThisFrame;
                zurueckTaste |= p.selectButton.wasPressedThisFrame;
            }
            if (menueBild == Time.frameCount) ein = default;
            if (v.sqrMagnitude > 1) v.Normalize();
            float g = sicht.Steuer, c = Mathf.Cos(g), sn = Mathf.Sin(g);
            ein.lauf = new(c * v.x + sn * v.y, -sn * v.x + c * v.y);
            ein.halten = halten;
        }
        Vector2 Umschauen(float dt)
        {
            var d = Vector2.zero;
            if (Mouse.current is { } m && Cursor.lockState == CursorLockMode.Locked) d += m.delta.ReadValue() * (.0024f * maus);
            if (Gamepad.current is { } p) { var s = Achse(p.rightStick.ReadUnprocessedValue()); d += new Vector2(s.x * 3.2f, s.y * 1.9f) * (dt * maus); }
            if (Taste(k => k.eKey.isPressed)) d.x += dt * 2.4f;
            if (Taste(k => k.qKey.isPressed)) d.x -= dt * 2.4f;
            return d;
        }

        // ---------- Takt ----------
        void Update()
        {
            if (bild) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .1f); uhr += dt;
            if (Taste(k => k.f2Key.wasPressedThisFrame)) regler = !regler;
            if (phase == Phase.Menue) MenueTasten(dt); else if (phase == Phase.Ergebnis) ErgebnisTasten(dt); else LaufTasten();
            bool frei = pause || regler || phase != Phase.Lauf || HubPruefung.Aktiv || !Application.isFocused;
            Cursor.lockState = frei ? CursorLockMode.None : CursorLockMode.Locked; Cursor.visible = frei;
            klang.Stelle(musik * (phase == Phase.Menue ? .8f : .6f), .8f, pause ? .8f : lauf.tot ? .5f : 0, nr);
            if (pause) { Gamepad.current?.SetMotorSpeeds(0, 0); return; }
            if (phase == Phase.Lauf && vorspiel == null) Lies(); else if (phase != Phase.Lauf) ein = default;
            Laufe(dt);
        }
        void LaufTasten()
        {
            // Regler in der Pause offen: Esc, Start oder B schließen erst die Tafel. Mit dem Gamepad kam man sonst nicht mehr heraus
            if (pause && regler && (Taste(k => k.escapeKey.wasPressedThisFrame) || Pad(p => p.startButton.wasPressedThisFrame || p.buttonEast.wasPressedThisFrame))) { regler = false; return; }
            if (Taste(k => k.escapeKey.wasPressedThisFrame || k.pKey.wasPressedThisFrame) || Pad(p => p.startButton.wasPressedThisFrame)) { pause = !pause; auswahl = 0; klang.Spiele("klick"); return; }
            if (pause) PauseTasten();
            else if (Taste(k => k.nKey.wasPressedThisFrame)) Los();
        }

        /// Zeit vergeht: Zeitlupe und kurzer Halt bei Treffern, dann so viele feste Schritte wie nötig
        void Laufe(float dt)
        {
            zeitlupeRest -= dt; if (zeitlupeRest <= 0) zeitlupe = Mathf.MoveTowards(zeitlupe, 1, dt * 2);
            float d = dt * zeitlupe;
            if (stoppRest > 0) { stoppRest -= dt; d = 0; }
            rest += d;
            while (rest >= Held.DT) { rest -= Held.DT; Rechne(); }
            Zeichne(rest / Held.DT, dt);
        }
        void Rechne()
        {
            var h = lauf.held;
            vorPos = h.pos; vorGier = h.gier; vorHub = h.hub;
            if (vorspiel != null) { ein = vorspielBei < vorspiel.Count ? vorspiel[vorspielBei++] : default; }
            if (phase == Phase.Lauf && !lauf.fertig && Mathf.RoundToInt(lauf.zeit / Held.DT) % Geist.JE == 0) spur.Merke(h);
            lauf.Schritt(ein, zurueckTaste); if (lauf.held.amBoden && !lauf.tot) halt = lauf.held.pos;
            ein.springen = ein.dash = ein.stampfen = false; zurueckTaste = false;
            sicht.gier += h.mitgedreht * .85f;
            if (h.stoss != 0) { stand.squash += h.stoss; h.stoss = 0; }
            if (!h.amBoden || lauf.tot) return;
            // Schritte und Laufstaub
            float v = h.Laufen;
            ruhe = v < .3f ? ruhe + Held.DT : 0;
            schrittWeg += v * Held.DT;
            if (schrittWeg < 1.25f) return;
            schrittWeg = 0;
            string art = h.boden?.b.art ?? "", mat = h.boden?.b.mat ?? "";
            if (phase == Phase.Lauf) klang.Spiele("schritt", mat == "metall" ? 2 : art == "bruecke" || mat == "holz" ? 1 : 0);
            if (v > werte.speed * .7f) effekte.Staub(h.pos + Vector3.up * .06f);
        }

        // ---------- Bild ----------
        void Zeichne(float a, float dt)
        {
            var h = lauf.held;
            welten[nr].Zeige(lauf, a, uhr, dt);
            var p = Vector3.Lerp(vorPos, h.pos, a) + Vector3.up * Mathf.Lerp(vorHub, h.hub, a);
            float gier = vorGier + Winkel(h.gier - vorGier) * a;
            PipZeigen(p, gier, dt);
            bool grund = lauf.welt.Boden(p + Vector3.up * .1f, .05f, out float y, out var auf);
            float boden = grund ? p.y - y : -1;
            Schattenfleck(p, y, auf, grund && !lauf.tot);
            GeistZeigen(dt);
            if (phase == Phase.Menue) MenueKamera(p, dt);
            else
            {
                if (!lauf.tot) sicht.Schritt(lauf.welt, werte, p, h.tempo + h.schwung, h.amBoden, h.dashRest > 0, boden, vorspiel == null && phase == Phase.Lauf ? Umschauen(dt) : default, lauf.fertig, h.gier, dt);
                var wackel = ruettel > 0 ? new Vector3(Mathf.Sin(uhr * 71), Mathf.Sin(uhr * 83 + 1), Mathf.Sin(uhr * 64 + 2)) * (ruettel * ruettel * .16f) : Vector3.zero;
                kamera.transform.SetPositionAndRotation(sicht.ort + wackel, Quaternion.LookRotation(sicht.blick - sicht.ort));
                kamera.fieldOfView = sicht.sichtfeld;
                LaubFrei(kamera.transform.position, p + Vector3.up * 1.1f);
            }
            ruettel = Mathf.Max(0, ruettel - dt * 3.5f);
            if (vorspiel == null) Gamepad.current?.SetMotorSpeeds(ruettel * .6f, ruettel * .4f + (h.dashRest > 0 ? .25f : 0));
            blende = Mathf.MoveTowards(blende, lauf.tot && lauf.totZeit > .12f ? 1 : 0, dt * 4);
            textZeit -= dt; grossZeit -= dt; hinweis -= dt; sternSprung = Mathf.Max(0, sternSprung - dt * 2.5f);
            if (phase == Phase.Ergebnis) { ergebnisZeit += dt; Raketen(dt); }
        }
        static float Winkel(float x) => Mathf.Atan2(Mathf.Sin(x), Mathf.Cos(x));

        /// Steht Pip ruhig dicht an einer Kante, rudert er mit den Armen und schaut hinunter
        void Randgefuehl(Vector3 p, float gier, Held h)
        {
            var frei = Vector3.zero;
            if (h.amBoden && h.Laufen < .1f)
                for (int i = 0; i < 8; i++)
                {
                    float w = i * Mathf.PI / 4;
                    var r = new Vector3(Mathf.Sin(w), 0, Mathf.Cos(w));
                    if (!lauf.welt.Boden(p + r * .3f + Vector3.up * .1f, 0, out float y, out _) || p.y - y > 1) frei += r;
                }
            pip.rand = Mathf.Clamp01(frei.magnitude / 2);
            if (pip.rand > 0) pip.randRichtung = Quaternion.Euler(0, -gier * Mathf.Rad2Deg, 0) * frei.normalized;
        }
        void PipZeigen(Vector3 p, float gier, float dt)
        {
            if (!pip) return;
            var h = lauf.held;
            // Nach dem Wiederkommen kurz blinken, tot ist er weg
            bool da = !lauf.tot && !(lauf.schutz > 0 && lauf.schutz < .9f && phase == Phase.Lauf && lauf.stuerze > 0 && Mathf.FloorToInt(lauf.schutz * 14) % 2 == 0);
            if (pip.gameObject.activeSelf != da) pip.gameObject.SetActive(da);
            if (phase == Phase.Menue) gier = MenueGier + Mathf.PI + .5f; // schaut zur Kamera
            // In Kurven leicht hineinlegen
            float drehung = dt > 0 ? Winkel(gier - altGier) / dt : 0; altGier = gier;
            neigung = Mathf.Lerp(neigung, h.amBoden ? Mathf.Clamp(drehung * h.Laufen * .45f, -16, 16) : 0, 1 - Mathf.Exp(-10 * dt));
            pip.transform.SetPositionAndRotation(p, Quaternion.Euler(0, gier * Mathf.Rad2Deg, 0));
            if (!da) return;
            h.Schreibe(ref stand);
            stand.neigung = neigung; stand.ruhe = ruhe; stand.happy = lauf.fertig ? Mathf.Clamp01(lauf.siegZeit / 1.2f) : 0;
            Randgefuehl(p, gier, h);
            pip.Zeige(stand, dt);
            stand.squash = 0;
        }
        /// Punkt genau unter der Figur: daran sieht man beim Springen, wo man landet
        void Schattenfleck(Vector3 p, float y, Teil auf, bool da)
        {
            if (!fleck) return;
            if (fleck.gameObject.activeSelf != da) fleck.gameObject.SetActive(da);
            if (!da) return;
            float hoch = Mathf.Max(0, p.y - y), k = Mathf.Clamp(1 - hoch / 14, .35f, 1);
            var n = Vector3.up;
            if (auf != null && auf.b.art == "bruecke") { var b = auf.b.bis; var quer = new Vector3(b.z, 0, -b.x); n = Vector3.Cross(b, quer).normalized; if (n.y < 0) n = -n; }
            // Der Kasten endet knapp über dem Boden, sonst werden Pips Schuhe dunkel; in der Luft darf er höher ins Gras reichen
            float oben = Mathf.Clamp(hoch - .1f, .08f, .4f);
            fleck.transform.SetPositionAndRotation(new Vector3(p.x, y, p.z) + n * ((oben - .5f) / 2), Quaternion.LookRotation(-n, Vector3.forward));
            float g = .4f + .8f * k;
            fleck.size = new Vector3(g, g, oben + .5f);
        }
        void GeistZeigen(float dt)
        {
            if (!geistPip) return;
            Vector3 ort = default, v = default; float g = 0;
            bool da = geistAn && phase == Phase.Lauf && geist is { Da: true } && geist.Bei(lauf.zeit, out ort, out g, out v) && (ort - kamera.transform.position).sqrMagnitude > 4;
            if (geistPip.gameObject.activeSelf != da) geistPip.gameObject.SetActive(da);
            if (!da) return;
            geistPip.transform.SetPositionAndRotation(ort, Quaternion.Euler(0, g * Mathf.Rad2Deg, 0));
            geistPip.Zeige(new HeldStand { speed = new Vector2(v.x, v.z).magnitude, maxSpeed = werte.speed, grounded = Mathf.Abs(v.y) < .6f, vy = v.y, flip = -1 }, dt);
        }
        void Raketen(float dt)
        {
            if (raketen <= 0) return;
            naechsteRakete -= dt; if (naechsteRakete > 0) return;
            naechsteRakete = .28f; raketen--;
            float a = raketen * 2.4f; var o = lauf.ZielMitte + new Vector3(Mathf.Cos(a) * 4, 4 + raketen % 3 * 1.4f, Mathf.Sin(a) * 4);
            effekte.Spiele("rakete", o, raketen); klang.Spiele("rakete", Mathf.Cos(a) * .6f);
        }
        float MenueGier => level[nr].startGier * Mathf.Deg2Rad + .5f + Mathf.Sin(uhr * .13f) * .4f;
        /// Im Menü schwebt die Kamera um Pip auf der Startinsel, das Level liegt dahinter
        void MenueKamera(Vector3 p, float dt)
        {
            float g = MenueGier;
            var rechts = new Vector3(Mathf.Cos(g), 0, -Mathf.Sin(g));
            var o = p - new Vector3(Mathf.Sin(g), 0, Mathf.Cos(g)) * 6.4f + Vector3.up * (2.1f + Mathf.Sin(uhr * .21f) * .3f);
            kamera.transform.SetPositionAndRotation(o, Quaternion.LookRotation(p + rechts * 1.6f + Vector3.up * 2.2f - o));
            kamera.fieldOfView = 52;
        }
    }
}
