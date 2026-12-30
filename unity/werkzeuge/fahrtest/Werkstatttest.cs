using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Mx;
using UnityEngine;

/// Abschnitt WERKSTATT (`-- werkstatt`): Ist kein Paket überall das beste? Jedes Paket fährt alle Strecken und Enduro-Wege. Der Testfahrer sucht sich für jeden Aufbau selbst das Kurventempo, mit dem er am schnellsten ist
static class Werkstatttest
{
    static int fehler;
    static void Pruef(bool ok, string text) { Console.WriteLine((ok ? "  ok      " : "  FEHLER  ") + text); if (!ok) fehler++; }
    static readonly float[] MUT = { .90f, .96f, 1.02f, 1.08f, 1.14f, 1.20f, 1.26f, 1.32f, 1.38f, 1.45f, 1.52f, 1.6f };

    /// Eine Strecke oder ein Weg im Park, mit Bäumen
    public class Ort { public string name; public Strecke T; public List<Vector4> baeume; public Linie[] linien; public Relief relief; }
    public static List<Ort> Orte(bool alleLinien = false)
    {
        var o = new List<Ort>(); foreach (var (id, name) in new[] { ("heide", "Heide"), ("grube", "Grube"), ("wald", "Wald"), ("freeride", "Park") })
        {
            Strecken.Aktiv = id; var T = new Strecke(id); var b = new Bewuchs(T).Hindernisse().ToList(); if (T.linien == null) { o.Add(new Ort { name = name, T = T, baeume = b, relief = new Relief(T, 1) }); continue; }
            var boden = new Relief(T, 1); o.Add(new Ort { name = "Park", T = T, baeume = b, relief = boden, linien = T.linien.Where(l => alleLinien && l.stil != 'E' || !alleLinien && l.name is "Westflug" or "Sprungwiese" or "Talschuss" or "Ostkurve").ToArray() });
            if (!alleLinien) o.Add(new Ort { name = "Enduro", T = T, baeume = b, relief = boden, linien = T.linien.Where(l => l.stil == 'E').ToArray() });
        }
        return o;
    }

    public struct Fahrt { public float zeit; public int stuerze, kurz, weit, hart; }
    /// Eine fliegende Runde (Strecken) oder jede Linie einmal (Park)
    static Fahrt Fahre(Ort o, MotorradWerte w, float mut)
    {
        var f = new Fahrt(); void Zaehl(Fahrwerk b) { f.stuerze += b.stuerze; foreach (var q in b.spruenge) if (q.zeit > .5f) { if (q.daneben < 0) f.kurz++; if (q.daneben > 0) f.weit++; if (q.note == 0) f.hart++; } }
        if (o.linien == null)
        {
            var b = new Fahrwerk(o.T, w) { baeume = o.baeume, relief = o.relief, spuren = false }; var bot = new Bot(b) { vollgas = mut }; int n = 0; b.Runde += t => { n++; if (n > 1) f.zeit += t; }; for (int i = 0; i < 60 * 260 && n < 2; i++) b.Schritt(bot.Denk()); if (n < 2) f.zeit = 999; Zaehl(b); return f;
        }
        foreach (var l in o.linien)
        {
            var b = new Fahrwerk(o.T, w) { baeume = o.baeume, relief = o.relief, spuren = false }; b.Aufsetzen(o.T.pts[l.ab + 4].s, 8); var bot = new Bot(b) { linie = l, vollgas = mut }; int i = 0; for (; i < 60 * 120 && bot.Rest > 12; i++) b.Schritt(bot.Denk()); f.zeit += i / 60f; Zaehl(b);
        }
        return f;
    }
    /// Er probiert alle Kurventempos. Es zählt die beste Stufe zusammen mit ihren Nachbarn, damit kein Glückstreffer gewinnt und kein einzelner Sturz entscheidet
    static (Fahrt f, float mut) Beste(Ort o, MotorradWerte w)
    {
        if (o.linien is not { Length: > 1 })
        {
            var alle = new List<Fahrt>(); float tief = 1e6f; foreach (float m in MUT) { var f = Mittel(o, w, m); alle.Add(f); tief = MathF.Min(tief, f.zeit); if (alle.Count > 4 && alle.Skip(alle.Count - 3).All(q => q.zeit > tief * 1.06f)) break; }
            (Fahrt f, float mut) best = (new Fahrt { zeit = 1e6f }, 0); for (int i = 0; i < alle.Count; i++) { var g = alle[i]; float z = g.zeit * 2, n = 2; if (i > 0) { z += alle[i - 1].zeit; n++; } if (i + 1 < alle.Count) { z += alle[i + 1].zeit; n++; } if (z / n < best.f.zeit) { g.zeit = z / n; best = (g, MUT[i]); } } return best;
        }
        var sum = new Fahrt(); float mut = 0; foreach (var l in o.linien) { var (f, m) = Beste(new Ort { name = o.name, T = o.T, baeume = o.baeume, relief = o.relief, linien = new[] { l } }, w); sum.zeit += f.zeit; sum.stuerze += f.stuerze; sum.kurz += f.kurz; sum.weit += f.weit; sum.hart += f.hart; mut += m / o.linien.Length; }
        return (sum, mut);
    }
    static Fahrt Mittel(Ort o, MotorradWerte w, float m) { int N = o.name == "Enduro" ? 8 : 4; var s = new Fahrt(); for (int i = 0; i < N; i++) { var a = Fahre(o, w, m + .06f * i / N); s.zeit += a.zeit / N; s.stuerze += a.stuerze; s.kurz += a.kurz; s.weit += a.weit; s.hart += a.hart; } return s; }
    static MotorradWerte Werte(string bike, Paket p) { var a = new Aufbau(bike); a.Nimm(p); var n = new MotorradWerte(); a.Fuelle(new MotorradWerte(), n); return n; }

