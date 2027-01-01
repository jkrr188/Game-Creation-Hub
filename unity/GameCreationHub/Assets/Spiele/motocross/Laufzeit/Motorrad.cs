using UnityEngine;

/// Lage des Motorrads zwischen zwei Physik-Schritten
public struct Lage
{
    public Vector3 ort, fahrer; public float yaw, neig, kipp, heben, gabel, daempfer, lenk, schlupf, tempo, gas, brems, gewicht, trick, seite, whip, rueck, fahrerRoll, last, sturzRest; public bool luft, sturz;
    /// Haltung des Fahrers und Schlingern, Bedeutung wie in Fahrwerk. Alles 0 = ruhige Fahrt ohne eigene Gewichtsverlagerung
    public float ducken, gewichtQuer, wackeln, wackelPhase, enge; public int sturzArt;
    /// Schwung nach einem gelungenen Moment 0…1 (Fahrwerk.kick): reißt den Fahrer nach hinten
    public float kick;
    public static Lage Von(Fahrwerk b) => new() { sturzRest = b.sturz, ort = new(b.x, b.y, b.z), fahrer = b.fahrerOrt, yaw = b.yaw, neig = b.neig, kipp = b.kipp, heben = b.heben, gabel = b.gabel, daempfer = b.daempfer, lenk = b.lenk, schlupf = b.schlupf, tempo = b.tempo, gas = b.gas, brems = b.brems, gewicht = b.gewicht, trick = b.trick, seite = b.seite, whip = b.Whip, rueck = b.rueck, fahrerRoll = b.fahrerRoll, last = b.last, luft = !b.boden, sturz = b.sturz > 0, ducken = b.ducken, gewichtQuer = b.gewichtQuer, wackeln = b.wackeln, wackelPhase = b.wackelPhase, enge = b.enge, sturzArt = b.sturzArt, drehV = b.radV.drehzahl, drehH = b.radH.drehzahl, raeder = true, kupplung = 1 - b.griff, gang = b.gang, kick = b.kick };
    /// Eigene Drehzahl je Rad in rad/s (+ = vorwärts). raeder = false: Die Physik kennt keine eigenen Räder, dann folgt das Rad dem Tempo
    public float drehV, drehH; public bool raeder;
    /// Kupplung 0…1 gezogen und eingelegter Gang (0 = unbekannt, etwa beim Geist)
    public float kupplung; public int gang;
    static float W(float a, float b, float t) => a + Mathf.DeltaAngle(a * Mathf.Rad2Deg, b * Mathf.Rad2Deg) * Mathf.Deg2Rad * t;
    public static Lage Zwischen(Lage a, Lage b, float t)
    {
        if ((a.ort - b.ort).sqrMagnitude > 9) return b; var r = b; r.ort = Vector3.Lerp(a.ort, b.ort, t); r.fahrer = Vector3.Lerp(a.fahrer, b.fahrer, t); r.yaw = W(a.yaw, b.yaw, t); r.neig = W(a.neig, b.neig, t); r.kipp = W(a.kipp, b.kipp, t); r.heben = Mathf.Lerp(a.heben, b.heben, t); r.gabel = Mathf.Lerp(a.gabel, b.gabel, t); r.daempfer = Mathf.Lerp(a.daempfer, b.daempfer, t); r.lenk = Mathf.Lerp(a.lenk, b.lenk, t); r.whip = Mathf.Lerp(a.whip, b.whip, t);
        r.gewicht = Mathf.Lerp(a.gewicht, b.gewicht, t); r.ducken = Mathf.Lerp(a.ducken, b.ducken, t); r.gewichtQuer = Mathf.Lerp(a.gewichtQuer, b.gewichtQuer, t); r.wackeln = Mathf.Lerp(a.wackeln, b.wackeln, t); r.wackelPhase = W(a.wackelPhase, b.wackelPhase, t); r.enge = Mathf.Lerp(a.enge, b.enge, t); r.drehV = Mathf.Lerp(a.drehV, b.drehV, t); r.drehH = Mathf.Lerp(a.drehH, b.drehH, t); r.kick = Mathf.Lerp(a.kick, b.kick, t);
        if (a.sturz && b.sturz) r.fahrerRoll = Mathf.Lerp(a.fahrerRoll, b.fahrerRoll, t); else r.fahrer = b.fahrer; // vor dem Sturz steht in fahrer noch der Ort vom letzten Mal
        return r;
    }
}

