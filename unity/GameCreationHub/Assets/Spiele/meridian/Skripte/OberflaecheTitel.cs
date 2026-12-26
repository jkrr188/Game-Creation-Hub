using System;
using System.Collections.Generic;
using System.Linq;
using Spiele.Meridian.Regeln;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spiele.Meridian
{
    /// <summary>Titelbild, Aufbau einer Partie und Siegerseite.</summary>
    public sealed partial class Oberflaeche
    {
        VisualElement titel, titelInhalt, ende;
        bool titelFortsetzen, aufbauOffen;
        static readonly int[] SterneWahl = { 3, 4, 5, 0 };

        void BaueTitel()
        {
            ende = Kasten(wurzel, "endegrund aus", true);
            titel = Kasten(wurzel, "titelbild aus", true);
        }

        public void Titel(bool kannFortsetzen, Partie vorgabe)
        {
            if (!Bereit()) return;
            Schliesse();
            Spielansicht(false);
            Zeitraffer(null, 0f);
            stand = null;
            if (vorgabe != null) partie = vorgabe;
            titelFortsetzen = kannFortsetzen;
            MaleTitel();
            Zeige(titel, true);
        }

        void MaleTitel()
        {
            aufbauOffen = false;
            titel.Clear();
            VisualElement b = Kasten(titel, "titelblatt");
            Kasten(b, "titelrand");
            VisualElement s = Kasten(b, "titelschmuck");
            Bild(s, "Halbkugeln", "titelkugel", Tinte);
            VisualElement t = Kasten(b, "titeltext");
            Text(t, "MERIDIAN", "titel spielname");
            Bild(t, "Zierde", "titelzierde", Tinte);
            Text(t, "Ein Brettspiel um die ganze Welt", "kursiv untertitel");
            VisualElement k = Kasten(t, "titelknoepfe");
            if (titelFortsetzen) Knopf(k, "Partie fortsetzen", "haupt gross", () => { SchliesseTitel(); NeuePartie(); Fortsetzen?.Invoke(); }, null, Ton.Glocke);
            Knopf(k, "Neue Partie", (titelFortsetzen ? "" : "haupt ") + "gross", MaleAufbau, null, Ton.Papier);
            Knopf(k, "Regeln", "", () => OeffneRegeln(0, null), null, Ton.Papier);
            Knopf(k, "Einstellungen", "", () => OeffneEinstellungen(null), null, Ton.Papier);
            Knopf(k, "Beenden", "", () => Beenden?.Invoke());
        }

        /// <summary>Leeren statt nur verstecken: Ein Textfeld mit Fokus würde sonst im Spiel weiter Tasten schlucken.</summary>
        void SchliesseTitel()
        {
            Zeige(titel, false);
            aufbauOffen = false;
            titel.Clear();
        }

        /// <summary>Alles vergessen, was zur vorigen Partie gehört.</summary>
        void NeuePartie()
        {
            handStand = zielStand = plaetzeStand = null;
            praemieZug = -1;
            kartenWahl = null;
            SetzeBunkerModus(false);
            chronikStand = -1;
            altePhase = Phase.Vorbei;
            SetzeSchritt(0);
        }

        // ---------- Aufbau ----------

        void MaleAufbau()
        {
            aufbauOffen = true;
            PasseAn(partie.wer == null ? 4 : partie.wer.Length);
            titel.Clear();
            VisualElement f = Bogen(titel, "aufbau");
            Kopfzeile(f, "Neue Partie", MaleTitel);
            VisualElement m = Kasten(f, "zeile aufbaumitte");
            VisualElement l = Kasten(m, "spalte aufbaulinks"), r = Kasten(m, "spalte aufbaurechts");

            VisualElement z = Kasten(l, "zeile anzahlzeile");
            Text(z, "Wie viele spielen?", "fett dehn");
            Wahl(z, "anzahlwahl", new[] { "2", "3", "4", "5", "6" }, () => partie.wer.Length - 2, n => { PasseAn(n + 2); MaleAufbau(); });
            for (int i = 0; i < partie.wer.Length; i++) Platzzeile(l, i);

            Text(r, "Wann ist Schluss?", "fett");
            VisualElement s = Kasten(r, "sternwahl");
            var k = new VisualElement[4];
            string[] n1 = { "3 Sterne", "4 Sterne", "5 Sterne", "Weltherrschaft" }, n2 = { "kurze Partie", "mittlere Partie", "lange Partie", "bis nur einer übrig ist" };
            void Male() { for (int i = 0; i < 4; i++) Klasse(k[i], "an", partie.sterne == SterneWahl[i]); }
            for (int i = 0; i < 4; i++)
            {
                int n = i;
                k[i] = Kasten(s, "wahlfeld sternfeld", true);
                Text(k[i], n1[i], "fett wahltext");
                Text(k[i], n2[i], "text wahltext wahldazu");
                k[i].RegisterCallback<ClickEvent>(e => { Klang.Spiel(Ton.Klick); partie.sterne = SterneWahl[n]; Male(); });
            }
            Male();
            bool paar = partie.wer.Length >= 4 && partie.wer.Length % 2 == 0;
            if (paar) Schalter(r, "Zwei Teams", "Kompass gegen Anker, immer abwechselnd", () => partie.teams, an => { partie.teams = an; MaleAufbau(); });
            else Text(r, "Teams gibt es zu viert und zu sechst.", "text matt umbruch teamsatz");
            Schalter(r, "Weltlage", "Stürme, Vulkane, Sonnenfinsternis", () => partie.weltlage, an => partie.weltlage = an);
            Schalter(r, "Geheimaufträge", "Jeder hat ein Ziel, das nur er kennt", () => partie.geheim, an => partie.geheim = an);

            VisualElement u = Kasten(f, "zeile zwischen aufbaufuss");
            Knopf(u, "Zurück", "", MaleTitel, null, Ton.Papier);
            Knopf(u, "Partie beginnen", "haupt gross", () =>
            {
                for (int i = 0; i < partie.name.Length; i++) partie.name[i] = string.IsNullOrWhiteSpace(partie.name[i]) ? Worte.Farbe[i] : partie.name[i].Trim();
                SchliesseTitel();
                NeuePartie();
                NeuesSpiel?.Invoke(partie);
            }, null, Ton.Glocke);
        }

        /// <summary>Zahl der Plätze ändern, Namen und Art behalten.</summary>
        void PasseAn(int n)
        {
            n = Mathf.Clamp(n, 2, 6);
            var name = new string[n];
            var wer = new int[n];
            for (int i = 0; i < n; i++)
            {
                name[i] = partie.name != null && i < partie.name.Length ? partie.name[i] : "";
                wer[i] = partie.wer != null && i < partie.wer.Length ? Mathf.Clamp(partie.wer[i], 0, 3) : 0;
            }
            partie.name = name;
            partie.wer = wer;
            if (n < 4 || n % 2 != 0) partie.teams = false;
        }

        void Platzzeile(VisualElement eltern, int i)
        {
            VisualElement z = Kasten(eltern, "zeile platzzeile");
            VisualElement q = Kasten(z, "platzfleck " + F(i));
            if (partie.teams) Bild(q, "Icon" + TeamIcon[i % 2], "platzteam ton");
            else Text(q, (i + 1).ToString(), "fett platznummer ton");
            var f = Dazu(z, new TextField { maxLength = 14 }, "eingabe", true);
            f.value = string.IsNullOrWhiteSpace(partie.name[i]) ? Worte.Farbe[i] : partie.name[i];
            VisualElement innen = f.Q(className: "unity-base-field__input");
            if (innen != null) innen.style.backgroundColor = Color.clear;
            f.RegisterValueChangedCallback(e => partie.name[i] = e.newValue.Replace('<', ' ').Replace('>', ' '));
            Wahl(z, "werwahl", new[] { "Mensch", "Leicht", "Normal", "Stark" }, () => partie.wer[i], n => partie.wer[i] = n);
        }

        // ---------- Ende ----------

        /// <summary>Siegerseite mit Tabelle und den Knöpfen Zeitraffer, Neues Spiel, Titel.</summary>
        public void Ende(Spielstand s)
        {
            if (s == null || !Bereit()) return;
            Schliesse();
            Spielansicht(false);
            Zeitraffer(null, 0f);
            stand = s;
            int n = s.spieler.Count;
            int sieger = s.sieger >= 0 ? s.sieger : Enumerable.Range(0, n).OrderByDescending(s.SterneVon).ThenByDescending(s.Anzahl).First();
            ende.Clear();
            VisualElement f = Bogen(ende, "endtafel");
            VisualElement k = Kasten(f, "endkopf " + F(sieger));
            Bild(k, "Halbkugeln", "endkugeln", Papier);
            Bild(k, "IconLorbeer", "endlorbeer ton linker");
            VisualElement t = Kasten(k, "spalte endname");
            string wer = s.teams ? TeamName[s.spieler[sieger].team] : s.spieler[sieger].name;
            Label gross = Text(t, Versal(wer), "titel endtitel ton");
            if (wer.Length > 11) gross.AddToClassList("lang");
            Text(t, s.teams ? "gewinnt mit " + Reihe(s.spieler.Where(p => p.team == s.spieler[sieger].team).Select(p => p.name).ToList()) : "gewinnt", "kursiv mitte endsatz ton");
            VisualElement q = Bild(k, "IconLorbeer", "endlorbeer ton");
            q.style.scale = new Scale(new Vector3(-1f, 1f, 1f));
            Text(f, (s.chronik.Count > 0 ? s.chronik[s.chronik.Count - 1] + ". " : "") + "Gespielt: " + s.runde + (s.runde == 1 ? " Runde." : " Runden."), "kursiv mitte endgrundtext");

            VisualElement kopf = Kasten(f, "zeile endzeile endspalten");
            Kasten(kopf, "endwer");
            foreach (string x in new[] { "Sterne", "Gebiete", "Erobert", "Verloren", "Besiegt", "Gefallen" }) Text(kopf, x, "text matt endzelle");
            foreach (int i in Enumerable.Range(0, n).OrderByDescending(i => s.Freund(i, sieger) ? 1 : 0).ThenByDescending(i => s.spieler[i].sterne).ThenByDescending(s.Anzahl))
            {
                Spieler p = s.spieler[i];
                VisualElement z = Kasten(f, "zeile endzeile" + (s.Freund(i, sieger) ? " gewinner" : ""));
                VisualElement w = Kasten(z, "zeile endwer");
                Kasten(w, "farbfleck gross " + F(i));
                Text(w, p.name, "fett kurz endspieler");
                if (s.teams) Bild(w, "Icon" + TeamIcon[p.team], "platzicon", Tinte);
                if (p.Computer) Bild(w, "IconComputer", "platzicon", Matt);
                VisualElement st = Kasten(z, "zeile endzelle mitte-zeile");
                Bild(st, "IconStern", "endstern", Ocker);
                Text(st, p.sterne.ToString(), "fett endzahl");
                foreach (int x in new[] { s.Anzahl(i), p.erobert, p.verloren, p.besiegt, p.gefallen }) Text(z, x.ToString(), "fett endzelle endzahl");
            }
            VisualElement u = Kasten(f, "zeile endknoepfe");
            Knopf(u, "Zum Titelbild", "", () => { Zeige(ende, false); ZumTitel?.Invoke(); });
            Knopf(u, "Zeitraffer ansehen", "", () => { Zeige(ende, false); ZeitrafferGewuenscht?.Invoke(); }, "Film");
            Knopf(u, "Noch eine Partie", "haupt", () => { Zeige(ende, false); NeuePartie(); NeuesSpiel?.Invoke(partie); }, null, Ton.Glocke);
            Zeige(ende, true);
            ende.AddToClassList("kommt");
            Spaeter(ende, 40, () => ende.RemoveFromClassList("kommt"));
        }

        /// <summary>„Anna, Papa und Mama“.</summary>
        static string Reihe(List<string> n) => n.Count < 2 ? string.Join("", n) : string.Join(", ", n.Take(n.Count - 1)) + " und " + n[n.Count - 1];
    }
}
