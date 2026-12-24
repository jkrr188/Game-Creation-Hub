#if ENABLE_INPUT_SYSTEM && HUB_INPUTSYSTEM
#define HUB_NEU
#elif ENABLE_LEGACY_INPUT_MANAGER
#define HUB_ALT
#endif
using UnityEngine;
#if HUB_NEU
using UnityEngine.InputSystem;
#endif

namespace Basis.Hub
{
    /// <summary>
    /// Tastatur, Maus und Gamepad an einer Stelle, egal ob das Projekt das neue Input System oder das alte Input nutzt.
    /// "Gedrueckt" = genau in diesem Bild, "Gehalten" = solange die Taste unten ist. In Update abfragen.
    /// </summary>
    public static class HubEingabe
    {
        /// <summary>Eingaben, die ein Autopilot statt des Menschen macht.</summary>
        public sealed class Vorgabe
        {
            public Vector2 bewegung;
            /// <summary>Drehung in Grad für dieses Bild (x = rechts, y = hoch).</summary>
            public Vector2 blick;
            public bool springen, rennen, aktion, feuer;
        }

        /// <summary>Gesetzt = Geräte werden ignoriert und diese Werte gelten (auch als "Gedrueckt"). null = normal.</summary>
        public static Vorgabe Ersatz;

        const float GradProPixel = 0.1f;
        const float StickGradProSekunde = 160f;
        const float Totzone = 0.15f;

        /// <summary>WASD, Pfeiltasten, linker Stick. Länge höchstens 1.</summary>
        public static Vector2 Bewegung
        {
            get
            {
                if (Ersatz != null) return Vector2.ClampMagnitude(Ersatz.bewegung, 1f);
                Vector2 v = Vector2.zero;
#if HUB_NEU
                Keyboard k = Keyboard.current;
                if (k != null)
                {
                    if (k.dKey.isPressed || k.rightArrowKey.isPressed) v.x += 1f;
                    if (k.aKey.isPressed || k.leftArrowKey.isPressed) v.x -= 1f;
                    if (k.wKey.isPressed || k.upArrowKey.isPressed) v.y += 1f;
                    if (k.sKey.isPressed || k.downArrowKey.isPressed) v.y -= 1f;
                }
                if (Gamepad.current != null) v += Gamepad.current.leftStick.ReadValue();
#elif HUB_ALT
                v = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#endif
                return Vector2.ClampMagnitude(v, 1f);
            }
        }

        /// <summary>Drehung in Grad für dieses Bild: x = nach rechts, y = nach oben. Maus oder rechter Stick.</summary>
        public static Vector2 Blick
        {
            get
            {
                if (Ersatz != null) return Ersatz.blick;
                Vector2 v = Vector2.zero;
#if HUB_NEU
                if (Mouse.current != null) v += Mouse.current.delta.ReadValue() * GradProPixel;
                if (Gamepad.current != null)
                {
                    Vector2 s = Gamepad.current.rightStick.ReadValue();
                    if (s.magnitude > Totzone) v += s * (s.magnitude * StickGradProSekunde * Time.unscaledDeltaTime);
                }
#elif HUB_ALT
                // Die alten Mausachsen liefern Pixel * 0,05.
                v = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * (GradProPixel / 0.05f);
#endif
                return v;
            }
        }

        /// <summary>Leertaste, Gamepad unten (A).</summary>
        public static bool SpringenGedrueckt => Taste(Art.Springen, true);
        public static bool SpringenGehalten => Taste(Art.Springen, false);

        /// <summary>Umschalt links, linker Stick gedrückt.</summary>
        public static bool RennenGehalten => Taste(Art.Rennen, false);

        /// <summary>E oder Eingabe, Gamepad links (X).</summary>
        public static bool AktionGedrueckt => Taste(Art.Aktion, true);
        public static bool AktionGehalten => Taste(Art.Aktion, false);

        /// <summary>Linke Maustaste, rechter Trigger.</summary>
        public static bool FeuerGedrueckt => Taste(Art.Feuer, true);
        public static bool FeuerGehalten => Taste(Art.Feuer, false);

        /// <summary>Esc oder P, Start am Gamepad.</summary>
        public static bool PauseGedrueckt => Taste(Art.Pause, true);

        /// <summary>R, Gamepad oben (Y).</summary>
        public static bool NeustartGedrueckt => Taste(Art.Neustart, true);

        enum Art { Springen, Rennen, Aktion, Feuer, Pause, Neustart }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            Ersatz = null;
        }

        static bool Taste(Art art, bool nurJetzt)
        {
            if (Ersatz != null)
            {
                switch (art)
                {
                    case Art.Springen: return Ersatz.springen;
                    case Art.Rennen: return Ersatz.rennen;
                    case Art.Aktion: return Ersatz.aktion;
                    case Art.Feuer: return Ersatz.feuer;
                    default: return false;
                }
            }
#if HUB_NEU
            Keyboard k = Keyboard.current;
            Gamepad g = Gamepad.current;
            switch (art)
            {
                case Art.Springen: return Ab(k?.spaceKey, nurJetzt) || Ab(g?.buttonSouth, nurJetzt);
                case Art.Rennen: return Ab(k?.leftShiftKey, nurJetzt) || Ab(g?.leftStickButton, nurJetzt);
                case Art.Aktion: return Ab(k?.eKey, nurJetzt) || Ab(k?.enterKey, nurJetzt) || Ab(g?.buttonWest, nurJetzt);
                case Art.Feuer: return Ab(Mouse.current?.leftButton, nurJetzt) || Ab(g?.rightTrigger, nurJetzt);
                case Art.Pause: return Ab(k?.escapeKey, nurJetzt) || Ab(k?.pKey, nurJetzt) || Ab(g?.startButton, nurJetzt);
                case Art.Neustart: return Ab(k?.rKey, nurJetzt) || Ab(g?.buttonNorth, nurJetzt);
            }
#elif HUB_ALT
            switch (art)
            {
                case Art.Springen: return Ab(KeyCode.Space, nurJetzt) || Ab(KeyCode.JoystickButton0, nurJetzt);
                case Art.Rennen: return Ab(KeyCode.LeftShift, nurJetzt) || Ab(KeyCode.JoystickButton9, nurJetzt);
                case Art.Aktion: return Ab(KeyCode.E, nurJetzt) || Ab(KeyCode.Return, nurJetzt) || Ab(KeyCode.JoystickButton2, nurJetzt);
                case Art.Feuer: return Ab(KeyCode.Mouse0, nurJetzt) || Ab(KeyCode.JoystickButton5, nurJetzt);
                case Art.Pause: return Ab(KeyCode.Escape, nurJetzt) || Ab(KeyCode.P, nurJetzt) || Ab(KeyCode.JoystickButton7, nurJetzt);
                case Art.Neustart: return Ab(KeyCode.R, nurJetzt) || Ab(KeyCode.JoystickButton3, nurJetzt);
            }
#endif
            return false;
        }

#if HUB_NEU
        static bool Ab(UnityEngine.InputSystem.Controls.ButtonControl b, bool nurJetzt)
        {
            return b != null && (nurJetzt ? b.wasPressedThisFrame : b.isPressed);
        }
#elif HUB_ALT
        static bool Ab(KeyCode t, bool nurJetzt)
        {
            return nurJetzt ? Input.GetKeyDown(t) : Input.GetKey(t);
        }
#endif
    }
}
