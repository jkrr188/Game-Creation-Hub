using UnityEngine;

/// Hängt am AudioListener und lässt PsycheKlang über die fertige Summe laufen, vor der Endstufe (die kommt erst im ersten Update dazu).
/// Wird nur per Code erzeugt
[DisallowMultipleComponent]
public sealed class PsycheOhr : MonoBehaviour
{
    volatile PsycheKlang klang;
    public PsycheKlang Klang => klang;

    void Awake()
    {
        Neu(false);
        AudioSettings.OnAudioConfigurationChanged += Neu;
    }
    void OnDestroy() => AudioSettings.OnAudioConfigurationChanged -= Neu;
    void Neu(bool geraet) => klang = new PsycheKlang(AudioSettings.outputSampleRate);

    // Audio-Faden: keine Unity-Aufrufe, kein neuer Speicher
    void OnAudioFilterRead(float[] data, int channels) => klang?.Rechne(data, channels);
}
