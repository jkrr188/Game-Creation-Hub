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
        /// Körperlage nach einer Verwundung (nur wenn Leid.an): hinkt, liegt und hält sich die Wunde, kniet mit erhobenen Händen. wo = getroffene Zone
        public virtual void Zustand(Leidstand s, Zone wo) { }
        /// Ragdoll mit Wucht; Trefferzonen werden abgeschaltet
        public abstract void Stirb(in Treffer t);
    }
}
