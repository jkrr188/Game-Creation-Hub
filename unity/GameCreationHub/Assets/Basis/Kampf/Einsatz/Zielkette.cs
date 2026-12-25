using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kampf
{
    /// Arbeitet die Ziele einer Mission der Reihe nach ab (Gegenstück zu createMission in src/kit/mission.js).
    /// Kennt keine Szene: Alles über die Welt fragt sie bei IWelt nach, Zeit läuft nur über Tick. Dadurch ohne Unity prüfbar.
    public class Zielkette
    {
        public interface IWelt
        {
            bool Spieler(out Vector3 ort, out float leben);
            int Lebend(string tag);
            bool Begleiter(string wer, out Vector3 ort);
            bool Haelt(ZielWerte z);
            bool Ort(string name, out Vector3 ort, out float radius);
        }

        public enum Stand { Offen, Aktiv, Geschafft, Verpasst, Gescheitert }

        [Serializable] public class ZielStand { public string id; public Stand s; public float t, rest = -1; }
        [Serializable] public class Zwischenstand { public string id; public float zeit; public List<ZielStand> ziele = new(); }

        public class Ziel
        {
            public ZielWerte werte;
            public Stand stand;
            public float t, aus, rest = -1;
            public bool gesehen;
            public int max, lebend;

            /// 0…1 für Balken und Listen
            public float Fortschritt => stand == Stand.Geschafft ? 1 : werte.typ switch
            {
                "benutzen" or "halten" => Mathf.Clamp01(t / werte.dauer),
                "zeit" => Mathf.Clamp01(t / werte.sek),
                "sammeln" => Mathf.Clamp01(t / Mathf.Max(1, werte.anzahl)),
                "ausschalten" when max > 0 => 1 - lebend / (float)max,
                _ => 0,
            };
            /// Sekunden bis zum Ende, −1 = keine Uhr
            public float Uhr => stand != Stand.Aktiv ? -1 : rest >= 0 ? rest : werte.typ switch
            {
                "halten" => Mathf.Max(0, werte.dauer - t),
                "zeit" => Mathf.Max(0, werte.sek - t),
                _ => -1,
            };
            /// Sekunden, bis die verlassene Stellung verloren ist, −1 = alles gut
            public float Draussen => stand == Stand.Aktiv && werte.typ == "halten" && werte.maxDraussen > 0 && aus > 0 ? Mathf.Max(0, werte.maxDraussen - aus) : -1;
        }

        const float HOEHE = 1.8f; // Ort und Spieler müssen auf demselben Geschoss sein
        public event Action<ZielWerte> ZielAktiv;
        public event Action<ZielWerte, Stand> ZielFertig;
        public event Action<Zwischenstand> Checkpoint;
        public event Action Sieg;
        /// Grund: frist · zeit · draussen · tod · abbruch oder ein eigener Text
        public event Action<string> Gescheitert;

        public readonly List<Ziel> ziele = new();
        public float Zeit { get; private set; }
        public bool Laeuft { get; private set; }
        public bool Geschafft { get; private set; }
        public string Grund { get; private set; }

        readonly IWelt welt;
        readonly string id;
        readonly List<List<Ziel>> gruppen = new();
        readonly List<Ziel> aktive = new();
        readonly Queue<Action> post = new();
        int gruppe;
        float letztesLeben = float.NaN;
        bool spuelt;

        public Zielkette(MissionsWerte m, IWelt welt)
        {
            this.welt = welt;
            id = m.id;
            for (int i = 0; i < m.ziele.Length; i++)
            {
                var z = new Ziel { werte = m.ziele[i] };
                ziele.Add(z);
                if (i > 0 && z.werte.parallel && m.ziele[i - 1].parallel) gruppen[^1].Add(z);
                else gruppen.Add(new List<Ziel> { z });
            }
        }

        public Ziel Aktuell
        {
            get
            {
                foreach (var z in ziele) if (z.stand == Stand.Aktiv && !z.werte.optional) return z;
                return null;
            }
        }

        /// Beginnt von vorn. ZielAktiv kommt für jedes erste Ziel
        public void Start()
        {
            Laeuft = true;
            Aktiviere(false);
            Weiter(false);
            Spuele();
        }

        /// Setzt an einem Zwischenstand fort (ohne ZielAktiv; wer fortsetzt, fragt die aktiven Ziele selbst ab)
        public bool Fortsetzen(Zwischenstand s)
        {
            if (!Passt(id, ziele.ConvertAll(z => z.werte), s)) { Start(); return false; }
            Laeuft = true;
            Zeit = s.zeit;
            for (int i = 0; i < ziele.Count; i++)
            {
                var z = ziele[i];
                z.stand = s.ziele[i].s;
                z.t = s.ziele[i].t;
                z.rest = z.stand == Stand.Aktiv ? s.ziele[i].rest : -1;
            }
            Aktiviere(true);
            Weiter(true);
            post.Clear();
            return true;
        }

        public static bool Passt(string id, IReadOnlyList<ZielWerte> ziele, Zwischenstand s)
        {
            if (s == null || s.id != id || s.ziele == null || s.ziele.Count != ziele.Count) return false;
            for (int i = 0; i < ziele.Count; i++) if (s.ziele[i].id != ziele[i].id || s.ziele[i].s == Stand.Gescheitert) return false;
            return true;
        }

        public Zwischenstand Merke()
        {
            var s = new Zwischenstand { id = id, zeit = Zeit };
            foreach (var z in ziele) s.ziele.Add(new ZielStand { id = z.werte.id, s = z.stand, t = z.t, rest = z.rest });
            return s;
        }

        public void Tick(float dt)
        {
            if (!Laeuft || dt <= 0) return;
            Zeit += dt;
            bool da = welt.Spieler(out var ort, out float leben);
            bool getroffen = da && leben < letztesLeben;
            if (da) letztesLeben = leben;
            aktive.Clear();
            foreach (var z in ziele) if (z.stand == Stand.Aktiv) aktive.Add(z); // neu aktivierte Ziele sind erst im nächsten Schritt dran
            foreach (var z in aktive)
            {
                if (!Laeuft) break;
                if (z.stand != Stand.Aktiv) continue;
                bool fertig = Pruefe(z, dt, da, ort, getroffen, out string warum);
                if (fertig) { Abschluss(z); continue; }
                if (warum == null && z.rest >= 0)
                {
                    z.rest = Mathf.Max(0, z.rest - dt);
                    if (z.rest <= 1e-6f) warum = "frist";
                }
                if (warum != null) Verfehlt(z, warum);
            }
            Spuele();
        }

        bool Pruefe(Ziel z, float dt, bool da, Vector3 ort, bool getroffen, out string warum)
        {
            const float EPS = 1e-5f;
            var w = z.werte;
            warum = null;
            switch (w.typ)
            {
                case "ausschalten":
                    z.lebend = Mathf.Max(0, welt.Lebend(w.tag));
                    if (z.lebend == 0) return z.gesehen;
                    z.gesehen = true;
                    z.max = Mathf.Max(z.max, z.lebend);
                    return false;
                case "erreichen":
                    return da && ImOrt(ort, w);
                case "begleiten":
                    return welt.Begleiter(w.wer, out var wer) && ImOrt(wer, w);
                case "benutzen":
                    if (w.abbruchBeiTreffer && getroffen) z.t = 0;
                    else if (welt.Haelt(w)) z.t += dt;
                    else z.t = Mathf.Max(0, z.t - 2 * dt);
                    return z.t >= w.dauer - EPS;
                case "halten":
                    if (string.IsNullOrEmpty(w.ort) || da && ImOrt(ort, w)) { z.t += dt; z.aus = 0; }
                    else
                    {
                        z.aus += dt;
                        if (w.maxDraussen > 0 && z.aus >= w.maxDraussen - EPS) warum = "draussen";
                    }
                    return z.t >= w.dauer - EPS;
                case "zeit":
                    z.t += dt;
                    if (w.dann != "erreichen") return z.t >= w.sek - EPS;
                    if (!string.IsNullOrEmpty(w.ort) && da && ImOrt(ort, w)) return true;
                    if (z.t >= w.sek - EPS) warum = "zeit";
                    return false;
                case "sammeln":
                    return z.t >= Mathf.Max(1, w.anzahl);
                default:
                    return false;
            }
        }

        /// Steht p im Kreis des Ziels, auf demselben Geschoss?
        public bool ImOrt(Vector3 p, ZielWerte w)
        {
            if (string.IsNullOrEmpty(w.ort) || !welt.Ort(w.ort, out var o, out float radius)) return false;
            float dx = p.x - o.x, dz = p.z - o.z, r = w.r > 0 ? w.r : radius;
            return dx * dx + dz * dz <= r * r && Mathf.Abs(p.y - o.y) <= HOEHE;
        }

        public bool Erfuelle(string ziel)
        {
            var z = ziele.Find(q => q.werte.id == ziel);
            if (!Laeuft || z == null || z.stand != Stand.Offen && z.stand != Stand.Aktiv) return false;
            Abschluss(z);
            Spuele();
            return true;
        }
        public void Scheitere(string grund = "abbruch")
        {
            if (!Laeuft) return;
            Ende(false, grund);
            Spuele();
        }
        /// Zählt für jedes aktive Sammel-Ziel mit diesem tag; fertig wird es im nächsten Tick
        public bool Sammle(string tag, int n = 1)
        {
            if (!Laeuft) return false;
            bool etwas = false;
            foreach (var z in ziele)
            {
                if (z.werte.typ != "sammeln" || z.werte.tag != tag || z.stand != Stand.Aktiv) continue;
                z.t += n;
                etwas = true;
            }
            return etwas;
        }

        void Abschluss(Ziel z)
        {
            z.stand = Stand.Geschafft;
            z.rest = -1;
            post.Enqueue(() => ZielFertig?.Invoke(z.werte, Stand.Geschafft));
            // Der Zwischenstand trägt schon die nächsten Ziele und geht vor deren Meldung hinaus
            var danach = new List<ZielWerte>();
            void Melde() { foreach (var w in danach) post.Enqueue(() => ZielAktiv?.Invoke(w)); }
            while (Laeuft && gruppen[gruppe].TrueForAll(q => q.werte.optional || q.stand == Stand.Geschafft))
            {
                if (++gruppe >= gruppen.Count) { gruppe = gruppen.Count - 1; Melde(); Ende(true, null); return; }
                foreach (var q in gruppen[gruppe]) if (Beginne(q)) danach.Add(q.werte);
            }
            if (z.werte.checkpoint)
            {
                var s = Merke();
                post.Enqueue(() => Checkpoint?.Invoke(s));
            }
            Melde();
        }
        void Verfehlt(Ziel z, string warum)
        {
            z.rest = -1;
            if (!z.werte.optional) { z.stand = Stand.Gescheitert; Ende(false, warum); return; }
            z.stand = Stand.Verpasst;
            post.Enqueue(() => ZielFertig?.Invoke(z.werte, Stand.Verpasst));
        }
        static bool Beginne(Ziel z)
        {
            if (z.stand != Stand.Offen) return false;
            z.stand = Stand.Aktiv;
            z.rest = z.werte.frist > 0 ? z.werte.frist : -1;
            return true;
        }
        void Aktiviere(bool still)
        {
            foreach (var z in gruppen[gruppe]) if (Beginne(z) && !still) post.Enqueue(() => ZielAktiv?.Invoke(z.werte));
        }
        void Weiter(bool still)
        {
            while (Laeuft && gruppen[gruppe].TrueForAll(q => q.werte.optional || q.stand == Stand.Geschafft))
            {
                if (++gruppe >= gruppen.Count) { gruppe = gruppen.Count - 1; Ende(true, null); return; }
                Aktiviere(still);
            }
        }
        void Ende(bool geschafft, string grund)
        {
            Laeuft = false;
            Geschafft = geschafft;
            Grund = grund;
            if (geschafft) foreach (var z in ziele) if (z.stand is Stand.Offen or Stand.Aktiv) z.stand = Stand.Verpasst;
            post.Enqueue(() => { if (geschafft) Sieg?.Invoke(); else Gescheitert?.Invoke(grund); });
        }
        void Spuele()
        {
            if (spuelt) return; // ein Hörer darf Erfuelle oder Scheitere rufen, die Meldung kommt dann danach
            spuelt = true;
            try { while (post.Count > 0) post.Dequeue()(); }
            finally { spuelt = false; }
        }
    }
}
