using System;
using System.Collections.Generic;
using System.Linq;
using Mx;
using UnityEngine;

/// Fährt die Events im Freeride-Park mit Bots ab und prüft, dass Bretter und Räder zusammenpassen
static class Parktest
{
    class Fahrt { public ParkLauf lauf; public string abbruch; public List<bool> tore = new(); public int stuerze; }

    static Strecke T;
    static List<Vector4> baeume;
    static Relief relief;

    /// Eine Fahrt durch ein Event, von Linie zu Linie wie ein Mensch. stoer greift in jeden Schritt ein, nachdem der Bot gelenkt hat
    static Fahrt Fahr(ParkEvent e, Bike bike, Func<Fahrwerk, ParkRunde, Steuer, Steuer> stoer = null)
    {
        var w = new MotorradWerte();
        bike.Fuelle(new MotorradWerte(), w);
        var b = new Fahrwerk(T, w) { baeume = baeume, relief = relief, spuren = false };
        var o = new Fahrt();
        bool fertig = false;
        var park = new ParkRunde(T, b)
        {
            Fertig = l => { o.lauf = l; fertig = true; },
            Abbruch = warum => { o.abbruch = warum; fertig = true; },
            Kontrolle = (_, ja) => o.tore.Add(ja),
        };
        b.Sturz += _ => park.Sturz();
        b.Landung += s => park.Landung(s);
        var namen = new[] { e.linie }.Concat(e.dann).ToArray();
        Linie Hol(int i) => T.linien.First(l => l.name == namen[i]);
        int nr = 0;
        b.Aufsetzen(T.pts[Hol(0).ab + 4].s, 8);
        var bot = new Bot(b) { linie = Hol(0), vollgas = .5f };
        for (int i = 0; i < 60 * 400 && !fertig; i++)
        {
            if (bot.Rest < 8 && nr + 1 < namen.Length) bot = new Bot(b) { linie = Hol(++nr), vollgas = .5f };
            var st = bot.Denk();
            if (nr + 1 < namen.Length && bot.Rest < 35 && b.tempo > 8) st.gas = -1; // vor der Abzweigung bremsen, dort geht es scharf herum
            if (!b.boden) st.gas = 0; // Gas in der Luft hebt die Nase
            if (stoer != null) st = stoer(b, park, st);
            b.Schritt(st);
            park.Schritt();
        }
        o.stuerze = b.stuerze;
        return o;
    }

    /// Hält die Lenktaste in jedem Flug so viele Sekunden. wechsel = mal links, mal rechts
    static Func<Fahrwerk, ParkRunde, Steuer, Steuer> Whips(float halten, bool wechsel)
    {
        float luft = 0;
        int seite = 1;
        return (b, _, e) =>
        {
            if (b.boden) { if (luft > .7f && wechsel) seite = -seite; luft = 0; }
            else if ((luft += Fahrwerk.DT) is > .15f && luft < .15f + halten) e.lenken = seite;
            return e;
        };
    }

