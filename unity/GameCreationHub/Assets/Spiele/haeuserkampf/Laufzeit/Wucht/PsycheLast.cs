using System;

/// Rechnet die innere Last: Jeder Tod legt etwas drauf, ein Teil davon geht nie wieder weg. Ohne Unity, damit es sich prüfen lässt
public sealed class PsycheLast
{
    /// So lange dauert es, bis von dem, was vergeht, noch ein Drittel da ist (s)
    const float VERGEHT = 140, RUHE = 16;
    /// Anteil jedes Todes, der bleibt
    const float BLEIBT = .45f;
    public float Wert { get; private set; }
    /// Was nicht mehr vergeht
    public float Sockel { get; private set; }
    /// Wie aufgewühlt gerade (0…1), klingt in Sekunden ab: Atem und Herz hört man nur, wenn etwas war
    public float Erregung { get; private set; }

    public PsycheLast(float mitgebracht = 0) => Wert = Sockel = Klemm(mitgebracht);

    /// Gewicht eines Todes. meter = Abstand, amBoden / ergeben = Zustand davor, direkt = durch einen Schuss statt später verblutet
    public static float Gewicht(float meter, bool kopf, bool amBoden, bool ergeben, bool direkt, bool vomSpieler)
    {
        float nah = Klemm(1 - (meter - 3) / 15);
        if (!vomSpieler) return .008f * Klemm(1 - meter / 25);
        float g = .022f + .035f * nah;
        if (direkt && kopf) g += .012f + .022f * nah;
        // Wehrlose: Das vergisst man nicht
        if (direkt && ergeben) g += .16f;
        else if (direkt && amBoden) g += .085f;
        return g;
    }
    public void Dazu(float gewicht)
    {
        // Je voller, desto weniger kommt dazu: nie ganz bei 1, auch nach sechzig Toten
        float vorher = Wert;
        Wert += (1 - Wert) * gewicht;
        Sockel = Math.Min(Wert, Sockel + (Wert - vorher) * BLEIBT);
        Errege(Klemm(.25f + gewicht * 5));
    }
    public void Errege(float wieviel) => Erregung = Math.Max(Erregung, Klemm(wieviel));
    public void Schritt(float dt)
    {
        Wert = Sockel + (Wert - Sockel) * (float)Math.Exp(-dt / VERGEHT);
        Erregung *= (float)Math.Exp(-dt / RUHE);
    }
    public void Setze(float wert, float erregung) { Wert = Sockel = Klemm(wert); Erregung = Klemm(erregung); }
    static float Klemm(float x) => x < 0 ? 0 : x > 1 ? 1 : x;
}
