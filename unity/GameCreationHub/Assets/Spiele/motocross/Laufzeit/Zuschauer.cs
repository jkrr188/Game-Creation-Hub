using System;
using System.Collections.Generic;
using UnityEngine;

/// Publikum und Streckenposten: Körper und vier Armglieder je Person, gezeichnet über Graphics.RenderMeshInstanced (ein Material, ein Bild).
/// Alle stehen oder sitzen in eigener Haltung, wiegen sich leicht, drehen sich zum Motorrad mit und reißen bei Jubel(…) die Arme hoch.
/// Wer wo steht und wie die Körper aussehen, baut Editor/MotocrossZuschauer.cs
public class Zuschauer : MonoBehaviour
{
    public enum Haltung { Haengend, Verschraenkt, Taschen, Huefte, Gelaender, Klatschen, Sitzen, Posten }
    [Serializable] public struct Koerper { public Mesh rumpf, oben, unten, unten2, rumpfFern, obenFern, untenFern, unten2Fern; public Vector3 schulter; } // unten2 = linker Unterarm; beim Posten hält der rechte die Flagge
    [Serializable] public struct Person { public Vector3 ort; public float yaw, groesse; public int koerper; public Haltung haltung; }
    public Koerper[] koerper; public Person[] leute; public Material stoff; public Transform rad; public float fernAb = 26, weg = 420;

    const float OBERARM = .275f;
    /// Richtung von Ober- und Unterarm rechts in Körperachsen (rechts, hoch, vorn); links gespiegelt
    static readonly (Vector3 o, Vector3 u)[] ARME =
    {
        (new(.20f, -1, .02f), new(.06f, -1, .22f)), (new(.24f, -.9f, .30f), new(-.95f, .16f, .30f)), (new(.36f, -1, -.18f), new(-.20f, -1, .34f)), (new(.72f, -.75f, -.25f), new(-.72f, -.52f, .28f)),
        (new(.22f, -.72f, .62f), new(-.16f, -.12f, 1)), (new(.26f, -.85f, .42f), new(-.42f, .42f, .80f)), (new(.10f, -.86f, .46f), new(-.10f, -.50f, .86f)), (new(.42f, -.55f, .62f), new(.10f, .55f, .80f)),
    };
    float[] jubel, soll, warte, phase; Matrix4x4[][] paket; int[] zahl; static Zuschauer da; Vector3 radAlt; float gruss;

    void OnEnable() { da = this; int n = leute?.Length ?? 0; jubel = new float[n]; soll = new float[n]; warte = new float[n]; phase = new float[n]; for (int i = 0; i < n; i++) phase[i] = Bewuchs.Zahl(i, 3, 77) * 40; int k = (koerper?.Length ?? 0) * 8; paket = new Matrix4x4[k][]; zahl = new int[k]; }
    void OnDisable() { if (da == this) da = null; }

    /// Die Leute im Umkreis (25 bis 70 m) reißen die Arme hoch, die nächsten zuerst und am längsten. staerke 0…1
    public static void Jubel(Vector3 ort, float staerke)
    {
        if (!da || staerke <= 0) return; staerke = Mathf.Clamp01(staerke); float R = 25 + 45 * staerke; for (int i = 0; i < da.leute.Length; i++)
        {
            float d = Vector3.Distance(da.leute[i].ort, ort); if (d > R || da.leute[i].haltung == Haltung.Posten) continue; float s = staerke * (1.25f - d / R) * (.7f + .6f * Bewuchs.Zahl(i, (int)(Time.time * 3), 78)); if (s < .22f || s < da.soll[i]) continue;
            da.soll[i] = Mathf.Clamp01(s * 1.3f); da.warte[i] = d / 90 + .25f * Bewuchs.Zahl(i, 5, 79);
        }
    }

    // In Update, damit auch das Bilder-Werkzeug (Kamera.Render in einer Coroutine) die Leute sieht
    void Update()
    {
        if (!stoff || leute == null || paket == null || Camera.main is not { } kam) return; float t = Time.time, dt = Mathf.Min(Time.deltaTime, .05f); var auge = kam.transform.position; Array.Clear(zahl, 0, zahl.Length);
        if (rad) { float v = (rad.position - radAlt).magnitude / Mathf.Max(dt, .001f); radAlt = rad.position; gruss -= dt; if (gruss < 0 && v > 9 && v < 80) { gruss = .5f; Jubel(rad.position, .32f); } } // wer dicht dran ist, winkt auch ohne Sprung
        for (int i = 0; i < leute.Length; i++)
        {
            if (warte[i] > 0) warte[i] -= dt; else { jubel[i] = Mathf.MoveTowards(jubel[i], soll[i], dt * (soll[i] > jubel[i] ? 5 : 1.3f)); if (jubel[i] >= soll[i]) soll[i] = Mathf.Max(0, soll[i] - dt * .42f); }
            float d = (leute[i].ort - auge).sqrMagnitude; if (d > weg * weg) continue; Stelle(leute[i], t, phase[i], jubel[i], rad ? rad.position : (Vector3?)null, koerper[leute[i].koerper].schulter, out var m);
            int k = leute[i].koerper * 8 + (d > fernAb * fernAb ? 4 : 0); Lege(k, m.rumpf); Lege(k + 1, m.oR); Lege(k + 1, m.oL); Lege(k + 2, m.uR); Lege(k + 3, m.uL);
        }
        var p = new RenderParams(stoff) { worldBounds = new Bounds(auge, Vector3.one * 2 * weg), shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On, receiveShadows = true, layer = gameObject.layer };
        for (int i = 0; i < koerper.Length; i++) { var q = koerper[i]; Zeig(p, q.rumpf, i * 8); Zeig(p, q.oben, i * 8 + 1); Zeig(p, q.unten, i * 8 + 2); Zeig(p, q.unten2, i * 8 + 3); Zeig(p, q.rumpfFern, i * 8 + 4); Zeig(p, q.obenFern, i * 8 + 5); Zeig(p, q.untenFern, i * 8 + 6); Zeig(p, q.unten2Fern, i * 8 + 7); }
    }
    void Lege(int k, Matrix4x4 m) { var l = paket[k] ??= new Matrix4x4[16]; if (zahl[k] == l.Length) Array.Resize(ref paket[k], l.Length * 2); paket[k][zahl[k]++] = m; }
    void Zeig(RenderParams p, Mesh m, int k) { if (zahl[k] > 0 && m) Graphics.RenderMeshInstanced(p, m, 0, paket[k], zahl[k]); }

