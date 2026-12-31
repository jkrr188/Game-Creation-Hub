using Basis.Ton;
using UnityEngine;

/// Motor eines Gegners, billig: derselbe Einzylinder wie beim Spieler (Basis/Ton/MotorKlang), aber mit halber Abtastrate, ohne Reifen, Wind und Echo.
/// Mit der Entfernung wird er leiser und dumpfer, die Tonhöhe folgt dem Doppler-Effekt. Es laufen nie mehr als Feld.TOENE gleichzeitig.
/// Die AudioSource spielt lauter Einsen, die hier mit dem Klang malgenommen werden: So gelten Entfernung und Richtung aus Unity
[RequireComponent(typeof(AudioSource))]
public class Fernklang : MonoBehaviour
{
    const float SCHALL = 343; const int BLOCK = 64;
    AudioSource quelle; AudioClip einsen; volatile MotorKlang klang; volatile float laut, dumpf = 1; float zuletzt = -9; bool schaltete;
    readonly float[] teil = new float[BLOCK]; int stelle = BLOCK; float a, b, tief, pegel; bool mitte;
    /// Lautstärke aus den Einstellungen (setzt Motorklang)
    public static volatile float Regler = 1;
    /// Wen man hier hört. Beim Wechsel erst ausblenden, dann umsetzen
    [System.NonSerialized] public Rivale wer;

    void Awake()
    {
        quelle = GetComponent<AudioSource>(); quelle.playOnAwake = false; quelle.spatialBlend = 1; quelle.dopplerLevel = 0; quelle.rolloffMode = AudioRolloffMode.Logarithmic; quelle.minDistance = 5; quelle.maxDistance = 260; quelle.spread = 30; quelle.loop = true; quelle.priority = 90;
        Neu(); AudioSettings.OnAudioConfigurationChanged += Umgesteckt;
    }
    void OnDestroy() { AudioSettings.OnAudioConfigurationChanged -= Umgesteckt; klang = null; if (einsen) Destroy(einsen); }
    void Umgesteckt(bool geraet) => Neu();
    void Neu()
    {
        int rate = AudioSettings.outputSampleRate; quelle.Stop(); if (einsen) Destroy(einsen);
        var e = new float[rate / 4]; System.Array.Fill(e, 1f); einsen = AudioClip.Create("Einsen", e.Length, 1, rate, false); einsen.SetData(e, 0);
        klang = new MotorKlang(rate / 2, 430, 11 + GetInstanceID()); quelle.clip = einsen; quelle.Play();
    }

    /// Jedes Bild. ohr, ohrTempo = Ort und Geschwindigkeit des Zuhörers, staerke 0 … 1
    public void Hoere(Fahrwerk f, Vector3 ort, Vector3 ohr, Vector3 ohrTempo, float staerke)
    {
        var k = klang; if (k == null) return; transform.position = ort; zuletzt = Time.unscaledTime;
        var weg = ort - ohr; float ab = weg.magnitude; var r = ab > .5f ? weg / ab : Vector3.forward; var v = new Vector3(f.vx, f.vy, f.vz);
        float doppler = Mathf.Clamp((SCHALL + Vector3.Dot(ohrTempo, r)) / (SCHALL + Vector3.Dot(v, r)), .8f, 1.25f);
        k.Setze(k.AusAnteil(f.drehzahl) * doppler, f.boden ? f.gas : f.gas * .4f, f.boden ? f.gas : 0);
        if (f.Schaltet && !schaltete) k.Schalten(); schaltete = f.Schaltet;
        laut = staerke * Regler; dumpf = Mathf.Lerp(.75f, .10f, Mathf.Sqrt(Mathf.Clamp01(ab / 180)));
    }
    /// Pause, Menü oder niemand mehr zugeteilt: von selbst leise werden
    void Update() { if (Time.unscaledTime - zuletzt > .12f) laut = 0; }
    public bool Leise => pegel < .02f;
    public void Aus() => laut = 0;

    // Audio-Faden: keine Unity-Aufrufe, kein neuer Speicher
    void OnAudioFilterRead(float[] o, int kan)
    {
        var k = klang; if (k == null || laut <= 0 && pegel < 1e-3f) { System.Array.Clear(o, 0, o.Length); return; }
        float ziel = laut, weich = dumpf, t = tief, p = pegel;
        for (int i = 0; i + kan <= o.Length; i += kan)
        {
            mitte = !mitte; float y; if (mitte) { if (stelle >= BLOCK) { k.Fuelle(teil); stelle = 0; } a = b; b = teil[stelle++]; y = (a + b) * .5f; } else y = b; // ein Wert je zwei, dazwischen gemittelt
            p += (ziel - p) * .0006f; t += (y - t) * weich; float w = t * p; for (int q = 0; q < kan; q++) o[i + q] *= w;
        }
        tief = t; pegel = p;
    }
}
