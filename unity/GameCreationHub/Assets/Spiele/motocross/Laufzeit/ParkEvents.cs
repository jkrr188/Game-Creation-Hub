using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Mx
{
    /// Enduro = Zeit, jeder Sturz kostet · Punkte = jede Landung zählt · Weite = der weiteste saubere Sprung · Whip = nur Winkel zählen
    public enum ParkArt { Enduro, Punkte, Weite, Whip }

    public class ParkEvent
    {
        public string id, name, linie, text;
        public ParkArt art;
        /// Diese Linien folgen auf die erste, jede ab der Stelle, an der die vorige auf sie trifft. Dann gibt es Kontrollpunkte
        public string[] dann = Array.Empty<string>();
        /// Meter vom Anfang der Linie bis zum Starttor
        public float tor = ParkEvents.ANFANG;
    }

    /// Die Events im Freeride-Park: Wer durch das Tor fährt, ist drin. Kein Knopf, keine Ladepause.
    /// Nur Katalog und Regeln, ohne Szene. Die Verbindung zu Anzeige, Ton und Spielstand steht in MotocrossEvents.cs
    public static class ParkEvents
    {
        /// Meter vom Anfang der Linie bis zum Starttor und vom Zieltor bis zu ihrem Ende
        public const float ANFANG = 14, ENDE = 10;
        /// Strafe für Sturz und Zurücksetzen (nur Enduro) · Abbruch: so viele Meter daneben, so viele Sekunden lang · längste Fahrt
        public const float STRAFE = 5, ABSEITS = 25, ABSEITS_ZEIT = 3, HOECHSTZEIT = 180;
        /// Auf einem Weg über mehrere Linien: ein Kontrollpunkt so viele Meter hinter jeder Abzweigung, dazu einer in der Mitte jedes Stücks ab dieser Länge
        public const float NACH = 30, LANG = 300;

        // Die Kennungen stehen im Spielstand, weil er sie auch ohne den Park kennen muss
        public static readonly ParkEvent[] Alle =
        {
            new() { id = Spielstand.PARK[0], name = "Steinbach-Enduro", linie = "Steinbach", art = ParkArt.Enduro, text = "Fahr sauber durch, jeder Sturz kostet 5 Sekunden" },
            new() { id = Spielstand.PARK[1], name = "Sprungwiese-Session", linie = "Sprungwiese", art = ParkArt.Punkte, text = "Weite, Whips und saubere Landungen geben Punkte" },
            new() { id = Spielstand.PARK[2], name = "Talschuss-Weitsprung", linie = "Talschuss", art = ParkArt.Weite, tor = 30, /* beginnt mitten auf einem Platz, das Tor steht erst dahinter */ text = "Dein weitester sauberer Sprung zählt" },
            new() { id = Spielstand.PARK[3], name = "Kammflug-Whips", linie = "Kammflug", art = ParkArt.Whip, text = "Quer in der Luft, mal links, mal rechts, sauber landen" },
            new()
            {
                id = Spielstand.PARK[4], name = "Enduro-Zeitjagd", linie = "Felsband", dann = new[] { "Quertreiber", "Hexenwald", "Steinbach" }, art = ParkArt.Enduro, tor = 50, // vorher läuft die Große Runde dicht daneben
                text = "Fünf Kontrollpunkte, jeder Sturz kostet 5 Sekunden",
            },
        };

        static Linie Suche(Strecke T, string name) => T.linien == null ? null : Array.Find(T.linien, l => l.name == name);
        /// Die Linie mit dem Starttor. null = es gibt sie im Park nicht
        public static Linie LinieVon(Strecke T, ParkEvent e) => Array.Exists(e.dann, n => Suche(T, n) == null) ? null : Suche(T, e.linie);
        static Linie Letzte(Strecke T, ParkEvent e) => LinieVon(T, e) == null ? null : e.dann.Length > 0 ? Suche(T, e.dann[^1]) : LinieVon(T, e);

        /// Der ganze Weg als Streckenpunkte in Fahrtrichtung. tore = Stellen in diesem Weg, an denen ein Kontrollpunkt steht
        public static int[] Weg(Strecke T, ParkEvent e, out int[] tore)
        {
            var weg = new List<int>();
            var stellen = new List<int>();
            int nach = Mathf.RoundToInt(NACH / Strecke.DS);
            for (int nr = 0; nr <= e.dann.Length; nr++)
            {
                var l = Suche(T, nr == 0 ? e.linie : e.dann[nr - 1]);
                int ab = nr == 0 ? l.ab : Naechster(T, l, T.pts[weg[^1]]), lang = l.bis - ab;
                if (nr > 0) stellen.Add(weg.Count + (ab == l.ab ? Mathf.RoundToInt(ANFANG / Strecke.DS) : nach)); // am Anfang einer Linie steht oft schon ein Starttor
                if (e.dann.Length > 0 && lang * Strecke.DS > LANG) stellen.Add(weg.Count + lang / 2);
                for (int i = ab; i < l.bis; i++) weg.Add(i);
            }
            tore = stellen.ToArray();
            return weg.ToArray();
        }
        static int Naechster(Strecke T, Linie l, Punkt p)
        {
            int best = l.ab;
            float nah = float.MaxValue;
            for (int i = l.ab; i < l.bis; i++)
            {
                float dx = T.pts[i].x - p.x, dz = T.pts[i].z - p.z, q = dx * dx + dz * dz;
                if (q < nah) { nah = q; best = i; }
            }
            return best;
        }
        /// Starttor und Zieltor in Metern wie Punkt.s. −1 = Linie fehlt
        public static float TorS(Strecke T, ParkEvent e) => LinieVon(T, e) is { } l ? l.ab * Strecke.DS + e.tor : -1;
        public static float ZielS(Strecke T, ParkEvent e) => Letzte(T, e) is { } l ? (l.bis - 1) * Strecke.DS - ENDE : -1;

        /// Grenzen für Bronze, Silber, Gold: gerechnet aus dem, was auf der Linie wirklich gebaut ist
        public static float[] Grenzen(Strecke T, ParkEvent e)
        {
            float von = TorS(T, e), bis = ZielS(T, e);
            if (e.art == ParkArt.Enduro)
            {
                float t = 0;
                int ab = T.Index(von), ziel = T.Index(bis);
                bool drin = false;
                foreach (int i in Weg(T, e, out _))
                {
                    if (i == ab) drin = true;
                    if (i == ziel) break;
                    if (drin) t += Strecke.DS / Mathf.Max(3, T.tempo[i]);
                }
                return new[] { Mathf.Ceil(t * 1.9f), Mathf.Ceil(t * 1.5f), Mathf.Ceil(t * 1.25f) };
            }
            float weit = 0, punkte = 0;
            int nr = 0, spruenge = 0;
            foreach (var f in T.teile)
            {
                if (f.art != "sprung" || f.s < von || f.s + f.rampe > bis) continue;
                spruenge++;
                float w = f.luecke + .5f * f.hang; // so weit geht es mit dem Tempo, für das der Sprung gebaut ist
                weit = Mathf.Max(weit, w);
                punkte += w * ParkLauf.JE_METER * 1.25f * ParkLauf.Faktor(++nr); // halb gute, halb perfekte Landungen
            }
            if (e.art == ParkArt.Weite)
            {
                if (weit <= 0) weit = 25;
                return new[] { Mathf.Floor(weit * .75f), Mathf.Floor(weit * .92f), Mathf.Floor(weit * 1.02f) };
            }
            if (e.art == ParkArt.Whip)
            {   // je Sprung: Bronze ein kleiner sauberer Whip, Gold 60 Grad auf beide Seiten mit perfekter Landung
                spruenge = Mathf.Max(1, spruenge);
                return new[] { 350f * spruenge, 700f * spruenge, 950f * spruenge };
            }
            if (punkte <= 0) punkte = 1200;
            // Bronze gibt es für saubere Sprünge, Gold erst mit Whips oder Kunststücken
            float Rund(float v) => Mathf.Max(50, Mathf.Round(v / 50) * 50);
            return new[] { Rund(punkte * .8f), Rund(punkte * 1.2f), Rund(punkte * 1.6f) };
        }

        public static string Text(ParkArt art, float wert, int stellen = 2) => art switch
        {
            ParkArt.Enduro => Wertung.Uhr(wert, stellen),
            ParkArt.Punkte or ParkArt.Whip => Wertung.Tausender(Mathf.RoundToInt(wert)) + " Punkte",
            _ => wert.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',') + " m",
        };
        /// „Silber bis 1:12“ oder „Gold ab 38,0 m“
        public static string Ziel(ParkArt art, float[] grenzen, int stufe) => stufe < 1 || stufe > 3 ? ""
            : $"{Spielstand.MEDAILLEN[stufe]} {(art == ParkArt.Enduro ? "bis" : "ab")} {Text(art, grenzen[stufe - 1], 0)}";
    }

    /// Eine laufende Fahrt durch ein Event
    public class ParkLauf
    {
        /// Punkte je Meter Weite und je Grad Whip (nur Whip-Event) · Whip auf die andere Seite als beim letzten Mal
        public const float JE_METER = 10, JE_GRAD = 10, SEITENWECHSEL = 1.25f;
        public readonly ParkEvent e;
        /// Bronze, Silber, Gold
        public readonly float[] grenzen;
        public float zeit, strafe, weite;
        /// folge = gute Landungen hintereinander
        public int punkte, folge;
        /// Kontrollpunkte: so viele sind geholt, so viele gibt es
        public int tor, tore;
        int seite;

        public ParkLauf(ParkEvent e, float[] grenzen) { this.e = e; this.grenzen = grenzen; }

        /// Die zweite gute Landung zählt 1,25-fach, ab der fünften doppelt
        public static float Faktor(int folge) => 1 + .25f * Mathf.Clamp(folge - 1, 0, 4);
        public float Wert => e.art switch { ParkArt.Enduro => zeit + strafe, ParkArt.Punkte or ParkArt.Whip => punkte, _ => weite };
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

        /// neu = weiter auf der Linie als die letzte gewertete Landung: Denselben Sprung zweimal zu fahren bringt nichts. whip = Winkel mit Vorzeichen, plus ist rechts. Gibt die kurze Meldung zurück
        public string Landung(Sprung s, bool neu, float whip = 0)
        {
            if (e.art == ParkArt.Whip) return neu && s.zeit >= .5f ? Whip(s, whip) : "";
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
        string Whip(Sprung s, float whip)
        {
            int grad = Grad(s.name);
            if (grad == 0) return "";
            if (s.note < 1) return "Whip nicht sauber gelandet";
            int neu = whip < 0 ? -1 : 1;
            bool andere = seite != 0 && neu != seite;
            seite = neu;
            int dazu = Mathf.RoundToInt(grad * JE_GRAD * (s.note == 2 ? 1.5f : 1) * (andere ? SEITENWECHSEL : 1) / 10) * 10;
            punkte += dazu;
            return $"+{dazu} Punkte" + (andere ? "   Seitenwechsel" : "");
        }
        /// Kunststücke stehen hinter dem Namen des Sprungs: „Sprungwiese 3 · Whip 42° · Superman“
        static float Trick(string name)
        {
            float p = 0;
            if (name.Contains(" · Backflip") || name.Contains(" · Frontflip")) p += 400;
            if (name.Contains(" · Superman")) p += 150;
            return p + 3 * Mathf.Min(Grad(name), 100);
        }
        /// 0 = kein Whip in diesem Sprung
        static int Grad(string name)
        {
            const string WHIP = " · Whip ";
            int ab = name.IndexOf(WHIP, StringComparison.Ordinal);
            if (ab < 0) return 0;
            int grad = 0;
            for (int i = ab + WHIP.Length; i < name.Length && name[i] >= '0' && name[i] <= '9'; i++) grad = grad * 10 + name[i] - '0';
            return grad;
        }
    }

    /// Wacht über Tore, Weg und Abbruch. Ein Aufruf von Schritt() je Rechenschritt, nach Fahrwerk.Schritt.
    /// Fragt nie nach b.s: Das springt an Kreuzungen auf die andere Linie. Es zählen der Ort und der Weg auf der eigenen Linie
    public class ParkRunde
    {
        struct Stelle { public float x, z, si, co, breit; }
        class Tor { public ParkEvent e; public int[] weg, tore; public Stelle an, ab; public Stelle[] stellen; public int start, ziel; public float[] grenzen; }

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
        /// Ein Kontrollpunkt liegt hinter uns. true = getroffen, false = daran vorbei, das kostet Zeit
        public Action<ParkLauf, bool> Kontrolle;

        Tor tor;
        float altX, altZ, abseits, warten, whip;
        /// Stelle auf dem Weg, an der man ist, der weiteste bisher und der letzte mit gewerteter Landung
        int hier, weitester, gewertet, resets;
        bool bekannt, gestuerzt, imZiel;

        public ParkRunde(Strecke T, Fahrwerk b)
        {
            this.T = T;
            this.b = b;
            var da = Array.FindAll(ParkEvents.Alle, e => ParkEvents.LinieVon(T, e) != null);
            tore = Array.ConvertAll(da, e =>
            {
                var weg = ParkEvents.Weg(T, e, out var kontrollen);
                float an = ParkEvents.TorS(T, e), ziel = ParkEvents.ZielS(T, e);
                // Das Ziel ist etwas breiter als das Tor: Wer knapp vorbeirollt, soll nicht umsonst gefahren sein
                return new Tor
                {
                    e = e, weg = weg, tore = kontrollen, grenzen = ParkEvents.Grenzen(T, e),
                    an = Bei(an, 1), ab = Bei(ziel, 4), stellen = Array.ConvertAll(kontrollen, i => Bei(T.pts[weg[i]].s, 2)),
                    start = Array.IndexOf(weg, T.Index(an)), ziel = Array.LastIndexOf(weg, T.Index(ziel)),
                };
            });
        }
        /// mehr = Meter, die man neben der Spur noch durchkommt
        Stelle Bei(float s, float mehr)
        {
            int i = T.Index(s);
            var p = T.pts[i];
            float breit = T.LinieBei(i).Breite + mehr;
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
            lauf = new ParkLauf(t.e, t.grenzen) { tore = t.tore.Length };
            hier = weitester = t.start;
            gewertet = -1;
            abseits = warten = whip = 0;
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
            if (b.boden) whip = 0;
            else if (Mathf.Abs(b.Whip) > Mathf.Abs(whip)) whip = b.Whip;
            float weg = Verfolge(versetzt);
            if (!versetzt && lauf.tor < tor.tore.Length) Pruefe();
            if (!versetzt && b.sturz <= 0 && hier >= tor.ziel - 60 && Kreuzt(tor.ab))
            {
                imZiel = true;
                if (b.boden) Beende();
                return;
            }
            abseits = weg > ParkEvents.ABSEITS ? abseits + Fahrwerk.DT : 0;
            if (abseits > ParkEvents.ABSEITS_ZEIT) Brich("Zu weit von der Line weg");
            else if (lauf.zeit > Mathf.Max(ParkEvents.HOECHSTZEIT, lauf.e.art == ParkArt.Enduro ? lauf.grenzen[0] * 1.5f : 0)) Brich("Die Zeit ist um");
        }
        /// Nächster Kontrollpunkt: durchgefahren oder schon ein gutes Stück dahinter?
        void Pruefe()
        {
            bool getroffen = Kreuzt(tor.stellen[lauf.tor]);
            if (!getroffen && hier < tor.tore[lauf.tor] + 24) return;
            lauf.tor++;
            if (!getroffen) lauf.strafe += ParkEvents.STRAFE;
            Kontrolle?.Invoke(lauf, getroffen);
        }
        /// Wo es weitergeht: Meter bis zum nächsten Kontrollpunkt oder Ziel und Grad nach rechts (minus = links). false = kein Weg mit Kontrollpunkten
        public bool Weiter(out float meter, out float grad)
        {
            meter = grad = 0;
            if (lauf == null || lauf.tore == 0 || imZiel) return false;
            meter = Mathf.Max(0, ((lauf.tor < lauf.tore ? tor.tore[lauf.tor] : tor.ziel) - hier) * Strecke.DS);
            var p = T.pts[tor.weg[Mathf.Min(tor.weg.Length - 1, hier + VORAUS)]];
            grad = Mathf.DeltaAngle(b.yaw * Mathf.Rad2Deg, Mathf.Atan2(p.x - b.x, p.z - b.z) * Mathf.Rad2Deg);
            return true;
        }
        /// So viele Streckenpunkte schaut der Wegweiser voraus (15 m)
        const int VORAUS = 30;
        /// Sucht den nächsten Punkt des Wegs rund um den letzten. Gibt den Abstand zurück
        float Verfolge(bool versetzt)
        {
            var weg = tor.weg;
            int ende = weg.Length - 1, von = versetzt ? 0 : Mathf.Max(0, hier - 60), bis = Mathf.Min(ende, versetzt ? weitester + 20 : hier + 100);
            float best = float.MaxValue;
            for (int i = von; i <= bis; i++)
            {
                float dx = T.pts[weg[i]].x - b.x, dz = T.pts[weg[i]].z - b.z, q = dx * dx + dz * dz;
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
            string text = lauf.Landung(s, hier > gewertet + 8, whip);
            whip = 0;
            if (lauf.punkte > vorher) gewertet = hier;
            return text;
        }
    }
}
