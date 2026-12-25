using System;
using UnityEngine;

namespace Stil
{
    /// Schwarzes Bild, solange Stil.Schalter umräumt. Ohne Arbeit (Vorwärmen beim Laden) bleibt es stehen, bis Schalter es wegnimmt.
    /// Mit Arbeit läuft je Bild ein Stück davon, danach blendet es auf. Die Arbeit hängt am Zeichnen und nicht an Update:
    /// So läuft sie auch in der Pause zu Ende und wenn F8 das Spiel mitten im Wechsel anhält.
    public class Vorhang : MonoBehaviour
    {
        const float BLENDE = .12f;
        Func<bool> arbeit;
        /// So viele Bilder bleibt es nach der Arbeit noch zu, bis der GPU-Zeichner die neuen Stoffe übernommen hat
        int nachlauf;
        float auf = -1, zu;
        /// Schon auf dem Weg hinaus, für einen neuen Wechsel nicht mehr zu gebrauchen
        public bool Weg { get; private set; }

        /// Vorhang zu. stueck läuft einmal je Bild und meldet, ob noch etwas zu tun ist
        public void Zu(Func<bool> stueck) { arbeit = stueck; nachlauf = 2; auf = -1; zu = Time.realtimeSinceStartup; }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            float deckung = auf < 0 ? 1 : 1 - (Time.unscaledTime - auf) / BLENDE;
            if (deckung <= 0) { Weg = true; Destroy(this); return; }
            GUI.depth = -1000; GUI.color = new Color(0, 0, 0, deckung);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            if (auf >= 0) return;
            if (arbeit != null) Arbeite();
            else if (nachlauf > 0 && --nachlauf == 0) { auf = Time.unscaledTime; Debug.Log($"STIL {Schalter.Aktuell}: {(Time.realtimeSinceStartup - zu) * 1000:0} ms schwarz"); }
        }
        void Arbeite()
        {
            bool weiter = false;
            // Ein Fehler darf das Bild nicht für immer schwarz lassen
            try { weiter = arbeit(); }
            catch (Exception e) { Debug.LogException(e); }
            if (!weiter) arbeit = null;
        }
    }
}
