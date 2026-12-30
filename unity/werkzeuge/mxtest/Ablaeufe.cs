using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mx;
using UnityEngine;
using UnityEngine.InputSystem;
using static Buehne;

/// Ganze Abläufe mit dem echten Motocross.cs, bedient über Tasten und Maus wie von einem Spieler. Unity stellt Buehne.cs nach
static partial class Ablaeufe
{
    static Action<bool, string> Pruef;

    /// Jeder Ablauf fängt bei null an und braucht keinen anderen vorher. sek = etwa so lange dauert er
    public static readonly (string name, float sek, Action tu)[] Liste =
    {
        ("Erster Start", .6f, ErsterStart), ("Alle Events", 12.5f, AlleEvents), ("Pause und Fokus", 1.1f, Pausen), ("Neustart", 6, Neustarts), ("Zurücksetzen", 13, Reset), ("Niederlagen", 4.6f, Niederlagen),
        ("Geist", 3.5f, GeistRunden), ("Spielstand", 1.8f, Spielstaende), ("Fehlende Strecke", 1.9f, Fehlt), ("Schalter", 15, Schalter), ("Regler", .7f, ReglerFenster), ("Programm-Probe", 8.3f, ProgrammProbe), ("Hub-Prüfung", .9f, HubLauf), ("Werkstatt", 18, Werkstatt), ("Mausklick", .1f, Mausklick), ("Rundgang", 45, Rundgang), ("Einstellungen", 5, JedeEinstellung),
    };

    public static void Einer(Action<bool, string> pruef, string name, Action tu)
    {
        Pruef = pruef;
        string ordner = Path.Combine(Path.GetTempPath(), $"mxtest-spieler-{System.Environment.ProcessId}");
        Application.persistentDataPath = ordner;
        Application.temporaryCachePath = Path.Combine(ordner, "probe");
        PlayerPrefs.alle.Clear();
        fehlt.Clear();
        if (Directory.Exists(ordner)) Directory.Delete(ordner, true);
        Directory.CreateDirectory(ordner);
        try { tu(); }
        catch (Exception e) { Pruef(false, $"{name}: {e.GetType().Name} {e.Message} {e.StackTrace?.Split('\n').FirstOrDefault(z => z.Contains("Motocross") || z.Contains("Mx."))?.Trim()}"); }
        if (Directory.Exists(ordner)) Directory.Delete(ordner, true);
    }

    // ---------- Handgriffe ----------
    static Menue.Seite Seite => M.seite;
    static bool ImMenue => Feld<bool>("imMenue");
    static void Fahrer(Func<Fahrwerk, Func<Steuer>> wer) { var denk = wer(B); Setze("eingriff", (Func<Steuer, Steuer>)(_ => denk())); }
    static void Sauber() => Fahrer(b => new Bot(b).Denk);
    static void Steht() => Fahrer(_ => () => new Steuer { gas = -1 });
    /// Bis die Bedingung gilt, höchstens sek Sekunden Spielzeit
    static bool Bis(Func<bool> fertig, float sek)
    {
        for (int i = 0; i < sek * 60; i++) { if (fertig()) return true; Bild(); }
        return fertig();
    }
    /// Von irgendeiner Menüseite aus mit Tasten dieses Event auf dieser Stufe starten
    static void Waehle(string id, int stufe)
    {
        while (Seite != Menue.Seite.Start) Tipp(Key.Escape);
        if (Kampf.Bedienung.MitMaus) Tipp(Key.UpArrow); // nach Klicks zeigt die erste Taste nur die Auswahl
        Tipp(Key.Enter);
        for (int i = 0; i < 6; i++) Tipp(Key.UpArrow);
        for (int i = 0; i < 3; i++) Tipp(Key.LeftArrow);
        for (int i = 0; i < stufe; i++) Tipp(Key.RightArrow);
        for (int i = Kampagne.Nummer(Kampagne.Finde(id)); i > 0; i--) Tipp(Key.DownArrow);
        Tipp(Key.Enter);
        Bilder(10);
    }
    static void AllesOffen()
    {
        var s = new Spielstand();
        foreach (var l in Kampagne.Alle) s.Melde(l, 0, new Ergebnis { geschafft = true, zeit = 999 }, new Wertung { sterne = 1, punkte = 1 });
        PlayerPrefs.SetString("mx2-karriere", s.AlsText());
    }

