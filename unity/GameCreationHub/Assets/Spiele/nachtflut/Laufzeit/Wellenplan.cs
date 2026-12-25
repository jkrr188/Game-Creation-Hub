using System;
using System.Collections.Generic;
using Kampf;
using UnityEngine;

namespace Nachtflut
{
    /// Regeln eines Einsatzes, die nichts von der Szene wissen (Zahlen aus games/nachtflut/insel.js und missionen/n1–n3)
    public class Einsatzregeln
    {
        /// Sekunden bis zur ersten Welle, zusätzliche Köpfe je Welle, höchster Abstand zwischen zwei Wellen (0 = Regler gilt)
        public float erste = 6, hoechstens;
        /// Derselbe Abstand, sobald die Mission Druck macht (n2: Halten)
        public float druckAbstand;
        public int zusatz, strom, schlaefer;
        public static Einsatzregeln Fuer(string id) => id switch
        {
            "n2" => new() { erste = 14, zusatz = 1, strom = 3, druckAbstand = 16 },
            "n3" => new() { erste = 5, zusatz = 4, strom = 3, hoechstens = 14, schlaefer = 2 },
            _ => new() { erste = 6, schlaefer = 4 },
        };
    }

    /// Wann kommt die nächste Welle, wie groß ist sie, wer ist dabei und woher kommt sie?
    /// Jede Welle kündigt sich an, damit Stille davor und Ansturm danach spürbar sind.
    public class Wellenplan
    {
        public const float ANKUENDIGUNG = 4, UFER = 29;
        /// Mehr stehen nie gleichzeitig auf der Insel
        public const int HOECHSTENS = 40;
        public struct Kopf { public string typ; public Vector3 ort; public float leben; }

        public int welle;
        public bool druck;
        public float Bis { get; private set; }
        /// Richtung, aus der die größte Gruppe der nächsten Welle kommt (Bogenmaß, 0 = Norden)
        public float Richtung { get; private set; }
        public event Action<float> Kuendigt;
        public event Action<int, List<Kopf>> Kommt;

        readonly Einsatzregeln regeln;
        readonly System.Random zufall;
        readonly Func<int> grund;
        readonly Func<float> abstand;
        bool angesagt;

        public Wellenplan(Einsatzregeln r, int saat, Func<int> grund, Func<float> abstand)
        {
            regeln = r;
            zufall = new System.Random(saat);
            this.grund = grund;
            this.abstand = abstand;
            Bis = r.erste;
            Wende();
        }
        float Z() => (float)zufall.NextDouble();
        void Wende() => Richtung = Z() * Mathf.PI * 2;
        public float Abstand
        {
            get
            {
                float a = abstand();
                if (regeln.hoechstens > 0) a = Mathf.Min(a, regeln.hoechstens);
                if (druck && regeln.druckAbstand > 0) a = Mathf.Min(a, regeln.druckAbstand);
                return a;
            }
        }
        /// Ab jetzt gilt der kürzere Takt, auch für die laufende Pause
        public void Druck() { druck = true; Bis = Mathf.Min(Bis, Abstand); }
        /// Etwas hat sie aufgescheucht (geborgene Batterie): Die nächste Welle kommt spätestens in sek Sekunden
        public void Locke(float sek) => Bis = Mathf.Min(Bis, sek);

        public void Schritt(float dt, int lebende, Vector3 spieler)
        {
            Bis -= dt;
            if (!angesagt && Bis <= ANKUENDIGUNG)
            {
                angesagt = true;
                // nicht im Rücken auftauchen, wenn der Spieler dort am Ufer steht
                if (Weg(Punkt(Richtung), spieler) < 14) Richtung += Mathf.PI;
                Kuendigt?.Invoke(Richtung);
            }
            if (Bis > 0) return;
            if (HOECHSTENS - lebende < 4) { Bis = 1; return; } // Insel voll: Die Welle wartet, bis wieder Platz ist
            welle++;
            Bis = Abstand;
            angesagt = false;
            int n = Mathf.Min(HOECHSTENS - lebende, grund() + regeln.zusatz + 2 * (welle - 1));
            var l = new List<Kopf>();
            // Horden zu höchstens sechs Köpfen; die erste aus der angesagten Richtung, die anderen verteilt ums Ufer
            int horden = Mathf.Max(1, Mathf.CeilToInt(n / 6f));
            for (int i = 0; i < n; i++)
            {
                int g = i % horden, k = i / horden;
                float w = Richtung + g * Mathf.PI * 2 / horden + (g > 0 ? .5f : 0) + ((k % 3) - 1) * .085f + (Z() - .5f) * .03f, r = UFER - k / 3 * 1.7f + (Z() - .5f) * .5f;
                var p = Punkt(w, r);
                if (Weg(p, spieler) < 10) p = p * -1;
                string typ = welle >= 4 && i == 1 ? "infiziert_brocken" : welle >= 2 && i % 4 == 0 ? "infiziert_laeufer" : "infiziert";
                l.Add(new Kopf { typ = typ, ort = p, leben = Mathf.Min(180, 55 + welle * 9) });
            }
            Wende();
            Kommt?.Invoke(welle, l);
        }
        static Vector3 Punkt(float w, float r = UFER) => new(Mathf.Sin(w) * r, 0, Mathf.Cos(w) * r);
        static float Weg(Vector3 a, Vector3 b) { float x = a.x - b.x, z = a.z - b.z; return Mathf.Sqrt(x * x + z * z); }
        /// „von Norden“ für die Anzeige
        public static string Woher(float w)
        {
            string[] n = { "Norden", "Nordosten", "Osten", "Südosten", "Süden", "Südwesten", "Westen", "Nordwesten" };
            int i = Mathf.FloorToInt(w / (Mathf.PI / 4) + .5f) % 8;
            return n[i < 0 ? i + 8 : i];
        }
    }

    /// Abwehrimpuls des Funkmasts: je mehr Strom, desto öfter und weiter
    public class Mastimpuls
    {
        public int strom;
        public float bis;
        public float Weite => 3 + strom * 2;
        public float Schaden => strom * 16;
        /// true = jetzt schlägt er zu
        public bool Schritt(float dt)
        {
            if (strom <= 0 || (bis -= dt) > 0) return false;
            bis = 4 - strom * .65f;
            return true;
        }
    }
}
