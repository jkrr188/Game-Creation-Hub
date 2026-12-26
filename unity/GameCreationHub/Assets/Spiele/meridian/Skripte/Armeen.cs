using System.Collections;
using System.Collections.Generic;
using Basis.Hub;
using Spiele.Meridian.Regeln;
using UnityEngine;

namespace Spiele.Meridian
{
    /// <summary>
    /// Die Zinnfiguren auf den Gebieten: Soldat = 1, Panzer = 5, Läufer = 10 Truppen, dazu Hauptstädte und Bunker.
    /// Merkt sich, wie viele Truppen gezeigt werden. Das kann während eines Films vom Spielstand abweichen, <see cref="Setze"/> und <see cref="Stelle"/> gleichen an.
    /// </summary>
    public sealed class Armeen : MonoBehaviour
    {
        public static Armeen Da { get; private set; }

        const int Soldat = 0, Panzer = 1, Laeufer = 2, Hauptstadt = 3, Bunker = 4;
        static readonly string[] Name = { "soldat", "panzer", "laeufer", "hauptstadt", "bunker" };

        sealed class Figur
        {
            public Transform t; public GameObject go;
            public int art, platz, farbe = -2;
            public float da = 1f, warte; // Auftritt von 0 bis 1
            public float geht = -1f; // Abgang: Sekunden seit Beginn, -1 = bleibt
            public bool faellt; public Vector3 kippAchse; public Vector3 schub; public Quaternion lage; public Vector3 ort;
        }

        sealed class Trupp
        {
            public Transform halter;
            public int truppen, besitzer = -1, haupt = -1; public bool bunker;
            public readonly List<Figur> figuren = new List<Figur>();
            public Figur stadt, bau;
            public bool sichtbar = true;
        }

        Trupp[] trupps;
        readonly Stack<Figur>[] lager = { new Stack<Figur>(), new Stack<Figur>(), new Stack<Figur>(), new Stack<Figur>(), new Stack<Figur>() };
        readonly List<Figur> gehend = new List<Figur>();
        Transform lagerplatz;

        void Awake() { Da = this; }
        void OnDestroy() { if (Da == this) Da = null; }

        bool Bereit()
        {
            if (trupps != null) return true;
            if (Erde.Da == null || Katalog.Da == null) return false;
            Erde.Da.Bereit();
            if (trupps != null) return true;
            lagerplatz = new GameObject("Lager").transform;
            lagerplatz.SetParent(transform, false);
            var neu = new Trupp[Welt.Zahl];
            for (int g = 0; g < neu.Length; g++)
            {
                var h = new GameObject("Truppen").transform;
                h.SetParent(Erde.Da.Halter(g), false);
                neu[g] = new Trupp { halter = h };
            }
            trupps = neu;
            return true;
        }

        // ---------- Aufstellen ----------

        /// <summary>Alles sofort richtig hinstellen.</summary>
        public void Stelle(Spielstand s)
        {
            if (!Bereit()) return;
            for (int i = gehend.Count - 1; i >= 0; i--) Weg(gehend[i]);
            gehend.Clear();
            for (int g = 0; g < trupps.Length; g++) Stelle(s, g, true, Vector3.zero);
        }

        /// <summary>Ein Gebiet dem Spielstand angleichen, neue Figuren mit kleinem Auftritt.</summary>
        public void Setze(Spielstand s, int gebiet) { if (Bereit()) Stelle(s, gebiet, false, Vector3.zero); }

        /// <summary>Alle Figuren verstecken (Titel, Zeitraffer).</summary>
        public void Leere()
        {
            if (!Bereit()) return;
            foreach (Trupp t in trupps)
            {
                foreach (Figur f in t.figuren) Weg(f);
                t.figuren.Clear(); t.truppen = 0;
                if (t.stadt != null) { Weg(t.stadt); t.stadt = null; }
                if (t.bau != null) { Weg(t.bau); t.bau = null; }
                t.haupt = -1; t.bunker = false;
            }
        }

