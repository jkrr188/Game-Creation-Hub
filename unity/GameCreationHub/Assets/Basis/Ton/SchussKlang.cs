using System;

namespace Basis.Ton
{
    /// Schüsse, Nachladen, Einschläge, Kugelpfeifen und Explosion, komplett gerechnet (keine Dateien, keine Unity-Aufrufe).
    /// Ergebnis: verschachteltes Stereo −1…1. Vorlage: sfx.js im Browser, dazu Hall der Straße mit Rückwürfen der Fassaden.
    public sealed class SchussKlang
    {
        public const int RATE = 48000;

        struct Art
        {
            public float knall, // Grenzfrequenz des Rauschens gleich nach dem Knall
                druck, // Länge der Druckwelle in s
                mitte, // Klangfarbe des Körpers in Hz
                koerper, // wie lange er steht in s
                bass,
                bassStark,
                fahne, // Nachhall in s
                peitsche, // Überschallknall 0…1
                laut,
                blech1,
                blech2,
                blechHz,
                blech;
        }

        static Art A(string art) =>
            art switch
            {
                "pistole" => new Art { knall = 7000, druck = .0011f, mitte = 760, koerper = .030f, bass = 125, bassStark = .55f, fahne = .75f, peitsche = .1f, laut = .74f, blech1 = .030f, blech2 = .058f, blechHz = 3400, blech = .5f },
                "schrot" => new Art { knall = 3800, druck = .0027f, mitte = 330, koerper = .060f, bass = 68, bassStark = .95f, fahne = 1.25f, laut = .96f },
                "sniper" => new Art { knall = 6500, druck = .0024f, mitte = 420, koerper = .055f, bass = 62, bassStark = .9f, fahne = 1.9f, peitsche = 1, laut = 1 },
                "mp" => new Art { knall = 7600, druck = .0010f, mitte = 900, koerper = .024f, bass = 135, bassStark = .5f, fahne = .6f, peitsche = .1f, laut = .66f, blech1 = .022f, blech2 = .046f, blechHz = 3100, blech = .5f },
                "mg" => new Art { knall = 5600, druck = .0020f, mitte = 470, koerper = .042f, bass = 80, bassStark = .8f, fahne = 1.1f, peitsche = .7f, laut = .86f, blech1 = .030f, blech2 = .062f, blechHz = 2100, blech = .55f },
                "dmr" => new Art { knall = 6200, druck = .0021f, mitte = 480, koerper = .048f, bass = 74, bassStark = .8f, fahne = 1.5f, peitsche = .9f, laut = .92f, blech1 = .032f, blech2 = .070f, blechHz = 2400, blech = .4f },
                "rakete" => new Art { knall = 2600, druck = .0050f, mitte = 260, koerper = .160f, bass = 52, bassStark = .7f, fahne = 1.4f, laut = .9f },
                _ => new Art { knall = 6800, druck = .0015f, mitte = 620, koerper = .036f, bass = 98, bassStark = .7f, fahne = 1.0f, peitsche = .8f, laut = .82f, blech1 = .026f, blech2 = .056f, blechHz = 2700, blech = .42f },
            };

        /// Lautstärke des Schusses beim Abspielen (1 = Scharfschütze)
        public static float Laut(string art) => A(art).laut;

        readonly Random z;
        float[] l,
            r;
        int n;

        public SchussKlang(int saat) => z = new Random(saat);

        float W() => (float)z.NextDouble() * 2 - 1;

        float U(float a, float b) => a + (float)z.NextDouble() * (b - a);

        static float E(float x) => (float)Math.Exp(x);

        static float S(double x) => (float)Math.Sin(x);

        static float Tief(float hz) => 1 - E(-6.2832f * Math.Min(hz, RATE * .4f) / RATE);

        void Neu(float sek)
        {
            n = (int)(sek * RATE);
            l = new float[n];
            r = new float[n];
        }

