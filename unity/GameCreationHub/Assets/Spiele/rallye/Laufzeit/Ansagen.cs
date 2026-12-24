using System.Collections.Generic;
using UnityEngine;

namespace Rallye
{
    /// Beifahrer-Logik ohne Unity: Welche Kurve wird wann gesagt? Mindestens vier Sekunden oder 72 m vorher, dicht folgende Kurven gleich mit
    public class Ansagen
    {
        public const float VORLAUF = 4.4f, MINDEST = 72, KETTE = 48;
        readonly Strecke T; int naechste; float uhr;
        /// In diesem Schritt neu angesagte Kurven (zwei = „links drei in rechts vier“)
        public readonly List<Kurve> Neu = new();
        public Ansagen(Strecke t) { T = t; }
        public void Neustart(float s) { naechste = 0; uhr = 0; Neu.Clear(); while (naechste < T.Kurven.Count && T.Kurven[naechste].s < s) naechste++; }

        public void Schritt(float s, float tempo, float dt)
        {
            Neu.Clear(); uhr -= dt; if (naechste >= T.Kurven.Count) return; var k = T.Kurven[naechste];
            if (k.s < s - 5) { naechste++; return; } // nach dem Zurücksetzen oder einer verpassten Kurve weiter
            if (uhr > 0 || k.s - s > Mathf.Max(MINDEST, tempo * VORLAUF)) return;
            Neu.Add(k); naechste++; if (naechste < T.Kurven.Count && T.Kurven[naechste].s - k.Ende < KETTE) { Neu.Add(T.Kurven[naechste]); naechste++; } uhr = 1.2f;
        }
        /// Die Kurve, die gerade im Bild stehen soll (bis kurz vor ihrem Ende)
        public Kurve Aktuell(float s) => T.Kurven.Find(k => k.Ende - 10 > s);
        public Kurve Danach(Kurve k) { int i = T.Kurven.IndexOf(k); return i >= 0 && i + 1 < T.Kurven.Count ? T.Kurven[i + 1] : null; }

        static readonly string[] ZAHL = { "", "eins", "zwei", "drei", "vier", "fünf", "sechs" };
        public static string Text(Kurve k) => (k.ueberKuppe ? "Kuppe, " : "") + (k.kehre ? "Kehre " + (k.richtung < 0 ? "links" : "rechts") : (k.richtung < 0 ? "Links " : "Rechts ") + ZAHL[k.grad]) + (k.laenge > 95 ? " lang" : "") + (k.wird != "" ? ", wird " + k.wird : "");
    }
}
