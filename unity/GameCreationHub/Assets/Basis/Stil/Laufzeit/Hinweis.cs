using UnityEngine;

namespace Stil
{
    /// Zeigt, welcher Stil läuft und dass T ihn wechselt. Schalter blendet ihn ein: kurz nach dem Start, nach jedem Wechsel und in Menüs
    public class Hinweis : MonoBehaviour
    {
        static readonly Color GRUND = new(.07f, .07f, .08f, .62f), PAPIER = new(.97f, .96f, .93f), TASTE = new(.07f, .07f, .08f);
        /// Setzt Schalter je Bild: Menü oder Pause ist offen. Solange F8 das Spiel anhält, bleibt der Hinweis so an seinem Platz
        public bool unten;
        GUIStyle schrift;

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            schrift ??= new GUIStyle { font = Resources.Load<Font>("Schrift/Aileron-SemiBold"), alignment = TextAnchor.MiddleLeft, wordWrap = false };
            float e = Screen.height / 1080f;
            schrift.fontSize = Mathf.RoundToInt(20 * e);
            var text = new GUIContent("Stil: " + Schalter.Name(Schalter.Aktuell));
            float breit = schrift.CalcSize(text).x + 68 * e, hoch = 44 * e;
            // In Menüs unten rechts, beim Spielen links in der Mitte: Dort haben die Spiele nichts stehen
            var r = unten ? new Rect(Screen.width - breit - 28 * e, Screen.height - hoch - 24 * e, breit, hoch) : new Rect(28 * e, (Screen.height - hoch) / 2, breit, hoch);
            GUI.depth = -50;
            Flaeche(r, GRUND);
            var taste = new Rect(r.x + 10 * e, r.y + 9 * e, 26 * e, 26 * e);
            Flaeche(taste, PAPIER);
            schrift.alignment = TextAnchor.MiddleCenter;
            schrift.normal.textColor = TASTE;
            GUI.Label(taste, "T", schrift);
            schrift.alignment = TextAnchor.MiddleLeft;
            schrift.normal.textColor = PAPIER;
            GUI.Label(new Rect(taste.xMax + 14 * e, r.y, breit, hoch), text, schrift);
        }
        static void Flaeche(Rect r, Color c)
        {
            var alt = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = alt;
        }
    }
}
