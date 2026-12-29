using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Verlauf und Gelände des Waldkessels. Steht für sich, damit eine Änderung hier nur diese Szene neu baut (spiel.json, „szenen“)
public partial class Streckenplan
{
    /// Enduro-Cross im nassen Waldkessel: bergauf zwei Step-ups und der große Tisch, dann Stämme, Steinfeld und Wurzelteppich. Alles Harte liegt gleich hinter einer engen Kurve,
    /// dort ist man langsam genug, und vor einer Kurve, damit danach kein Sprung auf Tempo wartet. 'L' dreht hier mit, 'R' gegen den Uhrzeiger (von oben).
    /// Die Runde schließt sich über Steinfeld und Wurzelteppich, die Schneise und das freie Stück vor dem Start
    static Streckenplan Wald() => new()
    {
        achsen = true, breite = 4.8f, bank = .5f, auslauf = 17, richtung = 90, lagerSeite = 1, lagerBei = 20, kern = new Waldkern(),
        teile = new[]
        {
            G(Tor(), S("Wurzelsprung", 42, 12, 1.5f, 2.4f, true)),
            K('L', 90, 28),
            G(S("Hochstand", 15, 11, 1.6f, 2.8f, true), S("Baumwipfel", 18, 14, 2.4f, 2.8f, true)),
            K('L', 180, 15),
            G(Staemme("Windwurf", 6, 3, 9)),
            K('R', 90, 14),
            G(S("Farnhüpfer", 14, 9, 1.2f, 1.7f, true), S("Moosbuckel", 14, 8, 1f, 1.5f)),
            K('R', 90, 18),
            G(Steine("Steinfeld", 6, 26)),
            K('L', 180, 16),
            G(Wellen("Kesselwellen", 14, 5, 13, .6f)),
            K('R', 90, 22),
            G(S("Schneise", 18, 13, 2.1f, 2.7f, true)),
            K('L', 90, 20),
            G(Wurzeln("Wurzelteppich", 8, 30)),
            K('L', 90, 20),
            G(S("Kesselrand", 15, 10, 1.5f, 2.4f, true), S("Nebelflug", 16, 11, 1.6f, 2.1f, true)),
            Frei(24),
        },
        rollen = new() { ["erster"] = "Wurzelsprung", ["tisch"] = "Baumwipfel", ["klippe"] = "Hochstand", ["gross"] = "Schneise", ["wald"] = "Farnhüpfer", ["weit"] = "Kesselrand", ["ziel"] = "Nebelflug", ["wellen"] = "Kesselwellen" },
    };
}

/// Waldkessel: Der Boden steigt nach Osten an, ringsum stehen runde bewaldete Hänge, dazwischen Buckel und Senken
public class Waldkern : Gelaendekern
{
    public override float Grund(float x, float z)
    {
        float h = Strecke.BODEN + 4 + (x - cx) * .042f + (z - cz) * .012f + 3.4f * Mathf.Sin(x * .0205f + 2.1f) * Mathf.Cos(z * .0175f + .9f) + 1.5f * Mathf.Sin((x + z) * .029f + 1);
        float d = Huelle(x, z) - 10; if (d > 0) h += (15 + 7 * Mathf.Sin(x * .028f + z * .021f)) * Weich(0, 85, d) + d * .10f; return h;
    }
    public override float Huegel(float x, float z) => 2.6f * Bewuchs.Rausch(x * .035f, z * .035f, 231) + .9f * Bewuchs.Rausch(x * .13f, z * .13f, 232);
}
