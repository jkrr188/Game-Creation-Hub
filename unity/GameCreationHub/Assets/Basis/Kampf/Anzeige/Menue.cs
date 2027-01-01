using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Kampf.Zeichner;

namespace Kampf
{
    /// Menüs: Missionswahl mit Besprechung, Pause, Waffenschrank, Einstellungen, Ergebnis.
    /// Links ein dunkles Feld mit der Auswahl, rechts die Straße mit dem, was gerade zählt.
    public class Menue
    {
        public enum Seite { Missionen, Pause, Schrank, Einstellungen, Ergebnis }

        public Fortschritt stand;
        public Ausruestung ausruestung;
        public Seite seite;
        public int mission;
        /// Für die Pause: Ziele des laufenden Einsatzes
        public List<HudDaten.Zielzeile> ziele = new();
        public bool hatZwischenstand;
        public Ergebnis ergebnis;
        /// Sekunden seit dem Öffnen der Seite (Einblenden, Punkte zählen hoch)
        public float seit;

        /// weiterAb = ab dem letzten Zwischenstand
        public Action<int, bool> Starten;
        public Action Weiter, ZurWahl, Beenden, Neugrafik;
        public Action<string, string, bool> AufsatzGeaendert;
        public Action WaffenGeaendert;

        /// Zeigt ein Spiel vor dem Ergebnis noch etwas? Zeichnet selbst und gibt true zurück, solange es dauert
        public static Func<bool> Vorspann;
        bool imVorspann;

        Seite zurueck;
        string waffe;
        const float LINKS = 640, X = 64;
        Kampagne K => stand.kampagne;

        public void Oeffne(Seite s)
        {
            if (s is Seite.Schrank or Seite.Einstellungen) zurueck = seite;
            seite = s;
            seit = 0;
            if (s == Seite.Schrank) waffe = ausruestung.dabei.FirstOrDefault(w => !Ausruestung.Wurf(w)) ?? ausruestung.schrank[0];
            Bedienung.Leere();
        }
        /// Esc: eine Ebene zurück
        public void Zurueck()
        {
            if (seite is Seite.Schrank or Seite.Einstellungen) { Einstellungen.Sichere(); Oeffne2(zurueck); }
            else if (seite == Seite.Pause) Weiter?.Invoke();
        }
        void Oeffne2(Seite s) { seite = s; seit = 1; Bedienung.Leere(); }

        public void Zeichne()
        {
            Bedienung.Beginne();
            switch (seite)
            {
                case Seite.Missionen: Missionen(); break;
                case Seite.Pause: Pause(); break;
                case Seite.Schrank: Schrank(); break;
                case Seite.Einstellungen: Einstellen(); break;
                case Seite.Ergebnis:
                    if (Vorspann != null && Vorspann()) { imVorspann = true; break; }
                    if (imVorspann) { imVorspann = false; seit = 0; } // Sterne und Punkte fangen erst jetzt an
                    Abschluss();
                    break;
            }
            Bedienung.Beende();
        }

        // ---------- Bausteine ----------
        static void Feld(float breit)
        {
            Flaeche(new Rect(0, 0, breit, H), Nacht.Mit(.95f));
            Form("links", new Rect(breit, 0, 260, H), Color.black.Mit(.45f));
        }
        /// Zeile im linken Feld, über die ganze Breite
        static bool Zeile(float y, float breit, string text, bool wichtig = false)
        {
            var r = new Rect(0, y, breit, 58);
            bool los = Bedienung.Knopf(r, out bool hell);
            if (hell) { Flaeche(r, Papier.Mit(.09f)); Flaeche(new Rect(0, y, 5, 58), Signal); }
            Text(X, y + 29, text, 26, wichtig || hell ? Papier : Papier.Mit(.8f), Schnitt.Halbfett, platz: breit - X - 24);
            return los;
        }
        static bool Hauptknopf(Rect r, string text)
        {
            bool los = Bedienung.Knopf(r, out bool hell);
            Flaeche(r, hell ? Color.Lerp(Signal, Color.white, .3f) : Signal);
            Text(r.center.x, r.center.y, text, 26, Nacht, Schnitt.Fett, Rand.Mitte, false, r.width - 24);
            return los;
        }
        static bool Nebenknopf(Rect r, string text, bool an = false)
        {
            bool los = Bedienung.Knopf(r, out bool hell);
            Flaeche(r, an ? Papier.Mit(.95f) : Nacht.Mit(.78f));
            Rahmen(r, Papier.Mit(an ? 1 : hell ? .9f : .35f), 1.5f);
            Text(r.center.x, r.center.y, text, 22, an ? Nacht : Papier, Schnitt.Halbfett, Rand.Mitte, false, r.width - 16);
            return los;
        }
        static void Sterne(float x, float y, int n, float g, float a = 1)
        {
            for (int i = 0; i < 3; i++) Form("stern", new Rect(x + i * g * 1.18f, y - g / 2, g, g), i < n ? Signal.Mit(a) : Papier.Mit(.2f * a));
        }
        static string Uhrzeit(float s) => Ergebnis.Uhr(s);

