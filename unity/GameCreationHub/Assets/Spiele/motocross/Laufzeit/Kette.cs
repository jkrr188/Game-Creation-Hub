using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mx
{
    /// Was am Ende einer Line feststeht
    public class LinienFahrt { public Linie linie; public int kette, vorher; public float weite, whip; public bool rekord; }

    /// Freeride: Alles, was gelingt, hängt sich zu einer Kette aneinander: Sprünge, Whips, Scrubs, Anlieger, Trails ohne Stopp.
    /// Was in der Luft passiert, zählt erst nach einer ordentlichen Landung. Ein Sturz verliert die Kette, wer stehen bleibt oder lange nichts zeigt, beendet sie.
    /// Verschiedenes bringt mehr als dasselbe noch einmal. Ohne Szene, die Verbindung steht in MotocrossEvents.cs
    public class Kette
    {
        /// Sekunden, die die Kette ohne neues Glied hält · im Stand
        public const float HALTEN = 9, STAND = 2;
        /// Jede weitere Art macht die Kette so viel mehr wert, höchstens das Zweieinhalbfache
        const float JE_ART = .25f, HOECHSTENS = 2.5f;
        /// So viel bringt dasselbe beim zweiten, dritten, vierten … Mal unter den letzten vier Gliedern
        static readonly float[] NOCHMAL = { 1, .7f, .45f, .3f, .2f };

        class Stand
        {
            public float punkte;
            public readonly HashSet<string> arten = new();
            public readonly List<string> folge = new();
            public float Mal => Mathf.Min(HOECHSTENS, 1 + JE_ART * Mathf.Max(0, arten.Count - 1));
            public int Wert => Mathf.RoundToInt(punkte * Mal / 10) * 10;
            public void Leere() { punkte = 0; arten.Clear(); folge.Clear(); }
            public void Gib(string art, float p)
            {
                int oft = 0;
                for (int i = Mathf.Max(0, folge.Count - 4); i < folge.Count; i++) if (folge[i] == art) oft++;
                punkte += p * (art == "trail" ? 1 : NOCHMAL[oft]); // ein Trail am Stück ist die Leistung selbst
                arten.Add(art);
                folge.Add(art);
            }
        }
        /// ganz = durch den Park, hier = nur auf dieser Line: So zählt für ihren Bestwert nicht, was man mitgebracht hat
        readonly Stand ganz = new(), hier = new();
        readonly List<(string art, float punkte)> schwebt = new();
        readonly Strecke T;
        readonly Fahrwerk b;
        float rest, schwebtSeit, seitKurve = 99, gefahren, daneben, weite, whip, sHier;
        int besteHier;
        Linie linie;

        public int Wert => ganz.Wert;
        public float Mal => ganz.Mal;
        public int Glieder => ganz.folge.Count;
        /// Steigt mit jedem Glied: Dann hat sich an der Anzeige etwas geändert
        public int Stelle { get; private set; }
        /// 1 = eben etwas gelungen, 0 = gleich vorbei
        public float Rest => Glieder == 0 ? 0 : Mathf.Clamp01(rest / HALTEN);
        /// Die letzten drei, neueste zuletzt
        public string Zuletzt { get; private set; } = "";
        /// Punkte in der Luft, die erst die Landung sichert
        public int Schwebt { get { float p = 0; foreach (var (_, x) in schwebt) p += x; return Mathf.RoundToInt(p / 10) * 10; } }

        /// Bestwert dieser Line (Name) · für den ganzen Park heißt sie PARK
        public Func<string, int> Bestwert = _ => 0;
        /// Ein neuer Wert für Line oder Park. true = besser als je zuvor
        public Func<string, int, bool> Melde = (_, _) => false;
        public Action<LinienFahrt> AmEnde;
        /// Kette ist vorbei: Wert, neuer Rekord im Park
        public Action<int, bool> Vorbei;
        /// Sturz: So viel ist weg
        public Action<int> Verloren;
        public const string PARK = "park";

        public Kette(Strecke T, Fahrwerk b) { this.T = T; this.b = b; }

        public static string Name(string art) => art switch { "sprung" => "Sprung", "whip" => "Whip", "flip" => "Flip", "scrub" => "Scrub", "anlieger" => "Anlieger", "trail" => "Trail", "stamm" => "Stamm", "wheelie" => "Wheelie", "abdruck" => "Abdruck", "drift" => "Drift", _ => "Knapp vorbei" };

        /// Neustart oder Menü. Was die Kette wert ist, bleibt
        public void Leere()
        {
            Sichere();
            hier.Leere();
            linie = null;
            gefahren = daneben = weite = whip = besteHier = 0;
            seitKurve = 99;
        }
        void Sichere()
        {
            if (ganz.Wert > 0) { bool neu = Melde(PARK, ganz.Wert); Vorbei?.Invoke(ganz.Wert, neu); }
            Verwirf();
        }
        void Verwirf()
        {
            besteHier = Mathf.Max(besteHier, hier.Wert);
            ganz.Leere();
            hier.Leere();
            schwebt.Clear();
            rest = 0;
            Zuletzt = "";
            Stelle++;
        }
        public void Sturz()
        {
            int weg = ganz.Wert;
            hier.Leere(); // auch für die Line ist das weg
            Verwirf();
            if (weg > 0) Verloren?.Invoke(weg);
        }

        void Glied(string art, float punkte)
        {
            ganz.Gib(art, punkte);
            hier.Gib(art, punkte);
            rest = HALTEN;
            Stelle++;
            int n = ganz.folge.Count;
            string s = "";
            for (int i = Mathf.Max(0, n - 3); i < n; i++) s += (s == "" ? "" : "   ") + Name(ganz.folge[i]);
            Zuletzt = s;
        }

        /// Aus Flow.Gelungen: was am Boden gelingt, zählt gleich, was an der Kante gelingt, erst nach der Landung
        public void Gelungen(string art, float g)
        {
            if (b.sturz > 0) return;
            switch (art)
            {
                case "anlieger": case "kurve":
                    if (seitKurve < 1.5f) return;
                    seitKurve = 0;
                    Glied("anlieger", 60 + 120 * g);
                    break;
                case "trail": Glied(art, 60); break;
                case "stamm": Glied(art, 50 + 70 * g); break;
                case "wheelie": Glied(art, 60 + 80 * g); break;
                case "drift": Glied(art, 30 + 60 * g); break;
                case "knapp": case "vorbei": Glied("knapp", 40 + 60 * g); break;
                case "abdruck": if (g > .5f) schwebt.Add((art, 120 * g)); break;
                case "scrub": schwebt.Add((art, 60 + 120 * g)); break;
            }
        }
        /// whipGrad = größter Winkel in diesem Flug
        public void Landung(Sprung s, float whipGrad)
        {
            if (s.note < 1) { schwebt.Clear(); Stelle++; return; } // hart gelandet: Die Kette hält, aber der Sprung zählt nicht
            if (s.zeit >= .5f && s.weite >= 6)
            {
                float sauber = s.note == 2 ? 1.5f : 1;
                weite = Mathf.Max(weite, s.weite);
                Glied("sprung", 8 * s.weite * sauber);
                if (s.name.Contains(" · Backflip") || s.name.Contains(" · Frontflip")) Glied("flip", 350 * sauber);
                else if (whipGrad > Flow.WHIP * Mathf.Rad2Deg) { whip = Mathf.Max(whip, whipGrad); Glied("whip", 5 * Mathf.Min(whipGrad, 100) * sauber); }
            }
            foreach (var (art, p) in schwebt) Glied(art, p);
            schwebt.Clear();
        }

        /// Nach jedem Rechenschritt des Motorrads
        public void Schritt()
        {
            if (b.sturz > 0) return;
            seitKurve += Fahrwerk.DT;
            Line();
            if (!b.boden) return; // im Flug läuft nichts ab
            schwebtSeit = schwebt.Count > 0 ? schwebtSeit + Fahrwerk.DT : 0;
            if (schwebtSeit > .6f) schwebt.Clear(); // ein Hüpfer ohne gewertete Landung
            if (Glieder == 0 || Flow.AufTrail(b)) return; // auf einem Trail hält sie, solange man rollt
            rest -= Fahrwerk.DT * (b.tempo < Flow.ROLLT ? HALTEN / STAND : 1);
            if (rest <= 0) Sichere();
        }

        /// Gefahrene Meter statt der Stelle b.s zählen: Die springt an Kreuzungen auf die andere Line
        void Line()
        {
            int i = T.nah[T.Zelle(b.x, b.z)];
            var da = b.AufBahn && i >= 0 ? T.LinieBei(i) : null;
            if (da != null && da == linie)
            {
                daneben = 0;
                gefahren += Mathf.Max(0, b.tempo) * Fahrwerk.DT;
                sHier = i;
                float ganzeLaenge = (da.bis - da.ab) * Strecke.DS;
                if (gefahren < (da.rund ? 1 : .7f) * ganzeLaenge || !b.boden) return;
                if (da.rund || Mathf.Min(sHier - da.ab, da.bis - sHier) * Strecke.DS < 14) Beende(da.rund ? linie : null);
                return;
            }
            if (!b.boden) return;
            if ((daneben += Fahrwerk.DT) < (linie == null ? .4f : 1.2f)) return;
            if (linie != null && gefahren >= .7f * (linie.bis - linie.ab) * Strecke.DS) { Beende(da); return; }
            if (da != null || daneben > 6) Betritt(da); // kurz in die Wiese und zurück ist noch dieselbe Fahrt
        }
        void Betritt(Linie l)
        {
            linie = l;
            hier.Leere();
            gefahren = daneben = weite = whip = 0;
            besteHier = 0;
        }
        void Beende(Linie dann)
        {
            var o = new LinienFahrt { linie = linie, kette = Mathf.Max(besteHier, hier.Wert), weite = weite, whip = whip, vorher = Bestwert(linie.name) };
            if (o.kette > 0) o.rekord = Melde(linie.name, o.kette);
            Betritt(dann);
            if (o.kette > 0) AmEnde?.Invoke(o);
        }
    }
}
