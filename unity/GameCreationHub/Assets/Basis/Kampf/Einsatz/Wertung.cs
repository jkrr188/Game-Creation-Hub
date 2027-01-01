using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Kampf
{
    /// Was während des Einsatzes gezählt wird
    [Serializable]
    public class Zaehler
    {
        public int schuesse, treffer, kopf, abschuesse, neben;
        public float schaden, erlitten;
        /// Nur mit Menschen: wen der Spieler getötet hat, der Reihe nach, und wen nicht
        public List<Toter> tote = new();
        public int verschont, gerettet;
        public Zaehler Kopie() { var z = (Zaehler)MemberwiseClone(); z.tote = new List<Toter>(tote); return z; }
    }

    /// Ergebnis eines Einsatzes. Punkte und Sterne wie werte() in src/kit/mission.js
    public class Ergebnis
    {
        public struct Zeile { public string name, wert; public int punkte; }
        public bool geschafft, rekord;
        public float zeit;
        public int punkte, sterne, stufe;
        public string mission, grund, text;
        public List<Zeile> zeilen = new();
        /// neu freigeschaltet: „waffe:mp“, „aufsatz:rotpunkt“ …
        public List<string> neu = new();
        public bool hatCheckpoint;
        /// Nur mit Menschen (sonst null): Dann zeigt die Ergebnisseite Namen statt Punkte
        public List<Toter> tote;
        public int verschont, gerettet;

        public static string Uhr(float sek)
        {
            int s = Mathf.Max(0, Mathf.RoundToInt(sek));
            return s / 60 + ":" + (s % 60).ToString("00");
        }
        /// 1.234 statt 1234 (unabhängig von der Sprache des Rechners)
        public static string Tausend(int n) => n.ToString("#,0", new NumberFormatInfo { NumberGroupSeparator = "." });

        /// Mit Menschen (KampfDaten.Menschen) zählen Kopftreffer nichts, dafür stehen die Namen der Toten im Ergebnis
        public static Ergebnis Rechne(MissionsWerte m, Zaehler z, float zeit, bool geschafft, string grund, int stufe, float faktor)
        {
            var e = new Ergebnis { geschafft = geschafft, zeit = zeit, mission = m.id, stufe = stufe, grund = grund };
            bool menschen = KampfDaten.Menschen != null;
            if (menschen) (e.tote, e.verschont, e.gerettet) = (new List<Toter>(z.tote ?? new()), z.verschont, z.gerettet);
            int treffer = Mathf.Min(z.schuesse, z.treffer);
            float quote = z.schuesse > 0 ? treffer / (float)z.schuesse : 0;
            int erlitten = Mathf.RoundToInt(z.erlitten);
            void Zeile(string name, string wert, float punkte) => e.zeilen.Add(new Zeile { name = name, wert = wert, punkte = Mathf.RoundToInt(punkte) });
            if (geschafft)
            {
                Zeile("Einsatz erfüllt", "", 1000);
                // genau in der Sollzeit 1000, doppelt so schnell 1500, doppelt so langsam 0
                Zeile("Zeit", Uhr(zeit), 1000 * Mathf.Clamp(2 - zeit / m.par.zeit, 0, 1.5f));
            }
            Zeile("Trefferquote", Mathf.RoundToInt(quote * 100) + " %", 500 * quote);
            if (!menschen) Zeile("Kopftreffer", z.kopf.ToString(), 50 * z.kopf);
            if (geschafft) Zeile("Unversehrt", erlitten + " Schaden", Mathf.Max(0, 500 - 2 * erlitten));
            int nebenGesamt = 0;
            foreach (var q in m.ziele) if (q.optional) nebenGesamt++;
            if (nebenGesamt > 0) Zeile("Nebenziele", z.neben + "/" + nebenGesamt, 300 * z.neben);
            int summe = 0;
            foreach (var q in e.zeilen) summe += q.punkte;
            e.punkte = Mathf.RoundToInt(summe * faktor);
            if (!Mathf.Approximately(faktor, 1)) Zeile("Schwierigkeit", "×" + faktor.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ','), e.punkte - summe);
            // Die Sterne messen die Leistung vor dem Stufen-Faktor
            e.sterne = !geschafft ? 0 : summe >= m.par.punkte ? 3 : summe >= .6f * m.par.punkte ? 2 : 1;
            e.text = geschafft ? m.epilog : GrundText(grund);
            return e;
        }

        public static string GrundText(string grund) => grund switch
        {
            "frist" or "zeit" => "Die Zeit ist abgelaufen.",
            "draussen" => "Du hast die Stellung verlassen.",
            "tod" => KampfDaten.Menschen != null ? "Du bist auch nur ein Name." : "Du wurdest ausgeschaltet.",
            null or "" or "abbruch" => "Der Einsatz wurde abgebrochen.",
            _ => grund,
        };
    }
}
