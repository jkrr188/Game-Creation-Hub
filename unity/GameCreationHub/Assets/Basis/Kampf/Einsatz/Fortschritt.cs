using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace Kampf
{
    /// Spielstand einer Kampagne: Sterne, Bestwerte, Freischaltungen, Ausrüstung. Liegt als JSON im Benutzerordner.
    /// Freigeschaltet wird immer aus dem Stand berechnet, nie eigens gespeichert (wie src/kit/speicher.js).
    public class Fortschritt
    {
        public class Bestwert { public int sterne, punkte; public float zeit; }
        public class Datei
        {
            public int v = 1, stufe = 1;
            public Dictionary<string, Bestwert> missionen = new();
            public List<string> waffen;
            public Dictionary<string, List<string>> aufsaetze = new();
            public Merkpunkt merkpunkt;
            /// Nur mit Menschen: alle Toten der Kampagne. Wer hier steht, taucht nie wieder auf
            public List<Toter> tote = new();
            public int verschont, gerettet;
        }

        public readonly Kampagne kampagne;
        public Datei stand = new();
        /// null = nur im Speicher (Prüfungen dürfen den Spielstand nie anfassen)
        readonly string pfad;

        public Fortschritt(Kampagne k, bool speichern)
        {
            kampagne = k;
            if (!speichern) return;
            pfad = Path.Combine(Application.persistentDataPath, "kampf-" + k.name + ".json");
            try
            {
                if (File.Exists(pfad)) stand = JsonConvert.DeserializeObject<Datei>(File.ReadAllText(pfad)) ?? new Datei();
            }
            catch (Exception e)
            {
                Debug.LogWarning("Spielstand unlesbar, es geht von vorn los: " + e.Message);
                stand = new Datei();
            }
            stand.missionen ??= new();
            stand.aufsaetze ??= new();
            stand.tote ??= new();
        }

        public void Sichere()
        {
            if (pfad == null) return;
            try
            {
                File.WriteAllText(pfad + ".neu", JsonConvert.SerializeObject(stand, Formatting.Indented));
                if (File.Exists(pfad)) File.Delete(pfad);
                File.Move(pfad + ".neu", pfad);
            }
            catch (Exception e) { Debug.LogWarning("Spielstand nicht gespeichert: " + e.Message); }
        }

        public Bestwert Von(string mission) => stand.missionen.TryGetValue(mission, out var b) ? b : null;
        public int Sterne
        {
            get
            {
                int n = 0;
                foreach (var m in kampagne.missionen) n += Von(m.id)?.sterne ?? 0;
                return n;
            }
        }
        /// Die erste Mission ist immer offen, jede weitere nach der vorigen
        public bool Offen(int nr) => nr == 0 || nr < kampagne.missionen.Length && Von(kampagne.missionen[nr - 1].id) != null;
        public bool Spielbar(int nr) => Offen(nr) && kampagne.klassen.ContainsKey(kampagne.missionen[nr].id);

        public bool Frei(string schluessel)
        {
            if (Array.IndexOf(kampagne.startFrei, schluessel) >= 0) return true;
            foreach (var m in kampagne.missionen) if (Von(m.id) != null && Array.IndexOf(m.schaltetFrei, schluessel) >= 0) return true;
            foreach (var (ab, was) in kampagne.sterneFrei) if (Sterne >= ab && Array.IndexOf(was, schluessel) >= 0) return true;
            return false;
        }
        /// „nach Mission 2“, „ab 9 Sternen“ oder leer
        public string Woher(string schluessel)
        {
            for (int i = 0; i < kampagne.missionen.Length; i++)
                if (Array.IndexOf(kampagne.missionen[i].schaltetFrei, schluessel) >= 0) return "nach Mission " + (i + 1);
            foreach (var (ab, was) in kampagne.sterneFrei) if (Array.IndexOf(was, schluessel) >= 0) return $"ab {ab} Sternen";
            return "";
        }

        /// Trägt ein geschafftes Ergebnis ein und füllt dessen neu und rekord
        public void Melde(Ergebnis e)
        {
            if (!e.geschafft) return;
            var vorher = AlleFreien();
            var alt = Von(e.mission);
            e.rekord = alt != null && e.punkte > alt.punkte;
            stand.missionen[e.mission] = new Bestwert
            {
                sterne = Mathf.Max(alt?.sterne ?? 0, e.sterne),
                punkte = Mathf.Max(alt?.punkte ?? 0, e.punkte),
                zeit = alt == null ? e.zeit : Mathf.Min(alt.zeit, e.zeit),
            };
            if (e.tote != null)
            {   // mit Menschen: Auch wer einen Einsatz wiederholt, hat diese Leute getötet
                foreach (var t in e.tote) t.mission = e.mission;
                stand.tote.AddRange(e.tote);
                stand.verschont += e.verschont;
                stand.gerettet += e.gerettet;
            }
            foreach (string k in AlleFreien()) if (!vorher.Contains(k)) e.neu.Add(k);
            Sichere();
        }
        HashSet<string> AlleFreien()
        {
            var frei = new HashSet<string>(kampagne.startFrei);
            foreach (var m in kampagne.missionen) foreach (string k in m.schaltetFrei) if (Frei(k)) frei.Add(k);
            foreach (var (_, was) in kampagne.sterneFrei) foreach (string k in was) if (Frei(k)) frei.Add(k);
            return frei;
        }
    }

    /// Zwischenstand eines laufenden Einsatzes: Ziele, Ort, Zählwerk
    [System.Serializable]
    public class Merkpunkt
    {
        public string mission;
        public int stufe;
        public Zielkette.Zwischenstand ziele;
        public float x, y, z, yaw;
        public Zaehler zaehler;
        /// Was das Spiel selbst dazu merkt (Straßenrausch: Combo-Punkte und beste Combo)
        public int punkte, beste;

        /// Gehört er zu dieser Mission und zu genau diesen Zielen? Nach einer Änderung der Mission passt ein alter nicht mehr
        public bool Passt(MissionsWerte m) => mission == m.id && Zielkette.Passt(m.id, m.ziele, ziele);
    }
}
