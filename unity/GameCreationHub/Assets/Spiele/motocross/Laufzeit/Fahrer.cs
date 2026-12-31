using System;
using UnityEngine;
using UnityEngine.Rendering;

/// Fahrer aus einem Guss: Netz und Knochen baut Editor/MotocrossFahrer.cs, hier wird er bewegt. Hände bleiben am Lenker, Füße auf den Rasten (Zwei-Knochen-IK).
/// Alles hängt an Federn: Die Hüfte ist träge und federt Schläge mit den Beinen ab, Oberkörper und Kopf kommen später nach. Winkel in Grad, Orte bezogen auf das Motorrad (z nach vorn)
public class Fahrer : MonoBehaviour
{
    /// wurzel = Schulter oder Hüftgelenk, huelse = Stulpe des Handschuhs (nur Arme), finger = Zeigefinger am Hebel. a, b = Längen, s = Seite (rechts +1)
    [Serializable]
    public class Glied
    {
        public Transform wurzel, oben, unten, huelse, ende, finger;
        /// Nur Ego-Arme: drei Glieder des Zeigefingers, lose Unterseite des Ärmels
        public Transform[] zeige;
        public Transform flatter;
        public float a, b;
        public int s;
        [NonSerialized] public Vector3 knick, ziel;
        /// So weit ist der Hebel gezogen, 0…1
        [NonSerialized] public float zug;
    }
    /// Gelenke in Ruhe, bezogen auf die Hüftmitte (Lende, Brust, Kopf jeweils auf das Gelenk darunter).
    /// Das Netz (CCBY/fahrer.glb, unity/werkzeuge/motocross-fahrer) ist mit denselben Werten gebaut: Wer hier etwas ändert, baut es dort neu
    public static readonly Vector3 LENDE = new(0, .085f, -.015f), BRUST = new(0, .165f, -.005f), HALS = new(0, .285f, .055f), SCHULTER = new(.186f, .205f, .050f), HUEFTE = new(.104f, -.012f, 0), HANDGELENK = new(0, .030f, -.085f);
    public const float ARM_A = .282f, ARM_B = .268f, BEIN_A = .435f, BEIN_B = .430f;
    // ---- Stellwerte der Haltung (Meter, Grad) ----
    const float KNOECHEL = .098f, FUSS = -.055f; // Sohle bis Knöchel, Raste bis Knöchel nach hinten
    const float FUSS_BLEIBT = .25f; // erst ab hier (0…1) geht das innere Bein in der Kurve von der Raste
    static readonly Vector3 SITZ = new(0, 1.075f, -.32f), STAND = new(0, 1.215f, -.445f), RASTE = new(.185f, .45f, -.10f), GRIFF = new(.325f, 1.165f, .225f);
    /// Oberkörper nach vorn gebeugt (sitzend, stehend) und Ellbogen über der Linie Schulter–Hand: Angriffshaltung, von hinten breit
    const float BEUGT_SITZ = 30, BEUGT_STAND = 58, ELLE_SITZ = .40f, ELLE_STAND = .34f, ELLE_HINTEN = -.25f;
    const float BUCKEL = 5, KOPF_FREI = 68, ARM_STRECKT = .955f, KNIE_AUF = .11f, FINGER_ZUG = 24;
    // Knie liegen außen an: halbe Breite von Bank und Kühlerverkleidung (breitestes der fünf Motorräder) plus halbes Knie
    const float KNIE_BANK = .168f, KNIE_TANK = .232f, UEBER_RASTE = .40f;
    /// Ego-Hand: Bremshebel (innen, außen) am Lenker, von dort zum vorderen Fingergelenk bei gezogenem Hebel, so weit hebt der Finger locker ab, Krümmung der Fingerspitze in Grad
    static readonly Vector3 HEBEL_INNEN = new(.238f, 1.150f, .292f), HEBEL_AUSSEN = new(.379f, 1.146f, .284f), HEBEL_AUF = new(0, .0115f, .012f), HEBEL_LOCKER = new(0, .007f, .001f);
    public const float UNTERARM_EGO = 1.24f; // mit der Weite der Helmkamera reicht der Unterarm sonst nicht bis zum Bildrand
    const float AERMEL_LANG = 2.6f, AERMEL_ENDE = -.32f, KUPPE = 14, KUPPE_ZUG = 34;
    /// Ärmel im Fahrtwind: Ausschlag in Metern bei hohem Tempo, Schläge je Sekunde
    const float FLATTERN = .0055f, FLATTERTAKT = 9;
    /// Knie als Feder: wie viel vom Schlag des Motorrads der Körper verschläft, wie schnell und wie stark gedämpft er zurückkommt
    const float TRAEGE_HOCH = .53f, TRAEGE_VOR = .10f, KNIE_FEDER = 10.5f, KNIE_DAEMPFUNG = .60f;

