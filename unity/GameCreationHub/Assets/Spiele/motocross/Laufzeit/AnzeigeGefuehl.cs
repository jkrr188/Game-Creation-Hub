using Kampf;
using UnityEngine;

namespace Mx
{
    /// Der leise Teil der Anzeige: Flow als glühende Linie, Kette im Freeride, Gegner vor und hinter dir, Zwischenzeit und wie genau das Abdrücken saß.
    /// Alles dünn und am Rand: Bahn und Landepunkt bleiben frei
    public partial class Anzeige
    {
        /// „Anzeige beim Fahren: Wenig“
        static bool Wenig => Einstellungen.Hud.Stufe == 2;
        /// 0…1, steigt schnell und fällt weich
        static float Puls(float t) => .5f - .5f * Mathf.Cos(t * 5.5f);
        float uhr;
        void GefuehlSchritt(float dt)
        {
            uhr += dt;
            FlowSchritt(dt);
            Verfolge(ref vorn, r.Nachbar(true), dt);
            Verfolge(ref hinten, r.Nachbar(false), dt);
            zwischenZeit -= dt;
            trefferZeit -= dt;
            hinweisDa = Mathf.MoveTowards(hinweisDa, hinweis && hilfe <= 0 ? 1 : 0, dt * 4);
            KetteSchritt(dt);
        }

        // ---------- Flow: eine dünne Linie unter dem Drehzahlmesser ----------
        float glut, flowAlt;
        int stufeAlt;
        float stufeBlitz;
        void FlowSchritt(float dt)
        {
            float w = r.flow.wert;
            if (w > flowAlt + .01f) glut = Mathf.Min(1, glut + (w - flowAlt) * 7);
            flowAlt = w;
            glut = Mathf.Max(0, glut - dt * 1.1f);
            if (r.flow.Stufe > stufeAlt) stufeBlitz = 1;
            stufeAlt = r.flow.Stufe;
            stufeBlitz = Mathf.Max(0, stufeBlitz - dt * .7f);
        }
        void FlowLinie(float x, float y, float breit)
        {
            var bahn = new Rect(x + 62, y - 1.5f, breit - 62, 3);
            int stufe = r.flow.Stufe;
            // Läuft er aus, wird die Linie matt und atmet: dranbleiben
            float halt = r.flow.Halt, kraft = halt > .25f || flow < .02f ? 1 : Mathf.Lerp(.55f, .85f, Puls(uhr));
            Zeichner.Text(x, y, "Flow", 24, stufe == 3 ? Zeichen.GELB : KLEIN, Schnitt.Halbfett, Rand.Links, true);
            Zeichen.Flaeche(bahn, Zeichen.PAPIER.Mit(.24f), false);
            float lang = bahn.width * flow, ende = bahn.x + lang, hitze = Mathf.Clamp01(stufe / 3f * .55f + glut * .6f);
            if (lang > 1)
            {
                // Glut: weicher Schein rund um die Linie, am stärksten an ihrer Spitze
                if (hitze > .02f)
                {
                    Zeichen.Form("schein", new Rect(bahn.x - 20, y - 20, lang + 40, 40), Zeichen.GELB.Mit(.26f * hitze * kraft));
                    Zeichen.Form("schein", new Rect(ende - 30, y - 30, 60, 60), Zeichen.GELB.Mit(.55f * hitze * kraft));
                }
                Zeichen.Flaeche(new Rect(bahn.x, bahn.y - .5f, lang, 4), Color.Lerp(Zeichen.GELB, Zeichen.PAPIER, .7f * stufeBlitz).Mit(kraft), false);
            }
            for (int i = 0; i < Flow.STUFEN.Length; i++)
            {   // kurze schräge Striche: erreicht = gelb, eben erreicht = groß
                bool da = stufe > i;
                float h = 11 + (da && i == stufe - 1 ? 9 * stufeBlitz : 0);
                Zeichen.Schild(new Rect(bahn.x + bahn.width * Flow.STUFEN[i] - 2, y - h / 2, 4, h), da ? Zeichen.GELB : Zeichen.PAPIER.Mit(.45f));
            }
        }

