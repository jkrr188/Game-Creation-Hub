using System;
using System.Collections.Generic;
using System.Globalization;

namespace Mx
{
    /// Fortschritt der Karriere: Sterne, Punkte und Bestzeit je Event. Als eine Textzeile gespeichert, wohin entscheidet der Aufrufer
    public class Spielstand
    {
        public class Eintrag { public int sterne, punkte, stufe = -1; public float zeit; }

        readonly Dictionary<string, Eintrag> alle = new();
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

        /// Das Event nach diesem, das gerade offen ist; null = keins mehr
        public Lauf Naechstes(Lauf l, Func<Lauf, bool> spielbar)
        {
            for (int i = Kampagne.Nummer(l) + 1; i < Kampagne.Alle.Length; i++)
                if (Offen(Kampagne.Alle[i]) && spielbar(Kampagne.Alle[i])) return Kampagne.Alle[i];
            return null;
        }

        const string FASSUNG = "mx1";
        public string AlsText()
        {
            var o = new List<string> { FASSUNG, stufe.ToString() };
            foreach (var (id, e) in alle) o.Add(string.Join(":", id, e.sterne, e.punkte, e.stufe, e.zeit.ToString("0.00", CultureInfo.InvariantCulture)));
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
                if (f.Length != 5 || Kampagne.Finde(f[0]) == null) continue;
                if (!int.TryParse(f[1], out int sterne) || !int.TryParse(f[2], out int punkte) || !int.TryParse(f[3], out int st)) continue;
                if (!float.TryParse(f[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float zeit) || !float.IsFinite(zeit)) continue;
                s.alle[f[0]] = new Eintrag { sterne = Math.Clamp(sterne, 0, 3), punkte = Math.Clamp(punkte, 0, 99999), stufe = Math.Clamp(st, 0, 2), zeit = Math.Max(0, zeit) };
            }
            return s;
        }
    }
}
