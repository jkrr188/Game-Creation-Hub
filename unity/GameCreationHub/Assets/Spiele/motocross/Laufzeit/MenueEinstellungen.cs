using System;
using System.Collections.Generic;
using Kampf;
using UnityEngine;
using UnityEngine.InputSystem;
using Schalter = Stil.Schalter;

namespace Mx
{
    /// Seite „Einstellungen“, aus dem Hauptmenü und aus der Pause. Alles wirkt sofort und bleibt gespeichert.
    /// Eine Zeile ist ein Posten: Schieber oder Auswahl. Die Werte selbst stehen in Einstellungen.cs, in Guete.cs oder in den Reglern (MotocrossRegler.cs)
    public partial class Menue
    {
        public class Posten
        {
            /// hilfe = ein Satz unter der Liste, sobald die Zeile gewählt ist
            public string name, hilfe = "";
            /// Schieber von min bis max in Schritten. Mit wahl eine Auswahl, der Wert ist dann der Platz darin
            public float min, max = 1, schritt = .05f, std;
            public string[] wahl;
            public Func<float> hol;
            public Action<float> setz;
            public Func<float, string> text = Prozent;
        }
        static string Prozent(float v) => Mathf.RoundToInt(v * 100) + " %";
        static readonly string[] AUSAN = { "Aus", "An" };

        public static readonly string[] BLAETTER = { "Grafik", "Ton", "Steuerung", "Tasten", "Kamera", "Fahrhilfe", "Physik" };
        const int TASTEN = 3;
        public const int PHYSIK = 6;
        /// Setzt Motocross: die Regler der Fahrphysik nach Schlüssel · Sicht beim Fahren
        public Func<string, Posten> Regler = _ => null;
        public Posten sicht;
        /// Reiter der Physik, in dieser Reihenfolge
        public string[] physik = Array.Empty<string>();

        List<Posten>[] posten;
        Seite einstellungenVon = Seite.Start;
        int blatt;
        /// Gewählte Zeile und Reiter mit Tastenfokus, −1 = keiner · links oder rechts gedrückt, wartet auf das nächste Zeichnen
        int zeileHell = -1, reiterHell = -1, drehen;
        /// Diese Aktion wartet auf ihre neue Taste, −1 = keine
        int wartet = -1;
        string meldung = "";
        /// Der nächste Tastendruck gehört der Belegung, nicht dem Menü
        public bool NimmtTaste => seite == Seite.Einstellungen && wartet >= 0;

        public void OeffneEinstellungen(int r = -1)
        {
            if (seite != Seite.Einstellungen) einstellungenVon = seite;
            if (r >= 0) blatt = r;
            wartet = -1;
            meldung = "";
            posten = null; // die Stile der Szene können andere sein
            Oeffne(Seite.Einstellungen);
        }

        // ---------- Was es einzustellen gibt ----------
        static Posten Schieber(string name, string hilfe, Einstellungen.Wert w, float min, float max, float schritt, Func<float, string> text = null) =>
            new() { name = name, hilfe = hilfe, min = min, max = max, schritt = schritt, std = w.std, hol = () => w.Zahl, setz = w.Setze, text = text ?? Prozent };
        static Posten Auswahl(string name, string hilfe, Einstellungen.Wert w, params string[] wahl) =>
            new() { name = name, hilfe = hilfe, wahl = wahl, max = wahl.Length - 1, std = w.std, hol = () => w.Zahl, setz = w.Setze };

        /// Im Menü darf ein Regler anders heißen als im Hub: Dort hängt der gespeicherte Wert am Namen
        static Posten Umbenannt(Posten p, string name) { if (p != null) p.name = name; return p; }

