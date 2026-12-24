using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Derby;
using UnityEngine;

/// dotnet run -c Release              Fahrgefühl, Bot-Gefechte auf allen Stufen, Boss (Ende: ALLES GRÜN oder Liste der Mängel)
/// dotnet run -c Release -- fahrt     nur das Fahrgefühl
/// dotnet run -c Release -- lauf <stufe> <seed> [sekunden]   ein Gefecht mit Verlauf
/// dotnet run -c Release -- klang [ordner]   Motor und Blech prüfen, mit Ordner auch als WAV
/// dotnet run -c Release -- spur <seed> <sekunden> <datei>   Lagen aller Wagen als JSON, für Bilder außerhalb von Unity
static class Los
{
    static readonly List<string> maengel = new();
    static Arena arena;

    static void Soll(bool ok, string was)
    {
        if (!ok) maengel.Add(was);
        Console.WriteLine((ok ? "  ok    " : "  FEHLT ") + was);
    }

    static int Main(string[] a)
    {
        string datei = "arena.json";
        for (string o = AppContext.BaseDirectory; o != null; o = Path.GetDirectoryName(o))
            if (File.Exists(datei = Path.Combine(o, "unity/GameCreationHub/Assets/Spiele/schrott-derby/arena.json"))) break;
        arena = JsonSerializer.Deserialize<Arena>(File.ReadAllText(datei), new JsonSerializerOptions { IncludeFields = true });
        if (a.Length > 2 && a[0] == "lauf") { Lauf(int.Parse(a[1]), int.Parse(a[2]), a.Length > 3 ? float.Parse(a[3]) : 400, true); return 0; }
        if (a.Length > 3 && a[0] == "spur") { Spur(int.Parse(a[1]), float.Parse(a[2]), a[3]); return 0; }
        if (a.Length > 0 && a[0] == "klang") { Klang(a.Length > 1 ? a[1] : null); return maengel.Count; }
        Fahrt();
        if (a.Length == 0) { Gefechte(); Boss(); Anschlag(); Klang(null); }
        Console.WriteLine(maengel.Count == 0 ? "ALLES GRÜN" : "MÄNGEL:\n  " + string.Join("\n  ", maengel));
        return maengel.Count;
    }

