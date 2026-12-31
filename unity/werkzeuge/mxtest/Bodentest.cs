using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

/// Liegt die Fahrbahn überall geschlossen über dem abgesenkten Gelände, und ist das, was man sieht, auch das, worauf man fährt?
/// Rechnet dieselben Netze wie das Spiel (Bodenkachel) in allen vier Detailstufen, über alle Wege samt Kreuzungen, Abzweigen, Anfang und Ende
static partial class Los
{
    /// Zellen je Stufe: 32 m (fertig in der Szene, FERN_PARK/FERN_RUNDE in MotocrossBoden.cs), 16, 8 und 4 m
    static int Zellen(Strecke T, int stufe) => stufe > 0 ? Bodenkachel.ZELLEN : T.frei ? 64 : 128;

    static void BodenDicht(Strecke T)
    {
        const float LUFT = .02f;      // Meter: So tief darf die Fahrbahn höchstens unter das Gelände tauchen, bevor es als Loch zählt
        const float TREU = .055f;     // Meter zwischen gesehener und gefahrener Fläche in der feinsten Stufe. Bis 3 cm davon sind die gewollte lose Krume
        const float SCHUERZE = .20f;  // so weit hängt der Rand jedes Stücks mindestens nach unten (Bodenkachel.Rechne)
        const float R = Strecke.RASTER;
        Strecken.Aktiv = T.id;
        var relief = new Relief(T);
        int F = T.feld;
        // Gelände wie in MotocrossBoden.Gelaende
        var gelaende = new float[F * F];
        Parallel.For(0, F * F, c => gelaende[c] = T.H[c / F, c % F] - Bodenkachel.Gesenkt(T, c));
        var loecher = new List<(float tief, string wo)>();
        var untreu = new List<(float ab, string wo)>();
        var kanten = new List<(float ab, string wo)>();
        string Wo(float x, float z, int stufe)
        {
            int n = T.nah[T.Zelle(x, z)];
            return $"Stufe {stufe} bei {x:0.0}/{z:0.0}" + (n < 0 ? "" : $" ({(T.frei ? T.LinieBei(n).name + ", " : "")}Meter {T.pts[n].s:0})");
        }
        long punkte = 0;
        var felder = new HashSet<(int x, int z)>();
        for (int c = 0; c < F * F; c++) if (T.lat[c] < T.W + 3) felder.Add((Mathf.FloorToInt((T.x0 + c % F * R) / 16), Mathf.FloorToInt((T.z0 + c / F * R) / 16)));
        var schloss = new object();
        // Randhöhen auf dem 0,5-m-Raster: kleinste und größte Höhe über alle Stufen. Nur an Stückgrenzen von 4 m, dort können Stufen aufeinandertreffen
        var lo = new float[F * F]; var hi = new float[F * F];
        Array.Fill(lo, 1e9f); Array.Fill(hi, -1e9f);
        Parallel.ForEach(felder, new ParallelOptions { MaxDegreeOfParallelism = 4 }, feld =>
        {
            var l = new List<(float, string)>(); var u = new List<(float, string)>(); long da = 0;
            for (int stufe = 0; stufe <= 3; stufe++)
            {
                if (stufe == 0 && ((feld.x & 1) != 0 && felder.Contains((feld.x - 1, feld.z)) || (feld.z & 1) != 0 && felder.Contains((feld.x, feld.z - 1)) || (feld.x & feld.z & 1) != 0 && felder.Contains((feld.x - 1, feld.z - 1)))) continue;
                float kante = 32 >> stufe, s = kante / Zellen(T, stufe);
                int je = stufe == 0 ? 1 : 16 / (int)kante;
                for (int tz = 0; tz < je; tz++) for (int tx = 0; tx < je; tx++)
                {
                    float X = stufe == 0 ? (feld.x >> 1) * 32 : feld.x * 16 + tx * kante, Z = stufe == 0 ? (feld.z >> 1) * 32 : feld.z * 16 + tz * kante;
                    int n = Zellen(T, stufe);
                    var b = new Bodenkachel(n, stufe > 0);
                    b.Rechne(relief, X, Z, kante, 0);
                    // Welche Ecken gehören zu einem gezeichneten Dreieck?
                    int ecken = (n + 1) * (n + 1); var voll = new bool[ecken];
                    for (int i = 0; i < b.zahlI; i += 3) if (b.index[i] < ecken && b.index[i + 1] < ecken && b.index[i + 2] < ecken) voll[b.index[i]] = voll[b.index[i + 1]] = voll[b.index[i + 2]] = true;
                    for (int j = 0; j <= n; j++) for (int i = 0; i <= n; i++)
                    {
                        float x = X + i * s, z = Z + j * s, fx = (x - T.x0) / R, fz = (z - T.z0) / R;
                        int a = (int)fx, e = (int)fz; if (a < 1 || e < 1 || a >= F - 2 || e >= F - 2) continue;
                        fx -= a; fz -= e; int c = e * F + a;
                        float Misch(Func<int, float> f) => (f(c) * (1 - fx) + f(c + 1) * fx) * (1 - fz) + (f(c + F) * (1 - fx) + f(c + F + 1) * fx) * fz;
                        float m = Misch(q => T.lat[q]) - T.W; if (m > 3.5f) continue;
                        float boden = Misch(q => gelaende[q]), eben = Misch(q => T.H[q / F, q % F]), gesenkt = eben - boden;
                        if (gesenkt < LUFT) continue; // hier liegt das Gelände auf seiner richtigen Höhe
                        da++;
                        bool gibt = b.zahlI > 0 && voll[j * (n + 1) + i]; float y = gibt ? b.ecken[j * (n + 1) + i].y : 0;
                        if (!gibt) l.Add((gesenkt, Wo(x, z, stufe) + " fehlt"));
                        else if (y < boden - LUFT) l.Add((boden - y, Wo(x, z, stufe)));
                        if (!gibt) continue;
                        // Reifen rollen auf Relief.Hoehe, Holz liegt als eigenes Modell so hoch über der Erde
                        if (stufe == 3 && m < 0)
                        {
                            float ab = T.Sicht(x, z) + relief.Hoehe(x, z) - y;
                            if (ab > 0 && relief.Hole(Mathf.FloorToInt(x / Relief.KACHEL), Mathf.FloorToInt(z / Relief.KACHEL))?.holz != null) ab = Mathf.Max(0, ab - Relief.BRETTER);
                            if (Mathf.Abs(ab) > TREU) u.Add((Mathf.Abs(ab), Wo(x, z, stufe)));
                        }
                        if ((i == 0 || j == 0 || i == n || j == n) && fx < .01f && fz < .01f) lock (schloss) { lo[c] = Mathf.Min(lo[c], y); hi[c] = Mathf.Max(hi[c], y); }
                    }
                }
            }
            lock (schloss) { loecher.AddRange(l); untreu.AddRange(u); punkte += da; }
        });
        for (int c = 0; c < F * F; c++) if (hi[c] - lo[c] > SCHUERZE) kanten.Add((hi[c] - lo[c], Wo(T.x0 + c % F * R, T.z0 + c / F * R, 0)));
        string Schlimm(List<(float ab, string wo)> l) => l.Count == 0 ? "" : $": {l.Count} Stellen, schlimmste " + string.Join(", ", l.OrderByDescending(q => q.ab).Take(4).Select(q => $"{q.ab * 100:0} cm {q.wo}"));
        Pruef(punkte > 10000 && loecher.Count == 0, $"{T.id}: Fahrbahn überall geschlossen über dem Gelände ({punkte / 1000} Tausend Punkte){Schlimm(loecher)}");
        Pruef(kanten.Count == 0, $"{T.id}: Zwischen zwei Stücken klafft in keiner Detailstufe ein Spalt{Schlimm(kanten)}");
        Pruef(untreu.Count == 0, $"{T.id}: Gefahren wird genau auf dem, was man sieht{Schlimm(untreu)}");
    }
}