    public static void Alles(Action<bool, string> Pruef)
    {
        Strecken.Aktiv = "freeride";
        T = new Strecke("freeride");
        baeume = new Bewuchs(T).Hindernisse().ToList();
        relief = new Relief(T);
        Pruef(ParkEvents.Alle.Length == Spielstand.PARK.Length && ParkEvents.Alle.All(e => ParkEvents.LinieVon(T, e) != null), $"{ParkEvents.Alle.Length} Park-Events, jedes mit seiner Line");

        // Zwei Tore an derselben Stelle: Dann finge immer nur das erste Event an
        var orte = ParkEvents.Alle.Select(e => T.pts[T.Index(ParkEvents.TorS(T, e))]).ToArray();
        float nah = float.MaxValue;
        for (int i = 0; i < orte.Length; i++) for (int j = 0; j < i; j++) nah = Mathf.Min(nah, new Vector2(orte[i].x - orte[j].x, orte[i].z - orte[j].z).magnitude);
        Pruef(nah > 15, $"Starttore stehen mindestens {nah:0} m auseinander");

        foreach (var e in ParkEvents.Alle)
        {
            var fahrten = Bikes.Alle.Select(b => Fahr(e, b)).ToArray();
            string wie = string.Join(", ", fahrten.Select(f => f.lauf == null ? f.abbruch ?? "nie fertig" : $"{ParkEvents.Text(e.art, f.lauf.Wert, 0)} {Spielstand.MEDAILLEN[f.lauf.Medaille]}"));
            var g = ParkEvents.Grenzen(T, e);
            Pruef(fahrten.All(f => f.lauf != null && f.stuerze == 0), $"{e.name}: alle Bikes kommen durch ({wie}; Gold {ParkEvents.Text(e.art, g[2], 0)})");
        }

        // Pfosten stehen anderthalb Meter neben der Spur: Dort darf kein Baum stehen, an einem Kontrollpunkt auch keine andere Line
        var eng = new List<string>();
        foreach (var e in ParkEvents.Alle)
        {
            var weg = ParkEvents.Weg(T, e, out var kontrollen);
            foreach (int i in kontrollen.Select(k => weg[k]).Append(T.Index(ParkEvents.TorS(T, e))).Append(T.Index(ParkEvents.ZielS(T, e)))) foreach (int seite in new[] { -1, 1 })
            {
                var p = T.Ort(T.pts[i].s, seite * (T.LinieBei(i).Breite + 1.2f), out _);
                foreach (var b in baeume) if (new Vector2(b.x - p.x, b.z - p.z).magnitude < b.w + .4f) eng.Add($"{e.name} bei {p.x:0}/{p.z:0}: Baum");
                if (kontrollen.Any(k => weg[k] == i) && i != T.LinieBei(i).ab + Mathf.RoundToInt(ParkEvents.ANFANG / Strecke.DS) && T.lat[T.Zelle(p.x, p.z)] < T.W - .2f) eng.Add($"{e.name} bei {p.x:0}/{p.z:0}: Fahrbahn");
            }
        }
        Pruef(eng.Count == 0, $"Alle Tore stehen frei{(eng.Count > 0 ? ": " + string.Join(", ", eng) : "")}");

        var jagd = ParkEvents.Alle.First(e => e.dann.Length > 0);
        var ganz = Fahr(jagd, Bikes.Standard);
        Pruef(ganz.tore.Count == 5 && ganz.tore.All(t => t) && ganz.lauf.strafe == 0, $"{jagd.name}: fünf Kontrollpunkte getroffen, keine Strafe");
        // Um das zweite Tor herum: seitlich versetzt vorbei, danach zurück auf die Spur
        float neben = 0;
        var vorbei = Fahr(jagd, Bikes.Standard, (b, park, e) =>
        {
            if (!park.Weiter(out float meter, out _) || park.lauf.tor != 1) return e;
            float soll = meter < 6 ? 5 : 0, dazu = Mathf.Clamp(soll - neben, -1, 1);
            neben += dazu;
            b.x += dazu * Mathf.Cos(b.yaw);
            b.z -= dazu * Mathf.Sin(b.yaw);
            return e;
        });
        Pruef(vorbei.lauf != null && vorbei.tore.Count(t => !t) == 1 && vorbei.lauf.strafe >= ParkEvents.STRAFE, $"Ein verpasstes Tor kostet {vorbei.lauf?.strafe:0} s, die Fahrt zählt weiter");

        var whips = ParkEvents.Alle.First(e => e.art == ParkArt.Whip);
        Pruef(Fahr(whips, Bikes.Standard).lauf is { Wert: 0, Medaille: 0 }, "Ohne Whip keine Punkte im Whip-Event");
        var klein = Fahr(whips, Bikes.Standard, Whips(.25f, false));
        var einseitig = Fahr(whips, Bikes.Standard, Whips(.5f, false));
        var beide = Bikes.Alle.Select(b => Fahr(whips, b, Whips(.5f, true)).lauf).ToArray();
        Pruef(klein.lauf?.Medaille is 1 or 2 && einseitig.lauf.Wert > klein.lauf.Wert, $"Kleine Whips {klein.lauf?.Wert:0} Punkte, große {einseitig.lauf?.Wert:0}");
        Pruef(beide.All(l => l is { Medaille: 3 }) && beide[Array.IndexOf(Bikes.Alle, Bikes.Standard)].Wert > einseitig.lauf.Wert, $"Whips auf beide Seiten: {string.Join(", ", beide.Select(l => $"{l?.Wert:0} {Spielstand.MEDAILLEN[l?.Medaille ?? 0]}"))}");

        Holz(Pruef);
    }

    /// Unter Brettern muss die Erde eben sein, sonst ragt sie durch. Die Räder rollen auf der Oberkante
    static void Holz(Action<bool, string> Pruef)
    {
        float schief = 0;
        int punkte = 0;
        foreach (var f in T.teile)
        {
            if (!f.holz && !f.Bretter) continue;
            var l = T.LinieBei(T.Index(f.s));
            float lang = f.art == "sprung" ? f.rampe : f.Laenge;
            // Eine Holzwand liegt nur außen in der Kurve
            float von = f.art == "wand" ? (f.seite < 0 ? l.Breite * .45f : -l.Breite) : -l.Breite, bis = f.art == "wand" ? (f.seite < 0 ? l.Breite : -l.Breite * .45f) : l.Breite;
            for (float s = 1; s < lang - .5f; s += .37f) for (float q = von; q <= bis; q += .23f)
            {
                var p = T.Ort(f.s + s, q, out _);
                schief = Mathf.Max(schief, Mathf.Abs(relief.Hoehe(p.x, p.z) - Relief.BRETTER));
                punkte++;
            }
        }
        Pruef(punkte > 1000 && schief < .012f, $"Räder rollen auf den Brettern: größte Abweichung {schief * 100:0.0} cm an {punkte} Stellen");
    }
}
