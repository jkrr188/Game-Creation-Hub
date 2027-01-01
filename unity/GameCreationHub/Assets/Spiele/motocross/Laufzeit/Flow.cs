using System;
using UnityEngine;

namespace Mx
{
    /// Flow 0…1, der rote Faden einer Fahrt: Jeder gelungene Moment gibt etwas dazu, umso mehr, je besser er sitzt.
    /// Er hält nur, wenn man dranbleibt: Nach ein paar Sekunden ohne Treffer läuft er aus, wer stehen bleibt, verliert ihn schnell, ein Sturz nimmt alles.
    /// Zählt für Wertung, Anzeige, Publikum und Klangkulisse. Auf Motor und Sprünge wirkt er nicht, das macht nur Fahrwerk.kick
    public class Flow
    {
        public const float WHIP = .45f; // ab etwa 26° zählt es als Whip
        /// So viele Sekunden hält er nach einem Treffer · danach so viel Verlust je Sekunde, am Anfang und nach weiteren fünf Sekunden · im Stand
        public const float HALTEN = 4;
        const float SCHWUND = .03f, SCHWUND_SPAET = .09f, STEHT = .25f, WHEELIE = 25;
        /// Auf Trails und Naturpfaden: so viele Meter ohne Stopp sind ein Treffer. Wer dort rollt, verliert nichts, auch wenn es langsam geht
        public const float TRAIL = 40, ROLLT = 2.5f;
        /// Ab hier beginnen die Stufen 1, 2 und 3. Zurück geht es erst ein Stück darunter, sonst flackert die Anzeige
        public static readonly float[] STUFEN = { .30f, .60f, .88f };

        public float wert, hoechst;
        public int perfekt, whips;
        /// 0 = noch keine, 3 = höchste
        public int Stufe { get; private set; }
        /// Größter Whip des letzten Flugs in Grad
        public float WhipGrad => whip * Mathf.Rad2Deg;
        /// 1 = eben getroffen, 0 = läuft gleich aus
        public float Halt => Mathf.Clamp01(1 - seit / HALTEN);
        /// Kurze Meldung und wie viel Flow es gab
        public Action<string, float> Bonus;
        /// Etwas ist gelungen: Art und Güte 0…1, auch was das Fahrwerk nicht selbst meldet (whip, wheelie, kurve)
        public Action<string, float> Gelungen;
        /// Eine Stufe höher als eben
        public Action<int> Hoeher;

        float whip, wheelie, trail, kurve, kurveK, seit = 99, seitAnlieger = 99, pause;
        bool kurveSauber, warLuft;
        string letzte = "";

        public void Neustart() { wert = hoechst = whip = wheelie = trail = kurve = pause = 0; seit = seitAnlieger = 99; perfekt = whips = Stufe = 0; letzte = ""; warLuft = false; }
        /// Weiterfahren nach dem Neuladen: Punkte behalten
        public void Setze(float w, float h, int landungen, int zahl) { wert = w; hoechst = h; perfekt = landungen; whips = zahl; seit = 0; Stufe = StufeVon(w); }
        static int StufeVon(float w) { int n = 0; while (n < STUFEN.Length && w >= STUFEN[n]) n++; return n; }

        void Plus(float v)
        {
            if (v > 0) seit = 0;
            wert = Mathf.Clamp01(wert + v);
            hoechst = Mathf.Max(hoechst, wert);
            Stufen();
        }
        void Stufen()
        {
            int n = StufeVon(wert);
            if (n > Stufe) { Stufe = n; Hoeher?.Invoke(n); }
            else if (n < Stufe && wert < STUFEN[Stufe - 1] - .06f) Stufe = Mathf.Max(n, Stufe - 1);
        }

