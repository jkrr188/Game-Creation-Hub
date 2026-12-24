using UnityEngine;

namespace Basis.Ton
{
    /// <summary>
    /// Hängt den berechneten Motorklang (<see cref="MotorKlang"/>) an eine AudioSource.
    /// Das Fahr-Skript setzt je Bild Drehzahl, Gas und Last und ruft beim Gangwechsel Schalten() auf.
    ///
    /// Die AudioSource spielt dafür einen Clip aus lauter Einsen, der hier mit dem Klang multipliziert wird.
    /// So gelten Lautstärke, Entfernung und Richtung der AudioSource; ohne Clip ignoriert Unity bei
    /// OnAudioFilterRead die Position im Raum. Ein eigener Clip in der AudioSource wird deshalb ersetzt.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    [DisallowMultipleComponent]
    [AddComponentMenu("Basis/Ton/Motor-Ton")]
    public sealed class MotorTon : MonoBehaviour
    {
        [Tooltip("Kurbelwelle in 1/min")]
        [Range(0f, 14000f)] public float Drehzahl = 1800f;
        [Tooltip("Drosselklappe, 0 = zu, 1 = voll")]
        [Range(0f, 1f)] public float Gas;
        [Tooltip("Wie schwer der Motor zieht: 0 = Leerlauf oder in der Luft, 1 = voller Vortrieb")]
        [Range(0f, 1f)] public float Last;
        [Tooltip("Zündung. Aus = der Motor verstummt weich")]
        public bool An = true;

        [Header("Wirkt beim Einschalten der Komponente")]
        [Tooltip("cm³: 250 = hell und hoch drehend, 450 = tief und bauchig")]
        [Range(250f, 450f)] public float Hubraum = 450f;
        [Tooltip("0 = automatisch. Gleiche Zahl = gleicher Motor")]
        public int Saat;

        static int laufendeNummer;      // jedes Motorrad bekommt einen eigenen Zufall

        AudioSource quelle;
        AudioClip traeger;
        volatile MotorKlang klang;      // wird vom Audio-Thread gelesen

        /// <summary>Der Synth dahinter (Leerlauf, Begrenzer, AusAnteil). Null, solange die Komponente aus ist.</summary>
        public MotorKlang Klang => klang;

        /// <summary>Beim Gangwechsel einmal aufrufen.</summary>
        public void Schalten() => klang?.Schalten();

        void OnEnable()
        {
            quelle = GetComponent<AudioSource>();
            AudioSettings.OnAudioConfigurationChanged += TonNeuEingestellt;
            Starte();
        }

        void OnDisable()
        {
            AudioSettings.OnAudioConfigurationChanged -= TonNeuEingestellt;
            klang = null;
            if (quelle != null)
            {
                quelle.Stop();
                if (quelle.clip == traeger) quelle.clip = null;
            }
            if (traeger != null) Destroy(traeger);
            traeger = null;
        }

        void Update()
        {
            var k = klang;
            if (k == null) return;
            k.Setze(Drehzahl, Gas, Last);
            k.An = An;
        }

        // Anderes Ausgabegerät oder andere Abtastrate: Unity hält alle Quellen an, der Klang wird neu gebaut
        void TonNeuEingestellt(bool geraetGewechselt) => Starte();

        void Starte()
        {
            int rate = AudioSettings.outputSampleRate;
            var neu = new MotorKlang(rate, Hubraum, Saat != 0 ? Saat : ++laufendeNummer);
            neu.Setze(Drehzahl, Gas, Last);
            neu.An = An;

            quelle.Stop();
            if (traeger != null) Destroy(traeger);
            var einsen = new float[rate];
            for (int i = 0; i < einsen.Length; i++) einsen[i] = 1f;
            traeger = AudioClip.Create("Motor-Traeger", einsen.Length, 1, rate, false);
            traeger.SetData(einsen, 0);

            klang = neu;
            quelle.clip = traeger;
            quelle.loop = true;
            quelle.Play();
        }

        // Läuft im Audio-Thread: keine Unity-Aufrufe, kein neuer Speicher
        void OnAudioFilterRead(float[] data, int channels)
        {
            var k = klang;
            if (k != null) k.Multipliziere(data, channels);
            else System.Array.Clear(data, 0, data.Length);      // sonst kämen die Einsen als Gleichspannung heraus
        }
    }
}
