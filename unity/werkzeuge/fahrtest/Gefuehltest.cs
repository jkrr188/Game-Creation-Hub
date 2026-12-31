using System;
using System.Collections.Generic;
using System.Linq;
using Mx;
using UnityEngine;

/// Abschnitt GEFÜHL (`-- gefuehl`): Was die Hände am Controller bewirken. Whip und Scrub an einem echten Sprung, Sprungweiten, Kurventempo in der Rille, Bremswellen, Kupplung, Vibration
static partial class Radtest
{
    public static int Gefuehl()
    {
        fehler = 0; Console.WriteLine("GEFÜHL"); Whips(); Weiten(); T = new Strecke("heide"); Array.Clear(T.lat, 0, T.lat.Length); Array.Fill(T.nah, -1); T.teile.RemoveAll(f => f.art != "start");
        Kurventempo(); Bremswellen(); Kupplungen(); Vibrationen(); Console.WriteLine(fehler == 0 ? "GEFÜHL: ALLES GRÜN" : $"GEFÜHL: {fehler} FEHLER"); return fehler;
    }

    /// Ein Sprung: 14 m vor der Kante mit dem geplanten Tempo auf der Mitte. denk bekommt die Flugzeit (−1 = noch am Boden)
    static (Sprung q, float t45, float max, float ende, float wackeln, float hoehe, string sturz) Springe(Strecke S, Hindernis f, Func<Fahrwerk, float, Steuer> denk, MotorradWerte w = null, float tempo = 1)
    {
        var b = new Fahrwerk(S, w ?? new MotorradWerte()) { rau = 0 }; b.Aufsetzen(f.s - 4, f.v0 * tempo); Sprung? q = null; string sturz = null; b.Landung += l => q ??= l; b.Sturz += x => sturz ??= x; float t = -1, t45 = 0, max = 0, ende = 0, h0 = 0, hoehe = 0; bool war = false;
        for (int i = 0; i < 60 * 8 && q == null && sturz == null; i++)
        {
            b.Schritt(denk(b, t)); if (!b.boden && !war && b.s > f.s + f.rampe - 4) { war = true; t = 0; h0 = b.y; } if (!war) continue; if (!b.boden) { t += DT; ende = Mathf.Abs(Grad(b.Whip)); max = Mathf.Max(max, ende); hoehe = Mathf.Max(hoehe, b.y - h0); if (t45 == 0 && ende >= 45) t45 = t; }
        }
        return (q ?? default, t45, max, ende, b.wackeln, hoehe, sturz);
    }

