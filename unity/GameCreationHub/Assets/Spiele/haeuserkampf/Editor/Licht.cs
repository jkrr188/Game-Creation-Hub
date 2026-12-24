using UnityEngine;

/// Abendlicht der Häuserkampf-Straße (Werte für die gemeinsame Stimmung) und die Kamera zum Herumlaufen
public static class Licht
{
    public static void Pipeline() => Stimmung.Pipeline();
    public static void Baue(Transform w, Vector3 rotation, Color farbe) => Stimmung.Baue(w, Materialien.Aus, new() { sonne = rotation, farbe = Color.Lerp(farbe, new Color(1, .74f, .48f), .5f) });
    public static void Sonde(Transform w, Vector3 p, Vector3 g) => Stimmung.Sonde(w, p, g);
    public static void Kamera(Transform w, Vector3 ort, float yaw)
    {
        var s = new GameObject("Spieler"); s.transform.SetParent(w); s.transform.SetPositionAndRotation(ort + Vector3.up * .1f, Quaternion.Euler(0, yaw, 0)); var k = s.AddComponent<CharacterController>(); k.height = 1.8f; k.radius = .32f; k.center = new(0, .9f, 0); k.stepOffset = .35f;
        var o = new GameObject("Kamera") { tag = "MainCamera" }; o.transform.SetParent(s.transform, false); o.transform.localPosition = new(0, 1.7f, 0); var c = o.AddComponent<Camera>(); c.fieldOfView = 60; c.nearClipPlane = .06f; c.farClipPlane = 1200; o.AddComponent<AudioListener>(); s.AddComponent<Rundgang>().kopf = o.transform;
        Stimmung.Kamera(o);
    }
}
