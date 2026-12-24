using UnityEngine;
using UnityEngine.InputSystem;

namespace Kampf
{
    /// Alles, was der Spieler in diesem Bild will: aus Tastatur, Maus und Gamepad oder von einem Testspieler
    public struct SpielerEingabe
    {
        public Vector2 laufen;
        /// Drehung in Grad für dieses Bild: x rechts, y hoch
        public Vector2 blick;
        public bool sprinten, hocken, springen, benutzen, benutzenNeu;
        /// −1 links … 1 rechts (nur beim Zielen)
        public float lehnen;
        public WaffenEingabe waffe;
    }

    /// Liest Tastatur, Maus und Gamepad (Belegung wie src/kit/foot/eingabe.js)
    public class Eingabeleser
    {
        const float GRAD_JE_PIXEL = .11f, STICK_GRAD = 210;
        bool hockeAn, eLehnt;

        public void Leere() { hockeAn = false; eLehnt = false; }
        /// Hocken-Schalter lösen (nach Rutschen oder Springen)
        public void SteheAuf() => hockeAn = false;

        /// zoom = aktuelles durch normales Sichtfeld, damit sich Zielen gleich schnell anfühlt
        public SpielerEingabe Lies(float zoom, bool zielt, float dt)
        {
            var e = new SpielerEingabe();
            float fein = Einstellungen.maus * zoom * (zielt ? Einstellungen.zielmaus : 1);
            if (Keyboard.current is { } k) Tasten(k, zielt, ref e);
            if (Mouse.current is { } m) Maus(m, fein, ref e);
            if (Gamepad.current is { } p) Pad(p, zoom, dt, ref e);
            if (Einstellungen.umgekehrt) e.blick.y = -e.blick.y;
            if (hockeAn) e.hocken = true;
            e.laufen = Vector2.ClampMagnitude(e.laufen, 1);
            e.lehnen = Mathf.Clamp(e.lehnen, -1, 1);
            e.waffe.blick = e.blick;
            return e;
        }

        void Tasten(Keyboard k, bool zielt, ref SpielerEingabe e)
        {
            if (k.dKey.isPressed || k.rightArrowKey.isPressed) e.laufen.x += 1;
            if (k.aKey.isPressed || k.leftArrowKey.isPressed) e.laufen.x -= 1;
            if (k.wKey.isPressed || k.upArrowKey.isPressed) e.laufen.y += 1;
            if (k.sKey.isPressed || k.downArrowKey.isPressed) e.laufen.y -= 1;
            e.sprinten = k.leftShiftKey.isPressed;
            e.springen = k.spaceKey.isPressed;
            e.hocken = k.leftCtrlKey.isPressed;
            if (k.cKey.wasPressedThisFrame) hockeAn = !hockeAn;
            if (k.spaceKey.wasPressedThisFrame) hockeAn = false;
            // E lehnt beim Zielen nach rechts, sonst benutzt es. Was gilt, entscheidet sich beim Drücken
            if (k.eKey.wasPressedThisFrame) eLehnt = zielt;
            if (k.eKey.isPressed && eLehnt) e.lehnen += 1;
            e.benutzen = k.eKey.isPressed && !eLehnt;
            e.benutzenNeu = k.eKey.wasPressedThisFrame && !eLehnt;
            if (k.qKey.isPressed) e.lehnen -= 1;
            e.waffe.laden = k.rKey.wasPressedThisFrame;
            e.waffe.modus = k.bKey.wasPressedThisFrame;
            e.waffe.granate = k.gKey.wasPressedThisFrame;
            e.waffe.messer = k.vKey.wasPressedThisFrame;
            for (int i = 0; i < 5; i++) if (k[Key.Digit1 + i].wasPressedThisFrame) e.waffe.waehle = i + 1;
        }

        static void Maus(Mouse m, float fein, ref SpielerEingabe e)
        {
            e.blick += m.delta.ReadValue() * GRAD_JE_PIXEL * fein;
            e.waffe.feuer = m.leftButton.isPressed;
            e.waffe.feuerNeu = m.leftButton.wasPressedThisFrame;
            e.waffe.zielen = m.rightButton.isPressed;
            float rad = m.scroll.ReadValue().y;
            if (Mathf.Abs(rad) > .01f) e.waffe.scroll = rad > 0 ? -1 : 1;
        }

        void Pad(Gamepad p, float zoom, float dt, ref SpielerEingabe e)
        {
            var l = p.leftStick.ReadValue();
            var r = p.rightStick.ReadValue();
            if (l.magnitude > .15f) e.laufen += l;
            // quadratisch: fein in der Mitte
            if (r.magnitude > .12f) e.blick += r * (r.magnitude * STICK_GRAD * Einstellungen.maus * zoom * dt);
            e.waffe.feuer |= p.rightTrigger.isPressed;
            e.waffe.feuerNeu |= p.rightTrigger.wasPressedThisFrame;
            e.waffe.zielen |= p.leftTrigger.isPressed;
            e.waffe.laden |= p.buttonWest.wasPressedThisFrame;
            e.waffe.granate |= p.rightShoulder.wasPressedThisFrame;
            e.waffe.messer |= p.rightStickButton.wasPressedThisFrame;
            if (p.buttonNorth.wasPressedThisFrame) e.waffe.scroll = 1;
            if (p.dpad.down.wasPressedThisFrame) e.waffe.modus = true;
            e.springen |= p.buttonSouth.isPressed;
            e.sprinten |= p.leftStickButton.isPressed;
            if (p.buttonSouth.wasPressedThisFrame) hockeAn = false;
            if (p.buttonEast.wasPressedThisFrame) hockeAn = !hockeAn;
            e.benutzen |= p.leftShoulder.isPressed;
            e.benutzenNeu |= p.leftShoulder.wasPressedThisFrame;
            if (p.dpad.left.isPressed) e.lehnen -= 1;
            if (p.dpad.right.isPressed) e.lehnen += 1;
        }
    }
}
