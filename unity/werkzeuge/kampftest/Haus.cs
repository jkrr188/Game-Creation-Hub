using System;
using System.Collections.Generic;
using Kampf;
using Newtonsoft.Json.Linq;
using UnityEngine;

/// Offenes Haus aus der Straßendatei („innen“): Wandstücke mit Türen und Fenstern, zwei Etagen, Treppe mit Podest.
/// Möbel fehlen hier, die gibt es nur in Unity
class Haus
{
    public const float UNTEN = .17f, OBEN = 3.17f;
    public readonly List<Block> waende = new();
    readonly Vector3 ort;
    readonly float c, s, yaw, halbB, halbT;
    readonly float vorn, hinten, podest, teilung, links, rechts;

    public Haus(JToken h)
    {
        ort = new((float)h["ort"][0], 0, (float)h["ort"][2]);
        yaw = (float)h["yaw"];
        c = Mathf.Cos(yaw * Mathf.Deg2Rad);
        s = Mathf.Sin(yaw * Mathf.Deg2Rad);
        halbB = (float)h["breite"] / 2;
        halbT = (float)h["tiefe"] / 2;
        var i = h["innen"];
        var t = i["treppe"];
        vorn = (float)t["vorn"];
        hinten = (float)t["hinten"];
        podest = (float)t["podest"];
        rechts = (float)t["lauf1"]["x1"];
        links = (float)t["lauf2"]["x0"];
        teilung = ((float)t["lauf1"]["x0"] + (float)t["lauf2"]["x1"]) / 2;
        foreach (var w in i["waende"]) Wand(w);
        // Mauer zwischen den Läufen, oben als Geländer
        Stueck(true, teilung, podest, vorn, .1f, UNTEN, 4.2f);
    }

    void Wand(JToken w)
    {
        bool laengs = (string)w["achse"] == "z";
        float lage = (float)w["lage"], dicke = (float)w["dicke"], y = UNTEN + (int)w["etage"] * 3, ab = (float)w["von"], bis = (float)w["bis"];
        var l = new List<JToken>(w["oeffnungen"]);
        l.Sort((a, b) => ((float)a["bei"]).CompareTo((float)b["bei"]));
        foreach (var o in l)
        {
            float a = (float)o["bei"] - (float)o["breite"] / 2, b = a + (float)o["breite"], u = (float)o["unten"], ob = (float)o["oben"];
            Stueck(laengs, lage, ab, a, dicke, y, y + 3);
            if (u > .1f) Stueck(laengs, lage, a, b, dicke, y, y + u); // Brüstung unter dem Fenster
            Stueck(laengs, lage, a, b, dicke, y + ob, y + 3);
            ab = b;
        }
        Stueck(laengs, lage, ab, bis, dicke, y, y + 3);
    }
    void Stueck(bool laengs, float lage, float von, float bis, float dicke, float unten, float oben)
    {
        if (bis - von < .02f) return;
        float m = (von + bis) / 2, x = laengs ? lage : m, z = laengs ? m : lage;
        waende.Add(new Block
        {
            ort = new(ort.x + x * c + z * s, unten, ort.z - x * s + z * c), yaw = yaw, hoehe = oben - unten,
            breite = laengs ? dicke : bis - von, tiefe = laengs ? bis - von : dicke,
        });
    }

    (float x, float z) Lokal(float x, float z)
    {
        float dx = x - ort.x, dz = z - ort.z;
        return (dx * c - dz * s, dx * s + dz * c);
    }
    public bool Drin(float x, float z)
    {
        var (u, v) = Lokal(x, z);
        return Mathf.Abs(u) < halbB && Mathf.Abs(v) < halbT;
    }
    public bool AufTreppe(float x, float z)
    {
        var (u, v) = Lokal(x, z);
        return u > links - .06f && u < rechts + .06f && v < vorn && v > hinten;
    }
    /// Boden unter p: Treppe je Lauf schräg, sonst die Etage, auf der p steht
    public float Hoehe(Vector3 p)
    {
        if (!AufTreppe(p.x, p.z)) return p.y > 1.9f ? OBEN : UNTEN;
        var (u, v) = Lokal(p.x, p.z);
        float auf = Mathf.Clamp01((vorn - v) / (vorn - podest)) * 1.5f;
        return v < podest ? UNTEN + 1.5f : u > teilung ? UNTEN + auf : OBEN - auf;
    }
}
