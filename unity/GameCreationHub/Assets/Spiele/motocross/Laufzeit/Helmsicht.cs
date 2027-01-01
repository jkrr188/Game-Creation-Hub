using Mx;
using UnityEngine;

/// Sicht aus dem Helm. Die Augen sitzen über dem Sitz am Motorrad, deshalb sind Lenker, Hände und Kotflügel immer im Bild.
/// Der Kopf hat eigene Masse auf einem federnden Hals: Er schluckt das Rütteln des Bodens und hält den Horizont ruhig, harte Schläge kommen durch.
/// Alles, was wackelt oder verwischt, hängt an „effekte“ (0 = aus … 1).
public class Helmsicht
{
    /// Augen und Schultern bezogen auf das Motorrad in Ruhe (Meter, z nach vorn). Mit dem echten Modell gerechnet: Ebene, Rampe, Flug, Landung, Kurve, Wheelie, Whip
    /// Die Schultern sitzen tiefer als am echten Menschen: So bleibt der äußere Ärmel in der Kurve klein. Weiter hinten als −0,55 müsste sich der Arm dehnen
    public static readonly Vector3 AUGE = new(0, 1.60f, -.50f), SCHULTER = new(.19f, 1.16f, -.51f);
    public float effekte = .6f, winkel = 72;
    /// Motordrehzahl 0 … 1 und wie rau der Boden gerade ist 0 … 1 (setzt MotocrossSinne)
    public float drehzahl = .2f, rau;
    /// „Wackeln“ aus den Einstellungen: Zittern und Schläge, 0 = keine, 1 = normal
    public float wackeln = 1;

    // ---- Zum Nachstellen in Unity ----
    const float BLICK = 9, NICK = .8f, WHEELIE = .6f, WHIP = .6f;
    /// So viel der Schräglage macht der Horizont mit. Den Rest gleicht der Kopf aus, wie bei echten Helmkameras. Fahrer.cs dreht die Schultern genauso. „Horizont ruhig halten“ (Einstellungen): gar nichts
    public static float ROLL => Mx.Einstellungen.Horizont.An ? 0 : .46f;
    /// In der Kurve: Kopf und Schultern bleiben außen über dem Lenker (Meter je Bogenmaß Schräglage), sonst rutscht er an den Bildrand · Blick voraus in die Kurve (Grad bei vollem Einschlag) · Blick etwas tiefer (Grad je Bogenmaß)
    const float AUSSEN = .16f, VORAUS = 8, TIEFER = 2;
    /// Tiefer als so viele Grad unter den Horizont schaut der Kopf kaum noch (16° = Horizont ein Viertel von oben) · So weit unter der Achse des Motorrads bleibt der Blick mindestens, sonst verschwinden bergab die Griffe (dazu je Bogenmaß Schräglage). Der Lenker geht vor
    const float TIEFST = 16, UNTEN = 4, UNTEN_KURVE = 3;
    /// Langsames Nicken (Hang, Rampe) macht der Kopf fast ganz mit, schnelles (Wellen, Rillen) nur zu diesem Teil. Weiter als KNICK Grad weicht er nie ab, sonst rutscht der Lenker aus dem Bild
    const float SCHNELL = .35f, KNICK = 8;
    /// Hals: so weich folgt der Kopf dem Rütteln (1/s) und so weit darf er dabei vom Motorrad weg (Meter)
    const float HALS = 15, HALS_WEG = .06f;
    /// Sichtfeld in Grad: mehr bei Vollgas · je m/s² Beschleunigung, höchstens so viel weiter und beim Bremsen enger · so viel vom Tempo-Zuwachs fällt in der Luft weg (Ruhe) · mehr als das kommt nie zusammen
    const float SICHTFELD = 11, ZUG = .35f, ZUG_AUF = 3.5f, ZUG_AB = 1.5f, FLUGRUHE = .25f, FELD_MAX = 17;
    /// Schläge: Kopf sackt (m/s je m/s Aufprall) · Blick taucht mit (Grad/s je m/s) und höchstens so weit (Grad) · Absprung staucht (m/s, Grad/s) · Sichtfeld-Stoß bei sauberer Landung (Grad/s, macht rund 3,5°)
    const float SACKT = .11f, TAUCHT = 9, TAUCHT_MAX = 5, STAUCHT = .75f, STAUCHT_NICK = 30, FELDSTOSS = 95;

