using System;
using System.Globalization;
using System.IO;
using Basis.Ton;
using UnityEngine;

/// Nimmt auf, was am Ende aus den Lautsprechern käme: „-vorfuehren -bike furie -aufnahme <datei.wav> [-dauer 40] [-gesamt 35]“.
/// Hängt hinter der Endstufe am AudioListener, also nach dem Begrenzer. Schreibt daneben eine Zeile mit Spitze, Pegel und wie weit der Begrenzer eingriff, dann Ende
public class Tonaufnahme : MonoBehaviour
{
    static string Arg(string name)
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, name);
        return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
    }
    static float Zahl(string name, float sonst) => float.TryParse(Arg(name), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : sonst;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Start0()
    {
        if (Arg("-aufnahme") is not { Length: > 0 }) return;
        var o = new GameObject("Tonaufnahme");
        DontDestroyOnLoad(o);
        o.AddComponent<Tonaufnahme>();
    }

    float dauer, gesamt, seit, tiefster = 1;
    int eingriffe, bilder;
    Endstufe endstufe;
    Band band;

    void Start()
    {
        dauer = Zahl("-dauer", 40);
        gesamt = Zahl("-gesamt", 100) / 100;
    }
    void LateUpdate()
    {
        AudioListener.volume = gesamt; // die Regler des Spielers sollen die Messung nicht ändern
        if (!endstufe)
        {
            endstufe = FindAnyObjectByType<Endstufe>();
            if (!endstufe || Time.realtimeSinceStartup < 6) { endstufe = null; return; } // Laden abwarten
            band = endstufe.gameObject.AddComponent<Band>();
            band.Beginne(dauer + 1);
        }
        seit += Time.unscaledDeltaTime;
        bilder++;
        float f = endstufe.Faktor;
        tiefster = Mathf.Min(tiefster, f);
        if (f < .9f) eingriffe++;
        if (seit < dauer) return;
        string datei = Arg("-aufnahme");
        string z = band.Schreibe(datei) + string.Format(CultureInfo.InvariantCulture, " · Begrenzer tiefster {0:0.00}, unter 0,9 in {1:0.0} % der Bilder", tiefster, 100f * eingriffe / bilder);
        File.WriteAllText(Path.ChangeExtension(datei, ".txt"), z + "\n");
        Debug.Log("AUFNAHME " + z);
        enabled = false;
        Application.Quit();
    }

    class Band : MonoBehaviour
    {
        float[] puffer;
        volatile int voll;
        int kan = 2, rate;
        public void Beginne(float sekunden)
        {
            rate = AudioSettings.outputSampleRate;
            puffer = new float[(int)(sekunden * rate) * 2];
        }
        // Audio-Faden: kein neuer Speicher
        void OnAudioFilterRead(float[] x, int kanaele)
        {
            var p = puffer;
            if (p == null) return;
            kan = kanaele;
            int n = voll;
            for (int i = 0; i + kanaele <= x.Length && n + 2 <= p.Length; i += kanaele) { p[n++] = x[i]; p[n++] = x[i + (kanaele > 1 ? 1 : 0)]; }
            voll = n;
        }
        public string Schreibe(string datei)
        {
            int n = voll, hart = 0;
            float spitze = 0;
            double summe = 0;
            using var w = new BinaryWriter(File.Create(datei));
            w.Write(0x46464952); w.Write(36 + n * 2); w.Write(0x45564157); w.Write(0x20746d66); w.Write(16);
            w.Write((short)1); w.Write((short)2); w.Write(rate); w.Write(rate * 4); w.Write((short)4); w.Write((short)16); w.Write(0x61746164); w.Write(n * 2);
            for (int i = 0; i < n; i++)
            {
                float v = puffer[i], b = Mathf.Abs(v);
                if (b > spitze) spitze = b;
                if (b >= .98f) hart++;
                summe += v * v;
                w.Write((short)Mathf.RoundToInt(Mathf.Clamp(v, -1, 1) * 32767));
            }
            return string.Format(CultureInfo.InvariantCulture, "{0:0.0} s, Spitze {1:0.000}, hart abgeschnitten {2} Werte, Pegel {3:0.0} dB", n / 2f / rate, spitze, hart, 10 * Math.Log10(summe / Math.Max(1, n) + 1e-12));
        }
    }
}