    // ---------- Abläufe ----------
    static void ErsterStart()
    {
        Buehne.Starte();
        Bilder(3);
        Pruef(ImMenue && Seite == Menue.Seite.Start && Buehne.Steht("Sechs Events"), "Erster Start: Startseite ohne Fortschritt");
        Tipp(Key.Enter);
        Pruef(Seite == Menue.Seite.Karriere && Buehne.Steht("Erst K.O. in der Grube schaffen"), "Enter öffnet die Karriere, gesperrte Events nennen den Grund");
        Tipp(Key.Enter);
        Pruef(!ImMenue && R?.lauf.id == "gipfel" && R.stufe == 1 && R.phase == Phase.Start && R.feld.alle.Count == 4, "Enter startet das erste Event auf Amateur");
        Bis(() => R.phase == Phase.Fahrt, 4);
        var ton = Feld<RennKlang>("toene");
        Pruef(ton.ampel == 3 && ton.los == 1 && Feld<Startgatter>("gatter").offen, "Ampel zählt drei Mal, dann fällt das Gatter");
        Halte(Key.W);
        Sekunden(2);
        Halte();
        Pruef(B.tempo > 20, $"Gas auf W: nach 2 s {B.tempo * 3.6f:0} km/h");
    }

    /// Jedes Event auf jeder Stufe über das Menü, mit Szenenwechsel, bis zur Ergebnisseite
    static void AlleEvents()
    {
        AllesOffen();
        Buehne.Starte();
        Bilder(3);
        foreach (var l in Kampagne.Alle) for (int stufe = 0; stufe < 3; stufe++)
        {
            Waehle(l.id, stufe);
            bool da = R?.lauf.id == l.id && R.stufe == stufe && B.T.id == l.strecke && Strecken.Aktiv == l.strecke;
            Sauber();
            bool fertig = da && Bis(() => Seite == Menue.Seite.Ergebnis, 420);
            var e = R?.ergebnis;
            string wie = e == null ? "kein Ergebnis" : $"{(e.geschafft ? "geschafft" : e.grund)}, Platz {e.platz}/{e.gesamt}, {e.zeit:0.0} s";
            Pruef(da && fertig && (!e.geschafft || Gespeichert.Von(l).stufe >= stufe), $"{l.name}, {Kampagne.Stufen[stufe].name}: {wie}");
            if (R?.feld == null || e == null) continue;
            var liste = R.Rangliste();
            if (liste.FindIndex(x => x.rivale == null) != e.platz - 1) Pruef(false, $"  Rangliste passt nicht zu Platz {e.platz}");
        }
        Pruef(Basis.Hub.HubWerte.Hoerer == 1, $"Nach {szenen} Szenen hört nur noch das laufende Spiel auf die Regler");

        // Nächstes Event direkt aus dem Ergebnis, mit Szenenwechsel
        Waehle("gipfel", 0);
        Sauber();
        Bis(() => Seite == Menue.Seite.Ergebnis, 420);
        Bilder(2);
        Tipp(Key.Enter);
        Bilder(10);
        Pruef(R?.lauf.id == "grube" && B.T.id == "grube" && R.phase == Phase.Start && Feld<bool>("gemeldet") == false, "„Nächstes Event“ führt aus der Waldheide in die Grube");
    }

