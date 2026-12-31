using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Linien und Gelände des Freeride-Parks. Steht für sich, damit eine Änderung hier nur diese Szene neu baut (spiel.json, „szenen“)
public partial class Streckenplan
{
    /// Freeride: Oben am Gipfel gehen vier Linien los, in der Mitte (10, 60) treffen sich vier und gehen drei weiter, dazu Abzweige, Querverbindungen und drei schmale Enduro-Trails.
    /// Norden ist oben. Die Runde kommt am Ende wieder auf den Gipfel, so hört das Fahren nie auf
    static Streckenplan Park()
    {
        var runde = Li("Große Runde", 'F', 29, -32, 382, 15, 245, 325, 190, 365, 40, 255, -60, 330, -190, 250, -350, 60, -300, -70, -385, -250, -340, -215, -180, -365, -80, -360, 90, -235, 160, -290, 290, -190, 385, -45, 420); runde.rund = true;
        return new()
        {
            breite = 6, bank = .5f, steilrand = 2.4f, kern = new Parkkern(), teile = new Abschnitt[0],
            linien = new[]
            {
                runde,
                Li("Falllinie", 'S', 30, -27, 365, -75, 215, 10, 60),
                Li("Schlange", 'F', 24, 3, 280, 30, 190, 85, 130, 10, 60),
                Li("Hexenwald", 'N', 20, -31, 368, -140, 290, -115, 180, -170, 70, -70, 25, 10, 60),
                Li("Talschuss", 'G', 34, 10, 60, 35, -180, 21, -325),
                Li("Ostkurve", 'F', 26, 10, 60, 110, 45, 150, -40, 272, -90),
                Li("Westflug", 'S', 28, 10, 60, -85, -25, -110, -125, -244, -160),
                Li("Kammflug", 'G', 34, -26, 366, 140, 330, 300, 330, 374, 242, 337, 146),
                Li("Sprungwiese", 'S', 28, 300, -138, 245, -215, 130, -190, 32, -216, -229, -244),
                Li("Murmelbahn", 'F', 24, 200, 212, 245, 130, 205, 30, 140, -20),
                Li("Heimweg", 'F', 26, 165, -328, 105, -255, 100, -110, 70, -10, 10, 60),
                Li("Sattel", 'N', 24, -262, 145, -185, 186, -58, 184),
                Li("Quertreiber", 'N', 22, -290, -130, -265, -30, -185, -10, -100, 38),
                Li("Wildwest", 'N', 26, -110, -375, -245, -415, -370, -355, -400, -210, -364, -35),
                // Enduro-Trails, immer hinter den anderen: Sie liegen in den leeren Feldern zwischen den Linien und kreuzen keine davon. Nachgerechnet: Mitte zu Mitte mindestens 23 m, außer an Anfang und Ende.
                // Spitze Kehren kürzt der Radius um bis zu 17 m ab, die Wegpunkte dürfen deshalb weit außen liegen. Zwischen zwei Kehren bleiben 20 bis 45 m gerade
                Pfad("Wurzelgasse", 9, "wurzeln,wurzeln,stamm", -36, 374, -86, 380, -118, 350, -160, 364, -205, 338, -158, 308, -222, 292, -160, 262, -172, 214, -146, 185.4f), // vom Gipfel durch den Wald hinab auf den Sattel
                Pfad("Steinbach", 10, "steine,stamm,steine,wurzeln", 0, 44, -8, 8, -36, -14, 6, -48, -66, -66, -8, -104, -74, -122, -30, -168, -26, -198, -50, -224.8f), // aus der Mitte in die Senke zur Sprungwiese
                Pfad("Holzweg", 10, "stamm,stamm,wurzeln", 108, 228.5f, 138, 196, 78, 178, 140, 140, 178, 158, 196, 118, 128, 104, 106, 76, 70, 80, 27, 65.5f), // von der Großen Runde zurück zur Mitte
            },
        };
    }
    /// Schmaler Enduro-Trail. thema = Reihenfolge der Hindernisse auf seinen Geraden
    static Linie Pfad(string name, float radius, string thema, params float[] wege) { var l = Li(name, 'E', radius, wege); l.thema = thema; return l; }
}

