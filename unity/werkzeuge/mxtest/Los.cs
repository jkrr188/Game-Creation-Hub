using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mx;
using UnityEngine;

/// Prüft die Karriere von Motocross: Wertung, Sterne, Freischaltung, Spielstand und alle Modi mit fahrenden Bots
static partial class Los
{
    static int fehler, pruefungen;
    static void Pruef(bool ok, string text)
    {
        Console.WriteLine((ok ? "ok      " : "FEHLER  ") + text);
        pruefungen++;
        if (!ok) fehler++;
    }

    /// Alle Prüfungen am Stück, in dieser Reihenfolge. sek = etwa so lange dauert es, danach verteilt „teil“. Jedes Stück muss für sich allein laufen
    static IEnumerable<(string name, float sek, Action tu)> Stuecke()
    {
        yield return ("Tabelle", .1f, Tabelle);
        yield return ("Freischaltung", .1f, Freischaltung);
        yield return ("Tuning", .1f, Werkstatt);
        yield return ("Texte", .1f, Texte);
        foreach (var info in Strecken.Alle) yield return ("Bahn " + info.id, 1, () => { var T = Bahn(info.id); Zeiten(T); BahnFrei(T); Fotos(T); });
        foreach (string id in Strecken.Alle.Select(i => i.id).Append("freeride").Distinct()) yield return ("Boden " + id, 8, () => BodenDicht(new Strecke(id)));
        yield return ("Bahn freeride", 7.5f, () => { var T = new Strecke("freeride"); BahnFrei(T); Fotos(T); });
        yield return ("Park-Events", 9, () => Parktest.Alles(Pruef));
        yield return ("Belohnung", 9, () => Belohnung.Alles(Pruef));
        yield return ("Rennmodus", 1, () => Rennmodus(Bahn("heide")));
        yield return ("Ko", .4f, () => Ko(Bahn("heide")));
        yield return ("Sturm", .4f, () => Sturm(Bahn("heide")));
        yield return ("Geistfahrt", .4f, () => GeistFahrt(Bahn("heide")));
        foreach (var l in Spass.Laeufe) yield return ("Spass " + l.id, 1.3f, () => Spass.Pruefe(Pruef, l));
        foreach (var a in Ablaeufe.Liste) yield return (a.name, a.sek, () => Ablaeufe.Einer(Pruef, a.name, a.tu));
    }
    static readonly Dictionary<string, Strecke> bahnen = new();
    static Strecke Bahn(string id) => bahnen.TryGetValue(id, out var T) ? T : bahnen[id] = new Strecke(id);

    /// Das längste Stück zuerst, jedes in den bisher kürzesten Teil: So liegt jedes in genau einem Teil. nr von 1 bis von
    static List<(string name, float sek, Action tu)> Teil(List<(string name, float sek, Action tu)> alle, int nr, int von)
    {
        var last = new float[von];
        var wo = new int[alle.Count];
        foreach (int i in Enumerable.Range(0, alle.Count).OrderByDescending(i => alle[i].sek).ThenBy(i => i)) { wo[i] = Array.IndexOf(last, last.Min()); last[wo[i]] += alle[i].sek; }
        return alle.Where((_, i) => wo[i] == nr - 1).ToList();
    }

    /// Ohne Angabe alles · „liste“ = Namen der Stücke · „teil 2/4“ · Name eines Stücks, z. B. „Schalter“ · „spass …“ misst nur · „bilder <ordner> [1280x720 | werkstatt]“ = alle Seiten für malen.py
    static int Main(string[] a)
    {
        if (a.Length > 1 && a[0] == "bilder") { Ablaeufe.Zeichnungen(a[1], a.Length > 2 ? a[2] : ""); return 0; }
        if (a.Length > 0 && a[0] == "spass") { Spass.Messen(a); return 0; }
        var alle = Stuecke().ToList();
        if (a.Length > 0 && a[0] == "liste") { foreach (var s in alle) Console.WriteLine(s.name); return 0; }
        if (a.Length > 0 && a[0] == "teil")
        {
            var t = a.Length > 1 ? a[1].Split('/') : new string[0];
            if (t.Length != 2 || !int.TryParse(t[0], out int nr) || !int.TryParse(t[1], out int von) || nr < 1 || nr > von) { Console.WriteLine("FEHLER  So geht es: teil 1/4"); return 1; }
            alle = Teil(alle, nr, von);
        }
        else if (a.Length > 0)
        {
            alle = alle.Where(s => s.name == a[0]).ToList();
            if (alle.Count == 0) { Console.WriteLine($"FEHLER  Kein Stück heißt „{a[0]}“, alle Namen: -- liste"); return 1; }
        }
        foreach (var (name, _, tu) in alle)
        {
            Strecken.Aktiv = "heide";
            var uhr = System.Diagnostics.Stopwatch.StartNew();
            try { tu(); }
            catch (Exception e) { Pruef(false, $"{name}: {e}"); }
            Console.WriteLine($"        [{name}: {uhr.Elapsed.TotalSeconds:0.0} s]");
        }
        Console.WriteLine($"{pruefungen} Prüfungen in {alle.Count} Stücken");
        Console.WriteLine(fehler == 0 ? "ALLES GRÜN" : $"{fehler} FEHLER");
        return fehler == 0 ? 0 : 1;
    }

