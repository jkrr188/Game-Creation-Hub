using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kampf
{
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
