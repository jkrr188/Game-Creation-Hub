using UnityEngine;

/// Der Fahrer im Sturz: 16 Punkte (Hüften, Brust, Schultern, Helm, Ellbogen, Hände, Knie, Knöchel, Fußspitzen) an festen Knochenlängen, die fallen, auf den Boden schlagen und abrollen.
/// Muskeln ziehen die Glieder in eine Haltung (einrollen, Kopf schützen, entspannt liegen), Gelenke haben Grenzen, nichts sinkt in den Boden.
/// Wohin der Körper fliegt, sagt weiter das Fahrwerk (Lage.fahrer): Hier entsteht nur, wie er sich dabei bewegt. Ein Sturz kostet rund 0,1 ms je Bild, sonst nichts
public class Sturzpuppe
{
    const int HUEFTE = 0, BRUST = 2, SCHULTER = 3, HELM = 5, ELLE = 6, HAND = 8, KNIE = 10, FERSE = 12, ZEH = 14, N = 16;
    /// Wie dick der Körper an diesem Punkt ist (Meter) und wie leicht er sich schieben lässt (1/kg)
    static readonly float[] DICK = { .100f, .100f, .125f, .090f, .090f, .140f, .058f, .058f, .050f, .050f, .078f, .078f, .070f, .070f, .035f, .035f };
    static readonly float[] LEICHT = { 1 / 10f, 1 / 10f, 1 / 14f, 1 / 9f, 1 / 9f, 1 / 6f, 1 / 2.5f, 1 / 2.5f, 1 / 1.8f, 1 / 1.8f, 1 / 6f, 1 / 6f, 1 / 3.5f, 1 / 3.5f, 1 / 1.4f, 1 / 1.4f };
    /// Zwischen den Gelenken: Schenkel, Schienbein, Unterarm
    static readonly (int a, int b, float dick)[] MITTEN = { (0, 10, .085f), (1, 11, .085f), (10, 12, .062f), (11, 13, .062f), (6, 8, .048f), (7, 9, .048f) };
    static readonly Vector3 RUMPF = Fahrer.LENDE + Fahrer.BRUST, HELMMITTE = new(0, .166f, .030f), SPITZE = new(0, -.065f, .160f), HACKE = new(0, -.078f, -.050f);
    /// Schwerkraft wie im Sturz des Fahrwerks (Fahrwerk.SturzSchritt)
    const float FALL = 14, SCHRITT = 1 / 120f;
    const int RUNDEN = 6;

    /// Haltung: Rumpf vor/seitlich, Kopf vor/seitlich, dann je Seite Hüfte vor, Hüfte auf, Knie, Fuß gestreckt (Grad), Hand und Ellbogenrichtung gegen das Brustgelenk (Meter, x nach außen)
    const int RUMPF_VOR = 0, RUMPF_SEIT = 1, KOPF_VOR = 2, KOPF_DREH = 3, SEITE = 4, JE = 10, WERTE = SEITE + 2 * JE;
    readonly float[] haltung = new float[WERTE], ziel = new float[WERTE];
    readonly Vector3[] x = new Vector3[N], v = new Vector3[N], alt = new Vector3[N], vAlt = new Vector3[N], soll = new Vector3[N], sollAlt = new Vector3[N];
    readonly float[] druck = new float[N], unten = new float[N];
    readonly float[] mitteUnten = new float[MITTEN.Length], hackeUnten = new float[2];

    System.Func<float, float, float> boden, griff;
    Vector3 fahrerAlt, vFahrer, versatz, normale = Vector3.up;
    float zeit, amBoden, liegt, wuerfel, eigen;
    int art, bilder;
    float fallSeite;
    bool getroffen, erst, los;

