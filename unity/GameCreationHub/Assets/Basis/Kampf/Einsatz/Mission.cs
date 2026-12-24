using UnityEngine;

namespace Kampf
{
    /// Eine Mission: was sie in die Welt stellt und was passiert, wenn ein Ziel an die Reihe kommt.
    /// Texte, Ziele und Sollwerte stehen in missionen.json. Neue Mission = neue Klasse + Zeile in Kampagne.klassen.
    public abstract class Mission
    {
        /// Szene der Mission, null = die offene
        public virtual string Szene => null;
        /// Merkorte, Ringe und Gegner anlegen, die von Anfang an da sind. Beim Fortsetzen (M.Fortgesetzt) nur, was dann noch zählt
        public abstract void Aufbau(Einsatz M);
        /// Läuft, sobald das Ziel aktiv wird
        public virtual void Phase(string ziel, Einsatz M) { }
        /// Jeden Schritt, für eigene Regeln
        public virtual void Schritt(Einsatz M, float dt) { }
    }
}
