using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

/// Fährt wie Mensch an der Tastatur, nutzt aber die Momente: Strg in der Rampe und kurz vor der Kante los, im Flug vom Gas und genau zur Landung wieder drauf, Kurven außen im Anlieger.
/// klug = nimmt den Scrub, wo gleich hinter dem Sprung eine Kurve kommt, und drückt sonst ab. trifft 0…1 = wie genau (1 = ±15 ms, 0 = ±150 ms)
public class Koenner
{
    readonly Fahrwerk b; readonly Mensch m; readonly System.Random r; float fehler, landeFehler; bool warLuft; readonly float streut; float luft;
    public bool druckt = true, landet = true, wall = true, scrubt, klug;
    public Koenner(Fahrwerk f, int saat, float trifft = .8f) { b = f; m = new Mensch(f, .15f + .0125f * saat, saat); r = new System.Random(saat * 31); streut = Mathf.Lerp(.15f, .015f, trifft); Neu(); }
    void Neu() { fehler = (float)(r.NextDouble() * 2 - 1) * streut; landeFehler = (float)(r.NextDouble() * 2 - 1) * streut; }
    static bool Enge(Strecke T, Hindernis f) { float l = f.s + f.rampe + f.luecke + f.hang * .5f; for (float w = 0; w < 45; w += 5) if (T.ecken[T.Index(l + w)] < f.vKante * .8f) return true; return false; }
    public Steuer Denk()
    {
        var T = b.T; int i = Mathf.Max(0, T.nah[T.Zelle(b.x, b.z)]); float soll = wall ? -Mathf.Sign(T.pts[T.Index(b.s + 6)].k) * (Mathf.Abs(T.pts[T.Index(b.s + 6)].k) > .022f && (T.neigAnteil?[T.Index(b.s + 6)] ?? 1) > .6f ? .18f * T.Halb(b.s) : 0) : 0; m.seite = Mathf.MoveTowards(m.seite, soll, 7 * Fahrwerk.DT); m.vorsicht = -b.kick; /* die Bremse beißt jetzt besser */ m.mut = .93f + .04f * b.kick + .05f * b.anDruck + (soll != 0 ? .035f : 0);
        var e = m.Denk(); if (b.boden && warLuft) Neu(); warLuft = !b.boden; luft = b.boden ? 0 : luft + Fahrwerk.DT;
        if (b.boden) { foreach (var f in T.teile) if (f.max > 0 && b.s > f.s - 6 && b.s < f.s + f.rampe + 1) { float bis = (f.s + f.rampe - b.s) / Mathf.Max(5, b.tempo); if (klug) scrubt = Enge(T, f); if (scrubt) { e.vorn = true; e.lenken = bis < .2f ? 1 : 0; } else if (druckt) e.vorn = bis > .11f + fehler; } }
        else { if (scrubt) e.lenken = luft < .25f ? 1 : 0; if (landet) { float t = 0; for (; t < 1; t += .02f) if (b.y + b.vy * t - b.B.schwerkraft * t * t / 2 <= T.Hoch(b.x + b.vx * t, b.z + b.vz * t)) break; bool platz = T.ecken[T.Index(b.s + b.tempo * t + 12)] > b.tempo; /* vor einer engen Kurve bremst er lieber */ e.gas = t < .07f + landeFehler && platz ? 1 : 0; } }
        return e;
    }
}

/// Abschnitt MOMENTE (`-- momente`): Was bringt ein Treffer, und was kostet es, keinen zu suchen?
static partial class Radtest
{
    struct Flugbild { public float hoch, zeit, weite, danach, wo, auf, kick; public int daneben; public string sturz; }
    static Flugbild Einer(Strecke S, Hindernis f, string bike, Action<Koenner> wie, float los = float.NaN, bool sim = false)
    {
        var b = new Fahrwerk(S, Werte(bike)); var q = new Flugbild(); b.Aufsetzen(f.s - 40, f.v0 * .97f); var m = wie == null ? null : new Koenner(b, 1, 1) { wall = false }; wie?.Invoke(m); var nur = new Mensch(b, .15f, 1); Sprung g = default; bool da = false; float kante = b.y;
        float oben = 0; b.Absprung += () => { if (!da) { kante = b.y; oben = 0; } }; b.Landung += l => { if (da || l.zeit < .5f) return; da = true; g = l; q.wo = (b.s - f.s - f.rampe - f.luecke) / f.hang; }; int nach = 0;
        for (int i = 0; i < 600 && nach < 36; i++) { var e = m == null ? nur.Denk() : m.Denk(); if (da) { e.gas = 1; e.lenken = 0; } if (!float.IsNaN(los) && b.boden && !da) { float bis = (f.s + f.rampe - b.s) / Mathf.Max(5, b.tempo); e.vorn = b.s > f.s - 6 && bis > los; } b.Schritt(e); if (!b.boden && !da) oben = Mathf.Max(oben, b.y - kante); if (da) { nach++; q.kick = Mathf.Max(q.kick, b.kick); } if (b.sturz > 0) { q.sturz = b.sturzOrte[0].warum; break; } }
        q.hoch = oben; q.zeit = g.zeit; q.weite = g.weite; q.auf = g.aufprall; q.daneben = g.daneben; q.danach = b.tempo * 3.6f; return q;
    }
    static string Zeig(Flugbild q) => $"{q.hoch:0.0} m hoch, {q.zeit:0.00} s, {q.weite:0} m, im Hang bei {q.wo * 100:0} %, Aufprall {q.auf:0.0}, 0,6 s später mit Gas {q.danach:0} km/h, kick {q.kick:0.00}{(q.daneben != 0 ? q.daneben < 0 ? " ZU KURZ" : " ZU WEIT" : "")}{(q.sturz != null ? " STURZ " + q.sturz : "")}";