    // ---------- Kulisse ----------
    /// Kein Bagger, keine Halde, kein Zelt und kein Baum darf in die Fahrbahn ragen
    static void BahnFrei(Strecke T)
    {
        const float KULISSE = 3, SONST = .3f; // so viele Meter müssen zwischen Ding und Fahrbahnrand bleiben
        Strecken.Aktiv = T.id;
        var plan = new Bewuchs(T);
        var eng = plan.stuecke.Select(s => (was: $"{s.was} {s.nr}", frei: Kulissenplan.NebenDerBahn(T, s), s.ort.x, s.ort.z)).Where(s => s.frei < KULISSE)
            .Concat(plan.Hindernisse().Select(h => (was: "Hindernis", frei: Kulissenplan.Freiraum(T, h.x, h.z, h.w), h.x, h.z)).Where(h => h.frei < SONST)).ToList();
        string wo = string.Join(", ", eng.Take(5).Select(e => $"{e.was} {e.frei:0.0} m bei {e.x:0}/{e.z:0}, Meter {T.pts[Mathf.Max(0, T.nah[T.Zelle(e.x, e.z)])].s:0}"));
        Pruef(eng.Count == 0, $"{T.id}: Fahrbahn frei von Kulisse und Bäumen ({plan.stuecke.Count} Stücke){(eng.Count > 0 ? ": " + wo : "")}");
        if (T.id == "grube") Pruef(plan.stuecke.Any(s => s.was == Kulissenplan.Ding.Brecher), "grube: Die Brecheranlage findet einen Platz");
        if (T.vorlage.kern is Grubenkern g)
        {
            float senke = g.mulden.Min(m => Kulissenplan.Freiraum(T, m.x, m.y, m.w));
            Pruef(g.mulden.Length >= 5 && senke > 8, $"grube: {g.mulden.Length} Schlammsenken, die nächste {senke:0.0} m neben der Bahn");
        }
    }

    /// Keine Kamera der Prüfbilder steckt im Baum, und wer etwas aus der Ferne zeigt (Überblick, Hütte, Brecher), sieht es auch
    static void Fotos(Strecke T)
    {
        Strecken.Aktiv = T.id;
        var plan = Bewuchs.Von(T);
        var schlecht = new List<string>();
        int zahl = 0;
        void P(string titel, Vector3 von, Vector3 auf, float winkel)
        {
            zahl++;
            if (Sichtfeld.Steckt(T, plan.alle, von)) { schlecht.Add($"{titel} steckt im Bewuchs bei {von.x:0}/{von.z:0}"); return; }
            float zu = Sichtfeld.Verdeckt(T, plan.alle, von, auf);
            if (titel is "Gipfel" or "Quarterpipe-Mulde") return; // sie schauen über eine Kuppe, das Ziel selbst liegt dahinter
            if (zu > Sichtfeld.ERLAUBT) schlecht.Add($"{titel} zu {zu * 100:0} % verdeckt");
        }
        if (T.frei) MotocrossFotos.Park(T, P, _ => { }); else MotocrossFotos.Rennen(T, plan, P);
        Pruef(schlecht.Count == 0 && zahl > 7, $"{T.id}: {zahl} Fotopunkte mit freier Sicht{(schlecht.Count > 0 ? ": " + string.Join(", ", schlecht) : "")}");
    }

