using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Kampf
{
    /// Einmal je Szene: rechnet alle Gegner in festen 1/60-s-Schritten und führt aus, was sie wollen
    public class Regie : MonoBehaviour, IAusfuehrung
    {
        public static Regie eins;
        const float DT = 1 / 60f;
        /// So lange liegen Gefallene, danach verschwinden sie außer Sicht des Spielers
        const float LIEGEN = 30;
        /// Versorgte und Ergebene bleiben länger und verschwinden nur weit weg (niemand soll sehen, wie sie sich auflösen)
        const float WEHRLOS = 90;

        public Fuehrung Fuehrung { get; private set; }
        /// Rechenzeit der Gegner im letzten Bild (ms), für die Anzeige der Bildrate
        public float Millisekunden { get; private set; }
        UnityUmwelt welt;
        readonly Dictionary<Hirn, Polizist> wer = new();
        readonly List<Polizist> alle = new();
        readonly System.Diagnostics.Stopwatch uhr = new();
        float rest;
        Schuss.Wurf echterWurf, huelle;

        public static Regie Hol() => eins ? eins : new GameObject("Regie").AddComponent<Regie>();

        void Awake()
        {
            if (eins && eins != this) { Destroy(this); return; }
            eins = this;
            welt = new UnityUmwelt();
            Fuehrung = new Fuehrung(welt, this);
            huelle = Wurf;
            var d = FindFirstObjectByType<Deckungen>();
            if (d) Fuehrung.deckung.Fuelle(d.punkte);
            else Debug.LogWarning("KI: keine Deckungspunkte in der Szene");
            Lausche();
        }
        void Lausche()
        {
            Lage.Laerm -= Fuehrung.Hoere;
            Lage.Laerm += Fuehrung.Hoere;
            Lage.Kugel -= Fuehrung.KugelFlog;
            Lage.Kugel += Fuehrung.KugelFlog;
        }
        void OnDestroy()
        {
            if (eins != this) return;
            eins = null;
            Lage.Laerm -= Fuehrung.Hoere;
            Lage.Kugel -= Fuehrung.KugelFlog;
            Kommandos.Leeren();
            if (Schuss.Granate == huelle) Schuss.Granate = echterWurf;
        }

        public Vector3 AufBoden(Vector3 p)
        {
            welt.netz = NavMesh.SamplePosition(p, out var t, 30, NavMesh.AllAreas);
            if (!welt.netz) { Debug.LogWarning("KI: kein Wegenetz in der Nähe, Gegner laufen geradeaus"); p.y = welt.Hoehe(p); return p; }
            p = t.position;
            p.y = welt.Hoehe(p);
            return p;
        }
        public void Melde(Polizist p) { alle.Add(p); wer[p.hirn] = p; Lausche(); }
        public void Vergiss(Polizist p) { alle.Remove(p); if (p.hirn == null) return; wer.Remove(p.hirn); Fuehrung.Entferne(p.hirn); }

        void Update()
        {
            HoerWuerfe();
            uhr.Restart();
            var s = Lage.spieler;
            var bild = new SpielerBild { ort = new Vector3(0, -999, 0) };
            if (s != null && s.Koerper) bild = new SpielerBild { ort = s.Koerper.position, auge = s.Auge, tempo = s.Tempo, geduckt = s.Geduckt, lebt = s.Lebt };
            Fuehrung.spieler = bild;
            if (KampfDaten.GegnerW != null)
            {
                Fuehrung.basis = KampfDaten.GegnerW.basis;
                Fuehrung.stufe = KampfDaten.Stufe;
                Fuehrung.granatenErlaubt = Lage.stufe > 0;
            }
            rest += Mathf.Min(Time.deltaTime, .1f);
            while (rest >= DT) { rest -= DT; Fuehrung.Schritt(DT); }
            float anteil = rest / DT;
            uhr.Stop();
            Millisekunden = (float)uhr.Elapsed.TotalMilliseconds;
            for (int i = 0; i < alle.Count; i++) alle[i].Zeige(anteil);
            Aufraeumen(bild.ort);
        }

        void Aufraeumen(Vector3 spieler)
        {
            for (int i = alle.Count - 1; i >= 0; i--)
            {
                var p = alle[i];
                bool lebt = p.Lebt;
                if (lebt && (p.Kampffaehig || p.WehrlosSeit < 0 || Time.time - p.WehrlosSeit < WEHRLOS)) continue;
                if (!lebt)
                {
                    Lage.gegner.Remove(p); // erst jetzt: Während des Treffers darf noch jemand über die Liste laufen
                    if (Time.time - p.TotSeit < LIEGEN) continue;
                }
                var v = p.transform.position - spieler;
                var k = Camera.main;
                if (v.magnitude > (lebt ? 35 : 12) && (!k || Vector3.Dot(k.transform.forward, v) < 0)) Destroy(p.gameObject);
            }
        }

        // ---------- Granaten hören: Wer nah am Landeplatz steht, rennt weg ----------
        void HoerWuerfe()
        {
            if (Schuss.Granate == huelle || Schuss.Granate == null) return;
            echterWurf = Schuss.Granate;
            Schuss.Granate = huelle;
        }
        void Wurf(Vector3 von, Vector3 tempo, float zuender, Seite seite)
        {
            echterWurf(von, tempo, zuender, seite);
            const float T = .08f;
            var p = von;
            var v = tempo;
            float t = 0;
            for (; t < zuender; t += T)
            {
                var q = p + v * T;
                if (Physics.Linecast(p, q, out var h, Ebene.WELT, QueryTriggerInteraction.Ignore))
                {   // sie springt noch ein Stück weiter
                    p = h.point + new Vector3(v.x, 0, v.z) * (h.normal.y > .5f ? .25f : -.1f);
                    break;
                }
                p = q;
                v.y += Physics.gravity.y * T;
            }
            Fuehrung.MeldeGranate(p, zuender);
        }

        // ---------- Was die Köpfe verlangen ----------
        void IAusfuehrung.Schiesse(Hirn h, Vector3 von, Vector3 ziel, bool scharf)
        {
            var p = wer[h];
            var w = p.waffe;
            w.dmg = Fuehrung.basis.damage * Fuehrung.stufe.schaden * h.art.schaden;
            var m = p.koerper.Muendung;
            p.koerper.Schuss();
            Schuss.Blitz?.Invoke(m, w.id, false);
            Schuss.Feuere?.Invoke(von, (ziel - von).normalized, w, .8f + Fuehrung.Z() * .4f, Seite.Gegner, m ? m.position : von);
        }
        void IAusfuehrung.HoltAus(Hirn h, float sekunden) => wer[h].koerper.Wirf(sekunden);
        void IAusfuehrung.Wirf(Hirn h, Vector3 von, Vector3 tempo) => Schuss.Granate?.Invoke(von, tempo, 2.4f, Seite.Gegner);
        void IAusfuehrung.Lade(Hirn h, float sekunden) => wer[h].koerper.Lade(sekunden);
        void IAusfuehrung.Laut(Hirn h, string art, float staerke) { if (wer.TryGetValue(h, out var p)) Leid.Gib(p, art, staerke); }
        void IAusfuehrung.Rufe(Hirn h, string art, string text) { if (wer.TryGetValue(h, out var p)) Kommandos.Rufe(p, art, text, h.ort + Vector3.up * 1.6f); }
    }
}
