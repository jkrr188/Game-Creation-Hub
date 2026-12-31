using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

/// Hügelland zwischen dem Gelände der Strecke und den Bergen (bis 1,8 km): Felder, Wiesen, Hecken, Wege und Waldstücke mit echten Baumspitzen.
/// Ein Netz im 20-m-Gitter (dieselben Höhen wie Bewuchs.RandEcke), darauf ein großes Farbbild (0,9 m je Bildpunkt) und die Körnung vom Gelände der Strecke.
/// Am Rand beginnt es genau mit der Farbe des Geländes, deshalb sieht man keinen Übergang. Die Rechnung läuft ohne Unity-Objekte.
public static class MotocrossLand
{
    // ---------- Zahlen zum Nachstellen ----------
    /// Nach Änderungen an der Farbe erhöhen, sonst bleibt das alte Bild liegen
    const int STAND = 15;
    public const int BILD = 4096;
    /// Kantenlänge des Farbbilds in Metern
    public const float WEIT = 3720;
    /// Ab hier (Meter vom Rand des Geländes) stehen die Bäume dieser Datei, davor die von Natur.cs. Flache Bilder echter Bäume bis KARTEN, danach einfache Kegel
    const float AB = 235, KARTEN = 760, ENDE = 1790;
    /// Abstand der Bäume im Wald in Metern (Karten, Kegel): größer = weniger Dreiecke
    const float DICHT_KARTEN = 9.5f, DICHT_KEGEL = 14.5f;
    class Art3
    {
        public float felder, wald, hecke, weg;  // Anteil Äcker und Wiesen, Waldmenge, Hecken an Feldgrenzen, Wege
        public float laub;                      // Anteil Laubbäume an Rändern und Hecken
        public bool steppe;
        public Vector3 wiese, trocken, korn, acker, saat, pfad, boden, nadel, blatt;
        public Vector3 streu, moos;             // Waldboden zwischen den nahen Bäumen (bis AB): Nadelstreu, Inseln aus Moos und Farn. In der Steppe trockenes Gras
    }
    static readonly Art3 HEIDE = new()
    {
        felder = .75f, wald = .47f, hecke = .45f, weg = .6f, laub = .14f,
        wiese = new(.115f, .150f, .042f), trocken = new(.205f, .185f, .080f), korn = new(.340f, .260f, .110f), acker = new(.120f, .080f, .052f), saat = new(.070f, .115f, .032f),
        pfad = new(.300f, .240f, .170f), boden = new(.030f, .032f, .016f), nadel = new(.034f, .054f, .020f), blatt = new(.050f, .072f, .020f), streu = new(.098f, .076f, .036f), moos = new(.080f, .100f, .030f),
    };
    static readonly Art3 PARK = new()
    {
        felder = .55f, wald = .52f, hecke = .3f, weg = .55f, laub = .10f,
        wiese = new(.092f, .150f, .036f), trocken = new(.150f, .175f, .060f), korn = new(.190f, .200f, .075f), acker = new(.115f, .140f, .045f), saat = new(.075f, .135f, .030f),
        pfad = new(.300f, .260f, .205f), boden = new(.026f, .034f, .016f), nadel = new(.030f, .054f, .020f), blatt = new(.046f, .074f, .019f), streu = new(.080f, .066f, .034f), moos = new(.062f, .090f, .026f),
    };
    static readonly Art3 GRUBE = new()
    {
        felder = 0, wald = 0, hecke = 0, weg = .5f, laub = .7f, steppe = true,
        wiese = new(.240f, .102f, .050f), trocken = new(.280f, .136f, .069f), korn = new(.330f, .190f, .100f), acker = new(.250f, .105f, .055f), saat = new(.200f, .115f, .055f),
        pfad = new(.400f, .230f, .140f), boden = new(.160f, .080f, .042f), nadel = new(.060f, .070f, .030f), blatt = new(.085f, .090f, .040f), streu = new(.215f, .128f, .060f), moos = new(.140f, .104f, .044f),
    };
    static readonly Art3 WALD = new()
    {
        felder = 0, wald = 1.2f, hecke = 0, weg = 0, laub = .05f,
        wiese = new(.060f, .080f, .030f), trocken = new(.075f, .080f, .036f), korn = new(.075f, .080f, .036f), acker = new(.060f, .060f, .030f), saat = new(.050f, .070f, .025f),
        pfad = new(.10f, .08f, .06f), boden = new(.026f, .030f, .016f), nadel = new(.026f, .042f, .020f), blatt = new(.045f, .070f, .022f), streu = new(.062f, .042f, .024f), moos = new(.050f, .068f, .018f),
    };
    static Art3 S => Strecken.Aktiv switch { "grube" => GRUBE, "freeride" => PARK, "wald" => WALD, _ => HEIDE };

