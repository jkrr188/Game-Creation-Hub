using System;
using Spiele.Inselreiche.Regeln;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spiele.Inselreiche
{
    /// <summary>Fenster in der Mitte (Markt, Handel, Zauber, Menü) und die Chronik am rechten Rand.</summary>
    public sealed partial class Oberflaeche
    {
        VisualElement fensterGrund, fenster, chronik;
        /// <summary>Zeichnet das offene Fenster neu, wenn sich der Spielstand ändert.</summary>
        Action fensterNeu;
        /// <summary>Was Esc im offenen Fenster tut; null = schließen.</summary>
        Action fensterZurueck;
        ScrollView chronikListe;
        bool chronikOffen;
        int chronikStand = -1;

        Ware marktGibt, marktWill = Ware.Stein, handelGibt, handelWill = Ware.Stein;
        int handelGibtMenge = 1, handelWillMenge = 1;

        VisualElement Oeffne(string klassen, Action zurueck = null)
        {
            Zeige(feldkarte, false);
            Zeige(feldmenue, false);
            Zeige(tatInfo, false);
            fensterGrund.Clear();
            fenster = Kasten(fensterGrund, klassen, true);
            fensterZurueck = zurueck;
            fensterNeu = null;
            Zeige(fensterGrund, true);
            fensterGrund.BringToFront();
            fenster.AddToClassList("kommt");
            VisualElement f = fenster;
            Spaeter(f, 20, () => f.RemoveFromClassList("kommt"));
            return fenster;
        }

        void SchliesseFenster()
        {
            fenster = null;
            fensterNeu = fensterZurueck = null;
            fensterGrund.Clear();
            Zeige(fensterGrund, false);
        }

        /// <summary>Zeile aus vier Waren zum Anklicken.</summary>
        static void Warenwahl(VisualElement eltern, int[] zahlen, Ware gewaehlt, Func<int, bool> frei, Action<Ware> klick)
        {
            VisualElement z = Kasten(eltern, "zeile warenwahl");
            for (int i = 0; i < 4; i++)
            {
                int w = i;
                bool geht = frei(i);
                VisualElement k = Kasten(z, "warenkarte" + (geht ? " frei" : "") + ((int)gewaehlt == i ? " gewaehlt" : ""), true);
                Bild(k, WareIcon(i), "warenicon", WarenFarbe[i]);
                Text(k, Worte.Name((Ware)i), "fett warenname");
                Text(k, "da: " + zahlen[i], "text matt");
                k.RegisterCallback<ClickEvent>(e => { Klang.Spiel(geht ? Ton.Waehlen : Ton.Fehler); if (geht) klick((Ware)w); });
            }
        }

        static void Kopf(VisualElement f, string text, string unter = null)
        {
            Text(f, text, "titel fenstertitel");
            Bild(f, "Linie", "zierlinie");
            if (unter != null) Text(f, unter, "text matt mitte umbruch fensterunter");
        }

        // ---------- Markt ----------

        void OeffneMarkt()
        {
            VisualElement f = Oeffne("rahmen fenster markt");
            int kurs = stand.Kurs(stand.amZug);
            if (stand.Dran.waren[(int)marktGibt] < kurs)
                for (int i = 0; i < 4; i++) if (stand.Dran.waren[i] >= kurs) marktGibt = (Ware)i;
            if (marktWill == marktGibt) marktWill = (Ware)(((int)marktGibt + 1) % 4);
            fensterNeu = () => ZeichneMarkt(f);
            ZeichneMarkt(f);
        }

        void ZeichneMarkt(VisualElement f)
        {
            f.Clear();
            int kurs = stand.Kurs(stand.amZug);
            int[] da = stand.Dran.waren;
            Kopf(f, "Markt", kurs == Zahlen.KursHafen ? "Euer Hafen bringt den besseren Kurs." : "Mit einem Hafen tauscht ihr " + Zahlen.KursHafen + " : 1 statt " + Zahlen.KursMarkt + " : 1.");
            Text(f, "Ihr gebt " + kurs, "titel gruppe");
            Warenwahl(f, da, marktGibt, i => da[i] >= kurs, w => { marktGibt = w; if (marktWill == w) marktWill = (Ware)(((int)w + 1) % 4); ZeichneMarkt(f); });
            Text(f, "Ihr bekommt 1", "titel gruppe");
            Warenwahl(f, da, marktWill, i => i != (int)marktGibt, w => { marktWill = w; ZeichneMarkt(f); });
            Aktion a = Aktion.Tausche(marktGibt, marktWill);
            Abschluss(f, stand.Grund(a), kurs + " " + Worte.Name(marktGibt) + " gegen 1 " + Worte.Name(marktWill), "Tauschen", () => Gewollt?.Invoke(a), Ton.Tausch);
        }

        /// <summary>Unterste Zeile: Satz, Knopf Schließen, Knopf für die Tat. grund != null sperrt die Tat.</summary>
        void Abschluss(VisualElement f, string grund, string satz, string tat, Action tue, Ton ton)
        {
            Text(f, grund ?? satz, "text mitte abschlusstext" + (grund != null ? " fehlt" : ""));
            VisualElement z = Kasten(f, "zeile knopfzeile");
            Knopf(z, "Schließen", "holz", SchliesseFenster);
            Knopf(z, tat, "messing" + (grund != null ? " gesperrt" : ""), () => { if (grund == null) tue(); else Hinweis(grund, true); }, null, grund == null ? ton : Ton.Fehler);
        }

        // ---------- Handel ----------

        void OeffneHandel()
        {
            VisualElement f = Oeffne("rahmen fenster handel");
            int[] da = stand.Dran.waren, dort = stand.teams[1 - stand.amZug].waren;
            int viel = 0, bei = -1;
            for (int i = 1; i < 4; i++) if (da[i] > da[viel]) viel = i;
            for (int i = 0; i < 4; i++) if (i != viel && (bei < 0 || dort[i] > dort[bei])) bei = i;
            handelGibt = (Ware)viel;
            handelWill = (Ware)bei;
            handelGibtMenge = Mathf.Min(1, da[(int)handelGibt]);
            handelWillMenge = Mathf.Min(1, dort[(int)handelWill]);
            fensterNeu = () => ZeichneHandel(f);
            ZeichneHandel(f);
        }

        void ZeichneHandel(VisualElement f)
        {
            f.Clear();
            Team wir = stand.Dran, die = stand.teams[1 - stand.amZug];
            Kopf(f, "Handel", "Stellt ein Angebot zusammen. " + die.name + " muss zustimmen.");
            VisualElement z = Kasten(f, "zeile handelspalten");
            Seite(z, stand.amZug, wir.name + " gibt", wir.waren, handelGibt, handelGibtMenge, w => { handelGibt = w; handelGibtMenge = Mathf.Clamp(handelGibtMenge, 0, wir.waren[(int)w]); if (handelWill == w) { handelWill = (Ware)(((int)w + 1) % 4); handelWillMenge = Mathf.Min(1, die.waren[(int)handelWill]); } ZeichneHandel(f); }, m => { handelGibtMenge = m; ZeichneHandel(f); });
            Bild(z, "IconHandel", "handelpfeil", Messingtext);
            Seite(z, 1 - stand.amZug, die.name + " gibt", die.waren, handelWill, handelWillMenge, w => { handelWill = w; handelWillMenge = Mathf.Clamp(handelWillMenge, 0, die.waren[(int)w]); if (handelGibt == w) { handelGibt = (Ware)(((int)w + 1) % 4); handelGibtMenge = Mathf.Min(1, wir.waren[(int)handelGibt]); } ZeichneHandel(f); }, m => { handelWillMenge = m; ZeichneHandel(f); });
            Aktion a = Aktion.Handle(handelGibt, handelGibtMenge, handelWill, handelWillMenge);
            Abschluss(f, stand.Grund(a), Menge(handelGibtMenge, handelGibt) + " gegen " + Menge(handelWillMenge, handelWill), "Anbieten", () => FrageHandel(a), Ton.Tausch);
        }

        static string Menge(int n, Ware w) => n == 0 ? "nichts" : n + " " + Worte.Name(w);

        static void Seite(VisualElement z, int team, string kopf, int[] waren, Ware gewaehlt, int menge, Action<Ware> ware, Action<int> neu)
        {
            VisualElement s = Kasten(z, "spalte handelseite");
            VisualElement k = Kasten(s, "zeile mitte-zeile");
            Bild(k, "Wappen" + team, "miniwappen");
            Text(k, kopf, "titel gruppe");
            Warenwahl(s, waren, gewaehlt, i => waren[i] > 0, ware);
            VisualElement m = Kasten(s, "zeile mitte-zeile mengenzeile");
            Knopf(m, "−", "holz rund" + (menge > 0 ? "" : " gesperrt"), () => { if (menge > 0) neu(menge - 1); });
            Text(m, menge.ToString(), "zahl mengenzahl");
            Knopf(m, "+", "holz rund" + (menge < waren[(int)gewaehlt] ? "" : " gesperrt"), () => { if (menge < waren[(int)gewaehlt]) neu(menge + 1); });
        }

        void FrageHandel(Aktion a)
        {
            Team wir = stand.Dran, die = stand.teams[1 - stand.amZug];
            if (die.computer)
            {
                // Der Computer nimmt an, wenn er mehr bekommt, oder gleich viel von etwas, das ihm fehlt.
                bool gut = a.gibtMenge > a.willMenge || (a.gibtMenge == a.willMenge && die.waren[(int)a.gibt] < die.waren[(int)a.will] - a.willMenge);
                if (gut) { SchliesseFenster(); Hinweis(die.name + " ist einverstanden"); Gewollt?.Invoke(a); }
                else Hinweis(die.name + " lehnt ab", true);
                return;
            }
            VisualElement f = Oeffne("rahmen fenster frage", OeffneHandel);
            Bild(f, "Wappen" + (1 - stand.amZug), "fragewappen");
            Text(f, die.name + ": einverstanden?", "titel fenstertitel");
            Bild(f, "Linie", "zierlinie");
            VisualElement z = Kasten(f, "zeile mitte-zeile fragezeile");
            Angebot(z, "Ihr bekommt", a.gibtMenge, a.gibt);
            Bild(z, "IconHandel", "handelpfeil", Messingtext);
            Angebot(z, "Ihr gebt", a.willMenge, a.will);
            VisualElement k = Kasten(f, "zeile knopfzeile");
            Knopf(k, "Nein", "holz", () => { SchliesseFenster(); Hinweis(die.name + " lehnt ab"); }, "Kreuz");
            void Ja() { SchliesseFenster(); Gewollt?.Invoke(a); }
            Knopf(k, "Abgemacht", "messing", Ja, "Haken", Ton.Tausch);
            if (Selbst) Spaeter(f, (long)(SelbstNach * 1000f), () => { if (fenster == f) Ja(); });
        }

        static void Angebot(VisualElement z, string kopf, int menge, Ware w)
        {
            VisualElement s = Kasten(z, "spalte angebot");
            Text(s, kopf, "text matt mitte");
            VisualElement r = Kasten(s, "zeile mitte-zeile");
            if (menge == 0) { Text(r, "nichts", "titel gruppe"); return; }
            Text(r, menge.ToString(), "zahl angebotzahl");
            Bild(r, WareIcon((int)w), "angeboticon", WarenFarbe[(int)w]);
            Text(s, Worte.Name(w), "fett mitte");
        }

        // ---------- Zauber ----------

        void OeffneZauber()
        {
            VisualElement f = Oeffne("rahmen fenster zauber");
            fensterNeu = () => ZeichneZauber(f);
            ZeichneZauber(f);
        }

        void ZeichneZauber(VisualElement f)
        {
            f.Clear();
            int[] da = stand.Dran.waren;
            Kopf(f, "Zauber");
            VisualElement kopf = Kasten(f, "zeile mitte-zeile");
            Text(kopf, "Wetter für den nächsten Zug von " + stand.teams[1 - stand.amZug].name, "titel gruppe");
            Kosten(Kasten(kopf, "kostenreihe"), Zahlen.KostenWetterzauber, da);
            VisualElement z = Kasten(f, "wetterwahl");
            for (int i = 0; i < 6; i++)
            {
                Aktion a = Aktion.Rufe((Wetter)i);
                bool schon = stand.vorhersage[0] == (Wetter)i;
                Zauberkarte(z, "Icon" + WetterIcon[i], WetterFarbe[i], Worte.Name((Wetter)i), schon ? "Zieht schon auf" : Worte.Wirkung((Wetter)i), null, schon ? "Dieses Wetter kommt schon" : stand.Grund(a), "wetterkarte", () => { SchliesseFenster(); Gewollt?.Invoke(a); });
            }
            VisualElement u = Kasten(f, "zeile mitte-zeile");
            string g = !stand.Bezahlbar(stand.amZug, Zahlen.KostenBlitz) ? "Es fehlt: " + Fehlt(Zahlen.KostenBlitz, da) : stand.Ziele(Tat.Blitz).Count == 0 ? "Auf der Insel stehen keine feindlichen Ritter" : null;
            Zauberkarte(u, "IconBlitz", new Color(1f, 0.92f, 0.55f), "Blitz", "Trifft einen feindlichen Ritter auf einem Feld eurer Wahl", Zahlen.KostenBlitz, g, "breitkarte", () => { SchliesseFenster(); Auswahl(Tat.Blitz); TatGewaehlt?.Invoke(Tat.Blitz); });
            var horn = new Aktion { tat = Tat.Drachenhorn, feld = -1, nach = -1 };
            Zauberkarte(u, "IconHorn", new Color(1f, 0.60f, 0.32f), "Drachenhorn", "Glut steigt um " + Zahlen.GlutHorn + ". Der Drache träfe jetzt " + stand.teams[DrachenOpfer(stand)].name, Zahlen.KostenDrachenhorn, stand.Grund(horn), "breitkarte", () => { SchliesseFenster(); Gewollt?.Invoke(horn); });
            Knopf(Kasten(f, "zeile knopfzeile"), "Schließen", "holz", SchliesseFenster);
        }

        void Zauberkarte(VisualElement eltern, string icon, Color farbe, string name, string text, int[] preis, string grund, string klasse, Action tue)
        {
            VisualElement k = Kasten(eltern, "zauberkarte " + klasse + (grund == null ? " frei" : ""), true);
            Bild(k, icon, "zaubericon", farbe);
            VisualElement s = Kasten(k, "spalte dehn");
            VisualElement z = Kasten(s, "zeile zauberkopf");
            Text(z, name, "fett zaubername");
            if (preis != null) Kosten(Kasten(z, "kostenreihe"), preis, stand.Dran.waren);
            Text(s, text, "text matt umbruch");
            k.RegisterCallback<ClickEvent>(e =>
            {
                if (grund != null) { Klang.Spiel(Ton.Fehler); Hinweis(grund, true); return; }
                Klang.Spiel(Ton.Waehlen);
                tue();
            });
        }

        // ---------- Menü ----------

        void OeffneMenue()
        {
            VisualElement f = Oeffne("rahmen fenster menue");
            Klang.Spiel(Ton.HoloAuf, 0.5f);
            Kopf(f, "Pause");
            Knopf(f, "Weiter", "messing", SchliesseFenster);
            Knopf(f, "Regeln", "holz", () => OeffneRegeln(0, OeffneMenue), "Buch");
            Laut(f, "Musik", Klang.LautMusik, x => { Klang.LautMusik = x; Merke("inselreiche-musik", x); });
            Laut(f, "Töne", Klang.LautTon, x => { Klang.LautTon = x; Merke("inselreiche-ton", x); Klang.Spiel(Ton.Ware); });
            Schalter(f, "Vollbild", () => Screen.fullScreen, an => Screen.fullScreen = an);
            Knopf(f, "Zum Titel", "holz", () => { SchliesseFenster(); ZumTitel?.Invoke(); });
        }

        /// <summary>Lautstärke als Messingskala mit zehn Strichen.</summary>
        static void Laut(VisualElement eltern, string name, float wert, Action<float> neu)
        {
            VisualElement z = Kasten(eltern, "zeile regler");
            Text(z, name, "fett reglername");
            VisualElement skala = Kasten(z, "zeile skala");
            var striche = new VisualElement[10];
            int stufe = Mathf.RoundToInt(wert * 10f);
            void Male() { for (int i = 0; i < 10; i++) Klasse(striche[i], "voll", i < stufe); }
            for (int i = 0; i < 10; i++)
            {
                int n = i + 1;
                VisualElement s = Kasten(skala, "strichfeld", true);
                striche[i] = Kasten(s, "strich");
                striche[i].style.height = 14f + i * 2.4f;
                s.RegisterCallback<ClickEvent>(e => { stufe = stufe == n && n == 1 ? 0 : n; Male(); neu(stufe / 10f); });
            }
            Male();
        }

        static VisualElement Schalter(VisualElement eltern, string name, Func<bool> ist, Action<bool> setze)
        {
            VisualElement z = Kasten(eltern, "zeile schalter", true);
            VisualElement s = Kasten(z, "schalterbahn");
            Kasten(s, "schalterknauf");
            Text(z, name, "fett schaltername");
            bool an = ist();
            Klasse(z, "an", an);
            z.RegisterCallback<ClickEvent>(e => { an = !an; Klang.Spiel(Ton.Klick); Klasse(z, "an", an); setze(an); });
            return z;
        }

        static void Merke(string schluessel, float wert) { try { PlayerPrefs.SetFloat(schluessel, wert); PlayerPrefs.Save(); } catch (Exception) { } }

        static void LadeLautstaerke()
        {
            try
            {
                Klang.LautMusik = PlayerPrefs.GetFloat("inselreiche-musik", Klang.LautMusik);
                Klang.LautTon = PlayerPrefs.GetFloat("inselreiche-ton", Klang.LautTon);
            }
            catch (Exception) { }
        }

        // ---------- Chronik ----------

        void BaueChronik()
        {
            chronik = Kasten(wurzel, "pergament chronik zu", true);
            VisualElement k = Kasten(chronik, "zeile zwischen");
            Text(k, "Chronik", "titel tinte chroniktitel");
            Knopf(k, null, "nackt", () => ZeigeChronik(false), "Kreuz");
            chronikListe = Dazu(chronik, new ScrollView(ScrollViewMode.Vertical), "chronikliste", true);
            chronikListe.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            // Eigenes Mausrad: Die Schrittweite von ScrollView hängt vom Eingabesystem ab.
            chronikListe.RegisterCallback<WheelEvent>(e =>
            {
                chronikListe.verticalScroller.value += Mathf.Sign(e.delta.y) * 96f;
                e.StopImmediatePropagation();
            }, TrickleDown.TrickleDown);
        }

        void ZeigeChronik(bool an)
        {
            if (chronikOffen == an) return;
            chronikOffen = an;
            Klasse(chronik, "zu", !an);
            if (an) { chronikStand = -1; FuelleChronik(); }
        }

        /// <summary>Neueste Runde oben, damit niemand scrollen muss.</summary>
        void FuelleChronik()
        {
            if (stand == null || chronikStand == stand.chronik.Count) return;
            chronikStand = stand.chronik.Count;
            chronikListe.Clear();
            int runde = -1, gezeigte = 0;
            for (int i = stand.chronik.Count - 1; i >= 0 && gezeigte < 150; i--)
            {
                Ereignis e = stand.chronik[i];
                if (string.IsNullOrEmpty(e.text) || e.was == Was.ZugStart) continue;
                if (e.runde != runde) Text(chronikListe, "Runde " + (runde = e.runde), "titel tinte chronikrunde");
                VisualElement z = Kasten(chronikListe, "zeile chronikzeile");
                if (e.team >= 0) Bild(z, "Wappen" + e.team, "chronikwappen"); else Kasten(z, "chronikwappen");
                Text(z, e.text, "text tinte umbruch dehn");
                gezeigte++;
            }
        }
    }
}
