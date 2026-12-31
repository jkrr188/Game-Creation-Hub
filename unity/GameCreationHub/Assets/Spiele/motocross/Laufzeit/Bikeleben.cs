using System;
using UnityEngine;

/// Was sich am Bike bewegt, außer Rädern, Gabel und Schwinge (Motorrad.cs): Hebel, Gasgriff, Pedale, Federbein mit Umlenkung und die Kette.
/// Nur die nahe Stufe hat eigene Netze dafür. Gefüllt von Editor/MotocrossFuhrpark.cs, Drehpunkte und Achsen kommen aus Bike/bike.glb (teile.py)
public class Bikeleben : MonoBehaviour
{
    /// Namen stehen so auch im Modell
    public enum Regung { Bremshebel, Kupplungshebel, Gasgriff, Schalthebel, Fussbremse, Feder, Federfuss, Umlenkung }
    /// ort und achse im Raum des Motorrads. Feder: achse = vom unteren zum oberen Teller, so lang wie die Feder. Umlenkung: vom Lager an der Schwinge zum unteren Auge des Federbeins
    [Serializable] public class Teil { public Regung was; public Transform t; public Renderer r; public Vector3 ort, achse; }
    /// Die Kette in drei Takten: Nach zwei Gliedern sieht sie wieder gleich aus
    [Serializable] public class Kette { public MeshFilter f; public Renderer r; public Mesh[] takte; public int zaehne; }

    /// Ausschlag in Grad
    const float HEBEL = 11, GAS = 48, SCHALTEN = 13, TRITT = 9;
    /// Weg des Federbeins je Meter Weg am Hinterrad · so lange tritt der Fuß auf den Schalthebel (s) · wie schnell die Finger ziehen
    const float HUB = .32f, SCHALTZEIT = .17f, FINGER = 16;

    public Teil[] teile = new Teil[0];
    public Kette[] ketten = new Kette[0];

    float brems, kuppel, gas, schaltUhr;
    int gang, hoch;

    /// So weit ist der Hebel gezogen, 0…1 (s: rechts +1 = Bremse, links −1 = Kupplung)
    public float Zug(int s) => s > 0 ? brems : kuppel;

    /// Ein Punkt auf dem ruhenden Hebel wandert mit ihm mit (Raum des Motorrads, Lenker geradeaus)
    public Vector3 AmHebel(int s, Vector3 p)
    {
        var was = s > 0 ? Regung.Bremshebel : Regung.Kupplungshebel;
        foreach (var x in teile)
            if (x.was == was) return x.ort + Quaternion.AngleAxis(Zug(s) * HEBEL, x.achse) * (p - x.ort);
        return p;
    }

    public void Zeige(Lage l, Quaternion schwinge, float rollen, float dt)
    {
        float k = 1 - Mathf.Exp(-FINGER * dt);
        brems += (Mathf.Clamp01(l.brems) - brems) * k;
        kuppel += (Kuppelt(l) - kuppel) * k;
        gas += ((l.sturz ? 0 : Mathf.Clamp01(l.gas)) - gas) * k;
        if (l.gang != gang)
        {
            if (gang > 0 && l.gang > 0) (schaltUhr, hoch) = (SCHALTZEIT, l.gang > gang ? 1 : -1);
            gang = l.gang;
        }
        schaltUhr = Mathf.Max(0, schaltUhr - dt);
        float tritt = -hoch * Mathf.Sin(Mathf.PI * schaltUhr / SCHALTZEIT), hub = HUB * l.daempfer;
        var fuss = Vector3.zero;
        foreach (var x in teile)
        {
            if (!x.r || !x.r.gameObject.activeSelf) continue;
            switch (x.was)
            {
                case Regung.Bremshebel: Drehe(x, brems * HEBEL); break;
                case Regung.Kupplungshebel: Drehe(x, kuppel * HEBEL); break;
                case Regung.Gasgriff: Drehe(x, gas * GAS); break;
                case Regung.Schalthebel: Drehe(x, tritt * SCHALTEN); break;
                case Regung.Fussbremse: Drehe(x, brems * TRITT); break;
                case Regung.Feder: x.t.localScale = new(1, 1 - hub / x.achse.magnitude, 1); break;
                case Regung.Federfuss:
                    fuss = x.achse.normalized * hub;
                    x.t.localPosition = x.ort + fuss;
                    break;
                case Regung.Umlenkung:
                    // Das Lager wandert mit der Schwinge, das andere Ende hält am Fuß des Federbeins
                    var ziel = Quaternion.Inverse(schwinge) * (x.ort + x.achse + fuss - Motorrad.SCHWINGE) + Motorrad.SCHWINGE - x.ort;
                    x.t.localRotation = Quaternion.FromToRotation(x.achse, ziel);
                    break;
            }
        }
        foreach (var x in ketten)
        {
            if (!x.r || !x.r.gameObject.activeSelf || x.takte.Length == 0) continue;
            int i = (int)(Mathf.Repeat(rollen / 720 * x.zaehne, 1) * x.takte.Length) % x.takte.Length;
            if (x.f.sharedMesh != x.takte[i]) x.f.sharedMesh = x.takte[i];
        }
    }
    static void Drehe(Teil x, float grad) => x.t.localRotation = Quaternion.AngleAxis(grad, x.achse);

    /// Kupplung: was der Spieler zieht, sonst beim Anfahren und am Kurvenausgang wie ein echter Fahrer
    static float Kuppelt(Lage l)
    {
        if (l.sturz) return 0;
        float v = Mathf.Abs(l.tempo), anfahren = Mathf.InverseLerp(5, 1.5f, v) * .8f;
        float ausgang = l.luft ? 0 : Mathf.InverseLerp(.25f, .6f, Mathf.Abs(l.kipp)) * Mathf.Clamp01(l.gas) * Mathf.InverseLerp(14, 9, v) * .7f;
        return Mathf.Max(Mathf.Clamp01(l.kupplung), anfahren, ausgang);
    }
}
