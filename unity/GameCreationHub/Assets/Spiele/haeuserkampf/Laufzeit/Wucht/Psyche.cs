using System.Collections.Generic;
using Kampf;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Brett = Kampf.Lage; // Motocross hat eine eigene Klasse „Lage“

/// Was das Töten mit dem Spieler macht: Ohr, Blick, Atem, Hände.
///   Loch       nach einem nahen Kopftreffer: Die Welt fällt dumpf weg, es pfeift, die Farbe geht, dann hört man sich atmen
///   Last       steigt mit jedem Tod: schwerer Atem, Herzschlag, unruhige Hände, enger und kälter werdendes Bild
///   Widerhall  ganz selten, wenn es lange still war: ein ferner Schrei, ein Schatten am Rand
/// Bild: eigene Volumen über der Stimmung der Szene (1), der Innenräume (5) und des Hubs (50). Jedes hat feste Werte, nur das Gewicht ändert sich
[DefaultExecutionOrder(400)] // nach Kaempfer (stellt die Kamera), vor EgoAnsicht (liest sie)
public class Psyche : WuchtTeil
{
    /// Innere Last 0…1, bleibt nach dem Ende der Mission stehen
    public static float Last { get; private set; }
    public static Psyche Eins { get; private set; }
    /// So viel nimmt man in den nächsten Einsatz mit
    const float MITNEHMEN = .4f;

    const float NAH = 14, UMKREIS = 45;
    /// Abklingzeit des Lochs (s): im Gefecht, beim letzten Toten, bei einem Wehrlosen
    const float PAUSE_GEFECHT = 24, PAUSE_LETZTER = 12, PAUSE_WEHRLOS = 6;
    /// Zittern im Visier bei voller Last, in Grad (auf 30 m rund 10 cm)
    const float ZITTERN = .2f;

    PsycheLast last;
    PsycheOhr ohr;
    Volume druck, loch, schatten;
    Vignette schattenRand;
    VolumeProfile[] profile;
    readonly Dictionary<Gegner, (Leidstand stand, float seit)> stand = new();
    readonly System.Random zufall = new();
    Gegner geradeGetroffen;
    int geradeBild = -1;
    // Loch
    float lochZeit = 99, lochDauer = 1, lochTiefe, lochZuletzt = -99, nachatem;
    int loecher;
    bool luft = true;
    // Ruhe und Widerhall
    float uhr, stille, naechsterHall = 60, hallZeit = 99, hallSeite, blickInsFeld;
    bool feindNah;
    float da; // eigene Klänge ein- und ausblenden
    bool gestellt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Anfang() { Last = 0; Eins = null; }

    public override void Beginne()
    {
        Eins = this;
        last = new PsycheLast(wucht.pruefung ? 0 : Last * MITNEHMEN);
        Last = last.Wert;
        naechsterHall = 50 + 40 * (float)zufall.NextDouble();
        Volumen();
        var zuhoerer = wucht.kamera ? wucht.kamera.GetComponent<AudioListener>() : null;
        if (!zuhoerer) zuhoerer = FindAnyObjectByType<AudioListener>();
        if (zuhoerer && !zuhoerer.TryGetComponent(out ohr)) ohr = zuhoerer.gameObject.AddComponent<PsycheOhr>();
        Brett.Getroffen += Getroffen;
        Brett.Getoetet += Getoetet;
        Brett.Laerm += Laerm;
        Leid.Gewechselt += Gewechselt;
        Leid.Laut += Laut;
        if (wucht.kaempfer) wucht.kaempfer.Getroffen += SelbstGetroffen;
    }
    void OnDestroy()
    {
        Brett.Getroffen -= Getroffen;
        Brett.Getoetet -= Getoetet;
        Brett.Laerm -= Laerm;
        Leid.Gewechselt -= Gewechselt;
        Leid.Laut -= Laut;
        if (wucht && wucht.kaempfer) wucht.kaempfer.Getroffen -= SelbstGetroffen;
        if (profile != null) foreach (var p in profile) if (p) CoreUtils.Destroy(p);
        if (Eins == this) Eins = null;
    }

