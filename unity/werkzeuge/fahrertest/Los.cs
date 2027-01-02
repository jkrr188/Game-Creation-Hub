using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

/// Bewegt Fahrer.cs und Motorrad.cs ohne Unity. Aufruf: dotnet run -c Release --project unity/werkzeuge/fahrertest -- <was> [Datei]
///   posen <json>   schreibt die Knochen für feste Lagen (Stehen, Kurve, Whip …), Vorlage für die Vorschau (Spiele/motocross/Modellbau~/fahrer/posen.json)
///   folgen <json>  Bewegungsabläufe (Anfahren, Whoops, Sprung …), je acht Bilder für den Kontaktbogen (Modellbau~/fahrer/folge_schau.py)
///   sitz           prüft Hände, Gelenke und Dehnung in allen Abläufen (Knie gegen die Motorräder: Modellbau~/fahrer/knie.py)
///   koerper        misst die Arbeit am Sprung, beim Bremsen und beim Schub (Hüfte, Kopf, Ellbogen gegen das Motorrad) und prüft sie gegen Grenzen
///   sturz [laut]   200 Stürze auf allen Strecken: Gelenkgrenzen, Tiefe im Boden, Haltung im Liegen
///   sturzfilm <json> [m/s]  vier Stürze zum Ansehen (Modellbau~/fahrer/sturz_schau.py)
///   lauf [strecke] fährt mit einem Gegner eine Runde und prüft: Hände am Lenker, keine überstreckten Glieder, kein Zittern
static class Los
{
    static Transform T(string n, Transform e, Vector3 o = default) => new(n, e, o);

    public static (Motorrad, Fahrer) Baue()
    {
        var r = new Motorrad(); r.transform.name = "Motorrad"; r.transform.parent = T("Welt", null);
        r.kippe = T("Kippe", r.transform); r.koerper = T("Körper", r.kippe);
        r.schwinge = T("Schwinge", r.koerper, Motorrad.SCHWINGE); r.hinterrad = T("Hinterrad", r.schwinge, Motorrad.HINTEN - Motorrad.SCHWINGE);
        r.lenkung = T("Lenkung", r.koerper, Motorrad.STEUER); r.gabel = T("Gabel", r.lenkung); r.vorderrad = T("Vorderrad", r.gabel, Motorrad.VORN - Motorrad.STEUER);
        var f = new Fahrer(); var o = f.transform; o.name = "Fahrer"; o.parent = r.koerper; f.lenkung = r.lenkung;
        f.becken = T("Becken", o); f.torso = T("Torso", o, Fahrer.LENDE); f.brust = T("Brust", f.torso, Fahrer.BRUST); f.kopf = T("Kopf", f.brust, Fahrer.HALS);
        f.rumpf = new Renderer[0];
        Fahrer.Glied G(int s, bool arm)
        {
            string l = s < 0 ? " links" : " rechts";
            var g = new Fahrer.Glied { s = s, a = arm ? Fahrer.ARM_A : Fahrer.BEIN_A, b = arm ? Fahrer.ARM_B : Fahrer.BEIN_B };
            g.wurzel = T((arm ? "Schulter" : "Hüftgelenk") + l, o); g.oben = T((arm ? "Oberarm" : "Oberschenkel") + l, o); g.unten = T((arm ? "Unterarm" : "Unterschenkel") + l, o); g.ende = T((arm ? "Hand" : "Fuß") + l, o);
            if (arm) { g.huelse = T("Stulpe" + l, o); g.finger = T("Finger" + l, g.ende); g.flatter = T("Flatter" + l, o); var z = T("Zeige1" + l, g.ende, new(s * -.026f, .026f, .027f)); var z2 = T("Zeige2" + l, z, new(0, 0, .029f)); g.zeige = new[] { z, z2, T("Zeige3" + l, z2, new(0, 0, .026f)) }; }
            return g;
        }
        f.arme = new[] { G(-1, true), G(1, true) }; f.beine = new[] { G(-1, false), G(1, false) };
        return (r, f);
    }
    public static IEnumerable<Transform> Knochen(Motorrad r, Fahrer f) => new[] { r.koerper, r.schwinge, r.hinterrad, r.lenkung, r.gabel, r.vorderrad, f.transform, f.becken, f.torso, f.brust, f.kopf }
        .Concat(f.arme.SelectMany(g => new[] { g.wurzel, g.oben, g.unten, g.huelse, g.ende, g.finger, g.flatter }).Concat(f.arme.SelectMany(g => g.zeige))).Concat(f.beine.SelectMany(g => new[] { g.wurzel, g.oben, g.unten, g.ende }));