    static float Weich(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
    static Vector3 Misch(Vector3 a, Vector3 b, float t) { t = Mathf.Clamp01(t); return a * (1 - t) + b * t; }

    // ---------- Form ----------
    /// Meter außerhalb des quadratischen Geländes
    static float Weg(Strecke T, float x, float z) { float h = T.weit / 2; return Mathf.Max(Mathf.Abs(x - T.x0 - h), Mathf.Abs(z - T.z0 - h)) - h; }
    /// Boden ohne Berge an jeder Stelle, auf den Gitterpunkten gleich Bewuchs.RandEcke. Geht bis unter die Berge weiter
    public static float Grund(Strecke T, float x, float z)
    {
        float r = Mathf.Max(0, Weg(T, x, z)), k = Mathf.Clamp01(r / 1500);
        return T.Sicht(Mathf.Clamp(x, T.x0 + 1, T.x0 + T.weit - 1), Mathf.Clamp(z, T.z0 + 1, T.z0 + T.weit - 1)) - .6f + Mathf.Min(r, 1545) * .05f
            + Bewuchs.Rausch(x * .004f + 5, z * .004f) * 150 * k + Bewuchs.Rausch(x * .009f, z * .009f + 7) * 14 * Mathf.Clamp01(r / 200);
    }
    static float Hoehe(Strecke T, float x, float z) => Grund(T, x, z) + MotocrossFerne.Hoehe(x - T.x0 - T.weit / 2, z - T.z0 - T.weit / 2);

    // ---------- Aufteilung ----------
    struct Stelle { public float wald, rand, feldrand, weg, dreh; public int feld; public bool hecke; public float u; }
    /// Was an dieser Stelle liegt. Fluren (rund 400 m) mit eigener Richtung, darin Streifen; an den Grenzen Wege und Hecken
    static Stelle Lies(Strecke T, Bewuchs plan, float x, float z)
    {
        var s = S; float r = Weg(T, x, z); var o = new Stelle { weg = 99, feldrand = 99 };
        const float F = 410; float vx = x + 60 * (Bewuchs.Rausch(x * .006f, z * .006f, 301) - .5f), vz = z + 60 * (Bewuchs.Rausch(x * .006f, z * .006f, 302) - .5f), fx = vx / F, fz = vz / F; int i0 = Mathf.FloorToInt(fx), j0 = Mathf.FloorToInt(fz), id = 0; float d1 = 9, d2 = 9, mx = 0, mz = 0;
        for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++)
        {
            float px = i0 + a + .15f + .7f * Bewuchs.Zahl(i0 + a, j0 + b, 303), pz = j0 + b + .15f + .7f * Bewuchs.Zahl(i0 + a, j0 + b, 304), d = Mathf.Sqrt((fx - px) * (fx - px) + (fz - pz) * (fz - pz));
            if (d < d1) { d2 = d1; d1 = d; id = (i0 + a) * 7919 + (j0 + b) * 104729; mx = px * F; mz = pz * F; } else if (d < d2) d2 = d;
        }
        o.weg = Bewuchs.Zahl(id, 1, 305) < s.weg ? (d2 - d1) * F / 2 : 99;
        o.dreh = Bewuchs.Zahl(id, 2, 306) * Mathf.PI; float c = Mathf.Cos(o.dreh), n = Mathf.Sin(o.dreh), u = (vx - mx) * c + (vz - mz) * n, v = (vz - mz) * c - (vx - mx) * n;
        float breit = 46 + 70 * Bewuchs.Zahl(id, 3, 307), lang = 150 + 160 * Bewuchs.Zahl(id, 4, 308); int su = Mathf.FloorToInt(u / breit); float vv = v + lang * Bewuchs.Zahl(id, su, 309); int sv = Mathf.FloorToInt(vv / lang);
        o.feld = id * 31 + su * 1013 + sv * 7; o.u = u; float ru = u - su * breit, rv = vv - sv * lang; bool quer = Mathf.Min(ru, breit - ru) < Mathf.Min(rv, lang - rv);
        o.feldrand = Mathf.Min(Mathf.Min(ru, breit - ru), Mathf.Min(rv, lang - rv)); int kante = quer ? su + (ru > breit / 2 ? 1 : 0) : 500 + sv + (rv > lang / 2 ? 1 : 0); o.hecke = Bewuchs.Zahl(id, kante, 310) < s.hecke;
        // Wald: große Flächen, die sich an Feldgrenzen halten, dazu ausgefranste Ränder
        float mu = (su + .5f) * breit, mv = (sv + .5f) * lang - lang * Bewuchs.Zahl(id, su, 309), cx = mx + mu * c - mv * n, cz = mz + mu * n + mv * c;
        float gross(float a, float b) => Bewuchs.Rausch(a * .0021f + 3, b * .0021f, 320) * .65f + Bewuchs.Rausch(a * .0062f, b * .0062f + 5, 321) * .35f;
        float hang = Weich(500, 1700, r) * .10f, w = Mathf.Lerp(gross(x, z), gross(cx, cz), .55f) + hang + .05f * (Bewuchs.Rausch(x * .05f, z * .05f, 322) - .5f), grenze = 1.02f - s.wald; float fern = s.steppe ? 0 : Weich(grenze - .012f, grenze + .012f, w);
        float nah = r < 420 ? plan == null ? fern : plan.Wald(x, z) : 0; o.wald = Mathf.Lerp(nah, fern, Weich(230, 400, r));
        if (o.weg < 5) o.wald = 0; return o;
    }
    static float Neigung(Strecke T, float x, float z) { const float D = 12; float a = Grund(T, x + D, z) - Grund(T, x - D, z), b = Grund(T, x, z + D) - Grund(T, x, z - D); return Mathf.Sqrt(a * a + b * b) / (2 * D); }
    /// Farbe des Bodens (linear). krone = Schatten unter den gepflanzten Bäumen 0…1. saum = Farbe, die das Gelände der Strecke an seinem nächsten Rand hat; sonne = Richtung zur Sonne für den Schatten der Waldränder
    static Vector3 Farbe(Strecke T, Bewuchs plan, float x, float z, Vector3 saum, Vector3 sonne, float krone)
    {
        var s = S; var o = Lies(T, plan, x, z); float r = Weg(T, x, z), nah = T.id == "wald" ? 95 : AB, q = Bewuchs.Zahl(o.feld, 7, 330), art = Bewuchs.Zahl(o.feld, 8, 331), gross = Bewuchs.Rausch(x * .012f, z * .012f, 332), mittel = Bewuchs.Rausch(x * .06f, z * .06f, 333), fein = Bewuchs.Rausch(x * .31f, z * .31f, 334);
        var c = Misch(s.wiese, s.trocken, Weich(.45f, .75f, gross * .7f + mittel * .3f)) * (.86f + .28f * q);
        if (q < s.felder)
        {
            var feld = art < .50f ? s.wiese * (.85f + .5f * art) : art < .68f ? s.trocken : art < .80f ? s.korn : art < .88f ? s.acker : s.saat;
            float zeile = .5f + .5f * Mathf.Sin(o.u * 6.2832f / (art < .5f ? 9 : art < .8f ? 6 : 3)); feld = feld * (.93f + .14f * zeile) * (.90f + .20f * mittel); c = Misch(c, feld, .88f);
        }
        if (s.steppe)
        {   // Rinnsale, blanke Stellen und dunkle Büsche
            float bett = Mathf.Abs(Bewuchs.Rausch(x * .0065f, z * .0065f, 340) - .5f); c = Misch(c, s.pfad, Weich(.022f, .004f, bett) * .7f); c = Misch(c, s.acker, Weich(.62f, .78f, mittel) * .8f);
            // Aus der Ferne: große Flecken aus rotem Lehm, hellem Sand und Gestrüpp, die Hänge heben sich von den Mulden ab. Ohne sie stand hier ein einziger beiger Ton
            float weit = Bewuchs.Rausch(x * .0034f + 9, z * .0034f, 341) * .7f + mittel * .3f, busch = Weich(.46f, .60f, Bewuchs.Rausch(x * .0052f, z * .0052f + 4, 342) * .75f + fein * .25f), hang = Weich(.06f, .26f, Neigung(T, x, z)) * Weich(60, 200, r);
            c = Misch(c, new(.235f, .078f, .036f), Weich(.47f, .60f, weit) * .9f); c = Misch(c, new(.400f, .245f, .145f), Weich(.45f, .33f, weit) * .7f); c = Misch(c, new(.215f, .070f, .034f), hang * .8f * (.5f + mittel)); c = Misch(c, s.nadel * 1.15f, busch * Weich(.42f, .62f, fein * .6f + mittel * .4f) * .9f * (1 - .6f * hang));
            // Trockenes Gras in Inseln, dazwischen dunkle, feine Rinnen den Hang hinunter: sonst stehen die Bäume auf glattem Sand
            float insel = Weich(.44f, .62f, .55f * mittel + .45f * gross), ader = Mathf.Abs(Bewuchs.Rausch(x * .021f + 3, z * .021f, 341) - .5f); c = Misch(c, Misch(s.streu, s.moos, fein * 1.3f - .25f), insel * Weich(.30f, .62f, fein + .25f * insel) * .5f); c = Misch(c, s.acker * .72f, Weich(.030f, .008f, ader) * (.35f + .5f * mittel));
            c = Misch(c, s.nadel, Weich(.70f, .80f, fein * .75f + gross * .28f) * .85f);
        }
        c = c * (.84f + .32f * fein);
        if (o.feldrand < 3 && q < s.felder) c = Misch(c, o.hecke ? s.blatt * .7f : s.trocken * .9f, Weich(3, 1.2f, o.feldrand));
        if (o.weg < 7) { float spur = Mathf.Abs(o.weg - .9f); c = Misch(c, s.pfad * (.85f + .3f * fein), Weich(2.6f, 1.5f, o.weg) * (spur < .35f ? 1 : .75f)); }
        var unten = s.boden * (.8f + .5f * fein); // weit draußen sieht man nur Wipfel, der Boden dazwischen ist dunkel
        if (!s.steppe && r < nah) { var (gruen, streu) = Erdbild.Waldfleck(x, z, krone, fein); unten = Misch(Misch(s.streu * (.72f + .45f * fein + .45f * streu), s.moos * (.75f + .5f * fein), gruen), unten, Weich(nah * .45f, nah, r)); }
        c = Misch(c, unten, o.wald * .94f);
        // Schatten der Waldränder: weiter weg wirft Unity keine mehr
        if (!s.steppe && o.wald < .9f && r > 60) { float dunkel = 0, l = Mathf.Sqrt(sonne.x * sonne.x + sonne.z * sonne.z), weit = Mathf.Min(48, 16 * l / Mathf.Max(.1f, sonne.y)); for (int k = 1; k <= 3; k++) { if (dunkel > .85f) break; dunkel = Mathf.Max(dunkel, Lies(T, plan, x + sonne.x / l * weit * k / 3, z + sonne.z / l * weit * k / 3).wald * (1.1f - .2f * k)); } c = c * (1 - .62f * dunkel * (1 - o.wald) * Weich(60, 200, r)); }
        float bx = x - T.x0 - T.weit / 2, bz = z - T.z0 - T.weit / 2, berg = MotocrossFerne.Hoehe(bx, bz);
        if (berg > 1) c = Misch(c, MotocrossFerne.Farbe(bx, bz, 0, 0, out _, out _), Weich(6, 40, berg));
        // Im Wald und in der Steppe läuft die Farbe des Geländes nur kurz weiter, sonst bleibt ein glatter, einfarbiger Streifen stehen
        return Misch(saum * (.80f + .40f * fein), c, Weich(4, s.steppe ? 75 : 130 - 85 * o.wald, r + 50 * (mittel - .5f))) * (1 - .45f * krone * (1 - Weich(nah * .6f, nah, r))); // dahinter stehen die fernen Bäume mit ihrem dunklen Boden
    }
    /// Farbe vom Rand des Geländes, die nach außen immer weiter verläuft. Nur die nächste Stelle zu nehmen zog jeden Fleck am Rand als Streifen in die Länge
    static Vector3 Auslauf(Func<float, float, Vector3> saum, float x, float z, float r)
    {
        if (r < 2 || r > 190) return saum(x, z); var c = Vector3.zero; for (int k = -3; k <= 3; k++) { float o = r * .45f * (k + Bewuchs.Rausch(x * .09f + k * 7, z * .09f, 342) - .5f); c += saum(x + o, z + o); } return c * (1 / 7f);
    }
    public static Color32[] Bild(Strecke T, Bewuchs plan, Func<float, float, Vector3> saum, Vector3 sonne, int B = BILD)
    {
        var o = new Color32[B * B]; float x0 = T.x0 + T.weit / 2 - WEIT / 2, z0 = T.z0 + T.weit / 2 - WEIT / 2, m = WEIT / B; float flach = Mathf.Sqrt(sonne.x * sonne.x + sonne.z * sonne.z) + .001f; var kronen = Erdbild.Kronen(plan, x0, z0, m, B, new Vector2(-sonne.x / flach, -sonne.z / flach));
        Parallel.For(0, B, j => { for (int i = 0; i < B; i++)
        {
            float x = x0 + (i + .5f) * m, z = z0 + (j + .5f) * m, dx = x - x0 - WEIT / 2, dz = z - z0 - WEIT / 2; if (Weg(T, x, z) < -60 || dx * dx + dz * dz > 1900 * 1900) { o[j * B + i] = new Color32(90, 90, 60, 255); continue; }
            var c = Farbe(T, plan, x, z, Auslauf(saum, x, z, Weg(T, x, z)), sonne, kronen[j * B + i]); byte P(float v) => (byte)Mathf.Clamp(255 * Mathf.Pow(Mathf.Clamp01(v), 1 / 2.2f) + .5f, 0, 255); o[j * B + i] = new Color32(P(c.x), P(c.y), P(c.z), 255);
        } }); return o;
    }

