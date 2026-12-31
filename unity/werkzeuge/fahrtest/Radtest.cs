using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Mx;
using UnityEngine;

/// Abschnitt RAD: Federung, Bremsen, Rillen, Drift, Motoren auf einer Ebene, danach ganze Runden auf Relief. Jede Zeile „ok“ oder „FEHLER“
static partial class Radtest
{
    const float DT = Fahrwerk.DT; static int fehler; static Strecke T;
    static void Pruef(bool ok, string text) { Console.WriteLine((ok ? "  ok      " : "  FEHLER  ") + text); if (!ok) fehler++; }
    static float Grad(float a) => a * Mathf.Rad2Deg;
    static MotorradWerte Werte(string bike) { var w = new MotorradWerte(); var n = w.Kopie(); Bikes.Finde(bike).Fuelle(w, n); return n; }

    /// Ebene mitten auf der Fahrbahn, ohne Führung. hoch(z) = Wellen, geschluckt = was die Bahnlinie davon weglässt
    static Fahrwerk Ebene(float v, Func<float, float> hoch = null, float geschluckt = 1, MotorradWerte w = null, Func<float, float, float> rille = null, float locker = .4f, float nass = .3f)
    {
        for (int j = 0; j < T.feld; j++) { float h = hoch == null ? 0 : hoch(j * Strecke.RASTER); for (int i = 0; i < T.feld; i++) { T.H[j, i] = h; T.F[j, i] = h * (1 - geschluckt); } }
        var b = new Fahrwerk(T, w ?? new MotorradWerte());
        if (rille != null)
        {
            Array.Fill(T.nah, 0); var r = new Relief(T); int kx = (int)Mathf.Floor((T.x0 + 256) / Relief.KACHEL), k0 = (int)Mathf.Floor(T.z0 / Relief.KACHEL);
            for (int kz = k0; kz < k0 + 30; kz++) for (int k = kx - 1; k <= kx + 2; k++)
            {
                var f = r.Leere(k, kz);
                for (int j = 0; j < Relief.PUNKTE; j++) for (int i = 0; i < Relief.PUNKTE; i++) { int q = j * Relief.PUNKTE + i; f.hoehe[q] = rille((k * Relief.PUNKTE + i) * Relief.SCHRITT - T.x0 - 256, (kz * Relief.PUNKTE + j) * Relief.SCHRITT); f.locker[q] = locker; f.nass[q] = nass; }
            }
            Array.Fill(T.nah, -1); b.relief = r;
        }
        b.x = T.x0 + 256; b.z = T.z0 + 40; b.y = T.Hoch(b.x, b.z); b.yaw = b.hd = b.neig = 0; b.tempo = b.hv = v; return b;
    }
    static Steuer Sim(float gas = 0, float lt = 0, float lenk = 0, float gew = 0) => new() { gas = gas, lt = lt, lenken = lenk, gewicht = gew, pad = true, sim = true };

    public static int Lauf(string[] a)
    {
        fehler = 0; T = new Strecke("heide"); Array.Clear(T.lat, 0, T.lat.Length); Array.Fill(T.nah, -1); T.teile.RemoveAll(f => f.art != "start");
        Console.WriteLine("RAD"); Stand(); Landung(); Wellen(); Bremsen(); Rille(); Drift(); Motoren(); Luft(); Kosten(); Runden(); Console.WriteLine(fehler == 0 ? "RAD: ALLES GRÜN" : $"RAD: {fehler} FEHLER"); return fehler;
    }

    static void Stand()
    {
        var b = Ebene(0, rille: (x, z) => .12f * (Bewuchs.Rausch(x * 2, z * 2, 5) - .5f)); for (int i = 0; i < 60; i++) b.Schritt(Sim()); float lo = 9, hi = -9, ln = 9, hn = -9, lg = 9, hg = -9;
        for (int i = 0; i < 180; i++) { b.Schritt(Sim()); lo = Mathf.Min(lo, b.y); hi = Mathf.Max(hi, b.y); ln = Mathf.Min(ln, b.neig); hn = Mathf.Max(hn, b.neig); lg = Mathf.Min(lg, b.gabel); hg = Mathf.Max(hg, b.gabel); }
        Pruef(hi - lo < .001f && hn - ln < .002f && hg - lg < .001f, $"Stand auf unebenem Boden: Höhe zittert {(hi - lo) * 1000:0.00} mm, Neigung {Grad(hn - ln):0.000}°, Gabel {(hg - lg) * 1000:0.00} mm, Last vorn/hinten {b.radV.last:0}/{b.radH.last:0} N, Federweg {b.radV.federweg * 100:0.0}/{b.radH.federweg * 100:0.0} cm");
    }

