using System;
using System.Collections.Generic;
using System.Linq;
using Mx;
using UnityEngine;

/// Abschnitt SPÜRBAR (`-- werkstatt` am Ende, einzeln `-- spuerbar`): Jedes Teil ändert in den ersten Sekunden etwas deutlich, und jedes hat einen Preis
static partial class Radtest
{
    /// Sekunden, bis das Tempo erreicht ist, auch zwischen zwei Rechenschritten: Ein ganzer Schritt wären bei einer halben Sekunde schon 3 %, mehr als manches Teil ausmacht
    static float Bis(Fahrwerk b, Steuer e, float kmh, float hoechst = 30) { float t = 0, v0; for (; t < hoechst && b.tempo * 3.6f < kmh && b.sturz <= 0; t += DT) { v0 = b.tempo * 3.6f; b.Schritt(e); if (b.tempo * 3.6f >= kmh) return t + DT * Mathf.Clamp01((kmh - v0) / (b.tempo * 3.6f - v0)); if (b.z > T.z0 + 400) b.z -= 340; b.x = T.x0 + 256; b.yaw = b.hd = 0; } return t; }
    static float Spitze(MotorradWerte w) { var b = Ebene(20, w: w, rille: (_, _) => 0f, locker: .1f); Bis(b, new Steuer { gas = 1 }, 999, 25); return b.tempo * 3.6f; }
    /// Sekunden für eine Vierteldrehung mit vollem Einschlag
    static float Ecke(MotorradWerte w, float locker, float nass) { var b = Ebene(11, w: w, rille: (_, _) => 0f, locker: locker, nass: nass); b.rau = 0; float t = 0; for (; t < 5 && b.hd < Mathf.PI / 2 && b.sturz <= 0; t += DT) { b.Schritt(Sim(.35f, 0, 1)); b.tempo = 11; } return t; }
    static float Bremsweg(MotorradWerte w, float lt) { var b = Ebene(20, w: w, rille: (_, _) => 0f, locker: .3f); b.rau = 0; for (int i = 0; i < 30; i++) { b.Schritt(Sim(.5f)); b.tempo = 20; } float z = b.z; for (int i = 0; i < 400 && b.tempo > 1 && b.sturz <= 0; i++) b.Schritt(Sim(0, lt)); return b.z - z; }
    /// Tempo, das nach einer schweren Landung in die Ebene übrig ist, km/h
    static float Landen(MotorradWerte w) { var b = Ebene(18, w: w); b.rau = 0; for (int i = 0; i < 20; i++) b.Schritt(Sim(.4f)); b.tempo = 18; b.boden = false; b.vx = 0; b.vz = 18; b.vy = 0; b.y += 3.6f; int n = 0; while (!b.boden && n++ < 200) b.Schritt(Sim(0)); return b.sturz > 0 ? 0 : b.tempo * 3.6f; }
    /// So schräg (Grad) darf man mit 36 km/h an einem Stamm entlangschrammen
    static float Ast(MotorradWerte w) { float best = 0; for (int g = 2; g < 80; g += 2) { var b = Ebene(10, w: w); b.rau = 0; float a = g * Mathf.Deg2Rad; b.baeume = new List<Vector4> { new(b.x + .5f + .02f, 0, b.z + 4, .5f) }; b.x -= Mathf.Tan(a) * (4 - .5f * Mathf.Sin(a)) - (1 - Mathf.Cos(a)) * .5f; b.yaw = b.hd = a; for (int i = 0; i < 60; i++) b.Schritt(Sim(.2f)); if (b.sturz > 0 || b.stuerze > 0) break; best = g; } return best; }
    /// Schlingern nach einem Schlag: Sekunden, bis es vorbei ist
    static float Schlingern(MotorradWerte w) { var b = Ebene(14, w: w); b.rau = 0; for (int i = 0; i < 20; i++) b.Schritt(Sim(.3f)); b.wackeln = .55f; float t = 0; for (; t < 5 && b.wackeln > 0; t += DT) b.Schritt(Sim(.4f)); return t; }

    public static int Spuerbar()
    {
        fehler = 0; T = new Strecke("heide"); Array.Clear(T.lat, 0, T.lat.Length); Array.Fill(T.nah, -1); T.teile.RemoveAll(f => f.art != "start"); Console.WriteLine("SPÜRBAR, Donner 450");
        // richtung + = mehr ist besser, − = weniger ist besser
        var mess = new (string name, int richtung, Func<MotorradWerte, float> f)[]
        {
            ("0–40", -1, w => Bis(Ebene(0, w: w, rille: (_, _) => 0f, locker: .5f), new Steuer { gas = 1 }, 40)), ("25–45", -1, w => Bis(Ebene(7, w: w, rille: (_, _) => 0f, locker: .1f), new Steuer { gas = 1 }, 45)), ("50–90", -1, w => { var b = Ebene(50 / 3.6f, w: w, rille: (_, _) => 0f, locker: .2f); return Bis(b, new Steuer { gas = 1 }, 90); }), ("Spitze", 1, Spitze),
            ("Ecke fest", -1, w => Ecke(w, .05f, .2f)), ("Ecke lose", -1, w => Ecke(w, .95f, .15f)), ("Ecke Matsch", -1, w => Ecke(w, .7f, .95f)), ("Bremsweg", -1, w => Bremsweg(w, .7f)), ("LT voll", -1, w => Bremsweg(w, 1)), ("Landen", 1, Landen), ("Ast", 1, Ast), ("Schlingern", -1, Schlingern),
            ("Schläge", -1, w => w.schlaege / w.standfest), ("Fels", 1, w => w.haltFels), ("Heck", -1, w => w.heck), ("Luftdrehung", 1, w => w.luftDrehen), ("Gewicht", -1, w => w.gewicht), ("Verzeihen", 1, w => w.standfest),
        };
        var s0 = Tuning.Alle[0]; var serie = mess.Select(m => m.f(Mit(s0))).ToArray(); Console.WriteLine("  Serie: " + string.Join(" · ", mess.Select((m, i) => $"{m.name} {serie[i]:0.00}")));
        foreach (var t in Tuning.Alle.Where(t => !t.Serie))
        {
            var w = Mit(t); var d = mess.Select((m, i) => (m.name, q: m.name == "Ast" ? (m.f(w) - serie[i]) : (m.f(w) / serie[i] - 1) * 100 * m.richtung)).Where(q => Mathf.Abs(q.q) >= 1).OrderByDescending(q => q.q).ToArray();
            Pruef(d.Any(q => q.q >= 4) && d.Any(q => q.q <= -.8f), $"{Tuning.STECK[(int)t.steck]} {t.name}: besser {string.Join(", ", d.Where(q => q.q > 0).Select(q => $"{q.name} {q.q:0}"))} | schlechter {string.Join(", ", d.Where(q => q.q < 0).Reverse().Select(q => $"{q.name} {-q.q:0}"))}");
        }
        Console.WriteLine(fehler == 0 ? "SPÜRBAR: ALLES GRÜN" : $"SPÜRBAR: {fehler} FEHLER"); return fehler;
    }
    static MotorradWerte Mit(Teil t) { var a = new Aufbau("donner"); a.Setze(t); var n = new MotorradWerte(); a.Fuelle(new MotorradWerte(), n); return n; }
}