    static void Pausen()
    {
        Buehne.Starte();
        Bilder(3);
        void Verlust(bool da) { Ruf("OnApplicationFocus", da); Bild(); }
        Verlust(false);
        Pruef(Seite == Menue.Seite.Start, "Fokus weg im Menü ändert nichts");
        Waehle("gipfel", 0);
        void Probe(string wann)
        {
            var (phase, ampel, zeit, prog, ziel) = (R.phase, R.ampel, R.zeit, B.prog, R.seitZiel);
            Verlust(false);
            bool halt = Seite == Menue.Seite.Pause;
            if (!halt) Tipp(Key.Escape);
            (phase, ampel, zeit, prog, ziel) = (R.phase, R.ampel, R.zeit, B.prog, R.seitZiel);
            Sekunden(5);
            Verlust(true);
            bool steht = Seite == Menue.Seite.Pause && (phase, ampel, zeit, prog, ziel) == (R.phase, R.ampel, R.zeit, B.prog, R.seitZiel);
            Tipp(Key.Enter);
            Sekunden(.2f);
            bool weiter = Seite == Menue.Seite.Keine && (R.ampel, R.zeit, R.seitZiel) != (ampel, zeit, ziel);
            Pruef(halt && steht && weiter, $"Fenster gewechselt {wann}: Pause {(halt ? "ja" : "NEIN")}, hält an {(steht ? "ja" : "NEIN")}, „Weiter“ geht {(weiter ? "ja" : "NEIN")}");
        }
        Sauber();
        Probe("bei der Ampel");
        Bis(() => R.zeit > 8, 20);
        Probe("in der Fahrt");
        B.Stuerzen("schief");
        Bilder(5);
        Probe("im Sturz");
        Bis(() => R.phase == Phase.Ziel, 420);
        Bilder(10);
        Probe("nach dem Ziel");
        Pruef(Bis(() => Seite == Menue.Seite.Ergebnis, 5), "Danach kommt trotzdem das Ergebnis");
        Verlust(false);
        Pruef(Seite == Menue.Seite.Ergebnis, "Fokus weg im Ergebnis ändert nichts");

        Waehle("lawine", 0);
        Sauber();
        Sekunden(1);
        Probe("beim Blick auf die Sturmfront");
        // Pause mitten in der Fahrt, ins Menü und ein anderes Event
        Bis(() => R.zeit > 5, 10);
        Tipp(Key.Escape, Key.DownArrow, Key.DownArrow, Key.DownArrow, Key.Enter);
        Pruef(ImMenue && Seite == Menue.Seite.Karriere && Gespeichert.Von(Kampagne.Finde("lawine")).sterne == 0, "Aus der Pause ins Menü: abgebrochen, nichts gewertet");
    }

    static void Neustarts()
    {
        AllesOffen();
        Buehne.Starte();
        Bilder(3);
        void Neu(string id, Func<bool> wann, string text, Action wie)
        {
            Waehle(id, 1);
            Sauber();
            bool da = Bis(wann, 420);
            wie();
            var b = B;
            Pruef(da && Seite == Menue.Seite.Keine && R.phase == Phase.Start && R.zeit == 0 && R.ergebnis == null && b.sturz <= 0 && b.sturzDauer == 1.5f && b.runde == 1 && b.stuerze == 0
                && (R.feld == null || R.feld.alle.All(r => !r.raus && !r.weg && !r.imZiel && Mathf.Abs(r.b.prog - b.prog) < 1)), text);
            Bis(() => R.phase == Phase.Fahrt, 5);
            Bis(() => R.zeit > 6, 8);
            Pruef(B.prog > R.T.Start + 40, "  und danach fährt es sich normal weiter");
        }
        Neu("gipfel", () => R.zeit > 30, "N mitten im Rennen: alles auf Anfang", () => Tipp(Key.N));
        Neu("ko", () => R.feld.alle.Any(r => r.weg), "Neu starten aus der Pause im K.O., nachdem einer raus ist", () => Tipp(Key.Escape, Key.DownArrow, Key.Enter));
        Neu("lawine", () => { if (R.zeit > 3) Steht(); return R.phase == Phase.Ziel; }, "N gleich nachdem die Sturmfront einen erwischt hat", () => { Sauber(); Tipp(Key.N); });
        Neu("gipfel", () => Seite == Menue.Seite.Ergebnis, "N auf der Ergebnisseite", () => Tipp(Key.N));
        Neu("gipfel", () => { if (R.zeit > 5 && B.sturz <= 0 && B.stuerze == 0) B.Stuerzen("schief"); return B.sturz > 0; }, "N im Sturz", () => Tipp(Key.N));
    }

