using System;
using Kampf;
using UnityEngine;

namespace Mx
{
    /// Karriere, Freies Fahren, Pause und Ergebnis. Links wählt man, rechts steht alles zur Wahl, dazwischen bleibt das Bild frei.
    /// Papier = gewählt, Gelb = das löst Enter oder der nächste Klick aus. Bausteine stehen in MenueStart.cs
    public partial class Menue
    {
        /// Setzt Motocross: wo man gerade steht, für die Pause („Runde 1 von 3, Platz 5 von 5“)
        public Func<(string wo, string stand)> Lage = () => ("", "");

        /// Rechte Spalte: Breite und linke Kante
        const float RECHTS = 540;
        static float RX => Zeichner.B - 90 - RECHTS;

        // ---------- Bild der Strecke hinter der Seite ----------
        string bildNeu, bildAlt;
        float bildAuf = 1;
        /// Neue Strecke gewählt: Ihr Bild blendet über das alte
        void Hintergrund(string strecke)
        {
            if (strecke != bildNeu)
            {
                bildAlt = bildAuf > .5f ? bildNeu : bildAlt;
                bildNeu = strecke;
                bildAuf = 0;
            }
            bildAuf = Mathf.Min(1, bildAuf + takt * 4);
            var alles = new Rect(0, 0, Zeichner.B, Zeichner.H);
            if (bildAuf < 1 && bildAlt != null) Zeichen.Foto(bildAlt, alles, auf);
            if (!Zeichen.Foto(bildNeu, alles, bildAuf * auf)) Zeichen.Flaeche(alles, Zeichen.ERDE.Mit(.86f * auf), false); // Stile ohne Fotos
            Zeichen.Verlauf("links", new Rect(0, 0, 1080, Zeichner.H), .97f * auf);
            // Auf schmalen Bildschirmen bleibt zwischen den Spalten kein Platz fürs Bild: eine Fläche statt eines Schlitzes
            float links = X + 640, rechts = RX - 44;
            if (rechts - links < 200) rechts = links;
            Zeichen.Flaeche(new Rect(0, 0, links, Zeichner.H), Zeichen.ERDE.Mit(.82f * auf), false);
            Zeichen.Flaeche(new Rect(rechts, 0, Zeichner.B - rechts, Zeichner.H), Zeichen.ERDE.Mit(.94f * auf), false);
            Zeichen.Verlauf("unten", new Rect(0, Zeichner.H - 200, Zeichner.B, 200), .8f * auf);
        }
        /// Zeile einer Liste. Mit der Maus wählt erst der Klick: Auf dem Weg nach rechts fährt sie über andere Zeilen. Der zweite Klick auf die gewählte Zeile startet
        bool Listenzeile(Rect r, string name, bool schon, out bool nimm)
        {
            bool los = Bedienung.Knopf(r, out bool hell);
            nimm = hell && !Bedienung.MitMaus || los;
            float g = Weich(Glanz("Zeile " + name, hell || schon));
            bool an = schon || nimm;
            Zeichen.Schild(r, Zeichen.PAPIER.Mit((an ? 0 : .10f + .12f * g) * auf));
            if (an) Zeichen.Schild(new Rect(r.x, r.y, r.width * Mathf.Max(.2f, g), r.height), Zeichen.PAPIER.Mit(auf));
            if (los) Klang(true);
            return los && (schon || !Bedienung.MitMaus);
        }
        /// Unten links auf beiden Seiten. true = zurück oder in die Werkstatt, die Seite ist dann eine andere
        bool Fuss(float y)
        {
            // So breit, dass „runter“ von der letzten Zeile hier landet und nicht beim Bike
            if (SchildKnopf(new Rect(X - 24, y, 340, 62), "Zurück", false)) { Oeffne(Seite.Start); return true; }
            var r = new Rect(X + 324, y, 292, 62);
            bool los = Bedienung.Knopf(r, out bool hell);
            float g = Weich(Glanz("Bike", hell));
            if (hell) knopfJetzt = "Bike";
            Zeichen.Schild(r, Zeichen.PAPIER.Mit(.16f * auf));
            Zeichen.Schild(new Rect(r.x, r.y, r.width * g, r.height), Zeichen.GELB.Mit(auf));
            Farbfeld(new Rect(r.x + 26, r.y + 18, 30, 26), bike);
            Zeichen.Schrift(r.x + 70, r.center.y, bike.name, 28, (g > .5f ? Zeichen.TINTE : Zeichen.PAPIER).Mit(auf), Rand.Links, false, r.width - 96);
            if (los) { Klang(true); OeffneGarage(); }
            return los;
        }
        void Kopfzeile(string s) => Zeichen.Schrift(X - 4, 92, s, 72, Zeichen.PAPIER.Mit(auf), Rand.Links, true);
        void Kopf2(float y, string s) => Zeichen.Schrift(RX, y, s, 28, Zeichen.PAPIER.Mit(auf));
        void Karte(StreckenBild k, Rect r) => k.Zeichne(r, Zeichen.PAPIER.Mit(auf));