    // ---------- Reine Regeln ----------
    static void Tabelle()
    {
        var r = Kampagne.Finde("gipfel");
        float soll = Kampagne.Sollzeit(r, 1);
        var sieg = Wertung.Rechne(r, 1, new Ergebnis { geschafft = true, platz = 1, gesamt = 5, zeit = soll * .95f, perfekt = 22, flow = .8f });
        var mitte = Wertung.Rechne(r, 1, new Ergebnis { geschafft = true, platz = 3, gesamt = 5, zeit = soll * 1.02f, perfekt = 10 });
        var hinten = Wertung.Rechne(r, 1, new Ergebnis { geschafft = true, platz = 5, gesamt = 5, zeit = soll * 1.3f, perfekt = 2 });
        Pruef(sieg.sterne == 3 && mitte.sterne == 2 && hinten.sterne == 1, $"Rennen: Sieg {sieg.punkte} P 3 Sterne, Platz 3 {mitte.punkte} P 2 Sterne, Letzter {hinten.punkte} P 1 Stern (sind {sieg.sterne}/{mitte.sterne}/{hinten.sterne})");
        var fuenfter = Wertung.Rechne(r, 1, new Ergebnis { geschafft = true, platz = 5, gesamt = 5, zeit = soll * .98f, perfekt = 36 });
        Pruef(fuenfter.sterne == 1, $"Letzter mit perfekten Landungen bekommt nur einen Stern ({fuenfter.punkte} P)");
        var ab = Wertung.Rechne(r, 1, new Ergebnis { geschafft = false, grund = "Abgebrochen", zeit = 20 });
        Pruef(ab.sterne == 0 && ab.punkte == 0, "Abgebrochenes Rennen gibt nichts");
        var profi = Wertung.Rechne(r, 2, new Ergebnis { geschafft = true, platz = 3, gesamt = 5, zeit = soll * 1.02f, perfekt = 10 });
        Pruef(profi.punkte > mitte.punkte && profi.zeilen.Sum(z => z.punkte) == profi.punkte, $"Profi: Faktor in der Tabelle, Summe stimmt ({profi.punkte})");
        var geist = Kampagne.Finde("geist");
        var erste = Wertung.Rechne(geist, 1, new Ergebnis { geschafft = true, zeit = 78, perfekt = 5 });
        var besser = Wertung.Rechne(geist, 1, new Ergebnis { geschafft = true, zeit = 78, perfekt = 5, geist = -.4f });
        Pruef(besser.punkte == erste.punkte + 300 && erste.zeilen.Any(z => z.wert == "erste Fahrt"), "Geist geschlagen: +300 Punkte");
        Pruef(Wertung.Uhr(83.456f, 2) == "1:23,45" && Wertung.Uhr(59.99f) == "0:59,9" && Wertung.Uhr(240, 0) == "4:00" && Wertung.Tausender(12345) == "12.345" && Wertung.Abstand(-.34f) == "–0,3", "Uhr und Zahlen");
        foreach (var l in Kampagne.Alle) Pruef(Strecken.Alle.Any(s => s.id == l.strecke), $"{l.id}: Strecke {l.strecke} gibt es");
    }

