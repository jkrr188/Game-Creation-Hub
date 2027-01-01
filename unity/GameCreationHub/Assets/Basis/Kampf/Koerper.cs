using UnityEngine;

namespace Kampf
{
    /// Was die KI vom Körper will. Der Körper bewegt sich NICHT selbst: Die KI verschiebt transform, der Körper spielt dazu Schritte, Zielen, Treffer
    public abstract class Koerper : MonoBehaviour
    {
        /// soldat · schwer · sturm · schild · schuetze (gegner.json „typen“), später auch infiziert
        public string typ;
        public abstract Transform Muendung { get; } public abstract Transform Kopf { get; }
        /// Je Bild: Weltgeschwindigkeit, Zielpunkt oder null, 0 steht … 1 hockt, −1 links … 1 rechts aus der Deckung gelehnt
        public abstract void Bewege(Vector3 tempo, Vector3? ziel, float hocke, float lehnen);
        public abstract void Schuss(); public abstract void Lade(float sekunden); public abstract void Wirf(float sekunden); public abstract void Zuck(in Treffer t);
        /// blind = über den Kopf aus der Deckung feuern; blitz = Glas des Scharfschützen leuchtet (0…1); offen = Schild zur Seite (0…1)
        public abstract void Setze(float blind, float blitz, float offen);
        /// Schild bricht (Teil fällt ab)
        public abstract void SchildWeg();
        /// Ragdoll mit Wucht; Trefferzonen werden abgeschaltet
        public abstract void Stirb(in Treffer t);
        // ---------- Nur mit Menschen (menschen.json), sonst nie gerufen ----------
        /// Waffe (und Schild) fallen, er kniet mit erhobenen Händen und zittert. Danach läuft Bewege weiter
        public virtual void Ergib() { }
        /// Nach Stirb: Er liegt noch sekunden lang, atmet schwer, bewegt Arm und Kopf. Danach still
        public virtual void Ringe(float sekunden) { }
        /// Beendet das Ringen sofort (Gnadenschuss, verblutet, verbunden)
        public virtual void Still() { }
        /// Brust der liegenden Figur: Hier hängen Blutlache, Handy und der Kasten, den Kugeln treffen
        public virtual Transform Brust => transform;
    }
}
