using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mx;
using UnityEngine;
using UnityEngine.InputSystem;
using static Buehne;

/// Die Werkstatt mit Tastatur, Controller und Maus: alle Reiter, Pakete, Teile, Outfits, Speichern, Neustart, Losfahren
static partial class Ablaeufe
{
    static void Knopf(params string[] namen)
    {
        foreach (string n in namen)
        {
            Gamepad.current.unten = new HashSet<string> { n };
            Bilder(2);
            Gamepad.current.unten.Clear();
            Bilder(2);
        }
    }
    static Menue.Reiter Blatt => M.reiter;
    static Aufbau Auf(string bike) => Gespeichert.AufbauVon(Bikes.Finde(bike));

    static void Werkstatt()
    {
        Buehne.Starte();
        Bilder(3);
        Pruef(Buehne.Steht("Tuning: Serie") && Buehne.Steht("Outfit: Werksfahrer"), "Startseite zeigt klein, was gewählt ist");
        Pruef(ReferenceEquals(B.B, Feld<MotorradWerte>("werte")), "450er in Serie fährt genau die Werte der Regler");

        // Tastatur: Bike
        Tipp(Key.G);
        Pruef(Seite == Menue.Seite.Garage && Blatt == Menue.Reiter.Bike, "G öffnet die Werkstatt beim Reiter Bike");
        Tipp(Key.UpArrow);
        Pruef(M.vorschau.id == "luchs" && M.bike.id == "donner", "Pfeil hoch zeigt den Luchs, eingebaut bleibt der Donner");
        Tipp(Key.Enter);
        Pruef(M.bike.id == "luchs" && Seite == Menue.Seite.Garage && PlayerPrefs.GetString("mx2-bike") == "luchs", "Enter nimmt den Luchs und bleibt in der Werkstatt");
        Tipp(Key.DownArrow, Key.Enter);

        // Tastatur: Pakete und Teile
        Tipp(Key.E);
        Pruef(Blatt == Menue.Reiter.Tuning && M.Gezeigt.Serie && Buehne.Steht("Paket Serie"), "E blättert zum Tuning und fängt auf dem eingebauten Paket an");
        float spitze = B.B.spitze;
        Tipp(Key.RightArrow);
        Bilder(12);
        Pruef(M.Gezeigt.Paket()?.id == "tempo" && Auf("donner").Serie && B.B.spitze == spitze, "Paket Tempo ansehen: am Bike zu sehen, aber noch nicht eingebaut");
        Tipp(Key.Enter);
        Pruef(Auf("donner").Paket()?.id == "tempo" && B.B.spitze > spitze, $"Enter baut Tempo ein und speichert: Spitze {spitze * 3.6f:0} → {B.B.spitze * 3.6f:0} km/h");
        Tipp(Key.LeftArrow);
        Tipp(Key.DownArrow, Key.DownArrow);
        Bilder(12);
        Pruef(M.Blickt == Blick.Motor && M.Gezeigt.Hol(Steck.Motor).Serie, "Zwei runter steht man auf dem Motor in Serie, die Kamera schaut hin");
        for (int i = 0; i < 6; i++) Tipp(Key.RightArrow);
        Bilder(12);
        Pruef(M.Gezeigt.Hol(Steck.Motor).id == "werks", "Rechts bis zum Anschlag: Werksmotor, nicht in eine andere Zeile");
        var orte = new[] { Blick.Auspuff, Blick.Kette, Blick.Fahrwerk, Blick.Reifen, Blick.Bremse, Blick.Lenker, Blick.Schutz };
        for (int i = 0; i < 3; i++) Tipp(Key.LeftArrow);
        bool alle = true;
        foreach (var o in orte) { Tipp(Key.DownArrow); Bilder(12); alle &= M.Blickt == o; }
        Pruef(alle, "Runter durch alle acht Steckplätze, jedes Mal schaut die Kamera an die richtige Stelle");
        Tipp(Key.RightArrow, Key.Enter);
        Pruef(Auf("donner").Hol(Steck.Schutz).id == "handschutz" && Auf("donner").Hol(Steck.Motor).id == "drehzahl" && Buehne.Steht("Eigener Aufbau"), "Handschutz dazu: eigener Aufbau, der Rest vom Paket bleibt");
        Tipp(Key.DownArrow, Key.Enter);
        Pruef(Seite == Menue.Seite.Start && Buehne.Steht("Tuning: Eigener Aufbau"), "Runter und Enter: Zurück zur Startseite, dort steht der Aufbau");

        // Je Bike ein eigener Aufbau, Volt ohne Auspuff
        PlayerPrefs.SetString("mx2-bike", "volt");
        Buehne.Starte();
        Bilder(3);
        Pruef(M.bike.id == "volt" && Auf("volt").Serie && Auf("donner").Hol(Steck.Schutz).id == "handschutz", "Neu gestartet: Volt in Serie, der Donner behält seinen Umbau");
        Tipp(Key.G, Key.E);
        Pruef(Buehne.Steht("Ein Elektromotor braucht keinen"), "Volt E: kein Auspuff zur Auswahl");
        Tipp(Key.DownArrow, Key.DownArrow, Key.DownArrow);
        Bilder(12);
        Pruef(M.Blickt == Blick.Kette, "Die leere Zeile wird übersprungen");
        Tipp(Key.Escape);

        // Controller
        InputSystem.AddDevice<Gamepad>();
        Bilder(2);
        Knopf("north", "rb", "rb");
        Pruef(Blatt == Menue.Reiter.Outfit && M.Blickt == Blick.Fahrer, "Y öffnet, RB blättert zweimal bis Outfit, der Fahrer ist zu sehen");
        Knopf("dpad.right");
        Bilder(12);
        Pruef(M.GezeigtesOutfit.id == "enduro" && Gespeichert.outfit == "", "Steuerkreuz rechts zeigt das nächste Outfit, angezogen ist es noch nicht");
        Knopf("south");
        Pruef(Gespeichert.outfit == "enduro" && M.GezeigtesOutfit.id == "enduro", "A zieht es an und speichert");
        Knopf("rb");
        Pruef(Blatt == Menue.Reiter.Bike, "RB nach dem letzten Reiter beginnt wieder vorn");
        Knopf("lb", "lb", "dpad.right", "dpad.right", "south");
        Pruef(Auf("volt").Paket()?.id == "wendig", "LB zurück zum Tuning, zweimal rechts, A baut Wendig ein");
        Gamepad.current.leftStick.wert = new Vector2(0, -1);
        Bilder(2);
        Gamepad.current.leftStick.wert = default;
        Bilder(14);
        Pruef(M.Gezeigt.Paket()?.id == "freeride", "Linker Stick geht auch durch die Felder");
        Knopf("east");
        Pruef(Seite == Menue.Seite.Start && M.Gezeigt.Paket()?.id == "wendig", "B geht zurück, das nur Angesehene ist wieder weg");

        // Maus: Klick auf Reiter und Teil, Ziehen dreht
        Tipp(Key.G);
        Buehne.Steht("");
        Klick("Tuning");
        Buehne.Steht("");
        Klick("Hartboden");
        Pruef(Blatt == Menue.Reiter.Tuning && Auf("volt").Hol(Steck.Reifen).id == "hart", "Klick auf den Reiter und auf ein Teil baut es ein");
        Zieh(new Vector2(1500, 500), new Vector2(1600, 500));
        Pruef(M.gezogen > 20, $"Ziehen neben der Tafel dreht die Ansicht um {M.gezogen:0} Grad");
        M.gezogen = 0;
        Zieh(new Vector2(500, 1060), new Vector2(700, 1060));
        Pruef(M.gezogen == 0, "Ziehen auf der Tafel dreht nichts");
        Klick("Zurück");
        Pruef(Seite == Menue.Seite.Start, "Klick auf Zurück");

        // Freie Fahrt: aus der Pause umbauen, gilt sofort
        PlayerPrefs.alle.Clear();
        Buehne.Starte("-strecke", "heide");
        Bis(() => R.phase == Phase.Fahrt, 5);
        Tipp(Key.Escape);
        float vorher = B.B.leistung, weg = B.prog;
        Tipp(Key.G, Key.E);
        Pruef(Seite == Menue.Seite.Garage && Blatt == Menue.Reiter.Tuning, "Freie Fahrt: G in der Pause öffnet die Werkstatt");
        for (int i = 0; i < 3; i++) Tipp(Key.UpArrow);
        Buehne.Steht("");
        Klick("Rennstrecke");
        Tipp(Key.Escape);
        Pruef(Seite == Menue.Seite.Pause && B.B.leistung > vorher && B.prog == weg, "Umgebaut in der Pause: gilt sofort, das Bike steht noch, wo es war");
        Tipp(Key.Escape);
        Halte(Key.W);
        Sekunden(2);
        Halte();
        Pruef(Seite == Menue.Seite.Keine && B.tempo > 10, $"Weiterfahren mit neuem Aufbau: nach 2 s {B.tempo * 3.6f:0} km/h");

        // Im Rennen gibt es keinen Umbau
        AllesOffen();
        Buehne.Starte();
        Bilder(3);
        Waehle("gipfel", 0);
        Tipp(Key.Escape, Key.G);
        Pruef(Seite == Menue.Seite.Pause && !Buehne.Steht("Werkstatt"), $"Im Rennen bleibt die Werkstatt zu ({Seite})");

        foreach (var info in Strecken.Szenen)
        {
            var T = new Strecke(info.id);
            var platz = Stellplatz.Suche(T, new Bewuchs(T).Hindernisse().ToList());
            if (T.frei) { Pruef(platz == null, $"{info.name}: kein Fahrerlager, die Werkstatt steht am Start"); continue; }
            Pruef(platz is { } p && Mathf.Abs(p.neig) < .15f && Mathf.Abs(p.kipp) < .15f,
                platz is { } q ? $"{info.name}: Werkstatt vor einem Zelt, {q.frei:0.0} m frei, Gefälle {q.neig * Mathf.Rad2Deg:0.0}° und {q.kipp * Mathf.Rad2Deg:0.0}°" : $"{info.name}: kein Platz");
        }

        foreach (float breit in new[] { 1920f, 1440 }) { Enge(breit, 1040, Seiten); Enge(breit, 9999, Menueseiten); }
    }
    static void Zieh(Vector2 von, Vector2 nach)
    {
        var e = Event.current;
        foreach (var (art, ort) in new[] { (EventType.MouseDown, von), (EventType.MouseDrag, nach), (EventType.MouseUp, nach) })
        {
            e.type = art;
            e.mousePosition = ort;
            Ruf("OnGUI");
        }
    }