    static void Whips()
    {
        Strecken.Aktiv = "heide"; var S = new Strecke("heide"); var f = S.teile.Where(f => f.max > 0).OrderByDescending(f => f.ende - f.s).First(); Console.WriteLine($"  Sprung „{f.name}“, geplant {f.v0:0.0} m/s, Lücke {f.luecke:0} m");
        // Zurückholen wie ein Fahrer: dagegenhalten, loslassen, sobald es von selbst zurückdreht
        float alt = 0; void Hole(Fahrwerk b, ref Steuer e) { float w = b.Whip, dreh = (w - alt) / DT; alt = w; if (Mathf.Abs(dreh) > 9) dreh = 0; float q = Mathf.Clamp(-(w * 1.3f + dreh * .35f), -1, 1); e.lenken = q; e.gewichtQuer = q; }
        // Whip bis kurz vor der Landung halten, dann zurückholen
        const float HALTEN = .75f; Steuer Whip(Fahrwerk b, float t, float stick, float gew, bool vorher, bool zurueck, float lt = 0)
        {
            var e = Sim(1, t >= 0 && t < HALTEN ? lt : 0); if (t < 0 && !(vorher && b.s > f.s + f.rampe - 7)) return e; if (t < HALTEN) { e.lenken = stick; e.gewichtQuer = gew; } else if (zurueck) Hole(b, ref e); return e;
        }
        var nur = Springe(S, f, (b, t) => Whip(b, t, 1, 0, false, false)); var mit = Springe(S, f, (b, t) => Whip(b, t, 1, 1, false, false)); var vorher = Springe(S, f, (b, t) => Whip(b, t, 1, 1, true, true)); var gebremst = Springe(S, f, (b, t) => Whip(b, t, 1, 0, false, false, 1)); var gewicht = Springe(S, f, (b, t) => Whip(b, t, 0, 1, false, false));
        var tasten = Springe(S, f, (b, t) => new Steuer { gas = 1, lenken = t >= 0 && t < HALTEN ? 1 : 0 });
        string Zeile((Sprung q, float t45, float max, float ende, float wackeln, float hoehe, string sturz) r) => $"45° {(r.t45 > 0 ? $"nach {r.t45:0.00} s" : "nie")}, bis {r.max:0}°, Landung {r.ende:0}°{(r.sturz != null ? " STURZ " + r.sturz : r.wackeln > 0 ? $" (wackelt {r.wackeln:0.00})" : "")}";
        Pruef(mit.t45 > 0 && vorher.t45 > 0 && (nur.t45 == 0 || mit.t45 < nur.t45) && vorher.t45 < mit.t45, $"Whip, linker Stick allein: {Zeile(nur)} · mit Gewicht: {Zeile(mit)} · schon auf der Rampe eingeleitet, dann zurückgeholt: {Zeile(vorher)}");
        Pruef(gebremst.max < nur.max && gewicht.max > 10, $"Whip, Vorderrad steht (Bremse): {Zeile(gebremst)} · nur Gewicht: {Zeile(gewicht)}"); Pruef(vorher.sturz == null && vorher.max > 60 && vorher.ende < 25, "Voller Whip lässt sich gerade landen");
        Pruef(tasten.max > 60 && tasten.sturz == null, $"Whip, Tastatur D: {Zeile(tasten)}");
        var ohne = Springe(S, f, (_, _) => Sim(1)); string Flug((Sprung q, float t45, float max, float ende, float wackeln, float hoehe, string sturz) r) => $"{r.q.weite:0.0} m weit, {r.hoehe:0.0} m hoch, {r.q.zeit:0.00} s, {(r.sturz != null ? "STURZ " + r.sturz : r.q.daneben < 0 ? "zu kurz" : r.q.daneben > 0 ? "zu weit" : "passt")}, Aufprall {r.q.aufprall:0.0}";
        Steuer Scrub(Fahrwerk b, float t, bool knopf) { var e = Sim(1); if (t < 0 && b.s > f.s + f.rampe - 8 || t >= 0 && t < .3f) { e.lenken = .5f; if (knopf) e.scrub = true; else { e.gewicht = -.8f; e.gewichtQuer = .8f; } } else if (t > .3f) Hole(b, ref e); return e; }
        var gs = Springe(S, f, (b, t) => Scrub(b, t, false)); var ks = Springe(S, f, (b, t) => Scrub(b, t, true)); var gs2 = Springe(S, f, (b, t) => Scrub(b, t, false), tempo: 1.06f); var o2 = Springe(S, f, (_, _) => Sim(1), tempo: 1.06f);
        Pruef(gs.hoehe < ohne.hoehe * .93f && gs.sturz == null, $"Scrub: normal {Flug(ohne)} · mit Gewicht vorn-seitlich {Flug(gs)} · Knopf {Flug(ks)} · 6 % schneller {Flug(o2)} · 6 % schneller mit Scrub {Flug(gs2)}");
    }

