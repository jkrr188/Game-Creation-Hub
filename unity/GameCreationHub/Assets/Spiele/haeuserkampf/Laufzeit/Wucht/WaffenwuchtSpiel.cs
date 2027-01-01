using System.Collections.Generic;
using Kampf;
using UnityEngine;
using Brett = Kampf.Lage;

/// Härte des Schusses für den Spieler: Stoß in den Blick, Licht und Druck im Raum, Antwort der Häuser, Treffer aus der Nähe und aus der Ferne,
/// leichtes Pfeifen nach Dauerfeuer im Zimmer und die eine Sekunde Stille nach dem letzten Schuss.
/// Das große Pfeifen und die Farbe nach einem nahen Kopftreffer macht Gewissen
[DefaultExecutionOrder(300)] // nach Kaempfer (stellt die Kamera), vor EgoAnsicht
public class WaffenwuchtSpiel : MonoBehaviour
{
    public Kaempfer kaempfer;
    public Camera kamera;
    /// Zählt dieser Gegner noch als Kämpfer? Wer aufgegeben hat, nicht
    public System.Func<Gegner, bool> kaempft = g => g.Kaempft;

    /// Vor Bewaffnung.Starte aufrufen, sonst fehlen die harten Klänge
    public static WaffenwuchtSpiel Baue(GameObject o, Kaempfer k, Camera c)
    {
        WaffenKlang.hart = true;
        var x = o.AddComponent<WaffenwuchtSpiel>();
        x.kaempfer = k; x.kamera = c;
        x.Beginne();
        return x;
    }

    const float NAH = 9, UMKREIS = 60, FASSADE = 38, DECKE = 7;
    const float STILLE_AB = .12f, STILLE_BIS = 1.15f, STILLE_ZURUECK = 2.5f, STILLE_LAUT = .15f;

    readonly WaffenwuchtRechnung stoss = new();
    // Umgebung: drei Strahlen nach oben, acht rundum, je Bild zwei davon
    static readonly Vector3[] STRAHLEN = Strahlen();
    readonly float[] weit = new float[STRAHLEN.Length];
    int strahl;
    float innen, enge, dosis, pfeifen, pfeifSperre, ruckIn = -1, ruckStark, letzterSchuss = -9;
    Vector3 raumMitte;
    AudioSource ohr;

    bool gefecht;
    float pruefIn = -1, stille = -1, weltLaut = 1, letzterFall = -9;
    readonly List<AudioSource> welt = new(), fund = new();
    readonly List<float> voll = new(), gesetzt = new();

    static Vector3[] Strahlen()
    {
        var l = new Vector3[11];
        for (int i = 0; i < 3; i++) l[i] = Quaternion.Euler(0, i * 120, 0) * Quaternion.Euler(-65, 0, 0) * Vector3.forward;
        for (int i = 0; i < 8; i++) l[3 + i] = Quaternion.Euler(0, i * 45, 0) * Vector3.forward;
        return l;
    }

    void Beginne()
    {
        for (int i = 0; i < weit.Length; i++) weit[i] = 99;
        ohr = new GameObject("Ohr").AddComponent<AudioSource>();
        ohr.transform.SetParent(transform, false);
        ohr.playOnAwake = false;
        ohr.loop = true;
        ohr.spatialBlend = 0;
        ohr.volume = 0;
        EgoAnsicht.Gefeuert += Gefeuert;
        Brett.Getroffen += Getroffen;
        Brett.Getoetet += Getoetet;
        Brett.Laerm += Laerm;
        Regie.HatAufgegeben += Aufgegeben;
    }
    void OnDestroy()
    {
        EgoAnsicht.Gefeuert -= Gefeuert;
        Brett.Getroffen -= Getroffen;
        Brett.Getoetet -= Getoetet;
        Brett.Laerm -= Laerm;
        Regie.HatAufgegeben -= Aufgegeben;
        WaffenKlang.hart = false;
    }

    // ---------- Eigener Schuss ----------
    void Gefeuert(WaffenStand s, Vector3 muendung)
    {
        float t = Time.time, schnell = Mathf.Clamp01(1 - (t - letzterSchuss) / .2f);
        letzterSchuss = t;
        stoss.Schuss(s.stoss * Mathf.Min(2, s.w.recoil) * (s.leise ? .7f : 1), innen);
        if (s.leise) return;
        dosis += Mathf.Clamp(s.stoss / .55f, .6f, 2.5f) * innen * (.6f + .4f * enge);
        // Das Feuer an der Mündung wird dicht an Wänden gedrosselt und lässt den Raum dunkel: ein zweites Licht aus seiner Mitte.
        // Im Dauerfeuer schwächer, sonst flackert das ganze Bild
        if (innen > .3f && s.feuer > .3f)
            Wirkung.Eins.Leuchte(raumMitte, (s.Gross ? 42000 : 24000) * Mathf.Min(1.2f, s.feuer) * innen * (1 - .55f * schnell), .07f, 12);
    }

