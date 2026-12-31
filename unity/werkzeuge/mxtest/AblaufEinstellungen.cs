using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Mx;
using UnityEngine;
using UnityEngine.InputSystem;
using static Buehne;

/// Jede Einstellung einmal mit Tasten und einmal mit der Maus verstellen: ändert sie sich, bleibt sie nach dem Neustart, geht sie auf Standard zurück, wirkt sie?
static partial class Ablaeufe
{
    static List<Menue.Posten>[] Posten => (List<Menue.Posten>[])typeof(Menue).GetField("posten", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(M);

    static void JedeEinstellung()
    {
        const int TASTEN = 3;
        const float X = 590, BREIT = 420, OBEN = 252, ZEILE = 52; // Felder in MenueEinstellungen.cs
        // Diese drei speichern Guete.cs und Basis/Stil selbst, hier sind sie nur Hüllen
        var huellen = new[] { "Stil", "Bildgüte", "Anzeige" };
        Buehne.Starte();
        Bilder(3);
        int alle = 0;
        var stumm = new List<string>();
        var soll = new Dictionary<string, float>();
        void Fehlt(string was) => stumm.Add(was);
        for (int r = 0; r < Menue.BLAETTER.Length; r++)
        {
            M.OeffneEinstellungen(r);
            Bilder(3);
            if (r == TASTEN) continue;
            for (int i = 0; i < Posten[r].Count; i++, alle++)
            {
                var p = Posten[r][i];
                string name = Menue.BLAETTER[r] + ", " + p.name;
                if (p.hilfe == "") Fehlt(name + ": kein Satz dazu");
                float vorher = p.hol();
                Kampf.Bedienung.Fokus = Menue.BLAETTER.Length + i;
                Bilder(2);
                if (!Buehne.Steht(p.hilfe)) Fehlt(name + ": Satz steht nicht da");
                Tipp(vorher < p.max ? Key.RightArrow : Key.LeftArrow);
                float mitTasten = p.hol();
                if (mitTasten == vorher) Fehlt(name + ": Tasten ändern nichts");
                float y = OBEN + i * ZEILE;
                Bild(new Vector2(X + BREIT * .93f, y));
                float rechts = p.hol();
                Bild(new Vector2(X + BREIT * .1f, y));
                float links = p.hol();
                if (rechts == links) Fehlt(name + ": Klick ändert nichts");
                if (Mathf.Abs(links - p.std) < p.schritt * .1f) p.setz(p.wahl != null ? (p.std + 1) % p.wahl.Length : p.max);
                soll[name] = p.hol();
                if (string.IsNullOrEmpty(p.wahl != null ? p.wahl[Mathf.RoundToInt(p.hol())] : p.text(p.hol()))) Fehlt(name + ": kein Text zum Wert");
                Kampf.Bedienung.Fokus = 0;
                Bilder(2);
            }
        }
        Pruef(stumm.Count == 0, $"{alle} Einstellungen: jede ändert sich mit Tasten und mit der Maus und hat einen Satz" + string.Concat(stumm.Select(s => "\n          " + s)));

        List<string> Abweichend(bool standard)
        {
            var weg = new List<string>();
            Buehne.Starte();
            Bilder(3);
            M.OeffneEinstellungen(0);
            Bilder(3);
            for (int r = 0; r < Menue.BLAETTER.Length; r++) foreach (var p in Posten[r])
                if (!huellen.Contains(p.name) && Mathf.Abs(p.hol() - (standard ? p.std : soll[Menue.BLAETTER[r] + ", " + p.name])) > .001f) weg.Add($"{Menue.BLAETTER[r]}, {p.name}: {p.hol()}");
            return weg;
        }
        var verloren = Abweichend(false);
        Pruef(verloren.Count == 0, "Nach dem Neustart steht alles noch so" + string.Concat(verloren.Select(s => "\n          " + s)));
        for (int r = 0; r < Menue.BLAETTER.Length; r++)
        {
            M.OeffneEinstellungen(r);
            Bilder(3);
            Buehne.Steht("");
            Buehne.Klick("Standard wiederherstellen");
        }
        verloren = Abweichend(true);
        Pruef(verloren.Count == 0, "„Standard wiederherstellen“ stellt jeden Reiter zurück, auch nach dem Neustart" + string.Concat(verloren.Select(s => "\n          " + s)));

        // Was sich ohne Bild und Ton nachrechnen lässt
        InputSystem.AddDevice<Gamepad>();
        Gamepad.current.leftStick.wert = new Vector2(.5f, 0);
        Gamepad.current.rightStick.wert = new Vector2(0, .5f);
        float werk = Eingabe.Lies().lenken, gewicht = Eingabe.Lies().gewicht;
        float Mit(Mx.Einstellungen.Wert w, float zahl) { w.Setze(zahl); float v = Eingabe.Lies().lenken; w.Setze(w.std); return v; }
        float gerade = Mit(Mx.Einstellungen.Kurve, 0), fein = Mit(Mx.Einstellungen.Kurve, .9f), tot = Mit(Mx.Einstellungen.Totzone, .3f), mehr = Mit(Mx.Einstellungen.Lenken, 1.5f);
        Pruef(fein < werk && werk < gerade && tot < werk && mehr > werk && Mathf.Abs(werk - .3303f) < .002f, $"Halber Stick lenkt {werk:0.00}, gerade {gerade:0.00}, fein {fein:0.00}, große Totzone {tot:0.00}, empfindlich {mehr:0.00}");
        Gamepad.current.leftStick.wert = new Vector2(1, 0);
        Pruef(Mit(Mx.Einstellungen.Kurve, .9f) == 1 && Mit(Mx.Einstellungen.Kurve, 0) == 1, "Der volle Ausschlag bleibt bei jeder Feinheit voll");
        Mx.Einstellungen.GewichtUm.Setze(1);
        Pruef(Eingabe.Lies().gewicht == -gewicht && gewicht != 0, "Gewicht-Stick umgedreht");
        Mx.Einstellungen.GewichtUm.Setze(0);
        Gamepad.current = null;

        Buehne.Starte("-strecke", "heide");
        Tipp(Key.W); // Tasten statt Controller: andere Hilfstexte
        Kampf.Bedienung.Fokus = 0; // und keine Maus mehr
        bool da = Buehne.Steht("km/h") && Buehne.Steht("zurücklehnen");
        Mx.Einstellungen.Hud.Setze(0);
        bool weg = !Buehne.Steht("km/h");
        Mx.Einstellungen.Zaehler.Setze(1);
        for (int i = 0; i < 40; i++) Jetzt();
        bool zaehlt = Buehne.Steht("Bilder/s");
        Mx.Einstellungen.Hud.Setze(1);
        Mx.Einstellungen.Texte.Setze(0);
        Bis(() => R.phase == Phase.Fahrt, 5);
        Tipp(Key.N);
        Pruef(da && weg && zaehlt && Buehne.Steht("km/h") && !Buehne.Steht("zurücklehnen"), $"Anzeige, Bildrate und Hilfstexte lassen sich einzeln abschalten ({da} {weg} {zaehlt} {Buehne.Steht("km/h")} {Buehne.Steht("zurücklehnen")})");

        // Pause: Einstellungen immer, Werkstatt nur beim freien Fahren, und zurück steht man auf derselben Zeile
        Tipp(Key.Escape);
        Tipp(Key.DownArrow, Key.DownArrow, Key.Enter);
        bool werkstatt = Seite == Menue.Seite.Garage;
        Tipp(Key.Escape);
        Bilder(3);
        Tipp(Key.DownArrow, Key.Enter);
        bool einst = Seite == Menue.Seite.Einstellungen;
        Tipp(Key.Escape);
        Bilder(3);
        Tipp(Key.UpArrow, Key.Enter);
        Pruef(werkstatt && einst && Seite == Menue.Seite.Garage, $"Pause im freien Fahren: Werkstatt und Einstellungen, zurück steht die Auswahl, wo sie war ({werkstatt} {einst} {Seite})");

        // Brillenrahmen und Spritzer gehören zur Ego-Sicht beim Fahren, nicht über Werkstatt und Hauptmenü
        Buehne.Starte("-strecke", "heide");
        if (!Feld<Kameramann>("kam").ego) Tipp(Key.C);
        Bis(() => R.phase == Phase.Fahrt, 5);
        Bilder(3);
        bool faehrt = Feld<Dreck>("dreck").ego;
        Tipp(Key.Escape);
        Tipp(Key.DownArrow, Key.DownArrow, Key.Enter);
        Bilder(3);
        bool drueber = Seite != Menue.Seite.Garage || Feld<Dreck>("dreck").ego;
        Tipp(Key.Escape);
        Bilder(3);
        Tipp(Key.Escape);
        Bilder(3);
        bool wieder = Feld<Dreck>("dreck").ego;
        Tipp(Key.C);
        Pruef(faehrt && !drueber && wieder, $"Brillenrahmen nur beim Fahren aus dem Helm, nicht über der Werkstatt ({faehrt} {!drueber} {wieder})");

        // „Taste drücken“ darf nicht hängen bleiben: weder beim Wechsel des Reiters mit der Maus noch ohne Tastatur
        Buehne.Starte();
        Bilder(3);
        M.OeffneEinstellungen(TASTEN);
        Bilder(3);
        Key gas = Eingabe.Taste(Aktion.Gas);
        Kampf.Bedienung.Fokus = Menue.BLAETTER.Length;
        Bilder(2);
        Tipp(Key.Enter);
        bool wartet = M.NimmtTaste;
        Buehne.Steht("");
        Buehne.Klick(Menue.BLAETTER[0]);
        Tipp(Key.G);
        Pruef(wartet && !M.NimmtTaste && Eingabe.Taste(Aktion.Gas) == gas, "Anderer Reiter statt neuer Taste: Der nächste Tastendruck belegt nichts um");
        M.OeffneEinstellungen(TASTEN);
        Bilder(3);
        Kampf.Bedienung.Fokus = Menue.BLAETTER.Length;
        Bilder(2);
        Tipp(Key.Enter);
        wartet = M.NimmtTaste;
        InputSystem.AddDevice<Gamepad>();
        Bilder(2);
        Gamepad.current.unten.Add("east");
        Bilder(2);
        Gamepad.current.unten.Clear();
        Bilder(2);
        Pruef(wartet && !M.NimmtTaste && Seite == Menue.Seite.Einstellungen && Eingabe.Taste(Aktion.Gas) == gas, "Neue Taste: B am Controller bricht ab und bleibt auf der Seite");
        Gamepad.current = null;

        Buehne.Starte("-strecke", "heide");
        Bis(() => R.phase == Phase.Fahrt, 5);
        Tipp(Key.C, Key.C);
        int spruenge = Feld<Kameramann>("kam").spruenge;
        Tipp(Key.Escape);
        Bilder(3);
        bool ruhig = Seite == Menue.Seite.Pause && Feld<Kameramann>("kam").spruenge == spruenge;
        Mx.Einstellungen.Abstand.Setze(1.2f);
        Bilder(3);
        Pruef(ruhig && Feld<Kameramann>("kam").spruenge == spruenge + 1, "Pause lässt die Kamera stehen, erst eine geänderte Einstellung baut das Bild neu auf");
        PlayerPrefs.alle.Clear();
    }
}
