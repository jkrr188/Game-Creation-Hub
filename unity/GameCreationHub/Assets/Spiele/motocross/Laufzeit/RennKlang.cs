using System;
using UnityEngine;

/// Töne des Rennablaufs, komplett gerechnet: Ampel, Start, Zieleinlauf und das Grollen der Sturmfront
[RequireComponent(typeof(AudioSource))]
public class RennKlang : MonoBehaviour
{
    /// Sturm 0 … 1 · laut: 0 = still (Pause, Menü)
    [NonSerialized] public volatile float sturm, laut = 1;
    /// Lautstärke aus den Einstellungen („Menü und Effekte“)
    [NonSerialized] public volatile float regler = 1;
    /// menue = Klick auf einer Menüseite: zu hören, auch wenn das Rennen gerade still ist
    struct Ton { public float hz, dauer, staerke, alter; public bool menue; }
    readonly Ton[] toene = new Ton[8];
    readonly object sperre = new();
    int naechster;
    float rate = 48000, tief, mittel, boe, lautJetzt, sturmJetzt;
    uint saat = 77;
    double welle;

    public static RennKlang Baue(Transform eltern)
    {
        var o = new GameObject("Rennklang");
        o.transform.SetParent(eltern, false);
        return o.AddComponent<RennKlang>();
    }
    void Awake() { Neu(); AudioSettings.OnAudioConfigurationChanged += Umgesteckt; }
    void OnDestroy() => AudioSettings.OnAudioConfigurationChanged -= Umgesteckt;
    void Umgesteckt(bool geraet) => Neu();
    void Neu()
    {
        rate = AudioSettings.outputSampleRate;
        var a = GetComponent<AudioSource>();
        a.spatialBlend = 0;
        a.loop = true;
        a.playOnAwake = true;
        if (!a.isPlaying) a.Play();
    }

    void Spiele(float hz, float dauer, float staerke, float spaeter = 0, bool menue = false)
    {
        lock (sperre) toene[naechster++ % toene.Length] = new Ton { hz = hz, dauer = dauer, staerke = staerke, alter = -spaeter, menue = menue };
    }
    /// Menü: gedrückt = kurzer satter Klick, sonst nur ein leises Ticken beim Weitergehen
    public void Klick(bool gedrueckt)
    {
        if (!gedrueckt) { Spiele(1500, .018f, .035f, 0, true); return; }
        Spiele(392, .05f, .10f, 0, true);
        Spiele(784, .07f, .07f, .035f, true);
    }
    public void Ampel() => Spiele(523, .16f, .16f);
    public void Los() => Spiele(1046, .5f, .2f);
    public void Ziel(bool gut)
    {
        float[] folge = gut ? new[] { 523f, 659f, 784f, 1046f } : new[] { 330f, 262f };
        for (int i = 0; i < folge.Length; i++) Spiele(folge[i], i == folge.Length - 1 ? .7f : .22f, .15f, i * .14f);
    }

    float Rausch()
    {
        saat ^= saat << 13;
        saat ^= saat >> 17;
        saat ^= saat << 5;
        return saat / (float)uint.MaxValue * 2 - 1;
    }
    // Audio-Faden: keine Unity-Aufrufe, kein neuer Speicher
    void OnAudioFilterRead(float[] o, int kan)
    {
        float dt = 1 / rate, wLaut = laut, wSturm = sturm, wRegler = regler;
        lock (sperre) for (int i = 0; i + kan <= o.Length; i += kan)
        {
            lautJetzt += (wLaut - lautJetzt) * .0005f;
            sturmJetzt += (wSturm - sturmJetzt) * .0001f;
            float y = 0, klick = 0;
            if (sturmJetzt > .001f)
            {
                // Zwei Tiefpässe: Grollen unten, Pfeifen darüber, beides schwillt in Böen an
                float r = Rausch();
                welle += dt;
                boe = .7f + .3f * (float)(Math.Sin(welle * 2.3) * Math.Sin(welle * .9 + 1));
                tief += (r - tief) * .012f;
                mittel += (r - mittel) * .09f;
                y += (tief * 3.2f + (mittel - tief) * .5f * sturmJetzt) * sturmJetzt * boe * .5f;
            }
            for (int k = 0; k < toene.Length; k++)
            {
                ref var t = ref toene[k];
                if (t.staerke <= 0) continue;
                t.alter += dt;
                if (t.alter < 0) continue;
                if (t.alter > t.dauer) { t.staerke = 0; continue; }
                float huelle = Math.Min(1, t.alter * 200) * Math.Min(1, (t.dauer - t.alter) * 12);
                double w = 2 * Math.PI * t.hz * t.alter;
                float ton = (float)(Math.Sin(w) + .3 * Math.Sin(2 * w) + .12 * Math.Sin(3 * w)) * huelle * t.staerke;
                if (t.menue) klick += ton; else y += ton;
            }
            y = (y * lautJetzt + klick) * wRegler;
            for (int k = 0; k < kan; k++) o[i + k] += y;
        }
    }
}
