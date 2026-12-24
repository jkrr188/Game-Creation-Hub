using System.Collections.Generic;
using Kampf;
using UnityEngine;
using Brett = Kampf.Lage; // Motocross hat eine eigene Klasse „Lage“

namespace Rausch
{
    /// Trupps für die Straßenrausch-Einsätze: Straßenabschnitte besetzen, Angriffe aus den Seitenstraßen
    /// (games/strassenrausch/trupps.js). Zahlen wie im Original „wie gedacht“, Regler und Schwierigkeit rechnen obendrauf
    public static class Trupps
    {
        static float Z(Einsatz M) => (float)M.Zufall.NextDouble();

        /// Abschnitt besetzen, bevorzugt dicht hinter Autos. wach = sie erwarten den Spieler, ein Schwerer ist dabei
        public static int Besetze(Einsatz M, Karte.Abschnitt a, string tag, bool wach)
        {
            var fest = M.Karte.gegner.FindAll(g => g.gruppe == tag);
            var da = new List<Vector3>();
            int n = M.Staerke(5), steht = 0;
            for (int i = 0; i < n; i++)
            {
                string typ = wach && i == 1 ? "schwer" : i == 3 ? "sturm" : "soldat";
                float yaw = (wach ? 180 : 0) + (Z(M) - .5f) * (wach ? 50 : 100);
                Vector3? ort;
                if (i < fest.Count) (typ, ort, yaw) = (fest[i].typ, fest[i].ort, fest[i].yaw);
                else ort = M.Karte.Deckungsplatz(M.Zufall, a, wach ? .05f : .4f, wach ? .85f : 1, da);
                if (ort is not { } p) continue;
                da.Add(p);
                if (M.Stelle(new Aufstellung { typ = typ, ort = p, yaw = yaw, halten = true, trupp = tag, tag = tag })) steht++;
            }
            return steht;
        }

        /// Angriff: sammelt sich hinter den Hausecken um den Punkt, mindestens 18 m vom Spieler, weiß, wo er ist, und stürmt los.
        /// schwere = so viele Schwere vorneweg
        public static int Angriff(Einsatz M, Vector3 um, float n, string tag, int schwere = 0)
        {
            var k = M.Karte;
            var neben = System.Array.FindAll(k.laengs, x => Mathf.Abs(x - um.x) > 1);
            var spieler = Brett.spieler?.Koerper.position ?? k.start;
            int zahl = M.Staerke(n), steht = 0;
            for (int i = 0; i < zahl; i++)
            {
                var plaetze = new List<Vector3>();
                for (int t = 0; t < 24; t++)
                {
                    bool ecke = neben.Length > 0 && t % 2 == 1;
                    float x = ecke ? neben[M.Zufall.Next(neben.Length)] + (Z(M) - .5f) * 4 : um.x + (Z(M) < .5f ? -1 : 1) * (24 + Z(M) * 24);
                    float z = ecke ? um.z + (Z(M) < .5f ? -1 : 1) * (9 + Z(M) * 8) : um.z + (Z(M) - .5f) * 5;
                    x = Mathf.Clamp(x, k.grenze.min.x + 5, k.grenze.max.x - 5);
                    z = Mathf.Clamp(z, k.grenze.min.z + 5, k.grenze.max.z - 5);
                    var p = new Vector3(x, 0, z);
                    if (k.Frei(x, z) && Plaetze.Flach(p, spieler) > 18) plaetze.Add(p);
                }
                string typ = i < schwere ? "schwer" : i % 3 == 2 ? "sturm" : "soldat";
                steht += Plaetze.Trupp(M, tag, plaetze, 1, _ => typ); // nimmt einen verdeckten Platz, wenn es einen gibt
            }
            return steht;
        }
    }
}
