using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Mx;
using UnityEngine;

/// Abschnitt BIKES (`-- bikes`): Fährt sich jedes Bike spürbar anders, und passt der Abstand zueinander zu echten Maschinen? Danach alle Sprünge mit Vollgas, Serie, Tastatur und Controller
static partial class Radtest
{
    static float Drehrate(MotorradWerte w) { var b = Ebene(24, w: w); b.rau = 0; for (int i = 0; i < 20; i++) b.Schritt(Sim(.6f)); b.boden = false; b.y += 1; b.vx = 0; b.vz = 24; b.vy = 11; float best = 0, alt = b.yaw; for (int i = 0; i < 40 && !b.boden; i++) { var e = Sim(.6f, 0, 1); e.gewichtQuer = 1; b.Schritt(e); best = Mathf.Max(best, Mathf.Abs(b.yaw - alt) / DT); alt = b.yaw; } return Grad(best); }
    static float Steigt(MotorradWerte w) { var b = Ebene(0, w: w, rille: (_, _) => 0f, locker: .3f); b.rau = 0; float h = 0; for (int i = 0; i < 45; i++) b.Schritt(new Steuer { gas = 1, kupplung = true, pad = true, sim = true }); for (int i = 0; i < 60 && b.sturz <= 0; i++) { b.Schritt(Sim(1, 0, 0, .15f)); h = Mathf.Max(h, b.heben); } return Grad(h); }
    /// Größte Kraft gegenüber der Kraft in der unteren Hälfte des Drehzahlbands, im dritten Gang (Elektro: im einzigen)
    static float Schlag(MotorradWerte w) { float unten = 0, oben = 0; int n = 0; for (float d = .45f; d <= .62f; d += .01f) { unten += w.Kraft(d, 12); n++; } for (float d = .62f; d <= 1; d += .01f) oben = Mathf.Max(oben, w.Kraft(d, 12)); return oben / (unten / n); }

    /// Echte Maschinen (Datenblätter und Tests, Fahrer 75 kg), alles gegenüber dem 450er Viertakter = 1. Spanne lässt dem Spiel Luft
    static readonly Dictionary<string, (float a, float b)[]> ECHT = new()
    {   //                 0–60          50–90          Spitze         Bremsweg       Kurve          Luftdrehung    Aufbäumen      Motorbremse    Schlag
        ["wespe"] = new[] { (1.12f, 1.55f), (1.12f, 1.60f), (.80f, .90f), (.88f, 1.00f), (1.02f, 1.12f), (1.15f, 1.60f), (.30f, .75f), (.20f, .50f), (1.6f, 2.4f) },
        ["luchs"] = new[] { (1.04f, 1.25f), (1.08f, 1.35f), (.84f, .94f), (.92f, 1.00f), (1.00f, 1.08f), (1.05f, 1.35f), (.55f, .90f), (.65f, .95f), (.9f, 1.25f) },
        ["donner"] = new[] { (1f, 1f), (1f, 1f), (1f, 1f), (1f, 1f), (1f, 1f), (1f, 1f), (1f, 1f), (1f, 1f), (.9f, 1.25f) },
        ["furie"] = new[] { (.92f, 1.15f), (.70f, .95f), (1.04f, 1.16f), (1.02f, 1.15f), (.88f, .98f), (.80f, .97f), (1.05f, 1.60f), (.15f, .45f), (1.6f, 2.4f) },
        ["volt"] = new[] { (.75f, .95f), (.85f, 1.12f), (.82f, .94f), (.92f, 1.05f), (.97f, 1.05f), (.80f, .98f), (1.0f, 1.45f), (1.10f, 2.2f), (.9f, 1.05f) },
    };
    static readonly string[] MASS = { "0–60 s", "50–90 s", "Spitze km/h", "Bremsweg 72–0 m", "Kurve r12 km/h", "Luftdrehung °/s", "Vorderrad, Kupplung °", "Motorbremse km/h je s", "Schlag" };

