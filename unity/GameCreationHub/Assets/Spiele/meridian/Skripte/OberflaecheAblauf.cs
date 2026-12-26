using System.Collections;
using Spiele.Meridian.Regeln;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spiele.Meridian
{
    /// <summary>Große Momente: Banner, Übergabe des Laptops, Geheimrunde, Kampfstand über den Würfeln, Zeitraffer.</summary>
    public sealed partial class Oberflaeche
    {
        VisualElement banner, bannerFarbe, uebergabe, kampfstand, zeitraffer, zeitVoll, zeitZeiger;
        Label bannerGross, bannerKlein, kampfWurf, zeitText;
        VisualElement kampfTag, kampfBonus, kampfLuft;
        readonly VisualElement[] kampfSeite = new VisualElement[2];
        readonly Label[] kampfName = new Label[2], kampfZahl = new Label[2];
        readonly int[] kampfAlt = { -1, -1 };
        bool geklickt;
        int bannerNummer, uebergabeNummer;

        void BaueAblauf()
        {
            kampfstand = Kasten(wurzel, "kampfstand aus");
            for (int i = 0; i < 2; i++)
            {
                if (i == 1)
                {
                    VisualElement m = Kasten(kampfstand, "zettel kampfmitte");
                    kampfWurf = Text(m, "", "fett kampfwurf");
                    VisualElement z = Kasten(m, "zeile mitte-zeile");
                    kampfTag = Bild(z, "IconSonne", "kampfzeichen", Ocker);
                    kampfBonus = Bild(z, "IconBunker", "kampfzeichen", Tinte);
                    kampfLuft = Bild(z, "IconLuftlandung", "kampfzeichen", Tinte);
                }
                kampfSeite[i] = Kasten(kampfstand, "kampfseite" + (i == 1 ? " rechte" : ""));
                kampfName[i] = Text(kampfSeite[i], "", "text kurz kampfname ton");
                kampfZahl[i] = Text(kampfSeite[i], "", "fett kampfzahl ton");
            }

            zeitraffer = Kasten(wurzel, "blatt zeitraffer aus", true);
            zeitText = Text(zeitraffer, "", "kursiv umbruch mitte zeittext");
            VisualElement b = Kasten(zeitraffer, "zeitbahn");
            zeitVoll = Kasten(Kasten(b, "reglerstrich"), "reglervoll");
            Bild(b, "Skala", "reglerskala", Tinte);
            zeitZeiger = Bild(Kasten(b, "reglerweg"), "Zeiger", "reglerzeiger", Siegel);

            uebergabe = Kasten(wurzel, "uebergabe aus", true);
        }

        void BaueBanner()
        {
            banner = Kasten(wurzel, "banner aus");
            VisualElement b = Kasten(banner, "bannerblatt");
            Kasten(b, "bandgrad bannergradoben");
            bannerFarbe = Kasten(b, "bannerfarbe");
            bannerGross = Text(b, "", "titel bannergross");
            bannerKlein = Text(b, "", "kursiv umbruch mitte bannerklein");
            Kasten(b, "bandgrad bannergradunten");
        }

        /// <summary>Papierstreifen quer über das Bild (Runde, Weltlage, Stern, Hauptstadt). Etwa 1,6 s / tempo, bei langem Text etwas mehr.</summary>
        public IEnumerator Banner(string titel, string text, Color farbe, float tempo)
        {
            if (!Bereit()) yield break;
            int nr = ++bannerNummer;
            tempo = Mathf.Max(0.1f, tempo);
            bannerGross.text = Versal(titel);
            Klasse(bannerGross, "lang", bannerGross.text.Length > 22);
            bannerFarbe.style.backgroundColor = new Color(farbe.r, farbe.g, farbe.b, 1f);
            bannerKlein.text = text ?? "";
            Zeige(bannerKlein, !string.IsNullOrEmpty(text));
            banner.RemoveFromClassList("da");
            Zeige(banner, true);
            banner.BringToFront();
            yield return null;
            yield return null;
            banner.AddToClassList("da");
            yield return Warte((1.3f + Mathf.Max(0, bannerKlein.text.Length - 40) * 0.02f) / tempo);
            if (nr != bannerNummer) yield break; // ein neuer Banner hat übernommen
            banner.RemoveFromClassList("da");
            yield return Warte(0.3f / tempo);
            if (nr == bannerNummer) Zeige(banner, false);
        }

        static IEnumerator Warte(float sekunden) { for (float t = 0f; t < sekunden; t += Time.unscaledDeltaTime) yield return null; }

        /// <summary>Drückt für die Bilderprobe den großen Knopf.</summary>
        public void ProbeKlick() { geklickt = true; }

        /// <summary>Wartet auf Klick, Leertaste oder Enter. Das erste Bild zählt nicht, damit ein alter Tastendruck nicht durchrutscht.</summary>
        IEnumerator WarteAufKlick()
        {
            geklickt = false;
            yield return null;
            for (float t = 0f; !geklickt && Sichtbar(uebergabe) && !(Selbst && t > SelbstNach); t += Time.unscaledDeltaTime)
            {
                if (t > 0.25f && (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))) break;
                yield return null;
            }
            geklickt = false;
            tastenAb = Time.unscaledTime + 0.35f;
        }

        // ---------- Übergabe und Geheimrunde ----------

        /// <summary>Vollbild in der Farbe des Spielers mit einem Blatt in der Mitte.</summary>
        VisualElement Deckblatt(int spieler)
        {
            uebergabe.Clear();
            Faerbe(uebergabe, spieler);
            Bild(uebergabe, "Halbkugeln", "uebkugeln ton");
            return Bogen(uebergabe, "uebblatt");
        }

        void Decke(bool an)
        {
            Zeige(uebergabe, true);
            uebergabe.BringToFront();
            Klasse(uebergabe, "da", an);
        }

        /// <summary>„Rubin ist dran“: Laptop weitergeben, wartet auf Klick.</summary>
        public IEnumerator Uebergabe(Spielstand s)
        {
            if (!Bereit() || s == null) yield break;
            stand = s;
            int nr = ++uebergabeNummer;
            Spieler p = s.Dran;
            VisualElement f = Deckblatt(s.amZug);
            Text(f, "Runde " + s.runde, "fett mitte uebrunde");
            Label l = Text(f, Versal(p.name), "titel uebname");
            if (p.name.Length > 9) l.AddToClassList("lang");
            Text(f, s.teams ? "ist dran, für " + TeamName[p.team] : "ist dran", "kursiv mitte uebdran");
            Bild(f, "Zierde", "uebzierde", Tinte);
            Text(f, p.raus ? "Dein Aufstand beginnt. Gib den Laptop weiter." : "Gib den Laptop weiter.", "text mitte uebsatz");
            Knopf(f, "Ich bin da", "haupt gross", () => geklickt = true, null, Ton.Papier);
            Decke(false);
            Klang.Spiel(Ton.ZugEnde);
            yield return null;
            yield return null;
            Decke(true);
            yield return WarteAufKlick();
            yield return Aufdecken(nr);
        }

        IEnumerator Aufdecken(int nr)
        {
            Klasse(uebergabe, "da", false);
            yield return Warte(0.28f);
            if (nr == uebergabeNummer) Zeige(uebergabe, false);
        }

        /// <summary>Spielbeginn: Jeder Mensch sieht allein seinen Geheimauftrag. Setzt geheimGesehen.</summary>
        public IEnumerator Geheimrunde(Spielstand s)
        {
            if (!Bereit() || s == null) yield break;
            stand = s;
            int nr = ++uebergabeNummer, menschen = 0;
            foreach (Spieler p in s.spieler) if (!p.Computer) menschen++;
            bool gezeigt = false;
            for (int i = 0; i < s.spieler.Count; i++)
            {
                Spieler p = s.spieler[i];
                if (p.Computer || p.geheimGesehen) continue;
                bool lang = p.name.Length > 9;
                if (menschen > 1)
                {
                    VisualElement f = Deckblatt(i);
                    Text(f, "Geheimauftrag für", "fett mitte uebrunde");
                    Label l = Text(f, Versal(p.name), "titel uebname");
                    if (lang) l.AddToClassList("lang");
                    Bild(f, "Zierde", "uebzierde", Tinte);
                    Text(f, "Nur " + p.name + " schaut hin. Alle anderen drehen sich kurz weg.", "text mitte umbruch uebsatz");
                    Knopf(f, "Ansehen", "haupt gross", () => geklickt = true, null, Ton.Geheim);
                    if (!gezeigt) { Decke(false); yield return null; yield return null; }
                    Decke(true);
                    gezeigt = true;
                    yield return WarteAufKlick();
                    if (nr != uebergabeNummer || !Sichtbar(uebergabe)) yield break;
                }
                VisualElement g = Deckblatt(i);
                Geheimauftrag a = p.geheim;
                Bild(g, "Icon" + (a.art == Geheimart.Region ? "Regionen" : a.art == Geheimart.Hauptstadt ? "Hauptstadt" : "Kompass"), "uebzeichen", Tinte);
                Text(g, s.GeheimText(i), "kursiv mitte umbruch uebauftrag");
                Bild(g, "Zierde", "uebzierde", Tinte);
                Text(g, "Schaffst du das bis zum Ende eines deiner Züge, bekommst du einen Stern. Nachlesen kannst du es jederzeit unter „Mein Geheimauftrag“.", "text matt mitte umbruch uebsatz");
                Knopf(g, "Gemerkt", "haupt gross", () => geklickt = true, null, Ton.Papier);
                if (!gezeigt) { Decke(false); yield return null; yield return null; }
                Decke(true);
                gezeigt = true;
                yield return WarteAufKlick();
                if (nr != uebergabeNummer || !Sichtbar(uebergabe)) yield break;
                p.geheimGesehen = true;
            }
            if (gezeigt) yield return Aufdecken(nr);
        }

        // ---------- Kampfstand ----------

        /// <summary>Zahlen über den Würfeln: wurf = Nummer des Wurfs ab 0, dazu die Truppen beider Seiten nach diesem Wurf. e null blendet aus.</summary>
        public void Kampfstand(Ereignis e, int wurf, int angreifer, int verteidiger)
        {
            if (!Bereit()) return;
            bool an = e != null && stand != null;
            if (an && !Sichtbar(kampfstand)) kampfAlt[0] = kampfAlt[1] = -1;
            Zeige(kampfstand, an);
            if (!an) return;
            int n = e.wuerfe == null ? 0 : e.wuerfe.Count;
            Schreibe(kampfWurf, n <= 1 ? "Kampf" : "Wurf " + Mathf.Clamp(wurf + 1, 1, n) + " / " + n);
            SetzeBild(kampfTag, e.nacht ? "IconMond" : "IconSonne", e.nacht ? Nachtblau : Ocker);
            Zeige(kampfBonus, e.bonus);
            Zeige(kampfLuft, e.luft);
            Kampfseite(0, e.spieler, angreifer);
            Kampfseite(1, e.gegner, verteidiger);
        }

        void Kampfseite(int i, int spieler, int zahl)
        {
            Faerbe(kampfSeite[i], spieler);
            Schreibe(kampfName[i], Wer(stand, spieler));
            Schreibe(kampfZahl[i], zahl.ToString());
            if (kampfAlt[i] >= 0 && zahl < kampfAlt[i])
            {
                Label l = kampfZahl[i];
                l.AddToClassList("getroffen");
                Spaeter(l, 120, () => l.RemoveFromClassList("getroffen"));
            }
            kampfAlt[i] = zahl;
        }

        /// <summary>Leiste unten während des Zeitraffers: Satz und Fortschritt 0 bis 1. text null blendet aus.</summary>
        public void Zeitraffer(string text, float anteil)
        {
            if (!Bereit()) return;
            Zeige(zeitraffer, text != null);
            if (text == null) return;
            Schreibe(zeitText, text);
            zeitVoll.style.width = Length.Percent(Mathf.Clamp01(anteil) * 100f);
            zeitZeiger.style.left = Length.Percent(Mathf.Clamp01(anteil) * 100f);
        }
    }
}