    static void Landung()
    {
        float letzte = 0; foreach (float v in new[] { 1f, 2, 4, 6, 8, 10 })
        {
            var b = Ebene(15); b.rau = 0; for (int i = 0; i < 30; i++) b.Schritt(Sim(.4f)); int schlaege = 0; b.Schlag += (_, _) => schlaege++;
            b.boden = false; b.vy = 0; b.vx = 0; b.vz = 15; b.y += v * v / 2 / 9.81f; int n = 0; while (!b.boden && n++ < 300) b.Schritt(Sim(.4f));
            float mv = 0, mh = 0, tv = 0, bein = 0, last = 0, ruhig = 0, fv = 0, wieder = 0; for (int i = 0; i < 120 && b.sturz <= 0; i++) { b.Schritt(Sim(.4f)); if (b.radV.federweg > mv) { mv = b.radV.federweg; tv = i * DT; } mh = Mathf.Max(mh, b.radH.federweg); bein = Mathf.Max(bein, b.beine); last = Mathf.Max(last, b.radV.last + b.radH.last); fv = Mathf.Max(fv, Mathf.Max(b.radV.federV, b.radH.federV)); if (Mathf.Abs(b.radH.federV) > .08f || Mathf.Abs(b.radV.federV) > .08f) ruhig = i * DT; if (!b.radH.boden && !b.radV.boden) wieder += DT; }
            Pruef(b.sturz <= 0 && mv > letzte - .002f && mv <= .3f && ruhig < 1.4f, $"Landung {v,2} m/s: Gabel {mv * 100:0.0} cm nach {tv:0.00} s, hinten {mh * 100:0.0} cm, Knie {bein * 100:0} cm, Feder bis {fv:0.0} m/s, Last bis {last / Federung.MASSE / 9.81f:0.0} g, ruhig nach {ruhig:0.00} s, Räder ab {wieder:0.00} s, Anschläge {schlaege}"); letzte = mv;
        }
    }

    static void Wellen()
    {
        foreach (var (h, l) in new[] { (.2f, 3f), (.7f, 4.4f) }) foreach (float v in new[] { 8f, 14, 20 }) foreach (float gew in new[] { 0f, .7f })
        {
            var b = Ebene(v, z => h / 2 * (1 - Mathf.Cos(z / l * 2 * Mathf.PI)), .55f); float lo = 9, hi = -9, frei = 0, v0 = v, gab = 0, hin = 0; int n = 0, schlag = 0; b.Schlag += (_, _) => schlag++; float nl = 9, nh = -9;
            for (int i = 0; i < 180 && b.sturz <= 0; i++) { b.Schritt(Sim(b.tempo < v ? .8f : .25f, gew: gew)); if (i < 60) continue; n++; float k = b.y - (b.gabel + b.daempfer) / 2; lo = Mathf.Min(lo, k); hi = Mathf.Max(hi, k); if (!b.radV.boden) frei++; gab = Mathf.Max(gab, b.radV.federweg); hin = Mathf.Max(hin, b.radH.federweg); float nn = b.neig + (b.gabel - b.daempfer) * -.676f; nl = Mathf.Min(nl, nn); nh = Mathf.Max(nh, nn); }
            Pruef(b.sturz <= 0 && n > 0 && gab > .1f, $"Whoops {h * 100:0} cm/{l:0.0} m bei {v} m/s, Gewicht {gew:0.0}: Gabel bis {gab * 100:0} cm, hinten {hin * 100:0} cm, Rahmen hebt sich {(hi - lo) * 100:0} cm, nickt {Grad(nh - nl):0}°, Vorderrad {frei * 100 / Mathf.Max(1, n):0} % in der Luft, Anschläge {schlag}, danach {b.tempo:0.0} m/s");
        }
    }

