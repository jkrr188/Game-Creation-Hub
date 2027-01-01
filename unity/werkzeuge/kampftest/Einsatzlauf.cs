using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kampf;
using UnityEngine;
using Brett = Kampf.Lage;

/// Spielt eine Mission mit den echten Klassen (Einsatz, Zielkette, Mission2–4, Begleiter, Sprengsatz, Nachrücker) durch:
/// echte Köpfe als Gegner, ein Bot als Spieler. Prüft den Ablauf, nicht die Schwierigkeit
class Einsatzlauf : IAusfuehrung
{
    const float DT = 1 / 60f;
    class Bot : MonoBehaviour, ISpieler
    {
        public Vector3 tempo;
        public float leben = 100, erlitten;
        public bool gott = true;
        public int munition;
        public Transform Koerper => transform;
        public Vector3 Auge => transform.position + new Vector3(0, 1.62f, 0);
        public Vector3 Tempo => tempo;
        public bool Geduckt => false;
        public float Leben => leben;
        public float MaxLeben => 100;
        public Seite Seite => Seite.Spieler;
        public bool Lebt => leben > 0;
        public void Heile(float m) => leben = Mathf.Min(100, leben + m);
        public void Munition(float a) => munition++;
        public void Wackle(float s) { }
        public float Treffe(in Treffer t) { erlitten += t.schaden; leben = gott ? Mathf.Max(20, leben - t.schaden) : leben - t.schaden; return t.schaden; }
    }
    class Mann : Gegner
    {
        public Hirn hirn;
        public override bool Lebt => hirn.lebt;
        public override bool Kaempft => Lebt && !hirn.Ergeben;
        public override float Treffe(in Treffer t) { float n = hirn.Treffer(t.schaden, t.zone, true, out _); if (!Lebt) Brett.gegner.Remove(this); return n; }
        public override void Alarm(Vector3 o) => hirn.Alarmiere(o, -1);
        public void Update() => transform.position = hirn.ort;
    }
    class Puppe : Koerper
    {
        public float hocke;
        public bool tot;
        public override Transform Muendung => transform;
        public override Transform Kopf => transform;
        public override void Bewege(Vector3 t, Vector3? z, float h, float l) => hocke = h;
        public override void Schuss() { }
        public override void Lade(float s) { }
        public override void Wirf(float s) { }
        public override void Zuck(in Treffer t) { }
        public override void Setze(float a, float b, float c) { }
        public override void SchildWeg() { }
        public override void Stirb(in Treffer t) => tot = true;
    }

    public readonly Einsatz M;
    public readonly Strasse str;
    public readonly Fuehrung F;
    readonly Bot bot;
    readonly System.Random zufall;
    readonly Vector3[] weg = new Vector3[128];
    int wegN, wegI, schritt;
    float planT, feuerT;
    Vector3 planZiel;

    // Messwerte
    public Ergebnis ergebnis;
    public readonly List<string> funk = new(), hinweise = new(), meldungen = new();
    public readonly Dictionary<string, float> zeiten = new();
    public readonly List<Merkpunkt> gemerkt = new();
    public int meiste, gestellt, explosionen, inWand, ergeben, entkommen, figuren;
    public float maraWeit, maraHoch;
    /// steht = schaut nur zu; friedlich = schießt nicht; ohneGriff = drückt nie E
    public bool steht, friedlich, ohneGriff;
    public Func<bool> halt;
    public Begleiter Mara => Szene.alle.OfType<Begleiter>().FirstOrDefault();
    public Fahrzeug Wagen;
    public Vector3 SpielerOrt => bot.transform.position;
    public void Setze(Vector3 p) => bot.transform.position = p;
    public int Kisten => bot.munition;

