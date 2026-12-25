using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Sternensprung;
using UnityEngine;

/// dotnet run -c Release --project unity/werkzeuge/sterntest [-- level …]
static class Los
{
    static int fehler;
    static void Pruef(bool ok, string was)
    {
        if (!ok) fehler++;
        Console.WriteLine($"  {(ok ? "ok    " : "FEHLER")} {was}");
    }

    static int Main(string[] a)
    {
        string daten = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../GameCreationHub/Assets/Daten/sternensprung"));
        var opt = new JsonSerializerOptions { IncludeFields = true };
        Gefuehl();
        Klang();
        foreach (string id in new[] { "inseln", "wolken", "turm", "finale" })
        {
            string pfad = Path.Combine(daten, id + ".json");
            if (a.Any(x => x != "-v") && !a.Contains(id)) continue;
            if (!File.Exists(pfad)) { Pruef(false, id + ".json fehlt"); continue; }
            var l = JsonSerializer.Deserialize<Level>(File.ReadAllText(pfad), opt);
            Console.WriteLine($"{l.name} ({l.teile.Length} Bausteine)");
            Wege(l, a.Contains("-v"));
            Plattformen(l);
            Sterne(l);
        }
        Console.WriteLine(fehler == 0 ? "ALLES GRÜN" : fehler + " FEHLER");
        return fehler == 0 ? 0 : 1;
    }

    static void Wege(Level l, bool viel)
    {
        var uhr = System.Diagnostics.Stopwatch.StartNew();
        var bot = Bot.Rechne(l, new HeldWerte());
        foreach (var e in bot.etappen)
            if (viel || !e.geschafft) Console.WriteLine($"    {(e.geschafft ? "" : "NICHT ")}{e.von} → {e.nach}: {e.plan.art}, warte {e.plan.warte}, seite {e.plan.seite}, rand {e.plan.rand}, {e.sekunden:0.0} s, Luft {e.luft:0.00} s");
        Pruef(bot.angekommen, $"Bot erreicht das Portal in {bot.zeit:0.0} s (Soll {string.Join("/", l.soll)}), {bot.etappen.Count} Etappen, gerechnet in {uhr.ElapsedMilliseconds} ms");
        Console.WriteLine("    Sprungarten: " + string.Join(", ", bot.etappen.GroupBy(e => e.plan.art).Select(g => $"{g.Key} {g.Count()}")) + $", nebenbei {bot.sterne} Sterne");
        Kamera(l, bot);
        Spielraum(l);
    }

    /// Alle Sprünge noch einmal von einem ruhigen Stand aus: wie viel zu früh darf man abspringen, und reicht dafür der Doppelsprung?
    static void Spielraum(Level l)
    {
        var w = new HeldWerte(); var weg = Bot.Weg(l); int schwer = 0; string engste = ""; float enge = 9;
        for (int i = 1; i < weg.Count; i++)
        {
            var von = l.teile[weg[i - 1]];
            if (von.art is "trampolin") continue;
            if (l.teile[weg[i]].art is "trampolin" or "ziel" || von.art == "bruecke") continue;
            float frueh = -1;
            foreach (float rand in new[] { 1.6f, 1.2f, .8f, .5f, .25f })
            {
                var welt = new Welt(l); var h = new Held(welt, w);
                var p = von.pos; if (von.art == "insel") { var d = l.teile[weg[i]].pos - von.pos; d.y = 0; p += d.normalized * (von.r - 3.5f); }
                h.Setze(p + Vector3.up * .02f, 0); for (int k = 0; k < 4; k++) { welt.Schritt(Held.DT, 1); h.Schritt(default); }
                if (Bot.Suche(welt, h, weg[i], w, 1, out var plan, out _, out _, null, 0, rand, Bot.Art.Doppel)) { frueh = rand; break; }
            }
            if (frueh < 0) { schwer++; Console.WriteLine($"    nur mit Dash: {von.art} {von.nr} → {l.teile[weg[i]].art} {weg[i]}"); }
            else if (frueh < enge) { enge = frueh; engste = $"{von.art} {von.nr} → {l.teile[weg[i]].art} {weg[i]}"; }
        }
        Pruef(schwer == 0, $"Jeder Pflichtsprung geht mit Sprung oder Doppelsprung (ohne Dash), knappster Absprung {enge:0.00} m vor der Kante ({engste})");
    }