    /// Feste Lagen. Jede läuft zwei Sekunden, bis alle Federn ruhen
    public static readonly (string name, Lage l)[] LAGEN =
    {
        ("ruhe", new Lage { tempo = 14, gas = .3f, gabel = .03f, daempfer = .03f }),
        ("sitzt", new Lage { tempo = 0, gabel = .03f, daempfer = .04f }),
        ("gas", new Lage { tempo = 22, gas = 1, gabel = .01f, daempfer = .06f }),
        ("bremse", new Lage { tempo = 14, brems = 1, gabel = .11f, daempfer = .0f, neig = -.03f }),
        ("kurve", new Lage { tempo = 11, gas = .6f, lenk = .8f, kipp = -.70f, gabel = .06f, daempfer = .06f }),
        ("anlieger", new Lage { tempo = 24, gas = 1, lenk = -.5f, kipp = .6f, gabel = .06f, daempfer = .07f }),
        ("rampe", new Lage { tempo = 18, gas = 1, neig = .42f, gabel = .06f, daempfer = .09f }),
        ("flug", new Lage { tempo = 18, luft = true, neig = .05f, gas = .4f }),
        ("whip", new Lage { tempo = 18, luft = true, whip = .9f, yaw = .9f, kipp = -.75f, neig = .05f, gas = .4f }),
        ("scrub", new Lage { tempo = 20, luft = true, whip = -1.0f, yaw = -1.0f, kipp = 1.05f, neig = -.05f, gas = .4f, ducken = 1 }),
        ("tief", new Lage { tempo = 18, gabel = .18f, daempfer = .18f, neig = -.1f, gas = .5f }),
        ("hinten", new Lage { tempo = 20, gewicht = 1, gas = .8f }),
        ("wheelie", new Lage { tempo = 12, heben = .6f, gas = .7f }),
        ("geduckt", new Lage { tempo = 24, gas = 1, ducken = 1 }),
    };
    static string Z(float v) => v.ToString("0.######", CultureInfo.InvariantCulture);
    public static string Lage3(Transform t) { var p = t.position; var q = t.rotation; var s = t.localScale; return $"[{Z(p.x)},{Z(p.y)},{Z(p.z)},{Z(q.x)},{Z(q.y)},{Z(q.z)},{Z(q.w)},{Z(s.y)}]"; }
    public static void Schreibe(StringBuilder o, string name, Motorrad r, Fahrer f) => o.Append($"\"{name}\":{{").Append(string.Join(",", Knochen(r, f).Select(k => $"\"{k.name}\":{Lage3(k)}"))).Append('}');

    static void Main(string[] a)
    {
        if (a.Length > 1 && a[0] == "posen") Posen(a[1]); else if (a.Length > 1 && a[0] == "folgen") Ablauf.Schreibe(a[1]); else if (a.Length > 1 && a[0] == "sturzfilm") Sturztest.Film(a[1], a.Length > 2 ? float.Parse(a[2]) : 13); else if (a.Length > 0 && a[0] == "sturz") Environment.ExitCode = Sturztest.Lauf(a.Length > 1) ? 0 : 1; else if (a.Length > 0 && a[0] == "sitz") Environment.ExitCode = Ablauf.Sitz() ? 0 : 1; else if (a.Length > 0 && a[0] == "koerper") Environment.ExitCode = Ablauf.Koerper() ? 0 : 1; else Lauf(a.Length > 1 ? a[1] : "heide", a.Length > 2 ? a[2] : null);
    }
    static void Posen(string datei)
    {
        var o = new StringBuilder("{"); int n = 0;
        foreach (bool ego in new[] { false, true }) foreach (var (name, l) in LAGEN)
        {
            var (r, f) = Baue(); f.ego = ego;
            for (int i = 0; i < 180; i++)
            {
                r.Zeige(l, 1 / 60f);
                if (name == "tief" && i == 176) f.Aufprall(9);
                f.Zeige(l, 1 / 60f);
            }
            if (n++ > 0) o.Append(",\n"); Schreibe(o, (ego ? "ego_" : "") + name, r, f);
        }
        File.WriteAllText(datei, o.Append("}").ToString()); Console.WriteLine($"{n} Lagen in {datei}");
    }

