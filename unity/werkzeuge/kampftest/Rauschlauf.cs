using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kampf;
using Newtonsoft.Json;
using Rausch;
using UnityEngine;

/// Zielketten m5, m6, s1–s3 und die Combo: die echten Missionsklassen mit echtem Einsatz auf den echten Straßen.
/// Gegner sind Puppen, der Spieler läuft nicht, er wird gestellt. Geprüft wird der Ablauf, nicht das Gefecht (das macht Los.cs m1)
static class Rauschlauf
{
    const float DT = .1f;

    class Puppe : Polizist
    {
        public bool lebt = true;
        public Aufstellung auf;
        public Vector3? ziel;
        public override bool Lebt => lebt;
        public override float Treffe(in Treffer t) { lebt = false; return 100; }
        public override void Alarm(Vector3 o) { }
        public override void Flieh(Vector3? o) => ziel = o;
    }
    class Mann : ISpieler
    {
        public Transform k = new GameObject("Spieler").transform;
        public float leben = 100, munition;
        public Transform Koerper => k;
        public Vector3 Auge => k.position + Vector3.up * 1.62f;
        public Vector3 Tempo => default;
        public bool Geduckt => false;
        public float Leben => leben;
        public float MaxLeben => 150;
        public Seite Seite => Seite.Spieler;
        public bool Lebt => leben > 0;
        public void Heile(float m) => leben = Math.Min(150, leben + m);
        public void Munition(float a) => munition += a;
        public void Wackle(float s) { }
        public float Treffe(in Treffer t) { leben -= t.schaden; return t.schaden; }
    }

    static Action<bool, string> P;
    static string daten;
    static readonly Dictionary<string, MissionsWerte> werte = new();

    class Lauf
    {
        public readonly Mann mann = new();
        public readonly List<Puppe> alle = new();
        public readonly List<string> texte = new();
        public readonly MissionsWerte w;
        public readonly Karte karte;
        public Einsatz M;
        public Ergebnis ende;
        public int hoechstens;
        /// Neu aufgetauchte Gegner, die näher als 10 m am Spieler stehen
        public int zuNah;
        public bool totschlaeger;
        public IEnumerable<Puppe> Leben => alle.Where(a => a.lebt);

        public Lauf(string id, Mission m, Merkpunkt weiter = null, int stufe = 1, float trupp = 5)
        {
            Szene.Leere();
            Kampf.Lage.Leeren();
            Kampf.Lage.stufe = stufe;
            Szene.str = Strasse(id);
            w = werte[id];
            karte = new Karte(File.ReadAllText($"{daten}/haeuserkampf/strasse-{id}.json"));
            mann.k.position = weiter != null ? new Vector3(weiter.x, weiter.y, weiter.z) : karte.start;
            Kampf.Lage.spieler = mann;
            Gegner.Stelle = a =>
            {
                var g = new GameObject().AddComponent<Puppe>();
                g.typ = a.typ;
                g.auf = a;
                g.transform.position = a.ort;
                alle.Add(g);
                Kampf.Lage.gegner.Add(g);
                if (Plaetze.Flach(a.ort, mann.k.position) < 10) zuNah++;
                hoechstens = Math.Max(hoechstens, Leben.Count());
                return g;
            };
            M = new GameObject().AddComponent<Einsatz>();
            M.truppgroesse = trupp;
            M.FunkSpruch += (_, t) => texte.Add(t);
            M.Hinweis += (t, _) => texte.Add(t);
            M.Vorbei += e => ende = e;
            M.Beginne(w, m, karte, weiter);
            Warte(DT);
        }
        /// totschlaeger: Jede Sekunde fallen alle, die gerade stehen
        public void Warte(float sek)
        {
            for (float t = 0; t < sek && ende == null; t += DT)
            {
                if (totschlaeger && (uhr += DT) >= 1) { uhr = 0; foreach (var g in Leben.ToArray()) g.lebt = false; }
                M.Schritt(DT);
            }
        }
        float uhr;
        public void Geh(string ort) { mann.k.position = M.OrtVon(ort) ?? throw new Exception(w.id + ": Ort fehlt: " + ort); Warte(DT * 2); }
        public void Toete(string tag) { foreach (var g in M.Trupp(tag).OfType<Puppe>()) g.lebt = false; Warte(DT * 2); }
        public string Ziel => M.Kette.Aktuell?.werte.id ?? "-";
        public Zielkette.Stand Stand(string id) => M.Kette.ziele.First(z => z.werte.id == id).stand;
        public bool Sagt(string teil) => texte.Any(t => t.Contains(teil));
    }
    static readonly Dictionary<string, Strasse> strassen = new();
    static Strasse Strasse(string id) => strassen.TryGetValue(id, out var s) ? s : strassen[id] = new Strasse($"{daten}/haeuserkampf/strasse-{id}.json");

