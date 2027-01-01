using System;
using System.IO;
using System.Linq;
using Kampf;
using UnityEngine;

// Abschnitt „aufgeben“: Wer allein, verwundet oder in die Enge getrieben ist, wirft die Waffe weg (Hirn.Ergeben, nur mit Menschen)
static partial class Los
{
    static void Aufgeben()
    {
        Console.WriteLine("\nAUFGEBEN");
        UnveraendertOhne();
        for (int st = 0; st < 3; st++)
        {
            var str = NeueStrasse();
            const int N = 12;
            var summe = new Gefecht(str, werte, waffen, st, 1);
            var zahlen = new int[N];
            int siege = 0;
            for (int i = 0; i < N; i++)
            {
                foreach (var p in str.deckung) { p.besetzt = null; p.gesperrtBis = 0; }
                var g = new Gefecht(str, werte, waffen, st, (uint)(i * 31 + 9)) { gott = true };
                g.F.aufgebenErlaubt = true;
                g.StelleMission();
                g.Laufe(420);
                if (g.sieg) siege++;
                zahlen[i] = g.ergeben;
                summe.Addiere(g);
            }
            double mittel = zahlen.Average();
            Console.WriteLine($"Mission 1, {werte.stufen[st].id}: je Lauf geben {string.Join(" ", zahlen)} auf, Mittel {F(mittel)} von 16, {summe.entkommen} sind entkommen, frühestens nach {F(summe.ersteAufgabe)} s");
            Pruefe(mittel is >= 2 and <= 4, $"{werte.stufen[st].id}: im Mittel geben zwei bis vier auf ({F(mittel)})");
            Pruefe(siege == N, $"{werte.stufen[st].id}: Mission endet, auch wenn Kniende noch leben ({siege}/{N})");
            Pruefe(summe.schussNachher == 0 && summe.falscheErgeben == 0, $"danach schießt keiner mehr, keiner zählt als Kämpfer, hält Zielrecht oder Deckung, kein Schwerer, kein Schild ({summe.schussNachher} Schüsse, {summe.falscheErgeben} falsch)");
            Pruefe(summe.maxErgeben <= 3 && summe.kuerzesterAbstand >= 6 && summe.ersteAufgabe >= 15, $"nie mehr als drei zugleich ({summe.maxErgeben}), Abstand mindestens {F(summe.kuerzesterAbstand)} s, nie in den ersten 15 s");
            Pruefe(summe.inWand == 0 && summe.ruckErgeben == 0 && summe.haenger <= N, $"niemand steckt in der Wand ({summe.inWand}), Aufgebende rucken nicht ({summe.ruckErgeben}), Hänger {summe.haenger}");
        }
        Einzeln();
    }

    /// Ohne aufgebenErlaubt (Straßenrausch) darf sich nichts ändern, auch nicht der Zufall
    static void UnveraendertOhne()
    {
        var aus = new Gefecht(NeueStrasse(), werte, waffen, 1, 5) { gott = true };
        var an = new Gefecht(NeueStrasse(), werte, waffen, 1, 5) { gott = true };
        an.F.aufgebenErlaubt = true;
        aus.StelleMission();
        an.StelleMission();
        aus.Laufe(15);
        an.Laufe(15);
        Pruefe(aus.summe == an.summe, "vor der ersten Gelegenheit läuft alles bitgleich, ob erlaubt oder nicht");

        // Fester kleiner Schauplatz mit festen Werten, damit Änderungen an den JSON-Dateien nicht hereinspielen
        string tmp = Path.Combine(Path.GetTempPath(), "kampftest-fest.json");
        File.WriteAllText(tmp, "{haeuser:[{ort:[-9,0,16],breite:5,tiefe:5}],autos:[{ort:[3,0,14],breite:1.9,laenge:4.6,yaw:70},{ort:[-4,0,24],breite:1.9,laenge:4.6,yaw:15}],deckung:[{ort:[6,0,22],breite:2.4,tiefe:.6,art:'mauer'},{ort:[0,0,19],breite:2.4,tiefe:.6,art:'mauer'}],szenen:[],laternen:[],gegner:[],grenze:{min:[-40,0,-40],max:[40,0,50]}}");
        var w = new GegnerWerte { basis = new(), stufen = new[] { new Stufe { id = "fest" }, new Stufe { id = "fest" } }, typen = new[] { new GegnerTyp { id = "soldat" }, new GegnerTyp { id = "sturm", hp = .75f, tempo = 1.4f, nah = true }, new GegnerTyp { id = "schwer", hp = 3.2f, tempo = .68f, salve = 3, zaeh = true } } };
        var g = new Gefecht(new Strasse(tmp), w, new() { ["gewehr"] = new WaffenWerte { id = "gewehr", dmg = 26, rpm = 650, mag = 30, reload = 2, ads = .004f } }, 1, 17) { gott = true };
        g.Spieler(new(0, 0, -8));
        for (int i = 0; i < 7; i++) g.Stelle(w.typen[i % 5 % 3], new(i * 3 - 9, 0, 28 + i % 2 * 3), 180, "t" + i / 4, false, true, false);
        g.Laufe(40);
        // Wer das Verhalten mit Absicht ändert, trägt hier die neue Zahl ein
        const ulong VORHER = 0x66de031979a3e1bd;
        Pruefe(g.summe == VORHER && g.gefallen > 2 && g.ergeben == 0, $"ohne Erlaubnis bitgleich wie vor dem Aufgeben (Prüfsumme {g.summe:x16}, {g.gefallen} gefallen)");
    }