    static void Lauf(string strecke, string film)
    {
        Strecken.Aktiv = strecke; var T0 = new Strecke(); var w = new MotorradWerte(); var spieler = new Fahrwerk(T0, w); var feld = new Mx.Feld(T0, w, spieler, 1, 2);
        Fahrer.Boden = T0.Sicht; var (r, f) = Baue(); var b = feld.alle[0].b; const float DT = 1 / 60f; int n = 0, hand = 0, lang = 0, fuss = 0; float maxGriff = 0, kopfB = 0, bikeB = 0; double zitter = 0;
        var alt = new Dictionary<string, (Vector3 p, Vector3 v)>(); var ruck = new Dictionary<string, float>(); var filmText = new StringBuilder("["); Vector3 kv = default, bv = default, kp = default, bp = default;
        float knieMin = 180, knieMax = 0, ellMin = 180, ellMax = 0;
        for (int i = 0; i < 60 * 70; i++)
        {
            feld.Schritt(); var l = Lage.Von(b); r.Zeige(l, DT); f.Zeige(l, DT); if (l.sturz || i < 120) { alt.Clear(); continue; } n++;
            var glieder = f.arme.Concat(f.beine).ToArray();
            foreach (var g in glieder)
            {
                bool arm = g.huelse != null; float dehn = g.oben.localScale.y; if (dehn > 1.02f) lang++;
                float winkel = 180 - Vector3.Angle(g.oben.rotation * Vector3.up, g.unten.rotation * Vector3.up);
                if (arm) { ellMin = Mathf.Min(ellMin, winkel); ellMax = Mathf.Max(ellMax, winkel); } else { knieMin = Mathf.Min(knieMin, winkel); knieMax = Mathf.Max(knieMax, winkel); }
                var ende = g.unten.TransformPoint(new Vector3(0, g.b, 0)); var soll = arm ? g.ende.TransformPoint(Fahrer.HANDGELENK) : g.ende.position; float ab = (ende - soll).magnitude; maxGriff = Mathf.Max(maxGriff, ab); if (ab > .012f) { if (arm) hand++; else fuss++; }
            }
            // Ruck: Beschleunigung der Glieder gegen das Motorrad, dort wäre Zittern zu sehen
            foreach (var k in Knochen(r, f).Skip(6)) { var p = r.koerper.InverseTransformPoint(k.position); if (alt.TryGetValue(k.name, out var q)) { var v = (p - q.p) / DT; float x = (v - q.v).magnitude; ruck[k.name] = Mathf.Max(ruck.GetValueOrDefault(k.name), x); if (k == f.kopf) zitter += x; alt[k.name] = (p, v); } else alt[k.name] = (p, default); }
            var ko = f.kopf.position; var bo = r.koerper.TransformPoint(new(0, .9f, 0)); if (n > 2) { var k2 = (ko - kp) / DT; var b2 = (bo - bp) / DT; if (n > 3) { kopfB += Mathf.Abs(k2.y - kv.y); bikeB += Mathf.Abs(b2.y - bv.y); } kv = k2; bv = b2; } kp = ko; bp = bo;
            if (film != null && i >= 1200 && i < 1500 && i % 2 == 0) { if (filmText.Length > 1) filmText.Append(",\n"); filmText.Append('{'); Schreibe(filmText, "l", r, f); filmText.Append('}'); }
        }
        if (film != null) File.WriteAllText(film, filmText.Append(']').ToString());
        Console.WriteLine($"{strecke}: {n} Bilder, Hand neben dem Griff {hand}, Fuß neben der Raste {fuss} (größter Abstand {maxGriff * 100:0.0} cm), überstreckte Glieder {lang}");
        Console.WriteLine($"Knie {knieMin:0}–{knieMax:0}°, Ellbogen {ellMin:0}–{ellMax:0}° · Kopf bewegt sich {kopfB / bikeB * 100:0} % so heftig auf und ab wie das Motorrad");
        Console.WriteLine("größter Sprung der Geschwindigkeit je Bild (m/s): " + string.Join(", ", ruck.OrderByDescending(x => x.Value).Take(9).Select(x => $"{x.Key} {x.Value:0.00}")) + $" · Kopf im Schnitt {zitter / n:0.000}");
        bool gut = hand == 0 && fuss == 0 && lang == 0; Console.WriteLine(gut ? "HALTUNG GRÜN" : "HALTUNG ROT"); Environment.ExitCode = gut ? 0 : 1;
    }
}

/// Das Umziehen braucht die Grafikkarte, hier genügt die Hülle
public class Kleidung { public void Zeige(Mx.Outfit o, string bike) { } public void NurSchatten(bool an) { } public static implicit operator bool(Kleidung k) => k != null; }
