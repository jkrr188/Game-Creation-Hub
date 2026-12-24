using System;
using UnityEngine;

/// Einzylinder-Viertakter aus dem Rechner (nach src/kit/moto/engine.js): Zündimpulse über Auspuff-Filter, Ansaugen, Reifenrauschen
[RequireComponent(typeof(AudioSource))]
public class Motorklang : MonoBehaviour
{
    public volatile float drehzahl = .2f, gas, tempo, schlupf, laut = .5f; public volatile bool boden = true, schaltet; volatile float schlag, sturz; public volatile float pegel, spitze; // zum Prüfen
    double ph; float d, g, v, tp, tpv, bp, bpv, rp, rpv, imp, knack; uint z = 1234567; float sr = 48000; float[] welle;
    void Awake()
    {
        sr = AudioSettings.outputSampleRate; welle = new float[2048]; float max = 0; for (int i = 0; i < 2048; i++) { float s = 0; for (int n = 1; n < 25; n++) { float k = Mathf.Exp(-n * .123f) * (1 + .3f * Mathf.Cos(n * 1.6f)); s += k * Mathf.Cos(n * (i * Mathf.PI * 2 / 2048 + .28f)); } welle[i] = s; max = Mathf.Max(max, Mathf.Abs(s)); } for (int i = 0; i < 2048; i++) welle[i] /= max;
        var a = GetComponent<AudioSource>(); a.spatialBlend = 0; a.loop = true; a.playOnAwake = true; if (!a.isPlaying) a.Play();
    }
    public void Aufprall(float a) => schlag = Mathf.Clamp01(a / 14); public void Sturz() => sturz = 1;
    float Rausch() { z ^= z << 13; z ^= z >> 17; z ^= z << 5; return z / 2147483648f - 1; }
    static float Band(float x, float f, float q, ref float a, ref float b) { a += f * b; float h = x - a - q * b; b += f * h; return b; }
    void OnAudioFilterRead(float[] o, int kan)
    {
        if (welle == null) return; if (schlag > 0) { imp = schlag; schlag = 0; } if (sturz > 0) { knack = sturz; sturz = 0; }
        for (int i = 0; i < o.Length; i += kan)
        {
            d += (drehzahl - d) * .0006f; g += (gas - g) * .001f; v += (tempo - v) * .0006f; float hz = (34 + d * 128) * (schaltet ? .9f : 1); ph += hz / sr; if (ph >= 1) ph -= 1; float r = Rausch();
            float x = welle[(int)(ph * 2048) & 2047] * (1 + r * .12f), f1 = 2 * Mathf.Sin(Mathf.PI * Mathf.Min(.2f, (380 + g * 1500 + d * 900) / sr)); tp += f1 * tpv; float h1 = x - tp - .55f * tpv; tpv += f1 * h1; float aus = tp * (.5f + .5f * g);
            float sau = Mathf.Abs((float)(ph * 2 % 1) * 2 - 1) * 2 - 1, an = Band(sau + r * .3f, 2 * Mathf.Sin(Mathf.PI * (300 + d * 900) / sr), .8f, ref bp, ref bpv) * (.05f + .3f * g) * (schaltet ? .2f : 1);
            float ro = Band(r, 2 * Mathf.Sin(Mathf.PI * (700 + v * 45) / sr), 1.2f, ref rp, ref rpv) * (boden ? Mathf.Min(1, v * .04f) * (.10f + schlupf * .5f) : .02f + v * .0012f);
            imp *= .9994f; knack *= .9998f; float bums = (Mathf.Sin(imp * 60) * .7f + r * .25f) * imp * imp + r * knack * knack * .4f; float y = (float)Math.Tanh((aus * .85f + an + ro + bums) * 1.25f) * laut; pegel += (y * y - pegel) * .0002f; if (y > spitze) spitze = y; for (int k = 0; k < kan; k++) o[i + k] += y;
        }
    }
}