    public Einsatzlauf(string daten, string id, GegnerWerte w, int stufe, int saat, Merkpunkt ab = null, float trupp = 5)
    {
        Szene.Leere();
        Debug.meldungen.Clear();
        str = Karten.TryGetValue(id, out var alt) ? alt : Karten[id] = new Strasse($"{daten}/strasse-{id}.json", true);
        foreach (var p in str.deckung) { p.besetzt = null; p.gesperrtBis = 0; }
        Szene.str = str;
        var kd = new GameObject("Daten").AddComponent<KampfDaten>();
        string rausch = Path.Combine(Path.GetDirectoryName(daten), "strassenrausch");
        TextAsset T(string n) => new() { text = File.ReadAllText($"{(id[0] == 's' && (n is "missionen" or "spieler") ? rausch : daten)}/{n}.json") };
        kd.waffen = T("waffen"); kd.aufsaetze = T("aufsaetze"); kd.gegner = T("gegner"); kd.spieler = T("spieler"); kd.missionen = T("missionen"); kd.strasse = T("strasse-" + id);
        Szene.Rufe(kd, 0);
        Brett.stufe = stufe;
        zufall = new System.Random(saat);
        F = new Fuehrung(str, this, (uint)saat) { basis = w.basis, stufe = w.stufen[stufe], granatenErlaubt = false, aufgebenErlaubt = id[0] == 'm' }; // Menschen gibt es nur im Häuserkampf
        F.deckung.Fuelle(str.deckung);
        Regie.eins = new Regie { Fuehrung = F };
        bot = new GameObject("Bot").AddComponent<Bot>();
        Brett.spieler = bot;
        foreach (var a in str.daten["autos"])
        {
            var f = new GameObject("Auto").AddComponent<Fahrzeug>();
            f.transform.position = new((float)a["ort"][0], 0, (float)a["ort"][2]);
            f.leben = (float)a["leben"];
            if (f.leben > 1e5f) Wagen = f;
        }
        Schuss.Explodiere = (o, r, s, von, waffe) => explosionen++;
        Gegner.Stelle = Stelle;
        Resources.vorlage = () => new GameObject("Figur").AddComponent<Puppe>().gameObject;
        var karte = new Karte(kd.strasse.text);
        M = new GameObject("Einsatz").AddComponent<Einsatz>();
        M.ringStoff = new Material();
        M.truppgroesse = trupp;
        M.FunkSpruch += (wer, t) => funk.Add(wer + ": " + t);
        M.Hinweis += (t, s) => hinweise.Add(t);
        M.Meldung += t => meldungen.Add(t);
        M.Vorbei += e => ergebnis = e;
        M.Gemerkt += m => gemerkt.Add(m);
        var mission = Newtonsoft.Json.JsonConvert.DeserializeObject<MissionsWerte[]>(kd.missionen.text).First(m => m.id == id);
        bot.transform.position = ab != null ? new(ab.x, ab.y, ab.z) : karte.start;
        Bild();
        M.Beginne(mission, id switch { "m2" => new Mission2(), "m3" => new Mission3(), "m4" => new Mission4(), "m5" => new Mission5(), "m6" => new Mission6(),
            "s1" => new Rausch.Einsatz1(), "s2" => new Rausch.Einsatz2(), "s3" => new Rausch.Einsatz3(), _ => null }, karte, ab);
    }
    static readonly Dictionary<string, Strasse> Karten = new();
    float Z() => (float)zufall.NextDouble();

    Gegner Stelle(Aufstellung a)
    {
        gestellt++;
        str.Boden(a.ort, 6, out var p);
        var g = new GameObject(a.typ).AddComponent<Mann>();
        g.typ = a.typ;
        g.tag2 = a.tag;
        g.hirn = F.Stelle(KampfDaten.Typen[a.typ], p, a.yaw, a);
        g.transform.position = p;
        Brett.gegner.Add(g);
        meiste = Math.Max(meiste, Brett.gegner.Count(q => q.Kaempft));
        figuren = Math.Max(figuren, Brett.gegner.Count(q => q.Lebt));
        return g;
    }
    void Bild() => F.spieler = new SpielerBild { ort = bot.transform.position, auge = bot.Auge, tempo = bot.tempo, lebt = bot.Lebt };

