using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mx;
using UnityEngine;
using UnityEngine.InputSystem;
using static Buehne;

/// Jede Seite einmal ansehen: Menü, Einstellungen, Werkstatt, Pause, Ergebnis, Laden und die Anzeige beim Fahren, in allen üblichen Bildschirmgrößen.
/// Als Prüfung sucht der Rundgang Schrift, die sich berührt oder hinausragt. „bilder <ordner>“ schreibt jede Ansicht für malen.py auf
static partial class Ablaeufe
{
    static readonly (int b, int h)[] SCHIRME = { (1920, 1080), (2560, 1440), (1920, 1200), (1280, 720) };

    /// Gerechnet wird in Einheiten (1080 hoch): 2560 × 1440 und 1280 × 720 sind darin so breit wie 1920 × 1080, dazu 16:10 und 4:3
    static void Rundgang() { foreach (var (b, h) in new[] { (1920, 1080), (1920, 1200), (1440, 1080) }) Enge($"{b} × {h}", schau => Alles(b, h, schau), 0); }

    /// rechts = bis dorthin darf Schrift reichen, 0 = bis zum Rand
    static void Enge(string name, Action<Action<string>> geh, float rechts)
    {
        var funde = new List<string>();
        int seiten = 0;
        geh(wo =>
        {
            Jetzt();
            seiten++;
            var t = Malbuch.texte;
            for (int i = 0; i < t.Count; i++)
            {
                var a = t[i].ort;
                if (a.x < 0 || a.xMax > (rechts > 0 ? rechts : Kampf.Zeichner.B) + .5f || a.y < 0 || a.yMax > Kampf.Zeichner.H) funde.Add($"{wo}: „{t[i].text}“ ragt hinaus");
                for (int j = 0; j < i; j++)
                {
                    var b = t[j].ort;
                    // Die Zeilenhöhe ist Luft: Erst wo sich die Buchstaben selbst träfen, wird es eng
                    float luft = .1f * (a.height + b.height) / 2;
                    if (a.x < b.xMax && b.x < a.xMax && a.y + luft < b.yMax && b.y + luft < a.yMax) funde.Add($"{wo}: „{t[i].text}“ auf „{t[j].text}“");
                }
            }
        });
        Pruef(funde.Count == 0, $"{name}: {seiten} Ansichten ohne Überlappung" + string.Concat(funde.Distinct().Take(20).Select(f => "\n          " + f)));
    }

    /// Ein Spielstand mitten in der Karriere
    static void Mittendrin()
    {
        PlayerPrefs.alle.Clear();
        var s = new Spielstand();
        void Fertig(string id, int sterne, int punkte, float zeit) => s.Melde(Kampagne.Finde(id), 1, new Ergebnis { geschafft = true, zeit = zeit }, new Wertung { sterne = sterne, punkte = punkte });
        Fertig("grube", 3, 2840, 211.4f);
        Fertig("lawine", 2, 1720, 44.8f);
        Fertig("ko", 1, 1310, 280);
        s.MerkeBest("grube", s.AufbauVon(Bikes.Standard));
        s.MeldePark("steinbach", 2, 142.2f, true);
        s.MeldePark("sprungwiese", 1, 950, false);
        s.MeldePark("kammwhips", 3, 2150, false);
        s.MeldePark("zeitjagd", 1, 181.37f, true);
        PlayerPrefs.SetString("mx2-karriere", s.AlsText());
        PlayerPrefs.SetFloat("mx3-bestzeit-grube", 68.32f);
    }

