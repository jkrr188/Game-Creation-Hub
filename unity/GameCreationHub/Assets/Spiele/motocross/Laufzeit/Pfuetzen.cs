using System.Collections.Generic;
using UnityEngine;

/// Wo auf der Fahrbahn wirklich Wasser steht: nur in kleinen, flachen Senken. Früher lagen die Aufkleber quer über Buckeln und Rillen,
/// in der Sonne waren das große weiße Flächen, im Schatten blaugraue Folie
public static class Pfuetzen
{
    // ---------- Zahlen zum Nachstellen ----------
    /// So weit rückt eine Pfütze höchstens zur nächsten Senke · Raster der Suche (Meter)
    const float SUCHE = 2.4f, RASTER = .15f;
    /// So tief liegt die Mitte mindestens unter der niedrigsten Stelle des Rands: Sonst liefe das Wasser ab
    const float TIEFE = .02f;
    /// Halbmesser des Wasserspiegels, der größte passende gewinnt · der Aufkleber ist breiter als sein Wasser
    static readonly float[] HALB = { .75f, .6f, .45f, .33f };
    const float RAND = 1.25f;

    /// orte und Ergebnis: x, y, z, Breite des Aufklebers. Wer keine Senke findet, fällt weg
    public static List<Vector4> InSenken(Strecke T, Relief relief, List<Vector4> orte)
    {
        var gut = new List<Vector4>();
        int n = Mathf.RoundToInt(SUCHE / RASTER), rand = Mathf.CeilToInt(HALB[0] / RASTER), N = 2 * (n + rand) + 1;
        var h = new float[N * N];
        foreach (var o in orte)
        {
            for (int j = 0; j < N; j++) for (int i = 0; i < N; i++)
            {
                float x = o.x + (i - n - rand) * RASTER, z = o.z + (j - n - rand) * RASTER;
                h[j * N + i] = T.Sicht(x, z) + relief.Hoehe(x, z);
            }
            float best = 0; Vector4 da = default;
            for (int j = rand; j < N - rand; j++) for (int i = rand; i < N - rand; i++)
            {
                if ((i - n - rand) * (i - n - rand) + (j - n - rand) * (j - n - rand) > n * n) continue;
                foreach (float r in HALB)
                {
                    float spiegel = Spiegel(h, N, i, j, r / RASTER), tief = spiegel - h[j * N + i];
                    if (tief < TIEFE) continue;
                    if (r + tief > best) { best = r + tief; da = new(o.x + (i - n - rand) * RASTER, spiegel, o.z + (j - n - rand) * RASTER, r * 2 * RAND); }
                    break;
                }
            }
            if (best > 0 && !gut.Exists(g => (g.x - da.x) * (g.x - da.x) + (g.z - da.z) * (g.z - da.z) < 1)) gut.Add(da);
        }
        return gut;
    }

    // ---------- Wasserspiegel ----------
    /// Masche des Spiegels (Meter) · so weit unter dem höchsten möglichen Stand steht das Wasser, sonst berührt es den Rand nur als Faden
    const float MASCHE = .06f, UNTER = .004f;
    /// Läuft es am Rand der Suche noch weiter (Rille), sinkt der Stand in solchen Schritten, bis die Senke dicht ist · weniger nasse Punkte sind keine Pfütze
    const float SINKT = .006f;
    const int WENIG = 24;
    /// Eine waagrechte Fläche je Pfütze, nur dort, wo der Boden tiefer liegt. Das Ufer zeichnet der Boden selbst: Er ragt aus dem Wasser.
    /// Früher zog ein Aufkleber die Farbe über jeden Buckel. false = hier hält sich kein Wasser
    public static bool Wasser(Strecke T, Relief relief, Vector4 p, List<Vector3> ecken, List<int> dreiecke)
    {
        float halb = p.w / (2 * RAND), y = p.y - UNTER;
        int n = Mathf.CeilToInt(halb / MASCHE) + 2, N = 2 * n + 1;
        var nass = new bool[N * N];
        bool Tief(int i, int j)
        {
            float x = (i - n) * MASCHE, z = (j - n) * MASCHE;
            return T.Sicht(p.x + x, p.z + z) + relief.Hoehe(p.x + x, p.z + z) < y;
        }
        // Von der Mitte aus, damit nur die eine Senke volläuft
        var offen = new Stack<int>();
        void Hin(int i, int j) { if (i < 0 || j < 0 || i >= N || j >= N || nass[j * N + i] || !Tief(i, j)) return; nass[j * N + i] = true; offen.Push(j * N + i); }
        int zahl = 0;
        for (int stufe = 0; stufe < 40; stufe++, y -= SINKT)
        {
            System.Array.Clear(nass, 0, nass.Length);
            zahl = 0;
            bool dicht = true;
            Hin(n, n);
            while (offen.Count > 0)
            {
                int k = offen.Pop(), i = k % N, j = k / N;
                zahl++;
                if ((i - n) * (i - n) + (j - n) * (j - n) >= halb * halb / (MASCHE * MASCHE)) { dicht = false; offen.Clear(); break; }
                Hin(i + 1, j); Hin(i - 1, j); Hin(i, j + 1); Hin(i, j - 1);
            }
            if (dicht) break;
            zahl = 0;
        }
        if (zahl < WENIG) return false;
        bool Nass(int i, int j) => i >= 0 && j >= 0 && i < N && j < N && nass[j * N + i];
        var platz = new Dictionary<int, int>();
        int Ecke(int i, int j)
        {
            if (platz.TryGetValue(j * N + i, out int da)) return da;
            ecken.Add(new Vector3(p.x + (i - n) * MASCHE, y, p.z + (j - n) * MASCHE));
            return platz[j * N + i] = ecken.Count - 1;
        }
        // Jedes Feld, an dem eine nasse Ecke liegt: So reicht die Fläche bis unter das Ufer
        for (int j = 0; j < N - 1; j++) for (int i = 0; i < N - 1; i++)
        {
            if (!Nass(i, j) && !Nass(i + 1, j) && !Nass(i, j + 1) && !Nass(i + 1, j + 1)) continue;
            int a = Ecke(i, j), b = Ecke(i, j + 1), c = Ecke(i + 1, j + 1), d = Ecke(i + 1, j);
            dreiecke.AddRange(new[] { a, b, c, a, c, d });
        }
        return true;
    }

    /// Niedrigste Stelle auf dem Kreis um (i, j): Bis dorthin kann das Wasser steigen
    static float Spiegel(float[] h, int N, int i, int j, float r)
    {
        float tief = 1e9f;
        for (int k = 0; k < 16; k++)
        {
            float w = k * Mathf.PI / 8;
            int x = i + Mathf.RoundToInt(Mathf.Cos(w) * r), z = j + Mathf.RoundToInt(Mathf.Sin(w) * r);
            tief = Mathf.Min(tief, h[z * N + x]);
        }
        return tief;
    }
}
