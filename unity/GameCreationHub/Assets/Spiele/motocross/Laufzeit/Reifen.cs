using UnityEngine;

/// Der Boden unter den Rädern: lose Erde und Feuchte aus dem Relief, Rillen quer zur Fahrt. Ohne Relief alles neutral
public struct Erdreich
{
    /// locker 0 fest … 1 tief · nass 0 staubtrocken … 1 Matsch
    public float locker, nass;
    /// Quergefälle unter den Rädern (+ = rechts höher): Das Rad läuft zur tiefsten Stelle · rille = wie tief es in einer Rille steht (Meter)
    public float quer, rille;
    public static readonly Erdreich Neutral = new() { locker = .4f, nass = .3f };

    /// Halt gegenüber mittlerer Erde (1): Leicht feucht und fest gefahren hält am besten, Staub und tiefe Erde weniger, Matsch am wenigsten
    public float Halt { get { float trocken = Mathf.Clamp01((.25f - nass) * 4), matsch = Mathf.Clamp01((nass - .62f) / .38f); return (1.07f - .175f * locker) * (1 - .06f * trocken) * (1 - .24f * matsch); } }
    /// Zusätzlicher Rollwiderstand gegenüber mittlerer Erde (m/s²)
    public float Zaeh => (locker - .4f) * 1.1f + Mathf.Clamp01((nass - .62f) / .38f) * 1.4f;

    /// Quer zur Fahrt an drei Stellen gemessen. rx/rz = nach rechts
    public static Erdreich Lies(Relief r, float x, float z, float rx, float rz)
    {
        const float A = .19f; float m = r.Hoehe(x, z), re = r.Hoehe(x + rx * A, z + rz * A), li = r.Hoehe(x - rx * A, z - rz * A);
        return new Erdreich { locker = r.Locker(x, z), nass = r.Nass(x, z), quer = Mathf.Clamp((re - li) / (2 * A), -.8f, .8f), rille = Mathf.Clamp((re + li) * .5f - m, -.1f, .2f) };
    }
    public static Erdreich Mittel(Erdreich a, Erdreich b, float t) => new() { locker = Mathf.Lerp(a.locker, b.locker, t), nass = Mathf.Lerp(a.nass, b.nass, t), quer = Mathf.Lerp(a.quer, b.quer, t), rille = Mathf.Lerp(a.rille, b.rille, t) };
}

/// Längskraft eines Rads aus seinem Schlupf. Erde hat keine scharfe Spitze: Auch ein durchdrehendes Rad schiebt noch, nur etwas weniger
public static class Reifen
{
    /// So viel Schlupf braucht der Reifen für gut 70 % seiner Kraft · so viel kostet volles Durchdrehen
    public const float WEICH = .055f, VERLUST = .16f;
    /// Anteil der größten Kraft (−1 … 1)
    public static float Kraft(float schlupf) { float s = schlupf / WEICH; return s / Mathf.Sqrt(1 + s * s) * (1 - VERLUST * Mathf.Clamp01((Mathf.Abs(schlupf) - .25f) / .8f)); }

    /// Ein angetriebenes oder gebremstes Rad. umfang = Tempo der Lauffläche (m/s), will = Schub aus Motor und Bremse (m/s² aufs ganze Motorrad), grenze = Haftung (m/s²),
    /// traege = Drehmasse (Rad, bei eingelegtem Gang auch Motor) als Anteil der Fahrzeugmasse. Gibt den Schub zurück, der am Boden ankommt
    public static float Rad(ref float umfang, float v, float will, float grenze, float traege, bool bremst, float dt, int teile)
    {
        float schub = 0, h = dt / teile, w = Mathf.Max(Mathf.Abs(v), 2.5f);
        will *= 1 + traege; // Beim Rollen ohne Schlupf beschleunigt das Rad einfach mit
        for (int i = 0; i < teile; i++)
        {
            float s = (umfang - v) / w, k = grenze * Kraft(s), q = s / WEICH, steil = grenze / (w * WEICH) / Mathf.Pow(1 + q * q, 1.5f);
            float vorher = umfang; umfang += h * (will - k) / traege / (1 + h * steil / traege); // halb implizit: bleibt auch bei großen Schritten ruhig
            if (bremst && vorher * umfang < 0 || bremst && v * umfang < 0) umfang = 0; // Eine Bremse hält das Rad an, sie dreht es nicht rückwärts
            schub += grenze * Kraft((umfang - v) / w);
        }
        return schub / teile;
    }
}
