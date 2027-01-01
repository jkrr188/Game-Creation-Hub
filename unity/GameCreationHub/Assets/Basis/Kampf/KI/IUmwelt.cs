using UnityEngine;

namespace Kampf
{
    /// Was die Entscheidung von der Welt wissen muss. In Unity: NavMesh und Physics (UnityUmwelt), im Test: Raster und Quader
    public interface IUmwelt
    {
        /// Freie Linie (nur die feste Welt hält auf)
        bool Sicht(Vector3 a, Vector3 b);
        /// Weg am Boden, Ecken samt Ziel in ecken. false = kein Weg
        bool Weg(Vector3 von, Vector3 zu, Vector3[] ecken, out int zahl);
        /// Geradeaus am Boden: true = vorher zu Ende; ort = so weit kommt man, normale = weg von der Kante
        bool Rand(Vector3 von, Vector3 zu, out Vector3 ort, out Vector3 normale);
        /// Nächster begehbarer Platz
        bool Boden(Vector3 p, float weite, out Vector3 ort);
        /// Höhe des Bodens unter p
        float Hoehe(Vector3 p);
    }

    /// Was der Kopf vom Körper verlangt
    public interface IAusfuehrung
    {
        /// scharf = diese Kugel soll treffen; sonst geht sie an ziel vorbei, das schon verschoben ist
        void Schiesse(Hirn wer, Vector3 von, Vector3 ziel, bool scharf);
        void HoltAus(Hirn wer, float sekunden);
        void Wirf(Hirn wer, Vector3 von, Vector3 tempo);
        void Lade(Hirn wer, float sekunden);
        void Rufe(Hirn wer, string art, string text);
        /// Schmerz, Röcheln, Flehen … (Arten in Leid.Laut), nur mit Leid.an
        void Laut(Hirn wer, string art, float staerke);
    }

    /// So sehen Gegner den Spieler (ort = Füße)
    public struct SpielerBild { public Vector3 ort, auge, tempo; public bool geduckt, lebt; }
}
