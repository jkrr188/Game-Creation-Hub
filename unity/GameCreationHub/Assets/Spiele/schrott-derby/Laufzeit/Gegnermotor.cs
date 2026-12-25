using UnityEngine;

namespace Derby
{
    /// Motor eines Gegners: derselbe V8 wie beim Spieler, ohne Reifen und Wind, mit Richtung und Entfernung der AudioSource.
    /// Die Quelle spielt dafür einen Clip aus lauter Einsen, der hier mit dem Klang multipliziert wird (wie Basis/Ton/MotorTon)
    [RequireComponent(typeof(AudioSource))]
    public class Gegnermotor : MonoBehaviour
    {
        /// Setzt Derbyklang je Bild
        public volatile float drehzahl = 900, gas;
        public volatile bool an, boden = true;
        /// Je Gegner eine andere Zahl, sonst laufen zwei Motoren im Gleichklang
        public int saat = 20;
        volatile V8Klang klang;
        AudioClip traeger;

        void Start()
        {
            Neu(false);
            AudioSettings.OnAudioConfigurationChanged += Neu;
        }
        void OnDestroy()
        {
            AudioSettings.OnAudioConfigurationChanged -= Neu;
            if (traeger) Destroy(traeger);
        }
        void Neu(bool geraet)
        {
            int rate = AudioSettings.outputSampleRate;
            var a = GetComponent<AudioSource>();
            a.Stop();
            if (traeger) Destroy(traeger);
            var einsen = new float[rate];
            for (int i = 0; i < einsen.Length; i++) einsen[i] = 1;
            traeger = AudioClip.Create("Motor-Traeger", rate, 1, rate, false);
            traeger.SetData(einsen, 0);
            klang = new V8Klang(rate, saat, true) { An = false };
            a.clip = traeger;
            a.loop = true;
            a.Play();
        }

        // Audio-Faden: keine Unity-Aufrufe, kein neuer Speicher
        void OnAudioFilterRead(float[] o, int kan)
        {
            var m = klang;
            if (m == null || kan < 1 || !an && m.Stumm)
            {
                System.Array.Clear(o, 0, o.Length); // sonst kämen die Einsen als Gleichspannung heraus
                return;
            }
            m.An = an;
            m.Drehzahl = drehzahl;
            m.Gas = gas;
            m.Boden = boden;
            for (int i = 0; i + kan <= o.Length; i += kan)
            {
                m.Naechster(out float l, out float r);
                float y = (l + r) * .5f;
                for (int k = 0; k < kan; k++) o[i + k] *= y;
            }
        }
    }
}