    static void Weiten()
    {
        foreach (string id in new[] { "heide", "grube", "wald" })
        {
            Strecken.Aktiv = id; var S = new Strecke(id); var o = new List<string>(); int kurz = 0, weit = 0, st = 0, zk = 0, zw = 0, zs = 0; foreach (var f in S.teile.Where(f => f.max > 0))
            {
                var c = Springe(S, f, (_, _) => Sim(1)); var k = Springe(S, f, (_, _) => new Steuer { gas = 1 }); o.Add($"{f.name} {c.q.weite:0.0}/{k.q.weite:0.0}"); if (c.sturz != null) st++; if (c.q.daneben < 0) kurz++; if (c.q.daneben > 0) weit++; if (k.sturz != null) zs++; if (k.q.daneben < 0) zk++; if (k.q.daneben > 0) zw++;
            }
            Pruef(st == 0 && zs == 0 && kurz <= zk + 1 && weit <= zw + 1, $"Weiten {id}, Controller/Tastatur bei Vollgas (m): {string.Join(" · ", o)} | Controller zu kurz {kurz}, zu weit {weit}, Stürze {st}, Tastatur {zk}/{zw}/{zs}");
        }
    }

    /// Größtes Tempo, mit dem der Fahrer im Kreis (Halbmesser r) höchstens 60 cm von der Linie abkommt. Er fängt schon auf dem Kreis an, damit nur die Kurve selbst zählt
    static float Bogentempo(float r, float tief, float locker, bool sim, float gewQuer, MotorradWerte w = null, float nass = .3f)
    {
        float best = 0; for (float v = 7; v < 26; v += .25f)
        {
            float x0 = T.x0 + 256 + r, z0 = T.z0 + 40, zz = z0, breit = .38f; float Tief(float x, float z) { float a = Mathf.Abs(Mathf.Sqrt((x - r) * (x - r) + (z - zz) * (z - zz)) - r); return a < breit ? -tief * .5f * (1 + Mathf.Cos(a / breit * Mathf.PI)) : a < .7f ? tief * .25f * Mathf.Sin((a - breit) / (.7f - breit) * Mathf.PI) : 0; }
            var b = Ebene(v, w: w, rille: Tief, locker: locker, nass: nass); b.rau = 0; bool gut = true; float dreh = 0, alt = b.hd; for (int i = 0; i < 500 && dreh < 4f; i++)
            {
                float ex = b.x - x0, ez = b.z - z0, d = Mathf.Sqrt(ex * ex + ez * ez), ab = d - r /* + = zu weit außen */, soll = Mathf.Atan2(ex, ez) + Mathf.PI / 2; float dh = Mathf.Atan2(Mathf.Sin(soll - b.hd), Mathf.Cos(soll - b.hd)), lenk = Mathf.Clamp(v / r / (1.6f / (1 + v * .02f)) + dh * 2.5f + ab * .9f, -1, 1);
                var e = sim ? Sim(.45f, 0, lenk) : new Steuer { gas = 0, lenken = lenk }; e.gewichtQuer = gewQuer * Mathf.Sign(lenk); b.Schritt(e); b.tempo = v; dreh += Mathf.Atan2(Mathf.Sin(b.hd - alt), Mathf.Cos(b.hd - alt)); alt = b.hd; if (b.sturz > 0 || Mathf.Abs(ab) > .6f) { gut = false; break; }
            }
            if (!gut) break; best = v;
        }
        return best;
    }
    static void Kurventempo()
    {
        float glatt = Bogentempo(12, 0, .4f, true, 0), innen = Bogentempo(12, 0, .4f, true, 1), r8 = Bogentempo(12, .08f, .4f, true, 0), r15 = Bogentempo(12, .15f, .4f, true, 0), r20 = Bogentempo(12, .20f, .4f, true, 0), r15i = Bogentempo(12, .15f, .4f, true, 1), tg = Bogentempo(12, 0, .4f, false, 0), t15 = Bogentempo(12, .15f, .4f, false, 0);
        Pruef(r15 > glatt * 1.08f && r15 < glatt * 1.45f && r20 >= r15 && innen >= glatt, $"Kurve, Halbmesser 12 m, Controller: glatt {glatt * 3.6f:0} km/h, Gewicht innen {innen * 3.6f:0}, Rille 8 cm {r8 * 3.6f:0}, 15 cm {r15 * 3.6f:0}, 20 cm {r20 * 3.6f:0}, 15 cm und Gewicht innen {r15i * 3.6f:0} · Tastatur glatt {tg * 3.6f:0}, Rille 15 cm {t15 * 3.6f:0}");
    }

