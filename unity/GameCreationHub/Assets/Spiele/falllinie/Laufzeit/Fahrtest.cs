using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Falllinie
{
    /// Fahrer für Tests und Vorführung. bremst = nimmt vor engen Kurven Tempo heraus, tritt = pedaliert
    public class Bot
    {
        readonly Fahrwerk b; public bool bremst = true, tritt = true, pumpt;
        public Bot(Fahrwerk f) { b = f; }
        public Steuer Denk()
        {
            var T = b.T; float vor = b.s + 4 + Mathf.Abs(b.tempo) * .32f, q = 0;
            if (b.tor < T.Tore.Count && T.Tore[b.tor].s - b.s < 26) q = T.Tore[b.tor].quer; // durchs Tor zielen
            var p = T.Ort(Mathf.Min(vor, T.L - 1), q, out _); float d = Mathf.Atan2(p.x - b.x, p.z - b.z) - b.hd; d = Mathf.Atan2(Mathf.Sin(d), Mathf.Cos(d));
            float zu = b.tempo - T.ecken[T.Index(b.s + b.tempo * .1f)]; var t = T.Bei(b.s, 10); bool rampe = t is { Springt: true };
            var e = new Steuer { gas = tritt ? 1 : 0, lenken = b.boden ? Mathf.Clamp(d * 2.6f, -1, 1) : 0, pad = true };
            if (bremst && !rampe && zu > 0) e.gas = -Mathf.Clamp(zu * .5f, .1f, 1);
            if (!b.boden) e.gas = 0;
            if (pumpt && b.boden && T.Bei(b.s) is { art: "wellen" }) e.pumpen = b.neig < Mathf.Atan(T.Grundsteigung(b.s)) - .02f;
            return e;
        }
    }

    /// Mensch an der Tastatur: sieht alles erst nach seiner Reaktionszeit, kennt nur gedrückt oder nicht und trifft nicht genau
    public class Mensch
    {
        public float blick = 1, zuLang, whip, hop; public bool bremst = true, hand = true;
        readonly Fahrwerk b; readonly System.Random r; readonly int spaet; readonly Queue<(float weg, float gas, bool luft, float dreh)> auge = new();
        float taste, gas = 1, seit, halt, yawAlt, springt; int seite; bool warLuft;
        public Mensch(Fahrwerk f, float reaktion, int saat) { b = f; spaet = Mathf.RoundToInt(reaktion / Fahrwerk.DT); r = new System.Random(saat); yawAlt = f.yaw; }
        static float Dreh(float a) => Mathf.Atan2(Mathf.Sin(a), Mathf.Cos(a));
        public Steuer Denk()
        {
            var T = b.T; float weit = (3.5f + Mathf.Abs(b.tempo) * .42f) * blick, q = b.tor < T.Tore.Count && T.Tore[b.tor].s - b.s < 25 ? T.Tore[b.tor].quer : 0;
            var p = T.Ort(Mathf.Min(b.s + weit, T.L - 1), q, out _); float dreh = Dreh(b.yaw - yawAlt) / Fahrwerk.DT; yawAlt = b.yaw;
            float zu = b.tempo - T.ecken[T.Index(b.s + b.tempo * .3f)] * .96f; bool rampe = T.Bei(b.s, 14) is { Springt: true };
            auge.Enqueue((Dreh(Mathf.Atan2(p.x - b.x, p.z - b.z) - b.hd), rampe || !bremst || zu < 0 ? 1 : zu > .8f ? -1 : 0, !b.boden, dreh)); if (auge.Count <= spaet) return new Steuer { gas = 1 };
            var a = auge.Dequeue(); seit += Fahrwerk.DT; halt -= Fahrwerk.DT; springt -= Fahrwerk.DT; if (a.luft && !warLuft) seite = r.NextDouble() < whip ? r.Next(2) * 2 - 1 : 0; warLuft = a.luft;
            if (a.luft) taste = seite;
            else if (!hand) taste = 0;
            else if (seit > .07f)
            {
                float d = a.weg - a.dreh * .14f, an = .07f + .02f * (float)r.NextDouble(), will = Mathf.Abs(d) > (taste != 0 && taste * d > 0 ? .03f : an) ? Mathf.Sign(d) : 0;
                if (will != taste)
                {
                    if (taste != 0 && zuLang > 0 && halt < -9 * Fahrwerk.DT) halt = zuLang * (.5f + (float)r.NextDouble());
                    if (taste == 0 || zuLang <= 0 || halt < Fahrwerk.DT * 1.5f) { taste = will; seit = 0; }
                }
            }
            if (!a.luft) gas = a.gas; if (springt < -1.5f && r.NextDouble() < hop * Fahrwerk.DT) springt = .25f;
            return new Steuer { gas = gas, lenken = taste, springen = springt > 0 };
        }
    }

    /// Automatischer Fahrtest ohne Bild. Ohne Unity: dotnet run -c Release --project unity/werkzeuge/mtbtest · im Programm: -fahrtest <datei>
    public static class Fahrtest
    {
        class Lauf
        {
            public Fahrwerk b; public float zeit, whip, ruck, neben, mitte, spitze, vmin = 99; public int n, zuck; public bool fertig;
            public List<(Teil t, float wo, Flugbericht q)> landet = new();
        }
        static string F(float v, string f = "0.0") => v.ToString(f, CultureInfo.InvariantCulture);
        static float Dreh(float a) => Mathf.Atan2(Mathf.Sin(a), Mathf.Cos(a));

        static Lauf Fahre(Strecke T, Werte w, Func<Fahrwerk, Func<Steuer>> wer, List<Vector4> hindernisse)
        {
            var b = new Fahrwerk(T, w); if (hindernisse != null) b.hindernisse.AddRange(hindernisse); var denk = wer(b); var l = new Lauf { b = b }; float yaw = b.yaw, rate = 0, ruhe = 0;
            b.Zurueckgesetzt += () => { ruhe = -.1f; yaw = b.yaw; };
            b.Landung += q => { var t = T.Teile.Find(f => f.Springt && q.name.StartsWith(f.name)); if (t != null) l.landet.Add((t, (b.s - t.Landung) / t.hang * 100, q)); };
            for (int i = 0; i < 60 * 420 && !b.imZiel; i++)
            {
                b.Schritt(denk()); if (float.IsNaN(b.x + b.y + b.tempo)) throw new Exception("ungültige Zahl bei " + b.s);
                l.whip = Mathf.Max(l.whip, Mathf.Abs(b.Whip)); float neu = Dreh(b.yaw - yaw) / Fahrwerk.DT; yaw = b.yaw; ruhe = b.boden && b.sturz <= 0 ? ruhe + Fahrwerk.DT : 0;
                if (ruhe > .15f) { l.ruck = Mathf.Max(l.ruck, Mathf.Abs(neu - rate)); if (Mathf.Abs(neu - rate) > .4f) l.zuck++; } rate = neu; if (b.sturz > 0) { ruhe = 0; continue; }
                l.n++; l.mitte += Mathf.Abs(b.quer); if (b.Neben) l.neben++; l.spitze = Mathf.Max(l.spitze, b.tempo); if (b.zeit > 5) l.vmin = Mathf.Min(l.vmin, b.tempo);
            }
            l.fertig = b.imZiel; l.zeit = b.zeit; return l;
        }
        static string Wo(List<(Teil t, float wo, Flugbericht q)> l)
        {
            var x = l.Where(q => q.wo < 0 || q.wo > 100).GroupBy(q => q.t.name).Select(g => $"{g.Key} {string.Join("/", g.Select(q => F(q.wo, "0")))} %").ToList();
            return x.Count > 0 ? " (" + string.Join(", ", x) + ")" : "";
        }
        static string Zeile(string name, List<Lauf> l)
        {
            var warum = string.Join(", ", l.SelectMany(a => a.b.sturzOrte.Select(q => q.warum + " bei " + (a.b.T.Bei(q.s, 14, 20)?.name ?? F(q.s, "0") + " m"))).GroupBy(q => q).Select(g => g.Key + (g.Count() > 1 ? $" {g.Count()}×" : "")));
            float n = l.Sum(a => a.n); var la = l.SelectMany(a => a.landet).ToList();
            return $"  {name,-19} {l.Count(a => a.fertig)}/{l.Count} im Ziel, {F(l.Average(a => a.zeit))} s, {F(l.Average(a => a.b.punkte), "0")} Punkte, Tore verpasst {F(l.Average(a => (float)a.b.verpasst))}, Stürze {l.Sum(a => a.b.stuerze)}, "
                + $"zurückgesetzt {l.Sum(a => a.b.resets)}, neben dem Weg {F(l.Sum(a => a.neben) * 100 / n)} %, Mitte ±{F(l.Sum(a => a.mitte) / n)} m, {F(l.Min(a => a.vmin) * 3.6f, "0")}–{F(l.Max(a => a.spitze) * 3.6f, "0")} km/h, "
                + $"Whip {F(l.Max(a => a.whip) * Mathf.Rad2Deg, "0")}°, zuckt {l.Sum(a => a.zuck)}× (Ruck {F(l.Max(a => a.ruck) * Mathf.Rad2Deg, "0")}°/s), zu kurz {la.Count(q => q.wo < 0)}, zu weit {la.Count(q => q.wo > 100)} von {la.Count}{Wo(la)}, sonst abgehoben {l.Sum(a => a.b.fluege.Count(q => q.name.StartsWith("Absprung") && q.zeit > .35f))}{(warum != "" ? " · " + warum : "")}";
        }

        public static string Alles(Werte w, Func<Strecke, List<Vector4>> wald = null)
        {
            var o = new StringBuilder(); var uhr = System.Diagnostics.Stopwatch.StartNew();
            for (int v = 0; v < 3; v++) Eine(new Strecke(v), w, o, wald); Handgriffe(new Strecke(0), w, o);
            o.Append($"Rechenzeit {uhr.ElapsedMilliseconds} ms"); return o.ToString();
        }
        static void Eine(Strecke T, Werte w, StringBuilder o, Func<Strecke, List<Vector4>> wald)
        {
            var h = wald?.Invoke(T); Lauf L(Func<Fahrwerk, Func<Steuer>> wer) => Fahre(T, w, wer, h);
            o.AppendLine($"{Strecke.NAMEN[T.variante].ToUpper()}: {F(T.L, "0")} m, {F(T.Hoehenmeter, "0")} m Höhenunterschied, {T.Teile.Count(t => t.Springt)} Sprünge, {T.Tore.Count} Tore, Feld {F(T.Feld.width, "0")} × {F(T.Feld.height, "0")} m");
            var alle = new List<Lauf>(); void Zeig(string n, params Lauf[] l) { o.AppendLine(Zeile(n, l.ToList())); alle.AddRange(l); }
            Zeig("sauber", L(b => new Bot(b).Denk)); Zeig("sauber + pumpt", L(b => new Bot(b) { pumpt = true }.Denk)); Zeig("ohne Bremse, rollt", L(b => new Bot(b) { bremst = false, tritt = false }.Denk)); Zeig("ohne Bremse, tritt", L(b => new Bot(b) { bremst = false }.Denk));
            foreach (var g in alle.SelectMany(a => a.landet).GroupBy(q => q.t))
                o.AppendLine($"    {g.Key.name,-18} {g.Key.art,-10} geplant {F(g.Key.vKante * 3.6f, "0")} km/h (geht mit {F(g.Key.min * 3.6f, "0")}–{F(g.Key.max * 3.6f, "0")}), {F(g.Average(q => q.q.weite))} m weit, {F(g.Average(q => q.q.zeit), "0.00")} s, landet bei {F(g.Min(q => q.wo), "0")}–{F(g.Max(q => q.wo), "0")} % vom Hang, Aufprall bis {F(g.Max(q => q.q.aufprall))}, Note {g.Min(q => q.q.note)}–{g.Max(q => q.q.note)}");
            Lauf M(int saat, Action<Mensch> art) => L(b => { var m = new Mensch(b, .13f + .035f * saat, saat); art(m); return m.Denk; });
            void Mensch(string n, Action<Mensch> art) => Zeig("Mensch " + n, M(1, art), M(2, art), M(3, art));
            Mensch("normal", m => { }); Mensch("lenkt früh", m => m.blick = 1.3f); Mensch("lenkt spät", m => m.blick = .75f); Mensch("drückt lang", m => m.zuLang = .12f); Mensch("whippt", m => m.whip = 1); Mensch("ohne Bremse", m => m.bremst = false); Mensch("springt viel", m => m.hop = .3f); Mensch("freihändig", m => m.hand = false);
        }

        /// Einzelne Handgriffe auf der ersten Strecke
        static void Handgriffe(Strecke T, Werte w, StringBuilder o)
        {
            const float DT = Fahrwerk.DT; o.AppendLine("HANDGRIFFE"); var t = T.Teile.Find(q => q.name == "Zielsprung");
            foreach (var (name, tu) in new (string, Func<float, Steuer, Steuer>)[]
            {
                ("Whip antippen", (q, e) => { e.lenken = q < .12f ? 1 : 0; return e; }), ("Whip 0,5 s halten", (q, e) => { e.lenken = q < .5f ? 1 : 0; return e; }), ("Whip nie loslassen", (q, e) => { e.lenken = 1; return e; }),
                ("Whip hin und her", (q, e) => { e.lenken = (int)(q / .25f) % 2 == 0 ? 1 : -1; return e; }), ("Nase hoch halten", (q, e) => { e.gas = q < .06f ? 0 : 1; return e; }), ("Nase runter halten", (q, e) => { e.gas = -1; return e; }),
            })
            {
                var b = new Fahrwerk(T, w); var bot = new Bot(b); b.Setze(t.s - 30, t.vRoll); b.tor = 99; float luft = 0, max = 0, wann = 0, rest = 0, nase = 0; Flugbericht q = default; bool da = false; b.Landung += l => { q = l; da = true; };
                for (int i = 0; i < 600 && !da && b.sturz <= 0; i++) { var e = bot.Denk(); e.pad = false; if (!b.boden) { luft += DT; e = tu(luft, e); rest = b.Whip; float flug = b.neig - Mathf.Atan2(b.vy, Mathf.Sqrt(b.vx * b.vx + b.vz * b.vz)); if (Mathf.Abs(flug) > Mathf.Abs(nase)) nase = flug; } b.Schritt(e); if (Mathf.Abs(b.Whip) > max) { max = Mathf.Abs(b.Whip); wann = luft; } }
                o.AppendLine($"  {name,-20} bis {F(max * 57.3f, "0")}° nach {F(wann, "0.00")} s, setzt mit {F(rest * 57.3f, "0")}° auf, Nase bis {F(nase * 57.3f, "0")}° gegen die Flugbahn, Note {q.note}, {q.punkte} Punkte{(b.stuerze > 0 ? " STURZ " + b.sturzOrte[0].warum : "")}");
            }
            float gerade = 0; for (int i = 40; i < T.N; i++) if (T.pts[i].k == 0 && T.Bei(T.pts[i].s, 20, 30) == null && T.pts[i].s > 480) { gerade = T.pts[i].s; break; }
            string Versuch(float v, int schritte, Func<int, Steuer> tu, Func<Fahrwerk, string> sag) { var b = new Fahrwerk(T, w); b.Setze(gerade, v); b.tor = 99; for (int i = 0; i < schritte && b.sturz <= 0; i++) b.Schritt(tu(i)); return sag(b); }
            string Hop(int halten) { var b = new Fahrwerk(T, w); b.Setze(gerade, 9); b.tor = 99; float hoch = 0, zeit = 0; for (int i = 0; i < 90; i++) { b.Schritt(new Steuer { springen = i < halten }); hoch = Mathf.Max(hoch, b.y - T.Hoch(b.x, b.z)); if (!b.boden) zeit += DT; } return $"{F(hoch * 100, "0")} cm hoch, {F(zeit, "0.00")} s"; }
            o.AppendLine($"  Bunny-Hop: getippt {Hop(4)}, 0,35 s geladen {Hop(21)}");
            string Um(float gew, float vorn) => Versuch(12, 90, i => new Steuer { vorn = vorn, gewicht = gew }, b => b.stuerze > 0 ? "über den Lenker" : $"heil, {F(b.tempo * 3.6f, "0")} km/h");
            o.AppendLine($"  Vorderbremse voll 1,5 s: {Um(0, 1)} · Gewicht hinten: {Um(1, 1)} · halb gezogen: {Um(0, .6f)} · 0,4 s getippt: {Versuch(12, 90, i => new Steuer { vorn = i < 24 ? 1 : 0 }, b => b.stuerze > 0 ? "über den Lenker" : "heil")} · beide Bremsen: {Versuch(12, 90, i => new Steuer { gas = -1 }, b => b.stuerze > 0 ? "STURZ" : $"heil, {F(b.tempo * 3.6f, "0")} km/h")}");
            var pt = T.Teile.Find(q => q.name == "Pumptrack"); foreach (var (n, art) in new[] { ("rollt", 0), ("tritt", 1), ("pumpt im Takt", 2), ("pumpt falsch herum", 3), ("hält gedrückt", 4) })
            {
                var b = new Fahrwerk(T, w); b.Setze(pt.s, 12); b.tor = 99; while (b.s < pt.ende && b.sturz <= 0) { bool ab = b.neig < Mathf.Atan(T.Grundsteigung(b.s)) - .02f; b.Schritt(new Steuer { gas = art == 1 ? 1 : 0, pumpen = art == 2 ? ab : art == 3 ? !ab : art == 4 }); }
                o.Append($"{(art == 0 ? "  Wellen mit 43 km/h hinein, heraus: " : " · ")}{n} {F(b.tempo * 3.6f)}");
            }
            o.AppendLine(" km/h");
        }

        /// Mit den Bäumen und Felsen aus Wald.cs (OHNE_WALD: nur im Prüf-Projekt, solange es die Datei nicht gibt)
        public static string Voll()
        {
#if OHNE_WALD
            return Alles(new Werte());
#else
            return Alles(new Werte(), Wald.Hindernisse);
#endif
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Los()
        {
            var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-mtbtest"); if (i < 0 || i + 1 >= a.Length || Application.isEditor) return;
            var t = Voll(); File.WriteAllText(a[i + 1], t); Debug.Log(t); Application.Quit();
        }
    }
}
