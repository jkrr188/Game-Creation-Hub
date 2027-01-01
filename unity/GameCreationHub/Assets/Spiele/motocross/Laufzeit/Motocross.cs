using System;
using System.Collections;
using System.Globalization;
using System.IO;
using Basis.Hub;
using Kampf;
using Mx;
using UnityEngine;
using UnityEngine.SceneManagement;
using Kampagne = Mx.Kampagne;
using Einstellungen = Mx.Einstellungen;
using Menue = Mx.Menue;

/// Spielablauf von Motocross: Menü → Event → Ergebnis. Eingabe → feste 1/60-s-Physik → Bild dazwischen gerechnet.
///   Regeln      Kampagne, Rennen, Wertung, Spielstand, Flow, Kette, Absprunggefuehl, Zwischenzeiten, Zweikampf, Front, Geist (ohne Szene, geprüft von unity/werkzeuge/mxtest)
///   Bild        Kameramann, Anzeige, Menue, GeistFahrer, FrontBild, Startgatter
///   Prüfung     MotocrossPruefung.cs (-fotos, -messen, -probe, -menue), Regler-Fenster in MotocrossRegler.cs
/// Startschalter, alle springen ohne Menü ins Fahren:
///   -fahrtest <datei>            nur rechnen (Fahrtest.cs)
///   -fotos <ordner> [-nur a,b]   Bot fährt, Bilder an festen Stellen (1920 × 1080)
///   -messen <datei>              Bot fährt eine Runde in Echtzeit, Bildzeiten. -reihe = was kostet wie viel (MotocrossMessen.cs)
///   -probe <bild.png>            Programm-Probe: Anzeigen, Tastatur, Gamepad, Menü, ein ganzes Event, K.o. und Geist
///   -anzeigefilm <ordner>        fährt wie ein Spieler und fotografiert alle 0,6 s den ganzen Bildschirm (MotocrossGefuehlfilm.cs)
///   -vorfuehren                  Bot fährt, bis jemand eine Taste drückt
///   -event <id>  -stufe <0..2>   dieses Event sofort starten, auch zusammen mit -messen oder -vorfuehren
///   -bike <id>                   wespe, luchs, donner, furie oder volt statt des gewählten
///   -strecke <id>                heide, grube, wald oder freeride, auch zusammen mit -fotos
///   -menue <bild.png>            Bilder aller Menüseiten, dann Ende
public partial class Motocross : MonoBehaviour
{
    // Von MotocrossBau gesetzt
    public Motorrad rad;
    public Fahrer fahrer;
    public Camera kamera;
    public Motorklang klang;
    public Dreck dreck;
    public Natur natur;
    public MotorradWerte werte = new();
    /// Kennung der Strecke in dieser Szene (siehe Strecken.cs)
    public string strecke = "heide";
    /// Halb durchsichtiger Stoff für den Geist (Editor/MotocrossGeist.cs)
    public Material geistStoff;

    /// Was nach einem Szenenwechsel gleich losgehen soll
    static Lauf nachSzene;
    /// Bei -vorfuehren hat schon jemand eine Taste gedrückt
    static bool uebernommen;

    Strecke T;
    Fahrwerk b;
    Bot bot;
    Lage vor, nun, bild;
    Steuer ein;
    Func<Steuer, Steuer> eingriff;
    float rest, ruettel;
    bool resetTaste, regler, imMenue, foto;
    /// probe = Prüflauf: speichert nichts beim Spieler
    bool probe, vorfuehren;
    /// Nur beim Messen (MotocrossAbschalten.cs): diese Teile fehlen
    bool ohneGegner, ohneAnzeige, steht;
    string laedt;

    Umgebungsklang umgebung;
    RennKlang toene;
    Kameramann kam;
    Menue menue;
    Anzeige anzeige;
    Rennen rennen;
    Feld feld;
    Startgatter gatter;
    FrontBild sturm;
    GeistFahrer geistFahrer;
    Bot zielBot;
    Wertung wertung;
    bool gemeldet, rekord;
    Lauf neuOffen;
    int letzteAmpel;