    public Transform becken, torso, brust, kopf, lenkung;
    public Glied[] arme, beine;
    public Renderer[] rumpf;
    /// Arme der Außensicht und das feinere Paar für den Blick aus dem Helm: Es ist immer nur eines an
    public Renderer armeAussen, armeEgo;
    public Kleidung kleidung;
    /// Ego-Sicht: Von einem selbst bleiben Arme, Hände und Beine. Rumpf und Kopf werfen nur noch Schatten, die Schultern sitzen neben der Kamera
    public bool ego;

    /// Gedämpfte Feder in festen kleinen Schritten: gleich bei jeder Bildrate. w = wie schnell, d = Dämpfung (1 = schwingt nicht)
    struct Feder { public Vector3 x, v; public void Zu(Vector3 ziel, float w, float d, float dt) { int n = Mathf.Clamp(Mathf.CeilToInt(dt * 240), 1, 24); float h = dt / n; for (int i = 0; i < n; i++) { v += ((ziel - x) * (w * w) - v * (2 * d * w)) * h; x += v * h; } } public void Ist(Vector3 z) { x = z; v = default; } }
    Feder haltung, huefte, stoss, rumpfW, kopfW, egoW, hand, spreiz; // haltung: Stehen, Bein links raus, Bein rechts raus. hand: Whip, Gas, Trick
    Feder koennen, fuss; // Ducken, Gewicht zur Seite, Schlingern · fuss.x = Bremse
    float wellen, hubAlt;
    // Sturz: fall.x = Überschlag oder Rolle in Grad, liege.x = 0 aufrecht … 1 flach
    Feder fall, liege; Vector3 fahrerAlt, hangAchse; float rollAlt, fallVy, fluss, schlag, ruhe, ruheZiel, hang, fallSeite; int art; bool getroffen, ruht;
    Vector3 ortAlt, vAlt, sturzOrt; Quaternion sturzDreh; float zeit, sturzT; bool versteckt, neu = true; Transform bike;

    void Awake()
    {
        bike = transform.parent;
        versteckt = true;
        Verstecke(false); // Kopien (Gegner) können mitten in der Ego-Sicht entstanden sein
    }
    /// Aus dem Helm gesehen: nur die eigenen Ego-Arme und die Beine. Die Arme des Körpers werden bei jedem Bild geprüft, falls sie jemand wieder angeschaltet hat (Bikewechsel, Kopie)
    void Verstecke(bool v)
    {
        if (armeEgo)
        {
            if (armeEgo.enabled != v) armeEgo.enabled = v;
            if (armeAussen.enabled == v) armeAussen.enabled = !v;
        }
        if (v == versteckt) return;
        versteckt = v;
        if (kleidung) kleidung.NurSchatten(v);
        foreach (var r in rumpf) r.shadowCastingMode = v ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
    }
    /// Harte Landung: zusätzlicher Schlag nach unten, über 9 m/s rutschen die Füße kurz von den Rasten
    public void Aufprall(float a) { a = Mathf.Min(a, 14); stoss.v.y -= a * .09f; rumpfW.v.x += a * 9; if (a > 9) spreiz.v.x += 22; }

    /// Zieht das Outfit an, auch die Arme der Ego-Sicht. bikeId färbt das Werksoutfit (leer = Standard-Bike)
    public void Kleide(Mx.Outfit o, string bikeId = null) { if (kleidung) kleidung.Zeige(o, bikeId); }

