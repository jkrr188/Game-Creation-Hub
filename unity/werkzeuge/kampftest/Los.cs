using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Kampf;
using Newtonsoft.Json;
using UnityEngine;

// Kampftest ohne Unity: echte Köpfe (Hirn, Fuehrung) auf der echten Straße gegen einen Bot
static class Los
{
    static string daten;
    static GegnerWerte werte;
    static Dictionary<string, WaffenWerte> waffen;
    static int fehler;
    static void Pruefe(bool ok, string was) { Console.WriteLine((ok ? "OK    " : "FEHLER ") + was); if (!ok) fehler++; }
    static string F(double v, int n = 1) => v.ToString("F" + n, CultureInfo.InvariantCulture);

    static int Main(string[] a)
    {
        var o = new DirectoryInfo(AppContext.BaseDirectory);
        while (o != null && !Directory.Exists(Path.Combine(o.FullName, "unity/GameCreationHub"))) o = o.Parent;
        daten = Path.Combine(o.FullName, "unity/GameCreationHub/Assets/Daten/haeuserkampf");
        werte = JsonConvert.DeserializeObject<GegnerWerte>(File.ReadAllText(daten + "/gegner.json"));
        waffen = JsonConvert.DeserializeObject<WaffenWerte[]>(File.ReadAllText(daten + "/waffen.json")).ToDictionary(w => w.id);
        string was = a.Length > 0 ? a[0] : "alles";
        if (was is "alles" or "taktik") GegenBrowser(o.FullName);
        if (was is "alles" or "duell") Duelle();
        if (was is "alles" or "m1") Mission();
        if (was is "alles" or "faelle") Faelle();
        if (was is "alles" or "einsaetze") Einsatzlauf.Alle(daten, werte, Pruefe, F);
        if (was is "alles" or "rausch") Rauschlauf.Alles(Path.GetDirectoryName(daten), Pruefe);
        if (was.StartsWith("leid") || was == "alles") Leidlauf.Alle(daten, werte, waffen, Pruefe, F, was);
        Console.WriteLine(fehler == 0 ? "ALLES GRÜN" : fehler + " FEHLER");
        return fehler == 0 ? 0 : 1;
    }
    /// Dieselben Eingaben durch taktik.js (Node) und Taktik.cs: Jede Zahl muss gleich sein
    static void GegenBrowser(string wurzel)
    {
        string skript = "const { rollen, deckungsWert, trefferChance } = await import(process.env.WURZEL + '/unity/werkzeuge/kampftest/taktik.js')" + @"
let s = 1; const z = () => (s = s * 16807 % 2147483647) / 2147483647, r = (a, b) => a + z() * (b - a), typ = ['soldat', 'schwer', 'sturm', 'schild', 'schuetze']
const aus = { chance: [], wert: [], rollen: [] }
for (let i = 0; i < 400; i++) { const q = [r(0, 90), r(0, 9), r(0, 1), z() < .5 ? 1 : 0, r(0, 1), Math.floor(r(0, 4))]; aus.chance.push([...q, trefferChance({ dist: q[0], quer: q[1], deckung: q[2], supp: !!q[3], genau: q[4], salve: q[5] })]) }
for (let i = 0; i < 2000; i++) { const w = r(0, 6.283), q = [r(-15, 15), r(-15, 15), Math.sin(w), Math.cos(w), r(-20, 20), r(-20, 20), Math.floor(r(0, 3))], v = deckungsWert({ x: q[0], y: 0, z: q[1], nx: q[2], nz: q[3] }, { von: { x: 0, y: 0, z: 0 }, spieler: { x: q[4], z: q[5] }, zeit: 1, vor: q[6] === 1, zurueck: q[6] === 2 }); aus.wert.push([...q, v === -Infinity ? -999 : v]) }
for (let i = 0; i < 300; i++) { const n = 1 + Math.floor(r(0, 8)), t = Array.from({ length: n }, () => ({ pos: { x: r(-20, 20), z: r(10, 40) }, hp: r(1, 100), maxHp: 100, sees: z() < .5, typ: typ[Math.floor(r(0, 5))] })), m = rollen(t, { spieler: { x: 0, z: 0 } }); aus.rollen.push(t.map(e => ({ x: e.pos.x, z: e.pos.z, hp: e.hp, sieht: e.sees, typ: e.typ, rolle: m.get(e) }))) }
console.log(JSON.stringify(aus))";
        var start = new System.Diagnostics.ProcessStartInfo("node") { RedirectStandardOutput = true, UseShellExecute = false };
        start.ArgumentList.Add("--input-type=module");
        start.ArgumentList.Add("-e");
        start.ArgumentList.Add(skript);
        start.Environment["WURZEL"] = wurzel;
        Newtonsoft.Json.Linq.JObject d;
        try { using var p = System.Diagnostics.Process.Start(start); d = Newtonsoft.Json.Linq.JObject.Parse(p.StandardOutput.ReadToEnd()); }
        catch (Exception e) { Pruefe(false, "Vergleich mit taktik.js ging nicht: " + e.Message); return; }
        float chance = 0, wert = 0;
        foreach (var q in d["chance"]) chance = Math.Max(chance, Math.Abs(Taktik.Trefferchance((float)q[0], (float)q[1], (float)q[2], (int)q[3] == 1, (float)q[4], (int)q[5]) - (float)q[6]));
        int brauchbar = 0;
        foreach (var q in d["wert"])
        {
            var dp = new Deckungspunkt { ort = new((float)q[0], 0, (float)q[1]), normale = new((float)q[2], 0, (float)q[3]) };
            float w = Taktik.DeckungsWert(dp, new(0, 0, 0), new((float)q[4], 0, (float)q[5]), null, 1, (int)q[6] == 1, (int)q[6] == 2);
            if (w > -900) brauchbar++;
            wert = Math.Max(wert, Math.Abs((w == Taktik.NIE ? -999 : w) - (float)q[7]));
        }
        int falsch = 0, zahl = 0;
        var F0 = new Fuehrung(NeuLeer(), null) { basis = werte.basis, stufe = werte.stufen[1] };
        var neu = new Rolle[16];
        foreach (var t in d["rollen"])
        {
            var trupp = new List<Hirn>();
            foreach (var m in t) trupp.Add(new Hirn(F0, new GegnerTyp { id = (string)m["typ"] }, new((float)m["x"], 0, (float)m["z"]), 0, default, 0) { hp = (float)m["hp"], maxHp = 100, sieht = (bool)m["sieht"] });
            Taktik.Rollen(trupp, new(0, 0, 0), neu);
            int i = 0;
            foreach (var m in t) { zahl++; if (neu[i++].ToString().ToLowerInvariant() != (string)m["rolle"]) falsch++; }
        }
        Console.WriteLine("\nGLEICH WIE IM BROWSER (taktik.js)");
        Pruefe(chance < 1e-4f, $"Trefferchance: 400 Fälle, größte Abweichung {chance:E1}");
        Pruefe(wert < 1e-3f, $"Deckungswert: 2000 Fälle ({brauchbar} brauchbar), größte Abweichung {wert:E1}");
        Pruefe(falsch == 0, $"Rollen: 300 Trupps, {zahl} Mann, {falsch} anders verteilt");
    }

