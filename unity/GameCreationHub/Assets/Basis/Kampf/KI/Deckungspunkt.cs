using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kampf
{
    /// Platz hinter einem Block. normale zeigt vom Block weg (dorthin, wo der Gegner steht)
    [Serializable]
    public class Deckungspunkt
    {
        public Vector3 ort, normale;
        /// Hierhin tritt er zum Schießen heraus (bei niedriger Deckung derselbe Ort: Er steht nur auf)
        public Vector3 heraus;
        /// Höhe des Blocks in Metern; unter 1,7 m muss er sich dahinter hinknien
        public float hoehe;
        /// 0 = über die Kante schießen · −1/1 = links/rechts an der Ecke herauslehnen (aus Sicht des Gegners)
        public int seite;
        public bool Knien => hoehe < 1.7f;

        [NonSerialized] public Hirn besetzt;
        [NonSerialized] public float gesperrtBis;
    }

    /// Ein Hindernis als gedrehter Quader: ort = Mitte der Unterseite, yaw in Grad
    public struct Block { public Vector3 ort; public float breite, hoehe, tiefe, yaw; }

    /// Alle Deckungspunkte einer Szene mit Raster (Zellen 8 m), damit die Suche nur die Umgebung ansieht
    public class DeckungsRaster
    {
        const float ZELLE = 8;
        /// Darunter schießt er über die Kante, darüber seitlich an der Ecke vorbei
        const float UEBER = 1.27f;
        public readonly List<Deckungspunkt> alle = new();
        readonly Dictionary<long, List<Deckungspunkt>> zellen = new();
        static readonly List<Deckungspunkt> LEER = new();

        static long Schluessel(int x, int z) => ((long)x << 32) ^ (uint)z;
        public static int Zelle(float v) => Mathf.FloorToInt(v / ZELLE);
        public List<Deckungspunkt> In(int x, int z) => zellen.TryGetValue(Schluessel(x, z), out var l) ? l : LEER;

        public void Fuelle(IEnumerable<Deckungspunkt> punkte)
        {
            alle.Clear();
            zellen.Clear();
            foreach (var p in punkte)
            {
                alle.Add(p);
                long k = Schluessel(Zelle(p.ort.x), Zelle(p.ort.z));
                if (!zellen.TryGetValue(k, out var l)) zellen[k] = l = new List<Deckungspunkt>();
                l.Add(p);
            }
        }

        /// Punkte rund um einen Block. boden prüft, ob dort jemand stehen kann, und liefert den genauen Platz am Boden
        public static void Sammle(Block b, Func<Vector3, Vector3?> boden, List<Deckungspunkt> aus)
        {
            if (b.hoehe < .7f || b.breite < .4f && b.tiefe < .4f) return;
            float w = b.yaw * Mathf.Deg2Rad;
            var rechts = new Vector3(Mathf.Cos(w), 0, -Mathf.Sin(w));
            var vorn = new Vector3(Mathf.Sin(w), 0, Mathf.Cos(w));
            for (int s = 0; s < 4; s++)
            {
                bool laengs = s < 2;
                float zeichen = s % 2 == 0 ? 1 : -1;
                var n = (laengs ? vorn : rechts) * zeichen;
                var t = laengs ? rechts : vorn;
                float ab = (laengs ? b.tiefe : b.breite) / 2 + .55f, halb = (laengs ? b.breite : b.tiefe) / 2;
                if (b.hoehe <= UEBER)
                {
                    int zahl = Mathf.Max(1, Mathf.FloorToInt(halb * 2 / 1.6f));
                    for (int i = 0; i < zahl; i++) Setze(b, n, b.ort + n * ab + t * ((i + .5f) / zahl * 2 - 1) * halb, 0, default, boden, aus);
                    continue;
                }
                if (halb < .45f) continue;
                for (int e = -1; e <= 1; e += 2)
                {
                    // Wer hinter dem Block steht, schaut gegen die Normale; rechts von ihm liegt dann (−n) quer
                    var raus = t * e;
                    int seite = raus.x * -n.z + raus.z * n.x > 0 ? 1 : -1;
                    var p = b.ort + n * ab + raus * (halb - .35f);
                    Setze(b, n, p, seite, b.ort + n * ab + raus * (halb + .5f), boden, aus);
                }
            }
        }

        static void Setze(Block b, Vector3 n, Vector3 p, int seite, Vector3 heraus, Func<Vector3, Vector3?> boden, List<Deckungspunkt> aus)
        {
            var fest = boden(p);
            if (fest == null) return;
            var h = seite == 0 ? fest : boden(heraus);
            if (h == null) return;
            foreach (var q in aus) if (q.normale.x * n.x + q.normale.z * n.z > .7f && Taktik.Flach(q.ort, fest.Value) < .8f) return;
            aus.Add(new Deckungspunkt { ort = fest.Value, normale = n, heraus = h.Value, hoehe = b.hoehe, seite = seite });
        }
    }
}