    /// So weit wandern Kopf und Schultern mit, wenn der Fahrer sich duckt oder zur Seite lehnt (Meter). Fahrer.cs schiebt die Schultern genauso
    public static Vector3 Versatz(float ducken, float quer, float kipp) => new(quer * .07f + Mathf.Clamp(kipp, -1, 1) * AUSSEN, -ducken * .09f, ducken * .05f);

    float nick, nickLangsam, roll, yaw, weite, tempoAlt, schub;
    Vector3 kopf, kopfV, versatz;
    /// tauchen = Blick nach unten durch Schläge, stoss = Sichtfeld-Stoß (Grad, beides gedämpfte Federn) · ruhe = schwebt gerade 0 … 1 · Sekunden in der Luft und am Boden
    float tauchen, tauchenV, stoss, stossV, ruhe, luftZeit, bodenZeit, hochAlt;
    Traeger hoehe;

    /// Landung: Der Kopf sackt nach unten, der Blick taucht mit und federt einmal nach. Nach einem perfekten Sprung: Das Sichtfeld stößt kurz auf
    public void Stoss(float aufprall, bool perfekt = false)
    {
        float hart = Mathf.Min(aufprall, 14) * effekte * wackeln;
        kopfV.y -= hart * SACKT;
        if (!Mx.Einstellungen.Horizont.An) tauchenV += hart * TAUCHT;
        if (perfekt && luftZeit > .6f) stossV += FELDSTOSS * effekte / .6f * Mathf.Min(1, wackeln);
    }

