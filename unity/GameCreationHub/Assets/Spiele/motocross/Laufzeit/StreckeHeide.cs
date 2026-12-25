using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Verlauf der Waldheide. Steht für sich, damit eine Änderung hier nur diese Szene neu baut (spiel.json, „szenen“)
public partial class Streckenplan
{
    /// Rampen sind lang und flach, weil man sie mit 90 bis 125 km/h trifft: steiler hieße nur höher und länger in der Luft
    static Streckenplan Heide() => new()
    {
        achsen = true,
        teile = new[]
        {
            G(Tor(), S("Holeshot", 54, 15, 2, voll: true)),
            K('R', 90, 27),
            G(S("Bergsprung", 40, 13, 1.9f, 3.2f, true), S("Klippe", 38, 13, 2, 2.6f, true)),
            K('R', 172, 23),
            G(new Hindernis { art = "wellen", name = "Waschbrett", anlauf = 22, n = 9, welle = 3.2f, h = .5f }, S("Whip-Table", 30, 12, 2.4f, voll: true)),
            K('L', 164, 25),
            G(S("Rhythmus 1", 30, 10, 1.4f, 2, true), S("Rhythmus 2", 24, 10, 1.2f, 2, true), S("Rhythmus 3", 24, 10, 1.2f, 2, true)),
            K('R', 82, 34),
            G(S("Waldsprung", 30, 11, 1.7f, 2.2f, true), S("Talsprung", 26, 11, 1.4f, 2.2f)),
            K('R', 90, 27),
            G(S("Vollgas-Sprung", 66, 16, 2.8f, 3, true)),
            K('R', 30, 56), Frei(10), K('L', 60, 56), Frei(10), K('R', 30, 56),
            Frei(52), K('R', 90, 28),
            G(S("Weitsprung", 28, 14, 2f, 2.7f), S("Zielsprung", 25, 13, 1.8f, 2.4f, true)),
        },
        rollen = new() { ["erster"] = "Holeshot", ["tisch"] = "Whip-Table", ["klippe"] = "Klippe", ["gross"] = "Vollgas-Sprung", ["wald"] = "Waldsprung", ["weit"] = "Weitsprung", ["ziel"] = "Zielsprung", ["wellen"] = "Waschbrett" },
    };
}
