// Nachttest: Horde auf der Insel und alle drei Einsätze mit Testspielern. Ausgang 1, wenn etwas nicht stimmt
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Kampf;
using UnityEngine;

static class Los
{
    static int fehler;
    static void Pruef(bool ok, string was) { Console.WriteLine((ok ? "OK    " : "FEHLT ") + was); if (!ok) fehler++; }

    class Still : IHordenwelt
    {
        public Insel insel;
        public int griffe, treffer;
        public Func<bool> blind;
        public bool Sicht(Vector3 a, Vector3 b) => insel.Sicht(a, b);
        public void Greift(Infiziertenhirn w) => griffe++;
        public void Trifft(Infiziertenhirn w, float s) => treffer++;
        public void Laut(Infiziertenhirn w, string art) { }
    }
    static readonly GegnerTyp NORMAL = new() { id = "infiziert" };
    static float Flach(Vector3 a, Vector3 b) => Mathf.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z));
    static Horde Neu(Insel i, Still w, Vector3 spieler, float tempo = 2.45f)
    {
        var h = new Horde(i.boden, w) { basis = new GegnerBasis { hp = 70, damage = 14, speed = tempo } };
        h.spieler = new SpielerBild { ort = spieler, auge = spieler + new Vector3(0, 1.6f, 0), lebt = true };
        return h;
    }

    static void Hordenlauf(Insel insel)
    {
        // Vierzig vom Ufer zu jedem wichtigen Ort: Alle kommen an, keiner hängt, sie stehen rundherum
        var orte = new List<(string, Vector3)> { ("Mitte", new Vector3(3, 0, 3)), ("Süden", new Vector3(0, 0, -29)) };
        foreach (var s in insel.d["schuppen"])
        {   // im Schuppen vor dem Sockel
            float w = (float)s["yaw"] * Mathf.Deg2Rad;
            orte.Add(("Schuppen " + s["id"], new Vector3((float)s["ort"][0] + Mathf.Sin(w) * 1.2f, 0, (float)s["ort"][2] + Mathf.Cos(w) * 1.2f)));
        }
        foreach (var (name, p) in orte)
        {
            var welt = new Still { insel = insel };
            var h = Neu(insel, welt, p);
            for (int i = 0; i < 40; i++) { float a = i * Mathf.PI / 20; h.Stelle(NORMAL, new Vector3(Mathf.Sin(a) * 29, 0, Mathf.Cos(a) * 29), 0, true); }
            float haengt = 0, spaet = 0;
            var da = new HashSet<Infiziertenhirn>();
            for (int s = 0; s < 60 * 40; s++)
            {
                h.Schritt(1 / 60f);
                foreach (var q in h.alle)
                {
                    haengt = Mathf.Max(haengt, q.haengt);
                    if (Flach(q.ort, p) < 4.6f && da.Add(q)) spaet = s / 60f;
                }
            }
            var sektoren = new HashSet<int>();
            foreach (var q in h.alle) if (Flach(q.ort, p) < 2.1f) sektoren.Add((int)((Math.Atan2(q.ort.x - p.x, q.ort.z - p.z) + Math.PI) / (Math.PI / 4)) % 8);
            bool eng = name.StartsWith("Schuppen");
            Pruef(da.Count == 40 && haengt < 2, $"Horde → {name}: {da.Count}/40 da nach {spaet:0.0} s, längster Hänger {haengt:0.0} s, {welt.griffe} Griffe");
            Pruef(sektoren.Count >= (eng ? 3 : 7), $"Umringt ({name}): {sektoren.Count} von 8 Richtungen besetzt");
        }
    }

    static void Reize(Insel insel)
    {
        var welt = new Still { insel = insel };
        var p = new Vector3(10, 0, 10);
        Infiziertenhirn Einer(out Horde h, float yaw, Vector3 ort)
        {
            h = Neu(insel, welt, p);
            return h.Stelle(NORMAL, ort, yaw, false);
        }
        void Lauf(Horde h, float sek) { for (int i = 0; i < sek * 60; i++) h.Schritt(1 / 60f); }
        var hier = new Vector3(10, 0, 19);
        var a = Einer(out var h1, 0, hier);
        Lauf(h1, 8);
        Pruef(a.lage == Infiziertenlage.Lauert, "Lauernder mit dem Rücken zum Spieler (9 m) bemerkt nichts");
        var b = Einer(out var h2, 180, hier);
        Lauf(h2, 1);
        Pruef(b.lage == Infiziertenlage.Jagt, "schaut er hin, greift er an");
        var c = Einer(out var h3, 0, hier);
        h3.lampe = new Lichtkegel { an = true, ort = p + new Vector3(0, 1.5f, 0), richtung = new Vector3(0, 0, 1), weit = 20, winkel = 15 };
        Lauf(h3, 1);
        Pruef(c.lage == Infiziertenlage.Jagt, "Lampe im Rücken weckt ihn");
        var e = Einer(out var h4, 0, new Vector3(10, 0, 26));
        h4.spieler.ort = new Vector3(-20, 0, -5);
        h4.spieler.auge = h4.spieler.ort + new Vector3(0, 1.6f, 0);
        h4.Hoere(new Vector3(0, 0, 14), 40, Seite.Spieler);
        Lauf(h4, 8);
        Pruef(e.lage != Infiziertenlage.Jagt && Flach(e.ort, new Vector3(0, 0, 14)) < 5, $"Lärm lockt ihn an ({Flach(e.ort, new Vector3(0, 0, 14)):0.0} m vom Knall)");
        // Spieler auf einer 1,2 m hohen Kiste: hinaufklettern
        var kiste = new Kasten(new Vector3(0, .6f, 0), new Vector3(4, 1.2f, 4));
        var boden = new Hordenfeld.Boden(new Vector3(-15, 0, -15), new Vector3(15, 0, 15), (x, z) => (kiste.Drin(x, z, 0) || !kiste.Drin(x, z, .42f), kiste.Drin(x, z, 0) ? 1.2f : 0));
        var h5 = new Horde(boden, welt) { basis = new GegnerBasis { hp = 70, damage = 14, speed = 2.45f } };
        h5.spieler = new SpielerBild { ort = new Vector3(0, 1.2f, 0), auge = new Vector3(0, 2.8f, 0), lebt = true };
        for (int i = 0; i < 12; i++) h5.Stelle(NORMAL, new Vector3(Mathf.Sin(i) * 12, 0, Mathf.Cos(i) * 12), 0, true);
        Lauf(h5, 14);
        int oben = h5.alle.Count(q => q.ort.y > 1.1f);
        Pruef(oben >= 6, $"Horde klettert nach: {oben} von 12 stehen oben");
    }

    static void Einsaetze(Insel insel, string nur)
    {
        const int N = 12;
        var arten = new[]
        {
            new Lauf.Koennen { name = "geübt", ziel = .72f, reaktion = .28f }, new Lauf.Koennen { name = "mittel", ziel = .5f, reaktion = .42f },
            new Lauf.Koennen { name = "schwach", ziel = .28f, reaktion = .7f }, new Lauf.Koennen { name = "steht nur", ziel = .5f, steht = true }, new Lauf.Koennen { name = "rennt nur", laeuftNur = true },
        };
        foreach (string m in new[] { "n1", "n2", "n3" }.Where(x => nur == null || x == nur))
        {
            var quote = new Dictionary<string, float>();
            float hang = 0;
            foreach (var k in arten)
            {
                var l = Enumerable.Range(1, N).Select(s => new Lauf(insel, m, k, s * 7).Spiele()).ToList();
                var gut = l.Where(b => b.geschafft).ToList();
                hang = Mathf.Max(hang, l.Max(b => b.haenger));
                quote[k.name] = gut.Count / (float)N;
                Console.WriteLine($"      {m} {k.name,-10} {gut.Count,2}/{N} geschafft, {(gut.Count > 0 ? gut.Average(b => b.zeit) : 0):0} s, Leben {(gut.Count > 0 ? gut.Average(b => b.leben) : 0):0}, Schaden {l.Average(b => b.schaden):0}, Wellen {l.Average(b => b.welle):0.0}, erledigt {l.Average(b => b.tote):0}, höchstens {l.Max(b => b.gleichzeitig)} zugleich, Hänger {l.Max(b => b.haenger):0.0} s, Ende {string.Join(" ", l.Where(b => !b.geschafft).GroupBy(b => b.grund ?? "zeit").Select(g => g.Key + " " + g.Count()))}");
            }
            Pruef(quote["geübt"] >= .75f, $"{m}: geübter Spieler schafft es meistens");
            Pruef(quote["mittel"] >= .4f, $"{m}: mittlerer Spieler schafft es oft");
            Pruef(quote["steht nur"] == 0, $"{m}: wer stehen bleibt, verliert");
            Pruef(hang < 5, $"{m}: niemand hängt fest (längster Hänger {hang:0.0} s)");
            Pruef(quote["schwach"] < quote["geübt"] && quote["schwach"] < .9f && quote["rennt nur"] <= .5f, $"{m}: nicht geschenkt");
        }
    }

    static void Rechenzeit(Insel insel)
    {
        var welt = new Still { insel = insel };
        var h = Neu(insel, welt, new Vector3(3, 0, 3));
        for (int i = 0; i < 40; i++) { float a = i * Mathf.PI / 20; h.Stelle(NORMAL, new Vector3(Mathf.Sin(a) * 29, 0, Mathf.Cos(a) * 29), 0, true); }
        for (int i = 0; i < 300; i++) h.Schritt(1 / 60f);
        var uhr = new Stopwatch();
        double summe = 0, spitze = 0;
        long speicher = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1800; i++)
        {
            float w = i / 60f;
            h.spieler.ort = new Vector3(Mathf.Sin(w * .4f) * 9, 0, Mathf.Cos(w * .4f) * 9);
            uhr.Restart();
            h.Schritt(1 / 60f);
            double ms = uhr.Elapsed.TotalMilliseconds;
            summe += ms;
            spitze = Math.Max(spitze, ms);
        }
        speicher = GC.GetAllocatedBytesForCurrentThread() - speicher;
        Pruef(summe / 1800 < .6, $"40 Infizierte: im Mittel {summe / 1800:0.000} ms je Schritt, Spitze {spitze:0.00} ms, {speicher / 1800} Byte je Schritt");
    }

    static int Main(string[] a)
    {
        var insel = new Insel();
        int frei = insel.boden.frei.Count(x => x);
        Console.WriteLine($"Insel: {frei} freie Zellen, {insel.kaesten.Count} Kästen");
        string was = a.Length > 0 ? a[0] : "alles";
        if (was is "alles" or "horde") { Hordenlauf(insel); Reize(insel); }
        if (was is "alles" or "zeit") Rechenzeit(insel);
        if (was is "alles" or "einsatz") Einsaetze(insel, a.Length > 1 ? a[1] : null);
        Console.WriteLine(fehler == 0 ? "ALLES OK" : $"FEHLER ({fehler})");
        return fehler == 0 ? 0 : 1;
    }
}
