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
    /// Grasnarbe auf den Flanken der Sprünge und Dämme im Park, 0…1: Inseln in der Erde ab dort, wo das Netz der Bahn aufhört. Eine nackte, überall gleiche Flanke wirkte im Schatten wie ein schwarzes Loch
    public static float Narbe(Strecke T, float x, float z, int zelle, float fein)
    {
        float frei = Weich(2.3f, 3.6f, T.lat[zelle] - T.W); var m = Parkkern.MULDE; if (frei <= 0 || (x - m.x) * (x - m.x) + (z - m.z) * (z - m.z) < (m.r + 3) * (m.r + 3)) return 0; // die Wände der Steinbruch-Mulde fährt man, dort bleibt Erde
        float gx = T.Sicht(x + 1, z) - T.Sicht(x - 1, z), gz = T.Sicht(x, z + 1) - T.Sicht(x, z - 1), hang = Mathf.Sqrt(gx * gx + gz * gz) / 2; // ebene Plätze bleiben Erde
        return .8f * frei * Weich(.16f, .34f, hang) * Weich(.50f, .64f, .50f * Rausch(x * .21f + 15, z * .21f + 88) + .32f * Rausch(x * .62f, z * .62f + 19) + .18f * fein);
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
    // ---------- Offener Boden der Grube und Waldboden ----------
    /// Dunkle Stellen unter Kronen, 0…1, auf einem Raster von b × b Punkten ab (x0, z0) mit m Metern Weite. Kommt aus den gepflanzten Bäumen selbst.
    /// zug = Richtung des Schattens (0 im Gelände, dort wirft Unity ihn)
    public static float[] Kronen(Bewuchs plan, float x0, float z0, float m, int b, Vector2 zug = default)
    {
        var o = new float[b * b];
        foreach (var p in plan.alle)
        {
            if (p.art is not (Art.Fichte or Art.Busch) || p.groesse < .3f) continue;
            float r = Mathf.Clamp((p.art == Art.Busch ? 1.5f : 3.4f) * p.groesse, 1, 5.5f), stark = p.art == Art.Busch ? .6f : .85f;
            for (int k = 0; k < (zug.x == 0 && zug.y == 0 ? 1 : 3); k++)
            {
                float px = p.x + zug.x * k * r, pz = p.z + zug.y * k * r, R = r * (1 - .18f * k), s = stark * (1 - .22f * k);
                int i0 = Mathf.Max(0, Mathf.FloorToInt((px - R - x0) / m)), i1 = Mathf.Min(b - 1, Mathf.CeilToInt((px + R - x0) / m)), j0 = Mathf.Max(0, Mathf.FloorToInt((pz - R - z0) / m)), j1 = Mathf.Min(b - 1, Mathf.CeilToInt((pz + R - z0) / m));
                for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
                {
                    float x = x0 + (i + .5f) * m, z = z0 + (j + .5f) * m, d = Mathf.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz)) / R + .5f * (Rausch(x * .6f, z * .6f) - .5f);
                    float a = s * (1 - Weich(.25f, 1, d)); ref float q = ref o[j * b + i]; q = 1 - (1 - q) * (1 - a);
                }
            }
        }
        return o;
    }
    /// Was unter Bäumen auf dem Boden liegt: gruen = Inseln aus Moos und Farn, streu = helle, lose Nadelstreu in den Lücken. Unter dichten Kronen wächst wenig
    public static (float gruen, float streu) Waldfleck(float x, float z, float krone, float fein)
    {
        float a = .50f * Rausch(x * .055f + 7, z * .055f + 31) + .34f * Rausch(x * .16f + 3, z * .16f) + .16f * fein, b = .55f * Rausch(x * .075f + 51, z * .075f + 9) + .29f * Rausch(x * .27f, z * .27f + 77) + .16f * fein;
        float gruen = Weich(.47f, .60f, a - .10f * krone); return (gruen, Weich(.50f, .64f, b - .16f * krone) * (1 - gruen));
    }
    /// Wie zertreten der Boden ist, 0…1: Fahrerlager und Startplatz, dazu ein Streifen neben der Bahn. Der Rand ist ausgefranst
    public static float Tritt(Strecke T, Bewuchs plan, float x, float z, int zelle, float grob)
    {
        float m = T.lat[zelle] - T.W, o = 0; for (int k = 0; k < 4; k++) if (plan.Betreten(x + (k % 2 * 2 - 1) * (3 + 9 * grob), z + (k / 2 * 2 - 1) * (3 + 9 * grob))) o += .25f;
        return Mathf.Max(o, .75f * (1 - Weich(4, 16, m + 9 * (grob - .5f))));
    }
    /// Anteile der vier Lagen neben der Bahn, zusammen 1. zweiter = Nadeln, Moos oder Schutt, platt = trockenes, platt gefahrenes Gras (nur Heide), tritt = hier laufen und stehen Leute (nur Waldkessel)
    public static Vector4 Offen(Strecke T, float x, float z, int zelle, float zweiter, float platt, float krone, float tritt, float fein)
    {
        if (T.vorlage.kern is Grubenkern g) return Grube(T, g, x, z, zelle, krone, fein);
        var (gruen, streu) = Waldfleck(x, z, krone, fein);
        if (T.vorlage.kern is Waldkern)
        {
            // Auf sonnigen, offenen Flächen lag allein das Bild der Rinde: gleichmäßiger Kies, der sich alle 3 m wiederholt. Jetzt höchstens halb so viel, dazwischen wolkig zertretene Erde,
            // Moos- und Grasreste und Reifenspuren. Jede Lage hat eine andere Kachelgröße, deshalb findet das Auge keine Wiederholung mehr
            float licht = 1 - krone, wolke = .46f * Rausch(x * .043f + 83, z * .043f + 5) + .34f * Rausch(x * .19f + 13, z * .19f + 61) + .20f * fein, halme = Weich(.55f, .70f, .5f * Rausch(x * .37f + 29, z * .37f) + .3f * fein + .2f * Rausch(x * .06f, z * .06f + 47));
            float moos = Mathf.Clamp01(Mathf.Max(zweiter * (1 - .5f * krone) * (1 - .45f * tritt), Mathf.Max(.78f * gruen * (1 - .5f * tritt), .60f * halme * licht)));
            float erde = Mathf.Max(.40f * streu, Weich(.36f, .62f, wolke + .16f * tritt) * (.34f + .34f * tritt) * (.45f + .55f * licht)), nass = .55f * Reifen(x, z, fein) * licht * (.35f + .65f * tritt);
            erde = Mathf.Min(erde + .18f * licht, 1 - nass); return new((1 - moos) * (1 - erde - nass), (1 - moos) * erde, (1 - moos) * nass, moos);
        }
        float wald = zweiter, lose = .50f * streu * wald, nadel = wald * (1 - .78f * gruen) - lose, rest = 1 - nadel - lose;
        platt = Mathf.Max(0, platt - wald); float ab = platt * rest; // das platte Gras behält seinen hellen Ton: Nadeln und etwas Staub
        return new(rest - ab, lose + .34f * ab, 0, nadel + .66f * ab);
    }
    /// Roter Grubenboden Ton in Ton: feuchter, dunkler Lehm in den Mulden, heller, getrockneter auf Kuppen und Kanten, dazwischen wolkige Übergänge.
    /// Schutt liegt am Wandfuß, an Steilhängen und als Kiesfeld mit weitem, lockerem Rand; darüber Rinnen und alte Fahrspuren
    static Vector4 Grube(Strecke T, Grubenkern g, float x, float z, int zelle, float krone, float fein)
    {
        float h = T.Sicht(x, z), nah = 0, weit = 0;
        for (int k = 0; k < 8; k++) { float c = RING[k * 2], s = RING[k * 2 + 1]; nah += T.Sicht(x + 4 * c, z + 4 * s); weit += T.Sicht(x + 12 * c, z + 12 * s); }
        float lage = (h - nah / 8) * 1.5f + (h - weit / 8) * .75f; // Meter über der Umgebung: Kuppe positiv, Mulde negativ
        float gross = Rausch(x * .024f + 9, z * .024f + 3), mittel = Rausch(x * .085f + 40, z * .085f), wolke = .5f * gross + .34f * mittel + .16f * fein;
        float feucht = Weich(.05f, .75f, -lage + 2.0f * (.46f - wolke)), trocken = Weich(-.15f, 1.05f, lage + 2.4f * (wolke - .50f)) * (1 - feucht);
        float hang = Mathf.Max(Mathf.Abs(T.Sicht(x + 1, z) - T.Sicht(x - 1, z)), Mathf.Abs(T.Sicht(x, z + 1) - T.Sicht(x, z - 1))) / 2, fuss = Mathf.Clamp01(1 - Mathf.Abs(g.HinterFuss(x, z) + 3) / 7);
        float korn = fein - .5f, stein = Mathf.Clamp01(Mathf.Max(fuss * 1.3f, (hang - .5f) * 2.5f) + korn * .9f), feld = .44f * Weich(-.55f, 1.15f, g.Abraum(x, z) + .9f * (mittel - .5f) + korn * .5f);
        float schutt = Mathf.Max(stein, feld * (1 - .7f * feucht)), bruch = Weich(.08f, .30f, hang) * (1 - fuss);
        // Abbruchkanten der Stufen liegen im Gegenlicht im eigenen Schatten: Dort ist die Erde frisch gebrochen, krümelig und trocken, sonst liest man sie als dunklen Fleck
        schutt = Mathf.Max(schutt, bruch * (.22f + .60f * mittel)); feucht *= 1 - .85f * bruch; trocken = Mathf.Max(trocken, .70f * bruch); float rest = 1 - schutt;
        float spur = Mathf.Max(.36f * Muster(T, x, z, zelle, fein), .58f * Reifen(x, z, fein)) * (1 - .6f * feucht);
        float hell = Mathf.Clamp01(Mathf.Max(.46f * trocken * (.55f + .9f * mittel), spur)), lose = (1 - hell) * Mathf.Clamp01(.13f + .62f * trocken + .6f * (wolke - .5f) - .25f * feucht) * (1 - .6f * krone);
        return new(rest * (1 - hell - lose), rest * lose, rest * hell, schutt);
    }
    static readonly float[] RING = { 1, 0, .707f, .707f, 0, 1, -.707f, .707f, -1, 0, -.707f, -.707f, 0, -1, .707f, -.707f };
    /// Alte Spuren von Ladern quer über den offenen Boden: zwei Rillen in 2 m Abstand, sie setzen immer wieder aus
    static float Reifen(float x, float z, float fein)
    {
        float o = 0; for (int k = 0; k < 3; k++)
        {
            float N(float a, float b) => Bewuchs.Rausch(a * .0135f + 90 * k, b * .0135f + 17, 71); float n = N(x, z), dx = N(x + 1, z) - n, dz = N(x, z + 1) - n, ab = Mathf.Abs(n - .5f) / Mathf.Max(.0035f, Mathf.Sqrt(dx * dx + dz * dz));
            o = Mathf.Max(o, (1 - Weich(.22f, .72f, Mathf.Abs(ab - 1.05f))) * Weich(.36f, .56f, Rausch(x * .035f + 60 * k, z * .035f + 29)) * (.6f + .6f * fein));
        }
        return Mathf.Clamp01(o);
    }
    static float Linie(float x, float z, int k) => Rausch(x * .045f + 40 + 70 * k, z * .045f + 23);

    static float Rausch(float x, float z) => Bewuchs.Rausch(x, z, 1);
    static float Weich(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
}
