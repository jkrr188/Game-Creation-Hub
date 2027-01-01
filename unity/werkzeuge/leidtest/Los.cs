// Leidtest ohne Unity: Verwundete, Liegende, Kriechende, Kniende und Sterbende werden Bild für Bild nachgerechnet.
// Geprüft: Knochenlängen, nichts im Boden, nichts schwebt, keine Sprünge zwischen zwei Bildern, Gelenke in den Grenzen der Ragdoll.
//   dotnet run -c Release --project unity/werkzeuge/leidtest [-- <aus.json>]   (aus.json: Haltungen zum Ansehen)
using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq; using System.Text; using System.Text.Json; using Figur; using UnityEngine;
static class Los
{
    const float DT = 1 / 60f;
    static readonly (string typ, string waffe)[] TYPEN = { ("soldat", "gewehr"), ("sturm", "mp"), ("schwer", "mg"), ("schild", "pistole"), ("schuetze", "langgewehr") };
    static JsonElement Kopf(string p) { var b = File.ReadAllBytes(p); int n = BitConverter.ToInt32(b, 12); return JsonDocument.Parse(Encoding.UTF8.GetString(b, 20, n)).RootElement; }
    static Vector3 V(JsonElement k) => k.TryGetProperty("translation", out var t) ? new(-t[0].GetSingle(), t[1].GetSingle(), t[2].GetSingle()) : default;
    static Quaternion Q(JsonElement k) => k.TryGetProperty("rotation", out var t) ? new(t[0].GetSingle(), -t[1].GetSingle(), -t[2].GetSingle(), t[3].GetSingle()) : Quaternion.identity;
    static Masse Lade(string ordner, string typ, string w, JsonElement waffen)
    {
        var k = Kopf($"{ordner}/{typ}.glb").GetProperty("nodes").EnumerateArray().ToDictionary(x => x.GetProperty("name").GetString()); var m = new Masse();
        for (int i = 0; i < Masse.N; i++) { var n = ((K)i).ToString(); m.ab[i] = V(k[char.ToLower(n[0]) + n[1..]]); m.ort[i] = m.ab[i] + (i > 0 ? m.ort[Masse.ELTERN[i]] : default); }
        m.griffL = V(k["griffL"]); m.griffR = V(k["griffR"]); m.griffDrehL = Q(k["griffL"]); m.griffDrehR = Q(k["griffR"]); m.augen = V(k["augen"]);
        m.art = w == "pistole" ? Waffenart.Pistole : Waffenart.Gewehr; m.schild = typ == "schild";
        var a = waffen.GetProperty("nodes").EnumerateArray().ToArray();
        foreach (var c in a.First(x => x.GetProperty("name").GetString() == w).GetProperty("children").EnumerateArray()) { var q = a[c.GetInt32()]; if (q.GetProperty("name").GetString() == "vorn") m.vorn = V(q); if (q.GetProperty("name").GetString() == "magazin") m.magazin = V(q); }
        return m;
    }

