using System.Collections.Generic;
using Spiele.Inselreiche.Regeln;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spiele.Inselreiche
{
    /// <summary>Die Spielansicht: Ruhm, Wetter, Aufträge, Drachenglut, Lager, Taten.</summary>
    public sealed partial class Oberflaeche
    {
        sealed class TatKarte { public Tat tat; public VisualElement feld, kosten; public Label name; public bool frei; public string grund; }
        sealed class RuhmSeite { public VisualElement tafel, krone, drache; public Label name, zahl, dran; public List<VisualElement> perlen = new List<VisualElement>(); }

        VisualElement leiste, wetterBild, tatInfo, unten;
        Label wetterName, wetterText, rundeText, lagerTitel, glutText, hinweis;
        readonly VisualElement[] vorBild = new VisualElement[2];
        readonly Label[] vorText = new Label[2];
        readonly RuhmSeite[] ruhm = new RuhmSeite[2];
        readonly VisualElement[] auftragZeile = new VisualElement[3];
        readonly List<VisualElement> glutPerlen = new List<VisualElement>();
        readonly VisualElement[] lagerFach = new VisualElement[4];
        readonly Label[] lagerZahl = new Label[4], fremdZahl = new Label[4];
        VisualElement fremdWappen, lagerWappen;
        readonly List<TatKarte> karten = new List<TatKarte>();
        Button zugKnopf, zurueckKnopf;
        Label zugText;
        Tat? auswahl;
        bool darfHandeln, darfZurueck;

        // Lager zählt hoch
        readonly int[] gezeigt = new int[4], lagerZiel = new int[4];
        int[][] zuletzt;
        int lagerTeam = -1;
        float zaehlUhr;
        IVisualElementScheduledItem hinweisWeg;

        static readonly Tat[] Leiste = { Tat.Erschliessen, Tat.Dorf, Tat.Burg, Tat.Hafen, Tat.Wunder, Tat.Ritter, Tat.Tausch, Tat.Handel, Tat.Wetterzauber };

        void BaueLeiste()
        {
            leiste = Kasten(wurzel, "leiste aus");
            BaueWetter();
            BaueRuhm();
            BaueAuftraege();
            BaueLager();
            BaueTaten();
            BaueZugknoepfe();
            hinweis = Text(wurzel, "", "hinweis aus");
        }

        void BaueWetter()
        {
            VisualElement w = Kasten(leiste, "rahmen wetter", true);
            VisualElement oben = Kasten(w, "zeile");
            VisualElement s = Bild(oben, "Scheibe", "wetterscheibe");
            wetterBild = Bild(s, "IconSonne", "wettericon");
            VisualElement t = Kasten(oben, "spalte dehn");
            wetterName = Text(t, "", "titel wettername");
            wetterText = Text(t, "", "text matt umbruch");
            VisualElement v = Kasten(w, "vorhersage");
            for (int i = 0; i < 2; i++)
            {
                VisualElement z = Kasten(v, "vorzeile");
                vorBild[i] = Bild(z, "IconSonne", "voricon");
                vorText[i] = Text(z, "", "text matt");
            }
        }

        void BaueRuhm()
        {
            VisualElement r = Kasten(leiste, "ruhm");
            for (int t = 0; t < 2; t++)
            {
                if (t == 1)
                {
                    VisualElement m = Bild(r, "Scheibe", "rundenscheibe");
                    Text(m, "Runde", "titel rundentitel");
                    rundeText = Text(m, "1", "zahl rundenzahl");
                }
                var s = new RuhmSeite();
                VisualElement k = Kasten(r, "tafel ruhmteam " + (t == 0 ? "links" : "rechts"), true);
                s.tafel = k;
                VisualElement schein = Bild(k, "Schein", "dranschein", Mass.TeamLicht[t]);
                schein.SendToBack();
                Bild(k, "Wappen" + t, "ruhmwappen");
                VisualElement sp = Kasten(k, "ruhmspalte");
                VisualElement kopf = Kasten(sp, "ruhmkopf");
                s.name = Text(kopf, "", "titel ruhmname");
                s.krone = Bild(kopf, "IconKrone", "abzeichen", Messingtext);
                s.drache = Bild(kopf, "IconDrache", "abzeichen", new Color(1f, 0.55f, 0.25f));
                s.dran = Text(kopf, "am Zug", "text drantext");
                s.dran.style.color = TeamHell(t);
                VisualElement p = Kasten(sp, "perlen");
                for (int i = 0; i < Zahlen.Ziel; i++) s.perlen.Add(Bild(p, "Perle", "ruhmperle"));
                s.zahl = Text(k, "0", "zahl ruhmzahl");
                ruhm[t] = s;
            }
        }

        void BaueAuftraege()
        {
            VisualElement r = Kasten(leiste, "rechtsoben");
            VisualElement a = Kasten(r, "rahmen auftraege", true);
            Text(a, "Aufträge", "titel kopfzeile");
            for (int i = 0; i < 3; i++) auftragZeile[i] = Kasten(a, "auftrag");
            VisualElement g = Kasten(r, "tafel glut", true);
            VisualElement z = Kasten(g, "zeile");
            Bild(z, "IconDrache", "gluticon", new Color(1f, 0.55f, 0.25f));
            VisualElement p = Kasten(z, "perlen");
            for (int i = 0; i < Zahlen.GlutVoll; i++) glutPerlen.Add(Bild(p, "Perle", "glutperle"));
            glutText = Text(g, "", "text matt mitte");
        }

        void BaueLager()
        {
            VisualElement l = Kasten(leiste, "rahmen lager", true);
            VisualElement kopf = Kasten(l, "zeile");
            lagerWappen = Bild(kopf, "Wappen0", "miniwappen");
            lagerTitel = Text(kopf, "", "titel lagertitel");
            VisualElement z = Kasten(l, "zeile lagerreihe");
            for (int i = 0; i < 4; i++)
            {
                VisualElement f = lagerFach[i] = Kasten(z, "fach");
                Bild(f, WareIcon(i), "fachicon", WarenFarbe[i]);
                lagerZahl[i] = Text(f, "0", "zahl fachzahl");
                Text(f, Worte.Name((Ware)i), "text matt fachname");
            }
            VisualElement u = Kasten(l, "zeile fremd");
            fremdWappen = Bild(u, "Wappen1", "miniwappen");
            for (int i = 0; i < 4; i++)
            {
                VisualElement f = Kasten(u, "fremdfach");
                Bild(f, WareIcon(i), "fremdicon", WarenFarbe[i]);
                fremdZahl[i] = Text(f, "0", "fett fremdzahl");
            }
        }

        void BaueTaten()
        {
            unten = Kasten(leiste, "taten");
            tatInfo = Kasten(leiste, "tafel tatinfo aus");
            for (int i = 0; i < Leiste.Length; i++)
            {
                if (i == 6) Kasten(unten, "taten-luecke");
                var k = new TatKarte { tat = Leiste[i] };
                VisualElement f = Kasten(unten, "tatkarte", true);
                k.feld = f;
                Text(f, (i + 1).ToString(), "fett taste");
                Bild(f, "Icon" + TatIcon(k.tat), "taticon");
                k.name = Text(f, k.tat == Tat.Wetterzauber ? "Zauber" : Worte.Name(k.tat), "fett tatname");
                k.kosten = Kasten(f, "kostenreihe");
                f.RegisterCallback<ClickEvent>(e => KarteGeklickt(k));
                f.RegisterCallback<PointerEnterEvent>(e => ZeigeTatInfo(k));
                f.RegisterCallback<PointerLeaveEvent>(e => Zeige(tatInfo, false));
                karten.Add(k);
            }
        }

        void BaueZugknoepfe()
        {
            VisualElement r = Kasten(leiste, "zugknoepfe");
            VisualElement z = Kasten(r, "zeile zugreihe");
            Knopf(z, "Chronik", "holz klein dehn", () => ZeigeChronik(!chronikOffen), "Buch");
            Knopf(z, null, "holz klein nuricon", OeffneMenue, "Menue");
            zurueckKnopf = Knopf(r, "Rückgängig", "holz klein", NimmZurueck, "Zurueck");
            zugKnopf = Knopf(r, "Zug beenden", "messing gross", BeendeZug, null, Ton.ZugEnde);
            zugText = zugKnopf.Q<Label>();
        }

        /// <summary>Spielanzeige ein- oder ausblenden (aus während Auftritt, Übergabe, Rückblick).</summary>
        public void Spielansicht(bool an)
        {
            if (!Bereit()) return;
            Zeige(leiste, an);
            if (an) { SchliesseTitel(); Zeige(ende, false); }
            else { Zeige(feldkarte, false); Zeige(feldmenue, false); Zeige(kampfkarte, false); Zeige(tatInfo, false); ZeigeChronik(false); Zeige(markenGrund, false); }
            PruefeHilfe();
        }

        /// <summary>Alle Zahlen neu zeichnen: Waren, Ruhm beider Teams, Wetter und Vorhersage, Glut, Aufträge, Kosten, Chronik.</summary>
        public void Aktualisiere(Spielstand s, bool darfRueckgaengig)
        {
            if (s == null || !Bereit()) return;
            if (stand != s) { zuletzt = null; lagerTeam = -1; }
            stand = s;
            darfHandeln = !s.Dran.computer && s.sieger < 0;
            darfZurueck = darfRueckgaengig && darfHandeln;

            // Wetter
            SetzeBild(wetterBild, "Icon" + WetterIcon[(int)s.wetter], WetterFarbe[(int)s.wetter]);
            wetterName.text = Worte.Name(s.wetter);
            wetterText.text = Worte.Wirkung(s.wetter);
            for (int i = 0; i < 2 && i < s.vorhersage.Length; i++)
            {
                int w = (int)s.vorhersage[i];
                SetzeBild(vorBild[i], "Icon" + WetterIcon[w], WetterFarbe[w]);
                vorText[i].text = (i == 0 ? "Als Nächstes: " : "Danach: ") + Worte.Name((Wetter)w);
            }

            // Ruhm
            rundeText.text = s.runde.ToString();
            for (int t = 0; t < 2; t++)
            {
                RuhmSeite r = ruhm[t];
                int n = s.Ruhm(t);
                r.name.text = s.teams[t].name;
                r.zahl.text = n.ToString();
                for (int i = 0; i < r.perlen.Count; i++) SetzeBild(r.perlen[i], i < n ? "Ruhm" + t : "Perle");
                Zeige(r.krone, s.groesstesReich == t);
                Zeige(r.drache, s.drachenTeam == t);
                Zeige(r.dran, s.amZug == t);
                Klasse(r.tafel, "dran", s.amZug == t);
            }

            // Aufträge
            for (int i = 0; i < 3; i++)
            {
                VisualElement z = auftragZeile[i];
                z.Clear();
                Zeige(z, i < s.auftraege.Length);
                if (i >= s.auftraege.Length) continue;
                Auftrag a = s.auftraege[i];
                int von = s.auftragVon[i];
                VisualElement kopf = Kasten(z, "zeile zwischen");
                Text(kopf, Worte.Name(a), "fett auftragname");
                if (von >= 0) Bild(kopf, "Wappen" + von, "auftragwappen");
                else
                {
                    VisualElement st = Kasten(kopf, "zeile");
                    for (int t = 0; t < 2; t++)
                    {
                        Label l = Text(st, Mathf.Min(s.Fortschritt(a, t), Spielstand.Noetig(a)) + "/" + Spielstand.Noetig(a), "fett auftragstand");
                        l.style.color = TeamHell(t);
                    }
                }
                Text(z, von >= 0 ? "Erfüllt von " + s.teams[von].name : Worte.Ziel(a), "text matt");
            }

            // Glut
            for (int i = 0; i < glutPerlen.Count; i++) SetzeBild(glutPerlen[i], i < s.glut ? "PerleGlut" : "Perle");
            glutText.text = s.drachenTeam >= 0 ? "Fliegt für " + s.teams[s.drachenTeam].name : "Bei " + Zahlen.GlutVoll + " trifft er " + s.teams[DrachenOpfer(s)].name;

            // Lager: eigenes groß, fremdes klein. Spielt der Computer, bleibt das eigene Lager das der Menschen.
            int wir = s.Dran.computer ? 1 - s.amZug : s.amZug;
            SetzeBild(lagerWappen, "Wappen" + wir);
            SetzeBild(fremdWappen, "Wappen" + (1 - wir));
            lagerTitel.text = "Lager " + s.teams[wir].name;
            for (int i = 0; i < 4; i++)
            {
                int neu = s.teams[wir].waren[i], alt = zuletzt == null ? neu : zuletzt[wir][i];
                if (lagerTeam != wir) gezeigt[i] = alt;
                lagerZiel[i] = neu;
                lagerZahl[i].text = gezeigt[i].ToString();
                if (neu != alt && Sichtbar(leiste)) Schwebe(lagerFach[i], neu - alt);
                fremdZahl[i].text = s.teams[1 - wir].waren[i].ToString();
            }
            lagerTeam = wir;
            zuletzt = new[] { (int[])s.teams[0].waren.Clone(), (int[])s.teams[1].waren.Clone() };

            // Taten
            foreach (TatKarte k in karten) PruefeKarte(s, k);
            Klasse(zurueckKnopf, "gesperrt", !darfZurueck);
            Klasse(zugKnopf, "gesperrt", !darfHandeln);
            zugText.text = s.Dran.computer && s.sieger < 0 ? "Gegner überlegt" : "Zug beenden";
            Klasse(unten, "ruht", !darfHandeln);

            if (chronikOffen) FuelleChronik();
            fensterNeu?.Invoke();
            PruefeHilfe();
        }

        static int DrachenOpfer(Spielstand s) => s.drachenTeam >= 0 ? 1 - s.drachenTeam : s.Ruhm(0) == s.Ruhm(1) ? s.amZug : s.Ruhm(0) > s.Ruhm(1) ? 0 : 1;

        void PruefeKarte(Spielstand s, TatKarte k)
        {
            int[] haben = s.Dran.waren, preis = Zahlen.Kosten(k.tat);
            k.kosten.Clear();
            switch (k.tat)
            {
                case Tat.Tausch:
                    k.frei = false;
                    foreach (int w in haben) if (w >= s.Kurs(s.amZug)) k.frei = true;
                    k.grund = k.frei ? null : "Ihr braucht " + s.Kurs(s.amZug) + " gleiche Waren";
                    Text(k.kosten, s.Kurs(s.amZug) + " : 1", "fett kurs");
                    break;
                case Tat.Handel:
                    k.frei = Zahl(haben) + Zahl(s.teams[1 - s.amZug].waren) > 0;
                    k.grund = k.frei ? null : "Beide Lager sind leer";
                    Text(k.kosten, "frei", "fett kurs");
                    break;
                case Tat.Wetterzauber:
                    k.frei = haben[(int)Ware.Gold] >= Mathf.Min(Zahl(Zahlen.KostenWetterzauber), Zahl(Zahlen.KostenBlitz));
                    k.grund = k.frei ? null : "Es fehlt: " + Fehlt(Zahlen.KostenWetterzauber, haben);
                    Kosten(k.kosten, Zahlen.KostenWetterzauber, haben);
                    Text(k.kosten, "ab", "text ab").SendToBack();
                    break;
                default:
                    bool geld = s.Bezahlbar(s.amZug, preis);
                    k.frei = geld && s.Ziele(k.tat).Count > 0;
                    k.grund = k.frei ? null : !geld ? "Es fehlt: " + Fehlt(preis, haben) : KeinPlatz(k.tat);
                    Kosten(k.kosten, preis, haben);
                    // Ab drei Waren ein festes Raster aus zwei Spalten statt zentrierter Reste.
                    Klasse(k.kosten, "raster", k.kosten.childCount > 2);
                    break;
            }
            k.frei &= darfHandeln;
            Klasse(k.feld, "frei", k.frei);
            Klasse(k.feld, "gewaehlt", auswahl == k.tat || (k.tat == Tat.Wetterzauber && auswahl == Tat.Blitz));
        }

        static string KeinPlatz(Tat t)
        {
            switch (t)
            {
                case Tat.Erschliessen: return "Neben eurem Reich ist kein freies Land";
                case Tat.Dorf: return "Kein eigenes Feld ohne Dorf";
                case Tat.Burg: return "Dafür braucht ihr erst ein Dorf";
                case Tat.Hafen: return "Kein eigenes Küstenfeld ohne Hafen";
                case Tat.Wunder: return "Dafür braucht ihr erst eine Burg";
                case Tat.Ritter: return "Kein Dorf mit freiem Platz";
                default: return "Geht gerade nicht";
            }
        }

        static string Erklaerung(Tat t, int kurs)
        {
            switch (t)
            {
                case Tat.Erschliessen: return "Freies Feld neben eurem Reich. Bringt jede Runde 1 Ware.";
                case Tat.Dorf: return "Auf ein eigenes Feld. 1 Ruhm, 2 Waren je Ernte.";
                case Tat.Burg: return "Aus einem Dorf. 2 Ruhm, 3 Waren je Ernte, starke Mauern.";
                case Tat.Hafen: return "An der Küste. Der Markt tauscht dann " + Zahlen.KursHafen + " : 1.";
                case Tat.Wunder: return "Bei einer Burg. Jede der " + Zahlen.WunderStufen + " Stufen bringt 1 Ruhm.";
                case Tat.Ritter: return "In Dorf oder Burg. Kämpft, schützt und zähmt den Drachen.";
                case Tat.Tausch: return kurs + " gleiche Waren gegen 1 andere.";
                case Tat.Handel: return "Angebot an das andere Team. Es muss zustimmen.";
                default: return "Wetter rufen, Blitz schleudern oder das Drachenhorn blasen.";
            }
        }

        void ZeigeTatInfo(TatKarte k)
        {
            if (stand == null) return;
            tatInfo.Clear();
            Text(tatInfo, Erklaerung(k.tat, stand.Kurs(stand.amZug)), "text umbruch mitte");
            if (k.grund != null) Text(tatInfo, k.grund, "fett fehlt umbruch mitte");
            Zeige(tatInfo, true);
        }

        void KarteGeklickt(TatKarte k)
        {
            if (stand == null || !darfHandeln) return;
            if (!k.frei) { Klang.Spiel(Ton.Fehler); Hinweis(k.grund ?? "Geht gerade nicht", true); return; }
            Zeige(feldmenue, false);
            Zeige(kampfkarte, false);
            if (k.tat == Tat.Tausch || k.tat == Tat.Handel || k.tat == Tat.Wetterzauber)
            {
                if (auswahl != null) { Auswahl(null); TatGewaehlt?.Invoke(null); }
                Klang.Spiel(Ton.HoloAuf, 0.6f);
                if (k.tat == Tat.Tausch) OeffneMarkt(); else if (k.tat == Tat.Handel) OeffneHandel(); else OeffneZauber();
                return;
            }
            Tat? neu = auswahl == k.tat ? (Tat?)null : k.tat;
            Klang.Spiel(neu == null ? Ton.Klick : Ton.Waehlen);
            Auswahl(neu);
            TatGewaehlt?.Invoke(neu);
        }

        /// <summary>Markiert die gewählte Tat in der Leiste.</summary>
        public void Auswahl(Tat? tat)
        {
            if (!Bereit()) return;
            auswahl = tat;
            foreach (TatKarte k in karten) Klasse(k.feld, "gewaehlt", tat != null && (k.tat == tat || (k.tat == Tat.Wetterzauber && tat == Tat.Blitz)));
        }

        void BeendeZug()
        {
            if (!darfHandeln) return;
            Auswahl(null);
            Zeige(feldmenue, false);
            Gewollt?.Invoke(Aktion.Beende());
        }

        void NimmZurueck()
        {
            if (!darfZurueck) { Klang.Spiel(Ton.Fehler); Hinweis("Hier gibt es nichts zurückzunehmen", true); return; }
            Rueckgaengig?.Invoke();
        }

        /// <summary>Kurzer Satz unten in der Mitte, verschwindet von selbst.</summary>
        public void Hinweis(string text, bool fehler = false)
        {
            if (!Bereit()) return;
            hinweisWeg?.Pause();
            Zeige(hinweis, !string.IsNullOrEmpty(text));
            hinweis.text = text ?? "";
            Klasse(hinweis, "fehler", fehler);
            hinweis.BringToFront();
            hinweisWeg = hinweis.schedule.Execute(() => Zeige(hinweis, false));
            hinweisWeg.ExecuteLater(1800 + 45 * hinweis.text.Length);
        }

        static void Schwebe(VisualElement fach, int mehr)
        {
            Label l = Text(fach, (mehr > 0 ? "+" : "−") + Mathf.Abs(mehr), "zahl schwebe" + (mehr > 0 ? "" : " minus"));
            Spaeter(l, 250, () => l.AddToClassList("fort"));
            Spaeter(l, 1900, l.RemoveFromHierarchy);
        }

        void ZaehleWaren(float dt)
        {
            if (lagerTeam < 0 || (zaehlUhr -= dt) > 0f) return;
            zaehlUhr = 0.07f;
            for (int i = 0; i < 4; i++)
            {
                if (gezeigt[i] == lagerZiel[i]) { Klasse(lagerZahl[i], "zaehlt", false); continue; }
                gezeigt[i] += gezeigt[i] < lagerZiel[i] ? 1 : -1;
                lagerZahl[i].text = gezeigt[i].ToString();
                Klasse(lagerZahl[i], "zaehlt", true);
            }
        }
    }
}
