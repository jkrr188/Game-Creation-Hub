// Was die Missionen 5, 6 und Straßenrausch über Mathe.cs hinaus brauchen: Bild, Ton und Szenenwechsel sind hier leer
using UnityEngine;

namespace Kampf
{
    public abstract class Polizist : Gegner { public abstract void Flieh(Vector3? ort); }
    public static class Zeitlupe { public static int zahl; public static void Los(float sekunden, float faktor) => zahl++; }
}
public static class Schauplaetze { public static string Hol(string name) => null; }
public class Sendewagen
{
    public float laeuft;
    public static Kampf.Fahrzeug letzter;
    public static Sendewagen Baue(Kampf.Fahrzeug wagen, Vector3 ort, Material stoff) { letzter = wagen; if (wagen) wagen.leben = 1e6f; return new(); }
}