        /// <summary>Nur die Truppenzahl eines Gebiets zeigen, ohne Spielstand.</summary>
        public void Zahl(int gebiet, int spieler, int truppen) { if (!Bereit()) return; Trupp t = trupps[gebiet]; Stelle(gebiet, spieler, truppen, t.haupt, t.bunker, false, Vector3.zero, false); }

        void Stelle(Spielstand s, int g, bool sofort, Vector3 weg)
        {
            Gebiet x = s.gebiete[g];
            Stelle(g, x.besitzer, x.truppen, x.hauptstadtVon, x.bunker, sofort, weg, false);
        }

        void Stelle(int g, int spieler, int truppen, int haupt, bool bunker, bool sofort, Vector3 weg, bool fallen)
        {
            Trupp t = trupps[g];
            if (t.besitzer != spieler && t.figuren.Count > 0)
            {
                // Neuer Herr: Die Alten gehen
                foreach (Figur f in t.figuren) if (sofort) Weg(f); else Verabschiede(f, false, Vector3.zero);
                t.figuren.Clear();
            }
            t.besitzer = spieler; t.truppen = truppen;
            if (t.haupt != haupt) { if (t.stadt != null) { Weg(t.stadt); t.stadt = null; } t.haupt = haupt; if (haupt >= 0) t.stadt = Hole(Hauptstadt, haupt, g, 0, sofort, 0f); }
            if (t.bunker != bunker)
            {
                t.bunker = bunker;
                if (t.bau != null) { if (sofort) Weg(t.bau); else Verabschiede(t.bau, false, Vector3.zero); t.bau = null; }
                if (bunker)
                {
                    int platz = haupt >= 0 ? 1 : 0;
                    t.bau = Hole(Bunker, spieler, g, platz, sofort, 0f);
                }
            }
            if (t.bau != null && t.bau.farbe != spieler) Faerbe(t.bau, spieler);

            int ab = (haupt >= 0 ? 1 : 0) + (bunker ? 1 : 0), frei = Mathf.Max(1, Erde.Da.Plaetze(g) - ab);
            Zerlege(truppen, frei, out int s1, out int p5, out int l10);
            Gleiche(t, Soldat, s1, weg, sofort, fallen); Gleiche(t, Panzer, p5, weg, sofort, fallen); Gleiche(t, Laeufer, l10, weg, sofort, fallen);
            // Wer auf dem Platz von Hauptstadt oder Bunker steht, rückt um
            var belegt = new HashSet<int>();
            foreach (Figur f in t.figuren) if (f.platz >= 0 && (f.platz < ab || !belegt.Add(f.platz))) f.platz = -1;
            float warte = 0f;
            foreach (int art in new[] { Laeufer, Panzer, Soldat })
            {
                foreach (Figur f in t.figuren)
                {
                    if (f.art != art || f.platz >= 0) continue;
                    int p = ab;
                    while (belegt.Contains(p) && p < Erde.Da.Plaetze(g) - 1) p++;
                    f.platz = p; belegt.Add(p);
                    Lege(f, g);
                }
                for (int n = art == Soldat ? s1 : art == Panzer ? p5 : l10; Zaehle(t, art) < n;)
                {
                    int p = ab;
                    while (belegt.Contains(p) && p < Erde.Da.Plaetze(g) - 1) p++;
                    belegt.Add(p);
                    t.figuren.Add(Hole(art, spieler, g, p, sofort, warte));
                    warte += 0.07f;
                }
            }
        }

        static int Zaehle(Trupp t, int art) { int n = 0; foreach (Figur f in t.figuren) if (f.art == art) n++; return n; }

        void Gleiche(Trupp t, int art, int soll, Vector3 weg, bool sofort, bool fallen)
        {
            for (int i = t.figuren.Count - 1, zuviel = Zaehle(t, art) - soll; i >= 0 && zuviel > 0; i--)
            {
                Figur f = t.figuren[i];
                if (f.art != art) continue;
                t.figuren.RemoveAt(i); zuviel--;
                if (sofort) Weg(f); else Verabschiede(f, fallen, weg);
            }
        }

