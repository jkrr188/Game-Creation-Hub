using System;
using System.Globalization;
using UnityEngine;

namespace Mx
{
    /// Enduro = Zeit, jeder Sturz kostet · Punkte = jede Landung zählt · Weite = der weiteste saubere Sprung
    public enum ParkArt { Enduro, Punkte, Weite }

    public class ParkEvent { public string id, name, linie, text; public ParkArt art; }

    /// Die Events im Freeride-Park: Wer durch das Tor fährt, ist drin. Kein Knopf, keine Ladepause.
    /// Nur Katalog und Regeln, ohne Szene. Die Verbindung zu Anzeige, Ton und Spielstand steht in MotocrossEvents.cs
    public static class ParkEvents
    {
        /// Meter vom Anfang der Linie bis zum Starttor und vom Zieltor bis zu ihrem Ende
        public const float ANFANG = 14, ENDE = 10;
        /// Strafe für Sturz und Zurücksetzen (nur Enduro) · Abbruch: so viele Meter daneben, so viele Sekunden lang · längste Fahrt
        public const float STRAFE = 5, ABSEITS = 25, ABSEITS_ZEIT = 3, HOECHSTZEIT = 180;

        // Die Kennungen stehen im Spielstand, weil er sie auch ohne den Park kennen muss
        public static readonly ParkEvent[] Alle =
        {
            new() { id = Spielstand.PARK[0], name = "Steinbach-Enduro", linie = "Steinbach", art = ParkArt.Enduro, text = "Fahr sauber durch, jeder Sturz kostet 5 Sekunden" },
            new() { id = Spielstand.PARK[1], name = "Sprungwiese-Session", linie = "Sprungwiese", art = ParkArt.Punkte, text = "Weite, Whips und saubere Landungen geben Punkte" },
            new() { id = Spielstand.PARK[2], name = "Talschuss-Weitsprung", linie = "Talschuss", art = ParkArt.Weite, text = "Dein weitester sauberer Sprung zählt" },
        };

        /// null = diese Linie gibt es im Park nicht
        public static Linie LinieVon(Strecke T, ParkEvent e) => T.linien == null ? null : Array.Find(T.linien, l => l.name == e.linie);
        /// Starttor und Zieltor in Metern wie Punkt.s. −1 = Linie fehlt
        public static float TorS(Strecke T, ParkEvent e) => LinieVon(T, e) is { } l ? l.ab * Strecke.DS + (e.art == ParkArt.Weite ? 30 : ANFANG) : -1; // der Talschuss beginnt mitten auf einem Platz, das Tor steht erst dahinter
        public static float ZielS(Strecke T, ParkEvent e) => LinieVon(T, e) is { } l ? (l.bis - 1) * Strecke.DS - ENDE : -1;

        /// Grenzen für Bronze, Silber, Gold: gerechnet aus dem, was auf der Linie wirklich gebaut ist
        public static float[] Grenzen(Strecke T, ParkEvent e)
        {
            float von = TorS(T, e), bis = ZielS(T, e);
            if (e.art == ParkArt.Enduro)
            {
                float t = 0;
                for (int i = T.Index(von); i < T.Index(bis); i++) t += Strecke.DS / Mathf.Max(3, T.tempo[i]);
                return new[] { Mathf.Ceil(t * 1.9f), Mathf.Ceil(t * 1.5f), Mathf.Ceil(t * 1.25f) };
            }
            float weit = 0, punkte = 0;
            int nr = 0;
            foreach (var f in T.teile)
            {
                if (f.art != "sprung" || f.s < von || f.s + f.rampe > bis) continue;
                float w = f.luecke + .5f * f.hang; // so weit geht es mit dem Tempo, für das der Sprung gebaut ist
                weit = Mathf.Max(weit, w);
                punkte += w * ParkLauf.JE_METER * 1.25f * ParkLauf.Faktor(++nr); // halb gute, halb perfekte Landungen
            }
            if (e.art == ParkArt.Weite)
            {
                if (weit <= 0) weit = 25;
                return new[] { Mathf.Floor(weit * .72f), Mathf.Floor(weit * .88f), Mathf.Floor(weit) };
            }
            if (punkte <= 0) punkte = 1200;
            float Rund(float v) => Mathf.Max(50, Mathf.Round(v / 50) * 50);
            return new[] { Rund(punkte * .45f), Rund(punkte * .75f), Rund(punkte * 1.1f) };
        }