    /// Kamera im ganzen Bot-Lauf: nie in einem Körper, nie zu nah, ruhig
    static void Kamera(Level l, Bot bot)
    {
        var w = new HeldWerte(); var lauf = new Lauf(l, w); var s = new Sicht(); s.Springe(0);
        float nah = 99, tief = 99, ruck = 0; int n = 0, eng = 0, schnell = 0; var alt = Vector3.zero;
        foreach (var e in bot.eingaben)
        {
            lauf.Schritt(e); var h = lauf.held;
            float boden = lauf.welt.Boden(h.pos, 0, out float y, out _) ? h.pos.y - y : -1;
            s.Schritt(lauf.welt, w, h.pos, h.tempo, h.amBoden, h.dashRest > 0, boden, default, lauf.fertig, h.gier, Held.DT);
            tief = Math.Min(tief, lauf.welt.Abstand(s.ort, 3)); nah = Math.Min(nah, s.abstand); if (s.abstand < 4) eng++;
            if (n++ > 5) { float m = (s.ort - alt).magnitude * 60; ruck = Math.Max(ruck, m); if (m > 40) { schnell++; if (Environment.GetCommandLineArgs().Contains("-v")) Console.WriteLine($"      Kamera {m:0} m/s bei {n / 60f:0.00} s, Abstand {s.abstand:0.0}"); } }
            alt = s.ort;
        }
        Pruef(tief > .1f && nah > .85f && eng < n * .08f && ruck < 80, $"Kamera: kleinster Abstand zu Wänden {tief:0.00} m, nächste Lage {nah:0.0} m, {100f * eng / Math.Max(1, n):0.0} % unter 4 m, schnellste Bewegung {ruck:0} m/s, {schnell} Bilder über 40 m/s");
    }

    /// Bewegte Plattformen tragen: 30 s stehen, dann aus dem Stand hochspringen und wieder darauf landen
    static void Plattformen(Level l)
    {
        var w = new HeldWerte(); int n = 0, ab = 0, daneben = 0; float rutsch = 0;
        foreach (var b in l.teile.Where(b => (b.weg.Length > 0 || b.dreh != 0) && b.art is "block" or "scheibe" && b.Bewegt))
        {
            n++;
            foreach (float k in new[] { 0, .7f })
            {
                var welt = new Welt(l); var h = new Held(welt, w); var t = welt.teile[b.nr];
                float r = (b.art == "scheibe" ? b.r : Math.Min(b.groesse.x, b.groesse.z) / 2) * k;
                h.Setze(b.pos + new Vector3(r, .02f, 0), 0);
                Vector3 Lokal() => Welt.Drehe(h.pos - t.pos, -t.gier);
                Vector3 start = default;
                for (int i = 0; i < 1800; i++) { welt.Schritt(Held.DT, 1); h.Schritt(default); if (i == 5) start = Lokal(); }
                if (h.boden != t) { ab++; Console.WriteLine($"    abgeworfen: {b.art} {b.nr}"); continue; }
                rutsch = Math.Max(rutsch, (Lokal() - start).magnitude);
                for (int s = 0; s < 6; s++)
                {
                    for (int i = 0; i < 90; i++) { welt.Schritt(Held.DT, 1); h.Schritt(new Eingabe { springen = i == 0, halten = i < 40 }); }
                    if (h.boden != t) { daneben++; Console.WriteLine($"    Standsprung daneben: {b.art} {b.nr}, Sprung {s + 1}, Rand {k}"); break; }
                }
            }
        }
        Pruef(ab == 0 && rutsch < .05f, $"{n} bewegte Plattformen tragen 30 s lang, verrutscht {rutsch * 1000:0.0} mm");
        Pruef(daneben == 0, $"Sprünge aus dem Stand landen wieder auf der Plattform ({n} Plattformen, je 12 Sprünge)");
    }

    /// Jeder Stern: Gibt es ein Teil in der Nähe, von dem aus man ihn erreicht?
    static void Sterne(Level l)
    {
        var w = new HeldWerte(); int da = 0, n = 0;
        foreach (var s in l.teile.Where(b => b.art == "stern"))
        {
            n++; bool ok = false;
            foreach (var von in l.teile.Where(b => b.art is "insel" or "block" or "scheibe" or "band" or "wackel" or "bruecke").OrderBy(b => (b.pos - s.pos).magnitude).Take(8))
            {
                var welt = new Welt(l); var h = new Held(welt, w); var p = von.pos;
                if (von.art == "insel") { var d = s.pos - von.pos; d.y = 0; float r = d.magnitude; if (r > 4) p += d.normalized * Math.Min(von.r - 1.5f, r - 3); else p += new Vector3(0, 0, -Math.Min(3, von.r - 1)); }
                h.Setze(p + Vector3.up * .02f, 0); for (int k = 0; k < 6; k++) { welt.Schritt(Held.DT, 1); h.Schritt(default); }
                if (!h.amBoden || welt.Gefahr(h.pos) != null) continue;
                if (Bot.Suche(welt, h, von.nr, w, 1, out var plan, out _, out _, s.pos)) { ok = true; break; }
            }
            if (ok) da++; else Console.WriteLine($"    Stern {s.nr} bei {s.pos.x:0.0}/{s.pos.y:0.0}/{s.pos.z:0.0} nicht direkt erreicht");
        }
        Pruef(da == n, $"{da} von {n} Sternen sind mit Sprung, Doppelsprung oder Dash erreichbar");
    }