    /// R soll helfen, wenn man festhängt, aber nie schneller sein als fahren
    static void Reset()
    {
        AllesOffen();
        foreach (string id in new[] { "gipfel", "grube", "wald" })
        {
            float Lauf(int art)
            {
                Buehne.Starte("-event", id, "-stufe", "0");
                Bilder(10);
                Sauber();
                if (art == 1) { Sekunden(1); Tipp(Key.R); }
                Bis(() => R.phase == Phase.Fahrt, 5);
                if (art == 1) Tipp(Key.R);
                var schon = new HashSet<(int, string)>();
                for (int i = 0; i < 60 * 200 && B.runde == 1; i++)
                {
                    var f = art == 2 ? B.T.teile.Find(f => f.v0 > 0 && f.s > B.s && f.s - B.s < 28) : null;
                    if (f != null && schon.Add((B.runde, f.name))) Halte(Key.R); else Halte();
                    Bild();
                }
                Halte();
                return B.letzteRunde;
            }
            float ohne = Lauf(0), start = Lauf(1), sprung = Lauf(2);
            Pruef(start > ohne - .1f, $"{id}: R bei der Ampel und beim Start bringt nichts ({start - ohne:+0.0;-0.0} s)");
            Pruef(sprung > ohne - .1f, $"{id}: R vor jedem Sprung bringt nichts ({sprung - ohne:+0.0;-0.0} s je Runde)");
        }
        // Weit draußen im Wald: R bringt einen zurück auf die Bahn
        Buehne.Starte("-strecke", "heide");
        Bilder(5);
        Bis(() => R.phase == Phase.Fahrt, 5);
        Sekunden(3);
        B.x = B.T.x0 + 5;
        B.z = B.T.z0 + 5;
        Bilder(5);
        Tipp(Key.R);
        Pruef(B.T.lat[B.T.Zelle(B.x, B.z)] < 2, "R holt auch vom Kartenrand zurück auf die Bahn");
        // Sturz mitten im Feld: aufstehen, ohne sofort wieder umgefahren zu werden
        Buehne.Starte("-event", "gipfel", "-stufe", "2");
        Bilder(5);
        Sauber();
        for (int k = 1; k <= 4; k++) { Bis(() => R.zeit > k * 15, 60); B.Stuerzen("schief"); Bild(); Bis(() => B.sturz <= 0, 5); }
        Sekunden(10);
        Pruef(B.stuerze == 4, $"Vier Stürze im Feld lösen keinen weiteren aus (sind {B.stuerze})");
    }

    static void Niederlagen()
    {
        AllesOffen();
        Buehne.Starte();
        Bilder(3);
        foreach (string id in new[] { "ko", "lawine" })
        {
            Waehle(id, 1);
            Steht();
            Bis(() => Seite == Menue.Seite.Ergebnis, 300);
            Bilder(2);
            Pruef(R.ergebnis is { geschafft: false } && !Buehne.Steht("Nächstes Event") && Buehne.Steht("Noch einmal") && Gespeichert.Von(R.lauf).punkte == 1, $"{R.lauf.name} verloren: Ergebnis „{R.ergebnis?.grund}“, nichts gewertet");
            Tipp(Key.Enter);
            Sauber();
            Bis(() => R.zeit > 3, 8);
            Pruef(R.phase == Phase.Fahrt && B.tempo > 10, "  Enter startet denselben Lauf neu, der Fahrer steht wieder");
        }
        // Abgehängt im Rennen: der Letzte kommt trotzdem ins Ziel und bekommt sein Ergebnis
        Waehle("gipfel", 2);
        var bot = new Bot(B);
        Setze("eingriff", (Func<Steuer, Steuer>)(_ => R.zeit < 90 ? new Steuer() : bot.Denk()));
        Bis(() => Seite == Menue.Seite.Ergebnis, 700);
        Pruef(R.ergebnis is { geschafft: true, platz: 5 } && R.Rangliste().Count(x => x.zeit == "noch unterwegs") == 0, $"Überrundet: als Letzter im Ziel nach {R.ergebnis?.zeit:0} s, alle Zeiten stehen in der Liste");
    }