    static void Freischaltung()
    {
        var s = new Spielstand();
        string Offen() => string.Join(",", Kampagne.Alle.Where(s.Offen).Select(l => l.id));
        Pruef(Offen() == "gipfel,grube,lawine,ko", "Am Anfang offen: " + Offen());
        void Schaffe(string id, float zeit)
        {
            var l = Kampagne.Finde(id);
            var e = new Ergebnis { geschafft = true, zeit = zeit, platz = 2, gesamt = 5, perfekt = 9 };
            s.Melde(l, 1, e, Wertung.Rechne(l, 1, e));
        }
        Schaffe("ko", 300);
        Pruef(Offen().EndsWith("ko,wald"), "Nach K.O. ist der Waldkessel offen: " + Offen());
        Schaffe("wald", 250);
        Pruef(Offen().EndsWith("wald,geist"), "Nach dem Waldkessel ist die Geisterjagd offen");
        int vorher = s.Von(Kampagne.Finde("wald")).punkte;
        Schaffe("wald", 400);
        Pruef(s.Von(Kampagne.Finde("wald")).zeit == 250 && s.Von(Kampagne.Finde("wald")).punkte == vorher, "Schlechtere Fahrt verdirbt nichts");
        var (neu, rekord) = s.Melde(Kampagne.Finde("gipfel"), 1, new Ergebnis { geschafft = false }, new Wertung());
        Pruef(!neu && !rekord && !s.Geschafft(Kampagne.Finde("gipfel")), "Nicht geschafft zählt nicht");
        Pruef(s.Naechstes(Kampagne.Finde("ko"), l => l.strecke == "heide") == null && s.Naechstes(Kampagne.Finde("ko"), _ => true).id == "wald", "Nächstes Event überspringt Strecken, die im Programm fehlen");

        s.stufe = 2;
        var t = Spielstand.Lies(s.AlsText());
        Pruef(t.AlsText() == s.AlsText() && t.Punkte == s.Punkte && t.stufe == 2, "Spielstand überlebt Speichern und Laden: " + s.AlsText());

        // Werkstatt: je Bike ein Aufbau, das Outfit und womit eine Bestzeit gefahren wurde
        string vorDerWerkstatt = s.AlsText();
        Pruef(!vorDerWerkstatt.Contains("aufbau:") && s.AufbauVon(Bikes.Finde("furie")).Serie, "Ohne Umbau steht nichts vom Aufbau im Spielstand, jedes Bike ist Serie");
        s.AufbauVon(Bikes.Finde("furie")).Nimm(Tuning.FindePaket("tempo"));
        s.AufbauVon(Bikes.Standard).Setze(Tuning.Finde(Steck.Reifen, "sand"));
        s.AufbauVon(Bikes.Finde("volt")).Setze(Tuning.Finde(Steck.Auspuff, "titan"));
        s.outfit = "wueste";
        s.MerkeBest("heide", s.AufbauVon(Bikes.Finde("furie")));
        s.AufbauVon(Bikes.Finde("furie")).Setze(Tuning.Finde(Steck.Lenker, "hoch"));
        t = Spielstand.Lies(s.AlsText());
        Pruef(t.AlsText() == s.AlsText() && t.outfit == "wueste" && t.AufbauVon(Bikes.Finde("furie")).Hol(Steck.Lenker).id == "hoch" && t.AufbauVon(Bikes.Standard).Hol(Steck.Reifen).id == "sand" && t.Punkte == s.Punkte, "Aufbau je Bike und Outfit überleben Speichern und Laden");
        Pruef(t.BestMit("heide")?.Paket()?.id == "tempo" && t.BestMit("wald") == null, "Zur Bestzeit gehört der Aufbau von damals, nicht der von jetzt");
        Pruef(t.AufbauVon(Bikes.Finde("volt")).Serie && Tuning.Fuer(Steck.Auspuff, Bikes.Finde("volt")).Length == 1, "Volt E nimmt keinen Auspuff");
        Pruef(Spielstand.Lies(vorDerWerkstatt).AufbauVon(Bikes.Finde("furie")).Serie && Spielstand.Lies(vorDerWerkstatt).Punkte == s.Punkte, "Alter Spielstand ohne Werkstatt lädt weiter, alles Serie");
        // So liest eine ältere Fassung: Sie kennt nur Felder mit vier und fünf Teilen
        Pruef(s.AlsText().Split(';').Skip(2).Where(f => f.StartsWith("aufbau") || f.StartsWith("mit:") || f.StartsWith("outfit")).All(f => f.Split(':').Length < 4), "Ältere Fassungen überlesen die neuen Felder");
        foreach (string kaputt in new[] { "aufbau:", "aufbau:quatsch,serie", "aufbau:furie", "aufbau:furie,gibtsnicht,,,,,,,,,,", "mit:heide:", "outfit:a,b", "mit::furie,serie" })
        {
            var k = Spielstand.Lies(vorDerWerkstatt + ";" + kaputt);
            Pruef(k.Punkte == s.Punkte && k.AufbauVon(Bikes.Finde("furie")).Serie && k.outfit == "", $"Kaputtes Werkstatt-Feld „{kaputt}“ stört nicht");
        }
    }

