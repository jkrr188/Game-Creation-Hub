using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kampf
{
    /// Einmal in jeder Szene mit Infizierten (setzt der Szenenbau): tastet den Boden ab, rechnet die Horde in festen 1/60-s-Schritten
    /// und führt aus, was sie will. Polizisten (Regie) und Infizierte können nebeneinander laufen.
    public class Hordenregie : MonoBehaviour, IHordenwelt
    {
        public static Hordenregie eins;
        const float DT = 1 / 60f, LIEGEN = 25;
        const int LEICHEN = 14;
        const QueryTriggerInteraction OHNE = QueryTriggerInteraction.Ignore;

        /// Fläche, auf der sich die Horde bewegt (setzt der Szenenbau)
        public Bounds flaeche = new(Vector3.zero, new Vector3(74, 4, 74));
        /// 0 = eckig; sonst zählt nur der Kreis um die Mitte (Insel)
        public float rund;
        /// Strahlen beginnen so hoch über der Unterkante der Fläche: unter Dächern, über Kisten
        public float decke = 2.4f;
        /// Tiefer liegender Boden zählt nicht (Meer)
        public float tiefste = -50;

        Horde horde;
        /// Entsteht beim ersten Gebrauch, wenn alle Kollider der Szene stehen
        public Horde Horde => horde ??= Baue();
        /// Stimmen für den Klang des Spiels: wer, art (stoehnen · schrei · klettern · greifen · tod)
        public event Action<Infizierter, string> Stimme;
        public float Millisekunden { get; private set; }

        readonly Dictionary<Infiziertenhirn, Infizierter> wer = new();
        readonly List<Infizierter> alle = new();
        readonly System.Diagnostics.Stopwatch uhr = new();
        Func<Aufstellung, Gegner> andere;
        float rest;

        void Awake()
        {
            if (eins && eins != this) { Destroy(this); return; }
            eins = this;
            andere = Gegner.Stelle;
            Gegner.Stelle = Stelle;
            Lausche();
        }
        /// Das Schwarze Brett wird beim Laden geleert (KampfDaten): darum hier und noch einmal beim ersten Infizierten anmelden
        void Lausche() { Lage.Laerm -= Hoere; Lage.Laerm += Hoere; }
        void OnDestroy()
        {
            if (eins != this) return;
            eins = null;
            Gegner.Stelle = andere;
            Lage.Laerm -= Hoere;
        }
        void Hoere(Vector3 ort, float weite, Seite von) => horde?.Hoere(ort, weite, von);

        Gegner Stelle(Aufstellung a) => Infizierter.Einer(a.typ) ? Infizierter.Aufstellen(this, a) : andere?.Invoke(a);
        public void Melde(Infizierter p) { alle.Add(p); wer[p.hirn] = p; Lausche(); }
        public void Vergiss(Infizierter p) { alle.Remove(p); if (p.hirn == null) return; wer.Remove(p.hirn); horde?.Entferne(p.hirn); }
        public void Stirbt(Infizierter p) => Stimme?.Invoke(p, "tod");
        public IReadOnlyList<Infizierter> Alle => alle;

        Horde Baue()
        {
            Physics.SyncTransforms();
            var u = System.Diagnostics.Stopwatch.StartNew();
            var boden = new Hordenfeld.Boden(flaeche.min, flaeche.max, Taste);
            int frei = 0;
            foreach (bool f in boden.frei) if (f) frei++;
            if (frei < boden.frei.Length / 10) Debug.LogError($"HORDE: kaum begehbarer Boden gefunden ({frei} von {boden.frei.Length} Zellen)");
            Debug.Log($"HORDE Feld: {boden.nx} × {boden.nz} Zellen, {frei} frei, {u.ElapsedMilliseconds} ms");
            var h = new Horde(boden, this, 11);
            Werte(h);
            return h;
        }
        (bool, float) Taste(float x, float z)
        {
            float dx = x - flaeche.center.x, dz = z - flaeche.center.z, unten = flaeche.min.y;
            if (rund > 0 && dx * dx + dz * dz > rund * rund) return (false, unten);
            if (!Physics.Raycast(new Vector3(x, unten + decke, z), Vector3.down, out var t, decke + 3, Ebene.WELT, OHNE)) return (false, unten);
            var p = t.point;
            if (p.y < tiefste) return (false, p.y);
            // Schmal genug für Türen, breit genug, dass keine Schulter in der Wand steckt
            bool frei = t.normal.y > .55f && !Physics.CheckCapsule(p + Vector3.up * .74f, p + Vector3.up * 1.2f, .4f, Ebene.WELT, OHNE);
            // Steht dort etwas, über das niemand steigt?
            if (!frei && Physics.CheckSphere(new Vector3(x, unten + 2.2f, z), .42f, Ebene.WELT, OHNE)) return (false, Hordenfeld.Boden.WAND);
            return (frei, p.y);
        }
        static void Werte(Horde h)
        {
            if (KampfDaten.GegnerW == null) return;
            h.basis = KampfDaten.GegnerW.basis;
            h.stufe = KampfDaten.Stufe;
        }

        void Update()
        {
            if (horde == null) return;
            uhr.Restart();
            var s = Lage.spieler;
            var bild = new SpielerBild { ort = new Vector3(0, -999, 0) };
            if (s != null && s.Koerper) bild = new SpielerBild { ort = s.Koerper.position, auge = s.Auge, tempo = s.Tempo, geduckt = s.Geduckt, lebt = s.Lebt };
            horde.spieler = bild;
            Werte(horde);
            rest += Mathf.Min(Time.deltaTime, .1f);
            while (rest >= DT) { rest -= DT; horde.Schritt(DT); }
            for (int i = 0; i < alle.Count; i++) alle[i].Zeige(rest / DT, bild.auge);
            uhr.Stop();
            Millisekunden = (float)uhr.Elapsed.TotalMilliseconds;
            Aufraeumen(bild.ort);
        }

        /// Gefallene bleiben eine Weile liegen, höchstens vierzehn; verschwinden nur außer Sicht
        void Aufraeumen(Vector3 spieler)
        {
            int liegen = 0;
            foreach (var p in alle) if (!p.Lebt) liegen++;
            var k = liegen > 0 ? Camera.main : null;
            for (int i = 0; i < alle.Count; i++)
            {
                var p = alle[i];
                if (p.Lebt) continue;
                Lage.gegner.Remove(p); // erst jetzt: Während des Treffers darf noch jemand über die Liste laufen
                float seit = Time.time - p.TotSeit;
                if (seit < 3 || seit < LIEGEN && liegen <= LEICHEN) continue;
                var v = p.transform.position - spieler;
                bool gesehen = k && Vector3.Dot(k.transform.forward, v.normalized) > .4f && v.magnitude < 45;
                if (v.magnitude < 6 || gesehen && liegen <= LEICHEN * 2) continue;
                Destroy(p.gameObject);
                return; // höchstens einer je Bild
            }
        }

        // ---------- Was die Horde verlangt ----------
        bool IHordenwelt.Sicht(Vector3 a, Vector3 b) => !Physics.Linecast(a, b, Ebene.SICHT, OHNE);
        void IHordenwelt.Greift(Infiziertenhirn h)
        {
            if (!wer.TryGetValue(h, out var p)) return;
            p.koerper.Schuss();
            Stimme?.Invoke(p, "greifen");
        }
        void IHordenwelt.Trifft(Infiziertenhirn h, float schaden)
        {
            var s = Lage.spieler;
            if (s == null || !s.Lebt) return;
            var r = s.Koerper.position - h.ort;
            r.y = 0;
            var t = new Treffer { schaden = schaden, ort = s.Auge - Vector3.up * .3f, richtung = r.normalized, normale = -r.normalized, zone = Zone.Rumpf, von = Seite.Gegner, waffe = "griff", wucht = 20 };
            s.Treffe(t);
            s.Wackle(.35f);
        }
        void IHordenwelt.Laut(Infiziertenhirn h, string art) { if (wer.TryGetValue(h, out var p)) Stimme?.Invoke(p, art); }
    }
}
