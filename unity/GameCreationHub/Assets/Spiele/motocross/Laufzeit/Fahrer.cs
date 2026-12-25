using System;
using UnityEngine;
using UnityEngine.Rendering;

/// Fahrer aus einem Guss: Netz und Knochen baut Editor/MotocrossFahrer.cs, hier wird er bewegt. Hände bleiben am Lenker, Füße auf den Rasten (Zwei-Knochen-IK).
/// Alles hängt an Federn: Die Hüfte ist träge und federt Schläge mit den Beinen ab, Oberkörper und Kopf kommen später nach. Winkel in Grad, Orte bezogen auf das Motorrad (z nach vorn)
public class Fahrer : MonoBehaviour
{
    /// wurzel = Schulter oder Hüftgelenk, huelse = Stulpe des Handschuhs (nur Arme). a, b = Längen, s = Seite (rechts +1)
    [Serializable] public class Glied { public Transform wurzel, oben, unten, huelse, ende; public float a, b; public int s; [NonSerialized] public Vector3 knick, ziel; }
    /// Gelenke in Ruhe, bezogen auf die Hüftmitte (Lende, Brust, Kopf jeweils auf das Gelenk darunter). Das Netz wird mit denselben Werten gebaut
    public static readonly Vector3 LENDE = new(0, .08f, 0), BRUST = new(0, .18f, 0), HALS = new(0, .315f, .012f), SCHULTER = new(.178f, .165f, -.004f), HUEFTE = new(.092f, -.02f, 0), HANDGELENK = new(0, .030f, -.085f);
    const float KNOECHEL = .098f, FUSS = -.055f; // Sohle bis Knöchel, Raste bis Knöchel nach hinten
    static readonly Vector3 SITZ = new(0, 1.06f, -.34f), STAND = new(0, 1.16f, -.37f), RASTE = new(.185f, .45f, -.10f), GRIFF = new(.325f, 1.165f, .225f);

    public Transform becken, torso, brust, kopf, lenkung; public Glied[] arme, beine; public Renderer[] rumpf;
    /// Ego-Sicht: Von einem selbst bleiben Arme, Hände und Beine. Rumpf und Kopf werfen nur noch Schatten, die Schultern sitzen neben der Kamera
    public bool ego;

    /// Gedämpfte Feder in festen kleinen Schritten: gleich bei jeder Bildrate. w = wie schnell, d = Dämpfung (1 = schwingt nicht)
    struct Feder { public Vector3 x, v; public void Zu(Vector3 ziel, float w, float d, float dt) { int n = Mathf.Clamp(Mathf.CeilToInt(dt * 240), 1, 24); float h = dt / n; for (int i = 0; i < n; i++) { v += ((ziel - x) * (w * w) - v * (2 * d * w)) * h; x += v * h; } } public void Ist(Vector3 z) { x = z; v = default; } }
    Feder haltung, huefte, stoss, rumpfW, kopfW, egoW, hand, spreiz; // haltung: Stehen, Bein links raus, Bein rechts raus. hand: Whip, Gas, Trick
    Vector3 ortAlt, vAlt, sturzOrt; Quaternion sturzDreh; float zeit, sturzT; bool versteckt, neu = true; Transform bike;

    void Awake() => bike = transform.parent;
    void Verstecke(bool v) { if (v == versteckt) return; versteckt = v; foreach (var r in rumpf) r.shadowCastingMode = v ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On; }
    /// Harte Landung: zusätzlicher Schlag nach unten, über 9 m/s rutschen die Füße kurz von den Rasten
    public void Aufprall(float a) { a = Mathf.Min(a, 14); stoss.v.y -= a * .09f; rumpfW.v.x += a * 9; if (a > 9) spreiz.v.x += 22; }

