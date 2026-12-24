using System;
using System.Collections.Generic;
using System.Linq;
using Spiele.Inselreiche.Regeln;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spiele.Inselreiche
{
    /// <summary>Titelbild, Regelheft und Endtafel.</summary>
    public sealed partial class Oberflaeche
    {
        VisualElement titel, titelInhalt, ende;
        static readonly int[] Drehungen = { 180, 150, 0 };

        void BaueTitel()
        {
            ende = Kasten(wurzel, "endegrund aus", true);
            titel = Kasten(wurzel, "titelbild aus", true);
            Kasten(titel, "titelverlauf");
            titelInhalt = Kasten(titel, "titelinhalt");
        }

        public void Titel(bool kannFortsetzen, Partie vorgabe)
        {
            if (!Bereit()) return;
            Schliesse();
            Spielansicht(false);
            Rueckblick(null);
            stand = null;
            if (vorgabe != null) partie = vorgabe;
            VisualElement t = titelInhalt;
            t.Clear();
            Text(t, "Inselreiche", "titel spielname");
            Bild(t, "Linie", "titellinie");
            Text(t, "Brettspiel für zwei Teams an einem Laptop", "text untertitel");

            VisualElement teams = Kasten(t, "zeile teamreihe");
            for (int i = 0; i < 2; i++) Teamkarte(teams, i);

            Text(t, "Wie dreht ihr den Laptop?", "titel gruppe linksbuendig");
            VisualElement d = Kasten(t, "zeile drehreihe");
            var wahl = new VisualElement[3];
            string[] worte = { "Gegenüber, 180°", "Über Eck, 150°", "Gar nicht" };
            for (int i = 0; i < 3; i++)
            {
                int n = i;
                wahl[i] = Kasten(d, "drehkarte frei", true);
                Bild(wahl[i], "IconDreh" + Drehungen[i], "drehicon", Messingtext);
                Text(wahl[i], worte[i], "fett drehtext");
                wahl[i].RegisterCallback<ClickEvent>(e => { partie.drehung = Drehungen[n]; Klang.Spiel(Ton.Waehlen); Male(); });
            }
            void Male() { for (int i = 0; i < 3; i++) Klasse(wahl[i], "gewaehlt", partie.drehung == Drehungen[i]); }
            Male();

            VisualElement s = Kasten(t, "zeile schalterreihe");
            Schalter(s, "Team Blau spielt der Computer", () => partie.computer, an => partie.computer = an);
            Schalter(s, "Rückblick zeigen", () => partie.rueckblick, an => partie.rueckblick = an);

            VisualElement k = Kasten(t, "zeile titelknoepfe");
            Knopf(k, "Neues Spiel", "messing gross", () => { Ordne(); SchliesseTitel(); NeuePartie(); NeuesSpiel?.Invoke(partie); }, null, Ton.Glocke);
            if (kannFortsetzen) Knopf(k, "Fortsetzen", "messing gross", () => { SchliesseTitel(); NeuePartie(); Fortsetzen?.Invoke(); }, null, Ton.Glocke);
            Knopf(k, "Regeln", "holz", () => OeffneRegeln(0, null), "Buch");
            Knopf(k, "Beenden", "holz", () => Beenden?.Invoke());
            Zeige(titel, true);
        }

        /// <summary>Leeren statt nur verstecken: Ein Textfeld mit Fokus würde sonst im Spiel weiter Tasten schlucken.</summary>
        void SchliesseTitel()
        {
            Zeige(titel, false);
            titelInhalt.Clear();
        }

        void Teamkarte(VisualElement eltern, int team)
        {
            VisualElement k = Kasten(eltern, "rahmen teamkarte");
            VisualElement z = Kasten(k, "zeile");
            Bild(z, "Wappen" + team, "teamwappen");
            VisualElement s = Kasten(z, "spalte dehn");
            Text(s, "Teamname", "text matt");
            Eingabe(s, partie.team[team], "teamname", x => partie.team[team] = x);
            string[] sp = team == 0 ? partie.spieler0 : partie.spieler1;
            if (sp == null || sp.Length < 2)
            {
                sp = new[] { "", "" };
                if (team == 0) partie.spieler0 = sp; else partie.spieler1 = sp;
            }
            VisualElement r = Kasten(k, "zeile spielerreihe");
            for (int i = 0; i < 2; i++)
            {
                int n = i;
                VisualElement e = Kasten(r, "spalte spielerfeld");
                Text(e, "Spieler " + (i + 1), "text matt");
                Eingabe(e, sp[i], "", x => sp[n] = x);
            }
        }

        static void Eingabe(VisualElement eltern, string wert, string klasse, Action<string> neu)
        {
            var f = Dazu(eltern, new TextField { maxLength = 14 }, "eingabe " + klasse, true);
            f.value = wert ?? "";
            VisualElement innen = f.Q(className: "unity-base-field__input");
            if (innen != null) innen.style.backgroundColor = Color.clear;
            f.RegisterValueChangedCallback(e => neu(e.newValue.Replace('<', ' ').Replace('>', ' ')));
        }

        /// <summary>Leere Namen auffüllen, damit nirgends eine Lücke steht.</summary>
        void Ordne()
        {
            string[] vor = { "Team Rot", "Team Blau" };
            for (int i = 0; i < 2; i++) if (string.IsNullOrWhiteSpace(partie.team[i])) partie.team[i] = vor[i]; else partie.team[i] = partie.team[i].Trim();
        }

        // ---------- Regeln ----------

        void OeffneRegeln(int seite, Action zurueck)
        {
            VisualElement f = Oeffne("pergament regeln", zurueck);
            Action schluss = () => { if (zurueck != null) zurueck(); else SchliesseFenster(); };
            string[] namen = { "Ziel und Ruhm", "Zug und Waren", "Kampf", "Wetter und Drache" };
            void Male()
            {
                f.Clear();
                VisualElement k = Kasten(f, "zeile zwischen");
                Text(k, namen[seite], "titel tinte regeltitel");
                Knopf(k, null, "nackt", schluss, "Kreuz");
                VisualElement in_ = Kasten(f, "regelinhalt");
                if (seite == 0) RegelnZiel(in_); else if (seite == 1) RegelnZug(in_); else if (seite == 2) RegelnKampf(in_); else RegelnDrache(in_);
                VisualElement u = Kasten(f, "zeile zwischen");
                Knopf(u, "Zurück", "holz" + (seite == 0 ? " gesperrt" : ""), () => { if (seite > 0) { seite--; Male(); } });
                Text(u, "Seite " + (seite + 1) + " von " + namen.Length, "text tinte");
                Knopf(u, seite < namen.Length - 1 ? "Weiter" : "Fertig", "messing", () => { if (seite < namen.Length - 1) { seite++; Male(); } else schluss(); });
            }
            Male();
        }

        static void Absatz(VisualElement e, string text) => Text(e, text, "text tinte umbruch absatz");

        static VisualElement Regelzeile(VisualElement e, string icon, string name, string text, int[] preis = null, string rechts = null)
        {
            VisualElement z = Kasten(e, "zeile regelzeile");
            Bild(z, "Icon" + icon, "regelicon", Tinte);
            Text(z, name, "fett tinte regelname");
            Text(z, text, "text tinte umbruch dehn");
            if (preis != null)
            {
                VisualElement k = Kasten(z, "kostenreihe tintenkosten");
                for (int i = 0; i < 4; i++)
                    for (int j = 0; j < preis[i]; j++) Bild(k, WareIcon(i), "kostenicon", Tinte);
            }
            if (rechts != null) Text(z, rechts, "zahl tinte regelzahl");
            return z;
        }

        static void RegelnZiel(VisualElement e)
        {
            Absatz(e, "Zwei Teams, eine Insel. Wer zuerst " + Zahlen.Ziel + " Ruhm hat, gewinnt sofort. Alles liegt offen: Waren, Aufträge und jeder Wurf.");
            Regelzeile(e, "Dorf", "Dorf", "Auf jedem eigenen Feld möglich", null, "1");
            Regelzeile(e, "Burg", "Burg", "Ausbau eines Dorfs", null, "2");
            Regelzeile(e, "Wunder", "Wunder", "Je Stufe, höchstens " + Zahlen.WunderStufen + ". Nur bei einer Burg", null, "1");
            Regelzeile(e, "Drache", "Drachenberg", "Zähmt den Drachen in der Mitte", null, Zahlen.RuhmBerg.ToString());
            Regelzeile(e, "Krone", "Größtes Reich", "Die meisten Felder, mindestens " + Zahlen.ReichAb, null, Zahlen.RuhmReich.ToString());
            Regelzeile(e, "Auftrag", "Auftrag", "Drei liegen aus. Wer einen zuerst erfüllt, behält ihn", null, Zahlen.RuhmAuftrag.ToString());
        }

        static void RegelnZug(VisualElement e)
        {
            Absatz(e, "Erst ernten alle eure Felder von selbst: Feld 1, Dorf 2, Burg 3 Waren. Danach tut ihr, was ihr wollt, solange die Waren reichen. Zuletzt „Zug beenden“ und den Laptop drehen.");
            Regelzeile(e, "Feld", "Erschließen", "Freies Feld neben eurem Reich", Zahlen.KostenErschliessen);
            Regelzeile(e, "Dorf", "Dorf", "Auf ein eigenes Feld", Zahlen.KostenDorf);
            Regelzeile(e, "Burg", "Burg", "Aus einem Dorf", Zahlen.KostenBurg);
            Regelzeile(e, "Hafen", "Hafen", "An der Küste, Markt " + Zahlen.KursHafen + " : 1 statt " + Zahlen.KursMarkt + " : 1", Zahlen.KostenHafen);
            Regelzeile(e, "Wunder", "Wunder", "Je Stufe, bei einer Burg", Zahlen.KostenWunder);
            Regelzeile(e, "Ritter", "Ritter", "In Dorf oder Burg, höchstens " + Zahlen.MaxRitterJeFeld + " je Feld", Zahlen.KostenRitter);
            Regelzeile(e, "Handel", "Handel", "Mit dem anderen Team, wenn beide einverstanden sind");
        }

        static void RegelnKampf(VisualElement e)
        {
            Absatz(e, "Ritter greifen ein Nachbarfeld an, höchstens " + Zahlen.MaxAngreifer + " auf einmal. Beide Seiten würfeln. Ihr dürft nachsetzen, aber nur auf ein Ziel je Zug.");
            VisualElement z = Kasten(e, "zeile wuerfelbild");
            string[] icons = { "Schwert", "Schwert", "Schwert", "Schild", "Schild", "Stern" };
            foreach (string i in icons) Bild(Bild(z, "Wuerfel", "regelwuerfel"), "Icon" + i, "wuerfelicon", Tinte);
            Regelzeile(e, "Schwert", "Schwert", "Trifft, wenn der Gegner kein Schild dagegen hat");
            Regelzeile(e, "Schild", "Schild", "Fängt ein Schwert ab");
            Regelzeile(e, "Stern", "Stern", "Schwert und Schild zugleich");
            Regelzeile(e, "Burg", "Abwehr", "1 Würfel je Ritter, Dorf 1 dazu, Burg 2 dazu");
            Absatz(e, "Steht dort kein Ritter mehr, gehört euch das Feld und ihr erbeutet 1 Ware. Eine Burg wird zum Dorf, ein Wunder geht verloren. Die Heimat ist uneinnehmbar.");
        }

        static void RegelnDrache(VisualElement e)
        {
            VisualElement z = Kasten(e, "wettertafel");
            for (int i = 0; i < 6; i++)
            {
                VisualElement k = Kasten(z, "zeile wetterregel");
                Bild(k, "Icon" + WetterIcon[i], "regelicon", Tinte);
                VisualElement s = Kasten(k, "spalte dehn");
                Text(s, Worte.Name((Wetter)i), "fett tinte");
                Text(s, Worte.Wirkung((Wetter)i), "text tinte umbruch");
            }
            Absatz(e, "Die Glut steigt je Zug um " + Zahlen.GlutJeZug + ", je Kampf um " + Zahlen.GlutJeKampf + " und durch das Drachenhorn um " + Zahlen.GlutHorn + ". Bei " + Zahlen.GlutVoll + " fliegt der Drache los und verbrennt ein Feld des Teams mit mehr Ruhm.");
            Regelzeile(e, "Drache", "Zähmen", Zahlen.DrachenHerzen + " Treffer in einem Zug gegen " + Zahlen.DrachenWuerfel + " Würfel. Danach fliegt er für euch");
            Regelzeile(e, "Sonne", "Wetter rufen", "Bestimmt das Wetter im nächsten Zug", Zahlen.KostenWetterzauber);
            Regelzeile(e, "Blitz", "Blitz", "Ein feindlicher Ritter fällt", Zahlen.KostenBlitz);
            Regelzeile(e, "Horn", "Drachenhorn", "Weckt den Drachen schneller", Zahlen.KostenDrachenhorn);
        }

        // ---------- Ende ----------

        /// <summary>Endtafel: Sieger, Ruhm-Aufschlüsselung, kleine Statistik, „Nochmal“ und „Zum Titel“.</summary>
        public void Ende(Spielstand s)
        {
            if (s == null || !Bereit()) return;
            Schliesse();
            Spielansicht(false);
            stand = s;
            int sieger = s.sieger >= 0 ? s.sieger : s.Ruhm(0) >= s.Ruhm(1) ? 0 : 1;
            ende.Clear();
            VisualElement f = Kasten(ende, "rahmen endtafel", true);
            Bild(f, "Schein", "endschein", Mass.TeamLicht[sieger]);
            Bild(f, "Wappen" + sieger, "endwappen");
            Text(f, s.teams[sieger].name + " gewinnt!", "titel endtitel");
            string namen = string.Join(" und ", s.teams[sieger].spieler.Where(x => !string.IsNullOrWhiteSpace(x)));
            if (namen.Length > 0) Text(f, namen, "text matt mitte endnamen");
            Bild(f, "Linie", "zierlinie");

            VisualElement z = Kasten(f, "zeile endspalten");
            VisualElement links = Kasten(z, "spalte endspalte"), rechts = Kasten(z, "spalte endspalte");
            int[] D(Func<Feld, int> wert) => new[] { s.felder.Where(x => x.besitzer == 0).Sum(wert), s.felder.Where(x => x.besitzer == 1).Sum(wert) };
            Endzeile(links, null, "Ruhm", s.Ruhm(0), s.Ruhm(1), "summe");
            Endpaar(links, "Dorf", "Dörfer", D(x => x.bau == Bauwerk.Dorf ? 1 : 0));
            Endpaar(links, "Burg", "Burgen", D(x => x.bau == Bauwerk.Burg ? 2 : 0));
            Endpaar(links, "Wunder", "Wunder", D(x => x.wunder));
            Endpaar(links, "Drache", "Drachenberg", D(x => x.land == Landschaft.Drache ? Zahlen.RuhmBerg : 0));
            Endzeile(links, "Krone", "Größtes Reich", s.groesstesReich == 0 ? Zahlen.RuhmReich : 0, s.groesstesReich == 1 ? Zahlen.RuhmReich : 0);
            Endzeile(links, "Auftrag", "Aufträge", s.auftragVon.Count(x => x == 0) * Zahlen.RuhmAuftrag, s.auftragVon.Count(x => x == 1) * Zahlen.RuhmAuftrag);
            Team a = s.teams[0], b = s.teams[1];
            Text(rechts, "Nach " + s.runde + (s.runde == 1 ? " Runde" : " Runden"), "titel endrunden");
            Endzeile(rechts, "Feld", "Felder", s.Felder(0), s.Felder(1));
            Endzeile(rechts, "Korn", "Waren geerntet", a.geerntet, b.geerntet);
            Endzeile(rechts, "Fahne", "Felder erobert", a.erobert, b.erobert);
            Endzeile(rechts, "Ritter", "Ritter verloren", a.gefallen, b.gefallen);
            int[] wuerfe = { s.chronik.Count(x => x.team == 0 && (x.was == Was.Kampf || x.was == Was.DrachenKampf)), s.chronik.Count(x => x.team == 1 && (x.was == Was.Kampf || x.was == Was.DrachenKampf)) };
            Endpaar(rechts, "Schwert", "Angriffe", wuerfe);
            Endzeile(rechts, "Flamme", "Drachenfeuer", s.chronik.Count(x => x.team == 0 && x.was == Was.FeldVerbrannt), s.chronik.Count(x => x.team == 1 && x.was == Was.FeldVerbrannt));

            VisualElement k = Kasten(f, "zeile knopfzeile");
            Knopf(k, "Zum Titel", "holz", () => { Zeige(ende, false); ZumTitel?.Invoke(); });
            Knopf(k, "Nochmal", "messing", () => { Zeige(ende, false); NeuePartie(); NeuesSpiel?.Invoke(partie); }, null, Ton.Glocke);
            Zeige(ende, true);
        }

        static void Endpaar(VisualElement e, string icon, string name, int[] w) => Endzeile(e, icon, name, w[0], w[1]);

        static void Endzeile(VisualElement e, string icon, string name, int rot, int blau, string klasse = "")
        {
            VisualElement z = Kasten(e, "zeile endzeile " + klasse);
            Label l = Text(z, rot.ToString(), "zahl endzahl");
            l.style.color = TeamHell(0);
            VisualElement m = Kasten(z, "zeile dehn mitte-zeile");
            if (icon != null) Bild(m, "Icon" + icon, "endicon", Messingtext);
            Text(m, name, klasse == "summe" ? "titel endsumme" : "text endname");
            l = Text(z, blau.ToString(), "zahl endzahl");
            l.style.color = TeamHell(1);
        }
    }
}