    /// Alle Zustände der drei Reiter: Schrift darf andere Schrift nicht berühren und muss auf der Tafel bleiben
    static void Enge(float breit, float rechts, Action<float, Action<string>> seitenVon)
    {
        var funde = new List<string>();
        int seiten = 0;
        void Schau(string wo)
        {
            Jetzt();
            seiten++;
            var t = Malbuch.texte;
            for (int i = 0; i < t.Count; i++)
            {
                var a = t[i].ort;
                if (a.x < 0 || a.xMax > Mathf.Min(rechts, Kampf.Zeichner.B) || a.yMax > 1080) funde.Add($"{wo}: „{t[i].text}“ ragt hinaus");
                for (int j = 0; j < i; j++)
                {
                    var b = t[j].ort;
                    if (a.x < b.xMax && b.x < a.xMax && a.y < b.yMax && b.y < a.yMax) funde.Add($"{wo}: „{t[i].text}“ auf „{t[j].text}“");
                }
            }
        }
        seitenVon(breit, Schau);
        Pruef(funde.Count == 0, $"{breit:0} breit: {seiten} Ansichten ohne Überlappung" + string.Concat(funde.Distinct().Take(12).Select(f => "\n          " + f)));
    }
    /// Karriere, Freies Fahren, Pause und Ergebnis, am Anfang und mit vollem Spielstand
    static void Menueseiten(float breit, Action<string> schau)
    {
        Kampf.Zeichner.B = breit;
        Malbuch.blatt = new();
        try
        {
            foreach (bool voll in new[] { false, true })
            {
                PlayerPrefs.alle.Clear();
                if (voll)
                {
                    var s = new Spielstand();
                    foreach (var l in Kampagne.Alle) s.Melde(l, 2, new Ergebnis { geschafft = true, zeit = 134.56f }, new Wertung { sterne = 2, punkte = 12345 });
                    PlayerPrefs.SetString("mx2-karriere", s.AlsText());
                }
                string art = voll ? "voll" : "neu";
                Buehne.Starte();
                Bilder(3);
                foreach (var l in Kampagne.Alle) StreckenBild.Hol(l.strecke);
                System.Threading.Thread.Sleep(1500);
                Tipp(Key.Enter);
                for (int i = 0; i < Kampagne.Alle.Length; i++) { Sekunden(.5f); schau($"karriere-{art}-{i}"); Tipp(Key.DownArrow); }
                Sekunden(.3f);
                schau($"karriere-{art}-zurueck");
                Tipp(Key.Escape, Key.DownArrow, Key.DownArrow, Key.Enter);
                for (int i = 0; i < Strecken.Alle.Length; i++) { Sekunden(.5f); schau($"frei-{art}-{i}"); Tipp(Key.DownArrow); }
                foreach (string wo in new[] { "heide", Strecken.Park.id })
                {
                    Buehne.Starte("-strecke", wo);
                    Bis(() => R?.phase == Phase.Fahrt, 8);
                    Tipp(Key.Escape);
                    Sekunden(.5f);
                    schau($"pause-{art}-{wo}");
                }
                Buehne.Starte();
                Bilder(3);
                foreach (var l in voll ? Kampagne.Alle : new[] { Kampagne.Alle[0] })
                {
                    Waehle(l.id, 1);
                    Bis(() => R?.phase == Phase.Fahrt, 8);
                    Tipp(Key.Escape);
                    Sekunden(.5f);
                    schau($"pause-{art}-{l.id}");
                    Tipp(Key.Escape);
                    if (R.lauf.modus != Modus.Front) R.Ende(voll, "Test"); else R.Ende(true, "Test");
                    Bis(() => Seite == Menue.Seite.Ergebnis, 20);
                    Sekunden(2);
                    schau($"ergebnis-{art}-{l.id}");
                }
            }
        }
        finally { Kampf.Zeichner.B = 1920; Malbuch.blatt = null; }
    }
    /// Geht durch jeden Zustand der Werkstatt
    static void Seiten(float breit, Action<string> schau)
    {
        Kampf.Zeichner.B = breit;
        Malbuch.blatt = new();
        try
        {
            PlayerPrefs.alle.Clear();
            Buehne.Starte();
            Bilder(3);
            foreach (var b in new[] { "donner", "volt" })
            {
                Buehne.Feld<Menue>("menue").NimmBike(Bikes.Finde(b));
                Tipp(Key.G);
                for (int i = 0; i < 5; i++) Tipp(Key.UpArrow);
                for (int i = 0; i < Bikes.Alle.Length; i++) { Sekunden(.4f); schau($"bike-{b}-{i}"); Tipp(Key.DownArrow); }
                Tipp(Key.E);
                for (int i = 0; i < 6; i++) { Sekunden(.4f); schau($"tuning-{b}-paket-{i}"); Tipp(i == 2 ? Key.DownArrow : Key.RightArrow); if (i == 2) Tipp(Key.LeftArrow, Key.LeftArrow); }
                for (int k = 0; k < 3; k++) Tipp(Key.LeftArrow);
                foreach (Steck s in Enum.GetValues(typeof(Steck)))
                {
                    int n = Tuning.Fuer(s, Bikes.Finde(b)).Length;
                    if (n < 2) continue;
                    Tipp(Key.DownArrow);
                    for (int i = 0; i < n; i++) { Sekunden(.4f); schau($"tuning-{b}-{s}-{i}"); if (i < n - 1) Tipp(Key.RightArrow); }
                    for (int i = 1; i < n; i++) Tipp(Key.LeftArrow);
                }
                Tipp(Key.E);
                for (int i = 0; i < Outfits.Alle.Length; i++) { Sekunden(.4f); schau($"outfit-{b}-{i}"); Tipp(i % 2 == 0 ? Key.RightArrow : Key.DownArrow); if (i % 2 == 1) Tipp(Key.LeftArrow); }
                Tipp(Key.Escape);
            }
        }
        finally { Kampf.Zeichner.B = 1920; Malbuch.blatt = null; }
    }
    /// Schreibt jede Ansicht als Liste für malen.py
    public static void Zeichnungen(string ordner)
    {
        Directory.CreateDirectory(ordner);
        Pruef = (_, _) => { };
        Einer(Pruef, "Bilder", () =>
        {
            foreach (var info in Strecken.Szenen)
        {
            var T = new Strecke(info.id);
            var platz = Stellplatz.Suche(T, new Bewuchs(T).Hindernisse().ToList());
            if (T.frei) { Pruef(platz == null, $"{info.name}: kein Fahrerlager, die Werkstatt steht am Start"); continue; }
            Pruef(platz is { } p && Mathf.Abs(p.neig) < .15f && Mathf.Abs(p.kipp) < .15f,
                platz is { } q ? $"{info.name}: Werkstatt vor einem Zelt, {q.frei:0.0} m frei, Gefälle {q.neig * Mathf.Rad2Deg:0.0}° und {q.kipp * Mathf.Rad2Deg:0.0}°" : $"{info.name}: kein Platz");
        }

        foreach (float breit in new[] { 1920f, 1440 })
            foreach (Action<float, Action<string>> alle in new Action<float, Action<string>>[] { Menueseiten, Seiten })
                alle(breit, wo => { Jetzt(); File.WriteAllText(Path.Combine(ordner, $"{wo}-{breit:0}.txt"), Malbuch.blatt.ToString()); });
            Malbuch.blatt = new();
            Buehne.Starte();
            Sekunden(1);
            Jetzt();
            File.WriteAllText(Path.Combine(ordner, "start-1920.txt"), Malbuch.blatt.ToString());
            Malbuch.blatt = null;
        });
    }
}