    // ---------- Fahrgefühl ----------
    static Fahrwerk Auto(string typ, string art, Vector3 ort, float yaw, float v, out Feld F)
    {
        F = new Feld(new Arena { halbmesser = 4000 });
        var f = new Fahrwerk(Mass.Von(typ), Fahrwerte.Von(art));
        f.Setze(ort, yaw, v);
        return f;
    }
    static void Fahrt()
    {
        Console.WriteLine("Fahrgefühl");
        foreach (var (typ, art) in new[] { ("muscle", "arcade"), ("muscle", "drift"), ("pickup", "truck"), ("buggy", "drift"), ("bosstruck", "truck") })
        {
            var f = Auto(typ, art, default, 0, 0, out var F);
            for (int i = 0; i < 120; i++) f.Schritt(default, F);
            float ruhe = f.Fuss.y, kipp = f.Oben.y;
            float t50 = 0, t100 = 0;
            var gas = new Steuer { gas = 1 };
            int n = 0;
            for (; n < 60 * 12; n++)
            {
                f.Schritt(gas, F);
                if (t50 == 0 && f.Tempo > 50 / 3.6f) t50 = n / 60f;
                if (t100 == 0 && f.Tempo > 100 / 3.6f) t100 = n / 60f;
            }
            float spitze = f.Tempo * 3.6f, spur = f.p.x;
            float von = f.p.z;
            var bremse = new Steuer { gas = -1 };
            for (n = 0; n < 600 && f.Tempo > 1; n++) f.Schritt(bremse, F);
            float weg = f.p.z - von;
            // Kurve bei 60 km/h, dann Handbremse
            f = Auto(typ, art, default, 0, 60 / 3.6f, out F);
            var kurve = new Steuer { gas = .6f, lenken = 1 };
            float quer = 0, kippK = 1;
            for (n = 0; n < 120; n++) { f.Schritt(kurve, F); quer = Mathf.Max(quer, Mathf.Abs(f.drift)); kippK = Mathf.Min(kippK, f.Oben.y); }
            float gier = f.w.y * Mathf.Rad2Deg, tk = f.v.magnitude * 3.6f;
            f = Auto(typ, art, default, 0, 70 / 3.6f, out F);
            float hb = 0;
            var haken = new Steuer { gas = 1, lenken = 1, handbremse = true };
            int bis90 = 0;
            for (n = 0; n < 70; n++) { f.Schritt(haken, F); hb = Mathf.Max(hb, Mathf.Abs(f.drift)); if (bis90 == 0 && Mathf.Abs(f.Yaw) > 90) bis90 = n; }
            // Danach Gas geradeaus: fängt er sich?
            for (n = 0; n < 90; n++) f.Schritt(gas, F);
            Console.WriteLine($"  {typ,-9} {art,-6} Ruhe {ruhe,5:0.00} m, 0–50 {t50:0.0} s, 0–100 {t100:0.0} s, Spitze {spitze:0} km/h, Bremsweg {weg:0} m, " +
                $"Kurve {gier:0} °/s bei {tk:0} km/h (quer {quer:0}°, Kippen {Mathf.Acos(kippK) * 57.3f:0}°), Handbremse quer {hb:0}°, 90° in {bis90 / 60f:0.0} s, danach {f.Tempo * 3.6f:0} km/h quer {Mathf.Abs(f.drift):0}°");
            Soll(Mathf.Abs(ruhe) < .05f && kipp > .999f, $"{typ} {art}: steht ruhig auf den Rädern");
            Soll(Mathf.Abs(spur) < .5f, $"{typ} {art}: fährt geradeaus");
            Soll(kippK > .8f, $"{typ} {art}: kippt in der Kurve nicht um");
            Soll(Mathf.Abs(f.drift) < 12, $"{typ} {art}: fängt sich nach der Handbremse");
        }
        // Sprung über die Mitte
        var r = new Feld(arena);
        foreach (float v in new[] { 14f, 20f, 25f, 30f })
        {
            var f = new Fahrwerk(Mass.Von("muscle"), new Fahrwerte());
            f.Setze(new Vector3(0, 0, -22), 0, v);
            float hoch = 0, luft = 0, kipp = 1;
            for (int n = 0; n < 240 && f.p.z < 30; n++)
            {
                f.Schritt(new Steuer { gas = .4f }, r);
                Kollision.Umgebung(f, r, false, out _);
                hoch = Mathf.Max(hoch, f.Fuss.y);
                luft = Mathf.Max(luft, f.luftZeit);
                kipp = Mathf.Min(kipp, f.Oben.y);
            }
            Console.WriteLine($"  Sprung mit {v * 3.6f:0} km/h: {hoch:0.0} m hoch, {luft:0.0} s Luft, danach {f.Tempo * 3.6f:0} km/h, Neigung bis {Mathf.Acos(kipp) * 57.3f:0}°");
            Soll(f.Oben.y > .9f, $"Sprung mit {v * 3.6f:0} km/h landet auf den Rädern");
        }
        // Frontal und in die Seite
        foreach (var (name, yaw, ort) in new[] { ("frontal", 180f, new Vector3(.3f, 0, 9)), ("Seite", 90f, new Vector3(0, 0, 9)) })
        {
            var a = Auto("muscle", "arcade", new Vector3(0, 0, -9), 0, 25, out var F);
            var b = Auto("pickup", "truck", ort, yaw, name == "frontal" ? 12 : 0, out _);
            float wucht = 0;
            for (int n = 0; n < 150; n++) { a.Schritt(default, F); b.Schritt(default, F); if (Kollision.Wagen(a, b, out var t)) wucht = Mathf.Max(wucht, t.wucht); }
            Console.WriteLine($"  Aufprall {name}: {wucht:0.0} m/s, danach Muscle ({a.p.x:0.0} {a.p.z:0.0}), Pickup ({b.p.x:0.0} {b.p.z:0.0}) gedreht um {Mathf.DeltaAngle(yaw, b.Yaw):0}°");
            Soll(wucht > 15 && b.p.z > ort.z + 1, $"Aufprall {name} schiebt den Gegner weg");
        }
    }

