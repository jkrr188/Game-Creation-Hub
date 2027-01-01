using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace Kampf
{
    /// Sitzt einmal in der Szene, vom Szenenbau mit den JSON-Dateien gefüllt
    [DefaultExecutionOrder(-1000)]
    public class KampfDaten : MonoBehaviour
    {
        public TextAsset waffen, aufsaetze, gegner, spieler, missionen, strasse;
        /// Nur gefüllt, wenn das Spiel seinen Gegnern Namen und Folgen gibt (Häuserkampf); sonst bleibt alles wie bisher
        public TextAsset menschen;
        public static MenschenWerte Menschen;
        public static Dictionary<string, WaffenWerte> Waffen; public static Dictionary<string, AufsatzWerte> Aufsaetze; public static GegnerWerte GegnerW; public static Dictionary<string, GegnerTyp> Typen; public static SpielerWerte SpielerW; public static KampfDaten eins;
        public static Stufe Stufe => GegnerW.stufen[Mathf.Clamp(Lage.stufe, 0, GegnerW.stufen.Length - 1)];
        void Awake()
        {
            eins = this; Lage.Leeren(); Waffen = Liste<WaffenWerte>(waffen, w => w.id); Aufsaetze = Liste<AufsatzWerte>(aufsaetze, a => a.id); GegnerW = JsonConvert.DeserializeObject<GegnerWerte>(gegner.text); Typen = new(); foreach (var t in GegnerW.typen) Typen[t.id] = t; SpielerW = JsonConvert.DeserializeObject<SpielerWerte>(spieler.text);
            Menschen = menschen ? JsonConvert.DeserializeObject<MenschenWerte>(menschen.text) : null;
        }
        static Dictionary<string, T> Liste<T>(TextAsset t, Func<T, string> k) { var d = new Dictionary<string, T>(); foreach (var x in JsonConvert.DeserializeObject<T[]>(t.text)) d[k(x)] = x; return d; }
    }
}