        void Baue()
        {
            posten = new List<Posten>[BLAETTER.Length];
            for (int i = 0; i < posten.Length; i++) posten[i] = new();
            void Neu(int r, Posten p) { if (p != null) posten[r].Add(p); }

            if (Schalter.Da is { } da && da.stile.Length > 1)
            {
                var stile = da.stile;
                Neu(0, new()
                {
                    name = "Stil", hilfe = "Das ganze Spiel in einem anderen Look. T wechselt ihn jederzeit.", wahl = Array.ConvertAll(stile, s => s.name), max = stile.Length - 1,
                    hol = () => Mathf.Max(0, Array.FindIndex(stile, s => s.id == Schalter.Aktuell)), setz = v => Schalter.Setze(stile[Mathf.RoundToInt(v)].id),
                });
            }
            Neu(0, new() { name = "Bildgüte", hilfe = "Schön rechnet am meisten, Schnell am wenigsten. Wird es eng, nimmt das Spiel beim Fahren von selbst etwas zurück.", wahl = Guete.NAMEN, max = 2, std = 1, hol = () => (int)Guete.Gewaehlt, setz = v => Guete.Waehle((Guete.Wahl)Mathf.RoundToInt(v)) });
            Neu(0, Auswahl("Auflösung", "So fein rechnet das Spiel, danach wird auf den Monitor hochgesetzt. Automatisch richtet sich nach der Bildgüte.", Einstellungen.Schaerfe, Array.ConvertAll(Einstellungen.SCHAERFEN, s => s == 0 ? "Automatisch" : $"{Screen.width * s / 100} × {Screen.height * s / 100}  ({s} %)")));
            Neu(0, new() { name = "Anzeige", hilfe = "F11 wechselt jederzeit.", wahl = new[] { "Fenster", "Vollbild" }, max = 1, std = 1, hol = () => Guete.Voll ? 1 : 0, setz = v => Guete.Voll = v > .5f });
            Neu(0, Auswahl("Bildrate begrenzen", "Weniger Bilder halten den Laptop kühl und leise. Im Menü sind es nie mehr als 72.", Einstellungen.Rate, Array.ConvertAll(Einstellungen.RATEN, r => r == 0 ? "Wie der Monitor" : r < 0 ? "Aus" : r.ToString())));
            Neu(0, Auswahl("VSync", "Wartet auf den Monitor: keine zerrissenen Bilder, dafür reagiert die Lenkung etwas später.", Einstellungen.VSync, AUSAN));
            Neu(0, Auswahl("Schatten", "Wie weit weg es noch Schatten gibt.", Einstellungen.Schatten, "Nah", "Mittel", "Weit"));
            Neu(0, Schieber("Gras-Dichte", "Weniger Halme sind schneller.", Einstellungen.Gras, .2f, 1, .1f));
            Neu(0, Schieber("Sichtweite", "Wie weit Gras, Büsche und feine Bäume reichen.", Einstellungen.Weite, .4f, 1, .1f));
            Neu(0, Schieber("Bewegungsunschärfe", "Der Boden verwischt bei Tempo, dein Motorrad bleibt scharf.", Einstellungen.Unschaerfe, 0, 1.5f, .1f));
            Neu(0, Schieber("Helligkeit", "In Blendenstufen, 0 ist wie gedacht.", Einstellungen.Helligkeit, -1.5f, 1.5f, .1f, v => (v > .01f ? "+" : v < -.01f ? "–" : "") + Mathf.Abs(v).ToString("0.0").Replace('.', ',')));
            Neu(0, Auswahl("Bildrate anzeigen", "Bilder je Sekunde, oben in der Mitte.", Einstellungen.Zaehler, AUSAN));

            Neu(1, Schieber("Gesamt", "Alles zusammen.", Einstellungen.Gesamt, 0, 1, .05f));
            Neu(1, Schieber("Motor", "Dein Motorrad, Reifen, Fahrtwind und die Motoren der Gegner.", Einstellungen.Motor, 0, 1.5f, .05f));
            Neu(1, Schieber("Umgebung und Publikum", "Wald, Vögel, Tribüne und Jubel.", Einstellungen.Umgebung, 0, 1.5f, .05f));
            Neu(1, Schieber("Menü und Effekte", "Klicks im Menü, Ampel, Zieleinlauf und Sturmfront.", Einstellungen.Effekte, 0, 1.5f, .05f));

            Neu(2, Schieber("Lenkempfindlichkeit", "Über 100 % schlägt der Stick früher voll ein. Unter 100 % lenkt auch die Tastatur sanfter.", Einstellungen.Lenken, .5f, 1.5f, .05f));
            Neu(2, Schieber("Totzone der Sticks", "So weit darf der Stick wandern, bevor etwas passiert. Mehr hilft, wenn das Motorrad von selbst zieht.", Einstellungen.Totzone, .02f, .3f, .01f));
            Neu(2, Schieber("Feinheit der Sticks", "Mehr heißt: Kleine Bewegungen wirken feiner, der volle Ausschlag bleibt gleich. Bei 0 % ist alles gerade.", Einstellungen.Kurve, 0, .9f, .05f));
            Neu(2, Schieber("Vibration", "Motor, Boden und Landungen im Controller.", Einstellungen.Vibration, 0, 1, .1f));
            Neu(2, Auswahl("Gewicht-Stick umdrehen", "Aus: Stick zu dir heißt zurücklehnen. An: genau andersherum.", Einstellungen.GewichtUm, AUSAN));

            Neu(4, sicht);
            Neu(4, Schieber("Kamera-Abstand", "Gilt für die Kamera hinter dem Motorrad.", Einstellungen.Abstand, .7f, 1.6f, .05f));
            Neu(4, Schieber("Sichtfeld von hinten", "Mehr zeigt mehr Strecke und wirkt schneller, das Motorrad wird kleiner.", Einstellungen.Sichtfeld, -8, 14, 1, v => Mathf.RoundToInt(56 + v) + "°"));
            Neu(4, Umbenannt(Regler("kamera.sicht"), "Sichtfeld aus dem Helm"));
            Neu(4, Schieber("Wackeln", "Schläge nach Landung und Sturz, aus dem Helm auch das Rütteln. Bei 0 % bleibt die Kamera ruhig.", Einstellungen.Wackeln, 0, 1.5f, .1f));
            Neu(4, Umbenannt(Regler("kamera.effekte"), "Tempo-Effekte"));
            Neu(4, Auswahl("Horizont ruhig halten", "Das Bild kippt in Kurven nicht mit. Gut, wenn dir beim Zusehen schlecht wird.", Einstellungen.Horizont, AUSAN));
            Neu(4, Auswahl("Brillenrahmen", "Dunkler Rand der Brille, nur aus dem Helm gesehen. Ohne ihn ist das Bild ganz frei.", Einstellungen.Brille, AUSAN));
            Neu(4, Auswahl("Zeitlupe bei großen Tricks", "Nur im freien Fahren: Bei einem riesigen Whip oder einem sehr weiten, perfekten Sprung dehnt sich die Zeit für einen Wimpernschlag.", Einstellungen.Zeitlupe, AUSAN));

            Neu(5, Regler("luft.landehilfe"));
            Neu(5, Regler("fahrwerk.sturz"));
            Neu(5, new()
            {
                name = "Anzeige beim Fahren", hilfe = "Wenig zeigt nur Platz, Zeit, Tempo und Flow. Bei Aus siehst du nur die Strecke.", wahl = new[] { "Voll", "Wenig", "Aus" }, max = 2,
                hol = () => Einstellungen.Hud.Stufe switch { 0 => 2, 2 => 1, _ => 0 }, setz = v => Einstellungen.Hud.Setze(Mathf.RoundToInt(v) switch { 2 => 0, 1 => 2, _ => 1 }),
            });
            Neu(5, Auswahl("Hilfstexte", "Tasten am Start, Tipps zum Abdrücken und wenn das Motorrad schlingert.", Einstellungen.Texte, AUSAN));

            foreach (string k in physik) Neu(PHYSIK, Regler(k));
        }