        public static string Text(ParkArt art, float wert, int stellen = 2) => art switch
        {
            ParkArt.Enduro => Wertung.Uhr(wert, stellen),
            ParkArt.Punkte => Wertung.Tausender(Mathf.RoundToInt(wert)) + " Punkte",
            _ => wert.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',') + " m",
        };
        /// „Silber bis 1:12“ oder „Gold ab 38,0 m“
        public static string Ziel(ParkArt art, float[] grenzen, int stufe) => stufe < 1 || stufe > 3 ? ""
            : $"{Spielstand.MEDAILLEN[stufe]} {(art == ParkArt.Enduro ? "bis" : "ab")} {Text(art, grenzen[stufe - 1], 0)}";
    }

    /// Eine laufende Fahrt durch ein Event
    public class ParkLauf
    {
        public const float JE_METER = 10;
        public readonly ParkEvent e;
        /// Bronze, Silber, Gold
        public readonly float[] grenzen;
        public float zeit, strafe, weite;
        /// folge = gute Landungen hintereinander
        public int punkte, folge;

        public ParkLauf(ParkEvent e, float[] grenzen) { this.e = e; this.grenzen = grenzen; }

        /// Die zweite gute Landung zählt 1,25-fach, ab der fünften doppelt
        public static float Faktor(int folge) => 1 + .25f * Mathf.Clamp(folge - 1, 0, 4);
        public float Wert => e.art switch { ParkArt.Enduro => zeit + strafe, ParkArt.Punkte => punkte, _ => weite };
        /// 0 = keine, 1 Bronze, 2 Silber, 3 Gold
        public int Medaille
        {
            get
            {
                for (int i = 3; i > 0; i--) if (e.art == ParkArt.Enduro ? Wert <= grenzen[i - 1] : Wert >= grenzen[i - 1]) return i;
                return 0;
            }
        }
        /// Worum es gerade geht: Bei Enduro läuft die beste Medaille davon, sonst kommt die nächste näher. 0 = keine mehr zu holen
        public int Naechste => e.art == ParkArt.Enduro ? Medaille : Mathf.Min(3, Medaille + 1);

        /// neu = weiter auf der Linie als die letzte gewertete Landung: Denselben Sprung zweimal zu fahren bringt nichts. Gibt die kurze Meldung zurück
        public string Landung(Sprung s, bool neu)
        {
            if (e.art == ParkArt.Weite)
            {
                if (s.note < 1 || s.zeit < .5f || s.weite <= weite) return "";
                bool erste = weite <= 0;
                weite = s.weite;
                return erste ? "" : "Neue Bestweite";
            }
            if (e.art != ParkArt.Punkte || s.zeit < .5f || s.weite < 6) return ""; // Bodenwellen zählen weder dafür noch dagegen
            if (s.note < 1) folge = 0;
            if (!neu) return "";
            if (s.note >= 1) folge++;
            float faktor = s.note < 1 ? 1 : Faktor(folge), p = (s.weite * JE_METER + Trick(s.name)) * (s.note == 2 ? 1.5f : s.note == 1 ? 1 : .25f) * faktor;
            int dazu = Mathf.RoundToInt(p / 10) * 10;
            punkte += dazu;
            return $"+{dazu} Punkte" + (faktor > 1 ? "   ×" + faktor.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ',') : "");
        }
        /// Kunststücke stehen hinter dem Namen des Sprungs: „Sprungwiese 3 · Whip 42° · Superman“
        static float Trick(string name)
        {
            const string WHIP = " · Whip ";
            float p = 0;
            if (name.Contains(" · Backflip") || name.Contains(" · Frontflip")) p += 400;
            if (name.Contains(" · Superman")) p += 150;
            int ab = name.IndexOf(WHIP, StringComparison.Ordinal);
            if (ab < 0) return p;
            int grad = 0;
            for (int i = ab + WHIP.Length; i < name.Length && name[i] >= '0' && name[i] <= '9'; i++) grad = grad * 10 + name[i] - '0';
            return p + 3 * Mathf.Min(grad, 100);
        }
    }

    /// Wacht über Tore, Weg und Abbruch. Ein Aufruf von Schritt() je Rechenschritt, nach Fahrwerk.Schritt.
    /// Fragt nie nach b.s: Das springt an Kreuzungen auf die andere Linie. Es zählen der Ort und der Weg auf der eigenen Linie
    public class ParkRunde
    {
        struct Stelle { public float x, z, si, co, breit; }
        class Tor { public ParkEvent e; public Linie l; public Stelle an, ab; public int ziel; public float[] grenzen; }

        readonly Strecke T;
        readonly Fahrwerk b;
        readonly Tor[] tore;
        /// null = gerade kein Event
        public ParkLauf lauf;
        public Action<ParkLauf> Los, Fertig;
        /// Grund in einem Satz
        public Action<string> Abbruch;
        /// Zurückgesetzt, ohne gestürzt zu sein
        public Action<ParkLauf> Zurueckgesetzt;

        Tor tor;
        float altX, altZ, abseits, warten;
        /// Punkt der Linie, an dem man ist, der weiteste bisher und der letzte mit gewerteter Landung
        int hier, weitester, gewertet, resets;
        bool bekannt, gestuerzt, imZiel;

        public ParkRunde(Strecke T, Fahrwerk b)
        {
            this.T = T;
            this.b = b;
            var da = Array.FindAll(ParkEvents.Alle, e => ParkEvents.LinieVon(T, e) != null);
            tore = Array.ConvertAll(da, e =>
            {
                var l = ParkEvents.LinieVon(T, e);
                float ziel = ParkEvents.ZielS(T, e);
                // Das Ziel ist etwas breiter als das Tor: Wer knapp vorbeirollt, soll nicht umsonst gefahren sein
                return new Tor { e = e, l = l, an = Bei(ParkEvents.TorS(T, e), l.Breite + 1), ab = Bei(ziel, l.Breite + 4), ziel = T.Index(ziel), grenzen = ParkEvents.Grenzen(T, e) };
            });
        }
        Stelle Bei(float s, float breit)
        {
            var p = T.pts[T.Index(s)];
            return new Stelle { x = p.x, z = p.z, si = Mathf.Sin(p.yaw), co = Mathf.Cos(p.yaw), breit = breit };
        }
        public float[] Grenzen(ParkEvent e) => Array.Find(tore, t => t.e == e)?.grenzen;

        /// Still beenden: Neustart, Menü
        public void Leere()
        {
            lauf = null;
            tor = null;
            bekannt = gestuerzt = imZiel = false;
        }

        /// In Fahrtrichtung durch das Tor gefahren?
        bool Kreuzt(Stelle t)
        {
            float von = (altX - t.x) * t.si + (altZ - t.z) * t.co, nach = (b.x - t.x) * t.si + (b.z - t.z) * t.co;
            return von < 0 && nach >= 0 && Mathf.Abs((b.x - t.x) * t.co - (b.z - t.z) * t.si) <= t.breit;
        }

        public void Schritt()
        {
            float dx = b.x - altX, dz = b.z - altZ;
            bool versetzt = !bekannt || dx * dx + dz * dz > 9; // so weit fährt niemand in 1/60 s: zurückgespult oder neu hingestellt
            if (lauf == null)
            {
                if (!versetzt && b.sturz <= 0) foreach (var t in tore) if (Kreuzt(t.an)) { Beginne(t); break; }
            }
            else Fahre(versetzt);
            altX = b.x;
            altZ = b.z;
            bekannt = true;
        }
        void Beginne(Tor t)
        {
            tor = t;
            lauf = new ParkLauf(t.e, t.grenzen);
            hier = weitester = T.Index(ParkEvents.TorS(T, t.e));
            gewertet = -1;
            abseits = warten = 0;
            resets = b.resets;
            gestuerzt = imZiel = false;
            Los?.Invoke(lauf);
        }
        void Fahre(bool versetzt)
        {
            if (imZiel)
            {   // Im Flug durchs Ziel: Die Uhr steht schon, der letzte Sprung zählt noch mit
                warten += Fahrwerk.DT;
                if (b.boden || b.sturz > 0 || warten > 4) Beende();
                return;
            }
            lauf.zeit += Fahrwerk.DT;
            if (b.resets > resets)
            {   // Nach einem Sturz setzt das Spiel selbst zurück, das hat der Sturz schon gekostet
                resets = b.resets;
                versetzt = true;
                if (!gestuerzt)
                {
                    lauf.strafe += ParkEvents.STRAFE;
                    lauf.folge = 0;
                    Zurueckgesetzt?.Invoke(lauf);
                }
                gestuerzt = false;
            }
            float weg = Verfolge(versetzt);
            if (!versetzt && b.sturz <= 0 && hier >= tor.ziel - 60 && Kreuzt(tor.ab))
            {
                imZiel = true;
                if (b.boden) Beende();
                return;
            }
            abseits = weg > ParkEvents.ABSEITS ? abseits + Fahrwerk.DT : 0;
            if (abseits > ParkEvents.ABSEITS_ZEIT) Brich("Zu weit von der Line weg");
            else if (lauf.zeit > ParkEvents.HOECHSTZEIT) Brich("Die Zeit ist um");
        }
        /// Sucht den nächsten Punkt der Linie rund um den letzten. Gibt den Abstand zurück
        float Verfolge(bool versetzt)
        {
            var l = tor.l;
            int von = versetzt ? l.ab : Mathf.Max(l.ab, hier - 60), bis = versetzt ? Mathf.Min(l.bis - 1, weitester + 20) : Mathf.Min(l.bis - 1, hier + 100);
            float best = float.MaxValue;
            for (int i = von; i <= bis; i++)
            {
                float dx = T.pts[i].x - b.x, dz = T.pts[i].z - b.z, q = dx * dx + dz * dz;
                if (q >= best) continue;
                best = q;
                hier = i;
            }
            weitester = Mathf.Max(weitester, hier);
            return Mathf.Sqrt(best);
        }
        void Beende()
        {
            var l = lauf;
            Leere();
            Fertig?.Invoke(l);
        }
        void Brich(string warum)
        {
            Leere();
            Abbruch?.Invoke(warum);
        }

        public void Sturz()
        {
            if (lauf == null || imZiel) return;
            gestuerzt = true;
            lauf.strafe += ParkEvents.STRAFE;
            lauf.folge = 0;
        }
        /// Kurze Meldung oder leer
        public string Landung(Sprung s)
        {
            if (lauf == null) return "";
            if (!imZiel) Verfolge(false);
            int vorher = lauf.punkte;
            string text = lauf.Landung(s, hier > gewertet + 8);
            if (lauf.punkte > vorher) gewertet = hier;
            return text;
        }
    }
}
