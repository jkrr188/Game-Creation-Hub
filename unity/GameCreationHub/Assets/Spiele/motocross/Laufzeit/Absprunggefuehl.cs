using System;
using UnityEngine;

namespace Mx
{
    /// Misst, wie gut man sich an der Kante abdrückt: ducken, halten, genau an der Kante loslassen.
    /// Sagt nur, wie es war. Was es bringt, entscheidet allein das Fahrwerk (Moment „abdruck“ und kick)
    public class Absprunggefuehl
    {
        /// Kürzer geduckt zählt nicht als Versuch · so viele Sekunden vor der Kante loslassen ist noch genau · so viel weiter weg ist ganz daneben
        /// KNAPP = erst im letzten Augenblick los, das ist schon etwas spät · SPANNEN = so lange braucht die Federung
        /// Die Fenster sind dieselben wie in FahrwerkTreffer.cs
        const float MINDESTENS = .12f, GENAU = .165f, WEIT = .26f, KNAPP = .065f, SPANNEN = .22f, WARTEN = .35f;
        /// Kleine Wellen sind kein Absprung: so schnell muss es nach oben gehen (m/s)
        const float HOCH = 1.6f;
        /// −1 = viel zu früh · 0 = genau · 1 = viel zu spät
        public Action<float> Urteil;
        /// Zum letzten Urteil: Der Zeitpunkt stimmte, aber die Federung war noch nicht gespannt
        public bool ZuKurz { get; private set; }
        /// Solange jemand es noch lernt, ist auch „gar nicht losgelassen“ zu spät. Danach ist Geduckt-Bleiben Absicht
        public bool lernt = true;
        float gehalten, zuletzt, seitLos = 99, warten, guete = -1;
        bool haelt, offen, scrub;

        public void Neustart() { gehalten = zuletzt = warten = 0; scrub = ZuKurz = false; seitLos = 99; guete = -1; haelt = offen = false; }
        /// Der Fahrer ist gerade tief genug, um sich abzudrücken
        public bool Gespannt => haelt && gehalten >= MINDESTENS;

        /// Fahrwerk.Moment: Das Fahrwerk weiß am besten, ob es gesessen hat. Wer scrubt, will gar nicht abdrücken
        public void Moment(string art, float g) { if (art == "abdruck") guete = g; else if (art == "scrub") scrub = true; }
        /// Aus Fahrwerk.Absprung, also vor Schritt(). tief = duckt sich noch
        public void Absprung(bool tief, float vy)
        {
            offen = false;
            bool quer = scrub;
            scrub = false;
            if (quer || vy < HOCH) return;
            if (tief && haelt && gehalten >= MINDESTENS) { offen = true; warten = 0; } // zu spät: Wie viel, zeigt erst das Loslassen
            else if (!tief && (haelt && gehalten >= MINDESTENS || seitLos < GENAU + WEIT)) { offen = true; warten = -1; }
        }
        /// Nach jedem Rechenschritt des Motorrads
        public void Schritt(bool tief, bool boden)
        {
            if (offen)
            {
                if (warten < 0) Sage(-Mathf.Clamp01((seitLos - GENAU) / WEIT));
                else if ((warten += Fahrwerk.DT) > WARTEN && !lernt) offen = false;
                else if (!tief || warten > WARTEN || boden) Sage(Mathf.Clamp(warten / WARTEN, .25f, 1));
            }
            if (tief && boden) { gehalten += Fahrwerk.DT; haelt = true; }
            else
            {
                if (haelt) { zuletzt = gehalten; seitLos = gehalten >= MINDESTENS ? 0 : 99; haelt = false; gehalten = 0; }
                seitLos += Fahrwerk.DT;
            }
            if (boden && !offen) guete = -1;
        }
        void Sage(float wo)
        {
            offen = false;
            ZuKurz = false;
            if (guete >= .75f) wo = 0;
            else if (guete >= 0 && Mathf.Abs(wo) < .15f)
            {
                if (seitLos <= KNAPP + Fahrwerk.DT) wo = .25f;
                else if (zuletzt < SPANNEN) ZuKurz = true;
                else wo = -.2f;
            }
            guete = -1;
            Urteil?.Invoke(wo);
        }
        /// Genau getroffen?
        public bool Sass(float urteil) => !ZuKurz && Mathf.Abs(urteil) < .15f;
    }
}
