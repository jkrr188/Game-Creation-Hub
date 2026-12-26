using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Spiele.Meridian.Regeln;

/// <summary>Regelprüfungen und viele Partien Computer gegen Computer. Endet mit GRÜN oder ROT.</summary>
static class Los
{
    static int fehler;
    static void Pruefe(bool gut, string was) { if (!gut) { fehler++; Console.WriteLine("  FALSCH: " + was); } }
    static readonly JsonSerializerOptions felder = new JsonSerializerOptions { IncludeFields = true };

    static Spielstand Neu(uint keim, int[] wer, bool teams = false, int sterne = 3) => Spielstand.Neu(keim, new string[wer.Length], wer, teams, sterne, true, true, out _);

    static int Main(string[] arg)
    {
        int n = arg.Length > 0 ? int.Parse(arg[0]) : 400;
        Regeln();
        Console.WriteLine("Partien (Stufe 2, wenn nicht anders gesagt)");
        Reihe("4 Spieler", n, new[] { 2, 2, 2, 2 }, false, 3, 6, 13);
        Reihe("2 gegen 2", n, new[] { 2, 2, 2, 2 }, true, 3, 6, 14);
        Reihe("2 Spieler", n / 2, new[] { 2, 2 }, false, 3, 5, 14);
        Reihe("3 Spieler", n / 2, new[] { 2, 2, 2 }, false, 3, 5, 14);
        Reihe("6 Spieler", n / 2, new[] { 2, 2, 2, 2, 2, 2 }, false, 3, 6, 16);
        Reihe("4 Spieler, 4 Sterne", n / 2, new[] { 2, 2, 2, 2 }, false, 4, 8, 20);
        Reihe("Weltherrschaft", n / 4, new[] { 2, 2, 2, 2 }, false, 0, 8, 90);
        Reihe("Stufen 1 2 3 3", n, new[] { 1, 2, 3, 3 }, false, 3, 5, 14, true);
        Console.WriteLine(fehler == 0 ? "GRÜN" : "ROT: " + fehler + " Fehler");
        return fehler == 0 ? 0 : 1;
    }

