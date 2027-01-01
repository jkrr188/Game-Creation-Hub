using System;
using System.Collections.Generic;
using System.Linq;
using Mx;
using UnityEngine;

/// Flow, Kette, Abdrücken, Zwischenzeiten und Überholen: die Regeln für sich und einmal mit Bots gefahren
static class Belohnung
{
    public static void Alles(Action<bool, string> Pruef)
    {
        Regeln(Pruef);
        Gefuehl(Pruef);
        Zeiten(Pruef);
        Stand(Pruef);
        Park(Pruef);
        Rennen(Pruef);
    }

    static void Regeln(Action<bool, string> Pruef)
    {
        var b = new Fahrwerk(new Strecke("heide"), new MotorradWerte()) { tempo = 15 };
        Flow Neu() { var f = new Flow(); f.Setze(.5f, .5f, 0, 0); return f; }
        float Nach(Flow f, float sek) { for (int i = 0; i < sek * 60; i++) f.Schritt(b); return f.wert; }
        float gut = 0, mau = 0;
        var x = Neu(); x.Treffer("anlieger", 1); gut = x.wert - .5f;
        x = Neu(); x.Treffer("anlieger", .5f); mau = x.wert - .5f;
        Pruef(gut > 2 * mau && mau > 0, $"Flow: genau getroffen gibt {gut:0.00}, halb getroffen {mau:0.00}");
        x = Neu(); float h3 = Nach(x, 3), h12 = Nach(x, 9);
        Pruef(h3 > .49f && h12 < .2f, $"Flow hält {Flow.HALTEN:0} s und läuft dann aus: nach 3 s {h3:0.00}, nach 12 s {h12:0.00}");
        b.tempo = 0; x = Neu(); float steht = Nach(x, 2); b.tempo = 15;
        Pruef(steht < .05f, $"Wer stehen bleibt, verliert ihn ({steht:0.00} nach 2 s)");
        int hoch = 0; x = new Flow { Hoeher = _ => hoch++ };
        for (int i = 0; i < 12; i++) { x.Treffer(i % 2 == 0 ? "abdruck" : "landung", 1); Nach(x, .7f); }
        Pruef(hoch == 3 && x.Stufe == 3, $"Zwölf saubere Treffer führen durch alle drei Stufen ({hoch})");
        x.Treffer("scrub", 1); float w = x.wert; x.wert = .5f; x.Treffer("scrub", 1);
        Pruef(x.wert == .5f, "Derselbe Moment zweimal gemeldet zählt einmal");
    }

    static void Gefuehl(Action<bool, string> Pruef)
    {
        // los = Sekunden vor der Kante losgelassen, negativ = danach. Gibt das Urteil zurück, 9 = keins
        float Spring(float halten, float los, float guete = -1, float vy = 5, bool scrub = false, bool lernt = true)
        {
            float o = 9;
            Absprunggefuehl g = null;
            g = new Absprunggefuehl { lernt = lernt, Urteil = v => o = g.ZuKurz ? 5 : g.Sass(v) ? 0 : v };
            float kante = 1.5f, an = kante - los - halten, aus = kante - los;
            bool oben = false;
            for (float t = 0; t < 3; t += Fahrwerk.DT)
            {
                bool tief = t >= an && t < aus;
                if (!oben && t >= kante) { oben = true; if (scrub) g.Moment("scrub", 1); else if (guete >= 0) g.Moment("abdruck", guete); g.Absprung(tief, vy); }
                g.Schritt(tief, !oben || t > 2.6f);
            }
            return o;
        }
        float genau = Spring(.5f, .1f), frueh = Spring(.5f, .3f), spaet = Spring(.5f, -.2f);
        Pruef(genau == 0 && frueh < -.2f && frueh >= -1 && spaet > .2f && spaet <= 1, $"Abdrücken: genau {genau:0.00}, zu früh {frueh:0.00}, zu spät {spaet:0.00}");
        Pruef(Spring(.05f, 0) == 9 && Spring(.5f, 1) == 9 && Spring(.5f, .1f, -1, .5f) == 9 && Spring(0, 0) == 9, "Kein Urteil ohne Versuch, lange vorher und auf kleinen Wellen");
        Pruef(Spring(.5f, .2f, .9f) == 0 && Spring(.5f, .02f, .5f) > .15f && Spring(.15f, .1f, .5f) == 5, "Meldet das Fahrwerk eine Güte, gilt die: erst im letzten Augenblick los ist zu spät, zu kurz geduckt ist zu kurz");
        Pruef(Spring(.5f, -.2f, -1, 5, true) == 9 && Spring(.5f, -.6f, -1, 5, false, false) == 9 && Spring(.5f, -.6f) > .5f, "Scrub und Geduckt-Bleiben sind kein verpasster Abdruck, außer man lernt es noch");
    }