/// Zeigt das Motorrad: Räder bleiben am Boden, Gabel und Schwinge federn sichtbar, Lenker dreht um den Steuerkopf
public class Motorrad : MonoBehaviour
{
    public const float RAD = .335f; public static readonly Vector3 VORN = new(0, .339f, .74f), HINTEN = new(0, .33f, -.74f), SCHWINGE = new(0, .486f, -.16f), STEUER = new(0, .979f, .30f), GABEL = new(0, .899f, -.438f);
    public Transform kippe, koerper, schwinge, hinterrad, lenkung, gabel, vorderrad; public float lenkwinkel; public Schlamm schlamm; public Bikeleben leben; float rollV, rollH, schwebe; const float SCHWERPUNKT = .65f;
    public void Zeige(Lage l, float dt)
    {
        transform.SetPositionAndRotation(l.ort, Quaternion.Euler(-l.neig * Mathf.Rad2Deg, l.yaw * Mathf.Rad2Deg, l.kipp * Mathf.Rad2Deg));
        // In der Luft dreht es sich um den Schwerpunkt statt um die Reifen: So schwingt beim Whip das Heck heraus. Gestürzt nicht, sonst läge es einen halben Meter über dem Boden
        schwebe += ((l.luft && !l.sturz ? 1 : 0) - schwebe) * (1 - Mathf.Exp(-9 * dt)); transform.position += transform.parent.TransformVector(Quaternion.Euler(-l.neig * Mathf.Rad2Deg, l.yaw * Mathf.Rad2Deg, 0) * Vector3.up - transform.localRotation * Vector3.up) * SCHWERPUNKT * schwebe;
        kippe.localPosition = new(0, 0, HINTEN.z); kippe.localRotation = Quaternion.Euler(-l.heben * Mathf.Rad2Deg, 0, 0); float f = l.gabel, r = l.daempfer;
        koerper.localPosition = new(0, -(f + r) / 2, -HINTEN.z); koerper.localRotation = Quaternion.Euler(-Mathf.Atan((r - f) / 1.48f) * Mathf.Rad2Deg, 0, 0);
        gabel.localPosition = GABEL * (f / GABEL.y); schwinge.localRotation = Quaternion.Euler(Mathf.Asin(Mathf.Clamp(r / .58f, -.6f, .6f)) * Mathf.Rad2Deg, 0, 0);
        float ziel = l.lenk * Mathf.Lerp(26, 9, Mathf.Abs(l.tempo) / 20) + (l.luft ? l.whip * 22 : -Mathf.Sign(l.lenk) * Mathf.Max(0, l.schlupf - .1f) * 40); lenkwinkel += (ziel - lenkwinkel) * (1 - Mathf.Exp(-14 * dt)); lenkung.localRotation = Quaternion.AngleAxis(lenkwinkel + (l.sturz ? 0 : Mathf.Sin(l.wackelPhase) * 13 * Mathf.Clamp01(l.wackeln)), GABEL); // Schlingern kommt ungedämpft dazu, sonst schluckt es die Glättung
        float hinten = l.luft ? Mathf.Lerp(l.tempo, 38, l.gas) : l.tempo * (1 + l.schlupf * l.gas);
        rollV = (rollV + (l.raeder ? l.drehV : l.tempo / RAD) * dt * Mathf.Rad2Deg) % 360;
        rollH = (rollH + (l.raeder ? l.drehH : hinten / RAD) * dt * Mathf.Rad2Deg) % 360;
        vorderrad.localRotation = Quaternion.Euler(rollV, 0, 0);
        hinterrad.localRotation = Quaternion.Euler(rollH, 0, 0);
        if (leben) leben.Zeige(l, schwinge.localRotation, rollH, dt);
        if (schlamm) schlamm.Fahre(l.tempo, l.luft, dt);
    }
}