    // ---------- Spielgefühl ----------
    static void Gefuehl()
    {
        Console.WriteLine("Spielgefühl");
        var l = new Level { tief = -50, teile = new[] { new Baustein { art = "block", groesse = new(40, 1, 400), pos = new(0, 0, 0) }, new Baustein { nr = 1, art = "ziel", pos = new(0, 0, 900) } } };
        Held Neu() { var h = new Held(new Welt(l), new HeldWerte()); h.Setze(new(0, 0, 0), 0); for (int i = 0; i < 5; i++) h.Schritt(default); return h; }
        (float hoch, float zeit) Spring(int halten, int doppelBei)
        {
            var h = Neu(); float m = 0; int i = 0;
            for (; i < 200; i++) { h.Schritt(new Eingabe { springen = i == 0 || i == doppelBei, halten = i < halten || doppelBei > 0 && i >= doppelBei }); m = Math.Max(m, h.pos.y); if (i > 3 && h.amBoden) break; }
            return (m, i / 60f);
        }
        var voll = Spring(99, -1); var kurz = Spring(3, -1); var doppel = Spring(99, 24);
        Pruef(Math.Abs(voll.hoch - 2.6f) < .3f, $"Sprung {voll.hoch:0.00} m hoch, {voll.zeit:0.00} s in der Luft");
        Pruef(kurz.hoch < voll.hoch * .5f, $"kurz getippt {kurz.hoch:0.00} m, {kurz.zeit:0.00} s");
        Pruef(doppel.hoch > 4, $"Doppelsprung {doppel.hoch:0.00} m");
        // Anlauf, Bremsen
        var h1 = Neu(); int an = 0; while (h1.Laufen < 7.9f) { h1.Schritt(new Eingabe { lauf = new(0, 1) }); an++; } int stop = 0; while (h1.Laufen > .1f) { h1.Schritt(default); stop++; }
        Pruef(an <= 9 && stop <= 7, $"volles Tempo nach {an / 60f * 1000:0} ms, Stillstand nach {stop / 60f * 1000:0} ms");
        // Kanten-Gnade und Sprungpuffer
        bool Gnade(int spaet) { var h = Neu(); h.Setze(new(0, .01f, 199), 0); int i = 0; for (; i < 200; i++) { h.Schritt(new Eingabe { lauf = new(0, 1) }); if (!h.amBoden && i > 2) break; } for (int k = 1; k < spaet; k++) h.Schritt(new Eingabe { lauf = new(0, 1) }); bool boden = false; h.Gesprungen += a => boden = a == Sprung.Boden; h.Schritt(new Eingabe { springen = true, halten = true }); return boden; }
        Pruef(Gnade(1) && Gnade(6) && !Gnade(10), "Kanten-Gnade: 100 ms nach der Kante springt er noch, nach 167 ms nicht mehr");
        bool Puffer(int frueh) { var h = Neu(); h.Setze(new(0, 1.2f, 0), 0); var p = Neu(); p.Setze(new(0, 1.2f, 0), 0); int bis = 0; while (!p.amBoden) { p.Schritt(default); bis++; } h.luftSpruenge = 0; bool ja = false; h.Gesprungen += a => ja |= a == Sprung.Boden; for (int i = 0; i < bis + 5; i++) h.Schritt(new Eingabe { springen = i == bis - frueh, halten = true }); return ja; }
        Pruef(Puffer(6) && !Puffer(14), "Sprungpuffer: 100 ms zu früh gedrückt zählt, 233 ms nicht");
        float Weite(bool dash, bool zweit) { var h = Neu(); h.Setze(new(0, .01f, -190), 0); for (int i = 0; i < 40; i++) h.Schritt(new Eingabe { lauf = new(0, 1) }); if (dash) { h.Schritt(new Eingabe { lauf = new(0, 1), dash = true }); h.Schritt(new Eingabe { lauf = new(0, 1) }); } float z = h.pos.z; for (int i = 0; i < 200; i++) { h.Schritt(new Eingabe { lauf = new(0, 1), springen = i == 0 || zweit && i == 25, halten = true }); if (i > 3 && h.amBoden) break; } return h.pos.z - z; }
        Pruef(Weite(true, false) > Weite(false, false) + .5f, $"Weiten: Sprung {Weite(false, false):0.0} m, Weitsprung aus dem Dash {Weite(true, false):0.0} m, Doppelsprung {Weite(false, true):0.0} m");
        // Salto aus dem Umdrehen
        var hs = Neu(); for (int i = 0; i < 30; i++) hs.Schritt(new Eingabe { lauf = new(0, 1) }); hs.Schritt(new Eingabe { lauf = new(0, -1) }); hs.Schritt(new Eingabe { lauf = new(0, -1) }); bool sal = false; hs.Gesprungen += a => sal = a == Sprung.Salto; hs.Schritt(new Eingabe { lauf = new(0, -1), springen = true, halten = true }); float sm = 0; for (int i = 0; i < 60; i++) { hs.Schritt(new Eingabe { lauf = new(0, -1), halten = true }); sm = Math.Max(sm, hs.pos.y); }
        Pruef(sal && sm > 3.2f, $"Umdrehen und springen = Salto, {sm:0.00} m hoch");
        // Dash-Regler mitten im Dash auf 0 gezogen: Pip darf nicht verschwinden (Position NaN)
        var w0 = new HeldWerte(); var h0 = new Held(new Welt(l), w0); h0.Setze(new(0, 0, 0), 0);
        for (int i = 0; i < 60; i++) { if (i == 10) w0.dash = 0; h0.Schritt(new Eingabe { lauf = new(0, 1), dash = i == 5 }); }
        Pruef(h0.pos.z > 1 && h0.pos.z < 20, $"Dash-Regler mitten im Dash auf 0: Pip läuft weiter ({h0.pos.z:0.0} m)");
        // Zwei gleiche Läufe ergeben dasselbe
        var r = new System.Random(3); var ein = Enumerable.Range(0, 1200).Select(_ => new Eingabe { lauf = new((float)r.NextDouble() * 2 - 1, (float)r.NextDouble() * 2 - 1), springen = r.Next(20) == 0, halten = r.Next(2) == 0, dash = r.Next(60) == 0, stampfen = r.Next(90) == 0 }).ToArray();
        var x1 = Neu(); var x2 = Neu(); foreach (var e in ein) { x1.Schritt(e); x2.Schritt(e); }
        Pruef(x1.pos.x == x2.pos.x && x1.pos.y == x2.pos.y && x1.pos.z == x2.pos.z, "gleiche Eingaben ergeben genau den gleichen Lauf");
    }