    static float Rausch(float t, float n) => Mathf.PerlinNoise(t, n * 7.3f + .5f) - .5f;
    static float Weich(float v, float a, float b) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, v));
    /// Kommt der Grenze g nur immer näher, statt hart anzuschlagen
    static float Grenze(float v, float g) => g * (1 - Mathf.Exp(-v / g));

    static void Lege(Transform g, Vector3 von, Vector3 nach, Vector3 vorn)
    { // y zeigt entlang des Glieds, z möglichst nach „vorn“ (Knie, Ellbogen), damit sich die Kleidung nicht verdreht
        var y = (nach - von).normalized; var z = (vorn - y * Vector3.Dot(vorn, y)).normalized; g.localPosition = von; g.localRotation = Quaternion.LookRotation(z, y);
    }
    /// Streckt das Glied von A nach C, pol = wohin Ellbogen oder Knie zeigen. ansatz = Richtung, in der der Stoff aus dem Rumpf kommt
    void Loese(Glied g, Vector3 A, Vector3 C, Vector3 pol, Vector3 ansatz, float lang = 1)
    {
        var d = C - A; float l = d.magnitude, dehn = Mathf.Clamp(l / ((g.a + g.b * lang) * .985f), 1, 1.2f), la = g.a * dehn, lb = g.b * lang * dehn; g.oben.localScale = new(1, dehn, 1); g.unten.localScale = new(1, dehn * lang, 1); l = Mathf.Clamp(l, Mathf.Abs(la - lb) + .02f, la + lb - .002f);
        var u = d.normalized; float c = (la * la + l * l - lb * lb) / (2 * la * l), s = Mathf.Sqrt(Mathf.Max(0, 1 - c * c)); var v = (pol - u * Vector3.Dot(pol, u)).normalized; g.knick = A + u * la * c + v * la * s; Lege(g.oben, A, g.knick, v); Lege(g.unten, g.knick, A + u * l, v);
        g.wurzel.localPosition = A; g.wurzel.localRotation = Quaternion.FromToRotation(g.oben.localRotation * Vector3.up, ansatz) * g.oben.localRotation;
    }

    public void Zeige(Lage l, float dt)
    {
        if (!bike) bike = transform.parent; // Startet die Szene gleich in ein Event, ruft Motocross.Awake hier an, bevor dieses Awake lief
        if (l.sturz) { Stuerze(l, dt); return; }
        if (transform.parent != bike) { transform.SetParent(bike, false); neu = true; }
        if ((l.ort - ortAlt).sqrMagnitude > 9) neu = true;
        sturzT = 0;
        zeit += dt;
        Verstecke(ego);
        var w = Wille(l, dt);
        Traegheit(l, w, dt);
        Huefte(l, ref w, dt);
        Oberkoerper(l, ref w, dt);
        if (ego) w.ort = new(w.ort.x * .5f, 1.07f + w.tief * .6f, -.50f); else HaendeErreichen(ref w);
        transform.localPosition = w.ort;
        transform.localRotation = w.R;
        Kopf(w);
        foreach (var g in arme) Arm(g, l, w, dt);
        foreach (var g in beine) Bein(g, l, w);
        neu = false;
    }

    /// Zwischenwerte eines Bilds. stand 0 = sitzt … 1 = steht · dab = Bein draußen · w = Whip, wVor = kurz vorausgedacht
    struct Haltung
    {
        public float stand, dabL, dabR, dab, w, wVor, trick, gas, brems, duck, quer, kampf, schleudern, start, hinten, vorn, tief, vor, tempo;
        public Vector3 ort;
        public Quaternion R;
    }

    /// Was der Fahrer will, weich geführt
    Haltung Wille(Lage l, float dt)
    {
        float tempo = Mathf.Abs(l.tempo);
        // In engen Kurven sitzt er vorn auf der Bank und streckt das innere Bein aus
        float kurve = l.luft ? 0 : Weich(Mathf.Abs(l.lenk), .1f, .3f) * Weich(Mathf.Abs(l.kipp), .3f, .6f) * Weich(tempo, 27, 21);
        float hebt = l.luft ? 0 : Mathf.Max(Weich(l.heben, .08f, .3f), Weich(l.rueck, .2f, .5f));
        float stehen = l.luft ? 1 : Weich(tempo, 3, 8) * (1 - .92f * kurve) * (1 - hebt);
        Vector3 zHaltung = new(stehen, l.lenk < 0 ? kurve : 0, l.lenk > 0 ? kurve : 0);
        Vector3 zHand = new(Mathf.Clamp(l.whip / .8f, -1.25f, 1.25f), l.gas, l.trick);
        Vector3 zKoennen = new(Mathf.Clamp01(l.ducken), Mathf.Clamp(l.gewichtQuer, -1, 1), Mathf.Clamp01(l.wackeln));
        Fuehre(ref haltung, zHaltung, 7.5f, 1, dt);
        Fuehre(ref hand, zHand, 17, .9f, dt);
        Fuehre(ref koennen, zKoennen, 13, 1, dt);
        Fuehre(ref fuss, new(l.brems, 0, 0), 14, 1, dt);

        var h = new Haltung { tempo = tempo };
        h.stand = Mathf.Clamp01(haltung.x.x);
        h.dabL = Mathf.Max(0, haltung.x.y);
        h.dabR = Mathf.Max(0, haltung.x.z);
        h.dab = Mathf.Max(h.dabL, h.dabR);
        h.w = hand.x.x;
        h.wVor = Mathf.Clamp(h.w + hand.v.x * .07f, -1.5f, 1.5f);
        h.trick = Mathf.Clamp01(hand.x.z);
        h.gas = Mathf.Clamp01(hand.x.y);
        h.brems = Mathf.Clamp01(fuss.x.x);
        h.start = l.luft ? 0 : h.gas * Weich(tempo, 11, 5) * (1 - h.dab) * (1 - hebt);
        float ohneTrick = 1 - h.trick;
        h.duck = koennen.x.x * ohneTrick;
        h.quer = koennen.x.y * ohneTrick;
        h.kampf = koennen.x.z;
        h.schleudern = h.kampf * Mathf.Sin(l.wackelPhase);
        h.hinten = Mathf.Max(0, l.gewicht) * h.stand * ohneTrick;
        h.vorn = Mathf.Max(0, -l.gewicht) * Mathf.Lerp(.4f, 1, h.stand) * ohneTrick;
        return h;
    }
    void Fuehre(ref Feder f, Vector3 ziel, float schnell, float daempfung, float dt)
    {
        if (neu) f.Ist(ziel); else if (dt > 0) f.Zu(ziel, schnell, daempfung, dt);
    }

    /// Das Motorrad arbeitet unter ihm, der Körper will ruhig weiter: Knie und Ellbogen federn den Unterschied weg.
    /// stoss = Körper gegen Motorrad (y hoch, z vorn). wellen = wie heftig der Boden gerade schüttelt, 0…1
    void Traegheit(Lage l, Haltung h, float dt)
    {
        var vorn = new Vector3(Mathf.Sin(l.yaw), 0, Mathf.Cos(l.yaw));
        float hub = (l.gabel + l.daempfer) * .5f;
        if (neu)
        {
            stoss.Ist(default);
            spreiz.Ist(default);
            wellen = 0;
            vAlt = dt > 0 ? vorn * l.tempo : default;
        }
        else if (dt > 0)
        {
            var v = (l.ort - ortAlt) / dt;
            v.y -= Mathf.Clamp((hub - hubAlt) / dt, -4, 4); // eingefedert sinkt das Motorrad unter ihm weg
            var dv = Vector3.ClampMagnitude(v - vAlt, 12);
            vAlt = v;
            stoss.v += new Vector3(0, -dv.y * TRAEGE_HOCH, -(dv.x * vorn.x + dv.z * vorn.z) * TRAEGE_VOR);
            stoss.v.y = Mathf.Clamp(stoss.v.y, -4.5f, 2.2f);
            stoss.Zu(default, KNIE_FEDER, KNIE_DAEMPFUNG, dt);
            spreiz.Zu(default, 9, 1, dt);
            float unruhe = l.luft ? 0 : Mathf.Clamp01(Mathf.Abs(dv.y) / dt / 45);
            wellen += (unruhe - wellen) * (1 - Mathf.Exp(-(unruhe > wellen ? 5 : 1.4f) * dt));
        }
        ortAlt = l.ort;
        hubAlt = hub;
    }

    /// Hüfte im Raum des Motorrads
    void Huefte(Lage l, ref Haltung h, float dt)
    {
        float runter = Mathf.Lerp(.05f, .30f, h.stand) * (1 - .6f * h.duck);
        h.tief = stoss.x.y < 0 ? -Grenze(-stoss.x.y, runter) : Grenze(stoss.x.y, Mathf.Lerp(.02f, .10f, h.stand));
        h.vor = stoss.x.z < 0 ? -Grenze(-stoss.x.z, .12f) : Grenze(stoss.x.z, .09f);
        float zurueck = Mathf.Max(l.gewicht, l.rueck * 1.3f), whoops = wellen * h.stand * Weich(h.tempo, 6, 14), hang = Mathf.Clamp(l.neig + l.heben, -.5f, .5f);
        var p = Vector3.Lerp(SITZ, STAND, h.stand);
        // In die Kurve gesetzt rutscht er nach vorn an den Tank und auf die Außenkante der Bank, das Motorrad liegt flacher als er
        p.z += h.dab * .15f;
        p.x = l.kipp * (l.luft ? .02f : .080f) - h.wVor * .085f + l.seite * h.trick * .3f;
        // Whoops, Gas und Bremsen: Hüfte zurück. Am Start vor zum Tank, damit das Vorderrad unten bleibt. Bergauf und am Absprung bleibt er über den Rasten, also vor
        p.z += -zurueck * .15f - whoops * .11f + hang * UEBER_RASTE * h.stand - (l.luft ? 0 : h.gas * .045f * h.stand) - h.brems * .085f * h.stand + h.start * .07f;
        p.y += whoops * .03f - Mathf.Abs(h.w) * .07f + h.trick * .30f;
        p.z -= h.trick * .25f;
        // Eigene Gewichtsverlagerung: hinten hängt der Hintern über dem Schutzblech, vorn steht er über dem Tank, seitlich hängt er sich in die Kurve
        p.x += h.quer * .115f;
        p.y += h.vorn * .04f - h.hinten * .005f - h.duck * Mathf.Lerp(.015f, .13f, h.stand) - Mathf.Abs(h.quer) * .02f;
        p.z += h.vorn * .10f - h.hinten * .11f - h.duck * .08f;
        Fuehre(ref huefte, p, 12, .82f, dt);
        // Tiefer als die Bank kommt er nicht (hinten ist sie höher)
        p = huefte.x + new Vector3(-h.schleudern * .03f, h.tief, h.vor + h.tief * .22f);
        float bank = SITZ.y - .035f + Mathf.Max(0, SITZ.z - p.z) * .14f;
        if (h.trick < .3f && p.y < bank + .03f) p.y = bank + .03f * Mathf.Exp((p.y - bank - .03f) / .03f);
        h.ort = p;
    }

    /// Oberkörper (Nicken, Drehen, Neigen) und Blick. Nicken + = nach vorn
    void Oberkoerper(Lage l, ref Haltung h, float dt)
    {
        const float G = Mathf.Rad2Deg;
        float neig = (l.neig + l.heben) * G, kipp = l.kipp * G, geduckt = -h.tief;
        float nick = Mathf.Lerp(BEUGT_SITZ, BEUGT_STAND, h.stand) + (l.luft ? -3 : h.gas * 7 + h.brems * 3 + h.start * 22) + h.trick * 30 + Mathf.Abs(h.w) * 6;
        nick -= Mathf.Max(l.gewicht, l.rueck * 1.3f) * 9;
        nick += Mathf.Clamp(neig, -28, 28) * .38f; // bleibt zum Boden gleich geneigt, statt mit der Rampe zu kippen
        // In der Kurve bleibt der Oberkörper aufrechter als das Motorrad, beim Whip hält er dagegen
        Vector3 zRumpf = new(nick, -h.w * 17 - (h.dabR - h.dabL) * 9 + (l.luft ? 0 : l.lenk * 7), -kipp * (l.luft ? .14f : .50f) + h.w * 24 + l.seite * h.trick * 14);
        float beugt = h.duck * Mathf.Lerp(42, 26, h.stand), streckt = h.hinten * 13;
        zRumpf += new Vector3(Mathf.Max(beugt, streckt) + Mathf.Min(beugt, streckt) * .2f, h.quer * 9, -h.quer * 17);
        // Der Kopf schaut dorthin, wo er gleich ist: in die Kurve, in der Luft auf die Landung
        float insTal = l.luft ? 7 + Mathf.Clamp(-vAlt.y, 0, 12) * 1.6f : 5;
        float blickQuer = l.luft ? -Mathf.Clamp(l.whip * G * .8f, -52, 52) : l.lenk * 24 - kipp * .22f;
        Vector3 zKopf = new(insTal + neig * .85f - h.duck * 4, blickQuer + h.quer * 7, -kipp * .72f + h.quer * 5);
        Fuehre(ref rumpfW, zRumpf, 8.5f, .72f, dt);
        Fuehre(ref kopfW, zKopf, 10, 1, dt);
        // In der Ego-Sicht drehen die Schultern mit dem Blick (Anteile wie in Helmsicht), sonst käme beim Whip und Aufziehen der offene Ärmel ins Bild
        Vector3 zEgo = new((l.neig * .2f + l.heben * .4f) * G, -l.whip * .4f * G, -kipp * (1 - Helmsicht.ROLL));
        Fuehre(ref egoW, zEgo, 18, 1, dt);

        // Einfedern klappt die Hüfte zusammen: Die Brust geht runter zum Lenker, das Gesäß nach hinten
        float leben = 1 + h.kampf * 2.5f;
        float tx = rumpfW.x.x + geduckt * 46 * (1 - .6f * h.duck) + Rausch(zeit * 1.3f, 2) * 2.5f * leben;
        float ty = rumpfW.x.y + Rausch(zeit * .9f, 4) * 2.5f * leben - h.schleudern * 8;
        float tz = rumpfW.x.z + h.schleudern * 10;
        h.R = Quaternion.Euler(0, 0, tz * .55f);
        // Das Becken macht den kleineren Teil der Beugung, der Rücken wird rund
        becken.localRotation = Quaternion.Euler(tx * .55f, 0, 0);
        becken.localPosition = ego ? new(0, -.06f, -.26f) : default; // aus dem Helm gesehen liegt der offene Hosenbund sonst quer über den Schenkeln
        torso.localPosition = becken.localRotation * LENDE;
        torso.localRotation = Quaternion.Euler(tx * .92f, ty * .4f, tz * .2f);
        brust.localRotation = Quaternion.Euler(BUCKEL + geduckt * 22 + h.duck * 9, ty * .6f, tz * .25f);
    }

    /// Schulter im Raum des Fahrers
    Vector3 Schulter(int s) => torso.localPosition + torso.localRotation * (BRUST + brust.localRotation * new Vector3(s * SCHULTER.x, SCHULTER.y, SCHULTER.z));

    /// Sind die Arme zu kurz, geht der ganze Körper hinterher: Die Hände bleiben immer am Lenker
    void HaendeErreichen(ref Haltung h)
    {
        for (int i = 0; i < 4; i++) foreach (var g in arme)
        {
            var weg = Griff(g.s, out _) - h.ort - h.R * Schulter(g.s);
            float zuWeit = weg.magnitude - (g.a + g.b) * ARM_STRECKT;
            if (zuWeit > 0) h.ort += Vector3.Scale(weg.normalized, new(1, .4f, 1)) * (zuWeit * .6f);
        }
    }

    /// Der Kopf gleicht aus, was der Rumpf darunter macht: ruhiger Blick, auch wenn das Motorrad schüttelt
    void Kopf(Haltung h)
    {
        var oben = h.R * torso.localRotation * brust.localRotation;
        var leben = new Vector3(Rausch(zeit * 1.1f, 5) * 2, Rausch(zeit * .6f, 7) * 5, 0);
        var blick = Quaternion.Inverse(oben) * Quaternion.Euler(kopfW.x + leben);
        float dreh = Quaternion.Angle(Quaternion.identity, blick);
        kopf.localRotation = dreh > KOPF_FREI ? Quaternion.Slerp(Quaternion.identity, blick, (KOPF_FREI + Grenze(dreh - KOPF_FREI, 12)) / dreh) : blick;
    }

    void Arm(Glied g, Lage l, Haltung h, float dt)
    {
        int s = g.s;
        var gr = Griff(s, out var achse);
        var inv = Quaternion.Inverse(h.R);
        Vector3 Lok(Vector3 q) => inv * (q - h.ort);
        var sh = h.ort + h.R * Schulter(s);
        if (ego)
        {
            var ruhe = new Vector3(s * Helmsicht.SCHULTER.x, Helmsicht.SCHULTER.y + h.tief * .3f, Helmsicht.SCHULTER.z);
            sh = Helmsicht.AUGE + Quaternion.Euler(egoW.x) * (ruhe - Helmsicht.AUGE) + Helmsicht.Versatz(koennen.x.x, koennen.x.y, -egoW.x.z * Mathf.Deg2Rad / (1 - Helmsicht.ROLL));
            var weg = gr - sh;
            float zuWeit = weg.magnitude - (g.a + g.b * UNTERARM_EGO) * .955f;
            if (zuWeit > 0) sh += weg.normalized * Mathf.Min(zuWeit - Grenze(zuWeit, .02f), .36f); // näher ran, damit die Ellbogen gebeugt im Bild stehen
        }
        // Ellbogen hoch und außen, beim Einfedern noch weiter raus; in der Kurve steht der äußere höher
        float geduckt = -h.tief, hoch = ego ? Mathf.Lerp(.02f, .16f, h.stand) : Mathf.Lerp(ELLE_SITZ, ELLE_STAND, h.stand);
        float hebt = (s > 0 ? h.dabL : h.dabR) * .36f + h.duck * .22f + geduckt * 1.3f + h.kampf * .45f + h.w * s * .25f;
        hoch += Rausch(zeit * 1.1f, 8 + s) * .14f + hebt * (ego ? .35f : 1); // aus dem Helm gesehen bliebe sonst der halbe Ellbogen im Bild
        var pol = new Vector3(s, hoch, (ego ? -.32f : Mathf.Lerp(-.32f, ELLE_HINTEN, h.stand)) - geduckt);
        if (l.luft && !ego) pol = Quaternion.AngleAxis(-l.kipp * Mathf.Rad2Deg * .4f, Vector3.forward) * pol; // quer in der Luft steht der obere Ellbogen nicht senkrecht
        // Die Hand liegt auf dem Griff, ihr Rücken folgt dem Unterarm. Rechts dreht das Gas das Handgelenk nach unten
        Vector3 zurElle = (sh + new Vector3(s * .16f, .02f, 0) - gr).normalized, hinten = default, rauf = default;
        var ansatz = torso.localRotation * brust.localRotation * new Vector3(s, .10f, .12f);
        for (int i = 0; i < 2; i++)
        {
            hinten = (zurElle - achse * Vector3.Dot(zurElle, achse)).normalized;
            hinten = (hinten + new Vector3(0, -.12f, -.80f)).normalized; // flach genug, dass der Zeigefinger auf dem Hebel liegt
            hinten = (hinten - achse * Vector3.Dot(hinten, achse)).normalized;
            if (s > 0) hinten = Quaternion.AngleAxis(-22 * h.gas, achse) * hinten;
            rauf = Vector3.Cross(achse, hinten);
            var gelenk = Lok(gr + hinten * -HANDGELENK.z + rauf * HANDGELENK.y);
            Loese(g, Lok(sh), gelenk, inv * pol, ego ? inv * new Vector3(s, .1f, -.3f) : ansatz, ego ? UNTERARM_EGO : 1);
            zurElle = (h.ort + h.R * g.knick - gr).normalized;
        }
        if (ego)
        {   // der Ärmel läuft über die Schulter hinaus unter dem Bildrand weiter, nie ist sein Ende zu sehen. Der Ellbogen bleibt, wo er ist
            // Hängt der Ellbogen tief (Whip), zeigt der Oberarm nach oben: Dann endet er unter den Augen, sonst ragt er groß ins Bild
            var kopf = Quaternion.Inverse(Quaternion.Euler(egoW.x)); var auge = Helmsicht.AUGE + Helmsicht.Versatz(koennen.x.x, koennen.x.y, -egoW.x.z * Mathf.Deg2Rad / (1 - Helmsicht.ROLL));
            float Hoch(Vector3 q) => (kopf * (h.ort + h.R * q - auge)).y;
            float elle = Hoch(g.knick), steigt = Hoch(g.oben.localPosition) - elle, lang = steigt > .01f ? Mathf.Clamp((AERMEL_ENDE - elle) / steigt, 1, AERMEL_LANG) : AERMEL_LANG;
            g.oben.localPosition = g.knick + (g.oben.localPosition - g.knick) * lang;
            g.oben.localScale = new(1, g.oben.localScale.y * lang, 1);
        }
        Halte(g, Lok(gr), inv * Quaternion.LookRotation(-hinten, rauf));
        Finger(g, l, h, dt);
        if (!ego || !g.flatter) return;
        Zeigefinger(g, h);
        Flattern(g, h);
    }

    /// Zeigt das Bike Hebel, die sich bewegen, richten sich die Finger danach
    Bikeleben Leben => leben ? leben : leben = lenkung ? lenkung.GetComponentInParent<Bikeleben>(true) : null;
    Bikeleben leben;

    /// Ein Finger liegt immer auf dem Hebel: rechts die Vorderbremse, links die Kupplung (Anfahren, Kurvenausgang, Gasstoß im Flug)
    void Finger(Glied g, Lage l, Haltung h, float dt)
    {
        if (!g.finger) return;
        var leben = Leben;
        float zug = leben ? leben.Zug(g.s) : g.s > 0 ? h.brems : Mathf.Clamp01(Weich(h.tempo, 5, 1.5f) * .8f + h.dab * h.gas * Weich(h.tempo, 14, 9) * .7f);
        g.zug = neu || leben ? zug : Mathf.Lerp(g.zug, zug, 1 - Mathf.Exp(-16 * dt));
        g.finger.localRotation = Quaternion.Euler(g.zug * FINGER_ZUG, 0, 0);
    }

    /// Ego-Hand: Der Zeigefinger liegt auf dem Hebel, egal wie das Handgelenk gerade dreht (Zwei-Knochen-IK in der Ebene des Fingers)
    void Zeigefinger(Glied g, Haltung h)
    {
        const float G = Mathf.Rad2Deg;
        var knoechel = g.zeige[0].localPosition;
        float a = g.zeige[1].localPosition.z, b = g.zeige[2].localPosition.z;
        var hebel = Vector3.Lerp(HEBEL_INNEN, HEBEL_AUSSEN, .42f) + HEBEL_AUF + HEBEL_LOCKER * (1 - g.zug); // locker schwebt er knapp darüber, beim Ziehen greift die Kuppe vorn um den Hebel
        hebel.x *= g.s;
        if (Leben) hebel = Leben.AmHebel(g.s, hebel); // der Finger zieht den Hebel mit
        var ort = Lokal(h, Motorrad.STEUER + lenkung.localRotation * (hebel - Motorrad.STEUER));
        var d = Quaternion.Inverse(g.ende.localRotation) * (ort - g.ende.localPosition) - knoechel;
        float l = Mathf.Clamp(Mathf.Sqrt(d.y * d.y + d.z * d.z), Mathf.Abs(a - b) + .004f, a + b - .0005f), zu = Mathf.Atan2(d.y, d.z);
        float w1 = zu + Mathf.Acos(Mathf.Clamp((a * a + l * l - b * b) / (2 * a * l), -1, 1));
        float w2 = Mathf.Atan2(l * Mathf.Sin(zu) - a * Mathf.Sin(w1), l * Mathf.Cos(zu) - a * Mathf.Cos(w1));
        g.zeige[0].localRotation = Quaternion.Euler(-w1 * G, 0, 0);
        g.zeige[1].localRotation = Quaternion.Euler(-(w2 - w1) * G, 0, 0);
        g.zeige[2].localRotation = Quaternion.Euler(KUPPE + g.zug * KUPPE_ZUG, 0, 0);
    }
    /// Die lose Unterseite des Ärmels folgt dem Unterarm und zittert im Fahrtwind
    void Flattern(Glied g, Haltung h)
    {
        float stark = FLATTERN * Weich(h.tempo, 3, 24), t = zeit * FLATTERTAKT;
        var weg = new Vector3(Rausch(t, 31 + g.s), 0, Rausch(t * 1.3f, 41 + g.s)) * (stark * 2);
        g.flatter.localRotation = g.unten.localRotation;
        g.flatter.localPosition = g.unten.localPosition + g.unten.localRotation * weg;
        g.flatter.localScale = g.unten.localScale;
    }

    void Bein(Glied g, Lage l, Haltung h)
    {
        int s = g.s;
        var inv = Quaternion.Inverse(h.R);
        float d = s > 0 ? h.dabR : h.dabL, ab = spreiz.x.x, geduckt = -h.tief;
        d = Mathf.Max(d, Weich(h.kampf, .5f, .9f) * .6f * Mathf.Max(0, s * Mathf.Sin(zeit * 5))); // kurz vor dem Sturz geht abwechselnd ein Fuß raus
        d = Weich(d, FUSS_BLEIBT, .85f); // eine Andeutung von Kurve hebt ihn nicht ab, sonst schwebt er knapp neben der Raste
        // Fuß auf der Raste, in der Kurve innen nach vorn neben das Vorderrad gestreckt
        var f = new Vector3(s * RASTE.x, RASTE.y, RASTE.z);
        f += new Vector3(s * (d * .26f + ab * .22f), d * .13f + ab * .10f, d * .50f + ab * .06f);
        if (h.trick > 0)
        {
            var ziel = l.seite == s ? new Vector3(-s * .42f, 1.05f, -.35f) : new Vector3(s * .16f, 1.2f, -1.1f);
            f = Vector3.Lerp(f, ziel, h.trick * (l.seite == 0 || l.seite == s ? 1 : .25f));
        }
        // Die Ferse sinkt beim Einfedern, gestreckt hebt sie sich leicht. Außen drückt das Knie gegen den Tank, beim Whip geht das obere Knie auf
        float knoechel = 5 - geduckt * 70 - d * 22 + h.trick * 50 + (s > 0 ? h.brems * 5 : 0);
        var schuh = Quaternion.Euler(knoechel, s * (8 + d * 12), 0);
        var ferse = f + schuh * new Vector3(0, KNOECHEL, FUSS);
        float auf = KNIE_AUF + d * .30f + geduckt * .55f + Mathf.Max(0, -h.w * s) * .35f + Rausch(zeit * 1.1f, 11 + s) * .06f;
        auf += h.duck * .20f + h.kampf * .22f + Mathf.Max(0, h.quer * s) * .35f;
        auf *= 1 - .35f * (s > 0 ? h.dabL : h.dabR);
        var gelenk = becken.localRotation * new Vector3(s * HUEFTE.x, HUEFTE.y, HUEFTE.z);
        if (d > 0 && h.trick < .01f)
        {   // das freie Bein reicht nur so weit, wie es lang ist
            var ursprung = h.ort + h.R * gelenk;
            float lang = (ferse - ursprung).magnitude, frei = (g.a + g.b) * .84f;
            if (lang > frei) ferse = Vector3.Lerp(ferse, ursprung + (ferse - ursprung) * ((frei + Grenze(lang - frei, (g.a + g.b) * .13f)) / lang), d * 3); // erst mit dem Schritt, sonst ruckt der Fuß von der Raste
        }
        var pol = new Vector3(s * auf, .25f, 1);
        for (int i = 0; i < 4; i++)
        {   // steckt das Knie im Tank, geht es weiter auf
            Loese(g, gelenk, Lokal(h, ferse), inv * pol, becken.localRotation * new Vector3(s * .12f, -1, .25f));
            var knie = h.ort + h.R * g.knick;
            float fehlt = Mathf.Lerp(KNIE_BANK, KNIE_TANK, Weich(knie.z, -.18f, .06f)) - knie.x * s;
            if (fehlt < .003f || h.trick > .05f) break;
            pol.x += s * fehlt * 4.5f;
        }
        g.ende.localPosition = g.ziel = Lokal(h, ferse);
        g.ende.localRotation = inv * schuh;
    }
    static Vector3 Lokal(Haltung h, Vector3 q) => Quaternion.Inverse(h.R) * (q - h.ort);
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
        becken.localPosition = default; /* in der Ego-Sicht saß es weiter hinten, dort war der Rumpf unsichtbar */ becken.localRotation = Quaternion.Slerp(becken.localRotation, Quaternion.Euler(rumpfW.x.x * .5f, 0, 0), k); torso.localPosition = becken.localRotation * LENDE; torso.localRotation = Quaternion.Slerp(torso.localRotation, Quaternion.Euler(rumpfW.x), k);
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
