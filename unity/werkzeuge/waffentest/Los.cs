// Waffentest ohne Unity: stellt jede Waffe in Hüfte, Visier, Schuss, Nachladen, Repetieren hin und schreibt die Lagen für bilder.cjs.
// dotnet run -c Release -- <Modelle-Ordner> <Daten-Ordner> <aus.json> [waffe[+aufsatz…] …]
// Dazu misst er: Kimme und Korn auf der Bildmitte, Abstand der Hände zum Griffpunkt, längster Sprung einer Hand
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kampf;
using Newtonsoft.Json.Linq;
using UnityEngine;

static class Los
{
    static Vector3 V(JToken t) => t == null ? default : new((float)t[0], (float)t[1], (float)t[2]);
    static Quaternion Q(JToken t) => new((float)t[0], (float)t[1], (float)t[2], (float)t[3]);

    static Anker LiesAnker(JToken a) =>
        new()
        {
            sichtX = (float)a["sichtX"], sichtY = (float)a["sichtY"], zielZ = (float)a["zielZ"],
            muendung = V(a["muendung"]), auswurf = V(a["auswurf"]), laser = V(a["laser"]), kammerachse = V(a["kammerachse"]),
            hatAuswurf = a["auswurf"] != null, hatLaser = a["laser"] != null,
        };

    static Griff[] Griffe(JToken g) =>
        ((JObject)g).Properties().Select(p => new Griff { name = p.Name, ort = V(p.Value["ort"]), dreh = Q(p.Value["dreh"]), haltung = (string)p.Value["haltung"] }).ToArray();

    static WaffenModell Modell(JToken w)
    {
        var teile = new HashSet<string>(w["gruppen"]?.Select(x => (string)x) ?? w["netze"].Select(n => (string)n["gruppe"]));
        Transform T(string n) => teile.Contains(n) ? new Transform() : null;
        return new WaffenModell
        {
            id = (string)w["id"], huefte = V(w["huefte"]), zweihand = (bool)w["zweihand"], linksAn = (string)w["linksAn"],
            anker = LiesAnker(w["anker"]), griffe = Griffe(w["griffe"]), teile = Array.Empty<SichtTeil>(),
            aufsaetze = w["aufsaetze"].Select(a => new AufsatzTeil { id = (string)a["id"], platz = (string)a["platz"], anker = LiesAnker(a["anker"]), griffe = Griffe(a["griffe"]) }).ToArray(),
            magazin = T("mag"), schlitten = T("slide"), verschluss = T("verschluss"), spannhebel = T("spann"), abzug = T("abzug"),
            pumpe = T("pump"), kammer = T("bolt"), rakete = T("rocket"), granate = T("nade"), patrone = T("patrone"),
            deckel = T("deckel"), deckelachse = V(w["deckelachse"]),
        };
    }

    static float[] A(Vector3 v) => new[] { v.x, v.y, v.z };
    static float[] A(Quaternion q) => new[] { q.x, q.y, q.z, q.w };
    static JArray L(EgoRechnung.Lage2 l) => new(A(l.ort).Concat(A(l.dreh)).Select(x => (object)Math.Round(x, 6)).ToArray());