    static void Bremswellen()
    {
        float Welle(float h, float z) => h / 2 * (1 - Mathf.Cos(z / 1.5f * 2 * Mathf.PI)); var weg = new Dictionary<string, float>(); var o = new List<string>();
        foreach (var (name, h, e) in new[] { ("glatt", 0f, Sim(0, .75f)), ("Wellen 10 cm", .10f, Sim(0, .75f)), ("Wellen 10 cm, Gewicht hinten", .10f, Sim(0, .75f, 0, .7f)), ("glatt, Tastatur", 0f, new Steuer { gas = -1 }), ("Wellen 10 cm, Tastatur", .10f, new Steuer { gas = -1 }) })
        {
            var b = Ebene(20, rille: (_, z) => Welle(h, z)); b.rau = 0; for (int i = 0; i < 30; i++) { b.Schritt(Sim(.5f)); b.tempo = 20; } float z0 = b.z, gv = 9, gb = -9, hv = 9, hb = -9, fv = 0, fh = 0, luft = 0; int n = 0; for (int i = 0; i < 400 && b.tempo > 1 && b.sturz <= 0; i++) { b.Schritt(e); if (b.tempo < 4) continue; n++; gv = Mathf.Min(gv, b.radV.federweg); gb = Mathf.Max(gb, b.radV.federweg); hv = Mathf.Min(hv, b.radH.federweg); hb = Mathf.Max(hb, b.radH.federweg); fv += Mathf.Abs(b.radV.federV); fh += Mathf.Abs(b.radH.federV); if (b.radV.last <= 0) luft++; }
            weg[name] = b.z - z0; o.Add($"{name}: {(b.sturz > 0 ? "STURZ " : "")}{b.z - z0:0.0} m, Gabel {gv * 100:0}–{gb * 100:0} cm ({fv / n:0.0} m/s), Federbein {hv * 100:0}–{hb * 100:0} cm ({fh / n:0.0} m/s), Vorderrad {luft * 100 / n:0} % ohne Last");
        }
        Pruef(weg["Wellen 10 cm"] > weg["glatt"] * 1.04f && weg["Wellen 10 cm, Gewicht hinten"] < weg["Wellen 10 cm"] * 1.05f && weg["Wellen 10 cm, Tastatur"] < weg["glatt, Tastatur"] * 1.35f, "Bremsweg 72–0 km/h: " + string.Join(" · ", o));
    }

    static void Kupplungen()
    {
        var o = new List<string>(); bool gut = true; foreach (string id in new[] { Bikes.Alle[0].id, Bikes.Alle[1].id, Bikes.Alle[2].id })
        {
            float Raus(Func<int, float> hebel, out float heb) { var b = Ebene(3.5f, w: Werte(id), rille: (_, _) => 0f, locker: .3f); b.rau = 0; heb = 0; for (int i = 0; i < 30; i++) { b.Schritt(Sim(.2f)); b.tempo = 3.5f; } for (int i = 0; i < 60; i++) { var e = Sim(1, 0, 0, -.3f); e.hebel = hebel(i); b.Schritt(e); heb = Mathf.Max(heb, b.heben); } return b.tempo * 3.6f; }
            float ohne = Raus(_ => 0, out float h0), halb = Raus(i => i < 25 ? .5f : 0, out float h1), voll = Raus(i => i < 12 ? 1 : 0, out float h2), lang = Raus(i => i < 60 ? .5f : 0, out _); gut &= halb < ohne * 1.35f && lang < ohne * 1.35f && voll < ohne * 1.35f; o.Add($"{Bikes.Finde(id).name}: ohne {ohne:0} km/h, 0,4 s halb gezogen {halb:0}, 0,2 s ganz und los {voll:0} (Vorderrad {Grad(h0):0}°/{Grad(h1):0}°/{Grad(h2):0}°)");
        }
        float Heb(string id, bool kupplung, float gew) { var b = Ebene(6, w: Werte(id), rille: (_, _) => 0f, locker: .2f); b.rau = 0; float h = 0; for (int i = 0; i < 75 && b.sturz <= 0; i++) { var e = Sim(i < 12 && kupplung ? 1 : .8f, 0, 0, i < 12 ? 0 : gew); e.hebel = kupplung && i < 12 ? 1 : 0; b.Schritt(e); h = Mathf.Max(h, b.heben); } return Grad(h); }
        var heb = new List<string>(); bool steigt = true; foreach (var k in Bikes.Alle) { float ohneK = Heb(k.id, false, .1f), mitK = Heb(k.id, true, .1f); steigt &= mitK >= ohneK && mitK < 75; heb.Add($"{k.name} {ohneK:0}°/{mitK:0}°"); } Pruef(steigt, "Vorderrad heben bei 22 km/h, nur Gas/Kupplung geschnalzt: " + string.Join(" · ", heb));
        Pruef(gut, "Aus der Spitzkehre, 13 km/h, nach 1 s Vollgas: " + string.Join(" · ", o));
    }

