using UnityEngine;

/// Wo im Gelände Erde liegt und wie sie von Weitem aussieht. Reine Rechnung auf den Bildpunkten der Geländemischung (0,5 m), kostet im Spiel nichts:
/// Die Kacheln der Bodenbilder verschwimmen ab 40 m zu einer glatten Fläche wie eine Sanddüne, diese Muster bleiben bis zum Horizont stehen
public static class Erdbild
{
    /// Im Park wächst das Gras bis dicht an die Spur: So viele Meter endet die Erde früher als auf einer Rennstrecke
    const float PARK_SCHMAL = 1.1f;
    /// Erde neben der Bahn, 0…1: geschlossen bis zum Wall, dahinter Buchten, Zungen und Spritzer, die in Kurven weiter ins Gras reichen, und einzelne Reifenspuren
    public static float Spritzer(Strecke T, float x, float z, int zelle)
    {
        float m = T.lat[zelle] - T.W; int n = T.nah[zelle]; if (n < 0 || m > 9) return 0; float enge = Bodenkachel.Enge(T, n); var p = T.pts[n]; m /= enge; float echt = m; if (T.frei) m += PARK_SCHMAL;
        float quer = (x - p.x) * Mathf.Cos(p.yaw) - (z - p.z) * Mathf.Sin(p.yaw), wurf = Mathf.Clamp01(-Mathf.Sign(quer) * p.k * 22); // außen in der Kurve fliegt der Dreck
        // Der Rand springt in drei Größen: lange Buchten, Zungen, Krümel. So liest er sich auch aus der Höhe nicht als Linie
        float bucht = Rausch(x * .085f + 3, z * .085f), grob = Rausch(x * .33f + 7, z * .33f), fein = Rausch(x * 1.05f, z * 1.05f + 3);
        float rand = 1 - Weich(1.6f, 3.4f + 1.4f * wurf, m + (bucht - .5f) * 3.2f + (grob - .5f) * 2.2f + (fein - .5f) * 1.3f);
        float flecken = Weich(.58f, .74f, .55f * fein + .45f * grob + .22f * wurf) * (1 - Weich(3, 7 + 2 * wurf, m)) * .85f;
        // Einzelne Reifenspuren neben der Bahn: Wer rausfährt, fährt ein Stück daneben weiter und kommt wieder herein
        float s = n * Strecke.DS, seite = quer < 0 ? 40 : 0, weg = 2.2f + 4.6f * (Rausch(s * .022f, seite + 5) - .15f), da = Weich(.46f, .60f, Rausch(s * .016f, seite + 17)) * (.55f + .45f * fein), ab = Mathf.Abs(m - weg);
        float spur = da * Mathf.Max(1 - Weich(.15f, .60f, ab), .75f * (1 - Weich(.15f, .55f, Mathf.Abs(ab - 1.15f))));
        // Bis das Netz der Bahn ganz abgetaucht ist, liegt daneben dieselbe Erde: Sonst zeichnet sich seine Kante als Zacken gegen Gras oder Fels ab.
        // Danach läuft sie auf 0,5 bis 1 m aus, wo genau, entscheiden Halme und Krümel der beiden Bilder
        float netz = Bodenkachel.SAUM + Bodenkachel.FRANSEN * .6f, saum = 1 - Weich(netz, netz + (.55f + .7f * grob) / enge, echt + (fein - .5f) * .6f / enge);
        return Mathf.Max(Mathf.Max(rand, saum), Mathf.Max(flecken, spur * .8f));
    }
    /// Franst den Übergang zwischen Erde und Wiese aus, 0…1: Zungen und einzelne Büschel und Krümel statt einer weichen Linie. Volle Erde und volle Wiese bleiben, wie sie sind
    public static float Fransen(float erde, float x, float z)
    {
        float mitte = 4 * erde * (1 - erde); if (mitte <= .01f) return erde;
        return Mathf.Clamp01(erde + mitte * (1.1f * (Rausch(x * 1.9f + 5, z * 1.9f + 13) - .5f) + .8f * (Rausch(x * .7f + 21, z * .7f) - .5f)));
    }
    /// Harter, heller Boden zwischen der losen Erde, 0…1: große trockene Platten (15 bis 25 m), Rinnen vom Regen den Hang hinunter und Reifenspuren in weiten Bögen
    public static float Muster(Strecke T, float x, float z, int zelle, float fein)
    {
        float frei = Weich(2.4f, 5.5f, T.lat[zelle] - T.W); // an der Bahn schließt die lose Erde des Netzes an
        if (frei <= 0) return 0;
        int F = T.feld, i = Mathf.Clamp(zelle % F, 2, F - 3), j = Mathf.Clamp(zelle / F, 2, F - 3);
        float grob = Rausch(x * .14f + 60, z * .14f), platte = Weich(.45f, .60f, .62f * Rausch(x * .05f + 11, z * .05f + 4) + .26f * grob + .12f * fein);
        float gx = (T.H[j, i + 2] - T.H[j, i - 2]) / (4 * Strecke.RASTER), gz = (T.H[j + 2, i] - T.H[j - 2, i]) / (4 * Strecke.RASTER), steil = Mathf.Sqrt(gx * gx + gz * gz), rinne = 0;
        if (steil > .08f)
        {
            // Rauschen den Hang entlang gemittelt: quer dazu bleibt es schmal, längs wird es zu Streifen
            gx /= steil; gz /= steil; float v = 0;
            for (int k = -4; k <= 4; k++) v += Rausch((x + gx * k * 1.1f) * .85f + 31, (z + gz * k * 1.1f) * .85f);
            rinne = Weich(.10f, .30f, steil) * Weich(.50f, .60f, v / 9 + (fein - .5f) * .06f);
        }
        float hart = Mathf.Max(.80f * platte * (1 - .6f * Weich(.10f, .30f, steil)), .85f * rinne);
        for (int k = 0; k < 2; k++)
        {
            float n = Linie(x, z, k), dx = Linie(x + .5f, z, k) - n, dz = Linie(x, z + .5f, k) - n, ab = Mathf.Abs(n - .5f) * .5f / Mathf.Max(.004f, Mathf.Sqrt(dx * dx + dz * dz));
            hart = Mathf.Max(hart, (1 - Weich(.25f, .75f, ab)) * Weich(.30f, .50f, Rausch(x * .04f + 90 * k, z * .04f + 17)));
        }
        return frei * hart;
    }
    static float Linie(float x, float z, int k) => Rausch(x * .045f + 40 + 70 * k, z * .045f + 23);

    static float Rausch(float x, float z) => Bewuchs.Rausch(x, z, 1);
    static float Weich(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
}
