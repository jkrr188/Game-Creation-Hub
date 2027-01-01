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
    public static float ROLL => Mx.Einstellungen.Horizont.An ? 0 : .40f;
    /// In der Kurve: Kopf und Schultern bleiben außen über dem Lenker (Meter je Bogenmaß Schräglage), sonst rutscht er an den Bildrand · Blick voraus in die Kurve (Grad bei vollem Einschlag, weniger ohne Tempo-Effekte) · Blick etwas tiefer (Grad je Bogenmaß)
    const float AUSSEN = .16f, VORAUS = 13, VORAUS_RUHIG = 8, TIEFER = 2;
    /// Tiefer als so viele Grad unter den Horizont schaut der Kopf kaum noch (16° = Horizont ein Viertel von oben) · So weit unter der Achse des Motorrads bleibt der Blick mindestens, sonst verschwinden bergab die Griffe (dazu je Bogenmaß Schräglage). Der Lenker geht vor
    const float TIEFST = 16, UNTEN = 4, UNTEN_KURVE = 3;
    /// Langsames Nicken (Hang, Rampe) macht der Kopf fast ganz mit, schnelles (Wellen, Rillen) nur zu diesem Teil. Weiter als KNICK Grad weicht er nie ab, sonst rutscht der Lenker aus dem Bild
    const float SCHNELL = .35f, KNICK = 8;
    /// Hals: so weich folgt der Kopf dem Rütteln (1/s) und so weit darf er dabei vom Motorrad weg (Meter)
    const float HALS = 15, HALS_WEG = .06f;
    const float SICHTFELD = 8, SICHT_STOSS = 5; // Grad mehr bei Vollgas und bei einem gelungenen Moment
    /// Gas drückt den Kopf so weit zurück, Bremse nach vorn (Meter je m/s²), er hebt und senkt sich dabei (Grad je m/s²)
    const float SCHUB = .0042f, SCHUB_NICK = .14f;
    /// Landung: So schnell sackt der Kopf weg (m/s je m/s Aufprall) und so nickt er dabei (Grad/s je m/s)
    const float SACKT = .085f, NICKT = 5.5f;
    /// Im Flug sucht der Blick den Landepunkt: so sehr, höchstens so steil nach unten (Grad), und er liegt so viel über der Bildmitte
    const float SUCHT = .75f, STEIL = 30, UEBER = 5;

    /// Schneller dreht und nickt der Kopf nie (Grad/s), sonst wird einem schlecht
    const float DREHT = 130, NICKT_MAX = 90;

    /// Wo es hinuntergeht und wie sehr das gerade zählt, Schwung nach einem gelungenen Moment (setzt der Kameramann)
    public Vector3 landung;
    public float springt, stoss;

    /// So weit wandern Kopf und Schultern mit, wenn der Fahrer sich duckt oder zur Seite lehnt (Meter). Fahrer.cs schiebt die Schultern genauso
    public static Vector3 Versatz(float ducken, float quer, float kipp) => new(quer * .07f + Mathf.Clamp(kipp, -1, 1) * AUSSEN, -ducken * .09f, ducken * .05f);

    float nick, nickLangsam, roll, yaw, kurve, weite, tempoAlt, schub;
    Vector3 kopf, kopfV, versatz;
    Traeger hoehe, nicken;

    /// Harte Landung: Der Kopf sackt kurz nach unten
    public void Stoss(float aufprall)
    {
        float wucht = Mathf.Min(aufprall, 14) * effekte * wackeln;
        kopfV.y -= wucht * SACKT;
        nicken.tempo -= wucht * NICKT;
    }

    public void Zeige(Transform koerper, Lage l, Camera k, float dt, bool sofort)
    {
        float F(float t) => sofort ? 1 : 1 - Mathf.Exp(-dt * t);
        float v = Mathf.Abs(l.tempo), schnell = Mathf.Clamp01((v - 9) / 23);

        float neig = l.neig * Mathf.Rad2Deg * NICK + l.heben * Mathf.Rad2Deg * WHEELIE;
        nickLangsam = Mathf.LerpAngle(nickLangsam, neig, F(l.luft ? 9 : 4.5f));
        float ruhig = nickLangsam + Mathf.Clamp(Mathf.DeltaAngle(nickLangsam, neig) * Mathf.Lerp(1, SCHNELL, effekte / .6f), -30, 30);
        ruhig = neig + Mathf.Clamp(Mathf.DeltaAngle(neig, ruhig), -KNICK, KNICK);
        float blick = ruhig - BLICK - Mathf.Abs(l.kipp) * TIEFER;
        if (blick < -TIEFST) blick = -TIEFST + (blick + TIEFST) * .25f;
        if (sofort) { nicken.Setze(0); schub = 0; } else nicken.Folge(0, 11, .5f, dt);
        blick += Mathf.Clamp(nicken.wert, -5, 2) + Mathf.Clamp(schub * SCHUB_NICK, -2.5f, 1.5f) * effekte / .6f;
        if (springt > .01f)
        {
            var da = landung - k.transform.position;
            float runter = Mathf.Atan2(da.y, Mathf.Max(1, Mathf.Sqrt(da.x * da.x + da.z * da.z))) * Mathf.Rad2Deg - UEBER;
            blick = Mathf.Lerp(blick, Mathf.Clamp(runter, -STEIL, blick + 6), springt * SUCHT * Mathf.Clamp01(effekte / .6f));
        }
        float rahmen = Mathf.Asin(Mathf.Clamp((koerper.rotation * Vector3.forward).y, -1, 1)) * Mathf.Rad2Deg; // samt eintauchender Gabel
        float hebt = (Mathf.Min(blick, rahmen - UNTEN - Mathf.Abs(l.kipp) * UNTEN_KURVE) - nick) * F(16), halt = sofort ? 999 : NICKT_MAX * dt;
        nick += Mathf.Clamp(hebt, -halt, halt);
        nick -= Mathf.Clamp(nick - rahmen - 2, 0, halt); // kippt die Nase schneller weg, geht der Lenker im Bild vor
        roll = Mathf.LerpAngle(roll, l.kipp * Mathf.Rad2Deg * ROLL - l.gewichtQuer * 2, F(6.5f));
        // In die Kurve schauen, im Whip bleibt der Blick eher auf der Landung
        kurve = Mathf.Lerp(kurve, l.luft ? 0 : l.lenk * Mathf.Lerp(VORAUS_RUHIG, VORAUS, effekte / .6f), F(7));
        float dreh = Mathf.DeltaAngle(yaw, (l.yaw - l.whip * (1 - WHIP)) * Mathf.Rad2Deg + kurve) * F(8), grenze = sofort ? 999 : DREHT * dt;
        yaw += Mathf.Clamp(dreh, -grenze, grenze); // ruhig hinschauen, nicht mit jedem Tastendruck zucken

        // Gas drückt den Kopf zurück, Bremse nach vorn, Landungen nach unten
        if (sofort || dt <= 0) { kopf = kopfV = default; schub = 0; tempoAlt = l.tempo; }
        else
        {
            tempoAlt = Mathf.Lerp(tempoAlt, l.tempo, F(8)); // Ableitung des geglätteten Tempos, bei jeder Bildrate gleich
            schub = Mathf.Clamp((l.tempo - tempoAlt) * 8, -20, 20);
            var ziel = new Vector3(0, 0, -schub * SCHUB) * effekte;
            int n = Mathf.Clamp(Mathf.CeilToInt(dt * 120), 1, 12);
            float h = dt / n;
            for (int i = 0; i < n; i++)
            {
                kopfV += ((ziel - kopf) * 190 - kopfV * 17) * h;
                kopf += kopfV * h;
            }
            kopf.y = Mathf.Clamp(kopf.y, -.12f, .05f);
            kopf.z = Mathf.Clamp(kopf.z, -.07f, .06f);
        }

        // Zittern: Der Motor kribbelt fein und schnell, der Boden rüttelt gröber
        float t = Time.time, ruettelt = effekte * wackeln, motor = ruettelt * (.0004f + .0010f * l.gas) * (.4f + .6f * drehzahl), boden = ruettelt * (l.luft ? 0 : .0022f * schnell + .0066f * rau), takt = 16 + 22 * drehzahl;
        float a = (Mathf.PerlinNoise(t * takt, 3) - .5f) * motor + (Mathf.PerlinNoise(t * 14, 13) - .5f) * boden * .6f;
        float b = (Mathf.PerlinNoise(5, t * takt * 1.3f) - .5f) * motor + (Mathf.PerlinNoise(15, t * 17) - .5f) * boden;
        var zittern = new Vector3(a, b, 0);
        var lage = Quaternion.Euler(-nick, yaw, roll) * Quaternion.Euler(b * 95, a * 75, 0);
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
        weite = sofort ? winkel : Mathf.Lerp(weite, winkel + SICHTFELD * schnell * effekte / .6f, F(3));
        k.fieldOfView = weite + SICHT_STOSS * stoss * effekte / .6f;
        k.nearClipPlane = .05f; // sonst schneidet die Kamera die eigenen Ärmel auf
    }
}
