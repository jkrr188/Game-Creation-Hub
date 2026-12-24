using UnityEngine;

namespace Kampf
{
    /// Was der Spieler gerade mit der Waffe will (ein Bild lang gültig)
    public struct WaffenEingabe
    {
        /// feuer = gehalten, feuerNeu = in diesem Bild gedrückt; laden, modus, granate, messer = in diesem Bild gedrückt
        public bool feuer,
            feuerNeu,
            zielen,
            laden,
            modus,
            granate,
            messer;

        /// Platz 1…n, 0 = nichts; scroll = Schritte des Mausrads
        public int waehle,
            scroll;

        /// Blickbewegung dieses Bildes in Grad (x rechts, y hoch): für die Trägheit der Waffe
        public Vector2 blick;
    }
}