        // ---------- Beginn ----------
    /// Übernimmt die Haltung, in der der Fahrer gerade ist. boden = Höhe an einer Stelle, griff = Reibung dort (beide dürfen fehlen)
    public void Beginne(Fahrer f, Lage l, float seite, System.Func<float, float, float> boden, System.Func<float, float, float> griff)
    {
        this.boden = boden;
        this.griff = griff;
        art = l.sturzArt;
        fallSeite = seite;
        zeit = amBoden = liegt = 0;
        bilder = 0;
        getroffen = los = false;
        erst = true;
        eigen = l.fahrer.y - 1.2f; // ohne Gelände: eine Ebene unter dem Motorrad
        wuerfel = Mathf.Abs(Mathf.Sin(l.fahrer.x * 12.9898f + l.fahrer.z * 78.233f) * 43758.547f);
        wuerfel -= Mathf.Floor(wuerfel);
        fahrerAlt = l.fahrer;
        vFahrer = default;
        for (int i = 0; i < 2; i++)
        {
            x[HUEFTE + i] = f.beine[i].wurzel.position;
            x[KNIE + i] = f.beine[i].unten.position;
            x[FERSE + i] = f.beine[i].ende.position;
            x[ZEH + i] = f.beine[i].ende.position + f.beine[i].ende.rotation * SPITZE;
            x[SCHULTER + i] = f.arme[i].wurzel.position;
            x[ELLE + i] = f.arme[i].unten.position;
            x[HAND + i] = f.arme[i].huelse.position;
        }
        x[BRUST] = f.brust.position;
        x[HELM] = f.kopf.position + f.kopf.rotation * HELMMITTE;
        for (int i = 0; i < N; i++) v[i] = default;
        Haltung(1);
        versatz = Mitte(x) - l.fahrer;
    }
    static Vector3 Mitte(Vector3[] q)
    {
        Vector3 s = default;
        float m = 0;
        for (int i = 0; i < N; i++) { s += q[i] / LEICHT[i]; m += 1 / LEICHT[i]; }
        return s / m;
    }
    /// Erster Schwung: 0 = Rad rutscht weg, er kippt auf die Seite · 1 = zur Seite abgeworfen · 2 = über den Lenker, Rolle vorwärts · 3 = nach hinten vom Rad gefallen
    void Schwung(Lage l)
    {
        float flach = new Vector3(vFahrer.x, 0, vFahrer.z).magnitude, stark = Mathf.Clamp(flach / 13, .55f, 1.25f) * (.85f + .3f * wuerfel);
        var vorn = new Vector3(Mathf.Sin(l.yaw), 0, Mathf.Cos(l.yaw));
        var rechts = new Vector3(vorn.z, 0, -vorn.x);
        var dreh = art switch
        {
            0 => vorn * (-3.1f * fallSeite) + Vector3.up * (1.2f * fallSeite * stark),
            1 => vorn * (-2.6f * fallSeite) + rechts * (1.6f * stark) + Vector3.up * (-1.5f * fallSeite * stark),
            2 => rechts * (4.6f * stark) + vorn * (-.7f * fallSeite),
            _ => rechts * (-5.2f * Mathf.Max(stark, .85f)) + vorn * (-.6f * fallSeite),
        };
        var mitte = Mitte(x);
        for (int i = 0; i < N; i++) v[i] = vFahrer + Vector3.Cross(dreh, x[i] - mitte);
    }

