using System;
using System.Collections.Generic;
using System.Linq;
using Spiele.Inselreiche.Regeln;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spiele.Inselreiche
{
    /// <summary>Alles zu einem Feld: kleine Karte an der Maus, Menü nach dem Klick, Kampfkarte.</summary>
    public sealed partial class Oberflaeche
    {
        VisualElement feldkarte, feldmenue, kampfkarte;
        int karteFeld = -1;
        string karteStand;
        int kampfVon, kampfNach, kampfAnzahl;

        void BaueFeld()
        {
            feldkarte = Kasten(wurzel, "tafel feldkarte aus");
            feldmenue = Kasten(wurzel, "rahmen feldmenue aus", true);
            kampfkarte = Kasten(wurzel, "rahmen kampfkarte aus", true);
        }

        static string LandIcon(Feld f) => f.land == Landschaft.Drache ? "IconDrache" : WareIcon((int)Spielstand.WareVon(f.land));
        static Color LandFarbe(Feld f) => f.land == Landschaft.Drache ? new Color(1f, 0.55f, 0.25f) : WarenFarbe[(int)Spielstand.WareVon(f.land)];

        static string BauName(Feld f)
        {
            string s = f.bau == Bauwerk.Burg ? "Burg" : f.bau == Bauwerk.Dorf ? "Dorf" : "";
            if (f.hafen) s += (s.Length > 0 ? ", " : "") + "Hafen";
            if (f.wunder > 0) s += ", Wunder " + f.wunder + "/" + Zahlen.WunderStufen;
            return s;
        }

        void Feldkopf(VisualElement k, Spielstand s, Feld f)
        {
            VisualElement z = Kasten(k, "zeile");
            Bild(z, LandIcon(f), "feldicon", LandFarbe(f));
            VisualElement t = Kasten(z, "spalte dehn");
            Text(t, f.heimat ? "Heimat" : Worte.Name(f.land), "titel feldtitel");
            Label l = Text(t, f.besitzer >= 0 ? s.teams[f.besitzer].name : f.land == Landschaft.Drache ? "Wilder Drache" : "Freies Land", "fett");
            if (f.besitzer >= 0) l.style.color = TeamHell(f.besitzer);
        }

        /// <summary>Kleine Karte neben der Maus zum Feld unter dem Zeiger. feld = -1 blendet aus.</summary>
        public void Feldkarte(Spielstand s, int feld, Vector2 bildschirm)
        {
            if (!Bereit()) return;
            bool an = s != null && feld >= 0 && feld < s.felder.Count && s.felder[feld].Fest && !Sichtbar(feldmenue) && !Gesperrt;
            if (!an) { Zeige(feldkarte, false); karteFeld = -1; return; }
            Feld f = s.felder[feld];
            string neu = s.chronik.Count + "/" + s.amZug;
            if (feld != karteFeld || neu != karteStand)
            {
                karteFeld = feld;
                karteStand = neu;
                feldkarte.Clear();
                Feldkopf(feldkarte, s, f);
                string bau = BauName(f);
                if (bau.Length > 0) Zeile(f.bau == Bauwerk.Burg ? "Burg" : f.bau == Bauwerk.Dorf ? "Dorf" : "Hafen", bau, Messingtext);
                if (f.verbrannt > 0) Zeile("Flamme", "Verbrannt, " + (f.verbrannt == 1 ? "eine Ernte fällt" : f.verbrannt + " Ernten fallen") + " aus", Rot);
                else
                {
                    Ware w = Spielstand.WareVon(f.land);
                    int n = s.Ertrag(f, s.wetter);
                    Zeile(w.ToString(), n == 0 ? "Sturm: keine Ernte" : "Ernte bei " + Worte.Name(s.wetter) + ": " + n + " " + Worte.Name(w), WarenFarbe[(int)w]);
                }
                if (f.ritter > 0) Zeile("Ritter", f.ritter + " Ritter", Messingtext);
                if (f.land == Landschaft.Drache && s.drachenTeam < 0) Zeile("Flamme", "Noch " + s.drachenHerzen + " Treffer in diesem Zug zähmen ihn", new Color(1f, 0.6f, 0.3f));
                if (f.heimat) Text(feldkarte, "Uneinnehmbar", "text matt");
            }
            void Zeile(string icon, string text, Color farbe)
            {
                VisualElement z = Kasten(feldkarte, "zeile feldzeile");
                Bild(z, "Icon" + icon, "zeilenicon", farbe);
                Text(z, text, "text umbruch dehn");
            }
            Zeige(feldkarte, true);
            LegeAn(feldkarte, bildschirm, 380f, 190f);
        }

        /// <summary>Menü am angeklickten Feld mit allem, was hier geht (Kosten, Gründe). Wahl kommt über Gewollt.</summary>
        public void Feldmenue(Spielstand s, int feld, Vector2 bildschirm)
        {
            if (!Bereit()) return;
            Zeige(feldkarte, false);
            Zeige(kampfkarte, false);
            if (s == null || feld < 0 || feld >= s.felder.Count || !s.felder[feld].Fest) { Zeige(feldmenue, false); return; }
            Feld f = s.felder[feld];
            int t = s.amZug;
            MenueFeld = feld;
            MenueAnzahl = Mathf.Max(1, f.ritter);
            feldmenue.Clear();
            Feldkopf(feldmenue, s, f);
            Bild(feldmenue, "Linie", "zierlinie");
            int zeilen = 0;
            void Tue(Tat tat, string was = null)
            {
                Aktion a = Aktion.Baue(tat, feld);
                a.nach = -1;
                string grund = s.Grund(a);
                Menuezeile(TatIcon(tat), was ?? Worte.Name(tat), Zahlen.Kosten(tat), s.Dran.waren, grund, () => { Zeige(feldmenue, false); Gewollt?.Invoke(a); });
                zeilen++;
            }
            if (f.besitzer < 0 && f.land != Landschaft.Drache) Tue(Tat.Erschliessen);
            else if (f.besitzer == t)
            {
                if (f.land != Landschaft.Drache && f.bau == Bauwerk.Nichts) Tue(Tat.Dorf);
                if (f.bau == Bauwerk.Dorf) Tue(Tat.Burg);
                if (f.kueste && !f.hafen) Tue(Tat.Hafen);
                if (f.bau == Bauwerk.Burg && f.wunder < Zahlen.WunderStufen) Tue(Tat.Wunder, "Wunder, Stufe " + (f.wunder + 1));
                if (f.bau != Bauwerk.Nichts) Tue(Tat.Ritter);
                if (f.ritter > 0)
                {
                    string grund = s.Ziele(Tat.Ziehen, feld).Count == 0 ? "Kein Weg durch euer Reich" : null;
                    if (f.ritter > 1)
                    {
                        VisualElement m = Kasten(feldmenue, "zeile mitte-zeile mengenzeile");
                        Label l = null;
                        Knopf(m, "−", "holz rund", () => { MenueAnzahl = Mathf.Max(1, MenueAnzahl - 1); l.text = MenueAnzahl + " Ritter"; });
                        l = Text(m, MenueAnzahl + " Ritter", "fett ritterzahl");
                        Knopf(m, "+", "holz rund", () => { MenueAnzahl = Mathf.Min(f.ritter, MenueAnzahl + 1); l.text = MenueAnzahl + " Ritter"; });
                    }
                    Menuezeile("Fahne", "Verlegen", null, null, grund, () => { Zeige(feldmenue, false); Auswahl(Tat.Ziehen); TatGewaehlt?.Invoke(Tat.Ziehen); });
                    foreach (Feld n in s.Nachbarn(f).Where(n => s.Erlaubt(Aktion.Greife(feld, n.nummer, 1))))
                    {
                        int ziel = n.nummer;
                        Menuezeile("Schwert", n.besitzer < 0 ? "Drachen angreifen" : Worte.Name(n.land) + " angreifen", null, null, null, () => Kampfkarte(s, feld, ziel));
                    }
                    zeilen++;
                }
            }
            else
            {
                Feld von = s.Nachbarn(f).Where(g => g.besitzer == t && g.ritter > 0).OrderByDescending(g => g.ritter).FirstOrDefault();
                string grund = f.heimat ? "Die Heimat ist uneinnehmbar" : von == null ? "Dafür braucht ihr Ritter auf dem Nachbarfeld" : s.Grund(Aktion.Greife(von.nummer, feld, 1));
                Menuezeile("Schwert", f.besitzer < 0 ? "Drachen angreifen" : "Angreifen", null, null, grund, () => Kampfkarte(s, von.nummer, feld));
                if (f.ritter > 0) Tue(Tat.Blitz);
                zeilen++;
            }
            Zeige(feldmenue, true);
            feldmenue.BringToFront();
            Klang.Spiel(Ton.HoloAuf, 0.5f);
            LegeAn(feldmenue, bildschirm, 540f, 190f + zeilen * 86f);
            // Nach dem ersten Aufbau steht die echte Höhe fest.
            Spaeter(feldmenue, 1, () => LegeAn(feldmenue, bildschirm, 540f, 300f));
        }

        void Menuezeile(string icon, string name, int[] preis, int[] haben, string grund, Action tue)
        {
            VisualElement k = Kasten(feldmenue, "menuezeile" + (grund == null ? " frei" : ""), true);
            Bild(k, "Icon" + icon, "menueicon", Messingtext);
            VisualElement s = Kasten(k, "spalte dehn");
            Text(s, name, "fett menuename");
            if (grund != null) Text(s, grund, "text fehlt umbruch");
            if (preis != null) Kosten(Kasten(k, "kostenreihe"), preis, haben);
            k.RegisterCallback<ClickEvent>(e =>
            {
                if (grund != null) { Klang.Spiel(Ton.Fehler); return; }
                Klang.Spiel(Ton.Waehlen);
                tue();
            });
        }

        // ---------- Kampf ----------

        /// <summary>Vor dem Kampf: Anzahl Ritter wählen, Würfel beider Seiten, Siegchance. Wahl kommt über Gewollt (Angriff) oder TatGewaehlt(null).</summary>
        public void Kampfkarte(Spielstand s, int von, int nach)
        {
            if (!Bereit() || s == null) return;
            stand = s;
            kampfVon = von;
            kampfNach = nach;
            kampfAnzahl = Mathf.Clamp(s.felder[von].ritter, 1, Zahlen.MaxAngreifer);
            Zeige(feldkarte, false);
            Zeige(feldmenue, false);
            ZeigeChronik(false);
            Zeige(kampfkarte, true);
            kampfkarte.BringToFront();
            // Auf die Seite, auf der die Maus gerade nicht ist: So bleibt das Ziel sichtbar.
            Klasse(kampfkarte, "links", Input.mousePosition.x > Screen.width * 0.5f);
            Klang.Spiel(Ton.HoloAuf, 0.6f);
            ZeichneKampf();
        }

        void ZeichneKampf()
        {
            Spielstand s = stand;
            Feld von = s.felder[kampfVon], ziel = s.felder[kampfNach];
            bool wild = ziel.land == Landschaft.Drache && s.drachenTeam < 0;
            int max = Mathf.Min(von.ritter, Zahlen.MaxAngreifer), ab = s.Abwehrwuerfel(ziel);
            VisualElement k = kampfkarte;
            k.Clear();
            Kopf(k, wild ? "Drachen angreifen" : Worte.Name(ziel.land) + " angreifen");

            Text(k, "Wie viele Ritter?", "text matt mitte");
            VisualElement wahl = Kasten(k, "zeile mitte-zeile");
            for (int i = 1; i <= Zahlen.MaxAngreifer; i++)
            {
                int n = i;
                bool geht = n <= max;
                VisualElement r = Kasten(wahl, "ritterwahl" + (geht ? " frei" : "") + (n == kampfAnzahl ? " gewaehlt" : ""), true);
                VisualElement kopf = Kasten(r, "zeile mitte-zeile");
                for (int j = 0; j < n; j++) Bild(kopf, "IconRitter", "ritterwahlicon", TeamHell(s.amZug));
                r.RegisterCallback<ClickEvent>(e => { Klang.Spiel(geht ? Ton.Waehlen : Ton.Fehler); if (geht) { kampfAnzahl = n; ZeichneKampf(); } });
            }

            int an = s.Angriffswuerfel(kampfAnzahl);
            Wuerfelreihe(k, s.amZug, s.Dran.name, an, s.wetter == Wetter.Nebel ? "Nebel bringt 1 Würfel" : null);
            Wuerfelreihe(k, wild ? -1 : ziel.besitzer, wild ? "Drache" : s.teams[ziel.besitzer].name, ab,
                wild ? "Noch " + s.drachenHerzen + " Treffer" : ziel.bau == Bauwerk.Burg ? "Burg bringt 2 Würfel" : ziel.bau == Bauwerk.Dorf ? "Dorf bringt 1 Würfel" : null);

            Chance(s, von, ziel, kampfAnzahl, out float sieg, out float unser, out float deren);
            VisualElement c = Kasten(k, "zeile chance");
            Label l = Text(c, Prozent(sieg), "zahl chancezahl");
            l.style.color = sieg >= 0.6f ? new Color(0.66f, 0.90f, 0.45f) : sieg >= 0.35f ? new Color(1f, 0.82f, 0.40f) : Rot;
            VisualElement cs = Kasten(c, "spalte dehn");
            Text(cs, wild ? "Chance, ihn mit diesem Wurf zu zähmen. Ihr dürft nachsetzen." : "Chance, das Feld mit diesem Wurf zu erobern", "fett umbruch");
            VisualElement bahn = Kasten(cs, "chancebahn");
            VisualElement voll = Kasten(bahn, "chancevoll");
            voll.style.width = Length.Percent(Mathf.Clamp(sieg * 100f, 2f, 100f));
            voll.style.backgroundColor = l.style.color;
            Text(k, ab == 0 ? "Niemand verteidigt das Feld." : "Im Schnitt: ihr verliert " + Komma(unser) + " Ritter, " + (wild ? "der Drache " + Komma(deren) + " Herzen" : s.teams[ziel.besitzer].name + " " + Komma(deren)), "text matt mitte umbruch");

            string grund = s.Grund(Aktion.Greife(kampfVon, kampfNach, kampfAnzahl));
            if (grund != null) Text(k, grund, "text fehlt mitte");
            VisualElement z = Kasten(k, "zeile knopfzeile");
            Knopf(z, "Abbrechen", "holz", BrichKampfAb);
            Knopf(z, "Angreifen", "messing" + (grund == null ? "" : " gesperrt"), GreifAn, "Schwert", Ton.Horn);
        }

        static void Wuerfelreihe(VisualElement k, int team, string name, int anzahl, string dazu)
        {
            VisualElement z = Kasten(k, "zeile wuerfelreihe");
            if (team >= 0) Bild(z, "Wappen" + team, "kampfwappen"); else Bild(z, "IconDrache", "kampfwappen", new Color(1f, 0.55f, 0.25f));
            VisualElement s = Kasten(z, "spalte dehn");
            Text(s, name, "fett kampfname");
            if (dazu != null) Text(s, dazu, "text matt");
            VisualElement w = Kasten(z, "zeile");
            if (anzahl == 0) Text(w, "wehrlos", "titel gruppe");
            for (int i = 0; i < anzahl; i++) Bild(Bild(w, "Wuerfel", "wuerfel"), i % 3 == 0 ? "IconSchwert" : i % 3 == 1 ? "IconSchild" : "IconStern", "wuerfelicon", Tinte);
        }

        void GreifAn()
        {
            Aktion a = Aktion.Greife(kampfVon, kampfNach, kampfAnzahl);
            string grund = stand.Grund(a);
            if (grund != null) { Hinweis(grund, true); return; }
            Zeige(kampfkarte, false);
            Gewollt?.Invoke(a);
        }

        void BrichKampfAb()
        {
            Zeige(kampfkarte, false);
            Auswahl(null);
            TatGewaehlt?.Invoke(null);
        }

        void KampfTasten()
        {
            int max = Mathf.Min(stand.felder[kampfVon].ritter, Zahlen.MaxAngreifer);
            for (int i = 1; i <= max; i++)
                if (Input.GetKeyDown(KeyCode.Alpha0 + i) || Input.GetKeyDown(KeyCode.Keypad0 + i)) { kampfAnzahl = i; Klang.Spiel(Ton.Waehlen); ZeichneKampf(); }
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)) { Klang.Spiel(Ton.Horn); GreifAn(); }
        }

        /// <summary>Würfelt den nächsten Wurf 4000-mal mit den Regeln aus Spielstand.Kaempfe. Eigener Zufall, der Spielstand bleibt unberührt.</summary>
        static void Chance(Spielstand s, Feld von, Feld ziel, int anzahl, out float sieg, out float unser, out float deren)
        {
            const int Wuerfe = 4000;
            var z = new Zufall(12345);
            bool wild = ziel.land == Landschaft.Drache && s.drachenTeam < 0;
            int an = s.Angriffswuerfel(anzahl), ab = s.Abwehrwuerfel(ziel), siege = 0, wir = 0, die = 0;
            for (int i = 0; i < Wuerfe; i++)
            {
                Wirf(z, an, out int schwertA, out int schildA);
                Wirf(z, ab, out int schwertB, out int schildB);
                int treffer = Math.Max(0, schwertA - schildB), gegen = Math.Max(0, schwertB - schildA);
                if (ab == 0) { treffer = 1; gegen = 0; }
                int tot = Math.Min(anzahl, gegen), v = Math.Min(wild ? s.drachenHerzen : ziel.ritter, treffer);
                bool lebt = anzahl - tot > 0;
                if (lebt && (wild ? s.drachenHerzen - v == 0 : ziel.ritter - v == 0 && treffer >= 1)) siege++;
                wir += tot;
                die += v;
            }
            sieg = siege / (float)Wuerfe;
            unser = wir / (float)Wuerfe;
            deren = die / (float)Wuerfe;
        }

        static void Wirf(Zufall z, int n, out int schwert, out int schild)
        {
            schwert = schild = 0;
            for (int i = 0; i < n; i++)
            {
                Seite s = z.Wurf();
                if (s != Regeln.Seite.Schild) schwert++;
                if (s != Regeln.Seite.Schwert) schild++;
            }
        }
    }
}
