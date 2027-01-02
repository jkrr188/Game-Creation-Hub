using System;
using System.Collections.Generic;
using System.Linq;
using Mx;
using UnityEngine;

/// Viele Stürze auf allen vier Strecken: bleiben die Gelenke in ihren Grenzen, steckt nichts im Boden, liegt er am Ende entspannt?
static class Sturztest
{
    const float DT = 1 / 60f;
    /// Auslöser im Fahrwerk und wie der Sturz aussehen soll
    static readonly (string warum, string art)[] ARTEN = { ("wackeln", "weggerutscht"), ("trick", "zur Seite"), ("hart", "über den Lenker"), ("überschlag", "nach hinten") };
    static readonly float[] TEMPO = { 2, 9, 16, 24 };

    class Wert
    {
        public readonly List<float> v = new();
        public void Add(float x) => v.Add(x);
        public float Max => v.Count == 0 ? 0 : v.Max();
        public float Min => v.Count == 0 ? 0 : v.Min();
        public float Bei(float q) { if (v.Count == 0) return 0; v.Sort(); return v[Mathf.Clamp((int)(q * v.Count), 0, v.Count - 1)]; }
    }
    /// Punkte auf der Oberfläche des Körpers: Knochen, Ort darauf und Halbmesser der Haut
    static IEnumerable<(string name, Vector3 p, float r)> Haut(Fahrer f)
    {
        yield return ("Helm", f.kopf.TransformPoint(new(0, .166f, .03f)), .125f);
        yield return ("Brust", f.brust.TransformPoint(new(0, .10f, .03f)), .115f);
        yield return ("Bauch", f.torso.TransformPoint(new(0, .08f, .02f)), .105f);
        foreach (var g in f.arme)
        {
            yield return ("Schulter", g.wurzel.position, .055f);
            yield return ("Ellbogen", g.unten.position, .045f);
            yield return ("Unterarm", (g.unten.position + g.huelse.position) * .5f, .040f);
            yield return ("Hand", g.ende.position, .030f);
        }
        foreach (var g in f.beine)
        {
            yield return ("Hüfte", g.wurzel.position, .085f);
            yield return ("Schenkel", (g.wurzel.position + g.unten.position) * .5f, .075f);
            yield return ("Knie", g.unten.position, .060f);
            yield return ("Schienbein", (g.unten.position + g.ende.position) * .5f, .055f);
            yield return ("Ferse", g.ende.TransformPoint(new(0, -.075f, -.05f)), .015f);
            yield return ("Fußspitze", g.ende.TransformPoint(new(0, -.065f, .16f)), .020f);
        }
    }
    static float Beugung(Fahrer.Glied g) => Vector3.Angle(g.oben.rotation * Vector3.up, g.unten.rotation * Vector3.up);
    /// Richtung des Schenkels gegen das Becken: nach vorn und nach außen in Grad
    static (float vorn, float aussen) Huefte(Fahrer f, Fahrer.Glied g)
    {
        var d = Quaternion.Inverse(f.becken.rotation) * (g.oben.rotation * Vector3.up);
        return (Mathf.Atan2(d.z, -d.y) * Mathf.Rad2Deg, Mathf.Asin(Mathf.Clamp(d.x * g.s, -1, 1)) * Mathf.Rad2Deg);
    }
    /// So weit ist das Knie um die Achse Hüfte–Knöchel gegen das Becken verdreht (0 = zeigt nach vorn)
    static float Knieschiefe(Fahrer f, Fahrer.Glied g)
    {
        Vector3 a = g.wurzel.position, c = g.ende.position, u = (c - a).normalized, k = g.unten.position - a;
        k -= u * Vector3.Dot(k, u);
        var vorn = Quaternion.FromToRotation(f.becken.rotation * -Vector3.up, u) * (f.becken.rotation * Vector3.forward);
        return k.magnitude < .02f ? 0 : Vector3.Angle(k, vorn);
    }
    static float Knoechel(Fahrer.Glied g) => 90 - Vector3.Angle(g.ende.rotation * Vector3.forward, g.unten.rotation * Vector3.up);