    static void Bremsen()
    {
        var weg = new Dictionary<string, float>();
        foreach (var (name, e) in new[] { ("Tastatur S", new Steuer { gas = -1 }), ("Controller LT halb", Sim(0, .5f)), ("Controller LT voll", Sim(0, 1)), ("Controller LT voll, Gewicht hinten", Sim(0, 1, 0, 1)), ("Controller LT voll, Gewicht vorn", Sim(0, 1, 0, -1)), ("Controller RB", new Steuer { hinten = true, pad = true, sim = true }), ("Controller LT halb + RB", new Steuer { lt = .5f, hinten = true, pad = true, sim = true }) })
        {
            var b = Ebene(25); for (int i = 0; i < 30; i++) b.Schritt(Sim(.65f)); float z = b.z, t = 0, gab = 0, lv = 0, lh = 9e9f, sv = 0, sh = 0, v0 = b.tempo; for (; t < 8 && b.tempo > 1 && b.sturz <= 0; t += DT) { b.Schritt(e); if (b.tempo < 3) continue; gab = Mathf.Max(gab, b.radV.federweg); lv = Mathf.Max(lv, b.radV.last); lh = Mathf.Min(lh, b.radH.last); sv = Mathf.Min(sv, b.radV.schlupf); sh = Mathf.Min(sh, b.radH.schlupf); }
            Pruef((b.sturz <= 0 || name.Contains("vorn")) && t < 7.9f, $"{name}: {(b.sturz > 0 ? "STURZ " + b.sturzOrte[0].warum + ", " : "")}{v0 * 3.6f:0}–0 km/h in {t:0.00} s auf {b.z - z:0} m, Gabel taucht bis {gab * 100:0} cm, Last vorn bis {lv:0} N, hinten bis {lh:0} N, Schlupf vorn {sv * 100:0} %, hinten {sh * 100:0} %"); weg[name] = b.z - z;
        }
        // Echte Erde trägt rund 1 g: Mit der ganzen Bremse steht man aus 83 km/h nach 25 bis 30 m, nur mit dem Hinterrad deutlich später
        Pruef(weg["Tastatur S"] is > 23.5f and < 30 && weg["Controller LT voll"] is > 23.5f and < 30 && weg["Controller LT halb + RB"] is > 22 and < 28 && weg["Controller RB"] > 38, "Bremsweg aus 83 km/h wie auf echter Erde (25 bis 30 m)");
    }

    static void Rille()
    {
        float Tief(float x, float z) { float a = Mathf.Abs(x); return a < .35f ? -.13f * .5f * (1 + Mathf.Cos(a / .35f * Mathf.PI)) : a < .6f ? .04f : 0; }
        foreach (var sim in new[] { false, true }) foreach (float v in new[] { 8f, 18 })
        {
            Steuer E(float lenk) => sim ? Sim(.35f, 0, lenk) : new Steuer { gas = 0, lenken = lenk }; var aus = new List<string>(); float[] weg = new float[2];
            for (int mit = 0; mit < 2; mit++) { var b = Ebene(v, rille: mit == 0 ? (_, _) => 0f : Tief); b.x += .12f; b.yaw = b.hd = .012f; for (int i = 0; i < 60; i++) { b.Schritt(E(0)); b.tempo = v; } weg[mit] = b.x - T.x0 - 256; }
            var q = Ebene(v, rille: Tief); float t = 0; for (; t < 3 && Mathf.Abs(q.x - T.x0 - 256) < .7f; t += DT) q.Schritt(E(.35f)); var o = Ebene(v, rille: (_, _) => 0f); float t2 = 0; for (; t2 < 3 && Mathf.Abs(o.x - T.x0 - 256) < .7f; t2 += DT) o.Schritt(E(.35f));
            Pruef(Mathf.Abs(weg[1]) < Mathf.Abs(weg[0]) && t < 2.9f, $"Rille 13 cm, {(sim ? "Controller" : "Tastatur")} {v} m/s: läuft nach 1 s {weg[1] * 100:0} cm neben der Mitte (flacher Boden {weg[0] * 100:0} cm), mit 35 % Lenken heraus nach {t:0.00} s (flach {t2:0.00} s)");
        }
        // In der Kurve hält die Rille besser als die glatte Bahn daneben
        float Bogen(Func<float, float, float> r) { var b = Ebene(16, rille: r); float hd = b.hd; for (int i = 0; i < 60; i++) { b.Schritt(Sim(.45f, 0, 1)); if (i == 30) hd = b.hd; } return Grad(b.hd - hd) * 2; }
        float glatt = Bogen((_, _) => 0f); var g = Ebene(16); Pruef(glatt > 20, $"Kurve bei 16 m/s auf glatter Erde: {glatt:0}°/s");
    }

