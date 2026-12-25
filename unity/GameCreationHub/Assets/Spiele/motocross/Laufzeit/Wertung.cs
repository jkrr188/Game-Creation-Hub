using System;
using System.Collections.Generic;
using System.Globalization;

namespace Mx
{
    /// Was am Ende einer Fahrt feststeht
    public class Ergebnis
    {
        public bool geschafft;
        /// Warum es nicht gereicht hat, leer = geschafft
        public string grund = "";
        public float zeit;
        public int platz = 1, gesamt = 1, runde = 1, perfekt, stuerze;
        /// Größter Flow 0…1 · knappster Abstand zur Front in Metern
        public float flow, knapp;
        /// Sekunden zum eigenen Geist, − = schneller, null = es gab noch keinen
        public float? geist;
    }

    public struct Zeile { public string name, wert; public int punkte; }

    /// Punkte-Tabelle und Sterne eines Events
    public class Wertung
    {
        public readonly List<Zeile> zeilen = new();
        public int punkte, sterne;
        /// Nebenziele: unter der Sollzeit, genug perfekte Landungen
        public bool schnell, sauber;

        static readonly int[] PLATZ = { 1200, 850, 600, 400, 250, 150 };

        public static string Uhr(float t, int stellen = 1)
        {
            if (stellen == 0) { int s = (int)Math.Round(t); return $"{s / 60}:{s % 60:00}"; }
            int teiler = stellen == 1 ? 10 : 100;
            long n = (long)Math.Floor(t * teiler + .001);
            long ganz = n / teiler;
            return $"{ganz / 60}:{ganz % 60:00},{(n % teiler).ToString(stellen == 1 ? "0" : "00")}";
        }
        public static string Tausender(int n) => n.ToString("N0", CultureInfo.InvariantCulture).Replace(',', '.');
        /// Abstand in Sekunden mit Vorzeichen: „+1,4“ oder „–0,3“
        public static string Abstand(float s) => (s < 0 ? "–" : "+") + Math.Abs(s).ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',');

        void Neu(string name, string wert, float p) => zeilen.Add(new Zeile { name = name, wert = wert, punkte = (int)Math.Round(p) });
        void Landungen(Ergebnis e, Lauf l) => Neu("Perfekte Landungen", e.perfekt.ToString(), 600f * Math.Min(1, e.perfekt / (float)Math.Max(1, l.perfekt)));
        void Flow(Ergebnis e) => Neu("Bester Flow", $"{Math.Round(e.flow * 100)} %", 300 * e.flow);
        /// Genau in der Sollzeit 800 Punkte, schneller mehr (bis 1120), doppelt so langsam 0
        void Zeit(Ergebnis e, float soll) => Neu("Zeit", Uhr(e.zeit), 800 * Math.Clamp(2 - e.zeit / soll, 0, 1.4f));
        void Zeitziel(float soll) => Neu("Unter " + Uhr(soll, 0), schnell ? "geschafft" : "verpasst", schnell ? 300 : 0);

        public static Wertung Rechne(Lauf l, int stufe, Ergebnis e)
        {
            var w = new Wertung();
            float soll = Kampagne.Sollzeit(l, stufe);
            w.schnell = e.geschafft && e.zeit <= soll;
            w.sauber = e.geschafft && e.perfekt >= l.perfekt;
            if (!e.geschafft) w.Verfehlt(l, e);
            else switch (l.modus)
            {
                case Modus.Front:
                    w.Neu("Entkommen", Uhr(e.zeit), 1200);
                    w.Neu("Knappster Abstand", $"{Math.Round(e.knapp)} m", 8 * Math.Clamp(e.knapp, 0, 60));
                    w.Landungen(e, l);
                    w.Flow(e);
                    break;
                case Modus.KO:
                    w.Neu("Alle ausgeschieden", "", 1500);
                    w.Landungen(e, l);
                    w.Flow(e);
                    break;
                case Modus.Geist:
                    w.Neu("Runde beendet", "", 600);
                    w.Zeit(e, soll);
                    w.Neu("Gegen deinen Geist", e.geist is { } g ? Abstand(g) + " s" : "erste Fahrt", e.geist < 0 ? 300 : 0);
                    w.Landungen(e, l);
                    w.Zeitziel(soll);
                    break;
                default:
                    w.Neu("Platz", $"{e.platz}. von {e.gesamt}", PLATZ[Math.Clamp(e.platz, 1, PLATZ.Length) - 1]);
                    w.Zeit(e, soll);
                    w.Landungen(e, l);
                    w.Zeitziel(soll);
                    break;
            }

            // Sterne zählen die Leistung vor dem Faktor der Stufe: Die Stufe macht es schwerer, nicht den Stern billiger
            int summe = 0;
            foreach (var z in w.zeilen) summe += z.punkte;
            float faktor = Kampagne.Stufen[stufe].punkte;
            w.punkte = (int)Math.Round(summe * faktor);
            if (faktor != 1) w.Neu("Stufe " + Kampagne.Stufen[stufe].name, "×" + faktor.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ','), w.punkte - summe);
            w.sterne = !e.geschafft ? 0 : summe >= l.par ? 3 : summe >= .6f * l.par ? 2 : 1;
            // Ohne Podest gibt es im Rennen nur einen Stern, auch bei lauter perfekten Landungen
            if (l.modus == Modus.Rennen && e.platz > 3) w.sterne = Math.Min(w.sterne, 1);
            return w;
        }
        void Verfehlt(Lauf l, Ergebnis e)
        {
            if (l.modus == Modus.KO) Neu("Durchgehalten", $"Runde {e.runde}", 150 * Math.Max(0, e.runde - 1));
            else if (l.modus == Modus.Front) Neu("Eingeholt nach", Uhr(e.zeit), 0);
            else Neu("Fahrt abgebrochen", Uhr(e.zeit), 0);
        }
    }
}