        // ---------- Karriere ----------
        static string Art(Lauf l) => l.modus switch
        {
            Modus.Rennen => $"Rennen über {l.runden} Runden",
            Modus.KO => "K.O.-Rennen",
            Modus.Front => "Verfolgung",
            Modus.Geist => "Eine Runde allein",
            _ => "Freies Fahren",
        };
        string Warum(Lauf l, bool da) => !da ? "Strecke fehlt in diesem Programm" : $"Erst {stand.Vorgaenger(l)?.name} schaffen";

        void Karriere()
        {
            Hintergrund(wahl.strecke);
            Kopfzeile("Karriere");
            Zeichner.Text(X + 606, 96, $"{stand.Sterne} von {Spielstand.Hoechstens} Sternen", 24, Zeichen.PAPIER.Mit(.92f * auf), Schnitt.Halbfett, Rand.Rechts, true);
            float y = 164;
            for (int i = 0; i < Kampagne.Alle.Length; i++, y += 114)
                if (EventZeile(Kampagne.Alle[i], i + 1, new Rect(X - 24, y, SPALTE, 106))) return;
            if (Fuss(868)) return;
            Einzelheiten();
            Tastenzeile("[Enter|A] starten [A D|Steuerkreuz] Stufe [G|Y] Werkstatt [Esc|B] zurück");
        }
        bool EventZeile(Lauf l, int nr, Rect r)
        {
            bool da = spielbar(l.strecke), offen = da && stand.Offen(l), los = Listenzeile(r, l.id, wahl == l, out bool nimm);
            if (nimm) wahl = l;
            bool an = wahl == l;
            var schrift = (an ? Zeichen.TINTE : Zeichen.PAPIER).Mit(auf);
            float m = r.center.y;
            Zeichen.Tafel(new Rect(r.x + 32, m - 35, 62, 70), nr.ToString(), (offen ? Zeichen.GELB : an ? Zeichen.TINTE.Mit(.40f) : Zeichen.PAPIER.Mit(.34f)).Mit(auf), (offen ? Zeichen.TINTE : Zeichen.PAPIER).Mit(auf));
            Zeichen.Schrift(r.x + 122, m - 17, l.name, 34, schrift.Mit(offen ? 1 : .80f));
            Zeichner.Text(r.x + 122, m + 22, offen ? $"{Art(l)}, {Strecken.Info(l.strecke).ort}" : Warum(l, da), 22, schrift.Mit(an ? .92f : .84f));
            if (offen)
            {
                int n = stand.Von(l).sterne;
                for (int i = 0; i < 3; i++) Zeichen.Stern(new Rect(r.xMax - 158 + i * 40, m - 35, 34, 34), i < n ? (an ? AMBER : Zeichen.GELB).Mit(auf) : schrift.Mit(.20f));
            }
            else Zeichner.Form("schloss", new Rect(r.xMax - 78, m - 20, 34, 40), schrift.Mit(.70f));
            if (los && offen) Starten(l);
            return los && offen;
        }
        /// Gelb auf hellem Papier wäre kaum zu sehen
        static readonly Color AMBER = new(.88f, .52f, .02f);