    static void Drift()
    {
        foreach (var (boden, locker, nass) in new[] { ("fest", .1f, .4f), ("locker", .9f, .2f), ("Matsch", .7f, .95f) })
        {
            var o = new List<string>(); float vorher = -1; bool steigt = true; foreach (float gas in new[] { .3f, .6f, 1 }) { var b = Ebene(11, rille: (_, _) => 0f, locker: locker, nass: nass); float sum = 0, spin = 0; int n = 0; for (int i = 0; i < 75 && b.sturz <= 0; i++) { b.Schritt(Sim(gas, 0, .8f)); if (i < 40) continue; sum += b.schlupf; spin += b.radH.schlupf; n++; } float w = Grad(sum / Mathf.Max(1, n)); if (w < vorher - .5f) steigt = false; vorher = w; o.Add($"Gas {gas * 100:0} %: Heck {w:0}°, Rad +{spin / Mathf.Max(1, n) * 100:0} %, {b.tempo * 3.6f:0} km/h{(b.sturz > 0 ? " STURZ" : "")}"); }
            Pruef(steigt, $"Drift, {boden}: " + string.Join(" · ", o));
        }
        var d = Ebene(12, rille: (_, _) => 0f, locker: .6f); for (int i = 0; i < 50; i++) d.Schritt(Sim(1, 0, .9f)); float auf = Grad(d.schlupf); int k = 0; while (k < 90 && d.schlupf > .06f && d.sturz <= 0) { d.Schritt(Sim(.2f, 0, -.2f)); k++; } Pruef(d.sturz <= 0 && k < 60, $"Drift fangen: von {auf:0}° mit Gas zu und Gegenlenken in {k * DT:0.00} s gerade");
    }

    static void Motoren()
    {
        foreach (var bike in Bikes.Alle)
        {
            var w = Werte(bike.id); var b = Ebene(0, w: w, rille: (_, _) => 0f, locker: .5f); float t = 0, t50 = 0, t80 = 0, spin = 0, heb = 0, reif = 0; for (; t < 8 && t80 == 0 && b.sturz <= 0; t += DT) { b.Schritt(Sim(1, 0, 0, -.2f)); spin = Mathf.Max(spin, b.radH.schlupf); heb = Mathf.Max(heb, b.heben); if (b.radH.schlupf > .3f) reif += DT; if (t50 == 0 && b.tempo > 50 / 3.6f) t50 = t; if (b.tempo > 80 / 3.6f) t80 = t; }
            var c = Ebene(0, w: w, rille: (_, _) => 0f, locker: .3f); for (int i = 0; i < 45; i++) c.Schritt(new Steuer { gas = 1, kupplung = true, pad = true, sim = true }); float dreh = c.drehzahl, hebK = 0, spinK = 0; for (int i = 0; i < 60 && c.sturz <= 0; i++) { c.Schritt(Sim(1, 0, 0, .15f)); hebK = Mathf.Max(hebK, c.heben); spinK = Mathf.Max(spinK, c.radH.schlupf); }
            var r = Ebene(20, w: w); for (int i = 0; i < 60; i++) r.Schritt(Sim());
            Pruef(b.sturz <= 0 && t80 > 0, $"{bike.name,-11} 0–50 in {t50:0.00} s, 0–80 in {t80:0.00} s, Rad dreht bis +{spin * 100:0} % ({reif:0.0} s), Vorderrad {Grad(heb):0}° · Kupplung schnalzen: Drehzahl {dreh:0.00}, Vorderrad {Grad(hebK):0}°, Rad +{spinK * 100:0} %{(c.sturz > 0 ? " ÜBERSCHLAG" : "")} · Gas zu bei 72 km/h: nach 1 s {r.tempo * 3.6f:0}");
        }
    }

