using System.Collections.Generic;
using UnityEngine;

namespace Kampf
{
    /// Was der Trupp voneinander mitbekommt (nur mit Leid.an): Namen, Hilfe, Angst, letzte Worte
    public partial class Fuehrung
    {
        const int MAX_HELFER = 2;
        /// So viele Wehrlose hat der Spieler erschossen: Danach glaubt kaum noch einer, dass Aufgeben hilft
        public int gnadenlos;
        float sageAb;

        /// Neigung zum Aufgeben nach Stufe
        public float Ergebung => (stufe.id switch { "leicht" => 1.3f, "schwer" => .65f, _ => 1 }) / (1 + .5f * gnadenlos);

        /// Kein kampffähiger Kamerad mehr in der Nähe
        public bool Allein(Hirn ich)
        {
            foreach (var h in alle) if (h != ich && h.Kampffaehig && Taktik.Flach(h.ort, ich.ort) < 30) return false;
            return true;
        }

        partial void Erschuettere(Hirn opfer, ref bool gerufen) => gerufen = Miterleben(opfer, opfer.lebt ? .26f : .34f, Schlag.Gefallen);

        /// Ein Wehrloser ist tot: verblutet oder erschossen
        public void Ausgelitten(Hirn opfer, Schlag art)
        {
            if (art == Schlag.Hingerichtet) gnadenlos++;
            Miterleben(opfer, art == Schlag.Hingerichtet ? .3f : .1f, art);
        }

        bool Miterleben(Hirn opfer, float schwere, Schlag art)
        {
            Hirn nah = null;
            float best = 99;
            for (int i = 0; i < alle.Count; i++)
            {
                var h = alle[i];
                if (h == opfer || !h.Kampffaehig || Mathf.Abs(h.ort.y - opfer.ort.y) > 3.5f) continue;
                float d = Taktik.Flach(h.ort, opfer.ort);
                if (d > 25) continue;
                bool sieht = d < 5 || welt.Sicht(h.Auge, opfer.ort + new Vector3(0, .7f, 0));
                if (!sieht && d > 10) continue;
                h.Erlebe(opfer, schwere * (!sieht ? .35f : d < 12 ? 1 : .65f), art);
                if (d < best) { best = d; nah = h; }
            }
            if (nah == null) return false;
            nah.RufeNamen(opfer);
            if (opfer.lebt) SucheHelfer(opfer);
            return true;
        }
        /// Einer hat hingeworfen: Die anderen sehen, dass es geht
        public void Ansteckend(Hirn wer) { foreach (var h in alle) if (h != wer && h.Kampffaehig && Taktik.Flach(h.ort, wer.ort) < 15) h.Bange(.12f); }

        /// Der Nächste, der kann, läuft hin. Nicht jeder traut sich; der Verwundete fragt später wieder
        public void SucheHelfer(Hirn opfer)
        {
            if (opfer.helfer != null || opfer.versorgt || spieler.lebt && Taktik.Flach(spieler.ort, opfer.ort) < 6) return;
            Hirn bester = null;
            float best = 18;
            int dabei = 0;
            foreach (var h in alle)
            {
                if (h.hilft != null) dabei++;
                if (!h.KannHelfen || Mathf.Abs(h.ort.y - opfer.ort.y) > 3.5f) continue;
                float d = Taktik.Flach(h.ort, opfer.ort);
                if (d < best) { best = d; bester = h; }
            }
            if (bester == null || dabei >= MAX_HELFER || Z() > .55f) return;
            bester.Hilf(opfer);
        }

        // ---------- Worte ----------
        /// Rufname, bis jemand einen anderen vergibt (Hirn.rufname, Polizist.Rufname)
        public static readonly string[] NAMEN = { "Jonas", "Berger", "Timo", "Kessler", "Lukas", "Wendt", "Paul", "Hanno", "Marek", "Seidel", "Felix", "Brandt", "Niklas", "Ruben", "Vogt", "Emil", "Kranz", "Milan", "Arndt", "Simon" };
        static readonly Dictionary<string, string[]> WORTE = new()
        {
            ["mann"] = new[] { "{0}! Nein!", "{0}! Steh auf!", "Oh Gott, {0}!", "{0}? {0}!" },
            ["hilfe"] = new[] { "{0}, ich hol dich!", "Halt durch, {0}!", "Ich bin bei dir, {0}!" },
            ["zorn"] = new[] { "Das war {0}, du Schwein!", "Dafür stirbst du!", "Warum {0}? Warum?" },
            ["panik"] = new[] { "Ich kann das nicht!", "Raus hier! Ich will raus!", "Er bringt uns alle um!" },
            ["aufgeben"] = new[] { "Nicht schießen! Ich geb auf!", "Bitte! Ich bin unbewaffnet!", "Hör auf! Ich will nicht mehr!" },
            ["flehen"] = new[] { "Bitte nicht.", "Ich hab eine Tochter.", "Ich hab nur Befehle gehabt.", "Lass mich nach Hause.", "Bitte. Ich sag keinem was." },
            ["liegt"] = new[] { "Hilfe … bitte …", "Mir ist so kalt.", "Mama …", "Ich will nicht sterben.", "Sag ihr … sag ihr, dass …", "Mach, dass es aufhört." },
        };
        /// Wie Rufe, aber Worte unter Menschen: gehen vor Kommandos, nie zwei zugleich
        public void Sage(Hirn wer, string art, string name = null, bool eilig = false)
        {
            if (zeit < sageAb && !eilig) return;
            sageAb = zeit + 2.2f;
            rufAb = Mathf.Max(rufAb, zeit + 2);
            var t = WORTE[art];
            hand.Rufe(wer, art, string.Format(t[Mathf.Min(t.Length - 1, (int)(Z() * t.Length))], name));
        }
    }
}
