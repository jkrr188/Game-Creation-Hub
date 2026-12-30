using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Mx;

/// Abschnitt FELD: Rennen über 3 Runden mit fünf Gegnern auf jeder Strecke und Stufe. Der Spieler ist ein Mensch an der Tastatur (Fahrtest.cs)
static class FeldTest
{
    const int RUNDEN = 3; const float DT = Fahrwerk.DT;

    public static void Lauf(string nur)
    {
        foreach (var info in Strecken.Alle)
        {
            if (nur != null && nur != info.id) continue; Strecken.Aktiv = info.id; var T = new Strecke(info.id); var w = new MotorradWerte(); var baeume = new Bewuchs(T).Hindernisse().ToList();
            Console.WriteLine($"FELD {info.name} ({T.L:0} m, {RUNDEN} Runden, 5 Gegner, Spieler = Tastatur-Mensch)");
            for (int stufe = 0; stufe < 3; stufe++) Stufe(T, w, baeume, stufe);
        }
    }

    static void Stufe(Strecke T, MotorradWerte w, List<UnityEngine.Vector4> baeume, int stufe)
    {
        var plaetze = new List<int>(); float letzte = 0; long speicher = 0; double zeit = 0; long schritte = 0; int stuerze = 0, kontakte = 0, kSturz = 0, wechsel = 0, eigene = 0, fertig = 0, wand = 0; float spreiz = 0, engste = 0; int enge = 0; var rz = new List<string>(); var pech = new List<string>(); var wandWo = new List<string>(); int ineinander = 0; float quer = 0; int querZahl = 0;
        for (int saat = 1; saat <= 6; saat++)
        {
            var b = new Fahrwerk(T, w) { baeume = baeume }; var f = new Feld(T, w, b, 5, stufe, RUNDEN); for (int k = 1; k < saat; k++) f.Neustart(); var m = new Mensch(b, .15f + .015f * saat, saat) { whip = .3f, blick = saat % 3 == 0 ? 1.12f : 1 };
            var rang = new float[6]; int i = 0; float ende = 0; var uhr = new Stopwatch();
            for (; i < 60 * 600 && (f.SpielerZeit <= 0 || f.alle.Any(r => !r.imZiel) && i * DT < ende + 40); i++)
            {
                b.Schritt(m.Denk()); long s0 = GC.GetAllocatedBytesForCurrentThread(); uhr.Start(); f.Schritt(); uhr.Stop(); speicher += GC.GetAllocatedBytesForCurrentThread() - s0; schritte++;
                if (f.SpielerZeit > 0 && ende == 0) { ende = i * DT; plaetze.Add(f.Platz); var x = f.alle.Select(r => r.b.prog - b.prog).ToList(); spreiz += x.Max() - x.Min(); if (saat == 1) letzte = x.Max(); }
                for (int p = 0; p < 6; p++) for (int q = p + 1; q < 6; q++)
                {   // stecken zwei Motorräder sichtbar ineinander?
                    Fahrwerk A = p == 0 ? b : f.alle[p - 1].b, B = f.alle[q - 1].b; if (A.sturz > 0 || B.sturz > 0) continue; float dx = B.x - A.x, dz = B.z - A.z, la = dx * MathF.Sin(A.hd) + dz * MathF.Cos(A.hd), se = dx * MathF.Cos(A.hd) - dz * MathF.Sin(A.hd);
                    if (MathF.Abs(la) < 1.5f && MathF.Abs(se) < .4f && MathF.Abs(A.y - B.y) < .8f) ineinander++;
                }
                foreach (var r in f.alle) { quer += Math.Abs(r.quer); querZahl++; }
                if (i % 60 == 0 && i > 600 && ende == 0) { enge++; engste += f.alle.Min(r => Math.Abs(r.b.prog - b.prog)); }
                foreach (var r in f.alle) if (float.IsNaN(r.b.x + r.b.y + r.b.tempo)) { Console.WriteLine("FEHLER: ungültige Zahl bei " + r.name); return; }
                if (i % 30 == 0) for (int p = 0; p < 6; p++) for (int q = p + 1; q < 6; q++) { float A(int n) => n == 0 ? b.prog : f.alle[n - 1].b.prog; int z = p * 6 + q; int jetzt = A(p) > A(q) + 2 ? 1 : A(q) > A(p) + 2 ? -1 : 0; if (jetzt != 0) { vorher.TryGetValue(z, out int alt); if (alt != 0 && alt != jetzt && i > 300) wechsel++; vorher[z] = jetzt; } }
            }
            vorher.Clear(); zeit += uhr.Elapsed.TotalMilliseconds; fertig += f.alle.Count(r => r.imZiel); stuerze += f.alle.Sum(r => r.b.stuerze); kontakte += f.kontakte; kSturz += f.kontaktStuerze; eigene += b.stuerze; pech.AddRange(b.sturzOrte.Select(q => $"{q.warum} bei {q.s:0} m")); wand += f.alle.Sum(r => r.b.sturzOrte.Count(q => q.warum != "schief")); wandWo.AddRange(f.alle.SelectMany(r => r.b.sturzOrte.Where(q => q.warum != "schief").Select(q => $"{q.warum} {q.s / 10:0}0 m")));
            if (saat <= 3) rz.Add($"Spieler {ende:0.0}: " + string.Join(" ", f.alle.OrderBy(r => r.imZiel ? r.zielzeit : 999).Select(r => $"{r.name} {(r.zielzeit - f.SpielerZeit):+0.0;-0.0}{(r.b.stuerze > 0 ? $"({r.b.stuerze}×)" : "")}")));
        }
        Console.WriteLine($"  {Feld.STUFEN[stufe],-8} Spieler auf Platz {string.Join(" ", plaetze)} (Mittel {plaetze.Average():0.0}) · im Ziel {fertig}/30 · Feld am Ende {spreiz / 6:0} m lang, nächster Gegner im Mittel {engste / enge:0} m · {wechsel / 6f:0} Platzwechsel · je Rennen {stuerze / 6f:0.0} Stürze ({wand / 6f:0.0} ungewollt, {kSturz / 6f:0.0} durch Kontakt), {kontakte / 6f:0} Kontakte, {ineinander / 6f * DT:0.0} s ineinander, Spur ±{quer / querZahl:0.0} m, Spieler stürzt {eigene / 6f:0.0}× · {zeit / schritte * 1000:0.0} µs und {speicher / (double)schritte:0} Byte je Schritt");
        if (wandWo.Count > 0) Console.WriteLine("    Gegner, ungewollt: " + string.Join(", ", wandWo.GroupBy(q => q).OrderByDescending(g => g.Count()).Take(6).Select(g => $"{g.Key} {g.Count()}×")));
        if (pech.Count > 0) Console.WriteLine("    Stürze des Spielers: " + string.Join(", ", pech));
        foreach (var z in rz) Console.WriteLine("    " + z);
    }
    static readonly Dictionary<int, int> vorher = new();
}