    static void Zeiten(Action<bool, string> Pruef)
    {
        var z = new Zwischenzeiten();
        var da = new List<float>();
        z.Stelle = da.Add;
        void Runde(float zeit, bool gueltig = true, float soll = 0) { for (float t = 0; t < zeit; t += .05f) z.Schritt(t / zeit, t, gueltig, soll); }
        Runde(80);
        bool neu = z.Runde(80, true) && da.Count == 0;
        Runde(76, true, 80);
        bool schneller = da.Count == 3 && da.All(d => d < 0) && da[2] < da[0] && Mathf.Abs(da[1] + 2) < .2f && z.Runde(76, true);
        da.Clear();
        Runde(70, false, 76);
        Pruef(neu && schneller && da.Count == 0 && !z.Runde(70, false), "Zwischenzeiten: drei Stellen, − heißt schneller, ungültige Runden zählen nicht");
        var y = new Zwischenzeiten(); y.Lies(z.AlsText());
        string gut = y.AlsText();
        foreach (string kaputt in new[] { null, "", "1;2", "80;90;91;92", "80;30;20;60", "NaN;1;2;3" }) y.Lies(kaputt);
        Pruef(gut == z.AlsText() && y.AlsText() == gut, $"Zwischenzeiten überstehen Speichern und kaputte Texte ({gut})");
    }

    static void Stand(Action<bool, string> Pruef)
    {
        var s = Spielstand.Lies("mx1;2;gipfel:3:2100:1:98.50;park:steinbach:2:142.20;outfit:donner");
        int sterne = s.Sterne;
        bool neu = s.MeldeKette("Kammflug", 1840) && !s.MeldeKette("Kammflug", 900) && s.MeldeKette(Kette.PARK, 5200) && !s.MeldeKette("a:b", 5);
        s.abgedrueckt = 2;
        var t = Spielstand.Lies(s.AlsText());
        Pruef(neu && t.BesteKette("Kammflug") == 1840 && t.BesteKette(Kette.PARK) == 5200 && t.abgedrueckt == 2 && t.Sterne == sterne && t.Park("steinbach").stufe == 2 && t.outfit == "donner", "Ketten stehen im Spielstand, ein alter bleibt gültig");
    }