    // ---------- Klang ----------
    static void Klang()
    {
        const int RATE = 48000;
        float Pegel(string[] was, float musik, float sek, int stueck, out float spitze)
        {
            var m = new SternMischung(RATE) { Musik = musik, Laut = .8f, Stueck = stueck }; double s = 0; spitze = 0; int n = (int)(sek * RATE);
            for (int i = 0; i < n; i++)
            {
                if (i % (RATE / 4) == 0 && was.Length > 0) m.Spiele(was[i / (RATE / 4) % was.Length], 1 + i / RATE % 9);
                m.Naechster(out float l, out float r); if (float.IsNaN(l) || float.IsNaN(r)) { spitze = 99; return 0; }
                spitze = Math.Max(spitze, Math.Max(Math.Abs(l), Math.Abs(r))); s += l * l;
            }
            return (float)Math.Sqrt(s / n);
        }
        string[] alle = { "sprung", "doppel", "salto", "weit", "wand", "dash", "trampolin", "landen", "stampf", "knacks", "quietsch", "schritt", "muenze", "stern", "alleSterne", "checkpoint", "stachel", "absturz", "zurueck", "ziel", "rakete" };
        string leise = alle.OrderBy(a => Pegel(new[] { a }, 0, 1.5f, 0, out _)).First(); float stumm = Pegel(new[] { leise }, 0, 1.5f, 0, out _), alles = Pegel(alle, .6f, 12, 0, out float sp);
        Pruef(stumm > .0005f && sp < .95f, $"Jeder der {alle.Length} Klänge ist hörbar (leisester {leise} {stumm:0.0000}), zusammen höchstens {sp:0.00}, Mittel {alles:0.000}");
        for (int i = 0; i < 4; i++) { float p = Pegel(new string[0], .5f, 40, i, out float x); Pruef(p > .01f && p < .12f && x < .6f, $"Musik {i + 1}: Mittel {p:0.000}, Spitze {x:0.00}"); }
    }
}
