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
    Feder koennen; // Ducken, Gewicht zur Seite, Schlingern
    // Sturz: fall.x = Überschlag oder Rolle in Grad, liege.x = 0 aufrecht … 1 flach
    Feder fall, liege; Vector3 fahrerAlt, hangAchse; float rollAlt, fallVy, fluss, schlag, ruhe, ruheZiel, hang, fallSeite; int art; bool getroffen, ruht;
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
        Vector3 zKoennen = new(Mathf.Clamp01(l.ducken), Mathf.Clamp(l.gewichtQuer, -1, 1), Mathf.Clamp01(l.wackeln)); if (neu) koennen.Ist(zKoennen); else if (dt > 0) koennen.Zu(zKoennen, 15, 1, dt);
        float duck = koennen.x.x * (1 - tr), quer = koennen.x.y * (1 - tr), kampf = koennen.x.z, schl = kampf * Mathf.Sin(l.wackelPhase), nachHinten = Mathf.Max(0, l.gewicht) * stand * (1 - tr), nachVorn = Mathf.Max(0, -l.gewicht) * Mathf.Lerp(.4f, 1, stand) * (1 - tr);

        // ---- Trägheit: Wird das Motorrad unter ihm schneller oder langsamer, will der Körper weiter wie bisher ----
        if (neu) { stoss.Ist(default); spreiz.Ist(default); vAlt = dt > 0 ? new Vector3(Mathf.Sin(l.yaw), 0, Mathf.Cos(l.yaw)) * l.tempo : default; } else if (dt > 0)
        {
            var v = (l.ort - ortAlt) / dt; var dv = Vector3.ClampMagnitude(v - vAlt, 12); vAlt = v; stoss.v += new Vector3(0, -dv.y * .45f, -(dv.x * Mathf.Sin(l.yaw) + dv.z * Mathf.Cos(l.yaw)) * .10f);
            stoss.v.y = Mathf.Clamp(stoss.v.y, -4.5f, 3); stoss.Zu(default, 12, .62f, dt); spreiz.Zu(default, 9, 1, dt);
        }
        ortAlt = l.ort; float tief = stoss.x.y < 0 ? -Grenze(-stoss.x.y, Mathf.Lerp(.05f, .27f, stand) * (1 - .6f * duck)) : Grenze(stoss.x.y, .09f), vor = Mathf.Clamp(stoss.x.z, -.1f, .1f), geduckt = -tief, zurueck = Mathf.Max(l.gewicht, l.rueck * 1.3f);

        // ---- Hüfte: rutscht in der Kurve auf die Außenkante, drückt beim Whip das Heck weg, geht beim Bremsen und Aufziehen nach hinten ----
        var p = Vector3.Lerp(SITZ, STAND, stand); p.z += dab * .13f - zurueck * .15f - l.brems * .07f + l.gas * (l.luft ? 0 : .035f); p.x = l.kipp * (l.luft ? .02f : .075f) - Mathf.Clamp(wVor, -1.5f, 1.5f) * .085f + l.seite * tr * .3f + Rausch(zeit * 1.3f, 1) * .012f; p.y += tr * .30f - Mathf.Abs(w) * .06f; p.z -= tr * .25f;
        // Eigene Gewichtsverlagerung: hinten hängt der Hintern über dem Schutzblech, vorn steht er über dem Tank, seitlich hängt er sich in die Kurve. Geduckt sinkt er bis knapp über die Sitzbank
        p += new Vector3(quer * .115f, nachVorn * .04f - nachHinten * .03f - duck * Mathf.Lerp(.015f, .09f, stand) - Mathf.Abs(quer) * .02f, nachVorn * .10f - nachHinten * .11f - duck * .10f);
        if (neu) huefte.Ist(p); else if (dt > 0) huefte.Zu(p, 14, .85f, dt); p = huefte.x + new Vector3(-schl * .03f, tief, vor - geduckt * .25f);

        // ---- Oberkörper (Nicken, Drehen, Neigen) und Blick. Nicken + = nach vorn ----
        float neig = (l.neig + l.heben) * Mathf.Rad2Deg, kipp = l.kipp * Mathf.Rad2Deg, zNick = Mathf.Lerp(27, 50, stand) + (l.luft ? -4 : l.gas * 6 - l.brems * 5) - zurueck * 9 - l.heben * 9 + tr * 30 + Mathf.Abs(w) * 5 - Mathf.Clamp(l.neig * Mathf.Rad2Deg, -25, 25) * .25f;
        Vector3 zRumpf = new(zNick, -w * 17 - (dabR - dabL) * 8, -kipp * (l.luft ? .12f : .46f) + w * 24 + l.seite * tr * 14);
        Vector3 zKopf = new((l.luft ? 9 + Mathf.Clamp(-vAlt.y, 0, 12) * 1.4f : 6) + neig * .8f, l.luft ? -Mathf.Clamp(l.whip * Mathf.Rad2Deg * .8f, -52, 52) : l.lenk * 27, -kipp * .62f);
        float beugt = duck * Mathf.Lerp(42, 26, stand), streckt = nachHinten * 13; zRumpf += new Vector3(Mathf.Max(beugt, streckt) + Mathf.Min(beugt, streckt) * .2f, quer * 9, -quer * 17); zKopf += new Vector3(-duck * 4, quer * 7, quer * 5); // die Brust geht zum Lenker, der Kopf bleibt oben und schaut in die Kurve
        if (neu) { rumpfW.Ist(zRumpf); kopfW.Ist(zKopf); } else if (dt > 0) { rumpfW.Zu(zRumpf, 9.5f, .68f, dt); kopfW.Zu(zKopf, 11, .9f, dt); }
        // In der Ego-Sicht drehen die Schultern mit dem Blick (Anteile wie in Helmsicht), sonst käme beim Whip und Aufziehen der offene Ärmel ins Bild
        Vector3 zEgo = new((l.neig * .2f + l.heben * .4f) * Mathf.Rad2Deg, -l.whip * .4f * Mathf.Rad2Deg, -kipp * (l.luft ? .6f : .45f)); if (neu) egoW.Ist(zEgo); else if (dt > 0) egoW.Zu(zEgo, 18, 1, dt);
        float zittern = (l.luft ? .2f : 1) * schnell, tx = rumpfW.x.x + geduckt * 62 * (1 - .6f * duck) + Rausch(zeit * 1.7f, 2) * 3 + Rausch(zeit * 9, 3) * (2.2f * zittern + 7 * kampf), ty = rumpfW.x.y + Rausch(zeit * 1.1f, 4) * 3 - schl * 8, tz = rumpfW.x.z + schl * 10; // beim Schlingern hält der Oberkörper gegen den Lenker
        var R = Quaternion.Euler(0, 0, tz * .55f); becken.localRotation = Quaternion.Euler(tx * .5f, 0, 0); torso.localPosition = becken.localRotation * LENDE; torso.localRotation = Quaternion.Euler(tx, ty * .4f, tz * .2f); brust.localRotation = Quaternion.Euler(11 + geduckt * 25 + duck * 9, ty * .6f, tz * .25f);
        var oben = torso.localRotation * brust.localRotation; Vector3 Schulter(int s) => torso.localPosition + torso.localRotation * BRUST + oben * new Vector3(s * SCHULTER.x, SCHULTER.y, SCHULTER.z);
        if (innen) p = new(p.x * .5f, 1.07f + tief * .6f, -.50f);
        else for (int i = 0; i < 4; i++) foreach (var g in arme) { var weg = Griff(g.s, out _) - p - R * Schulter(g.s); float zuWeit = weg.magnitude - .57f; if (zuWeit > 0) p += Vector3.Scale(weg.normalized, new(1, .4f, 1)) * zuWeit * .6f; } // Arme reichen immer bis zum Griff
        transform.localPosition = p; transform.localRotation = R; var inv = Quaternion.Inverse(R); Vector3 Lok(Vector3 q) => inv * (q - p);
        var blick = Quaternion.Inverse(R * oben) * Quaternion.Euler(kopfW.x + new Vector3(Rausch(zeit * 1.9f, 5) * 2.5f + Rausch(zeit * 11, 6) * 1.6f * zittern, Rausch(zeit * .9f, 7) * 5, 0)); float dreh = Quaternion.Angle(Quaternion.identity, blick); kopf.localRotation = dreh > 62 ? Quaternion.Slerp(Quaternion.identity, blick, (62 + Grenze(dreh - 62, 12)) / dreh) : blick;

        foreach (var g in arme)
        {
            int s = g.s; var gr = Griff(s, out var achse); Vector3 sh;
            if (!innen) sh = p + R * Schulter(s);
            else { sh = Helmsicht.AUGE + Quaternion.Euler(egoW.x) * (new Vector3(s * Helmsicht.SCHULTER.x, Helmsicht.SCHULTER.y + tief * .3f, Helmsicht.SCHULTER.z) - Helmsicht.AUGE) + Helmsicht.Versatz(koennen.x.x, koennen.x.y); var weg = gr - sh; float zuWeit = weg.magnitude - .56f; if (zuWeit > 0) sh += weg.normalized * Mathf.Min(zuWeit - Grenze(zuWeit, .04f), .16f); } // näher ran, damit die Ellbogen gebeugt im Bild stehen
            // Ellbogen hoch und außen, beim Einfedern noch weiter raus; in der Kurve steht der äußere höher
            var pol = new Vector3(s, Mathf.Lerp(.25f, .62f, Mathf.Max(stand, innen ? .3f : 0)) + (s > 0 ? dabL : dabR) * .5f + Rausch(zeit * 1.5f, 8 + s) * .22f + duck * .22f + kampf * .45f, -.32f - geduckt);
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
            int s = g.s; float d = s > 0 ? dabR : dabL, ab = spreiz.x.x; d = Mathf.Max(d, Weich(kampf, .5f, .9f) * .6f * Mathf.Max(0, s * Mathf.Sin(zeit * 5))); // kurz vor dem Sturz geht abwechselnd ein Fuß raus
            var f = RASTE; f.x *= s; f += new Vector3(s * (d * .27f + ab * .22f), d * .17f + ab * .10f, d * .46f + ab * .06f); if (tr > 0) f = Vector3.Lerp(f, l.seite == s ? new(-s * .42f, 1.05f, -.35f) : new(s * .16f, 1.2f, -1.1f), tr * (l.seite == 0 || l.seite == s ? 1 : .25f));
            // Die Ferse sinkt beim Einfedern, das Knie auf der Kurvenaußenseite drückt gegen den Tank, beim Whip geht das obere Knie auf
            var fuss = Quaternion.Euler(6 - geduckt * 75 - d * 24 + tr * 50, s * (9 + d * 10), 0); var ferse = f + fuss * new Vector3(0, KNOECHEL, FUSS); float auf = .20f + d * .25f + geduckt * .8f + Mathf.Max(0, -w * s) * .35f + Rausch(zeit * 1.4f, 11 + s) * .1f + duck * .28f + kampf * .22f + Mathf.Max(0, quer * s) * .35f; // auf der Seite, zu der er sich hängt, geht das Knie auf
            Loese(g, becken.localRotation * new Vector3(s * HUEFTE.x, HUEFTE.y, HUEFTE.z), Lok(ferse), inv * new Vector3(s * auf, .25f, 1), becken.localRotation * new Vector3(s * .12f, -1, .25f)); g.ende.localPosition = g.ziel = Lok(ferse); g.ende.localRotation = inv * fuss;
        }
        neu = false;
    }
    static void Halte(Glied g, Vector3 ort, Quaternion dreh) { g.ende.localPosition = g.ziel = ort; g.ende.localRotation = dreh; g.huelse.localPosition = ort + dreh * HANDGELENK; g.huelse.localRotation = Quaternion.FromToRotation(dreh * Vector3.forward, g.unten.localRotation * Vector3.up) * dreh; }

    /// Sturz: löst sich vom Motorrad, aus der letzten Haltung weich hinein. Der Ort kommt aus dem Fahrwerk, hier entstehen Achse und Haltung:
    /// 0 = Rad weggerutscht, schlittert auf der Seite liegend · 1 = zur Seite abgeworfen, quer ausgestreckt, rollt wie ein Baumstamm · 2 = über den Lenker, Überschlag nach vorn. Am Ende liegt er immer flach
    void Stuerze(Lage l, float dt)
    {
        Verstecke(false); if (sturzT == 0) SturzBeginn(l);
        zeit += dt; sturzT += dt; if (dt > 0) SturzLauf(l, dt); float an = Weich(sturzT, 0, .32f), k = 1 - Mathf.Exp(-14 * dt), liegt = liege.x.x, si = fallSeite;
        var kurs = Quaternion.AngleAxis(l.yaw * Mathf.Rad2Deg, Vector3.up); Quaternion D(float grad, Vector3 achse) => Quaternion.AngleAxis(grad, achse);
        var ziel = art switch
        {
            0 => D(si * l.fahrerRoll * 8, Vector3.up) * kurs * D(-88 * si * liegt, Vector3.forward) * D(-si * 50 * liegt, Vector3.up),
            1 => kurs * D(si * 20 * liegt, Vector3.up) * D(-88 * si * liegt, Vector3.forward) * D(si * fall.x.x, Vector3.up),
            _ => kurs * D(fall.x.x, Vector3.right) * D(si * 14 * liegt * (1 - schlag), Vector3.forward),
        };
        ziel = D(-hang * schlag, hangAchse) * ziel;
        transform.SetPositionAndRotation(l.fahrer + Vector3.up * Mathf.Lerp(.15f, -.06f, schlag) + sturzOrt * (1 - an), Quaternion.Slerp(sturzDreh, ziel, an));

        // Wild in der Luft, beim Rutschen und Rollen nur noch durchgeschüttelt, im Liegen still
        float wild = Mathf.Lerp(1, .30f * Mathf.Clamp01(fluss / 7), schlag), t = zeit;
        Vector3 zRumpf = art switch { 0 => new(20, 0, si * 8), 1 => Vector3.Lerp(new(-10, 0, 0), new(14, 0, 0), schlag), _ => Vector3.Lerp(new(42, 0, 0), new(12, 0, 0), schlag) }; zRumpf = Vector3.Lerp(zRumpf, new(3, 0, zRumpf.z), ruhe); zRumpf += new Vector3(Mathf.Sin(t * 7) * 11, 0, Mathf.Sin(t * 5) * 9) * wild;
        Vector3 zKopf = Vector3.Lerp(new(art == 2 ? 24 : 8, 0, art == 0 ? si * 12 : 0), new(2, si * 14, 0), ruhe) + new Vector3(Mathf.Sin(t * 6) * 12, Mathf.Sin(t * 4) * 15, 0) * wild;
        rumpfW.Zu(zRumpf, 9, .8f, dt); kopfW.Zu(zKopf, 9, .8f, dt);
        becken.localRotation = Quaternion.Slerp(becken.localRotation, Quaternion.Euler(rumpfW.x.x * .5f, 0, 0), k); torso.localPosition = becken.localRotation * LENDE; torso.localRotation = Quaternion.Slerp(torso.localRotation, Quaternion.Euler(rumpfW.x), k);
        brust.localRotation = Quaternion.Slerp(brust.localRotation, Quaternion.Euler(8, 0, 0), k); kopf.localRotation = Quaternion.Slerp(kopf.localRotation, Quaternion.Euler(kopfW.x), k); var oben = torso.localRotation * brust.localRotation;
        foreach (var g in arme)
        {
            int s = g.s; var c = Vector3.Lerp(g.ziel, SturzHand(s, t, wild), an); var z = g.ziel; var A = torso.localPosition + torso.localRotation * BRUST + oben * new Vector3(s * SCHULTER.x, SCHULTER.y, SCHULTER.z);
            Loese(g, A, c, Pol(g, A, c, new(s, -.4f, -.4f), k), oben * new Vector3(s, .10f, .12f)); var dreh = Quaternion.Slerp(g.ende.localRotation, g.unten.localRotation * Quaternion.Euler(-90, 0, 0) * Quaternion.Euler(0, 180, 0), k); Halte(g, c - dreh * HANDGELENK, dreh); g.ziel = z;
        }
        foreach (var g in beine)
        {
            int s = g.s; var c = Vector3.Lerp(g.ziel, SturzFuss(s, t, wild), an); var A = becken.localRotation * new Vector3(s * HUEFTE.x, HUEFTE.y, HUEFTE.z);
            Loese(g, A, c, Pol(g, A, c, new(s * .25f, 0, 1), k), becken.localRotation * new Vector3(s * .12f, -1, .1f)); g.ende.localPosition = c; g.ende.localRotation = Quaternion.Slerp(g.ende.localRotation, g.unten.localRotation * Quaternion.Euler(0, 0, 180), k);
        }
    }
    void SturzBeginn(Lage l)
    {
        sturzOrt = transform.position - l.fahrer - Vector3.up * .15f; sturzDreh = transform.rotation; transform.SetParent(bike.parent.parent ? bike.root : null, true);
        art = l.sturzArt; fallSeite = l.kipp > 0 ? -1 : 1; fahrerAlt = l.fahrer; rollAlt = l.fahrerRoll; fall.Ist(default); liege.Ist(default); hangAchse = Vector3.right; fallVy = fluss = schlag = ruhe = ruheZiel = hang = 0; getroffen = ruht = false;
        foreach (var g in arme) g.ziel = g.huelse.localPosition; // beim Fahren steht hier der Griff, im Sturz wird das Handgelenk geführt
    }
    /// Rechnet Drehung und Aufschlag mit: Tempo des Überschlags aus dem Fahrwerk, nach dem Aufschlag weich in die nächste flache Lage
    void SturzLauf(Lage l, float dt)
    {
        var v = (l.fahrer - fahrerAlt) / dt; fahrerAlt = l.fahrer; float dreh = (l.fahrerRoll - rollAlt) * Mathf.Rad2Deg / dt, flach = new Vector2(v.x, v.z).magnitude; rollAlt = l.fahrerRoll; fluss += (flach - fluss) * (1 - Mathf.Exp(-10 * dt));
        // Der Boden verrät sich dadurch, dass der Fall plötzlich langsamer wird
        if (!getroffen && (sturzT > .12f && fallVy < -1 && v.y > fallVy + 1.2f || sturzT > 1.3f)) getroffen = true; fallVy = v.y;
        schlag += ((getroffen ? 1 : 0) - schlag) * (1 - Mathf.Exp(-7 * dt)); ruhe += ((ruht ? 1 : 0) - ruhe) * (1 - Mathf.Exp(-5 * dt)); liege.Zu(new(1, 0, 0), art == 0 ? 11 : 8, 1, dt);
        if (!ruht && getroffen && (art != 1 || dreh < 190)) { ruht = true; ruheZiel = 90 + 180 * Mathf.Max(0, Mathf.Ceil((fall.x.x - 140) / 180)); } // 90 = Bauch, 270 = Rücken, 450 = wieder Bauch
        if (ruht) fall.Zu(new(ruheZiel, 0, 0), 10, 1, dt); else { fall.v.x += (dreh - fall.v.x) * (1 - Mathf.Exp(-12 * dt)); fall.x.x += fall.v.x * dt; }
        // Am Hang liegt er mit dem Hang, nicht waagerecht darin
        if (schlag > .5f && flach > 1 && Mathf.Abs(v.y) < flach) { hangAchse = new Vector3(v.z, 0, -v.x).normalized; hang += (Mathf.Clamp(Mathf.Atan2(v.y, flach) * Mathf.Rad2Deg, -38, 38) - hang) * (1 - Mathf.Exp(-6 * dt)); }
    }
    static Vector3 Zappel(float t, float n) => new(Mathf.Sin(t * 9 + n) * .12f, Mathf.Cos(t * 8 + n) * .20f, Mathf.Sin(t * 7 + n * 2) * .14f);
    /// Knie und Ellbogen drehen von dort, wo sie gerade stehen, weich in die neue Richtung
    static Vector3 Pol(Glied g, Vector3 A, Vector3 C, Vector3 ziel, float k) => Vector3.Lerp((g.knick - (A + C) * .5f).normalized, ziel.normalized, k);
    /// Handgelenk im Sturz, bezogen auf die Hüfte (y zum Kopf, z nach vorn). Links ist gespiegelt
    Vector3 SturzHand(int s, float t, float wild)
    {
        bool unten = s == (int)fallSeite; Vector3 h = art switch
        {
            0 => unten ? new Vector3(s * .34f, .82f, .14f) : new Vector3(s * .26f, .30f, .32f), // der untere Arm liegt ausgestreckt, der obere schützt die Brust
            1 => Vector3.Lerp(Vector3.Lerp(new(s * .58f, .66f, .10f), new(s * .17f, .40f, .30f), schlag), new(s * .56f, .34f, .05f), ruhe), // fliegt mit weiten Armen, rollt mit Armen am Körper
            _ => Vector3.Lerp(Vector3.Lerp(new(s * .27f, .72f, .40f), new(s * .24f, .55f, .34f), schlag), unten ? new Vector3(s * .44f, .70f, .06f) : new Vector3(s * .50f, .22f, .06f), ruhe), // Hände voraus, um sich abzufangen
        };
        return h + Zappel(t, s) * wild;
    }
    /// Knöchel im Sturz, bezogen auf die Hüfte
    Vector3 SturzFuss(int s, float t, float wild)
    {
        bool unten = s == (int)fallSeite; Vector3 f = art switch
        {
            0 => unten ? new Vector3(s * .10f, -.76f, .12f) : new Vector3(s * .20f, -.60f, .34f),
            1 => Vector3.Lerp(Vector3.Lerp(new(s * .34f, -.66f, -.12f), new(s * .12f, -.74f, .10f), schlag), unten ? new Vector3(s * .16f, -.80f, .04f) : new Vector3(s * .32f, -.70f, .10f), ruhe),
            _ => Vector3.Lerp(Vector3.Lerp(new(s * .16f, -.54f, -.34f), new(s * .18f, -.48f, .36f), schlag), unten ? new Vector3(s * .24f, -.77f, .04f) : new Vector3(s * .14f, -.72f, .10f), ruhe), // erst hängen die Beine nach, dann zieht er sie an
        };
        return f + Zappel(t * .8f, s * 2 + 1) * wild;
    }
    Vector3 Griff(int s, out Vector3 achse) { var o = bike.InverseTransformPoint(lenkung.TransformPoint(new Vector3(s * GRIFF.x, GRIFF.y, GRIFF.z) - Motorrad.STEUER)); achse = bike.InverseTransformDirection(lenkung.TransformDirection(new Vector3(1, s * .06f, -s * .16f).normalized)); return o; }
}
