using System;
using UnityEngine;

namespace Mx
{
    /// Flow 0…1: füllt sich mit perfekten Landungen, Whips, sauberen Kurven und Wheelies, läuft langsam aus und reißt beim Sturz ab.
    /// Zählt für die Wertung und die Anzeige. Auf Motor und Sprünge wirkt er nicht: Die sind genau auf Vollgas abgestimmt
    public class Flow
    {
        public const float WHIP = .45f; // ab etwa 26° zählt es als Whip
        const float SCHWUND = .02f, WHEELIE = 25;

        public float wert, hoechst;
        public int perfekt, whips;
        /// Größter Whip des letzten Flugs in Grad
        public float WhipGrad => whip * Mathf.Rad2Deg;
        /// Kurze Meldung und wie viel Flow es gab
        public Action<string, float> Bonus;

        float whip, wheelie, kurve, kurveK;
        bool kurveSauber, warLuft;

        public void Neustart() { wert = hoechst = whip = wheelie = kurve = 0; perfekt = whips = 0; warLuft = false; }
        /// Weiterfahren nach dem Neuladen: Punkte behalten
        public void Setze(float w, float h, int landungen, int zahl) { wert = w; hoechst = h; perfekt = landungen; whips = zahl; }
        void Plus(float v)
        {
            wert = Mathf.Clamp01(wert + v);
            hoechst = Mathf.Max(hoechst, wert);
        }

        /// Nach jedem Rechenschritt des Motorrads
        public void Schritt(Fahrwerk b)
        {
            if (b.sturz > 0) { wert = kurve = wheelie = 0; warLuft = false; return; }
            if (!b.boden)
            {
                if (!warLuft) whip = 0;
                warLuft = true;
                whip = Mathf.Max(whip, Mathf.Abs(b.Whip));
                return;
            }
            warLuft = false;
            wert = Mathf.Max(0, wert - SCHWUND * Fahrwerk.DT);
            Wheelie(b);
            Kurve(b);
        }
        void Wheelie(Fahrwerk b)
        {
            if (b.heben < .21f) { wheelie = 0; return; }
            int vor = (int)(wheelie / WHEELIE);
            wheelie += Mathf.Max(0, b.tempo) * Fahrwerk.DT;
            int stufe = (int)(wheelie / WHEELIE);
            if (stufe <= vor) return;
            Plus(.1f);
            Bonus?.Invoke($"Wheelie {stufe * WHEELIE:0} m", .1f);
        }
        /// Sauber = über die ganze Kurve auf der Bahn geblieben und am Ausgang schnell
        void Kurve(Fahrwerk b)
        {
            var T = b.T;
            int zelle = T.Zelle(b.x, b.z), i = T.nah[zelle];
            float k = i < 0 ? 0 : Mathf.Abs(T.pts[i].k);
            if (k > .02f)
            {
                if (kurve <= 0) kurveSauber = true;
                kurve += Mathf.Max(0, b.tempo) * Fahrwerk.DT;
                kurveK = k;
                if (T.lat[zelle] > T.W) kurveSauber = false;
                return;
            }
            if (kurve > 22 && kurveSauber && b.tempo > T.KurvenTempo(1 / kurveK) * .95f)
            {
                Plus(.15f);
                Bonus?.Invoke("Saubere Kurve", .15f);
            }
            kurve = 0;
        }

        public void Landung(Sprung s)
        {
            if (s.note == 0) { Plus(-.45f); return; }
            if (s.note == 2 && s.zeit > .5f) { perfekt++; Plus(.2f); }
            if (whip > WHIP) { whips++; Plus(.1f); }
        }
    }
}
