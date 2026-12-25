using System;
using System.IO;
using System.Text;

/// Misst einen fertigen Klang. Alles bei 48 kHz, verschränkte Kanäle
public sealed class Messung
{
    public const int RATE = 48000;
    public double dauer, spitze, laut, mittel, gleich, naht, knacks, still, schwerpunkt, anstieg, breite, ton;
    public int voll, knacksBei;

    /// schleife = Ende und Anfang werden im Spiel aneinandergesetzt
    public static Messung Von(float[] x, int kan, bool schleife)
    {
        var m = new Messung();
        int n = x.Length / kan;
        m.dauer = n / (double)RATE;
        double summe = 0, quadrat = 0;
        foreach (float v in x)
        {
            if (float.IsNaN(v) || float.IsInfinity(v)) throw new Exception("NaN im Klang");
            m.spitze = Math.Max(m.spitze, Math.Abs(v));
            summe += v;
            quadrat += v * (double)v;
            if (Math.Abs(v) >= .999f) m.voll++;
        }
        m.gleich = summe / x.Length;
        m.mittel = Db(Math.Sqrt(quadrat / x.Length));
        (m.laut, _) = Lautstaerke(x, kan);
        m.Knackser(x, kan, n, schleife);
        m.Spektrum(x, kan, n);
        // Anteil der Zeit unter −60 dB; Zeit bis zum lautesten Wert
        int leise = 0, block = RATE / 100, erst = 0;
        double hoch = 0;
        for (int b = 0; b + block <= n; b += block)
        {
            double e = 0;
            for (int i = b * kan; i < (b + block) * kan; i++) e = Math.Max(e, Math.Abs(x[i]));
            if (e < .001) leise++;
        }
        for (int i = 0; i < n; i++) if (Math.Abs(x[i * kan]) > hoch) { hoch = Math.Abs(x[i * kan]); erst = i; }
        m.still = leise / Math.Max(1.0, n / block);
        m.anstieg = erst * 1000.0 / RATE;
        return m;
    }
    public static double Db(double v) => 20 * Math.Log10(Math.Max(1e-7, v));

    /// Lautheit nach ITU-R BS.1770 (K-Filter): lauteste 400 ms und das Mittel über alle Blöcke, die nicht still sind
    public static (double kurz, double lang) Lautstaerke(float[] x, int kan)
    {
        int n = Math.Max(x.Length / kan, RATE * 2 / 5), schritt = RATE / 10;
        var e = new double[n / schritt + 1];
        for (int c = 0; c < kan; c++)
        {
            double a1 = 0, a2 = 0, b1 = 0, b2 = 0, c1 = 0, c2 = 0, d1 = 0, d2 = 0;
            for (int i = 0; i < x.Length / kan; i++)
            {
                double v = x[i * kan + c];
                double y = 1.53512485958697 * v - 2.69169618940638 * a1 + 1.19839281085285 * a2 + 1.69065929318241 * b1 - .73248077421585 * b2;
                a2 = a1; a1 = v; b2 = b1; b1 = y;
                double w = y - 2 * c1 + c2 + 1.99004745483398 * d1 - .99007225036621 * d2;
                c2 = c1; c1 = y; d2 = d1; d1 = w;
                e[i / schritt] += w * w * (kan == 1 ? 2 : 1); // Mono kommt in Unity auf beiden Seiten an
            }
        }
        double best = 0, mittel = 0;
        int zahl = 0;
        for (int b = 0; b + 4 <= Math.Max(4, e.Length); b++)
        {
            double s = 0;
            for (int k = 0; k < 4 && b + k < e.Length; k++) s += e[b + k];
            s /= RATE * .4;
            best = Math.Max(best, s);
            if (s > 1e-7) { mittel += s; zahl++; }
        }
        return (-.691 + 10 * Math.Log10(Math.Max(1e-9, best)), -.691 + 10 * Math.Log10(Math.Max(1e-9, mittel / Math.Max(1, zahl))));
    }

