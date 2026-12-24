using Basis.Ton;
using UnityEngine;

namespace Falllinie
{
    /// Hängt RadKlang und die Waldgeräusche (Basis/Ton/NaturKlang) an eine AudioSource. Spiel.cs setzt die Werte je Bild
    [RequireComponent(typeof(AudioSource))]
    public class Klang : MonoBehaviour
    {
        volatile RadKlang rad; volatile NaturKlang natur;
        /// zum Prüfen: mittlere Leistung und größter Ausschlag
        public volatile float pegel, spitze;
        float gabelAlt;

        void Awake() { Neu(); AudioSettings.OnAudioConfigurationChanged += Umgesteckt; }
        void OnDestroy() => AudioSettings.OnAudioConfigurationChanged -= Umgesteckt;
        void Umgesteckt(bool geraet) => Neu(); // anderes Ausgabegerät: Unity hält alle Quellen an, die Abtastrate kann neu sein
        void Neu()
        {
            rad = new RadKlang(AudioSettings.outputSampleRate); natur = new NaturKlang(AudioSettings.outputSampleRate, 11) { Wald = .9f };
            var a = GetComponent<AudioSource>(); a.spatialBlend = 0; a.loop = true; a.playOnAwake = true; if (!a.isPlaying) a.Play();
        }
        public void Zeige(Fahrwerk b, bool ego, float laut, float dt)
        {
            var r = rad; if (r == null) return;
            r.Tempo = b.tempo; r.Rau = b.boden ? b.rau : 0; r.Schlupf = Mathf.Clamp01((b.schlupf - .06f) * 3); r.Tritt = b.tritt ? b.pedal : 0; r.Bremse = b.boden ? Mathf.Max(b.brems, b.vorn) : 0;
            r.Boden = b.boden; r.Innen = ego ? 1 : 0; r.Laut = laut;
            // schnelles Ein- und Ausfedern lässt die Kette schlagen
            float ruck = dt > 0 ? Mathf.Abs(b.daempfer - gabelAlt) / dt : 0; gabelAlt = b.daempfer; if (ruck > .9f && b.tempo > 2) r.Kettenschlag((ruck - .7f) * .35f);
            var n = natur; if (n != null) { n.Laut = Mathf.Min(1, laut * 1.2f); n.Innen = ego ? .7f : 0; }
        }
        /// Zuschauer am Ziel: 0 = weit weg, 1 = direkt daneben
        public void Publikum(float nah) { var n = natur; if (n != null) n.Publikum = nah; }
        public void Jubel(float staerke) => natur?.Jubel(staerke);
        public void Aufprall(float a) => rad?.Aufprall(a);
        public void Sturz() => rad?.Sturz();
        public void Glocke(float hz, float staerke = .5f) => rad?.Glocke(hz, staerke);

        // Audio-Faden: keine Unity-Aufrufe, kein neuer Speicher
        void OnAudioFilterRead(float[] o, int kan)
        {
            var r = rad; var n = natur; if (r == null || n == null || kan < 1) return; float p = pegel, s = spitze;
            for (int i = 0; i + kan <= o.Length; i += kan)
            {
                r.Naechster(out float l, out float re); n.Naechster(out float nl, out float nr); l = Mathf.Clamp(l + nl, -1, 1); re = Mathf.Clamp(re + nr, -1, 1);
                float y = (l + re) * .5f; p += (y * y - p) * .0002f; s = Mathf.Max(s, Mathf.Abs(y));
                if (kan == 1) o[i] += y; else for (int k = 0; k < kan; k++) o[i + k] += (k & 1) == 0 ? l : re;
            }
            pegel = p; spitze = s;
        }
    }
}
