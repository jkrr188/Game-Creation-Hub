using System;
using UnityEngine;

namespace Sternensprung
{
    /// Hängt SternMischung an eine AudioSource
    [RequireComponent(typeof(AudioSource))]
    public class Sternklang : MonoBehaviour
    {
        /// Gemessener Pegel, für -probe
        [NonSerialized] public volatile float pegel, spitze;
        volatile SternMischung m;
        float musik = .5f, laut = .8f, dumpf; int stueck;

        void Awake() { Neu(); AudioSettings.OnAudioConfigurationChanged += Umgesteckt; }
        void OnDestroy() => AudioSettings.OnAudioConfigurationChanged -= Umgesteckt;
        void Umgesteckt(bool geraet) => Neu(); // anderes Ausgabegerät: Unity hält alle Quellen an, die Abtastrate kann neu sein
        void Neu()
        {
            m = new SternMischung(AudioSettings.outputSampleRate);
            Stelle(musik, laut, dumpf, stueck);
            var a = GetComponent<AudioSource>();
            a.spatialBlend = 0; a.loop = true;
            if (!a.isPlaying) a.Play();
        }
        public void Spiele(string was, float wert = 0) => m?.Spiele(was, wert);
        public void Stelle(float musik, float laut, float dumpf, int stueck)
        {
            this.musik = musik; this.laut = laut; this.dumpf = dumpf; this.stueck = stueck;
            if (m is not { } x) return;
            x.Musik = musik; x.Laut = laut; x.Dumpf = dumpf; x.Stueck = stueck;
        }

        // Audio-Faden: keine Unity-Aufrufe, kein neuer Speicher
        void OnAudioFilterRead(float[] o, int kan)
        {
            var x = m;
            if (x == null || kan < 1) return;
            float p = pegel, s = spitze * .98f;
            for (int i = 0; i + kan <= o.Length; i += kan)
            {
                x.Naechster(out float l, out float r);
                float y = (l + r) * .5f;
                p += (y * y - p) * .0002f; s = Math.Max(s, Math.Max(Math.Abs(l), Math.Abs(r)));
                if (kan == 1) o[i] += y; else for (int k = 0; k < kan; k++) o[i + k] += (k & 1) == 0 ? l : r;
            }
            pegel = p; spitze = s;
        }
    }
}