    static void Park(Action<bool, string> Pruef)
    {
        Strecken.Aktiv = "freeride";
        var T = new Strecke("freeride");
        var baeume = new Bewuchs(T).Hindernisse().ToList();
        foreach (var l in T.linien)
        {
            var b = new Fahrwerk(T, new MotorradWerte()) { baeume = baeume };
            var flow = new Flow();
            var k = new Kette(T, b);
            LinienFahrt fazit = null;
            int verloren = 0, hoechst = 0;
            k.AmEnde = f => { if (f.linie == l) fazit ??= f; };
            k.Verloren = _ => verloren++;
            flow.Gelungen = k.Gelungen;
            b.Landung += s => { flow.Landung(s); k.Landung(s, flow.WhipGrad); };
            b.Sturz += _ => k.Sturz();
            b.Moment += flow.Treffer;
            b.Aufsetzen(T.pts[l.ab + 4].s, 8);
            var bot = new Bot(b) { linie = l, vollgas = .5f };
            float laenge = (l.bis - l.ab) * Strecke.DS, zeit = 0;
            for (; zeit < 240 && fazit == null; zeit += Fahrwerk.DT)
            {
                var e = bot.Denk();
                if (!l.rund && bot.Rest < 4) e.gas = -1;
                b.Schritt(e);
                flow.Schritt(b);
                k.Schritt();
                hoechst = Mathf.Max(hoechst, k.Wert);
            }
            Pruef(fazit != null && fazit.kette > 0, $"{l.name} ({laenge:0} m): Zusammenfassung nach {zeit:0} s mit Kette {fazit?.kette}, Sprung {fazit?.weite:0} m, Flow bis {flow.hoechst:0.00}, {b.stuerze} Stürze");
        }

        // Abwechslung gegen Wiederholung, Landen sichert, Sturz verliert
        var c = new Fahrwerk(T, new MotorradWerte());
        int Wert(params string[] arten) { var k = new Kette(T, c); foreach (string a in arten) { k.Gelungen(a, 1); for (int i = 0; i < 100; i++) k.Schritt(); } return k.Wert; }
        c.tempo = 15;
        int gleich = Wert("wheelie", "wheelie", "wheelie"), bunt = Wert("wheelie", "drift", "anlieger");
        Pruef(bunt > 1.5f * gleich, $"Abwechslung bringt mehr: dreimal dasselbe {gleich}, dreimal Verschiedenes {bunt}");
        var j = new Kette(T, c);
        int weg = 0, park = 0;
        j.Verloren = v => weg = v;
        j.Melde = (wo, v) => { if (wo == Kette.PARK) park = v; return true; };
        j.Gelungen("scrub", 1);
        bool offen = j.Wert == 0 && j.Schwebt > 0;
        j.Landung(new Sprung { name = "Kuppe", weite = 20, zeit = 1, note = 2 }, 0);
        int sicher = j.Wert;
        j.Gelungen("abdruck", 1);
        j.Landung(new Sprung { name = "Kuppe", weite = 20, zeit = 1, note = 0 }, 0);
        bool hart = j.Wert == sicher && j.Schwebt == 0;
        j.Sturz();
        Pruef(offen && sicher > 0 && hart && weg == sicher && j.Wert == 0 && park == 0, $"Landen sichert ({sicher}), hart gelandet zählt nicht, ein Sturz verliert alles");
        j.Gelungen("wheelie", 1);
        for (int i = 0; i < 60 * (Kette.HALTEN + 1); i++) j.Schritt();
        Pruef(j.Wert == 0 && park > 0, $"Ohne neues Glied endet die Kette nach {Kette.HALTEN:0} s und bleibt gespeichert ({park})");
    }

    static void Rennen(Action<bool, string> Pruef)
    {
        Strecken.Aktiv = "heide";
        var T = new Strecke("heide");
        var l = Kampagne.Alle.First(x => x.modus == Modus.Rennen && x.strecke == "heide");
        var w = new MotorradWerte();
        var b = new Fahrwerk(T, w);
        var feld = new Feld(T, w, b, l.gegner, 0, l.runden);
        var r = new Mx.Rennen(l, 0, b, feld);
        int vorbei = 0, platz = 0;
        r.zweikampf.Vorbei = (_, g) => vorbei++;
        b.Landung += r.flow.Landung;
        b.Moment += r.flow.Treffer;
        var bot = new Bot(b);
        for (int i = 0; i < 60 * 600 && r.phase != Phase.Ziel; i++)
        {
            if (r.phase == Phase.Start) { r.Ampel(); feld.Warten(); continue; }
            b.Schritt(r.zeit < 5 ? new Steuer { gas = .2f } : bot.Denk()); // lässt das Feld erst ziehen
            feld.Schritt();
            r.Schritt();
            if (r.zeit < 7) platz = r.platz;
        }
        // Wer gerade liegt oder noch aufsteht, zählt nicht als überholt
        Pruef(platz == 5 && r.platz < 3 && vorbei is >= 2 and <= 12, $"Überholen: von Platz {platz} auf {r.platz}, {vorbei}-mal gemeldet, Flow bis {r.flow.hoechst:0.00}");
    }
}
