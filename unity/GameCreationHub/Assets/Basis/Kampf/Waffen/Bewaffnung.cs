using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kampf
{
    /// Was der Spieler gerade mit der Waffe will (ein Bild lang gültig)
    public struct WaffenEingabe
    {
        /// feuer = gehalten, feuerNeu = in diesem Bild gedrückt; laden, modus, granate, messer = in diesem Bild gedrückt
        public bool feuer, feuerNeu, zielen, laden, modus, granate, messer;
        /// Platz 1…n, 0 = nichts; scroll = Schritte des Mausrads
        public int waehle, scroll;
        /// Blickbewegung dieses Bildes in Grad (x rechts, y hoch): für die Trägheit der Waffe
        public Vector2 blick;
    }

    /// Waffen des Spielers: Schusslogik, Munition, Rückstoß. Bild: EgoAnsicht
    public class Bewaffnung : MonoBehaviour
    {
        public WaffenWerte Aktiv { get; private set; }
        public int Magazin { get; private set; }
        public int Reserve { get; private set; }
        public int Granaten { get; private set; }
        public string Modus { get; private set; }
        public float Zielen01 { get; private set; }
        public float Streuung { get; private set; }
        public float Mobilitaet { get; private set; } = 1;
        public event Action<Treffer, bool> HatGetroffen;

        public void Starte(Camera augen, ISpieler spieler, IEnumerable<string> waffen, IDictionary<string, HashSet<string>> aufsaetze) { }
        public void Zeige(WaffenEingabe e, Vector3 tempo, bool boden, bool rennt, bool geduckt, float dt) { }
        public float Sichtfeld(float basis) => basis;
        public Vector2 Rueckstoss() => default;
        public void Munition(float anteil) { }
        public void Aufsatz(string waffe, string aufsatz, bool an) { }
        public void Tausche(IEnumerable<string> waffen) { }
        void Melde(Treffer t, bool tot) => HatGetroffen?.Invoke(t, tot);
    }
}
