using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Verlauf und Gelände des Waldkessels. Steht für sich, damit eine Änderung hier nur diese Szene neu baut (spiel.json, „szenen“)
public partial class Streckenplan
{
    /// Enduro-Cross im nassen Waldkessel, die schmalste und steilste der drei: bergauf Step-ups und die Rinne, oben der Baumwipfel-Table, unten Stämme, Steinfeld und Wurzelteppich.
    /// Alles Harte liegt gleich hinter einer engen Kurve, dort ist man langsam genug, und vor einer Kurve, damit danach kein Sprung auf Tempo wartet.
    /// Zum Merken: die Himmelsleiter (zwei Step-ups übereinander), das Steinfeld im Bachbett, die hängende Kurve am Kesselrand.
    /// 'L' dreht mit, 'R' gegen den Uhrzeiger (von oben). Den Rest der Runde schließt Strecke.Schliessen
    static Streckenplan Wald() => new()
    {
        frei = true, breite = 3.6f, bank = .5f, auslauf = 13, richtung = 90, lagerSeite = 1, lagerBei = 20, kern = new Waldkern(),
        teile = new[]
        {
            G(Tor(), S("Wurzelsprung", 32, 11, 1.3f, 1.8f, true)).Breit(5.4f).Aus(35),
            K('L', 90, 21).Breit(4.8f).Wall(1.2f),
            // Himmelsleiter
            G(S("Hochstand", 18, 10, 1.6f, 2.8f, true), S("Baumwipfel", 12, 12, 2.1f, 2.8f, true)).Hoch(9).Breit(4.2f).Aus(30),
            K('L', 88, 20).Haengt(),
            G(Wellen("Kesselwellen", 9, 4, 11, .7f)).Hoch(1),
            K('L', 181, 11).Wall(1.3f),
            G(Staemme("Windwurf", 4, 3, 9)).Hoch(2),
            K('R', 95, 11).Flach(),
            G(S("Farnhüpfer", 19, 8, 1.1f, 1.6f, true), S("Moosbuckel", 9, 7, 1f, 1.4f)).Hoch(-5).Aus(31),
            K('R', 176, 13).Wall(1.2f),
            // Bachbett
            G(Steine("Steinfeld", 5, 30)).Hoch(-3),
            K('L', 139, 9).Flach(),
            G(Sand("Moorgrund", 6, 24, .26f)),
            K('R', 103, 22),
            G(S("Schneise", 14, 12, 2f, 2.6f, true)).Breit(4.4f).Aus(23),
            K('L', 93, 12).Wall(1.2f).Breit(4f),
            G(Wurzeln("Wurzelteppich", 6, 28)).Hoch(-2),
            K('L', 48, 19).Haengt(),
            G(S("Kesselrand", 13, 10, 1.5f, 2.4f, true)).Hoch(2),
            K('L', 95, 24),
            G(S("Nebelflug", 14, 11, 1.6f, 2.1f, true)).Breit(4.4f),
            Frei(30).Breit(5.4f),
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