    /// Das muss sich in den Händen klar unterscheiden: ruhiges Rollen, Bremswellen, durchdrehendes Rad, rutschendes Vorderrad, Landung, Flug
    static void Vibrationen()
    {
        (float tief, float mittel, float fein, int stoesse) Fuehl(Fahrwerk b, Steuer e, int n) { float t = 0, m = 0, f = 0, alt = 0; int s = 0, k = 0; bool steigt = false; for (int i = 0; i < n && b.sturz <= 0; i++) { b.Schritt(e); t = Mathf.Max(t, b.handTief); m += b.handTief; f += b.handFein; k++; if (b.handTief > alt + .05f) { if (!steigt) s++; steigt = true; } else if (b.handTief < alt) steigt = false; alt = b.handTief; } return (t, m / k, f / k, s); }
        var eben = Ebene(15, rille: (_, _) => 0f); eben.rau = 0; Fuehl(eben, Sim(.4f), 40); var glatt = Fuehl(eben, Sim(.4f), 60); var uneben = Ebene(15, rille: (_, _) => 0f); Fuehl(uneben, Sim(.4f), 40); var loecher = Fuehl(uneben, Sim(.4f), 60); var wellen = Ebene(20, rille: (_, z) => .05f * (1 - Mathf.Cos(z / 1.5f * 2 * Mathf.PI))); for (int i = 0; i < 30; i++) { wellen.Schritt(Sim(.5f)); wellen.tempo = 20; } var w = Fuehl(wellen, Sim(0, .4f), 60);
        var dreht = Fuehl(Ebene(4, w: Werte(Bikes.Alle[3].id), rille: (_, _) => 0f, locker: .8f), Sim(1), 30); var vorn = Fuehl(Ebene(22, rille: (_, _) => 0f, locker: .8f), Sim(0, 1), 30);
        var l = Ebene(15); l.rau = 0; l.boden = false; l.vz = 15; l.y += 1.8f; var luft = Fuehl(l, Sim(.4f), 30); int k2 = 0; while (!l.boden && k2++ < 100) l.Schritt(Sim(.4f)); var landung = Fuehl(l, Sim(.4f), 20);
        Pruef(luft.tief < .05f && glatt.tief < .1f && w.tief > .25f && w.stoesse >= 6 && dreht.fein > glatt.fein * 2 && vorn.tief > .2f && landung.tief > w.tief, $"Vibration (schwer bis/fein im Mittel): glatt rollen {glatt.tief:0.00}/{glatt.fein:0.00} · kleine Löcher {loecher.tief:0.00}/{loecher.fein:0.00} · Bremswellen {w.tief:0.00}/{w.fein:0.00}, {w.stoesse} Stöße je s · Rad dreht durch {dreht.tief:0.00}/{dreht.fein:0.00} · Vorderrad rutscht {vorn.tief:0.00}/{vorn.fein:0.00} · Flug {luft.tief:0.00}/{luft.fein:0.00} · Landung 6 m/s {landung.tief:0.00}");
    }
}
