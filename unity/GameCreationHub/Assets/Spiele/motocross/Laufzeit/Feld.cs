using System;
using System.Collections.Generic;
using UnityEngine;

/// Ein Gegner: echtes Fahrwerk, eigener Kopf
public partial class Rivale
{
    public string name; public int nummer; public Color farbe;
    public Fahrwerk b;
    /// raus = ausgeschieden (K.-o.-Rennen), imZiel = hat alle Runden gefahren, zielzeit = Sekunden seit dem Start
    public bool raus, imZiel;
    public float zielzeit;
}

/// Das Fahrerfeld. Rechnung hier (läuft auch ohne Szene), Anzeige in FeldAnzeige.cs.
/// Reihenfolge je 1/60-s-Schritt: erst Fahrwerk des Spielers, dann Feld.Schritt, dann Lage.Von(spieler)
public partial class Feld
{
    public readonly List<Rivale> alle = new();
    /// Rennlänge. 0 = endlos, sonst setzt das Feld imZiel und zielzeit selbst
    public int runden;
    /// Der Spieler berührt einen Gegner: wer, und wie stark (0 … 1). Für Klang, Kamera und Gamepad
    public Action<Rivale, float> Beruehrung;
    /// Zeit des Spielers im Ziel, 0 = fährt noch
    public float SpielerZeit { get; private set; }

    public Feld(Strecke T, MotorradWerte w, Fahrwerk spieler, int anzahl, int stufe, int runden = 0) { this.runden = runden; }
    /// Alle zurück ans Startgatter (den Spieler setzt Fahrwerk.Neustart zurück)
    public void Neustart() { }
    /// Ein Schritt von 1/60 s, nur nach dem Start
    public void Schritt() { }
    /// 1 = vorn
    public int Platz => 1;
    /// Gegner scheidet aus, fährt an den Rand und verschwindet
    public void Raus(Rivale r) { r.raus = true; }
}
