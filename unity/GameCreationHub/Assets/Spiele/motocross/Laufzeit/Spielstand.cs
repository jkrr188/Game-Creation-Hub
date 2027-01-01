using System;
using System.Collections.Generic;
using System.Globalization;

namespace Mx
{
    /// Was das Menü über ein Event im Freeride-Park wissen muss
    public class ParkZeile
    {
        public string id, name, was;
        /// Bestwert als Text · Grenze der Medaille 1…3 als Text, leer = gerade nicht bekannt
        public Func<float, string> Wert = _ => "";
        public Func<int, string> Ziel = _ => "";
    }

    /// Fortschritt der Karriere: Sterne, Punkte und Bestzeit je Event, dazu die Medaillen im Park. Als eine Textzeile gespeichert, wohin entscheidet der Aufrufer
    public class Spielstand
    {
        public class Eintrag { public int sterne, punkte, stufe = -1; public float zeit; }
        /// stufe 0 = keine Medaille, 1 Bronze, 2 Silber, 3 Gold · best = bester Wert, 0 = noch nie im Ziel
        public class Medaille { public int stufe; public float best; }

        /// Kennungen der Park-Events in der Reihenfolge von ParkEvents.Alle
        public static readonly string[] PARK = { "steinbach", "sprungwiese", "talschuss", "kammwhips", "zeitjagd" };
        public static readonly string[] MEDAILLEN = { "Im Ziel", "Bronze", "Silber", "Gold" };
        /// So viele Sterne gibt es in der Karriere. Die Medaillen im Park stehen im Menü daneben für sich
        public static int Hoechstens => Kampagne.Alle.Length * 3;

        readonly Dictionary<string, Eintrag> alle = new();
        readonly Dictionary<string, Medaille> medaillen = new();
        /// Zuletzt gewählte Stufe (0 Rookie, 1 Amateur, 2 Profi)
        public int stufe = 1;

        /// Ist die Strecke im Programm? Ein Event, das niemand fahren kann, hält das nächste nicht zu
        public Func<string, bool> spielbar = _ => true;

        public Eintrag Von(Lauf l) => alle.TryGetValue(l.id, out var e) ? e : new Eintrag();
        public bool Geschafft(Lauf l) => Von(l).sterne > 0;
        /// Offen ist, was von Anfang an frei ist, das erste Event und jedes, dessen Vorgänger geschafft ist
        public bool Offen(Lauf l) => l.frei || Geschafft(l) || Vorgaenger(l) is not { } v || Geschafft(v);
        /// Das Event, das man für dieses schaffen muss. null = keins
        public Lauf Vorgaenger(Lauf l)
        {
            int i = Kampagne.Nummer(l) - 1;
            while (i >= 0 && !spielbar(Kampagne.Alle[i].strecke)) i--;
            return i < 0 ? null : Kampagne.Alle[i];
        }
        /// Nur Karriere. Die Medaillen im Park sperren nichts und öffnen nichts
        public int Sterne { get { int n = 0; foreach (var l in Kampagne.Alle) n += Von(l).sterne; return n; } }
        public int Punkte { get { int n = 0; foreach (var l in Kampagne.Alle) n += Von(l).punkte; return n; } }

        /// Trägt eine geschaffte Fahrt ein. neu = Event zum ersten Mal geschafft, rekord = mehr Punkte als je zuvor
        public (bool neu, bool rekord) Melde(Lauf l, int stufe, Ergebnis e, Wertung w)
        {
            if (!e.geschafft) return (false, false);
            var alt = Von(l);
            bool neu = alt.sterne == 0, rekord = w.punkte > alt.punkte;
            alle[l.id] = new Eintrag
            {
                sterne = Math.Max(alt.sterne, w.sterne),
                punkte = Math.Max(alt.punkte, w.punkte),
                stufe = Math.Max(alt.stufe, stufe),
                // Die Zeit bis zur K.-o.-Entscheidung hängt an den Gegnern und ist keine Bestzeit
                zeit = l.modus == Modus.KO ? 0 : alt.zeit > 0 ? Math.Min(alt.zeit, e.zeit) : e.zeit,
            };
            return (neu, rekord);
        }

        public Medaille Park(string id) => medaillen.TryGetValue(id, out var m) ? m : new Medaille();
        /// Trägt eine beendete Fahrt durch ein Park-Event ein. weniger = der kleinere Wert ist der bessere. true = besser als je zuvor
        public bool MeldePark(string id, int stufe, float wert, bool weniger)
        {
            if (Array.IndexOf(PARK, id) < 0 || wert <= 0 || !float.IsFinite(wert)) return false;
            var alt = Park(id);
            bool rekord = alt.best <= 0 || (weniger ? wert < alt.best : wert > alt.best);
            medaillen[id] = new Medaille { stufe = Math.Max(alt.stufe, Math.Clamp(stufe, 0, 3)), best = rekord ? wert : alt.best };
            return rekord;
        }

        // ---------- Freeride: Ketten und das Abdrücken ----------
        readonly Dictionary<string, int> ketten = new();
        /// Beste Kette auf einer Line (ihr Name) oder im ganzen Park (Kette.PARK). 0 = noch keine
        public int BesteKette(string wo) => ketten.TryGetValue(wo, out int w) ? w : 0;
        public bool MeldeKette(string wo, int wert)
        {
            if (Sauber(wo) == "" || wert <= BesteKette(wo)) return false;
            ketten[wo] = Math.Min(wert, 9999999);
            return true;
        }
        /// So oft hat das Abdrücken schon genau gesessen. Ab GELERNT kommt der Hinweis nie wieder
        public int abgedrueckt;
        public const int GELERNT = 3;

