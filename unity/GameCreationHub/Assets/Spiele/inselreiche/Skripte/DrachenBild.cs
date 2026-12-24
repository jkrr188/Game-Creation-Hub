using System.Collections;
using Spiele.Inselreiche.Regeln;
using UnityEngine;

namespace Spiele.Inselreiche
{
    /// <summary>Der Drache auf dem Berg: schläft, grollt bei steigender Glut, fliegt los und speit Feuer.</summary>
    public sealed class DrachenBild : MonoBehaviour
    {
        public static DrachenBild Da { get; private set; }
        void Awake() { Da = this; }

        /// <summary>Setzt den Drachen schlafend auf den Berg. herr = Team, dem er folgt, -1 = wild. glut 0 bis Zahlen.GlutVoll.</summary>
        public void Zeige(int glut, int herr) { }
        /// <summary>GlutSteigt, HornGeblasen, DracheErwacht, FeldVerbrannt (Flug und Feuerstoß auf e.feld), DracheGezaehmt. Rest ignorieren.</summary>
        public IEnumerator Spiele(Ereignis e, float tempo) { yield break; }
        /// <summary>Fliegt im Auftritt einmal um die Insel und legt sich schlafen (etwa 5 s).</summary>
        public IEnumerator Auftritt() { yield break; }
    }
}
