using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace Kampf
{
    /// Waffenschrank ohne Bild: Was gibt es, was ist frei, was ist dabei? (wie src/kit/foot/schrank.js)
    public class Ausruestung
    {
        public class Aufsatz { public string id, name, platz, hinweis; public string[] passt; public JObject werte; }

        public readonly string[] schrank;
        public readonly int max;
        /// Was der Spieler trägt, in dieser Reihenfolge (Granaten zählen nicht als Waffe)
        public List<string> dabei;
        public readonly Dictionary<string, HashSet<string>> an = new();
        public readonly List<Aufsatz> aufsaetze = new();
        readonly Fortschritt stand;
        readonly JObject werk;

        /// aufsatzText = aufsaetze.json roh: „Name“ (Kennung) und „name“ (Anzeige) unterscheiden sich nur in der Größe des N,
        /// KampfDaten.Aufsaetze wirft beides zusammen
        public Ausruestung(Fortschritt f, JObject loadout, string aufsatzText)
        {
            stand = f;
            werk = loadout;
            schrank = Liste(loadout["schrank"]) ?? KampfDaten.Waffen.Keys.ToArray();
            max = (int?)loadout["max"] ?? 3;
            foreach (JObject a in JArray.Parse(aufsatzText))
                aufsaetze.Add(new Aufsatz { id = Wort(a, "Name"), werte = a, name = Wort(a, "name"), platz = Wort(a, "platz"), hinweis = Wort(a, "hint"), passt = Liste(a["fits"]) ?? Array.Empty<string>() });
            Lade();
        }
        static string[] Liste(JToken t) => t is JArray a ? a.Select(x => (string)x).ToArray() : null;
        static string Wort(JObject a, string k) => (string)a[k] ?? "";
        /// Anzeigename zu einer Aufsatz-Kennung
        public string Aufsatzname(string id) => aufsaetze.Find(a => a.id == id)?.name ?? id;

        void Lade()
        {
            var start = (Liste(werk["weapons"]) ?? new[] { "gewehr", "pistole", "granate" }).ToList();
            var gemerkt = stand.stand.waffen?.Where(w => schrank.Contains(w) && Frei(w)).ToList();
            // Ist in der gespeicherten Auswahl keine richtige Waffe mehr, gilt die Startausrüstung
            dabei = gemerkt != null && gemerkt.Any(w => !Wurf(w)) ? gemerkt : start;
            an.Clear();
            foreach (string w in schrank)
            {
                var l = new HashSet<string>();
                if (stand.stand.aufsaetze.TryGetValue(w, out var alt)) foreach (string a in alt) l.Add(a);
                else if (werk[w] is JObject o) foreach (var p in o.Properties()) if (p.Value.Type == JTokenType.Boolean && (bool)p.Value) l.Add(p.Name);
                if (w == "scharfschuetze" && !stand.stand.aufsaetze.ContainsKey(w)) l.Add("zielfernrohr"); // ab Werk
                l.RemoveWhere(a => !AufsatzFrei(a));
                an[w] = l;
            }
        }
        public static bool Wurf(string w) => KampfDaten.Waffen.TryGetValue(w, out var x) && x.type == "grenade";
        public bool Frei(string w) => stand.Frei("waffe:" + w);
        public bool AufsatzFrei(string a) => stand.Frei("aufsatz:" + a);
        public string Woher(string schluessel) => stand.Woher(schluessel);
        public IEnumerable<Aufsatz> Fuer(string waffe) => aufsaetze.Where(a => a.passt.Contains(waffe));

        /// Nehmen oder weglegen. Voll? Dann weicht die Waffe, die am längsten dabei ist
        public void Packe(string w)
        {
            if (!Frei(w)) return;
            if (dabei.Contains(w))
            {
                if (!Wurf(w) && dabei.Count(x => !Wurf(x)) == 1) return; // eine Waffe bleibt immer
                dabei.Remove(w);
            }
            else
            {
                if (!Wurf(w) && dabei.Count(x => !Wurf(x)) >= max) dabei.Remove(dabei.First(x => !Wurf(x)));
                // Granaten stehen hinten
                int hier = Wurf(w) ? dabei.Count : dabei.FindIndex(Wurf);
                dabei.Insert(hier < 0 ? dabei.Count : hier, w);
            }
            Merke();
        }
        /// Aufsatz an- oder abbauen; am selben Platz sitzt immer nur einer. Gibt die geänderten Aufsätze zurück
        public List<(string aufsatz, bool an)> Schalte(string waffe, string aufsatz)
        {
            var folge = new List<(string, bool)>();
            var a = aufsaetze.Find(x => x.id == aufsatz);
            if (a == null || !AufsatzFrei(aufsatz) || !a.passt.Contains(waffe)) return folge;
            var l = an[waffe];
            if (l.Remove(aufsatz)) folge.Add((aufsatz, false));
            else
            {
                foreach (var b in Fuer(waffe)) if (b.platz == a.platz && l.Remove(b.id)) folge.Add((b.id, false));
                l.Add(aufsatz);
                folge.Add((aufsatz, true));
            }
            Merke();
            return folge;
        }
        void Merke()
        {
            stand.stand.waffen = dabei.ToList();
            foreach (var (w, l) in an) if (Frei(w)) stand.stand.aufsaetze[w] = l.ToList();
            stand.Sichere();
        }

        /// Wert einer Waffe mit ihren Aufsätzen (dmg, range, mag, reload, ads, kick). ohne = nackte Waffe
        public float Wert(string waffe, string feld, bool ohne = false)
        {
            var w = KampfDaten.Waffen[waffe];
            float v = feld switch
            {
                "dmg" => w.dmg * w.pellets, "rpm" => w.rpm, "range" => w.range, "mag" => w.mag, "reload" => w.reload,
                "ads" => w.ads, "kick" => w.kick is { Length: > 0 } ? w.kick[0] : 0, _ => 0,
            };
            if (ohne) return v;
            foreach (var a in aufsaetze)
                if (an[waffe].Contains(a.id) && a.werte[feld] is JValue { Type: JTokenType.Float or JTokenType.Integer } f) v *= (float)f;
            return v;
        }
    }
}
