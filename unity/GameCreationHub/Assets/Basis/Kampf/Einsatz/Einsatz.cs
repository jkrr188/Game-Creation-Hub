using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kampf
{
    /// Verbindet eine Mission mit der laufenden Szene: Orte, Trupps, Funk, Marken, Zwischenstand, Wertung
    /// (Gegenstück zu src/kit/foot/einsatz.js). Das M in den Missionsklassen.
    public class Einsatz : MonoBehaviour, Zielkette.IWelt
    {
        public class Marke
        {
            public string id, text;
            public Vector3 ort;
            public Transform folgt;
            public float hoehe;
            public bool gegner;
            public Vector3 Ort => (folgt ? folgt.position : ort) + Vector3.up * hoehe;
        }
        class Ort { public Vector3 p; public float r; }
        class Termin { public float t; public Action was; }

        /// Leuchtender Ring am Boden (vom Szenenbau gesetzt)
        public Material ringStoff;

        public MissionsWerte Werte { get; private set; }
        public Zielkette Kette { get; private set; }
        public Karte Karte { get; private set; }
        public Zaehler Zaehler { get; private set; } = new();
        public Merkpunkt Merkpunkt { get; private set; }
        public bool Fortgesetzt { get; private set; }
        public bool Laeuft { get; private set; }
        public System.Random Zufall { get; private set; } = new(1);
        /// Regler „Truppgröße“, 5 = wie gedacht
        public float truppgroesse = 5;
        /// true, solange der Spieler die Benutzen-Taste hält
        public bool benutzt;
        public readonly List<Marke> marken = new();

        public event Action<string, string> FunkSpruch, Banner;
        public event Action<string, float> Hinweis;
        public event Action<string> Meldung;
        public event Action<Ergebnis> Vorbei;
        /// Kurz vor der Wertung: letzte Gelegenheit, den Zaehler zu ergänzen
        public event Action VorSchluss;
        /// Ein neuer Zwischenstand liegt vor (wer etwas dazulegt, muss sich vor dem Sichern anmelden)
        public event Action<Merkpunkt> Gemerkt;

        Mission mission;
        readonly Dictionary<string, Ort> orte = new();
        readonly Dictionary<string, List<Gegner>> trupps = new();
        readonly Dictionary<string, Transform> begleiter = new();
        readonly Dictionary<ZielWerte, float> griff = new();
        readonly Dictionary<string, GameObject> ringe = new();
        readonly List<Termin> termine = new();
        float markenTakt;
        bool vorbei;

        // ---------- Ablauf ----------
        public void Beginne(MissionsWerte werte, Mission m, Karte karte, Merkpunkt weiterAb)
        {
            Werte = werte;
            mission = m;
            Karte = karte;
            Zufall = new System.Random(werte.id.Length > 1 ? werte.id[1] : 1);
            Kette = new Zielkette(werte, this);
            Kette.ZielAktiv += z => { mission.Phase(z.id, this); if (Kette.Laeuft && Laeuft) Banner?.Invoke(z.optional ? "Nebenziel" : "Neues Ziel", z.text); };
            Kette.ZielFertig += ZielFertig;
            Kette.Checkpoint += s => { Merke(s); Meldung?.Invoke("Zwischenstand gesichert"); };
            Kette.Sieg += () => Schluss(true, null);
            Kette.Gescheitert += g => Schluss(false, g);
            Fortgesetzt = weiterAb != null && weiterAb.Passt(werte);
            mission.Aufbau(this);
            if (Fortgesetzt)
            {
                Merkpunkt = weiterAb;
                Zaehler = weiterAb.zaehler?.Kopie() ?? new();
                Kette.Fortsetzen(weiterAb.ziele);
                Laeuft = true;
                Banner?.Invoke(werte.name, "Weiter ab Zwischenstand");
                // erst sammeln: Eine Phase kann ihr Ziel gleich erfüllen, dann läuft das nächste schon selbst an
                var aktiv = Kette.ziele.FindAll(z => z.stand == Zielkette.Stand.Aktiv);
                foreach (var z in aktiv) mission.Phase(z.werte.id, this);
            }
            else
            {
                Kette.Start();
                Laeuft = true;
                Banner?.Invoke(werte.name, werte.ort);
            }
        }

        public void Schritt(float dt)
        {
            if (!Laeuft) return;
            for (int i = termine.Count - 1; i >= 0; i--)
            {
                termine[i].t -= dt;
                if (termine[i].t > 0) continue;
                var was = termine[i].was;
                termine.RemoveAt(i);
                was();
                if (!Laeuft) return; // der Termin hat den Einsatz beendet, die Liste ist schon leer
            }
            mission.Schritt(this, dt);
            griff.Clear();
            foreach (var z in Kette.ziele)
                if (z.stand == Zielkette.Stand.Aktiv && z.werte.abbruchBeiTreffer && z.t > .2f) griff[z.werte] = z.t;
            Kette.Tick(dt);
            if (!Laeuft) return;
            // Ein Treffer hat das Halten auf null gesetzt
            foreach (var z in Kette.ziele)
                if (z.t <= 0 && z.stand == Zielkette.Stand.Aktiv && griff.ContainsKey(z.werte)) Tipp("Unterbrochen!", .9f);
            markenTakt -= dt;
            if (markenTakt <= 0) { markenTakt = .1f; Markiere(); }
        }

        void ZielFertig(ZielWerte z, Zielkette.Stand s)
        {
            if (z.optional && s == Zielkette.Stand.Geschafft) Zaehler.neben++;
            marken.RemoveAll(m => m.id.StartsWith(z.id + ":"));
            if (string.IsNullOrEmpty(z.ort) || !ringe.TryGetValue(z.ort, out var ring)) return;
            // Der Ring bleibt, solange noch ein offenes Ziel diesen Ort braucht
            if (Kette.ziele.Exists(q => q.werte.ort == z.ort && q.stand is Zielkette.Stand.Offen or Zielkette.Stand.Aktiv)) return;
            Destroy(ring);
            ringe.Remove(z.ort);
        }

        /// Zwischenstand genau hier und jetzt (Neuladen mit F8). null = gerade geht es nicht
        public Merkpunkt MerkeJetzt()
        {
            if (!Laeuft || Lage.spieler == null) return null;
            Merke(Kette.Merke());
            return Merkpunkt;
        }
        void Merke(Zielkette.Zwischenstand s)
        {
            var sp = Lage.spieler;
            if (sp == null) return;
            var p = sp.Koerper.position;
            Merkpunkt = new Merkpunkt
            {
                mission = Werte.id, stufe = Lage.stufe, ziele = s, zaehler = Zaehler.Kopie(),
                x = p.x, y = p.y, z = p.z, yaw = sp.Koerper.eulerAngles.y,
            };
            Gemerkt?.Invoke(Merkpunkt);
        }

        void Schluss(bool geschafft, string grund)
        {
            if (vorbei) return;
            vorbei = true;
            Laeuft = false;
            marken.Clear();
            termine.Clear();
            VorSchluss?.Invoke();
            var e = Ergebnis.Rechne(Werte, Zaehler, Kette.Zeit, geschafft, grund, Lage.stufe, KampfDaten.Stufe.punkte);
            e.hatCheckpoint = !geschafft && Merkpunkt != null;
            Vorbei?.Invoke(e);
        }

        // ---------- Marken ----------
        void Markiere()
        {
            foreach (var z in Kette.ziele)
            {
                if (z.stand != Zielkette.Stand.Aktiv) continue;
                string id = z.werte.id + ":ort";
                if (!string.IsNullOrEmpty(z.werte.ort) && orte.TryGetValue(z.werte.ort, out var o) && !marken.Exists(m => m.id == id))
                    marken.Add(new Marke { id = id, ort = o.p, hoehe = 1.5f, text = z.werte.marke ?? Standardmarke(z.werte.typ) });
                if (z.werte.typ == "ausschalten") Jage(z.werte);
            }
        }
        /// Die letzten drei Gegner eines Ziels bekommen eine Marke, damit niemand lange suchen muss
        void Jage(ZielWerte z)
        {
            marken.RemoveAll(m => m.gegner && m.id.StartsWith(z.id + ":"));
            if (Lebend(z.tag) > 3 || !trupps.TryGetValue(z.tag, out var l)) return;
            int n = 0;
            foreach (var g in l)
                if (g && g.Kaempft) marken.Add(new Marke { id = z.id + ":g" + n++, folgt = g.transform, hoehe = 2.05f, text = "", gegner = true });
        }
        static string Standardmarke(string typ) => typ switch
        {
            "benutzen" => "Einsatz",
            "halten" => "Stellung",
            "begleiten" => "Sammelpunkt",
            "erreichen" => "Sammelpunkt",
            _ => "Ziel",
        };

        // ---------- Was Missionen benutzen ----------
        public Stufe Stufe => KampfDaten.Stufe;
        public void Merkort(string name, Vector3 p, float r = 2) => orte[name] = new Ort { p = Boden(p), r = r };

        /// Bodenhöhe unter einem Punkt (Straße, Gehweg), ohne Autos und Häuser zu treffen
        public static Vector3 Boden(Vector3 p)
        {
            var treffer = Physics.RaycastAll(new Vector3(p.x, p.y + 3, p.z), Vector3.down, 6, Ebene.WELT, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            foreach (var t in treffer) if (t.point.y < p.y + .6f && t.point.y > best) best = t.point.y;
            return float.IsNegativeInfinity(best) ? p : new Vector3(p.x, best, p.z);
        }

        /// Gegner stellen und einem Ziel zuordnen
        public Gegner Stelle(Aufstellung a)
        {
            if (Gegner.Stelle == null) { Debug.LogError("EINSATZ: keine KI in der Szene, Gegner fehlen"); return null; }
            a.ort = Boden(a.ort);
            var g = Gegner.Stelle(a);
            if (!g) return null;
            if (!string.IsNullOrEmpty(a.tag)) Ordne(g, a.tag);
            return g;
        }
        public void Ordne(Gegner g, string tag)
        {
            if (!trupps.TryGetValue(tag, out var l)) trupps[tag] = l = new List<Gegner>();
            l.Add(g);
        }
        public IReadOnlyList<Gegner> Trupp(string tag) => trupps.TryGetValue(tag, out var l) ? l : Array.Empty<Gegner>();
        /// n Gegner wie gedacht → Zahl nach Regler und Schwierigkeit
        public int Staerke(float n) => Mathf.Max(1, Mathf.RoundToInt(n * truppgroesse / 5 * Stufe.anzahl));
        public int Lebend(string tag)
        {
            int n = 0;
            if (trupps.TryGetValue(tag, out var l)) foreach (var g in l) if (g && g.Kaempft) n++;
            return n;
        }
        public void Funk(string wer, string text) => FunkSpruch?.Invoke(wer, text);
        public void Tipp(string text, float sek = 3) => Hinweis?.Invoke(text, sek);
        /// Kurze Meldung in der Liste („Zünder entschärft“)
        public void Melde(string text) => Meldung?.Invoke(text);
        public void Nach(float sek, Action was) => termine.Add(new Termin { t = sek, was = () => { if (Laeuft) was(); } });
        public void Erfuelle(string ziel) => Kette.Erfuelle(ziel);
        public void Scheitere(string grund) => Kette.Scheitere(grund);
        public void Heile(float menge) => Lage.spieler?.Heile(menge);
        public void Munition(float anteil = .5f) => Lage.spieler?.Munition(anteil);
        /// Wem ein „begleiten“-Ziel folgt
        public void Begleite(string wer, Transform t) => begleiter[wer] = t;

        /// Begleiter am Merkort aufstellen und mit Marke versehen. Stirbt er, ist der Einsatz gescheitert (tot = Meldung).
        /// name = „wer“ im Ziel. Er bleibt am Ort, bis die Mission b.folgt = Kampf.Lage.spieler.Koerper setzt
        public Begleiter Geisel(string ort, string name, string typ, string text, string tot, float yaw = 180)
        {
            if (!orte.TryGetValue(ort, out var o)) { Debug.LogError("EINSATZ: Ort fehlt für Begleiter: " + ort); return null; }
            var b = Begleiter.Stelle(typ, o.p, yaw, transform);
            if (!b) return null;
            string id = "wer:" + name;
            Begleite(name, b.transform);
            marken.Add(new Marke { id = id, folgt = b.transform, hoehe = 2.05f, text = text });
            b.Gefallen += _ =>
            {
                begleiter.Remove(name);
                marken.RemoveAll(m => m.id == id);
                Nach(.8f, () => Scheitere(tot));
            };
            return b;
        }

        /// Leuchtring am Boden eines Merkorts
        public void Ring(string ort)
        {
            if (!ringStoff || !orte.TryGetValue(ort, out var o) || ringe.ContainsKey(ort)) return;
            var g = new GameObject("Ring " + ort);
            g.transform.SetParent(transform, false);
            g.transform.position = o.p + Vector3.up * .06f;
            g.AddComponent<MeshFilter>().sharedMesh = RingNetz(o.r);
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = ringStoff;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ringe[ort] = g;
        }
        static Mesh RingNetz(float r)
        {
            const int N = 72;
            var v = new Vector3[N * 2];
            var n = new Vector3[N * 2];
            var uv = new Vector2[N * 2];
            var t = new int[N * 6];
            for (int i = 0; i < N; i++)
            {
                float w = i * Mathf.PI * 2 / N;
                var d = new Vector3(Mathf.Cos(w), 0, Mathf.Sin(w));
                v[i * 2] = d * (r - .09f);
                v[i * 2 + 1] = d * r;
                n[i * 2] = n[i * 2 + 1] = Vector3.up;
                uv[i * 2] = new Vector2(i / (float)N, 0);
                uv[i * 2 + 1] = new Vector2(i / (float)N, 1);
                int a = i * 2, b = (i * 2 + 2) % (N * 2), k = i * 6;
                // Umlaufsinn so, dass die Oberseite zu sehen ist
                t[k] = a; t[k + 1] = b; t[k + 2] = a + 1;
                t[k + 3] = b; t[k + 4] = b + 1; t[k + 5] = a + 1;
            }
            var m = new Mesh { name = "Ring", vertices = v, normals = n, uv = uv, triangles = t };
            m.RecalculateBounds();
            return m;
        }

        // ---------- Fragen der Zielkette ----------
        public bool Spieler(out Vector3 ort, out float leben)
        {
            var s = Lage.spieler;
            ort = s != null ? s.Koerper.position : default;
            leben = s?.Leben ?? 0;
            return s is { Lebt: true };
        }
        bool Zielkette.IWelt.Begleiter(string wer, out Vector3 ort)
        {
            bool da = begleiter.TryGetValue(wer ?? "", out var t) && t;
            ort = da ? t.position : default;
            return da;
        }
        /// Steht der Spieler beim Ziel und hält die Taste?
        public bool Haelt(ZielWerte z) => benutzt && Nah(z);
        public bool Nah(ZielWerte z) => Spieler(out var p, out _) && (string.IsNullOrEmpty(z.ort) || Kette.ImOrt(p, z));
        bool Zielkette.IWelt.Ort(string name, out Vector3 ort, out float radius)
        {
            bool da = orte.TryGetValue(name, out var o);
            ort = da ? o.p : default;
            radius = da ? o.r : 2;
            return da;
        }
        public Vector3? OrtVon(string name) => name != null && orte.TryGetValue(name, out var o) ? o.p : null;
    }
}