    // ---------- Haltung ----------
    void Bein(int i, float vor, float auf, float knie, float fuss)
    {
        int c = SEITE + i * JE;
        ziel[c] = vor;
        ziel[c + 1] = auf;
        ziel[c + 2] = knie;
        ziel[c + 3] = fuss;
    }
    void Arm(int i, float hx, float hy, float hz, float ex, float ey, float ez)
    {
        int c = SEITE + i * JE + 4;
        ziel[c] = hx;
        ziel[c + 1] = hy;
        ziel[c + 2] = hz;
        ziel[c + 3] = ex;
        ziel[c + 4] = ey;
        ziel[c + 5] = ez;
    }
    void Rumpf(float vor, float seit, float kopfVor, float kopfDreh)
    {
        ziel[RUMPF_VOR] = vor;
        ziel[RUMPF_SEIT] = seit;
        ziel[KOPF_VOR] = kopfVor;
        ziel[KOPF_DREH] = kopfDreh;
    }
    /// Hände vor Visier und Hals, Ellbogen vor der Brust
    void Schuetze(int i) => Arm(i, .08f, .36f, .32f, .55f, -.6f, .2f);
    void Haltung(float k)
    {
        int tief = fallSeite < 0 ? 0 : 1, hoch = 1 - tief, eins = wuerfel < .5f ? 0 : 1, zwei = 1 - eins;
        float streu = 8 * (wuerfel - .5f);
        if (liegt > 0) Liege(eins, zwei, streu);
        else if (!getroffen) Fliege(tief, hoch, eins, zwei, streu);
        else if (art == 0)
        {   // rutscht auf der Seite: unteres Bein lang, aber locker, das obere angezogen, damit es sich nicht verhakt
            Rumpf(22, 6 * fallSeite, 12, 0);
            Bein(tief, 34 + streu, 8, 46, 18);
            Bein(hoch, 58 - streu, 16, 78, 12);
            Arm(tief, .27f, .40f, .30f, .3f, -.8f, -.2f);
            Schuetze(hoch);
        }
        else if (art == 1)
        {   // rollt um die lange Achse: Arme an den Kopf, Beine leicht angezogen
            Rumpf(26, 0, 18, 0);
            Bein(eins, 48 + streu, 8, 66, 20);
            Bein(zwei, 30, 10, 48, 24);
            Schuetze(0);
            Schuetze(1);
        }
        else
        {   // Rolle vorwärts oder rückwärts: klein machen
            Rumpf(40, 0, 26, 0);
            Bein(eins, 88 + streu, 12, 100, 14);
            Bein(zwei, 72, 16, 86, 18);
            Schuetze(0);
            Schuetze(1);
        }
        float flattert = getroffen ? 0 : 1; // in der Luft rudern Arme und Beine, jeder Sturz anders
        for (int c = 0; c < WERTE; c++)
        {
            float w = ziel[c];
            if (flattert > 0 && c >= SEITE)
            {
                int was = (c - SEITE) % JE;
                w += was < 4 ? 10 * Mathf.Sin(zeit * (6 + wuerfel * 2) + c * 1.9f) : was < 7 ? .06f * Mathf.Sin(zeit * 8 + c * 2.3f) : 0;
            }
            haltung[c] += (w - haltung[c]) * k;
        }
    }
    void Fliege(int tief, int hoch, int eins, int zwei, float streu)
    {
        bool gleich = zeit > .38f; // gleich schlägt er auf: Kopf einziehen, Arme davor
        if (art == 0)
        {
            Rumpf(18, 10 * fallSeite, 6, 0);
            Bein(tief, 40, 24, 55, 15);
            Bein(hoch, 55 + streu, 14, 80, 12);
            Arm(tief, .42f, .16f, .24f, .4f, -.3f, -.8f); // die untere Hand sucht den Boden
            Arm(hoch, .30f, .34f, .36f, .8f, -.5f, -.1f);
        }
        else if (art == 1)
        {
            Rumpf(gleich ? 22 : 2, 8 * fallSeite, gleich ? 16 : -4, 0);
            Bein(eins, 46 + streu, 22, 62, 24);
            Bein(zwei, 8, 24, 48, 28);
            if (gleich) { Schuetze(0); Schuetze(1); }
            else { Arm(0, .50f, .42f, .20f, .1f, -.4f, -.9f); Arm(1, .50f, .42f, .20f, .1f, -.4f, -.9f); }
        }
        else if (art == 2)
        {   // erst Hände voraus und Beine hinterher, dann einrollen
            Rumpf(gleich ? 42 : 24, 0, gleich ? 28 : 8, 0);
            Bein(eins, gleich ? 82 : 22, 14, gleich ? 96 : 66, 24);
            Bein(zwei, gleich ? 66 : 6, 16, gleich ? 82 : 54, 28);
            if (gleich) { Schuetze(0); Schuetze(1); }
            else { Arm(0, .22f, .42f, .44f, .7f, -.5f, -.1f); Arm(1, .22f, .42f, .44f, .7f, -.5f, -.1f); }
        }
        else
        {   // rücklings: Kinn auf die Brust, Beine kommen hoch, die Arme greifen nach hinten
            Rumpf(30, 0, 28, 0);
            Bein(eins, 74 + streu, 18, 52, 20);
            Bein(zwei, 58, 16, 66, 16);
            Arm(0, .38f, -.08f, -.16f, .5f, .1f, -.9f);
            Arm(1, .42f, .06f, -.12f, .5f, .1f, -.9f);
        }
    }
    /// Entspannt, je nachdem, worauf er liegt. Danach regt er sich noch: atmet, zieht ein Bein an, dreht den Kopf
    void Liege(int eins, int zwei, float streu)
    {
        Rahmen(out _, out var becken);
        float vorn = (becken * Vector3.forward).y, seite = (becken * Vector3.right).y, atem = 1.6f * Mathf.Sin(liegt * 4.2f), regt = Mathf.SmoothStep(0, 1, (liegt - .35f) / .7f);
        if (vorn > .5f)
        {   // Rücken: ein Knie aufgestellt, eine Hand auf dem Bauch
            Rumpf(9 + atem, 0, 14 + 8 * regt, (eins == 0 ? 1 : -1) * (12 + 14 * regt));
            Bein(eins, 34 + 14 * regt + streu, 14, 70 + 24 * regt, 20);
            Bein(zwei, 12, 17, 30, 30);
            Arm(eins, .06f, .02f, .21f, .9f, -.3f, -.2f);
            Arm(zwei, .45f, .02f, .06f, .5f, -.4f, -.6f);
        }
        else if (vorn < -.5f)
        {   // Bauch: ein Knie seitlich angezogen, Hände neben dem Helm
            Rumpf(4 + atem, 0, -8, (eins == 0 ? -1 : 1) * 42);
            Bein(eins, -4, 46 + 6 * regt, 68 + 14 * regt + streu, 28);
            Bein(zwei, -4, 26, 34, 34);
            Arm(eins, .33f, .42f, .16f, .9f, -.4f, .1f);
            Arm(zwei, .37f, .10f, .14f, .8f, -.2f, -.3f);
        }
        else
        {   // Seite: leicht zusammengekrümmt
            int u = seite > 0 ? 0 : 1, o = 1 - u;
            Rumpf(22 + atem, 0, 12 + 6 * regt, 0);
            Bein(u, 30, 6, 48, 24);
            Bein(o, 56 + 12 * regt, 8, 76 + 14 * regt + streu, 20);
            Arm(u, .22f, .30f, .32f, .3f, -.8f, 0);
            Arm(o, .10f, .10f, .30f, .8f, -.5f, 0);
        }
    }

    // ---------- Körperteile als Lage im Raum ----------
    static readonly Quaternion BRUST_GERADE = Quaternion.LookRotation(new(0, -.050f, .205f), new(0, .205f, .050f));
    static Quaternion Aus(Vector3 rechts, Vector3 hoch) => Quaternion.LookRotation(Vector3.Cross(rechts, hoch), hoch);
    void Rahmen(out Vector3 mitte, out Quaternion becken)
    {
        mitte = (x[HUEFTE] + x[HUEFTE + 1]) * .5f;
        becken = Aus(x[HUEFTE + 1] - x[HUEFTE], x[BRUST] - mitte);
    }
    Quaternion Brust() => Aus(x[SCHULTER + 1] - x[SCHULTER], (x[SCHULTER] + x[SCHULTER + 1]) * .5f - x[BRUST]) * Quaternion.Inverse(BRUST_GERADE);
    /// Dorthin zeigt das Knie, wenn das Bein in Richtung d vom Becken weggeht
    static Vector3 Knierichtung(Quaternion becken, Vector3 d, float aussen) => Quaternion.FromToRotation(becken * -Vector3.up, d) * (becken * new Vector3(aussen, 0, 1));
    /// Höchstens so weit springt ein Gelenk je Rechenrunde an seine Grenze zurück (Meter)
    static Vector3 Sacht(Vector3 d, float weit) => Vector3.ClampMagnitude(d, weit);
    static Vector3 Quer(Vector3 q, Vector3 achse) => q - achse * Vector3.Dot(q, achse);
    /// Drehung des Fußes: Spitze nach zeh, Sohle vom Schienbein weg
    static Quaternion Fuss(Vector3 zeh, Vector3 schienbein) => Quaternion.LookRotation(zeh, -schienbein) * SPITZE_ZURUECK;
    static readonly Quaternion SPITZE_ZURUECK = Quaternion.Inverse(Quaternion.LookRotation(new(0, -.065f, .160f), Vector3.up));

