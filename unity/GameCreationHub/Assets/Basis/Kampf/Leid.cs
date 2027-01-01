using System;
using UnityEngine;

namespace Kampf
{
    /// Heil · Verwundet = kämpft weiter, blutet, hinkt · AmBoden = kampfunfähig, lebt noch · Ergeben = Waffe weg, Hände oben · Tot
    public enum Leidstand { Heil, Verwundet, AmBoden, Ergeben, Tot }

    /// Gewicht der Gewalt: Gegner sterben nicht einfach, sie leiden, rufen, geben auf. Nur an, wenn ein Spiel es einschaltet (Häuserkampf);
    /// Nachtflut und Straßenrausch verhalten sich ohne das genau wie vorher
    public static class Leid
    {
        /// Schaltet Verwundete, Aufgeben und die Körperlagen ein. Setzt Haeuserkampf beim Start
        public static bool an;
        /// Gegner wechselt seinen Zustand (ruft die KI): wer, neu, letzter Treffer
        public static event Action<Gegner, Leidstand, Treffer> Gewechselt;
        public static void Wechselt(Gegner g, Leidstand s, in Treffer t) => Gewechselt?.Invoke(g, s, t);
        /// Laut eines Menschen: wer, art (schmerz · schrei · roecheln · wimmern · flehen · name · tod), Stärke 0…1. Ruft die KI, hört der Klang
        public static event Action<Gegner, string, float> Laut;
        public static void Gib(Gegner g, string art, float staerke) => Laut?.Invoke(g, art, staerke);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Anfang() { an = false; Leeren(); }
        /// Bei jeder neuen Szene, sonst bleiben alte Zuhörer hängen
        public static void Leeren() { Gewechselt = null; Laut = null; }
    }
}
