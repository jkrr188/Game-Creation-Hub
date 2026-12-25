using System;
using System.IO;
using Basis.Hub;
using Kampf;
using Rausch;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Brett = Kampf.Lage; // Motocross hat eine eigene Klasse „Lage“

/// Straßenrausch: derselbe Shooter wie der Häuserkampf, aber schnell und laut. Abschüsse binnen sechs Sekunden verketten sich
/// zu Combos, die Punkte bringen und heilen. Drei Einsätze, eigener Spielstand, mehr Leben, schnellere Gegner.
///   -probe <bild.png> [-mission 1…3]   Testspieler spielt den Einsatz im Zeitraffer, Prüfzeilen „PROBE …“ (StrassenrauschProbe.cs)
///   -fotos <ordner> [-nur a,b]         Bilder: menue, huefte, combo, gefecht
///   -mission <nr> [-stufe 0…2]         gleich in einen Einsatz springen
public partial class Strassenrausch : Spielablauf
{
    /// Bild-Volumen, das mit der Combo stärker wird (Farbe, Randunschärfe); setzt der Szenenbau
    public Volume rausch;

    readonly Combo combo = new();
    ComboAnzeige anzeige;
    AudioSource[] ton;
    AudioClip[] stufen;
    AudioClip heilung, ende;
    Zielkette kette;
    int tonNr;
    float wucht = 1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Leeren() { gesprungen = false; probeZeilen = null; }

