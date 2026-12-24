using System.Collections.Generic;
using UnityEngine;

namespace Sternensprung
{
    /// Spielt ein Level von allein. Für jeden Sprung rechnet er mit der echten Bewegung in einer Kopie der Welt voraus und nimmt den
    /// ersten Versuch, der sicher landet. Das Ergebnis ist eine Liste von Eingaben, die sich genau so abspielen lässt.
    /// So prüft sterntest, dass jeder Abstand zu schaffen ist, und das Programm fährt damit seine Prüf- und Fotoläufe
    public sealed class Bot
    {
        public enum Art { Lauf, Sprung, DoppelSpaet, Doppel, Weit, DoppelDash }
        public struct Plan { public int warte; public float seite; public Art art; public float rand; }
        public sealed class Etappe { public string von, nach; public Plan plan; public bool geschafft; public float sekunden, luft; }

        public readonly List<Eingabe> eingaben = new();
        public readonly List<Etappe> etappen = new();
        public bool angekommen;
        public float zeit;

        static readonly Art[] ARTEN = { Art.Lauf, Art.Sprung, Art.DoppelSpaet, Art.Doppel, Art.Weit, Art.DoppelDash };
        static readonly float[] SEITEN = { 0, 2.5f, -2.5f, 4.5f, -4.5f }, RAENDER = { .25f, .9f, 1.7f, 3 };
        static readonly int[] WARTEN = { 0, 25, 50, 80, 110, 145, 180, 230, 280, 340, 400 };