        /// <summary>Truppen in Figuren zu 1, 5 und 10, höchstens so viele, wie Plätze da sind.</summary>
        static void Zerlege(int truppen, int plaetze, out int soldaten, out int panzer, out int laeufer)
        {
            laeufer = truppen / 10; panzer = truppen % 10 / 5; soldaten = truppen % 5;
            laeufer = Mathf.Min(laeufer, plaetze);
            panzer = Mathf.Min(panzer, plaetze - laeufer);
            soldaten = Mathf.Min(soldaten, plaetze - laeufer - panzer);
        }

        // ---------- Figuren ----------

        GameObject Vorlage(int art)
        {
            Katalog k = Katalog.Da;
            return art == Soldat ? k.soldat : art == Panzer ? k.panzer : art == Laeufer ? k.laeufer : art == Hauptstadt ? k.hauptstadt : k.bunker;
        }

        Figur Aus(int art, int spieler)
        {
            Figur f;
            if (lager[art].Count > 0) f = lager[art].Pop();
            else
            {
                GameObject v = Vorlage(art);
                f = new Figur { art = art, go = v == null ? new GameObject() : Instantiate(v) };
                f.go.name = Name[art];
                f.t = f.go.transform;
            }
            f.geht = -1f; f.faellt = false; f.da = 1f; f.warte = 0f;
            if (f.farbe != spieler) Faerbe(f, spieler);
            f.go.SetActive(true);
            return f;
        }

        void Faerbe(Figur f, int spieler) { f.farbe = spieler; Katalog.Da.Faerbe(f.go, spieler); }

        Figur Hole(int art, int spieler, int g, int platz, bool sofort, float warte)
        {
            Figur f = Aus(art, spieler);
            f.t.SetParent(trupps[g].halter, false);
            f.platz = platz;
            f.da = sofort ? 1f : 0f; f.warte = warte;
            Lege(f, g);
            return f;
        }

        void Weg(Figur f) { f.go.SetActive(false); f.t.SetParent(lagerplatz, false); lager[f.art].Push(f); }

        void Verabschiede(Figur f, bool fallen, Vector3 weg)
        {
            f.geht = 0f; f.faellt = fallen; f.lage = f.t.localRotation; f.ort = f.t.localPosition;
            Vector3 w = f.t.parent.InverseTransformDirection(weg == Vector3.zero ? f.t.right : weg) + Random.insideUnitSphere * 0.5f, oben = f.lage * Vector3.up;
            w = Vector3.ProjectOnPlane(w, oben).normalized;
            f.kippAchse = Vector3.Cross(oben, w); f.schub = w * Random.Range(0.04f, 0.11f);
            gehend.Add(f);
        }

        static float Neigung => Mathf.Lerp(30f, 14f, Erde.Da.Flach);

        void Lege(Figur f, int g)
        {
            Vector2 o = Erde.Da.Platz(g, f.platz);
            float dreh = f.art == Hauptstadt || f.art == Bunker ? 180f : 180f + (Mathf.Repeat(g * 37.7f + f.platz * 61.3f, 70f) - 35f);
            Erde.Da.Stelle(o.x, o.y, Erde.Da.Boden(o) - (f.art == Hauptstadt ? 0.025f : 0.012f), dreh, f.art == Hauptstadt || f.art == Bunker ? Neigung * 0.7f : Neigung, out Vector3 p, out Quaternion q);
            float hub = 0f, gr = Erde.Da.Massstab * Erde.Da.Enge(g) * Mathf.Clamp(HubWerte.Zahl("figuren", 1f), 0.5f, 1.6f);
            if (f.da < 1f)
            {
                // Fällt von oben auf seinen Platz und federt kurz nach
                float k = Mathf.Clamp01(f.da);
                hub = (1f - k) * (1f - k) * 0.55f;
                gr *= k < 0.6f ? Mathf.SmoothStep(0f, 1.08f, k / 0.6f) : 1f + 0.08f * Mathf.Cos((k - 0.6f) / 0.4f * Mathf.PI * 1.5f) * (1f - k) / 0.4f;
            }
            f.t.localPosition = p + q * Vector3.up * hub; f.t.localRotation = q; f.t.localScale = Vector3.one * Mathf.Max(0.001f, gr);
        }

