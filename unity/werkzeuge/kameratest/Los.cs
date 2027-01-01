// Fährt je Strecke eine Fahrt (Mensch an der Tastatur, mit Whips), spielt sie der echten Kamera mit 60 und 144 Bildern je Sekunde vor und misst das Bild.
//   dotnet run -c Release --project unity/werkzeuge/kameratest            prüfen
//   dotnet run -c Release --project unity/werkzeuge/kameratest -- kurve   Verlauf eines Sprungs als Zahlen
using System;
using System.Collections.Generic;
using System.Linq;
using Mx;
using UnityEngine;

static class Los
{
    static int fehler;
    static void Pruef(bool gut, string was) { if (!gut) fehler++; Console.WriteLine((gut ? "ok      " : "FEHLER  ") + was); }

    class Fahrt { public Strecke T; public MotorradWerte w; public List<Vector4> baeume; public List<Lage> bilder = new(); public List<float> kick = new(); public List<(int i, string art, float guete, float aufprall)> momente = new(); public List<int> ab = new(), auf = new(); public float[] landung; }

    static Fahrt Fahre(string strecke, float sek)
    {
        Strecken.Aktiv = strecke;
        var f = new Fahrt { T = new Strecke(strecke), w = new MotorradWerte() };
        f.baeume = new Bewuchs(f.T).Hindernisse().ToList();
        var b = new Fahrwerk(f.T, f.w) { baeume = f.baeume };
        var wer = new Mensch(b, .19f, 7) { whip = .5f };
        int i = 0;
        bool luft = false;
        b.Moment += (a, g) => f.momente.Add((i, a, g, b.aufprall));
        bool meldet = false;
        b.Moment += (a, _) => meldet |= a == "landung";
        for (; i < sek * 60; i++)
        {
            b.Schritt(wer.Denk());
            f.bilder.Add(Lage.Von(b));
            f.kick.Add(b.kick);
            if (!b.boden && !luft) f.ab.Add(i);
            if (b.boden && luft && b.sturz <= 0) f.auf.Add(i);
            luft = !b.boden;
        }
        if (!meldet) // die Physik meldet noch nichts: Landungen wie gemessen, Güte aus dem Aufprall
        {
            float k = 0;
            int n = 0;
            for (i = 0; i < f.bilder.Count; i++)
            {
                if (n < f.auf.Count && f.auf[n] == i) { int s = f.ab.Last(a => a < i); if (i - s > 27) { f.momente.Add((i, "landung", .8f, 7)); k = .8f; } n++; }
                f.kick[i] = k = Math.Max(0, k - 1 / 60f / .9f);
            }
        }
        return f;
    }

    struct Bild { public float t, yaw, nick, roll, feld, gross, radX, radY, hoehe, ab, griffY, griffX, landX, landY, landZ, tempo, seite; public Vector3 rel; public bool luft, sturz, verdeckt; public int i; }

    static Transform Teil(Transform p, Vector3 o = default) => new(null, p, o);
    static (float x, float y, float z) Im(Camera k, Vector3 p)
    {
        var q = k.transform.InverseTransformPoint(p); float h = Mathf.Tan(k.fieldOfView * .5f * Mathf.Deg2Rad);
        return q.z < .05f ? (9, 9, q.z) : (q.x / (q.z * h * k.aspect), q.y / (q.z * h), q.z);
    }

    /// Räder, Rumpf, Fahrer und Lenker als Kugeln (Halbmesser in w)
    static readonly (Vector3 o, float r)[] FORM = { (new(0, .34f, .74f), .32f), (new(0, .33f, -.74f), .32f), (new(0, .65f, .1f), .24f), (new(0, .8f, -.3f), .22f), (new(0, .85f, -.75f), .14f), (new(0, 1.05f, -.3f), .26f), (new(0, 1.3f, -.15f), .28f), (new(0, 1.6f, 0), .18f), (new(.3f, 1.05f, .22f), .1f), (new(-.3f, 1.05f, .22f), .1f), (new(.42f, 1.05f, .18f), .08f), (new(-.42f, 1.05f, .18f), .08f) };
    static bool Verdeckt(Transform koerper, Vector3 auge, Vector3 ziel, bool ego)
    {
        var d = (ziel - auge).normalized;
        foreach (var (o, r) in FORM) { if (ego && o.y > 1.1f) continue; var p = koerper.TransformPoint(o) - auge; float t = Vector3.Dot(p, d); if (t > 0 && (p - d * t).magnitude < r) return true; }
        return false;
    }

