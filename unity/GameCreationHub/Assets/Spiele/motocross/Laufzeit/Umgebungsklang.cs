using System;
using System.Collections.Generic;
using Basis.Ton;
using UnityEngine;

/// Leise Umgebung (Basis/Ton/NaturKlang): Blätter und Vögel je nach Wald, Publikum an der Tribüne und am letzten Sprung vor dem Ziel.
/// Anschluss: umgebung = Umgebungsklang.Baue(T, kamera.transform); danach nur noch Jubel(), innen und laut
[RequireComponent(typeof(AudioSource))]
public class Umgebungsklang : MonoBehaviour
{
    /// laut: 0 = still (Pause) · innen: 1 = Ego-Sicht (Helm)
    public volatile float laut = 1, innen;
    /// Lautstärke aus den Einstellungen
    public volatile float regler = 1;
    /// Wie dicht der Wald um den Zuhörer steht, 0 … 1: davon hängt der Nachhall des Motors ab
    public float Waldig { get; private set; }
    volatile NaturKlang klang; Transform hoerer; Bewuchs wald; readonly List<(Vector3 ort, float gewicht)> leute = new(); float bis;

    public static Umgebungsklang Baue(Strecke T, Transform hoerer)
    {
        var g = new GameObject("Umgebungsklang"); var u = g.AddComponent<Umgebungsklang>(); u.hoerer = hoerer; u.wald = Bewuchs.Von(T);
        foreach (var p in Bewuchs.Lager(T)) if (p.was == Bewuchs.Bau.Tribuene) u.leute.Add((p.ort, 1));
        var ziel = T.teile.FindLast(f => f.art == "sprung"); if (ziel != null && !T.frei) u.leute.Add((T.Ort((ziel.s + ziel.ende) / 2, -T.W - 5, out _), .7f)); u.Miss(); return u;
    }
    void Awake() { Neu(); AudioSettings.OnAudioConfigurationChanged += Umgesteckt; }
    void OnDestroy() => AudioSettings.OnAudioConfigurationChanged -= Umgesteckt;
    void Umgesteckt(bool geraet) { Neu(); Miss(); }
    void Neu()
    {
        klang = new NaturKlang(AudioSettings.outputSampleRate, 5) { Laut = laut * regler };
        var a = GetComponent<AudioSource>(); a.spatialBlend = 0; a.loop = true; a.playOnAwake = true; if (!a.isPlaying) a.Play();
    }
    /// 0,3 = ein paar Rufe, 1 = alle stehen. Weit weg von der Tribüne kommt nur ein leiser Rest an
    public void Jubel(float staerke) => klang?.Jubel(staerke);
    void Update() { bis -= Time.unscaledDeltaTime; if (bis <= 0) { bis = .1f; Miss(); } var k = klang; if (k != null) { k.Laut = laut * regler; k.Innen = innen; } }
    /// Zehnmal je Sekunde reicht, geglättet wird im Klang
    void Miss()
    {
        var k = klang; if (k == null || !hoerer) return; var o = hoerer.position; if (wald != null) k.Wald = Waldig = wald.Wald(o.x, o.z); float nah = 0; var seite = Vector3.zero;
        foreach (var (ort, g) in leute) { var d = ort - o; d.y = 0; float n = g / (1 + d.sqrMagnitude / (22f * 22f)); nah = Mathf.Max(nah, n); seite += d.normalized * n * n; }
        k.Publikum = nah; k.Seite = seite.sqrMagnitude > 1e-6f ? Vector3.Dot(seite.normalized, hoerer.right) * .8f : 0;
    }
    // Audio-Faden: keine Unity-Aufrufe, kein neuer Speicher
    void OnAudioFilterRead(float[] o, int kan) => klang?.Fuelle(o, kan);
}
