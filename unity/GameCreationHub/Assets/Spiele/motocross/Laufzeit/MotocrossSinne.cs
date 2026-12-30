using UnityEngine;

/// Was der Boden mit den Sinnen macht: Federung und Rauheit werden einmal je Bild gemessen und gehen an Klang, Helm-Kamera und Controller.
/// Der Rechentest übersetzt diese Datei nicht mit, dann bleiben die Aufrufe aus Motocross.cs leer
public partial class Motocross
{
    // ---- Zum Nachstellen: Federgeschwindigkeit (m/s, vorn und hinten zusammen), die als volle Arbeit zählt, und wie schnell das abklingt (1/s) ----
    const float FEDER_VOLL = 2.2f, FEDER_AB = 11, RAU_AB = 3;
    /// Anteile der Vibration: rauer Boden, durchdrehendes Rad, Dreck vom Vordermann
    const float VIB_RAU = .38f, VIB_DREHT = .22f, VIB_HAGEL = .35f;

    float gabelAlt, daempferAlt, federt, rau;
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
        if (!dreck || dreck.Folien == folien) return;
        folien = dreck.Folien;
        klang.Ritsch();
    }

    /// tief = der schwere Motor im linken Griff (Schläge), hoch = der feine im rechten (Kribbeln). In der Luft ist es fast still: So spürt man den Flug
    partial void Fuehle(ref float tief, ref float hoch)
    {
        float dreht = b.boden ? Mathf.Clamp01(Dreck.Ueberdreht(b) / 8) : 0, hagel = dreck ? dreck.Hagel : 0;
        tief = Mathf.Clamp01(tief + VIB_RAU * rau * rau);
        hoch = Mathf.Clamp01(hoch + VIB_RAU * rau + VIB_DREHT * dreht + VIB_HAGEL * hagel + (b.boden ? 0 : .02f * b.gas));
    }
}
