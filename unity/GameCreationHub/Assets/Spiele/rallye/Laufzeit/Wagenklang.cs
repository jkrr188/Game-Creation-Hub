using System;
using UnityEngine;

namespace Rallye
{
    /// Hängt WagenMischung an eine AudioSource. Das Spiel setzt die Felder je Bild
    [RequireComponent(typeof(AudioSource))]
    public class Wagenklang : MonoBehaviour
    {
        public volatile float drehzahl = 950, gas, tempo, schlupf, lader, laut = .8f, innen, pegel, spitze; public volatile bool boden = true, schaltet; public volatile int belag;
        volatile WagenMischung klang;
        void Awake() { Neu(); AudioSettings.OnAudioConfigurationChanged += Umgesteckt; }
        void OnDestroy() => AudioSettings.OnAudioConfigurationChanged -= Umgesteckt;
        void Umgesteckt(bool geraet) => Neu(); // anderes Ausgabegerät: Unity hält alle Quellen an, die Abtastrate kann neu sein
        void Neu() { klang = new WagenMischung(AudioSettings.outputSampleRate); var a = GetComponent<AudioSource>(); a.spatialBlend = 0; a.loop = true; a.playOnAwake = true; if (!a.isPlaying) a.Play(); }
        public void Aufprall(float a) => klang?.Aufprall(a);
        public void Kontakt() => klang?.Kontakt();

        // Audio-Faden: keine Unity-Aufrufe, kein neuer Speicher
        void OnAudioFilterRead(float[] o, int kan)
        {
            var m = klang; if (m == null || kan < 1) return; m.Drehzahl = drehzahl; m.Gas = gas; m.Tempo = tempo; m.Schlupf = schlupf; m.Lader = lader; m.Laut = laut; m.Innen = innen; m.Boden = boden; m.Schaltet = schaltet; m.Belag = belag; float p = pegel, s = spitze;
            for (int i = 0; i + kan <= o.Length; i += kan)
            {
                m.Naechster(out float l, out float r); float y = (l + r) * .5f; p += (y * y - p) * .0002f; s = Math.Max(s, Math.Max(Math.Abs(l), Math.Abs(r)));
                if (kan == 1) o[i] += y; else for (int k = 0; k < kan; k++) o[i + k] += (k & 1) == 0 ? l : r;
            }
            pegel = p; spitze = s;
        }
    }
}
