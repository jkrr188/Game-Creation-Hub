using System;
using System.Collections.Generic;
using UnityEngine;

namespace Derby
{
    /// Das ganze Spiel ohne Bild und Ton: Wagen, Waffen, Wellen, Schaden, Punkte. Ein Aufruf von Schritt = 1/60 s.
    /// Gleicher Seed und gleiche Eingaben ergeben dasselbe Gefecht. Ereignisse des letzten Schritts stehen in neu
    public sealed class Gefecht
    {
        public const float DT = Fahrwerk.DT;
        const int WRACKS = 8;

        public readonly Feld F;
        public Regeln R;
        public readonly List<Wagen> wagen = new List<Wagen>();
        public readonly List<Ding> dinge = new List<Ding>();
        public readonly List<Geschoss> raketen = new List<Geschoss>();
        public readonly List<Geschenk> geschenke = new List<Geschenk>();
        public readonly List<Ereignis> neu = new List<Ereignis>();
        public Wagen ich;
        public float zeit, comboZeit, wellePause = -1;
        public int punkte, welle, combo = 1, besteCombo = 1, abschuesse, volltreffer, wracks;
        public bool vorbei;

        readonly Queue<Typwerte> warten = new Queue<Typwerte>();
        readonly float[] torPause = new float[8];
        readonly Dictionary<int, float> paare = new Dictionary<int, float>();
        readonly System.Random zufall;
        int laufend;

        public Gefecht(Arena a, Regeln r, int seed = 7)
        {
            F = new Feld(a);
            R = r;
            zufall = new System.Random(seed);
            for (int i = 0; i < a.faesser.Length; i++) dinge.Add(new Ding(Dingart.Fass, i, a.faesser[i]));
            for (int i = 0; i < a.kisten.Length; i++) dinge.Add(new Ding(Dingart.Kiste, i, a.kisten[i]));
            ich = Neu(Typwerte.SPIELER, R.auto, new Vector3(a.start.x, 0, a.start.z), a.start.yaw, 0);
            ich.spieler = true;
            ich.leben = ich.voll = Typwerte.SPIELER.leben;
            ich.raketen = R.raketen;
            ich.nitro = .5f;
        }

        public float Zufall() => (float)zufall.NextDouble();
        float Streu(float a) => (Zufall() - .5f) * a;

        public void Melde(Was was, Vector3 ort, Vector3 richt, float kraft, Wagen w = null, Wagen b = null, int zahl = 0, string text = null, Ding ding = null)
        {
            neu.Add(new Ereignis { was = was, ort = ort, richt = richt, kraft = kraft, wagen = w, anderer = b, zahl = zahl, text = text, ding = ding });
        }

        Wagen Neu(Typwerte t, Fahrwerte werte, Vector3 ort, float yaw, float tempo)
        {
            var w = new Wagen { typ = t.typ, werte = t, f = new Fahrwerk(Mass.Von(t.typ), werte), nummer = laufend++ };
            w.f.Setze(ort, yaw, tempo);
            wagen.Add(w);
            return w;
        }

        /// Zahl der Gegner, die noch leben oder noch hinter den Toren warten
        public int Uebrig
        {
            get
            {
                int n = warten.Count;
                foreach (var w in wagen) if (!w.spieler && w.lebt) n++;
                return n;
            }
        }
        /// Lebende Gegner im Feld
        public int Lebende => Uebrig - warten.Count;

        // ---------- Wellen ----------
        /// Nach dem Neuladen: Diese Welle beginnt gleich noch einmal, mit den Punkten von ihrem Anfang
        public void Fortsetzen(int ab, int punkteBisher, int abschuesseBisher)
        {
            punkte = punkteBisher;
            abschuesse = abschuesseBisher;
            if (ab < 2) return;
            welle = ab - 1;
            wellePause = 1.2f;
        }
        void Naechste()
        {
            welle++;
            // Zusammensetzung wie im Original: 2 + (Welle − 1) Rammer, (Welle − 1) Schützen, Boss jede vierte Welle
            int rammer = 1 + welle, schuetzen = welle - 1;
            bool boss = welle % Mathf.Max(1, R.bossAlle) == 0;
            if (boss) { warten.Enqueue(Typwerte.BOSS); rammer = Mathf.Max(1, rammer / 2); schuetzen /= 2; }
            while (rammer > 0 || schuetzen > 0)
            {
                if (rammer-- > 0) warten.Enqueue(Typwerte.RAMMER);
                if (schuetzen-- > 0) warten.Enqueue(Typwerte.SCHUETZE);
            }
            if (welle > 1) Nachschub();
            Melde(Was.Welle, default, default, 1, null, null, welle, boss ? $"Welle {welle} · DER SCHROTTKÖNIG KOMMT" : $"Welle {welle}");
        }