    // ---------- Treffer ----------
    void Getroffen(Gegner g, Treffer t)
    {
        if (t.von != Seite.Spieler || t.explosion || t.zone == Zone.Schild || !kamera) return;
        var auge = kamera.transform.position;
        var d = t.ort - auge;
        float weg = d.magnitude, nah = Mathf.Clamp01((NAH - weg) / (NAH - 2));
        bool kopf = t.zone == Zone.Kopf;
        // Erst der Knall, dann der Einschlag: nah fast zugleich, auf weite Entfernung um Flugzeit und Schallweg später
        float ab = .05f + weg / 343 + (weg > 30 ? weg / 750 : 0);
        var ort = auge + (weg > .01f ? d / weg : kamera.transform.forward) * Mathf.Min(weg, 4);
        WaffenKlang.Eins.Spiele(kopf ? "trifft:kopf" : "trifft:rumpf", ort, Mathf.Lerp(Mathf.Lerp(.6f, .35f, (weg - 30) / 170), .9f, nah), Mathf.Min(ab, 1.5f), Mathf.Lerp(.84f, 1, nah), nah > 0);
        if (nah <= 0) return;
        ruckIn = ab;
        ruckStark = nah * (kopf ? 1 : .6f);
    }

    void Getoetet(Gegner g, Treffer t)
    {
        GegnerAus();
        // Hier übernimmt Gewissen das Ohr
        if (t.zone == Zone.Kopf && !t.explosion && kamera && (t.ort - kamera.transform.position).sqrMagnitude < NAH * NAH) pfeifSperre = 6;
    }
    /// Ein Gegner kämpft nicht mehr (tot, am Boden, ergeben): War er der letzte, folgt die Stille
    void Aufgegeben(Polizist p) => GegnerAus();
    public void GegnerAus() { pruefIn = .12f; letzterFall = Time.time; }

    // ---------- Stille nach dem Gefecht ----------
    void Laerm(Vector3 ort, float weite, Seite von)
    {
        if (weite < 14) return; // Schritte
        gefecht = true;
        if (Time.time - letzterFall < 2) pruefIn = .3f; // die Salve läuft noch nach: Die Stille beginnt erst nach dem wirklich letzten Schuss
        if (stille is >= 0 and < STILLE_BIS) stille = STILLE_BIS; // es geht weiter: Die Welt kommt zurück
    }
    bool KampfDa()
    {
        var hier = kamera ? kamera.transform.position : transform.position;
        var l = Brett.gegner;
        for (int i = 0; i < l.Count; i++)
            if (l[i] && kaempft(l[i]) && l[i] is Polizist { hirn: { } h } && h.zustand is Zustand.Alarm or Zustand.Kampf or Zustand.Deckung && (l[i].transform.position - hier).sqrMagnitude < UMKREIS * UMKREIS)
                return true;
        return false;
    }
    Weltklang[] welten;
    Sendewagen[] wagen;
    void Beruhige()
    {
        welten ??= FindObjectsByType<Weltklang>(FindObjectsSortMode.None); // einmal suchen, in einer großen Szene dauert das
        wagen ??= FindObjectsByType<Sendewagen>(FindObjectsSortMode.None);
        if (stille < 0)
        {
            welt.Clear(); voll.Clear(); gesetzt.Clear();
            foreach (var w in welten) if (w) 
            {
                w.GetComponentsInChildren(fund);
                if (w.TryGetComponent(out Menschenklang m)) fund.RemoveAll(m.Gehoert); // der Ton im Ohr und die Stimmen bleiben
                welt.AddRange(fund);
            }
            foreach (var w in wagen) if (w) { w.GetComponentsInChildren(fund); welt.AddRange(fund); }
            foreach (var q in welt) { voll.Add(q.volume); gesetzt.Add(q.volume); }
        }
        stille = 0;
    }
    /// Wind, ferne Gefechte, Feuer und Funk treten zurück. Was ihr Besitzer inzwischen neu einstellt, gilt danach weiter
    void Stille(float dt)
    {
        if (stille < 0) return;
        stille += dt;
        float f = weltLaut = stille < STILLE_BIS ? Mathf.MoveTowards(weltLaut, STILLE_LAUT, dt / STILLE_AB) : Mathf.MoveTowards(weltLaut, 1, dt / STILLE_ZURUECK);
        for (int i = 0; i < welt.Count; i++)
        {
            var q = welt[i];
            if (!q) continue;
            if (Mathf.Abs(q.volume - gesetzt[i]) > 1e-4f) voll[i] = q.volume;
            q.volume = gesetzt[i] = voll[i] * f * f;
        }
        if (stille < STILLE_BIS || f < 1) return;
        stille = -1;
        welt.Clear();
    }