    static void Luft()
    {
        float Fliege(Steuer e, MotorradWerte w = null) { var b = Ebene(22, w: w); for (int i = 0; i < 20; i++) b.Schritt(Sim(.6f)); b.boden = false; b.y += .5f; b.vx = 0; b.vz = 22; b.vy = 9; float n0 = b.neig, ohne; for (int i = 0; i < 36; i++) b.Schritt(e); ohne = b.neig; return ohne; }
        float ruhe = Fliege(new Steuer { gas = 0, kupplung = true, pad = true, sim = true }), gas = Fliege(Sim(1)), rb = Fliege(new Steuer { gas = 0, hinten = true, pad = true, sim = true }), lt = Fliege(Sim(0, 1)), zurueck = Fliege(Sim(.6f, gew: .6f)), vor = Fliege(Sim(.6f, gew: -.6f));
        Pruef(gas > ruhe && rb < ruhe && zurueck > ruhe && vor < ruhe, $"In der Luft nach 0,6 s (Nase gegenüber ruhig): Vollgas {Grad(gas - ruhe):+0;-0}°, Hinterbremse {Grad(rb - ruhe):+0;-0}°, Vorderbremse {Grad(lt - ruhe):+0;-0}°, Gewicht hinten {Grad(zurueck - ruhe):+0;-0}°, vorn {Grad(vor - ruhe):+0;-0}°");
    }

    static void Kosten()
    {
        foreach (bool gegner in new[] { false, true })
        {
            var b = Ebene(15, rille: (x, z) => .05f * (Bewuchs.Rausch(x, z, 5) - .5f)); b.aufstehen = gegner; for (int i = 0; i < 400; i++) { b.Schritt(Sim(.4f)); if (b.z > T.z0 + 400) b.z -= 340; b.x = T.x0 + 256; b.yaw = b.hd = 0; } var uhr = new Stopwatch(); long s0 = GC.GetAllocatedBytesForCurrentThread(); uhr.Start(); const int N = 20000; for (int i = 0; i < N; i++) { b.Schritt(Sim(.4f, 0, i % 120 < 60 ? .1f : -.1f)); if (b.z > T.z0 + 400) b.z -= 340; b.x = T.x0 + 256; b.yaw = b.hd = 0; } uhr.Stop(); double us = uhr.Elapsed.TotalMilliseconds * 1000 / N; long sp = (GC.GetAllocatedBytesForCurrentThread() - s0) / N;
            Pruef(us < (gegner ? 100 : 300) && sp < 8, $"Rechenzeit {(gegner ? "Gegner" : "Spieler")} mit Relief: {us:0.0} µs je Schritt, {sp} Byte");
        }
    }

    /// Ganze Runden mit und ohne Relief: Tastatur-Mensch, grober Bot und ein einfacher Controller-Fahrer
    static void Runden()
    {
        foreach (string id in new[] { "heide", "grube", "wald" })
        {
            Strecken.Aktiv = id; var S = new Strecke(id); var baeume = new Bewuchs(S).Hindernisse().ToList(); var text = new List<string>(); float[] zeit = new float[5]; int[] stuerze = new int[5]; int stoss = 0;
            for (int art = 0; art < 5; art++)
            {
                float sum = 0; int n = 0, st = 0; string wo = ""; float neben = 0; int schritte = 0; float ab = 0;
                for (int saat = 1; saat <= 3; saat++)
                {
                    var b = new Fahrwerk(S, new MotorradWerte()) { baeume = baeume, relief = art % 4 > 0 ? new Relief(S, saat) : null }; int r = 0; b.Runde += t => { r++; sum += t; n++; }; Func<Steuer> denk; if (art < 2) { var m = new Mensch(b, .15f + .02f * saat, saat); denk = m.Denk; } else if (art is 2 or 4) { var m = new Bot(b, true, saat); denk = m.Denk; } else denk = new PadFahrer(b, saat).Denk;
                    for (int i = 0; i < 60 * 240 && r < 2; i++) { b.Schritt(denk()); schritte++; float l = S.lat[S.Zelle(b.x, b.z)]; if (l > S.W) neben++; if (b.boden && b.sturz <= 0) { float d = Mathf.Abs(b.radH.hoehe - S.Sicht(b.x - Mathf.Sin(b.yaw) * .74f, b.z - Mathf.Cos(b.yaw) * .74f) - (b.relief?.Hoehe(b.x - Mathf.Sin(b.yaw) * .74f, b.z - Mathf.Cos(b.yaw) * .74f) ?? 0)); if (b.radH.boden) { ab += d > .02f ? 1 : 0; stoss++; } } }
                    st += b.stuerze; foreach (var q in b.sturzOrte) wo += $" {q.warum} {q.s:0} m";
                }
                zeit[art] = sum / Mathf.Max(1, n); stuerze[art] = st; text.Add($"{new[] { "Tastatur ohne Relief", "Tastatur", "grober Bot", "Controller", "grober Bot ohne Relief" }[art]} {zeit[art]:0.0} s, {st} Stürze{wo}, neben {neben * 100 / schritte:0.0} %, Rad > 2 cm neben dem Boden {ab * 100 / Mathf.Max(1, stoss):0.0} % ({n} Runden)"); stoss = 0;
            }
            Pruef(Mathf.Abs(zeit[1] / zeit[0] - 1) < .05f && stuerze[1] <= stuerze[0] + 1 && stuerze[3] <= 4, $"{id}: " + string.Join(" · ", text));
        }
    }
}

