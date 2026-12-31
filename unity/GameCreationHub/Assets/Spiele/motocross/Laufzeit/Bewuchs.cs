using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

/// Busch, Kraut (trockenes Gras), Nessel und Ast geben nach wie Farn. Welche Modelle hinter einer Art und form stehen, sagt je Strecke Editor/MotocrossOrt.cs
public enum Art { Fichte, Fels, Farn, Stumpf, Stamm, Busch, Kraut, Felswand, Wurzel, Nessel, Ast }
/// weit = steht so weit draußen, dass immer die einfachste Stufe reicht
public struct Pflanze { public Art art; public int form; public bool weit; public float x, y, z, yaw, groesse; }

/// Wo was wächst: reiner Rechenkern ohne Unity-Objekte, bei gleicher Strecke immer gleich. Natur.cs stellt danach die Modelle auf,
/// Fahrwerk.baeume bekommt daraus die Hindernisse. Neben der Strecke bleibt überall ein freier Streifen.
public class Bewuchs
{
    public const float FREI = 12, FELS_FREI = 11, AUSSEN = 260; // Meter neben der Fahrbahn bzw. um das Gelände herum
    public readonly List<Pflanze> alle = new(); public readonly List<Kulissenplan.Stueck> stuecke; readonly Strecke T; readonly float ax, bx, az, bz; readonly bool trails;