    static string Arg(string n)
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, n);
        return i >= 0 ? i + 1 < a.Length ? a[i + 1] : "" : null;
    }
    static bool Bilder => Arg("-fotos") != null;
    protected override bool Pruefung => HubPruefung.Aktiv || Arg("-probe") != null || Bilder;
    protected override bool KartenrandNoetig => true;
    protected override bool OhneAnzeige => HubPruefung.Aktiv && GameObject.Find("Hub Foto");

    protected override Kampagne Beschreibe() => new()
    {
        name = "strassenrausch",
        titel = "Straßenrausch",
        startFrei = new[] { "waffe:gewehr", "waffe:schrotflinte", "waffe:pistole", "waffe:granate", "aufsatz:griff" },
        sterneFrei = new[] { (6, new[] { "aufsatz:schnellmagazin" }) },
        klassen = new()
        {
            ["s1"] = () => new Einsatz1(),
            ["s2"] = () => new Einsatz2(),
            ["s3"] = () => new Einsatz3(),
        },
    };

    // ---------- Regler (werte.json, in Anzeige-Einheiten) ----------
    protected override void Regler()
    {
        combo.fenster = HubWerte.Zahl("combo.fenster", 6);
        wucht = HubWerte.Zahl("combo.wucht", 100) / 100;
        var s = KampfDaten.SpielerW;
        s.speed = HubWerte.Zahl("spieler.tempo", 15.84f) / 3.6f;
        s.jump = HubWerte.Zahl("spieler.sprung", 5.2f);
        s.hp = HubWerte.Zahl("spieler.leben", 150);
        s.regen = HubWerte.Zahl("spieler.erholung", 0);
        var g = KampfDaten.GegnerW.basis;
        g.speed = HubWerte.Zahl("gegner.tempo", 18) / 3.6f;
        g.accuracy = HubWerte.Zahl("gegner.treffsicherheit", 35) / 100;
        g.reaction = HubWerte.Zahl("gegner.reaktion", .6f);
        g.damage = HubWerte.Zahl("gegner.schaden", 8);
        einsatz.truppgroesse = HubWerte.Zahl("einsatz.truppgroesse", 7);
        float stoss = HubWerte.Zahl("waffe.rueckstoss", 100) / 100;
        foreach (var w in KampfDaten.Waffen.Values) w.recoil = stoss;
    }

    protected override void Start()
    {
        anzeige = new ComboAnzeige(combo);
        combo.Getroffen += Schlag;
        combo.Vorbei += _ => Spiele(ende, .5f);
        Klaenge();
        // Vor der Wertung des Ablaufs anmelden: Die Combo-Punkte müssen drin sein, bevor der Spielstand sie bekommt
        einsatz.Vorbei += Rechne;
        einsatz.Gemerkt += m => { m.punkte = combo.Punkte; m.beste = combo.Beste; };
        base.Start();
        // Alles, was nicht der Gegner selbst angerichtet hat, zählt: auch ein Auto, das der Spieler hochjagt
        Brett.Getoetet += (_, t) => { if (t.von != Seite.Gegner && ImEinsatz) combo.Abschuss(); };
        if (Arg("-stufe") is { Length: > 0 } st && int.TryParse(st, out int stufe)) Brett.stufe = Stand.stand.stufe = Mathf.Clamp(stufe, 0, 2);
        int nr = Mission();
        if (Arg("-probe") is { Length: > 0 } bild)
        {
            if (InSzene(nr)) StartCoroutine(Probe(Path.GetFullPath(bild), nr));
        }
        else if (Bilder) StartCoroutine(Fotos());
        else if (HubPruefung.Aktiv) HubLauf();
        else if (Arg("-mission") != null && !ImEinsatz && Time.timeSinceLevelLoad < 1 && !gesprungen && InSzene(nr))
        {
            gesprungen = true;
            Beginne(nr, null);
        }
    }
    /// Nur beim Programmstart springen, danach entscheidet das Menü
    static bool gesprungen;
    static int Mission() => Arg("-mission") is { Length: > 0 } m && int.TryParse(m, out int nr) ? Mathf.Clamp(nr - 1, 0, 2) : 0;
    /// Steht die richtige Straße? Sonst wird sie geladen, und Start läuft dort noch einmal
    static bool InSzene(int nr)
    {
        string soll = new[] { Schauplatz.S1, Schauplatz.S2, Schauplatz.S3 }[nr];
        if (SceneManager.GetActiveScene().path == soll || SceneUtility.GetBuildIndexByScenePath(soll) < 0) return true;
        SceneManager.LoadScene(soll);
        return false;
    }

    /// Prüfung im Hub: Der Einsatz der gewünschten Szene (-hubSzene, sonst der erste) läuft sofort, nach dem ersten Bild übernimmt der Testspieler
    void HubLauf()
    {
        // Liegt der Einsatz auf einer anderen Straße, lädt Beginne sie, und Start läuft dort noch einmal: Dann ist er schon im Gang
        if (!ImEinsatz) Beginne(Mathf.Max(0, Array.FindIndex(Kampagne.missionen, m => m.id == HubPruefung.Szene)), null);
        if (!ImEinsatz) return;
        kaempfer.schadenFaktor = .2f; // er soll die Prüfzeit überleben
        kaempfer.ersatz = _ => default;
        var bot = new Testspieler(kaempfer, einsatz);
        void Los() => kaempfer.ersatz = bot.Denk;
        if (HubPruefung.Begonnen) Los();
        else HubPruefung.Beginn += Los;
    }

    // ---------- Combo ----------
    void Schlag(Combo.Schlag s)
    {
        if (s.heilt) einsatz.Heile(Combo.HEILUNG);
        if (s.stufe >= Combo.NEBENZIEL) einsatz.Erfuelle("combo");
        if (s.stufe < 2) return;
        float hitze = combo.Hitze;
        Spiele(stufen[s.stufe - 1], .42f + .3f * hitze);
        if (s.heilt) Spiele(heilung, .45f);
        kaempfer.Wackle((.16f + .3f * hitze) * wucht);
        // ein Hauch Stillstand, wie bei einem Treffer im Beat
        if (s.stufe >= 3 && wucht > 0 && !Pruefung) Zeitlupe.Los(.04f + .05f * hitze, .25f);
    }
    void Rechne(Ergebnis e)
    {
        if (combo.Punkte <= 0) return;
        // Combo-Punkte kommen obendrauf, die Sterne messen wie im Original die Leistung ohne sie
        int punkte = Mathf.RoundToInt(combo.Punkte * KampfDaten.Stufe.punkte);
        e.punkte += punkte;
        e.zeilen.Add(new Ergebnis.Zeile { name = "Combos", wert = "beste ×" + combo.Beste, punkte = punkte });
    }

    protected override void Update()
    {
        base.Update();
        if (einsatz.Kette != kette)
        {   // ein neuer Einsatz hat begonnen
            kette = einsatz.Kette;
            var ab = einsatz.Fortgesetzt ? einsatz.Merkpunkt : null;
            combo.Beginne(ab?.punkte ?? 0, ab?.beste ?? 0);
        }
        if (ImEinsatz) combo.Tick(Time.deltaTime);
        anzeige.Tick(InPause ? 0 : Time.unscaledDeltaTime);
        if (rausch)
        {
            float soll = ImEinsatz ? .65f * combo.Hitze + .35f * anzeige.Blitz : 0;
            rausch.weight = Mathf.MoveTowards(rausch.weight, Mathf.Clamp01(soll * wucht), Time.unscaledDeltaTime * (soll > rausch.weight ? 12 : 2.5f));
        }
    }
    protected override void OnGUI()
    {
        base.OnGUI();
        if (!ImEinsatz || OhneAnzeige || Event.current.type != EventType.Repaint) return;
        anzeige.Zeichne(wucht);
    }

    // ---------- Ton ----------
    void Klaenge()
    {
        float rate = AudioSettings.outputSampleRate;
        stufen = new AudioClip[Combo.HOECHSTENS];
        for (int i = 0; i < stufen.Length; i++) stufen[i] = Schrittklang.Clip("Combo " + (i + 1), Rauschklang.Stufe(i + 1, rate), 1);
        heilung = Schrittklang.Clip("Combo heilt", Rauschklang.Heilung(rate), 1);
        ende = Schrittklang.Clip("Combo vorbei", Rauschklang.Ende(rate), 1);
        ton = new AudioSource[3];
        for (int i = 0; i < ton.Length; i++)
        {
            ton[i] = gameObject.AddComponent<AudioSource>();
            ton[i].playOnAwake = false;
            ton[i].spatialBlend = 0;
        }
    }
    void Spiele(AudioClip c, float laut)
    {
        var q = ton[tonNr = (tonNr + 1) % ton.Length];
        q.clip = c;
        q.volume = laut * Mathf.Min(1.4f, wucht);
        q.Play();
    }
}