    public void Zeige(Transform koerper, Lage l, Camera k, float dt, bool sofort)
    {
        float F(float t) => sofort ? 1 : 1 - Mathf.Exp(-dt * t);
        float v = Mathf.Abs(l.tempo), schnell = Mathf.Clamp01((v - 12) / 24);

        float neig = l.neig * Mathf.Rad2Deg * NICK + l.heben * Mathf.Rad2Deg * WHEELIE;
        nickLangsam = Mathf.LerpAngle(nickLangsam, neig, F(l.luft ? 9 : 4.5f));
        float ruhig = nickLangsam + Mathf.Clamp(Mathf.DeltaAngle(nickLangsam, neig) * Mathf.Lerp(1, SCHNELL, effekte / .6f), -30, 30);
        ruhig = neig + Mathf.Clamp(Mathf.DeltaAngle(neig, ruhig), -KNICK, KNICK);
        float blick = ruhig - BLICK - Mathf.Abs(l.kipp) * TIEFER;
        if (blick < -TIEFST) blick = -TIEFST + (blick + TIEFST) * .25f;
        float rahmen = Mathf.Asin(Mathf.Clamp((koerper.rotation * Vector3.forward).y, -1, 1)) * Mathf.Rad2Deg; // samt eintauchender Gabel
        nick = Mathf.LerpAngle(nick, Mathf.Min(blick, rahmen - UNTEN - Mathf.Abs(l.kipp) * UNTEN_KURVE), F(16));
        roll = Mathf.LerpAngle(roll, l.kipp * Mathf.Rad2Deg * ROLL - l.gewichtQuer * 2, F(8));
        // In die Kurve schauen, im Whip bleibt der Blick eher auf der Landung
        yaw = Mathf.LerpAngle(yaw, (l.yaw - l.whip * (1 - WHIP)) * Mathf.Rad2Deg + (l.luft ? 0 : l.lenk * VORAUS), F(7)); // ruhig hinschauen, nicht mit jedem Tastendruck zucken

        // Gas drückt den Kopf zurück, Bremse nach vorn, Absprung und Landungen nach unten
        if (sofort || dt <= 0) { kopf = kopfV = default; schub = tauchen = tauchenV = stoss = stossV = ruhe = luftZeit = bodenZeit = 0; }
        else
        {
            schub += (Mathf.Clamp((l.tempo - tempoAlt) / dt, -20, 20) - schub) * F(8);
            if (l.luft && luftZeit <= 0 && bodenZeit > .25f)
            {   // Absprung: Je steiler es hochgeht, desto mehr staucht es. Kleine Hüpfer zählen nicht
                float stark = Mathf.Clamp01(((l.ort.y - hochAlt) / dt - 2) / 6) * effekte * wackeln;
                kopfV.y -= stark * STAUCHT;
                if (!Mx.Einstellungen.Horizont.An) tauchenV += stark * STAUCHT_NICK;
            }
            luftZeit = l.luft ? luftZeit + dt : 0;
            bodenZeit = l.luft ? 0 : bodenZeit + dt;
            ruhe += ((luftZeit > .12f ? 1 : 0) - ruhe) * F(l.luft ? 5 : 10);
            var ziel = new Vector3(0, 0, -schub * .0034f) * effekte;
            int n = Mathf.Clamp(Mathf.CeilToInt(dt * 120), 1, 12);
            float h = dt / n;
            for (int i = 0; i < n; i++)
            {
                kopfV += ((ziel - kopf) * 190 - kopfV * 17) * h;
                kopf += kopfV * h;
                tauchenV -= (tauchen * 120 + tauchenV * 15) * h;
                tauchen += tauchenV * h;
                stossV -= (stoss * 90 + stossV * 17) * h;
                stoss += stossV * h;
            }
            kopf.y = Mathf.Clamp(kopf.y, -.11f, .05f);
            kopf.z = Mathf.Clamp(kopf.z, -.07f, .07f);
            tauchen = Mathf.Clamp(tauchen, -1.5f, TAUCHT_MAX);
        }
        tempoAlt = l.tempo;
        hochAlt = l.ort.y;

        // Zittern: Der Motor kribbelt fein und schnell, der Boden rüttelt gröber
        float t = Time.time, ruettelt = effekte * wackeln, motor = ruettelt * (.0004f + .0010f * l.gas) * (.4f + .6f * drehzahl) * (1 - .7f * ruhe), boden = ruettelt * (l.luft ? 0 : .0016f * schnell + .0060f * rau), takt = 16 + 22 * drehzahl;
        float a = (Mathf.PerlinNoise(t * takt, 3) - .5f) * motor + (Mathf.PerlinNoise(t * 14, 13) - .5f) * boden * .6f;
        float b = (Mathf.PerlinNoise(5, t * takt * 1.3f) - .5f) * motor + (Mathf.PerlinNoise(15, t * 17) - .5f) * boden;
        var zittern = new Vector3(a, b, 0);
        var lage = Quaternion.Euler(tauchen - nick, yaw, roll) * Quaternion.Euler(b * 95, a * 75, 0);
        versatz = Vector3.Lerp(versatz, Versatz(l.ducken, l.gewichtQuer, l.kipp), F(10));
        float schl = ruettelt * Mathf.Clamp01(l.wackeln), hin = Mathf.Sin(l.wackelPhase) * schl; // das Motorrad schlingert: Der Kopf wird gegen den Lenker geworfen
        zittern += new Vector3(-hin * .010f, (Mathf.PerlinNoise(t * 15, 21) - .5f) * schl * .014f, 0);
        lage *= Quaternion.Euler((Mathf.PerlinNoise(23, t * 14) - .5f) * schl * 2, -hin * .7f, hin * 1.5f);

        // Hals: Die Augen schweben über das Rütteln hinweg, statt jede Rille mitzumachen
        var ort = koerper.TransformPoint(AUGE + kopf + versatz + zittern);
        if (sofort || dt <= 0) hoehe.Setze(ort.y); else hoehe.Folge(ort.y, HALS, .8f, dt);
        float weg = Mathf.Clamp(hoehe.wert - ort.y, -HALS_WEG, HALS_WEG);
        ort.y += weg * Mathf.Clamp01(effekte / .3f);
        k.transform.SetPositionAndRotation(ort, lage);
        // Aufziehen zieht das Bild auf, in der Luft beruhigt es sich
        float zug = l.luft ? 0 : Mathf.Clamp(schub * ZUG, -ZUG_AB, ZUG_AUF), mehr = (SICHTFELD * schnell * (1 - FLUGRUHE * ruhe) + zug) * effekte / .6f;
        weite = sofort ? winkel : Mathf.Lerp(weite, winkel + Mathf.Min(mehr, FELD_MAX), F(3.5f));
        k.fieldOfView = Mathf.Min(weite + stoss, winkel + FELD_MAX);
        k.nearClipPlane = .05f; // sonst schneidet die Kamera die eigenen Ärmel auf
    }
}
