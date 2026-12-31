using UnityEngine;

/// Schlamm auf Motorrad und Fahrer wächst mit der gefahrenen Strecke. Ein Wert je Material (Schwelle der Höhenkarte in der Erdschicht), kein Bild wird gemalt.
/// Gefüllt von Editor/MotocrossSchlamm.cs. Alle Motorräder teilen sich die Stoffe, deshalb rechnet nur eines
public class Schlamm : MonoBehaviour
{
    /// Schwelle: 1 = blank, kleiner = mehr Schlamm. Beim Start liegt nur Staub, voll ist es nach langer Fahrt (unter 0,5 verschwinden Farben und Nummern).
    /// weg = nach so vielen Metern sind zwei Drittel erreicht
    public const float SAUBER = .90f;
    const float VOLL = .56f, WEG = 1600;
    /// Kleinere Änderungen gehen nicht an die Grafikkarte
    const float STUFE = .006f;
    static readonly int SCHWELLE = Shader.PropertyToID("_HeightCenter1");

    public Material[] stoffe;
    static Schlamm fuehrt;
    float weg, gesetzt = -1;

    float Schwelle => Mathf.Lerp(SAUBER, VOLL, 1 - Mathf.Exp(-weg / WEG));

    public void Fahre(float tempo, bool luft, float dt)
    {
        if (!fuehrt) fuehrt = this;
        if (fuehrt != this || stoffe == null) return;
        if (!luft) weg += Mathf.Abs(tempo) * dt;
        float m = Schwelle;
        if (Mathf.Abs(m - gesetzt) < STUFE) return;
        gesetzt = m;
        foreach (var x in stoffe) Setze(x, m);
    }
    /// Im Editor sind das die Dateien selbst: sauber zurücklassen
    void OnDestroy()
    {
        if (fuehrt != this) return;
        fuehrt = null;
        foreach (var x in stoffe) Setze(x, SAUBER);
    }
    static void Setze(Material x, float m)
    {
        if (x) x.SetFloat(SCHWELLE, m);
    }
}
