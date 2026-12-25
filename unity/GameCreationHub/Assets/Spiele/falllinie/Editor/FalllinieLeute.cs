using System.Collections.Generic;
using System.Linq;
using Figuren;
using UnityEngine;

namespace Falllinie
{
    /// Zuschauer der Abfahrten: am Start, im Ziel und neben den zwei weitesten Sprüngen, zusammen etwa 40 je Strecke.
    /// Alle stehen hinter dem Absperrband und nicht in Bäumen oder Felsen. Figuren und Bewegung: Basis/Figuren/Publikum.cs
    public static class FalllinieLeute
    {
        /// Meter vom Wegrand: Das Band hängt bei 2,1 m, neben Sprüngen bleibt der Sturzraum frei
        const float HINTER_BAND = 2.7f, SPRUNG = 3.2f, TIEFE = 2.4f;

        public static Publikum.Person[] Plan(Strecke T)
        {
            var z = new Zufall(910 + T.variante);
            var leute = new List<Publikum.Person>();
            var hart = Wald.Von(T).alle.Where(p => !p.weit && p.art != Gewaechs.Farn).ToList();
            var pfosten = Wald.Pfosten(T).ToList();
            int letzter = -1;

            bool Frei(Vector3 q, float rand)
            {
                if (T.Abstand(q.x, q.z) < rand) return false; // eine andere Kehre liegt daneben
                foreach (var p in hart) if (Weit(q, p.x, p.z) < Wald.Halbmesser(p) + .55f) return false;
                foreach (var p in pfosten) if (Weit(q, p.x, p.z) < .7f) return false;
                foreach (var l in leute) if (Weit(q, l.ort.x, l.ort.z) < .72f) return false;
                // Am Steilhang neben dem Weg steht niemand
                float steil = Mathf.Max(Mathf.Abs(T.Hoch(q.x + .5f, q.z) - T.Hoch(q.x - .5f, q.z)), Mathf.Abs(T.Hoch(q.x, q.z + .5f) - T.Hoch(q.x, q.z - .5f)));
                return steil < .75f;
            }

            void Gruppe(int anzahl, float von, float bis, float rand)
            {
                int ziel = leute.Count + anzahl;
                for (int i = 0; i < 1200 && leute.Count < ziel; i++)
                {
                    float s = z.Z(von, bis), halb = T.pts[T.Index(s)].breite / 2 + rand;
                    float quer = (z.Ja(.5f) ? 1 : -1) * (halb + z.Z() * z.Z() * TIEFE);
                    var q = T.Ort(s, quer, out _);
                    if (!Frei(q, halb - .2f)) continue;
                    // Blick auf den Weg, etwas bergauf den Fahrern entgegen
                    var hin = T.Ort(s - 5, 0, out _) - q;
                    int wer;
                    do wer = z.I(0, Publikum.AUSSEHEN); while (wer % 8 == letzter);
                    letzter = wer % 8;
                    leute.Add(new()
                    {
                        ort = q + new Vector3(0, -.03f, 0), yaw = Mathf.Atan2(hin.x, hin.z) + z.Z(-.25f, .25f), groesse = z.Z(.95f, 1.05f),
                        koerper = wer, haltung = Publikum.Steht(z.Z()),
                    });
                }
            }

            Gruppe(8, T.Start + 4, T.Start + 20, HINTER_BAND);
            Gruppe(14, T.Ziel - 24, T.Ziel + 14, HINTER_BAND);
            foreach (var t in Spruenge(T)) Gruppe(9, t.Kante - 5, t.Landung + 5, SPRUNG);
            return leute.ToArray();
        }

        /// Die zwei weitesten Sprünge mit Abstand zueinander, zu Start und Ziel. Neben Holzstegen fällt der Hang ab, dort steht keiner
        public static List<Teil> Spruenge(Strecke T)
        {
            var o = new List<Teil>();
            foreach (var t in T.Teile.Where(t => t.Springt && t.art != "northshore" && t.s > T.Start + 40 && t.ende < T.Ziel - 50).OrderByDescending(t => t.luecke))
                if (o.Count < 2 && o.All(a => Mathf.Abs(a.s - t.s) > 60)) o.Add(t);
            return o;
        }

        static float Weit(Vector3 a, float x, float z) => Mathf.Sqrt((a.x - x) * (a.x - x) + (a.z - z) * (a.z - z));

#if !OHNE_UNITY
        public static void Baue(Transform welt, Strecke T)
        {
            var o = new GameObject("Zuschauer");
            o.transform.SetParent(welt, false);
            var p = o.AddComponent<Publikum>();
            p.daten = PublikumBau.Baue();
            p.leute = Plan(T);
            Debug.Log($"FALLLINIE Zuschauer {Strecke.NAMEN[T.variante]}: {p.leute.Length}");
        }

        /// Nach dem Bau des Rads: Die Leute schauen dem Fahrer nach
        public static void Schaut(Transform wurzel, Transform rad)
        {
            foreach (var p in wurzel.GetComponentsInChildren<Publikum>(true)) p.rad = rad;
        }
#endif
    }
}
