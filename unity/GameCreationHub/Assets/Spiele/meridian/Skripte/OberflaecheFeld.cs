using System;
using System.Collections.Generic;
using System.Linq;
using Spiele.Meridian.Regeln;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spiele.Meridian
{
    /// <summary>Die Spielansicht: Spieler oben, Weltlage und Befehlskarten links, Ziele und Nachschub rechts, Phasen unten. Die Mitte bleibt frei für den Globus.</summary>
    public sealed partial class Oberflaeche
    {
        sealed class Platz { public VisualElement ganz, farbe, team, computer; public Label name, gebiete, truppen, sterne, soll; public VisualElement zahlen, stern; public Label raus; }

        /// <summary>Seitentafel, deren Kopf sie auf- und zuklappt. Auf dem Globus offen, auf der flachen Karte zunächst zu.</summary>
        sealed class Tafel
        {
            public VisualElement ganz, inhalt;
            public Label rechts, kurz;
            public readonly bool[] zu = { false, true };
        }

        VisualElement feld, platzReihe, werkzeug, setzenTeil, hinweisTeil, vorratTeil, geheimBlatt, handListe, zielListe, bunkerKnopf, zurueckKnopf;
        readonly List<Platz> plaetze = new List<Platz>();
        readonly List<Tafel> tafeln = new List<Tafel>();
        Tafel lageTafel, handTafel, zielTafel;
        readonly VisualElement[] lageBild = new VisualElement[2], nacht = new VisualElement[2], phasen = new VisualElement[3], phasenZahl = new VisualElement[3], phasenHaken = new VisualElement[3], schrittFeld = new VisualElement[3];
        readonly Label[] lageName = new Label[2], lageText = new Label[2], postenZahl = new Label[4];
        VisualElement sonneBild;
        Label vorratZahl, vorratWort, phasenText, weiterText, geheimName, postenTitel, postenSumme, hinweis, kartenText;
        Button weiterKnopf, geheimKnopf, kartenKnopf;
        bool darfHandeln, darfZurueck, bunkerModus, flach;
        Karte? kartenWahl;
        string handStand, zielStand, plaetzeStand;
        int praemieZug = -1, praemie, alteZuege = -1;
        Phase altePhase = Phase.Vorbei;
        IVisualElementScheduledItem hinweisWeg;
        static readonly int[] Schritte = { 1, 5, 999 };

        void BaueFeld()
        {
            feld = Kasten(wurzel, "feld aus");
            BaueLage();
            BaueHand();
            BaueZiele();
            BaueUnten();
            VisualElement k = Kasten(feld, "kopfband", true);
            platzReihe = Kasten(k, "platzreihe");
            Kasten(k, "bandgrad bandgradoben");
        }

        Tafel Klapptafel(VisualElement eltern, string icon, string titel, string klassen)
        {
            var t = new Tafel { ganz = Kasten(eltern, "blatt klapp " + klassen, true) };
            VisualElement k = Kasten(t.ganz, "zeile tafelkopf", true);
            Bild(k, "Icon" + icon, "tafelicon", Tinte);
            Text(k, titel.ToUpperInvariant(), "titel tafeltitel");
            t.rechts = Text(k, "", "fett tafelrechts");
            t.kurz = Text(k, "", "fett tafelrechts tafelkurz");
            Bild(k, "IconPfeil", "tafelpfeil", Matt);
            t.inhalt = Kasten(t.ganz, "tafelinhalt");
            k.RegisterCallback<ClickEvent>(e => { Klang.Spiel(Ton.Papier, 0.6f); int i = flach ? 1 : 0; t.zu[i] = !t.zu[i]; Klasse(t.ganz, "zu", t.zu[i]); });
            tafeln.Add(t);
            return t;
        }

        // ---------- Aufbau ----------

        void BaueLage()
        {
            lageTafel = Klapptafel(feld, "Kompass", "Weltlage", "lagetafel");
            VisualElement i = lageTafel.inhalt;
            for (int n = 0; n < 2; n++)
            {
                int dann = n;
                VisualElement z = Kasten(i, "zeile lagezeile" + (n == 1 ? " dann" : ""), true);
                VisualElement rund = Kasten(z, "lagerund");
                lageBild[n] = Bild(rund, "IconRuhig", "lageicon");
                VisualElement s = Kasten(z, "spalte dehn");
                if (n == 1) Text(s, "Nächste Runde", "text matt lagewann");
                lageName[n] = Text(s, "", "fett lagename");
                lageText[n] = Text(s, "", "text umbruch lagetext");
                z.RegisterCallback<ClickEvent>(e => ZeigeLage(dann == 1));
            }
            VisualElement t = Bild(i, "Weltstreifen", "tagstreifen");
            nacht[0] = Bild(t, "Nachtstreifen", "nachtteil");
            nacht[1] = Bild(t, "Nachtstreifen", "nachtteil");
            foreach (VisualElement x in nacht) Bild(x, "IconMond", "nachtmond", Papier);
            sonneBild = Bild(t, "IconSonne", "tagsonne", Von(214, 140, 28));
            VisualElement h = Kasten(i, "zeile nachtsatz");
            Bild(h, "IconMond", "nachtsatzicon", Nachtblau);
            Text(h, "Nachts gewinnt der Angreifer den Gleichstand beim höchsten Würfel.", "text umbruch dehn");
        }

        void BaueHand()
        {
            handTafel = Klapptafel(feld, "Luftlandung", "Befehlskarten", "handtafel");
            handListe = Kasten(handTafel.inhalt, "handliste");
        }

        VisualElement rechteSpalte;

        void BaueZiele()
        {
            VisualElement r = rechteSpalte = Kasten(feld, "rechts");
            zielTafel = Klapptafel(r, "Stern", "Offene Ziele", "zieltafel");
            zielListe = Kasten(zielTafel.inhalt, "zielliste");

            VisualElement g = Kasten(r, "geheimteil");
            geheimBlatt = Kasten(g, "blatt geheimblatt aus");
            geheimKnopf = Knopf(g, null, "geheimknopf", null, "Geheim");
            geheimName = Text(geheimKnopf, "", "knopftext dehn");
            // Nur zu sehen, solange die Taste unten ist: Loslassen, Wegziehen oder ein Fenster verdeckt ihn sofort.
            geheimKnopf.RegisterCallback<PointerDownEvent>(e => ZeigeGeheim(true), TrickleDown.TrickleDown);
            geheimKnopf.RegisterCallback<PointerUpEvent>(e => ZeigeGeheim(false), TrickleDown.TrickleDown);
            geheimKnopf.RegisterCallback<PointerLeaveEvent>(e => ZeigeGeheim(false));
            geheimKnopf.RegisterCallback<PointerCaptureOutEvent>(e => ZeigeGeheim(false));

            VisualElement p = Kasten(r, "blatt postentafel", true);
            VisualElement k = Kasten(p, "zeile zwischen");
            postenTitel = Text(k, "", "titel tafeltitel");
            postenSumme = Text(k, "", "fett postensumme");
            VisualElement z = Kasten(p, "zeile postenreihe");
            string[] n = { "Gebiete", "Regionen", "Hauptstadt", "Prämie" };
            for (int i = 0; i < 4; i++)
            {
                VisualElement s = Kasten(z, "posten" + (i == 0 ? " erster" : ""));
                postenZahl[i] = Text(s, "0", "fett postenzahl");
                Text(s, n[i], "text matt postenname");
            }

            VisualElement w = Kasten(r, "zeile werkzeuge");
            kartenKnopf = Knopf(w, "Karte", "klein", () => KarteUmschalten?.Invoke(), "Karte", Ton.Papier);
            kartenText = kartenKnopf.Q<Label>();
            Knopf(w, "Chronik", "klein", () => ZeigeChronik(!chronikOffen), "Chronik", Ton.Papier);
            Knopf(w, "Menü", "klein", OeffneMenue, "Menue", Ton.Papier);
        }

        void BaueUnten()
        {
            VisualElement b = Kasten(feld, "fussband", true);
            Kasten(b, "bandgrad bandgradunten");
            VisualElement z = Kasten(b, "fussreihe");
            VisualElement p = Kasten(z, "zeile phasenreihe");
            string[] n = { "Verstärken", "Angreifen", "Verlegen" };
            for (int i = 0; i < 3; i++)
            {
                if (i > 0) Bild(p, "IconPfeil", "phasenpfeil", Matt);
                phasen[i] = Kasten(p, "zeile phase");
                phasenZahl[i] = Text(phasen[i], (i + 1).ToString(), "fett phasenzahl");
                phasenHaken[i] = Bild(phasen[i], "IconHaken", "phasenhaken aus", Matt);
                Text(phasen[i], n[i], "fett phasenname");
            }

            werkzeug = Kasten(z, "zeile werkzeug");
            vorratTeil = Kasten(werkzeug, "zeile vorrat");
            vorratZahl = Text(vorratTeil, "0", "fett vorratzahl");
            vorratWort = Text(vorratTeil, "", "text umbruch vorratwort");
            setzenTeil = Kasten(werkzeug, "zeile");
            Text(setzenTeil, "Je Klick", "text matt jeklick");
            VisualElement w = Kasten(setzenTeil, "zeile wahl");
            string[] sn = { "1", "5", "Alle" };
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                schrittFeld[i] = Kasten(w, "wahlfeld schrittfeld" + (i == 0 ? " erstes" : ""), true);
                Text(schrittFeld[i], sn[i], "fett wahltext");
                schrittFeld[i].RegisterCallback<ClickEvent>(e => { Klang.Spiel(Ton.Klick); SetzeSchritt(k); });
            }
            bunkerKnopf = Knopf(setzenTeil, "Bunker bauen", "bunkerknopf", () =>
            {
                string grund = !darfHandeln ? "Du bist gerade nicht dran" : stand.phase != Phase.Verstaerken ? "Bunker baust du beim Verstärken" : stand.vorrat < Zahlen.BunkerKosten ? "Ein Bunker kostet " + Zahlen.BunkerKosten + " Truppen" : null;
                if (grund != null) { Hinweis(grund, true); return; }
                SetzeBunkerModus(!bunkerModus);
            }, "Bunker");
            hinweisTeil = Kasten(werkzeug, "zeile dehn");
            phasenText = Text(hinweisTeil, "", "text umbruch dehn phasentext");
            SetzeSchritt(0);

            zurueckKnopf = Knopf(z, null, "nurbild", NimmZurueck, "Zurueck");
            weiterKnopf = Knopf(z, "Weiter", "weiter", GehWeiter, null, Ton.Klick);
            weiterText = weiterKnopf.Q<Label>();
            Bild(weiterKnopf, "IconPfeil", "weiterpfeil");
        }

        // ---------- Zeigen ----------

        /// <summary>Spielanzeige ein- oder ausblenden (aus während Übergabe, Zeitraffer, Ende).</summary>
        public void Spielansicht(bool an)
        {
            if (!Bereit()) return;
            Zeige(feld, an);
            if (an) { SchliesseTitel(); Zeige(ende, false); }
            else
            {
                Zeige(gebietskarte, false);
                gebietGezeigt = -1;
                ZeigeTat(angriffskarte, false);
                ZeigeTat(mengenkarte, false);
                ZeigeChronik(false);
                ZeigeGeheim(false);
                Zeige(markenGrund, false);
                Zeige(kampfstand, false);
            }
        }

        /// <summary>Beschriftung des Umschalters. Auf der flachen Karte klappen die Tafeln an den Seiten zu.</summary>
        public void Flach(bool karte)
        {
            if (!Bereit()) return;
            flach = karte;
            Klasse(feld, "flach", karte);
            Schreibe(kartenText, karte ? "Globus" : "Karte");
            SetzeBild(kartenKnopf.Q(className: "knopficon"), karte ? "IconGlobus" : "IconKarte");
            foreach (Tafel t in tafeln) Klasse(t.ganz, "zu", t.zu[karte ? 1 : 0]);
        }

        /// <summary>Alle Zahlen neu zeichnen. kannZurueck = Rückgängig geht, darfHandeln = der Mensch am Zug darf gerade klicken.</summary>
        public void Aktualisiere(Spielstand s, bool kannZurueck, bool darfHandeln)
        {
            if (s == null || !Bereit()) return;
            if (stand != s) handStand = zielStand = null;
            stand = s;
            bool durfte = this.darfHandeln;
            this.darfHandeln = darfHandeln = darfHandeln && !s.Dran.Computer && s.sieger < 0;
            darfZurueck = kannZurueck && darfHandeln;
            if (s.phase != altePhase || (darfHandeln && !durfte)) tastenAb = Mathf.Max(tastenAb, Time.unscaledTime + 0.35f);
            altePhase = s.phase;
            MerkePraemie(s);
            MalePlaetze(s);
            MaleLage(s);
            MaleZiele(s);
            MaleHand(s);
            MalePosten(s);
            MaleUnten(s);
            if (chronikOffen) FuelleChronik();
        }

        /// <summary>Die Prämie löscht der Spielstand beim Zugbeginn, sie steckt dann nur noch im Vorrat. Hier wird sie für die Aufschlüsselung festgehalten.</summary>
        void MerkePraemie(Spielstand s)
        {
            int zug = s.runde * 10 + s.amZug;
            if (zug == praemieZug && s.Dran.zuege == alteZuege) return;
            praemieZug = zug;
            alteZuege = s.Dran.zuege;
            int[] n = s.Nachschub(s.amZug);
            praemie = s.phase == Phase.Verstaerken ? Mathf.Max(0, s.vorrat - n[0] - n[1] - n[2]) : 0;
        }

        void MalePlaetze(Spielstand s)
        {
            string neu = s.spieler.Count + (s.teams ? "t" : "e");
            if (neu != plaetzeStand || plaetze.Count != s.spieler.Count) { plaetzeStand = neu; BauePlaetze(s); }
            for (int i = 0; i < plaetze.Count; i++)
            {
                Platz p = plaetze[i];
                Spieler sp = s.spieler[i];
                bool dran = i == s.amZug && s.sieger < 0;
                Klasse(p.ganz, "dran", dran);
                Faerbe(p.ganz, dran ? i : -2);
                Schreibe(p.name, sp.name);
                Schreibe(p.gebiete, s.Anzahl(i).ToString());
                Schreibe(p.truppen, s.Truppen(i).ToString());
                Schreibe(p.sterne, s.SterneVon(i).ToString());
                Zeige(p.computer, sp.Computer);
                Zeige(p.stern, s.SterneSoll > 0);
                Schreibe(p.soll, "/" + s.SterneSoll);
                Klasse(p.ganz, "raus", sp.raus);
                Zeige(p.zahlen, !sp.raus);
                Zeige(p.raus, sp.raus);
                Schreibe(p.raus, sp.aufstandVerbraucht ? "ausgeschieden" : "Aufstand naht");
            }
        }

        void BauePlaetze(Spielstand s)
        {
            platzReihe.Clear();
            plaetze.Clear();
            Klasse(platzReihe, "eng", s.spieler.Count > 4);
            for (int i = 0; i < s.spieler.Count; i++)
            {
                var p = new Platz { ganz = Kasten(platzReihe, "platz" + (i == 0 ? " erster" : "")) };
                p.farbe = Kasten(p.ganz, "platzfarbe " + F(i));
                VisualElement t = Kasten(p.ganz, "spalte dehn platztext");
                p.name = Text(t, "", "fett platzname");
                p.zahlen = Kasten(t, "zeile platzzahlen");
                Bild(p.zahlen, "IconGebiet", "platzmini ton");
                p.gebiete = Text(p.zahlen, "", "text platzzahl");
                Bild(p.zahlen, "IconTruppe", "platzmini ton");
                p.truppen = Text(p.zahlen, "", "text platzzahl");
                p.team = Bild(p.zahlen, "Icon" + TeamIcon[s.spieler[i].team % 2], "platzicon ton");
                Zeige(p.team, s.teams);
                p.computer = Bild(p.zahlen, "IconComputer", "platzicon ton");
                p.raus = Text(t, "", "text platzraus aus");
                p.stern = Kasten(p.ganz, "zeile platzstern");
                Bild(p.stern, "IconStern", "platzsternicon");
                p.sterne = Text(p.stern, "", "fett platzsterne");
                p.soll = Text(p.stern, "", "text platzsoll");
                plaetze.Add(p);
            }
        }

        void MaleLage(Spielstand s)
        {
            Schreibe(lageTafel.rechts, "Runde " + s.runde + (Zahlen.RundenMax > 0 && s.sterneZumSieg > 0 ? " / " + Zahlen.RundenMax : ""));
            Schreibe(lageTafel.kurz, Worte.Name(s.lage));
            for (int n = 0; n < 2; n++)
            {
                Weltlage l = n == 0 ? s.lage : s.lageDann;
                SetzeBild(lageBild[n], "Icon" + LageIcon[(int)l], n == 0 ? Papier : Tinte);
                Schreibe(lageName[n], Worte.Name(l));
                string t = l == Weltlage.Ruhig ? "" : s.LageText(n == 1);
                Schreibe(lageText[n], t);
                Zeige(lageText[n], t.Length > 0);
            }
            // Der Streifen läuft von 180° West bis 180° Ost, das Nachtbild ist genau eine Welt breit mit der Nacht in seiner Mitte.
            float mitte = Mathf.Repeat(s.sonne + 180f, 360f) / 360f * 100f, links = Mathf.Repeat(mitte + 50f, 100f) - 50f;
            nacht[0].style.left = Length.Percent(links);
            nacht[1].style.left = Length.Percent(links > 0f ? links - 100f : links + 100f);
            sonneBild.style.left = Length.Percent(mitte);
            bool finster = s.lage == Weltlage.Finsternis;
            Zeige(sonneBild, !finster);
            Klasse(nacht[0], "voll", finster);
            Klasse(nacht[1], "voll", finster);
        }

        void MaleZiele(Spielstand s)
        {
            int wer = s.amZug;
            var b = new System.Text.StringBuilder();
            b.Append(s.SterneSoll).Append('/').Append(wer);
            for (int i = 0; i < s.ziele.Count; i++) b.Append('|').Append(s.zielVon[i]).Append(',').Append(s.Stand((Ziel)s.ziele[i], wer));
            foreach (Spieler p in s.spieler) b.Append(p.name);
            string neu = b.ToString();
            if (neu != zielStand)
            {
                zielStand = neu;
                zielListe.Clear();
                Schreibe(zielTafel.rechts, s.SterneSoll > 0 ? s.SterneSoll + " zum Sieg" : "");
                if (s.SterneSoll <= 0) Text(zielListe, "Weltherrschaft: Es gewinnt, wer als Letzter noch Gebiete hat.", "text umbruch zielaufgabe");
                else for (int i = 0; i < s.ziele.Count; i++) Zielzeile(s, (Ziel)s.ziele[i], s.zielVon[i], wer);
            }
            Geheimauftrag g = s.Dran.geheim;
            bool gibt = g.region >= 0 || g.spieler >= 0 || g.orte.Length > 0;
            Zeige(geheimKnopf, gibt && !s.Dran.Computer);
            Klasse(geheimKnopf, "erfuellt", g.erfuellt);
            Schreibe(geheimName, g.erfuellt ? "Geheimauftrag erfüllt" : "Mein Geheimauftrag");
            if (!gibt || s.Dran.Computer) ZeigeGeheim(false);
        }

        void Zielzeile(Spielstand s, Ziel z, int von, int wer)
        {
            int soll = s.Soll(z), ist = Mathf.Min(s.Stand(z, wer), soll);
            VisualElement k = Kasten(zielListe, "zeile ziel" + (von >= 0 ? " geholt" : ""), true);
            Bild(k, "Icon" + ZielIcon[(int)z], "zielicon", von >= 0 ? Matt : Tinte);
            VisualElement t = Kasten(k, "spalte dehn");
            Text(t, Worte.Name(z), "fett zielname");
            if (von < 0) Text(t, Worte.Aufgabe(z, soll), "text umbruch zielaufgabe");
            else
            {
                VisualElement w = Kasten(t, "zeile");
                Kasten(w, "farbfleck " + F(von));
                Text(w, "Geholt von " + s.spieler[von].name, "text kurz dehn");
            }
            if (von >= 0) Bild(k, "IconStern", "zielstern", Ocker);
            else
            {
                VisualElement r = Kasten(k, "zeile zielstand");
                Text(r, ist.ToString(), "fett zielist" + (ist >= soll ? " voll" : ""));
                Text(r, "/" + soll, "text zielsoll");
            }
            k.RegisterCallback<ClickEvent>(e => { int g = ZielOrt(z); if (g >= 0) { Klang.Spiel(Ton.Klick); ZeigeGebiet?.Invoke(g); } });
        }

        /// <summary>Ein Gebiet, das für dieses Ziel noch fehlt (sonst eins, das zählt). -1 = das Ziel hat keinen Ort.</summary>
        int ZielOrt(Ziel z)
        {
            Spielstand s = stand;
            int wer = s.amZug;
            Func<int, bool> passt;
            switch (z)
            {
                case Ziel.ZweiRegionen:
                    int best = Enumerable.Range(0, Welt.Regionen).Where(r => !s.HatRegion(wer, r)).OrderBy(r => Welt.Gebiete[r].Count(g => !s.Unser(wer, g))).DefaultIfEmpty(0).First();
                    passt = g => Welt.Region(g) == best;
                    break;
                case Ziel.Hauptstadtfall: passt = g => s.gebiete[g].hauptstadtVon >= 0 && !s.Freund(wer, s.gebiete[g].hauptstadtVon); break;
                case Ziel.PolZuPol: bool nord = s.Eigene(wer).Any(g => Welt.Region(g) == 0); passt = g => Welt.Region(g) == (nord ? Welt.Regionen - 1 : 0); break;
                case Ziel.Seemacht: passt = Welt.HatSeeweg; break;
                case Ziel.Vulkanfuerst: passt = Welt.Vulkan; break;
                case Ziel.Goliath: passt = g => s.gebiete[g].truppen >= s.Soll(z); break;
                case Ziel.Nachtjaeger: passt = s.Nacht; break;
                default: return -1;
            }
            int heim = s.Dran.hauptstadt;
            return Enumerable.Range(0, Welt.Zahl).Where(g => passt(g) && !s.Unser(wer, g)).OrderBy(g => Welt.Winkel(heim, g)).DefaultIfEmpty(-1).First();
        }

        void ZeigeLage(bool dann)
        {
            if (stand == null) return;
            Weltlage l = dann ? stand.lageDann : stand.lage;
            int[] o = dann ? stand.lageOrtDann : stand.lageOrt;
            if (o == null || o.Length == 0) return;
            Klang.Spiel(Ton.Klick);
            ZeigeGebiet?.Invoke(l == Weltlage.Sturm ? WeltDaten.Seeweg[o[0] * 2] : l == Weltlage.Aufschwung ? Welt.Gebiete[o[0]][0] : o[0]);
        }

        void ZeigeGeheim(bool an)
        {
            an = an && stand != null && !stand.Dran.Computer && Sichtbar(geheimKnopf);
            if (an == Sichtbar(geheimBlatt)) return;
            geheimBlatt.Clear();
            if (an)
            {
                Klang.Spiel(Ton.Papier);
                Text(geheimBlatt, "NUR FÜR " + Versal(stand.Dran.name), "titel tafeltitel");
                Text(geheimBlatt, stand.GeheimText(stand.amZug), "kursiv umbruch geheimtext");
                Text(geheimBlatt, stand.Dran.geheim.erfuellt ? "Erfüllt, der Stern gehört dir." : "Zählt, wenn es am Ende deines Zugs so ist.", "text matt umbruch");
            }
            Zeige(geheimBlatt, an);
        }

        void MalePosten(Spielstand s)
        {
            bool jetzt = s.phase == Phase.Verstaerken;
            int[] n = s.Nachschub(s.amZug);
            if (jetzt) n[3] = praemie;
            Schreibe(postenTitel, jetzt ? "NACHSCHUB" : "NÄCHSTE RUNDE");
            Schreibe(postenSumme, "+" + n.Sum());
            for (int i = 0; i < 4; i++) { Schreibe(postenZahl[i], n[i].ToString()); Klasse(postenZahl[i], "null", n[i] == 0); }
        }

        // ---------- Befehlskarten ----------

        static bool BrauchtGebiet(Karte k) => k == Karte.Nachschub || k == Karte.Sabotage || k == Karte.Verdunkelung;

        /// <summary>Warum die Karte gerade nicht geht. null = sie geht (Gebiet oder Gegner wählt man danach).</summary>
        string KartenGrund(Karte k)
        {
            if (!darfHandeln) return "Du bist gerade nicht dran";
            string g = stand.Grund(Aktion.Spiele(k));
            return g != null && g.StartsWith("Wähle", StringComparison.Ordinal) ? null : g;
        }

        void MaleHand(Spielstand s)
        {
            if (kartenWahl != null && (s.Dran.Computer || !s.Dran.karten.Contains((int)kartenWahl.Value) || (darfHandeln && KartenGrund(kartenWahl.Value) != null)))
            {
                kartenWahl = null;
                KarteGewaehlt?.Invoke(null);
            }
            Schreibe(handTafel.kurz, s.Dran.karten.Count.ToString());
            Schreibe(handTafel.rechts, s.Dran.karten.Count + " / " + Zahlen.KartenMax);
            string neu = s.amZug + "/" + string.Join(",", s.Dran.karten) + "/" + s.phase + "/" + s.kartenGespielt + "/" + darfHandeln + "/" + kartenWahl;
            if (neu == handStand) return;
            handStand = neu;
            handListe.Clear();
            if (s.Dran.Computer) { Text(handListe, s.Dran.name + " hält die Karten verdeckt.", "text matt umbruch handleer"); return; }
            if (s.Dran.karten.Count == 0) { Text(handListe, "Noch keine. Wer in seinem Zug etwas erobert, zieht am Ende eine Karte.", "text matt umbruch handleer"); return; }
            var arten = s.Dran.karten.Distinct().OrderBy(x => x).ToList();
            Klasse(handListe, "eng", arten.Count > 3);
            foreach (int a in arten) Handkarte((Karte)a, s.Dran.karten.Count(x => x == a));
        }

        void Handkarte(Karte k, int anzahl)
        {
            string grund = KartenGrund(k);
            bool gewaehlt = kartenWahl == k;
            VisualElement z = Kasten(handListe, "zeile handkarte" + (grund == null ? " frei" : "") + (gewaehlt ? " gewaehlt" : ""), true);
            VisualElement b = Kasten(z, "handbild");
            Bild(b, "Icon" + k, "handicon", Papier);
            VisualElement t = Kasten(z, "spalte dehn");
            Text(t, Worte.Name(k) + (anzahl > 1 ? " ×" + anzahl : ""), "fett handname");
            Text(t, gewaehlt && BrauchtGebiet(k) ? "Klicke jetzt ein Gebiet an" : Worte.Wirkung(k), "text umbruch handtext");
            if (gewaehlt && !BrauchtGebiet(k)) Knopf(z, "Spielen", "haupt winzig", () => { kartenWahl = null; handStand = null; Gewollt?.Invoke(Aktion.Spiele(k)); }, null, Ton.KarteSpielen);
            z.RegisterCallback<PointerEnterEvent>(e => Klasse(z, "offen", true));
            z.RegisterCallback<PointerLeaveEvent>(e => Klasse(z, "offen", false));
            z.RegisterCallback<ClickEvent>(e =>
            {
                if (grund != null) { Hinweis(grund, true); return; }
                Klang.Spiel(Ton.Waehlen);
                if (k == Karte.Waffenruhe) { WaehleKarte(null); OeffneWaffenruhe(); return; }
                WaehleKarte(kartenWahl == k ? (Karte?)null : k);
            });
        }

        void WaehleKarte(Karte? k)
        {
            Karte? alt = kartenWahl;
            if (alt == k) return;
            if (k != null) SetzeBunkerModus(false);
            kartenWahl = k;
            if (stand != null) MaleHand(stand);
            if (k != null && BrauchtGebiet(k.Value)) KarteGewaehlt?.Invoke(k);
            else if (alt != null && BrauchtGebiet(alt.Value)) KarteGewaehlt?.Invoke(null);
        }

        // ---------- Phasen ----------

        void MaleUnten(Spielstand s)
        {
            int p = s.phase == Phase.Verstaerken ? 0 : s.phase == Phase.Verlegen ? 2 : 1;
            for (int i = 0; i < 3; i++)
            {
                Faerbe(phasen[i], i == p && s.sieger < 0 ? s.amZug : -2);
                Klasse(phasen[i], "jetzt", i == p && s.sieger < 0);
                Zeige(phasenZahl[i], i >= p);
                Zeige(phasenHaken[i], i < p);
            }
            bool setzen = p == 0 && !s.Dran.Computer;
            Zeige(setzenTeil, setzen);
            Zeige(vorratTeil, p == 0);
            Zeige(hinweisTeil, !setzen);
            Schreibe(vorratZahl, s.vorrat.ToString());
            Schreibe(vorratWort, s.vorrat == 1 ? "Truppe\nzu setzen" : "Truppen\nzu setzen");
            Schreibe(phasenText, Anweisung(s));
            if (bunkerModus && (!setzen || !darfHandeln || s.vorrat < Zahlen.BunkerKosten || s.vorrat != bunkerVorrat)) SetzeBunkerModus(false);
            Klasse(bunkerKnopf, "gesperrt", !darfHandeln || s.vorrat < Zahlen.BunkerKosten);
            Klasse(zurueckKnopf, "gesperrt", !darfZurueck);
            bool geht = darfHandeln && (s.phase == Phase.Nachruecken || s.Grund(Aktion.Weiter()) == null);
            Klasse(weiterKnopf, "gesperrt", !geht);
            Faerbe(weiterKnopf, s.amZug);
            Schreibe(weiterText, s.sieger >= 0 ? "Vorbei" : s.Dran.Computer ? "Computer zieht" : p == 0 ? "Zum Angriff" : p == 1 ? "Zum Verlegen" : "Zug beenden");
        }

        static string Anweisung(Spielstand s)
        {
            if (s.Dran.Computer) return s.Dran.name + " überlegt.";
            switch (s.phase)
            {
                case Phase.Angreifen:
                    if (s.luft == 1) return "Luftlandung: Wähle dein Gebiet, dann ein beliebiges Ziel auf der Erde.";
                    if (s.luft == 2) return "Die Luftlandung läuft. Greife dort noch einmal an oder wähle ein neues Ziel.";
                    return "Klicke auf dein Gebiet, dann auf den Gegner daneben.";
                case Phase.Nachruecken: return "Wie viele Truppen ziehen in " + Welt.Name(s.nachNach) + " ein?";
                case Phase.Verlegen: return s.verlegungen < 1 ? "Verlegt. Beende jetzt deinen Zug." : (s.verlegungen == 1 ? "Einmal Truppen verlegen: " : "Noch " + s.verlegungen + "-mal verlegen: ") + "Klicke auf Start, dann auf Ziel.";
                default: return "";
            }
        }

        void SetzeSchritt(int i)
        {
            Schritt = Schritte[i];
            for (int k = 0; k < 3; k++) Klasse(schrittFeld[k], "an", k == i);
        }

        int bunkerVorrat;

        void SetzeBunkerModus(bool an)
        {
            if (an == bunkerModus) return;
            bunkerModus = an;
            if (an) { WaehleKarte(null); bunkerVorrat = stand.vorrat; Hinweis("Klicke auf dein Gebiet. Der Bunker kostet " + Zahlen.BunkerKosten + " Truppen.", false); }
            Klasse(bunkerKnopf, "gewaehlt", an);
            BunkerModus?.Invoke(an);
        }

        void GehWeiter()
        {
            if (!darfHandeln) return;
            if (Sichtbar(mengenkarte) && mengeNachruecken) { BestaetigeMenge(); return; }
            Aktion a = Aktion.Weiter();
            string grund = stand.Grund(a);
            if (grund != null) { Hinweis(grund, true); return; }
            tastenAb = Time.unscaledTime + 0.35f;
            ZeigeTat(angriffskarte, false);
            ZeigeTat(mengenkarte, false);
            SetzeBunkerModus(false);
            WaehleKarte(null);
            Gewollt?.Invoke(a);
        }

        void NimmZurueck()
        {
            if (!darfZurueck) { if (darfHandeln) Hinweis("Hier gibt es nichts zurückzunehmen", true); return; }
            Rueckgaengig?.Invoke();
        }

        /// <summary>Kurzer Satz unten in der Mitte, verschwindet von selbst.</summary>
        public void Hinweis(string text, bool fehler)
        {
            if (!Bereit()) return;
            hinweisWeg?.Pause();
            Zeige(hinweis, !string.IsNullOrEmpty(text));
            if (string.IsNullOrEmpty(text)) return;
            if (fehler) Klang.Spiel(Ton.Fehler);
            hinweis.text = text;
            Klasse(hinweis, "fehler", fehler);
            hinweis.BringToFront();
            hinweisWeg = hinweis.schedule.Execute(() => Zeige(hinweis, false));
            hinweisWeg.ExecuteLater(1800 + 45 * text.Length);
        }
    }
}