        // ---------- Missionswahl ----------
        void Missionen()
        {
            Feld(LINKS);
            Text(X - 3, 104, K.titel, 68, Papier, Schnitt.Fett);
            Text(X, 160, $"{stand.Sterne} von {K.missionen.Length * 3} Sternen", 21, Papier.Mit(.7f));
            float y = 214;
            for (int i = 0; i < K.missionen.Length; i++, y += 88) Missionszeile(i, y);
            y = H - 236;
            if (Zeile(y, LINKS, "Waffenschrank")) { Oeffne(Seite.Schrank); return; }
            if (Zeile(y + 58, LINKS, "Einstellungen")) { Oeffne(Seite.Einstellungen); return; }
            if (Zeile(y + 116, LINKS, "Beenden")) Beenden?.Invoke();
            Besprechung(K.missionen[mission]);
        }
        void Missionszeile(int i, float y)
        {
            var m = K.missionen[i];
            bool offen = stand.Offen(i), da = K.klassen.ContainsKey(m.id), wahl = i == mission;
            var r = new Rect(0, y, LINKS, 84);
            if (Bedienung.Knopf(r, out bool hell) && offen && da) mission = i;
            if (wahl) { Flaeche(r, Papier.Mit(.12f)); Flaeche(new Rect(0, y, 5, 84), Signal); }
            else if (hell && offen && da) Flaeche(r, Papier.Mit(.06f));
            float a = offen && da ? 1 : .42f;
            Text(X, y + 30, (i + 1).ToString(), 27, Papier.Mit(.6f * a), Schnitt.Halbfett);
            Text(X + 44, y + 30, m.name, 27, Papier.Mit(a), Schnitt.Halbfett);
            string unter = !da ? "Noch nicht umgestellt" : offen ? m.ort : $"Öffnet nach Mission {i}";
            Text(X + 44, y + 60, unter, 18, Papier.Mit(offen && da ? .65f : .5f));
            if (offen && da) Sterne(LINKS - 118, y + 30, stand.Von(m.id)?.sterne ?? 0, 22);
            else Form("schloss", new Rect(LINKS - 66, y + 19, 22, 22), Papier.Mit(.4f));
        }
        void Besprechung(MissionsWerte m)
        {
            Form("unten", new Rect(LINKS, H * .30f, B - LINKS, H * .70f), Color.black.Mit(.86f));
            float x = LINKS + 84, breit = Mathf.Min(820, B - x - 64), y = H - 96;
            // von unten nach oben: Knöpfe, Schwierigkeit, Ziele, Text, Name
            bool weiter = stand.stand.merkpunkt?.Passt(m) ?? false;
            if (Hauptknopf(new Rect(x, y - 34, 300, 66), "Einsatz starten")) { Starten?.Invoke(mission, false); return; }
            if (weiter && Nebenknopf(new Rect(x + 320, y - 34, 260, 66), "Ab Zwischenstand")) { Starten?.Invoke(mission, true); return; }
            y -= 98;
            var stufen = KampfDaten.GegnerW.stufen;
            for (int i = 0; i < stufen.Length; i++)
                if (Nebenknopf(new Rect(x + i * 158, y - 24, 148, 48), stufen[i].name, i == stand.stand.stufe)) { stand.stand.stufe = i; stand.Sichere(); }
            var b = stand.Von(m.id);
            string soll = $"Sollzeit {Uhrzeit(m.par.zeit)}" + (b != null ? $"   Bestzeit {Uhrzeit(b.zeit)}   {Ergebnis.Tausend(b.punkte)} Punkte" : "");
            Text(x + stufen.Length * 158 + 18, y, soll, 19, Papier.Mit(.75f));
            y -= 58 + m.ziele.Length * 32;
            float h = Hoehe(m.text, breit, 24), oben = y - 30 - h;
            // Außerhalb von Realistisch hat der Kasten einen Rand: Dann gehören die Ziele mit hinein, sonst stehen sie auf leuchtenden Linien
            float ziele = global::Stil.Schalter.Aktuell == global::Stil.Schalter.REALISTISCH ? 0 : m.ziele.Length * 32 + 14;
            Flaeche(new Rect(x - 28, oben - 84, breit + 56, h + 92 + ziele), Color.black.Mit(ziele > 0 ? .6f : .42f));
            for (int i = 0; i < m.ziele.Length; i++)
            {
                Form("raute-voll", new Rect(x, y + i * 32 - 6, 12, 12), m.ziele[i].optional ? Papier.Mit(.5f) : Signal);
                Text(x + 26, y + i * 32, m.ziele[i].text, 21, Papier.Mit(.92f));
            }
            y = oben;
            Absatz(x, y, breit, m.text, 24, Papier.Mit(.92f));
            Text(x - 2, y - 44, m.name, 54, Papier, Schnitt.Fett);
        }
        static float Hoehe(string s, float breit, float g) => Absatz(-9999, 0, breit, s, g, Color.clear);