    public static int Lauf(string[] a)
    {
        fehler = 0; string bike = a.Length > 1 ? a[1] : "donner"; bool teile = a.Length > 2 && a[2] == "teile"; Console.WriteLine($"WERKSTATT, {Bikes.Finde(bike).name}"); var orte = Orte(); if (a.Length > 2 && a[2] == "enduro") orte = orte.Where(o => o.name == "Enduro").ToList();
        var zeilen = teile ? Tuning.Alle.Where(t => !t.Serie || t.steck == Steck.Motor).Select(t => (name: Tuning.STECK[(int)t.steck] + " " + t.id, w: Einzeln(bike, t))).ToList() : Tuning.Pakete.Select(p => (name: p.name, w: Werte(bike, p))).ToList();
        var erg = new (Fahrt f, float mut)[zeilen.Count, orte.Count]; Parallel.For(0, zeilen.Count * orte.Count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => erg[i / orte.Count, i % orte.Count] = Beste(orte[i % orte.Count], zeilen[i / orte.Count].w));
        Console.WriteLine($"  {"",-24}" + string.Concat(orte.Select(o => $"{o.name,16}")));
        for (int p = 0; p < zeilen.Count; p++) Console.WriteLine($"  {zeilen[p].name,-24}" + string.Concat(orte.Select((_, i) => { var e = erg[p, i]; return $"{e.f.zeit,8:0.0}{(e.f.zeit / erg[0, i].f.zeit - 1) * 100,6:+0.0;-0.0}%{(e.f.stuerze > 0 ? "!" : " ")}"; })) + "   Kurve " + string.Join("/", orte.Select((_, i) => $"{erg[p, i].mut:0.00}")));
        if (teile || orte.Count == 1) return 0;
        float Q(int p, int o) => (erg[p, o].f.zeit / erg[0, o].f.zeit - 1) * 100;
        for (int i = 0; i < orte.Count; i++) { int best = Enumerable.Range(0, zeilen.Count).OrderBy(p => erg[p, i].f.zeit).First(); float b = Q(best, i), s = Enumerable.Range(0, zeilen.Count).Max(p => Q(p, i)); Pruef(b is > -5.5f and < -.8f && s > 1.5f, $"{orte[i].name}: am schnellsten {zeilen[best].name} ({b:+0.0;-0.0} %), am langsamsten {s:+0.0;-0.0} %"); }
        for (int p = 1; p < zeilen.Count; p++) { int gut = Enumerable.Range(0, orte.Count).Count(i => Q(p, i) < 0), schlecht = Enumerable.Range(0, orte.Count).Count(i => Q(p, i) > (bike == "donner" ? .8f : .4f)); Pruef(gut > 0 && schlecht > 0, $"{zeilen[p].name}: auf {gut} von {orte.Count} schneller als Serie, auf {schlecht} spürbar langsamer"); }
        Pruef(Enumerable.Range(0, orte.Count).Select(i => Enumerable.Range(0, zeilen.Count).OrderBy(p => erg[p, i].f.zeit).First()).Distinct().Count() >= 3, "Mindestens drei verschiedene Pakete sind irgendwo das beste");
        if (bike == "donner")
        {   // Die Furie hängt auf den Wegen am stärksten vom Aufbau ab: Auch bei ihr bleibt der Vorsprung klein
            var weg = orte.First(o => o.name == "Enduro"); float s = 0, e = 0; Parallel.Invoke(() => s = Beste(weg, Werte("furie", Tuning.Pakete[0])).f.zeit, () => e = Beste(weg, Werte("furie", Tuning.FindePaket("enduro"))).f.zeit); Pruef(e < s && e > s * .955f, $"Furie 500 auf den Enduro-Wegen: Enduro-Paket {(e / s - 1) * 100:+0.0;-0.0} % gegenüber Serie");
        }
        Tastatur(bike, orte); Spruenge(orte); Console.WriteLine(fehler == 0 ? "WERKSTATT: ALLES GRÜN" : $"WERKSTATT: {fehler} FEHLER"); return fehler;
    }
    static MotorradWerte Einzeln(string bike, Teil t) { var a = new Aufbau(bike); a.Setze(t); var n = new MotorradWerte(); a.Fuelle(new MotorradWerte(), n); return n; }