        // ---------- Gegner vor und hinter dir ----------
        struct Nachbarschaft { public Rivale wer; public float sek, alt, zeit, trend, eng; }
        Nachbarschaft vorn, hinten;
        /// Ab diesem Abstand (Sekunden) steht eine Linie darunter, die mit der Nähe wächst
        const float NAH = 3;
        static void Verfolge(ref Nachbarschaft n, (Rivale r, float sek)? jetzt, float dt)
        {
            if (jetzt is not { } j) { n = default; return; }
            if (n.wer != j.r) n = new Nachbarschaft { wer = j.r, sek = j.sek, alt = j.sek };
            n.sek = j.sek;
            if ((n.zeit += dt) >= .5f)
            {
                n.trend = Mathf.Lerp(n.trend, (j.sek - n.alt) / n.zeit, .45f);
                n.alt = j.sek;
                n.zeit = 0;
            }
            n.eng = Mathf.MoveTowards(n.eng, j.sek < NAH && n.trend < -.02f ? 1 : 0, dt * 1.2f);
        }
        void Nachbar(float x, float y, in Nachbarschaft n, string sek, Color ton)
        {
            float p = n.eng * Puls(uhr), nah = 1 - Mathf.Clamp01(n.sek / NAH);
            Zeichen.Echt(new Rect(x, y - 12, 6, 24), n.wer.farbe);
            Zeichner.Text(x + 18, y, n.wer.name, 24, Zeichen.PAPIER, Schnitt.Halbfett, Rand.Links, true);
            Zeichner.Text(x + 262, y, sek, 24, Color.Lerp(Zeichen.PAPIER, ton, n.eng * (.35f + .65f * p)), Schnitt.Halbfett, Rand.Rechts, true);
            if (nah <= 0) return;
            Zeichen.Flaeche(new Rect(x + 18, y + 17, 244, 2), Zeichen.PAPIER.Mit(.18f), false);
            Zeichen.Flaeche(new Rect(x + 18, y + 16.5f, 244 * nah, 3), ton.Mit(.50f + .50f * p), false);
        }

        // ---------- Zwischenzeit unter der Uhr ----------
        float zwischenZeit;
        bool zwischenGut;
        string zwischenText = "";
        const float ZWISCHEN = 3.4f;
        /// Sekunden zur eigenen besten Runde, − = schneller
        public void Zwischen(float d)
        {
            zwischenGut = d <= 0;
            zwischenText = (d < 0 ? "–" : "+") + Mathf.Abs(d).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');
            zwischenZeit = ZWISCHEN;
        }
        void Zwischenzeit(float x, float y)
        {
            if (zwischenZeit <= 0) return;
            float a = Mathf.Clamp01(zwischenZeit * 3) * Mathf.Clamp01((ZWISCHEN - zwischenZeit) * 8);
            Zeichen.Schrift(x, y, zwischenText, 40, (zwischenGut ? Zeichen.GELB : Zeichen.PAPIER).Mit(a), Rand.Rechts, true);
            Zeichner.Text(x - Zeichner.Breite(zwischenText, 40, Schnitt.Fett) - 16, y + 2, "zur Bestzeit", 24, KLEIN.Mit(.9f * a), Schnitt.Halbfett, Rand.Rechts, true);
        }

