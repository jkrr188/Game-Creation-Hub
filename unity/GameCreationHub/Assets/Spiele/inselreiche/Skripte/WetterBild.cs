using System.Collections;
using Spiele.Inselreiche.Regeln;
using UnityEngine;

namespace Spiele.Inselreiche
{
    /// <summary>Wetter und Tageszeit über der Insel: Licht, Wolken, Regen, Schnee, Sternschnuppen, Blitze, Nebel.</summary>
    public sealed class WetterBild : MonoBehaviour
    {
        public static WetterBild Da { get; private set; }
        void Awake() { Da = this; }

        /// <summary>Sofort umstellen.</summary>
        public void Setze(Wetter w) { }
        /// <summary>WetterWechsel und WetterGerufen: Wolken ziehen auf, Licht blendet über.</summary>
        public IEnumerator Spiele(Ereignis e, float tempo) { yield break; }
    }
}
