using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Linien und Gelände des Freeride-Parks. Steht für sich, damit eine Änderung hier nur diese Szene neu baut (spiel.json, „szenen“)
public partial class Streckenplan
{
    /// Freeride: Oben am Gipfel gehen vier Linien los, in der Mitte (10, 60) treffen sich vier und gehen drei weiter, dazu Abzweige, Querverbindungen, acht schmale Enduro-Trails
    /// und drei Pfade durch die Buckelwiesen.
    /// Die Wegpunkte geben nur die grobe Richtung vor: Auf langen Geraden pendeln die Linien von selbst (Linie.Schwinge), stellenweise graben sie sich ein (Linie.Hohl).
    /// Norden ist oben. Die Runde kommt am Ende wieder auf den Gipfel, so hört das Fahren nie auf
    static Streckenplan Park()
    {
        var runde = Li("Große Runde", 'F', 19, -32, 382, 15, 245, 325, 190, 365, 40, 255, -60, 330, -190, 250, -350, 60, -300, -70, -385, -250, -340, -215, -180, -365, -80, -360, 90, -235, 160, -290, 290, -190, 385, -45, 420); runde.rund = true;
        return new()
        {
            breite = 6, bank = .5f, steilrand = 2.4f, kern = new Parkkern(), teile = new Abschnitt[0],
            linien = new[]
            {
                runde,
                Li("Falllinie", 'S', 26, -24, 358, -75, 215, 10, 60),
                Li("Schlange", 'F', 17, 3, 280, 30, 190, 85, 130, 10, 60),
                Li("Hexenwald", 'N', 13, -24.5f, 359, -140, 290, -115, 180, -170, 70, -70, 25, 10, 60),
                Li("Talschuss", 'G', 34, 10, 60, 46, -38, 22, -238, 34, -280, 21, -325),
                Li("Ostkurve", 'F', 20, 10, 60, 110, 45, 150, -40, 272, -90),
                Li("Westflug", 'S', 22, 10, 60, -85, -25, -110, -125, -244, -160),
                Li("Kammflug", 'G', 34, -20, 347, 140, 330, 300, 330, 374, 242, 337, 146),
                Li("Sprungwiese", 'S', 24, 300, -138, 245, -215, 130, -190, 32, -216, -229, -244),
                Li("Murmelbahn", 'F', 18, 200, 212, 245, 130, 205, 30, 140, -20),
                Li("Heimweg", 'F', 19, 165, -328, 105, -255, 100, -110, 70, -10, 10, 60),
                Mit(Li("Sattel", 'N', 13, -262, 145, -185, 186, -58, 184), "stufen,schraeg,knueppel,sprung"),
                Li("Quertreiber", 'N', 13, -290, -130, -265, -30, -185, -10, -100, 38),
                Li("Wildwest", 'N', 16, -110, -375, -245, -415, -370, -355, -400, -210, -364, -35),
                Li("Steinbruch", 'N', 17, -62, -228, -104, -262, -122, -300, -140, -332, -172, -364), // von der Sprungwiese hinunter in die Mulde mit den Quarterpipe-Wänden und wieder hinaus
                // Enduro-Trails, immer hinter den anderen: Sie liegen in den leeren Feldern zwischen den Linien und kreuzen keine davon.
                // Spitze Kehren kürzt der Radius um bis zu 17 m ab, die Wegpunkte dürfen deshalb weit außen liegen
                Pfad("Wurzelgasse", 6.5f, "wurzeln,stufen,huegel,stamm,schraeg,wurzeln", -36, 374, -86, 380, -118, 350, -166, 366, -128, 338, -205, 338, -160, 314, -222, 296, -164, 276, -214, 254, -160, 240, -188, 214, -146, 185.4f), // vom Gipfel durch den Wald hinab auf den Sattel
                Pfad("Steinbach", 6.5f, "steine,stufen,sand,stamm,steine,knueppel,wurzeln", 0, 44, -8, 8, -40, -8, 6, -32, -56, -46, -4, -68, -72, -84, -10, -106, -70, -126, -22, -148, -58, -170, -24, -196, -50, -224.8f), // aus der Mitte in die Senke zur Sprungwiese
                Pfad("Holzweg", 6.5f, "stamm,wurzeln,knueppel,stamm,huegel,schraeg", 108, 228.5f, 138, 200, 84, 186, 146, 164, 96, 146, 178, 158, 190, 118, 142, 128, 118, 98, 170, 92, 112, 72, 70, 82, 27, 65.5f), // von der Großen Runde zurück zur Mitte
                Pfad("Fuchsbau", 7, "wurzeln,stamm,schraeg,huegel,wurzeln,steine,stufen", -238, 338, -290, 372, -345, 388, -322, 346, -396, 334, -338, 304, -402, 276, -334, 250, -392, 218, -328, 196, -386, 162, -346, 118, -346, 92), // draußen am Waldhang im Nordwesten
                Pfad("Felsband", 6.5f, "stufen,steine,schraeg,stufen,stamm,huegel", -222, 162, -266, 122, -208, 112, -282, 84, -214, 68, -294, 44, -226, 30, -264, 4, -236, -20), // im Westen über die Felskante hinab
                Pfad("Krähennest", 6.5f, "wurzeln,stufen,steine,huegel,schraeg,stamm", -292, -128, -330, -150, -268, -176, -348, -204, -274, -228, -352, -254, -284, -278, -338, -314, -290, -350, -312, -384), // Zickzack im Südwesten
                Pfad("Steilhang", 6.5f, "schraeg,steine,stufen,wurzeln,huegel,stamm", 288, 197, 300, 164, 322, 146, 270, 130, 332, 104, 268, 82, 326, 58, 262, 44, 296, 16, 240, 6, 224, -30, 204, -62), // von der Großen Runde durch den Osthang zur Ostkurve
                Pfad("Tannengrund", 6.5f, "knueppel,wurzeln,sand,stamm,huegel", 202, -203, 216, -236, 162, -246, 226, -270, 164, -286, 216, -308, 190, -334), // feuchte Senke im Süden
                // Stehen ganz hinten, damit sich die Trails davor nicht verschieben
                Mit(Li("Wellental", 'N', 13, 158, -48, 146, -92, 200, -122, 172, -160, 206, -204), "knueppel,stufen,schraeg,sprung"),
                Mit(Li("Buckelwiese", 'N', 13, -185, -10, -160, -48, -208, -78, -168, -112, -112, -122), "stufen,knueppel,schraeg,sprung"),
                Mit(Li("Nordhang", 'N', 17, 290, 331, 320, 288, 254, 270, 228, 308, 122, 296, 116, 250, 176, 250, 200, 212), "knueppel,sprung,stufen,schraeg,sprung"), // Bretter, Felsstufen und Schrägfahrt durch den Wald unter dem Kamm
            },
        };
    }
    static Linie Mit(Linie l, string thema) { l.thema = thema; return l; }
    /// Schmaler Enduro-Trail. thema = Reihenfolge der Hindernisse auf seinen Geraden
    static Linie Pfad(string name, float radius, string thema, params float[] wege) { var l = Li(name, 'E', radius, wege); l.thema = thema; return l; }
}

