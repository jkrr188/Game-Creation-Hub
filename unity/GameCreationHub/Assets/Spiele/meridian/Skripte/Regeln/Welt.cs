using System;
using System.Collections.Generic;
using System.Linq;

namespace Spiele.Meridian.Regeln
{
    /// <summary>Fragen an die Weltkarte: Nachbarn, Regionen, Entfernungen, Nacht.</summary>
    public static class Welt
    {
        public static readonly int Zahl = WeltDaten.Name.Length, Regionen = WeltDaten.Region.Length;
        /// <summary>Nachbarn über Land und Seewege.</summary>
        public static readonly int[][] Nachbarn = new int[Zahl][];
        /// <summary>Gebiete je Region.</summary>
        public static readonly int[][] Gebiete = new int[Regionen][];
        static readonly int[,] weg = new int[Zahl, Zahl];
        static readonly bool[] vulkan = new bool[Zahl];
        public static readonly int Seewege = WeltDaten.Seeweg.Length / 2;

        static Welt()
        {
            var n = new List<int>[Zahl];
            for (int i = 0; i < Zahl; i++) n[i] = new List<int>();
            for (int i = 0; i < Zahl; i++) for (int j = 0; j < Zahl; j++) weg[i, j] = -2;
            for (int i = 0; i < WeltDaten.Grenze.Length; i += 2) Verbinde(WeltDaten.Grenze[i], WeltDaten.Grenze[i + 1], -1);
            for (int i = 0; i < Seewege; i++) Verbinde(WeltDaten.Seeweg[i * 2], WeltDaten.Seeweg[i * 2 + 1], i);
            void Verbinde(int a, int b, int see) { n[a].Add(b); n[b].Add(a); weg[a, b] = weg[b, a] = see; }
            for (int i = 0; i < Zahl; i++) Nachbarn[i] = n[i].OrderBy(x => x).ToArray();
            for (int r = 0; r < Regionen; r++) Gebiete[r] = Enumerable.Range(0, Zahl).Where(i => WeltDaten.InRegion[i] == r).ToArray();
            foreach (int v in WeltDaten.Vulkan) vulkan[v] = true;
        }

        public static string Name(int g) => WeltDaten.Name[g];
        public static int Region(int g) => WeltDaten.InRegion[g];
        public static bool Vulkan(int g) => vulkan[g];
        /// <summary>-2 = nicht benachbart, -1 = Landgrenze, sonst Nummer des Seewegs.</summary>
        public static int Weg(int a, int b) => weg[a, b];
        public static bool HatSeeweg(int g) { foreach (int n in Nachbarn[g]) if (weg[g, n] >= 0) return true; return false; }
        public static int Finde(string kuerzel) => Array.IndexOf(WeltDaten.Kuerzel, kuerzel);

        /// <summary>Winkel zwischen zwei Gebietsmitten in Grad.</summary>
        public static float Winkel(int a, int b)
        {
            double g = Math.PI / 180, la = WeltDaten.Laenge[a] * g, lb = WeltDaten.Laenge[b] * g, ba = WeltDaten.Breite[a] * g, bb = WeltDaten.Breite[b] * g;
            double c = Math.Sin(ba) * Math.Sin(bb) + Math.Cos(ba) * Math.Cos(bb) * Math.Cos(la - lb);
            return (float)(Math.Acos(Math.Max(-1, Math.Min(1, c))) / g);
        }

        /// <summary>Liegt das Gebiet im Dunkeln, wenn die Sonne über dieser Länge am Äquator steht?</summary>
        public static bool Dunkel(int g, float sonne) => Math.Cos((WeltDaten.Laenge[g] - sonne) * Math.PI / 180) < 0;
    }