        /// <summary>Nach dem Ausrollen alles neu auf den Boden stellen.</summary>
        public void NeuStellen()
        {
            if (trupps == null) return;
            for (int g = 0; g < trupps.Length; g++) Lege(g);
        }

        void Lege(int g)
        {
            Trupp t = trupps[g];
            foreach (Figur f in t.figuren) Lege(f, g);
            if (t.stadt != null) Lege(t.stadt, g);
            if (t.bau != null) Lege(t.bau, g);
        }

        void Update()
        {
            if (trupps == null) return;
            float dt = Time.deltaTime;
            for (int g = 0; g < trupps.Length; g++)
            {
                Trupp t = trupps[g];
                // Die Rückseite der Erde muss niemand zeichnen
                float z = Erde.Da.Zugewandt(g);
                bool an = t.sichtbar ? z > -0.24f : z > -0.18f;
                if (an != t.sichtbar) { t.sichtbar = an; t.halter.gameObject.SetActive(an); }
                foreach (Figur f in t.figuren) TrittAuf(f, g, dt);
                if (t.stadt != null) TrittAuf(t.stadt, g, dt);
                if (t.bau != null) TrittAuf(t.bau, g, dt);
            }
            for (int i = gehend.Count - 1; i >= 0; i--)
            {
                Figur f = gehend[i];
                f.geht += dt;
                float ende = f.faellt ? 1.25f : 0.22f;
                if (f.geht >= ende) { gehend.RemoveAt(i); Weg(f); continue; }
                float g0 = f.t.localScale.x;
                if (f.faellt)
                {
                    float k = Mathf.Clamp01(f.geht / 0.34f), w = k * k * 88f;
                    f.t.localRotation = Quaternion.AngleAxis(w, f.kippAchse) * f.lage;
                    f.t.localPosition = f.ort + f.schub * Mathf.Sqrt(k) + f.lage * Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.05f);
                    if (f.geht > 0.85f) f.t.localScale = Vector3.one * Mathf.Max(0.001f, g0 * (1f - Mathf.Clamp01(dt / Mathf.Max(0.02f, ende - f.geht))));
                }
                else f.t.localScale = Vector3.one * Mathf.Max(0.001f, g0 * (1f - Mathf.Clamp01(dt / Mathf.Max(0.02f, ende - f.geht))));
            }
        }

        void TrittAuf(Figur f, int g, float dt)
        {
            if (f.da >= 1f) return;
            if (f.warte > 0f) { f.warte -= dt; return; }
            f.da = Mathf.Min(1f, f.da + dt / 0.38f);
            Lege(f, g);
        }

        // ---------- Für Kampf und Marsch ----------

        /// <summary>Die sichtbaren Figuren eines Gebiets, Soldaten zuerst. Die Liste gehört dem Aufrufer.</summary>
        public List<Transform> Figuren(int gebiet)
        {
            var l = new List<Transform>();
            if (!Bereit()) return l;
            for (int art = Soldat; art <= Laeufer; art++) foreach (Figur f in trupps[gebiet].figuren) if (f.art == art) l.Add(f.t);
            return l;
        }

        /// <summary>So viele Truppen fallen um und lösen sich auf.</summary>
        public void Falle(int gebiet, int truppen, Vector3 weg)
        {
            if (!Bereit() || truppen <= 0) return;
            Trupp t = trupps[gebiet];
            Stelle(gebiet, t.besitzer, Mathf.Max(0, t.truppen - truppen), t.haupt, t.bunker, false, weg, true);
        }