    static List<Bild> Spiele(Fahrt f, double fps, bool ego)
    {
        var r = new Motorrad();
        r.transform.parent = Teil(null);
        r.kippe = Teil(r.transform); r.koerper = Teil(r.kippe); r.schwinge = Teil(r.koerper, Motorrad.SCHWINGE); r.hinterrad = Teil(r.schwinge, Motorrad.HINTEN - Motorrad.SCHWINGE);
        r.lenkung = Teil(r.koerper, Motorrad.STEUER); r.gabel = Teil(r.lenkung); r.vorderrad = Teil(r.gabel, Motorrad.VORN - Motorrad.STEUER);
        var kam = new Camera();
        var k = new Kameramann(kam, r, f.T, f.w, Teil(null)) { ego = ego, baeume = f.baeume };
        var aus = new List<Bild>();
        int m = 0, letzt = -1, land = 0;
        for (int n = 0; ; n++)
        {
            double t = n / fps;
            int i = (int)Math.Floor(t * 60 + 1e-6);
            if (i + 1 >= f.bilder.Count) break;
            Time.time = (float)t;
            var l = Lage.Zwischen(f.bilder[i], f.bilder[i + 1], (float)Math.Max(0, t * 60 - i));
            Meldung(k, f, ref m, i + 1);
            float dt = (float)(1 / fps);
            r.Zeige(l, dt);
            bool hart = n == 0 || i != letzt && i > 0 && (f.bilder[i + 1].ort - f.bilder[i].ort).sqrMagnitude > 9;
            letzt = i;
            if (n == 0) k.Springe(l, l.yaw); else k.Zeige(l, dt, false);
            k.Beruhige(dt);
            while (land < f.auf.Count && f.auf[land] < i) land++;
            var q = kam.transform; var vorn = q.rotation * Vector3.forward; var rechts = q.rotation * new Vector3(1, 0, 0);
            var fuss = Im(kam, l.ort); var kopf = Im(kam, l.ort + Vector3.up * 1.7f); var mitte = Im(kam, l.ort + Vector3.up * .8f);
            var griff = Im(kam, r.lenkung.TransformPoint(new Vector3(0, .17f, -.03f)));
            var ziel = land < f.auf.Count ? Im(kam, f.bilder[f.auf[land]].ort) : (0, 0, 1);
            aus.Add(new Bild
            {
                t = (float)t, i = i, verdeckt = land < f.auf.Count && Verdeckt(r.koerper, q.position, f.bilder[f.auf[land]].ort, ego), luft = l.luft, sturz = l.sturz || hart, tempo = l.tempo, feld = kam.fieldOfView,
                yaw = Mathf.Atan2(vorn.x, vorn.z) * Mathf.Rad2Deg, nick = Mathf.Asin(vorn.y) * Mathf.Rad2Deg, roll = Mathf.Asin(rechts.y) * Mathf.Rad2Deg,
                gross = (kopf.y - fuss.y) / 2, radX = mitte.x, radY = mitte.y, griffX = griff.x, griffY = griff.y, landX = ziel.Item1, landY = ziel.Item2, landZ = ziel.Item3,
                seite = k.FlugSeite, hoehe = q.position.y - l.ort.y, rel = q.position - l.ort, ab = Mathf.Sqrt((q.position.x - l.ort.x) * (q.position.x - l.ort.x) + (q.position.z - l.ort.z) * (q.position.z - l.ort.z)),
            });
        }
        return aus;
    }
    static void Meldung(Kameramann k, Fahrt f, ref int m, int bis)
    {
        k.kick = f.kick[bis];
        for (; m < f.momente.Count && f.momente[m].i <= bis; m++)
        {
            var (_, art, g, auf) = f.momente[m];
            if (art != "landung") continue;
            k.helm.Stoss(auf);
            k.wackel = Mathf.Max(k.wackel, auf / 26);
            k.Landung(auf, g);
        }
    }

    static float Hoch(IEnumerable<float> w, float teil) { var s = w.OrderBy(a => a).ToArray(); return s.Length == 0 ? 0 : s[Math.Min(s.Length - 1, (int)(s.Length * teil))]; }