        /// Schuss, nah am Ohr. strasse 0 = trocken … 1 = enge Straße mit Fassaden.
        /// Aufbau wie in echt: Überschallknall (nur schnelle Geschosse), Druckwelle der Mündung, turbulentes Gas, tiefer Stoß,
        /// Verschluss, danach die Häuser. Der Hall entsteht aus dem Schuss selbst, darum klingt er nach Straße und nicht nach Rauschen
        public float[] Schuss(string art, bool leise = false, float strasse = 1)
        {
            var a = A(art);
            float hall = leise ? .35f : a.fahne * U(.93f, 1.07f), v = U(.94f, 1.06f);
            Neu(.22f + hall);
            int kern = Math.Min(n, (int)((.12f + a.koerper * 5) * RATE));
            var q = new float[kern];
            float lp1 = 0, lp2 = 0, b1 = 0, b2 = 0, d1 = 0, d2 = 0, ph = U(-.3f, .3f), m1 = 0, m2 = 0, brodel = 1, brodelZiel = 1;
            float T = a.druck * v, mc = 2 * .9955f * (float)Math.Cos(6.2832f * a.blechHz * v / RATE);
            float f1 = 2 * S(3.1416 * a.mitte * v / RATE), f2 = 2 * S(3.1416 * a.mitte * 2.7f * v / RATE);
            for (int i = 0; i < kern; i++)
            {
                float t = i / (float)RATE, w = W();
                // Gas brodelt: Das Rauschen flackert alle 2 ms, sonst zischt es wie ein Ventil
                if (i % 96 == 0) brodelZiel = U(.45f, 1.5f);
                brodel += (brodelZiel - brodel) * .03f;
                float grenze = Tief((leise ? 1500 : a.knall) * E(-t / (leise ? .02f : .012f)) + (leise ? 420 : 900) * E(-t / (a.koerper * 2)) + 160);
                lp1 += (w - lp1) * grenze;
                lp2 += (lp1 - lp2) * grenze;
                // Körper: zwei breite Bänder
                float h1 = w - b1 - b2 * .9f;
                b2 += f1 * h1;
                b1 += f1 * b2;
                float h2 = w - d1 - d2 * 1.1f;
                d2 += f2 * h2;
                d1 += f2 * d2;
                float leib = (b2 * .9f + d2 * .55f * E(-t / (a.koerper * .5f))) * brodel * E(-t / a.koerper);
                float x;
                if (leise) x = lp2 * 2.6f * E(-t / .022f) * Math.Min(1, t * 900) + leib * .35f * Math.Min(1, t * 500);
                else
                {
                    float welle = (1 - t / T) * E(-1.1f * t / T) * Math.Min(1, t * 24000); // erst Überdruck, dann Sog
                    x = welle * 1.9f + lp2 * 2.4f * brodel * E(-t / (.007f + a.koerper * .28f)) + leib * 1.5f;
                    x += w * .8f * E(-t / .0009f);
                    if (a.peitsche > 0) // Doppelknick der Kopfwelle, 0,4 ms lang
                        x += a.peitsche * (t < .0002f ? 1.5f : t < .0004f ? -1.5f : 0);
                }
                ph += 6.2832f * a.bass * v * (1 + 1.1f * E(-t / .012f)) / RATE;
                x += S(ph) * a.bassStark * (leise ? .16f : 1) * E(-t / (leise ? .018f : .018f + a.koerper * .45f)) * Math.Min(1, t * 700);
                x = (float)Math.Tanh(x * (leise ? .9f : 1.5f)) * E(-Math.Max(0, t - kern / (float)RATE + .03f) * 120);
                if (a.blech > 0) // Verschluss hinten und vorn: schwingendes Blech
                {
                    float e = 0;
                    if (t >= a.blech1 && t < a.blech1 + .0035f) e += w * (1 - (t - a.blech1) / .0035f);
                    if (t >= a.blech2 && t < a.blech2 + .0035f) e += w * .75f * (1 - (t - a.blech2) / .0035f);
                    float y = e * .16f + mc * m1 - .9955f * .9955f * m2;
                    m2 = m1;
                    m1 = y;
                    x += (y * .12f + e * .32f) * a.blech * (leise ? .5f : .45f);
                }
                q[i] = x;
                l[i] = r[i] = x;
            }
            if (strasse > 0) Hall(q, hall, strasse * (leise ? .16f : .42f), .6f);
            // Reine Tiefe trägt nichts zur Wucht bei, kostet aber Aussteuerung
            Ohne(l, 32);
            Ohne(r, 32);
            return Fertig(leise ? -17 : Lautheit.SCHUSS + 1, .08f, .9f);
        }

        /// Hochpass erster Ordnung, an Ort und Stelle
        static void Ohne(float[] x, float hz)
        {
            float k = Tief(hz), t = 0;
            for (int i = 0; i < x.Length; i++)
            {
                t += (x[i] - t) * k;
                x[i] -= t;
            }
        }

        /// Nachhall durch Faltung: Der trockene Klang kehrt tausendfach zurück, erst als einzelne Schläge der Fassaden (Straße etwa
        /// 14 m breit), dann immer dichter, leiser und dumpfer. sek = bis −60 dB, fern 0…1 = Anteil einzelner lauter Echos
        void Hall(float[] trocken, float sek, float staerke, float fern)
        {
            int m = Math.Min(trocken.Length, (int)(.075f * RATE));
            float[] grenzen = { 6500, 3000, 1500, 750 };
            var farbe = new float[4][];
            for (int k = 0; k < 4; k++)
            {
                var f = farbe[k] = new float[m];
                float lp = 0, lp2 = 0, c = Tief(grenzen[k]);
                for (int i = 0; i < m; i++)
                {
                    lp += (trocken[i] * Math.Min(1, (m - i) / 600f) - lp) * c;
                    lp2 += (lp - lp2) * c;
                    f[i] = lp2;
                }
                Ohne(f, 230); // der tiefe Stoß selbst hallt kaum, sonst dröhnt jede Straße wie eine Trommel
                Ohne(f, 230);
                Ohne(f, 150);
            }
            void Zurueck(float[] ziel, float t, float laut)
            {
                // Je später, desto dunkler, mit Zufall gemischt, damit keine Stufe entsteht
                int k = Math.Max(0, Math.Min(3, (int)(t / sek * 4.5f + U(-.2f, .9f)))), o = (int)(t * RATE), e = Math.Min(m, n - o);
                var f = farbe[k];
                for (int i = 0; i < e; i++) ziel[o + i] += f[i] * laut;
            }
            for (int k = 0; k < 7; k++)
            {
                float t = .036f + k * .043f + U(-.007f, .007f), g = staerke * fern * 1.5f * E(-6.9f * t / sek * .8f), seite = k % 2 == 0 ? .85f : .3f;
                if (t > sek) break;
                for (int s = 0; s < 5; s++) // eine Fassade wirft nicht glatt zurück
                {
                    float d = t + s * U(.0006f, .0028f), p = g * (s == 0 ? 1 : U(-.6f, .6f));
                    Zurueck(l, d, p * seite);
                    Zurueck(r, d + .0004f, p * (1.15f - seite));
                }
            }
            for (float t = .010f; t < sek; t += U(.0003f, .0013f))
            {
                float g = staerke * .30f * E(-6.9f * t / sek) * Math.Min(1, t * 22) * U(.6f, 1.2f);
                Zurueck(l, t, z.Next(2) == 0 ? g : -g);
                Zurueck(r, t + U(0, .0009f), z.Next(2) == 0 ? g : -g);
            }
        }

