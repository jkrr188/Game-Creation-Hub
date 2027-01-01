using System;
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
        foreach (var g in sp.Where(x => x.note == 0).GroupBy(x => x.name).OrderByDescending(g => g.Count()).Take(6)) o.AppendLine($"  hart: {g.Key} {g.Count()}×"); Tastatur(T, werte, hindernisse, o, F); o.Append($"Rechenzeit {uhr.ElapsedMilliseconds} ms"); return o.ToString();
    }

    /// Fährt sich das mit A/D gut? Ein Mensch an der Tastatur auf der Strecke, dann einzelne Handgriffe: Sprünge, Landungen, und Lenken auf einer Ebene
    static void Tastatur(Strecke T, MotorradWerte werte, List<Vector4> hindernisse, StringBuilder o, Func<float, string, string> F)
    {
        const float DT = Fahrwerk.DT; float Grad(float a) => a * Mathf.Rad2Deg; static float Dreh(float a) => Mathf.Atan2(Mathf.Sin(a), Mathf.Cos(a)); Fahrwerk Neu() { var b = new Fahrwerk(T, werte); b.baeume.AddRange(hindernisse); return b; }
        // 1. Runden: zuckt = Gierrate springt am Boden in einem Bild um mehr als 20°/s (Landungen zählen nicht)
        o.AppendLine("TASTATUR (Mensch: nur an/aus, 150–250 ms Reaktion, je 2 Fahrer × 2 Runden)");
        foreach (var (art, blick, zuLang, whip, gasWeg) in new[] { ("normal", 1f, 0f, 0f, false), ("lenkt zu früh", 1.3f, 0, 0, false), ("lenkt zu spät", .72f, 0, 0, false), ("drückt zu lang", 1, .12f, 0, false), ("whippt immer", 1, 0, 1, false), ("Gas weg am Sprung", 1, 0, 0, true), ("freihändig", 1, 0, 0, false) })
        {
            int stuerze = 0, runden = 0, n = 0, neben = 0, zuck = 0, wechsel = 0, inKurve = 0, kurz = 0; float zeit = 0, quer = 0, kTempo = 0, rutsch = 0, weit = 0; var warum = new List<string>();
            for (int saat = 1; saat <= 2; saat++)
            {
                var b = Neu(); var m = new Mensch(b, .11f + .04f * saat + .03f * (saat - 1), saat) { blick = blick, zuLang = zuLang, whip = whip, gasWeg = gasWeg }; if (art == "freihändig") m.hand = false; int r = 0; float yawAlt = b.yaw, rate = 0, ruhe = 0, alt = 0; b.Runde += t => { r++; zeit += t; }; b.Landung += q => { if (q.daneben < 0) kurz++; };
                for (int i = 0; i < 60 * 220 && r < 2; i++)
                {
                    var e = m.Denk(); if (e.lenken != alt) { wechsel++; alt = e.lenken; } b.Schritt(e); weit = Mathf.Max(weit, Mathf.Abs(b.Whip)); float neu = Dreh(b.yaw - yawAlt) / DT; yawAlt = b.yaw; ruhe = b.boden && b.sturz <= 0 ? ruhe + DT : 0; if (ruhe > .1f && Mathf.Abs(neu - rate) > .35f) zuck++; rate = neu; if (b.sturz > 0) continue;
                    n++; int c = T.Zelle(b.x, b.z); float ab = Mathf.Min(T.lat[c], 30); quer += ab; if (ab > T.W) neben++; if (b.boden && T.nah[c] >= 0 && Mathf.Abs(T.pts[T.nah[c]].k) > .01f) { inKurve++; kTempo += b.tempo; rutsch += Mathf.Abs(b.schlupf); }
                }
                stuerze += b.stuerze; runden += r; warum.AddRange(b.sturzOrte.Select(q => q.warum + " bei " + (T.Bei(q.s, 12, 25)?.name ?? F(q.s, "0") + " m")));
            }
            o.AppendLine($"  {art,-17} {runden}/4 Runden, {F(zeit / Mathf.Max(1, runden), "0.0")} s, Stürze {stuerze}, neben der Bahn {F(neben * 100f / n, "0.0")} %, Mitte ±{F(quer / n, "0.0")} m, Kurve {F(kTempo / Mathf.Max(1, inKurve) * 3.6f, "0")} km/h, Heck {F(Grad(rutsch / Mathf.Max(1, inKurve)), "0")}°, {F(wechsel / (n * DT), "0.0")} Tasten/s, zuckt {zuck}×{(whip > 0 ? $", Whip bis {F(Grad(weit), "0")}°" : "")}{(gasWeg ? $", {kurz} zu kurz" : "")}{(warum.Count > 0 ? " · " + string.Join(", ", warum.GroupBy(q => q).Select(g => g.Key + (g.Count() > 1 ? $" {g.Count()}×" : ""))) : "")}");
        }
        // 2. Whips am Whip-Table: Bot fährt an, der Mensch drückt. Grad und Zeitpunkt des größten Winkels, Rest beim Aufsetzen, Nase gegen Flugbahn
        var table = T.Rolle("tisch"); (string name, Func<float, Steuer, Steuer> tu)[] griffe =
        {
            ("antippen 0,12 s", (t, e) => { e.lenken = t < .12f ? 1 : 0; return e; }), ("halten 0,4 s", (t, e) => { e.lenken = t < .4f ? 1 : 0; return e; }), ("halten 0,8 s", (t, e) => { e.lenken = t < .8f ? 1 : 0; return e; }), ("nie loslassen", (t, e) => { e.lenken = 1; return e; }), ("gegenlenken ab 0,8 s", (t, e) => { e.lenken = t < .8f ? 1 : t < 1.1f ? -1 : 0; return e; }), ("A/D schnell", (t, e) => { e.lenken = (int)(t / .2f) % 2 == 0 ? 1 : -1; return e; }),
            ("halten + W neu", (t, e) => { e.lenken = 1; e.gas = t is > .1f and < .2f ? 0 : 1; return e; }), ("halten + S", (t, e) => { e.lenken = 1; e.gas = t < 1 ? -1 : 0; return e; }), ("nur W neu 0,5 s", (t, e) => { e.gas = t is > .2f and < .7f ? 1 : 0; return e; }), ("nur S 0,5 s", (t, e) => { e.gas = t is > .2f and < .7f ? -1 : 0; return e; }), ("S bis zum Boden", (t, e) => { e.gas = -1; return e; }),
        };
        foreach (var (name, tu) in griffe)
        {
            var b = Neu(); var bot = new Bot(b) { vollgas = .9f }; float t = 0, max = 0, wann = 0, rest = 0, nase = 0, vor = 0, nach = 0; bool dran = false; Sprung q = default; int zahl = 0; Setze(b, table.s - 45, 27); b.Landung += l => { if (dran && l.zeit > .8f) { q = l; zahl++; } };
            for (int i = 0; i < 60 * 12 && zahl == 0 && b.sturz <= 0; i++) { var e = bot.Denk(); if (!b.boden && b.s > table.s + 3) { dran = true; e = tu(t, e); t += DT; vor = b.tempo; rest = b.Whip; float flug = Mathf.Atan2(b.vy, Mathf.Sqrt(b.vx * b.vx + b.vz * b.vz)); if (Mathf.Abs(b.neig - flug) > Mathf.Abs(nase)) nase = b.neig - flug; } b.Schritt(e); if (Mathf.Abs(b.Whip) > max) { max = Mathf.Abs(b.Whip); wann = t; } }
            float quer0 = b.schlupf; for (int i = 0; i < 40; i++) b.Schritt(bot.Denk()); nach = b.tempo; o.AppendLine($"  Whip {name,-21} {F(Grad(max), "0"),3}° nach {F(wann, "0.00")} s, setzt mit {F(Grad(rest), "0")}° auf, Nase {(nase < 0 ? "−" : "+")}{F(Mathf.Abs(Grad(nase)), "0")}°, Note {q.note}, Aufprall {F(q.aufprall, "0.0")}, 0,7 s später {F(nach * 3.6f, "0")} km/h{(b.stuerze > 0 ? " STURZ " + b.sturzOrte[0].warum : "")}");
        }
        // 3. Schräg gelandet: das Motorrad steht 0,05 s vor dem Boden so quer (Lenker losgelassen)
        o.Append("  schräg gelandet:"); float gerade = 0; foreach (float grad in new[] { 0f, 20, 40, 60, 75, 85 })
        {
            var b = Neu(); var bot = new Bot(b) { vollgas = .9f }; Setze(b, table.s - 45, 27); bool quer = false, unten = false; float v0 = 0, ruck = 0, alt = 0, feder = 0, hint = 0, dAlt = 0, tief = 99, weg = 0; int nach = 0, ruhig = 0, huepft = 0;
            for (int i = 0; i < 60 * 12 && nach < 60 && b.sturz <= 0; i++) { var e = bot.Denk(); if (!quer && !b.boden && b.s > table.s + 15 && b.vy < 0 && b.y - T.Hoch(b.x, b.z) < -b.vy * .06f) { quer = true; b.yaw = Mathf.Atan2(b.vx, b.vz) + grad * Mathf.Deg2Rad; v0 = Mathf.Sqrt(b.vx * b.vx + b.vz * b.vz); } if (quer) e.lenken = 0; alt = b.yaw; b.Schritt(e); if (quer) { ruck = Mathf.Max(ruck, Mathf.Abs(Dreh(b.yaw - alt)) / DT); if (b.boden) { unten = true; nach++; feder = Mathf.Max(feder, b.gabel); hint = Mathf.Max(hint, b.daempfer); if (nach < 40 && Mathf.Abs(b.daempfer - dAlt) > .3f * DT) ruhig = nach; dAlt = b.daempfer; } else if (unten) huepft++; if (unten) { tief = Mathf.Min(tief, b.tempo); weg += b.tempo * DT; } } }
            if (grad == 0) gerade = weg; o.Append($" {F(grad, "0")}° → {(b.stuerze > 0 ? "STURZ" : $"{F((tief - v0) * 3.6f, "0")} km/h, verliert {F(gerade - weg, "0.0")} m, dreht bis {F(Grad(ruck), "0")}°/s")}{(grad == 0 ? $", Gabel taucht {F(feder * 100, "0")} cm, hinten {F(hint * 100, "0")} cm, steht nach {F(ruhig * DT, "0.00")} s, {F(huepft * DT, "0.00")} s wieder in der Luft" : "")};");
        }
        o.AppendLine();
        // 4. Abgekommen: 11 m neben der Mitte, 35° nach außen. Wie lange bis zurück auf die Bahn?
        o.Append("  zurück auf die Bahn:"); foreach (float bei in new[] { 700f, 1130, 1700, 1850 }) foreach (int seite in new[] { -1, 1 }) { var b = Neu(); Setze(b, bei, 15); var p = T.Ort(bei, seite * 11, out float yaw); b.x = p.x; b.z = p.z; b.y = p.y; b.yaw = b.hd = yaw + seite * .6f; var m = new Mensch(b, .2f, 3); int i = 0; for (; i < 600 && b.sturz <= 0 && (T.lat[T.Zelle(b.x, b.z)] > 4 || i < 10); i++) b.Schritt(m.Denk()); o.Append(b.sturz > 0 ? $" STURZ ({b.sturzOrte[0].warum})" : $" {F(i * DT, "0.0")}"); }
        o.AppendLine(" s");
        // 5. Ebene ohne Strecke (muss zuletzt kommen, macht das Gelände platt)
        Array.Clear(T.F, 0, T.F.Length); Array.Clear(T.H, 0, T.H.Length); Array.Clear(T.lat, 0, T.lat.Length); Array.Fill(T.nah, -1); T.teile.RemoveAll(f => f.art != "start");
        foreach (float v in new[] { 8f, 14, 21, 28, 36 })
        {
            Fahrwerk Eben() { var b = new Fahrwerk(T, werte); b.x = T.x0 + 256; b.z = T.z0 + 40; b.y = 0; b.yaw = b.hd = b.neig = 0; b.tempo = b.hv = v; b.gas = .5f; for (int i = 0; i < 20; i++) b.Schritt(new Steuer { gas = v / werte.spitze }); return b; }
            // hält das Tempo wie jemand, der mit der W-Taste tupft
            Steuer Gib(Fahrwerk b, float l, float g = -9) => new Steuer { gas = g > -9 ? g : b.tempo < v ? 1 : 0, lenken = l };
            var b = Eben(); var raten = new List<float>(); var gier = new List<float>(); float hd = b.hd, y = b.yaw; void Merk() { raten.Add(Dreh(b.hd - hd) / DT); hd = b.hd; gier.Add(Dreh(b.yaw - y) / DT); y = b.yaw; }
            for (int i = 0; i < 60; i++) { b.Schritt(Gib(b, 1)); Merk(); } float voll = raten.Skip(40).Average(), t90 = raten.FindIndex(q => q > voll * .9f) * DT, spitzeRate = raten.Max(), seh = 0, w = 0; while (seh < 60 && w < .035f) w += gier[(int)seh++] * DT; float heck = b.schlupf, leg = b.kipp, h0 = b.hd, ruck = gier.Zip(gier.Skip(1), (p, q) => Mathf.Abs(q - p)).Max(); float weg = b.tempo;
            gier.Clear(); int aus = 0; for (int i = 0; i < 60; i++) { b.Schritt(Gib(b, 0)); Merk(); if (Mathf.Abs(raten[^1]) > voll * .1f || b.schlupf > .03f) aus = i + 1; } float nachlauf = Dreh(b.hd - h0); ruck = Mathf.Max(ruck, gier.Zip(gier.Skip(1), (p, q) => Mathf.Abs(q - p)).Max());
            b = Eben(); for (int i = 0; i < 60; i++) b.Schritt(Gib(b, i < 5 ? 1 : 0)); float tipp = b.hd, versatz; b = Eben(); float x0 = b.x, pend = 0, alt = b.yaw, ruck2 = 0, ga = 0; for (int i = 0; i < 96; i++) { b.Schritt(Gib(b, i >= 72 ? 0 : (i / 9) % 2 == 0 ? 1 : -1)); float r = (b.yaw - alt) / DT; ruck2 = Mathf.Max(ruck2, Mathf.Abs(r - ga)); ga = r; alt = b.yaw; pend = Mathf.Max(pend, Mathf.Abs(b.yaw)); } versatz = b.x - x0;
            float Bogen(float g, out float heck2, out float tempo2) { var c = Eben(); for (int i = 0; i < 90; i++) c.Schritt(Gib(c, 1, g)); heck2 = c.schlupf; tempo2 = c.tempo; return c.hd; } float mit = Bogen(1, out float h1, out float v1), ohne = Bogen(0, out float h2, out float v2), bremst = Bogen(-1, out float h3, out float v3);
            o.AppendLine($"  Ebene {F(v * 3.6f, "0"),3} km/h: 2° nach {F(seh * DT * 1000, "0")} ms, 90 % nach {F(t90 * 1000, "0")} ms, {F(Grad(voll), "0")}°/s (Spitze +{F((spitzeRate / voll - 1) * 100, "0")} %), Heck {F(Grad(heck), "0")}°, Schräglage {F(Mathf.Abs(Grad(leg)), "0")}°, nach 1 s {F(weg * 3.6f, "0")} km/h · losgelassen: läuft {F(Grad(nachlauf), "0.0")}° und {F(aus * DT * 1000, "0")} ms nach · antippen {F(Grad(tipp), "0.0")}° · A/D-Wechsel ±{F(Grad(pend), "0")}°, {F(versatz, "0.0")} m versetzt · Ruck {F(Grad(Mathf.Max(ruck, ruck2)), "0")}°/s je Bild · 1,5 s Bogen mit Gas {F(Grad(mit), "0")}° (Heck {F(Grad(h1), "0")}°, {F(v1 * 3.6f, "0")} km/h), ohne {F(Grad(ohne), "0")}° ({F(Grad(h2), "0")}°, {F(v2 * 3.6f, "0")}), Bremse {F(Grad(bremst), "0")}° ({F(Grad(h3), "0")}°, {F(v3 * 3.6f, "0")})");
        }
        { var b = new Fahrwerk(T, werte); b.x = T.x0 + 256; b.z = T.z0 + 20; b.y = 0; b.yaw = b.hd = b.neig = 0; float Bis(float gas, Func<bool> ziel) { int i = 0; for (; i < 1200 && !ziel(); i++) b.Schritt(new Steuer { gas = gas }); return i * DT; } float a = Bis(1, () => b.tempo > 50 / 3.6f), c = a + Bis(1, () => b.tempo > 100 / 3.6f), z = b.z, d = Bis(-1, () => b.tempo < .5f); o.AppendLine($"  Biss: 0–50 km/h in {F(a, "0.00")} s, 0–100 in {F(c, "0.00")} s, 100–0 in {F(d, "0.00")} s auf {F(b.z - z, "0")} m"); }
    }
    static void Setze(Fahrwerk b, float s, float v) { var T = b.T; var p = T.Ort(s, 0, out float yaw); b.x = p.x; b.y = p.y; b.z = p.z; b.yaw = b.hd = yaw; b.tempo = b.hv = v; b.s = b.prog = s; b.gas = 1; b.neig = T.Neigung(p.x, p.z, yaw, -.7f, .7f); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Los() { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-fahrtest"); if (i < 0 || i + 1 >= a.Length || Application.isEditor) return; var t = Lauf(new MotorradWerte()); File.WriteAllText(a[i + 1], t); Debug.Log(t); Application.Quit(); }
}


/// Mensch an der Tastatur: sieht die Lage erst nach seiner Reaktionszeit, kennt nur gedrückt oder nicht und trifft nicht genau.
public class Mensch
{
    public float blick = 1, zuLang, whip, seite, mut = .93f, vorsicht; public bool gasWeg, hand = true; // blick > 1 = lenkt zu früh ein, zuLang = so viele Sekunden zu spät losgelassen, whip = Anteil der Sprünge mit gehaltener Taste, seite = so viele Meter neben der Mitte fährt er, mut = Anteil des Kurventempos, vorsicht = um so viel m/s früher vom Gas
    readonly Fahrwerk b; readonly System.Random r; readonly Queue<(float weg, float gas, bool luft, float dreh)> auge = new(); readonly int spaet; float taste, gas = 1, seit, halt, yawAlt; int whipSeite; bool warLuft;
    public Mensch(Fahrwerk f, float reaktion, int saat) { b = f; spaet = Mathf.RoundToInt(reaktion / Fahrwerk.DT); r = new System.Random(saat); yawAlt = f.yaw; }
    static float Dreh(float a) => Mathf.Atan2(Mathf.Sin(a), Mathf.Cos(a));
    public Steuer Denk()
    {
        // Blickpunkt voraus auf der Bahn, dazu das eigene Drehen, das man spürt und im Kopf weiterführt
        var T = b.T; float weit = (5 + Mathf.Abs(b.tempo) * .42f) * blick; var p = T.Ort(b.s + weit, seite, out _); float dreh = Dreh(b.yaw - yawAlt) / Fahrwerk.DT; yawAlt = b.yaw; int i = Mathf.Max(0, T.nah[T.Zelle(b.x, b.z)]), j = T.Index(b.s + b.tempo * .2f);
        float zu = b.tempo + vorsicht - T.ecken[j] * mut; bool rampe = T.teile.Exists(f => f.art == "sprung" && b.s >= f.s - 25 && b.s < f.s + f.rampe); auge.Enqueue((Dreh(Mathf.Atan2(p.x - b.x, p.z - b.z) - b.hd), rampe && gasWeg && b.tempo > 12 ? 0 : zu > 1.5f && !rampe ? -1 : zu > 0 && !rampe ? 0 : 1, !b.boden, dreh)); if (auge.Count <= spaet) return new Steuer { gas = 1 };
        var a = auge.Dequeue(); seit += Fahrwerk.DT; halt -= Fahrwerk.DT; if (a.luft && !warLuft) whipSeite = r.NextDouble() < whip ? r.Next(2) * 2 - 1 : 0; warLuft = a.luft;
        if (a.luft) { taste = whipSeite; gas = gasWeg ? 0 : 1; }
        else if (!hand) taste = 0; else if (seit > .07f)
        {
            float d = a.weg - a.dreh * .16f, an = .075f + .02f * (float)r.NextDouble(), will = Mathf.Abs(d) > (taste != 0 && taste * d > 0 ? .03f : an) ? Mathf.Sign(d) : 0; if (will != taste) { if (taste != 0 && halt <= 0 && zuLang > 0 && halt > -9) halt = zuLang * (.5f + (float)r.NextDouble()); if (taste == 0 || zuLang <= 0 || halt < Fahrwerk.DT * 1.5f) { taste = will; seit = 0; halt = 0; } }
        }
        if (!a.luft) gas = a.gas; return new Steuer { gas = gas, lenken = taste };
    }
}
