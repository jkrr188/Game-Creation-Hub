using System;
using System.Collections.Generic;
using Spiele.Meridian.Regeln;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spiele.Meridian
{
    /// <summary>Truppenmarken: kleine Münzen in Spielerfarbe an jedem Gebiet. Je Bild ändert sich nur der Ort, Texte und Bilder nur bei einer Änderung im Spiel.</summary>
    public sealed partial class Oberflaeche
    {
        sealed class Marke
        {
            public VisualElement anker, muenze, mond, bunker, haupt;
            public Label zahl;
            public int inhalt = -1;
            public Vector2 ort = new Vector2(-9999f, 0f);
            public bool an;
        }

        VisualElement markenGrund, markenWahl;
        readonly List<Marke> marken = new List<Marke>();
        int hervorgehoben = -1;

        void BaueMarken()
        {
            markenGrund = Kasten(wurzel, "marken aus");
        }

        void NeueMarke()
        {
            var m = new Marke { anker = Kasten(markenGrund, "marke aus") };
            m.anker.usageHints = UsageHints.DynamicTransform;
            m.muenze = Bild(m.anker, "MuenzeFrei", "muenze");
            m.zahl = Text(m.muenze, "", "fett muenzzahl");
            m.haupt = Bild(m.anker, "MarkeHaupt", "abzeichen abhaupt aus");
            m.bunker = Bild(m.anker, "MarkeBunker", "abzeichen abbunker aus");
            m.mond = Bild(m.anker, "MarkeMond", "abzeichen abmond aus");
            marken.Add(m);
        }

        /// <summary>Jedes Bild aufrufen: Truppenzahl an jedem Gebiet. ort = Welt-Ort, sichtbar = zur Kamera gewandt. s null blendet alles aus.</summary>
        public void Marken(Spielstand s, Func<int, Vector3> ort, Func<int, bool> sichtbar, Camera kamera)
        {
            if (!Bereit()) return;
            float w = wurzel.resolvedStyle.width, h = wurzel.resolvedStyle.height;
            bool zeigen = s != null && ort != null && kamera != null && w > 100f;
            if (zeigen != Sichtbar(markenGrund)) Zeige(markenGrund, zeigen);
            if (!zeigen) return;
            while (marken.Count < s.gebiete.Count) NeueMarke();
            for (int i = 0; i < marken.Count; i++)
            {
                Marke m = marken[i];
                bool an = i < s.gebiete.Count && (sichtbar == null || sichtbar(i));
                if (an)
                {
                    Gebiet g = s.gebiete[i];
                    int inhalt = g.besitzer + 1 + 8 * (s.Nacht(i) ? 1 : 0) + 16 * (g.bunker ? 1 : 0) + 32 * (g.hauptstadtVon >= 0 ? 1 : 0) + 64 * g.truppen;
                    if (inhalt != m.inhalt) Beschrifte(m, g, (inhalt & 8) != 0, inhalt);
                    Vector3 p = kamera.WorldToViewportPoint(ort(i));
                    an = p.z > 0f && p.x > -0.03f && p.x < 1.03f && p.y > -0.03f && p.y < 1.03f;
                    if (an)
                    {
                        var o = new Vector2(p.x * w, (1f - p.y) * h);
                        if (Mathf.Abs(o.x - m.ort.x) + Mathf.Abs(o.y - m.ort.y) > 0.15f) { m.ort = o; m.anker.style.translate = new Translate(o.x, o.y, 0f); }
                    }
                }
                if (an != m.an) { m.an = an; Zeige(m.anker, an); }
            }
        }

        static void Beschrifte(Marke m, Gebiet g, bool dunkel, int inhalt)
        {
            int alt = m.inhalt < 0 ? -9 : (m.inhalt & 7) - 1;
            m.inhalt = inhalt;
            if (alt != g.besitzer)
            {
                SetzeBild(m.muenze, g.besitzer < 0 ? "MuenzeFrei" : "Muenze" + g.besitzer);
                Klasse(m.zahl, "dunkel", g.besitzer < 0 || g.besitzer == 3);
            }
            Schreibe(m.zahl, g.truppen.ToString());
            Klasse(m.zahl, "lang", g.truppen > 99);
            Zeige(m.mond, dunkel);
            Zeige(m.bunker, g.bunker);
            Zeige(m.haupt, g.hauptstadtVon >= 0);
        }

        /// <summary>Marke betonen (Auswahl), -1 = keine.</summary>
        public void Hervorheben(int gebiet)
        {
            if (!Bereit() || gebiet == hervorgehoben) return;
            while (gebiet >= marken.Count) NeueMarke();
            if (hervorgehoben >= 0) Klasse(marken[hervorgehoben].anker, "wahlmarke", false);
            markenWahl?.RemoveFromHierarchy();
            hervorgehoben = gebiet;
            if (gebiet < 0) return;
            Marke m = marken[gebiet];
            Klasse(m.anker, "wahlmarke", true);
            m.anker.BringToFront();
            if (markenWahl == null) markenWahl = Bild(null, "MuenzeWahl", "markenwahl");
            m.anker.Insert(0, markenWahl);
        }
    }
}