        // ---------- Harter Schuss (WaffenKlang.hart): Knall, Straße und Raum getrennt, damit drinnen und draußen verschieden klingen ----------
        /// Trockener Kern: Kopfwelle, Druckwelle, Gas, kurzer Körper. Der tiefe Stoß kommt erst nach der Verzerrung dazu, sonst frisst er den Knall
        float[] Kern(in Art a, float v)
        {
            var q = new float[(int)((.05f + a.koerper * 4) * RATE)];
            float lp1 = 0, lp2 = 0, b1 = 0, b2 = 0, d1 = 0, d2 = 0, hp = 0, ph = 0, m1 = 0, m2 = 0, brodel = 1, brodelZiel = 1, T = a.druck * v;
            float f1 = 2 * S(3.1416 * a.mitte * v / RATE), f2 = 2 * S(3.1416 * a.mitte * 2.7f * v / RATE), mc = 2 * .9955f * (float)Math.Cos(6.2832f * a.blechHz * v / RATE);
            for (int i = 0; i < q.Length; i++)
            {
                float t = i / (float)RATE, w = W();
                if (i % 96 == 0) brodelZiel = U(.45f, 1.5f);
                brodel += (brodelZiel - brodel) * .03f;
                float grenze = Tief(a.knall * 1.3f * E(-t / .007f) + 1000 * E(-t / (a.koerper * 1.4f)) + 140);
                lp1 += (w - lp1) * grenze;
                lp2 += (lp1 - lp2) * grenze;
                float h1 = w - b1 - b2 * .9f;
                b2 += f1 * h1;
                b1 += f1 * b2;
                float h2 = w - d1 - d2 * 1.1f;
                d2 += f2 * h2;
                d1 += f2 * d2;
                hp += (w - hp) * .35f;
                float x = (1 - t / T) * E(-1.1f * t / T) * Math.Min(1, t * 32000) * 2.4f;
                x += (w - hp) * (2.3f * E(-t / .0013f) + .13f * brodel * E(-t / (a.koerper * .25f))) + lp2 * 2.9f * brodel * E(-t / (.005f + a.koerper * .20f));
                x += (b2 * 1.25f + d2 * .8f * E(-t / (a.koerper * .4f))) * brodel * E(-t / (a.koerper * .62f));
                if (a.peitsche > 0) x += a.peitsche * (t < .0002f ? 1.6f : t < .0004f ? -1.6f : 0);
                x = (float)Math.Tanh(x * 1.8f);
                ph += 6.2832f * a.bass * v * (.72f + 1.2f * E(-t / .014f)) / RATE;
                x = x * .86f + S(ph) * a.bassStark * .52f * E(-t / (.018f + a.koerper * .5f)) * Math.Min(1, t * 900);
                if (a.blech > 0)
                {
                    float e = 0;
                    if (t >= a.blech1 && t < a.blech1 + .0035f) e += w * (1 - (t - a.blech1) / .0035f);
                    if (t >= a.blech2 && t < a.blech2 + .0035f) e += w * .75f * (1 - (t - a.blech2) / .0035f);
                    float y = e * .16f + mc * m1 - .9955f * .9955f * m2;
                    m2 = m1;
                    m1 = y;
                    x += (y * .12f + e * .32f) * a.blech * .28f;
                }
                q[i] = x * Math.Min(1, (q.Length - i) / (.03f * RATE));
            }
            return q;
        }

        /// Eigener Schuss ohne Umgebung: kurz, hart, mit Druck. Draußen kommt Nachhall dazu, drinnen spielt Innen
        public float[] Hart(string art)
        {
            var q = Kern(A(art), U(.95f, 1.05f));
            Neu(q.Length / (float)RATE + .02f);
            float bl = 0, br = 0, c = Tief(1900);
            int boden = (int)(U(.0078f, .0090f) * RATE); // der Boden wirft den Knall dumpfer zurück
            for (int i = 0; i < n; i++)
            {
                float x = i < q.Length ? q[i] : 0;
                bl += ((i >= boden && i - boden < q.Length ? q[i - boden] : 0) - bl) * c;
                br += ((i >= boden + 14 && i - boden - 14 < q.Length ? q[i - boden - 14] : 0) - br) * c;
                l[i] = x + bl * .26f;
                r[i] = x + br * .26f;
            }
            Ohne(l, 32);
            Ohne(r, 32);
            return Fertig(Lautheit.SCHUSS + 1, .012f, .94f);
        }