    // ---------- Umgebung ----------
    void Umsehen(float dt)
    {
        var auge = kamera.transform.position;
        for (int k = 0; k < 2; k++)
        {
            strahl = (strahl + 1) % STRAHLEN.Length;
            weit[strahl] = Physics.Raycast(auge, STRAHLEN[strahl], out var h, strahl < 3 ? DECKE : FASSADE, Ebene.WELT, QueryTriggerInteraction.Ignore) ? h.distance : 99;
        }
        int dach = 0, waende = 0, fassaden = 0;
        float raum = 0, strasse = 0;
        var mitte = Vector3.zero;
        for (int i = 0; i < 3; i++) if (weit[i] < DECKE) dach++;
        for (int i = 3; i < weit.Length; i++)
        {
            if (weit[i] < 13) waende++;
            if (weit[i] < FASSADE) { fassaden++; strasse += weit[i]; }
            float w = Mathf.Min(weit[i], 8);
            raum += w / 8;
            mitte += STRAHLEN[i] * w;
        }
        float soll = Mathf.Clamp01((dach - .9f) / 1.6f) * Mathf.Clamp01((waende - 3) / 3f);
        innen = Mathf.MoveTowards(innen, soll, dt * 4);
        enge = 1 - Mathf.Clamp01((raum - 2.2f) / 4);
        raumMitte = auge + mitte / 8 * .8f + Vector3.up * .25f;
        var kl = WaffenKlang.Eins;
        kl.innen = innen;
        kl.fassaden = Mathf.Clamp01(fassaden / 5f);
        kl.echo = fassaden > 0 ? Mathf.Clamp(2 * strasse / fassaden / 343 - .03f, .005f, .14f) : .1f; // der Nachhall selbst beginnt erst nach rund 30 ms
    }

    void Pfeife(float dt)
    {
        dosis *= Mathf.Exp(-dt / 3.5f);
        pfeifSperre -= dt;
        float soll = pfeifSperre > 0 ? 0 : Mathf.Clamp01((dosis - 4) / 6);
        pfeifen = soll > pfeifen ? Mathf.MoveTowards(pfeifen, soll, dt * 4) : Mathf.Lerp(soll, pfeifen, Mathf.Exp(-dt / (pfeifSperre > 0 ? .15f : 1.8f)));
        if (pfeifen < .01f) { if (ohr.isPlaying) ohr.Stop(); return; }
        ohr.volume = .2f * pfeifen * WaffenKlang.laut;
        if (ohr.isPlaying) return;
        if (!ohr.clip) ohr.clip = WaffenKlang.Eins.Clip("ohr");
        if (ohr.clip) ohr.Play();
    }

    // ---------- Je Bild ----------
    void LateUpdate()
    {
        float dt = Time.deltaTime;
        var c = kamera;
        var k = kaempfer;
        if (dt <= 0 || !c || !k) { if (ohr && ohr.isPlaying) ohr.Pause(); return; } // Pause: Kaempfer stellt die Kamera nicht neu, hier darf nichts dazukommen
        Umsehen(dt);
        Pfeife(dt);
        if (pruefIn > 0 && (pruefIn -= dt) <= 0 && gefecht && !KampfDa())
        {
            gefecht = false;
            Beruhige();
        }
        Stille(Mathf.Min(.1f, Time.unscaledDeltaTime));
        if (ruckIn > 0 && (ruckIn -= dt) <= 0) stoss.Ruck(ruckStark);
        if (stoss.Ruhig) return;
        stoss.Schritt(dt);
        if (k.Bildkamera || !k.isActiveAndEnabled) return;
        // Im Fernrohr sieht jede Bewegung größer aus: gleich viel im Bild, nicht im Winkel
        float f = Einstellungen.kopfbewegung * Mathf.Clamp(c.fieldOfView / Mathf.Max(1, Einstellungen.sichtfeld), .12f, 1);
        if (f <= 0) return;
        c.transform.position -= c.transform.forward * (stoss.Zurueck * f);
        c.transform.rotation *= Quaternion.Euler(-stoss.Nick * f, 0, stoss.Roll * f);
    }
}
