using Mx;
using UnityEngine;

/// Das Auge fährt mit: Die Kamera hört auf Landung, Abdruck und Schwung des Spielers. Gegner und Geist haben ihr eigenes Fahrwerk, sie lösen hier nichts aus.
/// Dazu die seltene Zeitdehnung im freien Fahren
public partial class Motocross
{
    // ---- Zum Nachstellen ----
    /// Zeitdehnung erst ab so großem Whip (Bogenmaß, 1,1 = 63°) oder nach einem so guten Abdruck (Güte) mit so langem Flug (Sekunden)
    const float GROSSER_WHIP = 1.1f, GUTER_ABDRUCK = .8f, LANGER_FLUG = 1.7f;
    readonly Zeitdehnung dehnung = new();
    float gutAb, flugzeit;

    partial void AugeAn()
    {
        b.Landung += s =>
        {
            kam.Landung(s.aufprall, s.note / 2f);
            gutAb = 0;
        };
        b.Moment += (art, guete) =>
        {
            if (art != "abdruck") return;
            kam.Abdruck(guete);
            gutAb = guete;
        };
    }

    partial void Auge(ref float dt)
    {
        kam.kick = b.kick;
        // Nur der Takt der festen Rechenschritte wird gedehnt, jeder Schritt selbst bleibt gleich: Physik, Geist und Zeiten rechnen genau wie sonst
        flugzeit = b.boden ? 0 : flugzeit + dt;
        if (flugzeit > .25f && kam.FlugRest > .45f && DarfDehnen)
        {
            bool weit = gutAb >= GUTER_ABDRUCK && flugzeit + kam.FlugRest > LANGER_FLUG && b.vy < 1; // oben, wo es schwebt
            if ((weit || Mathf.Abs(bild.whip) > GROSSER_WHIP) && dehnung.Los()) gutAb = 0;
        }
        dt *= dehnung.Faktor(dt);
    }
    bool DarfDehnen => Einstellungen.Zeitlupe.An && T.frei && !probe && bot == null && !vorfuehren && rennen.lauf.modus == Modus.Frei && feld == null && park?.lauf == null && b.sturz <= 0;
}