    public void Laufe(float sekunden, Func<bool> bis = null)
    {
        for (int i = 0; i < sekunden * 60 && ergebnis == null && !(bis?.Invoke() ?? false); i++) Schritt();
    }
    public void Schritt()
    {
        schritt++;
        M.benutzt = false;
        if (!steht) Denk();
        Bild();
        F.Schritt(DT);
        M.Schritt(DT);
        Szene.Bild(DT);
        for (int i = F.alle.Count - 1; i >= 0; i--) if (F.alle[i].entkommen) Raeume(F.alle[i]);
        foreach (var z in M.Kette.ziele) if (z.stand == Zielkette.Stand.Geschafft) zeiten.TryAdd(z.werte.id, M.Kette.Zeit);
        foreach (var h in F.alle) if (h.lebt && str.Drin(h.ort.x, h.ort.z, .1f, h.ort.y)) inWand++;
        var mara = Mara;
        if (!mara || !mara.folgt) return;
        maraWeit = Mathf.Max(maraWeit, Vector3.Distance(mara.transform.position, bot.transform.position));
        maraHoch = Mathf.Max(maraHoch, mara.transform.position.y);
        if (str.Drin(mara.kopf.ort.x, mara.kopf.ort.z, .1f, mara.kopf.ort.y)) inWand++;
    }

    /// Wie Regie: Wer außer Sicht angekommen ist, verschwindet aus der Szene
    void Raeume(Hirn h)
    {
        entkommen++;
        F.Entferne(h);
        var m = Brett.gegner.OfType<Mann>().First(g => g.hirn == h);
        Brett.gegner.Remove(m);
        UnityEngine.Object.Destroy(m.gameObject);
    }

    // ---------- Bot ----------
    void Denk()
    {
        bot.tempo = default;
        Mann feind = null;
        float nah = 45;
        if (!friedlich)
            foreach (var g in Brett.gegner)
            {
                var m = (Mann)g;
                float d = Vector3.Distance(m.hirn.ort, bot.transform.position);
                if (m.Kaempft && d < nah && str.Sicht(bot.Auge, m.hirn.ort + new Vector3(0, 1.2f, 0))) { nah = d; feind = m; }
            }
        if (feind)
        {
            if ((feuerT -= DT) > 0) return;
            feuerT = .15f;
            F.Hoere(bot.transform.position, 60, Seite.Spieler);
            Brett.Flug(bot.Auge, feind.hirn.ort + Vector3.up, Seite.Spieler);
            if (Z() < .3f) feind.Treffe(new Treffer { schaden = 26, zone = Zone.Rumpf, richtung = Vector3.forward, von = Seite.Spieler });
            return;
        }
        foreach (var z in M.Kette.ziele)
            if (!ohneGriff && z.stand == Zielkette.Stand.Aktiv && z.werte.typ == "benutzen" && M.Nah(z.werte)) { M.benutzt = true; return; }
        if (halt?.Invoke() ?? false) return;
        if (Wohin() is not { } ziel) return;
        var ort = bot.transform.position;
        if ((planT -= DT) <= 0 || wegI >= wegN || Vector3.Distance(planZiel, ziel) > 3)
        {
            planT = 1.5f;
            planZiel = ziel;
            wegI = 0;
            if (!str.Weg(ort, ziel, weg, out wegN)) { wegN = 0; return; }
        }
        while (wegI < wegN && Taktik.Flach(weg[wegI], ort) < .15f) wegI++;
        if (wegI >= wegN) return;
        var r = weg[wegI] - ort;
        r.y = 0;
        bot.tempo = r.normalized * 5.5f;
        str.Rand(ort, ort + bot.tempo * DT, out ort, out _);
        ort.y = str.Hoehe(ort);
        bot.transform.position = ort;
        if (schritt % 30 == 0) F.Hoere(ort, 9, Seite.Spieler);
    }
    Vector3? Wohin()
    {
        var z = M.Kette.Aktuell;
        if (z == null) return null;
        // Begleitschutz: nicht davonlaufen
        if (z.werte.typ == "begleiten" && Mara && Vector3.Distance(Mara.transform.position, bot.transform.position) > 9) return Mara.transform.position;
        // In der Stellung: in ruhigen Momenten Munition holen
        if (z.werte.typ == "halten" && M.Nah(z.werte)) return Szene.alle.OfType<Munitionskiste>().FirstOrDefault()?.transform.position;
        if (z.werte.typ == "ausschalten" && M.Trupp(z.werte.tag).Where(g => g.Kaempft).OrderBy(g => Vector3.Distance(g.transform.position, bot.transform.position)).FirstOrDefault() is { } n)
            return n.transform.position;
        return M.OrtVon(z.werte.ort);
    }

