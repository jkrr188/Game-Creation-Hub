using System;
using System.Collections.Generic;
using System.Linq;
using Basis.Ton;
using Kampf;

/// Menschen im Häuserkampf: Stimmen, Atem, Ton im Ohr, Handy und wie dumpf die Welt nach einem Tod wird
public static partial class Los
{
    static void Menschen()
    {
        const string G = "mensch";
        void M(string n, float pegel, double von, double bis, Func<float[]> bau, bool schleife = false)
        {
            int vorher = alle.Count;
            Clip(G, n, 1, pegel, bau, schleife);
            if (alle.Count > vorher) (alle[^1].von, alle[^1].bis) = (von, bis);
        }
        // Am Ohr im Abstand minDistance. Rangfolge: Schuss −11 · Zuruf −12 · Flehen −15 · Gemurmel −19 · Flüstern −23 · Atem −30 · Ton im Ohr −35
        foreach (int s in new[] { 11, 24, 37 }) M("fluestern_" + s, 1, -25, -21, () => KlangBau.Fluestern(s == 24 ? 5 : 9, s, R));
        foreach (int s in new[] { 11, 24, 37 }) M("gemurmel_" + s, 1, -21, -17, () => KlangBau.Gemurmel(s == 24 ? 8 : 14, s, R));
        foreach (int s in new[] { 11, 24, 37 }) M("flehen_" + s, 1, -17, -13, () => KlangBau.Flehen(s == 24 ? 5 : 9, s, R));
        M("zitteratem", Nachhallverlauf.ATEM_LAUT, -32, -27, () => KlangBau.Zitteratem(9.3f, R), true);
        M("tinnitus", Nachhallverlauf.TON_LAUT, -40, -34, () => KlangBau.Tinnitus(5, R), true);
        M("handy", 1, -21, -17, () => KlangBau.Handy(R), true);
        M("handy_runde", 1, -21, -17, () => { var h = KlangBau.Handy(R); return h.Concat(h).ToArray(); }); // die Naht mitten im Klang

        // Dasselbe Gefecht (Schritte, fremde Schüsse) offen, nach einem leichten und nach einem schweren Tod bei 0 s
        foreach (var (n, st) in new[] { ("offen", 0f), ("leicht_30", .3f), ("mittel_60", .6f), ("schwer_100", 1f) })
            Clip(G, "gefecht_" + n, 2, 1, () => Dumpf(Gefecht(), 0, st, out _));
        Clip(G, "szene", 2, 1, Szene);
        if (filter == "" || "mensch verlauf".Contains(filter)) Verlauf();
    }
    static void Lege(float[] x, float[] k, int kan, float t, float v, bool schleife = false)
    {
        int n = k.Length / kan;
        for (int i = 0, a = (int)(t * R); a + i < x.Length / 2 && (schleife || i < n); i++)
            for (int c = 0; c < 2; c++) x[(a + i) * 2 + c] += k[i % n * kan + (kan == 2 ? c : 0)] * v;
    }
    static float[] Gefecht()
    {
        var x = new float[(int)(4.5f * R) * 2];
        for (int s = 0; s < 9; s++) Lege(x, KlangBau.Tritt(KlangBau.Boden.Asphalt, s % 5, R), 1, .1f + s * .48f, .34f);
        var schuss = new SchussKlang(4).Schuss("gewehr");
        foreach (float t in new[] { .35f, .45f, .55f, 2.6f, 2.7f }) Lege(x, schuss, 2, t, .1f); // Gegner auf 25 m
        return x;
    }
    /// Der Tiefpass am Zuhörer (12 dB je Oktave, leichte Überhöhung wie in Unity), der Verlauf läuft wie im Spiel mit 60 Bildern je Sekunde
    static float[] Dumpf(float[] x, float ab, float staerke, out Nachhallverlauf v, Action<int, Nachhallverlauf> je = null)
    {
        v = new Nachhallverlauf();
        bool da = false;
        double[] y1 = new double[2], y2 = new double[2], x1 = new double[2], x2 = new double[2];
        double b0 = 1, b1 = 0, a1 = 0, a2 = 0;
        for (int i = 0; i < x.Length / 2; i++)
        {
            if (i % 800 == 0)
            {
                if (!da && i >= ab * R) { da = true; v.Melde(staerke); }
                v.Schritt(1 / 60f);
                double w = 2 * Math.PI * v.Grenze / R, al = Math.Sin(w) / 2, c = Math.Cos(w), a0 = 1 + al;
                (b0, b1, a1, a2) = ((1 - c) / 2 / a0, (1 - c) / a0, -2 * c / a0, (1 - al) / a0);
            }
            for (int k = 0; k < 2; k++)
            {
                double e = x[i * 2 + k], a = b0 * e + b1 * x1[k] + b0 * x2[k] - a1 * y1[k] - a2 * y2[k];
                x2[k] = x1[k]; x1[k] = e; y2[k] = y1[k]; y1[k] = a;
                if (v.Dumpf) x[i * 2 + k] = (float)a;
            }
            je?.Invoke(i, v);
        }
        return x;
    }
    /// Zum Anhören: Schuss aus der Nähe, die Welt geht zu, Ton und Atem. Bei 4 s flüstert er, ab 5 s klingelt das Handy. Jeder Klang so laut wie im Spiel
    static float[] Szene()
    {
        var x = new float[16 * R * 2];
        Lege(x, KlangBau.Wind(14, R), 2, 0, .22f, true);
        Lege(x, KlangBau.Feuer(7, R), 1, 0, .2f, true);
        for (int s = 0; s < 3; s++) Lege(x, KlangBau.Tritt(KlangBau.Boden.Asphalt, s, R), 1, .1f + s * .55f, .34f);
        for (int s = 0; s < 5; s++) Lege(x, KlangBau.Tritt(KlangBau.Boden.Asphalt, s, R), 1, 3.6f + s * .8f, .25f);
        Lege(x, new SchussKlang(4).Schuss("pistole"), 2, 2, SchussKlang.Laut("pistole") * .9f);
        Lege(x, KlangBau.Handy(R), 1, 7, .5f, true);
        float[] atem = KlangBau.Zitteratem(9.3f, R), ton = KlangBau.Tinnitus(5, R), worte = KlangBau.Fluestern(7, 11, R);
        return Dumpf(x, 2, 1, out _, (i, v) =>
        {
            int a = i - 2 * R, w = i - 4 * R;
            float s = a < 0 ? 0 : atem[a % atem.Length] * v.Atem * Nachhallverlauf.ATEM_LAUT + ton[i % ton.Length] * v.Ton * Nachhallverlauf.TON_LAUT;
            if (w >= 0 && w < worte.Length) s += worte[w] * .6f;
            x[i * 2] += s; x[i * 2 + 1] += s;
            float ende = Math.Min(1, (x.Length / 2 - 1 - i) / (float)R);
            x[i * 2] *= ende; x[i * 2 + 1] *= ende;
        });
    }

