using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kampf
{
    public enum Infiziertenlage { Lauert, Sucht, Jagt, Klettert }

    /// Ein Infizierter, nur gerechnet. Was Unity davon sieht, steht in Infizierter.cs
    public class Infiziertenhirn
    {
        public GegnerTyp art;
        public Vector3 ort, vorher, tempo, heim, spur;
        public float yaw, yawVorher, leben, maxLeben, eigenTempo = 1;
        public Infiziertenlage lage;
        public bool lebt = true, jagtImmer;
        /// 0 schlurft … 1 rennt: Lärm, Licht und Beute vor Augen peitschen ihn auf
        public float wut;
        /// 0…1 für den Körper: Arme nach vorn, Hochziehen
        public float greifen, klettern;
        public int platz = -1;
        public bool vorn;
        /// Sekunden, die er trotz Weg nicht vorankommt (Test)
        public float haengt;
        internal float griff = -1, pause, taumel, schau, warte, kletterT, stimme, ausweich, druck, seite = 1;
        internal Vector3 von, nach, stoss, letzter;
        internal float messung;
        public float Breite => .34f * (art.gross > 0 ? art.gross : 1);
        public float Greift => griff;
    }

    /// Was die Horde von der Welt verlangt
    public interface IHordenwelt
    {
        /// Freie Linie zwischen zwei Augen (nur für Lauernde gefragt, höchstens viermal je Sekunde und Kopf)
        bool Sicht(Vector3 a, Vector3 b);
        /// Holt aus: Der Schlag kommt nach Horde.GRIFF Sekunden
        void Greift(Infiziertenhirn wer);
        void Trifft(Infiziertenhirn wer, float schaden);
        /// art: stoehnen · schrei · klettern
        void Laut(Infiziertenhirn wer, string art);
    }

    /// Die Lampe des Spielers
    public struct Lichtkegel { public bool an; public Vector3 ort, richtung; public float weit, winkel; }

    /// Führt alle Infizierten in festen Schritten: wittern, rennen, umringen, zugreifen. Verhalten und Zahlen aus src/kit/foot/ki.js
    /// (infected), dazu Plätze rund um den Spieler, damit niemand Schlange steht. Ohne Unity prüfbar.
    public class Horde
    {
        /// Der Schlag sitzt so lange nach dem Ausholen; Abstand für Zugreifen und Treffen
        public const float GRIFF = .3f, REICHWEITE = 1.48f, TREFFWEITE = 1.8f, HOEHE = 1.9f;
        const float PAUSE = 1.1f, RING_VORN = 1.12f, RING_HINTEN = 2.35f, UMRINGEN = 7;
        const int PLAETZE = 8, HINTEN = 16, ZELLEN_JE_SCHRITT = 2600;
        /// So viele greifen höchstens gleichzeitig zu, sonst wäre man in einer Sekunde tot
        public int gleichzeitig = 3;

        public readonly List<Infiziertenhirn> alle = new();
        public readonly Hordenfeld jagd, locke;
        readonly Hordenfeld.Boden boden;
        readonly IHordenwelt welt;
        readonly System.Random zufall;
        public GegnerBasis basis = new();
        public Stufe stufe = new();
        public SpielerBild spieler;
        public Lichtkegel lampe;
        /// So weit sehen Lauernde einen aufrechten Spieler ohne Lampe
        public float sichtweite = 11;
        public float Zeit { get; private set; }
        float feldTakt, platzTakt, griffSperre;
        readonly Infiziertenhirn[] vorn = new Infiziertenhirn[PLAETZE], hinten = new Infiziertenhirn[HINTEN];
        readonly List<Infiziertenhirn> nah = new();

        public Horde(Hordenfeld.Boden b, IHordenwelt w, int saat = 5)
        {
            boden = b;
            welt = w;
            jagd = new Hordenfeld(b);
            locke = new Hordenfeld(b);
            zufall = new System.Random(saat);
        }
        float Z() => (float)zufall.NextDouble();
        static float Flach(Vector3 a, Vector3 b) { float x = a.x - b.x, z = a.z - b.z; return Mathf.Sqrt(x * x + z * z); }
        public static float Wickle(float w) { while (w > Mathf.PI) w -= 2 * Mathf.PI; while (w < -Mathf.PI) w += 2 * Mathf.PI; return w; }

        public int Lebende { get { int n = 0; foreach (var h in alle) if (h.lebt) n++; return n; } }
        /// Der nächste Jäger in Metern (Herzschlag, Musik), 99 = keiner
        public float Naechster
        {
            get
            {
                float d = 99;
                foreach (var h in alle) if (h.lebt && h.lage != Infiziertenlage.Lauert) d = Mathf.Min(d, Flach(h.ort, spieler.ort));
                return d;
            }
        }

        public Infiziertenhirn Stelle(GegnerTyp art, Vector3 ort, float yawGrad, bool jagt, float leben = 0)
        {
            int c = boden.Frei(ort) ? boden.Zelle(ort) : boden.Naechste(ort, 12);
            if (c >= 0 && !boden.Frei(ort)) ort = boden.Mitte(c);
            ort.y = c >= 0 ? boden.Hoehe(ort, boden.hoehe[c]) : ort.y;
            float hp = (leben > 0 ? leben : basis.hp) * art.hp * stufe.hp;
            var h = new Infiziertenhirn
            {
                art = art, ort = ort, vorher = ort, heim = ort, letzter = ort, yaw = yawGrad * Mathf.Deg2Rad, yawVorher = yawGrad * Mathf.Deg2Rad,
                leben = hp, maxLeben = hp, eigenTempo = .93f + Z() * .16f, lage = jagt ? Infiziertenlage.Jagt : Infiziertenlage.Lauert,
                jagtImmer = jagt, schau = Z() * .25f, stimme = 1 + Z() * 5, warte = 2 + Z() * 4,
            };
            alle.Add(h);
            return h;
        }
        public void Entferne(Infiziertenhirn h) => alle.Remove(h);

        // ---------- Reize ----------
        /// Schuss, Schritt, Explosion: Lauernde gehen hin, Jäger werden schneller
        public void Hoere(Vector3 ort, float weite, Seite von)
        {
            if (von == Seite.Gegner) return;
            bool lockt = false;
            foreach (var h in alle)
            {
                if (!h.lebt) continue;
                float d = Flach(h.ort, ort);
                if (d > weite) continue;
                h.wut = Mathf.Min(1, h.wut + (weite > 12 ? .22f : .03f));
                if (h.lage == Infiziertenlage.Lauert) { h.lage = Infiziertenlage.Sucht; h.spur = ort; h.warte = 5 + Z() * 3; lockt = true; welt.Laut(h, "stoehnen"); }
                else if (h.lage == Infiziertenlage.Sucht) { h.spur = ort; lockt = true; }
            }
            if (lockt) locke.Setze(ort);
        }
        public void Alarmiere(Infiziertenhirn h, Vector3 ort)
        {
            if (!h.lebt || h.lage is Infiziertenlage.Jagt or Infiziertenlage.Klettert) return;
            Entdecke(h);
        }
        void Entdecke(Infiziertenhirn h)
        {
            h.lage = Infiziertenlage.Jagt;
            h.wut = 1;
            welt.Laut(h, "schrei");
            // Der Schrei weckt, wer in der Nähe steht
            bool lockt = false;
            foreach (var o in alle)
            {
                if (!o.lebt || o == h || o.lage != Infiziertenlage.Lauert || Flach(o.ort, h.ort) > 11) continue;
                o.lage = Infiziertenlage.Sucht;
                o.spur = spieler.ort;
                o.warte = 6;
                lockt = true;
            }
            if (lockt) locke.Setze(spieler.ort);
        }

        /// Schaden an h; gibt den wirklichen Schaden zurück. Zonen wie bei den anderen Gegnern: Kopf ×2, Bein ×0,8
        public float Treffer(Infiziertenhirn h, float schaden, Zone zone, bool vomSpieler, Vector3 richtung)
        {
            if (!h.lebt || schaden <= 0) return 0;
            float n = Mathf.Min(h.leben, schaden * (zone == Zone.Kopf ? 2 : zone is Zone.Bein or Zone.Arm ? .8f : 1));
            h.leben -= n;
            if (h.leben <= .01f)
            {
                h.lebt = false;
                h.lage = Infiziertenlage.Lauert;
                Raeume(h);
                return n;
            }
            if (!h.art.zaeh)
            {   // kurz aus dem Tritt (wie im Browser: ein Fünftel des Tempos); schwere Treffer werfen zurück und brechen den Griff ab
                h.taumel = Mathf.Max(h.taumel, .16f);
                h.druck += n;
                if (h.druck > 42)
                {
                    h.druck = 0;
                    h.taumel = .45f;
                    h.griff = -1;
                    h.pause = Mathf.Max(h.pause, .5f);
                    h.stoss = new Vector3(richtung.x, 0, richtung.z) * 2.6f;
                }
            }
            if (vomSpieler && h.lage is Infiziertenlage.Lauert or Infiziertenlage.Sucht) Entdecke(h);
            return n;
        }

        // ---------- Ein Schritt (1/60 s) ----------
        public void Schritt(float dt)
        {
            Zeit += dt;
            griffSperre -= dt;
            if ((feldTakt -= dt) <= 0 && spieler.lebt) { feldTakt = .12f; jagd.Setze(spieler.ort); }
            jagd.Schritt(ZELLEN_JE_SCHRITT);
            locke.Schritt(ZELLEN_JE_SCHRITT / 2);
            if ((platzTakt -= dt) <= 0) { platzTakt = .2f; Verteile(); }
            foreach (var h in alle)
            {
                h.vorher = h.ort;
                h.yawVorher = h.yaw;
                if (h.lebt) Denke(h, dt);
            }
            Trenne();
            foreach (var h in alle) if (h.lebt) Miss(h, dt);
        }

        void Denke(Infiziertenhirn h, float dt)
        {
            h.pause -= dt;
            h.taumel -= dt;
            h.druck = Mathf.Max(0, h.druck - 90 * dt);
            h.wut = Mathf.Max(0, h.wut - .07f * dt);
            if ((h.stimme -= dt) <= 0) { h.stimme = h.lage == Infiziertenlage.Jagt ? 2.5f + Z() * 4 : 5 + Z() * 8; welt.Laut(h, "stoehnen"); }
            if (h.lage == Infiziertenlage.Klettert) { Klettere(h, dt); return; }
            h.klettern = 0;
            float d = Flach(h.ort, spieler.ort);
            if ((h.schau -= dt) <= 0) { h.schau = .25f; Wittere(h, d); }

            Vector3 ziel = h.ort;
            float tempo = 0, blick = h.yaw;
            bool kante = false;
            if (h.lage == Infiziertenlage.Jagt && spieler.lebt)
            {
                Jage(h, d, out ziel, out tempo, out kante);
                if (d < 9) blick = Mathf.Atan2(spieler.ort.x - h.ort.x, spieler.ort.z - h.ort.z);
                Greife(h, d, dt, ref tempo);
            }
            else
            {
                h.griff = -1;
                Streune(h, dt, out ziel, out tempo, out kante);
            }
            h.greifen += ((h.lage == Infiziertenlage.Jagt && d < 4.5f && spieler.lebt ? 1 : 0) - h.greifen) * (1 - Mathf.Exp(-dt * 5));
            if (kante) { BeginneKlettern(h, ziel); return; }

            if (h.taumel > 0) tempo *= .2f;
            var soll = new Vector3(ziel.x - h.ort.x, 0, ziel.z - h.ort.z);
            float l = soll.magnitude;
            soll = l > .05f ? soll * (Mathf.Min(tempo, l * 6) / l) : new Vector3();
            if (h.ausweich > 0)
            {   // im Gedränge stecken geblieben: kurz seitwärts
                h.ausweich -= dt;
                float s = h.seite;
                soll = new Vector3(soll.x * .4f + soll.z * s, 0, soll.z * .4f - soll.x * s);
            }
            float zieh = 1 - Mathf.Exp(-dt * 8);
            h.tempo = new Vector3(h.tempo.x + (soll.x - h.tempo.x) * zieh, 0, h.tempo.z + (soll.z - h.tempo.z) * zieh);
            Schiebe(h, (h.tempo + h.stoss) * dt);
            h.stoss *= Mathf.Exp(-dt * 7);
            if (d >= 9 || h.lage != Infiziertenlage.Jagt) if (h.tempo.magnitude > .3f) blick = Mathf.Atan2(h.tempo.x, h.tempo.z);
            float dreh = (h.art.dreh > 0 ? h.art.dreh : 1) * 5 * dt;
            h.yaw = Wickle(h.yaw + Mathf.Clamp(Wickle(blick - h.yaw), -dreh, dreh));
        }

        /// Lauernde sehen, hören schon (Hoere) und spüren die Lampe
        void Wittere(Infiziertenhirn h, float d)
        {
            if (!spieler.lebt) return;
            var auge = h.ort + new Vector3(0, 1.55f, 0);
            bool licht = false;
            if (lampe.an)
            {
                var v = auge - lampe.ort;
                float l = v.magnitude;
                licht = l < lampe.weit && l > .1f && Vector3.Dot(v, lampe.richtung) / l > Mathf.Cos(lampe.winkel * Mathf.Deg2Rad);
            }
            if (h.lage == Infiziertenlage.Jagt)
            {
                if (licht) h.wut = Mathf.Min(1, h.wut + .12f);
                if (d < 9) h.wut = Mathf.Min(1, h.wut + .08f);
                return;
            }
            float weit = sichtweite * (spieler.geduckt ? .55f : 1) * (lampe.an ? 1.35f : 1);
            float w = Mathf.Abs(Wickle(Mathf.Atan2(spieler.ort.x - h.ort.x, spieler.ort.z - h.ort.z) - h.yaw));
            bool merkt = licht || d < 2.2f || d < weit && w < 1.2f;
            if (merkt && welt.Sicht(auge, spieler.auge)) Entdecke(h);
        }

        void Streune(Infiziertenhirn h, float dt, out Vector3 ziel, out float tempo, out bool kante)
        {
            kante = false;
            ziel = h.ort;
            tempo = 0;
            if (h.lage == Infiziertenlage.Sucht)
            {
                if (Flach(h.ort, h.spur) > 1.6f && locke.Weiter(h.ort, out ziel, out kante)) { tempo = basis.speed * h.art.tempo * h.eigenTempo * .85f; return; }
                if ((h.warte -= dt) > 0) return; // steht und lauscht
                h.lage = Infiziertenlage.Lauert;
                h.heim = h.ort;
                h.warte = 3 + Z() * 4;
                return;
            }
            if ((h.warte -= dt) <= 0)
            {   // ein paar Schritte rund um seinen Platz
                h.warte = 3 + Z() * 5;
                float w = Z() * Mathf.PI * 2, r = .6f + Z() * 2;
                var p = h.heim + new Vector3(Mathf.Sin(w) * r, 0, Mathf.Cos(w) * r);
                if (boden.Gerade(h.ort, p)) h.spur = p; else h.spur = h.ort;
            }
            if (Flach(h.ort, h.spur) < .3f || Flach(h.spur, h.heim) > 4) return;
            ziel = h.spur;
            tempo = .7f;
        }

        void Jage(Infiziertenhirn h, float d, out Vector3 ziel, out float tempo, out bool kante)
        {
            kante = false;
            float schnell = Mathf.Min(5.2f, basis.speed * h.art.tempo * h.eigenTempo * (1 + .55f * h.wut * (h.art.zaeh ? .5f : 1)));
            tempo = schnell;
            if (h.platz >= 0 && d < UMRINGEN && Mathf.Abs(h.ort.y - spieler.ort.y) < Hordenfeld.STUFE + .2f)
            {
                var p = Platz(h.vorn, h.platz);
                // Der Platz liegt hinter dem Spieler: außen herum statt durch ihn hindurch
                float ich = Mathf.Atan2(h.ort.x - spieler.ort.x, h.ort.z - spieler.ort.z), soll = Winkel(h.vorn, h.platz), w = Wickle(soll - ich);
                if (Mathf.Abs(w) > .9f)
                {
                    float a = ich + (w > 0 ? .7f : -.7f), r = Mathf.Max(h.vorn ? 1.7f : RING_HINTEN, Mathf.Min(d - .5f, 3.4f));
                    p = new Vector3(spieler.ort.x + Mathf.Sin(a) * r, spieler.ort.y, spieler.ort.z + Mathf.Cos(a) * r);
                }
                if (boden.Gerade(h.ort, p))
                {
                    ziel = p;
                    if (!h.vorn) tempo = Mathf.Min(tempo, 1.2f + Flach(h.ort, p) * 2.2f);
                    return;
                }
            }
            if (d > 3 && d < 22)
            {   // Rennt der Spieler, laufen sie dorthin, wo er gleich ist, jeder ein Stück anders: Sie schneiden ihm den Weg ab
                float vor = Mathf.Min(d / 5, 2) * (.4f + (h.eigenTempo - .93f) * 6);
                var p = new Vector3(spieler.ort.x + spieler.tempo.x * vor, spieler.ort.y, spieler.ort.z + spieler.tempo.z * vor);
                if (boden.Gerade(h.ort, p)) { ziel = p; return; }
            }
            if (d < REICHWEITE * .8f || !jagd.Weiter(h.ort, out ziel, out kante)) ziel = spieler.ort;
            else if (!kante && d < 14 && boden.Gerade(h.ort, spieler.ort)) ziel = spieler.ort;
            if (d < RING_VORN && !kante) tempo = 0;
        }

        void Greife(Infiziertenhirn h, float d, float dt, ref float tempo)
        {
            bool hoch = Mathf.Abs(spieler.ort.y - h.ort.y) < HOEHE;
            if (h.griff >= 0)
            {   // hat ausgeholt: Wer schnell genug weg ist, wird nicht getroffen
                tempo *= .55f;
                h.griff -= dt;
                if (h.griff > 0) return;
                h.griff = -1;
                h.pause = PAUSE + Z() * .3f;
                float w = Mathf.Abs(Wickle(Mathf.Atan2(spieler.ort.x - h.ort.x, spieler.ort.z - h.ort.z) - h.yaw));
                if (d < TREFFWEITE * Gross(h) && hoch && w < 1.1f) welt.Trifft(h, basis.damage * h.art.schaden * stufe.schaden);
                return;
            }
            if (h.pause > 0 || h.taumel > 0 || !hoch || d > REICHWEITE * Gross(h) || griffSperre > 0) return;
            int n = 0;
            foreach (var o in alle) if (o.lebt && o.griff >= 0) n++;
            if (n >= gleichzeitig || !boden.Gerade(h.ort, spieler.ort) && Mathf.Abs(spieler.ort.y - h.ort.y) < .5f && boden.Frei(spieler.ort)) return;
            h.griff = GRIFF;
            griffSperre = .16f;
            welt.Greift(h);
        }
        static float Gross(Infiziertenhirn h) => h.art.gross > 1 ? 1 + (h.art.gross - 1) * .6f : 1;

        // ---------- Umringen ----------
        static float Winkel(bool vorn, int i) => i * 2 * Mathf.PI / (vorn ? PLAETZE : HINTEN) + (vorn ? 0 : .2f);
        Vector3 Platz(bool vorn, int i)
        {
            float w = Winkel(vorn, i), r = vorn ? RING_VORN : RING_HINTEN;
            return new Vector3(spieler.ort.x + Mathf.Sin(w) * r, spieler.ort.y, spieler.ort.z + Mathf.Cos(w) * r);
        }
        void Raeume(Infiziertenhirn h)
        {
            for (int i = 0; i < PLAETZE; i++) if (vorn[i] == h) vorn[i] = null;
            for (int i = 0; i < HINTEN; i++) if (hinten[i] == h) hinten[i] = null;
            h.platz = -1;
        }
        /// Die Nächsten bekommen die acht Plätze am Spieler, der Rest steht dahinter im Kreis und rückt nach.
        void Verteile()
        {
            nah.Clear();
            Array.Clear(vorn, 0, PLAETZE);
            Array.Clear(hinten, 0, HINTEN);
            foreach (var h in alle)
            {
                if (h.lebt && h.lage == Infiziertenlage.Jagt && Flach(h.ort, spieler.ort) < UMRINGEN + 1) nah.Add(h);
                else h.platz = -1;
            }
            nah.Sort((a, b) => Flach(a.ort, spieler.ort).CompareTo(Flach(b.ort, spieler.ort)));
            foreach (var h in nah)
            {
                bool warVorn = h.vorn;
                int alt = h.platz;
                h.platz = Suche(vorn, true, h, warVorn ? alt : -1);
                h.vorn = h.platz >= 0;
                if (h.platz < 0) h.platz = Suche(hinten, false, h, warVorn ? -1 : alt);
            }
        }
        int Suche(Infiziertenhirn[] ring, bool erste, Infiziertenhirn h, int alt)
        {
            float ich = Mathf.Atan2(h.ort.x - spieler.ort.x, h.ort.z - spieler.ort.z), note = float.MaxValue;
            int best = -1;
            for (int i = 0; i < ring.Length; i++)
            {
                if (ring[i] != null || !boden.Gerade(spieler.ort, Platz(erste, i))) continue;
                float n = Mathf.Abs(Wickle(Winkel(erste, i) - ich)) - (i == alt ? .5f : 0);
                if (n < note) { note = n; best = i; }
            }
            if (best >= 0) ring[best] = h;
            return best;
        }

        // ---------- Bewegen ----------
        void Schiebe(Infiziertenhirn h, Vector3 weg)
        {
            var p = new Vector3(h.ort.x + weg.x, h.ort.y, h.ort.z + weg.z);
            if (!Geht(h.ort, p))
            {
                var x = new Vector3(p.x, h.ort.y, h.ort.z);
                var z = new Vector3(h.ort.x, h.ort.y, p.z);
                if (Geht(h.ort, x)) p = x;
                else if (Geht(h.ort, z)) p = z;
                else return;
            }
            p.y = boden.Hoehe(p, h.ort.y);
            h.ort = p;
        }
        bool Geht(Vector3 von, Vector3 nach)
        {
            int c = boden.Zelle(nach);
            if (c < 0) return false;
            if (!boden.frei[c]) return !boden.Frei(von); // wer schon drin steckt, darf hinaus
            return Mathf.Abs(boden.hoehe[c] - von.y) <= Hordenfeld.STUFE + .05f;
        }
        void BeginneKlettern(Infiziertenhirn h, Vector3 ziel)
        {
            h.lage = Infiziertenlage.Klettert;
            h.kletterT = 0;
            h.griff = -1;
            h.von = h.ort;
            h.nach = ziel;
            h.tempo = new Vector3();
            Raeume(h);
            if (ziel.y > h.ort.y) welt.Laut(h, "klettern");
        }
        void Klettere(Infiziertenhirn h, float dt)
        {
            bool hinauf = h.nach.y > h.von.y;
            float dauer = hinauf ? .55f + (h.nach.y - h.von.y) * .55f : .4f;
            h.kletterT = Mathf.Min(1, h.kletterT + dt / dauer * (h.taumel > 0 ? .4f : 1));
            float t = h.kletterT, hoch = hinauf ? Mathf.Min(1, t / .7f) : Mathf.Clamp01((t - .3f) / .7f), hin = hinauf ? Mathf.Clamp01((t - .45f) / .55f) : Mathf.Min(1, t / .5f);
            h.ort = new Vector3(h.von.x + (h.nach.x - h.von.x) * hin, h.von.y + (h.nach.y - h.von.y) * hoch * (hinauf ? 1 : hoch), h.von.z + (h.nach.z - h.von.z) * hin);
            h.yaw = Mathf.Atan2(h.nach.x - h.von.x, h.nach.z - h.von.z);
            h.klettern = hinauf ? Mathf.Sin(t * Mathf.PI) : 0;
            if (t >= 1) h.lage = h.jagtImmer || h.wut > 0 ? Infiziertenlage.Jagt : Infiziertenlage.Sucht;
        }
        /// Niemand steht im anderen oder im Spieler
        void Trenne()
        {
            for (int i = 0; i < alle.Count; i++)
            {
                var a = alle[i];
                if (!a.lebt || a.lage == Infiziertenlage.Klettert) continue;
                for (int j = i + 1; j < alle.Count; j++)
                {
                    var b = alle[j];
                    if (!b.lebt || b.lage == Infiziertenlage.Klettert) continue;
                    float dx = b.ort.x - a.ort.x, dz = b.ort.z - a.ort.z, r = a.Breite + b.Breite, q = dx * dx + dz * dz;
                    if (q >= r * r || Mathf.Abs(a.ort.y - b.ort.y) > 1) continue;
                    float l = Mathf.Sqrt(q), s = (r - l) * .35f;
                    if (l < .01f) { dx = .01f * (i % 2 == 0 ? 1 : -1); dz = .01f; l = .015f; }
                    var v = new Vector3(dx / l * s, 0, dz / l * s);
                    Schiebe(b, v);
                    Schiebe(a, v * -1);
                }
                if (!spieler.lebt) continue;
                float px = a.ort.x - spieler.ort.x, pz = a.ort.z - spieler.ort.z, pr = a.Breite + .36f, pl = Mathf.Sqrt(px * px + pz * pz);
                if (pl < pr && pl > .01f && Mathf.Abs(a.ort.y - spieler.ort.y) < 1) Schiebe(a, new Vector3(px / pl, 0, pz / pl) * (pr - pl));
            }
        }
        /// Kommt er voran? Sonst weicht er seitlich aus
        void Miss(Infiziertenhirn h, float dt)
        {
            if ((h.messung += dt) < .5f) return;
            float weg = Flach(h.ort, h.letzter);
            h.letzter = h.ort;
            h.messung = 0;
            bool will = h.lage == Infiziertenlage.Jagt && spieler.lebt && Flach(h.ort, spieler.ort) > RING_HINTEN + 1.4f && h.taumel <= 0;
            if (!will || weg > .3f) { h.haengt = 0; return; }
            h.haengt += .5f;
            // Eine halbe Sekunde seitwärts, dann eine ganze wieder auf dem Weg, beim nächsten Mal zur anderen Seite: Dauerndes
            // Ausweichen hielte ihn an einer Ecke im Gleichgewicht fest
            int n = (int)(h.haengt * 2);
            if (n % 3 != 2) return;
            h.ausweich = .5f;
            h.seite = (n / 3 % 2 == 0) == (h.eigenTempo > 1) ? 1 : -1;
        }
    }
}