    static uint Misch(int x, int z, int s) { uint h = (uint)x * 374761393u + (uint)z * 668265263u + (uint)s * 2246822519u; h = (h ^ (h >> 13)) * 1274126177u; h = (h ^ (h >> 16)) * 2654435769u; return h ^ (h >> 15); }
    public static float Zahl(int x, int z, int s) => Misch(x, z, s) / 4294967296f;
    static float Weich(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
    /// Weiches Rauschen 0…1 (Verlaufsrauschen, Mittelwert 0,5)
    public static float Rausch(float x, float z, int s = 0)
    {
        int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(z); float a = x - i, b = z - j, u = a * a * a * (a * (a * 6 - 15) + 10), v = b * b * b * (b * (b * 6 - 15) + 10);
        float G(int di, int dj) { float w = Zahl(i + di, j + dj, s) * 6.2831853f; return Mathf.Cos(w) * (a - di) + Mathf.Sin(w) * (b - dj); }
        return Mathf.Clamp01(.5f + .7f * Mathf.Lerp(Mathf.Lerp(G(0, 0), G(1, 0), u), Mathf.Lerp(G(0, 1), G(1, 1), u), v));
    }

    // ---------- Hügelland um das Gelände (20-m-Gitter, siehe MotocrossBau.Rand) ----------
    public const int RAND = 181; public const float RASTER = 20;
    public static float RandEcke(Strecke T, int i, int j)
    {
        float halb = T.weit / 2, cx = T.x0 + halb, cz = T.z0 + halb, x = cx + (i - RAND / 2) * RASTER, z = cz + (j - RAND / 2) * RASTER, r = Mathf.Max(Mathf.Abs(x - cx), Mathf.Abs(z - cz)) - halb, k = Mathf.Clamp01(r / 1500);
        return T.Sicht(Mathf.Clamp(x, T.x0 + 1, T.x0 + T.weit - 1), Mathf.Clamp(z, T.z0 + 1, T.z0 + T.weit - 1)) + (r <= 0 ? -2.5f - Mathf.Min(30, -r) * .4f : -.6f + r * .05f + Rausch(x * .004f + 5, z * .004f) * 150 * k + Rausch(x * .009f, z * .009f + 7) * 14 * Mathf.Clamp01(r / 200));
    }
    /// Höhe auf dem gezeichneten Dreieck, damit Bäume weder schweben noch versinken
    static float RandHoch(Strecke T, float x, float z)
    {
        float fx = (x - T.x0 - T.weit / 2) / RASTER + RAND / 2, fz = (z - T.z0 - T.weit / 2) / RASTER + RAND / 2; int i = Mathf.FloorToInt(fx), j = Mathf.FloorToInt(fz); float a = fx - i, b = fz - j, h10 = RandEcke(T, i + 1, j), h01 = RandEcke(T, i, j + 1);
        if (a + b <= 1) { float h = RandEcke(T, i, j); return h + (h10 - h) * a + (h01 - h) * b; } float g = RandEcke(T, i + 1, j + 1); return g + (h01 - g) * (1 - a) + (h10 - g) * (1 - b);
    }

    bool Drin(float x, float z, float rand = 2) => x > T.x0 + rand && z > T.z0 + rand && x < T.x0 + T.weit - rand && z < T.z0 + T.weit - rand;
    /// Auslauf: außen an Kurven und 40 m dahinter steht bis AUSLAUF Meter neben der Mitte nichts, dorthin rutscht man. Das Streckenraster reicht nur gut 18 m weit, dahinter wird der nächste Punkt gesucht
    const float AUSLAUF = 30;
    bool Auslauf(float x, float z)
    {
        int c = T.Zelle(x, z), n = T.nah[c]; if (T.frei)
        {
            if (n < 0) return false; var li = T.LinieBei(n); if (li.stil != 'E') return Mathf.Abs(T.pts[n].k) > .01f;
            for (int i = 0; i < 14 && n > li.ab && Mathf.Abs(T.pts[n].k) <= .01f; i++) n--; // bis 7 m hinter der Kehre trägt es einen noch hinaus
            var e = T.pts[n]; return e.k * ((x - e.x) * Mathf.Cos(e.yaw) - (z - e.z) * Mathf.Sin(e.yaw)) < 0 && T.lat[c] - T.W < 6.5f; // auf dem Trail ist man langsam: nur außen in der Kehre ein kurzer Streifen
        }
        if (T.lat[c] > 900) { float d = AUSLAUF * AUSLAUF; n = -1; for (int i = 0; i < T.N; i += 3) { float dx = x - T.pts[i].x, dz = z - T.pts[i].z, e = dx * dx + dz * dz; if (e < d) { d = e; n = i; } } if (n < 0) return false; } var p = T.pts[n]; float quer = (x - p.x) * Mathf.Cos(p.yaw) - (z - p.z) * Mathf.Sin(p.yaw); for (int i = -80; i <= 16; i += 4) { float k = T.pts[(n + i + T.N) % T.N].k; if (Mathf.Abs(k) > .01f && k * quer < 0) return true; } return false;
    }
    /// Fliegt hier hinaus, wer eine Kurve zu schnell nimmt? Außen an ihrer zweiten Hälfte und bis HINTER Meter danach, höchstens weit Meter neben der Mitte
    const float HINTER = 16;
    static bool Hinaus(Strecke T, float x, float z, float weit)
    {
        float von = T.L / T.N; int danach = Mathf.RoundToInt(HINTER / von), best = -1; float d = weit * weit; // rennt nur für wenige Dutzend Orte
        for (int i = 0; i < T.N; i++)
        {
            float dx = x - T.pts[i].x, dz = z - T.pts[i].z, e = dx * dx + dz * dz; if (e >= d) continue; float quer = dx * Mathf.Cos(T.pts[i].yaw) - dz * Mathf.Sin(T.pts[i].yaw);
            for (int j = 0; j <= danach; j += 4) { float k = T.pts[(i - j + T.N) % T.N].k; if (Mathf.Abs(k) > .03f && k * quer < 0) { best = i; break; } } if (best == i) return true;
        }
        return false;
    }
    /// Park: Außen an engen Kurven der großen Linien steht nichts Hartes, dorthin rutscht man. Raster aus 4-m-Feldern, einmal gerechnet
    const float FELD4 = 4, RUTSCHT = 14; bool[] rutsche; int rn;
    bool Rutsche(float x, float z) { if (rutsche == null) return false; int i = (int)((x - T.x0) / FELD4), j = (int)((z - T.z0) / FELD4); return i >= 0 && j >= 0 && i < rn && j < rn && rutsche[j * rn + i]; }
    void Rutschen()
    {
        if (!T.frei) return; rn = Mathf.CeilToInt(T.weit / FELD4); rutsche = new bool[rn * rn]; foreach (var l in T.linien) if (l.stil != 'E')
        {
            float k = 0; int hinter = 0; for (int i = l.ab; i < l.bis; i++)
            {
                var p = T.pts[i]; if (Mathf.Abs(p.k) > .035f) { k = p.k; hinter = 24; } else if (--hinter < 0) continue; float s = -Mathf.Sign(k); // 12 m hinter der Kurve trägt es einen noch hinaus
                for (float q = l.Breite + 2; q <= l.Breite + RUTSCHT; q += 2) { int a = (int)((p.x + Mathf.Cos(p.yaw) * q * s - T.x0) / FELD4), b = (int)((p.z - Mathf.Sin(p.yaw) * q * s - T.z0) / FELD4); if (a >= 0 && b >= 0 && a < rn && b < rn) rutsche[b * rn + a] = true; }
            }
        }
    }
    static bool Hart(Art a) => a is Art.Fichte or Art.Fels or Art.Stamm or Art.Stumpf or Art.Felswand;
    // ---------- Fahrerlager innen neben der Startgeraden ----------
    public enum Bau { Tribuene, Zelt, Turm, Fahne, Zaun, Posten }
    public struct Platz { public Bau was; public int nr; public Vector3 ort; public float yaw, radius, neigung; } // neigung: Gefälle längs der Strecke (Bogenmaß), nur beim Zaun
    /// Orte und Drehung (Bogenmaß, vorn zeigt zur Strecke). MotocrossKulisse.cs baut es, Hindernisse() macht es fest
    public static List<Platz> Lager(Strecke T)
    {
        bool heide = T.vorlage.kern == null; var o = new List<Platz>(); if (T.frei) return o; /* im Freeride-Park schaut niemand zu */ float Breiter(float s, float quer) => quer + Mathf.Sign(quer) * (T.Halb(Mathf.Repeat(s, T.L)) - T.W); /* Abstände zählen ab dem Fahrbahnrand */ void Hin(Bau was, float s, float quer, float radius, int nr = 0) { var p = T.Ort(Mathf.Repeat(s, T.L), Breiter(s, quer), out float yaw); p.y = T.Sicht(p.x, p.z); if (T.lat[T.Zelle(p.x, p.z)] < T.W + 1.8f || !heide && was == Bau.Zelt && !Eben(T, p, 2.6f, .9f)) return; o.Add(new Platz { was = was, nr = nr, ort = p, yaw = yaw + (quer < 0 ? 1 : -1) * Mathf.PI / 2, radius = radius }); }
        float s0 = T.Start, w = T.W; int innen = T.vorlage.lagerSeite; for (int i = -1; i <= 1; i++) Hin(Bau.Tribuene, s0 + 14 + i * 9, innen * (w + 9), 0, i + 1); Hin(Bau.Turm, s0 + 4, -innen * (w + 14), 1.8f);
        if (!heide) for (int r = 0; r < 2; r++) for (int i = 0; i < 7; i++) { if ((i * 5 + r * 3) % 7 != 0) Hin(Bau.Zelt, s0 + T.vorlage.lagerBei - 26 + i * 8.5f + r * 3, innen * (w + 25 + r * 11), 0, i + r * 2); }
        else
        for (int r = 0; r < 2; r++) for (int i = 0; i < 9; i++) if ((i * 5 + r * 3) % 7 != 0) Hin(Bau.Zelt, s0 - 26 + i * 8.5f + r * 3, -w - 27 - r * 11, 0, i + r * 2);
        for (int i = -4; i <= 6; i++) { Hin(Bau.Fahne, s0 + 4 + i * 9, w + 2.7f, .1f, i + 4); if (i < 0 || i > 2) Hin(Bau.Fahne, s0 + 4 + i * 9, -w - 2.7f, .1f, i + 6); }
        // Absperrgitter, dahinter stehen Zuschauer: Landehang vom Zielsprung bis zur Tribüne, Startgerade, beide Seiten am Whip-Table. Am Zielsprung 14 m und rechts am Start 11,5 m neben der Bahn: Näher dran fuhren im Fahrtest die hinein, die spät oder zu lang lenken. Nur auf Geraden und nur, wo der Hang flach genug ist
        Hindernis F(string n) => T.teile.Find(f => f.name == n); int nr = 0; void Reihe(float von, float bis, float quer)
        {
            for (float s = von; s < bis; s += GITTER) { var p = T.Ort(Mathf.Repeat(s, T.L), Breiter(s, quer), out _); int c = T.Zelle(p.x, p.z), k = T.Index(s); if (T.lat[c] < Mathf.Abs(quer) - .4f || Mathf.Abs(T.pts[k].k) > .001f || Kurve(T, k) || Hinaus(T, p.x, p.z, 21)) continue; float h(float d) { var q = T.Ort(Mathf.Repeat(s + d, T.L), Breiter(s + d, quer), out _); return T.Sicht(q.x, q.z); } float g = Mathf.Atan((h(GITTER / 2) - h(-GITTER / 2)) / GITTER); if (Mathf.Abs(g) > .30f) continue; int n = o.Count; Hin(Bau.Zaun, s, quer, .62f, nr++); if (o.Count > n) { var q = o[n]; q.neigung = quer < 0 ? g : -g; o[n] = q; } }
        }
        if (heide && F("Zielsprung") is { } ziel) Reihe(ziel.ende - 20, s0 - 1.5f + (s0 < ziel.s ? T.L : 0), -w - 14); if (!heide && T.Rolle("ziel") is { } z) foreach (int q in new[] { -1, 1 }) Reihe(z.ende - 26, z.ende + 14, q * (w + 11)); Reihe(s0 + 29.5f, s0 + 52, innen * (w + 8.6f)); Reihe(s0 + 14, s0 + 44, -innen * (w + 11.5f)); if (T.Rolle("tisch") is { } tisch) foreach (int q in new[] { -1, 1 }) Reihe(tisch.s + 4, tisch.ende - 9, q * (w + 8.6f));
        // Kleinere Gruppen an den anderen spannenden Stellen, abwechselnd links und rechts
        int wo = 1; foreach (var n in new[] { "gross", "klippe", "weit" }) { wo = -wo; if (T.Rolle(n) is { } f && T.Rolle("tisch") is { } t && f != t) Reihe(f.s + f.rampe, f.ende + 2, wo * (w + 11.5f)); }
        // Streckenposten mit gelber Flagge neben dem Landehügel, wo man sie schon beim Absprung sieht
        int m = 0; float neben; foreach (var (name, seite) in new[] { ("tisch", -1), ("klippe", 1), ("gross", 1), ("erster", 1), ("weit", -1), ("ziel", 1), ("wellen", -1) }) if (T.Rolle(name) is { } f)
        {
            // Nie dort, wo es einen aus der Kurve davor hinausträgt: dann lieber auf der anderen Seite
            neben = w + (name == "wellen" ? 7.5f : 4.6f); /* über Waschbretter tanzt das Heck, da braucht es mehr Platz */ float s = f.s + f.rampe + 9; bool Frei(int q) { var p = T.Ort(Mathf.Repeat(s, T.L), Breiter(s, q * neben), out _); return !Hinaus(T, p.x, p.z, 14); } int q = Frei(seite) ? seite : Frei(-seite) ? -seite : 0; if (q != 0) Hin(Bau.Posten, s, q * neben, .25f, m); m++;
        }
        return o;
    }
    /// Liegt der Boden im Umkreis r auf höchstens stufe Metern Unterschied? Sonst stünde ein Zelt auf dem Abraumkegel
    static bool Eben(Strecke T, Vector3 p, float r, float stufe) { float lo = 1e9f, hi = -1e9f; for (int i = 0; i < 8; i++) { float w = i * Mathf.PI / 4, h = T.Sicht(p.x + Mathf.Cos(w) * r, p.z + Mathf.Sin(w) * r); lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h); } return hi - lo < stufe; }
    public const float GITTER = 2.28f; // Länge eines Absperrgitters
    /// Liegt bis 45 m davor oder 8 m dahinter eine Kurve? Dorthin rutscht man
    static bool Kurve(Strecke T, int k) { for (int i = -90; i <= 16; i += 4) if (Mathf.Abs(T.pts[(k + i + T.N) % T.N].k) > .01f) return true; return false; }
    bool ImLager(float x, float z)
    {
        if (T.frei) return false; if (T.vorlage.kern == null) return HeideLager(x, z); var p = T.Ort(Mathf.Repeat(T.Start + T.vorlage.lagerBei, T.L), 0, out float yaw); float dx = x - p.x, dz = z - p.z, quer = (dx * Mathf.Cos(yaw) - dz * Mathf.Sin(yaw)) * T.vorlage.lagerSeite, laengs = dx * Mathf.Sin(yaw) + dz * Mathf.Cos(yaw);
        if (quer > 0 && quer < T.W + 46 && Mathf.Abs(laengs) < 40) return true; laengs += T.vorlage.lagerBei; return laengs > -24 && laengs < 46 && Mathf.Abs(quer) < T.W + 17; // Zelte · Startgerade mit Tribüne und Turm
    }
    /// Fahrerlager: Hier laufen Leute, das Gras ist niedergetreten
    public bool Betreten(float x, float z) => ImLager(x, z);
    bool HeideLager(float x, float z) { var p = T.Ort(Mathf.Repeat(T.Start + 12, T.L), 0, out float yaw); float dx = x - p.x, dz = z - p.z, quer = dx * Mathf.Cos(yaw) - dz * Mathf.Sin(yaw), laengs = dx * Mathf.Sin(yaw) + dz * Mathf.Cos(yaw); return quer < 0 && quer > -58 && Mathf.Abs(laengs) < 58; }
    /// Westen: dichter Wald, durch den die Strecke wie durch eine Schneise läuft. Osten: offene Wiese mit einzelnen Gruppen
    float Waldseite(float x) => Weich(ax + 190, ax + 90, x);
    /// 0 = Wiese, 1 = dichter Wald. Im offenen Teil des Innenfelds nur lockere Gruppen, damit man die Strecke noch sieht; auf den Hügeln außen Wald
    public float Wald(float x, float z)
    {
        if (T.frei)
        {   // Waldstücke um den Hexenwald und Wildwest, am Kammflug und rundum am Rand; Gipfel, Mitte und Tal bleiben offen
            float m = Rausch(x * .0095f, z * .0095f, 3) * .7f + Rausch(x * .034f, z * .034f, 4) * .3f, rand = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) - 430; float G(float a, float b, float r) { float dx = x - a, dz = z - b; return Mathf.Exp(-(dx * dx + dz * dz) / (r * r)); }
            float insel = Insel(x, z, out float licht); m -= .30f * licht;
            m += .20f * G(-140, 165, 90) + .24f * G(-375, -270, 120) + .13f * G(240, 340, 80) + .12f * G(330, -40, 90) - .18f * G(-20, 300, 100) - .15f * G(20, 40, 80) - .05f * G(40, -215, 110) + .24f * Weich(-30, 40, rand); return Mathf.Max(Mathf.Max(Weich(.525f, .61f, m) * .92f, insel), .95f * Trail(x, z));
        }
        if (T.vorlage.kern is Waldkern) return ImLager(x, z) ? 0 : Mathf.Lerp(.55f, 1, Weich(.30f, .48f, Rausch(x * .021f, z * .021f, 3))); if (T.vorlage.kern != null) return 0;
        float r = Fern(x, z), n = Rausch(x * .011f, z * .011f, 3) * .7f + Rausch(x * .035f, z * .035f, 4) * .3f;
        float west = Waldseite(x); if (ImLager(x, z)) return 0; return Weich(.52f, .64f, n + Mathf.Max(.20f * Weich(12, 70, r), .17f * west)) * Mathf.Lerp(Mathf.Lerp(.34f, .95f, west), 1, Weich(8, 45, r));
    }

    // ---------- Landschaft entlang der Linien im Park ----------
    /// Alle SCHRITT Meter wechselt neben jeder Linie die Landschaft, links und rechts versetzt: Waldinsel, Buschreihe, Felsnest, Baumgruppe, hohe Wiese.
    /// Die Orte hängen nur an den Linien selbst. Wird eine Strecke verlegt, zieht ihre Landschaft mit
    enum Szene { Insel, Hecke, Felsnest, Gruppe, Wiese }
    struct Fleck { public Szene was; public float x, z, r, sin, cos; }
    const float SCHRITT = 47, GITTERFELD = 64, NEBEN = 11; // NEBEN = so weit neben der Fahrbahn beginnt der Fleck
    Dictionary<(int, int), List<Fleck>> flecken;
    void Landschaft()
    {
        flecken = new(); int nr = 0; foreach (var l in T.linien)
        {
            nr++; if (l.stil == 'E') continue; int je = Mathf.Max(1, Mathf.RoundToInt(SCHRITT / Strecke.DS)), k = 0, start = (int)(Zahl(nr, 0, 301) * 5); // Enduro-Trails haben schon ihren eigenen Wald
            for (int i = l.ab + (int)(je * (.3f + .5f * Zahl(nr, 1, 301))); i < l.bis - 6; i += je, k++)
            {
                var p = T.pts[i]; float q = Zahl(nr, k, 302); var was = (Szene)((start + k * 2 + (q < .2f ? 1 : 0)) % 5); int seite = k % 2 == 0 ? 1 : -1; // 0, 2, 4, 1, 3: nie zweimal dasselbe hintereinander
                float r = was switch { Szene.Insel => 17 + 13 * q, Szene.Hecke => 20 + 8 * q, Szene.Felsnest => 9 + 5 * q, Szene.Gruppe => 12 + 6 * q, _ => 22 + 10 * q }, quer = seite * (l.Breite + NEBEN + (was == Szene.Hecke ? 1 : r * .8f));
                var f = new Fleck { was = was, x = p.x + Mathf.Cos(p.yaw) * quer, z = p.z - Mathf.Sin(p.yaw) * quer, r = r, sin = Mathf.Sin(p.yaw), cos = Mathf.Cos(p.yaw) }; if (!Drin(f.x, f.z, 8)) continue;
                for (int a = Mathf.FloorToInt((f.x - r - 8) / GITTERFELD); a <= Mathf.FloorToInt((f.x + r + 8) / GITTERFELD); a++) for (int b = Mathf.FloorToInt((f.z - r - 8) / GITTERFELD); b <= Mathf.FloorToInt((f.z + r + 8) / GITTERFELD); b++)
                { if (!flecken.TryGetValue((a, b), out var o)) flecken[(a, b)] = o = new(); o.Add(f); }
            }
        }
    }
    /// Wie sehr gehört dieser Punkt zu einem Fleck dieser Sorte? 0…1, mit ausgefranstem Rand
    float Zu(Szene was, float x, float z)
    {
        if (flecken == null || !flecken.TryGetValue((Mathf.FloorToInt(x / GITTERFELD), Mathf.FloorToInt(z / GITTERFELD)), out var l)) return 0; float o = 0, rand = -1;
        foreach (var f in l)
        {
            if (f.was != was) continue; float dx = x - f.x, dz = z - f.z, d = was == Szene.Hecke ? Mathf.Max(Mathf.Abs(dx * f.sin + dz * f.cos) / f.r, Mathf.Abs(dx * f.cos - dz * f.sin) / 2.6f) : Mathf.Sqrt(dx * dx + dz * dz) / f.r; if (d > 1.35f) continue;
            if (rand < 0) rand = .7f * (Rausch(x * .11f, z * .11f, 303) - .5f); o = Mathf.Max(o, 1 - Weich(.70f, 1.05f, d + rand));
        }
        return o;
    }
    /// Baumhorste im Wald des Parks: hoch = Mitte einer Gruppe, um .47 ihr Rand
    static float Horst(float x, float z) => Rausch(x * .052f, z * .052f, 345) * .72f + Rausch(x * .14f, z * .14f, 346) * .28f;
    /// Dichte der Waldinseln; licht = hier bleibt es offen, damit man über die hohe Wiese sieht
    float Insel(float x, float z, out float licht) { licht = Zu(Szene.Wiese, x, z); return .90f * Zu(Szene.Insel, x, z); }
    /// Hier steht das Gras hoch: Wiesen neben den Linien des Parks
    public float HoheWiese(float x, float z) => T.frei ? Zu(Szene.Wiese, x, z) : 0;

    /// Wie nah ist ein Enduro-Trail? 1 = bis 10 m neben der Spur, 0 = ab 14 m, neben einer breiteren Linie oder ohne Trails
    float Trail(float x, float z)
    {
        if (!trails || !Drin(x, z)) return 0; int c = T.Zelle(x, z), n = T.nah[c]; float frei = T.lat[c] - T.W; return n < 0 || frei >= 14 || T.LinieBei(n).stil != 'E' ? 0 : 1 - Weich(10, 14, frei);
    }
    /// Wie nah am Gipfel des Parks, 0…1. Den Platz selbst lässt es frei
    public float Alm(float x, float z) { if (T.vorlage.kern is not Parkkern) return 0; var p = Parkkern.PLAETZE[0]; float d = Mathf.Sqrt((x - p.x) * (x - p.x) + (z - p.z) * (z - p.z)); return Weich(p.r, p.r + 4, d) * (1 - Weich(45, 85, d)); }
    /// Am schmalen Trail liegt das Laub bis fast an die Spur
    public bool AmTrail(float x, float z) => Trail(x, z) > .3f;
    /// Meter bis zur Fahrbahn der nächsten Linie, die kein Trail ist. Rechnet lange, deshalb immer zuletzt fragen
    float Andere(float x, float z)
    {
        float d = 1e9f; foreach (var l in T.linien) { if (l.stil == 'E') continue; float q = 1e12f; for (int i = l.ab; i < l.bis; i += 3) { float dx = T.pts[i].x - x, dz = T.pts[i].z - z; q = Mathf.Min(q, dx * dx + dz * dz); } d = Mathf.Min(d, Mathf.Sqrt(q) - l.Breite); } return d;
    }
    /// Waldstreifen am Trail: frei = Meter neben der Spur, ab = so nah darf es heran. An den Enden bleibt mehr Platz, dort stehen Schild und Tor
    bool Saum(Parkkern g, float x, float z, float frei, float ab)
    {
        if (frei < ab || Trail(x, z) <= 0) return false; int n = T.nah[T.Zelle(x, z)]; var l = T.LinieBei(n); if (frei < 5.5f && Mathf.Min(n - l.ab, l.bis - 1 - n) * Strecke.DS < 24) return false; return !g.Gesperrt(x, z) && Andere(x, z) >= 9.5f;
    }

    /// Waldboden für das Gelände, 0…1: Nadeln liegen nur dort, wo wirklich Bäume stehen. Am Auslauf der Kurven und neben der Bahn wächst keiner, dort bleibt Wiese statt nackter brauner Fläche
    public float Waldboden(float x, float z)
    {
        schirm ??= Schirm(); float fx = (x - T.x0) / SCHIRM, fz = (z - T.z0) / SCHIRM; int n = schirm.GetLength(0), i = Mathf.Clamp((int)fx, 0, n - 2), j = Mathf.Clamp((int)fz, 0, n - 2); float a = Mathf.Clamp01(fx - i), b = Mathf.Clamp01(fz - j);
        return Wald(x, z) * Mathf.Lerp(Mathf.Lerp(schirm[j, i], schirm[j, i + 1], a), Mathf.Lerp(schirm[j + 1, i], schirm[j + 1, i + 1], a), b);
    }
    const float SCHIRM = 2, SCHIRM_VON = 3.5f, SCHIRM_BIS = 7.5f; // Raster · so weit um einen Stamm liegen Nadeln: ganz, bis gar nicht mehr (Meter)
    float[,] schirm;
    float[,] Schirm()
    {
        int n = Mathf.CeilToInt(T.weit / SCHIRM) + 2, r = Mathf.CeilToInt(SCHIRM_BIS / SCHIRM); var o = new float[n, n];
        foreach (var p in alle)
        {
            if (p.art != Art.Fichte) continue; int ci = Mathf.RoundToInt((p.x - T.x0) / SCHIRM), cj = Mathf.RoundToInt((p.z - T.z0) / SCHIRM);
            for (int j = Mathf.Max(0, cj - r); j <= Mathf.Min(n - 1, cj + r); j++) for (int i = Mathf.Max(0, ci - r); i <= Mathf.Min(n - 1, ci + r); i++)
            { float dx = T.x0 + i * SCHIRM - p.x, dz = T.z0 + j * SCHIRM - p.z; o[j, i] = Mathf.Max(o[j, i], 1 - Weich(SCHIRM_VON, SCHIRM_BIS, Mathf.Sqrt(dx * dx + dz * dz))); }
        }
        return o;
    }

    float Fern(float x, float z) => Mathf.Max(Mathf.Max(ax - x, x - bx), Mathf.Max(az - z, z - bz));

    /// Zuletzt gerechneter Plan, damit der Bau ihn nicht durchreichen muss
    public static Bewuchs Letzter => letzter;
    static Bewuchs letzter;
    /// Derselbe Plan für Natur und Klang, damit er beim Laden nur einmal gerechnet wird
    public Strecke Strecke => T;
    public static Bewuchs Von(Strecke t) => letzter?.T == t ? letzter : letzter = new Bewuchs(t);
    public Bewuchs(Strecke t)
    {
        T = t; trails = T.frei && T.linien.Any(l => l.stil == 'E'); ax = T.pts.Min(p => p.x); bx = T.pts.Max(p => p.x); az = T.pts.Min(p => p.z); bz = T.pts.Max(p => p.z);
        if (T.vorlage.kern is Parkkern) Landschaft(); stuecke = Kulissenplan.Alle(T, this); if (T.vorlage.kern is Grubenkern g) Grube(g); else if (T.vorlage.kern is Waldkern) Waldkessel(); else if (T.vorlage.kern is Parkkern p) Park(p); else Heide();
        Raeumen(); Freimachen(); Verbauen(); if (T.frei) { Rutschen(); alle.RemoveAll(p => Hart(p.art) && Rutsche(p.x, p.z)); }
    }
    /// Darf hier etwas Großes stehen? frei = Meter neben der Fahrbahn. Nicht im Auslauf der Kurven, nicht im Fahrerlager, nicht in der Wand
    public bool Bauplatz(float x, float z, float frei)
    {
        if (!Drin(x, z, 6) || (T.vorlage.kern?.ZurStrecke(x, z) ?? T.lat[T.Zelle(x, z)]) < T.W + frei + 1 || Auslauf(x, z) || ImLager(x, z)) return false;
        return T.vorlage.kern is not Grubenkern g || g.HinterFuss(x, z) < -1.2f;
    }
    // ---------- Was im Park gebaut ist ----------
    /// Kreise um Tore, Kontrollpunkte, Schilder, Torbäume und alles aus Holz (x, z, Halbmesser). Dort steht und liegt nichts, sonst steckt eine Fichte im Tor oder ein Farn in den Brettern
    public static List<Vector3> Gebautes(Strecke T)
    {
        var o = new List<Vector3>(); if (!T.frei) return o; void Um(float s, float q, float r) { var p = T.Ort(s, q, out _); o.Add(new(p.x, p.z, r)); }
        void Tor(float s) { if (s < 0) return; float b = T.LinieBei(T.Index(s)).Breite; for (float q = -b - 2; q <= b + 2.1f; q += (b + 2) / 3) Um(s, q, 1.9f); }
#if !OHNE_EVENTS // die kleinen Fahrtests kennen keine Events
        foreach (var e in Mx.ParkEvents.Alle)
        {
            if (Mx.ParkEvents.LinieVon(T, e) == null) continue; Tor(Mx.ParkEvents.TorS(T, e)); Tor(Mx.ParkEvents.ZielS(T, e)); var weg = Mx.ParkEvents.Weg(T, e, out var tore); foreach (int k in tore) Tor(T.pts[weg[k]].s);
        }
#endif
        foreach (var f in T.teile)
        {
            bool wand = f.art == "wand"; if (!wand && f.art is not ("deck" or "knueppel" or "schraeg") && !(f.art == "sprung" && f.holz)) continue; float b = T.LinieBei(T.Index(f.s)).Breite;
            for (float s = f.s; s <= f.ende; s += 1) { if (wand) { Um(s, -f.seite * (b + Rillenplan.WAND_UEBER), .7f); Um(s, -f.seite * (b + Rillenplan.WAND_UEBER + 1.2f), .8f); } else { Um(s, b + .4f, .7f); Um(s, -b - .4f, .7f); } }
        }
        foreach (var l in T.linien) if (Schildplatz(T, l) is { } sch) { Um(sch.s, sch.q, 1.6f); Um(sch.s - 2.5f, sch.q, 1.2f); Um(sch.s - 5, sch.q, 1); } // davor frei, sonst liest man es nicht
        Um(T.Start, -7.4f, 1.8f); Um(T.Start, 7.4f, 1.8f); for (int i = 0; i < 5; i++) Um(T.Start - 13.5f + i * 2.1f, -T.W - 4.2f, 1.6f); return o; // Startbogen und die geparkten Bikes davor
    }
    /// Schild am Einstieg jeder Linie: erste freie Stelle nach dem Abzweig (Meter auf der Linie, Meter neben der Mitte). Aufgestellt wird es in Editor/MotocrossPark.cs
    public static (float s, float q)? Schildplatz(Strecke T, Linie l)
    {
        float ab = l.ab * Strecke.DS, bis = (l.bis - 1) * Strecke.DS;
        for (float s = ab + 3; s < Mathf.Min(bis, ab + 70); s += 1.5f) foreach (int q in new[] { 1, -1 }) { var p = T.Ort(s, q * (l.Breite + 2.5f), out _); if (T.lat[T.Zelle(p.x, p.z)] >= T.W + 1.9f) return (s, q * (l.Breite + 2.5f)); }
        return null;
    }
    /// Zellen der Strecke, die von Holz oder Bauten bedeckt sind: Dort wächst auch kein Gras durch
    HashSet<int> verbaut;
    public bool Verbaut(int zelle) => verbaut.Contains(zelle);
    void Verbauen()
    {
        verbaut = new(); foreach (var k in stuecke.SelectMany(Kulissenplan.Kreise)) for (float a = -k.w; a <= k.w; a += .4f) for (float b = -k.w; b <= k.w; b += .4f) if (a * a + b * b <= k.w * k.w) verbaut.Add(T.Zelle(k.x + a, k.z + b));
        if (T.frei) foreach (var f in T.teile)
        {
            bool wand = f.art == "wand"; if (!wand && f.art is not ("deck" or "knueppel") && !(f.art == "sprung" && f.holz)) continue; float b = T.LinieBei(T.Index(f.s)).Breite, von = wand ? 0 : -b - .7f, bis = wand ? b + Rillenplan.WAND_UEBER + .2f : b + .7f;
            for (float s = f.s; s <= f.ende; s += .35f) for (float q = von; q <= bis; q += .35f) { var p = T.Ort(s, wand ? -f.seite * q : q, out _); verbaut.Add(T.Zelle(p.x, p.z)); }
        }
    }
    /// So weit reicht eine Pflanze am Boden
    static float Fuss(Pflanze p) => p.art switch { Art.Busch => .75f * p.groesse, Art.Farn => .40f * p.groesse, Art.Nessel => .3f, Art.Ast => .6f * p.groesse, Art.Fichte => .9f, _ => Halbmesser(p) };

    // ---------- Weite Wiesen des Parks ----------
    /// Alte Fahrspur des Försters, 0…1: zwei Rinnen im Abstand von 1,5 m, die sich in weiten Bögen über die Wiesen ziehen und an den Linien aufhören
    public float Fahrspur(float x, float z)
    {
        if (!T.frei || !Drin(x, z, 6)) return 0; float N(float a, float b) => Rausch(a * .0078f, b * .0078f, 331); float n = N(x, z) - .5f; if (Mathf.Abs(n) > .03f) return 0;
        float gx = (N(x + 2, z) - N(x - 2, z)) / 4, gz = (N(x, z + 2) - N(x, z - 2)) / 4, g = Mathf.Sqrt(gx * gx + gz * gz); if (g < .0007f) return 0; float d = Mathf.Abs(n) / g; if (d > 1.6f) return 0;
        float frei = T.lat[T.Zelle(x, z)] - T.W; return Weich(.30f, .55f, d) * (1 - Weich(.95f, 1.3f, d)) * Weich(5, 9, frei) * (1 - Weich(.10f, .35f, Wald(x, z))) * Weich(.26f, .36f, Rausch(x * .013f, z * .013f, 332));
    }
    /// Womit die Wiese auf dem Gelände gemischt wird: x = Streu (trockene Halme), y = fester Lehm (dunkel, feucht), z = lose Erde, zusammen höchstens .9.
    /// Die Flecken haben keine Kante: Was wechselt, ist nur, wie dicht ein bis zwei Meter kleine Büschel der anderen Farbe stehen. Nah liest man sie als Struktur, fern als weichen Farbwechsel
    public Vector3 Wiesenton(float x, float z)
    {
        float N(float w, int s) => Rausch(x * w, z * w, s); float mittel = N(.13f, 62), gross = N(.037f, 63), narbe = N(.055f, 72) * .6f + N(.17f, 73) * .4f;
        float trocken = Weich(.42f, .70f, N(.0125f, 64) * .6f + gross * .25f + mittel * .15f), feucht = Weich(.46f, .74f, N(.019f, 67) * .6f + mittel * .4f) * (1 - trocken); // dieselben Kuppen und Mulden wie in Graskarte.cs
        float Horst(float da, float korn) => Mathf.Clamp01((da - korn) * 2.2f + .5f); float k1 = Mathf.Clamp01((N(.95f, 81) * .6f + N(.43f, 82) * .4f - .5f) * 2.1f + .5f), k2 = Mathf.Clamp01((N(.80f, 83) * .6f + N(.37f, 84) * .4f - .5f) * 2.1f + .5f);
        float gelb = .60f * Horst(.12f + .38f * trocken + .34f * Weich(.36f, .66f, 1 - narbe), k1), satt = .44f * Horst(-.02f + .38f * feucht + .34f * Weich(.40f, .68f, narbe), k2) * (1 - gelb);
        float spur = .85f * Fahrspur(x, z) * Mathf.Clamp01(.45f + 1.1f * mittel), rest = 1 - spur; return new(gelb * rest, satt * rest, spur);
    }
    /// Unter Gerät, Hütten, Stegen und Schuttkegeln wächst und liegt nichts
    void Freimachen()
    {
        if (T.frei) { var bau = Gebautes(T).ToArray(); Entferne(p => Trifft(bau, p.x, p.z, Fuss(p)) || p.art != Art.Farn && Fahrspur(p.x, p.z) > .1f); }
        var k = stuecke.SelectMany(Kulissenplan.Kreise).Select(v => new Vector3(v.x, v.z, v.w + .5f)).ToList();
        k.AddRange(Kulissenplan.Stege(T).SelectMany(l => l).Select(v => new Vector3(v.x, v.z, 1.5f)));
        k.AddRange(Kulissenplan.Schuttkegel(T).Select(v => new Vector3(v.x, v.z, v.w * .85f)));
        var kreise = k.ToArray(); Entferne(p => p.art != Art.Felswand && Trifft(kreise, p.x, p.z, Halbmesser(p)));
    }
    /// Berührt ein Kreis mit Halbmesser r um (x, z) einen der Kreise (x, z, Halbmesser)?
    static bool Trifft(Vector3[] kreise, float x, float z, float r)
    {
        for (int i = 0; i < kreise.Length; i++) { ref var q = ref kreise[i]; if ((q.x - x) * (q.x - x) + (q.y - z) * (q.y - z) < (q.z + r) * (q.z + r)) return true; } return false;
    }
    /// Wie alle.RemoveAll, die Frage läuft auf allen Kernen: 50 000 Pflanzen gegen Tausende Kreise. weg() darf nur rechnen, die Reihenfolge bleibt
    void Entferne(Func<Pflanze, bool> weg)
    {
        const int STUECK = 256; var raus = new bool[alle.Count];
        Parallel.For(0, (raus.Length + STUECK - 1) / STUECK, s => { for (int i = s * STUECK; i < Mathf.Min(raus.Length, (s + 1) * STUECK); i++) raus[i] = weg(alle[i]); });
        int nr = 0; alle.RemoveAll(_ => raus[nr++]);
    }
    /// Bruchholz liegt in Haufen von fünf bis zehn Metern, dazwischen ist der Boden frei. Im Mittel .5
    static float Nest(float x, float z) => Weich(.42f, .58f, Rausch(x * .085f, z * .085f, 76));
    void Heide()
    {
        Streue(1, 5.2f, AUSSEN, (x, z, frei, i, j) =>
        {
            float w = Wald(x, z), q = Zahl(i, j, 11); if (frei < FREI || ImLager(x, z)) return null; bool jung = w < .55f || frei < 14; if (q > w * .72f * Mathf.Lerp(1, .30f, Weich(150, 300, Fern(x, z))) + .006f) return null; // vereinzelt auch auf der Wiese; weit draußen dünner, dort zeigt der Boden schon Wipfel
            float v = Zahl(i, j, 12); return new Pflanze { art = Art.Fichte, form = jung ? v < .25f ? 2 : v < .45f ? 3 : v < .72f ? 5 : v < .92f ? 1 : 6 : v < .30f ? 0 : v < .55f ? 1 : v < .72f ? 4 : v < .84f ? 6 : v < .94f ? 5 : 2, // 0–3 eigene Fichten, 4 Kiefer, 5 und 6 mittlere Fichten
                groesse = .78f + .45f * Zahl(i, j, 13), weit = Fern(x, z) > 190 };
        });
        Streue(2, 9, 0, (x, z, frei, i, j) =>
        {
            float hang = Mathf.Max(Mathf.Abs(T.Sicht(x + 2, z) - T.Sicht(x - 2, z)), Mathf.Abs(T.Sicht(x, z + 2) - T.Sicht(x, z - 2))) / 4, n = Rausch(x * .02f, z * .02f, 5); if (frei < FELS_FREI || ImLager(x, z)) return null;
            float p = .015f + .22f * Weich(.55f, .7f, n) + .18f * Weich(.25f, .6f, hang); if (Zahl(i, j, 21) > p) return null; float k = Zahl(i, j, 23); return new Pflanze { art = Art.Fels, form = (int)(Zahl(i, j, 22) * 13), groesse = .35f + 1.1f * k * k };
        });
        Streue(3, 3.4f, 0, (x, z, frei, i, j) => { float w = Wald(x, z); if (frei < 3.5f || Zahl(i, j, 31) > .03f + .4f * w) return null; return new Pflanze { art = Art.Farn, form = (int)(Zahl(i, j, 32) * 4), groesse = .9f + .8f * Zahl(i, j, 33) }; });
        Streue(4, 26, 0, (x, z, frei, i, j) => { float w = Wald(x, z); if (frei < FREI || Zahl(i, j, 41) > .5f * w) return null; bool st = Zahl(i, j, 42) < .4f; return new Pflanze { art = st ? Art.Stamm : Art.Stumpf, groesse = (st ? .9f : .45f) + .4f * Zahl(i, j, 43) }; });
        // Waldrand: Büsche und Jungfichten vor den Stämmen, Äste und Wurzelteller am Boden. Büsche und Äste geben nach
        Streue(5, 4.4f, 0, (x, z, frei, i, j) => { if (frei < 6 || ImLager(x, z)) return null; float w = Wald(x, z), saum = Weich(.03f, .2f, w) * (1 - Weich(.5f, .9f, w)); if (Zahl(i, j, 151) > .010f + .10f * Weich(.58f, .70f, Rausch(x * .02f, z * .02f, 15)) + .34f * saum) return null; return new Pflanze { art = Art.Busch, form = (int)(Zahl(i, j, 152) * 6), groesse = .5f + .6f * Zahl(i, j, 153) }; });
        Streue(9, 5, 0, (x, z, frei, i, j) => frei < 3 || ImLager(x, z) || Zahl(i, j, 181) > .60f * Nest(x, z) * Wald(x, z) ? null : new Pflanze { art = Art.Ast, form = (int)(Zahl(i, j, 182) * 3), groesse = .8f + .7f * Zahl(i, j, 183) });
        Streue(7, 19, 0, (x, z, frei, i, j) => frei < FREI || ImLager(x, z) || Zahl(i, j, 171) > .28f * Wald(x, z) ? null : new Pflanze { art = Art.Wurzel, groesse = .5f + .35f * Zahl(i, j, 172) });
    }
    // ---------- Freeride-Park ----------
    /// Bergwald in Stücken, dazwischen offene Wiese mit einzelnen alten Bäumen. form der Bäume: 0–3 Fichten wie in der Heide, 4–6 hohe Fichten, 7 Kiefer, 8 und 9 mittlere Fichten, 10 und 11 Laubbäume (nur weit weg von der Bahn).
    /// Büsche: 0–3 dunkles Laub, 4 und 5 Jungfichten, 6 und 7 heller Laubbusch. Baumgruppen, Hecken und Felsnester kommen aus Landschaft(). An den Enduro-Trails dichter Wald, siehe Trailwald
    void Park(Parkkern g)
    {
        // Auf Naturpfaden dürfen die Stämme näher heran
        float Frei(float x, float z, float frei) { int n = T.nah[T.Zelle(x, z)]; return frei > 900 || n < 0 || T.LinieBei(n).stil != 'N' ? frei : frei + 1.2f; }
        Streue(1, 6.4f, AUSSEN, (x, z, frei, i, j) =>
        {
            float rand = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) - 512, w = Wald(x, z), q = Zahl(i, j, 11); bool drin = rand < -2; float gruppe = drin ? Zu(Szene.Gruppe, x, z) : 0;
            // Ausgefranster Waldrand: Die Kante der Dichte wird um bis zu 9 m verzogen. Bäume stehen in Horsten von 10 bis 25 m mit Lücken dazwischen, nicht gleichmäßig verstreut; auf der Wiese wenige dichte Gruppen
            float horst = Horst(x, z), dicht = drin ? Mathf.Lerp(.12f, 1.62f, Weich(.43f, .57f, horst)) : 1;
            if (drin && frei > 24) { w = Mathf.Max(w * .5f, Wald(x + 18 * (Rausch(x * .06f, z * .06f, 341) - .5f), z + 18 * (Rausch(x * .06f, z * .06f, 342) - .5f))); if (w < .1f) gruppe = Mathf.Max(gruppe, 3 * Weich(.66f, .72f, Rausch(x * .028f, z * .028f, 343))); }
            if (q > w * (drin ? .635f : .70f) * dicht * Mathf.Lerp(1, .32f, Weich(60, 220, rand)) + (drin ? .003f : .010f) + .20f * gruppe) return null; if (drin && (Frei(x, z, frei) < 9.5f || g.Gesperrt(x, z))) return null;
            float v = Zahl(i, j, 12); bool nadel = Rausch(x * .012f, z * .012f, 17) + .25f * (Zahl(i, j, 14) - .5f) > (rand > -90 ? .40f : .53f), saum = frei < 14 || w < .5f && w > .05f, solo = w <= .05f;
            int form = solo ? v < .8f ? 4 + (int)(v / .27f) : 1 : nadel ? saum ? v < .6f ? 2 : 3 : v < .5f ? 0 : 1 : v < (saum ? .6f : .35f) ? 7 : 4 + (int)((v - .34f) / .221f);
            float u = Zahl(i, j, 15); if (form is 1 or 3 or 5 && u < .55f) form = 8 + (int)(u * 3.6f); // mittlere Fichten lockern die Höhen auf
            if (drin && frei > 900 && u > (gruppe > .2f || solo ? .45f : saum ? .72f : .93f)) form = u > .85f ? 11 : 10; // Laub an den Rändern und in den Gruppen
            return new Pflanze { art = Art.Fichte, form = form, groesse = (form > 7 ? .85f : form > 3 ? .72f : .80f) + .40f * Zahl(i, j, 13), weit = rand > 90 };
        });
        Streue(2, 9.5f, 0, (x, z, frei, i, j) =>
        {
            float hang = Mathf.Max(Mathf.Abs(T.Sicht(x + 2, z) - T.Sicht(x - 2, z)), Mathf.Abs(T.Sicht(x, z + 2) - T.Sicht(x, z - 2))) / 4; if (frei < 8 || Zahl(i, j, 21) > .022f + .20f * Weich(.56f, .72f, Rausch(x * .018f, z * .018f, 5)) + .24f * Weich(.28f, .6f, hang) || g.Gesperrt(x, z)) return null;
            float k = Zahl(i, j, 23); return new Pflanze { art = Art.Fels, form = (int)(Zahl(i, j, 22) * 13), groesse = .35f + 1.4f * k * k * k };
        });
        Streue(3, 3.4f, 0, (x, z, frei, i, j) => frei < .8f || Zahl(i, j, 31) > .42f * Wald(x, z) + .36f * Trail(x, z) || frei < 1.6f && Trail(x, z) <= 0 || g.Blank(x, z) > .2f ? null : new Pflanze { art = Art.Farn, form = (int)(Zahl(i, j, 32) * 4), groesse = .9f + .8f * Zahl(i, j, 33) });
        Streue(4, 22, 0, (x, z, frei, i, j) => { if (frei < 9 || Zahl(i, j, 41) > .035f + .6f * Wald(x, z) || g.Gesperrt(x, z)) return null; bool st = Zahl(i, j, 42) < .5f; return new Pflanze { art = st ? Art.Stamm : Art.Stumpf, groesse = (st ? .9f : .45f) + .4f * Zahl(i, j, 43) }; });
        // Jungwuchs am Rand der Horste, dazwischen Totholz: junge Fichten und Laubbäume von 1,5 bis 5 m. Klein, deshalb schalten sie früh auf ihr Bild um
        Streue(18, 3.7f, 0, (x, z, frei, i, j) =>
        {
            if (frei < 14) return null; float w = Wald(x, z), wiese = Weich(.62f, .67f, Rausch(x * .028f, z * .028f, 343)) * (1 - Weich(.70f, .74f, Rausch(x * .028f, z * .028f, 343))), h = Horst(x, z), saum = Mathf.Max(w * Weich(.37f, .45f, h) * (1 - Weich(.50f, .58f, h)), w < .1f ? .9f * wiese : 0), q = Zahl(i, j, 291);
            if (q > .30f * saum || g.Gesperrt(x, z)) return null; float v = Zahl(i, j, 292), k = Zahl(i, j, 293); if (q < .018f * saum) return new Pflanze { art = v < .6f ? Art.Stamm : Art.Stumpf, form = (int)(k * 3), groesse = .5f + .4f * k };
            return new Pflanze { art = Art.Fichte, form = v < .36f ? 2 : v < .72f ? 3 : v < .86f ? 10 : 11, groesse = .16f + .30f * k * k };
        });
        // Felsnester: ein paar große Brocken, dazwischen kleine
        Streue(13, 3.2f, 0, (x, z, frei, i, j) => { if (frei < 8.5f || Zahl(i, j, 241) > .42f * Zu(Szene.Felsnest, x, z) || g.Gesperrt(x, z)) return null; float k = Zahl(i, j, 243); return new Pflanze { art = Art.Fels, form = (int)(Zahl(i, j, 242) * 13), groesse = .26f + 1.25f * k * k * k }; });
        // Hecken: dicht, unten Laub, darüber einzelne Jungfichten. Dazu Äste und Wurzelteller am Boden der Waldstücke
        Streue(14, 2.1f, 0, (x, z, frei, i, j) => { if (frei < 6 || Zahl(i, j, 251) > .62f * Zu(Szene.Hecke, x, z) + .10f * Zu(Szene.Felsnest, x, z) || g.Blank(x, z) > .1f) return null; float v = Zahl(i, j, 252); return new Pflanze { art = Art.Busch, form = v < .12f ? 4 : v < .2f ? 5 : v < .55f && frei > 8 ? v < .38f ? 6 : 7 : (int)(v * 3.99f), groesse = .55f + .55f * Zahl(i, j, 253) }; });
        Streue(15, 5, 0, (x, z, frei, i, j) => { if (frei < 3 || Zahl(i, j, 261) > .62f * Nest(x, z) * Wald(x, z) || Trail(x, z) > 0 || g.Blank(x, z) > .2f) return null; return new Pflanze { art = Art.Ast, form = (int)(Zahl(i, j, 262) * 3), groesse = .7f + .7f * Zahl(i, j, 263) }; });
        // Büsche am Waldrand und in Hecken: Sie geben nach, man darf hindurch
        Streue(5, 4.6f, 0, (x, z, frei, i, j) => { float w = Wald(x, z), saum = Weich(.04f, .25f, w) * (1 - Weich(.45f, .85f, w)); return frei < 5 || Zahl(i, j, 151) > .010f + .20f * Weich(.56f, .68f, Rausch(x * .02f, z * .02f, 15)) * Weich(.40f, .60f, Rausch(x * .11f, z * .11f, 16)) + .55f * saum || g.Blank(x, z) > .1f ? null : new Pflanze { art = Art.Busch, form = (int)(Zahl(i, j, 152) * (frei > 8 ? 8 : 6)), groesse = .55f + .6f * Zahl(i, j, 153) }; });
        // Weite Wiesen waren aus der Ferne glatte Kuppen: Buschgruppen und junge Fichten in losen Haufen, dichter zum Wald hin
        Streue(16, 3.9f, 0, (x, z, frei, i, j) =>
        {
            float w = Wald(x, z); if (frei < 11 || w > .3f || Zu(Szene.Wiese, x, z) > .5f) return null; float haufen = Weich(.50f, .64f, Rausch(x * .031f, z * .031f, 311) * .6f + Rausch(x * .10f, z * .10f, 312) * .4f); if (Zahl(i, j, 271) > (.10f + .26f * Weich(12, 24, frei)) * haufen + .008f || g.Gesperrt(x, z) || g.Blank(x, z) > .15f) return null;
            float v = Zahl(i, j, 272), k = Zahl(i, j, 273); return new Pflanze { art = Art.Busch, form = v < .30f ? 4 + (int)(v * 20) % 2 : v < .75f ? 6 + (int)(v * 20) % 2 : (int)(v * 3.99f), groesse = (v < .30f ? .6f : .45f) + .85f * k * k };
        });
        // Rund um den Gipfel: Blockfeld, Latschen in Polstern und ausgeblichenes Totholz
        Streue(17, 2.7f, 0, (x, z, frei, i, j) =>
        {
            float alm = Alm(x, z), v = Zahl(i, j, 282), k = Zahl(i, j, 283); if (alm <= 0 || frei < 6) return null; float bloecke = Weich(.47f, .60f, Rausch(x * .052f, z * .052f, 313)), latschen = Weich(.45f, .55f, Rausch(x * .062f + 40, z * .062f, 314)), q = Zahl(i, j, 281);
            if (q < .24f * bloecke * alm) return frei < 8 ? null : new Pflanze { art = Art.Fels, form = (int)(v * 5), groesse = .20f + 1.05f * k * k * k }; q -= .24f * bloecke * alm;
            if (q < .56f * latschen * alm) return g.Blank(x, z) > .5f ? null : new Pflanze { art = Art.Busch, form = v < .22f ? 4 : v < .62f ? 1 : 3, groesse = v < .22f ? .30f + .4f * k : .45f + .40f * k }; q -= .56f * latschen * alm;
            return q < .012f * alm && frei > 9 ? new Pflanze { art = v < .6f ? Art.Stamm : Art.Stumpf, form = (int)(k * 3), groesse = .55f + .4f * k } : null;
        });
        if (trails) Trailwald(g);
    }
    /// Dichter Wald links und rechts der Enduro-Trails. Direkt an der Spur nur hohe Bäume mit freiem Stamm, sonst hingen die Zweige ins Bild; das Jungholz steht dahinter
    void Trailwald(Parkkern g)
    {
        Streue(8, 3.5f, 0, (x, z, frei, i, j) =>
        {
            if (Zahl(i, j, 211) > .50f * (1 - .5f * Weich(8, 14, frei)) || !Saum(g, x, z, frei, 3.2f)) return null; float v = Zahl(i, j, 212); bool jung = v < .3f && frei > 5.5f;
            return new Pflanze { art = Art.Fichte, form = jung ? v < .15f ? 2 : 3 : v < .3f ? 4 + (int)(v * 9.9f) : v < .86f ? 4 + (int)((v - .3f) / .187f) : 7, groesse = (jung ? .55f : .74f) + .34f * Zahl(i, j, 213) };
        });
        // Unterholz: Nesseln, Äste und Jungwuchs. Das alles gibt nach
        Streue(9, 2.6f, 0, (x, z, frei, i, j) =>
        {
            float q = Zahl(i, j, 221); if (q > .21f) return null; float g1 = Zahl(i, j, 223); var p = q < .12f ? new Pflanze { art = Art.Nessel, form = (int)(Zahl(i, j, 222) * 2), groesse = .75f + .55f * g1 } : q < .17f ? new Pflanze { art = Art.Ast, form = (int)(Zahl(i, j, 222) * 3), groesse = .7f + .5f * g1 } : new Pflanze { art = Art.Busch, form = (int)(Zahl(i, j, 222) * 6), groesse = .38f + .34f * g1 };
            return Saum(g, x, z, frei, p.art == Art.Nessel ? 1.1f : p.art == Art.Ast ? 2.2f : 2.8f) ? p : null;
        });
        // Moosfelsen, Stümpfe und liegende Stämme. Am Steinbach liegt mehr Stein
        Streue(12, 4.6f, 0, (x, z, frei, i, j) =>
        {
            float q = Zahl(i, j, 231), k = Zahl(i, j, 233); if (q > .62f || Trail(x, z) <= 0) return null; bool stein = T.LinieBei(T.nah[T.Zelle(x, z)]).name == "Steinbach"; float fels = stein ? .42f : .16f; if (q > fels + .20f) return null;
            var p = q < fels ? new Pflanze { art = Art.Fels, form = (int)(Zahl(i, j, 232) * 13), groesse = .28f + .75f * k * k } : q < fels + .08f ? new Pflanze { art = Art.Stumpf, form = (int)(Zahl(i, j, 232) * 3), groesse = .45f + .35f * k } : new Pflanze { art = Art.Stamm, form = (int)(Zahl(i, j, 232) * 3), groesse = .8f + .4f * k };
            return Saum(g, x, z, frei, Halbmesser(p) + (p.art == Art.Fels ? .9f : 1.8f)) ? p : null;
        });
    }
    void Raeumen()
    {
        // Was sich gegenseitig durchdringen würde, weicht: große Dinge zuerst, dann der Rest
        var netz = new Dictionary<(int, int), List<(Pflanze p, float r)>>(); var gut = new List<Pflanze>();
        foreach (var p in alle.OrderBy(p => p.art is Art.Fels or Art.Stamm or Art.Stumpf or Art.Felswand or Art.Wurzel ? 0 : 1))
        {
            float r = Halbmesser(p) + .15f; int cx = Mathf.FloorToInt(p.x / 6), cz = Mathf.FloorToInt(p.z / 6); bool frei = true;
            for (int i = -1; i <= 1 && frei; i++) for (int j = -1; j <= 1 && frei; j++) if (netz.TryGetValue((cx + i, cz + j), out var l)) foreach (var (o, q) in l) if ((o.x - p.x) * (o.x - p.x) + (o.z - p.z) * (o.z - p.z) < (r + q) * (r + q)) { frei = false; break; }
            if (!frei) continue; gut.Add(p); if (!netz.TryGetValue((cx, cz), out var m)) netz[(cx, cz)] = m = new(); m.Add((p, r));
        }
        alle.Clear(); alle.AddRange(gut);
    }

    // ---------- Rote Grube ----------
    /// Nackter Lehm: Brocken am Fuß der Wände, dürres Gras und wenige Büsche, Kiefern nur oben auf der Kante vor dem Abendhimmel
    void Grube(Grubenkern g)
    {
        // Felsmodelle vor allen drei Stufen, in Gruppen: Dazwischen bleibt die geschichtete Lehmwand sichtbar. Vorderseite zur Grube, die Rückseite steckt im Hang
        for (int st = 0; st < Grubenkern.STUFEN.Length; st++)
        {
            int n = 0;
            foreach (var (x, z, nx, nz) in Kulissenplan.Umlauf(g, 9.5f))
            {
                n++; if (Zahl(n, st, 81) > .30f + .75f * Weich(.38f, .60f, Rausch(n * .19f, st * 5.3f, 84))) continue;
                bool hoch = Zahl(n, st, 83) < .3f; float gr = Grubenkern.STUFEN[st].hoch / (hoch ? 9.6f : 6.6f) * (.92f + .22f * Zahl(n, st, 82)), tief = (hoch ? 5.2f : 6.6f) * gr;
                float t = Kulissenplan.BisFuss(g, x, z, nx, nz, (a, b) => g.Stufe(st, a, b)), weg = t + tief / 2 - .55f - .9f * Zahl(n, st, 85), X = x + nx * weg, Z = z + nz * weg; if (!Drin(X, Z, 4) || t > 88) continue;
                float dreh = Mathf.Atan2(-nx, -nz) * Mathf.Rad2Deg + 24 * (Zahl(n, st, 86) - .5f);
                alle.Add(new Pflanze { art = Art.Felswand, form = hoch ? 1 : 0, groesse = gr, x = X, z = Z, y = T.Sicht(x + nx * (t - 1.2f), z + nz * (t - 1.2f)) - .7f, yaw = dreh });
            }
        }
        Streue(2, 5.5f, 0, (x, z, frei, i, j) =>
        {
            if (frei < FELS_FREI + 7 || ImLager(x, z) || !g.Offen(x, z)) return null; float d = g.HinterFuss(x, z), wand = Weich(-13, -3, d) * (1 - Weich(1, 4, d)), nest = Weich(.60f, .72f, Rausch(x * .03f, z * .03f, 5)); if (Zahl(i, j, 21) > .02f + .62f * wand + .22f * nest) return null; float k = Zahl(i, j, 23); return new Pflanze { art = Art.Fels, form = (int)(Zahl(i, j, 22) * 4), groesse = .22f + (1.0f + .7f * wand) * k * k * k };
        });
        Streue(6, 7, 60, (x, z, frei, i, j) =>
        {
            if (frei < 9 || ImLager(x, z) || !g.Offen(x, z)) return null; float d = g.HinterFuss(x, z), n = Weich(.52f, .68f, Rausch(x * .028f, z * .028f, 6)); return Zahl(i, j, 61) > (d > 18 ? .05f + .45f * n : .16f * n + .12f * g.Mulde(x, z)) ? null : new Pflanze { art = Art.Busch, form = (int)(Zahl(i, j, 62) * 3), groesse = .45f + .5f * Zahl(i, j, 63) };
        });
        Streue(7, 1.9f, 0, (x, z, frei, i, j) =>
        {
            if (frei < 2.2f || ImLager(x, z) || !g.Offen(x, z)) return null; float d = g.HinterFuss(x, z), n = Weich(.50f, .72f, Rausch(x * .045f, z * .045f, 7)); return Zahl(i, j, 71) > (d > 18 ? .04f + .56f * n : .26f * n + .45f * g.Mulde(x, z)) + .006f ? null : new Pflanze { art = Art.Kraut, form = (int)(Zahl(i, j, 72) * 3), groesse = .6f + .7f * Zahl(i, j, 73) };
        });
        Streue(1, 9, 200, (x, z, frei, i, j) =>
        {
            float d = g.HinterFuss(x, z), n = Rausch(x * .013f, z * .013f, 3); if (d < 23 || !g.Offen(x, z) || Zahl(i, j, 11) > .035f + .42f * Weich(.48f, .64f, n)) return null; return new Pflanze { art = Art.Fichte, form = (int)(Zahl(i, j, 12) * 2), groesse = .55f + .4f * Zahl(i, j, 13), weit = d > 150 };
        });
        Streue(10, 17, 640, (x, z, frei, i, j) => Fern(x, z) < 225 || Zahl(i, j, 191) > .55f * Weich(.50f, .64f, Rausch(x * .008f, z * .008f, 19)) ? null : new Pflanze { art = Art.Fichte, form = (int)(Zahl(i, j, 192) * 2), groesse = .55f + .4f * Zahl(i, j, 193), weit = true });
        Streue(11, 4.2f, 0, (x, z, frei, i, j) => frei < FELS_FREI + 7 || ImLager(x, z) || !g.Offen(x, z) || Zahl(i, j, 201) > .03f + .20f * Weich(.46f, .64f, Rausch(x * .035f, z * .035f, 20)) ? null : new Pflanze { art = Art.Fels, form = (int)(Zahl(i, j, 202) * 2), groesse = .16f + .30f * Zahl(i, j, 203) }); // Lesesteine
    }

    // ---------- Waldkessel ----------
    /// Dichter Hochwald bis an die Strecke. form: 0–3 wie in der Heide, 4–6 hohe Fichten mit freiem Stamm, 7 Kiefer, 8 und 9 Jungwuchs, 10 und 11 mittlere Fichten
    void Waldkessel()
    {
        Streue(1, 4.7f, 110, (x, z, frei, i, j) =>
        {
            if (frei < FREI - 1 || ImLager(x, z)) return null; float w = Wald(x, z), q = Zahl(i, j, 11), v = Zahl(i, j, 12), fern = Fern(x, z); if (q > w * .74f * Mathf.Lerp(1, .35f, Weich(60, 130, fern))) return null; bool rand = frei < FREI + 3;
            return new Pflanze { art = Art.Fichte, form = rand ? v < .24f ? 8 : v < .42f ? 9 : v < .62f ? 6 : v < .82f ? 10 : 11 : v < .12f ? 0 : v < .26f ? 1 : v < .62f ? 4 + (int)((v - .26f) / .1201f) : v < .74f ? 7 : v < .92f ? 10 + (int)((v - .74f) / .0901f) : 8, groesse = (rand ? .78f : .74f) + .60f * Zahl(i, j, 13), weit = fern > 34 };
        });
        Streue(2, 9, 0, (x, z, frei, i, j) =>
        {
            float hang = Mathf.Max(Mathf.Abs(T.Sicht(x + 2, z) - T.Sicht(x - 2, z)), Mathf.Abs(T.Sicht(x, z + 2) - T.Sicht(x, z - 2))) / 4; if (frei < FELS_FREI || ImLager(x, z) || Zahl(i, j, 21) > .03f + .25f * Weich(.56f, .7f, Rausch(x * .02f, z * .02f, 5)) + .2f * Weich(.25f, .6f, hang)) return null; float k = Zahl(i, j, 23); return new Pflanze { art = Art.Fels, form = (int)(Zahl(i, j, 22) * 13), groesse = .4f + 1.2f * k * k };
        });
        Streue(3, 2.5f, 0, (x, z, frei, i, j) => frei < 2.6f || frei > 992 && T.vorlage.kern.ZurStrecke(x, z) > 48 || ImLager(x, z) || Zahl(i, j, 31) > .12f + .10f * Weich(26, 8, frei) + .66f * Weich(.38f, .58f, Rausch(x * .05f, z * .05f, 8)) ? null : new Pflanze { art = Art.Farn, form = (int)(Zahl(i, j, 32) * 4), groesse = .9f + 1.0f * Zahl(i, j, 33) });
        Streue(4, 13, 0, (x, z, frei, i, j) => { if (frei < FREI - 2 || ImLager(x, z) || Zahl(i, j, 41) > .55f) return null; bool st = Zahl(i, j, 42) < .55f; return new Pflanze { art = st ? Art.Stamm : Art.Stumpf, form = (int)(Zahl(i, j, 44) * 3), groesse = (st ? .9f : .5f) + .5f * Zahl(i, j, 43) }; });
        // Weicher Waldsaum zwischen Bahn und Stämmen: kniehohe bis mannshohe Jungfichten und Nesseln, dazu Wurzelteller und Äste am Boden
        Streue(5, 3.4f, 0, (x, z, frei, i, j) => { if (frei < 6.5f || frei > 16 || ImLager(x, z) || Zahl(i, j, 151) > .10f + .5f * Weich(.45f, .62f, Rausch(x * .07f, z * .07f, 15))) return null; return new Pflanze { art = Art.Busch, form = (int)(Zahl(i, j, 152) * 2), groesse = .30f + .32f * Zahl(i, j, 153) }; });
        Streue(6, 2.6f, 0, (x, z, frei, i, j) => frei < 4 || frei > 26 || ImLager(x, z) || Zahl(i, j, 161) > .55f * Weich(.55f, .70f, Rausch(x * .06f, z * .06f, 16)) ? null : new Pflanze { art = Art.Nessel, form = (int)(Zahl(i, j, 162) * 2), groesse = .8f + .6f * Zahl(i, j, 163) });
        Streue(7, 13, 0, (x, z, frei, i, j) => frei < 7 || ImLager(x, z) || Zahl(i, j, 171) > .30f ? null : new Pflanze { art = Art.Wurzel, groesse = .55f + .35f * Zahl(i, j, 172) });
        Streue(9, 5, 0, (x, z, frei, i, j) => frei < 3 || frei > 30 || ImLager(x, z) || Zahl(i, j, 181) > .70f * Nest(x, z) ? null : new Pflanze { art = Art.Ast, form = (int)(Zahl(i, j, 182) * 3), groesse = .8f + .7f * Zahl(i, j, 183) });
    }

    /// Pfützen im Waldkessel: in jedem Wellental, innen in den Kurven und verstreut auf den Geraden. x, y, z = Mitte, w = Breite in Metern
    public static List<Vector4> Pfuetzen(Strecke T)
    {
        var o = new List<Vector4>(); if (T.vorlage.kern is not Waldkern) return o;
        void Hin(float s, float quer, float breit) { var p = T.Ort(Mathf.Repeat(s, T.L), quer, out _); o.Add(new(p.x, T.Sicht(p.x, p.z), p.z, breit)); }
        foreach (var f in T.teile) if (f.art == "wellen") for (int k = 0; k <= f.n; k++) foreach (int q in new[] { -1, 1 }) if (Zahl(k, q, 251) < .75f) Hin(f.s + k * f.welle, q * T.W * (.15f + .55f * Zahl(k, (int)f.s + q, 252)), 1.7f + 1.5f * Zahl(k, q + (int)f.s, 253));
        int n = 0; for (float s = 6; s < T.L; s += 11) { n++; if (T.Bei(s, 6, 3) != null || Zahl(n, 1, 254) > .62f) continue; float k = T.pts[T.Index(s)].k; Hin(s, Mathf.Abs(k) > .01f ? Mathf.Sign(k) * T.W * (.55f + .35f * Zahl(n, 2, 255)) : (Zahl(n, 3, 256) - .5f) * 2 * T.W * .8f, 1.3f + 2f * Zahl(n, 4, 257)); }
        return o;
    }

    // ---------- Gerät in der Grube ----------
    /// id = Kennung im Repertoire, teil = nur dieses Stück daraus
    public struct Geraet { public string id, teil; public Vector3 ort; public float yaw, radius, hoch, groesse; }
    /// Baustellen-Ecken im Innenfeld: Strahler auf Stativ, Stromerzeuger, Fässer, Betonsperren, Schutt. Nur in der Grube
    public static List<Geraet> Geraete(Strecke T)
    {
        var o = new List<Geraet>(); if (T.vorlage.kern is not Grubenkern) return o;
        void Hin(string id, string teil, float s, float quer, float dreh, float radius, float hoch, float groesse = 1) { var p = T.Ort(Mathf.Repeat(s, T.L), quer, out float yaw); if (T.lat[T.Zelle(p.x, p.z)] < T.W + 5 + radius) return; p.y = T.Sicht(p.x, p.z); o.Add(new Geraet { id = id, teil = teil, ort = p, yaw = yaw * Mathf.Rad2Deg + dreh, radius = radius, hoch = hoch, groesse = groesse }); }
        int k = 0; foreach (var name in new[] { "gross", "tisch", "weit", "ziel" })
        {
            var f = T.Rolle(name); float s = f.s + f.rampe + f.luecke * .5f, q = T.W + 15; int seite = k % 2 == 0 ? 1 : -1; k++; // neben der Flugbahn, gut zu sehen und weit genug weg
            Hin("flutlicht", "flood_lights_standing_double_a_stand", s, seite * q, seite * -90, .5f, 1.8f, 1.5f); Hin("generator", null, s + 2.6f, seite * (q + 1.6f), 25, .6f, .6f, 1.25f);
            for (int i = 0; i < 4; i++) Hin(i % 2 == 0 ? "fass_a" : "fass_blau", null, s - 3 - .75f * i, seite * (q + 1.2f + (i % 3) * .5f), i * 70, .4f, .9f);
            for (int i = 0; i < 5; i++) Hin("betonsperre_a", null, s - 9 + i * 1.75f, seite * (q - 3), 90 + (i * 37 % 9) - 4, .8f, .83f); Hin("schutthaufen", "haufen_gross", s + 9, seite * (q + 4), k * 80, 1.9f, 1.1f, 1.3f);
        }
        return o;
    }

    /// Fester Kern in Metern (Stamm, Fels), nicht die Krone
    public static float Halbmesser(Pflanze p) => p.art switch { Art.Fichte => (p.form is 2 or 3 or 8 or 9 ? .16f : .32f) * p.groesse, Art.Fels => 1.15f * p.groesse, Art.Stamm => 1.7f * p.groesse, Art.Stumpf => .6f * p.groesse, Art.Felswand => 3 * p.groesse, Art.Wurzel => 1.6f * p.groesse, _ => .1f };

    void Streue(int saat, float weit, float aussen, Func<float, float, float, int, int, Pflanze?> was)
    {
        float x0 = T.x0 - aussen, z0 = T.z0 - aussen; int n = (int)((T.weit + 2 * aussen) / weit);
        var reihen = new List<Pflanze>[n]; Parallel.For(0, n, j => { var o = reihen[j] = new(); for (int i = 0; i < n; i++) // was() rechnet nur und merkt sich nichts, die Reihen kommen danach in fester Folge dazu
        {
            float x = x0 + (i + .1f + .8f * Zahl(i, j, saat * 100 + 1)) * weit, z = z0 + (j + .1f + .8f * Zahl(i, j, saat * 100 + 2)) * weit; bool drin = Drin(x, z); if (!drin && (aussen <= 0 || Drin(x, z, -8))) continue;
            float lat = drin ? T.lat[T.Zelle(x, z)] : 999; if (saat != 3 && drin && Auslauf(x, z)) continue; if (was(x, z, lat - T.W, i + saat * 7919, j) is not { } p) continue; p.x = x; p.z = z; p.y = drin ? T.Sicht(x, z) : RandHoch(T, x, z); p.yaw = Zahl(i, j, saat * 100 + 3) * 360; o.Add(p);
        } }); foreach (var o in reihen) alle.AddRange(o);
    }
    /// Für Fahrwerk.baeume: Ort und Halbmesser samt Lenkerbreite. Niedrige Steine bekommen ihre echte Höhe, darüber springt man; Jungbäume geben nach
    public IEnumerable<Vector4> Hindernisse() => alle.Where(p => p.art is not (Art.Farn or Art.Busch or Art.Kraut or Art.Nessel or Art.Ast) && !(p.art == Art.Fichte && p.groesse < .32f) && Drin(p.x, p.z)).Select(p => new Vector4(p.x, p.art is Art.Fichte or Art.Felswand ? p.y + (p.art == Art.Felswand ? 3 : 0) : p.y - 4 + 1.1f * p.groesse, p.z, Halbmesser(p) + .3f))
        .Concat(stuecke.SelectMany(Kulissenplan.Kreise).Select(k => new Vector4(k.x, k.y - 4, k.z, k.w + .3f)))
        .Concat(Kulissenplan.Schuttkegel(T).Select(k => new Vector4(k.x, T.Sicht(k.x, k.z) - 4 + k.y * .5f, k.z, k.w * .6f)))
        .Concat(alle.Where(p => p.art == Art.Felswand && p.form == 0).SelectMany(p => { float w = p.yaw * Mathf.Deg2Rad, b = 6 * p.groesse; return new[] { -b, b }.Select(q => new Vector4(p.x + Mathf.Cos(w) * q, p.y + 3, p.z - Mathf.Sin(w) * q, 3 * p.groesse)); }))
        .Concat(Geraete(T).Select(g => new Vector4(g.ort.x, g.ort.y - 4 + g.hoch, g.ort.z, g.radius + .3f)))
        .Concat(Lager(T).Where(p => p.was != Bau.Fahne).SelectMany(p => { // Tribüne, Zelte und Gitter als Reihe von Kreisen, Fahnen geben nach
            int n = p.was == Bau.Tribuene ? 4 : p.was is Bau.Zelt or Bau.Zaun ? 2 : 1; float b = p.was == Bau.Tribuene ? 9 : p.was == Bau.Zelt ? 4 : p.was == Bau.Zaun ? GITTER : 0, r = p.was == Bau.Tribuene ? 1.6f : p.was == Bau.Zelt ? 1.5f : p.radius; var seit = new Vector3(Mathf.Cos(p.yaw), 0, -Mathf.Sin(p.yaw)); return Enumerable.Range(0, n).Select(k => { var q = p.ort + seit * (((k + .5f) / n - .5f) * b); return new Vector4(q.x, p.ort.y, q.z, r + .3f); }); }));
}