    static void GeistRunden()
    {
        AllesOffen();
        Buehne.Starte();
        Bilder(3);
        Waehle("geist", 0);
        Fahrer(b => new Bot(b, true, 3).Denk);
        Bis(() => Seite == Menue.Seite.Ergebnis, 200);
        Pruef(R.ergebnis is { geschafft: true, geist: null } && File.Exists(Feld2("GeistDatei")), $"Erste Fahrt {R.ergebnis?.zeit:0.0} s wird gespeichert");
        Bild();
        Tipp(Key.N);
        Pruef(R.geist.Da && Feld<GeistFahrer>("geistFahrer") != null, "Noch einmal: der Geist fährt mit");
        // Zurückgesetzt: Der Abstand muss zu der Stelle passen, an der man wirklich ist
        Sauber();
        Bis(() => R.zeit > 30, 40);
        float vorher = R.geist.Abstand(B.prog, R.zeit), weg = B.prog;
        B.Stuerzen("schief");
        Bis(() => B.sturz <= 0, 4);
        Bilder(2);
        float verloren = R.geist.Abstand(B.prog, R.zeit) - vorher;
        Pruef(B.prog < weg - 5 ? verloren > 1.6f : verloren > 1, $"Nach einem Sturz ({B.prog - weg:0} m) zeigt der Abstand {verloren:0.0} s Verlust");
        // Aus einer anderen Szene zurück zur Geisterjagd: der Geist ist wieder da
        Waehle("lawine", 0);
        Waehle("geist", 0);
        Pruef(B.T.id == "wald" && R.geist.Da, "Nach zwei Szenenwechseln ist der Geist noch da");
        File.WriteAllText(Feld2("GeistDatei"), "kaputt");
        Tipp(Key.Escape, Key.DownArrow, Key.DownArrow, Key.DownArrow, Key.Enter);
        Waehle("geist", 0);
        Pruef(!R.geist.Da && R.phase == Phase.Start, "Kaputte Geist-Datei: es geht als erste Fahrt weiter");
    }
    static string Feld2(string eigenschaft) => (string)typeof(Motocross).GetProperty(eigenschaft, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(spiel);

    static void Spielstaende()
    {
        foreach (string alt in new[] { "quatsch;;:::", "mx1;7;gipfel:9:x:1:2;;;;wald", "mx0;1;gipfel:3:2600:2:200", "mx1;-4;gipfel:3:2147483647:2:1e30;grube:3:2147483647:2:-5" })
        {
            PlayerPrefs.alle.Clear();
            PlayerPrefs.SetString("mx2-karriere", alt);
            Buehne.Starte();
            Bilder(3);
            Tipp(Key.Enter);
            bool ok = M.stand.Punkte >= 0 && M.stand.stufe is >= 0 and <= 2;
            Tipp(Key.Enter);
            Pruef(ok && R?.lauf.id == "gipfel", $"Spielstand „{alt}“: Menü und erstes Event gehen");
        }
        // Stufe gewählt und im Menü beendet: beim nächsten Start noch da
        PlayerPrefs.alle.Clear();
        Buehne.Starte();
        Bilder(3);
        Tipp(Key.Enter, Key.RightArrow, Key.Escape, Key.DownArrow, Key.DownArrow, Key.DownArrow, Key.DownArrow, Key.DownArrow, Key.Enter);
        Pruef(beendet, "„Beenden“ auf der Startseite beendet das Spiel");
        Buehne.Starte();
        Pruef(M.stand.stufe == 2, "Die gewählte Stufe übersteht das Beenden");
    }

    static void Fehlt()
    {
        string grube = Strecken.Info("grube").szene, wald = Strecken.Info("wald").szene;
        fehlt.Add(wald);
        foreach (var schalter in new[] { new[] { "-strecke", "wald" }, new[] { "-event", "geist" } })
        {
            Buehne.Starte(schalter);
            Bilder(20);
            Pruef(ImMenue && Seite == Menue.Seite.Start, $"{string.Join(" ", schalter)} ohne diese Strecke im Programm: das Menü kommt statt eines Stillstands");
        }
        // Fehlt die Grube, darf der Waldkessel nicht für immer gesperrt bleiben
        fehlt.Clear();
        fehlt.Add(grube);
        Buehne.Starte();
        Bilder(3);
        Waehle("lawine", 0);
        Sauber();
        Bis(() => Seite == Menue.Seite.Ergebnis, 200);
        Bilder(2);
        Tipp(Key.Enter);
        Bilder(10);
        Pruef(R.lauf.id == "wald", "Ohne die Grube öffnet die Sturmfront den Waldkessel, „Nächstes Event“ führt dorthin");
    }

    static void Schalter()
    {
        // Mit -stufe gestartet, im Menü eine andere gewählt, Event auf einer anderen Strecke
        Buehne.Starte("-stufe", "0");
        Bilder(3);
        Waehle("grube", 2);
        Pruef(R?.stufe == 2 && B.T.id == "grube", $"-stufe 0, im Menü Profi gewählt: es wird {Kampagne.Stufen[R?.stufe ?? 0].name} gefahren");
        foreach (var l in Kampagne.Alle)
        {
            Buehne.Starte("-event", l.id, "-stufe", "2");
            Bilder(10);
            if (R?.lauf.id != l.id || R.stufe != 2) Pruef(false, $"-event {l.id} -stufe 2 startet {R?.lauf.id} auf Stufe {R?.stufe}");
        }
        Pruef(true, "-event und -stufe: alle sechs geprüft");
        foreach (string id in new[] { "heide", "grube", "wald" })
        {
            Buehne.Starte("-strecke", id);
            Bilder(10);
            if (R?.lauf.modus != Modus.Frei || B.T.id != id) Pruef(false, $"-strecke {id} startet nicht");
        }
        // Freies Fahren von dort beenden. Hier steht zwischen Neustart und Einstellungen noch die Werkstatt
        Tipp(Key.Escape, Key.DownArrow, Key.DownArrow, Key.DownArrow, Key.DownArrow, Key.Enter);
        Pruef(ImMenue && Seite == Menue.Seite.Frei, "-strecke: alle drei, aus dem freien Fahren zurück ins Menü");

        // Vorführung läuft allein, eine Taste übernimmt, danach zählt es für den Spieler
        Buehne.Starte("-vorfuehren", "-event", "grube", "-stufe", "0");
        Sekunden(8);
        bool faehrt = B.tempo > 15 && Feld<Bot>("bot") != null;
        Ruf("OnApplicationFocus", false);
        Bilder(2);
        faehrt &= Seite == Menue.Seite.Keine;
        Tipp(Key.W);
        Pruef(faehrt && Feld<Bot>("bot") == null && R.phase == Phase.Start && B.T.id == "grube", "-vorfuehren: Bot fährt auch ohne Fokus, eine Taste übernimmt");

        string datei = Path.Combine(Application.persistentDataPath, "messung.txt");
        foreach (var l in Kampagne.Alle)
        {
            if (File.Exists(datei)) File.Delete(datei);
            Buehne.Starte("-messen", datei, "-event", l.id, "-stufe", "1");
            Bis(() => beendet, 400);
            string t = File.Exists(datei) ? File.ReadAllText(datei) : "";
            if (!beendet || !t.EndsWith("auf " + l.strecke)) Pruef(false, $"-messen -event {l.id}: {t}");
        }
        Pruef(PlayerPrefs.GetString("mx2-karriere") == "" || Gespeichert.Punkte == 0, "-messen: alle sechs Events gemessen, beim Spieler nichts eingetragen");
        Buehne.Starte("-fotos", Path.Combine(Application.persistentDataPath, "bilder"), "-strecke", "wald");
        Bis(() => beendet, 60);
        Pruef(beendet && Directory.GetFiles(Path.Combine(Application.persistentDataPath, "bilder")).Length == 18, "-fotos auf dem Waldkessel: alle 18 Bilder");
    }

    static void ReglerFenster()
    {
        AllesOffen();
        Buehne.Starte();
        Bilder(3);
        Tipp(Key.Enter);
        Tipp(Key.F2);
        Bilder(3);
        // Erst die Maus auf eine Stelle, an der im Menü „Starten“ liegt und darüber das Reglerfenster
        if (Buehne.Steht("Alles auf Standard")) Bild(new Vector2(1500, orte["Starten"].y));
        Bilder(12);
        Pruef(ImMenue, "Regler offen: ein Klick ins Fenster startet kein Event darunter");
        Waehle("gipfel", 0);
        Sauber();
        Bis(() => R.zeit > 5, 10);
        Basis.Hub.HubWerte.Setze("motor.leistung", 80);
        Bild();
        Pruef(Mathf.Abs(B.B.leistung - 40) < .1f && R.feld.alle.All(r => r.b.B.leistung == B.B.leistung), "Regler im Hub wirkt sofort, auch für die Gegner");
        Basis.Hub.HubWerte.werte.Clear();
        Tipp(Key.C);
        Pruef(Feld<Kameramann>("kam").ego && PlayerPrefs.GetInt("mx2-ego") == 1, "C wechselt in die Ego-Sicht und merkt sie sich");
        Tipp(Key.F2, Key.Escape);
        Pruef(Seite == Menue.Seite.Pause && !Feld<bool>("regler"), "Esc schließt die Regler und hält an");

        // Pause → Einstellungen: ändern, umbelegen, zurück. Alles bleibt gespeichert
        Tipp(Key.DownArrow, Key.DownArrow, Key.Enter);
        float zeit = R.zeit;
        Tipp(Key.E); // offen war noch die Physik von F2
        Pruef(Seite == Menue.Seite.Einstellungen && !ImMenue && Buehne.Steht("Bildgüte") && Buehne.Steht("Standard wiederherstellen"), "Pause: „Einstellungen“ öffnet die Seite, E blättert vom letzten Reiter zum ersten");
        Guete.Waehle(Guete.Wahl.Schoen);
        Tipp(Key.DownArrow, Key.RightArrow); // Zeile zwei: Bildgüte
        Pruef(Guete.Gewaehlt == Guete.Wahl.Ausgewogen, $"Pfeil rechts stellt die Bildgüte weiter: {Guete.Gewaehlt}");
        Tipp(Key.E, Key.RightArrow);
        Tipp(Key.LeftArrow, Key.LeftArrow);
        Pruef(Buehne.Steht("Umgebung und Publikum"), "E blättert zum Ton");
        foreach (var r in Enumerable.Range(0, 5)) Tipp(Key.E);
        Pruef(Buehne.Steht("Leistung") && !Buehne.Steht("Landehilfe"), "Physik zeigt die Regler");
        for (int i = 0; i < 3; i++) Tipp(Key.Q);
        Buehne.Klick("Trick in der Luft");
        Pruef(M.NimmtTaste, "Klick auf eine Zeile wartet auf die neue Taste");
        Tipp(Key.R);
        Pruef(Eingabe.Taste(Aktion.Trick) == Key.R && Eingabe.Taste(Aktion.Zuruecksetzen) == Key.E && Buehne.Steht("lag schon auf"), "Doppelte Belegung wird gemeldet und getauscht");
        Buehne.Klick("Trick in der Luft");
        Tipp(Key.T);
        Pruef(Eingabe.Taste(Aktion.Trick) == Key.R && Buehne.Steht("fest vergeben"), "Feste Tasten bleiben fest");
        Buehne.Klick("Standard wiederherstellen");
        Pruef(Eingabe.Taste(Aktion.Trick) == Key.E && !PlayerPrefs.HasKey("mx2-taste-Trick"), "„Standard wiederherstellen“ stellt die Tasten zurück");
        Mx.Einstellungen.Motor.Setze(.5f);
        Mx.Einstellungen.Umgebung.Setze(.25f);
        Mx.Einstellungen.Effekte.Setze(0);
        Pruef(Feld<Motorklang>("klang").regler == .5f && Feld<Umgebungsklang>("umgebung").regler == .25f && Feld<RennKlang>("toene").regler == 0, "Die Lautstärken kommen sofort bei den Klängen an");
        Tipp(Key.Escape);
        Pruef(Seite == Menue.Seite.Pause && R.zeit == zeit, "Esc führt zurück in die Pause, das Rennen stand still");
        Tipp(Key.DownArrow); // die nächste Prüfung beginnt wieder mit Tasten
    }

    static void ProgrammProbe()
    {
        string bild = Path.Combine(Application.persistentDataPath, "probe.png");
        Buehne.Starte("-probe", bild);
        Bis(() => beendet, 200);
        string datei = Path.ChangeExtension(bild, ".txt");
        var zeilen = File.Exists(datei) ? File.ReadAllLines(datei) : Array.Empty<string>();
        Pruef(beendet && zeilen.Length > 20 && zeilen.All(z => z.StartsWith("PROBE ok")), $"-probe läuft durch, {zeilen.Length} Zeilen, {bilder.Count} Bilder" + string.Concat(zeilen.Where(z => !z.StartsWith("PROBE ok")).Select(z => "\n          " + z)));
        Pruef(!PlayerPrefs.HasKey("mx2-karriere"), "-probe rührt den Spielstand nicht an");
        Buehne.Starte("-menue", bild);
        Bis(() => beendet, 60);
        Pruef(beendet && bilder.Count == 9, $"-menue macht {bilder.Count} Bilder");
    }

    static void HubLauf()
    {
        Basis.Hub.HubPruefung.Aktiv = true;
        Buehne.Starte();
        Sekunden(12);
        bool faehrt = !ImMenue && B.prog > 150 && Buehne.Steht("km/h");
        Ruf("OnApplicationFocus", false);
        Bild();
        faehrt &= Seite == Menue.Seite.Keine;
        Basis.Hub.HubPruefung.FotoLaeuft = true;
        Jetzt();
        bool frei = schrift.Count == 0;
        Basis.Hub.HubPruefung.Aktiv = Basis.Hub.HubPruefung.FotoLaeuft = false;
        Pruef(faehrt && !PlayerPrefs.HasKey("mx2-karriere"), "Hub-Prüfung: fährt von selbst, auch ohne Fokus, speichert nichts");
        Pruef(frei, "Hub-Prüfung: Auf den Bildern der Foto-Punkte liegt keine Anzeige");
    }
}