        /// <summary>Figuren ziehen über die Gebiete in weg. Die Abmarschierten müssen vorher schon aus dem ersten Gebiet verschwunden sein (Setze), die Neuen stellt danach Setze hin.</summary>
        public IEnumerator Marschiere(int[] weg, int spieler, int anzahl, float tempo)
        {
            if (!Bereit() || weg == null || weg.Length < 2 || anzahl < 1) yield break;
            Zerlege(anzahl, 5, out int s1, out int p5, out int l10);
            var zug = new List<Figur>();
            for (int i = 0; i < l10; i++) zug.Add(Aus(Laeufer, spieler));
            for (int i = 0; i < p5; i++) zug.Add(Aus(Panzer, spieler));
            for (int i = 0; i < s1; i++) zug.Add(Aus(Soldat, spieler));
            foreach (Figur f in zug) { f.t.SetParent(Erde.Da.Wurzel, false); f.t.localScale = Vector3.one * 0.001f; }
            float ganz = 0f;
            var teil = new float[weg.Length - 1];
            for (int i = 0; i < teil.Length; i++) { teil[i] = Mathf.Max(4f, Gestalt.Winkel(Erde.Da.Platz(weg[i], 0), Erde.Da.Platz(weg[i + 1], 0))); ganz += teil[i]; }
            float dauer = Mathf.Clamp(0.45f + ganz / 55f, 0.6f, 2.2f) / Mathf.Max(0.2f, tempo), ton = 0f;
            for (float t = 0f; t < dauer + 0.05f * zug.Count; t += Time.deltaTime)
            {
                if ((ton -= Time.deltaTime) <= 0f) { ton = 0.42f; Klang.Spiel(Ton.Marsch, 0.6f); }
                for (int i = 0; i < zug.Count; i++)
                {
                    float k = Mathf.Clamp01((t - 0.05f * i) / dauer);
                    k = k * k * (3f - 2f * k);
                    Vector3 p = Punkt(weg, teil, ganz, k, out Vector3 oben), vor = Punkt(weg, teil, ganz, Mathf.Min(1f, k + 0.02f), out _) - Punkt(weg, teil, ganz, Mathf.Max(0f, k - 0.02f), out _);
                    vor = Vector3.ProjectOnPlane(vor, oben);
                    if (vor.sqrMagnitude < 1e-8f) vor = Vector3.ProjectOnPlane(Vector3.up, oben);
                    vor.Normalize();
                    Vector3 quer = Vector3.Cross(oben, vor);
                    float seite = zug.Count < 2 ? 0f : (i % 3 - 1) * 0.12f, hopp = Mathf.Abs(Mathf.Sin(k * ganz * 0.32f + i)) * 0.035f;
                    Figur f = zug[i];
                    f.t.localPosition = p + quer * seite + oben * hopp;
                    f.t.localRotation = Quaternion.LookRotation(vor, (oben + Vector3.up * 0.35f * (1f - Erde.Da.Flach)).normalized);
                    f.t.localScale = Vector3.one * Mathf.Max(0.001f, Erde.Da.Massstab * Mathf.Clamp01(Mathf.Min(k, 1f - k) * 9f + 0.15f));
                }
                yield return null;
            }
            foreach (Figur f in zug) Weg(f);
        }

        static Vector3 Punkt(int[] weg, float[] teil, float ganz, float k, out Vector3 oben)
        {
            float w = k * ganz;
            int i = 0;
            while (i < teil.Length - 1 && w > teil[i]) { w -= teil[i]; i++; }
            return Erde.Da.Bahn(Erde.Da.Platz(weg[i], 0), Erde.Da.Platz(weg[i + 1], 0), Mathf.Clamp01(w / teil[i]), 0.05f, out oben);
        }
    }
}
