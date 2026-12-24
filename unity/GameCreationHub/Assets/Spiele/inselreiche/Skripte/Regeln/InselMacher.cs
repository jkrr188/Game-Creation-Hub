using System;
using System.Collections.Generic;
using System.Linq;

namespace Spiele.Inselreiche.Regeln
{
    /// <summary>
    /// Baut die Insel: 25 Felder, punktsymmetrisch um den Drachenberg. Beide Teams sehen von ihrer Seite des Laptops dieselbe Insel.
    /// Team 0 sitzt im Süden (Z klein), Team 1 im Norden.
    /// </summary>
    public static class InselMacher
    {
        public const int Radius = 3, LandPaare = 12;
        static readonly int[,] Richtung = { { 1, 0 }, { 0, 1 }, { -1, 1 }, { -1, 0 }, { 0, -1 }, { 1, -1 } };

        public static List<Feld> Baue(Zufall z)
        {
            for (int versuch = 0; ; versuch++)
            {
                List<Feld> f = Versuch(z);
                if (f != null) return f;
                if (versuch > 5000) throw new InvalidOperationException("Keine Insel gefunden");
            }
        }

        static List<Feld> Versuch(Zufall z)
        {
            var felder = new List<Feld>();
            var karte = new Dictionary<(int, int), Feld>();
            for (int q = -Radius; q <= Radius; q++)
                for (int r = -Radius; r <= Radius; r++)
                    if (Math.Abs(q + r) <= Radius)
                    {
                        var f = new Feld { nummer = felder.Count, q = q, r = r, land = Landschaft.Wasser };
                        felder.Add(f);
                        karte[(q, r)] = f;
                    }
            // Eine Hälfte auswählen, die andere ist ihr Spiegelbild.
            List<Feld> halb = felder.Where(f => f.r + f.q * 0.5f < 0 || (f.r + f.q * 0.5f == 0 && f.q < 0)).ToList();
            var land = new List<Feld>(halb.Where(f => Ring(f) == 1));
            List<Feld> ring2 = z.Mische(halb.Where(f => Ring(f) == 2).ToList()), ring3 = z.Mische(halb.Where(f => Ring(f) == 3).ToList());
            int buchten = z.Bis(3); // 0 bis 2 Buchten im inneren Ring
            land.AddRange(ring2.Skip(buchten));
            foreach (Feld f in ring3)
                if (land.Count < LandPaare && Nachbarn(karte, f).Count(n => land.Contains(n) || land.Contains(karte[(-n.q, -n.r)])) >= 2) land.Add(f);
            if (land.Count != LandPaare) return null;

            // Heimat: Küstenfeld möglichst weit im Süden.
            Feld heimat = land.Where(f => Ring(f) >= 2 && Math.Abs(f.q) <= 1).OrderBy(f => f.Z).ThenBy(f => Math.Abs(f.q)).FirstOrDefault();
            if (heimat == null) return null;
            heimat.land = Landschaft.Korn;
            var rest = z.Mische(land.Where(f => f != heimat).ToList());
            var sorten = new List<Landschaft> { Landschaft.Wald, Landschaft.Wald, Landschaft.Wald, Landschaft.Korn, Landschaft.Korn, Landschaft.Korn, Landschaft.Fels, Landschaft.Fels, Landschaft.Fels, Landschaft.Gold, Landschaft.Gold };
            for (int i = 0; i < rest.Count; i++) rest[i].land = sorten[i];
            foreach (Feld f in land)
            {
                Feld g = karte[(-f.q, -f.r)];
                g.land = f.land;
            }
            karte[(0, 0)].land = Landschaft.Drache;

            foreach (Feld f in felder)
                f.kueste = f.Fest && (Ring(f) == Radius || Nachbarn(karte, f).Any(n => !n.Fest));
            if (!heimat.kueste || Weit(karte, karte[(0, 0)]) != 2 * LandPaare + 1) return null;
            // Neben der Heimat: mindestens drei Felder, davon ein Wald, damit niemand feststeckt. Keine Goldmine in Ring 1 geschenkt.
            var neben = Nachbarn(karte, heimat).Where(n => n.Fest).ToList();
            if (neben.Count < 3 || neben.All(n => n.land != Landschaft.Wald) || neben.Any(n => n.land == Landschaft.Drache)) return null;
            // Gleiche Landschaft höchstens zu dritt nebeneinander.
            if (land.Any(f => Nachbarn(karte, f).Count(n => n.land == f.land) > 2)) return null;

            Feld gegner = karte[(-heimat.q, -heimat.r)];
            Heimat(heimat, 0);
            Heimat(gegner, 1);
            Feld zweites = neben.First(n => n.land == Landschaft.Wald);
            zweites.besitzer = 0;
            karte[(-zweites.q, -zweites.r)].besitzer = 1;
            if (zweites.r == -zweites.r && zweites.q == -zweites.q) return null;
            return felder;
        }

        static void Heimat(Feld f, int team)
        {
            f.besitzer = team;
            f.heimat = true;
            f.bau = Bauwerk.Dorf;
            f.ritter = 1;
        }

        static int Ring(Feld f) => (Math.Abs(f.q) + Math.Abs(f.r) + Math.Abs(f.q + f.r)) / 2;

        static IEnumerable<Feld> Nachbarn(Dictionary<(int, int), Feld> karte, Feld f)
        {
            for (int i = 0; i < 6; i++)
                if (karte.TryGetValue((f.q + Richtung[i, 0], f.r + Richtung[i, 1]), out Feld n)) yield return n;
        }

        static int Weit(Dictionary<(int, int), Feld> karte, Feld start)
        {
            var da = new HashSet<Feld> { start };
            var offen = new Queue<Feld>(da);
            while (offen.Count > 0)
                foreach (Feld n in Nachbarn(karte, offen.Dequeue()))
                    if (n.Fest && da.Add(n)) offen.Enqueue(n);
            return da.Count;
        }

        public static bool Benachbart(Feld a, Feld b)
        {
            int q = a.q - b.q, r = a.r - b.r;
            return (Math.Abs(q) + Math.Abs(r) + Math.Abs(q + r)) / 2 == 1;
        }
    }

    /// <summary>Eigener Zufall: gleicher Keim, gleiches Spiel. Der Stand wird mitgespeichert.</summary>
    [Serializable]
    public sealed class Zufall
    {
        public uint stand;
        public Zufall() { stand = 1; }
        public Zufall(uint keim) { stand = keim * 2654435769u + 0x9E3779B9u; if (stand == 0) stand = 1; for (int i = 0; i < 8; i++) Naechste(); }
        public uint Naechste() { stand ^= stand << 13; stand ^= stand >> 17; stand ^= stand << 5; return stand; }
        /// <summary>0 bis n - 1.</summary>
        public int Bis(int n) => (int)((ulong)Naechste() * (ulong)n >> 32);
        public Seite Wurf() { int s = Bis(6); return s < 3 ? Seite.Schwert : s < 5 ? Seite.Schild : Seite.Stern; }
        public List<T> Mische<T>(List<T> l)
        {
            for (int i = l.Count - 1; i > 0; i--) { int j = Bis(i + 1); (l[i], l[j]) = (l[j], l[i]); }
            return l;
        }
    }
}