    // ---------- Gefechte ----------
    sealed class Bericht
    {
        public int welle, abschuesse, punkte, verloren, befreit, boss, kaputteZahl;
        public float zeit, raus, hoch, laengsterHaenger, ms;
        public bool tot;
    }
    static Bericht Lauf(int stufe, int seed, float sek, bool zeigen, int stopp = 99, Regeln regeln = null)
    {
        var g = new Gefecht(arena, regeln ?? new Regeln { stufe = stufe }, seed);
        var p = new Pruefer(g);
        var b = new Bericht();
        var steht = new Dictionary<Wagen, (Vector3 o, float t)>();
        var uhr = System.Diagnostics.Stopwatch.StartNew();
        int bosse = 0;
        while (g.zeit < sek && !g.vorbei && g.welle < stopp)
        {
            g.Schritt(p.Denke());
            foreach (var e in g.neu)
            {
                if (e.was == Was.Abschuss && e.wagen.boss) bosse++;
                if (zeigen && e.text != null) Console.WriteLine($"{g.zeit,6:0.0} s  {e.text,-30} Leben {g.ich.leben,4:0}  Punkte {g.punkte,6}  ×{g.combo}  Raketen {g.ich.raketen}  Gegner {g.Uebrig}");
                if (zeigen && e.was == Was.Treffer && e.wagen.spieler && e.anderer != null && e.text == null && e.kraft > 12) Console.WriteLine($"{g.zeit,6:0.0} s  −{e.kraft:0} durch {e.anderer.werte.name}");
            }
            foreach (var w in g.wagen)
            {
                float r = Mathf.Sqrt(w.f.p.x * w.f.p.x + w.f.p.z * w.f.p.z);
                if (!w.einfahrt) b.raus = Mathf.Max(b.raus, r);
                b.hoch = Mathf.Max(b.hoch, w.f.p.y);
                if (!w.lebt || w.spieler) continue;
                if (!steht.TryGetValue(w, out var s) || (s.o - w.f.p).sqrMagnitude > 9) steht[w] = (w.f.p, g.zeit);
                else b.laengsterHaenger = Mathf.Max(b.laengsterHaenger, g.zeit - s.t);
            }
        }
        b.ms = (float)uhr.Elapsed.TotalMilliseconds / (g.zeit * 60);
        b.welle = g.welle; b.abschuesse = g.abschuesse; b.punkte = g.punkte; b.verloren = g.verloren; b.zeit = g.zeit; b.tot = g.vorbei; b.boss = bosse;
        if (zeigen) Console.WriteLine($"Ende: Welle {b.welle}, {b.abschuesse} Abschüsse, {b.punkte} Punkte, {b.zeit:0} s, {(b.tot ? "tot" : "lebt")}, Haenger {b.laengsterHaenger:0.0} s, Radius {b.raus:0.0} m, Höhe {b.hoch:0.0} m, {b.ms:0.000} ms/Schritt");
        return b;
    }
    static void Gefechte()
    {
        Console.WriteLine("Gefechte mit dem Prüf-Fahrer (je 6 Seeds, höchstens 6 min)");
        for (int stufe = 0; stufe < 3; stufe++)
        {
            var l = Enumerable.Range(1, 6).Select(s => Lauf(stufe, s, 360, false)).ToList();
            Console.WriteLine($"  {Regeln.STUFEN[stufe],-7} Wellen {string.Join(' ', l.Select(b => b.welle + (b.tot ? "" : "+")))}, Abschüsse {l.Average(b => b.abschuesse):0}, Punkte {l.Average(b => b.punkte):0}, " +
                $"Bosse {l.Sum(b => b.boss)}, längster Hänger {l.Max(b => b.laengsterHaenger):0.0} s, größter Radius {l.Max(b => b.raus):0.0} m, höchster Flug {l.Max(b => b.hoch):0.0} m, {l.Average(b => b.ms):0.000} ms/Schritt");
            string n = Regeln.STUFEN[stufe];
            if (stufe == 0) Soll(l.Count(b => b.welle >= 4) >= 5, "Leicht: Prüf-Fahrer kommt fast immer in Welle 4 oder weiter");
            if (stufe == 1) Soll(l.Count(b => b.welle >= 3) >= 4, "Normal: meist Welle 3 oder weiter");
            if (stufe == 2) Soll(l.All(b => b.welle >= 1) && l.Average(b => b.welle) < 9, "Schwer: fordernd");
            Soll(l.All(b => b.verloren == 0), n + ": nichts verschwindet oder rechnet sich kaputt");
            Soll(l.All(b => b.raus < arena.halbmesser), n + ": alles bleibt in der Arena");
            Soll(l.All(b => b.hoch < 14), n + ": nichts fliegt unsinnig hoch");
            Soll(l.All(b => b.laengsterHaenger < 12), n + ": kein Gegner steckt länger als 12 s fest");
        }
    }
    static void Boss()
    {
        Console.WriteLine("Boss (sofort, normale Stufe)");
        int weg = 0;
        var zeiten = new List<float>();
        for (int s = 1; s <= 6; s++)
        {
            var g = new Gefecht(arena, new Regeln { stufe = 1, bossAlle = 1 }, s);
            var p = new Pruefer(g);
            while (g.zeit < 180 && !g.vorbei)
            {
                g.Schritt(p.Denke());
                if (!g.neu.Any(e => e.was == Was.Abschuss && e.wagen.boss)) continue;
                weg++;
                zeiten.Add(g.zeit);
                break;
            }
        }
        Console.WriteLine($"  {weg} von 6 geschafft, nach {string.Join(' ', zeiten.Select(z => z.ToString("0")))} s");
        Soll(weg >= 4, "Boss ist schaffbar");
        Soll(zeiten.Count == 0 || zeiten.Average() > 14, "Boss fällt nicht sofort um");
    }

