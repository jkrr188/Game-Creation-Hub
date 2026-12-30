using UnityEngine;

/// Schlamm auf Motorrad und Fahrer wächst mit der gefahrenen Strecke. Ein Wert je Material (Deckkraft der zweiten Schicht), kein Bild wird gemalt.
/// Gefüllt von Editor/MotocrossSchlamm.cs. Alle Motorräder teilen sich die Stoffe, deshalb rechnet nur eines
public class Schlamm : MonoBehaviour
{
    /// sauber = beim Start, voll = nach langer Fahrt (über 0,6 verschwinden Farben und Nummern), weg = nach so vielen Metern sind zwei Drittel erreicht
    const float SAUBER = .12f, VOLL = .50f, WEG = 1600;
    /// Kleinere Änderungen gehen nicht an die Grafikkarte
    const float STUFE = .006f;
    static readonly int FARBE = Shader.PropertyToID("_BaseColor1");

    public Material[] stoffe;
    static Schlamm fuehrt;
    float weg, gesetzt = -1;

    public float Menge => Mathf.Lerp(SAUBER, VOLL, 1 - Mathf.Exp(-weg / WEG));

    public void Fahre(float tempo, bool luft, float dt)
    {
        if (!fuehrt) fuehrt = this;
        if (fuehrt != this || stoffe == null) return;
        if (!luft) weg += Mathf.Abs(tempo) * dt;
        float m = Menge;
        if (Mathf.Abs(m - gesetzt) < STUFE) return;
        gesetzt = m;
        foreach (var x in stoffe) Setze(x, m);
    }
    /// Im Editor sind das die Dateien selbst: sauber zurücklassen
    void OnDestroy()
    {
        if (fuehrt != this) return;
        fuehrt = null;
        foreach (var x in stoffe) Setze(x, 0);
    }
    static void Setze(Material x, float m)
    {
        if (!x) return;
        var c = x.GetColor(FARBE);
        c.a = m;
        x.SetColor(FARBE, c);
    }
}