/// Freeride-Park: ein Berg im Norden, Schultern im Westen und Osten, davor ein weites Tal. Neben den Linien liegen Erdkicker, Kuppen und
/// Buckelwiesen, über die man überall springen kann. Am Rand steigt der Boden zu bewaldeten Hängen an
public class Parkkern : Gelaendekern
{
    /// Ebene Plätze aus Erde, auf denen mehrere Linien zusammenkommen: Mitte und Halbmesser
    public static readonly (float x, float z, float r)[] PLAETZE = { (-28, 371, 9), (10, 60, 16) };
    /// Linien mit einer Holzwand in ihrer weitesten Kurve
    public static readonly string[] HOLZWAENDE = { "Schlange", "Murmelbahn", "Ostkurve", "Nordhang", "Buckelwiese", "Wellental" };
    static readonly (float x, float z, float h, float r)[] BERGE = { (-30, 365, 50, 215), (-365, 150, 17, 140), (315, 245, 22, 150), (30, 65, 9, 115), (25, -235, -5, 170), (-330, -300, 9, 110), (300, -330, 8, 110) };
    /// Buckelwiesen: Mitte, Halbmesser, Richtung der Wellen (Bogenmaß)
    static readonly (float x, float z, float r, float yaw)[] WIESEN = { (190, -130, 40, .5f), (-185, -78, 34, 1.1f), (-268, 212, 24, 2.6f), (190, 278, 34, 1.3f), (-10, -275, 26, .2f), (378, -335, 34, .1f) };
    /// Steinbruch-Mulde: ebener Boden, ringsum Quarterpipe-Wände. Mitte, Halbmesser der Kante, Breite der Wand, Tiefe
    public static readonly (float x, float z, float r, float wand, float tief) MULDE = (-121, -299, 41, 12, 5.6f);
    /// Von Hand gesetzte Kicker: Mitte, Richtung, Länge der Rampe, Höhe
    static readonly (float x, float z, float yaw, float r, float h)[] KICKER = { (-139, -291, 1.75f, 8, 1.8f), (-104, -309, 4.6f, 8, 1.9f), (-126, -316, .3f, 7, 1.5f) };
    /// Bachlauf vom Osthang des Gipfels bis in die Senke im Süden: Die Linien queren ihn als Furt
    static readonly float[] BACH = { 98, 290, 62, 238, 64, 186, 48, 130, 66, 92, 58, 20, 76, -52, 60, -108, 84, -168, 62, -222, 98, -280, 150, -322, 206, -392 };
    /// Felskanten: Zug der Kante, dahinter (in Laufrichtung links) liegt das Gelände so viele Meter höher
    static readonly (float hoch, float[] zug)[] KANTEN =
    {
        (4.6f, new float[] { -40, 128, -92, 118, -142, 132, -196, 104, -246, 96, -302, 66 }),
        (4.0f, new float[] { 300, 70, 262, 62, 226, 86, 176, 78, 128, 88 }),
        (3.6f, new float[] { 262, -108, 226, -84, 178, -88, 128, -70 }),
        (3.4f, new float[] { -262, -196, -304, -190, -340, -226 }),
    };
    public struct Buckel { public float x, z, h, r, sx, cz; public bool rampe; }
    const int ZELLEN = 13; const float ZELLE = 36;
    readonly Buckel[,] buckel = new Buckel[2 * ZELLEN + 1, 2 * ZELLEN + 1];