    static void Werkstatt()
    {
        foreach (var p in Enum.GetValues(typeof(Steck)).Cast<Steck>()) Pruef(Tuning.Fuer(p, Bikes.Standard) is { Length: >= 2 } f && f[0].Serie && f.Select(x => x.id).Distinct().Count() == f.Length, $"{Tuning.STECK[(int)p]}: Serie vorn, {Tuning.Fuer(p, Bikes.Standard).Length} Teile");
        foreach (var x in Tuning.Alle.Where(x => !x.Serie)) if (x.plus == "" || x.minus == "" || x.text == "") Pruef(false, $"{x.steck} {x.id}: Vorteil oder Preis fehlt");
        Pruef(string.Join(",", Tuning.Pakete.Select(p => p.id)) == "serie,tempo,wendig,enduro,strecke,freeride" && Tuning.Pakete.All(p => p.teile.Select((id, i) => Tuning.Finde((Steck)i, id).id == id).All(x => x)), "Pakete: jedes Teil gibt es");
        // Serie muss Zahl für Zahl das alte Bike sein
        foreach (var bike in Bikes.Alle)
        {
            MotorradWerte von = new(), alt = new(), neu = new(); bike.Fuelle(von, alt); new Aufbau(bike.id).Fuelle(von, neu);
            string Zahlen(MotorradWerte w) => string.Join("|", typeof(MotorradWerte).GetFields().Where(f => !f.IsStatic).Select(f => f.GetValue(w) is float[] a ? string.Join(",", a) : $"{f.GetValue(w)}"));
            bool gleich = Zahlen(alt) == Zahlen(neu); var um = new Aufbau(bike.id); um.Nimm(Tuning.FindePaket("tempo")); um.Fuelle(von, neu); um.Nimm(null); um.Fuelle(von, neu);
            Pruef(gleich && Zahlen(alt) == Zahlen(neu) && um.Paket()?.id == "serie", $"{bike.name}: Aufbau Serie = Bike ab Werk, auch nach einem Umbau zurück");
            foreach (var p in Tuning.Pakete) { um.Nimm(p); if (um.Paket()?.id != p.id || um.Balken().Length != 5 || um.Balken().Any(v => !(v is >= 0 and <= 1))) Pruef(false, $"{bike.name} {p.id}: Paket oder Balken stimmt nicht"); }
        }
    }

    static void Texte()
    {
        foreach (string kaputt in new[] { null, "", "quatsch", "mx1", "mx1;x;y", "mx1;9;gipfel:99:-5:7:NaN", "mx0;1;gipfel:3:9:1:1" })
            Pruef(Spielstand.Lies(kaputt).Sterne == 0, $"Kaputter Spielstand „{kaputt}“ ergibt einen leeren");
        foreach (var l in Kampagne.Alle) Pruef(l.name.Length <= 20 && l.text.Length <= 130, $"{l.id}: Texte passen ins Menü");
    }

    // ---------- Gefahren ----------
    static void Zeiten(Strecke T)
    {
        var b = new Fahrwerk(T, new MotorradWerte());
        var bot = new Bot(b, true, 3);
        float zeit = 0;
        b.Runde += t => zeit = zeit > 0 ? zeit : t;
        for (int i = 0; i < 60 * 200 && zeit == 0; i++) b.Schritt(bot.Denk());
        float soll = Kampagne.Rundenzeit(T.id);
        Pruef(zeit > 0 && zeit < soll * 1.1f && zeit > soll * .85f, $"{T.id}: ungenauer Bot fährt {zeit:0.0} s, gute Runde ist mit {soll:0} s angesetzt ({T.L:0} m)");
    }

    /// Ein Event mit Bot auf dem Platz des Spielers, so abgearbeitet wie in Motocross.Rechne
    class Probe
    {
        public Fahrwerk b;
        public Feld feld;
        public Rennen r;
        public Bot bot;
        /// Fahrer ab dieser Rennzeit stehen lassen
        public Func<float, bool> steht = _ => false;
        public Action<Fahrwerk, float> extra;

        public Probe(Strecke T, Lauf l, int stufe, Geist geist = null, bool grob = false)
        {
            var w = new MotorradWerte();
            b = new Fahrwerk(T, w);
            bot = new Bot(b, grob, 5);
            if (l.gegner > 0) feld = new Feld(T, w, b, l.gegner, stufe, l.modus == Modus.Rennen ? l.runden : 0);
            r = new Rennen(l, stufe, b, feld, geist);
            b.Landung += r.flow.Landung;
        }
        public int Fahre(float sek)
        {
            int n = 0;
            for (; n < sek * 60 && r.phase != Phase.Ziel; n++)
            {
                if (r.phase == Phase.Start) { r.Ampel(); feld?.Warten(); continue; }
                b.Schritt(steht(r.zeit) ? new Steuer { gas = -1 } : bot.Denk());
                feld?.Schritt();
                extra?.Invoke(b, r.zeit);
                r.Schritt();
            }
            return n;
        }
    }