    // ---------- Was die Köpfe verlangen ----------
    void IAusfuehrung.Schiesse(Hirn h, Vector3 von, Vector3 ziel, bool scharf)
    {
        Brett.Flug(von, ziel, Seite.Gegner);
        if (scharf && str.Sicht(von, ziel)) bot.Treffe(new Treffer { schaden = F.basis.damage * F.stufe.schaden * h.art.schaden, von = Seite.Gegner });
    }
    void IAusfuehrung.HoltAus(Hirn h, float s) { }
    void IAusfuehrung.Wirf(Hirn h, Vector3 von, Vector3 t) { }
    void IAusfuehrung.Lade(Hirn h, float s) { }
    void IAusfuehrung.Rufe(Hirn h, string art, string text) { }
    void IAusfuehrung.Ergib(Hirn h) => ergeben++;

    // ---------- Die Prüfungen ----------
    public static void Alle(string daten, GegnerWerte w, Action<bool, string> pruefe, Func<double, int, string> F)
    {
        Console.WriteLine("\nEINSÄTZE m2–m4 (echte Missionsklassen, Bot als Spieler)");
        string Zeiten(Einsatzlauf e) => string.Join(", ", e.zeiten.Select(z => $"{z.Key} {F(z.Value, 0)} s"));
        for (int stufe = 0; stufe < 3; stufe++)
            foreach (string id in new[] { "m2", "m3", "m4" })
            {
                var e = new Einsatzlauf(daten, id, w, stufe, 11 + stufe);
                e.Laufe(id == "m2" ? 420 : 300);
                bool gut = e.ergebnis is { geschafft: true };
                pruefe(gut, $"{id} {w.stufen[stufe].id}: {(gut ? "geschafft" : e.ergebnis?.text ?? "hängt bei " + e.M.Kette.Aktuell?.werte.id + ", Bot " + e.SpielerOrt)} · {Zeiten(e)} · {e.gestellt} Gegner, höchstens {e.meiste} zugleich, {e.ergeben} geben auf");
                pruefe(e.meiste <= 13 && e.figuren <= 16, $"{id} {w.stufen[stufe].id}: nie mehr als 13 Gegner zugleich ({e.meiste}), mit Aufgebenden höchstens 16 Figuren ({e.figuren})");
                pruefe(e.inWand == 0, $"{id} {w.stufen[stufe].id}: niemand steckt in einer Wand ({e.inWand} Schritte)");
                var fehlt = Debug.meldungen.Where(m => m.Contains("fehlt") || m.StartsWith("FEHLER")).ToList();
                pruefe(fehlt.Count == 0, $"{id}: alle Orte da {string.Join(" | ", fehlt)}");
                if (id == "m2") pruefe(e.maraHoch > 3 && e.maraWeit < 16 && e.Mara.Lebt, $"m2: Mara kommt aus dem Obergeschoss mit (Start {F(e.maraHoch, 1)} m hoch, höchstens {F(e.maraWeit, 1)} m Abstand, {e.Mara.kopf.haenger} Hänger, Leben {F(e.Mara.leben, 0)})");
                if (id == "m4") pruefe(e.Kisten >= 1 && e.meldungen.Count(m => m.StartsWith("Welle")) == 4, $"m4: vier Wellen, {e.Kisten}× Munition aus der Kiste");
            }
        Sonderfaelle(daten, w, pruefe, F);
    }

