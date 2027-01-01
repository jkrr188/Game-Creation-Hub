using System;
using System.Globalization;
using UnityEngine;

namespace Mx
{
    /// Drei Messstellen je Runde: Wie weit liegt man vor oder hinter der eigenen besten Runde? Ohne Szene, gespeichert wird in MotocrossEvents.cs
    public class Zwischenzeiten
    {
        public const int TEILE = 4;
        readonly float[] best = new float[TEILE - 1], jetzt = new float[TEILE - 1];
        float bestRunde;
        int naechste;
        /// Sekunden zur besten Runde, − = schneller
        public Action<float> Stelle;

        public void Neustart() => naechste = 0;
        /// wo = Stelle in der Runde 0…1, soll = gültige Bestzeit (0 = keine)
        public void Schritt(float wo, float rundenzeit, bool gueltig, float soll)
        {
            if (!gueltig) { naechste = TEILE; return; }
            if (naechste >= TEILE - 1 || wo < (naechste + 1f) / TEILE || wo > (naechste + 1.5f) / TEILE) return;
            jetzt[naechste] = rundenzeit;
            // Gibt es die Bestzeit schon länger als diese Messung, zählt die Einteilung der besten gemessenen Runde
            if (bestRunde > 0 && soll > 0) Stelle?.Invoke(rundenzeit - best[naechste] * soll / bestRunde);
            naechste++;
        }
        /// Runde zu Ende. true = ab jetzt der neue Vergleich, also speichern
        public bool Runde(float zeit, bool gueltig)
        {
            bool neu = gueltig && naechste == TEILE - 1 && (bestRunde <= 0 || zeit < bestRunde);
            naechste = 0;
            if (!neu) return false;
            bestRunde = zeit;
            Array.Copy(jetzt, best, best.Length);
            return true;
        }
        public string AlsText()
        {
            string s = bestRunde.ToString("0.00", CultureInfo.InvariantCulture);
            foreach (float t in best) s += ";" + t.ToString("0.00", CultureInfo.InvariantCulture);
            return s;
        }
        /// Kaputte Texte ändern nichts
        public void Lies(string text)
        {
            var f = (text ?? "").Split(';');
            if (f.Length != TEILE) return;
            var z = new float[TEILE];
            for (int i = 0; i < TEILE; i++) if (!float.TryParse(f[i], NumberStyles.Float, CultureInfo.InvariantCulture, out z[i]) || !float.IsFinite(z[i]) || z[i] <= 0) return;
            for (int i = 1; i < TEILE; i++) if (z[i] >= z[0] || i > 1 && z[i] <= z[i - 1]) return;
            bestRunde = z[0];
            Array.Copy(z, 1, best, 0, best.Length);
        }
    }
}