    /// Vorzeichen: positiv = links vom Zug (in Laufrichtung). ende = 0…1, läuft an beiden Enden aus
    static float ZumZug(float[] zug, float x, float z, float auslauf, out float ende)
    {
        float best = 1e9f, seite = 1, lang = 0, wo = 0;
        for (int i = 0; i + 3 < zug.Length; i += 2)
        {
            float ax = zug[i], az = zug[i + 1], ex = zug[i + 2] - ax, ez = zug[i + 3] - az, l = Mathf.Sqrt(ex * ex + ez * ez);
            float t = Mathf.Clamp01(((x - ax) * ex + (z - az) * ez) / (l * l)), qx = x - ax - ex * t, qz = z - az - ez * t, d = qx * qx + qz * qz;
            if (d < best) { best = d; seite = ex * qz - ez * qx >= 0 ? 1 : -1; wo = lang + t * l; }
            lang += l;
        }
        ende = Weich(0, auslauf, Mathf.Min(wo, lang - wo));
        return seite * Mathf.Sqrt(best);
    }
    const float KANTE_OBEN = 4; // so weit rundet die Kante oben ab
    /// Zerklüfteter Abstand zur Felskante, damit sie nicht wie gebaggert aussieht
    static float ZurKante(float[] zug, float x, float z, out float ende) => ZumZug(zug, x, z, 34, out ende) + 4.5f * (Bewuchs.Rausch(x * .06f, z * .06f, 442) - .5f) + 1.6f * (Bewuchs.Rausch(x * .21f, z * .21f, 443) - .5f);
    /// Das Rauschen verschiebt die Kante um höchstens so viele Meter: Wer weiter weg ist, muss es nicht rechnen (das Gelände hat 4 Millionen Punkte)
    const float KANTE_WANKT = 3.1f, BACH_WANKT = 6.6f;
    /// Ab 17 m rechnet niemand mehr mit dem Bach, darüber genügt eine untere Schranke
    static float ZumBach(float x, float z)
    {
        float d = ZumZug(BACH, x, z, 1, out _); if (Mathf.Abs(d) > 17.1f + BACH_WANKT) return Mathf.Abs(d) - BACH_WANKT;
        return Mathf.Abs(d + 13 * (Bewuchs.Rausch(x * .03f, z * .03f, 444) - .5f));
    }
    /// Wie ZurKante, aber false, wenn die Kante sicher nicht zwischen von und bis Metern liegt oder hier schon ausgelaufen ist
    static bool AnKante(float[] zug, float x, float z, float von, float bis, out float d, out float ende)
    {
        d = ZumZug(zug, x, z, 34, out ende); if (ende <= 0 || d < von - KANTE_WANKT || d > bis + KANTE_WANKT) return false;
        d = ZurKante(zug, x, z, out ende); return true;
    }

