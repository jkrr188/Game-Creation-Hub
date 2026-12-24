using System;
using UnityEngine;

namespace Derby
{
    /// Alle Stellwerte. Zahlen und Namen der Regler wie im Browser-Original (tune), der Rest ist daraus abgeleitet
    [Serializable] public class Regeln
    {
        public Fahrwerte auto = new Fahrwerte();
        public float mgSchaden = 7, mgPause = .09f, mgWeit = 90, mgStreu = .02f;
        public float raketeSchaden = 70, raketeKreis = 7, raketeTempo = 55, raketePause = .9f;
        public int raketen = 10;
        public float ramm = 1;
        public int bossAlle = 4;
        public float zeitlupe = 1;
        /// 0 leicht, 1 normal, 2 schwer
        public int stufe = 1;

        public static readonly string[] STUFEN = { "Leicht", "Normal", "Schwer" };
        public float GegnerSchaden => stufe == 0 ? .42f : stufe == 1 ? .68f : 1.05f;
        public float GegnerLeben => stufe == 0 ? 1.25f : stufe == 1 ? 1.6f : 2;
        public float GegnerDrang => stufe == 0 ? .82f : stufe == 1 ? .95f : 1.05f;
        /// Punkte-Faktor, damit sich „Schwer“ lohnt
        public float Punkte => stufe == 0 ? .75f : stufe == 1 ? 1 : 1.5f;
        /// Reparatur nach einer geschafften Welle
        public float Pause => stufe == 0 ? 30 : stufe == 1 ? 18 : 8;
        /// So viele Gegner sind höchstens gleichzeitig im Feld, der Rest wartet hinter den Toren
        public int Hoechstens => stufe == 0 ? 6 : stufe == 1 ? 8 : 10;
    }

    /// Festwerte je Gegnertyp (Leben, Waffe, Feuerpause, Schaden wie im Original)
    public sealed class Typwerte
    {
        public string typ, name, fahrt;
        public float leben, pause, schaden, drang, schwenk;
        public int punkte;
        public bool schiesst;

        public static readonly Typwerte SPIELER = new Typwerte { typ = "muscle", name = "Du", fahrt = "arcade", leben = 100 };
        public static readonly Typwerte RAMMER = new Typwerte { typ = "pickup", name = "Rammer", fahrt = "truck", leben = 45, drang = 1, punkte = 100 };
        public static readonly Typwerte SCHUETZE = new Typwerte
        {
            typ = "buggy", name = "Schütze", fahrt = "drift", leben = 30, drang = .8f, punkte = 100,
            schiesst = true, pause = .55f, schaden = 4, schwenk = 70,
        };
        public static readonly Typwerte BOSS = new Typwerte
        {
            typ = "bosstruck", name = "Schrottkönig", fahrt = "truck", leben = 420, drang = 1, punkte = 1000,
            schiesst = true, pause = .25f, schaden = 3, schwenk = 100,
        };
    }

    /// Was gerade passiert ist, für Bild, Klang, Anzeige und Prüfung
    public enum Was
    {
        Schuss, Treffer, Querschlaeger, Rakete, Explosion, Ramm, Aufprall, Beule, Abschuss, Kaputt, Landung,
        FassScharf, KisteBruch, Geschenk, GeschenkDa, GeschenkWeg, Welle, WelleGeschafft, Horn, Spielende, Nachschub, Leer,
    }
    public struct Ereignis
    {
        public Was was;
        public Vector3 ort, richt;
        public float kraft;
        public Wagen wagen, anderer;
        public Ding ding;
        public int zahl;
        public string text;
    }

    public sealed class Wagen
    {
        public string typ;
        public Typwerte werte;
        public Fahrwerk f;
        public float leben, voll, mgPause, raketePause, turm, turmHoch, nitro, seitTreffer = 99, schrottZeit;
        public int raketen, nummer, tor;
        public bool spieler, wrack, einfahrt, rammSchuld;
        /// Verschwindet: Wrack versinkt, wenn zu viele herumliegen (0 … 1)
        public float versinkt;
        public Kopf kopf;
        public Steuer steuer;
        public bool lebt => !wrack && leben > 0;
        public bool boss => typ == "bosstruck";
        /// Punkt in Wagenmaßen (Ursprung wie Stand.ort)
        public Vector3 Lokal(Vector3 welt) => Quaternion.Inverse(f.q) * (welt - f.Fuss);
        /// Mündung des Turms, passend zu Wagenbild auf etwa 10 cm
        public Vector3 Muendung => f.Fuss + f.q * new Vector3(0, f.M.h + .25f, 0) + ZielRichtung * .9f;
        public Vector3 ZielRichtung => Quaternion.AngleAxis(f.Yaw + turm, Vector3.up) * Vector3.forward;
        public Vector3 Mitte => f.p + f.Oben * (f.M.h * .5f - f.sp);
    }

    public sealed class Geschoss
    {
        public Vector3 p, r;
        public float zeit;
        public Wagen von, ziel;
        public int nummer;
    }

    public sealed class Geschenk
    {
        public Vector3 p;
        public bool leben;
        public float zeit;
        public int nummer;
    }
}
