using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kampf
{
    /// Wellen: stellt wartende Gegner nach, sobald Platz ist. Nie mehr als „max“ gleichzeitig, höchstens einer je Takt und Platz.
    /// Reine Rechnung (zählen und aufstellen kommen von außen), darum ohne Unity prüfbar.
    /// In Missionen: var wellen = Plaetze.Nachrueck(M); wellen.Reihe(plaetze, 6, i => "soldat", "w1"); in Schritt: wellen.Schritt(dt)
    public class Nachrueck
    {
        class Wartender { public IList<Vector3> plaetze; public Aufstellung a; }

        readonly Func<int> lebend;
        readonly Func<Aufstellung, bool> stelle;
        readonly System.Random zufall;
        readonly int max;
        readonly float takt;
        readonly Queue<Wartender> schlange = new();
        readonly Vector3?[] letzte = new Vector3?[2];
        int letzteNr;
        float uhr;

        public int Wartend => schlange.Count;
        /// Wer noch kommt oder noch lebt
        public int Offen => schlange.Count + lebend();
        /// Lehnt Plätze ab, die der Spieler sieht (null = jeder Platz ist recht)
        public Func<Vector3, bool> geeignet;

        public Nachrueck(Func<int> lebend, Func<Aufstellung, bool> stelle, System.Random zufall, int max = 12, float takt = .4f)
        {
            this.lebend = lebend;
            this.stelle = stelle;
            this.zufall = zufall;
            this.max = max;
            this.takt = takt;
        }
        /// n Gegner anmelden. plaetze = mögliche Orte, typ(i) = Gegnertyp des i-ten
        public void Reihe(IList<Vector3> plaetze, int n, Func<int, string> typ, string trupp, string tag = null)
        {
            if (plaetze == null || plaetze.Count == 0) return;
            for (int i = 0; i < n; i++)
            {
                var a = new Aufstellung { typ = typ(i), alarm = true, jagt = true, trupp = trupp, tag = tag };
                schlange.Enqueue(new Wartender { plaetze = plaetze, a = a });
            }
        }
        public void Leere() => schlange.Clear();

        public void Schritt(float dt)
        {
            uhr -= dt;
            if (uhr > 0) return;
            uhr = takt;
            int platz = max - lebend();
            // zwei je Takt genügen, sonst stehen sie ineinander
            for (int k = 0; k < 2 && platz > 0 && schlange.Count > 0; k++, platz--)
            {
                var w = schlange.Dequeue();
                w.a.ort = Waehle(w.plaetze);
                stelle(w.a);
            }
        }
        Vector3 Waehle(IList<Vector3> plaetze)
        {
            var p = plaetze[zufall.Next(plaetze.Count)];
            for (int t = 0; t < 8 && plaetze.Count > 1 && (Belegt(p) || geeignet != null && !geeignet(p)); t++) p = plaetze[zufall.Next(plaetze.Count)];
            letzte[letzteNr = (letzteNr + 1) % letzte.Length] = p;
            return p;
        }
        /// Dort ist gerade erst einer erschienen
        bool Belegt(Vector3 p)
        {
            foreach (var q in letzte) if (q is { } l && (l - p).magnitude < .8f) return true;
            return false;
        }
    }
}