    // ---------- Klang ----------
    static void Klang(string ordner)
    {
        Console.WriteLine("Klang");
        const int R = 48000;
        var m = new V8Klang(R);
        var x = new float[R * 14 * 2];
        for (int i = 0; i < x.Length / 2; i++)
        {
            // Leerlauf, Vollgas durch die Gänge, Schub weg, Drift
            float t = i / (float)R;
            if (i % 800 == 0)
            {
                m.Gas = t < 2 ? 0 : t < 9 ? 1 : t < 11 ? 0 : 1;
                m.Tempo = t < 2 ? 0 : MathF.Min(32, (t - 2) * 5);
                m.Drehzahl = t < 2 ? 900 : 1500 + (t - 2) % 1.8f / 1.8f * 4300;
                m.Schlupf = t > 11 ? .8f : 0;
                m.Nitro = t > 7 && t < 9 ? 1 : 0;
            }
            m.Naechster(out x[i * 2], out x[i * 2 + 1]);
        }
        Pegel("motor", x, 2, ordner);
        var b = new BlechKlang(5);
        Pegel("krach", b.Krach(.95f), 1, ordner);
        Pegel("stoss", b.Krach(.4f), 1, ordner);
        Pegel("schepper", b.Scheppern(), 1, ordner);
        Pegel("holz", b.Holz(), 1, ordner);
        Pegel("horn", b.Horn(), 1, ordner);
        Pegel("geschenk", b.Geschenk(), 1, ordner);
        Pegel("gong", b.Gong(), 1, ordner);
    }
    static void Pegel(string name, float[] x, int kan, string ordner)
    {
        double q = x.Average(v => (double)v * v);
        float spitze = x.Max(MathF.Abs);
        Soll(!x.Any(float.IsNaN) && spitze < 1.001f && q > 1e-5, $"{name}: {x.Length / kan / 48000f:0.0} s, Pegel {Math.Sqrt(q):0.000}, Spitze {spitze:0.00}");
        if (ordner == null) return;
        using var w = new BinaryWriter(File.Create(Path.Combine(ordner, name + ".wav")));
        void T(string s) => w.Write(System.Text.Encoding.ASCII.GetBytes(s));
        T("RIFF"); w.Write(36 + x.Length * 2); T("WAVEfmt "); w.Write(16); w.Write((short)1); w.Write((short)kan); w.Write(48000); w.Write(48000 * 2 * kan);
        w.Write((short)(2 * kan)); w.Write((short)16); T("data"); w.Write(x.Length * 2);
        foreach (float v in x) w.Write((short)(Math.Clamp(v, -1, 1) * 32000));
    }