    // ---------- Bild ----------
    void Volumen()
    {
        profile = new VolumeProfile[3];
        druck = Schicht(0, "Psyche Druck", 95, out var p);
        Farbe(p, -42, 6, new Color(.86f, .94f, 1));
        Rand(p, .44f, .6f);
        Korn(p, .34f);
        p.Add<ChromaticAberration>().intensity.Override(.10f);
        loch = Schicht(1, "Psyche Loch", 96, out p);
        Farbe(p, -88, -8, new Color(.90f, .95f, 1));
        Rand(p, .50f, .8f);
        Korn(p, .42f);
        p.Add<ChromaticAberration>().intensity.Override(.28f);
        schatten = Schicht(2, "Psyche Schatten", 97, out p);
        schattenRand = Rand(p, .52f, .9f);
        Korn(p, .55f);
    }
    Volume Schicht(int nr, string name, float rang, out VolumeProfile p)
    {
        var o = new GameObject(name);
        o.transform.SetParent(transform, false);
        o.layer = 0; // die Ebene, auf die auch die Stimmung der Szene hört
        var v = o.AddComponent<Volume>();
        v.isGlobal = true;
        v.priority = rang;
        v.weight = 0;
        v.enabled = false;
        v.sharedProfile = p = profile[nr] = ScriptableObject.CreateInstance<VolumeProfile>();
        return v;
    }
    static void Farbe(VolumeProfile p, float saettigung, float kontrast, Color filter)
    {
        var c = p.Add<ColorAdjustments>();
        c.saturation.Override(saettigung);
        c.contrast.Override(kontrast);
        c.colorFilter.Override(filter);
    }
    static Vignette Rand(VolumeProfile p, float staerke, float weich)
    {
        var v = p.Add<Vignette>();
        v.intensity.Override(staerke);
        v.smoothness.Override(weich);
        return v;
    }
    static void Korn(VolumeProfile p, float staerke) => p.Add<FilmGrain>().intensity.Override(staerke);
    static void Gewicht(Volume v, float g)
    {
        bool an = g > .003f;
        if (v.enabled != an) v.enabled = an;
        v.weight = an ? g : 0;
    }

    // ---------- Was passiert ist ----------
    void Getroffen(Gegner g, Treffer t) { geradeGetroffen = g; geradeBild = Time.frameCount; }
    void SelbstGetroffen(Treffer t) { stille = 0; last.Errege(.35f); }
    void Laerm(Vector3 ort, float weite, Seite von) { if (weite >= 14) stille = 0; }
    void Gewechselt(Gegner g, Leidstand s, Treffer t)
    {
        // Den Zustand vor dem Tod braucht Getoetet noch, egal welche Meldung zuerst kommt
        if (s == Leidstand.Tot || !g) return;
        if (!stand.TryGetValue(g, out var alt) || alt.stand != s) stand[g] = (s, uhr);
    }
    void Laut(Gegner g, string art, float staerke)
    {
        if (!g || art is not ("flehen" or "name" or "wimmern")) return;
        stille = Mathf.Min(stille, 6);
        float m = Abstand(g);
        if (m < NAH) last.Errege(.45f * staerke * (1 - m / NAH));
    }
    float Abstand(Gegner g) => wucht.kamera ? Vector3.Distance(g.transform.position + Vector3.up, wucht.kamera.transform.position) : 99;

    void Getoetet(Gegner g, Treffer t)
    {
        stille = 0;
        if (!g || gestellt) return;
        bool spieler = t.von == Seite.Spieler, direkt = geradeGetroffen == g && geradeBild == Time.frameCount;
        // Wer in derselben Salve erst umfällt und dann stirbt, war noch nicht wehrlos: Man konnte es nicht sehen
        bool amBoden = false, ergeben = false;
        if (stand.Remove(g, out var vorher) && uhr - vorher.seit > .7f) { amBoden = vorher.stand == Leidstand.AmBoden; ergeben = vorher.stand == Leidstand.Ergeben; }
        float meter = Abstand(g);
        bool kopf = t.zone == Zone.Kopf && !t.explosion;
        last.Dazu(PsycheLast.Gewicht(meter, kopf, amBoden, ergeben, direkt, spieler));
        Last = last.Wert;
        if (spieler && direkt && !t.explosion && meter < NAH && (kopf || amBoden || ergeben)) Loch(amBoden || ergeben, !FeindeDa(g));
    }
    bool FeindeDa(Gegner ohne = null)
    {
        if (!wucht.kamera) return false;
        var hier = wucht.kamera.transform.position;
        var l = Brett.gegner;
        for (int i = 0; i < l.Count; i++)
        {
            var g = l[i];
            if (g && g != ohne && g.Lebt && g.Kampffaehig && (g.transform.position - hier).sqrMagnitude < UMKREIS * UMKREIS) return true;
        }
        return false;
    }