        // ---------- Tasten ----------
        void EinstellungenTasten(int dx, int dy, bool ja, bool zurueck)
        {
            int schritt = Eingabe.Blaettern, halten = Eingabe.Halten();
            if (zurueck) { Oeffne(einstellungenVon); return; }
            if (schritt != 0) { WechsleReiter((blatt + schritt + BLAETTER.Length) % BLAETTER.Length); return; }
            // Gezeichnet wird: Reiter, Zeilen, zwei Knöpfe. Hoch und runter geht genau in dieser Reihe
            int f = Bedienung.Fokus, eins = BLAETTER.Length, ende = eins + (blatt == TASTEN ? STEUERUNG.Length : posten?[blatt].Count ?? 0);
            if (f < 0 && (dx != 0 || dy != 0)) Bedienung.Fokus = eins + Mathf.Max(0, zeileHell); // eben noch die Maus: erst zeigen, wo man steht
            else if (dy > 0) Bedienung.Fokus = f < eins ? eins : Mathf.Max(f, Mathf.Min(f + 1, ende));
            else if (dy < 0) Bedienung.Fokus = f <= eins ? blatt : f >= ende ? ende - 1 : f - 1;
            else if (dx != 0 && f < eins) WechsleReiter(Mathf.Clamp(blatt + dx, 0, eins - 1)); // auf den Reitern blättern links und rechts
            else if (zeileHell >= 0 && blatt != TASTEN && !Bedienung.MitMaus) drehen = dx != 0 ? dx : posten?[blatt][zeileHell].wahl == null ? halten : 0;
            else if (dx != 0) Bedienung.Bewege(dx, 0);
            if (ja) Bedienung.Druecke();
        }
        void WechsleReiter(int r)
        {
            if (blatt == r) return;
            blatt = r;
            wartet = -1; // sonst belegt der nächste Tastendruck still die Aktion um, auf die eben noch gewartet wurde
            meldung = "";
            zeileHell = -1;
            drehen = 0;
            if (Bedienung.Fokus >= 0) Bedienung.Fokus = Bedienung.Fokus < BLAETTER.Length ? r : BLAETTER.Length;
            Klang(true);
        }
        /// Solange NimmtTaste gilt: jedes Bild statt der Menütasten
        public void WarteAufTaste()
        {
            if (Eingabe.Zurueck) { wartet = -1; meldung = "Nichts geändert."; return; } // auch B am Controller, sonst käme man ohne Tastatur nicht mehr heraus
            var t = Eingabe.Neue();
            if (t == Key.None) return;
            var a = (Aktion)wartet;
            wartet = -1;
            string name = Eingabe.Name(t);
            if (!Eingabe.Belege(a, t, out var war)) meldung = $"{name} ist fest vergeben. Nimm eine andere Taste.";
            else if (war is { } w) meldung = $"{name} lag schon auf „{Was(w)}“. Dort liegt jetzt {Eingabe.Name(w)}.";
            else meldung = $"{Was(a)} liegt jetzt auf {name}.";
            Klang(true);
        }

