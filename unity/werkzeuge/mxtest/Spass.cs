using System;
using System.Collections.Generic;
using System.Linq;
using Mx;
using UnityEngine;

/// Ist es schwer genug und nicht zu schwer? Verschieden gute Tastatur-Fahrer fahren jedes Event mehrmals.
/// dotnet run -c Release --project unity/werkzeuge/mxtest -- spass [Events mit Komma] [rookie]
/// Je Lauf: Platz (P), Runde des K.O. (R) oder Vorsprung in Metern, Zeit, perfekte Landungen, Stürze, Punkte ohne Stufenfaktor, Sterne, + = Sollzeit geschafft
static class Spass
{
    /// lang = so lange hält er jede Taste zu lange fest (s), blick = wie weit er vorausschaut
    record Typ(string name, float reaktion, float blick, float lang);
    static readonly Typ ANFAENGER = new("Anfänger", .235f, 1, .03f), GEUEBT = new("Geübt", .19f, 1, 0);
    static readonly Typ[] LEUTE = { new("Unsicher", .28f, 1, .06f), ANFAENGER, GEUEBT, new("Sehr gut", .13f, 1.15f, 0) };

    /// Ein ganzes Event vom Gatter bis zum Ergebnis, ohne Unity. saat = welcher Versuch
    static Ergebnis Fahre(Lauf l, int stufe, Typ m, int saat, Strecke T, List<Vector4> baeume)
    {
        var w = new MotorradWerte();
        var b = new Fahrwerk(T, w) { baeume = baeume };
        var feld = l.gegner > 0 ? new Feld(T, w, b, l.gegner, stufe, l.modus == Modus.Rennen ? l.runden : 0) : null;
        for (int k = 1; k < saat; k++) feld?.Neustart();
        var r = new Rennen(l, stufe, b, feld);
        b.Landung += r.flow.Landung;
        var wer = new Mensch(b, m.reaktion + .008f * saat, saat * 7) { blick = m.blick, zuLang = m.lang, whip = .3f };
        for (int i = 0; i < 60 * 600 && r.phase != Phase.Ziel; i++)
        {
            if (r.Ampel() || r.phase == Phase.Start) continue;
            b.Schritt(wer.Denk());
            feld?.Schritt();
            r.Schritt();
        }
        return r.ergebnis;
    }

    static (Strecke T, List<Vector4> baeume) Ort(Lauf l)
    {
        Strecken.Aktiv = l.strecke;
        var T = new Strecke(l.strecke);
        return (T, new Bewuchs(T).Hindernisse().ToList());
    }

    /// Grobe Grenzen für mxtest: Rookie darf nicht unschaffbar werden, Profi nicht geschenkt
    public static void Pruefe(Action<bool, string> pruef)
    {
        foreach (var l in Kampagne.Alle.Where(l => l.modus != Modus.Geist))
        {
            var (T, baeume) = Ort(l);
            var rookie = Enumerable.Range(1, 4).Select(s => Fahre(l, 0, ANFAENGER, s, T, baeume)).ToList();
            string wie = string.Join(" ", rookie.Select(e => e == null ? "–" : (e.geschafft ? "ja" : "nein") + (l.modus == Modus.Rennen ? "/P" + e.platz : "")));
            bool gut = rookie.All(e => e != null) && rookie.Any(e => e.geschafft && (l.modus != Modus.Rennen || e.platz == 1));
            if (l.modus == Modus.KO) gut = gut && rookie.Count(e => e.geschafft) >= 3; // ausgeschieden ist ausgeschieden: Das darf auf Rookie nicht die Regel sein
            pruef(gut, $"{l.name}: Ein Anfänger mit Tastatur kann auf Rookie gewinnen ({wie})");
            if (l.modus != Modus.Rennen) continue;
            var profi = Enumerable.Range(1, 3).Select(s => Fahre(l, 2, GEUEBT, s, T, baeume)).ToList();
            pruef(profi.All(e => e != null) && profi.Any(e => e.platz > 1), $"{l.name}: Profi ist für Geübte nicht geschenkt ({string.Join(" ", profi.Select(e => "P" + e?.platz))})");
        }
    }

    public static void Messen(string[] a)
    {
        foreach (var info in Strecken.Alle) Bots(info.id);
        foreach (var l in Kampagne.Alle)
        {
            if (a.Length > 1 && !a[1].Split(',').Contains(l.id)) continue;
            var (T, baeume) = Ort(l);
            for (int stufe = 0; stufe < (a.Length > 2 ? 1 : 3); stufe++) foreach (var m in LEUTE)
            {
                string o = string.Concat(Enumerable.Range(1, 6).Select(s => " | " + Zeile(l, stufe, Fahre(l, stufe, m, s, T, baeume))));
                Console.WriteLine($"{l.id,-7}{Kampagne.Stufen[stufe].name,-8}{m.name,-9} soll {Kampagne.Sollzeit(l, stufe):0}{o}");
            }
        }
    }
    static string Zeile(Lauf l, int stufe, Ergebnis e)
    {
        if (e == null) return "–";
        var v = Wertung.Rechne(l, stufe, e);
        string wie = l.modus switch { Modus.Rennen => "P" + e.platz, Modus.KO => "R" + e.runde, _ => $"{e.knapp:0}m" };
        return $"{(e.geschafft ? "" : "X")}{wie} {e.zeit:0.0}s {e.perfekt}/{l.perfekt} st{e.stuerze} {v.punkte / Kampagne.Stufen[stufe].punkte:0} {v.sterne}*{(v.schnell ? "+" : "")}";
    }
    /// Die beste Zeit zum Vergleich: drei Runden sauberer Bot, allein auf der Strecke
    static void Bots(string strecke)
    {
        var T = new Strecke(strecke);
        string o = strecke + " Bots:";
        foreach (float v in new[] { .85f, .95f, 1f, 1.05f })
        {
            var b = new Fahrwerk(T, new MotorradWerte());
            b.baeume.AddRange(new Bewuchs(T).Hindernisse());
            var bot = new Bot(b) { vollgas = v };
            var t = new List<float>();
            b.Runde += t.Add;
            for (int i = 0; i < 60 * 300 && t.Count < 3; i++) b.Schritt(bot.Denk());
            o += $"  {v:0.00}: {t.Sum():0.0} s, {b.stuerze} Stürze";
        }
        Console.WriteLine(o);
    }
}