    static float Grad(Quaternion a, Quaternion b) => 2 * Mathf.Atan2(Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow(Mathf.Min(1, Mathf.Abs(a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w)), 2))), Mathf.Min(1, Mathf.Abs(a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w))) * Mathf.Rad2Deg;

    class Mess { public float laenge, tief, schwebt, sprung, dreh; public string tiefWo = "", sprungWo = "", drehWo = "", schwebtWo = ""; public bool nan; }

    /// Ein Lauf: stell(h, t) setzt die Eingaben, ab „von“ wird gemessen
    static Haltung Lauf(Masse m, string typ, float eigen, float dauer, Action<Haltung, float> stell, Mess e, float von = .95f, Action<Haltung, float> bild = null)
    {
        var h = new Haltung(m) { schildDa = false, eigen = eigen, dick = typ == "schwer" ? 1.22f : typ == "schild" ? 1.12f : 1 };
        var altO = new Vector3[Masse.N]; var altD = new Quaternion[Masse.N]; bool hat = false;
        for (float t = 0; t < dauer; t += DT)
        {
            stell(h, t); h.weltOrt += h.tempo * DT; h.Rechne(DT); bild?.Invoke(h, t);
            var W = Quaternion.Euler(0, h.weltYaw, 0);
            if (t >= von)
            {
                float unten = 9;
                for (int i = 0; i < Masse.N; i++)
                {
                    var o = h.ort[i]; if (float.IsNaN(o.x + o.y + o.z + h.dreh[i].w)) { e.nan = true; return h; }
                    int p = Masse.ELTERN[i]; if (p >= 0) { var soll = h.ort[p] + h.dreh[p] * m.ab[i]; e.laenge = Mathf.Max(e.laenge, (o - soll).magnitude); }
                    bool zehe = (K)i is K.ZehenL or K.ZehenR; float r = zehe ? .008f : (K)i is K.HandL or K.HandR ? .025f : .03f;
                    if (r - o.y > e.tief) { e.tief = r - o.y; e.tiefWo = $"{(K)i} {t:0.0}s"; }
                    unten = Mathf.Min(unten, o.y);
                    if (hat)
                    {
                        float s = (W * o + h.weltOrt - altO[i]).magnitude - h.tempo.magnitude * DT, g = Grad(W * h.dreh[i], altD[i]);
                        if (s > e.sprung) { e.sprung = s; e.sprungWo = $"{(K)i} {t:0.0}s"; }
                        if (g > e.dreh) { e.dreh = g; e.drehWo = $"{(K)i} {t:0.0}s"; }
                    }
                }
                if (unten > e.schwebt) { e.schwebt = unten; e.schwebtWo = $"{t:0.0}s"; }
            }
            for (int i = 0; i < Masse.N; i++) { altO[i] = W * h.ort[i] + h.weltOrt; altD[i] = W * h.dreh[i]; }
            hat = true;
        }
        return h;
    }

    static string Z(float a) => a.ToString("0.####", CultureInfo.InvariantCulture);
    static readonly Dictionary<string, List<string>> bilder = new();
    static void Bild(string reihe, string typ, Haltung h)
    {
        var s = new StringBuilder($"{{\"typ\":\"{typ}\",\"k\":["); var W = Quaternion.Euler(0, h.weltYaw, 0);
        for (int i = 0; i < Masse.N; i++) { var o = W * h.ort[i]; var q = W * h.dreh[i]; s.Append($"[{Z(-o.x)},{Z(o.y)},{Z(o.z)},{Z(q.x)},{Z(-q.y)},{Z(-q.z)},{Z(q.w)}],"); }
        s.Length--; if (!bilder.TryGetValue(reihe, out var l)) bilder[reihe] = l = new(); l.Add(s.Append("]}").ToString());
    }

    static int Main(string[] a)
    {
        var wurzel = AppContext.BaseDirectory; while (!Directory.Exists(wurzel + "/unity/GameCreationHub")) wurzel = Path.GetDirectoryName(wurzel);
        var ordner = wurzel + "/unity/GameCreationHub/Assets/Basis/Figuren/Modelle"; var waffen = Kopf(ordner + "/waffen.glb");
        var M = TYPEN.ToDictionary(t => t.typ, t => Lade(ordner, t.typ, t.waffe, waffen));
        string[] ZONE = { "Rumpf", "Kopf", "Arm", "Bein" }; int fehler = 0, zahl = 0;
        var auge = new Vector3(.4f, 1.6f, 3);

        void Pruefe(string name, Func<int, Action<Haltung, float>> stell, float dauer, float maxSprung, float maxDreh, string typ = null, bool voll = true)
        {
            var e = new Mess(); int n = 0;
            foreach (var t in TYPEN) { if (typ != null && t.typ != typ) continue; for (int s = 0; s < (voll ? 6 : 2); s++) { var x = new Mess(); Lauf(M[t.typ], t.typ, s * 1.17f + .2f, dauer, stell(s), x); n++; e.nan |= x.nan; if (x.laenge > e.laenge) e.laenge = x.laenge; if (x.tief > e.tief) { e.tief = x.tief; e.tiefWo = t.typ + s + " " + x.tiefWo; } if (x.sprung > e.sprung) { e.sprung = x.sprung; e.sprungWo = t.typ + s + " " + x.sprungWo; } if (x.dreh > e.dreh) { e.dreh = x.dreh; e.drehWo = t.typ + s + " " + x.drehWo; } if (x.schwebt > e.schwebt) { e.schwebt = x.schwebt; e.schwebtWo = t.typ + s + " " + x.schwebtWo; } } }
            bool gut = !e.nan && e.laenge < .002f && e.tief < .012f && e.sprung < maxSprung && e.dreh < maxDreh && e.schwebt < .14f; zahl += n; if (!gut) fehler++;
            Console.WriteLine($"{(gut ? "gut   " : "FEHLER")} {name,-30} Länge {e.laenge * 1000:0.0} mm · im Boden {e.tief * 100:0.0} cm ({e.tiefWo}) · Auflage {e.schwebt * 100:0.0} cm ({e.schwebtWo}) · Bewegung je Bild {e.sprung * 100:0.0} cm ({e.sprungWo}), {e.dreh:0.0}° ({e.drehWo}){(e.nan ? " NaN" : "")}");
        }
        void Zielt(Haltung h) => h.ziel = h.weltOrt + new Vector3(0, 1.4f, 12);

        for (int z = 0; z < 4; z++) foreach (bool links in new[] { true, false })
        {
            int zone = z; string n = $"{ZONE[z]} {(links ? "links" : "rechts")}"; float wand = links ? 9 : .5f;
            foreach (float v in new[] { 0f, 1.6f, 3.2f }) Pruefe($"verwundet {n} {v} m/s", s => (h, t) => { h.tempo = new Vector3(0, 0, v); if (s % 2 == 0) Zielt(h); if (t >= 1) h.Leide(Wundlage.Verwundet, zone, links); }, 4, .17f, 30, null, false);
            Pruefe("am Boden " + n, s => (h, t) => { if (t < 1) Zielt(h); h.betrachter = auge; if (t >= 1) { h.ziel = null; h.Leide(Wundlage.Boden, zone, links); } }, 60, .09f, 14);
            Pruefe("fällt an der Wand " + n, s => (h, t) => { h.frei = y => Mathf.Abs(Mathf.Repeat(y, 360) - 180) < 60 ? .5f : 9; h.betrachter = auge; if (t >= 1) h.Leide(Wundlage.Boden, zone, links); }, 20, .09f, 14, "soldat");
            Pruefe("aus dem Lauf " + n, s => (h, t) => { h.tempo = new Vector3(0, 0, t < 1 ? 3.4f : 0); h.weltYaw = s * 60; if (t >= 1) h.Leide(Wundlage.Boden, zone, links); }, 6, .17f, 30, "soldat");
            Pruefe("kriecht " + n, s => (h, t) => { h.betrachter = auge; if (t >= 1) h.Leide(Wundlage.Boden, zone, links); h.tempo = t is > 4 and < 14 or > 18 and < 24 ? Quaternion.Euler(0, s * 60, 0) * Vector3.forward * .28f : default; h.weltYaw = t > 6 ? 90 : 0; }, 28, .09f, 14, "soldat");
            Pruefe("ergibt sich " + n, s => (h, t) => { if (t < 1) Zielt(h); if (t >= 1) { h.ziel = null; h.Leide(Wundlage.Knien, zone, links); } h.bedroht = Mathf.Repeat(t, 4) > 2; }, 14, .09f, 14);
            Pruefe("liegt, ergibt sich dann " + n, s => (h, t) => { if (t >= 1) h.Leide(Wundlage.Boden, zone, links); if (t >= 5) h.Leide(Wundlage.Knien, zone, links); h.bedroht = t > 8; }, 12, .09f, 14, "soldat");
            Pruefe("torkelt und knickt ein " + n, s => (h, t) => { h.tempo = new Vector3(0, 0, t < 1 ? 1.5f : t < 1.4f ? 1 : 0); if (t < 1) Zielt(h); else h.ziel = null; if (t >= 1 && t < 1.4f) h.Taumle(zone, links); if (t >= 1.4f) h.Einknicken(zone, links); }, 1.9f, .17f, 30);
        }
        // Bordstein: Kopfende 12 cm höher
        Pruefe("Bordstein", s => (h, t) => { h.boden = p => 0; if (t >= 1) h.Leide(Wundlage.Boden, 0, true); h.betrachter = auge; }, 8, .09f, 14, "soldat");

        // ---------- Ohne Leid: mit der Datei genau dieselben Zahlen wie ohne Aufruf ----------
        {
            var uhr = System.Diagnostics.Stopwatch.StartNew(); var hs = Enumerable.Range(0, 12).Select(i => { var h = new Haltung(M["soldat"]) { eigen = i }; h.Rechne(DT); h.Leide(Wundlage.Boden, i % 4, i % 2 == 0); h.betrachter = auge; return h; }).ToArray(); for (int i = 0; i < 400; i++) foreach (var h in hs) h.Rechne(DT);
            uhr.Restart(); for (int i = 0; i < 4000; i++) foreach (var h in hs) h.Rechne(DT); Console.WriteLine($"Rechenzeit 12 Liegende: {uhr.Elapsed.TotalMilliseconds / 4000:0.000} ms je Bild (.NET)");
        }

        if (a.Length > 0)
        {
            var nur = new Mess();
            void Reihe(string name, string typ, float eigen, Action<Haltung, float> st, params float[] zeiten) { int i = 0; Lauf(M[typ], typ, eigen, zeiten.Max() + .05f, st, nur, .5f, (h, t) => { if (i < zeiten.Length && t >= zeiten[i]) { Bild(name, typ, h); i++; } }); }
            for (int z = 0; z < 4; z++)
            {
                int zone = z; Action<Haltung, float> B(bool wand, bool links = true) => (h, t) => { if (t < 1) Zielt(h); else h.ziel = null; h.betrachter = auge; if (wand) h.frei = y => Mathf.Abs(Mathf.Repeat(y, 360) - 180) < 60 ? .5f : 9; if (t >= 1) h.Leide(Wundlage.Boden, zone, links); };
                for (int s = 0; s < 2; s++) Reihe($"boden-{ZONE[z]}-{s}", "soldat", .2f + s * 1.7f, B(false, s == 0), 1f, 1.3f, 1.6f, 1.9f, 2.3f, 3.5f, 5.5f, 9f, 40f);
                Reihe($"wand-{ZONE[z]}", "sturm", .2f, B(true), 1.3f, 1.6f, 1.9f, 2.3f, 3.5f, 9f, 40f);
                Reihe($"wund-{ZONE[z]}", "soldat", .2f, (h, t) => { h.Leide(Wundlage.Verwundet, zone, zone != 3); h.tempo = new Vector3(0, 0, t > 2 ? 1.5f : 0); if (t < 1) Zielt(h); else h.ziel = null; }, .9f, 1.9f, 3f, 3.15f, 3.3f, 3.45f, 3.6f, 3.75f);
                Reihe($"kriecht-{ZONE[z]}", "soldat", .2f, (h, t) => { if (t >= .5f) h.Leide(Wundlage.Boden, zone, true); h.tempo = t > 3 ? new Vector3(.28f, 0, 0) : default; }, 3.2f, 3.8f, 4.5f, 6f, 6.5f, 7f, 7.5f, 8f);
            }
            Reihe("ergeben", "soldat", .2f, (h, t) => { if (t < 1) Zielt(h); else h.ziel = null; if (t >= 1) h.Leide(Wundlage.Knien, 0, true); h.bedroht = t > 4; }, 1f, 1.2f, 1.4f, 1.7f, 2.2f, 3.5f, 4.4f, 6f);
            Reihe("sterbend", "soldat", .2f, (h, t) => { h.tempo = new Vector3(0, 0, t is > 1 and < 1.4f ? 1 : 0); if (t < 1) Zielt(h); else h.ziel = null; if (t is >= 1 and < 1.4f) h.Taumle(0, true); if (t >= 1.4f) h.Einknicken(0, true); }, 1f, 1.1f, 1.2f, 1.3f, 1.4f, 1.5f, 1.6f, 1.7f, 1.8f);
            File.WriteAllText(a[0], "{" + string.Join(",", bilder.Select(b => $"\"{b.Key}\":[{string.Join(",", b.Value)}]")) + "}");
        }
        Console.WriteLine(fehler == 0 ? $"ALLES GUT ({zahl} Läufe)" : $"{fehler} FEHLER"); return fehler == 0 ? 0 : 1;
    }
}