/// Freeride-Park: ein Berg im Norden, Schultern im Westen und Osten, davor ein weites Tal. Neben den Linien liegen Erdkicker, Kuppen und
/// Buckelwiesen, über die man überall springen kann. Am Rand steigt der Boden zu bewaldeten Hängen an
public class Parkkern : Gelaendekern
{
    /// Ebene Plätze aus Erde, auf denen mehrere Linien zusammenkommen: Mitte und Halbmesser
    public static readonly (float x, float z, float r)[] PLAETZE = { (-28, 371, 17), (10, 60, 16) };
    static readonly (float x, float z, float h, float r)[] BERGE = { (-30, 365, 50, 215), (-365, 150, 17, 140), (315, 245, 22, 150), (30, 65, 9, 115), (25, -235, -5, 170), (-330, -300, 9, 110), (300, -330, 8, 110) };
    /// Buckelwiesen: Mitte, Halbmesser, Richtung der Wellen (Bogenmaß)
    static readonly (float x, float z, float r, float yaw)[] WIESEN = { (190, -130, 40, .5f), (-185, -78, 34, 1.1f), (-215, 232, 32, 2.6f), (190, 278, 34, 1.3f), (-10, -270, 30, .2f), (-300, 20, 34, .1f) };
    public struct Buckel { public float x, z, h, r, sx, cz; public bool rampe; }
    const int ZELLEN = 13; const float ZELLE = 36;
    readonly Buckel[,] buckel = new Buckel[2 * ZELLEN + 1, 2 * ZELLEN + 1];

