using System.Collections;
using System.Collections.Generic;
using Spiele.Inselreiche.Regeln;
using UnityEngine;

namespace Spiele.Inselreiche
{
    /// <summary>Die Insel: Felder, Wald, Korn, Berge, Meer, Gebäude, Ritter, Grenzen, Markierungen und Bau-Hologramme.</summary>
    public sealed class Brett : MonoBehaviour
    {
        public static Brett Da { get; private set; }
        void Awake() { Da = this; }

        /// <summary>Baut die Insel aus dem Spielstand neu auf (sofort sichtbar).</summary>
        public void Baue(Spielstand s) { }
        /// <summary>Gleicht Besitzer, Gebäude und Ritter mit dem Spielstand ab, ohne die Landschaft neu zu bauen.</summary>
        public void Zeige(Spielstand s) { }
        /// <summary>Auftritt am Spielbeginn: Die Insel steigt als Hologramm aus der Seekarte und wird fest (etwa 6 s).</summary>
        public IEnumerator Entstehe() { yield break; }
        /// <summary>Spielt ein Ereignis ab (Bauen, Ritter, Eroberung, Ernte, verbranntes Feld). Unbekannte ignorieren. tempo 1 = normal, 3 = Rückblick.</summary>
        public IEnumerator Spiele(Ereignis e, float tempo) { yield break; }

        /// <summary>Oberfläche in der Feldmitte.</summary>
        public Vector3 Ort(int feld) => Vector3.zero;
        /// <summary>Feld unter dem Strahl, -1 = keins.</summary>
        public int FeldUnter(Ray strahl) => -1;
        /// <summary>Leuchtender Rand um diese Felder; leer = aus.</summary>
        public void Markiere(IEnumerable<int> felder, Color farbe) { }
        /// <summary>Feld unter der Maus hervorheben, -1 = keins.</summary>
        public void Zeiger(int feld) { }
        /// <summary>Bau-Hologramm an der Maus: was hier entstehen würde. feld = -1 blendet aus.</summary>
        public void Vorschau(Tat tat, int feld, int team) { }
        /// <summary>Leuchtender Bogenpfeil von Feld zu Feld (Ziehen oder Angriff). von = -1 blendet aus.</summary>
        public void Pfeil(int von, int nach, Color farbe) { }
    }
}