        // ---------- Pause ----------
        void Pause()
        {
            Flaeche(new Rect(0, 0, B, H), Color.black.Mit(.64f));
            Feld(LINKS);
            Text(X - 3, 104, "Pause", 68, Papier, Schnitt.Fett);
            Text(X, 160, K.missionen[mission].name, 21, Papier.Mit(.7f));
            float y = 230;
            if (Zeile(y, LINKS, "Weiter", true)) { Weiter?.Invoke(); return; }
            if (hatZwischenstand && Zeile(y += 58, LINKS, "Ab Zwischenstand")) { Starten?.Invoke(mission, true); return; }
            if (Zeile(y += 58, LINKS, "Neu beginnen")) { Starten?.Invoke(mission, false); return; }
            if (Zeile(y += 58, LINKS, "Waffenschrank")) { Oeffne(Seite.Schrank); return; }
            if (Zeile(y += 58, LINKS, "Einstellungen")) { Oeffne(Seite.Einstellungen); return; }
            if (Zeile(y += 58, LINKS, "Zur Missionswahl")) { ZurWahl?.Invoke(); return; }
            if (Zeile(y += 58, LINKS, "Beenden")) Beenden?.Invoke();
            float x = LINKS + 84;
            Text(x, 104, "Ziele", 27, Papier, Schnitt.Halbfett);
            y = 150;
            foreach (var z in ziele)
            {
                if (z.fertig) Form("haken", new Rect(x, y - 9, 18, 18), Papier.Mit(.6f));
                else Form("raute-voll", new Rect(x + 2, y - 7, 14, 14), Signal);
                Text(x + 32, y, z.text + (string.IsNullOrEmpty(z.zahl) ? "" : "   " + z.zahl), 22, Papier.Mit(z.fertig ? .6f : 1));
                y += 36;
            }
            Tastenliste(x, Mathf.Max(y + 56, 330));
        }
        static readonly (string taste, string was)[] TASTEN =
        {
            ("W A S D", "laufen"), ("Umschalt", "sprinten"), ("C · Strg", "hocken, im Sprint rutschen"), ("Leertaste", "springen, über Deckung steigen"),
            ("Rechte Maus", "zielen"), ("Q · E", "beim Zielen lehnen"), ("R", "nachladen"), ("B", "Feuermodus"),
            ("G", "Granate"), ("V", "Messer"), ("1 bis 5, Mausrad", "Waffe wechseln"), ("E", "benutzen, Waffenschrank"),
        };
        static void Tastenliste(float x, float y)
        {
            Text(x, y, "Tasten", 27, Papier, Schnitt.Halbfett);
            for (int i = 0; i < TASTEN.Length; i++)
            {
                Text(x, y + 46 + i * 34, TASTEN[i].taste, 20, Papier, Schnitt.Halbfett);
                Text(x + 200, y + 46 + i * 34, TASTEN[i].was, 20, Papier.Mit(.78f));
            }
        }

