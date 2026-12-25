using UnityEngine;

namespace Mx
{
    /// Die Sturmfront: eine Staubwand, die dem Spieler auf der Strecke folgt. Nur Rechnung, das Bild macht FrontBild.
    /// Warum keine Lawine: Die Waldheide liegt im Abendlicht ohne Schnee und ohne hohen Hang. Eine Staubwand passt zum trockenen Boden
    public class Front
    {
        public const float VORSPRUNG = 75, NAH = 80;
        /// Ort in Metern wie Fahrwerk.prog, Abstand zum Spieler, kleinster Abstand bisher
        public float s, abstand, knapp;
        readonly float tempo;

        public Front(float tempo) => this.tempo = tempo;
        public void Neustart(float prog) { s = prog - VORSPRUNG; abstand = knapp = VORSPRUNG; }
        /// 0 = weit weg … 1 = gleich hat sie dich
        public float Naehe => Mathf.Clamp01(1 - abstand / NAH);

        /// Läuft mit Grundtempo, zieht bei großem Vorsprung an und lässt nach einem Sturz etwas Luft
        public void Schritt(float prog, bool sturz)
        {
            float zug = Mathf.Clamp((prog - s - VORSPRUNG) * .25f, -4, 10);
            s += (tempo + zug) * (sturz ? .7f : 1) * Fahrwerk.DT;
            abstand = prog - s;
            knapp = Mathf.Min(knapp, abstand);
        }
        public bool Hat => abstand <= 2;
    }
}
