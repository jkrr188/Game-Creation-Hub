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