        /// Was Fahrwerk.Moment meldet, dazu „vorbei“ für ein Überholen. Halb getroffen gibt viel weniger als genau getroffen
        public void Treffer(string art, float guete)
        {
            float g = Mathf.Clamp01(guete), voll = art switch { "anlieger" => .15f, "vorbei" => .15f, "scrub" => .13f, "abdruck" => .12f, "landung" => .10f, "knapp" => .08f, "drift" => .07f, _ => 0 };
            if (art == letzte && pause > 0 || voll <= 0 || g < .2f) return; // derselbe Moment zweimal gemeldet
            (letzte, pause) = (art, .5f);
            if (art == "anlieger") seitAnlieger = 0;
            Plus(voll * (.2f + .8f * g * g));
            Gelungen?.Invoke(art, g);
        }

        /// Nach jedem Rechenschritt des Motorrads
        public void Schritt(Fahrwerk b)
        {
            pause -= Fahrwerk.DT;
            seitAnlieger += Fahrwerk.DT;
            if (b.sturz > 0) { wert = kurve = wheelie = trail = 0; seit = 99; Stufe = 0; warLuft = false; return; }
            if (!b.boden)
            {
                if (!warLuft) whip = 0;
                warLuft = true;
                whip = Mathf.Max(whip, Mathf.Abs(b.Whip));
                return; // im Flug steht die Uhr: Ein weiter Sprung kostet nichts
            }
            warLuft = false;
            if (!Trail(b)) seit += Fahrwerk.DT;
            float weg = seit < HALTEN ? 0 : Mathf.Lerp(SCHWUND, SCHWUND_SPAET, (seit - HALTEN) / 5);
            if (b.tempo < ROLLT) weg = Mathf.Max(weg, STEHT);
            wert = Mathf.Max(0, wert - weg * Fahrwerk.DT);
            Stufen();
            Wheelie(b);
            Kurve(b);
        }
        /// Rollt gerade auf einem Trail oder Naturpfad im Park
        public static bool AufTrail(Fahrwerk b)
        {
            if (!b.T.frei || b.tempo < ROLLT || !b.AufBahn) return false;
            int i = b.T.nah[b.T.Zelle(b.x, b.z)];
            return i >= 0 && b.T.LinieBei(i).stil is 'E' or 'N';
        }
        bool Trail(Fahrwerk b)
        {
            if (!AufTrail(b)) { trail = Mathf.Max(0, trail - 20 * Fahrwerk.DT); return false; }
            if ((trail += b.tempo * Fahrwerk.DT) < TRAIL) return true;
            trail = 0;
            Plus(.07f);
            Gelungen?.Invoke("trail", 1);
            return true;
        }
        void Wheelie(Fahrwerk b)
        {
            if (b.heben < .21f) { wheelie = 0; return; }
            int vor = (int)(wheelie / WHEELIE);
            wheelie += Mathf.Max(0, b.tempo) * Fahrwerk.DT;
            int stufe = (int)(wheelie / WHEELIE);
            if (stufe <= vor) return;
            Plus(.1f);
            Gelungen?.Invoke("wheelie", Mathf.Clamp01(.4f + .2f * stufe));
            Bonus?.Invoke($"Wheelie {stufe * WHEELIE:0} m", .1f);
        }
        /// Sauber = über die ganze Kurve auf der Bahn geblieben und am Ausgang schnell. Einen Anlieger meldet das Fahrwerk selbst, der zählt nicht doppelt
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
            if (kurve > 22 && kurveSauber && seitAnlieger > 3 && b.tempo > T.KurvenTempo(1 / kurveK) * .95f)
            {
                Plus(.12f);
                Gelungen?.Invoke("kurve", .7f);
            }
            kurve = 0;
        }

        public void Landung(Sprung s)
        {
            if (s.note == 0) { Plus(-.35f); return; }
            if (s.note == 2 && s.zeit > .5f) { perfekt++; Plus(.14f); }
            if (whip <= WHIP) return;
            whips++;
            Plus(.1f);
            Gelungen?.Invoke("whip", Mathf.Clamp01(WhipGrad / 75));
        }
    }
}
