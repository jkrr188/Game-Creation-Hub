using System;
using UnityEngine;

namespace Sternensprung
{
    // Vertrag zwischen Spiel (Laufzeit, SternBau) und Bild (SternBild, PipBild).
    //
    // Maße: Meter, x = Ost, y = hoch, z = Nord (nach vorn). Gier in Grad wie Quaternion.Euler(0, gier, 0).
    //
    // SternBild (Editor) liefert:
    //   Welt(Transform welt, Level l)                 Himmel, Sonne, Nebel, Fernes, Wolken. Alles unter `welt`: alle Level liegen
    //                                                 in EINER Szene, das Spiel schaltet die nicht gewählten Welten aus (SetActive).
    //   GameObject Baustein(Transform eltern, Baustein b)   Netz eines Bausteins. Eigener Ursprung = b.pos, ungedreht: Lage und Drehung
    //                                                 setzt SternBau danach. Keine Kollider nötig, das Spiel rechnet selbst.
    //   GameObject Pip(Transform eltern)              Figur mit PipBild. Ursprung zwischen den Füßen, Blick nach +z, 1,48 m hoch.
    //
    // Feste Maße, mit denen das Spiel rechnet: Trampolin 0,46 m hoch · Checkpoint-Sockel r 0,8, 0,16 hoch · Ziel: Sockel r 2,5, 0,3 hoch,
    //   zwei Pfeiler bei x ±1,75 (0,6 × 0,7, bis 3,4 hoch), Wirbel Mitte y 1,9 r 1,5 · Brücke 0,12 dick · Stachelplatte 0,2, Spitzen bis 0,75
    //   Baumstamm r 0,22·s, frei bis 1,8·s (Krone darüber) · Fels r 0,6·s, 0,5·s hoch · Pilz r 0,3·s, 0,55·s hoch
    //   Insel: Deckel folgt `umriss`, eben bei y 0. Gras und Blumen darauf macht SternBild selbst (höchstens 0,35 m hoch)
    //
    // Kinder, die das Spiel bewegt, heißen so (fehlt eins, passiert nichts):
    //   Trampolin  „Kissen“  wird gestaucht (localScale um 1)
    //   Checkpoint „Fahne“   steigt um 1,65 m (localPosition.y ab Baulage); „FahneAus“/„FahneAn“ darin werden umgeschaltet
    //   Band       „Gurt“    Renderer, _BaseColorMap wandert mit der Laufrichtung +z (Textur wiederholt sich je 1 m in v)
    //   Balken     „Arme“    wird ausgeblendet, wenn Gefahren aus sind. Sie liegen auf der
    //                      x-Achse (±laenge/2, Höhe `hoehe`), der ganze Balken dreht sich um y. In der Mitte ist ein Pfosten (r 0,32)
    //   Stacheln   „Spitzen“ wird ausgeblendet, wenn Gefahren aus sind
    //   Ziel       „Wirbel“  dreht sich um seine z-Achse
    //   Stern und Münze drehen sich als Ganzes um y, Ursprung = Mitte

    /// Alles, was die Figur zum Bewegen braucht. Wird je Bild ausgefüllt
    public struct HeldStand
    {
        public float speed, maxSpeed, vy;
        public bool grounded;
        /// Salto 0…1, −1 = keiner
        public float flip;
        /// 1 = Dash läuft
        public float dash;
        /// rutscht an der Wand; wallSide −1 = Wand links, +1 = rechts
        public bool wall;
        public float wallSide;
        /// Stampfer: 0 = nein, 1 = Ausholen, 2 = Fallen
        public int pound;
        /// Jubel 0…1
        public float happy;
        /// einmaliger Stoß: + strecken, − stauchen (nur in dem Bild gesetzt, in dem er passiert)
        public float squash;
        /// Rutschbremse beim Umdrehen
        public bool skid;
        /// Neigung in die Kurve in Grad, + = nach rechts
        public float neigung;
        /// steht schon so lange still (Sekunden), für Umschauen und Winken
        public float ruhe;
    }

    /// Ein Baustein aus Assets/Daten/sternensprung/<level>.json. pos = Oberkante der Plattformen bzw. Fußpunkt, bei Stern und Münze die Mitte
    [Serializable]
    public class Baustein
    {
        /// insel block scheibe bruecke wackel trampolin band stacheln balken checkpoint stern muenze deko ziel
        public string art = "block";
        public int nr;
        public Vector3 pos;
        public float gier;
        /// block, wackel, band, stacheln: Breite, Höhe, Tiefe
        public Vector3 groesse;
        /// insel, scheibe, trampolin: Radius
        public float r;
        /// insel: Radius je Winkel, a = i / Länge · 2π, Punkt = (cos a · r, 0, sin a · r)
        public float[] umriss = new float[0];
        /// insel: Länge des Felszapfens nach unten
        public float tiefe;
        /// bruecke: Ende, gemessen ab pos
        public Vector3 bis;
        public float breite;
        /// Fahrweg: Punkte ab pos, tempo in m/s
        public Vector3[] weg = new Vector3[0];
        public float tempo;
        public bool rund;
        /// Startphase 0…1 des Fahrwegs
        public float phase;
        /// Drehung in Grad je Sekunde um y
        public float dreh;
        /// trampolin: Sprunghöhe in m
        public float kraft;
        /// balken: Länge der Arme (Spitze zu Spitze) und Höhe der Achse
        public float laenge, hoehe;
        /// wackel: Sekunden bis zum Bröckeln, Sekunden bis zur Rückkehr
        public float halt, zurueck;
        /// stein holz metall wackel fels gras
        public string mat = "";
        /// Grasdecke obenauf
        public bool gras;
        /// deko: baum tanne kirsche fels pilz blumen, s = Größe
        public string sorte = "";
        public float s = 1;

        public bool Bewegt => (weg != null && weg.Length > 0) || dreh != 0 || art == "wackel" || art == "balken";
        /// Radius einer Insel in Richtung a (Bogenmaß)
        public float Rand(float a)
        {
            int n = umriss.Length;
            if (n == 0) return r;
            float f = Mathf.Repeat(a / (Mathf.PI * 2), 1) * n;
            int i = Mathf.Min(n - 1, (int)f);
            return Mathf.Lerp(umriss[i], umriss[(i + 1) % n], f - i);
        }
    }

    [Serializable]
    public class Level
    {
        /// inseln wolken turm finale
        public string id = "", name = "", ort = "", text = "";
        /// abendrot mittag daemmerung sternennacht
        public string stimmung = "";
        /// Sollzeiten in Sekunden: Gemütlich, Flink, Blitz
        public float[] soll = new float[0];
        public Vector3 start;
        public float startGier;
        /// darunter gilt man als abgestürzt; das Wolkenmeer liegt etwa 18 m tiefer
        public float tief;
        /// Quader um alle Bausteine
        public Vector3 mitte, ausdehnung;
        public Baustein[] teile = new Baustein[0];
    }
}
