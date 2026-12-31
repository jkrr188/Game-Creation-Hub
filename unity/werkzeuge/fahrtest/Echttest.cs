using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Mx;
using UnityEngine;

/// Abschnitt ECHT (`-- echt`): Vorderrad, Hinterrad und Seitenhang am Controller auf festem, losem und nassem Boden. Mit der Tastatur bleibt alles gutmütig
static partial class Radtest
{
    static readonly (string name, float locker, float nass)[] BOEDEN = { ("fest", .1f, .4f), ("lose", .9f, .2f), ("Matsch", .7f, .95f) };

    public static int Echt()
    {
        fehler = 0; T = new Strecke("heide"); Array.Clear(T.lat, 0, T.lat.Length); Array.Fill(T.nah, -1); T.teile.RemoveAll(f => f.art != "start"); Console.WriteLine("ECHT"); Vorderrad(); Hinterrad(); Seitenhang(); Furie(); Console.WriteLine(fehler == 0 ? "ECHT: ALLES GRÜN" : $"ECHT: {fehler} FEHLER"); return fehler;
    }

    /// In voller Schräglage in die Bremse greifen: Wann ist das Vorderrad weg? 9 = gar nicht
    static float Weg(float v, float lt, float gas, float locker, float nass, bool tasten = false, bool faengt = false)
    {
        var b = Ebene(v, rille: (_, _) => 0f, locker: locker, nass: nass); b.rau = 0; for (int i = 0; i < 35; i++) { b.Schritt(tasten ? new Steuer { gas = .5f, lenken = 1 } : Sim(.45f, 0, 1)); b.tempo = v; }
        for (int i = 0; i < 90; i++) { bool los = faengt && b.vorderrad > .3f; b.Schritt(tasten ? new Steuer { gas = lt > 0 ? -1 : 0, lenken = 1 } : Sim(los ? .5f : gas, los ? 0 : lt, los ? .2f : 1)); if (b.sturz > 0) return i * DT; if (b.tempo < 5) break; } return 9;
    }
    static void Vorderrad()
    {
        var o = new List<string>(); var z = new Dictionary<string, float>(); foreach (var (name, l, n) in BOEDEN) { float r = Weg(15, 0, 0, l, n), h = Weg(15, .7f, 0, l, n), gas = Weg(15, 0, .5f, l, n), f = Weg(15, .6f, 0, l, n, faengt: true), t = Weg(15, 1, 0, l, n, true); z[name + "r"] = r; z[name + "h"] = h; z[name + "g"] = gas; z[name + "f"] = f; z[name + "t"] = t; static string S(float q) => q > 8 ? "hält" : $"weg nach {q:0.00} s"; o.Add($"{name}: rollen {S(r)}, LT 70 % {S(h)}, mit Gas {S(gas)}, LT 60 % und gefangen {S(f)}, Tastatur S {S(t)}"); }
        Pruef(BOEDEN.All(b => z[b.name + "t"] > 8 && z[b.name + "g"] > 8 && z[b.name + "f"] > 8) && z["festr"] > 8 && z["festh"] > 8 && z["Matschh"] > .5f && z["Matschh"] < z["festh"] && z["loseh"] < 8, "Vorderrad in Schräglage bei 54 km/h: " + string.Join(" · ", o));
    }
    /// Kurvenausgang: Schräglage halten, Gas öffnen. Gemessen im Mittel der letzten halben Sekunde
    static void Hinterrad()
    {
        float Winkel(float gas, float locker, float nass, string bike, bool tasten = false) { var b = Ebene(11, w: Werte(bike), rille: (_, _) => 0f, locker: locker, nass: nass); b.rau = 0; float s = 0; int n = 0; for (int i = 0; i < 75 && b.sturz <= 0; i++) { b.Schritt(tasten ? new Steuer { gas = 1, lenken = .8f } : Sim(gas, 0, .8f)); if (i >= 45) { s += b.schlupf; n++; } } return b.sturz > 0 ? 99 : Grad(s / n); }
        var o = new List<string>(); var voll = new List<float>(); foreach (var (name, l, n) in BOEDEN) { float h = Winkel(.55f, l, n, "donner"), v = Winkel(1, l, n, "donner"); voll.Add(v); o.Add($"{name} halbes Gas {h:0}°, voll {v:0}°, Tastatur {Winkel(1, l, n, "donner", true):0}°"); }
        Pruef(voll[1] > voll[0] * 1.4f && voll[2] > voll[0] * 1.4f && voll.All(v => v < 40), "Heck am Kurvenausgang, Donner 450: " + string.Join(" · ", o) + " | lose, voll: " + string.Join(", ", Bikes.Alle.Select(b => $"{b.name} {Winkel(1, .9f, .2f, b.id):0}°")));
        // Im weiten Drift das Gas schlagartig zu: Auf festem Boden greift das Hinterrad und schüttelt, auf losem läuft es aus. Weich zugemacht passiert nichts
        float Zu(float locker, float nass, bool weich, bool tasten = false) { var b = Ebene(13, w: Werte("furie"), rille: (_, _) => 0f, locker: .9f, nass: .2f); b.rau = 0; for (int i = 0; i < 60; i++) b.Schritt(tasten ? new Steuer { gas = 1, lenken = 1 } : Sim(1, 0, 1)); var r = Ebene(13, w: Werte("furie"), rille: (_, _) => 0f, locker: locker, nass: nass); b.relief = r.relief; float w = 0; for (int i = 0; i < 40 && b.sturz <= 0; i++) { b.Schritt(tasten ? new Steuer { lenken = 0 } : Sim(weich ? Mathf.Max(0, 1 - i / 25f) : 0, 0, weich ? 0 : .3f)); w = Mathf.Max(w, b.wackeln); } return b.sturz > 0 ? 1 : w; }
        float zf = Zu(.1f, .4f, false), zl = Zu(.9f, .2f, false), zw = Zu(.1f, .4f, true), zt = Zu(.1f, .4f, false, true); Pruef(zf > .2f && zf < .9f && zl < zf && zw < .1f && zt < .1f, $"Gas zu mitten im Drift, Furie 500, Schütteln 0…1: fest {zf:0.00}, lose {zl:0.00}, fest und weich zugemacht {zw:0.00}, Tastatur {zt:0.00}");
    }
    /// Quer über einen Hang, ohne zu lenken: So weit rutscht man in 2 s ab
    static void Seitenhang()
    {
        float Ab(float grad, float locker, float nass, bool tasten) { float m = Mathf.Tan(grad * Mathf.Deg2Rad); for (int j = 0; j < T.feld; j++) for (int i = 0; i < T.feld; i++) T.H[j, i] = T.F[j, i] = 60 + (i * Strecke.RASTER - 256) * m; var b = Ebene2(12, locker, nass); float x0 = b.x; for (int i = 0; i < 120 && b.sturz <= 0; i++) { b.Schritt(tasten ? new Steuer { gas = .5f } : Sim(.4f)); b.tempo = 12; } return b.sturz > 0 ? 99 : x0 - b.x; }
        var o = new List<string>(); var w = new List<float>(); foreach (var (name, l, n) in BOEDEN) { float a = Ab(12, l, n, false), c = Ab(24, l, n, false); w.Add(c); o.Add($"{name} 12° {a:0.0} m, 24° {c:0.0} m, Tastatur {Ab(24, l, n, true):0.0} m"); }
        Pruef(w[0] > .3f && w[1] > w[0] * 1.3f && w[2] > w[1] && w[2] < 12, "Quer am Hang, in 2 s abgerutscht: " + string.Join(" · ", o));
    }
    /// Die 500er am Controller mit dosiertem Gas auf jeder Strecke: wild, aber beherrschbar. Je Strecke 24 verschiedene Fahrer (Kurventempo, Gas im Bogen, Zug an der Bremse) mit je zwei Runden, höchstens ein Sturz auf 16 Runden
    static void Furie()
    {
        foreach (string id in new[] { "heide", "grube", "wald" })
        {
            Strecken.Aktiv = id; var S = new Strecke(id); var baeume = new Bewuchs(S).Hindernisse().ToList(); var wo = new List<string>(); int runden = 0;
            Parallel.For(0, 24, new ParallelOptions { MaxDegreeOfParallelism = 2 }, i =>
            {
                var b = new Fahrwerk(S, Werte("furie")) { baeume = baeume, relief = new Relief(S, 1 + i % 7) }; int r = 0; b.Runde += _ => r++;
                var f = new PadFahrer(b, i) { mut = .84f + .08f * (i * .618f % 1), bogen = .45f + .2f * ((i * .382f + .3f) % 1), bremst = .5f + .2f * ((i * .755f + .1f) % 1), fuehlt = true }; for (int k = 0; k < 60 * 200 && r < 2; k++) b.Schritt(f.Denk());
                lock (wo) { runden += r; foreach (var q in b.sturzOrte) wo.Add($"{q.warum} {q.s:0} m"); }
            });
            Pruef(runden >= 47 && wo.Count <= 3, $"Furie 500 am Controller, dosiertes Gas, {id}: {wo.Count} Stürze in {runden} Runden{string.Concat(wo.Select(w => " · " + w))}");
        }
    }
    /// Wie Ebene, aber auf dem Gelände, das schon steht
    static Fahrwerk Ebene2(float v, float locker, float nass)
    {
        var b = new Fahrwerk(T, new MotorradWerte()); b.rau = 0; Array.Fill(T.nah, 0); var r = new Relief(T); int kx = (int)Mathf.Floor((T.x0 + 256) / Relief.KACHEL), k0 = (int)Mathf.Floor(T.z0 / Relief.KACHEL); for (int kz = k0; kz < k0 + 20; kz++) for (int k = kx - 3; k <= kx + 3; k++) { var f = r.Leere(k, kz); Array.Fill(f.locker, locker); Array.Fill(f.nass, nass); } Array.Fill(T.nah, -1); b.relief = r;
        b.x = T.x0 + 256; b.z = T.z0 + 40; b.y = T.Hoch(b.x, b.z); b.yaw = b.hd = b.neig = 0; b.tempo = b.hv = v; return b;
    }
}