    static void Main(string[] a)
    {
        Einstellungen.Beginne(true);
        foreach (string s in new[] { "heide", "freeride", "wald" })
        {
            var f = Fahre(s, 75);
            foreach (bool ego in new[] { false, true })
            {
                string wo = $"{s} {(ego ? "Ego" : "außen")}";
                var b = Spiele(f, 60, ego); var c = Spiele(f, 144, ego);
                if (a.Contains("kurve")) { Kurve(f, b, ego); continue; }
                Pruefe(wo, f, b, c, ego);
            }
            if (a.Contains("kurve")) continue;
            float alt = f.w.effekte;
            f.w.effekte = 0; Einstellungen.Wackeln.Setze(0); Einstellungen.Horizont.Setze(1);
            foreach (bool ego in new[] { false, true })
            {
                var b = Spiele(f, 60, ego).Where(x => !x.sturz && x.t > 1).ToList();
                Console.WriteLine($"        {s} {(ego ? "Ego" : "außen")} ganz ruhig: Horizont {b.Max(x => Math.Abs(x.roll)):0.0}°, Sichtfeld {b.Min(x => x.feld):0.0}…{b.Max(x => x.feld):0.0}°, Abstand {b.Min(x => x.ab):0.00}…{b.Max(x => x.ab):0.00} m");
            }
            f.w.effekte = alt; Einstellungen.Wackeln.Setze(1); Einstellungen.Horizont.Setze(0);
        }
        Dehnung();
        Console.WriteLine(fehler == 0 ? "ALLES OK" : fehler + " Fehler");
        Environment.Exit(fehler == 0 ? 0 : 1);
    }

    static void Dehnung()
    {
        float[] verlust = new float[2], tief = { 1, 1 }, stufe = new float[2];
        int[] male = new int[2];
        for (int k = 0; k < 2; k++)
        {
            var z = new Zeitdehnung();
            float dt = k == 0 ? 1 / 60f : 1 / 144f, alt = 1;
            for (float t = 0; t < 14; t += dt)
            {
                if (z.Los()) male[k]++;
                float f = z.Faktor(dt);
                verlust[k] += (1 - f) * dt; tief[k] = Math.Min(tief[k], f); stufe[k] = Math.Max(stufe[k], Math.Abs(f - alt)); alt = f;
            }
        }
        Pruef(male[0] == 1 && male[1] == 1 && tief.Min() >= Zeitdehnung.LANGSAM - .001f && Math.Abs(verlust[0] - verlust[1]) < .003f && stufe[0] < .08f, $"Zeitdehnung: nie unter {tief.Min():0.00}-fach, kostet {verlust[0] * 1000:0} ms bei 60 und {verlust[1] * 1000:0} ms bei 144 Bildern, höchstens einmal in {Zeitdehnung.PAUSE:0} s, weich ({stufe[0]:0.00} je Bild)");
    }