        // ---------- Abdrücken: zu früh, genau, zu spät ----------
        const float TREFFER = 1.5f;
        float trefferZeit, trefferWo;
        float TrefferDa => trefferZeit <= 0 || Wenig ? 0 : Mathf.Clamp01(trefferZeit * 3) * Mathf.Clamp01((TREFFER - trefferZeit) * 12);
        bool trefferSass;
        string trefferText = "";
        /// wo = −1 viel zu früh … 1 viel zu spät. kurz = nicht lange genug geduckt
        public void Abgedrueckt(float wo, bool sass, bool kurz = false)
        {
            (trefferWo, trefferSass, trefferZeit) = (wo, sass, TREFFER);
            trefferText = sass ? "Genau" : kurz ? "Länger halten" : wo < 0 ? "Zu früh" : "Zu spät";
        }
        bool hinweis, hinweisGespannt;
        float hinweisDa;
        readonly Zettel hinweisT = new(), hinweis2T = new();
        /// da = gleich kommt ein Sprung, gespannt = der Fahrer duckt sich schon
        public void Hinweis(bool da, bool gespannt) { hinweis = da; hinweisGespannt = gespannt; }
        void Abdruck(float x, float y)
        {
            if (trefferZeit > 0)
            {
                const float HALB = 92;
                float a = TrefferDa;
                bool sass = trefferSass;
                Zeichen.Form("schein", new Rect(x - 220, y - 62, 440, 124), Zeichen.ERDE.Mit(.62f * a));
                // Die Kante ist der Strich in der Mitte, der Punkt zeigt, wo losgelassen wurde
                Zeichen.Flaeche(new Rect(x - HALB, y - 1, 2 * HALB, 2), Zeichen.PAPIER.Mit(.45f * a), false);
                Zeichen.Schild(new Rect(x - 2, y - 9, 4, 18), (sass ? Zeichen.GELB : Zeichen.PAPIER).Mit(.9f * a));
                if (sass) Zeichen.Form("schein", new Rect(x - 42, y - 42, 84, 84), Zeichen.GELB.Mit(.55f * a * Mathf.Clamp01(trefferZeit / TREFFER)));
                Zeichen.Kreis(x + trefferWo * (HALB - 7), y, sass ? 8 : 6, (sass ? Zeichen.GELB : Zeichen.PAPIER).Mit(a));
                Zeichner.Text(x, y + 30, trefferText, 24, (sass ? Zeichen.GELB : Zeichen.PAPIER).Mit(a), Schnitt.Halbfett, Rand.Mitte, true);
                return;
            }
            if (hinweisDa <= 0) return;
            if (hinweisT.Neu(sim ? 1 : 0, (int)Eingabe.Taste(Aktion.Ducken), Einstellungen.GewichtUm.Stufe))
                hinweisT.text = sim ? Einstellungen.GewichtUm.An ? "Rechten Stick zurück halten," : "Rechten Stick vor halten," : Eingabe.Name(Aktion.Ducken) + " halten,";
            const string LOS = "an der Kante loslassen";
            // Hell ist, was gerade dran ist
            float eins = Zeichner.Breite(hinweisT.text, 28, Schnitt.Halbfett), b = eins + 10 + Zeichner.Breite(LOS, 28, Schnitt.Halbfett), links = x - b / 2;
            Zeichen.Form("schein", new Rect(x - b / 2 - 120, y - 70, b + 240, 140), Zeichen.ERDE.Mit(.70f * hinweisDa));
            Zeichner.Text(links, y, hinweisT.text, 28, (hinweisGespannt ? Zeichen.PAPIER : Zeichen.GELB).Mit(hinweisDa), Schnitt.Halbfett, Rand.Links, true);
            Zeichner.Text(links + eins + 10, y, LOS, 28, (hinweisGespannt ? Zeichen.GELB : Zeichen.PAPIER).Mit(hinweisDa), Schnitt.Halbfett, Rand.Links, true);
        }

