using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Verlauf und Gelände des Waldkessels. Steht für sich, damit eine Änderung hier nur diese Szene neu baut (spiel.json, „szenen“)
public partial class Streckenplan
{
    /// Nasser Waldkessel: bergauf mit zwei Step-ups, weite Linkskehre, schräg zurück, viele Wellen quer durch den Grund, bergab der große Sprung
    static Streckenplan Wald() => new()
    {
        breite = 6.5f, bank = .5f, auslauf = 28, richtung = 90, lagerSeite = 1, lagerBei = 118, kern = new Waldkern(),
        teile = new[]
        {
            P("lang", 0, Tor(), S("Wurzelsprung", 44, 13, 1.8f, 2.8f, true), S("Hochstand", 26, 14, 2.2f, 3.6f, true), Wellen("Wurzelwellen", 18, 3, 14, .6f)),
            K('L', 150, 27),
            P("schraeg", 0, S("Schneise", 40, 13, 2.2f, 2.7f, true)),
            K('R', 90, 27),
            P("quer", 0, S("Windwurf", 32, 12, 1.8f, 2.4f, true), Wellen("Kesselwellen", 18, 9, 14, .62f)),
            K('L', 120, 27),
            P("lang", 1, S("Baumwipfel", 30, 16, 2.8f, 3.4f, true), S("Farnhüpfer", 22, 11, 1.4f, 2f, true), S("Moosbuckel", 20, 10, 1.2f, 1.8f, true)),
            K('L', 150, 27),
            P("schraeg", 1, S("Kesselrand", 40, 13, 2f, 3f, true)),
            K('R', 90, 27),
            P("quer", 1, S("Nebelflug", 24, 12, 1.8f, 2.4f, true), S("Lichtung", 22, 10, 1.3f, 1.8f, true), Wellen("Hohlweg", 14, 2, 14, .6f)),
            K('L', 120, 27),
            Frei(40, "lang", 0),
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