    public static int BikeVergleich(string[] a)
    {
        fehler = 0; T = new Strecke("heide"); Array.Clear(T.lat, 0, T.lat.Length); Array.Fill(T.nah, -1); T.teile.RemoveAll(f => f.art != "start"); Console.WriteLine("BIKES, Serie, Controller auf fester Erde");
        Fahrwerk Fest(float v, MotorradWerte w) { var b = Ebene(v, w: w, rille: (_, _) => 0f, locker: .2f); b.rau = 0; return b; }
        float[] Miss(MotorradWerte w) => new[]
        {
            Bis(Fest(0, w), Sim(1, 0, 0, -.2f), 60), Bis(Fest(50 / 3.6f, w), Sim(1), 90), Spitze(w), Bremsweg(w, .7f), Bogentempo(12, 0, .4f, true, 0, w) * 3.6f, Drehrate(w), Steigt(w), Rollt(w), Schlag(w),
        };
        float Rollt(MotorradWerte w) { var r = Fest(20, w); for (int i = 0; i < 20; i++) { r.Schritt(Sim(.5f)); r.tempo = 20; } for (int i = 0; i < 60; i++) r.Schritt(Sim()); return 72 - r.tempo * 3.6f; }
        var m = Bikes.Alle.ToDictionary(b => b.id, b => Miss(Werte(b.id))); var d = m["donner"]; Console.WriteLine($"  {"",-24}" + string.Concat(Bikes.Alle.Select(b => $"{b.name,20}")));
        for (int i = 0; i < MASS.Length; i++)
        {
            bool gut = true, roh = MASS[i] == "Schlag"; var z = Bikes.Alle.Select(b => { float v = m[b.id][i], q = roh ? v : v / Mathf.Max(.01f, d[i]); var (u, o) = ECHT[b.id][i]; bool ok = q >= u - .005f && q <= o + .005f; gut &= ok; return $"{v,9:0.00} ×{q:0.00}{(ok ? "  " : " !")}     "[..20]; }).ToArray(); Pruef(gut, $"{MASS[i],-22}" + string.Concat(z));
        }
        // Je zwei Bikes unterscheiden sich in mindestens vier Dingen um 8 % oder mehr
        for (int i = 0; i < Bikes.Alle.Length; i++) for (int k = i + 1; k < Bikes.Alle.Length; k++) { var (p, q) = (m[Bikes.Alle[i].id], m[Bikes.Alle[k].id]); int n = p.Where((v, j) => Mathf.Abs(v - q[j]) > .08f * Mathf.Max(v, q[j])).Count(); if (n < 4) Pruef(false, $"{Bikes.Alle[i].name} und {Bikes.Alle[k].name} unterscheiden sich nur in {n} Dingen"); }
        if (a.Length < 2) { Alle(false); Alle(true); }
        Console.WriteLine(fehler == 0 ? "BIKES: ALLES GRÜN" : $"BIKES: {fehler} FEHLER"); return fehler;
    }