    static float Rausch(float t, float n) => Mathf.PerlinNoise(t, n * 7.3f + .5f) - .5f;
    static float Weich(float v, float a, float b) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, v));
    /// Kommt der Grenze g nur immer näher, statt hart anzuschlagen
    static float Grenze(float v, float g) => g * (1 - Mathf.Exp(-v / g));

    static void Lege(Transform g, Vector3 von, Vector3 nach, Vector3 vorn)
    { // y zeigt entlang des Glieds, z möglichst nach „vorn“ (Knie, Ellbogen), damit sich die Kleidung nicht verdreht
        var y = (nach - von).normalized; var z = (vorn - y * Vector3.Dot(vorn, y)).normalized; g.localPosition = von; g.localRotation = Quaternion.LookRotation(z, y);
    }
    /// Streckt das Glied von A nach C, pol = wohin Ellbogen oder Knie zeigen. ansatz = Richtung, in der der Stoff aus dem Rumpf kommt
    void Loese(Glied g, Vector3 A, Vector3 C, Vector3 pol, Vector3 ansatz)
    {
        var d = C - A; float l = d.magnitude, dehn = Mathf.Clamp(l / ((g.a + g.b) * .985f), 1, 1.2f), la = g.a * dehn, lb = g.b * dehn; g.oben.localScale = g.unten.localScale = new(1, dehn, 1); l = Mathf.Clamp(l, Mathf.Abs(la - lb) + .02f, la + lb - .002f);
        var u = d.normalized; float c = (la * la + l * l - lb * lb) / (2 * la * l), s = Mathf.Sqrt(Mathf.Max(0, 1 - c * c)); var v = (pol - u * Vector3.Dot(pol, u)).normalized; g.knick = A + u * la * c + v * la * s; Lege(g.oben, A, g.knick, v); Lege(g.unten, g.knick, A + u * l, v);
        g.wurzel.localPosition = A; g.wurzel.localRotation = Quaternion.FromToRotation(g.oben.localRotation * Vector3.up, ansatz) * g.oben.localRotation;
    }

    public void Zeige(Lage l, float dt)
    {
        if (!bike) bike = transform.parent; // Startet die Szene gleich in ein Event, ruft Motocross.Awake hier an, bevor dieses Awake lief
        if (l.sturz) { Stuerze(l, dt); return; }
        if (transform.parent != bike) { transform.SetParent(bike, false); neu = true; } sturzT = 0; bool innen = ego; Verstecke(innen); zeit += dt; float tempo = Mathf.Abs(l.tempo), schnell = Mathf.Clamp01(tempo / 25);

        // ---- Was der Fahrer will ----
        float kurve = l.luft ? 0 : Weich(Mathf.Abs(l.lenk), .1f, .3f) * Weich(Mathf.Abs(l.kipp), .3f, .6f) * Weich(tempo, 27, 21), hebt = l.luft ? 0 : Mathf.Max(Weich(l.heben, .08f, .3f), Weich(l.rueck, .2f, .5f));
        float stehen = l.luft ? .95f : Weich(tempo, 6, 12) * (1 - .9f * kurve) * (1 - hebt), wh = Mathf.Clamp(l.whip / .8f, -1.25f, 1.25f);
        Vector3 zHaltung = new(stehen, l.lenk < 0 ? kurve : 0, l.lenk > 0 ? kurve : 0), zHand = new(wh, l.gas, l.trick);
        if ((l.ort - ortAlt).sqrMagnitude > 9) neu = true; if (neu) { haltung.Ist(zHaltung); hand.Ist(zHand); } else if (dt > 0) { haltung.Zu(zHaltung, 9, 1, dt); hand.Zu(zHand, 17, .9f, dt); }
        float stand = Mathf.Clamp01(haltung.x.x), dabL = Mathf.Max(0, haltung.x.y), dabR = Mathf.Max(0, haltung.x.z), dab = Mathf.Max(dabL, dabR), w = hand.x.x, wVor = w + hand.v.x * .07f, tr = Mathf.Clamp01(hand.x.z), gas = Mathf.Clamp01(hand.x.y);

        // ---- Trägheit: Wird das Motorrad unter ihm schneller oder langsamer, will der Körper weiter wie bisher ----
        if (neu) { stoss.Ist(default); spreiz.Ist(default); vAlt = dt > 0 ? new Vector3(Mathf.Sin(l.yaw), 0, Mathf.Cos(l.yaw)) * l.tempo : default; } else if (dt > 0)
        {
            var v = (l.ort - ortAlt) / dt; var dv = Vector3.ClampMagnitude(v - vAlt, 12); vAlt = v; stoss.v += new Vector3(0, -dv.y * .45f, -(dv.x * Mathf.Sin(l.yaw) + dv.z * Mathf.Cos(l.yaw)) * .10f);
            stoss.v.y = Mathf.Clamp(stoss.v.y, -4.5f, 3); stoss.Zu(default, 12, .62f, dt); spreiz.Zu(default, 9, 1, dt);
        }
        ortAlt = l.ort; float tief = stoss.x.y < 0 ? -Grenze(-stoss.x.y, Mathf.Lerp(.05f, .27f, stand)) : Grenze(stoss.x.y, .09f), vor = Mathf.Clamp(stoss.x.z, -.1f, .1f), geduckt = -tief, zurueck = Mathf.Max(l.gewicht, l.rueck * 1.3f);

        // ---- Hüfte: rutscht in der Kurve auf die Außenkante, drückt beim Whip das Heck weg, geht beim Bremsen und Aufziehen nach hinten ----
        var p = Vector3.Lerp(SITZ, STAND, stand); p.z += dab * .13f - zurueck * .15f - l.brems * .07f + l.gas * (l.luft ? 0 : .035f); p.x = l.kipp * (l.luft ? .02f : .075f) - Mathf.Clamp(wVor, -1.5f, 1.5f) * .085f + l.seite * tr * .3f + Rausch(zeit * 1.3f, 1) * .012f; p.y += tr * .30f - Mathf.Abs(w) * .06f; p.z -= tr * .25f;
        if (neu) huefte.Ist(p); else if (dt > 0) huefte.Zu(p, 14, .85f, dt); p = huefte.x + new Vector3(0, tief, vor - geduckt * .25f);

        // ---- Oberkörper (Nicken, Drehen, Neigen) und Blick. Nicken + = nach vorn ----
        float neig = (l.neig + l.heben) * Mathf.Rad2Deg, kipp = l.kipp * Mathf.Rad2Deg, zNick = Mathf.Lerp(27, 50, stand) + (l.luft ? -4 : l.gas * 6 - l.brems * 5) - zurueck * 9 - l.heben * 9 + tr * 30 + Mathf.Abs(w) * 5 - Mathf.Clamp(l.neig * Mathf.Rad2Deg, -25, 25) * .25f;
        Vector3 zRumpf = new(zNick, -w * 17 - (dabR - dabL) * 8, -kipp * (l.luft ? .12f : .46f) + w * 24 + l.seite * tr * 14);
        Vector3 zKopf = new((l.luft ? 9 + Mathf.Clamp(-vAlt.y, 0, 12) * 1.4f : 6) + neig * .8f, l.luft ? -Mathf.Clamp(l.whip * Mathf.Rad2Deg * .8f, -52, 52) : l.lenk * 27, -kipp * .62f);
        if (neu) { rumpfW.Ist(zRumpf); kopfW.Ist(zKopf); } else if (dt > 0) { rumpfW.Zu(zRumpf, 9.5f, .68f, dt); kopfW.Zu(zKopf, 11, .9f, dt); }
        // In der Ego-Sicht drehen die Schultern mit dem Blick (Anteile wie in Helmsicht), sonst käme beim Whip und Aufziehen der offene Ärmel ins Bild
        Vector3 zEgo = new((l.neig * .2f + l.heben * .4f) * Mathf.Rad2Deg, -l.whip * .4f * Mathf.Rad2Deg, -kipp * (l.luft ? .6f : .45f)); if (neu) egoW.Ist(zEgo); else if (dt > 0) egoW.Zu(zEgo, 18, 1, dt);
        float zittern = (l.luft ? .2f : 1) * schnell, tx = rumpfW.x.x + geduckt * 62 + Rausch(zeit * 1.7f, 2) * 3 + Rausch(zeit * 9, 3) * 2.2f * zittern, ty = rumpfW.x.y + Rausch(zeit * 1.1f, 4) * 3, tz = rumpfW.x.z;
        var R = Quaternion.Euler(0, 0, tz * .55f); becken.localRotation = Quaternion.Euler(tx * .5f, 0, 0); torso.localPosition = becken.localRotation * LENDE; torso.localRotation = Quaternion.Euler(tx, ty * .4f, tz * .2f); brust.localRotation = Quaternion.Euler(11 + geduckt * 25, ty * .6f, tz * .25f);
        var oben = torso.localRotation * brust.localRotation; Vector3 Schulter(int s) => torso.localPosition + torso.localRotation * BRUST + oben * new Vector3(s * SCHULTER.x, SCHULTER.y, SCHULTER.z);
        if (innen) p = new(p.x * .5f, 1.07f + tief * .6f, -.50f);
        else for (int i = 0; i < 4; i++) foreach (var g in arme) { var weg = Griff(g.s, out _) - p - R * Schulter(g.s); float zuWeit = weg.magnitude - .57f; if (zuWeit > 0) p += Vector3.Scale(weg.normalized, new(1, .4f, 1)) * zuWeit * .6f; } // Arme reichen immer bis zum Griff
        transform.localPosition = p; transform.localRotation = R; var inv = Quaternion.Inverse(R); Vector3 Lok(Vector3 q) => inv * (q - p);
        var blick = Quaternion.Inverse(R * oben) * Quaternion.Euler(kopfW.x + new Vector3(Rausch(zeit * 1.9f, 5) * 2.5f + Rausch(zeit * 11, 6) * 1.6f * zittern, Rausch(zeit * .9f, 7) * 5, 0)); float dreh = Quaternion.Angle(Quaternion.identity, blick); kopf.localRotation = dreh > 62 ? Quaternion.Slerp(Quaternion.identity, blick, (62 + Grenze(dreh - 62, 12)) / dreh) : blick;

        foreach (var g in arme)
        {
            int s = g.s; var gr = Griff(s, out var achse); Vector3 sh;
            if (!innen) sh = p + R * Schulter(s);
            else { sh = Helmsicht.AUGE + Quaternion.Euler(egoW.x) * (new Vector3(s * Helmsicht.SCHULTER.x, Helmsicht.SCHULTER.y + tief * .3f, Helmsicht.SCHULTER.z) - Helmsicht.AUGE); var weg = gr - sh; float zuWeit = weg.magnitude - .56f; if (zuWeit > 0) sh += weg.normalized * Mathf.Min(zuWeit - Grenze(zuWeit, .04f), .16f); } // näher ran, damit die Ellbogen gebeugt im Bild stehen
            // Ellbogen hoch und außen, beim Einfedern noch weiter raus; in der Kurve steht der äußere höher
            var pol = new Vector3(s, Mathf.Lerp(.25f, .62f, Mathf.Max(stand, innen ? .3f : 0)) + (s > 0 ? dabL : dabR) * .5f + Rausch(zeit * 1.5f, 8 + s) * .22f, -.32f - geduckt);
            // Die Hand liegt auf dem Griff, ihr Rücken folgt dem Unterarm. Rechts dreht das Gas das Handgelenk nach unten
            Vector3 zurElle = (sh + new Vector3(s * .16f, .02f, 0) - gr).normalized, hinten = default, rauf = default;
            for (int i = 0; i < 2; i++)
            {
                hinten = (zurElle - achse * Vector3.Dot(zurElle, achse)).normalized; hinten = (hinten + new Vector3(0, .12f, -.55f)).normalized; hinten = (hinten - achse * Vector3.Dot(hinten, achse)).normalized; if (s > 0) hinten = Quaternion.AngleAxis(-16 * gas, achse) * hinten; rauf = Vector3.Cross(achse, hinten);
                var gelenk = Lok(gr + hinten * -HANDGELENK.z + rauf * HANDGELENK.y); Loese(g, Lok(sh), gelenk, inv * pol, innen ? inv * new Vector3(s, .1f, -.3f) : oben * new Vector3(s, .10f, .12f)); zurElle = (p + R * g.knick - gr).normalized;
            }
            if (innen) { var hinab = Quaternion.Euler(egoW.x) * new Vector3(s * .10f, -.45f, -.30f); g.wurzel.localPosition = Lok(sh + hinab); g.wurzel.localRotation = Quaternion.FromToRotation(g.oben.localRotation * Vector3.up, inv * -hinab) * g.oben.localRotation; } // der Ärmel läuft unter dem Bildrand weiter, nie ist sein Ende zu sehen
            Halte(g, Lok(gr), inv * Quaternion.LookRotation(-hinten, rauf));
        }
        foreach (var g in beine)
        {
            int s = g.s; float d = s > 0 ? dabR : dabL, ab = spreiz.x.x; var f = RASTE; f.x *= s; f += new Vector3(s * (d * .27f + ab * .22f), d * .17f + ab * .10f, d * .46f + ab * .06f); if (tr > 0) f = Vector3.Lerp(f, l.seite == s ? new(-s * .42f, 1.05f, -.35f) : new(s * .16f, 1.2f, -1.1f), tr * (l.seite == 0 || l.seite == s ? 1 : .25f));
            // Die Ferse sinkt beim Einfedern, das Knie auf der Kurvenaußenseite drückt gegen den Tank, beim Whip geht das obere Knie auf
            var fuss = Quaternion.Euler(6 - geduckt * 75 - d * 24 + tr * 50, s * (9 + d * 10), 0); var ferse = f + fuss * new Vector3(0, KNOECHEL, FUSS); float auf = .20f + d * .25f + geduckt * .8f + Mathf.Max(0, -w * s) * .35f + Rausch(zeit * 1.4f, 11 + s) * .1f;
            Loese(g, becken.localRotation * new Vector3(s * HUEFTE.x, HUEFTE.y, HUEFTE.z), Lok(ferse), inv * new Vector3(s * auf, .25f, 1), becken.localRotation * new Vector3(s * .12f, -1, .25f)); g.ende.localPosition = g.ziel = Lok(ferse); g.ende.localRotation = inv * fuss;
        }
        neu = false;
    }
    static void Halte(Glied g, Vector3 ort, Quaternion dreh) { g.ende.localPosition = g.ziel = ort; g.ende.localRotation = dreh; g.huelse.localPosition = ort + dreh * HANDGELENK; g.huelse.localRotation = Quaternion.FromToRotation(dreh * Vector3.forward, g.unten.localRotation * Vector3.up) * dreh; }

    /// Sturz: löst sich vom Motorrad und rudert. Aus der letzten Haltung weich hinein
    void Stuerze(Lage l, float dt)
    {
        Verstecke(false); var ort = l.fahrer + Vector3.up * .15f; if (sturzT == 0) { sturzOrt = transform.position - ort; sturzDreh = transform.rotation; transform.SetParent(bike.parent.parent ? bike.root : null, true); }
        zeit += dt; sturzT += dt; float t = zeit, an = Weich(sturzT, 0, .35f); transform.SetPositionAndRotation(ort + sturzOrt * (1 - an), Quaternion.Slerp(sturzDreh, Quaternion.Euler(l.fahrerRoll * Mathf.Rad2Deg * .8f + 70, l.yaw * Mathf.Rad2Deg, l.fahrerRoll * 20), an));
        rumpfW.Zu(new(12 + Mathf.Sin(t * 7) * 14, 0, Mathf.Sin(t * 5) * 10), 10, .8f, dt); kopfW.Zu(new(Mathf.Sin(t * 6) * 12, Mathf.Sin(t * 4) * 15, 0), 10, .8f, dt); becken.localRotation = Quaternion.Euler(rumpfW.x.x * .4f, 0, 0); torso.localPosition = becken.localRotation * LENDE; torso.localRotation = Quaternion.Euler(rumpfW.x); brust.localRotation = Quaternion.Euler(8, 0, 0); kopf.localRotation = Quaternion.Slerp(kopf.localRotation, Quaternion.Euler(kopfW.x), an);
        var oben = torso.localRotation * brust.localRotation;
        foreach (var g in arme) { int s = g.s; var c = Vector3.Lerp(g.ziel, new(s * (.5f + Mathf.Sin(t * 9 + s) * .15f), .6f + Mathf.Cos(t * 8 + s) * .3f, .15f), an); var z = g.ziel; Loese(g, torso.localPosition + torso.localRotation * BRUST + oben * new Vector3(s * SCHULTER.x, SCHULTER.y, SCHULTER.z), c, new(s, -.4f, -.4f), oben * new Vector3(s, .10f, .12f)); var dreh = Quaternion.Slerp(g.ende.localRotation, g.unten.localRotation * Quaternion.Euler(-90, 0, 0) * Quaternion.Euler(0, 180, 0), an); Halte(g, c - dreh * HANDGELENK, dreh); g.ziel = z; }
        foreach (var g in beine) { int s = g.s; var c = Vector3.Lerp(g.ziel, new(s * (.35f + Mathf.Sin(t * 6 + s) * .2f), -.7f, .2f + Mathf.Cos(t * 7 + s * 2) * .3f), an); Loese(g, becken.localRotation * new Vector3(s * HUEFTE.x, HUEFTE.y, HUEFTE.z), c, Vector3.forward, becken.localRotation * new Vector3(s * .12f, -1, .1f)); g.ende.localPosition = c; g.ende.localRotation = Quaternion.Slerp(g.ende.localRotation, g.unten.localRotation * Quaternion.Euler(0, 0, 180), an); }
    }
    Vector3 Griff(int s, out Vector3 achse) { var o = bike.InverseTransformPoint(lenkung.TransformPoint(new Vector3(s * GRIFF.x, GRIFF.y, GRIFF.z) - Motorrad.STEUER)); achse = bike.InverseTransformDirection(lenkung.TransformDirection(new Vector3(1, s * .06f, -s * .16f).normalized)); return o; }
}