    static float Roh(float x, float z)
    {
        float h = 9 + 2.4f * Mathf.Sin(x * .021f + 1.1f) * Mathf.Cos(z * .019f + .4f) + 1.1f * Mathf.Sin((x + z) * .033f);
        foreach (var b in BERGE) { float dx = x - b.x, dz = z - b.z; h += b.h * Mathf.Exp(-(dx * dx + dz * dz) / (b.r * b.r)); }
        return h;
    }
    public override void Neu(Punkt[] p, float W, string id)
    {
        base.Neu(p, W, id);
        for (int j = -ZELLEN; j <= ZELLEN; j++) for (int i = -ZELLEN; i <= ZELLEN; i++)
        {
            float x = (i + .7f * (Bewuchs.Zahl(i, j, 401) - .5f)) * ZELLE, z = (j + .7f * (Bewuchs.Zahl(i, j, 402) - .5f)) * ZELLE, q = Bewuchs.Zahl(i, j, 403); bool rampe = Bewuchs.Zahl(i, j, 404) < .55f;
            var b = new Buckel { x = x, z = z, rampe = rampe, h = rampe ? 1.5f + .9f * q : 1.6f + 2.4f * q }; b.r = rampe ? 8.5f + 3 * q : b.h * 3.3f + 2; float frei = rampe ? 11 : b.r;
            if (Bewuchs.Zahl(i, j, 405) > .62f || Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) > 415 || ZurStrecke(x, z) < frei + W + 9) continue;
            // Kicker zeigen bergab, auf der Ebene irgendwohin
            float gx = Roh(x + 4, z) - Roh(x - 4, z), gz = Roh(x, z + 4) - Roh(x, z - 4), yaw = Mathf.Sqrt(gx * gx + gz * gz) > .3f ? Mathf.Atan2(-gx, -gz) : 6.2832f * Bewuchs.Zahl(i, j, 406); b.sx = Mathf.Sin(yaw); b.cz = Mathf.Cos(yaw); buckel[j + ZELLEN, i + ZELLEN] = b;
        }
    }
    static float Form(Buckel b, float x, float z)
    {
        float dx = x - b.x, dz = z - b.z; if (!b.rampe) { float d = Mathf.Sqrt(dx * dx + dz * dz); return d >= b.r ? 0 : b.h * .5f * (1 + Mathf.Cos(Mathf.PI * d / b.r)); }
        float l = dx * b.sx + dz * b.cz, q = Mathf.Abs(dx * b.cz - dz * b.sx); if (q > 7 || l < -b.r || l > 1.5f * b.r) return 0;
        return b.h * (1 - Weich(3, 7, q)) * (l < 0 ? Mathf.Pow(1 + l / b.r, 1.6f) : Mathf.Pow(1 - l / (1.5f * b.r), 1.4f));
    }
    IEnumerable<Buckel> Nahe(float x, float z, int weit)
    {
        int i = Mathf.RoundToInt(x / ZELLE) + ZELLEN, j = Mathf.RoundToInt(z / ZELLE) + ZELLEN;
        for (int b = Mathf.Max(0, j - weit); b <= Mathf.Min(2 * ZELLEN, j + weit); b++) for (int a = Mathf.Max(0, i - weit); a <= Mathf.Min(2 * ZELLEN, i + weit); a++) if (buckel[b, a].h > 0) yield return buckel[b, a];
    }
    /// Höchster Buckel an dieser Stelle und der Anteil nackter Erde darauf
    (float h, float erde) Hoechster(float x, float z)
    {
        int i = Mathf.RoundToInt(x / ZELLE) + ZELLEN, j = Mathf.RoundToInt(z / ZELLE) + ZELLEN; float h = 0, e = 0;
        for (int b = Mathf.Max(0, j - 1); b <= Mathf.Min(2 * ZELLEN, j + 1); b++) for (int a = Mathf.Max(0, i - 1); a <= Mathf.Min(2 * ZELLEN, i + 1); a++)
        {
            var k = buckel[b, a]; if (k.h <= 0) continue; float f = Form(k, x, z); h = Mathf.Max(h, f); e = Mathf.Max(e, k.rampe ? Weich(.12f, .45f, f / k.h) : .8f * Weich(.72f, .95f, f / k.h));
        }
        return (h, e);
    }
    static float Wiese((float x, float z, float r, float yaw) w, float x, float z, out float anteil)
    {
        float dx = x - w.x, dz = z - w.z, d = Mathf.Sqrt(dx * dx + dz * dz); anteil = d >= w.r ? 0 : 1 - Weich(.55f * w.r, w.r, d); return anteil <= 0 ? 0 : anteil * .6f * (1 - Mathf.Cos(6.2832f / 15 * (dx * Mathf.Sin(w.yaw) + dz * Mathf.Cos(w.yaw))));
    }
    public override float Grund(float x, float z)
    {
        float h = Roh(x, z); foreach (var p in PLAETZE) { float dx = x - p.x, dz = z - p.z, d = Mathf.Sqrt(dx * dx + dz * dz); if (d < p.r + 30) h = Mathf.Lerp(Roh(p.x, p.z), h, Weich(p.r, p.r + 30, d)); }
        float e = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) - 434; if (e > -12) { e += 12 * (Bewuchs.Rausch(x * .02f, z * .02f, 411) - .5f); h += (25 + 6 * Mathf.Sin(x * .021f + z * .017f)) * Weich(0, 80, e); } return h;
    }
    public override float Huegel(float x, float z)
    {
        float h = 1.4f * Bewuchs.Rausch(x * .028f, z * .028f, 412) + .5f * Bewuchs.Rausch(x * .1f, z * .1f, 413) + Hoechster(x, z).h; foreach (var w in WIESEN) h += Wiese(w, x, z, out _); return h;
    }
    /// Nackte Erde neben den Linien, 0…1: Plätze, Kicker und platt gefahrene Buckelwiesen
    public float Blank(float x, float z)
    {
        float e = Hoechster(x, z).erde, q = 5 * (Bewuchs.Rausch(x * .16f, z * .16f, 414) - .5f); foreach (var p in PLAETZE) { float dx = x - p.x, dz = z - p.z; e = Mathf.Max(e, 1 - Weich(p.r - 3, p.r + 3, Mathf.Sqrt(dx * dx + dz * dz) + q)); }
        foreach (var w in WIESEN) { Wiese(w, x, z, out float a); if (a > 0) e = Mathf.Max(e, a * Weich(.42f, .62f, Bewuchs.Rausch(x * .06f, z * .06f, 415))); } return e;
    }
    /// Hier darf nichts Hartes stehen: auf Kuppen und Kickern, im Anlauf davor und dort, wo man landet
    public bool Gesperrt(float x, float z)
    {
        foreach (var w in WIESEN) { float dx = x - w.x, dz = z - w.z; if (dx * dx + dz * dz < w.r * w.r) return true; } foreach (var p in PLAETZE) { float dx = x - p.x, dz = z - p.z; if (dx * dx + dz * dz < (p.r + 12) * (p.r + 12)) return true; }
        foreach (var b in Nahe(x, z, 2)) { float dx = x - b.x, dz = z - b.z; if (!b.rampe) { if (dx * dx + dz * dz < (b.r + 4) * (b.r + 4)) return true; continue; } float l = dx * b.sx + dz * b.cz; if (l > -34 && l < 58 && Mathf.Abs(dx * b.cz - dz * b.sx) < 9) return true; } return false;
    }
}
