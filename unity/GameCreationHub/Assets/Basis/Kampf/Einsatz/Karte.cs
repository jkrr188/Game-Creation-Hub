using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Kampf
{
    /// Die Straßen, Autos und Deckungen einer Mission aus ihrer JSON-Datei (Gegenstück zu games/haeuserkampf/orte.js).
    /// Beantwortet: Wo läuft der Einsatz? Ist dort Platz? Wo steht jemand gut?
    public class Karte
    {
        public struct Abschnitt { public float x, z0, z1; public Vector3 Mitte => new(x, 0, (z0 + z1) / 2); }
        struct Kasten { public float x, z, yaw, halbB, halbL; }
        /// Gegner-Plätze, die der Browser-Einsatz berechnet hat
        public struct Platz { public string typ, gruppe; public Vector3 ort; public float yaw; public bool wartet, jagt; }

        public readonly Vector3 start;
        public readonly float startYaw;
        public readonly Bounds grenze;
        public readonly List<Platz> gegner = new();
        /// Mittellinien der Straßen: Nord–Süd (x fest) und Ost–West (z fest)
        public readonly float[] laengs, quer;
        public readonly float halb = 5.5f;
        readonly List<Kasten> hindernisse = new();
        readonly List<Vector2> autos = new();
        readonly JObject d;

        public Karte(string json)
        {
            d = JObject.Parse(json);
            start = V(d["start"]["ort"]);
            startYaw = (float)d["start"]["yaw"];
            grenze.SetMinMax(V(d["grenze"]["min"]), V(d["grenze"]["max"]) + Vector3.up * 30);
            foreach (var a in d["autos"])
            {
                hindernisse.Add(K(a["ort"], (float)a["yaw"], (float)a["breite"], (float)a["laenge"]));
                autos.Add(new Vector2((float)a["ort"][0], (float)a["ort"][2]));
            }
            foreach (var a in d["deckung"]) hindernisse.Add(K(a["ort"], (float)a["yaw"], (float)a["breite"], (float)a["tiefe"]));
            foreach (var a in d["szenen"]) Sperre(a);
            foreach (var g in d["gegner"])
                gegner.Add(new Platz
                {
                    typ = (string)g["typ"], gruppe = (string)g["gruppe"], ort = V(g["ort"]), yaw = (float?)g["yaw"] ?? 0,
                    wartet = (bool)g["wartet"], jagt = (bool)g["jagt"],
                });
            var s = d["strassen"].ToList();
            laengs = s.Where(q => Laengs(q)).Select(q => (float)q["von"][0]).Distinct().OrderBy(x => x).ToArray();
            quer = s.Where(q => !Laengs(q)).Select(q => (float)q["von"][2]).Distinct().OrderBy(x => x).ToArray();
        }
        static Vector3 V(JToken t) => new((float)t[0], (float)t[1], (float)t[2]);
        static bool Laengs(JToken s) => Mathf.Abs((float)s["von"][0] - (float)s["bis"][0]) < .1f;
        static Kasten K(JToken ort, float yaw, float b, float l) =>
            new() { x = (float)ort[0], z = (float)ort[2], yaw = yaw * Mathf.Deg2Rad, halbB = b / 2, halbL = l / 2 };

        /// Platz, den eine besondere Stelle belegt (Breite quer, Tiefe längs, im Raum der Stelle)
        void Sperre(JToken a)
        {
            float yaw = (float?)a["yaw"] ?? 0;
            void Block(float x, float z, float b, float t)
            {
                var p = V(a["ort"]) + Quaternion.Euler(0, yaw, 0) * new Vector3(x, 0, z);
                hindernisse.Add(new Kasten { x = p.x, z = p.z, yaw = yaw * Mathf.Deg2Rad, halbB = b / 2, halbL = t / 2 });
            }
            switch ((string)a["art"])
            {
                case "bus": Block(0, 0, 10.6f, 2.8f); break;
                case "turm": Block(0, 0, 6, 6); break;
                case "wand": Block(0, .3f, 7.2f, 1.4f); break;
                case "sprecher": Block(0, 0, 1.6f, 1.6f); Block(0, 3, 4.2f, 2.8f); Block(-2.6f, .2f, 2.4f, .8f); Block(1.7f, .3f, 1.2f, 1.5f); break;
                case "posten": Block(4.3f, -.2f, 2.2f, 2.4f); Block(1, .25f, 4.2f, .5f); Block(-4, .2f, 2.5f, .7f); Block(-3.8f, -3.6f, 2, 4.6f); break;
                case "streife": Block(0, 0, 1.9f, 4.6f); break;
                case "flutlicht": Block(0, 0, 1.3f, 1.9f); break;
                case "barrikade" when a["breite"] != null: Block(0, 0, (float)a["breite"] + .4f, 2); break;
                default: Block(0, 0, 5.5f, 4.5f); break;
            }
        }

        /// Ort aus der Datei: erst die benannten Plätze („orte“), dann die Ziele. null, wenn die Mission ihn selbst festlegt
        public Vector3? Ziel(string id)
        {
            if (d["orte"]?[id]?["p"] is JArray p) return V(p);
            if (d["ziele"] is JArray ziele)
                foreach (var z in ziele)
                    if ((string)z["id"] == id && z["ort"] is JArray ort) return V(ort);
            return null;
        }
        /// Umkreis und Blickrichtung eines benannten Platzes
        public float Radius(string id, float sonst = 4) => (float?)d["orte"]?[id]?["r"] ?? sonst;
        public float Richtung(string id) => (float?)d["orte"]?[id]?["yaw"] ?? 0;

        /// Abschnitte einer Längsstraße von Süd nach Nord
        public List<Abschnitt> Abschnitte(float x)
        {
            var l = new List<Abschnitt>();
            foreach (var s in d["strassen"])
            {
                if (!Laengs(s) || Mathf.Abs((float)s["von"][0] - x) > .5f) continue;
                float a = (float)s["von"][2], b = (float)s["bis"][2];
                l.Add(new Abschnitt { x = (float)s["von"][0], z0 = Mathf.Min(a, b), z1 = Mathf.Max(a, b) });
            }
            l.Sort((a, b) => a.z0.CompareTo(b.z0));
            return l;
        }

        /// Kein Auto und keine Sperre im Umkreis (rand = Abstand in Metern)
        public bool Frei(float x, float z, float rand = .55f)
        {
            foreach (var h in hindernisse)
            {
                float dx = x - h.x, dz = z - h.z, c = Mathf.Cos(h.yaw), s = Mathf.Sin(h.yaw);
                if (Mathf.Abs(dx * c - dz * s) <= h.halbB + rand && Mathf.Abs(dx * s + dz * c) <= h.halbL + rand) return false;
            }
            return true;
        }
        /// Abstand zum nächsten Auto; vor dem Auto (vom Spieler aus im Süden) zählt es als 2 m weiter weg
        public float Autodeckung(float x, float z)
        {
            float best = 6;
            foreach (var a in autos) best = Mathf.Min(best, Vector2.Distance(a, new Vector2(x, z)) + (z > a.y ? 0 : 2));
            return best;
        }

        /// Freier Platz auf der Straße dicht hinter einem Auto, mit Abstand zu allen in da. von/bis = Anteil des Abschnitts
        public Vector3? Deckungsplatz(System.Random zufall, Abschnitt a, float von, float bis, List<Vector3> da)
        {
            Vector3? best = null;
            float note = float.NegativeInfinity;
            for (int i = 0; i < 40; i++)
            {
                float x = a.x + ((float)zufall.NextDouble() - .5f) * 9, z = Mathf.Lerp(a.z0, a.z1, Mathf.Lerp(von, bis, (float)zufall.NextDouble()));
                if (!Frei(x, z)) continue;
                float abstand = 5;
                foreach (var p in da) abstand = Mathf.Min(abstand, Vector2.Distance(new Vector2(p.x, p.z), new Vector2(x, z)));
                float n = -Autodeckung(x, z) + abstand * 1.3f;
                if (n <= note) continue;
                note = n;
                best = new Vector3(x, 0, z);
            }
            return best;
        }
    }
}
