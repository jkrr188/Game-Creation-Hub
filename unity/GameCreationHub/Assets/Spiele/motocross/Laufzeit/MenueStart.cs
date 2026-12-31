using System.Collections.Generic;
using Kampf;
using UnityEngine;

namespace Mx
{
    /// Hauptmenü und Ladebild, dazu die Bausteine der neuen Gestaltung.
    /// Links eine schmale Spalte, rechts bleibt das Bild frei: Motorrad und Fahrer sind der Star. Gelb = das löst Enter aus, Papier = gewählt.
    /// Schräg ist nur, was kräftig ist (Zeichen.Schrift, Zeichen.Schild)
    public partial class Menue
    {
        /// Ton im Menü: true = gedrückt, false = ein anderes Feld ist gewählt
        public System.Action<bool> Klang = _ => { };
        const float SPALTE = 640;

        // ---------- Bausteine ----------
        readonly Dictionary<string, float> glanz = new();
        string zuletzt;
        /// Dauer dieses Bildes, 0 außerhalb von Repaint
        float takt;
        /// Wie hell ein Feld gerade ist, 0 … 1: Das Schild fährt in einer Achtelsekunde von links auf und wieder weg. name muss auf der Seite einmalig sein
        float Glanz(string name, bool an)
        {
            glanz.TryGetValue(name, out float g);
            if (Event.current.type != EventType.Repaint) return g;
            if (an && zuletzt != name) { if (zuletzt != null) Klang(false); zuletzt = name; }
            return glanz[name] = Mathf.MoveTowards(g, an ? 1 : 0, takt * (an ? 9 : 7));
        }
        /// Neue Seite: Nichts leuchtet nach
        void GlanzNeu() { glanz.Clear(); zuletzt = null; }
        static float Weich(float t) => 1 - (1 - t) * (1 - t);

        /// Zeile einer Auswahl: Unter Maus oder Tasten liegt das gelbe Schild, sonst nur Schrift. neben = klein am rechten Ende
        bool Punkt(float x, float y, string s, float breite, float groesse, string neben)
        {
            var r = new Rect(x - 24, y - 32, breite, 64);
            bool los = Bedienung.Knopf(r, out bool hell);
            float g = Weich(Glanz(s, hell));
            Zeichen.Schild(new Rect(r.x, r.y, r.width * g, r.height), Zeichen.GELB.Mit(auf));
            var c = (g > .4f ? Zeichen.TINTE : Zeichen.PAPIER).Mit(auf);
            Zeichen.Schrift(x + 6 * g, y, s, groesse, c, Rand.Links, g < .1f, breite - 48);
            if (neben != "") Zeichner.Text(r.xMax - 30, y, neben, 24, c.Mit(g > .4f ? 1 : .86f), Schnitt.Halbfett, Rand.Rechts, g < .1f);
            if (los) Klang(true);
            return los;
        }
        /// Schräger Knopf: gelb unter Maus oder Tasten. wichtig = hell auch ohne Auswahl, davon gibt es auf einer Seite höchstens einen.
        /// dazu = kleine zweite Zeile
        bool SchildKnopf(Rect r, string s, bool wichtig, float gross = 28, string dazu = null)
        {
            bool los = Bedienung.Knopf(r, out bool hell);
            float g = Weich(Glanz("Knopf " + s, hell));
            Zeichen.Schild(r, (wichtig ? Zeichen.PAPIER : Zeichen.PAPIER.Mit(.14f)).Mit(auf));
            Zeichen.Schild(new Rect(r.x, r.y, r.width * g, r.height), Zeichen.GELB.Mit(auf));
            var c = wichtig || g > .5f ? Zeichen.TINTE : Zeichen.PAPIER;
            Zeichen.Schrift(r.center.x, r.center.y - (dazu == null ? 0 : 12), s, gross, c.Mit(auf), Rand.Mitte, false, r.width - 24);
            if (dazu != null) Zeichner.Text(r.center.x, r.center.y + 18, dazu, 21, c.Mit(auf), Schnitt.Halbfett, Rand.Mitte, false, r.width - 44);
            if (los) Klang(true);
            return los;
        }
        /// Tasten ganz unten, jede mit einer Kappe: „[Enter|A] starten [Q|LB][E|RB] Reiter“, nach dem Strich der Knopf am Controller.
        /// Unten rechts steht der Hinweis auf den Stil (Basis/Stil), bis dorthin darf die Zeile nicht reichen
        void Tastenzeile(string s)
        {
            float x = X, y = Zeichner.H - 50;
            foreach (string teil in s.Split('['))
            {
                int zu = teil.IndexOf(']');
                if (zu < 0) continue;
                var tasten = teil.Substring(0, zu).Split('|');
                string kappe = tasten[tasten.Length > 1 && Eingabe.MitPad ? 1 : 0], was = teil.Substring(zu + 1).Trim();
                float b = Mathf.Max(32, Zeichner.Breite(kappe, 20, Schnitt.Halbfett) + 20);
                Zeichen.Flaeche(new Rect(x, y - 16, b, 32), Zeichen.PAPIER.Mit(.90f * auf), false);
                Zeichner.Text(x + b / 2, y, kappe, 20, Zeichen.TINTE.Mit(auf), Schnitt.Halbfett, Rand.Mitte);
                x += b + (was == "" ? 6 : 12);
                if (was == "") continue;
                Zeichner.Text(x, y, was, 22, Zeichen.PAPIER.Mit(.90f * auf), Schnitt.Normal, Rand.Links, true);
                x += Zeichner.Breite(was, 22) + 34;
            }
        }