        void Einzelheiten()
        {
            var l = wahl;
            bool da = spielbar(l.strecke), offen = da && stand.Offen(l);
            Zeichen.Schrift(RX - 2, 92, l.name, 52, Zeichen.PAPIER.Mit(auf), Rand.Links, false, RECHTS);
            Zeichner.Absatz(RX, 132, RECHTS, l.text, 24, Zeichen.PAPIER.Mit(.92f * auf));
            Streckendaten(l.strecke, new Rect(RX, 240, 250, 250), Art(l));

            float y = 536;
            Kopf2(y, "Ziele");
            y += 40;
            void Ziel(string s)
            {
                Zeichen.Form("raute-voll", new Rect(RX + 2, y - 7, 14, 14), Zeichen.GELB.Mit(auf));
                Zeichner.Text(RX + 32, y, s, 24, Zeichen.PAPIER.Mit(auf));
                y += 36;
            }
            var e = stand.Von(l);
            Ziel(l.ziel);
            if (l.modus is Modus.Rennen or Modus.Geist) Ziel("Unter " + Wertung.Uhr(Kampagne.Sollzeit(l, stand.stufe), 0) + " bleiben");
            Ziel($"{l.perfekt} perfekte Landungen");

            Kopf2(714, "Stufe");
            Zeichner.Text(RX + RECHTS, 714, Kampagne.Stufen[stand.stufe].text, 22, Zeichen.PAPIER.Mit(.90f * auf), Schnitt.Normal, Rand.Rechts);
            float w = (RECHTS - 8) / 3;
            for (int i = 0; i < 3; i++)
            {
                var q = new Rect(RX + i * (w + 4), 740, w, 52);
                if (Blattfeld(q, Kampagne.Stufen[i].name, i == stand.stufe, 25, out _)) stand.stufe = i;
            }
            string best = e.sterne == 0 ? "Noch nicht geschafft" : $"Dein Rekord: {Wertung.Tausender(e.punkte)} Punkte" + (e.zeit > 0 ? ", " + Wertung.Uhr(e.zeit, 2) : "");
            Zeichner.Text(RX, 820, best, 23, Zeichen.PAPIER.Mit(.92f * auf), Schnitt.Halbfett, Rand.Links, false, RECHTS);
            if (e.sterne > 0 && stand.BestMit(l.id) is { } mit) Zeichner.Text(RX, 850, $"mit {Bikes.Finde(mit.bike)?.name}, {mit.Paket()?.name ?? "eigener Aufbau"}", 21, Zeichen.PAPIER.Mit(.84f * auf), Schnitt.Normal, Rand.Links, false, RECHTS);
            if (!offen)
            {
                Zeichner.Form("schloss", new Rect(RX + 4, 881, 30, 36), Zeichen.PAPIER.Mit(.80f * auf));
                Zeichner.Text(RX + 52, 900, Warum(l, da), 26, Zeichen.PAPIER.Mit(auf), Schnitt.Halbfett, Rand.Links, false, RECHTS - 60);
            }
            else if (SchildKnopf(new Rect(RX - 10, 872, RECHTS + 20, 66), "Starten", true)) Starten(l);
        }
        /// Karte und daneben, was man über die Strecke wissen will
        void Streckendaten(string strecke, Rect r, string art)
        {
            var karte = StreckenBild.Hol(strecke);
            Karte(karte, r);
            float x = r.xMax + 34, y = r.y + 44;
            void Zeile(string gross, string klein)
            {
                Zeichen.Schrift(x, y, gross, 38, Zeichen.PAPIER.Mit(auf));
                Zeichner.Text(x, y + 32, klein, 21, Zeichen.PAPIER.Mit(.88f * auf));
                y += 84;
            }
            if (karte.Da)
            {
                Zeile($"{karte.Laenge / 1000:0.0} km".Replace('.', ','), "Länge");
                Zeile(karte.Spruenge.ToString(), "Sprünge");
            }
            else y += 168;
            Zeichner.Text(x, y - 10, Strecken.Info(strecke).ort, 24, Zeichen.PAPIER.Mit(auf), Schnitt.Halbfett);
            if (art != "") Zeichner.Text(x, y + 20, art, 21, Zeichen.PAPIER.Mit(.88f * auf));
        }