        // ---------- Einstellungen ----------
        void Einstellen()
        {
            Flaeche(new Rect(0, 0, B, H), Color.black.Mit(.38f));
            const float BREIT = 860;
            Feld(BREIT);
            Text(X - 3, 104, "Einstellungen", 60, Papier, Schnitt.Fett);
            float y = 210;
            Einstellungen.maus = Regler(ref y, "Mausempfindlichkeit", Einstellungen.maus, .1f, 3, v => v.ToString("0.00").Replace('.', ','));
            Einstellungen.zielmaus = Regler(ref y, "Empfindlichkeit beim Zielen", Einstellungen.zielmaus, .2f, 2, v => v.ToString("0.00").Replace('.', ','));
            Einstellungen.sichtfeld = Mathf.Round(Regler(ref y, "Sichtfeld", Einstellungen.sichtfeld, 55, 95, v => Mathf.RoundToInt(v) + "°"));
            Einstellungen.laut = Regler(ref y, "Lautstärke", Einstellungen.laut, 0, 1, v => Mathf.RoundToInt(v * 100) + " %");
            Einstellungen.kopfbewegung = Regler(ref y, "Kopfbewegung", Einstellungen.kopfbewegung, 0, 1.5f, v => Mathf.RoundToInt(v * 100) + " %");
            Text(X, y + 24, "Grafik", 23, Papier, Schnitt.Halbfett);
            string[] g = { "Niedrig", "Mittel", "Hoch" };
            for (int i = 0; i < 3; i++)
                if (Nebenknopf(new Rect(400 + i * 134, y, 126, 48), g[i], i == Einstellungen.grafik)) { Einstellungen.grafik = i; Neugrafik?.Invoke(); }
            y += 76;
            Text(X, y + 24, "Maus hoch und runter", 23, Papier, Schnitt.Halbfett);
            if (Nebenknopf(new Rect(400, y, 126, 48), "Normal", !Einstellungen.umgekehrt)) Einstellungen.umgekehrt = false;
            if (Nebenknopf(new Rect(534, y, 160, 48), "Umgekehrt", Einstellungen.umgekehrt)) Einstellungen.umgekehrt = true;
            if (Hauptknopf(new Rect(X, H - 130, 220, 62), "Fertig")) Zurueck();
        }
        static float Regler(ref float y, string name, float wert, float min, float max, Func<float, string> zeig)
        {
            var r = new Rect(400, y + 22, 300, 5);
            float v = Bedienung.Schieber(r, Mathf.InverseLerp(min, max, wert), out bool hell);
            Text(X, y + 24, name, 23, Papier, Schnitt.Halbfett);
            Flaeche(r, Papier.Mit(.25f));
            Flaeche(new Rect(r.x, r.y, r.width * v, r.height), hell ? Signal : Papier);
            Flaeche(new Rect(r.x + r.width * v - 5, r.y - 10, 10, 25), hell ? Signal : Papier);
            Text(796, y + 24, zeig(Mathf.Lerp(min, max, v)), 22, Papier.Mit(.85f), Schnitt.Normal, Rand.Rechts);
            y += 70;
            return Mathf.Lerp(min, max, v);
        }

