using System;
using System.Collections.Generic;
using System.IO;
using Kampf;
using Newtonsoft.Json.Linq;
using UnityEngine;

/// Straße einer Mission als gedrehte Quader auf ebenem Boden: Sicht, Kanten und Wege ohne Unity.
/// Mit innen = true sind die offenen Häuser begehbar: Wände, Türen, Fenster, Treppe und Obergeschoss (Haus.cs)
class Strasse : IUmwelt
{
    public const float DICK = .34f; // wie NavBau
    const float ZELLE = 8;
    public readonly float dick = DICK;
    readonly float gitter = .4f;
    readonly int lagen = 1, flaeche;
    readonly List<Haus> haeuser = new();
    class Kasten { public float x, z, c, s, hw, ht, unten, oben; public Block b; public bool rund; }
    readonly List<Kasten> alle = new();
    readonly Dictionary<(int, int), List<Kasten>> zellen = new();
    public readonly JObject daten;
    public readonly List<Deckungspunkt> deckung = new();
    public int sichten, wege;
    float x0, z0;
    int nx, nz;
    bool[] zu;

    const string LEER = "{haeuser:[],autos:[],deckung:[],szenen:[],laternen:[],grenze:{min:[-60,0,-60],max:[60,0,60]}}";
    public Strasse(string pfad, bool innen = false)
    {
        if (innen) { dick = .26f; gitter = .2f; lagen = 2; } // wie NavBau, wenn eine Treppe in der Szene steht
        // ohne Datei: leerer Platz für das Duell
        daten = JObject.Parse(pfad != null ? File.ReadAllText(pfad) : LEER);
        foreach (var h in daten["haeuser"])
        {
            if (!innen || h["innen"] is not JObject) { Neu(h, (float)h["breite"], 12, (float)h["tiefe"]); continue; }
            var haus = new Haus(h);
            haeuser.Add(haus);
            foreach (var b in haus.waende) Lege(b);
        }
        foreach (var a in daten["autos"]) Neu(a, (float)a["breite"], 1.42f, (float)a["laenge"]);
        foreach (var d in daten["deckung"])
        {   // Maße wie in Editor/Strasse.cs
            float w = (float)d["breite"], t = (float)d["tiefe"];
            bool Ist(float v) => Math.Abs(w - v) < .01f;
            float hoch = (string)d["art"] != "parkluecke" ? .95f : Ist(.5f) ? .68f : Ist(2.5f) ? 1.12f : Ist(.58f) ? .9f : Ist(1) ? 1.2f : .95f;
            Neu(d, w, hoch, t);
        }
        foreach (var s in daten["szenen"])
        {
            string a = (string)s["art"];
            var (w, h, t) = a switch { "gekippt" => (2.5f, 2f, 5.3f), "transporter" => (2.05f, 2.5f, 5.4f), "gitter" => (7f, 1.1f, .3f), _ => (6f, 1.8f, 1.1f) };
            Neu(s, w, h, t);
        }
        foreach (var x in daten["dinge"] ?? new JArray())
            if ((string)x["art"] == "munition") Neu(x, .75f, .42f, .5f);
        foreach (var l in daten["laternen"]) Lege(new Block { ort = new((float)l["ort"][0], 0, (float)l["ort"][2]), breite = .24f, tiefe = .24f, hoehe = 6 });
        x0 = (float)daten["grenze"]["min"][0];
        z0 = (float)daten["grenze"]["min"][2];
        nx = (int)(((float)daten["grenze"]["max"][0] - x0) / gitter) + 1;
        nz = (int)(((float)daten["grenze"]["max"][2] - z0) / gitter) + 1;
        flaeche = nx * nz;
        zu = new bool[flaeche * lagen];
        hoehen = new float[flaeche * lagen];
        for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++)
        {
            int k = i * nz + j;
            float x = x0 + i * gitter, z = z0 + j * gitter;
            hoehen[k] = Hoehe(new(x, 0, z));
            zu[k] = Drin(x, z, dick + .03f, hoehen[k]);
            if (lagen == 1) continue;
            // obere Lage: nur in offenen Häusern, das Treppenloch gehört zur unteren
            var haus = Im(x, z);
            hoehen[k + flaeche] = Haus.OBEN;
            zu[k + flaeche] = haus == null || haus.AufTreppe(x, z) || Drin(x, z, dick + .03f, Haus.OBEN);
        }
        foreach (var k in alle) DeckungsRaster.Sammle(k.b, p => Drin(p.x, p.z, dick, k.b.ort.y) ? null : new Vector3(p.x, Hoehe(p), p.z), deckung);
        kosten = new float[zu.Length];
        vor = new int[zu.Length];
        stand = new int[zu.Length];
    }
    void Neu(JToken t, float w, float h, float tief)
    {
        var o = t["ort"];
        Lege(new Block { ort = new((float)o[0], 0, (float)o[2]), breite = w, hoehe = h, tiefe = tief, yaw = (float?)t["yaw"] ?? 0 });
    }
    void Lege(Block b)
    {
        float w = b.yaw * Mathf.Deg2Rad;
        var k = new Kasten { x = b.ort.x, z = b.ort.z, c = Mathf.Cos(w), s = Mathf.Sin(w), hw = b.breite / 2, ht = b.tiefe / 2, unten = b.ort.y, oben = b.ort.y + b.hoehe, b = b };
        alle.Add(k);
        float r = Taktik.Laenge(k.hw, k.ht) + 1;
        for (int i = Z(k.x - r); i <= Z(k.x + r); i++) for (int j = Z(k.z - r); j <= Z(k.z + r); j++)
        {
            if (!zellen.TryGetValue((i, j), out var l)) zellen[(i, j)] = l = new();
            l.Add(k);
        }
    }
    Haus Im(float x, float z) { foreach (var h in haeuser) if (h.Drin(x, z)) return h; return null; }
    static int Z(float v) => (int)MathF.Floor(v / ZELLE);

    /// Steht ein Körper mit Füßen auf y in einem Quader?
    public bool Drin(float x, float z, float dick, float y = 0)
    {
        if (zellen.TryGetValue((Z(x), Z(z)), out var l)) foreach (var k in l)
        {
            if (k.unten > y + 1.5f || k.oben < y + .3f) continue;
            float dx = x - k.x, dz = z - k.z;
            if (MathF.Abs(dx * k.c - dz * k.s) < k.hw + dick && MathF.Abs(dx * k.s + dz * k.c) < k.ht + dick) return true;
        }
        return false;
    }

    // Strecke gegen alle Quader der überstrichenen Zellen; dick = Körperradius, 0 = Sichtlinie in 3D
    bool Strecke(Vector3 a, Vector3 b, float dick, out float t, out Vector3 n)
    {
        t = 1;
        n = default;
        bool traf = false;
        float lang = Taktik.Flach(a, b);
        int teile = Math.Max(1, (int)MathF.Ceiling(lang / 4));
        (int, int) alt = (9999, 9999);
        for (int i = 0; i <= teile; i++)
        {
            var p = a + (b - a) * (i / (float)teile);
            var z = (Z(p.x), Z(p.z));
            if (z == alt) continue;
            alt = z;
            if (!zellen.TryGetValue(z, out var l)) continue;
            foreach (var k in l) if (Schnitt(k, a, b, dick, out float u, out var m) && u < t) { t = u; n = m; traf = true; }
        }
        return traf;
    }
    static bool Schnitt(Kasten k, Vector3 a, Vector3 b, float dick, out float t, out Vector3 n)
    {
        t = 0;
        n = default;
        float ax = (a.x - k.x) * k.c - (a.z - k.z) * k.s, az = (a.x - k.x) * k.s + (a.z - k.z) * k.c;
        float dx = (b.x - a.x) * k.c - (b.z - a.z) * k.s, dz = (b.x - a.x) * k.s + (b.z - a.z) * k.c, dy = b.y - a.y;
        float ein = -1e9f, aus = 1;
        int achse = 0;
        bool Achse(float o, float d, float mi, float ma, int id)
        {
            if (MathF.Abs(d) < 1e-9f) return o > mi && o < ma;
            float u = (mi - o) / d, v = (ma - o) / d;
            if (u > v) (u, v) = (v, u);
            if (u > ein) { ein = u; achse = id * (d > 0 ? -1 : 1); }
            aus = Math.Min(aus, v);
            return ein < aus;
        }
        if (!Achse(ax, dx, -k.hw - dick, k.hw + dick, 1) || !Achse(az, dz, -k.ht - dick, k.ht + dick, 2)) return false;
        if (dick == 0 && !Achse(a.y, dy, k.unten, k.oben, 3)) return false;
        if (dick > 0 && (k.unten > a.y + 1.5f || k.oben < a.y + .3f)) return false;
        if (aus <= 1e-6f || ein > 1) return false;
        if (ein < 0 && dick == 0) return true;
        if (ein < 0)
        {   // steht schon knapp an der Kante: nur weiter hinein ist zu
            float rx = k.hw + dick - MathF.Abs(ax), rz = k.ht + dick - MathF.Abs(az);
            achse = rx < rz ? (ax > 0 ? 1 : -1) : az > 0 ? 2 : -2;
            float rein = Math.Abs(achse) == 1 ? dx * Math.Sign(achse) : dz * Math.Sign(achse);
            if (rein >= -1e-6f) return false;
        }
        float lx = Math.Abs(achse) == 1 ? Math.Sign(achse) : 0, lz = Math.Abs(achse) == 2 ? Math.Sign(achse) : 0;
        n = new Vector3(lx * k.c + lz * k.s, 0, -lx * k.s + lz * k.c);
        t = Math.Max(0, ein);
        return true;
    }

    public bool Sicht(Vector3 a, Vector3 b) { sichten++; return !Strecke(a, b, 0, out _, out _); }
    public float Hoehe(Vector3 p) => Im(p.x, p.z)?.Hoehe(p) ?? 0;
    public bool Rand(Vector3 von, Vector3 zu, out Vector3 ort, out Vector3 n)
    {
        ort = zu;
        if (Drin(von.x, von.z, dick - .02f, von.y)) { n = default; Boden(von, 2, out ort); return true; }
        bool traf = Strecke(von, zu, dick, out float t, out n);
        if (traf)
        {
            ort = von + (zu - von) * t + n * .01f;
            if (Drin(ort.x, ort.z, dick - .02f, von.y)) ort = von;
        }
        // Geländer und Treppenloch: höher als eine Stufe geht es nicht weiter
        if (Mathf.Abs(Hoehe(ort) - von.y) <= .6f) { ort.y = Hoehe(ort); return traf; }
        n = von - zu;
        n.y = 0;
        n = n.normalized;
        ort = von;
        return true;
    }
    public bool Boden(Vector3 p, float weite, out Vector3 ort)
    {
        for (float r = 0; r <= weite; r += .25f) for (int i = 0; i < (r == 0 ? 1 : 12); i++)
        {
            ort = p + new Vector3(MathF.Sin(i * .5236f) * r, 0, MathF.Cos(i * .5236f) * r);
            int k = Feld(ort);
            if (k >= 0 && !zu[k] && !Drin(ort.x, ort.z, dick, hoehen[k])) { ort.y = Hoehe(ort); return true; }
        }
        ort = p;
        return false;
    }
    int Feld(Vector3 p)
    {
        int i = (int)MathF.Round((p.x - x0) / gitter), j = (int)MathF.Round((p.z - z0) / gitter);
        if (i < 0 || j < 0 || i >= nx || j >= nz) return -1;
        int k = i * nz + j;
        // die Lage, deren Boden näher liegt
        return lagen == 2 && !zu[k + flaeche] && Mathf.Abs(p.y - Haus.OBEN) < Mathf.Abs(p.y - hoehen[k]) ? k + flaeche : k;
    }
    Vector3 Platz(int k) => new(x0 + k % flaeche / nz * gitter, hoehen[k], z0 + k % flaeche % nz * gitter);

    // ---------- A* auf dem Gitter, danach gerade gezogen ----------
    readonly float[] kosten, hoehen;
    readonly int[] vor, stand;
    int lauf;
    readonly PriorityQueue<int, float> offen = new();
    readonly List<Vector3> roh = new();
    public bool Weg(Vector3 von, Vector3 zu3, Vector3[] ecken, out int zahl)
    {
        wege++;
        zahl = 0;
        if (!Boden(von, 2, out var a3) || !Boden(zu3, 3, out var b3)) return false;
        int a = Feld(a3), b = Feld(b3), bi = b % flaeche / nz, bj = b % flaeche % nz;
        lauf++;
        offen.Clear();
        kosten[a] = 0;
        stand[a] = lauf;
        vor[a] = -1;
        offen.Enqueue(a, 0);
        bool da = false;
        while (offen.TryDequeue(out int k, out float f))
        {
            if (k == b) { da = true; break; }
            int i = k % flaeche / nz, j = k % flaeche % nz;
            if (f > kosten[k] + H(i - bi, j - bj) + .01f) continue;
            for (int di = -1; di <= 1; di++) for (int dj = -1; dj <= 1; dj++) for (int l = 0; l < lagen; l++)
            {
                int u = i + di, v = j + dj, m = u * nz + v + l * flaeche;
                if (di == 0 && dj == 0 || u < 0 || v < 0 || u >= nx || v >= nz || zu[m]) continue;
                if (Mathf.Abs(hoehen[m] - hoehen[k]) > .45f) continue; // andere Etage, Geländer
                bool gleich = m / flaeche == k / flaeche;
                int e = m / flaeche * flaeche;
                if (di != 0 && dj != 0 && (!gleich || zu[e + i * nz + v] || zu[e + u * nz + j])) continue;
                float g = kosten[k] + (di != 0 && dj != 0 ? 1.4142f : 1);
                if (stand[m] == lauf && kosten[m] <= g) continue;
                stand[m] = lauf;
                kosten[m] = g;
                vor[m] = k;
                offen.Enqueue(m, g + H(u - bi, v - bj));
            }
        }
        if (!da) return false;
        roh.Clear();
        roh.Add(b3);
        for (int k = vor[b]; k >= 0; k = vor[k]) roh.Add(Platz(k));
        roh.Add(a3);
        roh.Reverse();
        if (Taktik.Flach(von, a3) > .1f) ecken[zahl++] = a3; // steht er zu dicht an einer Wand (Türrahmen), erst einen Schritt weg
        for (int i = 0; i < roh.Count - 1 && zahl < ecken.Length;)
        {
            int best = i + 1;
            for (int s = 64; s >= 1; s /= 2) while (best + s < roh.Count && Gerade(i, best + s)) best += s;
            i = best;
            ecken[zahl++] = roh[i];
        }
        return zahl > 0;
    }
    /// Abkürzen nur auf einer Ebene: Auf Treppen zählt jede Ecke
    bool Gerade(int a, int b)
    {
        if (lagen == 2) for (int i = a + 1; i <= b; i++) if (Mathf.Abs(roh[i].y - roh[a].y) > .2f) return false;
        return !Strecke(roh[a], roh[b], dick, out _, out _);
    }
    static float H(int i, int j) { i = Math.Abs(i); j = Math.Abs(j); return Math.Max(i, j) + .4142f * Math.Min(i, j); }
}
