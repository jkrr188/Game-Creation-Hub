using System;
using UnityEngine;

namespace Kampf
{
    public abstract class Gegner : MonoBehaviour, ITreffbar
    {
        public string typ, tag2; public Koerper koerper;
        public Seite Seite => Seite.Gegner; public abstract bool Lebt { get; } public abstract float Treffe(in Treffer t); public abstract void Alarm(Vector3 ort);
        /// Zustand für Klang, Blut, Anzeige. Kampffaehig = zählt noch als Gegner (Ziele, Zielhilfe, Testspieler)
        public virtual Leidstand Leidstand => Lebt ? Leidstand.Heil : Leidstand.Tot; public bool Kampffaehig => Leidstand is Leidstand.Heil or Leidstand.Verwundet;
        /// Setzt die KI ein: Kampf.Gegner.Stelle(new Aufstellung { … })
        public static Func<Aufstellung, Gegner> Stelle;
    }
}
