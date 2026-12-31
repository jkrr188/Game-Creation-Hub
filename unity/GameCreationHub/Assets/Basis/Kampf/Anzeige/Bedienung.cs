using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kampf
{
    /// Knöpfe und Schieber für die Menüs: Maus, Pfeiltasten und Gamepad benutzen dieselben Felder
    public static class Bedienung
    {
        static readonly List<Rect> jetzt = new(), bereit = new();
        static int fokus = -1, zaehlt;
        static bool mitTasten = true, druecken;
        static float schub;
        static Vector2 maus, letzteMaus, unten;
        /// Zuletzt kam die Maus zum Zug, nicht Tasten oder Gamepad: Dann wählt eine neue Seite nichts von selbst vor
        public static bool MitMaus => !mitTasten;
        /// Ort der Maus in Einheiten des Zeichners
        public static Vector2 Maus => maus;
        /// Mit Tasten gewähltes Feld in der Reihenfolge des Zeichnens, −1 = die Maus wählt
        public static int Fokus { get => mitTasten ? fokus : -1; set { fokus = value; mitTasten = true; } }
        static bool losgelassen, gezogen;

        /// Ort der Maus in Bildpunkten des Spiels, y nach unten. Nicht Event.mousePosition: Rechnet das Spiel kleiner als der Monitor
        /// (1920 × 1080 im Vollbild auf 2560 × 1440), verrechnet Unity unter Linux den Ort beim Klicken doppelt. „Karriere“ geklickt, „Regler“ ging auf
        public static Vector2 Zeiger => Mouse.current is { } m ? new Vector2(m.position.ReadValue().x, Screen.height - m.position.ReadValue().y) : Event.current.mousePosition;
        /// Am Anfang von OnGUI, nach Zeichner.Beginne
        public static void Beginne()
        {
            var e = Event.current;
            maus = Zeiger / Zeichner.S;
            zaehlt = 0;
            losgelassen = gezogen = false;
            if (e.type == EventType.MouseDown && e.button == 0) { unten = maus; gezogen = true; }
            if (e.type == EventType.MouseDrag && e.button == 0) gezogen = true;
            if (e.type == EventType.MouseUp && e.button == 0) losgelassen = true;
            if ((maus - letzteMaus).sqrMagnitude > 9)
            {   // Erst über einem Feld übernimmt die Maus. Ein Stups daneben löschte sonst die Auswahl, und Enter täte nichts mehr
                letzteMaus = maus;
                if (UnterMaus >= 0) mitTasten = false;
            }
            jetzt.Clear();
        }
        /// Am Ende von OnGUI
        public static void Beende()
        {
            if (Event.current.type != EventType.Repaint) return;
            bereit.Clear();
            bereit.AddRange(jetzt);
            druecken = false;
            schub = 0;
            if (fokus >= bereit.Count) fokus = bereit.Count - 1;
        }
        /// Neue Seite: Der erste Knopf ist gewählt, sobald jemand Tasten benutzt
        public static void Leere() { fokus = -1; druecken = false; schub = 0; bereit.Clear(); }

        static bool Feld(Rect r, out bool hell)
        {
            int nr = zaehlt++;
            jetzt.Add(r);
            hell = mitTasten ? nr == fokus : r.Contains(maus);
            return hell;
        }
        /// true, wenn der Knopf gerade ausgelöst wurde. hell = Maus darüber oder mit Tasten gewählt
        public static bool Knopf(Rect r, out bool hell)
        {
            Feld(r, out hell);
            if (losgelassen && r.Contains(maus) && r.Contains(unten)) { Event.current.Use(); losgelassen = mitTasten = false; return true; }
            if (!druecken || !mitTasten || !hell || Event.current.type != EventType.Repaint) return false;
            druecken = false;
            return true;
        }
        /// Schieber 0…1
        public static float Schieber(Rect r, float v, out bool hell)
        {
            var greif = new Rect(r.x - 12, r.y - 16, r.width + 24, r.height + 32);
            Feld(greif, out hell);
            if (gezogen && greif.Contains(unten)) return Mathf.Clamp01((maus.x - r.x) / r.width);
            if (mitTasten && hell && schub != 0 && Event.current.type == EventType.Repaint) { v = Mathf.Clamp01(v + schub * .05f); schub = 0; }
            return v;
        }

        /// Pfeiltasten oder Steuerkreuz: zum nächsten Feld in dieser Richtung (y nach unten)
        public static void Bewege(int dx, int dy)
        {
            if (bereit.Count == 0) return;
            if (!mitTasten || fokus < 0 || fokus >= bereit.Count) { mitTasten = true; if (fokus < 0 || fokus >= bereit.Count) fokus = 0; return; }
            if (dx != 0) schub = dx;
            var von = bereit[fokus].center;
            int best = -1;
            float note = float.MaxValue;
            for (int i = 0; i < bereit.Count; i++)
            {
                var w = bereit[i].center - von;
                float vor = w.x * dx + w.y * dy, quer = Mathf.Abs(w.x * dy) + Mathf.Abs(w.y * dx);
                if (i == fokus || vor < 8) continue;
                if (dx != 0 && quer > 60) continue; // seitlich nur in derselben Reihe
                float n = vor + quer * 1.6f;
                if (n < note) { note = n; best = i; }
            }
            if (best >= 0) fokus = best;
        }
        public static void Druecke()
        {
            if (!mitTasten)
            {   // Enter löst aus, was unter der Maus hell ist. Ist nichts hell, zeigt es erst die Auswahl, statt blind etwas auszulösen
                int nr = UnterMaus;
                if (nr < 0) { Bewege(0, 1); return; }
                fokus = nr;
                mitTasten = true;
            }
            if (fokus >= 0) druecken = true;
        }
        static int UnterMaus => bereit.FindIndex(r => r.Contains(maus));
    }
}