    void Ziele()
    {
        Rahmen(out _, out var B);
        var brust = Brust();
        var brustSoll = B * Quaternion.Euler(haltung[RUMPF_VOR], 0, -haltung[RUMPF_SEIT]);
        for (int i = 0; i < 2; i++)
        {
            float s = i * 2 - 1;
            int c = SEITE + i * JE;
            soll[SCHULTER + i] = x[BRUST] + brustSoll * new Vector3(s * Fahrer.SCHULTER.x, Fahrer.SCHULTER.y, Fahrer.SCHULTER.z);
            // Bein
            float vor = haltung[c] * Mathf.Deg2Rad, auf = haltung[c + 1] * Mathf.Deg2Rad, knie = haltung[c + 2] * Mathf.Deg2Rad;
            var d = B * new Vector3(s * Mathf.Sin(auf), -Mathf.Cos(auf) * Mathf.Cos(vor), Mathf.Cos(auf) * Mathf.Sin(vor));
            var m = Quer(Knierichtung(B, d, s * Mathf.Max(0, haltung[c + 1] - 18) * .11f), d).normalized; // weit auf: Das Knie fällt nach außen
            var schien = d * Mathf.Cos(knie) - m * Mathf.Sin(knie);
            soll[KNIE + i] = x[HUEFTE + i] + d * Fahrer.BEIN_A;
            soll[FERSE + i] = soll[KNIE + i] + schien * Fahrer.BEIN_B;
            // Der Fuß hängt am wirklichen Schienbein, nicht am gewünschten
            var echt = (x[FERSE + i] - x[KNIE + i]).normalized;
            var fuss = Quaternion.LookRotation(Quer(Beugt(HUEFTE + i, KNIE + i, FERSE + i, m), echt), -echt) * Quaternion.Euler(haltung[c + 3], s * 8, 0);
            soll[ZEH + i] = x[FERSE + i] + fuss * SPITZE;
            // Arm
            var hand = new Vector3(s * haltung[c + 4], haltung[c + 5], haltung[c + 6]);
            var schulter = new Vector3(s * Fahrer.SCHULTER.x, Fahrer.SCHULTER.y, Fahrer.SCHULTER.z);
            var u = hand - schulter;
            float lang = Mathf.Clamp(u.magnitude, .15f, .53f), a = (Fahrer.ARM_A * Fahrer.ARM_A + lang * lang - Fahrer.ARM_B * Fahrer.ARM_B) / (2 * lang);
            u = u.normalized;
            var e = Quer(new Vector3(s * haltung[c + 7], haltung[c + 8], haltung[c + 9]), u).normalized;
            soll[ELLE + i] = x[BRUST] + brust * (schulter + u * a + e * Mathf.Sqrt(Mathf.Max(0, Fahrer.ARM_A * Fahrer.ARM_A - a * a)));
            soll[HAND + i] = x[BRUST] + brust * (schulter + u * lang);
        }
        soll[HELM] = x[BRUST] + brust * (Fahrer.HALS + Quaternion.Euler(haltung[KOPF_VOR], 0, 0) * HELMMITTE);
        for (int i = 0; i < N; i++) if (erst) sollAlt[i] = soll[i];
        erst = false;
    }
    /// Wohin ein Gelenk gerade zeigt, quer zur Linie zwischen seinen Enden. Fast gestreckt gilt sonst
    Vector3 Beugt(int a, int k, int c, Vector3 sonst)
    {
        var u = (x[c] - x[a]).normalized;
        var q = Quer(x[k] - x[a], u);
        return q + sonst * Mathf.Max(0, .03f - q.magnitude);
    }

    // ---------- Rechnen ----------
    public void Laufe(Lage l, float dt)
    {
        if (dt <= 0) return;
        vFahrer = (l.fahrer - fahrerAlt) / dt;
        var von = fahrerAlt;
        fahrerAlt = l.fahrer;
        if (!los)
        {   // Das erste Bild kennt noch kein Tempo
            if (vFahrer.sqrMagnitude < .01f && bilder++ < 3) return;
            los = true;
            Schwung(l);
        }
        int n = Mathf.Clamp(Mathf.CeilToInt(dt / SCHRITT - .01f), 1, 14);
        for (int i = 1; i <= n; i++) Schritt(Vector3.Lerp(von, l.fahrer, i / (float)n), dt / n);
    }
    float Hoehe(float a, float b) => boden != null ? boden(a, b) : eigen;

