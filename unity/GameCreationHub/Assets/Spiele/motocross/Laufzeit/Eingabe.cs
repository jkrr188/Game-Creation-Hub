using UnityEngine;
using UnityEngine.InputSystem;

namespace Mx
{
    /// Tastatur und Gamepad → Steuer fürs Fahrwerk, dazu die Tasten für Menüs
    public static class Eingabe
    {
        public static Steuer Lies()
        {
            var e = new Steuer();
            if (Keyboard.current is { } k) Tastatur(k, ref e);
            bool tasten = e.gas != 0 || e.lenken != 0 || e.zurueck || e.vorn;
            if (Gamepad.current is { } p) Pad(p, ref e);
            // Wer zuletzt gefahren ist, bestimmt die Fahrhilfe: Tastatur mit Hilfe, Controller wie ein Simulator
            if (e.pad) simulator = true; else if (tasten) simulator = false;
            e.sim = simulator;
            return e;
        }
        static bool simulator;

        static void Tastatur(Keyboard k, ref Steuer e)
        {
            if (k.wKey.isPressed || k.upArrowKey.isPressed) e.gas += 1;
            if (k.sKey.isPressed || k.downArrowKey.isPressed) e.gas -= 1;
            if (k.dKey.isPressed || k.rightArrowKey.isPressed) e.lenken += 1;
            if (k.aKey.isPressed || k.leftArrowKey.isPressed) e.lenken -= 1;
            e.zurueck = k.shiftKey.isPressed;
            e.vorn = k.ctrlKey.isPressed;
            e.handbremse = k.spaceKey.isPressed;
            e.hinten = k.xKey.isPressed;
            e.scrub = k.gKey.isPressed;
            e.trick = k.eKey.isPressed;
            if (k.qKey.isPressed) e.gewicht += 1;
            if (k.fKey.isPressed) e.gewicht -= 1;
        }

        /// Totzone 9 %, danach erst sehr fein, dann kräftiger. fein = Anteil der geraden Kennlinie
        static float Achse(float v, float fein = .45f)
        {
            float x = Mathf.Clamp01((Mathf.Abs(v) - .09f) / .88f);
            return Mathf.Sign(v) * x * (fein + (1 - fein) * x);
        }
        static void Pad(Gamepad p, ref Steuer e)
        {
            var links = p.leftStick.ReadUnprocessedValue();
            var rechts = p.rightStick.ReadUnprocessedValue();
            float rt = p.rightTrigger.ReadValue(), lt = p.leftTrigger.ReadValue();
            float lenken = Achse(links.x), quer = Achse(rechts.x, .7f), laengs = Achse(rechts.y, .7f);
            if (rt > .04f || lt > .04f)
            {
                e.gas = rt; // Gas und Vorderbremse gehen gleichzeitig
                e.lt = lt > .04f ? lt : 0;
                e.pad = true;
            }
            if (lenken != 0) { e.lenken = lenken; e.pad = true; }
            if (laengs != 0) { e.gewicht = -laengs; e.pad = true; }
            if (quer != 0) { e.gewichtQuer = quer; e.pad = true; }
            e.hinten |= p.rightShoulder.isPressed;
            e.hebel = p.leftShoulder.ReadValue(); // Tasten ohne Weg geben 0 oder 1, den Weg des Hebels macht dann die Kupplung selbst
            e.trick |= p.buttonSouth.isPressed;
            e.scrub |= p.buttonWest.isPressed;
        }

        // ---------- Einzelne Tasten, nur im Bild des Drückens wahr ----------
        public static bool Pause => Keyboard.current is { } k && (k.escapeKey.wasPressedThisFrame || k.pKey.wasPressedThisFrame) || Gamepad.current is { } p && p.startButton.wasPressedThisFrame;
        public static bool Sicht => Keyboard.current is { } k && k.cKey.wasPressedThisFrame || Gamepad.current is { } p && p.buttonNorth.wasPressedThisFrame;
        public static bool Neustart => Keyboard.current is { } k && (k.backspaceKey.wasPressedThisFrame || k.nKey.wasPressedThisFrame) || Gamepad.current is { } p && p.selectButton.wasPressedThisFrame;
        public static bool Zuruecksetzen => Keyboard.current is { } k && k.rKey.wasPressedThisFrame || Gamepad.current is { } p && p.buttonEast.wasPressedThisFrame;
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

        static float stickRuhe;
        /// Schritt im Menü (y nach unten): Pfeile, WASD, Steuerkreuz oder linker Stick. Nur einmal je Bild fragen
        public static (int x, int y) Schritt()
        {
            int x = 0, y = 0;
            if (Keyboard.current is { } k)
            {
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
