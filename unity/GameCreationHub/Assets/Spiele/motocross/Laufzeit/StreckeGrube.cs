using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Verlauf und Gelände der Roten Grube. Steht für sich, damit eine Änderung hier nur diese Szene neu baut (spiel.json, „szenen“)
public partial class Streckenplan
{
    /// Supercross in der Lehmgrube: schmale Bahnen dicht nebeneinander, jede mit einem anderen Takt, dazwischen Schüsseln, eine flache Kehre und eine enge Schikane.
    /// Zum Merken: der Rote Riese am Boden der Grube, die Kante mit dem Drachenrücken dahinter (vier Rollen bergauf), der Grubensprung mit zwei Zacken in der Lücke.
    /// 'R' dreht gegen den Uhrzeiger, 'L' mit (von oben). Den Rest der Runde schließt Strecke.Schliessen.
    /// Kulissenplan.Grube stellt den Brecher zwischen „Baggerwellen“ und „Takt 6“: beide Namen behalten
    static Streckenplan Grube() => new()
    {
        frei = true, breite = 3.8f, bank = .55f, steilrand = 2.6f, auslauf = 13, lagerBei = 20, kern = new Grubenkern(),
        teile = new[]
        {
            G(Tor(), S("Erdrutsch", 42, 11, 1.3f, 1.8f, true)).Breit(5.6f),
            K('R', 127, 15).Wall(1.25f).Breit(5f),
            // Takt A: Double, Triple, Table
            G(S("Takt 1", 17, 7, .9f, 1.3f), Triple("Takt 2", 8, 7, 1.1f, 1.5f), S("Takt 3", 8, 7, .9f, 1.4f, true)).Aus(24), // mit 110 km/h aus dem Takt: Am Controller braucht man den Platz zum Bremsen, sonst wirft einen der Wall hinaus
            K('L', 166, 11.5f).Wall(.85f), // höher wird der Wall zur Schanze: Wer zu weit außen ankam, flog zehn Meter hoch
            G(Whoops("Baggerwellen", 9, 13)),
            K('R', 177, 10).Flach(),
            // Hinunter auf den Boden der Grube
            G(S("Roter Riese", 20, 14, 2.6f, 3f, true)).Hoch(-3).Breit(4.5f),
            K('R', 98, 14).Wall(1.3f).Breit(4.4f),
            // Mit Schwung über die Kante, danach der Drachenrücken: Rollen, die immer höher liegen
            G(S("Kante", 13, 9, 1.5f, 2.3f, true), Wellen("Drachenrücken", 10, 4, 9, .7f)).Hoch(6),
            K('R', 120, 13),
            G(S("Lehmflug", 18, 11, 1.6f, 2.1f, true)).Hoch(-3).Breit(4.4f),
            // Schikane
            K('L', 55, 12).Flach(),
            G(Sand("Lehmgrund", 5, 20, .24f)),
            K('L', 142, 11).Wall(1.2f),
            // Takt B: Table, Quad, Table, Rollen
            G(S("Takt 4", 23, 7, .9f, 1.3f, true), Triple("Takt 5", 8, 8, 1.2f, 1.6f, 2), S("Takt 6", 8, 7, .9f, 1.3f, true), Wellen("Takt 7", 9, 3, 9, .8f)),
            K('R', 135, 16).Wall(),
            G(Triple("Grubensprung", 18, 12, 1.9f, 2.5f, 2)).Breit(4.5f),
            K('R', 64, 18).Haengt().Breit(4.4f),
            G(S("Raus hier", 14, 10, 1.5f, 2.1f, true)).Hoch(1).Breit(4.6f),
            Frei(32).Breit(5.6f),
        },
        rollen = new() { ["erster"] = "Erdrutsch", ["tisch"] = "Roter Riese", ["klippe"] = "Kante", ["gross"] = "Grubensprung", ["wald"] = "Takt 1", ["weit"] = "Lehmflug", ["ziel"] = "Raus hier", ["wellen"] = "Baggerwellen" },
    };
}