    static GegnerTyp Typ(string id) => werte.typen.First(t => t.id == id);
    static Strasse NeueStrasse() => new(daten + "/strasse-m1.json");

    /// Trefferchance des Browsers (taktik.js) mal Schaden, nur aus den Zahlen: Vergleichswert für das Duell
    static float Soll(GegnerTyp t, Stufe s, float dist)
    {
        var b = werte.basis;
        float p = Taktik.Trefferchance(dist, 0, 0, false, b.accuracy * s.genau * t.ziel, 5), schaden = b.damage * s.schaden * t.schaden;
        if (t.fern) return p * schaden / (t.vorlauf + 3) * .5f; // jeder zweite Schuss fällt in die Zielpause
        float n = b.burst * t.salve + 1, zyklus = n * .135f + (t.schild > 0 ? 1.4f + .3f : .7f) + .45f;
        // Zielrecht 3 s an, 1,2 s Pause
        return n * p * schaden / zyklus * (3 / 4.2f);
    }

    static void Duelle()
    {
        Console.WriteLine("\nDUELL 25 s, offene Straße, Spieler steht still (Mittel aus 30 Läufen)");
        Console.WriteLine("Typ        Stufe    m  1. Schuss  1. Treffer  Quote   Schaden/s  Browser-Formel");
        foreach (var t in werte.typen) for (int st = 0; st < 3; st++) foreach (float d in st == 1 ? new[] { 12f, 22, 34 } : new[] { 22f })
        {
            float schuss = 0, treffer = 0, quote = 0, dps = 0;
            const int N = 30;
            int mitTreffer = 0;
            for (int i = 0; i < N; i++)
            {
                var g = new Gefecht(NeuLeer(), werte, waffen, st, (uint)(i + 1)) { still = true, gott = true };
                g.Spieler(new(0, 0, 0));
                // Rücken frei, keine Deckung: reiner Schusswechsel
                g.Stelle(t, new(0, 0, d), 180, "x", false, false, false);
                g.Laufe(25);
                schuss += g.ersterSchuss / N;
                if (g.ersterTreffer < 99) { treffer += g.ersterTreffer; mitTreffer++; }
                quote += g.gezielt > 0 ? g.treffer / (float)g.gezielt / N : 0;
                dps += g.schaden / Math.Max(1, 25 - g.ersterSchuss) / N;
            }
            Console.WriteLine($"{t.id,-10} {werte.stufen[st].id,-7} {d,3}  {F(schuss),6} s   {F(mitTreffer > 0 ? treffer / mitTreffer : 99),6} s   {F(quote * 100, 0),4} %   {F(dps),6}     {F(Soll(t, werte.stufen[st], d)),6}");
            if (st == 1 && d == 22) Pruefe(schuss > .5f && treffer / Math.Max(1, mitTreffer) > schuss + .6f, $"{t.id}: erste Salve geht daneben, Reaktionszeit bleibt");
        }
    }
    static Strasse leer;
    static Strasse NeuLeer() => leer ??= new Strasse(null);