    /// Ein sauberer Fahrer am Controller: Linie und Gas vom Bot, in der Luft legt er das Motorrad mit dem Gewicht in den Hang
    static Steuer AlsPad(Steuer e, Fahrwerk b)
    {
        e.pad = e.sim = true; if (e.gas < 0) { e.lt = Mathf.Min(.7f, -e.gas) * Mathf.Clamp01(1.15f - Mathf.Abs(b.kipp) * 1.6f) * (b.radV.schlupf < -.35f || b.vorderrad > .2f ? .2f : 1); e.gas = 0; e.gewicht = .5f; } if (b.boden) { if (b.schlupf > .35f && e.gas > .6f) e.gas = .6f; /* wer sauber fährt, geht im Drift etwas vom Gas */ e.gewichtQuer = e.lenken * .6f; if (b.heben > .15f) e.gewicht = -.5f; return e; }
        e.gas = .7f; float ziel = b.T.Neigung(b.x + b.vx * .4f, b.z + b.vz * .4f, b.hd, -.7f, .7f); e.gewicht = Mathf.Clamp((ziel - b.neig) * 1.5f, -.7f, .7f); return e;
    }
    /// Jeder Sprung auf jeder Strecke und jeder Linie im Park, mit allen fünf Bikes ab Werk und Vollgas auf den Geraden
    static void Alle(bool pad)
    {
        var orte = Werkstatttest.Orte(alleLinien: true); var liste = new List<(string bike, string ort, string name, int daneben, float weite)>(); var stuerze = new List<(string bike, string wo)>(); var sperre = new object();
        Parallel.ForEach(orte.SelectMany(o => Bikes.Alle.Select(b => (o, b))), new ParallelOptions { MaxDegreeOfParallelism = 2 }, x =>
        {
            void Merke(Fahrwerk b) { lock (sperre) { foreach (var q in b.spruenge.Where(q => q.zeit > .5f)) liste.Add((x.b.name, x.o.name, q.name.Split(" · ")[0], q.daneben, q.weite)); foreach (var q in b.sturzOrte) stuerze.Add((x.b.name, $"{x.b.name} {x.o.name} {q.warum} {q.s:0} m")); } }
            foreach (float mut in new[] { .80f, .86f, .92f })
            {
                if (x.o.linien == null) { var b = new Fahrwerk(x.o.T, Werte(x.b.id)) { baeume = x.o.baeume, relief = x.o.relief, spuren = false }; var bot = new Bot(b) { vollgas = mut }; int r = 0; b.Runde += _ => r++; for (int i = 0; i < 60 * 260 && r < 2; i++) { var e = bot.Denk(); b.Schritt(pad ? AlsPad(e, b) : e); } Merke(b); continue; }
                foreach (var l in x.o.linien) { var b = new Fahrwerk(x.o.T, Werte(x.b.id)) { baeume = x.o.baeume, relief = x.o.relief, spuren = false }; b.Aufsetzen(x.o.T.pts[l.ab + 4].s, 8); var bot = new Bot(b) { linie = l, vollgas = mut }; for (int i = 0; i < 60 * 150 && bot.Rest > 12; i++) { var e = bot.Denk(); b.Schritt(pad ? AlsPad(e, b) : e); } Merke(b); }
            }
        });
        string wer = pad ? "Controller" : "Tastatur"; foreach (var b in Bikes.Alle)
        {
            var q = liste.Where(l => l.bike == b.name).ToList(); int kurz = q.Count(l => l.daneben < 0), weit = q.Count(l => l.daneben > 0), st = stuerze.Count(s => s.bike == b.name && !s.wo.Contains(" baum ")), baum = stuerze.Count(s => s.bike == b.name) - st;
            Pruef((kurz + weit) * 100 <= q.Count * (pad ? 3 : 1) && st * 100 <= q.Count * (pad ? 3 : 1) && baum * 100 <= q.Count * 2, $"Sprünge, {wer}, {b.name}: {kurz} zu kurz, {weit} zu weit, {st} Stürze und {baum}-mal ein Baum bei {q.Count}{string.Concat(stuerze.Where(s => s.bike == b.name).GroupBy(s => s.wo[b.name.Length..]).OrderByDescending(g => g.Count()).Take(6).Select(g => $" ·{g.Key} {g.Count()}×"))}");
        }
        foreach (var g in liste.Where(l => l.daneben != 0).GroupBy(l => (l.ort, l.name)).OrderByDescending(g => g.Count()).Take(12)) Console.WriteLine($"          {g.Key.ort} „{g.Key.name}“: {string.Join(", ", g.GroupBy(l => l.bike).Select(h => $"{h.Key} {(h.First().daneben < 0 ? "kurz" : "weit")} {h.Count()}×"))}");
    }
}
