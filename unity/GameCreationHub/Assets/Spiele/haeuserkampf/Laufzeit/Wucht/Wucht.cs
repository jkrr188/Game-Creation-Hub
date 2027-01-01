using Kampf;
using UnityEngine;
using Brett = Kampf.Lage; // Motocross hat eine eigene Klasse „Lage“

/// Gewicht der Gewalt im Häuserkampf: startet die Bausteine und gibt ihnen die gemeinsamen Verweise. Jeder Baustein hört selbst auf Lage und Leid
public class Wucht : MonoBehaviour
{
    public Kaempfer kaempfer;
    public Camera kamera;
    public Einsatz einsatz;
    public Bewaffnung waffen;
    /// Prüflauf, Bilder oder Messung: keine Zeitlupe, kein Blocken, nichts was vom Zufall der Zeit abhängt
    public bool pruefung;

    public static Wucht Baue(GameObject o, Kaempfer k, Camera c, Einsatz e, Bewaffnung w, bool pruefung)
    {
        var x = o.AddComponent<Wucht>();
        x.kaempfer = k; x.kamera = c; x.einsatz = e; x.waffen = w; x.pruefung = pruefung;
        foreach (var t in new WuchtTeil[] { o.AddComponent<Blut>(), o.AddComponent<Stimmen>(), o.AddComponent<Psyche>(), o.AddComponent<Menschen>(), o.AddComponent<Waffenwucht>() }) { t.wucht = x; t.Beginne(); }
        return x;
    }
}

/// Ein Baustein. Beginne läuft einmal je Szene, wenn alle Verweise stehen; Ereignisse in OnDestroy wieder abmelden
public abstract class WuchtTeil : MonoBehaviour
{
    [System.NonSerialized] public Wucht wucht;
    public abstract void Beginne();
}
