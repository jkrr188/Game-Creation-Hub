using System.Diagnostics;

/// Stoppuhr für die eigenen Teile des Spiels auf dem Prozessor. Aus kostet sie nichts, an nur ein paar Nanosekunden.
///   long u = Messuhr.Los(); … Messuhr.Stopp(Messuhr.Teil.Boden, ref u); … Messuhr.Stopp(Messuhr.Teil.Kamera, ref u);
public static class Messuhr
{
    public enum Teil { Rechnen, Boden, Motorrad, Gegner, Kamera, Dreck, Rest, Bewuchs, Anzeige, Zahl }
    public static bool An;
    static readonly long[] summe = new long[(int)Teil.Zahl];

    public static long Los() => An ? Stopwatch.GetTimestamp() : 0;
    /// Rechnet die Zeit seit u dem Teil zu und stellt u neu
    public static void Stopp(Teil teil, ref long u)
    {
        if (!An || u == 0) return;
        long jetzt = Stopwatch.GetTimestamp();
        summe[(int)teil] += jetzt - u;
        u = jetzt;
    }
    public static double Millisekunden(Teil teil) => summe[(int)teil] * 1000.0 / Stopwatch.Frequency;
    public static void Leeren() => System.Array.Clear(summe, 0, summe.Length);
}