    public static void Alles(string ordner, Action<bool, string> pruefe)
    {
        P = pruefe;
        daten = ordner;
        foreach (string d in new[] { "haeuserkampf", "strassenrausch" })
            foreach (var m in JsonConvert.DeserializeObject<MissionsWerte[]>(File.ReadAllText($"{daten}/{d}/missionen.json"))) werte[m.id] = m;
        KampfDaten.GegnerW = JsonConvert.DeserializeObject<GegnerWerte>(File.ReadAllText(daten + "/haeuserkampf/gegner.json"));
        Console.WriteLine("\nCOMBO");
        ComboRechnung();
        Console.WriteLine("\nZIELKETTEN");
        Mission5Lauf();
        Mission6Lauf();
        S1();
        S2();
        S3();
        Console.WriteLine("\nDURCHGESPIELT (echte Köpfe als Gegner, Bot als Spieler)");
        Durchspielen();
        Szene.Leere();
    }

    /// Einsatzlauf schickt den Bot über das echte Wegenetz: Jeder Einsatz muss auf jeder Schwierigkeit zu schaffen sein
    static void Durchspielen()
    {
        var w = KampfDaten.GegnerW;
        for (int stufe = 0; stufe < 3; stufe++)
            foreach (string id in new[] { "m5", "m6", "s1", "s2", "s3" })
            {
                var e = new Einsatzlauf(daten + "/haeuserkampf", id, w, stufe, 21 + stufe, null, id[0] == 's' ? 7 : 5);
                e.Laufe(480);
                bool gut = e.ergebnis is { geschafft: true };
                string zeiten = string.Join(", ", e.zeiten.Select(z => $"{z.Key} {z.Value:0} s"));
                string wie = gut ? "geschafft" : e.ergebnis?.text ?? "hängt bei " + e.M.Kette.Aktuell?.werte.id + ", Bot " + e.SpielerOrt;
                P(gut, $"{id} {w.stufen[stufe].id}: {wie} · {zeiten} · {e.gestellt} Gegner, höchstens {e.meiste} zugleich, {e.ergeben} geben auf");
                P(e.inWand == 0, $"{id} {w.stufen[stufe].id}: niemand steckt in einer Wand ({e.inWand} Schritte)");
            }
    }

    static void ComboRechnung()
    {
        var c = new Combo();
        int vorbei = 0, geheilt = 0;
        c.Vorbei += s => vorbei = s;
        c.Getroffen += s => geheilt += s.heilt ? 1 : 0;
        for (int i = 0; i < 5; i++) { c.Abschuss(); c.Tick(5.9f); }
        P(c.Stufe == 5 && c.Punkte == 80 * 15 && geheilt == 1, $"fünf Abschüsse im Abstand von 5,9 s: ×{c.Stufe}, {c.Punkte} Punkte, {geheilt}× geheilt");
        c.Tick(.2f);
        P(c.Stufe == 0 && vorbei == 5 && c.Beste == 5, $"nach 6,1 s ist sie gerissen (Ende bei ×{vorbei})");
        P(c.Abschuss().stufe == 1 && c.Kette == 80, "danach geht es bei ×1 los, Punkte der Kette frisch");
        for (int i = 0; i < 20; i++) c.Abschuss();
        P(c.Stufe == 12, $"mehr als ×12 gibt es nicht (×{c.Stufe})");
        // Gegenprobe: dieselbe Folge wie rausch() im Browser
        var z = new System.Random(3);
        var d = new Combo();
        d.Tick(1);
        float zeit = 0, letzte = -10;
        int soll = 0, falsch = 0;
        for (int i = 0; i < 500; i++)
        {
            float pause = (float)z.NextDouble() * 9;
            for (float t = 0; t < pause; t += 1 / 60f) { d.Tick(1 / 60f); zeit += 1 / 60f; }
            if (Math.Abs(zeit - letzte - 6) < .05f) continue;
            soll = zeit - letzte <= 6 ? Math.Min(12, soll + 1) : 1;
            letzte = zeit;
            if (d.Abschuss().stufe != soll) falsch++;
        }
        P(falsch == 0, $"500 zufällige Abschüsse wie im Browser gezählt ({falsch} falsch)");
        foreach (int s in new[] { 1, 6, 12 })
        {
            var k = Rauschklang.Stufe(s, 48000);
            P(k.All(x => Math.Abs(x) <= .81f) && k.Any(x => Math.Abs(x) > .5f), $"Ton zu ×{s}: {k.Length / 48000f:0.00} s, nicht übersteuert");
        }
    }

