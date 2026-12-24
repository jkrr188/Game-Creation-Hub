using System;
using System.Collections.Generic;
using System.IO;
using Kampf;
using Newtonsoft.Json.Linq;
using UnityEngine;

/// Straße von Mission 1 als gedrehte Quader auf ebenem Boden: Sicht, Kanten und Wege ohne Unity
class Strasse : IUmwelt
{
    public const float DICK = .34f; // wie NavBau
    const float GITTER = .4f, ZELLE = 8;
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
    public Strasse(string pfad)
    {
        // ohne Datei: leerer Platz für das Duell
        daten = JObject.Parse(pfad != null ? File.ReadAllText(pfad) : LEER);
        foreach (var h in daten["haeuser"]) Neu(h, (float)h["breite"], 12, (float)h["tiefe"]);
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
        foreach (var l in daten["laternen"]) Lege(new Block { ort = new((float)l["ort"][0], 0, (float)l["ort"][2]), breite = .24f, tiefe = .24f, hoehe = 6 });
        x0 = (float)daten["grenze"]["min"][0];
        z0 = (float)daten["grenze"]["min"][2];
        nx = (int)(((float)daten["grenze"]["max"][0] - x0) / GITTER) + 1;
        nz = (int)(((float)daten["grenze"]["max"][2] - z0) / GITTER) + 1;
        zu = new bool[nx * nz];
        for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++) zu[i * nz + j] = Drin(x0 + i * GITTER, z0 + j * GITTER, DICK + .03f);
        foreach (var k in alle) DeckungsRaster.Sammle(k.b, p => Drin(p.x, p.z, DICK) ? null : p, deckung);
        kosten = new float[nx * nz];
        vor = new int[nx * nz];
        stand = new int[nx * nz];
    }
    void Neu(JToken t, float w, float h, float tief)
    {
        var o = t["ort"];
        Lege(new Block { ort = new((float)o[0], 0, (float)o[2]), breite = w, hoehe = h, tiefe = tief, yaw = (float?)t["yaw"] ?? 0 });
    }
    void Lege(Block b)
    {
        float w = b.yaw * Mathf.Deg2Rad;
        var k = new Kasten { x = b.ort.x, z = b.ort.z, c = Mathf.Cos(w), s = Mathf.Sin(w), hw = b.breite / 2, ht = b.tiefe / 2, unten = 0, oben = b.hoehe, b = b };
        alle.Add(k);
        float r = Taktik.Laenge(k.hw, k.ht) + 1;
        for (int i = Z(k.x - r); i <= Z(k.x + r); i++) for (int j = Z(k.z - r); j <= Z(k.z + r); j++)
        {
            if (!zellen.TryGetValue((i, j), out var l)) zellen[(i, j)] = l = new();
            l.Add(k);
        }
    }
    static int Z(float v) => (int)MathF.Floor(v / ZELLE);

    public bool Drin(float x, float z, float dick)
    {
        if (zellen.TryGetValue((Z(x), Z(z)), out var l)) foreach (var k in l)
        {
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
    public float Hoehe(Vector3 p) => 0;
    public bool Rand(Vector3 von, Vector3 zu, out Vector3 ort, out Vector3 n)
    {
        ort = zu;
        if (Drin(von.x, von.z, DICK - .02f)) { n = default; Boden(von, 2, out ort); return true; }
        if (!Strecke(von, zu, DICK, out float t, out n)) return false;
        ort = von + (zu - von) * t + n * .01f;
        if (Drin(ort.x, ort.z, DICK - .02f)) ort = von;
        return true;
    }
    public bool Boden(Vector3 p, float weite, out Vector3 ort)
    {
        for (float r = 0; r <= weite; r += .25f) for (int i = 0; i < (r == 0 ? 1 : 12); i++)
        {
            ort = p + new Vector3(MathF.Sin(i * .5236f) * r, 0, MathF.Cos(i * .5236f) * r);
            int k = Feld(ort);
            if (k >= 0 && !zu[k] && !Drin(ort.x, ort.z, DICK)) { ort.y = 0; return true; }
        }
        ort = p;
        return false;
    }
    int Feld(Vector3 p)
    {
        int i = (int)MathF.Round((p.x - x0) / GITTER), j = (int)MathF.Round((p.z - z0) / GITTER);
        return i < 0 || j < 0 || i >= nx || j >= nz ? -1 : i * nz + j;
    }

    // ---------- A* auf dem Gitter, danach gerade gezogen ----------
    readonly float[] kosten;
    readonly int[] vor, stand;
    int lauf;
    readonly PriorityQueue<int, float> offen = new();
    readonly List<Vector3> roh = new();
    public bool Weg(Vector3 von, Vector3 zu3, Vector3[] ecken, out int zahl)
    {
        wege++;
        zahl = 0;
        if (!Boden(von, 2, out var a3) || !Boden(zu3, 3, out var b3)) return false;
        int a = Feld(a3), b = Feld(b3), bi = b / nz, bj = b % nz;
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
            int i = k / nz, j = k % nz;
            if (f > kosten[k] + H(i - bi, j - bj) + .01f) continue;
            for (int di = -1; di <= 1; di++) for (int dj = -1; dj <= 1; dj++)
            {
                int u = i + di, v = j + dj, m = u * nz + v;
                if (di == 0 && dj == 0 || u < 0 || v < 0 || u >= nx || v >= nz || zu[m]) continue;
                if (di != 0 && dj != 0 && (zu[i * nz + v] || zu[u * nz + j])) continue;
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
        for (int k = vor[b]; k >= 0; k = vor[k]) roh.Add(new(x0 + k / nz * GITTER, 0, z0 + k % nz * GITTER));
        roh.Add(a3);
        roh.Reverse();
        for (int i = 0; i < roh.Count - 1 && zahl < ecken.Length;)
        {
            int best = i + 1;
            for (int s = 64; s >= 1; s /= 2) while (best + s < roh.Count && !Strecke(roh[i], roh[best + s], DICK, out _, out _)) best += s;
            i = best;
            ecken[zahl++] = roh[i];
        }
        return zahl > 0;
    }
    static float H(int i, int j) { i = Math.Abs(i); j = Math.Abs(j); return Math.Max(i, j) + .4142f * Math.Min(i, j); }
}
