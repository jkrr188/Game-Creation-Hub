// Die Funkinsel aus insel.json als Kästen: Boden für die Horde, Sicht und ein Testspieler
using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Kampf { public class Einsatz { } }

class Kasten
{
    public float x, z, y0, y1, halbB, halbT, c, s;
    public Kasten(Vector3 m, Vector3 g, float yaw = 0) { x = m.x; z = m.z; y0 = m.y - g.y / 2; y1 = m.y + g.y / 2; halbB = g.x / 2; halbT = g.z / 2; c = Mathf.Cos(yaw * Mathf.Deg2Rad); s = Mathf.Sin(yaw * Mathf.Deg2Rad); }
    public (float, float) Lokal(float px, float pz) { float dx = px - x, dz = pz - z; return (dx * c - dz * s, dx * s + dz * c); }
    public bool Drin(float px, float pz, float rand) { var (a, b) = Lokal(px, pz); return Mathf.Abs(a) <= halbB + rand && Mathf.Abs(b) <= halbT + rand; }
}

class Insel
{
    public readonly List<Kasten> kaesten = new();
    public readonly JObject d;
    public readonly Kampf.Hordenfeld.Boden boden;
    public readonly float halb;
    static string Wurzel()
    {
        var o = AppContext.BaseDirectory;
        while (o != null && !Directory.Exists(Path.Combine(o, "unity", "GameCreationHub"))) o = Path.GetDirectoryName(o);
        return Path.Combine(o, "unity", "GameCreationHub", "Assets");
    }
    public static string Lies(string pfad) => File.ReadAllText(Path.Combine(Wurzel(), pfad));
    static Vector3 V(JToken t) => new((float)t[0], (float)t[1], (float)t[2]);

    public Insel(bool boot = true)
    {
        d = JObject.Parse(Lies("Daten/nachtflut/insel.json"));
        halb = (float)d["halb"];
        kaesten.Add(new Kasten(new Vector3(0, .7f, 0), V(d["mast"]["sockel"])));
        kaesten.Add(new Kasten(new Vector3(0, 6, 0), new Vector3(.9f, 12, .9f)));
        foreach (var s in d["schuppen"])
        {
            var o = V(s["ort"]);
            float yaw = (float)s["yaw"], w = yaw * Mathf.Deg2Rad;
            foreach (var t in d["schuppenTeile"])
            {
                var m = V(t["mitte"]);
                kaesten.Add(new Kasten(new Vector3(o.x + m.x * Mathf.Cos(w) + m.z * Mathf.Sin(w), m.y, o.z - m.x * Mathf.Sin(w) + m.z * Mathf.Cos(w)), V(t["mass"]), yaw));
            }
        }
        foreach (var b in d["baeume"]) { var o = V(b["ort"]); kaesten.Add(new Kasten(new Vector3(o.x, 1, o.z), new Vector3(.4f, 2, .4f))); }
        foreach (var m in d["feuer"]["masten"]) { var o = V(m); kaesten.Add(new Kasten(new Vector3(o.x, 2, o.z), new Vector3(.22f, 4, .22f))); }
        kaesten.Add(new Kasten(V(d["boot"]["rumpf"]["mitte"]), V(d["boot"]["rumpf"]["mass"])));
        boden = new Kampf.Hordenfeld.Boden(new Vector3(-halb, 0, -halb), new Vector3(halb, 0, halb), (x, z) => Boden(x, z, .42f));
    }
    /// Wie in Unity: Strahl aus 2,4 m nach unten, dann passt eine Kapsel hinein?
    public (bool, float) Boden(float x, float z, float radius)
    {
        if (x * x + z * z > (halb - .6f) * (halb - .6f)) return (false, 0);
        float h = 0;
        foreach (var k in kaesten) if (k.y1 < 2.4f && k.y1 > h && k.Drin(x, z, 0)) h = k.y1;
        foreach (var k in kaesten) if (k.y1 > h + .3f && k.y0 < h + 1.6f && k.Drin(x, z, radius)) return (false, k.y1 > 2 ? Kampf.Hordenfeld.Boden.WAND : h);
        return (true, h);
    }
    public bool Sicht(Vector3 a, Vector3 b)
    {
        foreach (var k in kaesten)
        {
            var (ax, az) = k.Lokal(a.x, a.z);
            var (bx, bz) = k.Lokal(b.x, b.z);
            float t0 = 0, t1 = 1;
            if (Schnitt(ax, bx - ax, -k.halbB, k.halbB, ref t0, ref t1) && Schnitt(az, bz - az, -k.halbT, k.halbT, ref t0, ref t1) && Schnitt(a.y, b.y - a.y, k.y0, k.y1, ref t0, ref t1)) return false;
        }
        return true;
    }
    static bool Schnitt(float p, float d, float a, float b, ref float t0, ref float t1)
    {
        if (Mathf.Abs(d) < 1e-6f) return p >= a && p <= b;
        float u = (a - p) / d, v = (b - p) / d;
        if (u > v) (u, v) = (v, u);
        t0 = Mathf.Max(t0, u);
        t1 = Mathf.Min(t1, v);
        return t0 <= t1;
    }
}
