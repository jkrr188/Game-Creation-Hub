using System;
using UnityEngine;

// Vertrag zwischen Spiel (Zweig derby) und Aussehen (Zweig derbybild). Nur gemeinsam ändern.
//
// derbybild liefert im Editor (namespace Derby, Ordner Editor/):
//   DerbyBild.Baue(Transform welt)                         Arena, Licht, Himmel, Kulisse nach arena.json
//   DerbyAutos.Baue(string typ, Transform eltern)          → Wagenbild; typ: muscle, pickup, buggy, bosstruck
// und die Laufzeitklasse   public class Wagenbild : WagenbildVertrag   in Laufzeit/Wagenbild.cs.
//
// Gerechnet wird in Rechnung/*.cs mit eigenem Verfahren: das Spiel braucht keine Kollider und keine Rigidbodies.
// Die Szene enthält je Typ EINEN abgeschalteten Wagen als Vorlage. Das Spiel kopiert ihn zur Laufzeit (Instantiate)
// und wirft ihn am Ende weg: Wagenbild muss also ohne Editor-Zustand auskommen, Netze müssen lesbar bleiben.
// Vom Spiel kommen: Explosionen, Funken, Mündungsfeuer, Leuchtspur, Reifenspuren, Staub, Raketen, Geschenke, Anzeige.
// Von Wagenbild kommen: Karosserie, Räder, Waffen, Beulen, abfallende Teile, Rauch und Feuer am eigenen Wagen.
namespace Derby
{
    /// Lage eines Wagens für das Bild, je Bild neu (schon zwischen zwei Rechenschritten gemittelt).
    /// Räder immer in der Reihenfolge vorn links, vorn rechts, hinten links, hinten rechts
    public struct Stand
    {
        /// Fußpunkt: Mitte des Wagens auf Höhe der Reifenunterkante im Stand. +Z = vorn, +X = rechts
        public Vector3 ort;
        public Quaternion haltung;
        /// Lenkeinschlag der Vorderräder in Grad, + = rechts
        public float lenk;
        /// Je Rad: Einfederung in m gegen die Ruhelage (+ = Rad näher an der Karosserie, etwa −0,20 … +0,15)
        public float[] federweg;
        /// Je Rad: Drehwinkel in Grad (läuft vorwärts hoch)
        public float[] raddreh;
        /// Je Rad: 0 = haftet, 1 = rutscht voll
        public float[] schlupf;
        /// Vorwärtstempo in m/s, Gas −1 … 1, Bremse 0 … 1, Drehzahl 0 … 1
        public float tempo, gas, bremse, drehzahl;
        public bool handbremse;
        /// Schaden 0 = neu, 1 = zerstört (für Rauch aus der Haube, hängende Teile)
        public float schaden;
        /// MG-Turm auf dem Dach: Schwenk gegen die Wagenrichtung und Neigung in Grad (+ = nach oben)
        public float turm, turmHoch;
        /// true = Kamera sitzt am Dach oder in der Haube: was die Sicht verdeckt, ausblenden
        public bool innen;

        public static Stand Neu() => new Stand
        {
            haltung = Quaternion.identity,
            federweg = new float[4],
            raddreh = new float[4],
            schlupf = new float[4],
        };
    }

    /// Was das Spiel mit einem Wagen macht. Die Umsetzung heißt Wagenbild (eigene Datei, wird in der Szene gespeichert)
    public abstract class WagenbildVertrag : MonoBehaviour
    {
        /// Mündungen: +Z zeigt in Schussrichtung. mg hängt am Turm und schwenkt mit, raketen sitzt fest am Wagen.
        /// buggy und bosstruck brauchen mg, pickup keine Waffe (dann null)
        public Transform mg, raketen;
        /// Cockpit-Kamera: Augpunkt knapp hinter der Frontscheibe, Blick +Z
        public Transform auge;
        /// vorn links, vorn rechts, hinten links, hinten rechts (zweite Hinterachse des Bosstrucks läuft mit)
        public Transform[] raeder = new Transform[4];