    // ---------- Bike ----------
    /// Gewähltes Bike. Der 450er in Serie fährt genau die Werte der Regler, alles andere rechnet darauf seine Faktoren
    Bike bike = Bikes.Standard;
    Spielstand stand;
    bool inGarage;
    MotorradWerte BikeWerte()
    {
        var a = stand.AufbauVon(bike);
        if (bike.Standard && a.Serie) return werte;
        var w = new MotorradWerte();
        a.Fuelle(werte, w);
        return w;
    }
    /// Nach jeder Änderung an den Reglern
    void NeueWerte() { if (b != null) b.B = BikeWerte(); }
    void NimmBike(Bike x)
    {
        bike = menue.bike = x;
        NeueWerte();
        if (!probe) PlayerPrefs.SetString("mx2-bike", x.id);
        ZeigeBike(x, stand.AufbauVon(x));
    }
    /// In der Werkstatt wurde ein Teil oder Paket eingebaut: gilt sofort, auch wenn man aus der Pause kommt
    void NachEinbau()
    {
        NeueWerte();
        SichereStand();
        einbau = true;
    }
    void NimmOutfit(Outfit o)
    {
        stand.outfit = o.id;
        SichereStand();
        ZeigeOutfit(o);
    }
    /// Eben eingebaut: Die Werkstatt lässt den Motor kurz hören
    bool einbau;
    /// Der offene Auspuff ist lauter, der lange Dämpfer leiser
    float auspuffLaut = 1;
    // Umgesetzt in MotocrossBikes.cs. Der Rechentest übersetzt die Datei nicht mit, dann bleiben die Aufrufe leer
    partial void ZeigeBike(Bike x, Aufbau a);
    partial void ZeigeOutfit(Outfit o);
    partial void ZeigeGarage(float dt);
    /// Produktlicht um das Bike in Menü und Werkstatt (Werkstattlicht.cs), beim Fahren aus
    partial void ZeigeWerkstattlicht(bool an, float dt);
    partial void VerlasseGarage();
    partial void ZeigeQualm(bool ego);
    partial void Geparkt();
    partial void Bikestufen();
    partial void Stiltest(string datei);
    partial void SetzeStil(int n, ref string name);
    // Umgesetzt in MotocrossWeiter.cs: nach dem Neuladen mit F8 an derselben Stelle weiter
    partial void Weiterfahren(ref Lauf auftrag);
    partial void SetzeEin();
    // Umgesetzt in Schnellstart.cs: im Hintergrund vorrechnen, gleich in die bestellte Szene, Ladezeiten im Log
    partial void Vorrechnen(string id);
    partial void Vorgerechnet(ref Strecke t, ref Relief r);
    partial void Umleiten(ref bool weg);
    partial void Marke(string name);
    partial void Aufgebaut();
    // Umgesetzt in MotocrossEvents.cs: Events im Freeride-Park und Schläge vom Boden
    partial void EventsAn();
    /// Die Anzeige beim Fahren prüfen (MotocrossGefuehlfilm.cs)
    partial void Anzeigefilm(string ordner);
    partial void FahreLinie();
    partial void LinieWeiter(ref Steuer e);
    partial void EventsNeu();
    partial void EventSchritt();
    partial void EventBild();
    partial void SturzKlein(ref string klein);
    // Umgesetzt in MotocrossSinne.cs: Boden und Federung hören, sehen (Ego) und im Controller spüren
    partial void SinneBild(float dt);
    /// Kamera hört auf Landung, Abdruck und Schwung, seltene Zeitdehnung (MotocrossAuge.cs)
    partial void AugeAn();
    partial void Auge(ref float dt);
    partial void Fuehle(ref float tief, ref float hoch);

    // ---------- Regler (F2 und Hub) ----------
    struct Regler
    {
        public string name, key, einheit;
        public float min, max, faktor;
        public Func<MotorradWerte, float> hol;
        public Action<MotorradWerte, float> setz;
    }
    static readonly Regler[] REGLER =
    {
        new() { name = "Leistung", key = "motor.leistung", einheit = "PS", min = 6, max = 45, faktor = 2, hol = w => w.leistung, setz = (w, v) => w.leistung = v },
        new() { name = "Spitze", key = "motor.spitze", einheit = "km/h", min = 15, max = 60, faktor = 3.6f, hol = w => w.spitze, setz = (w, v) => w.spitze = v },
        new() { name = "Gewicht", key = "motor.gewicht", einheit = "kg", min = 90, max = 300, faktor = 1, hol = w => w.gewicht, setz = (w, v) => w.gewicht = v },
        new() { name = "Bremse", key = "fahrwerk.bremse", min = 6, max = 45, faktor = 1, hol = w => w.bremse, setz = (w, v) => w.bremse = v },
        new() { name = "Grip", key = "fahrwerk.grip", min = 4, max = 30, faktor = 1, hol = w => w.grip, setz = (w, v) => w.grip = v },
        new() { name = "Lenkung", key = "fahrwerk.lenkung", min = .6f, max = 3.5f, faktor = 1, hol = w => w.lenkung, setz = (w, v) => w.lenkung = v },
        new() { name = "Sturz-Härte", key = "fahrwerk.sturz", einheit = "%", min = 0, max = 2, faktor = 100, hol = w => w.sturzhaerte, setz = (w, v) => w.sturzhaerte = v },
        new() { name = "Rotation in der Luft", key = "luft.nicken", min = 2, max = 20, faktor = 1, hol = w => w.luftNicken, setz = (w, v) => w.luftNicken = v },
        new() { name = "Whip", key = "luft.whip", min = 1, max = 12, faktor = 1, hol = w => w.luftDrehen, setz = (w, v) => w.luftDrehen = v },
        new() { name = "Landehilfe", key = "luft.landehilfe", min = 0, max = 6, faktor = 1, hol = w => w.landehilfe, setz = (w, v) => w.landehilfe = v },
        new() { name = "Blickwinkel (Ego)", key = "kamera.sicht", einheit = "°", min = 55, max = 95, faktor = 1, hol = w => w.sicht, setz = (w, v) => w.sicht = v },
        new() { name = "Kameraeffekte (Ego)", key = "kamera.effekte", einheit = "%", min = 0, max = 1, faktor = 100, hol = w => w.effekte, setz = (w, v) => w.effekte = v },
    };

