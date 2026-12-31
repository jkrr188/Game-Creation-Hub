using UnityEngine;

/// Was der Boden mit den Sinnen macht: Federung und Rauheit werden einmal je Bild gemessen und gehen an Klang, Helm-Kamera und Controller.
/// Der Rechentest übersetzt diese Datei nicht mit, dann bleiben die Aufrufe aus Motocross.cs leer
public partial class Motocross
{
    // ---- Zum Nachstellen: Federgeschwindigkeit (m/s, vorn und hinten zusammen), die als volle Arbeit zählt, und wie schnell das abklingt (1/s) ----
    const float FEDER_VOLL = 2.2f, FEDER_AB = 11, RAU_AB = 3;
    /// Anteil der Vibration: Dreck vom Vordermann. Boden, Federung und durchdrehendes Rad kommen aus Fahrwerk.handTief/handFein
    const float VIB_HAGEL = .35f;
    /// Damit man es auseinanderhält: Der Boden klopft höchstens so stark, nur die Landung schlägt voll zu und übertönt kurz alles Feine.
    /// Der Begrenzer rattert im rechten Griff im Takt des Klangs (Schläge je Sekunde, Stärke)
    const float VIB_BODEN = .6f, VIB_LANDUNG = 1.7f, BEGRENZER_TAKT = 11.3f, BEGRENZER_STARK = .55f;
    /// Atem: so schnell kommt der Fahrer außer Puste und wieder zu sich (Sekunden)
    const float PUSTE_REIN = 14, PUSTE_RAUS = 22;

    float gabelAlt, daempferAlt, federt, rau, puste = .3f;
    int folien;

    partial void SinneBild(float dt)
    {
        if (dt <= 0) return;
        // Weg der Federung aufsummiert und abklingend: ergibt eine Geschwindigkeit, die nicht davon abhängt, wie viele Rechenschritte in ein Bild fallen
        float weg = Mathf.Abs(b.gabel - gabelAlt) + Mathf.Abs(b.daempfer - daempferAlt);
        (gabelAlt, daempferAlt) = (b.gabel, b.daempfer);
        federt = federt * Mathf.Exp(-dt * FEDER_AB) + weg * FEDER_AB;
        float arbeit = Mathf.Clamp01(federt / FEDER_VOLL);
        rau = Mathf.Lerp(rau, b.boden ? arbeit : 0, 1 - Mathf.Exp(-dt * RAU_AB));
        bool nahe = b.y - T.Sicht(b.x, b.z) < 2;

        kam.helm.drehzahl = b.drehzahl;
        kam.helm.rau = rau;
        klang.federn = arbeit;
        klang.rau = rau;
        klang.nass = nahe && relief != null ? relief.Nass(b.x, b.z) : 0;
        klang.wald = umgebung.Waldig;
        klang.hagel = dreck ? dreck.Hagel : 0;
        float muehe = Mathf.Clamp01(.2f + Mathf.Abs(b.tempo) / 60 + rau * .5f + Mathf.Abs(b.kipp) * .3f);
        puste = Mathf.Lerp(puste, muehe, 1 - Mathf.Exp(-dt / (muehe > puste ? PUSTE_REIN : PUSTE_RAUS)));
        klang.atem = puste * Mathf.Min(1, werte.effekte / .6f);
        if (!dreck || dreck.Folien == folien) return;
        folien = dreck.Folien;
        klang.Ritsch();
    }

    /// tief = der schwere Motor im linken Griff (Schläge), hoch = der feine im rechten (Kribbeln). In der Luft ist es fast still: So spürt man den Flug
    partial void Fuehle(ref float tief, ref float hoch)
    {
        tief = Mathf.Clamp01(Mathf.Max(ruettel * VIB_LANDUNG, (tief - ruettel) * VIB_BODEN)); // gemessen: Boden bis .47, Landung im Mittel .77
        hoch = Mathf.Clamp01(hoch + VIB_HAGEL * (dreck ? dreck.Hagel : 0));
        if (bike.motor != MotorArt.Elektro && b.boden && b.drehzahl > .985f && b.gas > .7f)
            hoch = Mathf.Repeat(Time.time * BEGRENZER_TAKT, 1) < .5f ? Mathf.Max(hoch, BEGRENZER_STARK) : hoch * .2f;
        hoch *= 1 - .8f * Mathf.InverseLerp(.35f, .8f, ruettel);
    }
}