    static void Regeln()
    {
        Console.WriteLine("Regeln, " + Welt.Zahl + " Gebiete");
        Pruefe(Welt.Nachbarn.All(x => x.Length >= 2), "jedes Gebiet hat mindestens zwei Nachbarn: " + string.Join(", ", Enumerable.Range(0, Welt.Zahl).Where(g => Welt.Nachbarn[g].Length < 2).Select(Welt.Name)));
        // Bekannte Werte: 3 gegen 2 Würfel bei Tag: Angreifer verliert im Schnitt 0,921 Truppen, bei Nacht deutlich weniger
        Pruefe(Math.Abs(Chance.Sieg(4, 1, false, false) - 0.916) < 0.01, "3 gegen 1 bei Tag: " + Chance.Sieg(4, 1, false, false));
        Pruefe(Chance.Sieg(8, 6, true, false) > Chance.Sieg(8, 6, false, false) + 0.1, "Nacht hilft dem Angreifer");
        Pruefe(Chance.Sieg(8, 6, false, true) < Chance.Sieg(8, 6, false, false) - 0.1, "Bunker hilft dem Verteidiger");
        foreach (bool na in new[] { false, true }) foreach (bool bo in new[] { false, true }) Console.WriteLine($"  Siegchance {(na ? "Nacht" : "Tag  ")} {(bo ? "Bunker" : "offen ")}  6 gegen 3: {Chance.Sieg(6, 3, na, bo):P0}   10 gegen 10: {Chance.Sieg(10, 10, na, bo):P0}   20 gegen 15: {Chance.Sieg(20, 15, na, bo):P0}");

        Spielstand s = Neu(7, new[] { 0, 0, 0, 0 });
        Pruefe(s.spieler.All(p => s.Anzahl(s.spieler.IndexOf(p)) == 3), "jeder beginnt mit drei Gebieten");
        Pruefe(s.vorrat == 4 && s.phase == Phase.Verstaerken, "Vorrat am Anfang: " + s.vorrat);
        Pruefe(s.Grund(Aktion.Weiter()) != null, "ohne Setzen kein Weiter");
        int h = s.Dran.hauptstadt, fremd = s.spieler[1].hauptstadt;
        Pruefe(s.Grund(Aktion.Setze(fremd, 1)) != null, "nicht in fremdes Gebiet setzen");
        s.Tue(Aktion.Bunker(h)); Pruefe(s.gebiete[h].bunker && s.vorrat == 1, "Bunker kostet 3");
        s.Tue(Aktion.Setze(h, 1)); s.Tue(Aktion.Weiter()); Pruefe(s.phase == Phase.Angreifen, "nach dem Setzen Angriff");
        Pruefe(s.Grund(Aktion.Greife(h, fremd)) != null, "ferne Hauptstadt nicht angreifbar");
        s.Dran.karten.Add((int)Karte.Luftlandung); s.gebiete[h].truppen = 40; s.gebiete[fremd].truppen = 1;
        s.Tue(Aktion.Spiele(Karte.Luftlandung)); var f = s.Tue(Aktion.Stuerme(h, fremd)); Pruefe(f.Any(e => e.was == Was.Erobert) && f[0].luft, "Luftlandung trifft jedes Gebiet");
        Pruefe(s.phase == Phase.Nachruecken && s.nachMax > s.nachMin, "danach nachrücken"); s.Tue(Aktion.Ruecke(5)); Pruefe(s.gebiete[fremd].truppen == 5 && s.phase == Phase.Angreifen, "fünf rücken nach");
        Pruefe(s.Grund(Aktion.Greife(h, s.spieler[2].hauptstadt)) != null, "Luftlandung gilt nur einmal");
        s.Tue(Aktion.Weiter()); s.Tue(Aktion.Weiter()); Pruefe(s.amZug == 1 && s.spieler[0].karten.Count == 1, "Karte nach Eroberung, nächster Spieler");
        // Waffenruhe
        s.Tue(Aktion.Setze(s.Eigene(1).First(), s.vorrat)); s.Dran.karten.Add((int)Karte.Waffenruhe); s.Tue(Aktion.Spiele(Karte.Waffenruhe, -1, 0)); Pruefe(s.Ruhe(0, 1) && s.Ruhe(1, 0) && !s.Ruhe(0, 2), "Waffenruhe gilt für beide");
        // Aufstand
        Spielstand a = Neu(9, new[] { 0, 0, 0 }); int opfer = 1; foreach (int g in a.Eigene(opfer).ToList()) { a.gebiete[g].besitzer = 0; } a.spieler[opfer].raus = true;
        a.Tue(Aktion.Setze(a.Dran.hauptstadt, a.vorrat)); a.Tue(Aktion.Weiter()); a.Tue(Aktion.Weiter()); var auf = a.Tue(Aktion.Weiter());
        Pruefe(auf.Any(e => e.was == Was.Aufstand) && a.Anzahl(opfer) == 1 && a.amZug == opfer, "Aufstand bringt den Spieler zurück");
        // Nacht wandert, Hälfte der Welt ist dunkel
        int dunkel = Enumerable.Range(0, Welt.Zahl).Count(s.Nacht); Pruefe(dunkel > 5 && dunkel < 46, "dunkle Gebiete: " + dunkel);
        // Speichern und Laden ergibt dieselbe Fortsetzung
        Spielstand x = Neu(21, new[] { 2, 2, 2, 2 }); var z1 = new Zufall(5); for (int i = 0; i < 60; i++) x.Tue(Bot.Naechste(x, z1));
        Spielstand y = JsonSerializer.Deserialize<Spielstand>(JsonSerializer.Serialize(x, felder), felder); var z2 = new Zufall { stand = z1.stand };
        for (int i = 0; i < 80 && x.sieger < 0; i++) { x.Tue(Bot.Naechste(x, z1)); y.Tue(Bot.Naechste(y, z2)); }
        Pruefe(JsonSerializer.Serialize(x, felder) == JsonSerializer.Serialize(y, felder), "geladener Stand spielt gleich weiter");
    }

    sealed class Ergebnis { public int sieger, runden, taten, aufstand, wechsel, ziele, geheim, kaempfe; public bool zeit; public List<int> geholt = new List<int>(); public int[] gewinn; public string bruch; }