        // ---------- Freies Fahren ----------
        void Freies()
        {
            Hintergrund(freieStrecke);
            Kopfzeile("Freies Fahren");
            float y = 164;
            foreach (var s in Strecken.Alle)
            {
                var r = new Rect(X - 24, y, SPALTE, 150);
                bool da = spielbar(s.id), los = Listenzeile(r, s.id, freieStrecke == s.id, out bool nimm);
                if (nimm) freieStrecke = s.id;
                bool an = freieStrecke == s.id;
                var schrift = (an ? Zeichen.TINTE : Zeichen.PAPIER).Mit(auf);
                var bild = new Rect(r.x + 44, r.y + 15, 192, 120);
                if (!Zeichen.Foto(s.id, bild, auf)) StreckenBild.Hol(s.id).Zeichne(new Rect(bild.x + 36, bild.y, 120, 120), schrift);
                Zeichen.Schrift(bild.xMax + 28, r.center.y - 18, s.name, 40, schrift.Mit(da ? 1 : .80f));
                Zeichner.Text(bild.xMax + 28, r.center.y + 28, da ? s.ort : "Fehlt in diesem Programm", 23, schrift.Mit(.90f));
                if (!da) Zeichner.Form("schloss", new Rect(r.xMax - 78, r.center.y - 20, 34, 40), schrift.Mit(.70f));
                if (los && da) { FreiFahren(s.id); return; }
                y += 162;
            }
            if (Fuss(868)) return;

            var info = Strecken.Info(freieStrecke);
            Zeichen.Schrift(RX - 2, 92, info.name, 52, Zeichen.PAPIER.Mit(auf), Rand.Links, false, RECHTS);
            Zeichner.Absatz(RX, 132, RECHTS, info.text, 24, Zeichen.PAPIER.Mit(.92f * auf));
            Streckendaten(info.id, new Rect(RX, 240, 330, 330), "");
            Zeichner.Absatz(RX, 640, RECHTS, "Runden ohne Gegner und ohne Ende. Gut zum Üben: In der Pause kannst du dein Bike umbauen.", 24, Zeichen.PAPIER.Mit(.92f * auf));
            if (spielbar(info.id)) { if (SchildKnopf(new Rect(RX - 10, 872, RECHTS + 20, 66), "Losfahren", true)) { FreiFahren(info.id); return; } }
            else Zeichner.Text(RX, 900, "Strecke fehlt in diesem Programm", 26, Zeichen.PAPIER.Mit(auf), Schnitt.Halbfett);
            Tastenzeile("[Enter|A] losfahren [G|Y] Werkstatt [Esc|B] zurück");
        }