    static void Mission()
    {
        for (int st = 0; st < 3; st++) foreach (bool gott in new[] { true, false })
        {
            var str = NeueStrasse();
            int laeufe = gott ? 3 : 6, siege = 0;
            float zeit = 0, tot = 0, erster = 0;
            var summe = new Gefecht(str, werte, waffen, st, 1);
            for (int i = 0; i < laeufe; i++)
            {
                foreach (var p in str.deckung) { p.besetzt = null; p.gesperrtBis = 0; }
                var g = new Gefecht(str, werte, waffen, st, (uint)(i * 77 + 5)) { gott = gott };
                g.StelleMission();
                g.Laufe(420);
                if (g.sieg) { siege++; zeit += g.F.zeit; }
                tot += g.gefallen / (float)laeufe;
                erster += g.ersterSchuss / laeufe;
                summe.Addiere(g);
            }
            Console.WriteLine($"\nMISSION 1, {werte.stufen[st].id}, Bot {(gott ? "unverwundbar" : "sterblich")}: {siege}/{laeufe} geschafft, Mittel {F(siege > 0 ? zeit / siege : 0, 0)} s, {F(tot)} Gegner gefallen, erster Schuss nach {F(erster)} s");
            summe.Zeige(werte);
            Pruefe(summe.maxZielende <= 2, $"höchstens zwei zielen gleichzeitig (gemessen {summe.maxZielende})");
            Pruefe(summe.inWand == 0, $"nie in der Wand ({summe.inWand} Schritte)");
            Pruefe(summe.ersteSalve == 0, $"erste Salve trifft nie ({summe.ersteSalve})");
            if (gott) Pruefe(siege == laeufe, "Mission läuft durch, kein Gegner bleibt unauffindbar");
            Pruefe(summe.haenger <= laeufe, $"Hänger über 4 s: {summe.haenger} in {laeufe} Läufen");
            Pruefe(summe.wenden / summe.laufzeit < .5f, $"kein Zittern: {F(summe.wenden / summe.laufzeit, 2)} Kehrtwenden je Laufsekunde");
            Pruefe(summe.ruckT == 0, $"kein Ruck über 0,15 m je Schritt ({summe.ruckT})");
        }
    }