    static void Mission5Lauf()
    {
        var l = new Lauf("m5", new Mission5());
        var chefs = l.alle.Where(a => a.auf.tag?.StartsWith("offizier") == true).ToList();
        P(chefs.Count == 3 && chefs.All(c => c.typ == "schwer"), $"m5: drei Kommandanten, {l.alle.Count} Gegner im Viertel");
        P(l.karte.gegner.Count(g => g.typ == "schwer" && g.ort.y > 2) == 3 && l.alle.Any(a => a.auf.tag == "streife"), "m5: alle drei im Obergeschoss, Streife auf dem Weg");
        P(l.hoechstens <= 12, $"m5: nie mehr als 12 Gegner ({l.hoechstens})");
        l.Toete("offizier2");
        P(l.Stand("offizier2") == Zielkette.Stand.Geschafft && l.M.Merkpunkt != null && !l.Sagt("flieht"), "m5: Reihenfolge frei, Zwischenstand nach dem ersten");
        var punkt = l.M.Merkpunkt;
        l.Toete("offizier1");
        l.Warte(1);
        var flieht = chefs.First(c => c.lebt);
        P(flieht.ziel is { } wo && Plaetze.Flach(wo, flieht.auf.ort) > 45 && l.Sagt("flieht"), $"m5: der letzte flieht {(flieht.ziel is { } w ? Plaetze.Flach(w, flieht.auf.ort) : 0):0} m weit");
        l.mann.k.position = new Vector3(0, 0, 0);
        l.Toete("offizier3");
        P(l.Ziel == "zurueck" && l.M.Lebend("verfolger") > 0, $"m5: Rückweg mit {l.M.Lebend("verfolger")} Verfolgern");
        l.Geh("start");
        P(l.ende is { geschafft: true }, "m5: geschafft");
        // Ab Zwischenstand: Nur wer noch lebt, steht wieder da
        l = new Lauf("m5", new Mission5(), punkt);
        P(l.M.Lebend("offizier1") == 1 && l.M.Lebend("offizier2") == 0 && l.M.Lebend("offizier3") == 1 && l.M.Lebend("streife") == 0, "m5: ab Zwischenstand stehen nur die zwei übrigen");
    }

    static void Mission6Lauf()
    {
        var l = new Lauf("m6", new Mission6());
        P(l.M.Lebend("sperre1") >= 4, $"m6: Sperrtrupp an der Kreuzung ({l.M.Lebend("sperre1")})");
        l.Warte(21);
        P(l.M.Lebend("jagd") > 0 && l.Sagt("Verfolger hinter dir"), $"m6: nach 20 s kommen Verfolger ({l.M.Lebend("jagd")})");
        l.Geh("ecke");
        P(l.Ziel == "funk" && l.M.Merkpunkt != null, "m6: Kreuzung erreicht, Zwischenstand");
        l.mann.k.position = l.M.OrtVon("funk").Value;
        l.M.benutzt = true;
        l.Warte(1);
        P(l.Ziel == "funk", "m6: eine Sekunde Funken reicht nicht");
        l.Warte(1.3f);
        l.M.benutzt = false;
        P(l.Ziel == "abholung" && l.Sagt("Generator"), "m6: Tilo gerufen, weiter zum Sendewagen");
        P(l.hoechstens <= 12, $"m6: nie mehr als 12 Gegner ({l.hoechstens})");
        var punkt = l.M.Merkpunkt;
        l.Geh("abholung");
        P(l.Ziel == "stellung", "m6: am Wagen beginnt das Halten");
        l.totschlaeger = true;
        l.Warte(44);
        int finale = l.M.Trupp("finale").Count;
        P(l.ende == null && finale >= 10 && l.Sagt("Die Straße gehört uns"), $"m6: drei Trupps im Finale ({finale} Gegner), danach Ruhe");
        P(l.M.Trupp("finale").Any(g => g.typ == "schwer") && l.M.Trupp("finale").Any(g => g.typ == "schild"), "m6: mit Schildträger und Schwerem");
        l.Warte(2);
        P(l.ende is { geschafft: true }, "m6: nach 45 s auf Sendung");
        l = new Lauf("m6", new Mission6(), punkt);
        P(l.Ziel == "abholung" && l.M.Lebend("sperre1") == 0 && l.M.Lebend("sperre2") > 0, "m6: ab Zwischenstand auf dem Weg zum Wagen");
        l.Warte(72);
        P(l.ende is { geschafft: false, grund: "frist" }, "m6: nach 70 s läuft die Uhr ab");
        l = new Lauf("m6", new Mission6(), punkt);
        l.Geh("abholung");
        l.mann.k.position = new Vector3(0, 0, 0);
        l.Warte(9);
        P(l.ende is { geschafft: false, grund: "draussen" }, "m6: acht Sekunden weg vom Wagen, Stellung verloren");
    }