    /// Knackser = ein Knick, der weit aus seiner Umgebung (±2 ms) heraussticht. Bei Schleifen zählt die Nahtstelle eigens, sonst Anfang und Ende
    void Knackser(float[] x, int kan, int n, bool schleife)
    {
        const int F = 96;
        for (int c = 0; c < kan; c++)
        {
            float X(int i) => x[((i % n + n) % n) * kan + c];
            double K(int i) => Math.Abs(X(i + 1) - 2.0 * X(i) + X(i - 1));
            double um = 0;
            for (int i = 1; i <= 2 * F && i < n - 1; i++) um += K(i);
            for (int i = F + 1; i < n - F - 2; i++)
            {
                double k = K(i), mitte = (um - k - K(i - 1) - K(i + 1)) / (2 * F - 3), r = k > .02 ? k / (mitte + .002) : 0;
                if (r > knacks) { knacks = r; knacksBei = i; }
                um += K(i + F) - K(i - F);
            }
            if (schleife)
            {
                double um2 = 0;
                for (int i = 2; i < F; i++) um2 += K(i) + K(n - i);
                naht = Math.Max(naht, Math.Max(K(0), K(n - 1)) / (um2 / (2 * F - 4) + 1e-4));
            }
            else naht = Math.Max(naht, Math.Abs(X(n - 1)) * 100); // Prozent, mit denen der Klang abbricht
        }
    }

    void Spektrum(float[] x, int kan, int n)
    {
        const int N = 8192;
        var p = new double[N / 2];
        for (int o = 0; o == 0 || o + N <= n; o += N / 2)
        {
            var re = new double[N];
            var im = new double[N];
            for (int i = 0; i < N && o + i < n; i++)
            {
                double v = 0;
                for (int c = 0; c < kan; c++) v += x[(o + i) * kan + c];
                re[i] = v / kan * (n < N ? 1 : .5 - .5 * Math.Cos(2 * Math.PI * i / N));
            }
            Fft(re, im);
            for (int i = 1; i < p.Length; i++) p[i] += re[i] * re[i] + im[i] * im[i];
        }
        double s = 0, sf = 0, max = 0;
        for (int i = 1; i < p.Length; i++)
        {
            double hz = i * (double)RATE / N;
            s += p[i];
            sf += p[i] * hz;
            if (p[i] > max) { max = p[i]; ton = hz; }
        }
        schwerpunkt = sf / Math.Max(1e-12, s);
        leistung = p;
        // Wie viele Terzen tragen hörbar bei (−20 dB unter der stärksten)? 1–2 = Pfeifton, über 12 = breit
        double stark = 0;
        var terz = new double[30];
        for (int t = 0; t < 30; t++)
        {
            double mitte = 25 * Math.Pow(2, t / 3.0);
            for (int i = (int)(mitte * .89 * N / RATE); i <= mitte * 1.122 * N / RATE && i < p.Length; i++) terz[t] += p[i];
            stark = Math.Max(stark, terz[t]);
        }
        foreach (double t in terz) if (t > stark * .01) breite++;
    }
    double[] leistung;
    /// Wie weit (dB) die Linie bei hz über ihrer Umgebung liegt: über 6 = deutlich da
    public double Linie(double hz)
    {
        double f = hz * 8192 / RATE, um = 0;
        int zahl = 0;
        double hoch = 0;
        for (int i = Math.Max(1, (int)(f * .75)); i < f * 1.25 + 1; i++)
        {
            if (Math.Abs(i - f) <= 2 + f * .02) hoch = Math.Max(hoch, leistung[i]);
            else { um += Math.Log10(leistung[i] + 1e-12); zahl++; }
        }
        return 10 * (Math.Log10(hoch + 1e-12) - um / Math.Max(1, zahl));
    }
    public static void Fft(double[] re, double[] im)
    {
        int n = re.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int b = n >> 1;
            for (; (j & b) != 0; b >>= 1) j ^= b;
            j ^= b;
            if (i < j) { (re[i], re[j]) = (re[j], re[i]); (im[i], im[j]) = (im[j], im[i]); }
        }
        for (int l = 2; l <= n; l <<= 1)
        {
            double w = -2 * Math.PI / l;
            for (int i = 0; i < n; i += l)
                for (int k = 0; k < l / 2; k++)
                {
                    double c = Math.Cos(w * k), s = Math.Sin(w * k);
                    int a = i + k, b = a + l / 2;
                    double tr = re[b] * c - im[b] * s, ti = re[b] * s + im[b] * c;
                    re[b] = re[a] - tr; im[b] = im[a] - ti;
                    re[a] += tr; im[a] += ti;
                }
        }
    }

    public static void Wav(string pfad, float[] x, int kan)
    {
        using var w = new BinaryWriter(File.Create(pfad));
        w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + x.Length * 2); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        w.Write(16); w.Write((short)1); w.Write((short)kan); w.Write(RATE); w.Write(RATE * 2 * kan); w.Write((short)(2 * kan)); w.Write((short)16);
        w.Write(Encoding.ASCII.GetBytes("data")); w.Write(x.Length * 2);
        foreach (float v in x) w.Write((short)Math.Round(Math.Max(-1, Math.Min(1, v)) * 32767));
    }
}
