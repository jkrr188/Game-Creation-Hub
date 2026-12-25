using System.Collections.Generic;
using UnityEngine;

/// Was Motocross nur im Stil Neon zeigt: Lichtbahn am Hinterrad (Gegner bekommen mit der Kopie des Motorrads auch ihre) und Leuchtkanten an den Absprüngen
public static class MotocrossNeon
{
    public static void Baue(Transform welt, Strecke T, Motorrad rad)
    {
        // Aufstandspunkt des Hinterrads; beim Wheelie dreht sich das Motorrad genau darum
        StilNeon.Bahn(rad, new Color(1, .66f, .06f), .30f, .15f, new Vector3(0, .03f, Motorrad.HINTEN.z));
        var kanten = new StilNeon.Kanten();
        int zahl = 0;
        foreach (var f in T.teile)
        {
            if (f.art != "sprung") continue;
            kanten.Linie(Absprung(T, f), false, .30f, .24f);
            zahl++;
        }
        kanten.Fertig(welt, "Leuchtkanten Absprünge", StilNeon.GELB);
        Debug.Log($"NEON {T.id}: {zahl} Absprungkanten");
    }

    /// Quer über die Fahrbahn, von Rand zu Rand, alle 25 cm auf den sichtbaren Boden gelegt.
    /// Das Höhenraster (0,5 m) schleift die gerechnete Kante ab, deshalb wird der Grat gesucht und die Leiste 10 cm davor gelegt
    public static List<Vector3> Absprung(Strecke T, Hindernis f)
    {
        float soll = f.s + f.rampe, halb = Halb(T, soll - .5f), best = float.NegativeInfinity, wo = soll;
        for (float s = soll - 1; s <= soll + .5f; s += .05f)
        {
            float h = 0;
            foreach (var p in Quer(T, s, halb * .8f, 8)) h += p.y;
            if (h > best) { best = h; wo = s; }
        }
        var punkte = Quer(T, wo - .1f, halb, Mathf.CeilToInt(halb * 8));
        for (int i = 0; i < punkte.Count; i++) punkte[i] += Vector3.up * -.03f;
        return punkte;
    }
    static List<Vector3> Quer(Strecke T, float s, float halb, int n)
    {
        var o = T.pts[T.Index(s)];
        // Auf den Zentimeter genau an diese Stelle, die Streckenpunkte liegen einen halben Meter auseinander
        float rest = s - o.s, x0 = o.x + Mathf.Sin(o.yaw) * rest, z0 = o.z + Mathf.Cos(o.yaw) * rest;
        var punkte = new List<Vector3>();
        for (int i = 0; i <= n; i++)
        {
            float q = Mathf.Lerp(-halb, halb, i / (float)n), x = x0 + Mathf.Cos(o.yaw) * q, z = z0 - Mathf.Sin(o.yaw) * q;
            punkte.Add(new Vector3(x, T.Sicht(x, z), z));
        }
        return punkte;
    }
    /// Halbe Breite der Fahrbahn an dieser Stelle; im Park hat jede Linie ihre eigene
    static float Halb(Strecke T, float s)
    {
        if (!T.frei) return T.W;
        int i = T.Index(s);
        foreach (var l in T.linien) if (i >= l.ab && i < l.bis) return l.Breite;
        return T.W;
    }
}
