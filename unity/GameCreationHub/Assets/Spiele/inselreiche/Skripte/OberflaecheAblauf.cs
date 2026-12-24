using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spiele.Inselreiche
{
    /// <summary>Große Momente: Banner, Aufruf zur Abwehr, Übergabe des Laptops, Rückblick.</summary>
    public sealed partial class Oberflaeche
    {
        VisualElement banner, abwehr, uebergabe, rueckblick, uebRing, uebDreh, uebSchein;
        Label bannerGross, bannerKlein, rueckText;
        bool geklickt;
        int bannerNummer;

        void BaueAblauf()
        {
            rueckblick = Kasten(wurzel, "rueckblick aus");
            VisualElement z = Kasten(rueckblick, "zeile rueckzeile", true);
            Text(z, "Rückblick", "titel rucktitel");
            rueckText = Text(z, "", "text rucktext umbruch dehn");
            Knopf(z, "Überspringen", "holz klein", () => RueckblickAbgebrochen = true);
            abwehr = Kasten(wurzel, "abwehr aus", true);
            uebergabe = Kasten(wurzel, "uebergabe aus", true);
        }

        void BaueBanner()
        {
            banner = Kasten(wurzel, "banner aus");
            bannerGross = Text(banner, "", "titel bannergross");
            bannerKlein = Text(banner, "", "text bannerklein");
        }

        /// <summary>Großer Schriftzug in der Mitte (Wetter, Auftrag erfüllt, Drache erwacht). Etwa 1,6 s / tempo.</summary>
        public IEnumerator Banner(string gross, string klein, Color farbe, float tempo)
        {
            if (!Bereit()) yield break;
            int nr = ++bannerNummer;
            tempo = Mathf.Max(0.1f, tempo);
            bannerGross.text = gross ?? "";
            bannerGross.style.color = Color.Lerp(farbe, Color.white, 0.25f);
            bannerKlein.text = klein ?? "";
            Zeige(bannerKlein, !string.IsNullOrEmpty(klein));
            banner.RemoveFromClassList("da");
            Zeige(banner, true);
            banner.BringToFront();
            yield return null;
            yield return null;
            banner.AddToClassList("da");
            yield return Warte(1.3f / tempo);
            if (nr != bannerNummer) yield break; // ein neuer Banner hat übernommen
            banner.RemoveFromClassList("da");
            yield return Warte(0.3f / tempo);
            if (nr == bannerNummer) Zeige(banner, false);
        }

        static IEnumerator Warte(float sekunden) { for (float t = 0f; t < sekunden; t += Time.deltaTime) yield return null; }

        /// <summary>Drückt für die Bilderprobe den großen Knopf.</summary>
        public void ProbeKlick() { geklickt = true; }

        /// <summary>Wartet auf Klick oder Leertaste. Das erste Bild zählt nicht, damit ein alter Tastendruck nicht durchrutscht.</summary>
        IEnumerator WarteAufKlick()
        {
            geklickt = false;
            yield return null;
            for (float t = 0f; !geklickt && !Input.GetKeyDown(KeyCode.Space) && !(Selbst && t > SelbstNach); t += Time.unscaledDeltaTime) yield return null;
            geklickt = false;
        }

        /// <summary>Während des Kampfs: großer Aufruf an die Verteidiger, bis Weiter kommt (Leertaste oder Klick).</summary>
        public IEnumerator Abwehrruf(string teamname, int team, int wuerfel)
        {
            if (!Bereit()) yield break;
            team = Mathf.Clamp(team, 0, 1);
            abwehr.Clear();
            VisualElement b = Kasten(abwehr, "abwehrband");
            Bild(b, "Wappen" + team, "abwehrwappen");
            VisualElement s = Kasten(b, "spalte");
            Label l = Text(s, teamname + ", wehrt euch!", "titel abwehrtitel");
            l.style.color = TeamHell(team);
            VisualElement w = Kasten(s, "zeile");
            for (int i = 0; i < wuerfel; i++) Bild(Bild(w, "Wuerfel", "abwehrwuerfel"), i % 3 == 0 ? "IconSchild" : i % 3 == 1 ? "IconSchwert" : "IconStern", "wuerfelicon", Tinte);
            Text(w, wuerfel == 1 ? "Euer Würfel" : "Eure " + wuerfel + " Würfel", "text abwehrtext");
            Knopf(b, "Würfeln", "messing gross", () => geklickt = true, "Wuerfel");
            Zeige(abwehr, true);
            abwehr.BringToFront();
            yield return null;
            abwehr.AddToClassList("da");
            yield return WarteAufKlick();
            abwehr.RemoveFromClassList("da");
            Zeige(abwehr, false);
            Weiter?.Invoke();
        }

        /// <summary>
        /// Vollbild zwischen den Zügen: Ring aus Messing, „Laptop zu Team Blau drehen“, wer diese Runde die Maus hat, Knopf „Wir sind da“.
        /// gedreht = Text steht um so viele Grad gedreht, damit ihn das andere Team schon beim Drehen lesen kann; nach dem Drehen richtet er sich auf. Endet nach dem Klick.
        /// </summary>
        public IEnumerator Uebergabe(string teamname, int team, string spieler, int gedreht)
        {
            if (!Bereit()) yield break;
            team = Mathf.Clamp(team, 0, 1);
            BaueUebergabe(teamname, team, spieler, gedreht);
            Zeige(uebergabe, true);
            uebergabe.BringToFront();
            uebergabe.style.opacity = 0f;
            Klang.Spiel(Ton.HoloAuf);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f)
            {
                float k = 1f - Mathf.Pow(1f - t, 3f);
                uebergabe.style.opacity = k;
                Drehe(uebRing, (1f - k) * -70f, 0.86f + 0.14f * k);
                yield return null;
            }
            uebergabe.style.opacity = 1f;

            // Warten: Der Ring wandert ruhig weiter und zeigt mit seinem Pfeil, wohin gedreht wird.
            geklickt = false;
            float w = 0f;
            yield return null;
            while (!geklickt && !Input.GetKeyDown(KeyCode.Space) && !(Selbst && w > SelbstNach))
            {
                w += Time.deltaTime;
                Drehe(uebRing, w * 7f, 1f);
                uebSchein.style.opacity = 0.34f + 0.14f * Mathf.Sin(w * 2.2f);
                yield return null;
            }

            // Angekommen: Der Text richtet sich auf, der Ring schwingt mit und öffnet den Blick auf die Insel.
            Klang.Spiel(Ton.Glocke);
            float von = w * 7f, dauer = gedreht == 0 ? 0.35f : 0.95f;
            for (float t = 0f; t < 1f; t += Time.deltaTime / dauer)
            {
                float k = t * t * (3f - 2f * t);
                Drehe(uebDreh, gedreht * (1f - k), 1f);
                Drehe(uebRing, von - gedreht * k, 1f + 0.05f * Mathf.Sin(k * Mathf.PI));
                uebSchein.style.opacity = 0.4f + 0.6f * k;
                yield return null;
            }
            Drehe(uebDreh, 0f, 1f);
            yield return Warte(gedreht == 0 ? 0.1f : 0.35f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.55f)
            {
                float k = t * t;
                Drehe(uebRing, von - gedreht - 40f * k, 1f + 1.6f * k);
                Drehe(uebDreh, 0f, 1f + 0.25f * k);
                uebergabe.style.opacity = 1f - k;
                yield return null;
            }
            Zeige(uebergabe, false);
            Weiter?.Invoke();
        }

        void BaueUebergabe(string teamname, int team, string spieler, int gedreht)
        {
            uebergabe.Clear();
            Kasten(uebergabe, "uebgrund");
            uebSchein = Bild(uebergabe, "Schein", "uebschein", Mass.TeamLicht[team]);
            Bild(uebergabe, "RingGrund", "uebscheibe");
            uebRing = Bild(uebergabe, "Ring", "uebring");
            uebDreh = Kasten(uebergabe, "uebdreh");
            Bild(uebDreh, "Wappen" + team, "uebwappen");
            Text(uebDreh, gedreht == 0 ? "Jetzt spielt" : "Laptop zu", "titel uebklein");
            Label l = Text(uebDreh, teamname, "titel uebgross");
            l.style.color = TeamHell(team);
            if (teamname != null && teamname.Length > 10) l.AddToClassList("lang");
            if (gedreht != 0) Text(uebDreh, "drehen", "titel uebklein");
            VisualElement z = Kasten(uebDreh, "zeile uebmaus");
            if (!string.IsNullOrWhiteSpace(spieler))
            {
                Bild(z, "IconMaus", "uebmausicon", Messingtext);
                Text(z, spieler + " hat die Maus", "text uebtext");
            }
            Knopf(uebDreh, "Wir sind da", "messing gross", () => geklickt = true);
            Drehe(uebDreh, gedreht, 1f);
            // Für die Seite, die gerade fertig ist, steht dasselbe aufrecht unten links.
            if (gedreht == 0) return;
            VisualElement f = Kasten(uebergabe, "uebfuss");
            Bild(f, "IconLaptop", "uebfussicon", Messingtext);
            Text(f, "Dreht den Laptop", "titel uebfusstext");
            Text(f, "zu " + teamname, "titel uebfusstext");
        }

        static void Drehe(VisualElement v, float grad, float mass)
        {
            v.style.rotate = new Rotate(new Angle(grad, AngleUnit.Degree));
            v.style.scale = new Scale(new Vector3(mass, mass, 1f));
        }

        /// <summary>Balken „Rückblick“ mit Satz zum Ereignis und Knopf Überspringen (setzt RueckblickAbgebrochen). null = ausblenden.</summary>
        public void Rueckblick(string text)
        {
            if (!Bereit()) return;
            Zeige(rueckblick, text != null);
            if (!string.IsNullOrEmpty(text)) rueckText.text = text;
        }

        public bool RueckblickAbgebrochen { get; set; }
    }
}