    static string Arg(string n)
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, n);
        return i < 0 ? null : i + 1 < a.Length ? a[i + 1] : "";
    }
    static bool Hat(string n) => Arg(n) != null;
    /// Ist die Szene dieser Strecke im Programm (oder gerade geladen)?
    bool Spielbar(string id)
    {
        if (id == T.id) return true;
        var info = Array.Find(Strecken.Szenen, s => s.id == id);
        return info != null && SceneUtility.GetBuildIndexByScenePath(info.szene) >= 0;
    }

    // ---------- Aufbau ----------
    /// Feines Relief der Fahrbahn: Fahrwerk und Bild benutzen dieselben Zahlen
    public BodenNetz boden;
    [NonSerialized] public Relief relief;

    void Awake()
    {
        // Der Pfad der Szene ist eindeutig, das Feld gilt für kopierte oder umbenannte Szenen
        var ausSzene = Array.Find(Strecken.Szenen, s => s.szene == gameObject.scene.path);
        if (ausSzene != null) strecke = ausSzene.id;
        if (!string.IsNullOrEmpty(strecke)) Strecken.Aktiv = strecke;
#if UNITY_5_3_OR_NEWER
        useGUILayout = false; // Anzeige und Menü rechnen ihre Orte selbst: spart den halben OnGUI-Weg
#endif
        bool pruefung = HubPruefung.Aktiv, test = Hat("-fotos") || Hat("-messen");
        probe = test || pruefung || Hat("-probe") || Hat("-menue") || Hat("-stiltest");
        vorfuehren = Hat("-vorfuehren") && !uebernommen;
        bool weg = false;
        Umleiten(ref weg);
        if (weg) return;
        Vorgerechnet(ref T, ref relief);
        T ??= new Strecke();
        relief ??= new Relief(T);
        Marke("darauf gewartet");
        Einstellungen.Beginne(probe);
        Eingabe.LadeTasten();
        foto = Hat("-fotos");
        if (!test && !pruefung && !Hat("-probe")) LadeRegler();
        VomHub(true);
        HubWerte.Geaendert += HubNeu;

        stand = Spielstand.Lies(probe ? "" : PlayerPrefs.GetString("mx2-karriere", ""));
        bike = Bikes.Finde(Arg("-bike") ?? (probe ? "" : PlayerPrefs.GetString("mx2-bike", ""))) ?? Bikes.Standard;
        b = new Fahrwerk(T, BikeWerte()) { bestzeit = LiesBestzeit() };
        b.relief = relief;
        Fahrer.Boden = (x, z) => T.Sicht(x, z) + relief.Hoehe(x, z);
        Fahrer.Griffig = (x, z) => .5f + .3f * relief.Locker(x, z) - .22f * relief.Nass(x, z); // lose Erde bremst einen Gestürzten, Schlamm lässt ihn rutschen
        if (natur) natur.Pflanze(T, b.baeume); else b.baeume.AddRange(new Bewuchs(T).Hindernisse());
        Marke("Pflanzen");
        Geparkt();
        umgebung = Umgebungsklang.Baue(T, kamera.transform);
        toene = RennKlang.Baue(transform);
        kam = new Kameramann(kamera, rad, T, werte, transform) { ego = !probe && PlayerPrefs.GetInt("mx2-ego", 0) == 1 };
        b.Sturz += BeiSturz;
        b.Landung += BeiLandung;
        b.Runde += BeiRunde;
        AugeAn();
        if (test || Hat("-probe") || Hat("-menue") || Hat("-stiltest")) AudioListener.volume = 0;

        menue = new Menue
        {
            stand = stand, spielbar = Spielbar,
            Starten = Starte, FreiFahren = id => Starte(Freifahrt(id)), Weiter = () => menue.Oeffne(Menue.Seite.Keine), Neustart = Neustart,
            ZumMenue = ZumMenue, Beenden = Beende,
            bike = bike, NimmBike = NimmBike, Eingebaut = NachEinbau, NimmOutfit = NimmOutfit, imPark = T.frei, Bestzeit = id => PlayerPrefs.GetFloat(BESTZEIT + id, 0),
        };
        EventsAn();
        EinstellungenAn();
        ZeigeBike(bike, stand.AufbauVon(bike));
        menue.stand.spielbar = Spielbar;
        StreckenBild.Setze(T);
        Beginne();
        Marke("übriger Aufbau");
        Aufgebaut();
    }

    /// Wohin nach dem Laden der Szene: Auftrag aus dem Menü, Startschalter oder Startseite
    void Beginne()
    {
        var auftrag = nachSzene;
        nachSzene = null;
        Weiterfahren(ref auftrag);
        string id = Arg("-event"), wo = Arg("-strecke");
        // Im Menü gewählt schlägt den Startschalter: Die Stufe steht dann schon im Spielstand
        if ((auftrag == null || probe) && int.TryParse(Arg("-stufe"), out int stufe)) menue.stand.stufe = Mathf.Clamp(stufe, 0, 2);
        if (auftrag == null && id != null) auftrag = Kampagne.Finde(id);
        if (auftrag == null && Array.Exists(Strecken.Szenen, s => s.id == wo)) auftrag = Freifahrt(wo);
#if UNITY_5_3_OR_NEWER // nicht im Rechentest unity/werkzeuge/mxtest, der prüft die Waldheide
        // Die Prüfung im Hub schaut sich die gewünschte Strecke an, sonst den Freeride-Park: Dort steckt am meisten Gelände
        if (auftrag == null && HubPruefung.Szene is { } gewuenscht && Spielbar(gewuenscht)) auftrag = Freifahrt(gewuenscht);
        if (auftrag == null && HubPruefung.Aktiv && Spielbar(Strecken.Park.id)) auftrag = Freifahrt(Strecken.Park.id);
#endif
        if (auftrag != null && !Spielbar(auftrag.strecke))
        {
            Debug.LogWarning($"Szene der Strecke {auftrag.strecke} fehlt im Programm");
            auftrag = null;
        }
        bool faehrtSelbst = probe && !Hat("-menue") && !Hat("-stiltest") || vorfuehren;
        if (auftrag == null && faehrtSelbst) auftrag = Freifahrt(T.id);
        if (auftrag == null) { ZumMenue(); return; }
        if (faehrtSelbst) bot = new Bot(b);
        Starte(auftrag);
        SetzeEin();
        if (vorfuehren) FahreLinie(); // „-vorfuehren -linie Kammflug“: gleich an den Anfang einer Linie im Park
    }
    static Lauf Freifahrt(string id) => new() { id = "frei", name = Strecken.Info(id).name, strecke = id, modus = Modus.Frei };

    void Start()
    {
        if (laedt != null) return; // die richtige Szene kommt erst noch und fragt dann selbst
        ZeigeOutfit(Outfits.Finde(stand.outfit)); // erst hier: In Awake ist der Fahrer vielleicht noch nicht wach
        if (Arg("-fotos") is { Length: > 0 } o) StartCoroutine(Fotos(o));
        else if (Arg("-probe") is { Length: > 0 } p) StartCoroutine(vorWechsel != null ? ProbeNachWechsel(p) : Probe(p));
        else if (Arg("-messen") is { Length: > 0 } m) StartCoroutine(Messen(m));
        else if (Arg("-menue") is { Length: > 0 } n) StartCoroutine(MenueBilder(n));
        else if (Arg("-stiltest") is { Length: > 0 } t) Stiltest(t);
        else if (Arg("-anzeigefilm") is { Length: > 0 } z) Anzeigefilm(z);
    }
    void OnDestroy()
    {
        HubWerte.Geaendert -= HubNeu;
        Einstellungen.Geaendert -= Eingestellt;
    }
    void OnDisable() => UnityEngine.InputSystem.Gamepad.current?.SetMotorSpeeds(0, 0);
    /// Fenster gewechselt: anhalten, sonst fährt das Motorrad allein weiter. Prüfläufe und der Bot fahren durch
    void OnApplicationFocus(bool da)
    {
        if (da || probe || bot != null || Hat("-anzeigefilm") || rennen == null || laedt != null || menue.seite != Menue.Seite.Keine) return;
        menue.Oeffne(Menue.Seite.Pause);
    }

    // ---------- Event starten, neu starten, verlassen ----------
    void Starte(Lauf l)
    {
        serie = 0;
        SichereStand();
        if (l.strecke != T.id)
        {
            if (Spielbar(l.strecke)) StartCoroutine(Wechsle(l));
            else Debug.LogWarning($"Szene der Strecke {l.strecke} fehlt im Programm");
            return;
        }
        Raeume();
        int stufe = menue.stand.stufe;
        if (l.gegner > 0) feld = new Feld(T, werte, b, l.gegner, stufe, l.modus == Modus.Rennen ? l.runden : 0) { Beruehrung = BeiBeruehrung };
        var geist = l.modus == Modus.Geist ? Geist.Lade(GeistDatei, T.L) : null;
        if (geist is { Da: true })
        {
            // Nach einem Sturz liegt der Fahrer neben dem Motorrad: erst aufsetzen, dann kopieren
            b.Neustart();
            fahrer.Zeige(Lage.Von(b), Fahrwerk.DT);
            geistFahrer = new GeistFahrer(rad, geistStoff);
        }
        rennen = new Rennen(l, stufe, b, feld, geist);
        rennen.Los += BeiLos;
        rennen.Fertig += BeiZiel;
        rennen.Meldung += (s, gut) =>
        {
            anzeige.Sag(s, "", 2.4f, Zeichen.GELB);
            umgebung.Jubel(.7f);
        };
        rennen.flow.Bonus += (s, _) => anzeige.Bonus(s);
        if (l.modus == Modus.Front) sturm = new FrontBild(T, dreck ? dreck.staub : null, transform);
        else if (l.modus != Modus.Frei) gatter = new Startgatter(T, Metall(), transform);
        imMenue = false;
        Neustart();
        if (bot != null) FliegenderStart();
        muellWeg = true;
    }
    /// Laden, Menü und Gegner hinterlassen Müll. Er geht gleich nach dem ersten Bild weg, das ohnehin länger dauert, und nicht mitten in der ersten Runde
    bool muellWeg;
    /// Blankes Metall vom Motorrad für das Startgatter
    Material Metall()
    {
        Material erstes = null;
        foreach (var r in rad.GetComponentsInChildren<MeshRenderer>(true)) foreach (var m in r.sharedMaterials)
        {
            var echt = Stil.Schalter.Original(m);
            if (echt && echt.name == "alu") return echt;
            erstes = erstes ? erstes : echt;
        }
        return erstes;
    }
    IEnumerator Wechsle(Lauf l)
    {
        laedt = Strecken.Info(l.strecke).name;
        nachSzene = l;
        Vorrechnen(l.strecke);
        for (int i = 0; i < (probe ? 0 : 3); i++) yield return null; // „wird geladen“ erst ins Bild bringen
        SceneManager.LoadScene(Strecken.Info(l.strecke).szene);
    }
    void Neustart()
    {
        serie = 0;
        if (rennen.geist != null && gemeldet && rennen.GeistNeu) { Starte(rennen.lauf); return; } // der neue Geist fährt ab jetzt mit
        float bz = b.bestzeit;
        b.sturzDauer = 1.5f;
        b.Neustart();
        b.bestzeit = bz;
        feld?.Neustart();
        rennen.Neustart();
        if (T.frei) rennen.OhneAmpel(); // Freeride: einfach losfahren
        gatter?.Zu();
        sturm?.Neustart();
        zielBot = null;
        wertung = null;
        neuOffen = null;
        gemeldet = rekord = false;
        letzteAmpel = 0;
        rest = 0;
        vor = nun = bild = Lage.Von(b);
        anzeige = new Anzeige(rennen, StreckenBild.Hol(T.id), !foto && bot == null && Einstellungen.Texte.An);
        EventsNeu();
        menue.Oeffne(Menue.Seite.Keine);
        kam.Springe(bild, b.yaw);
        Guete.Schnitt();
    }
    void FliegenderStart()
    {
        rennen.OhneAmpel();
        gatter?.Auf();
    }
    void Raeume()
    {
        feld?.Weg();
        gatter?.Weg();
        sturm?.Weg();
        geistFahrer?.Weg();
        feld = null;
        gatter = null;
        sturm = null;
        geistFahrer = null;
    }
    void ZumMenue()
    {
        var war = rennen?.lauf;
        Raeume();
        EventsNeu();
        rennen = null;
        imMenue = true;
        SichereStand();
        float bz = b.bestzeit;
        b.sturzDauer = 1.5f;
        b.Neustart();
        b.bestzeit = bz;
        vor = nun = bild = Lage.Von(b);
        if (war is { modus: Modus.Frei } && !T.frei) menue.WaehleStrecke(T.id);
        else menue.Waehle(war);
        menue.Oeffne(war == null || T.frei ? Menue.Seite.Start : war.modus == Modus.Frei ? Menue.Seite.Frei : Menue.Seite.Karriere);
    }

    // ---------- Was gespeichert wird ----------
    // Fassung 4: Jede Bestzeit gehört zu einem Stand der Strecke. Ist sie umgebaut, fängt die Bestzeit neu an, sonst wäre sie nie zu schlagen
    const string BESTZEIT = "mx4-bestzeit-", BAHN = "mx4-bahn-"; // die Bestzeit liest auch das Menü
    string BestSchluessel => BESTZEIT + T.id;
    string ZwischenSchluessel => "mx4-zwischen-" + T.id; // gehört zur Bestzeit und verfällt mit ihr
    /// Kennzahl aus Länge und Hindernissen: ändert sich mit jedem Umbau, der die Rundenzeit verschiebt
    int Abdruck
    {
        get
        {
            int n = Mathf.RoundToInt(T.L * 10);
            foreach (var f in T.teile) n = unchecked(n * 31 + Mathf.RoundToInt(f.s * 2) * 7 + Mathf.RoundToInt(f.h * 20) + f.n);
            return n == 0 ? 1 : n;
        }
    }
    float LiesBestzeit()
    {
        if (probe) return 0;
        if (PlayerPrefs.GetInt(BAHN + T.id, 0) == Abdruck) return PlayerPrefs.GetFloat(BestSchluessel, 0);
        PlayerPrefs.DeleteKey(BestSchluessel);
        PlayerPrefs.DeleteKey(ZwischenSchluessel);
        PlayerPrefs.SetInt(BAHN + T.id, Abdruck);
        return 0;
    }
    string GeistDatei => Path.Combine(probe ? Application.temporaryCachePath : Application.persistentDataPath, "motocross", $"geist3-{T.id}.bin");
    void Beende()
    {
        SichereStand();
        Application.Quit();
    }
    void SichereStand()
    {
        if (probe) return;
        PlayerPrefs.SetString("mx2-karriere", menue.stand.AlsText());
        PlayerPrefs.Save();
    }

    // ---------- Meldungen aus Fahrwerk, Feld und Rennen ----------
    void BeiSturz(string warum)
    {
        klang.Sturz();
        serie = 0;
        kam.wackel = ruettel = 1;
        if (dreck) dreck.Sturz();
        string klein = "";
        SturzKlein(ref klein);
        anzeige?.Sag(warum switch
        {
            "wand" => "Zu kurz gesprungen",
            "baum" => "Hindernis getroffen",
            "trick" => "Trick zu spät beendet",
            "überschlag" => "Nach hinten übergeschlagen",
            "front" => "Eingeholt",
            "schief" => "Schief gelandet",
            "hart" => "Zu hart gelandet",
            "wackeln" => "Nicht mehr gefangen",
            "stamm" => "Am Stamm hängen geblieben",
            "lenker" => "Über den Lenker",
            "vorderrad" => "Vorderrad weggerutscht",
            _ => "Sturz",
        }, klein, 1.6f, Zeichen.ROT);
    }
    /// Einmal je Sitzung reicht: Danach weiß man, was das Schlingern bedeutet
    static bool wackelnErklaert;
    void ErklaereWackeln()
    {
        if (wackelnErklaert || !Einstellungen.Texte.An || bot != null || rennen.phase != Phase.Fahrt || b.sturz > 0 || b.wackeln < .35f) return;
        wackelnErklaert = true;
        anzeige.Sag("Gas weg und gegenlenken!", "", 1.8f, Zeichen.GELB);
    }
    int serie;
    void BeiLandung(Sprung s)
    {
        rennen?.flow.Landung(s);
        fahrer.Aufprall(s.aufprall);
        kam.helm.Stoss(s.aufprall);
        // Klang, Dreck und Controller hören in MotocrossSinne.BeiAufsetzen selbst zu
        ruettel = Mathf.Max(ruettel, Mathf.Clamp01(s.aufprall / 9));
        kam.wackel = Mathf.Max(kam.wackel, s.aufprall / 26);
        bool perfekt = s.note == 2;
        // Perfekte Landungen hintereinander: Der Ton klettert mit der Serie, eine schlechte Landung fängt von vorn an
        if (s.zeit > .6f) { serie = perfekt ? serie + 1 : 0; if (perfekt && menue.seite == Menue.Seite.Keine) toene.Perfekt(serie); }
        if (s.zeit > .9f) Zuschauer.Jubel(new(b.x, b.y, b.z), .35f + s.zeit * .2f + (perfekt ? .2f : 0));
        if (!T.frei && (perfekt || s.weite > 40)) umgebung.Jubel(perfekt ? .9f : .5f);
        if (s.zeit <= .6f) return;
        // „Weitsprung · Whip 42°“ → nur die Kunststücke
        int punkt = s.name.IndexOf(" · ", StringComparison.Ordinal);
        string wie = perfekt ? serie > 1 ? "Perfekt ×" + serie : "Perfekt" : s.daneben < 0 ? "Zu kurz" : s.daneben > 0 ? "Zu weit" : s.note == 0 ? "Hart" : "";
        string trick = punkt < 0 ? "" : s.name[(punkt + 3)..].Replace(" · ", "   ");
        anzeige?.Sag($"{s.weite:0} m", trick + (trick != "" && wie != "" ? "   " : "") + wie, 1.6f, perfekt ? Zeichen.GELB : null);
    }
    void BeiRunde(float t)
    {
        bool neu = Mathf.Approximately(b.bestzeit, t);
        umgebung.Jubel(neu ? 1 : .6f);
        if (rennen != null && (rennen.Endlos || b.runde <= rennen.Runden))
        {
            string zeit = "Runde " + Wertung.Uhr(t, 2) + (neu ? "   Neue Bestzeit" : "");
            if (!rennen.Endlos && rennen.Runden > 1 && b.runde == rennen.Runden) LetzteRunde(zeit);
            else anzeige?.Sag("Runde " + Wertung.Uhr(t, 2), neu ? "Neue Bestzeit" : "", 3, neu ? Zeichen.GELB : null);
        }
        if (!neu || probe || bot != null) return;
        PlayerPrefs.SetFloat(BestSchluessel, t);
        stand.MerkeBest(T.id, stand.AufbauVon(bike));
        SichereStand();
    }
    /// Laut und groß, damit man weiß: Jetzt gilt es
    void LetzteRunde(string zeit)
    {
        toene.Los();
        umgebung.Jubel(1);
        Zuschauer.Jubel(new(b.x, b.y, b.z), 1);
        anzeige?.Sag("Letzte Runde", zeit, 3.4f, Zeichen.GELB);
    }
    void BeiBeruehrung(Rivale r, float staerke)
    {
        ruettel = Mathf.Max(ruettel, staerke * .8f);
        kam.wackel = Mathf.Max(kam.wackel, staerke * .5f);
    }
    void BeiLos()
    {
        toene.Los();
        gatter?.Auf();
        anzeige.Sag("Los!", "", 1, Zeichen.GELB);
    }
    void BeiZiel()
    {
        var e = rennen.ergebnis;
        if (rennen.lauf.modus == Modus.Front && !e.geschafft)
        {
            b.sturzDauer = 999; // die Front hat ihn: liegen bleiben
            if (b.sturz > 0) b.sturz = 999; else b.Stuerzen("front");
        }
        else zielBot = new Bot(b);
        toene.Ziel(e.geschafft);
        if (e.geschafft) umgebung.Jubel(1);
        anzeige.Leere();
        string gross = !e.geschafft ? e.grund : rennen.lauf.modus switch
        {
            Modus.Front => "Entkommen!",
            Modus.Geist => e.geist == null ? "Geist gesetzt" : e.geist < 0 ? "Geist geschlagen!" : "Im Ziel",
            Modus.KO => "Sieg!",
            _ => e.platz == 1 ? "Sieg!" : $"Platz {e.platz}",
        };
        anzeige.Sag(gross, Wertung.Uhr(e.zeit, 2), 2.6f, e.geschafft ? Zeichen.GELB : Zeichen.ROT);
        Werte();
    }
    /// Punkte rechnen, eintragen und schauen, was dadurch aufgeht
    void Werte()
    {
        gemeldet = true;
        var l = rennen.lauf;
        wertung = Wertung.Rechne(l, rennen.stufe, rennen.ergebnis);
        if (bot != null && !probe) return;
        if (rennen.GeistNeu) SichereGeist();
        if (Kampagne.Nummer(l) < 0) return;
        var vorher = Array.FindAll(Kampagne.Alle, menue.stand.Offen);
        (_, rekord) = menue.stand.Melde(l, rennen.stufe, rennen.ergebnis, wertung);
        if (rekord) stand.MerkeBest(l.id, stand.AufbauVon(bike));
        neuOffen = Array.Find(Kampagne.Alle, x => menue.stand.Offen(x) && Array.IndexOf(vorher, x) < 0);
        SichereStand();
    }
    void SichereGeist()
    {
        rennen.neuerGeist.aufbau = stand.AufbauVon(bike).AlsText();
        try { rennen.neuerGeist.Speichere(GeistDatei, T.L); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Debug.LogWarning("Geist nicht gespeichert: " + e.Message); }
    }

    // ---------- Jedes Bild ----------
    void Update()
    {
        if (foto || laedt != null) return;
        float dt = Mathf.Min(Time.deltaTime, .1f);
        Tasten();
        if (laedt != null) return;
        if (!ReglerPlatz) regler = false;
        bool garage = menue.seite == Menue.Seite.Garage, offen = menue.seite != Menue.Seite.Keine, halt = menue.seite == Menue.Seite.Pause || (garage || menue.seite == Menue.Seite.Einstellungen) && !imMenue;
        Cursor.visible = offen || regler;
        Guete.faehrt = !offen;
        klang.laut = (imMenue || halt ? 0 : offen ? .3f : .8f) * auspuffLaut;
        umgebung.laut = halt ? 0 : imMenue ? .7f : 1;
        toene.laut = halt || imMenue ? 0 : 1;
        if (inGarage && !garage)
        {
            VerlasseGarage();
            // Zurück, ohne es zu nehmen: wieder das, was eingebaut und angezogen ist
            ZeigeBike(bike, stand.AufbauVon(bike));
            ZeigeOutfit(Outfits.Finde(stand.outfit));
            if (!imMenue) Zeichne(1, 0);
            if (!imMenue) kam.Springe(bild, b.yaw);
        }
        inGarage = garage;
        if (garage) ZeigeGarage(dt);
        else if (imMenue) ZeichneMenue(dt);
        ZeigeWerkstattlicht(garage || imMenue, dt);
        if ((garage || imMenue) && dreck) dreck.ego = false; // sonst liegen Brillenrahmen und Spritzer über Menü und Werkstatt
        if (garage || imMenue) return;
        if (halt) { UnityEngine.InputSystem.Gamepad.current?.SetMotorSpeeds(0, 0); ZeigeNeu(); return; }
        neuZeigen = false; // beim Fahren baut sich das Bild ohnehin neu auf, die nächste Pause soll nicht springen
        ein = bot?.Denk() ?? (offen ? default : Eingabe.Lies());
        Auge(ref dt);
        rest += dt;
        long uhr = Messuhr.Los();
        while (rest >= Fahrwerk.DT)
        {
            rest -= Fahrwerk.DT;
            if (!steht) Rechne();
        }
        Messuhr.Stopp(Messuhr.Teil.Rechnen, ref uhr);
        Zeichne(rest / Fahrwerk.DT, dt);
        if (muellWeg) { muellWeg = false; GC.Collect(); }
        if (rennen.phase == Phase.Ziel && rennen.seitZiel > 2.4f && menue.seite == Menue.Seite.Keine) ZeigeErgebnis();
    }
    void ZeigeErgebnis() => menue.ZeigeErgebnis(rennen, wertung, rekord, menue.stand.Naechstes(rennen.lauf, l => Spielbar(l.strecke)), neuOffen);

    /// Das Reglerfenster gibt es nur beim Fahren, im Menü öffnet F2 dieselben Regler in den Einstellungen
    bool ReglerPlatz => menue.seite == Menue.Seite.Keine;

    void Tasten()
    {
        if (menue.NimmtTaste) { menue.WarteAufTaste(); return; }
        if (Eingabe.Regler)
        {
            if (ReglerPlatz) regler = !regler; else menue.OeffneEinstellungen(Menue.PHYSIK);
            return;
        }
        if (menue.seite != Menue.Seite.Keine)
        {
            if (menue.seite == Menue.Seite.Ergebnis && Eingabe.Neustart) { Neustart(); return; }
            menue.freieFahrt = rennen?.lauf.modus == Modus.Frei;
            menue.laeuft = rennen;
            if (Eingabe.Garage && menue.BikeWaehlbar) { menue.OeffneGarage(); return; }
            if (menue.seite == Menue.Seite.Garage && Eingabe.Reiter is not 0 and int blatt) { menue.Blaettere(blatt); return; }
            var (x, y) = Eingabe.Schritt();
            menue.Tasten(x, y, Eingabe.Bestaetigen, Eingabe.Zurueck || menue.seite == Menue.Seite.Pause && Eingabe.Pause);
            return;
        }
        if (Eingabe.Pause) { regler = false; menue.Oeffne(Menue.Seite.Pause); return; }
        if (Eingabe.Sicht)
        {
            SetzeSicht(!kam.ego);
            kam.Springe(bild, b.yaw);
            Guete.Schnitt();
        }
        if (Eingabe.Neustart) Neustart();
        if (Eingabe.Zuruecksetzen) resetTaste = true;
        if (vorfuehren && Eingabe.Irgendwas)
        {
            uebernommen = true;
            vorfuehren = false;
            bot = null;
            Neustart();
            AnLinie();
        }
    }

    /// Ein Schritt von 1/60 s
    void Rechne()
    {
        vor = nun;
        if (rennen.phase == Phase.Start)
        {
            int noch = Mathf.CeilToInt(rennen.ampel);
            if (noch != letzteAmpel && noch > 0) toene.Ampel();
            letzteAmpel = noch;
            rennen.Ampel();
            feld?.Warten();
            b.drehzahl = Mathf.Lerp(b.drehzahl, b.B.motor == MotorArt.Elektro ? .19f : .2f + .6f * Mathf.Max(0, ein.gas), .1f); // ohne Kupplung steht ein Elektromotor mit dem Rad
            return;
        }
        if (bot != null)
        {
            ein = bot.Denk();
            LinieWeiter(ref ein);
        }
        else if (rennen.phase == Phase.Ziel) ein = zielBot?.Denk() ?? default;
        if (eingriff != null) ein = eingriff(ein);
        // In den ersten zwei Sekunden wäre Zurücksetzen (mit Schwung) schneller als Anfahren
        ein.zuruecksetzen = resetTaste && rennen.phase == Phase.Fahrt && rennen.zeit > 2;
        resetTaste = false;
        b.Schritt(ein);
        if (!ohneGegner) feld?.Schritt();
        rennen.Schritt();
        EventSchritt();
        nun = Lage.Von(b);
    }

    void Zeichne(float t, float dt)
    {
        bool rueckblick = rennen.front != null && rennen.phase == Phase.Start && rennen.ampel > .9f;
        bool ego = kam.ego && !rueckblick;
        bild = Lage.Zwischen(vor, nun, t);
        long uhr = Messuhr.Los();
        if (boden) boden.Zeige(relief, kamera.transform.position, dt);
        Messuhr.Stopp(Messuhr.Teil.Boden, ref uhr);
        rad.Zeige(bild, dt);
        fahrer.ego = ego;
        fahrer.Zeige(bild, dt);
        Messuhr.Stopp(Messuhr.Teil.Motorrad, ref uhr);
        gatter?.Zeige(dt);
        if (rueckblick) kam.BlickZurueck(bild, (Rennen.AMPEL - rennen.ampel) / (Rennen.AMPEL - .9f));
        else kam.Zeige(bild, dt, rennen.front != null && rennen.phase == Phase.Start && rennen.ampel > .85f);
        Messuhr.Stopp(Messuhr.Teil.Kamera, ref uhr);
        if (!ohneGegner) feld?.Zeige(t, dt);
        Messuhr.Stopp(Messuhr.Teil.Gegner, ref uhr);
        geistFahrer?.Zeige(rennen.geist, rennen.phase == Phase.Start ? 0 : rennen.zeit + rennen.seitZiel, dt, kamera.transform.position);
        if (sturm != null)
        {
            sturm.Zeige(rennen.front, b, rennen.phase == Phase.Fahrt, dt);
            float nah = rennen.phase == Phase.Fahrt ? rennen.front.Naehe : 0;
            toene.sturm = .25f + .75f * nah;
            kam.wackel = Mathf.Max(kam.wackel, nah * nah * .45f);
        }
        else toene.sturm = 0;
        if (dreck)
        {
            dreck.ego = ego;
            dreck.visier = werte.effekte;
            dreck.Zeige(b, dt);
        }
        Messuhr.Stopp(Messuhr.Teil.Dreck, ref uhr);
        ZeigeQualm(ego);
        SinneBild(dt);
        Ruetteln(dt);
        kam.Beruhige(dt);
        ErklaereWackeln();
        EventBild();
        anzeige.sim = bot == null && ein.sim;
        anzeige.Schritt(dt);

        klang.drehzahl = b.drehzahl;
        klang.gas = b.gas;
        klang.tempo = Mathf.Abs(b.tempo);
        klang.schlupf = b.schlupf;
        klang.boden = b.boden;
        klang.schaltet = b.Schaltet;
        klang.whip = b.Whip;
        klang.innen = umgebung.innen = ego ? 1 : 0;
        Messuhr.Stopp(Messuhr.Teil.Rest, ref uhr);
    }
    /// Menü: Das Motorrad steht am Start, die Kamera pendelt darum
    void ZeichneMenue(float dt)
    {
        rad.Zeige(bild, dt);
        fahrer.ego = false;
        fahrer.Zeige(bild, dt);
        kam.Menue(bild, dt);
        toene.sturm = 0;
        umgebung.innen = 0;
    }
    /// Gamepad: feines Kribbeln von Motor und Boden, kräftiger Schlag bei der Landung
    void Ruetteln(float dt)
    {
        ruettel = Mathf.Max(0, ruettel - dt * 4);
        if (UnityEngine.InputSystem.Gamepad.current is not { } p || bot != null) return;
        bool faehrt = menue.seite == Menue.Seite.Keine;
        float schlag = Mathf.Clamp01(ruettel + b.handTief + (b.boden ? b.schlupf * .3f : 0)), fein = b.handFein; // Räder und Federung: FahrwerkRaeder.Haende
        Fuehle(ref schlag, ref fein);
        float stark = faehrt ? Einstellungen.Vibration.Zahl : 0;
        p.SetMotorSpeeds(schlag * stark, fein * stark);
    }

    void OnGUI()
    {
        if (foto || HubPruefung.Aktiv && GameObject.Find("Hub Foto")) return; // die Bilder der Foto-Punkte zeigen nur die Szene
        long uhr = Messuhr.Los();
        Zeichner.Beginne();
        Bedienung.Beginne();
        if (laedt != null)
        {
            Menue.Ladebild(nachSzene?.strecke ?? "", laedt);
            if (!probe) gewechselt = true;
            return;
        }
        if (!imMenue && menue.seite == Menue.Seite.Keine && !ohneAnzeige && Einstellungen.Hud.An && Event.current.type == EventType.Repaint) anzeige.Zeichne();
        menue.Zeichne(Event.current.type == EventType.Repaint ? Time.unscaledDeltaTime : 0);
        if (regler) ReglerFenster();
        Bildrate();
        Vorhang();
        Bedienung.Beende();
        menue.Vorwaehlen();
        Messuhr.Stopp(Messuhr.Teil.Anzeige, ref uhr);
    }
}
