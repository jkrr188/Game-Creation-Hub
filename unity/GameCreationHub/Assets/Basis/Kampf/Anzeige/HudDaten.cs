using System.Collections.Generic;
using UnityEngine;

namespace Kampf
{
    /// Alles, was die Anzeige im Spiel zeigt. Nur Zahlen und Texte: So lässt sie sich auch ohne Szene zeichnen und prüfen
    public class HudDaten
    {
        public class Marke
        {
            /// Stelle im Bild (Einheiten der Anzeige). rand = liegt außerhalb und klebt am Bildrand, winkel zeigt dorthin
            public Vector2 ort;
            public string text;
            public float meter, winkel, blickNaehe;
            public bool rand, gegner;
            /// Zielt der Spieler durchs Visier? Dann weicht die Marke in Blickmitte ganz
            public float zielen01;
        }
        public struct Zielzeile { public string text, zahl; public bool fertig, verpasst, neben; }
        public struct Wunde { public float winkel, da; }

        // Waffe
        public string waffe = "", modus = "";
        public int magazin, magazinVoll = 1, reserve, granaten;
        public float zielen01, streuung;
        public bool fadenkreuz = true;
        // Körper
        public float leben01 = 1, ausdauer01 = 1, lebenZeigen;
        // Treffer: 1 → 0 ausklingend; art 0 Treffer · 1 Kopf · 2 ausgeschaltet
        public float trefferDa;
        public int trefferArt;
        public readonly List<Wunde> wunden = new();
        // Lage
        public float blick;
        public readonly List<(float richtung, bool gegner)> kompass = new();
        public readonly List<Marke> marken = new();
        public readonly List<Zielzeile> ziele = new();
        public float uhr = -1;
        public bool uhrRuhig;
        // Texte mit Einblendung 0…1
        public string funkWer, funkText, ruf, bannerTitel, bannerText, hinweis, meldung, benutzen, balkenText;
        public float funkDa, rufDa, bannerDa, hinweisDa, meldungDa;
        public float balken = -1;
    }
}