    /// Alle Regler am Anschlag (Grenzen aus werte.json): es darf wild werden, aber nichts kaputtgehen
    static void Anschlag()
    {
        Console.WriteLine("Regler am Anschlag");
        foreach (var (name, r) in new[]
        {
            ("alles hoch", new Regeln { auto = new Fahrwerte { motor = 6000, haftung = 5, einschlag = .9f, bremse = 120 }, raketeKreis = 20, raketeSchaden = 300, raketen = 40, ramm = 5, mgSchaden = 40, mgPause = .04f, bossAlle = 1 }),
            ("alles niedrig", new Regeln { auto = new Fahrwerte { motor = 1000, haftung = .8f, einschlag = .25f, bremse = 10 }, raketeKreis = 2, raketeSchaden = 10, raketen = 1, ramm = 0, mgSchaden = 1, mgPause = .5f, bossAlle = 10, stufe = 0 }),
            ("Drift am Limit", new Regeln { auto = new Fahrwerte { masse = 1150, motor = 6000, haftung = .8f, einschlag = .9f }, stufe = 0 }),
        })
        {
            var b = Lauf(r.stufe, 4, 150, false, 99, r);
            Soll(b.verloren == 0 && b.raus < arena.halbmesser && b.hoch < 25, $"{name}: Welle {b.welle}, Radius {b.raus:0.0} m, Höhe {b.hoch:0.0} m, Hänger {b.laengsterHaenger:0.0} s, {b.zeit:0} s{(b.tot ? ", tot" : "")}");
        }
    }

    static void Spur(int seed, float sek, string datei)
    {
        var g = new Gefecht(arena, new Regeln { stufe = 0 }, seed);
        var p = new Pruefer(g);
        using var w = new StreamWriter(datei);
        w.Write("[");
        for (int n = 0; g.zeit < sek && !g.vorbei; n++)
        {
            g.Schritt(p.Denke());
            if (n % 6 != 0) continue;
            string Wagen(Derby.Wagen x) => FormattableString.Invariant($"[{x.nummer},\"{x.typ}\",{x.f.Fuss.x:0.00},{x.f.Fuss.y:0.00},{x.f.Fuss.z:0.00},{x.f.q.x:0.000},{x.f.q.y:0.000},{x.f.q.z:0.000},{x.f.q.w:0.000},{(x.wrack ? 1 : 0)}]");
            w.Write((n > 0 ? ",\n" : "") + "[" + string.Join(",", g.wagen.Select(Wagen)) + "]");
        }
        w.Write("]");
    }
}