    static void Pruefe(string wo, Fahrt f, List<Bild> b, List<Bild> c, bool ego)
    {
        // Ohne Stürze und die Sekunde danach
        var aus = new bool[f.bilder.Count + 1];
        foreach (var x in b) if (x.sturz) for (int i = Math.Max(0, x.i - 2); i < Math.Min(aus.Length, x.i + 90); i++) aus[i] = true;
        bool Gut(Bild x) => x.t > 1.5f && !aus[x.i];
        var g = b.Where(Gut).ToList();
        var flug = g.Where(x => x.luft && Weit(f, x.i)).ToList();
        float Rate(List<Bild> l, Func<Bild, float> w, float teil, bool winkel = true)
        {
            var r = new List<float>();
            for (int i = 1; i < l.Count; i++) if (Gut(l[i]) && Gut(l[i - 1])) { float d = winkel ? Mathf.DeltaAngle(w(l[i - 1]), w(l[i])) : w(l[i]) - w(l[i - 1]); r.Add(Math.Abs(d) / (l[i].t - l[i - 1].t)); }
            return Hoch(r, teil);
        }
        float yaw = Rate(b, x => x.yaw, .999f), nick = Rate(b, x => x.nick, .999f), roll = Rate(b, x => x.roll, .999f);
        Console.WriteLine($"-- {wo}: {g.Count / 60f:0} s, {f.auf.Count} Landungen, {flug.Count / 60f:0} s Flug, Tempo bis {g.Max(x => x.tempo):0} m/s");
        Console.WriteLine($"        Drehen {yaw:0}°/s, Nicken {nick:0}°/s, Rollen {roll:0}°/s (99,9 %), Lage bis {g.Max(x => Math.Abs(x.roll)):0.0}°, Sichtfeld {g.Min(x => x.feld):0}…{g.Max(x => x.feld):0}°");
        if (!ego)
        {
            Console.WriteLine($"        Motorrad mit Fahrer: {Hoch(g.Where(x => !x.luft).Select(x => x.gross), .5f) * 100:0} % der Bildhöhe am Boden, {Hoch(flug.Select(x => x.gross), .5f) * 100:0} % im Flug, nie unter {g.Min(x => x.gross) * 100:0} %; Abstand {Hoch(g.Select(x => x.ab), .01f):0.00}…{Hoch(g.Select(x => x.ab), .99f):0.00} m, Höhe {Hoch(g.Select(x => x.hoehe), .01f):0.00}…{Hoch(g.Select(x => x.hoehe), .99f):0.00} m");
            Pruef(g.All(x => Math.Abs(x.radX) < .75f && Math.Abs(x.radY) < .8f), $"{wo}: Das Motorrad ist nie aus dem Bild (seitlich bis {g.Max(x => Math.Abs(x.radX)) * 100:0} %, hoch bis {g.Max(x => Math.Abs(x.radY)) * 100:0} % vom Rand)");
            float tempo = 0;
            for (int i = 1; i < b.Count; i++) if (Gut(b[i]) && Gut(b[i - 1])) tempo = Math.Max(tempo, (b[i].rel - b[i - 1].rel).magnitude * 60);
            Pruef(tempo < 22, $"{wo}: kein Sprung, die Kamera bewegt sich gegen das Motorrad höchstens mit {tempo:0.0} m/s");
        }
        if (ego && Environment.GetEnvironmentVariable("WO") != null) foreach (var x in g.Where(x => x.griffY < -.8f)) { var l = f.bilder[x.i]; Console.WriteLine($"   {x.t:0.00} s {(x.luft ? "Luft" : "Boden")} griff {x.griffY:0.00} nick {x.nick:0.0} Motorrad neig {l.neig * 57.3f:0.0} heben {l.heben * 57.3f:0.0} gabel {l.gabel:0.00} daempfer {l.daempfer:0.00} hoch {x.hoehe:0.00} wackeln {l.wackeln:0.00} gas {l.gas:0.0} brems {l.brems:0.0}"); }
        if (ego) Pruef(g.All(x => x.griffY > -.97f && Math.Abs(x.griffX) < .8f), $"{wo}: Der Lenker bleibt im Bild (tiefster Stand {-g.Min(x => x.griffY) * 100:0} % vom Rand, seitlich {g.Max(x => Math.Abs(x.griffX)) * 100:0} %, üblich {-Hoch(g.Select(x => x.griffY), .5f) * 100:0} %)");
        var sieht = flug.Where(x => x.landZ > 2).ToList();
        float drin = sieht.Count == 0 ? 1 : sieht.Count(x => Math.Abs(x.landX) < 1 && Math.Abs(x.landY) < 1) / (float)sieht.Count;
        float zu = flug.Count == 0 ? 0 : flug.Count(x => x.verdeckt) / (float)flug.Count;
        if (Environment.GetEnvironmentVariable("WO") != null) Console.WriteLine("        verdeckt je Zehntel des Flugs: " + string.Join(" ", flug.GroupBy(x => { int e = f.auf.First(a => a >= x.i), a = f.ab.Last(q => q < e); return 10 * (x.i - a) / (e - a + 1); }).OrderBy(g2 => g2.Key).Select(g2 => $"{g2.Count(x => x.verdeckt) * 100 / g2.Count()}")));
        Console.WriteLine($"        Landepunkt hinter Motorrad und Fahrer verdeckt: {zu * 100:0} % der Flugzeit");
        Pruef(zu < .5f, $"{wo}: Der Landepunkt ist meist frei zu sehen");
        Pruef(drin > .995f, $"{wo}: Landepunkt im Bild {drin * 100:0.0} % der Flugzeit (Höhe im Bild {Hoch(sieht.Select(x => x.landY), .02f):0.00}…{Hoch(sieht.Select(x => x.landY), .98f):0.00})");
        // Im Helm geht der Lenker im Bild vor: Kippt das Motorrad plötzlich nach vorn, darf der Blick kurz schneller folgen (vor Runde 17: 159°/s)
        Pruef(yaw < (ego ? 145 : 165) && nick < (ego ? 140 : 65) && roll < (ego ? 100 : 50), $"{wo}: Drehraten im Rahmen");
        // gleiche Zeitpunkte: jedes 5. Bild bei 60, jedes 12. bei 144
        // Im Sprung steht die Kamera links oder rechts neben dem Motorrad. Ganz ohne Kurve davor ist das ein Münzwurf: solche Sprünge zählen hier nicht, es dürfen nur wenige sein
        float dOrt = 0, dGrad = 0, dFeld = 0;
        int anders = 0, alle = 0, ruht = 0;
        for (int i = 20; i * 5 < b.Count && i * 12 < c.Count; i++)
        {
            var (x, y) = (b[i * 5], c[i * 12]);
            if (!Gut(x) || !Gut(y)) continue;
            alle++;
            if (x.seite != y.seite) { anders++; ruht = 18; }
            if (ruht-- > 0) continue; // danach eineinhalb Sekunden, bis beide wieder gleich stehen
            if (Environment.GetEnvironmentVariable("WO") != null && ((x.rel - y.rel).magnitude > .1f || Math.Abs(x.nick - y.nick) > 1)) Console.WriteLine($"   {x.t:0.00} s {(x.luft ? "Luft" : "Boden")} ab {x.ab:0.00}/{y.ab:0.00} hoch {x.hoehe:0.00}/{y.hoehe:0.00} nick {x.nick:0.0}/{y.nick:0.0} yaw {x.yaw:0.0}/{y.yaw:0.0} feld {x.feld:0.0}/{y.feld:0.0}");
            dOrt = Math.Max(dOrt, (x.rel - y.rel).magnitude); dFeld = Math.Max(dFeld, Math.Abs(x.feld - y.feld));
            dGrad = Math.Max(dGrad, Math.Max(Math.Abs(Mathf.DeltaAngle(x.yaw, y.yaw)), Math.Max(Math.Abs(x.nick - y.nick), Math.Abs(x.roll - y.roll))));
        }
        Pruef(anders < alle * .1f, $"{wo}: Seite im Sprung bei 60 und 144 Bildern fast immer gleich ({anders} von {alle} Zeitpunkten anders)");
        Pruef(dOrt < .16f && dGrad < 2.5f && dFeld < .7f, $"{wo}: 60 und 144 Bilder je Sekunde gleich (höchstens {dOrt * 100:0.0} cm, {dGrad:0.00}°, Sichtfeld {dFeld:0.00}°)");
    }
    /// länger als eine halbe Sekunde in der Luft
    static bool Weit(Fahrt f, int i) { for (int n = 0; n < f.auf.Count; n++) if (f.auf[n] >= i) { int s = f.ab.Last(x => x < f.auf[n]); return s <= i && f.auf[n] - s > 30; } return false; }

    static void Kurve(Fahrt f, List<Bild> b, bool ego)
    {
        foreach (int n in Enumerable.Range(0, f.auf.Count).OrderByDescending(k => f.auf[k] - f.ab.Last(x => x < f.auf[k])).Take(3)) {
        int von = f.ab.Last(x => x < f.auf[n]);
        Console.WriteLine($"== {(ego ? "Ego" : "außen")}: längster Flug {(f.auf[n] - von) / 60f:0.00} s");
        for (int i = von - 42; i < f.auf[n] + 72 && i < b.Count; i += 6)
            Console.WriteLine($"{(i - von) / 60f,6:0.00} s {(b[i].luft ? "Luft " : "Boden")} ab {b[i].ab:0.00} hoch {b[i].hoehe:0.00} nick {b[i].nick,6:0.0} roll {b[i].roll,5:0.0} feld {b[i].feld:0.0} gross {b[i].gross * 100:0} % griff {b[i].griffY:0.00} Landung bei {b[i].landX:0.00} {b[i].landY:0.00} Rad {b[i].radX:0.00}{(b[i].verdeckt ? " verdeckt" : "")} whip {f.bilder[b[i].i].whip:0.00}"); }
    }
}