        /// Gesprengte Fässer und zerbrochene Kisten kommen zwischen den Wellen teilweise wieder
        void Nachschub()
        {
            int faesser = 8, kisten = 4;
            foreach (var d in dinge)
            {
                if (d.da || (d.art == Dingart.Fass ? faesser : kisten) <= 0) continue;
                var o = new Vector3(d.platz.x, 1, d.platz.z);
                bool frei = true;
                foreach (var w in wagen) if ((w.f.p - o).sqrMagnitude < 40) frei = false;
                if (!frei) continue;
                if (d.art == Dingart.Fass) faesser--; else kisten--;
                d.Neu();
                Melde(Was.Nachschub, d.p, default, 1, ding: d);
            }
        }

        void Einlass()
        {
            for (int i = 0; i < torPause.Length; i++) torPause[i] -= DT;
            if (warten.Count == 0 || Lebende >= R.Hoechstens) return;
            // Das freie Tor, das am weitesten vom Spieler weg ist
            int best = -1;
            float weit = 26;
            for (int i = 0; i < F.A.tore.Length; i++)
            {
                if (torPause[i] > 0) continue;
                float d = (new Vector3(F.A.tore[i].x, 0, F.A.tore[i].z) - ich.f.p).magnitude;
                if (d > weit) { weit = d; best = i; }
            }
            if (best < 0) return;
            var t = warten.Dequeue();
            var tor = F.A.tore[best];
            torPause[best] = t == Typwerte.BOSS ? 4 : 1.8f;
            float yaw = tor.yaw * Mathf.Deg2Rad;
            var rein = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw));
            var werte = Fahrwerte.Von(t.fahrt);
            if (t == Typwerte.BOSS) { werte.masse = 6500; werte.motor = 2100; werte.haftung = 2.6f; werte.einschlag = .6f; }
            var w = Neu(t, werte, new Vector3(tor.x, 0, tor.z) - rein * 7, tor.yaw, 13);
            w.einfahrt = true;
            w.tor = best;
            w.leben = w.voll = (t.leben + (welle - 1) * 4) * R.GegnerLeben;
            w.kopf = new Kopf(this, w);
        }

        // ---------- Schritt ----------
        public void Schritt(in Steuer eingabe)
        {
            neu.Clear();
            zeit += DT;
            comboZeit -= DT;
            if (comboZeit <= 0) combo = 1;
            if (welle == 0) { if (zeit > 1.2f) Naechste(); }
            else if (!vorbei && Uebrig == 0)
            {
                if (wellePause < 0) { wellePause = 3; Geschafft(); }
                wellePause -= DT;
                if (wellePause <= 0) { wellePause = -1; Naechste(); }
            }
            if (!vorbei) Einlass();

            ich.steuer = ich.lebt ? eingabe : default;
            for (int i = 0; i < wagen.Count; i++) Lenke(wagen[i]);
            for (int i = 0; i < wagen.Count; i++) Fahre(wagen[i]);
            Stossen();
            Dinge();
            Raketen();
            Geschenke();
            Wracks();
        }

        void Geschafft()
        {
            int plus = Mathf.RoundToInt(250 * welle * R.Punkte);
            punkte += plus;
            ich.leben = Mathf.Min(ich.voll, ich.leben + R.Pause);
            ich.raketen = Mathf.Max(ich.raketen, Mathf.Min(R.raketen, ich.raketen + 3));
            Melde(Was.WelleGeschafft, ich.f.p, default, 1, ich, null, plus, $"Welle {welle} überlebt! +{plus}");
        }

        void Lenke(Wagen w)
        {
            if (w.wrack) return;
            if (w.einfahrt)
            {
                var o = w.f.p;
                float r = Mathf.Sqrt(o.x * o.x + o.z * o.z);
                w.steuer = new Steuer { gas = w.f.Tempo < 15 ? 1 : .3f };
                w.steuer.lenken = Mathf.Clamp(Mathf.DeltaAngle(w.f.Yaw, F.A.tore[w.tor].yaw) / 12, -1, 1);
                if (r < F.A.halbmesser - w.f.M.l * .75f) w.einfahrt = false;
            }
            else if (!w.spieler)
            {
                w.steuer = w.kopf.Denke(ich.f, ich.lebt);
                w.steuer.gas *= Mathf.Min(1, R.GegnerDrang);
            }

            // Turm schwenkt mit begrenztem Tempo, der Spieler bekommt eine Zielhilfe
            float soll = w.steuer.ziel ? Mathf.DeltaAngle(w.f.Yaw, w.steuer.zielYaw) : 0, hoch = 0;
            var ziel = w.spieler ? Zielhilfe(w, w.f.Yaw + soll, 13) : w.steuer.ziel ? ich : null;
            if (ziel != null)
            {
                var d = ziel.Mitte - w.Muendung;
                soll = Mathf.DeltaAngle(w.f.Yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
                hoch = Mathf.Atan2(d.y, Mathf.Sqrt(d.x * d.x + d.z * d.z)) * Mathf.Rad2Deg;
            }
            float tempo = (w.spieler ? 540 : 200) * DT;
            w.turm = Mathf.DeltaAngle(0, w.turm + Mathf.Clamp(Mathf.DeltaAngle(w.turm, soll), -tempo, tempo));
            w.turmHoch = Mathf.MoveTowards(w.turmHoch, Mathf.Clamp(hoch, -28, 30), tempo * .5f);

            w.mgPause -= DT;
            w.raketePause -= DT;
            if (w.steuer.mg && w.mgPause <= 0) Schiesse(w);
            if (w.spieler && w.steuer.rakete && w.raketePause <= 0) Feuere(w);

            // Nachbrenner: lädt sich beim Rammen, Driften und Abschießen
            if (w.spieler)
            {
                bool an = w.steuer.nitro && w.nitro > 0 && w.steuer.gas > 0;
                w.nitro = Mathf.Clamp01(w.nitro + (an ? -DT / 2.6f : Mathf.Abs(w.f.drift) > 14 && w.f.raederAmBoden > 2 ? DT * .16f : DT * .015f));
                w.f.nitro = Mathf.MoveTowards(w.f.nitro, an ? 1 : 0, DT * 6);
            }
            else w.f.nitro = w.steuer.nitro ? 1 : 0;
        }

        void Fahre(Wagen w)
        {
            w.f.Schritt(w.steuer, F);
            if (w.f.landung > 5.5f) Melde(Was.Landung, w.f.Fuss, default, w.f.landung, w);
            w.seitTreffer += DT;
            if (Kollision.Umgebung(w.f, F, w.einfahrt || w.f.aufrichten > 0, out var t) && t.wucht > 3)
            {
                Melde(Was.Aufprall, t.punkt, t.n, t.wucht, w);
                if (t.wucht > 6) Melde(Was.Beule, w.Lokal(t.punkt), t.n, Mathf.Clamp01(t.wucht / 32), w);
                // Wer in die Mauer gedrückt wird, nimmt Schaden. Den eigenen Fahrfehler verzeiht das Spiel fast ganz
                if (w.lebt && t.wucht > 11) Schaden(w, (t.wucht - 11) * (w.spieler ? .35f : 1.6f), null, false);
            }
            var o = w.f.p;
            if (float.IsNaN(o.x + o.y + o.z) || o.y < -5 || o.y > 60 || o.x * o.x + o.z * o.z > 100 * 100)
            {
                // Darf nie vorkommen, die Rechenprüfung zählt mit
                w.f.Setze(new Vector3(0, 1, 0), 0, 0);
                verloren++;
            }
        }
        public int verloren;

        // ---------- Rammen ----------
        void Stossen()
        {
            for (int i = 0; i < wagen.Count; i++)
                for (int j = i + 1; j < wagen.Count; j++)
                {
                    Wagen a = wagen[i], b = wagen[j];
                    if (a.f.aufrichten > 0 || b.f.aufrichten > 0 || a.einfahrt && b.einfahrt || a.versinkt > 0 || b.versinkt > 0) continue;
                    Vector3 va = a.f.v, vb = b.f.v;
                    if (!Kollision.Wagen(a.f, b.f, out var t)) continue;
                    int paar = a.nummer * 4096 + b.nummer;
                    bool frisch = !paare.TryGetValue(paar, out float bis) || zeit > bis;
                    paare[paar] = zeit + .35f; // erst wieder, wenn sie sich getrennt haben
                    if (frisch && t.wucht > 2.5f) Ramme(a, b, va, vb, t);
                }
        }

        void Ramme(Wagen a, Wagen b, Vector3 va, Vector3 vb, in Kollision.Treffer t)
        {
            var rel = va - vb;
            float tempo = Mathf.Sqrt(rel.x * rel.x + rel.z * rel.z);
            float rein = Mathf.Max(0, Vector3.Dot(va, t.n)), zurueck = Mathf.Max(0, -Vector3.Dot(vb, t.n));
            Melde(Was.Ramm, t.punkt, t.n, t.wucht, a, b);
            float beule = Mathf.Clamp01(t.wucht / 26);
            Melde(Was.Beule, a.Lokal(t.punkt), t.n * -1, beule * (a.boss ? .5f : 1), a);
            Melde(Was.Beule, b.Lokal(t.punkt), t.n, beule * (b.boss ? .5f : 1), b);
            if (tempo < 4) return;
            if (a.spieler || b.spieler)
            {
                Wagen g = a.spieler ? b : a;
                float von = a.spieler ? rein : zurueck, her = a.spieler ? zurueck : rein;
                var weg = a.spieler ? t.n : t.n * -1;
                if (g.wrack) { g.rammSchuld = true; g.schrottZeit = 3; return; }
                // Original-Formel: Wer schneller in den anderen fährt, macht mehr Schaden
                if (ich.lebt)
                {
                    if (von > 8 && von > her * .7f)
                    {
                        // Volltreffer schleudern den Gegner weiter, als es die Masse hergibt
                        float k = Mathf.Min(1.3f, 1700 / g.f.masse) * Mathf.Clamp01((von - 8) / 14);
                        g.f.v += weg * (von * .35f * k) + Vector3.up * (3.6f * k);
                        g.f.w += new Vector3(weg.z, 0, -weg.x) * (2.4f * k) + Vector3.up * Streu(4 * k);
                        ich.nitro = Mathf.Min(1, ich.nitro + .12f + .16f * k);
                        combo = comboZeit > 0 ? Mathf.Min(8, combo + 1) : 1;
                        besteCombo = Mathf.Max(besteCombo, combo);
                        comboZeit = 3;
                    }
                    if (tempo > 18 && von > 11)
                    {
                        volltreffer++;
                        int plus = Mathf.RoundToInt(50 * combo * R.Punkte);
                        punkte += plus;
                        Melde(Was.Treffer, t.punkt, weg, t.wucht, ich, g, plus, "VOLLTREFFER!");
                    }
                    g.kopf?.Gerammt();
                    g.rammSchuld = true;
                    // Kurz nach dem eigenen Volltreffer kein Gegenschaden: Frontal gewinnt der Schnellere
                    Schaden(ich, Mathf.Min(38, (her * 1.2f + tempo * .2f) * (g.boss ? 2 : 1) * R.GegnerSchaden * (von > her ? .55f : 1)), g, true);
                    Schaden(g, (von * 2.2f + tempo * .4f + Mathf.Max(0, von - 17) * 5) * R.ramm, ich, true);
                }
                return;
            }
            // Gegner untereinander: ein geschobenes Wrack zählt als Waffe des Spielers
            Wagen wrack = a.wrack ? a : b.wrack ? b : null, heil = a.wrack ? b : a;
            if (wrack != null)
            {
                if (heil.wrack) return;
                bool schuld = wrack.rammSchuld && wrack.schrottZeit > 0;
                if (schuld) Schaden(heil, tempo * 2.4f, ich, true);
            }
            else if (tempo > 10)
            {
                Schaden(a, (tempo - 6) * .5f, null, false);
                Schaden(b, (tempo - 6) * .5f, null, false);
            }
        }

        // ---------- Schaden ----------
        public void Schaden(Wagen w, float n, Wagen von, bool ramm)
        {
            if (!w.lebt || n <= 0 || w.spieler && vorbei) return;
            w.leben -= n;
            w.seitTreffer = 0;
            w.rammSchuld = ramm;
            if (w.spieler) Melde(Was.Treffer, w.Mitte, default, n, w, von);
            if (w.leben > 0) return;
            w.leben = 0;
            w.wrack = w.f.wrack = true;
            w.f.masse *= .7f;
            w.steuer = default;
            w.f.nitro = 0;
            var o = w.Mitte;
            if (w.spieler)
            {
                vorbei = true;
                Explosion(o, 6, 0, w);
                Melde(Was.Spielende, o, default, 1, w, von);
                return;
            }
            abschuesse++;
            combo = comboZeit > 0 ? Mathf.Min(8, combo + 1) : 1;
            besteCombo = Mathf.Max(besteCombo, combo);
            comboZeit = 3;
            // Mit dem Wagen erledigt zählt anderthalbfach
            int plus = Mathf.RoundToInt(w.werte.punkte * combo * (ramm ? 1.5f : 1) * R.Punkte);
            punkte += plus;
            ich.nitro = Mathf.Min(1, ich.nitro + .15f);
            Melde(Was.Abschuss, o, default, ramm ? 1 : 0, w, von, plus, w.boss ? "BOSS ZERLEGT!" : ramm ? "GERAMMT" : null);
            Explosion(o, w.boss ? 9 : 5, w.boss ? 40 : 18, w);
            if (Zufall() < .3f || w.boss) Schenke(o, ich.raketen < 3 ? Zufall() < .3f : ich.leben < 45 || Zufall() < .5f);
        }

        public void Explosion(Vector3 o, float kreis, float schaden, Wagen quelle)
        {
            Melde(Was.Explosion, o, default, kreis);
            for (int i = 0; i < wagen.Count; i++)
            {
                var w = wagen[i];
                if (w == quelle || w.einfahrt || w.f.aufrichten > 0) continue;
                var d = w.f.p - o;
                float ab = d.magnitude;
                if (ab > kreis) continue;
                float f = 1 - ab / kreis, k = Mathf.Min(1, 1600 / w.f.masse) * f;
                w.f.v += d * (8 * k / (ab + .1f)) + Vector3.up * (6 * k);
                w.f.w += new Vector3(Streu(5), Streu(3), Streu(5)) * k;
                if (w.wrack) continue;
                Melde(Was.Beule, w.Lokal(o + d * .6f), d.normalized, f * .8f, w);
                if (schaden > 0) Schaden(w, schaden * f * (w.spieler ? .5f : 1), ich, false);
            }
            foreach (var d in dinge)
            {
                if (!d.da) continue;
                var zu = d.p - o;
                float ab = zu.magnitude;
                if (ab > kreis || ab < .01f) continue;
                float f = 1 - ab / kreis;
                d.v += zu * (9 * f / ab) + Vector3.up * (6 * f);
                d.w += new Vector3(Streu(12), Streu(6), Streu(12)) * f;
                // Fässer zünden mit kleinem Abstand: Ketten laufen sichtbar weiter
                if (d.art == Dingart.Fass) { if (d.lunte < 0 && f > .1f) d.lunte = .08f + ab * .035f; }
                else if (f > .35f) d.leben = 0;
            }
        }

        // ---------- Waffen ----------
        /// Nächstes Ziel im Kegel um die Zielrichtung
        Wagen Zielhilfe(Wagen w, float yaw, float grad)
        {
            Wagen best = null;
            float bw = grad;
            foreach (var z in wagen)
            {
                if (z == w || !z.lebt || z.einfahrt) continue;
                var d = z.f.p - w.f.p;
                float weit = Mathf.Sqrt(d.x * d.x + d.z * d.z);
                if (weit > 85) continue;
                float a = Mathf.Abs(Mathf.DeltaAngle(yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg)) + weit * .04f;
                if (a < bw) { bw = a; best = z; }
            }
            return best;
        }

        void Schiesse(Wagen w)
        {
            w.mgPause = w.spieler ? R.mgPause : w.werte.pause;
            float streu = w.spieler ? R.mgStreu : .035f + Mathf.Clamp01(ich.f.v.magnitude / 30) * .06f;
            var von = w.Muendung;
            var r = Quaternion.AngleAxis(-w.turmHoch, Quaternion.AngleAxis(w.f.Yaw + w.turm, Vector3.up) * Vector3.right) * w.ZielRichtung;
            r = (r + new Vector3(Streu(streu), Streu(streu * .5f), Streu(streu))).normalized;
            float weit = F.Strahl(von, r, R.mgWeit, out var n);
            Wagen ziel = null;
            Ding ding = null;
            foreach (var z in wagen)
            {
                if (z == w || (z.f.p - w.f.p).sqrMagnitude > 100 * 100) continue;
                float t = Kollision.Strahl(z.f, von, r, out var zn);
                if (t < 0 || t >= weit) continue;
                weit = t;
                ziel = z;
                n = zn;
            }
            foreach (var d in dinge)
            {
                if (!d.da) continue;
                float t = Feld.Kugel(von, r, d.p, d.hoch + .1f);
                if (t < 0 || t >= weit) continue;
                weit = t;
                ziel = null;
                ding = d;
                n = (von + r * t - d.p).normalized;
            }
            var ort = von + r * weit;
            Melde(Was.Schuss, von, r, weit, w);
            Melde(Was.Querschlaeger, ort, n, ziel != null || ding != null ? 1 : 0, ziel);
            if (ding != null)
            {
                ding.v += r * 1.2f;
                ding.leben -= w.spieler ? R.mgSchaden : w.werte.schaden;
                if (ding.leben <= 0 && ding.art == Dingart.Fass) ding.lunte = Mathf.Min(ding.lunte < 0 ? 9 : ding.lunte, .05f);
            }
            if (ziel == null) return;
            ziel.f.Stoss(r * 60, ort - ziel.f.p);
            // Gegner treffen sich nicht gegenseitig
            if (!w.spieler && !ziel.spieler) return;
            float fern = Mathf.Lerp(1, .6f, Mathf.Clamp01((weit - 25) / 60));
            // Der Schrottkönig ist vorn und seitlich gepanzert, nur das Heck mit dem Motor ist weich
            if (ziel.boss) fern *= Vector3.Dot(ziel.f.Vorn, r) > .6f ? .9f : .35f;
            Schaden(ziel, w.spieler ? R.mgSchaden * fern : w.werte.schaden * R.GegnerSchaden, w, false);
        }

        void Feuere(Wagen w)
        {
            if (w.raketen <= 0) { w.raketePause = .4f; Melde(Was.Leer, w.f.p, default, 1, w); return; }
            w.raketen--;
            w.raketePause = R.raketePause;
            var r = w.ZielRichtung;
            var ziel = Zielhilfe(w, w.f.Yaw + w.turm, 17);
            var von = w.f.Fuss + w.f.q * new Vector3(raketen.Count % 2 == 0 ? -.5f : .5f, w.f.M.h + .15f, 0) + r;
            if (ziel != null) r = (ziel.Mitte - von).normalized;
            raketen.Add(new Geschoss { p = von, r = r, von = w, ziel = ziel, nummer = laufend++ });
            w.f.v -= r * .8f;
            Melde(Was.Rakete, von, r, 1, w);
        }

        void Raketen()
        {
            for (int i = raketen.Count - 1; i >= 0; i--)
            {
                var g = raketen[i];
                g.zeit += DT;
                float schritt = R.raketeTempo * DT * Mathf.Min(1, .45f + g.zeit * 3);
                if (g.ziel != null && g.ziel.lebt)
                {
                    // Lenkt sanft nach, wer quer davonfährt, entkommt noch
                    var hin = (g.ziel.Mitte + g.ziel.f.v * .1f - g.p).normalized;
                    if (Vector3.Dot(hin, g.r) > .5f) g.r = Vector3.Lerp(g.r, hin, 1 - Mathf.Exp(-3.5f * DT)).normalized;
                }
                float weit = F.Strahl(g.p, g.r, schritt, out _);
                bool trifft = weit < schritt;
                Wagen direkt = null;
                foreach (var z in wagen)
                {
                    if (z == g.von || (z.f.p - g.p).sqrMagnitude > 100) continue;
                    float t = Kollision.Strahl(z.f, g.p, g.r, out var zn);
                    if (t < 0 || t > weit) continue;
                    weit = t;
                    trifft = true;
                    direkt = z;
                }
                foreach (var d in dinge)
                {
                    if (!d.da) continue;
                    float t = Feld.Kugel(g.p, g.r, d.p, d.hoch + .15f);
                    if (t < 0 || t > weit) continue;
                    weit = t;
                    trifft = true;
                    direkt = null;
                    d.leben = 0;
                    if (d.art == Dingart.Fass) d.lunte = .02f;
                }
                g.p += g.r * weit;
                if (!trifft && g.zeit < 3) continue;
                raketen.RemoveAt(i);
                if (direkt != null) Schaden(direkt, R.raketeSchaden * .5f, g.von, false);
                Explosion(g.p, R.raketeKreis, R.raketeSchaden * .6f, g.von);
            }
        }

        // ---------- Fässer, Kisten, Geschenke, Wracks ----------
        void Dinge()
        {
            foreach (var d in dinge)
            {
                if (!d.da) continue;
                foreach (var w in wagen)
                {
                    if (!Kollision.Leicht(w.f, d, out float wucht) || wucht < 3) continue;
                    if (d.art == Dingart.Fass)
                    {
                        // Angefahrene Fässer fliegen vor und gehen kurz danach hoch
                        if (wucht > 8 && d.lunte < 0) { d.lunte = .75f; Melde(Was.FassScharf, d.p, default, wucht, w, ding: d); }
                        else Melde(Was.Aufprall, d.p, default, wucht * .4f, w);
                    }
                    else if (wucht > 7) { d.leben = 0; w.f.v *= .97f; }
                }
                d.Schritt(F, DT);
                if (d.art == Dingart.Fass && d.lunte >= 0 && d.lunte <= .01f)
                {
                    d.da = false;
                    Explosion(d.p, 7, 55, null);
                }
                else if (d.art == Dingart.Kiste && d.leben <= 0)
                {
                    d.da = false;
                    Melde(Was.KisteBruch, d.p, d.v, 1, ding: d);
                    if (Zufall() < .22f) Schenke(d.p, Zufall() < .5f);
                }
            }
            // Untereinander: grob auseinanderschieben
            for (int i = 0; i < dinge.Count; i++)
                for (int j = i + 1; j < dinge.Count; j++)
                {
                    Ding a = dinge[i], b = dinge[j];
                    if (!a.da || !b.da || a.v.sqrMagnitude + b.v.sqrMagnitude < .01f) continue;
                    var d = b.p - a.p;
                    float soll = a.halb + b.halb, ab = d.magnitude;
                    if (ab >= soll || ab < .01f) continue;
                    var n = d / ab;
                    a.p -= n * ((soll - ab) * .5f);
                    b.p += n * ((soll - ab) * .5f);
                    float vn = Vector3.Dot(b.v - a.v, n);
                    if (vn >= 0) continue;
                    a.v += n * (vn * .6f);
                    b.v -= n * (vn * .6f);
                }
        }

        void Schenke(Vector3 o, bool leben)
        {
            float r = Mathf.Sqrt(o.x * o.x + o.z * o.z), k = r > F.A.halbmesser - 3 ? (F.A.halbmesser - 3) / r : 1;
            var g = new Geschenk { p = new Vector3(o.x * k, F.Hoch(o.x * k, o.z * k) + 1, o.z * k), leben = leben, nummer = laufend++ };
            geschenke.Add(g);
            Melde(Was.GeschenkDa, g.p, default, 1, zahl: g.nummer);
        }

        void Geschenke()
        {
            for (int i = geschenke.Count - 1; i >= 0; i--)
            {
                var g = geschenke[i];
                g.zeit += DT;
                var d = g.p - ich.f.p;
                if (ich.lebt && d.x * d.x + d.z * d.z < 2.9f * 2.9f && Mathf.Abs(d.y) < 3)
                {
                    if (g.leben) ich.leben = Mathf.Min(ich.voll, ich.leben + 35);
                    else ich.raketen = Mathf.Min(R.raketen * 2, ich.raketen + 5);
                    Melde(Was.Geschenk, g.p, default, 1, ich, null, g.nummer, g.leben ? "+35 Leben" : "+5 Raketen");
                }
                else if (g.zeit < 20) continue;
                else Melde(Was.GeschenkWeg, g.p, default, 1, zahl: g.nummer);
                geschenke.RemoveAt(i);
            }
        }

        void Wracks()
        {
            wracks = 0;
            Wagen alt = null;
            foreach (var w in wagen)
            {
                if (!w.wrack || w.spieler) continue;
                w.schrottZeit -= DT;
                if (w.versinkt > 0) { w.versinkt += DT / 2.5f; continue; }
                wracks++;
                if (alt == null || w.nummer < alt.nummer) alt = w;
            }
            if (wracks > WRACKS) alt.versinkt = .001f;
            for (int i = wagen.Count - 1; i >= 0; i--)
                if (wagen[i].versinkt >= 1) { Melde(Was.Kaputt, wagen[i].f.p, default, 0, wagen[i]); wagen.RemoveAt(i); }
        }
    }
}