        // ---------- Zeichnen ----------
        const float KX = X + 480, KB = 420, OBEN = 228;
        void EinstellungenSeite()
        {
            if (posten == null) Baue();
            // Rechts bleibt das Bild frei: Was man an der Grafik verstellt, sieht man dort sofort
            Grund(X + 924);
            Zeichen.Schrift(X - 4, 86, "Einstellungen", 72, Zeichen.PAPIER.Mit(auf), Rand.Links, true);

            float x = X - 24;
            reiterHell = -1;
            for (int i = 0; i < BLAETTER.Length; i++)
            {
                if (Reiterschild(ref x, BLAETTER[i], i == blatt, out bool hell)) WechsleReiter(i);
                if (hell && !Bedienung.MitMaus) reiterHell = i;
            }

            int neu = -1;
            string hilfe = "";
            if (blatt == TASTEN) Belegung(ref neu);
            else for (int i = 0; i < posten[blatt].Count; i++)
            {
                var p = posten[blatt][i];
                if (Zeile(p, OBEN + 24 + i * 52)) { neu = i; hilfe = p.hilfe; }
            }
            if (Event.current.type == EventType.Repaint) { zeileHell = neu; drehen = 0; }

            float y = 866;
            if (blatt == TASTEN) hilfe = wartet >= 0 ? $"Drück die neue Taste für „{Was((Aktion)wartet)}“. Esc bricht ab." : meldung != "" ? meldung : "Zeile anklicken, dann die neue Taste drücken. Die Pfeiltasten fahren immer mit.";
            else if (blatt == PHYSIK && hilfe == "") hilfe = "Für Bastler: Das ändert auch die Gegner. Beim Fahren öffnet F2 diese Regler.";
            Zeichner.Absatz(X, y, 880, hilfe, 23, (blatt == TASTEN && (wartet >= 0 || meldung != "") ? Zeichen.GELB : Zeichen.PAPIER.Mit(.90f)).Mit(auf));

            y = 938;
            if (SchildKnopf(new Rect(X - 18, y, 420, 56), STANDARD, false)) Standard();
            if (SchildKnopf(new Rect(X + 416, y, 220, 56), "Zurück", false)) { Oeffne(einstellungenVon); return; }
            Tastenzeile(wartet >= 0 ? "[Esc] abbrechen" : blatt == TASTEN ? "[Enter|A] neue Taste [Q|LB][E|RB] Reiter [Esc|B] zurück" : "[Links][Rechts] ändern [Q|LB][E|RB] Reiter [Esc|B] zurück");
        }
        /// Dunkle Tafel links, breit wie ihr Inhalt. Dahinter läuft das Dunkel weich aus, sonst steht das Motorrad neben einem Kasten
        void Grund(float breit)
        {
            Zeichen.Flaeche(new Rect(0, 0, breit, Zeichner.H), Zeichen.ERDE.Mit(.965f * auf), false);
            Zeichen.Verlauf("links", new Rect(breit, 0, 320, Zeichner.H), .965f * auf);
        }
        const string STANDARD = "Standard wiederherstellen";
        /// Reiter oben auf einer Seite: Papier = hier ist man, gelb = unter Maus oder Tasten. x rückt weiter. true = angeklickt
        bool Reiterschild(ref float x, string s, bool an, out bool hell)
        {
            float b = Zeichner.Breite(s, 25, Schnitt.Fett) + 42;
            var r = new Rect(x, 142, b, 50);
            bool los = Bedienung.Knopf(r, out hell);
            float g = Weich(Glanz("Reiter " + s, hell));
            Zeichen.Schild(r, (an ? Zeichen.PAPIER : Zeichen.PAPIER.Mit(.10f)).Mit(auf));
            Zeichen.Schild(new Rect(r.x, r.y, r.width * g, r.height), Zeichen.GELB.Mit(auf));
            Zeichen.Schrift(r.center.x, r.center.y, s, 25, (an || g > .5f ? Zeichen.TINTE : Zeichen.PAPIER).Mit(auf), Rand.Mitte);
            x += b + 6;
            return los && !an;
        }