    // ---------- Der Moment danach ----------
    void Loch(bool wehrlos, bool letzter)
    {
        if (wucht.pruefung) return;
        float pause = wehrlos ? PAUSE_WEHRLOS : letzter ? PAUSE_LETZTER : PAUSE_GEFECHT + Mathf.Min(20, loecher * 2);
        if (uhr - lochZuletzt < pause) return;
        loecher++;
        lochZuletzt = uhr;
        lochZeit = 0;
        lochDauer = letzter ? wehrlos ? 5.2f : 4.2f : wehrlos ? 1.6f : 1.1f;
        lochTiefe = letzter ? 1 : wehrlos ? .7f : .55f;
        luft = false;
        Zeitlupe.Los(letzter ? .14f : .07f, .3f);
    }

    // ---------- Je Bild ----------
    void LateUpdate()
    {
        if (last == null || gestellt || Time.timeScale <= 0) { if (!gestellt) Stumm(); return; }
        // In echter Zeit, damit die Zeitlupe das Loch nicht dehnt; der Zeitraffer der Prüfungen zählt mit
        float dt = wucht.pruefung ? Time.deltaTime : Mathf.Min(.1f, Time.unscaledDeltaTime);
        uhr += dt;
        var k = wucht.kaempfer;
        bool spielt = wucht.einsatz && wucht.einsatz.Laeuft && k && k.aktiv, lebt = !k || k.Lebt;
        if (spielt) { last.Schritt(dt); Last = last.Wert; }

        // ---------- Loch ----------
        lochZeit += dt;
        float x = lochZeit - .13f, D = lochDauer, farbe = 0, dumpf = 0, leise = 0, pfeif = 0; // erst der Knall, dann das Nichts
        if (x > 0 && x < D * 1.5f)
        {
            float weg = 1 - Weich((x / D - .35f) / .65f);
            dumpf = lochTiefe * Mathf.Min(1, x / .06f) * weg;
            leise = lochTiefe * Mathf.Min(1, x / .06f) * Mathf.Lerp(.9f, .45f, Weich((x - .25f) / .5f)) * weg;
            farbe = lochTiefe * Weich(x / .18f) * weg;
            pfeif = lochTiefe * Weich((x - .1f) / .35f) * (1 - Weich((x / D - .4f) / 1.1f));
            if (!luft && x > Mathf.Min(1.1f, D * .3f))
            {   // der erste Zug danach
                luft = true;
                nachatem = lochTiefe;
                if (ohr) ohr.Klang.Luftholen(loecher + 3);
            }
        }
        nachatem *= Mathf.Exp(-dt / 5);
        float L = last.Wert, E = last.Erregung, druck01 = Weich((L - .12f) / .8f);

        // ---------- Ruhe ----------
        blickInsFeld -= dt;
        if (blickInsFeld <= 0) { blickInsFeld = .5f; feindNah = FeindeDa(); }
        stille = feindNah || !spielt ? 0 : stille + dt;
        if (!wucht.pruefung) Widerhall(dt, L, lebt && spielt);
        float hall = Glocke(hallZeit / 2.6f);

        // ---------- Bild ----------
        // Nach dem Abschluss bleibt die Ergebnistafel lesbar, das Bild dahinter kalt
        Gewicht(druck, druck01 * (.72f + .28f * E));
        Gewicht(loch, farbe);
        bool rand = hall > 0 && Einstellungen.kopfbewegung > 0;
        if (rand) schattenRand.center.Override(new Vector2(.5f - hallSeite * .2f * hall, .5f)); // die dunkle Seite liegt dem Mittelpunkt gegenüber
        Gewicht(schatten, rand ? hall * .8f : 0);

        // ---------- Ton ----------
        da = Mathf.MoveTowards(da, !lebt ? 0 : spielt ? 1 : 0, dt * (!lebt ? 1.5f : spielt ? 1 : .25f));
        if (ohr)
        {
            var o = ohr.Klang;
            float wuehlt = druck01 * (.25f + .75f * E);
            o.laut = AudioListener.volume;
            o.dumpf = Mathf.Max(dumpf, .12f * wuehlt * da) * (lebt ? 1 : 0);
            o.leise = lebt ? leise : 0;
            o.pfeifen = pfeif * da;
            o.atem = Mathf.Clamp01(Mathf.Max(nachatem, wuehlt * .85f)) * (luft ? da : 0);
            o.muehe = Mathf.Clamp01(.3f + .5f * druck01 + .3f * E);
            o.zittern = Mathf.Clamp01(.3f * nachatem + L);
            o.herz = Mathf.Clamp01(Mathf.Max(lochTiefe * .8f * nachatem, Weich((L - .3f) / .6f) * (.15f + .85f * E))) * da;
            o.puls = 66 + 34 * L + 28 * E;
        }
        if (spielt && lebt && !wucht.pruefung) Haende(druck01, E);
    }
    void Stumm()
    {   // Pause: Der eigene Kopf schweigt, die Welt klingt normal
        if (!ohr) return;
        var o = ohr.Klang;
        o.dumpf = o.leise = o.pfeifen = o.atem = o.herz = 0;
    }

