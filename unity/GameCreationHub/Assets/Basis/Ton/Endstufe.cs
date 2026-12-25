using UnityEngine;

namespace Basis.Ton
{
    /// Hängt den Begrenzer in jedem Spiel von selbst an den AudioListener der Szene, dort kommt die fertige Summe aller Klänge vorbei
    [DisallowMultipleComponent]
    public sealed class Endstufe : MonoBehaviour
    {
        volatile Begrenzer begrenzer;
        /// Wie weit gerade zurückgenommen wird, zum Prüfen (1 = gar nicht)
        public float Faktor => begrenzer?.Faktor ?? 1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Start0()
        {
            var o = new GameObject("Endstufe");
            DontDestroyOnLoad(o);
            o.AddComponent<EndstufenWaechter>();
        }
        void Awake()
        {
            Neu(false);
            AudioSettings.OnAudioConfigurationChanged += Neu;
        }
        void OnDestroy() => AudioSettings.OnAudioConfigurationChanged -= Neu;
        void Neu(bool geraet) => begrenzer = new Begrenzer(AudioSettings.outputSampleRate);

        // Audio-Faden: keine Unity-Aufrufe, kein neuer Speicher
        void OnAudioFilterRead(float[] data, int channels) => begrenzer?.Rechne(data, channels);
    }

    /// Schaut nach jedem Szenen- oder Kamerawechsel, ob der Zuhörer schon eine Endstufe hat. Wird nur per Code erzeugt, nie gespeichert
    sealed class EndstufenWaechter : MonoBehaviour
    {
        AudioListener ohr;
        float bis;

        void Update()
        {
            bis -= Time.unscaledDeltaTime;
            if (ohr && ohr.isActiveAndEnabled || bis > 0) return;
            // Nach einem Wechsel sofort suchen; gibt es gerade keinen Zuhörer, nur zweimal je Sekunde
            ohr = null;
            foreach (var o in FindObjectsByType<AudioListener>(FindObjectsSortMode.None)) if (o.isActiveAndEnabled) ohr = o; // auch abgeschaltete kommen mit
            if (!ohr) bis = .5f;
            else if (!ohr.GetComponent<Endstufe>()) ohr.gameObject.AddComponent<Endstufe>();
        }
    }
}
