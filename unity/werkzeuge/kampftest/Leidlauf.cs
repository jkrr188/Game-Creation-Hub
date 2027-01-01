using System;
using System.Collections.Generic;
using System.Linq;
using Kampf;
using UnityEngine;

/// Was in einem Lauf mit Leid.an geschieht: Zustände, Laute, Worte
class Leidzaehler
{
    readonly Dictionary<Hirn, Leidstand> stand = new();
    readonly HashSet<Hirn> versorgte = new(), geholfen = new();
    public int verwundet, amBoden, ergeben, tot, verblutet, rueckfall, schuesseWehrloser;
    public readonly Dictionary<string, int> laute = new(), worte = new();
    public readonly HashSet<string> texte = new();
    public int Versorgt => versorgte.Count;
    public int Helfer => geholfen.Count;
    public void Laut(string art) { laute.TryGetValue(art, out int n); laute[art] = n + 1; }
    public void Wort(string art, string text) { worte.TryGetValue(art, out int n); worte[art] = n + 1; texte.Add(text); }
    public static Zone Zufallszone(float z) => z < .08f ? Zone.Kopf : z < .7f ? Zone.Rumpf : z < .85f ? Zone.Arm : Zone.Bein;

    public void Miss(Fuehrung F)
    {
        foreach (var h in F.alle)
        {
            stand.TryGetValue(h, out var alt);
            if (h.versorgt) versorgte.Add(h);
            if (h.hilft != null) geholfen.Add(h);
            if (h.leid == alt) continue;
            stand[h] = h.leid;
            // Zurück geht es nie: kein Ergebener und kein Liegender kämpft wieder
            if (h.leid < alt || h.leid == Leidstand.Ergeben && alt == Leidstand.AmBoden) { if (!(alt == Leidstand.Ergeben && h.leid == Leidstand.AmBoden)) rueckfall++; }
            switch (h.leid)
            {
                case Leidstand.Verwundet: verwundet++; break;
                case Leidstand.AmBoden: amBoden++; break;
                case Leidstand.Ergeben: ergeben++; break;
                case Leidstand.Tot: tot++; if (alt == Leidstand.AmBoden && h.blut <= 0) verblutet++; break;
            }
        }
    }
    public void Dazu(Leidzaehler l)
    {
        verwundet += l.verwundet; amBoden += l.amBoden; ergeben += l.ergeben; tot += l.tot; verblutet += l.verblutet; rueckfall += l.rueckfall; schuesseWehrloser += l.schuesseWehrloser;
        versorgte.UnionWith(l.versorgte); geholfen.UnionWith(l.geholfen); texte.UnionWith(l.texte);
        foreach (var (k, v) in l.laute) { laute.TryGetValue(k, out int n); laute[k] = n + v; }
        foreach (var (k, v) in l.worte) { worte.TryGetValue(k, out int n); worte[k] = n + v; }
    }
    public override string ToString() => $"{verwundet} verwundet, {amBoden} am Boden, {ergeben} ergeben, {tot} tot (davon {verblutet} verblutet), {Helfer} halfen, {Versorgt} versorgt"
        + "\n    Laute: " + string.Join(" ", laute.Select(l => $"{l.Key} {l.Value}")) + "\n    Worte: " + string.Join(" ", worte.Select(l => $"{l.Key} {l.Value}"));
}

/// Menschen mit Angst: Wunden, Verbluten, Aufgeben, Kameraden. Und alle Missionen damit von vorn bis hinten
static class Leidlauf
{
    public static void Alle(string daten, GegnerWerte w, Dictionary<string, WaffenWerte> waffen, Action<bool, string> P, Func<double, int, string> F, string was)
    {
        Leid.an = true;
        try
        {
            if (was is "alles" or "leid" or "leid1") { Einzeln(w, waffen, P, F); Mission1(daten, w, waffen, P, F); }
            if (was is "alles" or "leid" or "leid2") Einsaetze(daten, w, P, F, "m2", "m3", "m4");
            if (was is "alles" or "leid" or "leid3") Einsaetze(daten, w, P, F, "m5", "m6");
        }
        finally { Leid.an = false; }
    }