        // ---------- Waffenschrank ----------
        void Schrank()
        {
            Flaeche(new Rect(0, 0, B, H), Color.black.Mit(.38f));
            Feld(LINKS);
            Text(X - 3, 104, "Waffenschrank", 56, Papier, Schnitt.Fett);
            int n = ausruestung.dabei.Count(w => !Ausruestung.Wurf(w));
            Text(X, 156, $"{n} von {ausruestung.max} Waffen dabei", 21, Papier.Mit(.7f));
            float y = 204;
            foreach (string id in ausruestung.schrank)
            {
                var w = KampfDaten.Waffen[id];
                bool frei = ausruestung.Frei(id), da = ausruestung.dabei.Contains(id);
                var r = new Rect(0, y, LINKS - 190, 60);
                if (Bedienung.Knopf(r, out bool hell)) waffe = id;
                if (id == waffe) { Flaeche(new Rect(0, y, LINKS, 60), Papier.Mit(.12f)); Flaeche(new Rect(0, y, 5, 60), Signal); }
                else if (hell) Flaeche(r, Papier.Mit(.06f));
                Text(X, y + 30, w.name, 24, Papier.Mit(frei ? 1 : .42f), Schnitt.Halbfett);
                if (!frei) Text(LINKS - 40, y + 30, ausruestung.Woher("waffe:" + id), 18, Papier.Mit(.5f), Schnitt.Normal, Rand.Rechts);
                else if (Nebenknopf(new Rect(LINKS - 170, y + 9, 130, 42), da ? "Dabei" : "Nehmen", da)) { ausruestung.Packe(id); waffe = id; WaffenGeaendert?.Invoke(); }
                y += 66;
            }
            if (Hauptknopf(new Rect(X, H - 130, 220, 62), "Fertig")) { Zurueck(); return; }
            Waffenseite(LINKS + 84);
        }
        void Waffenseite(float x)
        {
            var w = KampfDaten.Waffen[waffe];
            var r = new Rect(x - 36, 60, Mathf.Min(980, B - x - 28), 0);
            var plaetze = ausruestung.Fuer(waffe).GroupBy(a => a.platz).ToList();
            r.height = 480 + plaetze.Count * 88;
            Flaeche(r, Nacht.Mit(.86f));
            Text(x - 2, 116, w.name, 46, Papier, Schnitt.Fett);
            float y = 186;
            Wertzeile(x, ref y, "Schaden", "dmg", v => v / 160, w.pellets > 1 ? $"{w.dmg:0} × {w.pellets}" : null);
            if (!Ausruestung.Wurf(waffe))
            {
                Wertzeile(x, ref y, "Feuerrate", "rpm", v => v / 950, null, " / min");
                Wertzeile(x, ref y, "Genauigkeit", "ads", v => 1 - Mathf.Sqrt(v / .06f), "");
                Wertzeile(x, ref y, "Rückstoß", "kick", v => v / .1f, "");
                Wertzeile(x, ref y, "Reichweite", "range", v => v / 450, null, " m");
                Wertzeile(x, ref y, "Magazin", "mag", v => v / 100);
            }
            y += 30;
            foreach (var p in plaetze)
            {
                Text(x, y + 30, p.Key, 21, Papier.Mit(.7f));
                float ax = x + 170;
                foreach (var a in p)
                {
                    bool frei = ausruestung.AufsatzFrei(a.id), an = ausruestung.an[waffe].Contains(a.id);
                    float b = Mathf.Max(Breite(a.name, 21, Schnitt.Halbfett), frei ? 0 : Breite(ausruestung.Woher("aufsatz:" + a.id), 16)) + 36;
                    var k = new Rect(ax, y, b, 60);
                    ax += b + 10;
                    if (frei)
                    {
                        if (!Nebenknopf(k, a.name, an)) continue;
                        foreach (var (id, neu) in ausruestung.Schalte(waffe, a.id)) AufsatzGeaendert?.Invoke(waffe, id, neu);
                        continue;
                    }
                    Rahmen(k, Papier.Mit(.18f), 1.5f);
                    Text(k.center.x, k.y + 21, a.name, 20, Papier.Mit(.42f), Schnitt.Halbfett, Rand.Mitte);
                    Text(k.center.x, k.y + 43, ausruestung.Woher("aufsatz:" + a.id), 16, Papier.Mit(.5f), Schnitt.Normal, Rand.Mitte);
                }
                y += 80;
            }
        }
        void Wertzeile(float x, ref float y, string name, string feld, Func<float, float> anteil, string text = null, string einheit = "")
        {
            float mit = ausruestung.Wert(waffe, feld), ohne = ausruestung.Wert(waffe, feld, true);
            float v = Mathf.Clamp01(anteil(mit)), v0 = Mathf.Clamp01(anteil(ohne));
            Text(x, y, name, 21, Papier.Mit(.85f));
            var r = new Rect(x + 170, y - 3, Mathf.Min(380, B - x - 380), 6);
            Flaeche(r, Papier.Mit(.2f));
            Flaeche(new Rect(r.x, r.y, r.width * Mathf.Min(v, v0), r.height), Papier);
            // Was die Aufsätze ausmachen, in der Akzentfarbe
            if (Mathf.Abs(v - v0) > .004f) Flaeche(new Rect(r.x + r.width * Mathf.Min(v, v0), r.y, r.width * Mathf.Abs(v - v0), r.height), Signal);
            Text(r.xMax + 24, y, text ?? Mathf.RoundToInt(mit) + einheit, 21, Papier, Schnitt.Halbfett);
            y += 40;
        }

