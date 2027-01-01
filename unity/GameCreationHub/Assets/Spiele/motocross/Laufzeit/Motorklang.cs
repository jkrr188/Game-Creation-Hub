using System;
using Basis.Ton;
using UnityEngine;

/// Klang des eigenen Motorrads. Gerechnet wird alles in Basis/Ton/MotorradMischung; hier kommen nur die Werte aus dem Spiel hinein
[RequireComponent(typeof(AudioSource))]
public class Motorklang : MonoBehaviour
{
    public volatile float drehzahl = .2f, gas, tempo, schlupf, laut = .5f; public volatile bool boden = true, schaltet; public volatile float pegel, spitze; // zum Prüfen
    /// innen: 1 = Ego-Sicht (Helm), 0 = Außenkamera · whip: Querlage in der Luft in Bogenmaß (Fahrwerk.Whip)
    public volatile float innen, whip;
    /// Boden und Umgebung, alles 0 … 1 (setzt MotocrossSinne): nass · Federung arbeitet · rau · Dreck vom Vordermann · mitten im Wald
    public volatile float nass, federn, rau, hagel, wald;
    /// auspuff: −1 = leiser Dämpfer, 0 = Serie, 1 = offener Rennauspuff · atem: Anstrengung des Fahrers, 0 = nicht zu hören
    public volatile float auspuff, atem;
    /// kick: Schwung nach einem gelungenen Moment · walken: Druck im Anlieger, beides 0 … 1
    public volatile float kick, walken;
    /// Lautstärke aus den Einstellungen, gilt auch für die Motoren der Gegner
    public float regler { set { mal = value; Fernklang.Regler = value; } }
    volatile float mal = 1;
    volatile MotorradMischung klang;
    void Awake() { Neu(); AudioSettings.OnAudioConfigurationChanged += Umgesteckt; }
    void OnDestroy() => AudioSettings.OnAudioConfigurationChanged -= Umgesteckt;
    void Umgesteckt(bool geraet) => Neu(); // anderes Ausgabegerät: Unity hält alle Quellen an, die Abtastrate kann neu sein
    MotorArt art = MotorArt.Viertakt; int hubraum = 450;
    /// Anderer Motor (gewähltes Bike)
    public void Setze(MotorArt a, int cm3) { if (a == art && cm3 == hubraum) return; art = a; hubraum = cm3; Neu(); }
    void Neu()
    {
        klang = new MotorradMischung(AudioSettings.outputSampleRate, hubraum, 7, art == MotorArt.Zweitakt, art == MotorArt.Elektro);
        var a = GetComponent<AudioSource>(); a.spatialBlend = 0; a.loop = true; a.playOnAwake = true; if (!a.isPlaying) a.Play();
    }
    /// Landung: Aufprall in m/s, Güte 1 = satt und trocken … 0 = hart und metallisch
    public void Aufprall(float a, float guete = .5f) => klang?.Aufprall(a, guete);
    /// Federung atmet an der Kante aus · Luftzug dicht vorbei, −1 = links, 1 = rechts
    public void Abdruck(float guete) => klang?.Abdruck(guete); public void Vorbei(float seite, float guete) => klang?.Vorbei(seite, guete);
    public void Sturz() => klang?.Sturz(); public void Ritsch() => klang?.Ritsch();
    /// Werkstatt: Motor neu anlassen. Gibt zurück, wie lange der Anlasser dreht (Sekunden)
    public float Anlassen() { var m = klang; if (m == null) return 0; m.Anlassen(); return m.AnlassZeit; }
    // Audio-Faden: keine Unity-Aufrufe, kein neuer Speicher
    void OnAudioFilterRead(float[] o, int kan)
    {
        var m = klang; if (m == null || kan < 1) return;
        m.Drehzahl = drehzahl; m.Gas = gas; m.Tempo = tempo; m.Schlupf = schlupf; m.Boden = boden; m.Schaltet = schaltet; m.Laut = laut * mal; m.Innen = innen; m.Whip = whip;
        m.Nass = nass; m.Federn = federn; m.Rau = rau; m.Hagel = hagel; m.Wald = wald; m.Auspuff = auspuff; m.Atem = atem; m.Kick = kick; m.Walken = walken;
        float p = pegel, s = spitze;
        for (int i = 0; i + kan <= o.Length; i += kan)
        {
            m.Naechster(out float l, out float r); float y = (l + r) * .5f; p += (y * y - p) * .0002f; s = Math.Max(s, Math.Max(Math.Abs(l), Math.Abs(r)));
            if (kan == 1) o[i] += y; else for (int k = 0; k < kan; k++) o[i + k] += (k & 1) == 0 ? l : r;
        }
        pegel = p; spitze = s;
    }
}
