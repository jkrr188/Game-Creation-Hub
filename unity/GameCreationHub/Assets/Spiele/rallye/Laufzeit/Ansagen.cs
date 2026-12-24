using System.Collections.Generic;
using UnityEngine;

namespace Rallye
{
    /// Beifahrer-Logik ohne Unity: Welche Kurve wird wann gesagt? Mindestens vier Sekunden oder 72 m vorher, dicht folgende Kurven gleich mit
    public class Ansagen
    {
        public const float VORLAUF = 5f, MINDEST = 72, KETTE = 48;
        readonly Strecke T; int naechste, sprung; float uhr;
        /// In diesem Schritt neu angesagte Kurven (zwei = „links drei in rechts vier“)
        public readonly List<Kurve> Neu = new();
        /// Sprungkuppe voraus, in diesem Schritt angesagt (sonst null)
        public Kuppe NeuSprung;
        public Ansagen(Strecke t) { T = t; }
        public void Neustart(float s) { naechste = sprung = 0; uhr = 0; Neu.Clear(); NeuSprung = null; while (naechste < T.Kurven.Count && T.Kurven[naechste].s < s) naechste++; }

        public void Schritt(float s, float tempo, float dt)
        {
            Neu.Clear(); NeuSprung = null; uhr -= dt; while (sprung < T.Kuppen.Count && (!T.Kuppen[sprung].sprung || T.Kuppen[sprung].s < s)) sprung++;
            if (uhr <= 0 && sprung < T.Kuppen.Count && T.Kuppen[sprung].s - s < Mathf.Max(60, tempo * 3.2f)) { NeuSprung = T.Kuppen[sprung++]; uhr = 1.1f; return; }
            if (naechste >= T.Kurven.Count) return; var k = T.Kurven[naechste];
            if (k.s < s - 5) { naechste++; return; } // nach dem Zurücksetzen oder einer verpassten Kurve weiter
            if (uhr > 0 || k.s - s > Mathf.Max(MINDEST, tempo * VORLAUF)) return;
            Neu.Add(k); naechste++; if (naechste < T.Kurven.Count && T.Kurven[naechste].s - k.Ende < KETTE) { Neu.Add(T.Kurven[naechste]); naechste++; } uhr = 1.2f;
        }
        /// Die Kurve, die gerade im Bild stehen soll (bis kurz vor ihrem Ende)
        public Kurve Aktuell(float s) => T.Kurven.Find(k => k.Ende - 10 > s);
        public Kurve Danach(Kurve k) { int i = T.Kurven.IndexOf(k); return i >= 0 && i + 1 < T.Kurven.Count ? T.Kurven[i + 1] : null; }

        static readonly string[] ZAHL = { "", "eins", "zwei", "drei", "vier", "fünf", "sechs" };
        public static string Text(Kurve k) => (k.ueberKuppe ? "Kuppe, " : "") + (k.kehre ? "Kehre " + (k.richtung < 0 ? "links" : "rechts") : (k.richtung < 0 ? "Links " : "Rechts ") + ZAHL[k.grad]) + (k.laenge > 95 ? " lang" : "") + (k.wird != "" ? ", wird " + k.wird : "");
        public const string SPRUNG = "Achtung, Sprung";
        /// Dateiname der Ansage in Resources/rallye: „Links drei, wird enger“ → links_drei_wird_enger
        public static string Datei(string text) => text.ToLowerInvariant().Replace("ü", "ue").Replace(",", "").Replace(' ', '_');
    }
}