        /// Das Event nach diesem, das gerade offen ist; null = keins mehr
        public Lauf Naechstes(Lauf l, Func<Lauf, bool> spielbar)
        {
            for (int i = Kampagne.Nummer(l) + 1; i < Kampagne.Alle.Length; i++)
                if (Offen(Kampagne.Alle[i]) && spielbar(Kampagne.Alle[i])) return Kampagne.Alle[i];
            return null;
        }

        // ---------- Werkstatt ----------
        readonly Dictionary<string, Aufbau> aufbauten = new(), mitGefahren = new();
        /// Gewähltes Outfit (Kennung aus Outfits), leer = das erste
        public string outfit = "";
        /// Aufbau dieses Bikes. Gibt immer denselben zurück: Änderungen daran werden mitgespeichert
        public Aufbau AufbauVon(Bike b)
        {
            b ??= Bikes.Standard;
            return aufbauten.TryGetValue(b.id, out var a) ? a : aufbauten[b.id] = new Aufbau(b.id);
        }
        /// Womit eine Bestzeit gefahren wurde. wo = Kennung der Strecke oder des Events
        public void MerkeBest(string wo, Aufbau a) { if (!string.IsNullOrEmpty(wo) && a != null) mitGefahren[wo] = a.Kopie(); }
        /// null = unbekannt (Bestzeit von früher)
        public Aufbau BestMit(string wo) => mitGefahren.TryGetValue(wo, out var a) ? a : null;

        // Medaillen stehen als „park:kennung:stufe:best“ dabei. Vier Felder statt fünf: Ältere Fassungen überlesen sie einfach
        const string FASSUNG = "mx1", PARKFELD = "park", AUFBAUFELD = "aufbau", BESTFELD = "mit", OUTFITFELD = "outfit", KETTENFELD = "kette", ABDRUCKFELD = "abdruck";
        public string AlsText()
        {
            var o = new List<string> { FASSUNG, stufe.ToString() };
            foreach (var (id, e) in alle) o.Add(string.Join(":", id, e.sterne, e.punkte, e.stufe, e.zeit.ToString("0.00", CultureInfo.InvariantCulture)));
            foreach (var (id, m) in medaillen) o.Add(string.Join(":", PARKFELD, id, m.stufe, m.best.ToString("0.00", CultureInfo.InvariantCulture)));
            // Zwei und drei Felder: Auch das überlesen ältere Fassungen
            foreach (var a in aufbauten.Values) if (!a.Serie) o.Add(AUFBAUFELD + ":" + a.AlsText());
            foreach (var (wo, a) in mitGefahren) o.Add(string.Join(":", BESTFELD, wo, a.AlsText()));
            if (Sauber(outfit) != "") o.Add(OUTFITFELD + ":" + outfit);
            foreach (var (wo, w) in ketten) o.Add(string.Join(":", KETTENFELD, wo, w));
            if (abgedrueckt > 0) o.Add(ABDRUCKFELD + ":" + abgedrueckt);
            return string.Join(";", o);
        }
        /// Kaputte oder fremde Texte ergeben einen leeren Stand
        public static Spielstand Lies(string text)
        {
            var s = new Spielstand();
            var teile = (text ?? "").Split(';');
            if (teile.Length < 2 || teile[0] != FASSUNG) return s;
            if (int.TryParse(teile[1], out int stufe)) s.stufe = Math.Clamp(stufe, 0, Kampagne.Stufen.Length - 1);
            for (int i = 2; i < teile.Length; i++)
            {
                var f = teile[i].Split(':');
                if (f.Length == 2 && f[0] == AUFBAUFELD) { if (Aufbau.Lies(f[1]) is { } a) s.aufbauten[a.bike] = a; continue; }
                if (f.Length == 3 && f[0] == BESTFELD) { if (Aufbau.Lies(f[2]) is { } a) s.mitGefahren[f[1]] = a; continue; }
                if (f.Length == 2 && f[0] == OUTFITFELD) { s.outfit = Sauber(f[1]); continue; }
                if (f.Length == 3 && f[0] == KETTENFELD) { if (int.TryParse(f[2], out int w)) s.MeldeKette(f[1], w); continue; }
                if (f.Length == 2 && f[0] == ABDRUCKFELD) { if (int.TryParse(f[1], out int n)) s.abgedrueckt = Math.Clamp(n, 0, GELERNT); continue; }
                if (f.Length == 4 && f[0] == PARKFELD) { s.LiesPark(f); continue; }
                if (f.Length != 5 || Kampagne.Finde(f[0]) == null) continue;
                if (!int.TryParse(f[1], out int sterne) || !int.TryParse(f[2], out int punkte) || !int.TryParse(f[3], out int st)) continue;
                if (!float.TryParse(f[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float zeit) || !float.IsFinite(zeit)) continue;
                s.alle[f[0]] = new Eintrag { sterne = Math.Clamp(sterne, 0, 3), punkte = Math.Clamp(punkte, 0, 99999), stufe = Math.Clamp(st, 0, 2), zeit = Math.Max(0, zeit) };
            }
            return s;
        }
        /// Trennzeichen in einer Kennung würden den Spielstand zerlegen
        static string Sauber(string id) => string.IsNullOrEmpty(id) || id.Length > 40 || id.IndexOfAny(new[] { ':', ';', ',' }) >= 0 ? "" : id;
        void LiesPark(string[] f)
        {
            if (Array.IndexOf(PARK, f[1]) < 0 || !int.TryParse(f[2], out int stufe)) return;
            if (!float.TryParse(f[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float best) || !float.IsFinite(best) || best <= 0) return;
            medaillen[f[1]] = new Medaille { stufe = Math.Clamp(stufe, 0, 3), best = Math.Min(best, 99999) };
        }
    }
}