    static float Roh(float x, float z)
    {
        float h = 9 + 2.4f * Mathf.Sin(x * .021f + 1.1f) * Mathf.Cos(z * .019f + .4f) + 1.1f * Mathf.Sin((x + z) * .033f);
        foreach (var b in BERGE) { float dx = x - b.x, dz = z - b.z; h += b.h * Mathf.Exp(-(dx * dx + dz * dz) / (b.r * b.r)); }
        // Kuppen und Rinnen, durch die auch die Linien laufen: große Buckel, darauf mittlere und kleine
        h += 13 * (Bewuchs.Rausch(x * .0125f, z * .0125f, 440) - .5f) + 4.2f * (Bewuchs.Rausch(x * .027f + z * .011f, z * .027f - x * .011f, 441) - .5f) + 1.3f * (Bewuchs.Rausch(x * .06f - z * .03f, z * .06f + x * .03f, 446) - .5f);
        foreach (var (hoch, zug) in KANTEN)
        {
            if (!AnKante(zug, x, z, -10, 46, out float d, out float ende) || d < -10 || d > 46) continue;
            // Mal Rampe, mal steiler Hang, aber überall fahrbar: Der Abbruch zieht sich über 9 bis 15 m
            float unten = 5 + 5 * Bewuchs.Rausch(x * .02f, z * .02f, 447);
            h += hoch * ende * Weich(-unten, KANTE_OBEN, d) * (1 - Weich(12, 46, d));
        }
        float bach = ZumBach(x, z); if (bach < 11) h -= 2.3f * (1 - Weich(1.2f, 11, bach));
        return h;
    }
    /// Mulde mit steilen, runden Wänden. Die Kante ist ein kleiner Wall
    static float Mulde(float x, float z, float h)
    {
        var m = MULDE; float dx = x - m.x, dz = z - m.z, d = Mathf.Sqrt(dx * dx + dz * dz); if (d > m.r + 12) return h; d += 5 * (Bewuchs.Rausch(x * .035f, z * .035f, 445) - .5f);
        if (d > m.r + 9) return h;
        float boden = Roh(m.x, m.z) - m.tief, kante = h + .9f;
        if (d >= m.r) return Mathf.Lerp(kante, h, Weich(m.r, m.r + 9, d));
        float u = Mathf.Clamp01((d - m.r + m.wand) / m.wand);
        return boden + (kante - boden) * u * u;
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
    static readonly Buckel[] FEST = KICKER.Select(k => new Buckel { x = k.x, z = k.z, h = k.h, r = k.r, sx = Mathf.Sin(k.yaw), cz = Mathf.Cos(k.yaw), rampe = true }).ToArray();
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
        int i = Mathf.RoundToInt(x / ZELLE) + ZELLEN, j = Mathf.RoundToInt(z / ZELLE) + ZELLEN; float h = 0, e = 0, rand = .45f + 1.1f * Bewuchs.Rausch(x * .24f, z * .24f, 460); // ausgefranst, sonst liegt auf der Wiese ein braunes Rechteck
        foreach (var k in FEST) { float f = Form(k, x, z); h = Mathf.Max(h, f); if (f > 0) e = Mathf.Max(e, Ausgefahren(k, x, z, f / k.h, rand)); }
        for (int b = Mathf.Max(0, j - 1); b <= Mathf.Min(2 * ZELLEN, j + 1); b++) for (int a = Mathf.Max(0, i - 1); a <= Mathf.Min(2 * ZELLEN, i + 1); a++)
        {
            var k = buckel[b, a]; if (k.h <= 0) continue; float f = Form(k, x, z); h = Mathf.Max(h, f); if (f > 0 && k.rampe) e = Mathf.Max(e, Ausgefahren(k, x, z, f / k.h, rand)); // runde Buckel sind bewachsen
        }
        return (h, e);
    }
    /// Auf einem Kicker ist nur die Spur nackt, die Flanken sind Wiese: Sonst liegt ein brauner Klecks im Gras
    static float Ausgefahren(Buckel k, float x, float z, float hoch, float rand)
    {
        float quer = Mathf.Abs((x - k.x) * k.cz - (z - k.z) * k.sx) + 1.6f * (Bewuchs.Rausch(x * .55f, z * .55f, 461) - .5f);
        return .85f * Weich(.10f, .40f, hoch * rand) * (1 - Weich(.5f, 1.5f, quer));
    }
    static float Wiese((float x, float z, float r, float yaw) w, float x, float z, out float anteil)
    {
        float dx = x - w.x, dz = z - w.z, d = Mathf.Sqrt(dx * dx + dz * dz); anteil = d >= w.r ? 0 : 1 - Weich(.55f * w.r, w.r, d); return anteil <= 0 ? 0 : anteil * .6f * (1 - Mathf.Cos(6.2832f / 15 * (dx * Mathf.Sin(w.yaw) + dz * Mathf.Cos(w.yaw))));
    }
    public override float Grund(float x, float z)
    {
        float h = Mulde(x, z, Roh(x, z)); foreach (var p in PLAETZE) { float dx = x - p.x, dz = z - p.z, d = Mathf.Sqrt(dx * dx + dz * dz); if (d < p.r + 30) h = Mathf.Lerp(Roh(p.x, p.z), h, Weich(p.r, p.r + 30, d)); }
        if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) < 380) return h; // so weit innen ist e immer unter -12
        float e = Mathf.Pow(Mathf.Pow(x / 434, 8) + Mathf.Pow(z / 434, 8), .125f) * 434 - 434; if (e > -12) { e += 12 * (Bewuchs.Rausch(x * .02f, z * .02f, 411) - .5f); h += (25 + 6 * Mathf.Sin(x * .021f + z * .017f)) * Weich(0, 80, e); } return h;
    }
    const float RINNE_TIEF = 1.3f, RINNE_BREIT = .085f; // Meter · halbe Breite im Rauschmaß, rund 5 m
    /// Vom Regen ausgewaschene Rinnen zwischen den Linien, die sich verzweigen und verlaufen. 0 = keine, 1 = Grund der Rinne
    static float Rinne(float x, float z)
    {
        float da = Weich(.46f, .62f, Bewuchs.Rausch(x * .0115f, z * .0115f, 449)); if (da <= 0) return 0;
        float u = x + 26 * (Bewuchs.Rausch(x * .019f, z * .019f, 450) - .5f), v = z + 26 * (Bewuchs.Rausch(x * .019f + 40, z * .019f, 450) - .5f);
        return da * (1 - Weich(0, RINNE_BREIT, Mathf.Abs(Bewuchs.Rausch(u * .0165f, v * .0165f, 448) - .5f)));
    }
    public override float Huegel(float x, float z)
    {
        float h = .8f + 2.2f * (Bewuchs.Rausch(x * .028f, z * .028f, 412) - .5f) + .8f * (Bewuchs.Rausch(x * .085f, z * .085f, 413) - .5f) - RINNE_TIEF * Rinne(x, z) + Hoechster(x, z).h; foreach (var w in WIESEN) h += Wiese(w, x, z, out _); return h;
    }
    /// Fels dicht unter der Erde, 0…1: an den Felskanten und in der Steinbruch-Mulde
    public float Felsig(float x, float z)
    {
        float mx = x - MULDE.x, mz = z - MULDE.z, o = .75f * (1 - Weich(MULDE.r + 2, MULDE.r + 14, Mathf.Sqrt(mx * mx + mz * mz)));
        foreach (var (_, zug) in KANTEN)
        {
            float d = ZurKante(zug, x, z, out float ende);
            o = Mathf.Max(o, ende * (1 - Weich(5, 15, Mathf.Abs(d))));
        }
        return o;
    }
    /// Nasser Lehm rund um den Bach, 0…1
    public float Feucht(float x, float z) => 1 - Weich(4, 17, ZumBach(x, z));
    /// Nackte Erde neben den Linien, 0…1: Plätze, Kicker und platt gefahrene Buckelwiesen
    public float Blank(float x, float z)
    {
        float e = Hoechster(x, z).erde, q = 5 * (Bewuchs.Rausch(x * .16f, z * .16f, 414) - .5f); foreach (var p in PLAETZE) { float dx = x - p.x, dz = z - p.z; e = Mathf.Max(e, 1 - Weich(p.r - 5, p.r + 1, Mathf.Sqrt(dx * dx + dz * dz) + q)); }
        foreach (var w in WIESEN) { Wiese(w, x, z, out float a); if (a > 0) e = Mathf.Max(e, .8f * a * Weich(.62f, .76f, .7f * Bewuchs.Rausch(x * .13f, z * .13f, 415) + .3f * Bewuchs.Rausch(x * .5f, z * .5f, 416))); }
        foreach (var (_, zug) in KANTEN) { if (AnKante(zug, x, z, -5.4f, 3.8f, out float d, out float ende) && ende > .2f) e = Mathf.Max(e, .95f * (1 - Weich(1.4f, 4.5f, Mathf.Abs(d + .8f)))); } // nackte Bruchkante
        e = Mathf.Max(e, .9f * (1 - Weich(1.5f, 4, ZumBach(x, z) + q * .4f)));
        float rinne = Weich(.62f, .95f, Rinne(x, z) + q * .06f); if (rinne > 0) e = Mathf.Max(e, .9f * rinne * Weich(.42f, .60f, Bewuchs.Rausch(x * .055f, z * .055f, 452))); // Grund der Rinnen
        float mx = x - MULDE.x, mz = z - MULDE.z; e = Mathf.Max(e, 1 - Weich(MULDE.r, MULDE.r + 5, Mathf.Sqrt(mx * mx + mz * mz) + q));
        return e;
    }
    /// Hier darf nichts Hartes stehen: auf Kuppen und Kickern, im Anlauf davor und dort, wo man landet
    public bool Gesperrt(float x, float z)
    {
        foreach (var w in WIESEN) { float dx = x - w.x, dz = z - w.z; if (dx * dx + dz * dz < w.r * w.r) return true; } foreach (var p in PLAETZE) { float dx = x - p.x, dz = z - p.z; if (dx * dx + dz * dz < (p.r + 12) * (p.r + 12)) return true; }
        float ux = x - MULDE.x, uz = z - MULDE.z; if (ux * ux + uz * uz < (MULDE.r + 6) * (MULDE.r + 6)) return true;
        foreach (var (_, zug) in KANTEN) if (AnKante(zug, x, z, -13, 4, out float d, out float ende) && ende > .3f && d > -13 && d < 4) return true; // unter der Felskante landet man
        if (ZumBach(x, z) < 3) return true;
        foreach (var b in Nahe(x, z, 2)) { float dx = x - b.x, dz = z - b.z; if (!b.rampe) { if (dx * dx + dz * dz < (b.r + 4) * (b.r + 4)) return true; continue; } float l = dx * b.sx + dz * b.cz; if (l > -34 && l < 58 && Mathf.Abs(dx * b.cz - dz * b.sx) < 9) return true; } return false;
    }
}
