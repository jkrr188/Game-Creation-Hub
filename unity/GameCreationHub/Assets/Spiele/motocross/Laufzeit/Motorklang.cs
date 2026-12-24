using System;
using Basis.Ton;
using UnityEngine;

/// Mischt den Einzylinder (Basis/Ton/MotorKlang) mit Reifen, Wind, Aufprall und Sturz (Basis/Ton/FahrKlang)
[RequireComponent(typeof(AudioSource))]
public class Motorklang : MonoBehaviour
{
    public volatile float drehzahl = .2f, gas, tempo, schlupf, laut = .5f; public volatile bool boden = true, schaltet; public volatile float pegel, spitze; // zum Prüfen
    volatile MotorKlang motor; FahrKlang fahrt; float[] puffer; float leise; bool schaltete;
    void Awake()
    {
        int sr = AudioSettings.outputSampleRate; puffer = new float[8192]; fahrt = new FahrKlang(sr, 3); motor = new MotorKlang(sr, 450, 7);
        var a = GetComponent<AudioSource>(); a.spatialBlend = 0; a.loop = true; a.playOnAwake = true; if (!a.isPlaying) a.Play();
    }
    public void Aufprall(float a) => fahrt?.Aufprall(a); public void Sturz() => fahrt?.Sturz();
    void OnAudioFilterRead(float[] o, int kan)
    {
        var m = motor; if (m == null || o.Length / kan > puffer.Length) return; int n = o.Length / kan;
        bool wechsel = schaltet; if (wechsel && !schaltete) m.Schalten(); schaltete = wechsel; m.Setze(m.AusAnteil(drehzahl), gas, boden ? gas : 0); fahrt.Tempo = tempo; fahrt.Schlupf = schlupf; fahrt.Boden = boden;
        var teil = new Span<float>(puffer, 0, n); m.Fuelle(teil);
        for (int i = 0; i < n; i++) { leise += (laut - leise) * .0008f; float y = (float)Math.Tanh((teil[i] * .85f + fahrt.Naechster()) * 1.15f) * leise; pegel += (y * y - pegel) * .0002f; if (y > spitze) spitze = y; for (int k = 0; k < kan; k++) o[i * kan + k] += y; }
    }
}
