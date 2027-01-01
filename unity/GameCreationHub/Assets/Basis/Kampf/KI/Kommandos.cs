using System;
using UnityEngine;

namespace Kampf
{
    /// Zurufe der Gegner. Klang und Untertitel macht der Einsatz: Kommandos.Ruf += (wer, art, text, ort) => …
    /// art: kontakt · feuer · flanke · vor · halten · granate · weg · laden · mann · weglos · frei · schild · ergibt (nur mit Menschen: gibt auf)
    public static class Kommandos
    {
        public static event Action<Gegner, string, string, Vector3> Ruf;
        public static void Rufe(Gegner wer, string art, string text, Vector3 ort) => Ruf?.Invoke(wer, art, text, ort);
        /// Am Ende einer Szene (ruft Regie auf)
        public static void Leeren() => Ruf = null;
    }
}