    static void Einzeln(GegnerWerte w, Dictionary<string, WaffenWerte> waffen, Action<bool, string> P, Func<double, int, string> F)
    {
        Console.WriteLine("\nMENSCHEN MIT ANGST (Leid.an)");
        var leer = new Strasse(null);
        Gefecht Neu(uint saat, int st = 1) { var g = new Gefecht(leer, w, waffen, st, saat) { still = true, gott = true }; g.Spieler(new(0, 0, 0)); return g; }
        GegnerTyp T(string id) => w.typen.First(t => t.id == id);

        // Einer allein, schwer getroffen: Was wird aus ihm?
        foreach (var (zone, schaden) in new[] { (Zone.Kopf, 55f), (Zone.Kopf, 30), (Zone.Rumpf, 70), (Zone.Rumpf, 45), (Zone.Rumpf, 23), (Zone.Bein, 30), (Zone.Arm, 30) })
        {
            int N = 300;
            var zahl = new int[5];
            for (uint i = 1; i <= N; i++)
            {
                var g = Neu(i);
                var h = g.Stelle(T("soldat"), new(0, 0, 20), 180, "x", false, true, false);
                g.Laufe(.1f);
                h.Treffer(schaden, zone, true, out _);
                zahl[(int)h.leid]++;
            }
            Console.WriteLine($"  {zone} {schaden,2}: " + string.Join("  ", Enumerable.Range(0, 5).Select(i => $"{(Leidstand)i} {zahl[i] * 100 / N} %")));
            if (zone == Zone.Kopf && schaden > 50) P(zahl[4] == N, "Kopftreffer mit genug Schaden sind sofort tödlich");
            if (zone == Zone.Rumpf && schaden == 23) P(zahl[0] == N, "ein leichter Treffer wirft keinen um");
        }

        // Verbluten ohne Hilfe, einmal tot, von niemandem mehr gehört
        float kurz = 999, lang = 0;
        int lebendig = 0, schuesse = 0;
        for (uint i = 1; i <= 60; i++)
        {
            var g = Neu(i);
            var h = g.Stelle(T("soldat"), new(0, 0, 20), 180, "x", false, true, false);
            g.Laufe(1.5f);
            for (int k = 0; k < 12 && h.Kampffaehig; k++) h.Treffer(k == 0 ? 50 : 8, i % 2 == 0 ? Zone.Rumpf : Zone.Bein, true, out _);
            if (h.leid != Leidstand.AmBoden) continue;
            g.beimSchuss = (x, _) => schuesse++;
            float t0 = g.F.zeit;
            for (int k = 0; k < 90 * 60 && h.lebt; k++) g.F.Schritt(1 / 60f);
            if (h.lebt) lebendig++;
            kurz = Math.Min(kurz, g.F.zeit - t0);
            lang = Math.Max(lang, g.F.zeit - t0);
        }
        P(lebendig == 0 && kurz > 10 && lang < 62, $"ohne Hilfe verblutet jeder, nach {F(kurz, 0)} bis {F(lang, 0)} s");
        P(schuesse == 0, "wer am Boden liegt, schießt nicht mehr");

        // Ein Trupp, einer nach dem anderen fällt
        var ergeben = new Dictionary<string, int>();
        var summe = new Leidzaehler();
        foreach (string typ in new[] { "soldat", "schwer", "schuetze" }) foreach (int st in new[] { 0, 1, 2 })
        {
            int n = 0;
            for (uint i = 1; i <= 60; i++)
            {
                var g = Neu(i, st);
                for (int k = 0; k < 4; k++) g.Stelle(k == 3 ? T(typ) : T("soldat"), new(-4 + k * 2.5f, 0, 18 + k % 2 * 3), 180, "x", false, true, false);
                g.Laufe(2);
                for (int k = 0; k < 3; k++)
                {
                    var h = g.F.alle[k];
                    for (int j = 0; j < 20 && h.Kampffaehig; j++) { h.Treffer(23, j % 3 == 2 ? Zone.Bein : Zone.Rumpf, true, out _); g.Laufe(.25f); }
                    g.Laufe(4);
                }
                g.Laufe(25);
                if (g.F.alle[3].leid == Leidstand.Ergeben) n++;
                summe.Dazu(g.leid);
            }
            ergeben[typ + st] = n * 100 / 60;
        }
        Console.WriteLine("  Der Letzte von vieren gibt auf: " + string.Join("  ", ergeben.Select(e => $"{e.Key} {e.Value} %")));
        Console.WriteLine("  " + summe);
        P(ergeben["soldat1"] is > 25 and < 90 && ergeben["schwer1"] < ergeben["soldat1"] / 2 && ergeben["schuetze1"] < ergeben["soldat1"] / 2, "Aufgeben: Soldaten öfter, Schwere und Scharfschützen selten");
        P(ergeben["soldat0"] >= ergeben["soldat2"], "Aufgeben: auf leicht öfter als auf schwer");
        P(summe.rueckfall == 0 && summe.schuesseWehrloser == 0, $"wer liegt oder aufgibt, kämpft nie wieder ({summe.rueckfall} Rückfälle, {summe.schuesseWehrloser} Schüsse)");
        P(summe.Versorgt > 0 && summe.Helfer > summe.Versorgt / 2, "Kameraden laufen hin und versorgen");
        foreach (string art in new[] { "schmerz", "schrei", "roecheln", "wimmern", "flehen", "name", "tod" }) P(summe.laute.ContainsKey(art), "Laut „" + art + "“ kommt vor");

        // Rechenzeit und Müll, wenn viele liegen
        var m = Neu(3);
        for (int i = 0; i < 24; i++) m.Stelle(T("soldat"), new(-12 + i % 8 * 3, 0, 15 + i / 8 * 4), 180, "t" + i / 4, false, true, false);
        m.Laufe(3);
        for (int i = 0; i < 12; i++) for (int j = 0; j < 20 && m.F.alle[i].Kampffaehig; j++) m.F.alle[i].Treffer(23, Zone.Bein, true, out _);
        m.Laufe(2);
        long muell = GC.GetAllocatedBytesForCurrentThread();
        var uhr = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 900; i++) m.F.Schritt(1 / 60f);
        muell = GC.GetAllocatedBytesForCurrentThread() - muell;
        P(uhr.Elapsed.TotalMilliseconds / 900 < 1.5 && muell < 60000, $"24 Mann, 12 am Boden: {F(uhr.Elapsed.TotalMilliseconds / 900, 3)} ms je Schritt, {muell} Byte Müll in 15 s");
    }

    static void Mission1(string daten, GegnerWerte w, Dictionary<string, WaffenWerte> waffen, Action<bool, string> P, Func<double, int, string> F)
    {
        for (int st = 0; st < 3; st++)
        {
            var str = new Strasse(daten + "/strasse-m1.json");
            const int N = 4;
            int siege = 0, haenger = 0, wand = 0, ruck = 0, zielende = 0;
            float zeit = 0, schaden = 0;
            var l = new Leidzaehler();
            for (int i = 0; i < N; i++)
            {
                foreach (var p in str.deckung) { p.besetzt = null; p.gesperrtBis = 0; }
                var g = new Gefecht(str, w, waffen, st, (uint)(i * 77 + 5)) { gott = true };
                g.StelleMission();
                g.Laufe(420);
                if (g.sieg) { siege++; zeit += g.F.zeit; }
                else foreach (var h in g.F.alle.Where(h => h.Kampffaehig)) Console.WriteLine($"    Lauf {i}, Spieler {g.F.spieler.ort}, {g.F.zeit:F0} s, übrig: {h.typ} {h.zustand} {h.leid} {h.ort} {h.Spur}");
                haenger += g.haenger; wand += g.inWand; ruck += g.ruckT; zielende = Math.Max(zielende, g.maxZielende); schaden += g.schaden / N;
                l.Dazu(g.leid);
            }
            Console.WriteLine($"\nm1 {w.stufen[st].id}: {siege}/{N} geschafft, Mittel {F(siege > 0 ? zeit / siege : 0, 0)} s, {F(schaden, 0)} Schaden am Bot\n    {l}");
            P(siege == N, $"m1 {w.stufen[st].id}: läuft mit Verwundeten und Ergebenen durch");
            P(l.rueckfall == 0 && l.schuesseWehrloser == 0, $"m1 {w.stufen[st].id}: kein Wehrloser kämpft wieder");
            P(haenger <= N && wand == 0 && ruck == 0 && zielende <= 2, $"m1 {w.stufen[st].id}: {haenger} Hänger, {wand} in der Wand, {ruck} Rucke, höchstens {zielende} zielen");
        }
    }

    static void Einsaetze(string daten, GegnerWerte w, Action<bool, string> P, Func<double, int, string> F, params string[] ids)
    {
        foreach (string id in ids) for (int st = 0; st < 3; st++) for (int saat = 0; saat < 3; saat++)
        {
            var e = new Einsatzlauf(daten, id, w, st, 11 + st + saat * 31);
            e.Laufe(id is "m2" or "m5" or "m6" ? 600 : 300);
            bool gut = e.ergebnis is { geschafft: true };
            P(gut, $"{id} {w.stufen[st].id} {saat}: {(gut ? "geschafft nach " + F(e.M.Kette.Zeit, 0) + " s" : e.ergebnis?.text ?? "hängt bei " + e.M.Kette.Aktuell?.werte.id + ", Bot " + e.SpielerOrt)} · {e.gestellt} Gegner · {e.leid}");
            P(e.leid.rueckfall == 0 && e.leid.schuesseWehrloser == 0 && e.meiste <= 13 && e.inWand == 0, $"{id} {w.stufen[st].id} {saat}: höchstens {e.meiste} Kämpfer, {e.inWand} in der Wand, kein Wehrloser schießt");
        }
    }
}