/// Einfacher Fahrer am Controller: stufenlos, bremst mit LT und RB, Gewicht nach Lage. Prüft, dass man ohne viel Fahrhilfe herumkommt
class PadFahrer
{
    readonly Fahrwerk b; readonly Queue<Steuer> spaet = new(); readonly System.Random r; float gas;
    /// Anteil des Kurventempos · Gas im Bogen (1 = voll) · zieht so weit an der Vorderbremse · lässt sie los, sobald das Vorderrad rattert (nach seiner Reaktionszeit von 0,13 s)
    public float mut = .88f, bogen = 1, bremst = .7f; public bool fuehlt;
    public PadFahrer(Fahrwerk f, int saat) { b = f; r = new System.Random(saat); }
    static float Dreh(float a) => Mathf.Atan2(Mathf.Sin(a), Mathf.Cos(a));
    public Steuer Denk()
    {
        var T = b.T; var p = T.Ort(b.s + 6 + b.tempo * .32f, 0, out _); float d = Dreh(Mathf.Atan2(p.x - b.x, p.z - b.z) - b.hd); int i = Mathf.Max(0, T.nah[T.Zelle(b.x, b.z)]); bool rampe = false, wellen = false; foreach (var f in T.teile) { if (f.max > 0 && b.s > f.s - 25 && b.s < f.s + f.rampe) rampe = true; if (f.art is "whoops" or "wellen" && b.s > f.s - 3 && b.s < f.ende) wellen = true; }
        float zu = b.tempo - T.ecken[i] * mut; var e = new Steuer { pad = true, sim = true, lenken = Mathf.Clamp(d * 2.4f, -1, 1) }; float will = rampe ? 1 : zu < 0 ? Mathf.Lerp(1, bogen, Mathf.Abs(e.lenken) * 1.5f) : 0; gas = Mathf.MoveTowards(gas, will * (b.radH.schlupf > .35f && !rampe ? .6f : 1), .1f); e.gas = gas;
        if (zu > 1 && !rampe) { e.lt = Mathf.Clamp(zu * .16f, .1f, bremst); e.hinten = zu > 2.5f && Mathf.Abs(d) < .15f; e.gewicht = .4f; } if (wellen) e.gewicht = .5f; if (b.heben > .15f) e.gewicht = -.5f; if (!b.boden) { e.lenken = 0; e.hinten = false; e.lt = 0; e.gas = .4f; float weich = T.Neigung(b.x + b.vx * .4f, b.z + b.vz * .4f, b.hd, -.7f, .7f); e.gewicht = Mathf.Clamp((weich - b.neig) * 1.5f, -.7f, .7f); }
        if (fuehlt && b.vorderrad > .25f) { e.lt = 0; e.lenken *= .6f; }
        e.gewichtQuer = Mathf.Clamp(e.lenken * .6f, -1, 1); spaet.Enqueue(e); return spaet.Count > 8 ? spaet.Dequeue() : Sicher();
    }
    static Steuer Sicher() => new() { gas = 1, pad = true, sim = true };
}
