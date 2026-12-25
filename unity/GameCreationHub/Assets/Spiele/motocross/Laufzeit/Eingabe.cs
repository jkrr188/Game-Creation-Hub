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
            if (Gamepad.current is { } p) Pad(p, ref e);
            return e;
        }

        static void Tastatur(Keyboard k, ref Steuer e)
        {
            if (k.wKey.isPressed || k.upArrowKey.isPressed) e.gas += 1;
            if (k.sKey.isPressed || k.downArrowKey.isPressed) e.gas -= 1;
            if (k.dKey.isPressed || k.rightArrowKey.isPressed) e.lenken += 1;
            if (k.aKey.isPressed || k.leftArrowKey.isPressed) e.lenken -= 1;
            e.zurueck = k.shiftKey.isPressed;
            e.handbremse = k.spaceKey.isPressed;
            e.hinten = k.xKey.isPressed;
            e.scrub = k.gKey.isPressed;
            e.trick = k.eKey.isPressed;
            if (k.qKey.isPressed) e.gewicht += 1;
            if (k.fKey.isPressed) e.gewicht -= 1;
        }

        /// Totzone 13 %, danach erst fein, dann kräftiger
        static float Achse(float v)
        {
            float x = Mathf.Clamp01((Mathf.Abs(v) - .13f) / .87f);
            return Mathf.Sign(v) * x * (.58f + .42f * x);
        }
        static void Pad(Gamepad p, ref Steuer e)
        {
            var links = p.leftStick.ReadUnprocessedValue();
            var rechts = p.rightStick.ReadUnprocessedValue();
            float rt = p.rightTrigger.ReadValue(), lt = p.leftTrigger.ReadValue();
            float lenken = Achse(links.x), quer = Achse(rechts.x), laengs = Achse(rechts.y);
            if (rt > .04f || lt > .04f)
            {
                e.gas = lt > .04f ? -lt : rt;
                e.lt = lt;
                e.pad = true;
            }
            if (lenken != 0) { e.lenken = lenken; e.pad = true; }
            if (laengs != 0) { e.gewicht = -laengs; e.pad = true; }
            if (quer != 0) { e.gewichtQuer = quer; e.pad = true; }
            e.hinten |= p.rightShoulder.isPressed;
            e.kupplung = p.leftShoulder.isPressed;
            e.trick |= p.buttonSouth.isPressed;
            e.scrub |= p.buttonWest.isPressed;
        }

        // ---------- Einzelne Tasten, nur im Bild des Drückens wahr ----------
        public static bool Pause => Keyboard.current is { } k && (k.escapeKey.wasPressedThisFrame || k.pKey.wasPressedThisFrame) || Gamepad.current is { } p && p.startButton.wasPressedThisFrame;
        public static bool Sicht => Keyboard.current is { } k && k.cKey.wasPressedThisFrame || Gamepad.current is { } p && p.buttonNorth.wasPressedThisFrame;
        public static bool Neustart => Keyboard.current is { } k && (k.backspaceKey.wasPressedThisFrame || k.nKey.wasPressedThisFrame) || Gamepad.current is { } p && p.selectButton.wasPressedThisFrame;
        public static bool Zuruecksetzen => Keyboard.current is { } k && k.rKey.wasPressedThisFrame || Gamepad.current is { } p && p.buttonEast.wasPressedThisFrame;
        public static bool Regler => Keyboard.current is { } k && k.f2Key.wasPressedThisFrame;
        /// Nur im Menü: Garage öffnen
        public static bool Garage => Keyboard.current is { } k && k.gKey.wasPressedThisFrame || Gamepad.current is { } p && p.buttonNorth.wasPressedThisFrame;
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
