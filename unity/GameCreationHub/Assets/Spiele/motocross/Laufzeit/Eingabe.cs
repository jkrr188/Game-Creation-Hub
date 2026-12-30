using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Mx
{
    /// Was man auf der Tastatur umbelegen kann
    public enum Aktion { Gas, Bremse, Links, Rechts, Zuruecklehnen, Ducken, Handbremse, Hinterbremse, Trick, Scrub, GewichtZurueck, GewichtVor, Zuruecksetzen, Neustart, Sicht }

    /// Tastatur und Gamepad → Steuer fürs Fahrwerk, dazu die Tasten für Menüs
    public static class Eingabe
    {
        // ---------- Belegung ----------
        static readonly Key[] STANDARD = { Key.W, Key.S, Key.A, Key.D, Key.LeftShift, Key.LeftCtrl, Key.Space, Key.X, Key.E, Key.G, Key.Q, Key.F, Key.R, Key.N, Key.C };
        static Key[] belegt;
        static string Schluessel(int i) => "mx2-taste-" + (Aktion)i;
        /// Aus den Einstellungen lesen, bei Prüfläufen die Grundbelegung
        public static void LadeTasten()
        {
            belegt = (Key[])STANDARD.Clone();
            if (Einstellungen.Pruefung) return;
            for (int i = 0; i < belegt.Length; i++) if (System.Enum.TryParse(PlayerPrefs.GetString(Schluessel(i), ""), out Key k) && k != Key.None) belegt[i] = k;
        }
        public static Key Taste(Aktion a) { if (belegt == null) LadeTasten(); return belegt[(int)a]; }
        public static bool Geaendert(Aktion a) => Taste(a) != STANDARD[(int)a];
        static ButtonControl Knopf(Keyboard k, Key t) => t switch { Key.LeftShift => k.shiftKey, Key.LeftCtrl => k.ctrlKey, _ => k[t] };
        static bool Haelt(Keyboard k, Aktion a) => Knopf(k, Taste(a)).isPressed;
        static bool Tippt(Aktion a) => Keyboard.current is { } k && Knopf(k, Taste(a)).wasPressedThisFrame;

        /// Legt die Taste auf a. Lag sie schon auf etwas anderem, tauschen die zwei: getauscht sagt, womit. false = diese Taste ist fest vergeben
        public static bool Belege(Aktion a, Key t, out Aktion? getauscht)
        {
            getauscht = null;
            if (t == Key.RightShift) t = Key.LeftShift;
            if (t == Key.RightCtrl) t = Key.LeftCtrl;
            if (Fest(t)) return false;
            var alt = Taste(a);
            int war = System.Array.IndexOf(belegt, t);
            if (war == (int)a) return true;
            if (war >= 0) { getauscht = (Aktion)war; Lege(war, alt); }
            Lege((int)a, t);
            return true;
        }
        static void Lege(int i, Key t)
        {
            belegt[i] = t;
            if (Einstellungen.Pruefung) return;
            if (t == STANDARD[i]) PlayerPrefs.DeleteKey(Schluessel(i)); else PlayerPrefs.SetString(Schluessel(i), t.ToString());
        }
        public static void TastenStandard() { if (belegt == null) LadeTasten(); for (int i = 0; i < belegt.Length; i++) Lege(i, STANDARD[i]); }
        /// Menü, Pause, Stil und die F-Tasten bleiben, wo sie sind
        static bool Fest(Key t) => t is Key.None or Key.Escape or Key.P or Key.T or Key.Backspace or Key.Enter or Key.NumpadEnter or Key.UpArrow or Key.DownArrow or Key.LeftArrow or Key.RightArrow or >= Key.F1 and <= Key.F12;
        /// Die Taste, die in diesem Bild gedrückt wurde, sonst None
        public static Key Neue()
        {
            if (Keyboard.current is { } k) foreach (var t in k.allKeys) if (t != null && t.wasPressedThisFrame) return t.keyCode;
            return Key.None;
        }
        public static string Name(Aktion a) => Name(Taste(a));
        public static string Name(Key t)
        {
            switch (t)
            {
                case Key.LeftShift: return "Shift";
                case Key.LeftCtrl: return "Strg";
                case Key.LeftAlt: return "Alt";
                case Key.RightAlt: return "Alt Gr";
                case Key.Space: return "Leertaste";
                case Key.Tab: return "Tab";
                case Key.CapsLock: return "Feststelltaste";
            }
            string s = Keyboard.current is { } k ? k[t].displayName : null; // wie es auf dieser Tastatur steht
            if (string.IsNullOrEmpty(s)) s = t.ToString();
            return s.Length == 1 ? s.ToUpperInvariant() : s;
        }

        /// Zuletzt kam der Controller zum Zug: Dann zeigen die Hinweise im Menü seine Knöpfe
        public static bool MitPad { get; private set; }

        // ---------- Fahren ----------
        public static Steuer Lies()
        {
            var e = new Steuer();
            if (Keyboard.current is { } k) Tastatur(k, ref e);
            bool tasten = e.gas != 0 || e.lenken != 0 || e.zurueck || e.vorn;
            if (Gamepad.current is { } p) Pad(p, ref e);
            if (e.pad) MitPad = true; else if (tasten) MitPad = false;
            // Wer zuletzt gefahren ist, bestimmt die Fahrhilfe: Tastatur mit Hilfe, Controller wie ein Simulator
            if (e.pad) simulator = true; else if (tasten) simulator = false;
            e.sim = simulator;
            return e;
        }
        static bool simulator;

        static void Tastatur(Keyboard k, ref Steuer e)
        {
            // Die Pfeiltasten fahren immer mit
            if (Haelt(k, Aktion.Gas) || k.upArrowKey.isPressed) e.gas += 1;
            if (Haelt(k, Aktion.Bremse) || k.downArrowKey.isPressed) e.gas -= 1;
            if (Haelt(k, Aktion.Rechts) || k.rightArrowKey.isPressed) e.lenken += 1;
            if (Haelt(k, Aktion.Links) || k.leftArrowKey.isPressed) e.lenken -= 1;
            e.lenken *= Mathf.Min(1, Einstellungen.Lenken.Zahl); // mehr als ganz eingeschlagen gibt es nicht
            e.zurueck = Haelt(k, Aktion.Zuruecklehnen);
            e.vorn = Haelt(k, Aktion.Ducken);
            e.handbremse = Haelt(k, Aktion.Handbremse);
            e.hinten = Haelt(k, Aktion.Hinterbremse);
            e.scrub = Haelt(k, Aktion.Scrub);
            e.trick = Haelt(k, Aktion.Trick);
            if (Haelt(k, Aktion.GewichtZurueck)) e.gewicht += 1;
            if (Haelt(k, Aktion.GewichtVor)) e.gewicht -= 1;
        }

        /// Erst die Totzone (ab Werk 9 %), danach sehr fein, dann kräftiger. fein = Anteil der geraden Kennlinie ab Werk, der Spieler verschiebt ihn (Einstellungen.Kurve)
        static float Achse(float v, float fein = .45f)
        {
            fein = 1 - Mathf.Min(1, (1 - fein) * Einstellungen.Kurve.Zahl / Einstellungen.Kurve.std);
            float x = Mathf.Clamp01((Mathf.Abs(v) - Einstellungen.Totzone.Zahl) / (.97f - Einstellungen.Totzone.Zahl));
            return Mathf.Sign(v) * x * (fein + (1 - fein) * x);
        }
        static void Pad(Gamepad p, ref Steuer e)
        {
            var links = p.leftStick.ReadUnprocessedValue();
            var rechts = p.rightStick.ReadUnprocessedValue();
            float rt = p.rightTrigger.ReadValue(), lt = p.leftTrigger.ReadValue();
            float lenken = Mathf.Clamp(Achse(links.x) * Einstellungen.Lenken.Zahl, -1, 1), quer = Achse(rechts.x, .7f), laengs = Achse(rechts.y, .7f);
            if (rt > .04f || lt > .04f)
            {
                e.gas = rt; // Gas und Vorderbremse gehen gleichzeitig
                e.lt = lt > .04f ? lt : 0;
                e.pad = true;
            }
            if (lenken != 0) { e.lenken = lenken; e.pad = true; }
            if (laengs != 0) { e.gewicht = Einstellungen.GewichtUm.An ? laengs : -laengs; e.pad = true; }
            if (quer != 0) { e.gewichtQuer = quer; e.pad = true; }
            e.hinten |= p.rightShoulder.isPressed;
            e.hebel = p.leftShoulder.ReadValue(); // Tasten ohne Weg geben 0 oder 1, den Weg des Hebels macht dann die Kupplung selbst
            e.trick |= p.buttonSouth.isPressed;
            e.scrub |= p.buttonWest.isPressed;
        }

        // ---------- Einzelne Tasten, nur im Bild des Drückens wahr ----------
        public static bool Pause => Keyboard.current is { } k && (k.escapeKey.wasPressedThisFrame || k.pKey.wasPressedThisFrame) || Gamepad.current is { } p && p.startButton.wasPressedThisFrame;
        public static bool Sicht => Tippt(Aktion.Sicht) || Gamepad.current is { } p && p.buttonNorth.wasPressedThisFrame;
        public static bool Neustart => Keyboard.current is { } k && k.backspaceKey.wasPressedThisFrame || Tippt(Aktion.Neustart) || Gamepad.current is { } p && p.selectButton.wasPressedThisFrame;
        public static bool Zuruecksetzen => Tippt(Aktion.Zuruecksetzen) || Gamepad.current is { } p && p.buttonEast.wasPressedThisFrame;
        public static bool Regler => Keyboard.current is { } k && k.f2Key.wasPressedThisFrame;
        /// Nur im Menü: Werkstatt öffnen
        public static bool Garage => Keyboard.current is { } k && k.gKey.wasPressedThisFrame || Gamepad.current is { } p && p.buttonNorth.wasPressedThisFrame;
        /// Reiter in der Werkstatt: Q und E oder die Schultertasten
        public static int Reiter => (Keyboard.current is { } k && k.eKey.wasPressedThisFrame || Gamepad.current is { } p && p.rightShoulder.wasPressedThisFrame ? 1 : 0)
            - (Keyboard.current is { } l && l.qKey.wasPressedThisFrame || Gamepad.current is { } q && q.leftShoulder.wasPressedThisFrame ? 1 : 0);
        /// Rechter Stick quer, dreht in der Werkstatt die Ansicht
        public static float Drehen => Gamepad.current is { } p ? Achse(p.rightStick.ReadUnprocessedValue().x, .7f) : 0;
        public static bool Irgendwas => Keyboard.current is { } k && k.anyKey.wasPressedThisFrame;

        public static bool Bestaetigen => Keyboard.current is { } k && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame)
            || Gamepad.current is { } p && p.buttonSouth.wasPressedThisFrame;
        public static bool Zurueck => Keyboard.current is { } k && k.escapeKey.wasPressedThisFrame || Gamepad.current is { } p && p.buttonEast.wasPressedThisFrame;

        /// Im Menü eine Seite weiter: Q und E, am Controller LB und RB
        public static int Blaettern => (Keyboard.current is { } k ? (k.eKey.wasPressedThisFrame ? 1 : 0) - (k.qKey.wasPressedThisFrame ? 1 : 0) : 0)
            + (Gamepad.current is { } p ? (p.rightShoulder.wasPressedThisFrame ? 1 : 0) - (p.leftShoulder.wasPressedThisFrame ? 1 : 0) : 0);
        static float haelt;
        /// Für Schieber: links oder rechts gehalten, nach kurzer Pause immer wieder. Nur einmal je Bild fragen
        public static int Halten()
        {
            int x = 0;
            if (Keyboard.current is { } k) x += (k.rightArrowKey.isPressed || k.dKey.isPressed ? 1 : 0) - (k.leftArrowKey.isPressed || k.aKey.isPressed ? 1 : 0);
            if (Gamepad.current is { } p) x += (p.dpad.right.isPressed ? 1 : 0) - (p.dpad.left.isPressed ? 1 : 0);
            haelt = x == 0 ? -.4f : haelt + Time.unscaledDeltaTime;
            if (haelt < 0) return 0;
            haelt -= .07f;
            return x;
        }

        static float stickRuhe;
        /// Schritt im Menü (y nach unten): Pfeile, WASD, Steuerkreuz oder linker Stick. Nur einmal je Bild fragen
        public static (int x, int y) Schritt()
        {
            int x = 0, y = 0;
            if (Keyboard.current is { } k)
            {
                if (k.anyKey.wasPressedThisFrame) MitPad = false;
                if (k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame) x++;
                if (k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame) x--;
                if (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) y++;
                if (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) y--;
            }
            stickRuhe -= Time.unscaledDeltaTime;
            if (Gamepad.current is not { } p) return (x, y);
            if (p.dpad.right.wasPressedThisFrame) x++;
            if (p.dpad.left.wasPressedThisFrame) x--;
            if (p.dpad.down.wasPressedThisFrame) y++;
            if (p.dpad.up.wasPressedThisFrame) y--;
            var s = p.leftStick.ReadUnprocessedValue();
            if (s.magnitude > .6f || p.dpad.up.isPressed || p.dpad.down.isPressed || p.dpad.left.isPressed || p.dpad.right.isPressed || p.buttonSouth.isPressed || p.buttonEast.isPressed || p.leftShoulder.isPressed || p.rightShoulder.isPressed) MitPad = true;
            if (s.magnitude < .4f) stickRuhe = 0;
            else if (stickRuhe <= 0 && s.magnitude > .6f)
            {
                stickRuhe = .28f;
                if (Mathf.Abs(s.x) > Mathf.Abs(s.y)) x += s.x > 0 ? 1 : -1; else y += s.y < 0 ? 1 : -1;
            }
            return (x, y);
        }
    }
}