    static Ergebnis Partie(uint keim, int[] wer, bool teams, int sterne)
    {
        Spielstand s = Neu(keim, wer, teams, sterne); var z = new Zufall(keim + 99); var e = new Ergebnis(); int fuehrer = -1;
        while (s.sieger < 0 && e.taten < 60000 && s.runde < 200)
        {
            Aktion a = Bot.Naechste(s, z); string g = s.Grund(a);
            if (g != null) { e.bruch = "unerlaubte Tat " + a.tat + ": " + g; break; }
            foreach (Ereignis x in s.Tue(a)) { if (x.was == Was.Aufstand) e.aufstand++; if (x.was == Was.Kampf) e.kaempfe++; if (x.was == Was.ZielErfuellt) { e.ziele++; e.geholt.Add((int)x.ziel); } if (x.was == Was.GeheimErfuellt) e.geheim++; }
            e.taten++;
            if (s.gebiete.Any(q => q.truppen < 1) && s.phase != Phase.Nachruecken) { e.bruch = "leeres Gebiet nach " + a.tat; break; }
            if (s.vorrat < 0) { e.bruch = "Vorrat unter null"; break; }
            int f = Enumerable.Range(0, s.spieler.Count).OrderByDescending(s.Anzahl).First(); if (f != fuehrer) { fuehrer = f; e.wechsel++; }
        }
        e.sieger = s.sieger; e.runden = s.runde; e.zeit = s.sieger >= 0 && s.runde >= Zahlen.RundenMax && sterne > 0; e.gewinn = s.ziele.ToArray(); return e;
    }

    static void Reihe(string name, int n, int[] wer, bool teams, int sterne, double von, double bis, bool stufen = false)
    {
        var r = new Ergebnis[n]; Parallel.For(0, n, i => r[i] = Partie((uint)(1000 + i), wer, teams, sterne));
        foreach (string b in r.Where(x => x.bruch != null).Select(x => x.bruch).Distinct().Take(3)) Pruefe(false, name + ": " + b);
        int offen = r.Count(x => x.sieger < 0); Pruefe(offen <= n * (sterne == 0 ? 0.25 : 0), name + ": " + offen + " Partien ohne Ende");
        double[] ru = r.Select(x => (double)x.runden).OrderBy(x => x).ToArray(); double mitte = ru[n / 2];
        string gew = string.Join(" ", Enumerable.Range(0, wer.Length).Select(i => $"{r.Count(x => x.sieger >= 0 && (teams ? x.sieger % 2 == i % 2 : x.sieger == i)) * 100.0 / n:0}%"));
        Console.WriteLine($"  {name,-22} Runden {ru[n / 10]:0}/{mitte:0}/{ru[n * 9 / 10]:0}   Siege {gew}   Führungswechsel {r.Average(x => x.wechsel):0.0}   Aufstände {r.Average(x => x.aufstand):0.0}   Ziele {r.Average(x => x.ziele):0.0} + geheim {r.Average(x => x.geheim):0.00}   Kämpfe {r.Average(x => x.kaempfe):0}   Zeitende {r.Count(x => x.zeit)}");
        Pruefe(mitte >= von && mitte <= bis, name + ": Mitte bei " + mitte + " Runden, soll " + von + " bis " + bis);
        if (sterne > 0) Console.WriteLine("      geholt, wenn ausgelegt: " + string.Join("  ", Enum.GetValues<Ziel>().Select(z => $"{z} {100.0 * r.Count(x => x.geholt.Contains((int)z)) / Math.Max(1, r.Count(x => x.gewinn.Contains((int)z))):0}%")));
        if (stufen) { int[] w = Enumerable.Range(0, 4).Select(i => r.Count(x => x.sieger == i)).ToArray(); Pruefe(w[0] < w[1] && w[1] < (w[2] + w[3]) / 2.0 * 1.15, "Stufen ordnen sich nicht: " + string.Join(" ", w)); }
        else if (sterne > 0 && !teams) for (int i = 0; i < wer.Length; i++) { double p = r.Count(x => x.sieger == i) * 1.0 / n; Pruefe(Math.Abs(p - 1.0 / wer.Length) < 0.35 / wer.Length + 2.5 * Math.Sqrt(0.25 / n) * 0.8, name + ": Platz " + (i + 1) + " gewinnt " + p.ToString("P0")); }
    }
}