    public static bool Lauf(bool laut)
    {
        var tief = new Dictionary<string, Wert>();
        Wert knie = new(), ell = new(), hvor = new(), haus = new(), schief = new(), fuss = new(), dehn = new(), ruck = new(), rumpf = new(), helm = new(), flug = new(), ruheKnie = new(), ruheRuck = new(), weg = new(), schwebt = new();
        var lage = new Dictionary<string, List<float>>(); int n = 0, bilder = 0, gestreckt = 0, liegen = 0; long zeit = 0; var schlecht = new List<(float x, string t)>();
        foreach (var id in new[] { "heide", "grube", "wald", "freeride" })
        {
            Strecken.Aktiv = id; var T = new Strecke(); Boden(T);
            for (int ort = 0; ort < 14; ort++) foreach (var (warum, art) in ARTEN)
            {
                float v = TEMPO[(ort + n) % TEMPO.Length]; var b = new Fahrwerk(T, new MotorradWerte()) { sturzDauer = 2.6f };
                var (r, f) = Los.Baue(); f.ego = n % 3 == 0;
                b.Aufsetzen(T.L * (ort + .37f) / 14, v);
                for (int i = 0; i < 20; i++) { b.Schritt(new Steuer { gas = v > 5 ? .6f : 0, lenken = (n % 5 - 2) * .4f }); var l0 = Lage.Von(b); r.Zeige(l0, DT); f.Zeige(l0, DT); }
                if (b.sturz > 0) continue;
                b.Stuerzen(warum); n++;
                var alt = new Dictionary<int, (Vector3 p, Vector3 v)>(); int k = 0; float eigen = 0; string wo = $"{id} {ort} {warum} {v:0} m/s";
                for (; b.sturz > DT * 1.5f; k++)
                {
                    b.Schritt(new Steuer()); var l = Lage.Von(b); if (!l.sturz) break;
                    r.Zeige(l, DT); long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); f.Zeige(l, DT); zeit += System.Diagnostics.Stopwatch.GetTimestamp() - t0;
                    if (Environment.GetEnvironmentVariable("WO") == wo && k % 10 == 0) Console.WriteLine($"{k * DT:0.00} s y {f.transform.position.y:0.00} Boden {T.Sicht(f.transform.position.x, f.transform.position.z):0.00} Fahrwerk {l.fahrer.y:0.00} neben {(f.transform.position - l.fahrer).magnitude:0.00} am Boden {Haut(f).Min(h => h.p.y - h.r - T.Sicht(h.p.x, h.p.z)):0.00}");
                    if (k < 6) continue; // aus der Fahrhaltung heraus
                    bilder++; float t = k * DT;
                    foreach (var (name, p, rad) in Haut(f)) { if (!tief.TryGetValue(name, out var w)) tief[name] = w = new(); float x = (T.Sicht(p.x, p.z) + rad - p.y) * 100; w.Add(x); eigen = Mathf.Max(eigen, x); if (x > 8) schlecht.Add((x, $"{wo} {t:0.00} s {name}")); }
                    foreach (var g in f.beine)
                    {
                        float x = Beugung(g); knie.Add(x); var (vo, au) = Huefte(f, g); hvor.Add(vo); haus.Add(au); if (x > 12) schief.Add(Knieschiefe(f, g)); fuss.Add(Knoechel(g)); dehn.Add(g.oben.localScale.y);
                        if (Mathf.Abs(au) < 60 && (vo > 135 || vo < -40)) schlecht.Add((Mathf.Abs(vo) / 10, $"{wo} {t:0.00} s Hüfte {vo:0}°"));
                    }
                    foreach (var g in f.arme) { ell.Add(Beugung(g)); dehn.Add(g.oben.localScale.y); }
                    rumpf.Add(Vector3.Angle(f.becken.rotation * Vector3.up, f.brust.rotation * Vector3.up)); helm.Add(Vector3.Angle(f.kopf.rotation * Vector3.up, f.brust.rotation * Vector3.up));
                    int nr = 0; foreach (var o in f.arme.Concat(f.beine).SelectMany(g => new[] { g.unten, g.ende }).Concat(new[] { f.kopf, f.transform }))
                    {
                        var p = o.position; if (alt.TryGetValue(nr, out var q)) { var vn = (p - q.p) / DT; if (k > 8) { float jetzt = (vn - q.v).magnitude; (b.sturz < .5f ? ruheRuck : ruck).Add(jetzt); if (jetzt > 14) schlecht.Add((jetzt, $"{wo} {t:0.00} s Ruck {o.name}")); if (b.sturz < .3f && v < 12) flug.Add(vn.magnitude); } alt[nr] = (p, vn); } else alt[nr] = (p, default); nr++;
                    }
                    weg.Add((f.transform.position - l.fahrer).magnitude);
                }
                if (v < 20) { liegen++; bool starr = f.beine.All(g => Beugung(g) < 20) || f.beine.Any(g => Beugung(g) < 8); if (starr) gestreckt++; foreach (var g in f.beine) ruheKnie.Add(Beugung(g)); float oben = (f.becken.rotation * Vector3.forward).y; string wie = oben > .5f ? "Rücken" : oben < -.5f ? "Bauch" : "Seite"; if (!lage.TryGetValue(wie, out var li)) lage[wie] = li = new(); li.Add(f.beine.Max(Beugung)); if (wie == "Bauch" && Environment.GetEnvironmentVariable("WO") == "bauch") Console.WriteLine(string.Join(" | ", f.beine.Select(g => $"Knie {Beugung(g):0} Hüfte {Huefte(f, g).vorn:0}/{Huefte(f, g).aussen:0} schief {Knieschiefe(f, g):0}")) + $" oben {oben:0.0} am Boden {b.sturz:0.0} {wo}"); float luft = Haut(f).Min(h => (h.p.y - h.r - T.Sicht(h.p.x, h.p.z)) * 100); schwebt.Add(luft); if (luft > 5) schlecht.Add((luft + 100, $"{wo} schwebt")); }
            }
        }
        Console.WriteLine($"{n} Stürze, {bilder} Bilder, {zeit * 1e6 / System.Diagnostics.Stopwatch.Frequency / bilder:0} µs je Bild");
        Console.WriteLine("Tiefe im Boden (cm, 95 % · 99 % · größte): " + string.Join(", ", tief.Select(w => $"{w.Key} {Mathf.Max(0, w.Value.Bei(.95f)):0} · {Mathf.Max(0, w.Value.Bei(.99f)):0} · {Mathf.Max(0, w.Value.Max):0}")));
        Console.WriteLine($"Knie {knie.Min:0}–{knie.Max:0}°, im Liegen Mitte {ruheKnie.Bei(.5f):0}°, kleinste {ruheKnie.Min:0}°, steif gestreckt {gestreckt} von {liegen} · Ellbogen {ell.Min:0}–{ell.Max:0}°");
        Console.WriteLine($"Hüfte vor {hvor.Bei(.01f):0} bis {hvor.Bei(.99f):0}°, außen {haus.Bei(.01f):0} bis {haus.Bei(.99f):0}° · Knie verdreht 99 % {schief.Bei(.99f):0}° · Knöchel {fuss.Min:0} bis {fuss.Max:0}° · Rumpf krümmt 99 % {rumpf.Bei(.99f):0}°, bis {rumpf.Max:0}° · Kopf bis {helm.Max:0}° · Dehnung {dehn.Max:0.000}");
        Console.WriteLine($"Ruck je Bild 99 % {ruck.Bei(.99f):0.0} m/s, größter {ruck.Max:0.0} · im Liegen 99 % {ruheRuck.Bei(.99f):0.00} · liegt {flug.Bei(.95f):0.0} m/s · neben dem Fahrwerk 99 % {weg.Bei(.99f):0.00} m · schwebt höchstens {schwebt.Max:0} cm");
        Console.WriteLine("liegt auf: " + string.Join(", ", lage.Select(q => $"{q.Key} {q.Value.Count}-mal, das stärker gebeugte Knie im Schnitt {q.Value.Average():0}°")));
        if (laut) foreach (var (x, t) in schlecht.OrderByDescending(q => q.x).Take(15)) Console.WriteLine($"   {x:0.0} {t}");
        float tiefst = tief.Values.Max(w => w.Max), tief99 = tief.Values.Max(w => w.Bei(.99f));
        bool gut = tief99 < 3 && tiefst < 8 && gestreckt == 0 && ruheKnie.Bei(.5f) > 40 && knie.Min > 15 && knie.Max < 140 && ell.Max < 152 && hvor.Bei(.99f) < 122 && hvor.Bei(.01f) > -30 && schief.Bei(.99f) < 110 && fuss.Min > -24 && fuss.Max < 50 && dehn.Max < 1.05f && rumpf.Max < 70 && helm.Max < 47 && ruck.Bei(.99f) < 5 && ruheRuck.Bei(.99f) < 1 && schwebt.Max < 5;
        Console.WriteLine(gut ? "STURZ GRÜN" : "STURZ ROT"); return gut;
    }
    /// Vier Stürze zum Ansehen: je acht Bilder von Absturz bis Liegen, dazu der Boden ringsum (Modellbau~/fahrer/sturz_schau.py)
    public static void Film(string datei, float v)
    {
        Strecken.Aktiv = "heide"; var T = new Strecke(); Boden(T);
        var o = new System.Text.StringBuilder("{"); int n = 0; string Z(float q) => q.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);
        foreach (var (warum, art) in ARTEN)
        {
            var b = new Fahrwerk(T, new MotorradWerte()) { sturzDauer = 2.6f }; var (r, f) = Los.Baue(); b.Aufsetzen(T.L * .12f, v);
            for (int i = 0; i < 20; i++) { b.Schritt(new Steuer { gas = .6f }); var l0 = Lage.Von(b); r.Zeige(l0, DT); f.Zeige(l0, DT); }
            b.Stuerzen(warum); int k = 0, bild = 0; int[] wann = { 6, 18, 30, 42, 56, 72, 96, 150 };
            for (; b.sturz > DT * 1.5f; k++)
            {
                b.Schritt(new Steuer()); var l = Lage.Von(b); r.Zeige(l, DT); f.Zeige(l, DT); if (bild >= 8 || k != wann[bild]) continue;
                if (n++ > 0) o.Append(",\n"); Los.Schreibe(o, $"{warum}_{bild}", r, f);
                var p = f.transform.position; o.Append($",\n\"{warum}_{bild}_boden\":[");
                for (int j = 0; j < 17; j++) for (int i = 0; i < 17; i++) { float x = p.x + (i - 8) * .5f, z = p.z + (j - 8) * .5f; o.Append(i + j == 0 ? "" : ",").Append($"[{Z(x)},{Z(T.Sicht(x, z))},{Z(z)}]"); }
                o.Append(']'); bild++;
            }
        }
        System.IO.File.WriteAllText(datei, o.Append('}').ToString());
    }
    static void Boden(Strecke T) => Fahrer.Boden = T.Sicht;
}