        /// Langer Nachhall zwischen den Häusern, ohne den Knall selbst: dichter Hall, dann einzelne Rückwürfe aus Querstraßen
        public float[] Nachhall(string art)
        {
            var a = A(art);
            var q = Kern(a, U(.95f, 1.05f));
            float sek = 2.3f + a.fahne * .8f;
            Neu(sek);
            Hall(q, sek, .8f, .8f);
            // Querstraßen und Hausecken weiter weg: weich, dumpf, immer seltener
            int m = Math.Min(q.Length, (int)(.09f * RATE));
            var f = new float[m];
            float lp = 0, lp2 = 0, c = Tief(900);
            for (int i = 0; i < m; i++)
            {
                lp += (q[i] * Math.Min(1, (m - i) / 900f) - lp) * c;
                lp2 += (lp - lp2) * c;
                f[i] = lp2;
            }
            Ohne(f, 140);
            Ohne(f, 140);
            for (float t = U(.24f, .32f); t < sek * .7f; t += U(.15f, .30f))
            {
                float g = 1.15f * E(-3.6f * t / sek), seite = U(.25f, .8f);
                for (int k = 0; k < 9; k++)
                {
                    int o = (int)((t + k * U(.002f, .006f)) * RATE);
                    float p = g * U(.35f, 1) * (z.Next(2) == 0 ? 1 : -1) * (1 - k * .09f);
                    for (int i = 0; i < m && o + i + 20 < n; i++)
                    {
                        l[o + i] += f[i] * p * seite;
                        r[o + i + 20] += f[i] * p * (1 - seite);
                    }
                }
            }
            return Fertig(-16, .8f, .8f);
        }

