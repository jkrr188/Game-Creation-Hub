using System;
using System.Collections.Generic;
using UnityEngine;

/// Feines Relief der Fahrbahn: Spurrillen, aufgeworfene Kanten, Erdklumpen. Dieselben Zahlen sieht man (Netz) und spürt man (Fahrwerk),
/// und die Räder verändern sie. Rechnet ohne Unity-Szene, gleiche Saat = gleicher Boden.
/// Das Höhenfeld aus Strecke.cs (Raster 0,5 m) bleibt darunter unverändert: Höhe des Bodens = T.Sicht(x, z) + Hoehe(x, z).
public class Relief
{
    /// Kachel in Metern, Abstand der Messpunkte, Punkte je Kante (die letzte Reihe gehört schon der Nachbarkachel)
    public const float KACHEL = 16, SCHRITT = .125f;
    public const int PUNKTE = 128;
    /// So weit neben dem Fahrbahnrand läuft das Relief aus
    public const float RAND = 2.5f;
    /// Tiefer als so wird keine Rille, höher kein Wulst (Meter)
    public const float TIEF = -.22f, HOCH = .16f;

    public sealed class Feld
    {
        public int kx, kz;
        /// Höhe in Metern, lose Erde 0…1, Feuchte 0…1. Index = z * PUNKTE + x
        public readonly float[] hoehe = new float[PUNKTE * PUNKTE], locker = new float[PUNKTE * PUNKTE], nass = new float[PUNKTE * PUNKTE];
        /// Zählt bei jeder Verformung hoch: Das Netz weiß daran, was neu zu zeichnen ist
        public int stand;
    }

    public readonly Strecke T;
    readonly Dictionary<long, Feld> felder = new();
    readonly int saat;

    public Relief(Strecke t, int saat = 7) { T = t; this.saat = saat; }

    static long Schluessel(int kx, int kz) => ((long)kx << 32) ^ (uint)kz;
    /// Kachel holen, beim ersten Mal wird sie gerechnet. null = hier liegt keine Fahrbahn
    public Feld Hole(int kx, int kz)
    {
        long k = Schluessel(kx, kz);
        if (felder.TryGetValue(k, out var f)) return f;
        f = Rechne(kx, kz);
        felder[k] = f;
        return f;
    }

    /// VORLÄUFIG: zwei einfache Rillen je Fahrbahn, damit Fahrwerk und Netz schon etwas zum Rechnen haben
    Feld Rechne(int kx, int kz)
    {
        var f = new Feld { kx = kx, kz = kz };
        bool etwas = false;
        for (int j = 0; j < PUNKTE; j++) for (int i = 0; i < PUNKTE; i++)
        {
            float x = (kx * PUNKTE + i) * SCHRITT, z = (kz * PUNKTE + j) * SCHRITT;
            int c = T.Zelle(x, z), n = T.nah[c];
            if (n < 0 || T.lat[c] > T.W + RAND) continue;
            etwas = true;
            var p = T.pts[n];
            float quer = (x - p.x) * Mathf.Cos(p.yaw) - (z - p.z) * Mathf.Sin(p.yaw);
            float rand = Mathf.Clamp01((T.W + RAND - Mathf.Abs(quer)) / RAND);
            float a = Mathf.Abs(Mathf.Abs(quer) - 1.4f), rille = -.07f * Mathf.Exp(-a * a * 30) + .03f * Mathf.Exp(-(a - .3f) * (a - .3f) * 40);
            int q = j * PUNKTE + i;
            f.hoehe[q] = rand * (rille + .02f * (Bewuchs.Rausch(x * 1.7f, z * 1.7f, saat) - .5f));
            f.locker[q] = rand * .5f;
            f.nass[q] = rand * Mathf.Clamp01(.3f - f.hoehe[q] * 6);
        }
        return etwas ? f : null;
    }

    float Lies(Func<Feld, float[]> was, float x, float z)
    {
        float a = x / SCHRITT, b = z / SCHRITT;
        int i = Mathf.FloorToInt(a), j = Mathf.FloorToInt(b);
        float u = a - i, v = b - j;
        return Mathf.Lerp(Mathf.Lerp(Punkt(was, i, j), Punkt(was, i + 1, j), u), Mathf.Lerp(Punkt(was, i, j + 1), Punkt(was, i + 1, j + 1), u), v);
    }
    float Punkt(Func<Feld, float[]> was, int i, int j)
    {
        int kx = i >> 7, kz = j >> 7;
        var f = Hole(kx, kz);
        return f == null ? 0 : was(f)[(j - kz * PUNKTE) * PUNKTE + i - kx * PUNKTE];
    }
    static readonly Func<Feld, float[]> H = f => f.hoehe, L = f => f.locker, N = f => f.nass;
    /// Meter über oder unter T.Sicht(x, z). 0 neben der Fahrbahn
    public float Hoehe(float x, float z) => Lies(H, x, z);
    /// Lose Erde 0 (fest gefahren) … 1 (tief und locker)
    public float Locker(float x, float z) => Lies(L, x, z);
    /// Feuchte 0 (staubtrocken) … 1 (nass)
    public float Nass(float x, float z) => Lies(N, x, z);

    /// Ein Rad rollt hier. richtung = Fahrtrichtung (Länge 1), druck 0…1,5 (1 = normale Last), schlupf 0…1 (durchdrehen, rutschen), weg = Meter seit dem letzten Aufruf.
    /// Drückt eine Rille ein, wirft die Kanten auf und schiebt lose Erde zur Seite
    public void Rolle(float x, float z, Vector2 richtung, float druck, float schlupf, float weg)
    {
        float tief = Mathf.Min(weg, .5f) * druck * (.004f + .03f * schlupf);
        const float R = .34f;
        int von = Mathf.CeilToInt((x - R) / SCHRITT), bis = Mathf.FloorToInt((x + R) / SCHRITT);
        for (int j = Mathf.CeilToInt((z - R) / SCHRITT); j <= Mathf.FloorToInt((z + R) / SCHRITT); j++) for (int i = von; i <= bis; i++)
        {
            int kx = i >> 7, kz = j >> 7;
            var f = Hole(kx, kz);
            if (f == null) continue;
            float dx = i * SCHRITT - x, dz = j * SCHRITT - z, quer = Mathf.Abs(dx * richtung.y - dz * richtung.x), laengs = dx * richtung.x + dz * richtung.y;
            if (Mathf.Abs(laengs) > SCHRITT) continue;
            int q = (j - kz * PUNKTE) * PUNKTE + i - kx * PUNKTE;
            float d = quer < .11f ? -tief : quer < .26f ? tief * .55f : 0;
            f.hoehe[q] = Mathf.Clamp(f.hoehe[q] + d * (.4f + .6f * f.locker[q]), TIEF, HOCH);
            f.locker[q] = Mathf.Clamp01(f.locker[q] + (quer < .11f ? -tief * 2 : tief * 5));
            f.stand++;
        }
    }
    /// Frisch gerichtete Bahn (neues Rennen)
    public void Neu() => felder.Clear();
}
