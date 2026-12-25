using System;
using UnityEngine;

/// Sitzt am Motorrad der Szene und kennt die umgefärbten Stoffe der Gegner. Gebaut von Editor/MotocrossFahrer.cs, benutzt von FeldAnzeige.cs.
/// So stecken Stoffe und Bilder sicher im fertigen Programm, und zur Laufzeit wird kein Material neu angelegt
public class Rivalenstoffe : MonoBehaviour
{
    [Serializable] public class Satz { public int nummer; public Material[] neu; public Material schild; }
    /// alt[i] wird bei einem Gegner durch neu[i] ersetzt
    public Material[] alt; public Satz[] saetze;
    /// Startnummern-Flächen über dem vorderen und den seitlichen Schildern, im Raum des Netzes „lenkung“ bzw. „rahmen“
    public Mesh schildVorn, schildSeite; public Transform ortVorn, ortSeite;

    public Satz Fuer(int nummer) => Array.Find(saetze, s => s.nummer == nummer);
}
