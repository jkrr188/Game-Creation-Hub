using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Verlauf der Waldheide. Steht für sich, damit eine Änderung hier nur diese Szene neu baut (spiel.json, „szenen“)
public partial class Streckenplan
{
    /// Schmale Naturstrecke am Hang: Jede Kurve ist anders, zwischen zwei gleichen Aufgaben liegt immer etwas Neues.
    /// Zum Merken: der Step-up auf die Kuppe mit der hängenden Kurve danach, der Vollgas-Sprung ins Tal, die flache Haarnadel vor dem Waschbrett, das Sandloch, die Klippe.
    /// 'R' dreht gegen den Uhrzeiger, 'L' mit (von oben). Die Winkel sind so gesucht, dass sich die Runde fast von selbst schließt; den Rest verteilt Strecke.Schliessen auf die Geraden.
    /// Bewuchs.Lager und die Fotos brauchen „Zielsprung“, „Whip-Table“, „Waldsprung“, „Holeshot“, „Rhythmus 2“
    static Streckenplan Heide() => new()
    {
        frei = true, breite = 3.9f, auslauf = 15,
        teile = new[]
        {
            // 1. Aus dem Gatter in den Trichter, breite erste Kurve
            G(Tor(), S("Holeshot", 32, 11, 1.2f, 1.9f, true)).Breit(5.6f).Aus(36),
            K('R', 113, 22).Breit(5f).Wall(1.2f),
            // 2. Den Hang hinauf, oben hängt die Kurve nach außen, dann mit Vollgas wieder hinunter
            G(S("Bergsprung", 14, 11, 1.7f, 2.9f, true)).Hoch(6).Breit(4.4f),
            K('L', 40, 21).Haengt(),
            G(S("Vollgas-Sprung", 18, 14, 2.4f, 2.9f, true)).Hoch(-6).Breit(4.5f).Aus(23),
            K('R', 183, 12.5f).Wall(1.2f).Breit(4.6f),
            // 3. Rhythmus: Double, Triple, Table. Danach die flache Haarnadel in der Rille
            G(S("Rhythmus 1", 14, 7, 1f, 1.3f), Triple("Rhythmus 2", 8, 7, 1.1f, 1.5f), S("Rhythmus 3", 8, 7, .9f, 1.7f, true)).Aus(37),
            K('L', 123, 9).Flach(),
            G(Whoops("Waschbrett", 9, 10)),
            K('L', 77, 26),
            // 4. Table für die Whips, breit genug zum Überholen
            G(S("Whip-Table", 16, 12, 2.4f, voll: true)).Hoch(2).Breit(4.6f).Aus(24),
            K('R', 145, 14).Wall(1.1f).Breit(4.3f),
            // 5. Durch den Wald: hängende Kurve, tiefer Sand, Kante nach unten
            G(S("Waldsprung", 12, 9, 1.3f, 1.8f)).Hoch(3),
            K('R', 82, 24).Haengt(),
            G(Sand("Sandloch", 6, 34)).Hoch(-2),
            K('L', 150, 12).Wall(),
            G(S("Klippe", 18, 9, 1.3f, 2.2f, true)).Hoch(-4).Aus(19),
            K('R', 120, 14),
            G(Wellen("Waldrollen", 8, 5, 8.5f, .75f)),
            K('R', 38, 18).Flach(),
            G(S("Weitsprung", 13, 11, 1.6f, 2.1f, true)).Hoch(1).Aus(17),
            K('R', 69, 16).Wall(1.2f).Breit(4.5f),
            G(S("Zielsprung", 16, 12, 1.6f, 2.2f, true)).Breit(4.6f),
            Frei(30).Breit(5.6f),
        },
        rollen = new() { ["erster"] = "Holeshot", ["tisch"] = "Whip-Table", ["klippe"] = "Klippe", ["gross"] = "Vollgas-Sprung", ["wald"] = "Waldsprung", ["weit"] = "Weitsprung", ["ziel"] = "Zielsprung", ["wellen"] = "Waschbrett" },
    };
}