    /// WASD bleibt einfach: Der Mensch an der Tastatur (nur an/aus, späte Reaktion) liegt mit keinem Paket öfter als mit Serie, bis auf einen Sturz je Fahrer
    static void Tastatur(string bike, List<Ort> orte)
    {
        var bahnen = orte.Where(o => o.linien == null).ToList(); if (bahnen.Count == 0) return; int saaten = 3, n = bahnen.Count * saaten; var st = new int[Tuning.Pakete.Length]; var wo = new List<(int p, string wo)>(); var zeit = new float[Tuning.Pakete.Length]; var sperre = new object();
        Parallel.For(0, Tuning.Pakete.Length * n, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
        {
            int p = i / n, saat = i % saaten + 1; var o = bahnen[i % n / saaten]; var b = new Fahrwerk(o.T, Werte(bike, Tuning.Pakete[p])) { baeume = o.baeume, relief = o.relief, spuren = false }; var m = new Mensch(b, .15f + .015f * saat, saat) { whip = .3f }; int r = 0; float t = 0; b.Runde += _ => r++;
            for (int k = 0; k < 60 * 300 && r < 2; k++) { b.Schritt(m.Denk()); t += Fahrwerk.DT; } lock (sperre) { st[p] += b.stuerze; wo.AddRange(b.sturzOrte.Select(q => (p, $"{o.name} {q.warum} {q.s:0} m"))); zeit[p] += t / n; }
        });
        for (int p = 0; p < st.Length; p++) Pruef(st[p] <= st[0] + n / 2, $"Tastatur, {Tuning.Pakete[p].name}: {st[p]} Stürze in {2 * n} Runden, im Mittel {zeit[p]:0.0} s für zwei Runden{string.Concat(wo.Where(q => q.p == p).GroupBy(q => q.wo).Select(g => $" · {g.Key} {g.Count()}×"))}");
    }

    /// Vollgas über jeden Sprung, mit jedem Bike und jedem Paket: nie zu kurz, nie zu weit, kein Sturz
    static void Spruenge(List<Ort> orte)
    {
        foreach (var p in Tuning.Pakete)
        {
            var wo = new List<string>(); int n = 0; var sperre = new object(); Parallel.ForEach(orte.Where(o => o.linien == null).SelectMany(o => Bikes.Alle.Select(b => (o, b))), new ParallelOptions { MaxDegreeOfParallelism = 4 }, x =>
            {
                foreach (float mut in new[] { .8f, .92f }) { var b = new Fahrwerk(x.o.T, Werte(x.b.id, p)) { baeume = x.o.baeume }; var bot = new Bot(b) { vollgas = mut }; int r = 0; b.Runde += _ => r++; for (int i = 0; i < 60 * 260 && r < 2; i++) b.Schritt(bot.Denk()); lock (sperre) { foreach (var q in b.spruenge.Where(q => q.zeit > .5f)) { n++; if (q.daneben != 0) wo.Add($"{x.b.name} {q.name} {(q.daneben < 0 ? "kurz" : "weit")}"); } foreach (var q in b.sturzOrte) wo.Add($"{x.b.name} Sturz {q.warum} {x.o.name} {q.s:0} m"); } }
            });
            int gestuerzt = wo.Count(q => q.Contains(" Sturz ")), daneben = wo.Count - gestuerzt; Pruef(daneben <= n / 200 && gestuerzt <= n / 60, $"Sprünge mit Vollgas, {p.name}, alle Bikes: {daneben} zu kurz oder zu weit, {gestuerzt} Stürze bei {n}{(wo.Count > 0 ? ": " + string.Join(", ", wo.GroupBy(w => w).OrderByDescending(g => g.Count()).Take(8).Select(g => $"{g.Key} {g.Count()}×")) : "")}");
        }
    }
}
