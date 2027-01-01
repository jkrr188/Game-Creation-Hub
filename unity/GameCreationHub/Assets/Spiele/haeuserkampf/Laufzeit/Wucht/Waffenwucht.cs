using Kampf;

/// Härte des Schusses für den Spieler. Verbindet nur: Die Arbeit macht WaffenwuchtSpiel, das ohne Wucht und Leid auskommt
public class Waffenwucht : WuchtTeil
{
    WaffenwuchtSpiel spiel;

    public override void Beginne()
    {
        spiel = WaffenwuchtSpiel.Baue(gameObject, wucht.kaempfer, wucht.kamera);
        spiel.kaempft = g => g.Kampffaehig;
        Leid.Gewechselt += Gewechselt;
    }
    void OnDestroy() => Leid.Gewechselt -= Gewechselt;
    void Gewechselt(Gegner g, Leidstand s, Treffer t) { if (s >= Leidstand.AmBoden && spiel) spiel.GegnerAus(); }
}