        // ---------- Pause ----------
        void Pause()
        {
            Zeichen.Flaeche(new Rect(0, 0, Zeichner.B, Zeichner.H), Zeichen.ERDE.Mit(.40f * auf), false);
            Zeichen.Verlauf("links", new Rect(0, 0, 1180, Zeichner.H), .97f * auf);
            Zeichen.Schrift(X - 6, 156, "Pause", 112, Zeichen.PAPIER.Mit(auf), Rand.Links, true);
            var (wo, lage) = Lage();
            Zeichner.Text(X, 238, wo, 32, Zeichen.PAPIER.Mit(auf), Schnitt.Halbfett, Rand.Links, true);
            Zeichner.Text(X, 278, lage, 26, Zeichen.PAPIER.Mit(.92f * auf), Schnitt.Normal, Rand.Links, true);
            const float BREIT = 520;
            float y = 374;
            if (Punkt(X, y, "Weiter", BREIT, 44, "")) { Weiter(); return; }
            if (Punkt(X, y += 74, "Neu starten", BREIT, 44, "")) { Neustart(); return; }
            if (Punkt(X, y += 74, "Einstellungen", BREIT, 44, "")) { OeffneEinstellungen(); return; }
            if (freieFahrt && Punkt(X, y += 74, "Werkstatt", BREIT, 44, bike.name)) { OeffneGarage(); return; }
            if (Punkt(X, y += 74, "Zum Menü", BREIT, 44, "")) { ZumMenue(); return; }
            if (Punkt(X, y += 74, "Beenden", BREIT, 44, "")) { Beenden(); return; }
            if (imPark && park.Length > 0) Medaillen(Zeichner.B - 70 - 720, 96, 720);
            Tastenzeile(freieFahrt ? "[Enter|A] wählen [G|Y] Werkstatt [Esc|B] weiterfahren" : "[Enter|A] wählen [Esc|B] weiterfahren");
        }
        /// Park-Events mit Medaille, Bestwert und der nächsten Grenze
        void Medaillen(float x, float y, float breit)
        {
            const float ZEILE = 92;
            Zeichen.Flaeche(new Rect(x, y, breit, 96 + park.Length * ZEILE), Zeichen.ERDE.Mit(.94f * auf));
            Zeichen.Schrift(x + 32, y + 46, "Events im Park", 34, Zeichen.PAPIER.Mit(auf));
            Zeichner.Text(x + breit - 32, y + 46, "Fahr durch ein Tor", 22, Zeichen.PAPIER.Mit(.88f * auf), Schnitt.Normal, Rand.Rechts);
            for (int i = 0; i < park.Length; i++)
            {
                var p = park[i];
                var m = stand.Park(p.id);
                float m0 = y + 132 + i * ZEILE;
                Zeichen.Flaeche(new Rect(x + 32, m0 - 46, breit - 64, 1), Zeichen.PAPIER.Mit(.22f * auf), false);
                Anzeige.Muenze(x + 60, m0, 26, m.stufe, auf);
                Zeichner.Text(x + 108, m0 - 15, p.name, 27, Zeichen.PAPIER.Mit(auf), Schnitt.Halbfett);
                Zeichner.Text(x + 108, m0 + 17, p.was, 21, Zeichen.PAPIER.Mit(.88f * auf), Schnitt.Normal, Rand.Links, false, breit - 108 - 200);
                Zeichner.Text(x + breit - 32, m0 - 15, m.best > 0 ? p.Wert(m.best) : "Noch offen", 27, (m.best > 0 ? Zeichen.GELB : Zeichen.PAPIER).Mit(auf), Schnitt.Halbfett, Rand.Rechts);
                Zeichner.Text(x + breit - 32, m0 + 17, m.stufe < 3 ? p.Ziel(m.stufe + 1) : "Gold geholt", 21, Zeichen.PAPIER.Mit(.88f * auf), Schnitt.Normal, Rand.Rechts);
            }
        }

