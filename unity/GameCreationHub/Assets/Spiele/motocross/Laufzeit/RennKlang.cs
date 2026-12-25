using System;
using UnityEngine;

/// Töne des Rennablaufs, komplett gerechnet: Ampel, Start, Zieleinlauf und das Grollen der Sturmfront
[RequireComponent(typeof(AudioSource))]
public class RennKlang : MonoBehaviour
{
    /// Sturm 0 … 1 · laut: 0 = still (Pause, Menü)
    [NonSerialized] public volatile float sturm, laut = 1;
    struct Ton { public float hz, dauer, staerke, alter; }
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

    void Spiele(float hz, float dauer, float staerke, float spaeter = 0)
    {
        lock (sperre) toene[naechster++ % toene.Length] = new Ton { hz = hz, dauer = dauer, staerke = staerke, alter = -spaeter };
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
        float dt = 1 / rate, wLaut = laut, wSturm = sturm;
        lock (sperre) for (int i = 0; i + kan <= o.Length; i += kan)
        {
            lautJetzt += (wLaut - lautJetzt) * .0005f;
            sturmJetzt += (wSturm - sturmJetzt) * .0001f;
            float y = 0;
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
                y += (float)(Math.Sin(w) + .3 * Math.Sin(2 * w) + .12 * Math.Sin(3 * w)) * huelle * t.staerke;
            }
            y *= lautJetzt;
            for (int k = 0; k < kan; k++) o[i + k] += y;
        }
    }
}
