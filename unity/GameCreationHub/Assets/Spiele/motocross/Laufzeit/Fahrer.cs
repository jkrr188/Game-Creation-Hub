using System;
using UnityEngine;

/// Fahrer mit Gelenken (aus src/kit/moto/bike.js): Hände bleiben am Lenker, Füße auf den Rasten (Zwei-Knochen-IK).
/// Steht auf Geraden und in der Luft, sitzt in Kurven mit dem Innenbein raus, verlagert das Gewicht.
public class Fahrer : MonoBehaviour
{
    [Serializable] public class Glied { public Transform oben, unten, ende; public float a, b; public int s; }
    public Transform torso, kopf, lenkung; public Glied[] arme, beine;
    static readonly Vector3 SITZ = new(0, 1.0f, -.30f), STAND = new(0, 1.16f, -.22f), RASTE = new(.17f, .45f, -.10f), GRIFF = new(.325f, 1.165f, .225f);
    float stand, dab, raus, landen, whipW, dabSeite = 1, lean, gew; Transform bike;
    /// Ego-Sicht: Von einem selbst bleiben Arme, Hände und Beine. Rumpf und Kopf werfen nur noch Schatten, die Schultern sitzen neben der Kamera
    public bool ego; Renderer[] weg; bool versteckt;
    void Awake() { bike = transform.parent; var l = new System.Collections.Generic.List<Renderer>(kopf.GetComponentsInChildren<Renderer>()); if (torso.TryGetComponent<Renderer>(out var r)) l.Add(r); if (transform.Find("Becken") is { } b) l.AddRange(b.GetComponentsInChildren<Renderer>()); weg = l.ToArray(); }
    void Verstecke(bool v) { if (v == versteckt) return; versteckt = v; foreach (var r in weg) r.shadowCastingMode = v ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On; }
    public void Aufprall(float a) { landen = Mathf.Clamp(a / 9, .3f, 1.5f); if (a > 9) raus = 1; }

    static void Lege(Transform g, Vector3 von, Vector3 nach, Vector3 vorn)
    { // y zeigt entlang des Glieds, z möglichst nach „vorn“ (Knie, Ellbogen), damit sich die Kleidung nicht verdreht
        var y = (nach - von).normalized; var z = (vorn - y * Vector3.Dot(vorn, y)).normalized; g.localPosition = von; g.localRotation = Quaternion.LookRotation(z, y);
    }
    void Loese(Glied g, Vector3 A, Vector3 C, Vector3 pol, float dehn = 1)
    {
        float la = g.a * dehn, lb = g.b * dehn; g.oben.localScale = g.unten.localScale = new(1, dehn, 1); var d = C - A; float l = Mathf.Clamp(d.magnitude, Mathf.Abs(la - lb) + .01f, la + lb - .002f); var u = d.normalized; float c = (la * la + l * l - lb * lb) / (2 * la * l), s = Mathf.Sqrt(Mathf.Max(0, 1 - c * c)); var v = (pol - u * Vector3.Dot(pol, u)).normalized;
        var K = A + u * la * c + v * la * s; var E = A + u * l; Lege(g.oben, A, K, v); Lege(g.unten, K, E, v); g.ende.localPosition = E;
    }