    static void Sonderfaelle(string daten, GegnerWerte w, Action<bool, string> pruefe, Func<double, int, string> F)
    {
        // m2: Mara stirbt → gescheitert
        var e = new Einsatzlauf(daten, "m2", w, 1, 5);
        e.Laufe(1);
        e.Mara.Treffe(new Treffer { schaden = 30, von = Seite.Gegner });
        pruefe(e.Mara.Lebt && e.Mara.leben > 50, $"Mara: verirrte Gegnerkugeln zählen zu einem Drittel (Leben {F(e.Mara.leben, 0)})");
        e.Mara.Treffe(new Treffer { schaden = 200, von = Seite.Spieler });
        e.steht = true;
        e.Laufe(3);
        pruefe(e.ergebnis is { geschafft: false } && e.ergebnis.text == "Mara ist gefallen.", $"Mara fällt: Einsatz gescheitert („{e.ergebnis?.text}“)");

        // m2: Zwischenstand nach der Befreiung, von dort weiter
        e = new Einsatzlauf(daten, "m2", w, 1, 6);
        e.Laufe(420, () => e.M.Merkpunkt != null);
        var punkt = e.M.Merkpunkt;
        pruefe(punkt != null && punkt.y > 3, $"m2: Zwischenstand oben bei Mara (y {F(punkt?.y ?? 0, 1)})");
        pruefe(e.gemerkt.Count == 1 && e.gemerkt[0] == punkt && e.ergebnis == null, "m2: Zwischenstand meldet sich sofort zum Sichern, nicht erst beim Scheitern");
        if (punkt != null)
        {
            e = new Einsatzlauf(daten, "m2", w, 1, 7, punkt);
            pruefe(e.M.Fortgesetzt && e.M.Lebend("og") == 0 && e.M.Lebend("jaeger") >= 3 && e.Mara.folgt, $"m2 ab Zwischenstand: Haus leer, {e.M.Lebend("jaeger")} Jäger, Mara folgt");
            e.Laufe(240);
            pruefe(e.ergebnis is { geschafft: true }, "m2 ab Zwischenstand: geschafft");
        }

        // Ein Zwischenstand mit anderen Zielen (ältere Fassung der Mission) zählt nicht
        if (punkt != null)
        {
            var alt = new Merkpunkt { mission = "m2", stufe = 1, ziele = new Zielkette.Zwischenstand { id = "m2", ziele = punkt.ziele.ziele.Skip(1).ToList() }, zaehler = new(), x = punkt.x, y = punkt.y, z = punkt.z };
            e = new Einsatzlauf(daten, "m2", w, 1, 7, alt);
            pruefe(!e.M.Fortgesetzt && e.M.Merkpunkt == null && e.gestellt > 3, $"m2 mit unpassendem Zwischenstand: beginnt von vorn ({e.gestellt} Gegner)");
        }

        // Scheitern aus einem Termin heraus, während ältere Termine noch warten
        e = new Einsatzlauf(daten, "m2", w, 1, 5) { steht = true };
        e.M.Nach(60, () => { });
        e.M.Nach(.1f, () => e.M.Scheitere("abbruch"));
        string sturz = null;
        try { e.Laufe(1); } catch (Exception x) { sturz = x.GetType().Name; }
        pruefe(sturz == null && e.ergebnis is { geschafft: false }, $"Scheitern aus einem Termin, während andere warten {sturz}");

        // Mara unter Beschuss: Sie duckt sich und sucht Deckung, danach folgt sie wieder
        e = new Einsatzlauf(daten, "m2", w, 1, 8) { steht = true };
        foreach (var g in Brett.gegner.ToArray()) g.Treffe(new Treffer { schaden = 9999 });
        var mara = e.Mara;
        mara.kopf.ort = mara.kopf.vorher = new(-24.46f, 0, 22);
        mara.folgt = Brett.spieler.Koerper;
        e.Setze(new(-26, 0, 20));
        e.Laufe(1);
        float sek = 0;
        for (int i = 0; i < 300; i++)
        {
            if (i % 12 == 0) Brett.Flug(new(-24, 1.4f, 45), mara.transform.position + new Vector3(.8f, 1, 0), Seite.Gegner);
            e.Schritt();
            if (mara.kopf.lage == Begleitkopf.Verhalten.Deckung && mara.kopf.hocke > .8f) sek += DT;
        }
        pruefe(sek > 1.5f, $"Mara unter Beschuss: {F(sek, 1)} von 5 s geduckt in Deckung");
        e.Setze(new(-24.46f, 0, 2));
        e.Laufe(12);
        pruefe(Vector3.Distance(mara.transform.position, e.SpielerOrt) < 3.2f, $"danach folgt sie wieder ({F(Vector3.Distance(mara.transform.position, e.SpielerOrt), 1)} m)");

        // m3: Frist läuft ab → gescheitert, beide Ladungen gehen hoch
        e = new Einsatzlauf(daten, "m3", w, 0, 9) { steht = true };
        pruefe(e.Wagen && e.Wagen.leben > 1e5f, "m3: Zünder-Wagen hält Beschuss aus");
        e.Laufe(250);
        pruefe(e.ergebnis?.grund == "frist" && e.explosionen >= 2, $"m3: Uhr läuft ab → „{e.ergebnis?.text}“, {e.explosionen} Explosionen");

        // m3: Treffer unterbricht das Halten, danach entschärft er doch; der Wagen wird wieder verwundbar
        e = new Einsatzlauf(daten, "m3", w, 1, 10) { friedlich = true };
        foreach (var g in Brett.gegner.ToArray()) g.Treffe(new Treffer { schaden = 9999 });
        e.Laufe(120, () => e.M.Kette.ziele[0].t > 2);
        Brett.spieler.Treffe(new Treffer { schaden = 5, von = Seite.Gegner });
        e.Schritt();
        pruefe(e.M.Kette.ziele[0].t < .1f && e.hinweise.Contains("Unterbrochen!"), "m3: Treffer bricht das Entschärfen ab, Hinweis „Unterbrochen!“");
        e.Laufe(20, () => !Szene.alle.OfType<Sprengsatz>().First().Scharf);
        pruefe(e.meldungen.Contains("Zünder entschärft") && e.Wagen.leben <= 420 && Brett.gegner.Count >= 4, $"m3: Zünder 1 entschärft, Wagen wieder normal, {Brett.gegner.Count} Mann rücken an");

        // m4: Stellung verlassen
        e = new Einsatzlauf(daten, "m4", w, 0, 12) { steht = true };
        e.Laufe(3);
        e.Setze(new(-24.46f, 0, -50));
        e.Laufe(12);
        pruefe(e.ergebnis?.grund == "draussen", $"m4: zehn Sekunden draußen → „{e.ergebnis?.text}“");

        // Straßendatei ohne Orte: nichts stürzt ab
        foreach (string id in new[] { "m2", "m3", "m4" }) Ohne(daten, id, w, pruefe);
    }

