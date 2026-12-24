using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

/// Automatischer Fahrtest ohne Bild: ein sauberer Bot und mehrere „grobe“ (Tastatur an/aus, 0,2 s Verzögerung) fahren Runden.
/// Aufruf: Programm mit -fahrtest <datei> oder im Editor MotocrossBau.Fahrtest
public static class Fahrtest
{
    public static string Lauf(MotorradWerte werte, int grobe = 12)
    {
        var uhr = System.Diagnostics.Stopwatch.StartNew(); var T = new Strecke(); var hindernisse = new Bewuchs(T).Hindernisse().ToList(); var c = CultureInfo.InvariantCulture; var o = new StringBuilder(); string F(float v, string f = "0.0") => v.ToString(f, c);
        o.AppendLine($"Strecke {F(T.L, "0")} m, {T.teile.Count(f => f.art == "sprung")} Sprünge, gebaut in {uhr.ElapsedMilliseconds} ms");
        foreach (var f in T.teile.Where(f => f.art == "sprung")) o.AppendLine($"  {f.name,-15} bei {F(f.s, "0"),4} m: Anfahrt {F(f.v0 * 3.6f, "0")} km/h (geht mit {F(f.min * 3.6f, "0")}–{F(f.max * 3.6f, "0")}), Lücke {F(f.luecke)} m, Hang {F(f.hang)} m");
        (List<float> r, Fahrwerk b) Fahre(bool grob, int saat, int runden) { var b = new Fahrwerk(T, werte); b.baeume.AddRange(hindernisse); var bot = new Bot(b, grob, saat); var zeiten = new List<float>(); b.Runde += zeiten.Add; for (int i = 0; i < 60 * 240 * runden && zeiten.Count < runden; i++) { b.Schritt(bot.Denk()); if (float.IsNaN(b.x + b.y + b.tempo)) { o.AppendLine("FEHLER: ungültige Zahl"); break; } } return (zeiten, b); }
        var (r, s) = Fahre(false, 1, 3); o.AppendLine($"SAUBER: Runden {string.Join(" / ", r.Select(x => F(x, "0.00")))} s, Stürze {s.stuerze}, Sprünge {s.spruenge.Count}, weiteste {F(s.spruenge.Count > 0 ? s.spruenge.Max(x => x.weite) : 0)} m");
        foreach (var x in s.spruenge.Where(x => x.zeit > .5f).Take(16)) o.AppendLine($"  {x.name,-24} {F(x.weite),5} m weit, {F(x.hoehe)} m hoch, {F(x.zeit, "0.00")} s, Aufprall {F(x.aufprall)}, Note {x.note}{(x.daneben < 0 ? " ZU KURZ" : x.daneben > 0 ? " ZU WEIT" : "")}");
        // Vollgas über jeden Sprung: gute, mittlere und schlechte Kurvenausfahrt. Wo im Landehang setzt man auf (0 % = Kante oben, 100 % = unten)?
        var voll = new List<(string name, float wo, float auf, float v)>(); int vs = 0; string wer = ""; foreach (float ecke in new[] { .75f, .85f, .95f, 1.05f })
        {
            var b = new Fahrwerk(T, werte); b.baeume.AddRange(hindernisse); var bot = new Bot(b) { vollgas = ecke }; int runden = 0; b.Runde += _ => runden++; float ab = 0; b.Absprung += () => ab = b.tempo; b.Landung += q => { if (q.zeit < .5f) return; var f = T.teile.Find(f => f.art == "sprung" && q.name.StartsWith(f.name)); if (f != null) voll.Add((f.name, (b.s - f.s - f.rampe - f.luecke) / f.hang * 100, q.aufprall, ab)); };
            for (int i = 0; i < 60 * 300 && runden < 3; i++) b.Schritt(bot.Denk()); vs += b.stuerze; foreach (var q in b.sturzOrte) wer += $" {q.warum} bei {T.Bei(q.s, 12, 25)?.name ?? F(q.s, "0") + " m"}";
        }
        o.AppendLine($"VOLLGAS (4 Fahrer, je 3 Runden): Stürze {vs}{wer}, zu kurz {voll.Count(q => q.wo < 0)}, zu weit {voll.Count(q => q.wo > 100)} von {voll.Count}");
        foreach (var g in voll.GroupBy(q => q.name)) o.AppendLine($"  {g.Key,-15} ab mit {F(g.Min(q => q.v) * 3.6f, "0")}–{F(g.Max(q => q.v) * 3.6f, "0")} km/h, landet bei {F(g.Min(q => q.wo), "0")}–{F(g.Max(q => q.wo), "0")} % vom Hang, Aufprall bis {F(g.Max(q => q.auf))}{(g.Any(q => q.wo < 0) ? " ZU KURZ" : "")}{(g.Any(q => q.wo > 100) ? " ZU WEIT" : "")}");
        // Whips: A oder D den ganzen Flug halten bzw. nach 0,55 s loslassen. Muss vor der Landung von selbst gerade werden
        foreach (float halten in new[] { .55f, 9f }) { int st0 = 0, n0 = 0, gut0 = 0; float weit = 0; foreach (int seite in new[] { -1, 1 }) { var b = new Fahrwerk(T, werte); b.baeume.AddRange(hindernisse); var bot = new Bot(b) { vollgas = .9f }; bool fertig = false; b.Runde += _ => fertig = true; float luft = 0; b.Landung += q => { if (q.zeit > .8f) { n0++; if (q.note > 0) gut0++; } }; for (int i = 0; i < 60 * 200 && !fertig; i++) { var e = bot.Denk(); luft = b.boden ? 0 : luft + Fahrwerk.DT; if (luft > 0 && luft < halten) e.lenken = seite; b.Schritt(e); weit = Mathf.Max(weit, Mathf.Abs(b.Whip)); } st0 += b.stuerze; } o.AppendLine($"WHIP {(halten > 5 ? "ganzer Flug" : F(halten, "0.00") + " s")}: bis {F(weit * Mathf.Rad2Deg, "0")}°, {gut0} von {n0} Landungen sauber, Stürze {st0}"); }
        var alle = Enumerable.Range(1, grobe).Select(i => Fahre(true, i, 2)).ToList(); var z = alle.SelectMany(a => a.r).ToList(); int st = alle.Sum(a => a.b.stuerze), rd = Mathf.Max(1, z.Count); var sp = alle.SelectMany(a => a.b.spruenge).Where(x => x.zeit > .5f).ToList();
        o.AppendLine($"GROB ({grobe} Fahrer, je 2 Runden): fertig {z.Count}/{grobe * 2}, Rundenzeit {F(z.DefaultIfEmpty().Min())}–{F(z.DefaultIfEmpty().Max())} s, Stürze je Runde {F(st / (float)rd, "0.00")}, Landungen perfekt {sp.Count(x => x.note == 2) * 100 / Mathf.Max(1, sp.Count)} %, gut {sp.Count(x => x.note == 1) * 100 / Mathf.Max(1, sp.Count)} %, hart {sp.Count(x => x.note == 0) * 100 / Mathf.Max(1, sp.Count)} %");
        foreach (var g in alle.SelectMany(a => a.b.sturzOrte).GroupBy(q => q.warum + " bei " + (T.Bei(q.s, 12, 25)?.name ?? "Kurve/Gerade")).OrderByDescending(g => g.Count()).Take(8)) o.AppendLine($"  Sturz: {g.Key} {g.Count()}×");
        foreach (var g in sp.Where(x => x.note == 0).GroupBy(x => x.name).OrderByDescending(g => g.Count()).Take(6)) o.AppendLine($"  hart: {g.Key} {g.Count()}×"); o.Append($"Rechenzeit {uhr.ElapsedMilliseconds} ms"); return o.ToString();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Los() { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-fahrtest"); if (i < 0 || i + 1 >= a.Length || Application.isEditor) return; var t = Lauf(new MotorradWerte()); File.WriteAllText(a[i + 1], t); Debug.Log(t); Application.Quit(); }
}