        /// true = diese Zeile ist gerade gewählt
        bool Zeile(Posten p, float y)
        {
            var feld = new Rect(KX, y - 21, KB, 42); // für alle gleich groß: So springen hoch und runter immer genau eine Zeile
            float v = p.hol();
            bool los = false, hell;
            if (p.wahl != null) los = Bedienung.Knopf(feld, out hell);
            else
            {
                var bahn = new Rect(feld.x + 12, feld.y + 16, feld.width - 24, feld.height - 32);
                float t = Mathf.InverseLerp(p.min, p.max, v), n = Bedienung.Schieber(bahn, t, out hell);
                if (Mathf.Abs(n - t) > 1e-5f) Stelle(p, Mathf.Lerp(p.min, p.max, n));
            }
            var ganz = new Rect(X - 24, y - 25, 924, 50);
            if (Bedienung.MitMaus) hell = ganz.Contains(Bedienung.Maus);
            float g = Glanz(p.name, hell);
            Zeichen.Flaeche(ganz, Zeichen.PAPIER.Mit(.11f * g * auf), false);
            Zeichen.Flaeche(new Rect(ganz.x, ganz.y, 6, ganz.height), Zeichen.GELB.Mit(g * auf), false);
            Zeichner.Text(X, y, p.name, 26, Zeichen.PAPIER.Mit(auf), Schnitt.Halbfett);

            if (hell && drehen != 0 && !Bedienung.MitMaus && Event.current.type == EventType.Repaint) Stelle(p, p.wahl != null ? Rund(v + drehen, p.wahl.Length) : v + drehen * p.schritt);
            // Klick: linkes Drittel zurück, sonst weiter
            if (los) { Klang(true); Stelle(p, Rund(v + (Bedienung.MitMaus && Bedienung.Maus.x < feld.x + KB / 3 ? -1 : 1), p.wahl.Length)); }

            v = p.hol();
            var ton = Gleich(p, v) ? Zeichen.PAPIER : Zeichen.GELB; // gelb = nicht mehr wie ab Werk
            if (p.wahl != null)
            {
                Zeichen.Schild(feld, Zeichen.PAPIER.Mit((.12f + .10f * g) * auf));
                Zeichner.Text(feld.center.x, y, p.wahl[Mathf.Clamp(Mathf.RoundToInt(v), 0, p.wahl.Length - 1)], 24, ton.Mit(auf), Schnitt.Halbfett, Rand.Mitte, false, KB - 90);
                var pfeil = Zeichen.PAPIER.Mit((.55f + .45f * g) * auf);
                Zeichner.Form("dreieck", new Rect(feld.x + 20, y - 8, 16, 16), pfeil, -90);
                Zeichner.Form("dreieck", new Rect(feld.xMax - 36, y - 8, 16, 16), pfeil, 90);
                return hell;
            }
            Zeichner.Text(KX - 22, y, p.text(v), 24, ton.Mit(auf), Schnitt.Halbfett, Rand.Rechts);
            var strich = new Rect(feld.x + 12, y - 3, feld.width - 24, 6);
            float ist = Mathf.InverseLerp(p.min, p.max, v), mx = strich.x + strich.width * ist, werk = strich.x + strich.width * Mathf.InverseLerp(p.min, p.max, p.std);
            Zeichen.Flaeche(strich, Zeichen.PAPIER.Mit(.24f * auf), false);
            Zeichen.Flaeche(new Rect(werk - 1, y - 9, 2, 18), Zeichen.PAPIER.Mit(.55f * auf), false); // hier steht er ab Werk
            Zeichen.Flaeche(new Rect(strich.x, strich.y, strich.width * ist, 6), Zeichen.GELB.Mit(auf), false);
            Zeichen.Form("tafel", new Rect(mx - 12, y - 14, 24, 28), (hell ? Zeichen.GELB : Zeichen.PAPIER).Mit(auf));
            return hell;
        }
        static float Rund(float v, int n) => (Mathf.RoundToInt(v) + n) % n;
        static bool Gleich(Posten p, float v) => Mathf.Abs(v - p.std) < p.schritt * .1f;
        static void Stelle(Posten p, float v)
        {
            if (p.wahl == null) v = Mathf.Clamp(Mathf.Abs(v - p.std) < p.schritt * .45f ? p.std : Mathf.Round(v / p.schritt) * p.schritt, p.min, p.max);
            if (Mathf.Abs(v - p.hol()) > 1e-5f) p.setz(v);
        }
        void Standard()
        {
            wartet = -1;
            if (blatt == TASTEN) { Eingabe.TastenStandard(); meldung = "Alle Tasten wie ab Werk."; return; }
            foreach (var p in posten[blatt]) if (!Gleich(p, p.hol())) p.setz(p.std);
        }

