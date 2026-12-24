using System.Collections.Generic;
using UnityEngine;

namespace Sternensprung
{
    /// Spielt die Teilchen-Vorlagen von SternBild ab (Resources/sternensprung/<name>). Fehlt eine, passiert nichts.
    /// Je Vorlage drei Stück im Wechsel, damit im Spiel nichts neu erzeugt wird
    public class Effekte : MonoBehaviour
    {
        const int STUECK = 3;
        sealed class Satz { public GameObject[] o = new GameObject[STUECK]; public ParticleSystem[][] p = new ParticleSystem[STUECK][]; public int dran; }
        static readonly string[] NAMEN = { "staub", "landung", "stampfer", "dash", "stern", "muenze", "checkpoint", "portal", "broesel", "sprung" };
        readonly Dictionary<string, Satz> saetze = new();

        void Awake()
        {
            foreach (var n in NAMEN)
            {
                var vorlage = Resources.Load<GameObject>("sternensprung/" + n);
                if (!vorlage) { Debug.LogWarning("Effekt fehlt: " + n); continue; }
                var s = new Satz();
                for (int i = 0; i < STUECK; i++)
                {
                    // unsichtbar weit unten anlegen: playOnAwake zündet dort einmal und lädt dabei gleich die Shader
                    s.o[i] = Instantiate(vorlage, new Vector3(0, -900, 0), Quaternion.identity, transform);
                    s.p[i] = s.o[i].GetComponentsInChildren<ParticleSystem>(true);
                }
                saetze[n] = s;
            }
        }
        void Zuende(string name, Vector3 ort)
        {
            if (!saetze.TryGetValue(name, out var s)) return;
            int i = s.dran; s.dran = (i + 1) % STUECK;
            s.o[i].transform.position = ort;
            foreach (var p in s.p[i]) { p.Stop(false, ParticleSystemStopBehavior.StopEmitting); p.Play(false); }
        }
        /// Ein Wölkchen beim Laufen
        public void Staub(Vector3 ort)
        {
            if (!saetze.TryGetValue("staub", out var s)) return;
            s.o[0].transform.position = ort;
            foreach (var p in s.p[0]) p.Emit(1);
        }

        /// Ereignisse aus Lauf
        public void Spiele(string was, Vector3 ort, float wert)
        {
            var mitte = ort + Vector3.up * .74f;
            switch (was)
            {
                case "sprung": case "wand": case "doppel": Zuende("sprung", ort); break;
                case "weit": case "salto": Zuende("landung", ort); break;
                case "dash": Zuende("dash", mitte); break;
                case "landen": if (wert > 14) Zuende("landung", ort); else if (wert > 5) Zuende("sprung", ort); break;
                case "stampf": Zuende("stampfer", ort); break;
                case "trampolin": Zuende("landung", ort + Vector3.up * .3f); break;
                case "stern": case "muenze": Zuende(was, ort); break;
                case "checkpoint": Zuende("checkpoint", ort + Vector3.up * 2); break;
                case "stachel": Zuende("dash", mitte); break;
                case "zurueck": Zuende("landung", ort); Zuende("dash", mitte); break;
                case "knacks": Zuende("broesel", ort); break;
                case "ziel": Zuende("portal", ort); break;
                case "rakete": Zuende(wert % 2 < 1 ? "checkpoint" : "stern", ort); break;
            }
        }
    }
}