        // ---------- Freeride, oben rechts: die Kette und am Ende der Line eine ruhige Zusammenfassung ----------
        /// Nur im Freeride
        public Kette kette;
        const float FAZIT = 7;
        LinienFahrt fazit;
        string fazitKette, fazitWeite, fazitWhip, fazitBest;
        float fazitZeit, ketteDa, ketteBlitz, wegZeit;
        int ketteStelle = -1;
        string ketteWert = "", ketteMal = "", wegText = "";
        readonly Zettel schwebtT = new();
        public void Fazit(LinienFahrt f)
        {
            fazit = f;
            fazitZeit = FAZIT;
            fazitKette = Wertung.Tausender(f.kette);
            fazitWeite = f.weite > 0 ? f.weite.ToString("0") + " m" : "";
            fazitWhip = f.whip > 0 ? f.whip.ToString("0") + "°" : "";
            fazitBest = f.rekord ? "Neuer Bestwert" : $"Bestwert {Wertung.Tausender(f.vorher)}, es fehlen {Wertung.Tausender(f.vorher - f.kette)}";
            if (!f.rekord && f.vorher <= f.kette) fazitBest = "Bestwert eingestellt";
        }
        /// Ein Sturz nimmt die Kette mit
        public void KetteWeg(int wert) { wegText = Wertung.Tausender(wert); wegZeit = 1.6f; }
        void KetteSchritt(float dt)
        {
            fazitZeit -= dt;
            wegZeit -= dt;
            ketteBlitz = Mathf.Max(0, ketteBlitz - dt * 2);
            if (kette == null) return;
            if (kette.Stelle != ketteStelle)
            {
                ketteStelle = kette.Stelle;
                if (kette.Glieder > 0)
                {
                    ketteWert = Wertung.Tausender(kette.Wert);
                    ketteMal = kette.Mal > 1 ? "×" + kette.Mal.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',') : "";
                    ketteBlitz = 1;
                }
            }
            ketteDa = Mathf.MoveTowards(ketteDa, kette.Glieder > 0 ? 1 : 0, dt * 3);
        }
        void Kettenfeld(float x)
        {
            if (fazitZeit > 0) { Zusammenfassung(x); return; }
            if (Wenig || park != null) return; // das Event zählt seine eigenen Punkte
            if (wegZeit > 0)
            {
                float w = Mathf.Clamp01(wegZeit * 2);
                Zeichen.Form("schein", new Rect(x - 400, -60, 560, 290), Zeichen.ERDE.Mit(.70f * w));
                Zeichen.Schrift(x, 66, wegText, 54, Zeichen.PAPIER.Mit(.45f * w), Rand.Rechts, true);
                Zeichner.Text(x, 112, "Kette verloren", 24, Zeichen.ROT.Mit(w), Schnitt.Halbfett, Rand.Rechts, true);
                return;
            }
            if (ketteDa <= 0) return;
            float a = ketteDa;
            Zeichen.Form("schein", new Rect(x - 520, -90, 720, 370), Zeichen.ERDE.Mit(.74f * a));
            Zeichen.Schrift(x, 66, ketteWert, 54, Color.Lerp(Zeichen.PAPIER, Zeichen.GELB, ketteBlitz).Mit(a), Rand.Rechts, true);
            float bw = Zeichner.Breite(ketteWert, 54, Schnitt.Fett);
            if (ketteMal != "") Zeichen.Schrift(x - bw - 18, 70, ketteMal, 32, Zeichen.GELB.Mit(a), Rand.Rechts, true);
            Zeichner.Text(x, 112, kette.Zuletzt, 24, KLEIN.Mit(.9f * a), Schnitt.Halbfett, Rand.Rechts, true);
            // So lange hält sie noch
            const float LANG = 262;
            float rest = kette.Rest, matt = rest < .3f ? Mathf.Lerp(.5f, 1, Puls(uhr)) : 1;
            Zeichen.Flaeche(new Rect(x - LANG, 136, LANG, 2), Zeichen.PAPIER.Mit(.20f * a), false);
            Zeichen.Flaeche(new Rect(x - LANG * rest, 135.5f, LANG * rest, 3), Zeichen.GELB.Mit(a * matt), false);
            int offen = kette.Schwebt;
            if (offen > 0) Zeichner.Text(x, 162, schwebtT.Neu(offen) ? schwebtT.text = $"+{offen} nach der Landung" : schwebtT.text, 24, KLEIN.Mit(.8f * a), Schnitt.Normal, Rand.Rechts, true);
        }
        void Zusammenfassung(float x)
        {
            float a = Mathf.Clamp01(fazitZeit * 1.5f) * Mathf.Clamp01((FAZIT - fazitZeit) * 3), y = 62;
            const float LANG = 340;
            Zeichen.Form("schein", new Rect(x - 620, -130, 860, 580), Zeichen.ERDE.Mit(.84f * a));
            Zeichen.Schrift(x, y, fazit.linie.name, 42, Zeichen.PAPIER.Mit(a), Rand.Rechts, true);
            Zeichen.Echt(new Rect(x - LANG, y + 32, LANG, 3), fazit.linie.Farbe.Mit(a));
            y += 62;
            void Zeile(string was, string wert, bool gross)
            {
                if (wert == "") return;
                Zeichner.Text(x - LANG, y, was, 24, KLEIN.Mit(.9f * a), Schnitt.Halbfett, Rand.Links, true);
                Zeichen.Schrift(x, y, wert, gross ? 36 : 28, (gross && fazit.rekord ? Zeichen.GELB : Zeichen.PAPIER).Mit(a), Rand.Rechts, true);
                y += 38;
            }
            Zeile("Kette", fazitKette, true);
            Zeile("Größter Sprung", fazitWeite, false);
            Zeile("Größter Whip", fazitWhip, false);
            Zeichner.Text(x, y + 2, fazitBest, 24, (fazit.rekord ? Zeichen.GELB : KLEIN).Mit(a), Schnitt.Halbfett, Rand.Rechts, true);
        }
    }
}
