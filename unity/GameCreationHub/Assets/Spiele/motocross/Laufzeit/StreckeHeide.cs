using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Verlauf der Waldheide. Steht für sich, damit eine Änderung hier nur diese Szene neu baut (spiel.json, „szenen“)
public partial class Streckenplan
{
    /// Rampen sind lang und flach, weil man sie mit 80 bis 120 km/h trifft: steiler hieße nur höher und länger in der Luft.
    /// Drei Teile: schneller Hang · enge Kehren mit Tisch und Whoops · Waldstück mit Doppelsprüngen. 'R' dreht hier gegen, 'L' mit dem Uhrzeiger (von oben).
    /// Die Runde schließt sich über das Waschbrett (West), den Weitsprung (Ost), den Waldsprung (Süd) und das freie Stück vor dem Start (Nord)
    static Streckenplan Heide() => new()
    {
        achsen = true, breite = 4.8f, auslauf = 18,
        teile = new[]
        {
            // 1. Schneller Hang
            G(Tor(), S("Holeshot", 40, 12, 1.4f, 1.9f, true)),
            K('R', 90, 24),
            G(S("Bergsprung", 18, 12, 1.8f, 3f, true), S("Vollgas-Sprung", 20, 15, 2.6f, 3f, true)),
            // 2. Enge Kehren
            K('R', 180, 16),
            G(S("Whip-Table", 16, 12, 2.4f, voll: true)),
            K('L', 180, 13),
            G(Whoops("Waschbrett", 8, 11)),
            K('R', 90, 20),
            // 3. Waldstück: Doppelsprünge mit Mulde, dazwischen ein Zacken nach Südwesten
            G(S("Waldsprung", 16, 10, 1.4f, 1.9f)),
            K('R', 45, 24),
            G(S("Rhythmus 1", 14, 9, 1.2f, 1.6f)),
            K('R', 45, 24),
            G(S("Rhythmus 2", 14, 9, 1.2f, 1.6f)),
            K('L', 135, 15),
            G(S("Klippe", 14, 10, 1.3f, 2f, true)),
            K('R', 135, 16),
            G(S("Weitsprung", 14, 11, 1.6f, 2.1f, true)),
            K('R', 90, 20),
            G(S("Talsprung", 15, 10, 1.3f, 1.9f), S("Zielsprung", 16, 12, 1.6f, 2.2f, true)),
            Frei(24),
        },
        rollen = new() { ["erster"] = "Holeshot", ["tisch"] = "Whip-Table", ["klippe"] = "Klippe", ["gross"] = "Vollgas-Sprung", ["wald"] = "Waldsprung", ["weit"] = "Weitsprung", ["ziel"] = "Zielsprung", ["wellen"] = "Waschbrett" },
    };
}
