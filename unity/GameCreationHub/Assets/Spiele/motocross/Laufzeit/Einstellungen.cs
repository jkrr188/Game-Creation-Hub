using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mx
{
    /// Was der Spieler einstellt und was nichts mit der Fahrphysik zu tun hat (die steht in den Reglern, MotocrossRegler.cs).
    /// Jeder Wert ist eine Zahl unter „mx2-…“ in PlayerPrefs. Lesen darf jeder, die Seite dazu steht in MenueEinstellungen.cs
    public static class Einstellungen
    {
        public class Wert
        {
            public readonly string key;
            public readonly float std;
            float wert;
            bool gelesen;
            public Wert(string key, float std) { this.key = "mx2-" + key; this.std = std; alle.Add(this); }
            public float Zahl
            {
                get
                {
                    if (gelesen) return wert;
                    gelesen = true;
                    return wert = Pruefung ? std : PlayerPrefs.GetFloat(key, std);
                }
            }
            public int Stufe => Mathf.RoundToInt(Zahl);
            public bool An => Zahl > .5f;
            public void Setze(float w)
            {
                if (Zahl == w) return;
                wert = w;
                if (!Pruefung) { if (w == std) PlayerPrefs.DeleteKey(key); else PlayerPrefs.SetFloat(key, w); }
                Geaendert?.Invoke();
            }
            public void Vergiss() => gelesen = false;
        }
        static readonly List<Wert> alle = new();
        /// Ein Wert ist neu. Was nicht in jedem Bild gelesen wird, hängt sich hier an
        public static event Action Geaendert;
        /// Prüflauf (Bilder, Messung, Probe): überall die Standardwerte, nichts wird gespeichert
        public static bool Pruefung { get; private set; }
        public static void Beginne(bool pruefung) { Pruefung = pruefung; foreach (var w in alle) w.Vergiss(); }

        // ---------- Grafik (wirkt in Guete.cs, Unschärfe in Tempobild.cs) ----------
        public static readonly int[] SCHAERFEN = { 0, 50, 60, 70, 80, 90, 100 }, RATEN = { 0, 60, 90, 120, 144, -1 };
        public static readonly float[] SCHATTEN = { .45f, .7f, 1 };
        /// Platz in SCHAERFEN, 0 = die Bildgüte entscheidet · Platz in RATEN, 0 = wie der Monitor, −1 = ohne Grenze · Platz in SCHATTEN
        public static readonly Wert Schaerfe = new("schaerfe", 0), Rate = new("rate", 0), VSync = new("vsync", 0), Schatten = new("schatten", 2);
        public static readonly Wert Gras = new("gras", 1), Weite = new("weite", 1), Unschaerfe = new("unschaerfe", 1), Helligkeit = new("helligkeit", 0), Zaehler = new("zaehler", 0);
        // ---------- Ton ----------
        public static readonly Wert Gesamt = new("ton-gesamt", 1), Motor = new("ton-motor", 1), Umgebung = new("ton-umgebung", 1), Effekte = new("ton-effekte", 1);
        // ---------- Steuerung (Eingabe.cs, Vibration in Motocross.cs) ----------
        public static readonly Wert Lenken = new("lenkgefuehl", 1), Totzone = new("totzone", .09f), Kurve = new("stickkurve", .55f), Vibration = new("vibration", 1), GewichtUm = new("gewicht-um", 0);
        // ---------- Kamera (Kameramann.cs, Helmsicht.cs, Brillenrahmen in Dreck.cs, Zeitlupe in MotocrossAuge.cs) ----------
        public static readonly Wert Abstand = new("abstand", 1), Sichtfeld = new("sichtfeld", 0), Wackeln = new("wackeln", 1), Horizont = new("horizont", 0), Brille = new("brillenrahmen", 1), Zeitlupe = new("zeitlupe", 1);
        // ---------- Fahrhilfe (Motocross.cs) ----------
        /// Anzeige beim Fahren: 0 = aus, 1 = voll, 2 = wenig. So gilt ein altes „An“ weiter als voll
        public static readonly Wert Texte = new("texte", 1), Hud = new("anzeige", 1);
    }
}