    // ---------- Netz ----------
    public static (Vector3[] v, Vector2[] u, int[] t) Boden(Strecke T, Bewuchs plan)
    {
        const int n = Bewuchs.RAND; const float g = Bewuchs.RASTER; var v = new Vector3[n * n]; var u = new Vector2[n * n]; var t = new List<int>(); float halb = T.weit / 2, cx = T.x0 + halb, cz = T.z0 + halb;
        Parallel.For(0, n, j => { for (int i = 0; i < n; i++)
        {
            float dx = (i - n / 2) * g, dz = (j - n / 2) * g, r = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) - halb, x = cx + dx, z = cz + dz; // im Wald hebt sich der Boden bis unter die Kronen: Man sieht nur Wipfel, nie Löcher
            float wald = r < AB + 60 ? 0 : Lies(T, plan, x, z).wald * Weich(AB + 60, AB + 200, r) * 9; v[j * n + i] = new(x, Bewuchs.RandEcke(T, i, j) + MotocrossFerne.Hoehe(dx, dz) + wald, z); u[j * n + i] = new(dx / WEIT + .5f, dz / WEIT + .5f);
        } });
        for (int j = 0; j < n - 1; j++) for (int i = 0; i < n - 1; i++)
        {
            int a = j * n + i; float mx = (i + .5f - n / 2) * g, mz = (j + .5f - n / 2) * g; if (Mathf.Max(Mathf.Abs(mx), Mathf.Abs(mz)) < halb - 31 || mx * mx + mz * mz > 1840 * 1840) continue; t.AddRange(new[] { a, a + n, a + 1, a + 1, a + n, a + n + 1 });
        }
        return (v, u, t.ToArray());
    }
    public struct Baum { public Vector3 ort; public float hoch, breit, dreh, ton; public bool laub, karte; }
    /// Bäume im Wald, an Hecken und einzeln auf den Feldern
    public static List<Baum> Baeume(Strecke T, Bewuchs plan, bool karten)
    {
        var s = S; float cx = T.x0 + T.weit / 2, cz = T.z0 + T.weit / 2; var alle = new List<Baum>();
        void Streue(float g, float von, float bis, bool karte)
        {
            int n = Mathf.CeilToInt(ENDE / g); var reihe = new List<Baum>[2 * n + 1]; Parallel.For(-n, n + 1, j =>
            {
                var l = reihe[j + n] = new List<Baum>(); for (int i = -n; i <= n; i++)
                {
                    float dx = (i + Bewuchs.Zahl(i, j, 351)) * g, dz = (j + Bewuchs.Zahl(i, j, 352)) * g, r = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) - T.weit / 2, x = cx + dx, z = cz + dz; if (r < von || r >= bis || dx * dx + dz * dz > ENDE * ENDE) continue;
                    var o = Lies(T, plan, x, z); float q = Bewuchs.Zahl(i, j, 353), k = Bewuchs.Zahl(i, j, 354); bool hecke = o.hecke && o.feldrand < g * .55f && q < s.felder + .1f, solo = q < (s.steppe ? .05f * Weich(.45f, .6f, Bewuchs.Rausch(x * .008f, z * .008f, 355)) : .004f);
                    if (o.weg < 6 || o.wald < .5f && !hecke && !solo || o.wald >= .5f && q > .93f) continue; if (MotocrossFerne.Hoehe(dx, dz) > 90) continue; // höher oben steht der Wald im Bild der Berge
                    // Nur die Büsche der Grube sind Kuppeln: Laubbäume standen als glatte helle Eier im Wald
                    bool wald = o.wald >= .5f, laub = s.steppe && Bewuchs.Zahl(i, j, 356) < s.laub + .4f; float hoch = s.steppe ? 2.5f + 4 * k : wald ? 13 + 10 * k : hecke ? 4 + 6 * k * k : 9 + 9 * k;
                    float boden = Hoehe(T, x, z); l.Add(new Baum { ort = new(x, boden - .5f, z), hoch = hoch, breit = hoch * (laub ? .36f : .20f) * (.85f + .3f * q), dreh = q * 6.28f, ton = Bewuchs.Zahl(i, j, 357), laub = laub, karte = karte && !s.steppe });
                }
            }); foreach (var l in reihe) alle.AddRange(l);
        }
        float bis = Mathf.Min(KARTEN, ENDE - T.weit / 2); if (T.id == "wald") Streue(DICHT_KARTEN, 95, 560, karten); else { Streue(DICHT_KARTEN, AB, bis, karten); Streue(DICHT_KEGEL, bis, ENDE, false); } return alle; // im Waldkessel verschluckt der Dunst alles dahinter
    }
    /// Einfache Bäume als ein Netz: Nadelbäume zwei zackige Kegel, Laubbäume eine Kuppel. u = Farbton, v = Höhe im Baum (unten dunkel)
    public static (List<Vector3> v, List<Vector3> n, List<Vector2> u, List<int> t) Kegel(IEnumerable<Baum> baeume, Vector3 mitte)
    {
        var v = new List<Vector3>(); var nn = new List<Vector3>(); var u = new List<Vector2>(); var t = new List<int>();
        foreach (var b in baeume)
        {
            float dx = b.ort.x - mitte.x, dz = b.ort.z - mitte.z; bool fern = dx * dx + dz * dz > 1150 * 1150; int e = fern ? 5 : 7, a = v.Count; float ton = (b.laub ? .5f : 0) + .03f + .44f * b.ton;
            (float y, float r, float hell)[] ringe = b.laub ? fern ? new[] { (.35f, 1f, .45f), (.80f, .72f, .9f) } : new[] { (.18f, .62f, .2f), (.45f, 1f, .5f), (.80f, .74f, .9f) } : fern ? new[] { (.10f, 1f, .25f) } : new[] { (.08f, 1f, .15f), (.48f, .60f, .6f) };
            for (int k = 0; k < ringe.Length; k++) for (int i = 0; i < e; i++)
            {
                float w = b.dreh + (i + .5f * k) * 6.2832f / e, z = 1 + (b.laub ? .75f : .55f) * (Bewuchs.Zahl(a + i, k, 361) - .5f), r = b.breit * ringe[k].r * z, c = Mathf.Cos(w), s = Mathf.Sin(w); float hoch = b.laub ? (ringe[k].y - .45f) * 1.6f : .35f, m = 1 / Mathf.Sqrt(1 + hoch * hoch);
                v.Add(new(b.ort.x + c * r, b.ort.y + b.hoch * (ringe[k].y + .05f * (Bewuchs.Zahl(a + i, k, 362) - .5f)), b.ort.z + s * r)); nn.Add(new(c * m, hoch * m, s * m)); u.Add(new(ton, ringe[k].hell));
                if (k == 0) continue; int p = a + (k - 1) * e, q = a + k * e, i1 = (i + 1) % e; t.AddRange(new[] { p + i, q + i, p + i1, p + i1, q + i, q + i1 });
            }
            v.Add(new(b.ort.x, b.ort.y + b.hoch, b.ort.z)); nn.Add(new(0, 1, 0)); u.Add(new(ton, .98f)); int o = a + (ringe.Length - 1) * e, spitze = v.Count - 1; for (int i = 0; i < e; i++) t.AddRange(new[] { o + i, spitze, o + (i + 1) % e });
        }
        return (v, nn, u, t);
    }
    /// Farbtafel der Kegel: links Nadel-, rechts Laubbäume, nach oben heller
    public static Color32[] Tafel(int B = 64)
    {
        var s = S; var o = new Color32[B * B]; for (int y = 0; y < B; y++) for (int x = 0; x < B; x++)
        {
            bool laub = x >= B / 2; float t = (x % (B / 2)) / (B / 2f), h = y / (B - 1f); var c = (laub ? Misch(s.blatt, s.trocken, t * t * .35f) : s.nadel) * ((.65f + .75f * t) * (.35f + .95f * h)); if (!laub) c = new(c.x * (1 + .25f * t), c.y, c.z);
            byte P(float v) => (byte)Mathf.Clamp(255 * Mathf.Pow(Mathf.Clamp01(v), 1 / 2.2f) + .5f, 0, 255); o[y * B + x] = new Color32(P(c.x), P(c.y), P(c.z), 255);
        }
        return o;
    }