    /// <summary>Ausgerechnete Chancen für einen Kampf bis zur Entscheidung.</summary>
    public static class Chance
    {
        const int Max = 80;
        // je Lage (Nacht, Bonus): Verteilung der Verluste für a Angriffs- und d Abwehrwürfel, dazu die Tabellen Sieg und übrige Truppen
        static readonly double[][,,] verlust = new double[4][,,];
        static readonly double[][,] sieg = new double[4][,], rest = new double[4][,];

        static int Lage(bool nacht, bool bonus) => (nacht ? 1 : 0) + (bonus ? 2 : 0);

        /// <summary>Wahrscheinlichkeit, dass der Angreifer bei a, d Würfeln v Truppen verliert (der Verteidiger verliert den Rest).</summary>
        static double[,,] Verluste(int lage)
        {
            if (verlust[lage] != null) return verlust[lage];
            var p = new double[4, 3, 3];
            for (int a = 1; a <= 3; a++)
                for (int d = 1; d <= 2; d++)
                {
                    int alle = (int)Math.Pow(6, a + d);
                    for (int i = 0; i < alle; i++)
                    {
                        int x = i; var wa = new int[a]; var wd = new int[d];
                        for (int k = 0; k < a; k++) { wa[k] = 1 + x % 6; x /= 6; }
                        for (int k = 0; k < d; k++) { wd[k] = 1 + x % 6; x /= 6; }
                        p[a, d, Vergleiche(wa, wd, (lage & 1) != 0, (lage & 2) != 0)] += 1.0 / alle;
                    }
                }
            return verlust[lage] = p;
        }

        /// <summary>Sortiert beide Würfe, rechnet den Bonus ein und zählt die Verluste des Angreifers. Verglichen werden so viele Paare, wie die kleinere Seite Würfel hat. Gleichstand gewinnt die Verteidigung, bei Nacht im ersten Paar der Angriff.</summary>
        public static int Vergleiche(int[] angriff, int[] abwehr, bool nacht, bool bonus)
        {
            Array.Sort(angriff); Array.Reverse(angriff);
            Array.Sort(abwehr); Array.Reverse(abwehr);
            if (bonus) abwehr[0]++;
            int v = 0;
            for (int i = 0; i < Math.Min(angriff.Length, abwehr.Length); i++)
                if (nacht && i == 0 ? angriff[i] < abwehr[i] : angriff[i] <= abwehr[i]) v++;
            return v;
        }

        static void Rechne(int lage)
        {
            if (sieg[lage] != null) return;
            var p = Verluste(lage); var s = new double[Max + 1, Max + 1]; var r = new double[Max + 1, Max + 1];
            for (int a = 0; a <= Max; a++)
                for (int d = 0; d <= Max; d++)
                {
                    // a = Truppen, die angreifen können (eine bleibt immer stehen)
                    if (d == 0) { s[a, d] = 1; r[a, d] = a; continue; }
                    if (a == 0) continue;
                    int wa = Math.Min(3, a), wd = Math.Min(2, d), paare = Math.Min(wa, wd);
                    for (int v = 0; v <= paare; v++) { double q = p[wa, wd, v]; if (q <= 0) continue; s[a, d] += q * s[a - v, d - (paare - v)]; r[a, d] += q * r[a - v, d - (paare - v)]; }
                }
            sieg[lage] = s; rest[lage] = r;
        }

        /// <summary>Siegchance, wenn bis zum Ende gewürfelt wird. truppen = alle im Ausgangsgebiet.</summary>
        public static double Sieg(int truppen, int gegner, bool nacht, bool bonus) { int l = Lage(nacht, bonus); Rechne(l); return sieg[l][Math.Max(0, Math.Min(Max, truppen - 1)), Math.Min(Max, gegner)]; }
        /// <summary>So viele Angreifer sind im Schnitt noch übrig (bei Niederlage 0 gerechnet).</summary>
        public static double Rest(int truppen, int gegner, bool nacht, bool bonus) { int l = Lage(nacht, bonus); Rechne(l); return rest[l][Math.Max(0, Math.Min(Max, truppen - 1)), Math.Min(Max, gegner)]; }
    }
}
