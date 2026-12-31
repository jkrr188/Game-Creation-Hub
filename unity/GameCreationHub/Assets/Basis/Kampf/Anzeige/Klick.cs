using UnityEngine;

namespace Kampf
{
    /// Maus für Oberflächen, die ohne Bedienung zeichnen und GUI.matrix benutzen: Ersatz für GUI.Button, GUI.HorizontalSlider und Event.mousePosition.
    /// Die treffen unter Linux daneben, wenn das Spiel kleiner rechnet als der Monitor (Grund steht bei Bedienung.Zeiger)
    public static class Klick
    {
        static Vector2 unten;
        static Rect gegriffen;

        /// Ort der Maus in den Einheiten, in denen gerade gezeichnet wird (GUI.matrix)
        public static Vector2 Ort => UnityEngine.InputSystem.Mouse.current == null ? Event.current.mousePosition : (Vector2)GUI.matrix.inverse.MultiplyPoint3x4(Bedienung.Zeiger);
        public static bool Drauf(Rect r) => r.Contains(Ort);

        /// true beim Loslassen, wenn auch das Drücken in diesem Feld war. Liegen Felder übereinander, bekommt es das zuerst gezeichnete
        public static bool Auf(Rect r)
        {
            var e = Event.current;
            if (e.button != 0) return false;
            if (e.type == EventType.MouseDown) unten = Ort;
            if (e.type != EventType.MouseUp || !Drauf(r) || !r.Contains(unten)) return false;
            e.Use();
            return true;
        }
        /// Sieht aus wie GUI.HorizontalSlider. Einmal gegriffen, folgt er der Maus auch neben der Bahn
        public static float Schieber(Rect r, float wert, float min, float max)
        {
            const float RAND = 6; // halber Knopf: So weit reicht der Weg nicht bis an die Enden
            var e = Event.current;
            if (e.type == EventType.Repaint) GUI.HorizontalSlider(r, wert, min, max);
            if (e.button != 0) return wert;
            if (e.type == EventType.MouseUp) { if (gegriffen == r) gegriffen = default; return wert; }
            if (e.type == EventType.MouseDown && Drauf(r))
            {
                gegriffen = r;
                unten = Ort; // sonst zählte beim Loslassen ein Knopf, den man davor gedrückt hatte
            }
            else if (e.type != EventType.MouseDrag || gegriffen != r) return wert;
            return Mathf.Lerp(min, max, Mathf.InverseLerp(r.x + RAND, r.xMax - RAND, Ort.x));
        }
    }
}
