using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Verlauf und Gelände der Roten Grube. Steht für sich, damit eine Änderung hier nur diese Szene neu baut (spiel.json, „szenen“)
public partial class Streckenplan
{
    /// Supercross in der Lehmgrube: Bahnen dicht nebeneinander, dazwischen 180°-Anlieger. Flache und hohe Sprünge wechseln, keine Reihe gleicht der anderen.
    /// 'R' dreht hier gegen, 'L' mit dem Uhrzeiger (von oben). Die Runde schließt sich über den Roten Riesen (West), den Grubensprung (Ost), die Dreierreihe (Süd) und das freie Stück vor dem Start (Nord).
    /// Kulissenplan.Grube stellt den Brecher zwischen „Baggerwellen“ und „Takt 6“: beide Namen behalten
    static Streckenplan Grube() => new()
    {
        achsen = true, breite = 4.6f, bank = .55f, steilrand = 2.6f, auslauf = 16, lagerBei = 20, kern = new Grubenkern(),
        teile = new[]
        {
            G(Tor(), S("Erdrutsch", 42, 11, 1.3f, 1.8f, true), S("Takt 1", 16, 8, .8f, 1.2f, true)),
            K('R', 180, 15),
            G(S("Takt 2", 14, 7, .9f, 1.3f, true), S("Takt 3", 14, 8, 1.1f, 1.5f)),
            K('L', 180, 14),
            G(Whoops("Baggerwellen", 10, 9)),
            K('R', 90, 13),
            G(S("Roter Riese", 24, 14, 2.7f, 3f, true)),
            K('R', 90, 18),
            G(S("Kante", 16, 10, 1.5f, 2.4f, true), S("Takt 4", 15, 8, .9f, 1.4f)),
            K('R', 180, 17),
            G(S("Lehmflug", 20, 11, 1.6f, 2.1f, true)),
            K('L', 180, 14),
            G(S("Takt 5", 14, 7, .9f, 1.3f, true), S("Takt 6", 14, 8, 1.1f, 1.5f), S("Takt 7", 14, 8, .9f, 1.4f, true)),
            K('R', 90, 20),
            G(S("Grubensprung", 18, 13, 2.1f, 2.7f, true)),
            K('R', 90, 24),
            G(S("Raus hier", 16, 11, 1.6f, 2.1f, true)),
            Frei(32),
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