        // ---------- Ergebnis ----------
        string Ueberschrift()
        {
            var e = rennen.ergebnis;
            if (!e.geschafft) return rennen.lauf.modus == Modus.KO ? "Ausgeschieden" : rennen.lauf.modus == Modus.Front ? "Eingeholt" : "Abgebrochen";
            return rennen.lauf.modus switch
            {
                Modus.Front => "Entkommen",
                Modus.KO => "Sieg",
                Modus.Geist => e.geist == null ? "Geist gesetzt" : e.geist < 0 ? "Geist geschlagen" : "Im Ziel",
                _ => e.platz == 1 ? "Sieg" : e.platz <= 3 ? $"Podest, Platz {e.platz}" : $"Platz {e.platz}",
            };
        }
        string Unterzeile()
        {
            var e = rennen.ergebnis;
            string wo = $"{rennen.lauf.name}, {Kampagne.Stufen[rennen.stufe].name}";
            if (!e.geschafft) return rennen.lauf.modus == Modus.KO ? $"In Runde {e.runde}. {wo}" : wo;
            if (rennen.lauf.modus == Modus.Geist && e.geist == null) return "Beim nächsten Versuch fährt diese Runde als Geist mit";
            return wo;
        }
        /// Sekunden, seit das Ergebnis zu sehen ist: Die Sterne kommen nacheinander
        float ergebnisSeit;
        void Ergebnis()
        {
            float B = Zeichner.B;
            Zeichen.Flaeche(new Rect(0, 0, B, Zeichner.H), Zeichen.ERDE.Mit(.88f * auf), false);
            Zeichen.Verlauf("links", new Rect(0, 0, 1200, Zeichner.H), .9f * auf);
            Zeichen.Schrift(X - 6, 124, Ueberschrift(), 104, (rennen.ergebnis.geschafft ? Zeichen.PAPIER : Zeichen.ROT).Mit(auf), Rand.Links, true, B - 2 * X - 380);
            Zeichner.Text(X, 204, Unterzeile(), 28, Zeichen.PAPIER.Mit(.92f * auf), Schnitt.Normal, Rand.Links, true);
            ergebnisSeit += takt;
            for (int i = 0; i < 3; i++)
            {
                var m = new Vector2(B - X - 50 - (2 - i) * 112, 128);
                Zeichen.Stern(new Rect(m.x - 50, m.y - 50, 100, 100), Zeichen.PAPIER.Mit(.20f * auf));
                float t = Mathf.Clamp01((ergebnisSeit - .25f - i * .28f) / .22f), g = 100 * (1.7f - .7f * Weich(t));
                if (i < wertung.sterne && t > 0) Zeichen.Stern(new Rect(m.x - g / 2, m.y - g / 2, g, g), Zeichen.GELB.Mit(t * auf));
            }

            // Punkte links
            float breit = rangliste != null ? Mathf.Min(760, (B - 2 * X) * .54f) : 860, y = 284;
            foreach (var z in wertung.zeilen)
            {
                Zeichner.Text(X, y, z.name, 27, Zeichen.PAPIER.Mit(auf));
                Zeichner.Text(X + breit - 150, y, z.wert, 27, Zeichen.PAPIER.Mit(.88f * auf), Schnitt.Normal, Rand.Rechts);
                Zeichner.Text(X + breit, y, Wertung.Tausender(z.punkte), 27, Zeichen.PAPIER.Mit(auf), Schnitt.Halbfett, Rand.Rechts);
                Zeichen.Flaeche(new Rect(X, y + 24, breit, 1), Zeichen.PAPIER.Mit(.22f * auf), false);
                y += 50;
            }
            y += 30;
            Zeichen.Schrift(X, y, "Punkte", 40, Zeichen.PAPIER.Mit(auf));
            Zeichen.Schrift(X + breit, y, Wertung.Tausender(wertung.punkte), 72, Zeichen.GELB.Mit(auf), Rand.Rechts);
            y += 74;
            if (rekord)
            {
                var r = new Rect(X - 10, y - 24, 244, 48);
                Zeichen.Schild(r, Zeichen.GELB.Mit(auf));
                Zeichen.Schrift(r.center.x, y, "Neuer Rekord", 27, Zeichen.TINTE.Mit(auf), Rand.Mitte);
            }
            if (neuOffen != null) Zeichner.Text(X + (rekord ? 262 : 0), y, "Neu offen: " + neuOffen.name, 27, Zeichen.PAPIER.Mit(auf), Schnitt.Halbfett);

            if (rangliste != null) Rangliste(X + breit + 80, 258, B - X);

            // Knöpfe unten
            bool weiter = naechstes != null && rennen.ergebnis.geschafft;
            float kx = X - 18, ky = Zeichner.H - 180;
            const float W = 350;
            if (weiter) { if (SchildKnopf(new Rect(kx, ky, W, 70), "Nächstes Event", true)) { Starten(naechstes); return; } kx += W + 10; }
            if (SchildKnopf(new Rect(kx, ky, W, 70), "Noch einmal", !weiter)) { Neustart(); return; }
            kx += W + 10;
            if (SchildKnopf(new Rect(kx, ky, W, 70), "Zum Menü", false)) { ZumMenue(); return; }
            Tastenzeile($"[Enter|A] wählen [{Eingabe.Name(Aktion.Neustart)}|Select] sofort neu starten [Esc|B] zum Menü");
        }
        void Rangliste(float x, float y, float rechts)
        {
            for (int i = 0; i < rangliste.Count; i++, y += 78)
            {
                var g = rangliste[i];
                bool ich = g.rivale == null;
                Zeichen.Schild(new Rect(x, y, rechts - x, 70), Zeichen.PAPIER.Mit((ich ? 1 : .12f) * auf));
                var c = (ich ? Zeichen.TINTE : Zeichen.PAPIER).Mit(auf);
                float m = y + 35;
                Zeichen.Schrift(x + 48, m, (i + 1).ToString(), 40, c, Rand.Mitte);
                Zeichner.Echt(new Rect(x + 84, m - 17, 10, 34), g.farbe.Mit(auf));
                Zeichner.Text(x + 112, m, g.name, 27, c, ich ? Schnitt.Fett : Schnitt.Halbfett, Rand.Links, false, rechts - x - 112 - 190);
                Zeichner.Text(rechts - 30, m, g.zeit, 24, c, Schnitt.Normal, Rand.Rechts, false, 170);
            }
        }
    }
}