    public struct Teile { public Matrix4x4 rumpf, oR, uR, oL, uL; }
    static Vector3 Misch(Vector3 a, Vector3 b, float t) => (a.normalized * (1 - t) + b.normalized * t + new Vector3(0, 0, .55f * t * (1 - t))).normalized; // Arme schwingen vorn herum hoch
    /// Lage aller Glieder, reine Rechnung. j = Jubel 0…1
    public static void Stelle(Person p, float t, float ph, float j, Vector3? rad, Vector3 schulter, out Teile o)
    {
        bool sitzt = p.haltung == Haltung.Sitzen, posten = p.haltung == Haltung.Posten; float w = t + ph, tempo = 5.5f + ph % 2.3f, takt = Mathf.Sin(w * tempo), yaw = p.yaw;
        if (rad is { } r) { float dx = r.x - p.ort.x, dz = r.z - p.ort.z, nah = Mathf.Clamp01(1.4f - Mathf.Sqrt(dx * dx + dz * dz) / 60), ab = Mathf.DeltaAngle(p.yaw * Mathf.Rad2Deg, Mathf.Atan2(dx, dz) * Mathf.Rad2Deg), g = sitzt ? 16 : 42; yaw += Mathf.Clamp(ab, -g, g) * nah * Mathf.Deg2Rad; }
        float hoch = j * j * (sitzt ? .02f : .10f) * Mathf.Abs(takt), wiege = 1.3f * Mathf.Sin(w * .7f), nick = 1.0f * Mathf.Sin(w * .43f + 1) - 4 * j + (p.haltung == Haltung.Gelaender ? 7 * (1 - j) : 0);
        o.rumpf = Matrix4x4.TRS(p.ort + Vector3.up * (hoch * p.groesse), Quaternion.Euler(nick, yaw * Mathf.Rad2Deg, wiege), Vector3.one * p.groesse);
        var (a0, u0) = ARME[(int)p.haltung]; float art = ph % 1, js = Mathf.Clamp01(j * 1.6f); js = js * js * (3 - 2 * js); o.oR = o.uR = o.oL = o.uL = default;
        for (int s = 1; s >= -1; s -= 2)
        {
            Vector3 a = a0, u = u0; if (posten && s < 0) { a = new(.20f, -1, .05f); u = new(.05f, -1, .25f); } else if (posten) { u += new Vector3(.75f * Mathf.Sin(w * 2.6f), .12f * Mathf.Sin(w * 5.2f), 0); }
            else if (p.haltung == Haltung.Klatschen) u += new Vector3(.16f * Mathf.Sin(w * 9) * Mathf.Clamp01(Mathf.Sin(w * .5f) * 4), 0, 0); else { float at = .02f * Mathf.Sin(w * 1.3f + s); a += new Vector3(at, 0, at); if (p.haltung == Haltung.Verschraenkt && s < 0) u += new Vector3(0, -.22f, .16f); }
            if (js > 0) { bool nurEine = art < .3f && s < 0; float wink = .30f * Mathf.Sin(w * tempo + s * .6f); Vector3 ja = nurEine ? a : new(.42f + wink * .5f, .95f, .18f), ju = nurEine ? u : art > .75f ? new(-.55f + wink * .5f, 1, .15f) : new(.10f + wink, 1, .12f); a = Misch(a, ja, js); u = Misch(u, ju, js); }
            a.x *= s; u.x *= s; var sch = new Vector3(schulter.x * s, schulter.y + .02f * js, schulter.z); a = a.normalized; var mo = o.rumpf * Matrix4x4.TRS(sch, Quaternion.FromToRotation(Vector3.up, a), Vector3.one); var mu = o.rumpf * Matrix4x4.TRS(sch + a * OBERARM, Quaternion.FromToRotation(Vector3.up, u), Vector3.one);
            if (s > 0) { o.oR = mo; o.uR = mu; } else { o.oL = mo; o.uL = mu; }
        }
    }
}