    /// Dieselbe Mission mit der Straße von m1: kein Ort, keine Gruppe, kein Ding passt. Sie muss trotzdem anlaufen
    static void Ohne(string daten, string id, GegnerWerte w, Action<bool, string> pruefe)
    {
        string tmp = Path.Combine(Path.GetTempPath(), "kampftest-ohne");
        Directory.CreateDirectory(tmp);
        foreach (string n in new[] { "waffen", "aufsaetze", "gegner", "spieler", "missionen" }) File.Copy($"{daten}/{n}.json", $"{tmp}/{n}.json", true);
        File.Copy($"{daten}/strasse-m1.json", $"{tmp}/strasse-{id}.json", true);
        var alt = Karten.TryGetValue(id, out var k) ? k : null;
        Karten.Remove(id);
        try
        {
            var e = new Einsatzlauf(tmp, id, w, 1, 3) { steht = true };
            if (id == "m4") e.Setze(e.M.OrtVon("kreuzung") ?? default);
            e.Laufe(30);
            pruefe(e.gestellt > 0 && e.ergebnis == null, $"{id} ohne passende Straßendatei läuft an ({e.gestellt} Gegner auf Ersatzplätzen)");
        }
        catch (Exception x) { pruefe(false, $"{id} ohne passende Straßendatei: {x}"); }
        if (alt != null) Karten[id] = alt; else Karten.Remove(id);
    }
}