    static void Rennmodus(Strecke T)
    {
        for (int stufe = 0; stufe < 3; stufe++)
        {
            var p = new Probe(T, Kampagne.Finde("gipfel"), stufe);
            bool los = false;
            var plaetze = new HashSet<int>();
            p.r.Los += () => los = true;
            p.extra = (_, _) => plaetze.Add(p.r.platz);
            int n = p.Fahre(420);
            var e = p.r.ergebnis;
            var w = e == null ? null : Wertung.Rechne(p.r.lauf, stufe, e);
            Pruef(los && e is { geschafft: true } && e.gesamt == 5, $"Rennen {Kampagne.Stufen[stufe].name}: sauberer Bot Platz {e?.platz} von {e?.gesamt} in {e?.zeit:0.0} s, {e?.perfekt} perfekte Landungen, Flow {e?.flow:0.00}, {w?.punkte} P, {w?.sterne} Sterne, Plätze unterwegs {string.Join("/", plaetze.OrderBy(x => x))}");
            var liste = p.r.Rangliste();
            Pruef(liste.Count == 5 && liste.FindIndex(x => x.rivale == null) == e.platz - 1, "  Rangliste: " + string.Join(" · ", liste.Select(x => $"{x.name} {x.zeit}")));
        }
        var langsam = new Probe(T, Kampagne.Finde("gipfel"), 1) { steht = t => t > 10 && t < 55 }; // Der Ausgleich bremst ein Feld, das weit vorn liegt, um bis zu 11 %: Nach 30 s Stehen holt der saubere Bot noch einen ein
        float grösster = 0;
        langsam.extra = (_, t) => { if (t > 75 && langsam.r.Nachbar(true) is { } v) grösster = Mathf.Max(grösster, v.sek); };
        langsam.Fahre(420);
        Pruef(langsam.r.ergebnis is { geschafft: true, platz: 5 } && grösster > 5 && grösster < 60, $"45 s gestanden: Platz {langsam.r.ergebnis?.platz} von 5, Rückstand bis {grösster:0.0} s");
        langsam.b.Neustart();
        langsam.feld.Neustart();
        langsam.r.Neustart();
        Pruef(langsam.r.phase == Phase.Start && langsam.r.zeit == 0 && langsam.r.ergebnis == null && langsam.r.flow.perfekt == 0, "Noch einmal: alles auf Anfang");
    }

    static void Ko(Strecke T)
    {
        var ko = Kampagne.Finde("ko");
        var p = new Probe(T, ko, 0);
        var raus = new List<string>();
        p.r.Meldung += (s, _) => raus.Add(s);
        p.Fahre(600);
        var e = p.r.ergebnis;
        // Der saubere Bot ist nicht zwingend schneller als alle Gegner: Entscheidend ist, dass je Runde genau einer geht
        Pruef(e != null && (e.geschafft ? raus.Count == 3 : raus.Count == e.runde - 1), $"K.O.: {(e == null ? "kein Ende" : e.geschafft ? "gewonnen" : e.grund)} nach {e?.zeit:0.0} s, {string.Join(", ", raus)}");
        Pruef(p.r.Rangliste().Count == 5, "  Rangliste: " + string.Join(" · ", p.r.Rangliste().Select(x => $"{x.name} {x.zeit}")));
        var q = new Probe(T, ko, 1) { steht = t => t > 5 };
        q.Fahre(600);
        Pruef(q.r.ergebnis is { geschafft: false, runde: 1 } && Wertung.Rechne(ko, 1, q.r.ergebnis).sterne == 0, $"K.O.: Wer stehen bleibt, ist raus ({q.r.ergebnis?.grund})");
    }