/// Abgebaute Lehmgrube: flacher Boden mit einem tieferen Kessel in der Mitte, ringsum senkrechte Wände in drei Stufen, dazwischen Abraumkegel
public class Grubenkern : Gelaendekern
{
    public const float ABSTAND = 30; // Fuß der ersten Wand, von der Hülle der Strecke aus
    /// Stufen der Wand: wo sie steht (Meter hinter dem Fuß), wie hoch sie ist
    public static readonly (float ab, float hoch)[] STUFEN = { (0, 7), (8.5f, 6), (17, 5) };
    public const float STEIL = 1.7f; // so viele Meter braucht eine Stufe bis oben
    /// Wo Stufe i an dieser Stelle beginnt, Meter hinter dem Fuß: Die Absätze sind verschieden breit
    public float Stufe(int i, float x, float z) => STUFEN[i].ab * (.8f + .5f * Bewuchs.Rausch(x * .025f, z * .025f, 214 + i));
    Vector4[] kegel; // Mitte x, z, Höhe, Halbmesser

    public override void Neu(Punkt[] p, float W, string id)
    {
        base.Neu(p, W, id); var neu = new List<Vector4>();
        for (int j = -7; j <= 7; j++) for (int i = -7; i <= 7; i++)
        {
            float x = cx + (i + .7f * (Bewuchs.Zahl(i, j, 201) - .5f)) * 34, z = cz + (j + .7f * (Bewuchs.Zahl(i, j, 202) - .5f)) * 34, h = 2.6f + 5f * Bewuchs.Zahl(i, j, 203), r = h * 1.75f;
            if (Bewuchs.Zahl(i, j, 204) > .62f || Huelle(x, z) > ABSTAND - r - 3 || ZurStrecke(x, z) < r + W + 9) continue; neu.Add(new(x, z, h, r));
        }
        kegel = neu.ToArray();
    }
    /// Meter hinter dem Fuß der untersten Wand, mit Buchten und Regenrinnen
    public float HinterFuss(float x, float z) => HinterFuss(x, z, Huelle(x, z));
    /// huelle = Huelle(x, z), wenn sie schon gerechnet ist
    float HinterFuss(float x, float z, float huelle) => huelle - ABSTAND - 9 * Bewuchs.Rausch(x * .017f, z * .017f, 211) - 2.2f * (Bewuchs.Rausch(x * .11f, z * .11f, 212) - .5f) - .9f * (Bewuchs.Rausch(x * .33f, z * .33f, 213) - .5f);
    public override float Grund(float x, float z)
    {
        float dx = x - cx, dz = z - cz, h = Strecke.BODEN + 2.4f * Mathf.Sin(x * .021f + .6f) * Mathf.Cos(z * .018f + 1.1f) + 1.0f * Mathf.Sin((x - z) * .033f) - 7.5f * Mathf.Exp(-(dx * dx + dz * dz) / (95 * 95));
        float aussen = Huelle(x, z); if (aussen < ABSTAND - 8) return h; float d = HinterFuss(x, z, aussen);
        h += 1.6f * Weich(-9, 0, d); // Schuttfuß vor der Wand
        for (int i = 0; i < STUFEN.Length; i++) { float a = Stufe(i, x, z); h += STUFEN[i].hoch * Weich(a, a + STEIL, d); }
        return h + Mathf.Min(Mathf.Max(0, d - 20) * .09f, 6) + 2.5f * Weich(18, 40, d) * (Bewuchs.Rausch(x * .03f, z * .03f, 219) - .3f);
    }
    public override float Huegel(float x, float z)
    {
        float h = .5f * Bewuchs.Rausch(x * .07f, z * .07f, 221); foreach (var k in kegel) { float dx = x - k.x, dz = z - k.y, r = Mathf.Sqrt(dx * dx + dz * dz); if (r > k.w * 1.3f) continue; r += (Bewuchs.Rausch(x * .22f, z * .22f, 222) - .5f) * 1.8f; float t = Mathf.Clamp01(1 - r / k.w); h = Mathf.Max(h, k.z * (t < .85f ? t : .85f + (t - .85f) * .45f)); } return h;
    }
}