    /// Kaempfer stellt die Kamera jedes Bild neu, hier kommt nur die Abweichung dazu. Die Kugel fliegt dorthin, wo das Visier wirklich steht
    void Haende(float druck01, float erregung)
    {
        var k = wucht.kaempfer;
        if (Time.deltaTime <= 0 || k.Bildkamera || !wucht.kamera || !wucht.waffen) return;
        float stark = druck01 * (.5f + .5f * erregung) * wucht.waffen.Zielen01 * Mathf.Clamp01(Einstellungen.kopfbewegung);
        if (stark < .01f) return;
        var c = wucht.kamera;
        // Im Fernrohr sieht jede Bewegung größer aus: gleich viel im Bild, nicht im Winkel
        float a = ZITTERN * stark * Mathf.Clamp(c.fieldOfView / Mathf.Max(1, Einstellungen.sichtfeld), .12f, 1) * (k.Geduckt ? .6f : 1), z = uhr;
        float Welle(float tempo, float reihe) => Mathf.PerlinNoise(z * tempo, reihe) * 2 - 1;
        c.transform.rotation *= Quaternion.Euler(a * (Welle(1.1f, 31.7f) + .22f * Welle(8, 5.3f)), a * (Welle(.9f, 57.1f) + .22f * Welle(7, 83.9f)), 0);
    }

    // ---------- Widerhall ----------
    /// Nur wenn es lange still war, nie zweimal kurz hintereinander, kommt weich und geht weich
    void Widerhall(float dt, float L, bool darf)
    {
        hallZeit += dt;
        if (!darf || L < .3f || stille < 14 || uhr - lochZuletzt < 20) return;
        naechsterHall -= dt * Mathf.Lerp(.6f, 1.3f, L);
        if (naechsterHall > 0) return;
        naechsterHall = 75 + 90 * (float)zufall.NextDouble();
        hallZeit = 0;
        hallSeite = zufall.Next(2) == 0 ? -1 : 1;
        last.Errege(.3f);
        if (ohr) ohr.Klang.Widerhall(zufall.Next(3), hallSeite);
    }

    /// Für Bilder und Prüfungen: fester Zustand statt Ablauf (loch01 = Farbe weg, schatten01 = dunkler Rand rechts)
    public void Stelle(float last01, float loch01, float schatten01 = 0)
    {
        gestellt = true;
        last.Setze(last01, 1);
        Last = last.Wert;
        Gewicht(druck, Weich((last01 - .12f) / .8f));
        Gewicht(loch, Mathf.Clamp01(loch01));
        schattenRand.center.Override(new Vector2(.5f - .2f * schatten01, .5f));
        Gewicht(schatten, schatten01 * .8f);
        Stumm();
    }

    static float Weich(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); }
    /// 0 → 1 → 0, an beiden Enden weich
    static float Glocke(float t) => t <= 0 || t >= 1 ? 0 : Weich(t * 2.5f) * Weich((1 - t) * 1.8f);
}
