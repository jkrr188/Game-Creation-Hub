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

        Seite zurueck;
        float vorher;
        string waffe;
        const float LINKS = 640, X = 64;
        Kampagne K => stand.kampagne;

        public void Oeffne(Seite s)
        {
            if (s is Seite.Schrank or Seite.Einstellungen) { zurueck = seite; vorher = seit; }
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
        // Die Namen der Toten laufen nach dem Waffenschrank dort weiter, wo sie waren
        void Oeffne2(Seite s) { seite = s; seit = s == Seite.Ergebnis && ergebnis?.tote != null ? vorher : 1; Bedienung.Leere(); }

        public void Zeichne()
        {
            Bedienung.Beginne();
            switch (seite)
            {
                case Seite.Missionen: Missionen(); break;
                case Seite.Pause: Pause(); break;
                case Seite.Schrank: Schrank(); break;
                case Seite.Einstellungen: Einstellen(); break;
                case Seite.Ergebnis: Abschluss(); break;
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
            var tote = KampfDaten.Menschen != null ? stand.stand.tote : null;
            string dazu = tote is { Count: > 0 } ? tote.Count == 1 ? " · 1 Toter" : $" · {Ergebnis.Tausend(tote.Count)} Tote" : "";
            Text(X, 160, $"{stand.Sterne} von {K.missionen.Length * 3} Sternen{dazu}", 21, Papier.Mit(.7f));
            if (tote is { Count: > 0 }) Erinnerung(tote);
            float y = 214;
            for (int i = 0; i < K.missionen.Length; i++, y += 88) Missionszeile(i, y);
            y = H - 236;
            if (Zeile(y, LINKS, "Waffenschrank")) { Oeffne(Seite.Schrank); return; }
            if (Zeile(y + 58, LINKS, "Einstellungen")) { Oeffne(Seite.Einstellungen); return; }
            if (Zeile(y + 116, LINKS, "Beenden")) Beenden?.Invoke();
            Besprechung(K.missionen[mission]);
        }
        /// Oben rechts über dem Bild taucht alle paar Sekunden ein Name auf und verschwindet wieder
        void Erinnerung(List<Toter> tote)
        {
            const float TAKT = 5;
            float t = seit % TAKT, da = Mathf.Clamp01(Mathf.Min((t - .3f) / 1.3f, (TAKT - .3f - t) / 1.3f));
            var wer = tote[(anfang + (int)(seit / TAKT)) % tote.Count];
            Text(B - X, 76, wer.name + ", " + wer.alter, 24, Papier.Mit(.6f * da * da * (3 - 2 * da)), Schnitt.Normal, Rand.Rechts, true);
        }
        /// Jedes Mal beginnt die Reihe bei jemand anderem
        readonly int anfang = new System.Random().Next(10000);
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
            if (e.tote != null) { Nachruf(e); return; }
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
            Abschlussknoepfe(e, BREIT);
        }
        void Abschlussknoepfe(Ergebnis e, float breit)
        {
            int naechste = mission + 1;
            bool vor = e.geschafft && naechste < K.missionen.Length && stand.Spielbar(naechste);
            float y = H - 292;
            if (e.hatCheckpoint) { if (Zeile(y, breit, "Ab Zwischenstand weiter", true)) { Starten?.Invoke(mission, true); return; } }
            else if (vor && Zeile(y, breit, "Nächste Mission: " + K.missionen[naechste].name, true)) { mission = naechste; ZurWahl?.Invoke(); return; }
            if (Zeile(y + 58, breit, e.geschafft ? "Noch einmal" : "Neu beginnen")) { Starten?.Invoke(mission, false); return; }
            if (Zeile(y + 116, breit, "Waffenschrank")) { Oeffne(Seite.Schrank); return; }
            if (Zeile(y + 174, breit, "Zur Missionswahl")) ZurWahl?.Invoke();
        }

        // ---------- Ergebnis mit Menschen: Namen statt Punkte ----------
        void Nachruf(Ergebnis e)
        {
            // Nach dem letzten Einsatz stehen hier alle, die in der Kampagne gestorben sind
            bool alle = e.geschafft && e.mission == K.missionen[^1].id;
            int verschont = alle ? stand.stand.verschont : e.verschont, gerettet = alle ? stand.stand.gerettet : e.gerettet;
            Flaeche(new Rect(0, 0, B, H), Color.black.Mit(.985f * Mathf.Clamp01(seit * 1.2f)));
            Flaeche(new Rect(0, 0, LINKS, H), new Color(.017f, .017f, .016f, .96f));
            const float BREIT = LINKS - 2 * X;
            float y = 104;
            Text(X - 3, y, !e.geschafft && e.grund == "tod" ? "Gefallen" : "Vorbei", 58, Papier, Schnitt.Fett);
            y += 48;
            if (!string.IsNullOrEmpty(e.text)) y += Absatz(X, y, BREIT, e.text, 23, Papier.Mit(.85f));
            y += 44;
            string quote = e.zeilen.Find(z => z.name == "Trefferquote").wert;
            Text(X, y, $"Zeit {Uhrzeit(e.zeit)}" + (quote == null ? "" : $"   Trefferquote {quote}"), 19, Papier.Mit(.6f));
            y += 34;
            if (verschont > 0 || gerettet > 0) y += 14;
            if (verschont > 0) { Text(X, y, Anzahl(verschont) + " hast du laufen lassen.", 22, Papier.Mit(.9f)); y += 34; }
            if (gerettet > 0) { Text(X, y, Anzahl(gerettet) + " hast du verbunden.", 22, Papier.Mit(.9f)); y += 34; }
            if (e.neu.Count > 0)
            {
                Text(X, y + 24, "Neu im Waffenschrank", 19, Papier.Mit(.6f));
                Absatz(X, y + 40, BREIT, string.Join(", ", e.neu.Select(Nenne)), 21, Papier.Mit(.85f));
            }
            Namen(alle ? stand.stand.tote : e.tote, alle);
            // Zuletzt: Ein Knopf kann die Seite wechseln
            Abschlussknoepfe(e, LINKS);
        }
        static readonly string[] ZAHLEN = { "", "Einen Menschen", "Zwei", "Drei", "Vier", "Fünf", "Sechs", "Sieben", "Acht", "Neun", "Zehn", "Elf", "Zwölf" };
        static string Anzahl(int n) => n < ZAHLEN.Length ? ZAHLEN[n] : n.ToString();

        // Oberkante jedes Namens in der Liste (am Ende die Gesamthöhe), nur neu gemessen, wenn sich Liste, Breite oder Stil ändern
        float[] kanten;
        (List<Toter> liste, int anzahl, float breit, float mass, string stil) gemessen;
        void Miss(List<Toter> tote, float breit)
        {
            var jetzt = (tote, tote.Count, breit, S, global::Stil.Schalter.Aktuell);
            if (kanten != null && gemessen.Equals(jetzt)) return;
            gemessen = jetzt;
            kanten = new float[tote.Count + 1];
            for (int i = 0; i < tote.Count; i++) kanten[i + 1] = kanten[i] + 36 + Hoehe(tote[i].satz, breit, 20) + 24;
        }
        /// Die Namen erscheinen einer nach dem anderen. Was nicht auf die Seite passt, kommt langsam von unten nach
        void Namen(List<Toter> tote, bool alle)
        {
            const float ANFANG = .9f, TAKT = .55f, OBEN = 146, SAUM = 70, TEMPO = 70, LAENGSTENS = 100;
            float x = LINKS + 84, breit = Mathf.Min(760, B - x - X), unten = H - 30;
            float kopf = Mathf.Clamp01((seit - .3f) * 1.5f);
            Text(x, 104, "Getötet", 27, Papier.Mit(kopf), Schnitt.Halbfett);
            if (tote.Count == 0) { Text(x, OBEN + 34, "Niemand.", 24, Papier.Mit(.85f * Mathf.Clamp01((seit - ANFANG) * 1.5f))); return; }
            Text(x + Breite("Getötet", 27, Schnitt.Halbfett) + 14, 106, Ergebnis.Tausend(tote.Count) + (alle ? " in allen Einsätzen" : ""), 20, Papier.Mit(.6f * kopf));
            Miss(tote, breit);
            float platz = unten - SAUM - OBEN - 14, weg = Mathf.Max(0, kanten[^1] - 24 - platz);
            int zuerst = Array.FindLastIndex(kanten, k => k < platz) + 1;
            float rollt = weg > 0 ? Fahrt(seit - ANFANG - zuerst * TAKT - 1.2f, weg, Mathf.Max(TEMPO, weg / LAENGSTENS)) : 0;
            for (int i = 0; i < tote.Count; i++)
            {
                float y = OBEN + 14 + kanten[i] - rollt, da = i < zuerst ? Mathf.Clamp01((seit - ANFANG - i * TAKT) * 1.4f) : 1;
                if (da <= 0 || y > unten || y + kanten[i + 1] - kanten[i] < OBEN) continue;
                // Jede Zeile wird zu den Rändern hin für sich dunkler: weich in jedem Stil, und nichts ragt in die Überschrift
                float Rande(float m) => da * Mathf.Clamp01((m - OBEN) / (rollt > 0 ? Mathf.Min(SAUM, 1 + rollt) : 1)) * Mathf.Clamp01((unten - m) / SAUM);
                var t = tote[i];
                string name = t.name + ", " + t.alter;
                float a = Rande(y + 14), h = kanten[i + 1] - kanten[i] - 60;
                Text(x, y + 14, name, 24, Papier.Mit(a), Schnitt.Halbfett);
                string zusatz = t.ergeben ? "hatte die Hände oben" : t.wehrlos ? "lag schon am Boden" : null;
                if (zusatz != null) Text(x + Breite(name, 24, Schnitt.Halbfett) + 18, y + 15, zusatz, 18, BLUT.Mit(a));
                Absatz(x, y + 32, breit, t.satz, 20, Papier.Mit(.62f * Rande(y + 32 + h / 2)));
            }
        }
        static readonly Color BLUT = new(.74f, .33f, .28f);
        /// Strecke nach t Sekunden: sanft anfahren, gleichmäßig weiter, am Ende sanft anhalten
        static float Fahrt(float t, float weg, float tempo)
        {
            float r = Mathf.Min(1.5f, Mathf.Sqrt(1.5f * weg / tempo)), spitze = tempo * r / 1.5f, dauer = weg / spitze + r;
            if (t <= 0) return 0;
            if (t >= dauer) return weg;
            if (t < r) return spitze * t * t / (2 * r);
            return t > dauer - r ? weg - spitze * (dauer - t) * (dauer - t) / (2 * r) : spitze * (t - r / 2);
        }
        string Nenne(string schluessel)
        {
            string id = schluessel[(schluessel.IndexOf(':') + 1)..];
            if (schluessel.StartsWith("waffe:") && KampfDaten.Waffen.TryGetValue(id, out var w)) return w.name;
            return ausruestung.Aufsatzname(id);
        }
    }
}
