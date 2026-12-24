using System;
using System.Collections.Generic;
using System.Linq;
using Spiele.Inselreiche.Regeln;

/// <summary>Lässt den Computer Tausende Partien gegen sich selbst spielen: Regeln halten, Dauer passt, beide Seiten gleich stark.</summary>
static class Los
{
    static int Main(string[] args)
    {
        int partien = args.Length > 0 ? int.Parse(args[0]) : 3000, fehler = 0;
        var siege = new int[2]; int erster = 0, endlos = 0, wende = 0;
        var runden = new List<int>(); var taten = new Dictionary<Tat, int>(); var was = new Dictionary<Was, int>();
        for (int i = 0; i < partien; i++)
        {
            Spielstand s = Spielstand.Neu((uint)(i + 1), "Rot", "Blau", out _);
            int start = s.amZug, halb = -1;
            // Fairness: jedes Feld hat sein Spiegelbild
            foreach (Feld f in s.felder)
            {
                Feld g = s.felder.First(x => x.q == -f.q && x.r == -f.r);
                if (g.land != f.land || (f.besitzer >= 0 && g.besitzer != 1 - f.besitzer)) fehler++;
            }
            if (s.felder.Count(f => f.Fest) != 25) fehler++;
            var z = new Zufall((uint)(i * 7 + 3));
            int schritte = 0;
            while (s.sieger < 0 && s.runde <= 60 && schritte++ < 6000)
            {
                Aktion a = Bot.Naechste(s, z);
                taten[a.tat] = taten.GetValueOrDefault(a.tat) + 1;
                List<Ereignis> e = s.Tue(a);
                if (e.Count == 0) { fehler++; Console.WriteLine("Unerlaubte Tat " + a.tat + ": " + s.Grund(a)); break; }
                foreach (Ereignis x in e) was[x.was] = was.GetValueOrDefault(x.was) + 1;
                if (s.teams.Any(t => t.waren.Any(w => w < 0)) || s.felder.Any(f => f.ritter < 0 || f.ritter > Zahlen.MaxRitterJeFeld)) { fehler++; Console.WriteLine("Kaputter Stand nach " + a.tat); break; }
                if (halb < 0 && Math.Max(s.Ruhm(0), s.Ruhm(1)) >= Zahlen.Ziel / 2 && s.Ruhm(0) != s.Ruhm(1)) halb = s.Ruhm(0) > s.Ruhm(1) ? 0 : 1;
            }
            if (s.sieger < 0) { endlos++; continue; }
            siege[s.sieger]++; if (s.sieger == start) erster++; if (halb >= 0 && halb != s.sieger) wende++;
            runden.Add(s.runde);
        }
        runden.Sort();
        Console.WriteLine($"{partien} Partien, Fehler {fehler}, ohne Ende {endlos}");
        Console.WriteLine($"Runden: Mitte {runden[runden.Count / 2]}, 10 % unter {runden[runden.Count / 10]}, 10 % über {runden[runden.Count * 9 / 10]}");
        Console.WriteLine($"Süd gewinnt {100.0 * siege[0] / runden.Count:0.0} %, wer beginnt {100.0 * erster / runden.Count:0.0} %, Halbzeit-Führung gedreht {100.0 * wende / runden.Count:0.0} %");
        Console.WriteLine("Taten je Partie: " + string.Join(", ", taten.Select(k => $"{k.Key} {(double)k.Value / partien:0.0}")));
        Console.WriteLine("Ereignisse je Partie: " + string.Join(", ", was.Select(k => $"{k.Key} {(double)k.Value / partien:0.0}")));
        bool ok = fehler == 0 && endlos < partien / 200 && Math.Abs(100.0 * erster / runden.Count - 50) < 7;
        Console.WriteLine(ok ? "GRÜN" : "ROT");
        return ok ? 0 : 1;
    }
}