        /// Laufweg: begehbare Teile in der Reihenfolge der Liste, bis zur Insel mit dem Portal
        public static List<int> Weg(Level l)
        {
            var weg = new List<int>();
            Baustein ziel = System.Array.Find(l.teile, b => b.art == "ziel");
            foreach (var b in l.teile)
            {
                if (b.art is not ("insel" or "block" or "scheibe" or "band" or "wackel" or "bruecke" or "trampolin")) continue;
                if (b.mat == "fels" || b.r > 0 && b.art == "insel" && Nebenbei(l, b)) continue; // Wände und Bonus-Inseln
                if (b.art == "trampolin" && !Noetig(l, b)) continue;
                weg.Add(b.nr);
                if (b.art == "insel" && Eben(b.pos, ziel.pos) < b.r && Mathf.Abs(b.pos.y - ziel.pos.y) < 1) break;
            }
            weg.Add(ziel.nr);
            return weg;
        }
        static float Eben(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        /// Insel, auf die nur ein Trampolin führt, das nicht zum Portal hin liegt (Aussichtsinsel)
        static bool Nebenbei(Level l, Baustein b)
        {
            int i = b.nr;
            var portal = System.Array.Find(l.teile, x => x.art == "ziel").pos;
            if (Eben(b.pos, portal) < b.r && Mathf.Abs(b.pos.y - portal.y) < 1) return false;
            if (i < 1 || l.teile[i - 1].art != "trampolin") return false;
            for (int k = i + 1; k < l.teile.Length; k++)
                if (l.teile[k].art is "wackel" or "block" or "insel" or "scheibe") return l.teile[k].pos.y < b.pos.y - 3;
            return false;
        }
        static bool Noetig(Level l, Baustein t) => t.nr + 1 < l.teile.Length && !(l.teile[t.nr + 1].art == "insel" && Nebenbei(l, l.teile[t.nr + 1]));

        /// Rechnet das ganze Level durch und spielt das Ergebnis danach einmal in einem echten Lauf ab
        public static Bot Rechne(Level l, HeldWerte w)
        {
            var bot = new Bot();
            var lauf = new Lauf(l, w);
            for (int i = 0; i < 10; i++) bot.eingaben.Add(default);
            foreach (var _ in bot.eingaben) lauf.Schritt(default);
            bot.weg = Weg(l); bot.w = w;
            int ab = lauf.held.boden?.b.nr == bot.weg[0] ? 1 : 0;
            if (bot.Gehe(ab, lauf.welt, lauf.held) < bot.weg.Count) return bot;
            for (int i = 0; i < 40; i++) bot.eingaben.Add(default);
            lauf = new Lauf(l, w);
            foreach (var e in bot.eingaben) if (!lauf.fertig) lauf.Schritt(e);
            bot.angekommen = lauf.fertig && lauf.stuerze == 0; bot.zeit = lauf.zeit; bot.sterne = lauf.sterne;
            return bot;
        }
        List<int> weg; HeldWerte w; public int sterne;

        /// Alle Etappen ab i. Klappt eine nicht (der Aufzug ist gerade oben, und auf der Bröckelplatte kann man nicht warten),
        /// geht er bis zu zwei Etappen zurück und wartet dort länger. Rückgabe: erste Etappe, an der es scheitert
        int Gehe(int i, Welt welt, Held held)
        {
            if (i >= weg.Count) return i;
            var ziel = level(welt, weg[i]); int warte = 0, weiteste = i;
            int e0 = etappen.Count, n0 = eingaben.Count;
            for (int versuch = 0; versuch < 9; versuch++)
            {
                var e = new Etappe { von = held.boden != null ? Name(held.boden.b) : "Luft", nach = Name(ziel) };
                etappen.Add(e);
                e.geschafft = Suche(welt, held, weg[i], w, 1, out e.plan, out var folge, out e.luft, null, warte);
                if (!e.geschafft) { if (versuch > 0) etappen.RemoveAt(etappen.Count - 1); return weiteste; }
                e.sekunden = folge.Count * Held.DT;
                eingaben.AddRange(folge);
                var w2 = welt.Kopie(); var h2 = held.Kopie(w2);
                foreach (var x in folge) { w2.Schritt(Held.DT, w.plattformTempo); h2.Schritt(x); foreach (var t in w2.teile) if (t.stauch > 0 && t.bewegt) t.stauch = 0; }
                int bis = Gehe(i + 1, w2, h2);
                if (bis >= weg.Count) return bis;
                weiteste = Mathf.Max(weiteste, bis);
                if (bis > i + 2 || i < 1) return weiteste;
                warte = e.plan.warte + 40;
                if (versuch == 8) return weiteste;
                etappen.RemoveRange(e0, etappen.Count - e0); eingaben.RemoveRange(n0, eingaben.Count - n0);
            }
            return weiteste;
        }
        static Baustein level(Welt w, int nr) => w.teile[nr].b;
        static string Name(Baustein b) => $"{b.art} {b.nr}";

        /// Ersten Plan finden, mit dem die Figur auf dem Teil `nach` landet und dort `ruhig` stehen kann
        public static bool Suche(Welt welt, Held held, int nach, HeldWerte w, int ruhig, out Plan plan, out List<Eingabe> folge, out float luft, Vector3? stern = null, int abWarte = 0,
            float nurRand = -1, Art hoechstens = Art.DoppelDash)
        {
            bool faehrt = welt.teile[nach].bewegt || held.boden is { bewegt: true } || welt.gefahren.Exists(g => g.b.art == "balken" && Eben(g.pos, held.pos) < 14);
            foreach (int mehr in faehrt ? WARTEN : new[] { 0 })
            {
                int warte = mehr + abWarte;
                foreach (float seite in SEITEN)
                    foreach (float rand in nurRand > 0 ? new[] { nurRand } : RAENDER)
                        foreach (var art in ARTEN)
                        {
                            if (art == Art.Lauf && rand > .3f && nurRand < 0 || art > hoechstens) continue;
                            if (held.boden is { b: { art: "wackel" } } && warte > 0) continue;
                            plan = new Plan { warte = warte, seite = seite, art = art, rand = rand };
                            folge = Versuche(welt, held, nach, plan, w, ruhig, out luft, stern);
                            if (folge != null) return true;
                        }
            }
            plan = default; folge = null; luft = 0;
            return false;
        }

        static List<Eingabe> Versuche(Welt vorlage, Held start, int nach, Plan p, HeldWerte w, int ruhig, out float luft, Vector3? stern)
        {
            var welt = vorlage.Kopie(); var h = start.Kopie(welt); var ziel = welt.teile[nach];
            var folge = new List<Eingabe>(400); var von = h.pos; luft = 0;
            int steht = 0; bool gesprungen = !h.amBoden, doppelt = false, gedasht = false, hatStern = stern == null;
            // Umweg: ein Punkt seitlich der direkten Linie
            var hin = Ziel(ziel, h.pos); var quer = new Vector3(hin.z - von.z, 0, von.x - hin.x).normalized;
            var ueber = Vector3.Lerp(von, hin, .5f) + quer * p.seite; bool vorbei = p.seite == 0 || Eben(von, hin) < 5;
            for (int i = 0; i < 560; i++)
            {
                var e = new Eingabe();
                if (i >= p.warte)
                {
                    var auf = stern ?? Ziel(ziel, h.pos);
                    if (!vorbei && Eben(h.pos, ueber) < 1) vorbei = true;
                    if (!vorbei) auf = ueber;
                    var d = new Vector2(auf.x - h.pos.x, auf.z - h.pos.z); float weit = d.magnitude;
                    // Am Ziel sanft abbremsen, in der Luft auch gegensteuern
                    var soll = d * (vorbei ? 5 : 20); if (soll.magnitude > w.speed) soll = soll * (w.speed / soll.magnitude);
                    if (h.amBoden) e.lauf = soll * (1 / w.speed);
                    else
                    {
                        var fehlt = new Vector2(soll.x - h.tempo.x - h.schwung.x, soll.y - h.tempo.z - h.schwung.z);
                        e.lauf = soll * (1 / w.speed) + fehlt * .12f; if (e.lauf.magnitude > 1) e.lauf = e.lauf * (1 / e.lauf.magnitude);
                    }
                    bool aufZiel = h.amBoden && Auf(h.boden, ziel);
                    if (h.amBoden && !gesprungen && !aufZiel && vorbei && p.art != Art.Lauf && AmRand(welt, h, d, weit, p.rand))
                    {
                        if (p.art == Art.Weit && !gedasht) { e.dash = true; gedasht = true; }
                        else { e.springen = true; gesprungen = true; }
                    }
                    else if (gesprungen && !doppelt && !h.amBoden && p.art >= Art.DoppelSpaet && p.art != Art.Weit && h.tempo.y < (p.art == Art.DoppelSpaet ? -7 : 0)) { e.springen = true; doppelt = true; }
                    else if (doppelt && !gedasht && p.art == Art.DoppelDash && h.tempo.y < 1) { e.dash = true; gedasht = true; }
                    e.halten = true;
                }
                folge.Add(e);
                welt.Schritt(Held.DT, w.plattformTempo); h.Schritt(e);
                if (!h.amBoden) luft += Held.DT;
                if (h.pos.y < Mathf.Min(von.y, ziel.pos.y) - 6 || w.gefahren && welt.Gefahr(h.pos) != null) return null;
                if (stern is { } s && (h.pos + Vector3.up * Held.MITTE - s).magnitude < 1.7f) hatStern = true;
                if (stern != null && hatStern) return folge;
                if (ziel.b.art == "ziel") { if ((h.pos + Vector3.up * Held.MITTE - ziel.pos - Vector3.up * 1.9f).magnitude < 1.7f) return folge; continue; }
                if (ziel.Trampolin) { if (!h.amBoden && ziel.stauch > .99f) return folge; continue; }
                steht = h.amBoden && Auf(h.boden, ziel) ? steht + 1 : 0;
                if (h.amBoden && !Auf(h.boden, ziel) && gesprungen && h.luftZeit <= 0 && folge.Count > p.warte + 12 && luft > .1f) return null; // woanders gelandet
                if (steht > ruhig * 6) return folge;
            }
            return null;
        }

        /// Steht er auf dem Ziel oder auf einer Fahne, die darauf steht?
        static bool Auf(Teil boden, Teil ziel) => boden == ziel || boden?.b.art == "checkpoint" && Eben(boden.pos, ziel.pos) < ziel.weite && Mathf.Abs(boden.pos.y - ziel.pos.y) < .5f;

        /// Hört der Boden in Laufrichtung gleich auf (oder ist man schon nah genug am Ziel)?
        static bool AmRand(Welt welt, Held h, Vector2 d, float weit, float rand)
        {
            if (weit < 1e-3f) return true;
            var r = new Vector3(d.x / weit, 0, d.y / weit);
            var p = h.pos + Vector3.up * .3f;
            return !welt.Boden(p + r * rand, 0, out float y, out var t) || h.pos.y - y > .6f || t != h.boden && t.b.art is not ("checkpoint" or "deko");
        }

        /// Wohin auf dem Teil: kleine Plattformen Mitte, Inseln und Bänder ein Stück hinter dem nächsten Rand, Brücken das ferne Ende
        static Vector3 Ziel(Teil t, Vector3 von)
        {
            var b = t.b;
            if (b.art == "bruecke") return t.pos + b.bis * (Eben(von, t.pos) < 1.2f || Eben(von, t.pos + b.bis) < Eben(t.pos, t.pos + b.bis) ? .97f : 0);
            if (b.art == "insel")
            {
                var d = von - t.pos; d.y = 0; float l = d.magnitude;
                return t.pos + (l > .01f ? d / l : Vector3.zero) * Mathf.Min(l, Mathf.Max(0, b.r - 2.2f));
            }
            if (b.art is "band" or "block" && b.groesse.z > 5)
            {
                // langes Teil: nächster Punkt auf der Mittellinie
                var v = t.Vorn; float s = Mathf.Clamp(Vector3.Dot(von - t.pos, v), -b.groesse.z / 2 + 1.2f, b.groesse.z / 2 - 1.2f);
                return t.pos + v * s;
            }
            return t.pos;
        }
    }
}