    static void Faelle()
    {
        Console.WriteLine("\nEINZELFÄLLE");
        // Granate vor die Füße: Wer nah steht, rennt weg
        var g = new Gefecht(NeueStrasse(), werte, waffen, 1, 3) { still = true, gott = true };
        g.Spieler(new(25.8f, 0, -60));
        var h = g.Stelle(Typ("soldat"), new(25.8f, 0, -30), 180, "x", false, true, false);
        g.Laufe(1.5f);
        var wurf = h.ort + new Vector3(1, 0, 0);
        g.F.MeldeGranate(wurf, 2.4f);
        g.Laufe(2.4f);
        Pruefe(Taktik.Flach(h.ort, wurf) > 5.5f, $"Granate: läuft in 2,4 s auf {F(Taktik.Flach(h.ort, wurf))} m Abstand");

        // Schild: von vorn dicht, von der Seite offen, bricht nach 320
        g = new Gefecht(NeuLeer(), werte, waffen, 1, 4) { still = true, gott = true };
        g.Spieler(new(0, 0, 0));
        h = g.Stelle(Typ("schild"), new(0, 0, 15), 180, "x", false, true, false);
        float vor = h.hp;
        h.Treffer(100, Zone.Schild, true, out _);
        Pruefe(h.hp == vor && h.HatSchild, "Schild: Treffer von vorn kosten kein Leben");
        h.Treffer(60, Zone.Schild, true, out _);
        g.Laufe(.4f);
        Pruefe(h.offen > .8f, $"Schild: schwere Treffer drücken ihn auf ({F(h.offen, 2)})");
        h.Treffer(200, Zone.Schild, true, out bool brach);
        Pruefe(brach && !h.HatSchild, "Schild: bricht nach 320 Schaden");
        h = g.Stelle(Typ("schild"), new(3, 0, 15), 180, "y", false, true, false);
        float maxOffen = 0;
        int offenSchuss = 0, zuSchuss = 0;
        g.beimSchuss = (w, s) => { if (w == h) { if (w.offen > .8f) offenSchuss++; else zuSchuss++; } };
        for (int i = 0; i < 600; i++) { g.Schritt(); maxOffen = Math.Max(maxOffen, h.offen); }
        Pruefe(offenSchuss > 0, $"Schild: beim Schießen offen ({offenSchuss} Schüsse offen, {zuSchuss} am Ende des Stoßes)");

        // Scharfschütze blitzt eine Sekunde vor jedem Schuss
        g = new Gefecht(NeuLeer(), werte, waffen, 1, 5) { still = true, gott = true };
        g.Spieler(new(0, 0, 0));
        h = g.Stelle(Typ("schuetze"), new(0, 0, 30), 180, "x", false, true, false);
        float blitzt = 0, kuerzester = 9;
        g.beimSchuss = (w, s) => { kuerzester = Math.Min(kuerzester, blitzt); blitzt = 0; };
        for (int i = 0; i < 1500; i++) { g.Schritt(); if (h.blitz > 0) blitzt += 1 / 60f; else blitzt = 0; }
        Pruefe(kuerzester > .95f && kuerzester < 1.1f, $"Scharfschütze: Glas blitzt {F(kuerzester, 2)} s vor dem Schuss");

        // Spur verloren: suchen, dann zurück auf Posten
        g = new Gefecht(NeueStrasse(), werte, waffen, 1, 6) { still = true, gott = true };
        g.Spieler(new(25.8f, 0, -60));
        for (int i = 0; i < 4; i++) g.Stelle(Typ("soldat"), new(23 + i * 2, 0, -32), 180, "s", false, true, false);
        g.Laufe(3);
        g.Spieler(new(-70, 0, 60));
        foreach (var x in g.F.alle) x.sieht = false; // er ist weg, bevor sie wieder hinschauen
        float gesucht = 0;
        for (int i = 0; i < 60 * 90; i++) { g.Schritt(); if (g.F.alle.Any(x => x.zustand == Zustand.Suche)) gesucht += 1 / 60f; }
        if (Environment.GetEnvironmentVariable("KAMPF_LOG") == "1") foreach (var x in g.F.alle) Console.WriteLine($"    {x.zustand} {x.ort.x:F1}/{x.ort.z:F1} {x.Spur}");
        Pruefe(gesucht > 8 && g.F.alle.Count(x => x.zustand == Zustand.Posten) >= 3, $"Suche: {F(gesucht, 0)} s gesucht, danach {g.F.alle.Count(x => x.zustand == Zustand.Posten)} von 4 wieder auf Posten");

        // Langes Verschanzen lockt Granaten, auf leicht nie
        foreach (int st in new[] { 0, 1 })
        {
            g = new Gefecht(NeueStrasse(), werte, waffen, st, 7) { still = true, gott = true };
            g.Spieler(new(25.8f, 0, -60));
            for (int i = 0; i < 4; i++) g.Stelle(Typ("soldat"), new(22 + i * 2.5f, 0, -38), 180, "s", false, true, false);
            g.Laufe(40);
            Pruefe(st == 0 ? g.granaten == 0 : g.granaten is >= 1 and <= 4 && g.ersteGranate > 4, $"Granaten in 40 s auf {werte.stufen[st].id}: {g.granaten}" + (g.granaten > 0 ? $", erste nach {F(g.ersteGranate)} s" : ""));
        }

        // Rechenzeit und Müll mit 16 Gegnern im Gefecht (Sicht und Wege rechnet hier der Test selbst, nicht Unity)
        g = new Gefecht(NeueStrasse(), werte, waffen, 1, 8) { still = true, gott = true };
        g.Spieler(new(25.8f, 0, -20));
        for (int i = 0; i < 16; i++) g.Stelle(werte.typen[i % 5], new(20 + i % 4 * 3, 0, 5 + i / 4 * 4), 180, "t" + i / 4, false, true, false);
        g.Laufe(10);
        long muell = GC.GetAllocatedBytesForCurrentThread();
        int s0 = g.str.sichten, w0 = g.str.wege;
        var uhr = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 1800; i++) { g.Bild(); g.F.Schritt(1 / 60f); }
        double ms = uhr.Elapsed.TotalMilliseconds / 1800;
        muell = GC.GetAllocatedBytesForCurrentThread() - muell;
        Pruefe(ms < 1.5, $"16 Gegner: {F(ms, 3)} ms je Schritt samt Ersatz-Wegsuche, {F((g.str.sichten - s0) / 1800.0)} Sichtlinien und {F((g.str.wege - w0) / 1800.0, 2)} Wege je Schritt");
        Pruefe(muell < 20000, $"Müll in 30 s: {muell} Byte");
    }
}
