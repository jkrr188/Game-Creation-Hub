using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mx
{
    public enum Phase { Start, Fahrt, Ziel }

    /// Eine Zeile der Rangliste. rivale = null ist der Spieler
    public class Rang { public Rivale rivale; public string name, zeit; public int nummer; public Color farbe; }

    /// Regeln eines Events, ohne Bild und ohne Eingabe: Startampel, Platz, Rückstand, K.o., Sturmfront, Geist, Zieleinlauf.
    /// Reihenfolge je 1/60 s: Ampel() vor dem Start, danach Fahrwerk.Schritt, Feld.Schritt, Schritt()
    public class Rennen
    {
        public const float AMPEL = 3;
        public static readonly Color BLAU = new(.13f, .30f, .82f);

        public readonly Lauf lauf;
        public readonly int stufe;
        public readonly Strecke T;
        public readonly Fahrwerk b;
        /// null in den Modi ohne Gegner
        public readonly Feld feld;
        public readonly Flow flow = new();
        /// Meldet, wen man gerade überholt hat
        public readonly Zweikampf zweikampf = new();
        /// Nur im Modus Front
        public readonly Front front;
        /// Bisherige Bestfahrt und die laufende Aufzeichnung (nur im Modus Geist)
        public readonly Geist geist;
        public Geist neuerGeist;

        public Phase phase;
        /// Sekunden bis zum Start, Rennzeit, Sekunden seit dem Zieleinlauf
        public float ampel, zeit, seitZiel;
        public int platz = 1, koRunde = 1;
        public Ergebnis ergebnis;
        /// Große Meldung in der Bildmitte, gut = Grund zur Freude
        public Action<string, bool> Meldung;
        public Action Los, Fertig;

        readonly Dictionary<Rivale, int> rausIn = new();
        readonly Dictionary<Rivale, Marken> marken = new();
        readonly Marken meine = new();
        readonly float startProg;

        /// Wann war jemand wo? Eine Marke alle 20 m, daraus der Abstand in Sekunden
        class Marken
        {
            public const float WEIT = 20;
            readonly List<float> t = new();
            public void Leere() => t.Clear();
            public void Merke(float weg, float zeit) { while (t.Count * WEIT <= weg) t.Add(zeit); }
            public int Letzte => t.Count - 1;
            public float Bei(int i) => t[i];
        }

        public Rennen(Lauf lauf, int stufe, Fahrwerk b, Feld feld = null, Geist geist = null)
        {
            this.lauf = lauf;
            this.stufe = stufe;
            this.b = b;
            this.feld = feld;
            this.geist = geist;
            T = b.T;
            if (lauf.modus == Modus.Front) front = new Front(Kampagne.Stufen[stufe].front);
            startProg = T.Start + (lauf.modus == Modus.Front ? T.L * (1 - Kampagne.FRONTWEG) : 0);
            // Der Start der Sturmfront darf nicht auf oder kurz vor einem Hindernis liegen
            if (lauf.modus == Modus.Front) for (int i = 0; i < 80 && (T.Bei(Mathf.Repeat(startProg, T.L), 25, 5) != null || Mathf.Abs(T.pts[T.Index(startProg)].k) > .001f); i++) startProg += 2;
            Neustart();
        }

        public bool Endlos => lauf.modus == Modus.Frei;
        public int Gesamt => 1 + (feld?.alle.Count ?? 0);
        /// Runden für die Anzeige „Runde 1/3“
        public int Runden => lauf.modus == Modus.KO ? Mathf.Max(1, feld?.alle.Count ?? 1) : lauf.runden;
        public int Runde => Endlos ? b.runde : Mathf.Min(b.runde, Runden);
        public float Sollzeit => Kampagne.Sollzeit(lauf, stufe);

        /// Alles auf Anfang. Fahrwerk.Neustart ruft der Aufrufer vorher auf
        public void Neustart()
        {
            phase = Phase.Start;
            ampel = AMPEL;
            zeit = seitZiel = 0;
            platz = koRunde = 1;
            ergebnis = null;
            rausIn.Clear();
            marken.Clear();
            meine.Leere();
            flow.Neustart();
            zweikampf.Neustart();
            if (feld != null) foreach (var r in feld.alle) marken[r] = new Marken();
            if (front != null)
            {
                Setze(b, startProg);
                front.Neustart(startProg);
            }
            geist?.Neustart();
            neuerGeist = lauf.modus == Modus.Geist ? new Geist() : null;
        }
        /// Stellt das Motorrad mitten auf der Strecke ab. Eine angefangene Runde gibt keine Rundenbestzeit
        static void Setze(Fahrwerk b, float prog)
        {
            var T = b.T;
            var p = T.Ort(Mathf.Repeat(prog, T.L), 0, out float yaw);
            b.x = p.x;
            b.y = p.y;
            b.z = p.z;
            b.yaw = b.hd = yaw;
            b.neig = T.Neigung(p.x, p.z, yaw, -.7f, .7f);
            b.s = Mathf.Repeat(prog, T.L);
            b.prog = prog;
            b.rundeGueltig = false;
        }

        /// Ein Schritt vor dem Start. true = jetzt geht es los
        public bool Ampel()
        {
            if (phase != Phase.Start) return false;
            ampel -= Fahrwerk.DT;
            if (ampel > 0) return false;
            phase = Phase.Fahrt;
            Los?.Invoke();
            return true;
        }

        /// Fliegender Start für Bilder, Messung und Vorführung
        public void OhneAmpel() { ampel = 0; phase = Phase.Fahrt; }

        public void Schritt()
        {
            if (phase == Phase.Ziel) { seitZiel += Fahrwerk.DT; return; }
            if (phase != Phase.Fahrt) return;
            zeit += Fahrwerk.DT;
            flow.Schritt(b);
            neuerGeist?.Merke(b);
            meine.Merke(b.prog - startProg, zeit);
            if (feld != null)
            {
                foreach (var r in feld.alle)
                {
                    if (r.raus) continue;
                    marken[r].Merke(r.b.prog - startProg, zeit);
                    if (!r.imZiel) zweikampf.Schritt(b, r, zeit);
                }
                platz = Platz();
            }
            if (front != null)
            {
                front.Schritt(b.prog, b.sturz > 0);
                if (front.Hat) { Ende(false, "Von der Front eingeholt"); return; }
            }
            if (lauf.modus == Modus.KO) { Ausscheiden(); return; }
            if (!Endlos && b.runde > lauf.runden) Ende(true, "");
        }

        /// Weiterfahren nach dem Neuladen: Der Platz stimmt schon an der Ampel
        public void ZaehlePlatz() { if (feld != null) platz = Platz(); }
        int Platz()
        {
            int n = 1;
            foreach (var r in feld.alle) if (!r.raus && (r.imZiel && r.zielzeit < zeit || r.b.prog > b.prog)) n++; // im selben Schritt über die Linie: Es zählt, wer weiter ist
            return n;
        }

        /// K.o.: Haben alle bis auf einen die Linie der Runde überquert, ist dieser eine raus
        void Ausscheiden()
        {
            float linie = T.Start + koRunde * T.L;
            int aktiv = 0, drueber = b.prog >= linie ? 1 : 0;
            Rivale letzter = null;
            foreach (var r in feld.alle)
            {
                if (r.raus) continue;
                aktiv++;
                if (r.b.prog >= linie) drueber++;
                if (letzter == null || r.b.prog < letzter.b.prog) letzter = r;
            }
            if (letzter == null || drueber < aktiv) return;
            if (b.prog < linie) { Ende(false, $"Ausgeschieden in Runde {koRunde}"); return; }
            rausIn[letzter] = koRunde++;
            feld.Raus(letzter);
            if (aktiv == 1) { Ende(true, ""); return; }
            Meldung?.Invoke(letzter.name + " ist raus", true);
        }

        /// Der Letzte im K.-o.-Rennen? Dann wird die Anzeige rot
        public bool Gefahr => phase == Phase.Fahrt && (lauf.modus == Modus.KO && platz == Gesamt - rausIn.Count || front != null && front.abstand < 20);

        /// Bricht ein laufendes Event ab (für die Prüfung und das Menü)
        public void Ende(bool geschafft, string grund)
        {
            if (phase == Phase.Ziel) return;
            phase = Phase.Ziel;
            if (feld != null) platz = Platz();
            float? diff = null;
            if (neuerGeist != null && geschafft)
            {
                neuerGeist.zeit = zeit;
                if (geist is { Da: true }) diff = zeit - geist.zeit;
            }
            ergebnis = new Ergebnis
            {
                geschafft = geschafft, grund = grund, zeit = zeit, platz = platz, gesamt = Gesamt, runde = lauf.modus == Modus.KO ? koRunde : Runde,
                perfekt = flow.perfekt, stuerze = b.stuerze, flow = flow.hoechst, knapp = front?.knapp ?? 0, geist = diff,
            };
            Fertig?.Invoke();
        }
        /// Schneller als der alte Geist (oder der erste): Diese Fahrt wird der neue
        public bool GeistNeu => ergebnis is { geschafft: true } && neuerGeist is { Da: true } && (geist is not { Da: true } || neuerGeist.zeit < geist.zeit);

        /// Nachbar in der Rangliste: vorn = true der vor dir, sonst der hinter dir. sek = Abstand (immer positiv), null = niemand
        public (Rivale r, float sek)? Nachbar(bool vorn)
        {
            if (feld == null) return null;
            Rivale best = null;
            foreach (var r in feld.alle)
            {
                if (r.raus || r.imZiel || r.b.prog > b.prog != vorn) continue;
                if (best == null || (vorn ? r.b.prog < best.b.prog : r.b.prog > best.b.prog)) best = r;
            }
            if (best == null) return null;
            // Die letzte Marke, an der beide schon waren
            var seine = marken[best];
            int i = Mathf.Min(meine.Letzte, seine.Letzte);
            return i < 0 ? (best, 0) : (best, Mathf.Abs(meine.Bei(i) - seine.Bei(i)));
        }

        /// Endstand. Wer noch unterwegs ist, bekommt keine erfundene Zeit
        public List<Rang> Rangliste()
        {
            var o = new List<Rang>();
            bool ko = lauf.modus == Modus.KO, verloren = ergebnis is { geschafft: false };
            o.Add(new Rang { name = "Du", nummer = 7, farbe = BLAU, zeit = verloren ? "raus" : ko ? "Sieger" : Wertung.Uhr(zeit, 2) });
            if (feld == null) return o;
            var andere = new List<Rivale>(feld.alle);
            andere.Sort((p, q) => p.raus != q.raus ? (p.raus ? 1 : -1) : p.raus ? rausIn[q] - rausIn[p]
                : p.imZiel != q.imZiel ? (p.imZiel ? -1 : 1) : p.imZiel ? p.zielzeit.CompareTo(q.zielzeit) : q.b.prog.CompareTo(p.b.prog));
            foreach (var r in andere)
            {
                string t = r.raus ? $"raus in Runde {rausIn[r]}" : r.imZiel ? Wertung.Uhr(r.zielzeit, 2) : ko ? "weiter" : "noch unterwegs";
                o.Add(new Rang { rivale = r, name = r.name, nummer = r.nummer, farbe = r.farbe, zeit = t });
            }
            // Der Spieler steht vorn in der Liste und rückt auf seinen Platz. Im Ziel zählt der gewertete, nicht wo er danach ausrollt
            int nach = (ergebnis?.platz ?? Platz()) - 1;
            var ich = o[0];
            o.RemoveAt(0);
            o.Insert(Mathf.Min(nach, o.Count), ich);
            return o;
        }
    }
}
