using UnityEngine;

namespace Rallye
{
    /// Maße des Wagens in Metern, für Rechnung und Bild gleich. Räder immer in der Reihenfolge vorn links, vorn rechts, hinten links, hinten rechts
    public static class Masse
    {
        public const float RADSTAND = 2.55f, SPUR = 1.56f, RAD = .325f, VORN = 1.21f, HINTEN = RADSTAND - VORN;
        public const float LAENGE = 4.15f, BREITE = 1.84f, HOEHE = 1.38f;
        /// Kameras im Wagen (Ursprung wie Stand.ort). Hat der Wagen Kinder namens „Auge“ oder „Haube“, gelten deren Lagen statt dieser Werte
        public static readonly Vector3 AUGE = new(-.36f, 1.10f, -.18f), HAUBE = new(0, 1.12f, .62f);
        /// Radmitte im Wagen bei Federweg 0 (steht ruhig). Bei Federweg f rückt das Rad um f nach oben
        public static Vector3 Radmitte(int i) => new((i & 1) == 0 ? -SPUR / 2 : SPUR / 2, RAD, i < 2 ? VORN : -HINTEN);
    }

    /// Alles, was das Bild vom Wagen wissen muss. Der Ursprung liegt am Boden unter dem Schwerpunkt, +Z = vorn, +X = rechts
    public struct Stand
    {
        public Vector3 ort;
        public Quaternion haltung;
        /// tempo m/s (rückwärts negativ), lenk = Einschlag der Vorderräder in Grad (rechts +), gas und bremse 0…1, drehzahl 1/min
        public float tempo, lenk, gas, bremse, drehzahl;
        /// −1 = rückwärts, 1…6
        public int gang;
        /// federweg: Meter, + = eingefedert, 0 = Ruhelage · raddreh: Grad, vorwärts + · schlupf: 0 = rollt, 1 = rutscht voll
        public float[] federweg, raddreh, schlupf;
        public bool luft;
        public bool handbremse;

        public static Stand Neu() => new() { haltung = Quaternion.identity, gang = 1, drehzahl = 1000, federweg = new float[4], raddreh = new float[4], schlupf = new float[4] };
    }
}