        // ---------- Hauptmenü ----------
        void Startseite()
        {
            Zeichen.Verlauf("links", new Rect(0, 0, 1240, Zeichner.H), .97f * auf);
            // Die Tafel trägt die Nummer des Bikes, das daneben steht
            Zeichen.Tafel(new Rect(X - 8, 92, 112, 126), bike.motor == MotorArt.Elektro ? "E" : bike.hubraum.ToString(), Zeichen.GELB.Mit(auf), Zeichen.TINTE.Mit(auf));
            Zeichen.Schrift(X + 132, 156, "Motocross", 112, Zeichen.PAPIER.Mit(auf), Rand.Links, true);

            // Karriere mit den sechs Tafeln: ein großes Feld, alles darin öffnet sie
            const float Y = 316;
            var feld = new Rect(X - 24, Y - 46, SPALTE, 228);
            bool los = Bedienung.Knopf(feld, out bool hell);
            float g = Weich(Glanz("Karriere", hell));
            Zeichen.Schild(new Rect(feld.x, feld.y, feld.width * g, 92), Zeichen.GELB.Mit(auf));
            var schrift = (g > .4f ? Zeichen.TINTE : Zeichen.PAPIER).Mit(auf);
            Zeichen.Schrift(X + 6 * g, Y, "Karriere", 64, schrift, Rand.Links, g < .1f);
            int n = stand.Sterne;
            if (n > 0) Zeichner.Text(feld.xMax - 34, Y, $"{n} von {Spielstand.Hoechstens} Sternen", 24, schrift, Schnitt.Halbfett, Rand.Rechts, g < .1f);
            Lauf naechst = null;
            for (int i = 0; i < Kampagne.Alle.Length; i++)
            {
                var l = Kampagne.Alle[i];
                bool fertig = stand.Geschafft(l), offen = spielbar(l.strecke) && stand.Offen(l);
                if (offen && !fertig) naechst ??= l;
                Zeichen.Tafel(new Rect(X + i * 68, Y + 62, 54, 60), (i + 1).ToString(), (fertig ? Zeichen.GELB : offen ? Zeichen.PAPIER : Zeichen.PAPIER.Mit(.06f)).Mit(auf), (offen || fertig ? Zeichen.TINTE : Zeichen.PAPIER.Mit(.86f)).Mit(auf));
            }
            string zeile = n == 0 ? "Sechs Events auf drei Strecken" : naechst != null ? $"Als Nächstes: {naechst.name}" : "Alle Events geschafft";
            Zeichner.Text(X, Y + 154, zeile, 26, Zeichen.PAPIER.Mit(.92f * auf), Schnitt.Normal, Rand.Links, true);
            if (los) { Klang(true); Oeffne(Seite.Karriere); return; }

            float y = 578;
            bool da = spielbar(Strecken.Park.id), parken = Punkt(X, y, "Freeride-Park", SPALTE, 44, da ? "" : "fehlt im Programm");
            if (da) for (int i = 0; i < park.Length; i++) Anzeige.Muenze(X + Zeichner.Breite("Freeride-Park", 44, Schnitt.Fett) + 48 + i * 40, y, 14, stand.Park(park[i].id).stufe, auf);
            if (parken && da) { FreiFahren(Strecken.Park.id); return; }
            if (Punkt(X, y += 74, "Freies Fahren", SPALTE, 44, "")) { Oeffne(Seite.Frei); return; }
            if (Punkt(X, y += 74, "Werkstatt", SPALTE, 44, "")) { OeffneGarage(); return; }
            if (Punkt(X, y += 74, "Einstellungen", SPALTE, 44, "")) { OeffneEinstellungen(); return; }
            if (Punkt(X, y += 74, "Beenden", SPALTE, 44, "")) Beenden();
            // Unter dem Motorrad: womit man gerade fährt. Auf einem eigenen Schild, der Boden dahinter kann hell sein
            string tuning = "Tuning: " + AufbauName(bike), outfit = "Outfit: " + Outfits.Finde(stand.outfit).name;
            float rechts = Zeichner.B - 90, w = Mathf.Max(Zeichner.Breite(bike.name, 44, Schnitt.Fett), Mathf.Max(Zeichner.Breite(tuning, 24, Schnitt.Halbfett), Zeichner.Breite(outfit, 24, Schnitt.Halbfett))) + 76;
            var schild = new Rect(rechts + 28 - w, 822, w, 156);
            Zeichen.Schild(schild, Zeichen.ERDE.Mit(.88f * auf));
            Zeichen.Schild(new Rect(schild.x - 10, schild.y, 10, schild.height), Zeichen.GELB.Mit(auf));
            Zeichen.Schrift(rechts, 862, bike.name, 44, Zeichen.PAPIER.Mit(auf), Rand.Rechts);
            Zeichner.Text(rechts - 6, 908, tuning, 24, Zeichen.PAPIER.Mit(auf), Schnitt.Halbfett, Rand.Rechts);
            Zeichner.Text(rechts - 11, 942, outfit, 24, Zeichen.PAPIER.Mit(auf), Schnitt.Halbfett, Rand.Rechts);
            Tastenzeile("[Enter|A] öffnen [G|Y] Werkstatt");
        }

        // ---------- Laden ----------
        /// Während die Szene lädt, steht das Spiel: ein Bild, das man gern ansieht
        public static void Ladebild(string id, string name)
        {
            float B = Zeichner.B, H = Zeichner.H;
            Zeichen.Flaeche(new Rect(0, 0, B, H), Zeichen.ERDE);
            if (Zeichen.Foto(id, new Rect(0, 0, B, H))) Zeichen.Verlauf("unten", new Rect(0, H - 620, B, 620), .97f);
            Zeichen.Schrift(X - 6, H - 226, name, 120, Zeichen.PAPIER, Rand.Links, true);
            Zeichner.Text(X, H - 136, "Strecke wird geladen", 30, Zeichen.PAPIER, Schnitt.Halbfett, Rand.Links, true);
            string tipp = id == Strecken.Park.id ? "Wer durch ein Event-Tor fährt, kämpft sofort um eine Medaille." : "Duck dich vor der Kante und lass oben los: Das gibt mehr Absprung.";
            Zeichner.Text(X, H - 90, tipp, 26, Zeichen.PAPIER.Mit(.92f), Schnitt.Normal, Rand.Links, true);
        }
    }
}