    static void Alles(int breit, int hoch, Action<string> schau)
    {
        (Screen.width, Screen.height) = (breit, hoch);
        if (Zeichnet) Malbuch.blatt = new();
        try
        {
            void Zeig(string wo) { Sekunden(.5f); schau(wo); }
            // MotocrossEvents.cs übersetzt der Test nicht mit: die Zeilen des Parks von hier
            void Park() => M.park = Array.ConvertAll(ParkEvents.Alle, e => new ParkZeile { id = e.id, name = e.name, was = e.text, Wert = w => ParkEvents.Text(e.art, w), Ziel = n => ParkEvents.Ziel(e.art, e.art == ParkArt.Enduro ? new[] { 187f, 148, 125 } : e.art == ParkArt.Weite ? new[] { 24f, 31, 38 } : new[] { 700f, 1400, 1900 }, n) });
            PlayerPrefs.alle.Clear();
            Buehne.Starte();
            Zeig("start-neu");
            Mittendrin();
            Buehne.Starte();
            // Die Karten der anderen Strecken rechnet ein zweiter Faden: warten, bis alle da sind
            foreach (var i in Strecken.Szenen) for (int n = 0; n < 200 && !StreckenBild.Hol(i.id).Da; n++) System.Threading.Thread.Sleep(20);
            Park();
            Zeig("start");
            Tipp(Key.Enter);
            for (int i = 0; i < 6; i++) Tipp(Key.UpArrow);
            for (int i = 0; i < 6; i++) { Zeig("karriere-" + (i + 1)); Tipp(Key.DownArrow); }
            Zeig("karriere-zurück");
            Tipp(Key.Escape);
            M.Oeffne(Menue.Seite.Frei);
            for (int i = 0; i < 3; i++) { Zeig("frei-" + (i + 1)); Tipp(Key.DownArrow); }
            Tipp(Key.Escape);
            M.OeffneEinstellungen(0);
            for (int i = 0; i < Menue.BLAETTER.Length; i++) { Tipp(Key.DownArrow); Zeig("einstellungen-" + Menue.BLAETTER[i].ToLowerInvariant()); Tipp(Key.E); }
            M.OeffneEinstellungen(4);
            for (int i = 0; i < 8; i++) Tipp(Key.DownArrow);
            Zeig("einstellungen-brille");
            M.OeffneEinstellungen(3);
            Bilder(3);
            Tipp(Key.Enter);
            Zeig("einstellungen-tasten-wartet");
            Tipp(Key.Escape);
            Tipp(Key.Escape);
            M.OeffneGarage();
            Bilder(3);
            Tipp(Key.UpArrow);
            Zeig("werkstatt-bike");
            Tipp(Key.E, Key.RightArrow);
            Zeig("werkstatt-paket");
            Tipp(Key.LeftArrow, Key.DownArrow, Key.DownArrow, Key.DownArrow, Key.DownArrow, Key.RightArrow);
            Zeig("werkstatt-teil");
            Tipp(Key.E, Key.RightArrow);
            Zeig("werkstatt-outfit");

            void Fahr(string name, float sek, params string[] schalter)
            {
                Mittendrin();
                Buehne.Starte(schalter);
                Bilder(12); // der Park lädt erst seine eigene Szene
                if (name == "park") Park();
                Bilder(3);
                for (int i = 0; i < 12; i++) Jetzt(); // der Vorhang nach einem Szenenwechsel
                Zeig(name + "-start");
                Sauber();
                Bis(() => R.zeit > sek, sek + 8);
                Zeig("fahrt-" + name);
                Tipp(Key.Escape);
                Zeig("pause-" + name);
            }
            Fahr("rennen", 25, "-event", "gipfel");
            Tipp(Key.Escape);
            Sauber();
            Bis(() => Seite == Menue.Seite.Ergebnis, 420);
            Sekunden(2);
            Zeig("ergebnis-rennen");
            Mittendrin();
            Buehne.Starte("-event", "gipfel");
            Sauber();
            Bis(() => R.zeit > 31, 40);
            Feld<Anzeige>("anzeige").Zwischen(-.34f);
            R.flow.Setze(.4f, .4f, 3, 0);
            Sekunden(.5f);
            schau("fahrt-zwischenzeit");
            Fahr("front", 9, "-event", "lawine");
            Tipp(Key.Escape);
            Steht();
            Bis(() => Seite == Menue.Seite.Ergebnis, 200);
            Sekunden(2);
            Zeig("ergebnis-verloren");
            Fahr("ko", 20, "-event", "ko");
            Fahr("geist", 8, "-event", "geist");
            Fahr("frei", 12, "-strecke", "grube");
            Fahr("park", 6, "-strecke", "freeride");
            Tipp(Key.Escape);
            var anzeige = Feld<Anzeige>("anzeige");
            // Die längsten Zeilen, die im Park vorkommen (MotocrossEvents.EventBild und ParkFertig)
            anzeige.park = new ParkStand { name = "Enduro-Zeitjagd", wert = "1:42,7", stufe = 2, ziel = "Silber bis 2:28   15 s Strafe", weg = "Tor 3 von 5 in 120 m, umdrehen" };
            anzeige.Bonus("Zurückgesetzt   +5 s");
            Sekunden(.4f);
            schau("fahrt-zeitjagd");
            anzeige.park = new ParkStand { name = "Kammflug-Whips", wert = "1.450 Punkte", stufe = 3, ziel = "Gold ab 1.900 Punkte" };
            anzeige.Leere();
            anzeige.Bonus("+600 Punkte   Seitenwechsel");
            Sekunden(.4f);
            schau("fahrt-whips");
            anzeige.Medaille(2, "Enduro-Zeitjagd", "2:21,37   Neuer Rekord");
            Sekunden(1);
            schau("fahrt-medaille");
            // Der leise Teil: Flow, Kette, Abdrücken, Ende der Line (AnzeigeGefuehl.cs)
            Sekunden(4);
            anzeige.park = null;
            var kette = new Kette(R.T, R.b) { Bestwert = _ => 2140 };
            anzeige.kette = kette;
            R.flow.Setze(.66f, .66f, 2, 1);
            foreach (string art in new[] { "anlieger", "scrub", "abdruck" }) kette.Gelungen(art, .9f);
            kette.Landung(new Sprung { name = "Sprungwiese 3", weite = 27, zeit = 1.4f, note = 2 }, 48);
            kette.Gelungen("scrub", 1);
            anzeige.OhneHilfe();
            anzeige.Hinweis(true, true);
            Sekunden(.5f);
            schau("fahrt-kette");
            anzeige.Abgedrueckt(-.55f, false);
            Sekunden(.3f);
            schau("fahrt-abdruck-frueh");
            anzeige.Abgedrueckt(0, true);
            R.flow.Setze(.93f, .93f, 2, 1);
            Sekunden(.3f);
            schau("fahrt-abdruck-genau");
            anzeige.Fazit(new LinienFahrt { linie = R.T.linien.OrderByDescending(l => Kampf.Zeichner.Breite(l.name, 42)).First(), kette = 1840, vorher = 2140, weite = 27.4f, whip = 48 });
            Sekunden(1);
            schau("fahrt-fazit");
            Mx.Einstellungen.Hud.Setze(2);
            Sekunden(7);
            schau("fahrt-wenig");
            Mx.Einstellungen.Hud.Setze(1);
            foreach (var i in Strecken.Szenen)
            {
                Event.current.type = EventType.Repaint;
                Malbuch.Beginne();
                Menue.Ladebild(i.id, i.name);
                if (Zeichnet) schau("laden-" + i.id);
            }
        }
        finally { (Screen.width, Screen.height) = (1920, 1080); Malbuch.blatt = null; }
    }
    static bool Zeichnet => Malbuch.ordner != null;

    /// Schreibt jede Ansicht als Liste für malen.py. was = Größe wie 1280x720, leer = alle, oder „werkstatt“ für jeden Zustand der Werkstatt
    public static void Zeichnungen(string ordner, string was = "")
    {
        Directory.CreateDirectory(ordner);
        Malbuch.ordner = ordner;
        Einer((gut, text) => { if (!gut) Console.WriteLine("FEHLER  " + text); }, "Bilder", () =>
        {
            void Schreibe(string wo, int b, int h) => File.WriteAllText(Path.Combine(ordner, $"{wo}-{b}x{h}.txt"), Malbuch.blatt.ToString());
            if (was == "werkstatt") { Seiten(1920, wo => { Jetzt(); Schreibe(wo, 1920, 1080); }); return; }
            foreach (var (b, h) in SCHIRME) if (was == "" || was == $"{b}x{h}") Alles(b, h, wo => { if (!wo.StartsWith("laden")) Jetzt(); Schreibe(wo, b, h); });
        });
    }
}