#if !OHNE_UNITY
    /// Farbe des Geländes an seinem Rand: Mittel jeder Bodenlage mal Ton, gemischt nach der Karte der Lagen
    static Func<float, float, Vector3> Saum(Strecke T, TerrainData d)
    {
        if (!d || d.terrainLayers.Length == 0) return (_, _) => S.wiese;
        var mittel = d.terrainLayers.Select(l =>
        {
            string p = l && l.diffuseTexture ? UnityEditor.AssetDatabase.GetAssetPath(l.diffuseTexture) : ""; if (p == "") return S.wiese; var px = Stoffe.Pixel(p, out _, out _); double r = 0, g = 0, b = 0; int n = 0; for (int i = 0; i < px.Length; i += 97, n++) { r += Mathf.GammaToLinearSpace(px[i].r / 255f); g += Mathf.GammaToLinearSpace(px[i].g / 255f); b += Mathf.GammaToLinearSpace(px[i].b / 255f); }
            var ton = l.diffuseRemapMax; return new Vector3((float)(r / n) * ton.x, (float)(g / n) * ton.y, (float)(b / n) * ton.z);
        }).ToArray();
        int A = d.alphamapResolution, K = Mathf.Min(mittel.Length, d.alphamapLayers); var a = d.GetAlphamaps(0, 0, A, A); float m = A / T.weit;
        return (x, z) =>
        {
            int i = Mathf.Clamp(Mathf.RoundToInt((x - T.x0) * m), 5, A - 6), j = Mathf.Clamp(Mathf.RoundToInt((z - T.z0) * m), 5, A - 6); var c = Vector3.zero; for (int q = -4; q <= 4; q += 4) for (int p = -4; p <= 4; p += 4) for (int k = 0; k < K; k++) c += mittel[k] * (a[j + q, i + p, k] / 9); return c;
        };
    }
    /// Körnung der Wiese für die Nähe (HDRP-Detailbild: R Helligkeit, G Normale y, B Glätte, A Normale x)
    static Texture2D Koernung(string aus, TerrainLayer l)
    {
        string z = aus + "/Texturen/land_korn.png"; if (!System.IO.File.Exists(z))
        {
            string pf = UnityEditor.AssetDatabase.GetAssetPath(l.diffuseTexture), pn = l.normalMapTexture ? UnityEditor.AssetDatabase.GetAssetPath(l.normalMapTexture) : ""; const int G = 1024; var f = Stoffe.Pixel(pf, out int fw, out int fh); int nw = 1, nh = 1; var n = pn == "" ? new[] { new Color32(128, 128, 255, 255) } : Stoffe.Pixel(pn, out nw, out nh); double summe = 0; foreach (var c in f) summe += c.r + c.g + c.b; float mittel = (float)(summe / f.Length);
            var o = new Color32[G * G]; for (int y = 0; y < G; y++) for (int x = 0; x < G; x++) { var c = f[(int)((long)y * fh / G) * fw + (int)((long)x * fw / G)]; var q = n[(int)((long)y * nh / G) * nw + (int)((long)x * nw / G)]; o[y * G + x] = new Color32((byte)Mathf.Clamp(128 + 95 * ((c.r + c.g + c.b) / mittel - 1), 8, 247), q.g, 128, q.r); }
            var t = new Texture2D(G, G, TextureFormat.RGBA32, false, true); t.SetPixels32(o); System.IO.File.WriteAllBytes(z, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t); UnityEditor.AssetDatabase.ImportAsset(z);
        }
        return Stoffe.Tex(z, linear: true);
    }
    static Texture2D Schreibe(string p, int g, Func<Color32[]> machen, bool strom = true) { if (!System.IO.File.Exists(p)) { var t = new Texture2D(g, g, TextureFormat.RGB24, false); t.SetPixels32(machen()); System.IO.File.WriteAllBytes(p, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t); UnityEditor.AssetDatabase.ImportAsset(p); } return Stoffe.Tex(p, klemmen: true, max: g, strom: strom); }

    /// Boden mit Farbbild. Muss nach dem Gelände gebaut werden: Von dort kommt die Farbe am Übergang
    public static void Bauen(Transform welt, Strecke T, Bewuchs plan, string aus, Func<Mesh, Mesh> lege)
    {
        var uhr = System.Diagnostics.Stopwatch.StartNew(); var sonne = MotocrossLicht.Fern().richtung; if (T.id != "wald") MotocrossFerne.Rechne(sonne); else MotocrossFerne.Leer(); var d = Terrain.activeTerrain ? Terrain.activeTerrain.terrainData : UnityEditor.AssetDatabase.LoadAssetAtPath<TerrainData>(aus + "/Gelaende.asset"); var saum = Saum(T, d);
        var probe = saum(T.x0, T.z0); string marke = $"{STAND}_{Mathf.RoundToInt((probe.x + probe.y * 7 + probe.z * 49) * 1000):x}"; var bild = Schreibe($"{aus}/Texturen/land_{marke}.png", BILD, () => Bild(T, plan, saum, sonne)); var lage = d && d.terrainLayers.Length > 0 ? d.terrainLayers[0] : null;
        Stoffe.Lit("land", new Stoffe.Satz { farbe = bild }, 1, Color.white, 0, .22f, 1, x =>
        {
            x.SetFloat("_Metallic", 0); x.SetFloat("_MaterialID", 4); x.SetColor("_SpecularColor", Color.black); // ganz ohne Glanz: Von flach gesehen lag sonst ein milchiger Schleier auf den Hügeln
            if (!lage) return; x.SetTexture("_DetailMap", Koernung(aus, lage)); x.SetTextureScale("_DetailMap", Vector2.one * (WEIT / Mathf.Max(1, lage.tileSize.x))); x.SetFloat("_LinkDetailsWithBase", 0); x.SetFloat("_UVDetail", 0);
            x.SetFloat("_DetailAlbedoScale", 1); x.SetFloat("_DetailNormalScale", 1.1f); x.SetFloat("_DetailSmoothnessScale", 0); x.EnableKeyword("_DETAIL_MAP");
        });
        var (v, u, t) = Boden(T, plan); var m = new Mesh { name = "Hügelland" }; m.SetVertices(v); m.SetUVs(0, u); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds(); m.RecalculateUVDistributionMetrics();
        MotocrossBau.Ding("Hügelland", welt, lege(m), new[] { "land" }).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; Debug.Log($"LAND {T.id}: {t.Length / 3000} Tsd. Dreiecke, {uhr.Elapsed.TotalSeconds:0.0} s");
    }
    /// Ferne Bäume, wenn die Vorlagen der Natur gespeichert sind: vorn deren flache Bilder, hinten Kegel. Je Himmelsrichtung ein Netz
    public static void Wald(Transform welt, Strecke T, Bewuchs plan, Natur natur, string aus, Func<Mesh, Mesh> lege)
    {
        const int SEKTOREN = 12, ECKEN = 60; var e = new GameObject("Ferner Wald").transform; e.SetParent(welt, false); var mitte = new Vector3(T.x0 + T.weit / 2, 0, T.z0 + T.weit / 2);
        // Nur Form und Bild der flachen Bäume, nicht ihr Material: Der Wind der Pflanzen rechnet vom Fuß des einzelnen Baums aus, hier stecken Hunderte in einem Netz
        var karten = new List<(Vector3[] v, Vector2[] u, int[] t, Material stoff, float hoch)>(); var weit = natur && natur.vorlagen != null ? natur.vorlagen.FirstOrDefault(q => q.art == global::Art.Fichte).weit : null;
        foreach (var o in (weit ?? new GameObject[0]).Distinct())
        {
            var f = o ? o.GetComponentInChildren<MeshFilter>(true) : null; if (!f || !f.sharedMesh || f.sharedMesh.vertexCount > ECKEN || !f.sharedMesh.isReadable) continue;
            var q = f.GetComponent<MeshRenderer>().sharedMaterial; var bild = q && q.HasProperty("_BaseColorMap") ? q.GetTexture("_BaseColorMap") as Texture2D : null; if (!bild) continue;
            var l = o.transform.worldToLocalMatrix * f.transform.localToWorldMatrix; var ecken = f.sharedMesh.vertices.Select(p => l.MultiplyPoint3x4(p)).ToArray(); float hoch = ecken.Max(p => p.y); if (hoch < 11) continue;
            karten.Add((ecken, f.sharedMesh.uv, f.sharedMesh.triangles, MotocrossGras.Windig(Stoffe.Blatt("fernkarte_" + karten.Count, new Stoffe.Satz { farbe = bild }, q.GetColor("_BaseColor"), .05f), "MX_WALD"), hoch));
        }
        var alle = Baeume(T, plan, karten.Count > 0); int Sektor(Vector3 p) => Mathf.FloorToInt(Mathf.Repeat(Mathf.Atan2(p.x - mitte.x, p.z - mitte.z) / (2 * Mathf.PI), 1) * SEKTOREN) % SEKTOREN;
        Stoffe.Lit("fernbaum", new Stoffe.Satz { farbe = Schreibe($"{aus}/Texturen/fernbaum_{STAND}.png", 64, () => Tafel(), false) }, 1, Color.white, 0, .08f, 1, x => { x.SetFloat("_Metallic", 0); x.SetFloat("_ReceivesSSR", 0); x.SetFloat("_MaterialID", 4); x.SetColor("_SpecularColor", Color.black); }); // ganz ohne Glanz: Gegen die Sonne standen die Kegel sonst weiß da
        void Stell(Mesh m, Material[] s) { m.RecalculateBounds(); m.RecalculateUVDistributionMetrics(); var o = new GameObject(m.name); o.transform.SetParent(e, false); o.AddComponent<MeshFilter>().sharedMesh = lege(m); var r = o.AddComponent<MeshRenderer>(); r.sharedMaterials = s; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
        int dreiecke = 0; foreach (var g in alle.GroupBy(b => Sektor(b.ort)))
        {
            var (v, n, u, t) = Kegel(g.Where(b => !b.karte), mitte); var m = new Mesh { name = "Kegel " + g.Key, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, u); m.SetTriangles(t, 0); Stell(m, new[] { Stoffe.Hol("fernbaum") }); dreiecke += t.Count / 3;
            foreach (var h in g.Where(b => b.karte).GroupBy(b => (int)(b.ton * .999f * karten.Count)))
            {
                var k = karten[h.Key]; var ev = new List<Vector3>(); var en = new List<Vector3>(); var eu = new List<Vector2>(); var et = new List<int>(); foreach (var b in h)
                {
                    int ab = ev.Count; float m1 = b.hoch * 1.1f / k.hoch, c = Mathf.Cos(b.dreh), d = Mathf.Sin(b.dreh); foreach (var p in k.v)
                    {
                        float x = (p.x * c + p.z * d) * m1, z = (p.z * c - p.x * d) * m1; ev.Add(new(b.ort.x + x, b.ort.y + p.y * m1, b.ort.z + z)); en.Add(new Vector3(x / b.breit, .75f, z / b.breit).normalized); // Licht wie auf einem runden Baum
                    }
                    eu.AddRange(k.u); foreach (int q in k.t) et.Add(ab + q);
                }
                var netz = new Mesh { name = $"Karten {g.Key}.{h.Key}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; netz.SetVertices(ev); netz.SetNormals(en); netz.SetUVs(0, eu); netz.SetTriangles(et, 0); Stell(netz, new[] { k.stoff }); dreiecke += et.Count / 3;
            }
        }
        Debug.Log($"LAND {T.id}: {alle.Count} ferne Bäume, davon {alle.Count(b => b.karte)} als Bild ({karten.Count} Sorten), {dreiecke / 1000} Tsd. Dreiecke");
    }
#endif
}
