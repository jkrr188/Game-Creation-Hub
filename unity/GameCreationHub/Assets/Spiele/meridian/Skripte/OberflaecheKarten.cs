using System;
using Spiele.Meridian.Regeln;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spiele.Meridian
{
    /// <summary>Gebietskarte an der Maus, Angriffskarte mit ausgerechneter Siegchance, Mengenkarte zum Nachrücken und Verlegen.</summary>
    public sealed partial class Oberflaeche
    {
        VisualElement gebietskarte, angriffskarte, mengenkarte;
        int gebietGezeigt = -1;
        string gebietStand;

        void BaueKarten()
        {
            gebietskarte = Kasten(wurzel, "zettel gebietskarte aus");
            angriffskarte = Kasten(wurzel, "blatt tatkarte aus", true);
            mengenkarte = Kasten(wurzel, "blatt tatkarte aus", true);
        }

        // ---------- Gebiet ----------

        /// <summary>Infokarte beim Zeigen auf ein Gebiet. gebiet -1 blendet aus. maus = Input.mousePosition.</summary>
        public void Gebietskarte(Spielstand s, int gebiet, Vector2 maus)
        {
            if (!Bereit()) return;
            if (s == null || gebiet < 0 || gebiet >= s.gebiete.Count || Gesperrt)
            {
                if (gebietGezeigt >= 0) Zeige(gebietskarte, false);
                gebietGezeigt = -1;
                return;
            }
            Gebiet g = s.gebiete[gebiet];
            string neu = g.besitzer + "/" + g.truppen + "/" + g.bunker + "/" + s.runde + "/" + s.amZug + "/" + s.verdunkelt;
            if (gebiet != gebietGezeigt || neu != gebietStand)
            {
                gebietGezeigt = gebiet;
                gebietStand = neu;
                MaleGebiet(s, gebiet, g);
                Zeige(gebietskarte, true);
            }
            LegeAn(gebietskarte, maus, 396f, 250f);
        }

        void MaleGebiet(Spielstand s, int gebiet, Gebiet g)
        {
            VisualElement k = gebietskarte;
            k.Clear();
            Text(k, Welt.Name(gebiet), "kursiv gebietname");
            VisualElement z = Kasten(k, "zeile gebietkopf");
            Kasten(z, "farbfleck " + F(g.besitzer));
            Text(z, g.besitzer < 0 ? "Freies Land" : s.spieler[g.besitzer].name, "fett kurz dehn");
            Text(z, Truppen(g.truppen), "fett");
            int r = Welt.Region(gebiet), eigene = 0, wer = s.amZug;
            foreach (int x in Welt.Gebiete[r]) if (s.Unser(wer, x)) eigene++;
            int bonus = WeltDaten.Bonus[r] * (s.lage == Weltlage.Aufschwung && s.lageOrt[0] == r ? 2 : 1);
            Zeile("Regionen", WeltDaten.Region[r] + ": +" + bonus + ", " + (s.teams ? "euer Team" : s.Dran.name) + " hat " + eigene + " von " + Welt.Gebiete[r].Length, Tinte);
            bool dunkel = s.Nacht(gebiet), bald = s.NachtBald(gebiet);
            Zeile(dunkel ? "Mond" : "Sonne", (dunkel ? "Nacht" : "Tag") + (dunkel == bald ? ", nächste Runde auch" : ", nächste Runde " + (bald ? "Nacht" : "Tag")), dunkel ? Nachtblau : Ocker);
            if (g.hauptstadtVon >= 0) Zeile("Hauptstadt", "Hauptstadt von " + s.spieler[g.hauptstadtVon].name + ": Abwehr +1", Tinte);
            if (g.bunker) Zeile("Bunker", g.hauptstadtVon >= 0 ? "Bunker" : "Bunker: Abwehr +1", Tinte);
            if (Welt.Vulkan(gebiet)) Zeile("Vulkan", s.lageDann == Weltlage.Vulkan && s.lageOrtDann[0] == gebiet ? "Der Vulkan bricht nächste Runde aus" : "Vulkan", s.lageDann == Weltlage.Vulkan && s.lageOrtDann[0] == gebiet ? Siegel : Tinte);
            foreach (int n in Welt.Nachbarn[gebiet])
            {
                int w = Welt.Weg(gebiet, n);
                if (w >= 0 && s.SeewegZu(w)) Zeile("Sturm", "Seeweg nach " + Welt.Name(n) + " gesperrt", Siegel);
            }
            if (g.besitzer >= 0 && s.Ruhe(wer, g.besitzer)) Zeile("Waffenruhe", "Waffenruhe", Tinte);
            void Zeile(string icon, string text, Color farbe)
            {
                VisualElement q = Kasten(k, "zeile gebietzeile");
                Bild(q, "Icon" + icon, "zeilenicon", farbe);
                Text(q, text, "text umbruch dehn");
            }
        }

        // ---------- Angriff ----------

        int angriffVon, angriffNach, angriffBleiben = 1;

        /// <summary>Vor dem Angriff: ausgerechnete Siegchance, erwartete Verluste, Tag oder Nacht, Bunker, Regler zum Abbrechen. von -1 blendet aus. Wahl kommt über Gewollt.</summary>
        public void Angriffskarte(Spielstand s, int von, int nach)
        {
            if (!Bereit()) return;
            if (s == null || von < 0 || nach < 0) { ZeigeTat(angriffskarte, false); return; }
            if (von != angriffVon || nach != angriffNach) angriffBleiben = 1;
            stand = s;
            angriffVon = von;
            angriffNach = nach;
            bool neu = !Sichtbar(angriffskarte);
            ZeigeTat(mengenkarte, false);
            Oeffne(angriffskarte, neu);
            MaleAngriff(s);
        }

        /// <summary>Zeigt eine Tatkarte rechts, auf der flachen Karte auf der Seite, auf der die Maus gerade nicht ist.</summary>
        void Oeffne(VisualElement k, bool neu)
        {
            if (neu)
            {
                Klasse(k, "links", flach && Input.mousePosition.x > Screen.width * 0.5f);
                Klang.Spiel(Ton.Papier, 0.7f);
                tastenAb = Mathf.Max(tastenAb, Time.unscaledTime + 0.35f);
                ZeigeChronik(false);
            }
            ZeigeTat(k, true);
            k.BringToFront();
        }

        /// <summary>Tatkarte zeigen oder schließen. Liegt sie rechts, machen Ziele und Nachschub ihr Platz.</summary>
        void ZeigeTat(VisualElement k, bool an)
        {
            Zeige(k, an);
            VisualElement da = Sichtbar(angriffskarte) ? angriffskarte : Sichtbar(mengenkarte) ? mengenkarte : null;
            bool weg = da != null && !da.ClassListContains("links");
            if (weg) ZeigeGeheim(false);
            Klasse(rechteSpalte, "weicht", weg);
        }

        void MaleAngriff(Spielstand s)
        {
            VisualElement k = angriffskarte;
            k.Clear();
            Gebiet a = s.gebiete[angriffVon], d = s.gebiete[angriffNach];
            bool dunkel = s.Nacht(angriffNach), bonus = s.Bonus(angriffNach), luft = Welt.Weg(angriffVon, angriffNach) == -2 || !s.Verbunden(angriffVon, angriffNach);
            Kopfzeile(k, luft ? "Luftlandung" : "Angriff", () => BrichAb());
            VisualElement p = Kasten(k, "zeile seiten");
            Seite(p, a.besitzer, Wer(s, a.besitzer), Welt.Name(angriffVon), a.truppen);
            Bild(p, luft ? "IconLuftlandung" : "IconPfeil", "seitenpfeil", Tinte);
            Seite(p, d.besitzer, Wer(s, d.besitzer), Welt.Name(angriffNach), d.truppen);

            VisualElement c = Kasten(k, "zeile chance");
            Label zahl = Text(c, "", "fett chancezahl");
            VisualElement cs = Kasten(c, "spalte dehn");
            Text(cs, "Siegchance", "fett chancewort");
            Label verlust = Text(cs, "", "text umbruch");
            VisualElement bahn = Kasten(k, "chancebahn");
            VisualElement strich = Kasten(bahn, "reglerstrich");
            VisualElement voll = Kasten(strich, "chancevoll");
            Bild(bahn, "Skala", "reglerskala", Tinte);

            VisualElement g = Kasten(k, "gruende");
            Grund(dunkel ? "Mond" : "Sonne", dunkel ? "Nacht" : "Tag", dunkel ? "Den Gleichstand beim höchsten Würfel gewinnst du." : "Gleichstand gewinnt die Abwehr.", dunkel ? Nachtblau : Ocker);
            if (bonus) Grund(d.bunker ? "Bunker" : "Hauptstadt", d.bunker ? "Bunker" : "Hauptstadt", "Ihr höchster Würfel zählt 1 mehr.", Tinte);
            void Grund(string icon, string name, string text, Color farbe)
            {
                VisualElement q = Kasten(g, "zeile grundzeile");
                Bild(q, "Icon" + icon, "grundicon", farbe);
                VisualElement t = Kasten(q, "spalte dehn");
                Text(t, name, "fett");
                Text(t, text, "text umbruch");
            }

            Label halt = null;
            angriffBleiben = Mathf.Clamp(angriffBleiben, 1, Mathf.Max(1, a.truppen - 1));
            if (a.truppen > 2)
            {
                halt = Text(k, "", "text umbruch halttext");
                new Regler(k, 1, a.truppen - 1, angriffBleiben, n => { angriffBleiben = n; Rechne(); });
            }
            Rechne();
            void Rechne()
            {
                Aussicht.Rechne(a.truppen, d.truppen, dunkel, bonus, angriffBleiben, out double sieg, out double wir, out double die);
                zahl.text = Prozent(sieg);
                zahl.style.color = sieg >= 0.6 ? Von(24, 98, 56) : sieg >= 0.35 ? Von(146, 88, 8) : Siegel;
                voll.style.width = Length.Percent(Mathf.Clamp((float)sieg * 100f, 0.5f, 100f));
                verlust.text = "Im Schnitt fallen " + Komma(wir) + " von dir und " + Komma(die) + (d.besitzer < 0 ? " Verteidiger." : " von " + s.spieler[d.besitzer].name + ".");
                if (halt != null) halt.text = angriffBleiben <= 1 ? "Angriff läuft bis zum Ende." : "Angriff bricht ab, wenn nur noch " + angriffBleiben + " Truppen stehen.";
            }

            string warum = s.Grund(Aktion.Greife(angriffVon, angriffNach));
            if (warum != null) Text(k, warum, "fett fehler umbruch");
            VisualElement z = Kasten(k, "zeile tatknoepfe");
            Knopf(z, "Einmal würfeln", "dehn" + (warum == null ? "" : " gesperrt"), () => GreifAn(false), null, Ton.Waehlen);
            Knopf(z, "Bis zum Ende", "haupt dehn" + (warum == null ? "" : " gesperrt"), () => GreifAn(true), null, Ton.Waehlen);
            VisualElement t2 = Kasten(k, "zeile");
            Text(t2, "Leertaste", "text matt mitte dehn");
            Text(t2, "Enter", "text matt mitte dehn");
        }

        static void Seite(VisualElement eltern, int spieler, string wer, string ort, int truppen)
        {
            VisualElement s = Kasten(eltern, "seite " + F(spieler));
            Text(s, ort, "kursiv umbruch mitte seitenort ton");
            Text(s, truppen.ToString(), "fett seitenzahl ton");
            Text(s, wer, "text kurz seitenname ton");
        }

        void GreifAn(bool bisEnde)
        {
            if (!darfHandeln) return;
            Aktion a = bisEnde ? Aktion.Stuerme(angriffVon, angriffNach, angriffBleiben) : Aktion.Greife(angriffVon, angriffNach);
            string grund = stand.Grund(a);
            if (grund != null) { Hinweis(grund, true); return; }
            tastenAb = Time.unscaledTime + 0.35f;
            ZeigeTat(angriffskarte, false);
            Gewollt?.Invoke(a);
        }

        void AngriffTasten(bool leer, bool enter)
        {
            if (leer) GreifAn(false); else if (enter) GreifAn(true);
        }

        /// <summary>Kreuz, Esc oder „Abbrechen“ auf einer Tatkarte.</summary>
        void BrichAb()
        {
            Klang.Spiel(Ton.Klick, 0.6f);
            ZeigeTat(angriffskarte, false);
            ZeigeTat(mengenkarte, false);
            Abgebrochen?.Invoke();
        }

        // ---------- Menge ----------

        int mengeVon, mengeNach;
        bool mengeNachruecken;
        Regler menge;

        /// <summary>Wie viele Truppen nachrücken oder verlegt werden. Meldet Gewollt(Ruecke oder Verlege). von -1 blendet aus.</summary>
        public void Mengenkarte(Spielstand s, int von, int nach, int min, int max, bool nachruecken)
        {
            if (!Bereit()) return;
            if (s == null || von < 0 || nach < 0) { ZeigeTat(mengenkarte, false); return; }
            stand = s;
            mengeVon = von;
            mengeNach = nach;
            mengeNachruecken = nachruecken;
            bool neu = !Sichtbar(mengenkarte);
            ZeigeTat(angriffskarte, false);
            Oeffne(mengenkarte, neu);

            VisualElement k = mengenkarte;
            k.Clear();
            Kopfzeile(k, nachruecken ? "Erobert" : "Verlegen", nachruecken ? (Action)null : () => BrichAb());
            Text(k, nachruecken ? "Wie viele Truppen rücken nach?" : "Wie viele Truppen ziehen um?", "text umbruch");
            VisualElement p = Kasten(k, "zeile seiten");
            Label links = Ort(p, von), rechts = null;
            Bild(p, "IconPfeil", "seitenpfeil", Tinte);
            rechts = Ort(p, nach);
            Label zahl = Text(k, "", "fett mengenzahl");
            int stehen = s.gebiete[von].truppen, dort = s.gebiete[nach].truppen;
            menge = new Regler(k, min, max, max, n => Male());
            void Male()
            {
                zahl.text = Truppen(menge.wert);
                links.text = (stehen - menge.wert).ToString();
                rechts.text = (dort + menge.wert).ToString();
            }
            Male();
            VisualElement z = Kasten(k, "zeile tatknoepfe");
            Knopf(z, "Wenige", "dehn", () => menge.Setze(min));
            Knopf(z, "Hälfte", "dehn", () => menge.Setze((min + max + 1) / 2));
            Knopf(z, "Alle", "dehn", () => menge.Setze(max));
            Knopf(k, nachruecken ? "Nachrücken" : "Verlegen", "haupt mengenja", BestaetigeMenge, null, Ton.Marsch);
            if (Selbst) Spaeter(k, (long)(SelbstNach * 1000f), () => { if (Selbst && Sichtbar(mengenkarte)) BestaetigeMenge(); });

            Label Ort(VisualElement eltern, int g)
            {
                VisualElement q = Kasten(eltern, "seite " + F(s.gebiete[von].besitzer));
                Text(q, Welt.Name(g), "kursiv umbruch mitte seitenort ton");
                Label l = Text(q, "", "fett seitenzahl ton");
                Text(q, g == von ? "bleiben" : "dann hier", "text seitenname ton");
                return l;
            }
        }

        void BestaetigeMenge()
        {
            if (!Sichtbar(mengenkarte)) return;
            ZeigeTat(mengenkarte, false);
            tastenAb = Time.unscaledTime + 0.35f;
            Gewollt?.Invoke(mengeNachruecken ? Aktion.Ruecke(menge.wert) : Aktion.Verlege(mengeVon, mengeNach, menge.wert));
        }

        void MengeTasten(bool ok)
        {
            if (ok) { Klang.Spiel(Ton.Marsch); BestaetigeMenge(); }
            else if (Input.GetKeyDown(KeyCode.LeftArrow)) menge.Setze(menge.wert - 1);
            else if (Input.GetKeyDown(KeyCode.RightArrow)) menge.Setze(menge.wert + 1);
        }

        /// <summary>Genaue Aussicht auf einen Sturmangriff, der abbricht, sobald nur noch „bleiben“ Truppen stehen. Mit bleiben = 1 gleich <see cref="Chance.Sieg"/>.</summary>
        public static class Aussicht
        {
            static readonly double[][,,] tafel = new double[4][,,];

            static double[,,] Verluste(bool nacht, bool bonus)
            {
                int lage = (nacht ? 1 : 0) + (bonus ? 2 : 0);
                if (tafel[lage] != null) return tafel[lage];
                var p = new double[4, 3, 3];
                for (int a = 1; a <= 3; a++)
                    for (int d = 1; d <= 2; d++)
                    {
                        int alle = 1;
                        for (int i = 0; i < a + d; i++) alle *= 6;
                        for (int i = 0; i < alle; i++)
                        {
                            int x = i;
                            var wa = new int[a];
                            var wd = new int[d];
                            for (int k = 0; k < a; k++) { wa[k] = 1 + x % 6; x /= 6; }
                            for (int k = 0; k < d; k++) { wd[k] = 1 + x % 6; x /= 6; }
                            p[a, d, Chance.Vergleiche(wa, wd, nacht, bonus)] += 1.0 / alle;
                        }
                    }
                return tafel[lage] = p;
            }

            /// <summary>sieg = Wahrscheinlichkeit der Eroberung, verlustA und verlustD = im Schnitt gefallene Truppen beider Seiten.</summary>
            public static void Rechne(int angreifer, int verteidiger, bool nacht, bool bonus, int bleiben, out double sieg, out double verlustA, out double verlustD)
            {
                double[,,] w = Verluste(nacht, bonus);
                sieg = verlustA = verlustD = 0;
                var p = new double[angreifer + 1, verteidiger + 1];
                p[angreifer, verteidiger] = 1;
                for (int a = angreifer; a >= 0; a--)
                    for (int d = verteidiger; d >= 0; d--)
                    {
                        double q = p[a, d];
                        if (q <= 0) continue;
                        if (d == 0 || a <= bleiben || a < 2)
                        {
                            if (d == 0) sieg += q;
                            verlustA += q * (angreifer - a);
                            verlustD += q * (verteidiger - d);
                            continue;
                        }
                        int wa = Math.Min(3, a - 1), wd = Math.Min(2, d), paare = Math.Min(wa, wd);
                        for (int v = 0; v <= paare; v++) p[a - v, d - (paare - v)] += q * w[wa, wd, v];
                    }
            }
        }
    }
}