        /// Gleich nach dem Kopieren, vor dem ersten Zeige: Farbe und Kleinkram je Wagen anders
        public virtual void Lack(int saat) { }
        /// Je Bild. Setzt auch transform.position und rotation
        public abstract void Zeige(Stand s, float dt);
        /// Treffer: lokal = Punkt im Wagen (Meter, Ursprung wie Stand.ort), staerke 0,1 = Kratzer … 1 = Totalschaden an der Stelle.
        /// Ab etwa 0,5 dürfen Teile in der Nähe abfallen (Stoßstange, Haube, Tür, Kotflügel) und liegen bleiben
        public abstract void Beule(Vector3 lokal, float staerke);
        /// Abgeschossen: ausgebrannt, Feuer und Rauch an. Zeige wird weiter gerufen, das Wrack rollt und wird geschoben
        public abstract void Wrack();
        /// MG-Treffer nah am Wagen: kurzes Aufblitzen (darf leer bleiben)
        public virtual void Blitz() { }
    }

    /// Hängt an jedem beweglichen Ding, das DerbyBild nach arena.json aufstellt. Der Ursprung liegt in der MITTE des Dings,
    /// das Spiel setzt Ort und Drehung und schaltet es beim Zerstören ab
    /// (steht in Feldding.cs, weil Unity gespeicherte Klassen in einer Datei mit ihrem Namen braucht).
    public enum Dingart { Fass, Kiste }

    // ---------- arena.json ----------
    // Meter, X = Ost, Z = Nord, yaw in Grad im Uhrzeigersinn von Norden (wie Unity). Boden überall y = 0.
    [Serializable] public class Arena
    {
        /// Innenseite der runden Mauer
        public float halbmesser = 60, mauer = 2.4f;
        public Platz start;
        /// Löcher in der Mauer, aus denen Gegner kommen (yaw zeigt in die Arena). Kettenvorhang davor: Wagen fahren hindurch,
        /// dahinter ein dunkler Gang von mindestens 12 m, breite = lichte Weite
        public Platz[] tore = new Platz[0];
        /// Keil: Mitte bei x/z, steigt in Richtung yaw von 0 auf hoehe. breite × laenge × hoehe
        public Platz[] rampen = new Platz[0];
        /// Explosive Fässer: Halbmesser 0,45, Höhe 1,1
        public Platz[] faesser = new Platz[0];
        /// Kisten: Würfel 1,2 m
        public Platz[] kisten = new Platz[0];
        /// Felsen: Halbmesser r auf Höhe der Stoßstange, etwa hoehe hoch
        public Platz[] felsen = new Platz[0];
    }
    [Serializable] public class Platz { public float x, z, yaw, breite, laenge, hoehe, r; }

    /// Maße, nach denen gerechnet wird. Die Modelle sollen sie auf etwa 5 cm treffen
    public sealed class Mass
    {
        public string typ;
        /// Länge, Breite, Höhe; Radhalbmesser, halbe Spurweite, halber Radstand (Achsen bei z = ±achse)
        public float l, b, h, rad, spur, achse;

        static readonly Mass[] ALLE =
        {
            new Mass { typ = "muscle", l = 4.7f, b = 1.95f, h = 1.35f, rad = .36f, spur = .82f, achse = 1.42f },
            new Mass { typ = "pickup", l = 5.2f, b = 2.05f, h = 1.85f, rad = .42f, spur = .87f, achse = 1.60f },
            new Mass { typ = "buggy", l = 3.7f, b = 1.95f, h = 1.65f, rad = .42f, spur = .84f, achse = 1.22f },
            new Mass { typ = "bosstruck", l = 7.2f, b = 2.9f, h = 3.2f, rad = .62f, spur = 1.18f, achse = 2.30f },
        };
        public static Mass Von(string typ) => Array.Find(ALLE, m => m.typ == typ) ?? ALLE[0];
    }
}