        // ---------- Tastenbelegung ----------
        /// Was am Controller dasselbe tut, in der Reihenfolge von Aktion
        static readonly (string was, string pad)[] STEUERUNG =
        {
            ("Gas", "RT"), ("Bremse", "LT vorn, RB hinten"), ("Links lenken, Whip", "Linker Stick"), ("Rechts lenken, Whip", "Linker Stick"), ("Zurücklehnen", "Rechter Stick zurück"),
            ("Ducken, nach vorn", "Rechter Stick vor"), ("Handbremse", ""), ("Hinterbremse", "RB"), ("Trick in der Luft", "A"), ("Scrub an der Kante", "X"),
            ("Gewicht fein zurück", "Rechter Stick zurück"), ("Gewicht fein vor", "Rechter Stick vor"), ("Zurücksetzen", "B"), ("Neustart", "Select"), ("Ego-Sicht", "Y"),
        };
        static string Was(Aktion a) => STEUERUNG[(int)a].was;
        void Belegung(ref int gewaehlt)
        {
            const float ZEILE = 39;
            Zeichner.Text(X + 360, OBEN, "Tastatur", 22, Zeichen.PAPIER.Mit(.80f * auf));
            Zeichner.Text(X + 640, OBEN, "Controller", 22, Zeichen.PAPIER.Mit(.80f * auf));
            for (int i = 0; i < STEUERUNG.Length; i++)
            {
                float y = OBEN + 36 + i * ZEILE;
                var feld = new Rect(X - 24, y - ZEILE / 2, 924, ZEILE);
                bool los = Bedienung.Knopf(feld, out bool hell), dran = wartet == i;
                if (hell) gewaehlt = i;
                float g = Glanz(STEUERUNG[i].was, hell);
                Zeichen.Flaeche(feld, Zeichen.PAPIER.Mit(.11f * g * auf), false);
                Zeichen.Flaeche(new Rect(feld.x, feld.y, 6, feld.height), Zeichen.GELB.Mit(g * auf), false);
                Zeichner.Text(X, y, STEUERUNG[i].was, 24, Zeichen.PAPIER.Mit(auf), Schnitt.Halbfett);
                var kappe = new Rect(X + 360, y - 16, 240, 32);
                Zeichen.Schild(kappe, (dran ? Zeichen.GELB : Zeichen.PAPIER.Mit(.14f + .10f * g)).Mit(auf));
                string taste = dran ? "Taste drücken" : Eingabe.Name((Aktion)i);
                Zeichner.Text(kappe.center.x, y, taste, 22, (dran ? Zeichen.TINTE : Eingabe.Geaendert((Aktion)i) ? Zeichen.GELB : Zeichen.PAPIER).Mit(auf), Schnitt.Halbfett, Rand.Mitte, false, 220);
                Zeichner.Text(X + 640, y, STEUERUNG[i].pad, 22, Zeichen.PAPIER.Mit(.86f * auf));
                if (!los) continue;
                Klang(true);
                meldung = "";
                wartet = i;
            }
        }
    }
}
