using System;
using System.Linq;
using Basis.Ton;

/// Hörprobe der Stimmen und Körperklänge aus LeidKlang (Häuserkampf). `dotnet run -c Release -- leid -o Ordner`
public static class LeidProbe
{
    const int R = Messung.RATE;
    public delegate void Clip(string gruppe, string name, int kan, float pegel, Func<float[]> bau, bool schleife);

    public static void Alle(Clip clip)
    {
        foreach (var (art, zahl, _) in LeidKlang.ARTEN)
        {
            for (int v = 0; v < zahl; v++) { int f = v; clip("leid", art + "_" + v, 1, 1, () => Hoch(LeidKlang.Stimme(art, 1, f)), false); }
            for (int p = 0; p < LeidKlang.Personen; p++) { int wer = p; if (p != 1) clip("leid", art + "_person" + p, 1, 1, () => Hoch(LeidKlang.Stimme(art, wer, 0)), false); }
        }
        // Was das Spiel beim Start nebenher rechnet: alle Personen, alle Fassungen
        if (Environment.GetCommandLineArgs().Contains("leid"))
        {
            var u = System.Diagnostics.Stopwatch.StartNew();
            double sek = 0;
            foreach (var (art, zahl, _) in LeidKlang.ARTEN) for (int p = 0; p < LeidKlang.Personen; p++) for (int v = 0; v < zahl; v++) sek += LeidKlang.Stimme(art, p, v).Length / (double)LeidKlang.RATE;
            Console.WriteLine($"Alle Stimmen: {sek:0} s Klang in {u.Elapsed.TotalSeconds:0.0} s gerechnet, {sek * LeidKlang.RATE * 4 / 1e6:0} MB");
        }
        foreach (var (art, zahl) in LeidKlang.DINGE)
            for (int v = 0; v < zahl; v++) { int f = v; clip("leid", "ding_" + art + "_" + v, 1, 1, () => Hoch(LeidKlang.Koerper(art, f)), false); }
        clip("leid", "ablauf_kopftreffer", 1, 1, Kopftreffer, false);
    }

    /// Von der Rechenrate des Spiels auf 48 kHz, ohne Spiegelungen
    static float[] Hoch(float[] x)
    {
        const int M = 24;
        int mal = R / LeidKlang.RATE;
        var aus = new float[x.Length * mal];
        for (int i = 0; i < aus.Length; i++)
        {
            double m = i / (double)mal, y = 0;
            for (int k = (int)Math.Floor(m) - M + 1; k <= (int)Math.Floor(m) + M; k++)
            {
                if (k < 0 || k >= x.Length) continue;
                double d = m - k;
                y += x[k] * (Math.Abs(d) < 1e-9 ? 1 : Math.Sin(Math.PI * d) / (Math.PI * d)) * (.5 + .5 * Math.Cos(Math.PI * d / M));
            }
            aus[i] = (float)y;
        }
        return aus;
    }

    /// So läuft es im Spiel: getroffen, er schreit, Kopftreffer mitten im Schrei, Stille, der Körper fällt
    static float[] Kopftreffer()
    {
        var x = new float[(int)(3.2f * R)];
        void Lege(float[] c, float t, float laut, float ab = 99)
        {
            for (int i = 0, a = (int)(t * R); i < c.Length && a + i < x.Length; i++)
                x[a + i] += c[i] * laut * (float)Math.Clamp(1 - (i / (double)R - ab) / .021, 0, 1);
        }
        Lege(Hoch(LeidKlang.Koerper("einschlag", 0)), .1f, .9f);
        Lege(Hoch(LeidKlang.Stimme("schrei", 1, 0)), .18f, 1, .72f);
        Lege(Hoch(LeidKlang.Koerper("helm", 1)), .9f, .9f);
        Lege(Hoch(LeidKlang.Koerper("waffenfall", 1)), 1.45f, .6f);
        Lege(Hoch(LeidKlang.Koerper("fall", 1)), 1.6f, .8f);
        return x;
    }
}