    static void S1()
    {
        var l = new Lauf("s1", new Einsatz1(), trupp: 7);
        P(l.M.Lebend("a1") == 7 && l.M.Lebend("a2") == 7 && l.M.Lebend("a3") == 0, $"s1: zwei Abschnitte stehen ({l.M.Lebend("a1")} + {l.M.Lebend("a2")})");
        P(l.alle.Where(a => a.auf.tag == "a1").All(a => a.typ != "schwer") && l.alle.Any(a => a.auf.tag == "a2" && a.typ == "schwer"), "s1: Schwere erst ab dem zweiten");
        l.Toete("a1");
        var punkt = l.M.Merkpunkt;
        P(l.Ziel == "a2" && l.M.Lebend("a3") == 7 && punkt != null, "s1: Abschnitt 2, der dritte steht schon, Zwischenstand");
        l.M.Erfuelle("combo");
        l.Toete("a2");
        l.Toete("a3");
        P(l.Ziel == "ende", "s1: alle drei geräumt");
        l.Geh("ende");
        P(l.ende is { geschafft: true } && l.M.Zaehler.neben == 1, "s1: durchgebrochen, Nebenziel Combo gezählt");
        l = new Lauf("s1", new Einsatz1(), punkt, trupp: 7);
        P(l.M.Lebend("a1") == 0 && l.M.Lebend("a2") == 7 && l.M.Lebend("a3") == 7, "s1: ab Zwischenstand stehen Abschnitt 2 und 3");
    }

    static void S2()
    {
        var l = new Lauf("s2", new Einsatz2(), trupp: 7);
        l.Geh("kreuzung");
        l.Warte(9);
        int eins = l.M.Trupp("welle").Count;
        l.Warte(30);
        int zwei = l.M.Trupp("welle").Count;
        l.Warte(30);
        int drei = l.M.Trupp("welle").Count;
        P(eins >= 4 && zwei > eins && drei > zwei && l.M.Trupp("welle").Count(g => g.typ == "schwer") == 1, $"s2: drei Wellen ({eins}, {zwei - eins}, {drei - zwei}), ein Schwerer");
        P(l.zuNah == 0, $"s2: niemand taucht direkt vor dem Spieler auf ({l.zuNah})");
        l.Warte(25);
        P(l.Ziel == "rest", "s2: 90 s gehalten, jetzt die letzten Angreifer");
        l.Toete("welle");
        P(l.ende is { geschafft: true }, "s2: geschafft");
        l = new Lauf("s2", new Einsatz2(), trupp: 7) { totschlaeger = true };
        l.Geh("kreuzung");
        l.Warte(92);
        P(l.ende is { geschafft: true }, "s2: sind alle Wellen schon weg, endet der Einsatz mit der Uhr");
    }

    static void S3()
    {
        var l = new Lauf("s3", new Einsatz3(), trupp: 7);
        l.Geh("kreuzung");
        int eins = l.M.Lebend("konter");
        P(l.Ziel == "konter" && eins >= 5, $"s3: an der Kreuzung kommt der Gegenangriff ({eins})");
        foreach (var g in l.M.Trupp("konter").OfType<Puppe>().Take(eins - 2)) g.lebt = false;
        l.Warte(.3f);
        P(l.M.Lebend("konter") >= 7 && l.M.Trupp("konter").Count(g => g.typ == "schwer") == 2, $"s3: bei zwei Übrigen kommt der zweite Trupp mit zwei Schweren ({l.M.Lebend("konter")})");
        l.Toete("konter");
        P(l.Ziel == "abholung" && l.M.Merkpunkt != null && l.M.Lebend("nachzug") > 0, "s3: Zwischenstand, Nachzügler auf dem Weg");
        l.Geh("abholung");
        P(l.ende is { geschafft: true }, "s3: Abholung erreicht");
        l = new Lauf("s3", new Einsatz3(), l.M.Merkpunkt, trupp: 7);
        l.Warte(46);
        P(l.ende is { geschafft: false, grund: "zeit" }, "s3: nach 45 s ist die Abholung weg");
        l = new Lauf("s3", new Einsatz3(), stufe: 0, trupp: 1);
        l.Geh("kreuzung");
        l.Warte(.3f);
        P(l.M.Lebend("konter") > 0 || l.Ziel != "konter", $"s3: auch mit kleinster Truppgröße bleibt nichts hängen ({l.M.Lebend("konter")} Gegner)");
    }
}