    public static int Momente(string[] a)
    {
        fehler = 0; Console.WriteLine("MOMENTE"); var mehr = new List<float>(); int daneben = 0, sturz = 0; float zeitScrub = 0; int nS = 0;
        foreach (string id in new[] { "heide", "grube", "wald" })
        {
            Strecken.Aktiv = id; var S = new Strecke(id);
            // Ganze Runden: derselbe Fahrer faul, mit Abdruck und Landung, mit Scrub. Mittel je Sprung
            var was = new Dictionary<string, List<Sprung>>[3]; for (int w = 0; w < 3; w++)
            {
                was[w] = new(); for (int saat = 1; saat <= 2; saat++)
                {
                    var b = new Fahrwerk(S, new MotorradWerte()); var m = new Mensch(b, .15f, saat); var k = new Koenner(b, saat, 1) { wall = false, druckt = w == 1, scrubt = w == 2 }; int r = 0; b.Runde += _ => r++; int ww = w; b.Landung += q => { if (q.zeit > .6f && S.teile.Any(f => f.max > 0 && q.name.StartsWith(f.name))) { string n = q.name.Split(" · ")[0]; if (!was[ww].ContainsKey(n)) was[ww][n] = new(); was[ww][n].Add(q); } };
                    for (int i = 0; i < 60 * 200 && r < 2; i++) b.Schritt(w == 0 ? m.Denk() : k.Denk()); sturz += w > 0 ? b.stuerze : 0;
                }
            }
            foreach (var f in S.teile.Where(f => f.max > 0 && was.All(w => w.ContainsKey(f.name))))
            {
                float M(int w, Func<Sprung, float> q) => was[w][f.name].Average(q); mehr.Add(M(1, q => q.hoehe) / M(0, q => q.hoehe)); zeitScrub += M(2, q => q.zeit) / M(0, q => q.zeit); nS++; daneben += was[1][f.name].Count(q => q.daneben != 0) + was[2][f.name].Count(q => q.daneben != 0);
                Console.WriteLine($"  {id,-5} {f.name,-15}" + string.Concat(new[] { "faul", "Abdruck", "Scrub" }.Select((n, w) => $" | {n} {M(w, q => q.hoehe):0.0} m hoch, {M(w, q => q.zeit):0.00} s, {M(w, q => q.weite):0} m, Aufprall {M(w, q => q.aufprall):0.0}{(was[w][f.name].Any(q => q.daneben != 0) ? " DANEBEN" : "")}")));
            }
        }
        float m1 = mehr.Average(); Pruef(m1 is > 1.22f and < 1.45f && mehr.Min() > 1.05f, $"Abdrücken, genau getroffen: {(m1 - 1) * 100:0} % höher über der Kante (je Sprung {(mehr.Min() - 1) * 100:0} bis {(mehr.Max() - 1) * 100:0} %)");
        Pruef(daneben <= nS / 4 && sturz <= 1, $"Mit Abdruck oder Scrub: {daneben}-mal neben dem Hang, {sturz} Stürze bei {nS * 8} Sprüngen"); Pruef(zeitScrub / nS < .95f, $"Scrub: {(1 - zeitScrub / nS) * 100:0} % kürzer in der Luft");
        {   // Zeitpunkt: weich und ohne Zufall
            Strecken.Aktiv = "heide"; var S = new Strecke("heide"); var f = S.Rolle("tisch"); var h = new List<float>(); string zeile = ""; foreach (float los in new[] { -.1f, .03f, .06f, .09f, .12f, .15f, .2f, .25f, .3f, .4f, .5f }) { var q = Einer(S, f, "donner", null, los); h.Add(q.hoch); zeile += $" · {los:0.00} s {q.hoch:0.0} m"; } float ohne = Einer(S, f, "donner", null).hoch;
            Pruef(h[3] > ohne * 1.2f && h[4] > ohne * 1.2f && h[7] < h[4] && h[9] < h[7] + .01f && h[9] < ohne * 1.1f && h[10] < ohne * 1.03f, $"Whip-Table, Strg so lange vor der Kante los (ohne {ohne:0.0} m){zeile}");
        }
        {   // Guete des Moments: genau = voll, zu früh und im letzten Augenblick deutlich weniger
            Strecken.Aktiv = "heide"; var S = new Strecke("heide"); var f = S.Rolle("tisch"); var g = new List<float>();
            foreach (float los in new[] { .02f, .11f, .15f, .28f }) { var b = new Fahrwerk(S, Werte("donner")); b.Aufsetzen(f.s - 40, f.v0 * .97f); var nur = new Mensch(b, .15f, 1); float guete = 0; b.Moment += (art, w) => { if (art == "abdruck") guete = w; }; for (int i = 0; i < 200 && (b.boden || b.s < f.s); i++) { var e = nur.Denk(); float bis = (f.s + f.rampe - b.s) / Mathf.Max(5, b.tempo); e.vorn = b.s > f.s - 12 && bis > los; b.Schritt(e); } g.Add(guete); }
            Pruef(g[1] > .9f && g[2] > .9f && g[0] is > .3f and < .8f && g[3] is > .05f and < .6f, $"Güte beim Loslassen 0,02 s · 0,11 s · 0,15 s · 0,28 s vor der Kante: {string.Join(" · ", g.Select(x => x.ToString("0.00")))}");
        }
        foreach (string id in new[] { "heide", "grube", "wald" })
        {
            Strecken.Aktiv = id; var S = new Strecke(id); var bm = new Bewuchs(S).Hindernisse().ToList(); var was = new (string name, Func<Fahrwerk, int, Func<Steuer>> wer)[]
            {
                ("faul", (b, s) => new Mensch(b, .15f + .0125f * s, s).Denk), ("trifft oft", (b, s) => new Koenner(b, s, .4f) { scrubt = true }.Denk), ("trifft genau", (b, s) => new Koenner(b, s, .9f) { scrubt = true }.Denk),
                ("nur Abdruck", (b, s) => new Koenner(b, s, .9f) { landet = false, wall = false }.Denk), ("nur Landung", (b, s) => new Koenner(b, s, .9f) { druckt = false, wall = false }.Denk), ("nur Anlieger", (b, s) => new Koenner(b, s, .9f) { druckt = false, landet = false }.Denk), ("Abdruck + Scrub", (b, s) => new Koenner(b, s, .9f) { klug = true }.Denk),
            };
            var zeit = new float[was.Length]; var runden = was.Select(_ => new List<float>()).ToArray(); /* mittlere Runde (Median): Stürze zählen eigens */ var st = new int[was.Length]; var n = new int[was.Length]; var treffer = new Dictionary<string, int>[was.Length]; var wo = new string[was.Length]; for (int i = 0; i < was.Length; i++) treffer[i] = new(); const int SAATEN = 8;
            Parallel.For(0, was.Length * SAATEN, new ParallelOptions { MaxDegreeOfParallelism = 3 }, j =>
            {
                int w = j / SAATEN, saat = j % SAATEN + 1; var b = new Fahrwerk(S, new MotorradWerte()) { baeume = bm, relief = new Relief(S, saat), spuren = false }; var d = was[w].wer(b, saat); int r = 0; var z = new List<float>(); b.Runde += t => { if (r++ > 0) z.Add(t); }; var h = new Dictionary<string, int>(); b.Moment += (art, g) => { if (g > .5f) h[art] = h.GetValueOrDefault(art) + 1; }; for (int i = 0; i < 60 * 320 && r < 3; i++) b.Schritt(d());
                lock (zeit) { runden[w].AddRange(z); st[w] += b.stuerze; foreach (var (k, v) in h) treffer[w][k] = treffer[w].GetValueOrDefault(k) + v; wo[w] += string.Concat(b.sturzOrte.Select(q => $" {q.warum} {q.s:0}")); }
            });
            for (int i = 0; i < was.Length; i++) { runden[i].Sort(); n[i] = 1; zeit[i] = (runden[i][runden[i].Count / 2] + runden[i][(runden[i].Count - 1) / 2]) / 2; }
            for (int i = 0; i < was.Length; i++) Console.WriteLine($"  {id,-6} {was[i].name,-16} {zeit[i] / Mathf.Max(1, n[i]):0.0} s ({(zeit[i] / Mathf.Max(1, n[i]) / (zeit[0] / Mathf.Max(1, n[0])) - 1) * 100:+0.0;-0.0} %), Stürze {st[i]}{wo[i]} · " + string.Join(", ", treffer[i].OrderBy(k => k.Key).Select(k => $"{k.Key} {k.Value / (3f * SAATEN):0.0}")) + " je Runde");
            float ge = 1 - zeit[2] / n[2] / (zeit[0] / n[0]); Pruef(ge is > .01f and < .08f && st[2] <= st[0] + 2, $"{id}: Wer trifft, ist {ge * 100:0.0} % schneller");
        }
        Console.WriteLine(fehler == 0 ? "MOMENTE: ALLES GRÜN" : $"MOMENTE: {fehler} FEHLER"); return fehler;
    }
}
