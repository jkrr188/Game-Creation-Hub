using System.Collections.Generic;
using UnityEngine;

namespace Stil
{
    /// Rechnung für die Lichtbahn hinter einem Fahrzeug, ohne Szene rechenbar: merkt sich den Weg eines Punkts und macht daraus ein Dachprofil
    /// (unten zwei Ecken, oben eine), damit man das Band auch genau von hinten sieht. Alle Felder sind fest, je Bild entsteht kein neuer Speicher.
    /// Ein Punkt mit Stärke 0 hat keine Fläche: Zwischen zwei Stücken (nach Zurücksetzen oder Ausblenden) ist deshalb nichts zu sehen
    public class Lichtband
    {
        public const int PUNKTE = 56;
        /// Weg hinter dem Rad, auf dem das Band auf volle Größe wächst (Meter)
        public const float ANLAUF = 1.6f;

        readonly Vector3[] ort = new Vector3[PUNKTE];
        readonly float[] zeit = new float[PUNKTE], staerke = new float[PUNKTE];
        int n;
        bool offen;

        public bool Leer => n == 0;
        public int Zahl => n;

        public void Loesche() { n = 0; offen = false; }

        /// Je Bild einmal. an = Fahrzeug zieht gerade ein Band, riss = es steht plötzlich woanders
        public void Folge(Vector3 p, float jetzt, float dauer, bool an, bool riss)
        {
            if (offen && (!an || riss))
            {
                offen = false;
                staerke[n - 1] = 0;
            }
            if (n > 0 && jetzt - zeit[n - 1] >= dauer) Loesche();
            // Der älteste Punkt bleibt, bis auch der nächste abgelaufen ist: So schrumpft das Ende weich
            int weg = 0;
            while (weg + 1 < n && jetzt - zeit[weg + 1] >= dauer) weg++;
            if (weg > 0) Schiebe(weg);
            if (!an) return;
            if (!offen)
            {
                Neu(p, jetzt, 0);
                Neu(p, jetzt, 1);
                offen = true;
                return;
            }
            ort[n - 1] = p;
            zeit[n - 1] = jetzt;
            // Der letzte Punkt fährt mit. Ist er weit genug, bleibt er liegen und ein neuer fährt weiter
            if (jetzt - zeit[n - 2] > dauer / (PUNKTE - 8) && (p - ort[n - 2]).sqrMagnitude > .09f) Neu(p, jetzt, 1);
        }

        void Neu(Vector3 p, float jetzt, float s)
        {
            if (n == PUNKTE) Schiebe(1);
            ort[n] = p;
            zeit[n] = jetzt;
            staerke[n] = s;
            n++;
        }
        void Schiebe(int weg)
        {
            n -= weg;
            System.Array.Copy(ort, weg, ort, 0, n);
            System.Array.Copy(zeit, weg, zeit, 0, n);
            System.Array.Copy(staerke, weg, staerke, 0, n);
        }

        /// Schreibt PUNKTE · 3 Ecken ab Platz ab. Nicht gebrauchte liegen alle auf einem Punkt. grenzen wächst um alles, was zu sehen ist
        public void Ecken(Vector3[] ziel, int ab, float jetzt, float dauer, float hoch, float breit, ref Vector3 min, ref Vector3 max)
        {
            float weit = 0;
            var quer = Vector3.right;
            for (int i = n - 1; i >= 0; i--)
            {
                var p = ort[i];
                if (i < n - 1) weit += (ort[i + 1] - p).magnitude;
                Vector3 d = ort[Mathf.Min(i + 1, n - 1)] - ort[Mathf.Max(i - 1, 0)];
                float l = Mathf.Sqrt(d.x * d.x + d.z * d.z);
                if (l > .02f) quer = new Vector3(d.z / l, 0, -d.x / l);
                float alt = Mathf.Clamp01(1 - (jetzt - zeit[i]) / dauer), vorn = Mathf.Clamp01(weit / ANLAUF);
                float g = staerke[i] * Mathf.Sqrt(alt) * vorn * vorn * (3 - 2 * vorn);
                Ring(ziel, ab + i * 3, p, quer, Vector3.up, breit * g, hoch * g);
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }
            var rest = n > 0 ? ort[n - 1] : default;
            for (int i = n * 3; i < PUNKTE * 3; i++) ziel[ab + i] = rest;
        }

        // ---------- Dachprofil, auch für die festen Leuchtkanten ----------
        public static void Ring(Vector3[] ziel, int ab, Vector3 p, Vector3 quer, Vector3 oben, float breit, float hoch)
        {
            ziel[ab] = p - quer * (breit * .5f);
            ziel[ab + 1] = p + oben * hoch;
            ziel[ab + 2] = p + quer * (breit * .5f);
        }
        /// Flächen zwischen zwei Ringen, a hinten, b vorn. Von außen im Uhrzeigersinn, wie Unity es will
        public static void Flaechen(List<int> ziel, int a, int b)
        {
            for (int k = 0; k < 3; k++)
            {
                int m = (k + 1) % 3;
                ziel.Add(a + k); ziel.Add(b + k); ziel.Add(a + m);
                ziel.Add(b + k); ziel.Add(b + m); ziel.Add(a + m);
            }
        }
    }
}