    /// Zahlen zum Nachhall: wie weit zu, wie lange, und dass mehrere Tode sich nicht addieren
    static void Verlauf()
    {
        var falsch = new List<string>();
        Console.WriteLine("Nachhall    Grenze (Hz) nach 0,05   0,5     1     2     3     4 s    Ton im Ohr bis   Atem bis");
        foreach (float st in new[] { .2f, .39f, .6f, .8f, 1f })
        {
            var v = new Nachhallverlauf();
            v.Melde(st);
            float tonBis = 0, atemBis = 0, ruhe = 0;
            var g = new List<float>();
            for (int i = 1; i <= 600; i++)
            {
                v.Schritt(1 / 60f);
                if (i is 3 or 30 or 60 or 120 or 180 or 240) g.Add(v.Grenze);
                if (v.Ton > .01f) tonBis = i / 60f;
                if (v.Atem > .01f) atemBis = i / 60f;
                if (ruhe == 0 && v.Ruhe) ruhe = i / 60f;
            }
            Console.WriteLine($"  Stärke {st:0.00}            {string.Join("", g.Select(z => $"{z,7:0}"))}        {tonBis,5:0.0} s       {atemBis,5:0.0} s");
            if (st < .4f && (g[0] < 4000 || g[2] < 20000 || tonBis > 0 || atemBis > 0)) falsch.Add("leichter Nachhall ist zu schwer");
            if (st == 1 && (g[0] > 750 || g[1] > 750 || g[5] < 20000 || atemBis < 6 || atemBis > 7.5f)) falsch.Add("schwerer Nachhall verläuft falsch");
            if (ruhe == 0) falsch.Add("Nachhall kommt nicht zur Ruhe");
        }
        var einer = new Nachhallverlauf();
        var viele = new Nachhallverlauf();
        einer.Melde(1);
        viele.Melde(1);
        for (int i = 0; i < 240; i++)
        {
            if (i % 20 == 5) viele.Melde(.3f);
            einer.Schritt(1 / 60f);
            viele.Schritt(1 / 60f);
            if (i < 90 && Math.Abs(einer.Grenze - viele.Grenze) > 1) { falsch.Add("schwächere Treffer ändern einen schweren Nachhall"); break; }
            if (viele.Grenze < 699 || viele.Ton > 1 || viele.Atem > 1) { falsch.Add("Nachhall addiert sich"); break; }
        }
        // Was vom Gefecht in der ersten Sekunde übrig bleibt: Höhen über 2 kHz sagen dem Ohr, woher etwas kommt
        var offen = Erste(Gefecht());
        foreach (float st in new[] { .2f, .39f, .6f, 1f })
        {
            var zu = Erste(Dumpf(Gefecht(), 0, st, out _));
            double alles = Messung.Lautstaerke(zu, 2).kurz - Messung.Lautstaerke(offen, 2).kurz, hell = Hell(zu) - Hell(offen);
            Console.WriteLine($"  Gefecht bei Stärke {st:0.00}: Lautheit {Math.Round(alles, 1),5:0.0} dB, Höhen 2 bis 8 kHz {Math.Round(hell, 1),5:0.0} dB");
            if (st < .4f && (alles < -3 || hell < -6)) falsch.Add("im Gefecht geht zu viel verloren");
            if (st == 1 && hell > -15) falsch.Add("schwerer Nachhall ist nicht dumpf");
        }
        foreach (var f in falsch) Console.WriteLine("  FALSCH: " + f);
        extra += falsch.Count;
    }
    static int extra;
    static float[] Erste(float[] x) => x[..(R * 2)];
    /// Leistung zwischen 2 und 8 kHz in dB, links
    static double Hell(float[] x)
    {
        const int N = 8192;
        double s = 0;
        for (int o = 0; o + N <= x.Length / 2; o += N / 2)
        {
            double[] re = new double[N], im = new double[N];
            for (int i = 0; i < N; i++) re[i] = x[(o + i) * 2] * (.5 - .5 * Math.Cos(2 * Math.PI * i / N));
            Messung.Fft(re, im);
            for (int i = 2000 * N / R; i < 8000 * N / R; i++) s += re[i] * re[i] + im[i] * im[i];
        }
        return 10 * Math.Log10(s + 1e-12);
    }
}
