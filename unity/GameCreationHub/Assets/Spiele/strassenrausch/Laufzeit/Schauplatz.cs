using Kampf;
using UnityEngine;

namespace Rausch
{
    /// Szenen und Orte, die sich die drei Einsätze teilen
    public static class Schauplatz
    {
        public const string ORDNER = "Assets/Spiele/strassenrausch/", S1 = ORDNER + "S1.unity", S2 = ORDNER + "S2.unity", S3 = ORDNER + "S3.unity";

        /// Ende der Straße, auf der der Spieler startet
        public static Vector3 Nordende(Einsatz M)
        {
            var teile = M.Karte.Abschnitte(M.Karte.start.x);
            return teile.Count > 0 ? new Vector3(teile[^1].x, 0, teile[^1].z1 + M.Karte.halb) : new Vector3(M.Karte.start.x, 0, M.Karte.grenze.max.z - 6);
        }
    }
}
