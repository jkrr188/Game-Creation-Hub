using UnityEngine;

/// Abendlicht der Häuserkampf-Straße (Werte für die gemeinsame Stimmung)
public static class Licht
{
    public static void Pipeline() => Stimmung.Pipeline();
    public static void Baue(Transform w, Vector3 rotation, Color farbe) => Stimmung.Baue(w, Materialien.Aus, new() { sonne = rotation, farbe = Color.Lerp(farbe, new Color(1, .74f, .48f), .5f), schattenlicht = 1.6f });
    public static void Sonde(Transform w, Vector3 p, Vector3 g) => Stimmung.Sonde(w, p, g);
}
