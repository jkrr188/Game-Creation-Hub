using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Kampf
{
    /// Wo Trupps stehen und herkommen: Kreuzungen, freie Plätze um einen Punkt, Posten (Gegenstück zu games/haeuserkampf/orte.js).
    /// Fehlt etwas im Viertel, gibt es immer einen Ersatz, damit keine Mission hängen bleibt
    public static class Plaetze
    {
        public static float Flach(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        /// Blick von a nach b in Grad, 0 = Norden
        public static float Blick(Vector3 a, Vector3 b) => Mathf.Atan2(b.x - a.x, b.z - a.z) * Mathf.Rad2Deg;

        public static int Gegnerzahl()
        {
            int n = 0;
            foreach (var g in Lage.gegner) if (g && g.Lebt) n++;
            return n;
        }
        /// Nachrücker für Wellen: zählt alle lebenden Gegner, stellt über den Einsatz auf und nimmt nur verdeckte Plätze
        public static Nachrueck Nachrueck(Einsatz m, int max = 12) => new(Gegnerzahl, a => m.Stelle(a), m.Zufall, max) { geeignet = Verdeckt };

        /// Ist der Platz weit genug weg und vom Spieler nicht zu sehen?
        public static bool Verdeckt(Vector3 p) => Verdeckt(p, 18);
        public static bool Verdeckt(Vector3 p, float abstand)
        {
            var s = Lage.spieler;
            if (s == null) return true;
            if (Vector3.Distance(p, s.Koerper.position) < abstand) return false;
            return Physics.Linecast(p + Vector3.up * 1.6f, s.Auge, Ebene.WELT, QueryTriggerInteraction.Ignore);
        }

        /// Alle Kreuzungen, die mittlere zuerst
        public static List<Vector3> Kreuzungen(Karte k)
        {
            var l = new List<Vector3>();
            foreach (float x in k.laengs) foreach (float z in k.quer) l.Add(new Vector3(x, 0, z));
            var m = new Vector3(k.grenze.center.x, 0, k.grenze.center.z);
            if (l.Count == 0) l.Add(m);
            l.Sort((a, b) => Flach(a, m).CompareTo(Flach(b, m)));
            return l;
        }
        public static List<Vector3> NachAbstand(List<Vector3> plaetze, Vector3 zu)
        {
            var l = new List<Vector3>(plaetze);
            l.Sort((a, b) => Flach(a, zu).CompareTo(Flach(b, zu)));
            return l;
        }

        /// Merkort aus der Straßendatei anlegen; fehlt er dort, gilt der Ersatz
        public static Vector3 Merke(Einsatz m, string name, float r, Vector3 ersatz)
        {
            var da = m.Karte.Ziel(name) ?? AusDatei(name);
            if (da == null) Debug.LogWarning("EINSATZ: Ort „" + name + "“ fehlt in der Straßendatei, Ersatzplatz " + ersatz);
            m.Merkort(name, da ?? ersatz, r);
            return m.OrtVon(name) ?? ersatz;
        }

        static Vector3? AusDatei(string name)
        {
            if (!KampfDaten.eins || !KampfDaten.eins.strasse) return null;
            var p = JObject.Parse(KampfDaten.eins.strasse.text)["orte"]?[name]?["p"];
            return p == null ? null : new Vector3((float)p[0], (float)p[1], (float)p[2]);
        }

        public struct Ding { public Vector3 ort; public float yaw; }
        /// Dinge der Mission aus der Straßendatei („zuender“, „munition“, „funkgeraet“)
        public static List<Ding> Dinge(string art)
        {
            var l = new List<Ding>();
            if (!KampfDaten.eins || !KampfDaten.eins.strasse) return l;
            if (JObject.Parse(KampfDaten.eins.strasse.text)["dinge"] is not JArray dinge) return l;
            foreach (var d in dinge)
                if ((string)d["art"] == art)
                    l.Add(new Ding { ort = new Vector3((float)d["ort"][0], (float)d["ort"][1], (float)d["ort"][2]), yaw = (float?)d["yaw"] ?? 0 });
            return l;
        }
        /// Plätze einer Gruppe aus der Straßendatei
        public static List<Vector3> Gruppe(Einsatz m, string gruppe)
        {
            var l = new List<Vector3>();
            foreach (var g in m.Karte.gegner) if (g.gruppe == gruppe) l.Add(g.ort);
            return l;
        }

        static float Z(Einsatz m) => (float)m.Zufall.NextDouble();
        static Vector3 Drinnen(Karte k, float x, float z, float rand = 5) =>
            new(Mathf.Clamp(x, k.grenze.min.x + rand, k.grenze.max.x - rand), 0, Mathf.Clamp(z, k.grenze.min.z + rand, k.grenze.max.z - rand));

        /// Freie Plätze im Quadrat um einen Punkt (Breite × Tiefe in m); gut = weitere Bedingung
        public static List<Vector3> Um(Einsatz m, Vector3 um, float breite, float tiefe, int versuche, Func<Vector3, bool> gut = null)
        {
            var l = new List<Vector3>();
            for (int t = 0; t < versuche; t++)
            {
                var p = Drinnen(m.Karte, um.x + (Z(m) - .5f) * breite, um.z + (Z(m) - .5f) * tiefe);
                if (m.Karte.Frei(p.x, p.z) && (gut == null || gut(p))) l.Add(p);
            }
            return l;
        }

        /// Stellt Posten: zuerst die Plätze dieser Gruppe aus der Straßendatei, dann freie Plätze rund um den Punkt.
        /// zahl = fertige Kopfzahl (M.Staerke schon gerechnet). Gibt zurück, wie viele stehen
        public static int Posten(Einsatz m, string gruppe, Vector3 um, int zahl, float radius, Func<int, string> typ, float? yaw = null, Vector3? blickZu = null)
        {
            var fest = m.Karte.gegner.FindAll(g => g.gruppe == gruppe);
            var da = new List<Vector3>();
            int n = 0;
            for (int i = 0; i < zahl; i++)
            {
                var a = new Aufstellung { typ = typ(i), halten = true, trupp = gruppe, tag = gruppe };
                if (i < fest.Count)
                {
                    a.typ = fest[i].typ;
                    a.ort = fest[i].ort;
                    a.yaw = fest[i].yaw;
                }
                else a.ort = Freier(m, um, radius, da);
                // 0 heißt in der Straßendatei „ohne feste Richtung“: Er schaut nach blickZu, sonst vom Punkt nach außen
                if (a.yaw == 0) a.yaw = yaw ?? (blickZu is { } zu ? Blick(a.ort, zu) : Blick(um, a.ort)) + (Z(m) - .5f) * 60;
                da.Add(a.ort);
                if (m.Stelle(a)) n++;
            }
            return n;
        }
        static Vector3 Freier(Einsatz m, Vector3 um, float radius, List<Vector3> da)
        {
            var best = um;
            float wert = float.NegativeInfinity;
            for (int t = 0; t < 30; t++)
            {
                float w = Z(m) * Mathf.PI * 2, r = 1.5f + Z(m) * (radius - 1.5f);
                var p = Drinnen(m.Karte, um.x + Mathf.Cos(w) * r, um.z + Mathf.Sin(w) * r, 4);
                p.y = um.y;
                if (!m.Karte.Frei(p.x, p.z)) continue;
                float s = 6;
                foreach (var q in da) s = Mathf.Min(s, Flach(p, q));
                if (s > wert) { wert = s; best = p; }
            }
            return best;
        }

        /// Trupp, der weiß, wo der Spieler ist. Kommt von verdeckten Plätzen aus der Liste
        public static int Trupp(Einsatz m, string name, IList<Vector3> plaetze, int zahl, Func<int, string> typ)
        {
            if (plaetze == null || plaetze.Count == 0) return 0;
            int n = 0;
            for (int i = 0; i < zahl; i++)
            {
                var p = plaetze[m.Zufall.Next(plaetze.Count)];
                for (int t = 0; t < 12 && !Verdeckt(p); t++) p = plaetze[m.Zufall.Next(plaetze.Count)];
                var ziel = Lage.spieler?.Koerper.position ?? p;
                if (m.Stelle(new Aufstellung { typ = typ(i), ort = p, yaw = Blick(p, ziel), alarm = true, jagt = true, trupp = name, tag = name })) n++;
            }
            return n;
        }
    }
}