    void Schritt(Vector3 fahrer, float h)
    {
        zeit += h;
        var mitte = Mitte(x);
        var vm = Mitte(v);
        float tempo = new Vector3(vm.x, 0, vm.z).magnitude;
        if (getroffen)
        {
            amBoden += h;
            if (liegt > 0 || amBoden > .25f && tempo < 1.6f && Mathf.Abs(vm.y) < 1.2f) liegt += h;
        }
        Haltung(1 - Mathf.Exp(-(liegt > 0 ? 5 : 11) * h));
        Ziele();

        // Muskeln: Federn zur Haltung, in der Luft und beim Schützen straff, im Liegen schlaff
        for (int i = 0; i < N; i++) vAlt[i] = v[i];
        float kraft = liegt > 0 ? 11 : getroffen ? 12 : 9;
        for (int i = SCHULTER; i < N; i++)
        {
            float w = i < HELM ? kraft * 1.5f : i == HELM ? 17 : i >= ZEH ? 22 : kraft;
            var zug = ((soll[i] - x[i]) * (w * w) + ((soll[i] - sollAlt[i]) / h - v[i]) * (1.8f * w)) * h;
            zug = Vector3.ClampMagnitude(zug, 260 * h);
            v[i] += zug;
            if (i < HELM)
            {   // Der Rumpf stützt sich an sich selbst ab, sonst drehte er sich von allein
                v[HUEFTE] += zug * (.5f * LEICHT[HUEFTE] / LEICHT[i]);
                v[HUEFTE + 1] += zug * (.5f * LEICHT[HUEFTE] / LEICHT[i]);
                v[BRUST] += zug * (-2 * LEICHT[BRUST] / LEICHT[i]);
            }
        }
        for (int i = 0; i < N; i++) sollAlt[i] = soll[i];
        Ausgleich(mitte, vm);

        // Der Körper folgt dem Weg aus dem Fahrwerk. Hoch und runter nur, bis er aufschlägt
        float fest = getroffen ? 45 : 160, daempft = getroffen ? 10 : 24;
        var fuehrt = (fahrer + versatz - mitte) * fest + (vFahrer - vm) * daempft;
        if (getroffen) fuehrt.y = 0;
        fuehrt = Vector3.ClampMagnitude(fuehrt, 130) * h;
        float still = Mathf.Exp(-h * (liegt > 0 ? 9 : getroffen ? 1.1f : .15f));
        for (int i = 0; i < N; i++)
        {
            v[i] = vm + (v[i] - vm) * still + fuehrt;
            v[i].y -= FALL * h * (liegt > 0 && i >= ELLE ? .4f : 1); // auch entspannt hält ein Bein sein Gewicht zum Teil selbst
            alt[i] = x[i];
            x[i] += v[i] * h;
            druck[i] = 0;
        }
        if (getroffen) { versatz.x *= 1 - 2 * h; versatz.z *= 1 - 2 * h; }

        // Boden unter jedem Punkt, die Neigung einmal für den ganzen Körper
        const float E = .35f;
        float gx = (Hoehe(mitte.x + E, mitte.z) - Hoehe(mitte.x - E, mitte.z)) / (2 * E), gz = (Hoehe(mitte.x, mitte.z + E) - Hoehe(mitte.x, mitte.z - E)) / (2 * E);
        gx = Mathf.Clamp(gx, -1.7f, 1.7f);
        gz = Mathf.Clamp(gz, -1.7f, 1.7f);
        normale = new Vector3(-gx, 1, -gz).normalized;
        for (int i = 0; i < N; i++) unten[i] = Hoehe(x[i].x, x[i].z) - gx * x[i].x - gz * x[i].z;
        for (int i = 0; i < MITTEN.Length; i++) { var q = (x[MITTEN[i].a] + x[MITTEN[i].b]) * .5f; mitteUnten[i] = Hoehe(q.x, q.z) - gx * q.x - gz * q.z; }
        for (int i = 0; i < 2; i++) { var q = x[FERSE + i]; hackeUnten[i] = unten[FERSE + i]; }

        for (int r = 0; r < RUNDEN; r++)
        {
            Knochen();
            Grenzen();
            Abstaende();
            Aufsetzen(gx, gz);
        }

        float rau = griff != null ? griff(mitte.x, mitte.z) : .5f;
        if (art == 0) rau *= .6f; // Hüfte und Schulter gleiten, nichts verhakt sich
        if (liegt > 0) rau = Mathf.Max(rau, .6f);
        for (int i = 0; i < N; i++)
        {
            v[i] = (x[i] - alt[i]) / h;
            if (druck[i] > 0)
            {
                var laengs = Quer(v[i], normale);
                float m = laengs.magnitude, brems = rau * (liegt > 0 && i >= ELLE ? .35f : 1) * druck[i] / h; // im Liegen dürfen Arme und Beine noch in ihre Lage rutschen
                if (m > 1e-4f) v[i] -= laengs * Mathf.Min(1, brems / m);
                float ab = Vector3.Dot(v[i], normale);
                if (ab > .6f) v[i] -= normale * (ab - .6f) * .5f; // Der Körper federt nicht zurück wie ein Ball
                if (i <= HELM) getroffen = true;
            }
            float zuViel = (v[i] - vm).magnitude;
            if (zuViel > 8) v[i] = vm + (v[i] - vm) * (8 / zuViel);
        }
    }