        // ---------- Ergebnis ----------
        void Abschluss()
        {
            var e = ergebnis;
            const float BREIT = 800;
            Flaeche(new Rect(0, 0, B, H), Color.black.Mit(.3f * Mathf.Clamp01(seit * 2)));
            Feld(BREIT);
            float y = 104;
            Text(X - 3, y, e.geschafft ? "Einsatz geschafft" : "Einsatz gescheitert", 58, e.geschafft ? Papier : Rot, Schnitt.Fett);
            y += 48;
            if (!string.IsNullOrEmpty(e.text)) y += Absatz(X, y, BREIT - 2 * X, e.text, 23, Papier.Mit(.85f));
            y += e.geschafft ? 26 : 52;
            if (e.geschafft)
            {   // die Sterne kommen nacheinander
                for (int i = 0; i < 3; i++)
                {
                    float da = Mathf.Clamp01((seit - .35f - i * .3f) * 4), g = 62 * (1 + .5f * (1 - da));
                    var m = new Vector2(X + 31 + i * 78, y + 34);
                    Form("stern", new Rect(m.x - 31, m.y - 31, 62, 62), Papier.Mit(.18f));
                    if (i < e.sterne) Form("stern", new Rect(m.x - g / 2, m.y - g / 2, g, g), Signal.Mit(da));
                }
                y += 100;
            }
            foreach (var z in e.zeilen)
            {
                Text(X, y, z.name, 22, Papier.Mit(.85f));
                Text(X + 400, y, z.wert, 22, Papier.Mit(.7f), Schnitt.Normal, Rand.Rechts);
                Text(BREIT - X, y, Ergebnis.Tausend(z.punkte), 22, Papier, Schnitt.Halbfett, Rand.Rechts);
                y += 36;
            }
            Flaeche(new Rect(X, y - 8, BREIT - 2 * X, 1.5f), Papier.Mit(.3f));
            y += 24;
            Text(X, y, e.rekord ? "Neuer Rekord" : "Punkte", 26, Papier, Schnitt.Halbfett);
            float zaehlt = Mathf.Clamp01((seit - .3f) / 1.1f);
            Text(BREIT - X, y, Ergebnis.Tausend(Mathf.RoundToInt(e.punkte * (1 - (1 - zaehlt) * (1 - zaehlt)))), 44, Papier, Schnitt.Fett, Rand.Rechts);
            y += 58;
            if (e.neu.Count > 0)
            {
                Text(X, y, "Neu im Waffenschrank", 22, Papier, Schnitt.Halbfett);
                Text(BREIT - X, y, string.Join(", ", e.neu.Select(Nenne)), 22, Signal, Schnitt.Halbfett, Rand.Rechts);
            }
            int naechste = mission + 1;
            bool vor = e.geschafft && naechste < K.missionen.Length && stand.Spielbar(naechste);
            y = H - 292;
            if (e.hatCheckpoint) { if (Zeile(y, BREIT, "Ab Zwischenstand weiter", true)) { Starten?.Invoke(mission, true); return; } }
            else if (vor && Zeile(y, BREIT, "Nächste Mission: " + K.missionen[naechste].name, true)) { mission = naechste; ZurWahl?.Invoke(); return; }
            if (Zeile(y + 58, BREIT, e.geschafft ? "Noch einmal" : "Neu beginnen")) { Starten?.Invoke(mission, false); return; }
            if (Zeile(y + 116, BREIT, "Waffenschrank")) { Oeffne(Seite.Schrank); return; }
            if (Zeile(y + 174, BREIT, "Zur Missionswahl")) ZurWahl?.Invoke();
        }
        string Nenne(string schluessel)
        {
            string id = schluessel[(schluessel.IndexOf(':') + 1)..];
            if (schluessel.StartsWith("waffe:") && KampfDaten.Waffen.TryGetValue(id, out var w)) return w.name;
            return ausruestung.Aufsatzname(id);
        }
    }
}
