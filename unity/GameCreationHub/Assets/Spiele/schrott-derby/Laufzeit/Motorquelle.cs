using UnityEngine;

namespace Derby
{
    /// Hängt den V8 an eine AudioSource. Das Spiel setzt die Felder von Klang je Bild
    [RequireComponent(typeof(AudioSource))]
    public class Motorquelle : MonoBehaviour
    {
        volatile V8Klang klang;
        /// Zum Prüfen: mittlere Leistung und größter Ausschlag
        public volatile float pegel, spitze;
        public V8Klang Klang => klang;

        void Awake()
        {
            Neu();
            AudioSettings.OnAudioConfigurationChanged += Umgesteckt;
        }
        void OnDestroy() => AudioSettings.OnAudioConfigurationChanged -= Umgesteckt;
        void Umgesteckt(bool geraet) => Neu(); // anderes Ausgabegerät: Unity hält alle Quellen an, die Abtastrate kann neu sein
        void Neu()
        {
            klang = new V8Klang(AudioSettings.outputSampleRate);
            var a = GetComponent<AudioSource>();
            a.spatialBlend = 0;
            a.loop = true;
            if (!a.isPlaying) a.Play();
        }

        // Audio-Faden: keine Unity-Aufrufe, kein neuer Speicher
        void OnAudioFilterRead(float[] o, int kan)
        {
            var m = klang;
            if (m == null || kan < 1) return;
            float p = pegel, s = spitze;
            for (int i = 0; i + kan <= o.Length; i += kan)
            {
                m.Naechster(out float l, out float r);
                float y = (l + r) * .5f;
                p += (y * y - p) * .0002f;
                if (y > s) s = y; else if (-y > s) s = -y;
                if (kan == 1) o[i] += y;
                else for (int k = 0; k < kan; k++) o[i + k] += (k & 1) == 0 ? l : r;
            }
            pegel = p;
            spitze = s;
        }
    }
}