    static void Main(string[] a)
    {
        var daten = JObject.Parse(File.ReadAllText(a[0] + "/waffen.json"));
        var neu = File.Exists(a[0] + "/netze.json") ? JObject.Parse(File.ReadAllText(a[0] + "/netze.json")) : new JObject();
        var werte = JArray.Parse(File.ReadAllText(a[1] + "/waffen.json"));
        var alle = WaffenStand.LiesAufsaetze(File.ReadAllText(a[1] + "/aufsaetze.json"));
        var liste = a.Length > 3 ? a.Skip(3).ToArray() : daten["waffen"].Select(w => (string)w["id"]).ToArray();
        var aus = new JObject();
        foreach (var eintrag in liste)
        {
            var teil = eintrag.Split('+');
            string id = teil[0];
            var w = Environment.GetEnvironmentVariable("ALT") == null && neu["waffen"]?[id] is JObject x ? x : daten["waffen"].First(q => (string)q["id"] == id);
            var j = (JObject)werte.First(q => (string)q["Name"] == id);
            var s = WaffenStand.Rechne(j.ToObject<WaffenWerte>(), j, teil.Skip(1), alle);
            s.w.id = id;
            var m = Modell(w);
            m.Setze(s.an);
            var bilder = new JObject();
            foreach (var (name, lage, dauer) in Szenen(s))
            {
                var r = new EgoRechnung();
                r.Waffe(m, s);
                Vector3 vor = default;
                float sprung = 0;
                int n = (int)(dauer * 60);
                for (int i = 0; i <= n; i++)
                {
                    var l = lage(i / 60f);
                    if (name == "schuss" && i == n - 1) r.Stoss(s.stoss);
                    r.Rechne(l, 1 / 60f);
                    var h = r.handL.ort;
                    if (i > 2) sprung = Mathf.Max(sprung, (h - vor).magnitude);
                    vor = h;
                }
                if (name == "visier")
                {
                    var p = r.ort + r.dreh * new Vector3(m.aktiv.sichtX, m.aktiv.sichtY, .1f);
                    Console.WriteLine($"{eintrag,-26} Visierlinie neben der Mitte: {Math.Abs(p.x) * 1000:0.00} / {Math.Abs(p.y) * 1000:0.00} mm");
                }
                if (sprung > .06f) Console.WriteLine($"{eintrag,-26} {name}: linke Hand springt {sprung * 100:0.0} cm je Bild");
                bilder[name] = new JObject
                {
                    ["waffe"] = L(new EgoRechnung.Lage2 { ort = r.ort, dreh = r.dreh }),
                    ["handL"] = L(r.handL), ["handR"] = L(r.handR), ["aermelL"] = L(r.aermelL), ["aermelR"] = L(r.aermelR),
                    ["ellbogenL"] = new JArray(A(r.ellbogenL)), ["ellbogenR"] = new JArray(A(r.ellbogenR)),
                    ["haltungL"] = r.haltungL, ["haltungR"] = r.haltungR,
                    ["mag"] = L(r.magazin), ["magDa"] = r.magSichtbar, ["patrone"] = L(r.patrone), ["patroneDa"] = r.patroneDa,
                    ["rocketDa"] = r.raketeDa, ["nadeDa"] = r.granateDa, ["rocket"] = L(r.rakete), ["deckel"] = L(r.deckel), ["pumpZ"] = r.pumpeZ, ["slideZ"] = r.schlittenZ, ["verschlussZ"] = r.verschlussZ,
                    ["spannZ"] = r.spannZ, ["boltDreh"] = r.kammerDreh, ["boltZ"] = r.kammerZ, ["achse"] = m.aktiv.kammerachse.y,
                    ["fov"] = name == "visier" ? Mathf.Min(75, s.w.fov) : 75,
                };
            }
            aus[eintrag] = new JObject { ["id"] = id, ["an"] = new JArray(s.an), ["muendung"] = new JArray(A(m.aktiv.muendung)), ["bilder"] = bilder };
        }
        File.WriteAllText(a[2], aus.ToString(Newtonsoft.Json.Formatting.None));
    }

    static IEnumerable<(string, Func<float, EgoLage>, float)> Szenen(WaffenStand s)
    {
        EgoLage Basis(int mun = 5) => new() { munition = mun, boden = true };
        yield return ("huefte", _ => Basis(), 1);
        yield return ("visier", _ => { var l = Basis(); l.zielen = 1; return l; }, 1);
        if (s.w.type == "grenade") yield break;
        yield return ("schuss", _ => Basis(), 1);
        yield return ("rennen", _ => { var l = Basis(); l.rennt = true; return l; }, 1);
        foreach (float p in new[] { .1f, .16f, .28f, .35f, .43f, .5f, .6f, .68f, .73f, .8f, .84f, .92f })
        {
            float ende = p;
            yield return ("laden" + (int)(p * 100 + .5f), t =>
            {
                var l = Basis(0);
                l.laedt = true;
                l.einzeln = s.w.perShell;
                l.lade = Mathf.Min(t / s.w.reload, ende);
                return l;
            }, s.w.perShell ? 1 : s.w.reload * p);
        }
        if (s.w.modes[0] is not ("pump" or "bolt")) yield break;
        float ganz = s.Pause * .9f;
        foreach (float p in new[] { .25f, .5f, .75f })
        {
            float ende = p;
            yield return ("repetieren" + (int)(p * 100), t => { var l = Basis(); l.pumpe = Mathf.Min(t / ganz, ende); return l; }, ganz * p);
        }
    }
}