    public void Zeige(Lage l, float dt)
    {
        float F(float k) => 1 - Mathf.Exp(-dt * k); landen = Mathf.Max(0, landen - dt * 3); raus = Mathf.Max(0, raus - dt * 1.6f); bool kurve = !l.luft && Mathf.Abs(l.lenk) > .45f && Mathf.Abs(l.tempo) < 20; float vt = Mathf.Abs(l.tempo);
        stand += ((!l.luft && (l.heben > .12f || l.rueck > .3f) ? 0 : l.luft ? .9f : vt > 11 && Mathf.Abs(l.lenk) < .35f ? 1 : 0) - stand) * F(5); dab += ((kurve ? 1 : 0) - dab) * F(6); if (kurve) dabSeite = Mathf.Sign(l.lenk); whipW += (Mathf.Clamp(l.whip / .8f, -1.25f, 1.25f) - whipW) * F(14);
        lean += (l.kipp * .35f - lean) * F(10); float druck = Mathf.Min(1, Mathf.Max(0, l.gabel + l.daempfer) * 2.2f + landen * .65f), nick = (l.luft ? -.12f : l.gas > .9f ? .15f : .04f) + druck * .12f - (l.gewicht * .27f + l.heben * .15f) * (1 - l.rueck) + l.rueck * .12f; gew += (Mathf.Max(l.gewicht, l.rueck * 1.3f) + .36f * l.brems - .16f * l.gas - gew) * F(12);
        float tr = l.trick, wh = whipW, t = Time.time; bool innen = ego && !l.sturz; Verstecke(innen);
        if (l.sturz)
        {
            transform.SetParent(bike.parent.parent ? bike.root : null, true); transform.position = l.fahrer + Vector3.up * .15f; transform.rotation = Quaternion.Euler(l.fahrerRoll * Mathf.Rad2Deg * .8f + 70, l.yaw * Mathf.Rad2Deg, l.fahrerRoll * 20); torso.localRotation = Quaternion.Euler(12 + Mathf.Sin(t * 7) * 14, 0, Mathf.Sin(t * 5) * 10); kopf.localRotation = Quaternion.identity;
        }
        else
        {
            if (transform.parent != bike) transform.SetParent(bike, false); var p = Vector3.Lerp(SITZ, STAND, stand); p.y += tr * .32f - druck * .09f - Mathf.Abs(wh) * .05f; p.z -= tr * .25f + gew * .16f; p.x = -l.kipp * .085f + l.seite * tr * .3f - wh * .05f; transform.localPosition = p; transform.localRotation = Quaternion.Euler(0, 0, (lean + wh * .36f) * Mathf.Rad2Deg);
            float tx = .55f + stand * .2f + nick + tr * .6f + Mathf.Abs(wh) * .1f; torso.localRotation = Quaternion.Euler(tx * Mathf.Rad2Deg, -wh * .2f * Mathf.Rad2Deg, l.seite * tr * 14); kopf.localRotation = Quaternion.Euler((-tx * .78f + l.heben * .59f) * Mathf.Rad2Deg, (l.lenk * .3f - wh * .5f) * Mathf.Rad2Deg, (-lean * .64f + wh * .45f) * Mathf.Rad2Deg);
            if (innen) { transform.localPosition = new(p.x, 1.0f + stand * .06f, -.52f); transform.localRotation = Quaternion.identity; }
            else for (int i = 0; i < 3; i++) foreach (var g in arme) { var sh = transform.localPosition + transform.localRotation * (torso.localRotation * new Vector3(g.s * .19f, .45f, 0)); var gr = Griff(g.s, out _); var w = gr - sh; float len = w.magnitude; if (len > .63f) { w *= .7f * (1 - .63f / len); transform.localPosition += new Vector3(w.x, w.y * .3f, w.z); } }
        }
        var inv = Quaternion.Inverse(transform.localRotation); Vector3 Lok(Vector3 q) => inv * (q - transform.localPosition);
        foreach (var g in arme)
        {
            int s = g.s; var sh = innen ? Lok(new(s * Helmsicht.SCHULTER.x, Helmsicht.SCHULTER.y, Helmsicht.SCHULTER.z)) : torso.localRotation * new Vector3(s * .19f, .45f, 0);
            if (l.sturz) { Loese(g, sh, new(s * (.5f + Mathf.Sin(t * 9 + s) * .15f), .6f + Mathf.Cos(t * 8 + s) * .3f, .15f), new(s, -.4f, -.4f)); g.ende.localRotation = g.unten.localRotation * Quaternion.Euler(-90, 0, 0); continue; }
            var gr = Lok(Griff(s, out var achse)); achse = inv * achse; var zurElle = (sh + new Vector3(s * .14f, -.12f, 0) - gr).normalized; var hinten = (zurElle - achse * Vector3.Dot(zurElle, achse)).normalized; var oben = Vector3.Cross(hinten, achse) ; if (oben.y < 0) oben = -oben;
            var gelenk = gr + hinten * .085f + oben * .03f; float dist = Vector3.Distance(sh, gelenk); Loese(g, sh, gelenk, innen ? new(s, .15f, -.35f) : new(s, .02f, -.15f), Mathf.Clamp(dist / .575f, 1, 1.2f)); g.ende.localPosition = gr; g.ende.localRotation = Quaternion.LookRotation(-hinten, oben);
        }
        foreach (var g in beine)
        {
            int s = g.s; var h = new Vector3(s * .1f, -.02f, .02f); if (l.sturz) { Loese(g, h, new(s * (.35f + Mathf.Sin(t * 6 + s) * .2f), -.7f, .2f + Mathf.Cos(t * 7 + s * 2) * .3f), Vector3.forward); g.ende.localRotation = g.unten.localRotation * Quaternion.Euler(180, 0, 0) * Quaternion.Euler(0, 180, 0); continue; }
            var f = RASTE; f.x *= s; f.y += .035f; float d = dabSeite == s ? dab : 0; f += new Vector3(s * (d * .30f + raus * .3f), d * .02f + raus * .12f, d * .5f + raus * .08f); if (tr > 0) f = Vector3.Lerp(f, l.seite == s ? new(-s * .42f, 1.05f, -.35f) : new(s * .16f, 1.2f, -1.1f), tr * (l.seite == 0 || l.seite == s ? 1 : .25f));
            Loese(g, h, Lok(f), inv * new Vector3(s * .22f, .1f, 1)); g.ende.localRotation = inv * Quaternion.Euler(d * -18 + tr * 60, s * (6 + d * 14), 0);
        }
    }
    Vector3 Griff(int s, out Vector3 achse) { var o = bike.InverseTransformPoint(lenkung.TransformPoint(new Vector3(s * GRIFF.x, GRIFF.y, GRIFF.z) - Motorrad.STEUER)); achse = bike.InverseTransformDirection(lenkung.TransformDirection(new Vector3(1, s * .06f, -s * .16f).normalized)); return o; }
}
