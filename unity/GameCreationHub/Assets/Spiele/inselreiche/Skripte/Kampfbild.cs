using System;
using System.Collections;
using Spiele.Inselreiche.Regeln;
using UnityEngine;

namespace Spiele.Inselreiche
{
    /// <summary>Schlacht als Hologramm über dem Feld, dazu echte Würfel, die über den Tisch rollen.</summary>
    public sealed class Kampfbild : MonoBehaviour
    {
        public static Kampfbild Da { get; private set; }
        void Awake() { Da = this; }

        /// <summary>
        /// Spielt Kampf, DrachenKampf und BlitzSchlag ab: Hologramm auf, Angreifer würfelt, wartet auf warteAbwehr (darf null sein),
        /// Verteidiger würfelt, Ergebnis, Verluste, Hologramm zu. seite = Team, das gerade auf den Bildschirm schaut (0 = von Süden).
        /// </summary>
        public IEnumerator Spiele(Ereignis e, int seite, float tempo, Func<IEnumerator> warteAbwehr) { yield break; }
    }
}