    /// Lässt ihn aufgeben: 15 s Gefecht abwarten, dann so lange würfeln, bis es ihm reicht
    static bool Zwinge(Gefecht g, Hirn h)
    {
        g.F.aufgebenErlaubt = true;
        g.Laufe(16);
        h.hp = h.maxHp * .3f;
        for (int i = 0; i < 1200 && !h.Ergeben; i++) { h.Erwaege(true); g.Schritt(); }
        return h.Ergeben;
    }

    static void Einzeln()
    {
        // Kniet sichtbar vor dem Spieler, sieht ihn an, stirbt normal und still
        var g = new Gefecht(NeueStrasse(), werte, waffen, 1, 3) { still = true, gott = true };
        g.Spieler(new(25.8f, 0, -60));
        var h = g.Stelle(Typ("soldat"), new(25.8f, 0, -38), 180, "x", false, true, false);
        bool auf = Zwinge(g, h);
        g.Laufe(5);
        var auge = g.F.spieler.auge;
        float winkel = Mathf.Abs(Taktik.Wickle(Mathf.Atan2(g.F.spieler.ort.x - h.ort.x, g.F.spieler.ort.z - h.ort.z) - h.yaw));
        Pruefe(auf && h.hocke > .95f && h.geduckt && Taktik.Laenge(h.tempo.x, h.tempo.z) == 0 && winkel < .1f && g.str.Sicht(auge, h.ort + new Vector3(0, 1.05f, 0)), $"kniet nach 5 s still im Blick des Spielers, sieht ihn an ({F(winkel, 2)} rad)");
        int schuesse = 0;
        g.beimSchuss = (w, s) => schuesse++;
        var posten = g.Stelle(Typ("soldat"), h.ort + new Vector3(0, 0, 9), 0, "y", true, false, false);
        var davor = g.F.KameradImWeg(posten, h.ort + new Vector3(0, 1.1f, 4), h.ort + new Vector3(0, 1.1f, -6));
        Pruefe(davor, "Kameraden schießen nicht durch ihn hindurch");
        foreach (var x in g.F.alle) x.sieht = false;
        int rufe = g.Rufe("mann");
        g.Spieler(new(-70, 0, 60)); // der Posten soll nur vom Tod des Knienden erfahren können
        h.Treffer(999, Zone.Rumpf, true, out _);
        g.Laufe(3);
        Pruefe(!h.lebt && h.hatAufgegeben && !h.Ergeben && posten.zustand == Zustand.Posten && g.Rufe("mann") == rufe && schuesse == 0, $"stirbt wie jeder andere, ohne Alarm und ohne Ruf (Posten: {posten.zustand})");

        // Der Spieler geht weg: Er steht auf und läuft davon
        g = new Gefecht(NeueStrasse(), werte, waffen, 1, 4) { still = true, gott = true };
        g.Spieler(new(25.8f, 0, -60));
        h = g.Stelle(Typ("soldat"), new(25.8f, 0, -38), 180, "x", false, true, false);
        auf = Zwinge(g, h);
        g.Laufe(8);
        var ort = h.ort;
        bool blieb = !h.entkommt;
        g.Spieler(ort + new Vector3(0, 0, -34));
        float zeit = 0, nah = 99;
        for (; zeit < 60 && !h.entkommen; zeit += 1 / 60f) { g.Schritt(); nah = Mathf.Min(nah, Taktik.Flach(h.ort, g.F.spieler.ort)); }
        Pruefe(auf && blieb && h.entkommen && g.entkommen == 1 && nah > 25, $"Spieler 34 m weg: läuft {F(Taktik.Flach(ort, h.ort), 0)} m davon und ist nach {F(zeit, 0)} s außer Sicht");

        // Nie: Schwere, heile Schilde, Fliehende
        int falsch = 0;
        foreach (string id in new[] { "schwer", "schild", "soldat" })
        {
            g = new Gefecht(NeuLeer(), werte, waffen, 1, 6) { still = true, gott = true };
            g.Spieler(new(0, 0, 0));
            h = g.Stelle(Typ(id), new(0, 0, 10), 180, "x", false, true, false);
            if (id == "soldat") h.flieht = new Vector3(0, 0, 40);
            if (Zwinge(g, h)) falsch++;
            if (id != "schild") continue;
            h.Treffer(400, Zone.Schild, true, out _);
            Pruefe(Zwinge(g, h), "Schildträger: gibt erst auf, wenn der Schild weg ist");
        }
        Pruefe(falsch == 0, "Schwere, Träger heiler Schilde und Fliehende geben nie auf");
    }
}