    /// Muskeln können den Körper als Ganzes weder schieben noch drehen: Was sie an Schwung dazugegeben haben, kommt wieder weg
    void Ausgleich(Vector3 mitte, Vector3 vorher)
    {
        var zuviel = Mitte(v) - vorher;
        if (liegt > 0) zuviel = normale * Vector3.Dot(zuviel, normale); // im Liegen stützt er sich am Boden ab, nur abheben darf er nicht
        Vector3 drall = default;
        float traege = 0;
        for (int i = 0; i < N; i++)
        {
            v[i] -= zuviel;
            var r = x[i] - mitte;
            drall += Vector3.Cross(r, v[i] - vAlt[i]) / LEICHT[i];
            traege += r.sqrMagnitude / LEICHT[i];
        }
        drall /= traege * .667f;
        if (liegt > 0) drall = Quer(drall, normale);
        for (int i = 0; i < N; i++) v[i] -= Vector3.Cross(drall, x[i] - mitte);
    }
    void Stab(int a, int b, float kurz, float lang)
    {
        var d = x[b] - x[a];
        float m = d.magnitude;
        if (m >= kurz && m <= lang || m < 1e-5f) return;
        d *= ((m < kurz ? kurz : lang) - m) / (m * (LEICHT[a] + LEICHT[b]));
        x[a] -= d * LEICHT[a];
        x[b] += d * LEICHT[b];
    }
    static readonly float ZUR_BRUST = (RUMPF - Fahrer.HUEFTE).magnitude, ZUR_SCHULTER = Fahrer.SCHULTER.magnitude, ZUR_SPITZE = SPITZE.magnitude, ZUM_HELM = (Fahrer.HALS + HELMMITTE).magnitude,
        HELM_SCHULTER = (Fahrer.HALS + HELMMITTE - Fahrer.SCHULTER).magnitude, LANGSEITE = (RUMPF + Fahrer.SCHULTER - Fahrer.HUEFTE).magnitude,
        KREUZ = (RUMPF + Fahrer.SCHULTER - new Vector3(-Fahrer.HUEFTE.x, Fahrer.HUEFTE.y, Fahrer.HUEFTE.z)).magnitude;
    void Knochen()
    {
        Stab(HUEFTE, HUEFTE + 1, 2 * Fahrer.HUEFTE.x, 2 * Fahrer.HUEFTE.x);
        Stab(SCHULTER, SCHULTER + 1, 2 * Fahrer.SCHULTER.x, 2 * Fahrer.SCHULTER.x);
        Stab(BRUST, HELM, ZUM_HELM * .90f, ZUM_HELM * 1.01f);
        for (int i = 0; i < 2; i++)
        {
            Stab(HUEFTE + i, BRUST, ZUR_BRUST, ZUR_BRUST);
            Stab(BRUST, SCHULTER + i, ZUR_SCHULTER, ZUR_SCHULTER);
            Stab(HUEFTE + i, SCHULTER + i, LANGSEITE * .82f, LANGSEITE * 1.04f); // Rippen: so weit neigt und dreht sich der Rumpf
            Stab(HUEFTE + i, SCHULTER + 1 - i, KREUZ * .84f, KREUZ * 1.05f);
            Stab(SCHULTER + i, HELM, HELM_SCHULTER * .88f, HELM_SCHULTER * 1.10f);
            Stab(SCHULTER + i, ELLE + i, Fahrer.ARM_A, Fahrer.ARM_A);
            Stab(ELLE + i, HAND + i, Fahrer.ARM_B, Fahrer.ARM_B);
            Stab(SCHULTER + i, HAND + i, .200f, .535f); // Ellbogen 25 bis 136 Grad gebeugt
            Stab(HUEFTE + i, KNIE + i, Fahrer.BEIN_A, Fahrer.BEIN_A);
            Stab(KNIE + i, FERSE + i, Fahrer.BEIN_B, Fahrer.BEIN_B);
            Stab(HUEFTE + i, FERSE + i, .335f, .850f); // Knie 21 bis 134 Grad
            Stab(FERSE + i, ZEH + i, ZUR_SPITZE, ZUR_SPITZE);
        }
    }
    void Schiebe(int a, int b, int c, Vector3 d) { x[a] += d; x[b] += d; if (c >= 0) x[c] += d; }
    void Grenzen()
    {
        Rahmen(out _, out var B);
        // Rumpf: 50 Grad nach vorn, 18 nach hinten
        var mitteS = (x[SCHULTER] + x[SCHULTER + 1]) * .5f;
        var hoch = Quaternion.Inverse(B) * (mitteS - x[BRUST]);
        float vor = Mathf.Atan2(hoch.z, hoch.y) - .239f, darf = Mathf.Clamp(vor, -18 * Mathf.Deg2Rad, 50 * Mathf.Deg2Rad);
        if (vor != darf)
        {
            var d = B * (Quaternion.AngleAxis((darf - vor) * Mathf.Rad2Deg, Vector3.right) * hoch) - (mitteS - x[BRUST]);
            Schiebe(SCHULTER, SCHULTER + 1, HELM, d * .5f);
            Schiebe(HUEFTE, HUEFTE + 1, -1, d * .4f);
            x[BRUST] -= d * .5f;
        }
        var brust = Brust();
        // Hals: 40 Grad in jede Richtung
        var hals = Quaternion.Inverse(brust) * (x[HELM] - x[BRUST]) - Fahrer.HALS;
        float knick = Vector3.Angle(hals, HELMMITTE);
        if (knick > 40)
        {
            var d = Sacht(brust * (Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(hals, HELMMITTE), 1 - 40 / knick) * hals - hals), .04f);
            x[HELM] += d * .6f;
            Schiebe(SCHULTER, SCHULTER + 1, BRUST, d * -.4f);
        }
        var zurueck = Quaternion.Inverse(B);
        bool baeuchlings = Vector3.Dot(B * Vector3.forward, normale) < -.5f;
        for (int i = 0; i < 2; i++)
        {
            float s = i * 2 - 1;
            // Hüfte: 28 Grad nach hinten bis 122 nach vorn, 12 nach innen bis 52 nach außen
            var schenkel = zurueck * (x[KNIE + i] - x[HUEFTE + i]);
            float lang = schenkel.magnitude;
            schenkel /= Mathf.Max(lang, 1e-4f);
            float v0 = Mathf.Atan2(schenkel.z, -schenkel.y), a0 = Mathf.Asin(Mathf.Clamp(schenkel.x * s, -1, 1));
            if (v0 < -2.4f) v0 += 2 * Mathf.PI; // ganz oben herum heißt: zu weit nach vorn
            float v1 = Mathf.Clamp(v0, -28 * Mathf.Deg2Rad, 122 * Mathf.Deg2Rad), a1 = Mathf.Clamp(a0, -12 * Mathf.Deg2Rad, 52 * Mathf.Deg2Rad);
            if (v0 != v1 || a0 != a1)
            {
                var d = B * (new Vector3(s * Mathf.Sin(a1), -Mathf.Cos(a1) * Mathf.Cos(v1), Mathf.Cos(a1) * Mathf.Sin(v1)) * lang) - (x[KNIE + i] - x[HUEFTE + i]);
                d = Sacht(d, .05f);
                Schiebe(KNIE + i, FERSE + i, ZEH + i, d * .8f);
                x[HUEFTE + i] -= d * .2f;
            }
            // Das Knie zeigt höchstens 30 Grad nach innen und 80 nach außen (auf dem Bauch liegt es seitlich auf), der Ellbogen 105 Grad zur Seite
            var bein = (x[FERSE + i] - x[HUEFTE + i]).normalized;
            Kegel(HUEFTE + i, KNIE + i, FERSE + i, Knierichtung(B, (x[KNIE + i] - x[HUEFTE + i]).normalized, s * (baeuchlings ? 1.4f : .47f)), baeuchlings ? .42f : .57f);
            // Schulter: Der Arm kommt nicht hinter den Rücken und nicht quer durch die Brust
            var arm = Quaternion.Inverse(brust) * (x[ELLE + i] - x[SCHULTER + i]) / Fahrer.ARM_A;
            var a = new Vector3(s * Mathf.Max(arm.x * s, -.30f), arm.y, Mathf.Max(arm.z, -.62f));
            if ((a - arm).sqrMagnitude > 1e-6f)
            {
                var d = brust * (a.normalized * Fahrer.ARM_A) - (x[ELLE + i] - x[SCHULTER + i]);
                Schiebe(ELLE + i, HAND + i, -1, Sacht(d, .05f));
            }
            Kegel(SCHULTER + i, ELLE + i, HAND + i, brust * new Vector3(s * .6f, -.6f, -.45f), -.259f);
            // Fuß: 16 Grad angezogen bis 38 gestreckt, 18 Grad zur Seite
            var schien = (x[FERSE + i] - x[KNIE + i]).normalized;
            var knie = Quer(Beugt(HUEFTE + i, KNIE + i, FERSE + i, Knierichtung(B, bein, 0)), schien).normalized;
            var rechts = Vector3.Cross(-schien, knie);
            var z = x[ZEH + i] - x[FERSE + i];
            float ab = Vector3.Dot(z, schien), nachVorn = Vector3.Dot(z, knie), quer = Vector3.Dot(z, rechts);
            float nick = Mathf.Atan2(ab, Mathf.Sqrt(nachVorn * nachVorn + quer * quer)), dreh = Mathf.Atan2(quer, nachVorn);
            float nick1 = Mathf.Clamp(nick, 6 * Mathf.Deg2Rad, 60 * Mathf.Deg2Rad), dreh1 = Mathf.Clamp(dreh, -18 * Mathf.Deg2Rad, 18 * Mathf.Deg2Rad); // 22 Grad = Sohle quer zum Schienbein
            if (nick != nick1 || dreh != dreh1)
            {
                var d = (schien * Mathf.Sin(nick1) + (knie * Mathf.Cos(dreh1) + rechts * Mathf.Sin(dreh1)) * Mathf.Cos(nick1)) * ZUR_SPITZE - z;
                d = Sacht(d, .03f);
                x[ZEH + i] += d * .75f;
                x[FERSE + i] -= d * .25f;
            }
        }
    }
    /// Dreht ein Gelenk um die Linie zwischen seinen Enden zurück, bis es höchstens so weit von vorn abweicht (kosinus)
    void Kegel(int a, int k, int c, Vector3 vorn, float kosinus)
    {
        var u = (x[c] - x[a]).normalized;
        var q = Quer(x[k] - x[a], u);
        vorn = Quer(vorn, u).normalized;
        float m = q.magnitude;
        if (m < 1e-4f || vorn.sqrMagnitude < .5f) return;
        float cos = Vector3.Dot(q, vorn) / m;
        if (cos >= kosinus) return;
        var seitlich = Quer(q, vorn).normalized;
        if (seitlich.sqrMagnitude < .5f) seitlich = Vector3.Cross(u, vorn);
        x[k] += Sacht((vorn * kosinus + seitlich * Mathf.Sqrt(1 - kosinus * kosinus)) * m - q, .015f);
    }
    /// Arme und Beine gehen nicht durch Rumpf, Helm und einander
    void Abstaende()
    {
        Stab(KNIE, KNIE + 1, .150f, 9);
        Stab(FERSE, FERSE + 1, .150f, 9);
        Stab(HAND, HAND + 1, .100f, 9);
        var becken = (x[HUEFTE] + x[HUEFTE + 1]) * .5f;
        for (int i = 0; i < 2; i++)
        {
            Stab(HAND + i, HELM, .205f, 9);
            Stab(ELLE + i, HELM, .200f, 9);
            Stab(KNIE + i, HELM, .235f, 9);
            Stab(KNIE + i, BRUST, .225f, 9);
            for (int p = ELLE + i; p <= HAND + i; p += 2)
            {
                var achse = x[BRUST] - becken;
                float t = Mathf.Clamp(Vector3.Dot(x[p] - becken, achse) / Mathf.Max(achse.sqrMagnitude, 1e-4f), -.1f, 1.4f);
                var d = x[p] - becken - achse * t;
                float m = d.magnitude;
                if (m < .175f && m > 1e-4f) x[p] += d * ((.175f - m) / m);
            }
        }
    }
    void Aufsetzen(float gx, float gz)
    {
        for (int i = 0; i < N; i++)
        {
            float fehlt = DICK[i] - (x[i].y - unten[i] - gx * x[i].x - gz * x[i].z) * normale.y;
            if (fehlt <= 0) continue;
            x[i] += normale * fehlt;
            druck[i] += fehlt;
        }
        for (int i = 0; i < MITTEN.Length; i++)
        {
            var (a, b, dick) = MITTEN[i];
            var q = (x[a] + x[b]) * .5f;
            float fehlt = dick - (q.y - mitteUnten[i] - gx * q.x - gz * q.z) * normale.y;
            if (fehlt <= 0) continue;
            x[a] += normale * fehlt;
            x[b] += normale * fehlt;
            druck[a] += fehlt * .5f;
            druck[b] += fehlt * .5f;
        }
        for (int i = 0; i < 2; i++)
        {
            var schien = (x[FERSE + i] - x[KNIE + i]).normalized;
            var hacke = Fuss(x[ZEH + i] - x[FERSE + i], schien) * HACKE;
            var q = x[FERSE + i] + hacke;
            float fehlt = .022f - (q.y - hackeUnten[i] - gx * q.x - gz * q.z) * normale.y;
            if (fehlt <= 0) continue;
            x[FERSE + i] += normale * fehlt;
            x[ZEH + i] += normale * fehlt * .5f;
            druck[FERSE + i] += fehlt;
        }
    }

    // ---------- Auf die Knochen ----------
    /// Lage des Körpers (Hüftmitte) und Drehung der Gelenke darüber
    public void Rumpf(out Vector3 ort, out Quaternion becken, out Quaternion torso, out Quaternion brust, out Quaternion kopf)
    {
        Rahmen(out var mitte, out var B);
        var C = Brust();
        // Die Beugung verteilt sich auf Becken, Lende und Brust. Der Anteil des Beckens hält das Brustgelenk dort, wo die Rechnung es hat
        var q = Quaternion.Inverse(B) * C;
        becken = B * Quaternion.Inverse(Quaternion.Slerp(Quaternion.identity, q, .30f));
        var mitten = B * Quaternion.Slerp(Quaternion.identity, q, .155f);
        torso = Quaternion.Inverse(becken) * mitten;
        brust = Quaternion.Inverse(mitten) * C;
        ort = mitte - becken * new Vector3(0, Fahrer.HUEFTE.y, 0);
        var oben = ort + becken * Fahrer.LENDE + mitten * Fahrer.BRUST + C * Fahrer.HALS;
        kopf = Quaternion.FromToRotation(HELMMITTE, Quaternion.Inverse(C) * (x[HELM] - oben));
        float w = Quaternion.Angle(Quaternion.identity, kopf);
        if (w > 45) kopf = Quaternion.Slerp(Quaternion.identity, kopf, 45 / w);
        kopf *= Quaternion.AngleAxis(haltung[KOPF_DREH], Vector3.up);
    }
    public Vector3 Hand(int i) => x[HAND + i];
    public Vector3 Elle(int i) => x[ELLE + i];
    public Vector3 Knie(int i) => x[KNIE + i];
    public Vector3 Ferse(int i) => x[FERSE + i];
    /// Zwischen den Rechenrunden drückt der Boden die Spitze etwas über die Grenze, zu sehen ist das nie
    public Quaternion Fuss(int i)
    {
        var schien = (x[FERSE + i] - x[KNIE + i]).normalized;
        var z = (x[ZEH + i] - x[FERSE + i]).normalized;
        float ab = Vector3.Dot(z, schien), darf = Mathf.Clamp(ab, .10f, .87f);
        if (ab != darf) z = schien * darf + Quer(z, schien).normalized * Mathf.Sqrt(1 - darf * darf);
        return Fuss(z, schien);
    }
}
