using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Kampf
{
    /// Ein Ziel aus missionen.json. Typen: ausschalten · erreichen · benutzen · halten · begleiten · zeit · sammeln (wie src/kit/mission.js)
    public class ZielWerte
    {
        public string id, typ, tag, ort, marke, text, wer, dann;
        public float r, dauer, maxDraussen, frist, sek;
        public int anzahl;
        public bool checkpoint, optional, parallel, abbruchBeiTreffer;
    }

    public class SollWerte { public float zeit = 200, punkte = 2000; }

    /// Eine Mission aus missionen.json: Texte, Ziele, Sollwerte. Was in der Welt passiert, steht in der Klasse Mission
    public class MissionsWerte
    {
        public string id, name, ort = "", text = "", epilog;
        public SollWerte par = new();
        public string[] schaltetFrei = Array.Empty<string>();
        public JObject welt;
        public ZielWerte[] ziele = Array.Empty<ZielWerte>();
    }

    /// Was eine Kampagne ausmacht: Reihenfolge, Startausrüstung, Belohnungen für Sterne
    public class Kampagne
    {
        /// Name des Spielstands (kampf-<name>.json)
        public string name = "kampf";
        public string titel = "";
        public string[] startFrei = Array.Empty<string>();
        public (int ab, string[] was)[] sterneFrei = Array.Empty<(int, string[])>();
        public MissionsWerte[] missionen = Array.Empty<MissionsWerte>();
        /// Missionen, die es in Unity schon gibt: Kennung → Klasse. Eine neue Mission ist eine Klasse und eine Zeile hier
        public Dictionary<string, Func<Mission>> klassen = new();
    }
}
