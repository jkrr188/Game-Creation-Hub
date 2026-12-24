using UnityEngine;

namespace Stil
{
    /// Retro-Rahmen für IMGUI-Anzeigen: Pixelschrift, eckige Kästen, Balken aus Segmenten. Maße in groben Bildpunkten, passend zum Bild dahinter.
    ///   void OnGUI() { if (!Anzeige.An) { /* normale Anzeige */ return; }
    ///                  Anzeige.Text(new Rect(8, Anzeige.Hoehe - 30, 120, 20), "24 / 90", Anzeige.KNOCHEN, 2); }
    /// Eigene GUIStyles können Anzeige.Schrift benutzen: scharf nur bei Vielfachen von 10 Bildpunkten Schriftgröße.
    public static class Anzeige
    {
        public static readonly Color KNOCHEN = new Color32(240, 234, 214, 255), GELB = new Color32(255, 192, 33, 255), GRUEN = new Color32(127, 214, 74, 255), ROT = new Color32(255, 77, 58, 255);
        static readonly Color KASTEN = new Color32(14, 16, 18, 209), HELL = new Color32(141, 138, 124, 255), DUNKEL = new Color32(53, 54, 47, 255);

        public static bool An => Schalter.IstRetro;
        public static Font Schrift => Schalter.Da ? Schalter.Da.schrift : null;
        /// Kantenlänge eines groben Bildpunkts auf dem Schirm
        public static int Punkt => BildPass.Kante(Screen.height, Schalter.Da ? Schalter.Da.zeilen : 360);
        public static float Breite => Screen.width / (float)Punkt;
        public static float Hoehe => Screen.height / (float)Punkt;

        static readonly GUIStyle[] stile = new GUIStyle[5];
        /// Schrift mit 10 × groesse groben Bildpunkten Höhe
        public static GUIStyle Stil(int groesse, TextAnchor wo = TextAnchor.UpperLeft)
        {
            groesse = Mathf.Clamp(groesse, 1, 4);
            var s = stile[groesse] ??= new GUIStyle { wordWrap = false, clipping = TextClipping.Overflow, richText = false };
            s.font = Schrift; s.fontSize = 10 * groesse * Punkt; s.alignment = wo;
            return s;
        }

        /// Von groben auf echte Bildpunkte, auf ganze gerundet
        public static Rect Echt(Rect r)
        {
            int p = Punkt;
            return new Rect(Mathf.Round(r.x) * p, Mathf.Round(r.y) * p, Mathf.Round(r.width) * p, Mathf.Round(r.height) * p);
        }
        public static void Flaeche(Rect r, Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            var alt = GUI.color; GUI.color = c; GUI.DrawTexture(Echt(r), Texture2D.whiteTexture); GUI.color = alt;
        }

        /// Text mit harter schwarzer Kante, auf jedem Hintergrund lesbar
        public static void Text(Rect r, string text, Color farbe, int groesse = 1, TextAnchor wo = TextAnchor.UpperLeft)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(text)) return;
            var s = Stil(groesse, wo); var e = Echt(r); int p = Punkt;
            s.normal.textColor = new Color(0, 0, 0, farbe.a);
            GUI.Label(new Rect(e.x + p, e.y, e.width, e.height), text, s);
            GUI.Label(new Rect(e.x - p, e.y, e.width, e.height), text, s);
            GUI.Label(new Rect(e.x, e.y + p, e.width, e.height), text, s);
            GUI.Label(new Rect(e.x, e.y - p, e.width, e.height), text, s);
            s.normal.textColor = farbe;
            GUI.Label(e, text, s);
        }

        /// Kasten mit heller Kante links oben und dunkler rechts unten
        public static void Kasten(Rect r)
        {
            Flaeche(r, KASTEN);
            Flaeche(new Rect(r.x, r.y, r.width, 1), HELL); Flaeche(new Rect(r.x, r.y, 1, r.height), HELL);
            Flaeche(new Rect(r.x, r.yMax - 1, r.width, 1), DUNKEL); Flaeche(new Rect(r.xMax - 1, r.y, 1, r.height), DUNKEL);
        }

        /// Balken aus Segmenten (6 Punkte voll, 2 Punkte Lücke), anteil 0…1
        public static void Balken(Rect r, float anteil, Color farbe)
        {
            Flaeche(new Rect(r.x - 1, r.y - 1, r.width + 2, r.height + 2), Color.black);
            float voll = Mathf.Round(r.width * Mathf.Clamp01(anteil));
            for (float x = 0; x < r.width; x += 8)
            {
                float b = Mathf.Min(6, r.width - x), an = Mathf.Clamp(voll - x, 0, b);
                if (an > 0) Flaeche(new Rect(r.x + x, r.y, an, r.height), farbe);
                if (an < b) Flaeche(new Rect(r.x + x + an, r.y, b - an, r.height), new Color(farbe.r * .28f, farbe.g * .28f, farbe.b * .28f, 1));
            }
        }

        /// Fadenkreuz aus ganzen Punkten; luecke = Abstand von der Mitte (Streuung)
        public static void Fadenkreuz(float luecke, Color farbe)
        {
            float x = Mathf.Floor(Breite / 2), y = Mathf.Floor(Hoehe / 2); luecke = Mathf.Max(2, Mathf.Round(luecke));
            foreach (var r in new[] { new Rect(x - luecke - 5, y, 5, 1), new Rect(x + luecke + 1, y, 5, 1), new Rect(x, y - luecke - 5, 1, 5), new Rect(x, y + luecke + 1, 1, 5) })
            {
                Flaeche(new Rect(r.x - 1, r.y - 1, r.width + 2, r.height + 2), new Color(0, 0, 0, .75f)); Flaeche(r, farbe);
            }
            Flaeche(new Rect(x, y, 1, 1), farbe);
        }
    }
}
