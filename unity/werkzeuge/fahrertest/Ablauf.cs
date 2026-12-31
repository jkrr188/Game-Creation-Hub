using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

/// Bewegungsabläufe mit einfacher Physik statt fester Lagen: So zeigt sich, ob der Körper verzögert federt und das Bein weich rausgeht
static class Ablauf
{
    const float DT = 1 / 60f, G = 9.81f;
    static float W(float t, float a, float b) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));
    /// Hoch zwischen a und b, runter zwischen c und d
    static float Berg(float t, float a, float b, float c, float d) => W(t, a, b) * (1 - W(t, c, d));

    /// Ein Ablauf: Lage zur Zeit t, dazu Zeitpunkt und Wucht der Landung. von, bis = Spanne der acht Bilder
    public class Folge { public string name; public float von, bis, landet = -1, wucht; public Func<float, Lage> lage; }

    /// Absprung bei 0,6 s, Flug 1,3 s, Landung am Hang
    static Lage Sprung(float t, float v = 17)
    {
        const float AB = .6f, FLUG = 1.3f; var l = new Lage { tempo = v, gas = .7f }; float hoch = G * FLUG * .5f, z = v * t;
        if (t < AB) { float s = W(t, .15f, .5f); l.neig = s * .36f; l.ort = new(0, hoch * .5f * Mathf.Max(0, t - .2f) * s, z); l.gabel = .03f + .05f * s; l.daempfer = .03f + .10f * s; }
        else if (t < AB + FLUG) { float u = t - AB; l.luft = true; l.gas = .3f; l.ort = new(0, hoch * .2f + hoch * u - G * .5f * u * u, z); l.neig = Mathf.Lerp(.36f, -.12f, u / FLUG); l.gabel = l.daempfer = .03f * W(.2f - u, 0, .2f); }
        else { float u = t - AB - FLUG; l.ort = new(0, hoch * .2f, z); l.neig = Mathf.Lerp(-.12f, 0, W(u, 0, .4f)); float tief = Mathf.Exp(-u * 5) * Mathf.Sin(Mathf.Min(u * 16, 3)); l.gabel = .03f + .2f * tief; l.daempfer = .03f + .2f * tief; }
        return l;
    }
    public static readonly Folge[] ALLE =
    {
        new() { name = "anfahren", von = .4f, bis = 2.6f, lage = t => { float a = Mathf.Max(0, t - .6f), v = Mathf.Min(16, a * 7); return new Lage { tempo = v, gas = W(t, .5f, .8f), ort = new(0, 0, v < 16 ? a * a * 3.5f : 16 * a - 18.3f), heben = .13f * Berg(t, .7f, 1, 1.3f, 1.9f), gabel = .03f - .02f * W(t, .6f, .8f), daempfer = .04f + .04f * W(t, .6f, .8f) }; } },
        new() { name = "whoops", von = 2, bis = 2.52f, lage = t => { float v = 15, z = v * t, k = 2 * Mathf.PI / 4.2f; float h(float q) => .20f * (1 - Mathf.Cos(k * q)) * .5f; return new Lage { tempo = v, gas = .7f, ort = new(0, (h(z + .74f) + h(z - .74f)) * .5f, z), neig = Mathf.Atan((h(z + .74f) - h(z - .74f)) / 1.48f), gabel = .07f + .06f * Mathf.Cos(k * (z + .74f)), daempfer = .07f + .06f * Mathf.Cos(k * (z - .74f)) }; } },
        new() { name = "sprung", von = .45f, bis = 2.35f, landet = 1.9f, wucht = 7, lage = t => Sprung(t) },
        new() { name = "whip", von = .55f, bis = 2.05f, landet = 1.9f, wucht = 5, lage = t => { var l = Sprung(t); float w = Berg(t, .65f, 1.15f, 1.35f, 1.85f); l.whip = .9f * w; l.yaw = .8f * w; l.kipp = -.8f * w; return l; } },
        new() { name = "scrub", von = .45f, bis = 1.9f, landet = 1.9f, wucht = 4, lage = t => { var l = Sprung(t, 20); float w = Berg(t, .5f, .9f, 1.15f, 1.7f); l.whip = -.95f * w; l.yaw = -.6f * w; l.kipp = 1.05f * w; l.ducken = Berg(t, .3f, .55f, 1.1f, 1.5f); l.neig *= 1 - .6f * w; return l; } },
        new() { name = "anlieger", von = .6f, bis = 3.1f, lage = t => { float w = Berg(t, .8f, 1.5f, 2.2f, 2.9f); float v = 17 - 6 * W(t, .3f, 1.4f) + 5 * W(t, 2, 3); return new Lage { tempo = v, gas = t < 1.4f ? .1f : W(t, 1.6f, 2.2f), brems = Berg(t, .2f, .4f, .9f, 1.3f) * .8f, lenk = .75f * w, kipp = -.72f * w, yaw = 1.5f * W(t, .8f, 2.9f), ort = new(6 * (1 - Mathf.Cos(1.5f * W(t, .8f, 2.9f))), 0, 10 * t * .7f), gabel = .05f + .05f * w, daempfer = .05f + .04f * w }; } },
        new() { name = "leichte_kurve", von = .3f, bis = 3, lage = t => { float w = Berg(t, .4f, .9f, 1.5f, 2); return new Lage { tempo = 16, gas = .6f, lenk = -.17f * w, kipp = .42f * w, neig = .2f * W(t, 2, 2.4f), ort = new(0, .3f * W(t, 2, 2.4f), 16 * t), gabel = .05f - .04f * W(t, 2, 2.4f), daempfer = .05f - .04f * W(t, 2, 2.4f) }; } }, // danach gleich auf die Rampe, die Beine strecken sich
        new() { name = "bremsen", von = .3f, bis = 2.0f, lage = t => { float b = Berg(t, .5f, .75f, 1.6f, 1.9f), v = 24 - 9 * Mathf.Clamp(t - .6f, 0, 1.2f); return new Lage { tempo = v, gas = t < .5f ? .8f : 0, brems = b, ort = new(0, 0, 20 * t), gabel = .04f + .10f * b, daempfer = .04f - .035f * b, neig = -.01f * b }; } },
        new() { name = "hebel", von = .5f, bis = 4, lage = t => new Lage { tempo = 14, brems = Mathf.Clamp01((t - .5f) / 3.5f), ort = new(0, 0, 14 * t), gabel = .05f, daempfer = .04f } }, // Bremshebel langsam durchgezogen
        new() { name = "lenken", von = .3f, bis = 3.1f, lage = t => { float w = Mathf.Sin((t - .3f) * 2.24f); return new Lage { tempo = 5, gas = .3f, lenk = .95f * w, kipp = -.35f * w, ort = new(0, 0, 5 * t), gabel = .05f, daempfer = .04f }; } }, // voller Einschlag links und rechts
        new() { name = "wheelie", von = .4f, bis = 3, lage = t => { float w = Berg(t, .5f, 1.4f, 2.2f, 3); return new Lage { tempo = 12, gas = .8f, heben = .95f * w, rueck = w, ort = new(0, .3f * w, 12 * t), gabel = .04f, daempfer = .07f }; } },
        new() { name = "sturz", von = .9f, bis = 3.4f, lage = t => { const float AB = 1; var l = new Lage { tempo = 13, gas = .3f, ort = new(0, 0, 13 * t), gabel = .05f, daempfer = .05f }; if (t < AB) return l; float u = t - AB, f = .75f; l.sturz = true; l.sturzArt = 2; l.kipp = -1.45f * W(u, 0, .6f); l.tempo = 13 * Mathf.Exp(-u * 2); float weg(float r) => 13 / r * (1 - Mathf.Exp(-u * r)); l.ort.z = 13 * AB + weg(2.2f); float y = Mathf.Max(.18f, 1.1f + 2.6f * u - G * .5f * u * u); l.fahrer = new(.3f * u, y, 13 * AB + weg(1.5f)); l.fahrerRoll = u * 6 * f; return l; } },
    };

    /// Spielt die Folge ab und ruft nach jedem Bild schau(t, Lage, Motorrad, Fahrer)
    public static void Spiele(Folge a, bool ego, Action<float, Lage, Motorrad, Fahrer> schau)
    {
        var (r, f) = Los.Baue(); f.ego = ego; bool drin = false; var vorlauf = a.lage(0);
        for (int i = 0; i < 90; i++) { var l = vorlauf; l.ort.z += vorlauf.tempo * (i - 90) * DT; r.Zeige(l, DT); f.Zeige(l, DT); }
        for (float t = 0; t <= a.bis + DT; t += DT)
        {
            var l = a.lage(t); r.Zeige(l, DT); if (!drin && a.landet >= 0 && t >= a.landet) { drin = true; f.Aufprall(a.wucht); }
            f.Zeige(l, DT); schau(t, l, r, f);
        }
    }
    /// Hände am Griff, Füße am Bein, nichts überstreckt: jeder Ablauf, von außen und aus dem Helm
    public static bool Sitz()
    {
        bool alles = true;
        foreach (bool ego in new[] { false, true }) foreach (var a in ALLE)
        {
            float hand = 0, fuss = 0, kurve = -1, naht = 0, dehn = 1, sprung = 0; var knieAlt = new Vector3[2]; var vAlt = new Vector3[2]; int n = 0;
            Spiele(a, ego, (t, l, r, f) =>
            {
                if (l.sturz) { naht = Mathf.Max(naht, f.becken.localPosition.magnitude); return; } // im Sturz sieht man den ganzen Fahrer, das Becken sitzt am Rumpf
                n++; if (Mathf.Abs(l.lenk) >= .1f && Mathf.Abs(l.kipp) >= .3f) kurve = t;
                foreach (var g in f.arme)
                {
                    var griff = r.lenkung.TransformPoint(new Vector3(g.s * .325f, 1.165f, .225f) - Motorrad.STEUER); hand = Mathf.Max(hand, (g.ende.position - griff).magnitude);
                    naht = Mathf.Max(naht, (g.unten.TransformPoint(new(0, g.b, 0)) - g.ende.TransformPoint(Fahrer.HANDGELENK)).magnitude); dehn = Mathf.Max(dehn, g.unten.localScale.y / (ego ? Fahrer.UNTERARM_EGO : 1));
                }
                for (int i = 0; i < 2; i++)
                {
                    var g = f.beine[i]; naht = Mathf.Max(naht, (g.unten.TransformPoint(new(0, g.b, 0)) - g.ende.position).magnitude); dehn = Mathf.Max(dehn, g.oben.localScale.y);
                    // außerhalb der Kurven (0,35 s zum Zurückstellen) steht die Sohle auf der Raste
                    if (t > kurve + .35f || kurve < 0) fuss = Mathf.Max(fuss, (r.koerper.InverseTransformPoint(g.ende.TransformPoint(new(0, -.098f, .055f))) - new Vector3(g.s * .185f, .45f, -.10f)).magnitude);
                    var knie = r.koerper.InverseTransformPoint(g.unten.position); var v = (knie - knieAlt[i]) / DT; if (n > 2) sprung = Mathf.Max(sprung, (v - vAlt[i]).magnitude); knieAlt[i] = knie; vAlt[i] = v;
                }
            });
            bool gut = hand < .003f && fuss < .006f && naht < .012f && dehn < 1.03f && sprung < 1.2f; alles &= gut;
            Console.WriteLine($"{(gut ? "gut " : "ROT ")}{(ego ? "ego_" : "") + a.name,-14} Hand–Griff {hand * 1000,4:0.0} mm · Fuß–Raste {fuss * 1000,4:0.0} mm · Gelenke {naht * 1000,4:0.0} mm · Dehnung {dehn:0.000} · Knie ruckt {sprung:0.00} m/s je Bild");
        }
        Console.WriteLine(alles ? "SITZ GRÜN" : "SITZ ROT"); return alles;
    }
    public static void Schreibe(string datei)
    {
        var o = new StringBuilder("{"); int n = 0;
        foreach (bool ego in new[] { false, true }) foreach (var a in ALLE)
        {
            int k = 0; Spiele(a, ego, (t, l, r, f) => { if (k >= 8 || t < a.von + (a.bis - a.von) * k / 7f - 1e-4f) return; if (n++ > 0) o.Append(",\n"); Los.Schreibe(o, $"{(ego ? "ego_" : "")}{a.name}_{k++}", r, f); });
        }
        File.WriteAllText(datei, o.Append("}").ToString()); Console.WriteLine($"{n} Bilder in {datei}");
    }
}