        /// Eigener Schuss in einem kleinen Raum mit harten Wänden: Rückwürfe ab 3 ms, nach einer halben Sekunde ist alles weg.
        /// Der Druck steht kurz im Zimmer. Fertig gemischt, sonst übersteuern Knall und Wände zusammen
        public float[] Innen(string art)
        {
            var a = A(art);
            var q = Kern(a, U(.95f, 1.05f));
            const float sek = .46f;
            Neu(sek + .12f);
            int m = Math.Min(q.Length, (int)(.06f * RATE));
            float[] grenzen = { 7000, 3600, 1700 };
            var farbe = new float[3][];
            for (int k = 0; k < 3; k++)
            {
                var f = farbe[k] = new float[m];
                float lp = 0, c = Tief(grenzen[k]);
                for (int i = 0; i < m; i++) f[i] = lp += (q[i] * Math.Min(1, (m - i) / 700f) - lp) * c;
                Ohne(f, 120);
                Ohne(f, 90);
            }
            void Wand(float[] ziel, float t, float g)
            {
                var f = farbe[t < .04f ? 0 : t < .14f ? 1 : 2];
                for (int i = 0, o = (int)(t * RATE); i < m && o + i < n; i++) ziel[o + i] += f[i] * g;
            }
            for (int i = 0; i < q.Length && i < n; i++) l[i] = r[i] = q[i];
            for (int k = 0; k < 6; k++) // sechs Flächen: Wände, Decke, Boden
            {
                float t = .0032f + k * .0026f + U(0, .0012f), g = .62f * E(-k * .22f);
                Wand(l, t, g * (k % 2 == 0 ? 1 : .55f));
                Wand(r, t + .0004f, g * (k % 2 == 0 ? .55f : 1));
            }
            for (float t = .014f; t < sek; t += U(.0004f, .0016f) * (1 + t * 2))
            {
                float g = .30f * E(-6.9f * t / sek) * U(.5f, 1.2f);
                Wand(l, t, z.Next(2) == 0 ? g : -g);
                Wand(r, t + U(0, .0012f), z.Next(2) == 0 ? g : -g);
            }
            // Druck im Raum: zwei tiefe Eigentöne des Zimmers, schnell gedämpft
            float p1 = 0, p2 = 0, h1 = U(52, 60), h2 = U(83, 96);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)RATE, an = Math.Min(1, t * 120) * a.bassStark * .34f;
                p1 += 6.2832f * h1 / RATE;
                p2 += 6.2832f * h2 / RATE;
                l[i] += (S(p1) * E(-t / .085f) + S(p2) * .6f * E(-t / .06f)) * an;
                r[i] += (S(p1) * E(-t / .085f) + S(p2 + .7f) * .6f * E(-t / .06f) - .6f * S(.7) * E(-t / .004f)) * an;
            }
            Ohne(l, 32);
            Ohne(r, 32);
            return Fertig(Lautheit.SCHUSS + 1.5f, .08f, .94f);
        }

        /// Eine Kugel trifft einen Menschen, gehört aus der Nähe. Kein Trefferton aus einem Spiel: dumpf, kurz, schwer
        public float[] Trifft(bool kopf)
        {
            Neu(.34f);
            float p = U(.9f, 1.1f);
            if (kopf)
            {
                Rausch(0, .009f, 2300 * p, 1.1f, 1.1f, .7f, .0003f);
                Rausch(.001f, .045f, 780 * p, 1.5f, 1.1f, .6f, .0008f);
                Ton(0, 205 * p, 92, .07f, .75f);
                Rausch(.02f, .11f, 1500, .7f, .16f, .5f, .012f);
            }
            else
            {
                Rausch(0, .012f, 1300 * p, .9f, .7f, .7f, .0006f);
                Rausch(0, .06f, 430 * p, 1, 1.2f, .6f, .001f);
                Ton(0, 128 * p, 58, .10f, .95f);
                Rausch(.018f, .13f, 950, .7f, .16f, .6f, .02f); // Stoff
            }
            Raum(.05f, .2f);
            Ohne(l, 45);
            Ohne(r, 45);
            return Fertig(-17, .05f, .9f);
        }

        /// Leichtes Ohrenpfeifen, Schleife von 2 s: ganze Schwingungen, darum ohne Naht
        public float[] Ohr()
        {
            Neu(2);
            for (int i = 0; i < n; i++)
            {
                double t = i * 6.283185307179586 / RATE;
                float a = .5f + .12f * (float)Math.Sin(t * 1.5);
                l[i] = a * (float)(Math.Sin(t * 5230) + .35 * Math.Sin(t * 5233.5) + .22 * Math.Sin(t * 7411));
                r[i] = a * (float)(Math.Sin(t * 5231.5 + 1) + .35 * Math.Sin(t * 5228) + .18 * Math.Sin(t * 7408.5));
            }
            var x = new float[n * 2];
            for (int i = 0; i < n; i++) (x[i * 2], x[i * 2 + 1]) = (l[i], r[i]);
            l = r = null;
            return Lautheit.Bringe(x, 2, RATE, -22);
        }

        /// Schuss aus der Ferne: Luft und Häuser haben die Höhen geschluckt, es bleibt ein trockener Schlag und viel Nachhall
        public float[] Fern(string art)
        {
            var a = A(art);
            float hall = .9f + a.fahne * .75f;
            Neu(hall + .2f);
            var q = new float[(int)(.16f * RATE)];
            float lp = 0, lp2 = 0, ph = 0, ton = U(.93f, 1.07f);
            for (int i = 0; i < q.Length; i++)
            {
                float t = i / (float)RATE, c = Tief((1700 * E(-t / .03f) + 420) * ton);
                lp += (W() - lp) * c;
                lp2 += (lp - lp2) * c;
                ph += 6.2832f * a.bass * ton * (.9f + .7f * E(-t / .02f)) / RATE;
                float x = lp2 * 3.4f * E(-t / (.018f + a.koerper * .5f)) + S(ph) * .55f * a.bassStark * E(-t / .035f);
                x = (float)Math.Tanh(x * Math.Min(1, t * 700) * 1.5f) * Math.Min(1, (q.Length - i) / 1200f);
                q[i] = x;
                l[i] += x * .8f;
                r[i] += x * .8f;
            }
            Hall(q, hall, .95f, .75f);
            Ohne(l, 40);
            Ohne(r, 40);
            return Fertig(-14, .2f);
        }

        /// Explosion: harter Schlag, Feuerball, der grollend verbrennt, Echo der Straße, dann rieseln Trümmer
        public float[] Explosion()
        {
            Neu(3.4f);
            var q = new float[(int)(.5f * RATE)];
            float lp = 0, lp2 = 0, ph = 0, gl = 0, gr = 0, gl2 = 0, gr2 = 0, hzWackel = 0, roll = 1, rollZiel = 1, T = U(.007f, .010f), tief = U(.9f, 1.1f);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)RATE, w = W(), x = 0;
                if (t < .5f)
                {
                    float c = Tief(8000 * E(-t / .022f) + 1400 * E(-t / .12f) + 160);
                    lp += (w - lp) * c;
                    lp2 += (lp - lp2) * c;
                    x = (1 - t / T) * E(-1.1f * t / T) * 2.4f * Math.Min(1, t * 9000) + w * .9f * E(-t / .0018f) + lp2 * 4.4f * E(-t / .085f);
                }
                // Der Bass schwankt in der Tonhöhe, damit er wie Erde bebt und nicht wie eine Trommel klingt
                if (i % 1200 == 0) hzWackel = U(-9, 9);
                ph += 6.2832f * (31 + 52 * E(-t / .05f) + hzWackel * Math.Min(1, t * 8)) * tief / RATE;
                x += S(ph) * .85f * E(-t / .16f) * Math.Min(1, t * 500);
                x = (float)Math.Tanh(x * 1.7f) * .9f;
                if (i < q.Length) q[i] = x * Math.Min(1, (q.Length - i) / 3000f);
                // Feuerball: Grollen links und rechts verschieden
                if (i % 1900 == 0) rollZiel = U(.35f, 1.5f);
                roll += (rollZiel - roll) * .0009f;
                float g = Tief(1300 * E(-t / .28f) + 190 * E(-t / 1.6f) + 60), h = 6 * roll * Math.Min(1, t * 26) * E(-t / .55f);
                gl += (W() - gl) * g;
                gl2 += (gl - gl2) * g;
                gr += (W() - gr) * g;
                gr2 += (gr - gr2) * g;
                l[i] += x + gl2 * h;
                r[i] += x + gr2 * h;
            }
            Hall(q, 2.6f, .34f, .7f);
            Ohne(l, 28);
            Ohne(r, 28);
            for (int k = 0; k < 60; k++) // Trümmer rieseln: erst dicht und schwer, dann einzeln und leicht
            {
                float t = .22f + 2.3f * (float)Math.Pow(z.NextDouble(), 1.7), schwer = U(0, 1) * (1 - t / 3);
                Klick(t, 3600 - 2700 * schwer + U(-300, 300), U(.02f, .09f) + .16f * schwer * schwer, 1.6f, U(-.9f, .9f));
            }
            return Fertig(Lautheit.SCHUSS + 2, .4f);
        }

        // ---------- Bausteine für kleine Geräusche ----------
        void Rausch(float ab, float dauer, float hz, float guete, float laut, float zug = 1, float an = .002f, float seite = 0)
        {
            int o = (int)(ab * RATE),
                m = Math.Min((int)(dauer * RATE), n - o);
            float tief = 0,
                band = 0;
            for (int i = 0; i < m; i++)
            {
                float t = i / (float)RATE,
                    k = t / dauer,
                    f = 2 * S(3.1416 * Math.Min(hz * (float)Math.Pow(zug, k), RATE / 6f) / RATE);
                float hoch = W() - tief - band / guete;
                band += f * hoch;
                tief += f * band;
                float x = band * laut * Math.Min(1, t / an) * E(-k * 5);
                l[o + i] += x * Math.Min(1, 1 - seite);
                r[o + i] += x * Math.Min(1, 1 + seite);
            }
        }

        void Ton(float ab, float f0, float f1, float dauer, float laut, bool kantig = false, float seite = 0)
        {
            int o = (int)(ab * RATE),
                m = Math.Min((int)(dauer * RATE), n - o);
            double p = 0;
            for (int i = 0; i < m; i++)
            {
                float k = i / (float)m;
                p += 6.28318 * f0 * Math.Pow(f1 / f0, k) / RATE;
                float x = S(p);
                if (kantig)
                    x = x > 0 ? .7f : -.7f;
                x *= laut * E(-k * 5) * Math.Min(1, i / 40f) * Math.Min(1, (m - i) / 60f);
                l[o + i] += x * Math.Min(1, 1 - seite);
                r[o + i] += x * Math.Min(1, 1 + seite);
            }
        }

        /// Metall auf Metall: Anschlag und drei schiefe Eigentöne, die schnell ausklingen. Kein Klick gleicht dem nächsten
        void Klick(float ab, float hz, float laut, float guete = 3, float seite = 0)
        {
            hz *= U(.95f, 1.05f);
            Rausch(ab, .022f, hz, guete, laut * 1.5f, .8f, .0004f, seite);
            Rausch(ab, .010f, hz * 2.1f, 1, laut * .7f, 1, .0003f, seite);
            foreach (var (f, d, g) in new[] { (.41f, .045f, .34f), (.77f, .034f, .26f), (1.37f, .026f, .20f) })
                Ton(ab, hz * f * U(.97f, 1.03f), hz * f * .985f, d, laut * g * U(.6f, 1.1f), false, seite);
        }
        /// Kurzer Raum um kleine Geräusche, sonst kleben sie trocken im Ohr
        void Raum(float staerke, float sek)
        {
            int m = Math.Min(n, (int)(.075f * RATE));
            // nur die lauteste Stelle hallt nach: spart Rechnung und reicht dem Ohr
            int ab = 0;
            float hoch = 0;
            for (int i = 0; i < n; i++) if (Math.Abs(l[i]) > hoch) { hoch = Math.Abs(l[i]); ab = i; }
            ab = Math.Max(0, ab - 200);
            var q = new float[m];
            for (int i = 0; i < m && ab + i < n; i++) q[i] = (l[ab + i] + r[ab + i]) * .5f;
            var (l0, r0, n0) = (l, r, n);
            l = new float[n];
            r = new float[n];
            Hall(q, sek, staerke, .3f);
            for (int i = 0; i < n0 - ab; i++)
            {
                l0[ab + i] += l[i];
                r0[ab + i] += r[i];
            }
            (l, r) = (l0, r0);
        }

        /// Griff, raus, rein, spannen, patrone, pumpe, kammer, leer, wechsel, huelse, magazin, wurf, prall, pfeif, abpraller, treffer, kopf, tot, messer
        public float[] Klein(string was, float k = 1)
        {
            Neu(
                was is "kammer" or "pumpe" or "huelse" or "einschub" ? .75f
                : was is "pfeif" or "abpraller" ? .5f
                : .4f
            );
            switch (was)
            {
                case "griff":
                    Rausch(0, .12f, 1300 * k, .8f, .25f, 1, .03f);
                    break;
                case "raus":
                    Klick(0, 1800 * k, .5f);
                    Rausch(.03f, .10f, 900 * k, 1, .5f, .6f);
                    Klick(.05f, 2700 * k, .2f);
                    break;
                case "rein":
                    Rausch(0, .07f, 1100 * k, 1, .35f, 1.5f, .03f);
                    Klick(.06f, 2400 * k, .62f);
                    Ton(.06f, 190 * k, 90 * k, .07f, .5f);
                    break;
                case "spannen":
                    Klick(0, 3400 * k, .5f);
                    Rausch(.02f, .06f, 1500 * k, 1.2f, .4f);
                    Klick(.09f, 1700 * k, .6f);
                    Ton(.09f, 260 * k, 140 * k, .05f, .3f);
                    break;
                case "patrone":
                    Klick(.05f, 2200, .5f);
                    Rausch(.09f, .07f, 1500, 1.5f, .4f);
                    Klick(.15f, 1500, .3f);
                    break;
                case "pumpe":
                    Rausch(0, .09f, 1100, 1.2f, .8f);
                    Klick(.09f, 1500, .5f);
                    Rausch(.19f, .08f, 1300, 1.2f, .6f, 1.4f);
                    Klick(.27f, 2000, .7f);
                    break;
                case "kammer":
                    Klick(.02f, 1500, .5f);
                    Rausch(.09f, .10f, 1700, 1.4f, .3f);
                    Klick(.20f, 1900, .4f);
                    Rausch(.32f, .08f, 1900, 1.4f, .3f, 1.3f);
                    Klick(.42f, 2600, .6f);
                    break;
                case "leer":
                    Klick(0, 3800, .5f);
                    break;
                case "wechsel":
                    Rausch(0, .15f, 1400, .8f, .3f, 1, .03f);
                    Klick(.12f, 2600, .3f);
                    break;
                case "huelse":
                    for (int i = 0; i < 4; i++)
                    {
                        float t = .02f + i * (.12f - i * .02f) + U(0, .02f),
                            f = U(4600, 6400) * k;
                        Ton(t, f, f * .97f, .07f, .4f / (1 + i));
                        Ton(t, f * 1.62f, f * 1.6f, .04f, .2f / (1 + i));
                    }
                    break;
                case "magazin":
                    Klick(0, 1300, .6f);
                    Ton(0, 240, 120, .06f, .4f);
                    Klick(.09f, 1900, .3f);
                    break;
                case "deckelauf": // MG: Riegel, dann klappt das Blech hoch
                    Klick(0, 2100, .6f);
                    Rausch(.03f, .12f, 1000, 1, .35f, 1.4f, .02f);
                    Klick(.15f, 1300, .4f);
                    Ton(.15f, 420, 330, .09f, .25f);
                    break;
                case "deckelzu":
                    Klick(0, 1200, .8f);
                    Ton(0, 210, 95, .09f, .6f);
                    Klick(.03f, 2500, .4f);
                    break;
                case "einschub": // Rakete gleitet ins Rohr und rastet ein
                    Rausch(0, .30f, 750, 1.6f, .55f, 1.7f, .05f);
                    Klick(.31f, 1100, .7f);
                    Ton(.31f, 170, 80, .10f, .6f);
                    Klick(.36f, 2300, .35f);
                    break;
                case "wurf":
                    Rausch(0, .22f, 700, .8f, .5f, 2.2f, .08f);
                    break;
                case "prall":
                    Ton(0, 1500, 1350, .06f, .4f);
                    Klick(0, 2600, .6f, 6);
                    break;
                case "pfeif":
                    Rausch(0, .012f, 5200, .7f, 1.2f, 1, .0005f);
                    Rausch(.004f, .20f, 3800, 5, .7f, .35f, .03f);
                    break;
                case "abpraller":
                {
                    float f = U(1700, 2900);
                    Ton(.01f, f, f * .45f, .38f, .35f);
                    Ton(.01f, f * 1.03f, f * .47f, .34f, .25f);
                    Klick(0, 3600, .6f);
                    break;
                }
                case "treffer":
                    Ton(0, 1600, 1200, .06f, .5f);
                    Rausch(0, .03f, 2600, 1, .3f);
                    break;
                case "kopf":
                    Ton(0, 2400, 1800, .06f, .5f);
                    Ton(.03f, 3200, 3000, .08f, .3f);
                    break;
                case "tot":
                    Ton(0, 900, 900, .08f, .4f);
                    Ton(.07f, 1350, 1350, .12f, .35f);
                    break;
                case "messer":
                    Rausch(0, .16f, 2200, 1.5f, .5f, .5f, .04f);
                    break;
            }
            if (was is not ("treffer" or "kopf" or "tot" or "pfeif" or "wurf" or "messer")) Raum(.10f, .28f);
            return Fertig(
                was switch
                {
                    "pfeif" or "abpraller" => -17,
                    "huelse" => -15,
                    "wurf" or "messer" or "griff" => -19,
                    _ => Lautheit.HAND + 5,
                },
                .02f
            );
        }

        /// Bröckchen, die nach dem Einschlag fallen: erst viele, dann einzelne
        void Riesel(int zahl, float von, float bis, float hzVon, float hzBis, float laut)
        {
            for (int i = 0; i < zahl; i++)
                Klick(von + (bis - von) * (float)Math.Pow(z.NextDouble(), 1.8), U(hzVon, hzBis), laut * U(.3f, 1), 1.4f, U(-.5f, .5f));
        }

        /// putz, ziegel, asphalt, metall, holz, glas, erde, mensch
        public float[] Einschlag(string grund)
        {
            Neu(.75f);
            float p = U(.85f, 1.15f), raum = .14f;
            switch (grund)
            {
                case "metall":
                {
                    Rausch(0, .012f, 5200 * p, .8f, 1.1f, 1, .0002f);
                    Ton(0, 330 * p, 250 * p, .06f, .5f);
                    // Blech schwingt in vielen schiefen Tönen, hohe klingen schneller aus
                    float grundton = 610 * p;
                    foreach (float f in new[] { 1, 1.58f, 2.24f, 2.92f, 3.7f, 4.46f, 5.9f, 7.3f })
                        Ton(0, grundton * f * U(.97f, 1.03f), grundton * f * .985f, .34f / (float)Math.Sqrt(f) * U(.7f, 1.2f), U(.10f, .30f));
                    break;
                }
                case "holz":
                    Rausch(0, .008f, 3200 * p, .8f, .8f, 1, .0002f);
                    Rausch(0, .05f, 900 * p, 1.6f, 1);
                    Ton(0, 210 * p, 160 * p, .07f, .6f);
                    Ton(0, 470 * p, 430 * p, .045f, .35f);
                    for (int i = 0; i < 5; i++) Rausch(U(.01f, .09f), .012f, U(1400, 3600), 1.5f, U(.15f, .45f)); // Splitter
                    raum = .10f;
                    break;
                case "glas":
                    Rausch(0, .02f, 6200 * p, .8f, 1, 1, .0002f);
                    Rausch(.004f, .09f, 7500, .7f, .35f, .8f);
                    for (int i = 0; i < 34; i++)
                    {
                        float t = .008f + .55f * (float)Math.Pow(z.NextDouble(), 2), f = U(2300, 8800);
                        Ton(t, f, f * .995f, U(.02f, .09f), U(.05f, .24f), false, U(-.6f, .6f));
                    }
                    break;
                case "erde":
                    Rausch(0, .07f, 420 * p, .7f, 1.2f, .7f);
                    Rausch(.004f, .12f, 1500 * p, .6f, .30f, .7f, .006f);
                    Ton(0, 105 * p, 60, .06f, .6f);
                    Riesel(9, .06f, .4f, 900, 2200, .07f);
                    raum = .05f;
                    break;
                case "mensch":
                    Rausch(0, .05f, 520 * p, .8f, 1.1f, .7f);
                    Rausch(0, .018f, 2100 * p, .8f, .45f);
                    Ton(0, 150 * p, 78, .065f, .7f);
                    Rausch(.012f, .07f, 1200, .7f, .18f, .6f, .01f); // Stoff
                    raum = .05f;
                    break;
                case "ziegel": // spröde: heller Schlag, viele klingende Scherben
                    Rausch(0, .010f, 5000 * p, .8f, 1.2f, 1, .0002f);
                    Rausch(0, .05f, 1900 * p, 1, .9f, .6f);
                    Ton(0, 980 * p, 900 * p, .03f, .35f);
                    Ton(0, 240 * p, 130, .04f, .45f);
                    Riesel(16, .05f, .6f, 2300, 5200, .16f);
                    break;
                case "asphalt": // hart und dumpf, kurzer Splitt
                    Rausch(0, .008f, 3600 * p, .8f, 1.1f, 1, .0002f);
                    Rausch(0, .06f, 850 * p, .8f, 1.1f, .6f);
                    Ton(0, 165 * p, 80, .05f, .6f);
                    Riesel(8, .04f, .32f, 1500, 3400, .13f);
                    break;
                default: // Putz: weicher Schlag, Staub, bröselt lange
                    Rausch(0, .012f, 2600 * p, .8f, 1, 1, .0002f);
                    Rausch(0, .08f, 1200 * p, .7f, .9f, .5f);
                    Rausch(.01f, .22f, 3800, .6f, .13f, .7f, .02f);
                    Ton(0, 190 * p, 90, .05f, .4f);
                    Riesel(13, .07f, .65f, 1300, 3000, .10f);
                    break;
            }
            Raum(raum, .45f);
            return Fertig(-16, .05f);
        }

        /// Ausblenden und auf die gemeinsame Lautheit bringen (LUFS, siehe Lautheit)
        float[] Fertig(float ziel, float aus, float spitze = .95f)
        {
            var x = new float[n * 2];
            float e = aus * RATE;
            for (int i = 0; i < n; i++)
            {
                float a = Math.Min(1, (n - 1 - i) / e);
                x[i * 2] = l[i] * a;
                x[i * 2 + 1] = r[i] * a;
            }
            l = r = null;
            return Lautheit.Bringe(x, 2, RATE, ziel, spitze);
        }
    }
}
