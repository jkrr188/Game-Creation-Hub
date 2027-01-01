using System;
using System.Collections.Generic;

namespace Kampf
{
    /// Wer in der Uniform steckt. Aus menschen.json gezogen, in einer Kampagne nie zweimal
    public class Person
    {
        public string vorname = "", nachname = "";
        public int alter;
        /// Ein Satz, der bleibt: „Wollte im März kündigen.“
        public string satz = "";
        /// Wer auf seinem Handy anruft („Mama“), leer = niemand
        public string anruf = "";
        public string Name => vorname + " " + nachname;
    }

    /// Ein Getöteter in Spielstand und Ergebnis
    [Serializable]
    public class Toter
    {
        public string name = "", satz = "", mission = "";
        public int alter;
        /// Er hatte die Waffe schon weggeworfen · er lag verwundet am Boden
        public bool ergeben, wehrlos;
    }

    /// menschen.json. Alle Listen sind Texte, {name} wird durch einen Vornamen ersetzt
    public class MenschenWerte
    {
        public string[] vornamen = Array.Empty<string>(), nachnamen = Array.Empty<string>(), saetze = Array.Empty<string>(), anrufe = Array.Empty<string>();
        /// Bestimmte Leute nach Marke (Aufstellung.tag), z. B. „offizier1“: Kommandant Varga
        public Dictionary<string, Person> feste = new();
        /// Gespräche der Streifen, bevor sie den Spieler bemerken
        public string[] plausch = Array.Empty<string>();
        /// Ruf um einen Gefallenen, mit {name}
        public string[] trauer = Array.Empty<string>();
        /// Beim Aufgeben · wenn der Spieler danach auf ihn zielt
        public string[] aufgeben = Array.Empty<string>(), flehen = Array.Empty<string>();
        /// Letzte, geflüsterte Worte eines Verwundeten · wenn der Spieler ihn verbindet
        public string[] sterben = Array.Empty<string>(), danke = Array.Empty<string>();
        /// Funk, nachdem der Spieler einen Wehrlosen getötet hat (der Reihe nach, danach Schweigen)
        public Spruch[] vorwurf = Array.Empty<Spruch>();
        /// ohne = Missionen, in denen der Sprecher nicht am Funk ist
        public struct Spruch { public string wer, text; public string[] ohne; }

        /// Zieht jemanden, den es noch nicht gab. vergeben = schon benutzte Namen und Sätze, wird ergänzt
        public Person Ziehe(Random z, HashSet<string> vergeben, string tag = null)
        {
            if (tag != null && feste.TryGetValue(tag, out var fest)) return fest;
            string Hol(string[] l) => l.Length == 0 ? "" : l[z.Next(l.Length)];
            var p = new Person { alter = 19 + (int)(z.NextDouble() * z.NextDouble() * 34), anruf = Hol(anrufe) };
            for (int i = 0; i < 40; i++) { p.vorname = Hol(vornamen); p.nachname = Hol(nachnamen); if (vergeben.Add(p.Name)) break; }
            for (int i = 0; i < 40; i++) { p.satz = Hol(saetze); if (vergeben.Add(p.satz)) break; }
            return p;
        }
    }
}
