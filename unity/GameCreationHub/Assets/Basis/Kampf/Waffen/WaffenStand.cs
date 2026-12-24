using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Kampf
{
    /// Fertige Werte einer Waffe samt Aufsätzen (wie weaponStats() im Browser). Je Einbauplatz wirkt nur ein Aufsatz
    public class WaffenStand
    {
        public WaffenWerte w;

        /// Werte, die nicht im Vertrag stehen: Lärm, Mündungsfeuer, Schaden an Autos, Stoß im Bild, Raketentempo
        public float laut = 1,
            feuer = 1,
            auto = 1,
            stoss = .55f,
            tempo;
        public bool fernrohr,
            laser,
            leise;
        public readonly List<string> an = new();
        public float Pause => 60f / Mathf.Max(1, w.rpm);

        /// Schrot, Rakete oder schweres Kaliber: mehr Rauch, Licht und Stoß
        public bool Gross => w.pellets > 1 || w.type == "rocket" || w.dmg >= 50;

        public static WaffenStand Rechne(WaffenWerte roh, JObject rohJson, IEnumerable<string> gewaehlt, IDictionary<string, AufsatzWerte> alle)
        {
            var s = new WaffenStand { w = Kopie(roh) };
            s.w.kick = roh.kick is { Length: > 1 } ? new[] { roh.kick[0], roh.kick[1] } : new float[2];
            s.auto = (float?)rohJson?["car"] ?? 1;
            s.stoss = (float?)rohJson?["push"] ?? Stoss(roh);
            s.tempo = (float?)rohJson?["speed"] ?? 48;
            var plaetze = new HashSet<string>();
            var liste = gewaehlt == null ? new List<string>() : gewaehlt.ToList();
            foreach (var (id, a) in alle) // Reihenfolge der Tabelle entscheidet, welcher Aufsatz den Platz bekommt
            {
                if (!liste.Contains(id) || !Passt(a, roh.id) || !plaetze.Add((string)a.rest["platz"]))
                    continue;
                s.an.Add(id);
                float F(string k) => a.rest.TryGetValue(k, out var v) ? (float)v : 1;
                s.w.dmg *= F("dmg");
                s.w.range *= F("range");
                s.w.adsTime *= F("adsTime");
                s.w.ads *= F("ads");
                s.w.spread *= F("spread");
                s.w.reload *= F("reload");
                s.w.mobility *= F("mobility");
                s.w.kick[0] *= F("kick");
                s.w.kick[1] *= F("kick");
                s.w.mag = Mathf.RoundToInt(s.w.mag * F("mag"));
                if (a.rest.ContainsKey("fov"))
                    s.w.fov = Mathf.Max(8, s.w.fov * F("fov"));
                s.laut *= F("loud");
                s.feuer *= F("flash");
                s.auto *= F("car");
            }
            s.w.kick[0] *= roh.recoil;
            s.w.kick[1] *= roh.recoil;
            s.fernrohr = s.an.Contains("zielfernrohr");
            s.laser = s.an.Contains("laser");
            s.leise = s.laut < .6f;
            return s;
        }

        /// Eigener Leser: Im Vertrag landet „name“ (Anzeigename) auch im Feld für „Name“ (Kennung), weil Newtonsoft Groß/Klein nicht trennt
        public static Dictionary<string, AufsatzWerte> LiesAufsaetze(string json)
        {
            var d = new Dictionary<string, AufsatzWerte>();
            foreach (JObject o in JArray.Parse(json))
            {
                var a = new AufsatzWerte { id = (string)o["Name"], rest = new Dictionary<string, JToken>() };
                foreach (var p in o.Properties())
                    a.rest[p.Name] = p.Value;
                d[a.id] = a;
            }
            return d;
        }

        public static bool Passt(AufsatzWerte a, string waffe) => a.rest.TryGetValue("fits", out var f) && f.Any(x => (string)x == waffe);

        public static string Platz(AufsatzWerte a) => a.rest.TryGetValue("platz", out var p) ? (string)p : "";

        /// Ab Werk montiert, solange der Platz frei ist
        public static IEnumerable<string> Werk(string waffe) => waffe == "scharfschuetze" ? new[] { "zielfernrohr" } : System.Array.Empty<string>();

        static float Stoss(WaffenWerte w) =>
            w.type == "rocket" ? 1.4f
            : w.pellets > 1 ? 1.2f
            : w.id == "scharfschuetze" ? 1.4f
            : .55f;

        public static WaffenWerte Kopie(WaffenWerte w) => JsonConvert.DeserializeObject<WaffenWerte>(JsonConvert.SerializeObject(w));
    }
}