    static void Sturm(Strecke T)
    {
        var l = Kampagne.Finde("lawine");
        for (int stufe = 0; stufe < 3; stufe++)
        {
            string o = "";
            bool gut = true;
            foreach (int stuerze in new[] { 0, 1, 2, 4 })
            {
                var p = new Probe(T, l, stufe, null, true);
                int noch = stuerze;
                float naechster = 9;
                p.extra = (b, t) => { if (noch > 0 && t > naechster && b.sturz <= 0) { noch--; naechster = t + 8; b.Stuerzen("schief"); } };
                p.Fahre(200);
                var e = p.r.ergebnis;
                bool da = e is { geschafft: true };
                o += $" · {stuerze} Stürze: {(da ? $"entkommen in {e.zeit:0} s, knappster Abstand {e.knapp:0} m, {Wertung.Rechne(l, stufe, e).sterne} Sterne" : $"eingeholt nach {e?.zeit:0} s")}";
                if (stuerze == 0 && !da || stuerze == 4 && stufe > 0 && da) gut = false;
            }
            Pruef(gut, $"Sturmfront {Kampagne.Stufen[stufe].name}{o}");
        }
        var steh = new Probe(T, l, 0) { steht = _ => true };
        steh.Fahre(60);
        Pruef(steh.r.ergebnis is { geschafft: false }, $"Sturmfront: Wer stehen bleibt, wird nach {steh.r.ergebnis?.zeit:0.0} s eingeholt");
    }

    static void GeistFahrt(Strecke T)
    {
        var l = Kampagne.Finde("geist");
        string datei = Path.Combine(Path.GetTempPath(), $"mxtest-geist-{System.Environment.ProcessId}", "g.bin");
        if (File.Exists(datei)) File.Delete(datei);
        var a = new Probe(T, l, 1, Geist.Lade(datei, T.L), true);
        a.Fahre(200);
        Pruef(a.r.ergebnis is { geschafft: true, geist: null } && a.r.GeistNeu, $"Geist: erste Fahrt {a.r.ergebnis?.zeit:0.00} s, {a.r.neuerGeist.Zahl} Lagen");
        a.r.neuerGeist.aufbau = "furie,drehzahl";
        a.r.neuerGeist.Speichere(datei, T.L);
        var g = Geist.Lade(datei, T.L);
        Pruef(g.aufbau == "furie,drehzahl", "Der Geist weiß noch, womit er gefahren ist");
        byte[] ganz = File.ReadAllBytes(datei); File.WriteAllBytes(datei, ganz.Take(ganz.Length - 1 - g.aufbau.Length).ToArray());
        Pruef(Geist.Lade(datei, T.L) is { Da: true, aufbau: "" } alt && alt.Zahl == g.Zahl, "Alte Geist-Datei ohne Aufbau lädt weiter");
        File.WriteAllBytes(datei, ganz);
        Pruef(g.Da && g.zeit == a.r.neuerGeist.zeit && g.Zahl == a.r.neuerGeist.Zahl, $"Geist gespeichert und geladen ({new FileInfo(datei).Length / 1024} KB)");
        Pruef(!Geist.Lade(datei, T.L + 5).Da, "Geist einer umgebauten Strecke wird verworfen");
        float weitest = 0, letzter = 0;
        var c = new Probe(T, l, 1, g);
        c.extra = (b, t) =>
        {
            if (g.Vorbei(t)) return;
            var (p, q, k) = g.Bei(t);
            float x = p[0] + (q[0] - p[0]) * k - b.x, z = p[2] + (q[2] - p[2]) * k - b.z;
            weitest = Mathf.Max(weitest, Mathf.Sqrt(x * x + z * z));
            letzter = g.Abstand(b.prog, t);
        };
        c.Fahre(200);
        var e = c.r.ergebnis;
        Pruef(e?.geist != null && Mathf.Abs(letzter - e.geist.Value) < .3f, $"Zweite Fahrt {e?.zeit:0.00} s: {e?.geist:0.00} s zum Geist, laufende Anzeige am Ende {letzter:0.00} s, größte Entfernung {weitest:0} m");
        Pruef(c.r.GeistNeu == e.geist < 0, "Nur die schnellere Fahrt wird der neue Geist");
        File.WriteAllBytes(datei, new byte[] { 1, 0, 0, 0, 27 });
        Pruef(!Geist.Lade(datei, T.L).Da, "Abgeschnittene Geist-Datei stört nicht");
        Directory.Delete(Path.GetDirectoryName(datei), true);
    }
}
