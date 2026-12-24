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
            public float knall,
                bauch,
                fahne,
                laut,
                blech1,
                blech2,
                blechHz,
                blech;
            public bool gross;
        }

        static Art A(string art) =>
            art switch
            {
                "pistole" => new Art
                {
                    knall = 2600,
                    bauch = 150,
                    fahne = .35f,
                    laut = .72f,
                    blech1 = .030f,
                    blech2 = .058f,
                    blechHz = 3400,
                    blech = .5f,
                },
                "schrot" => new Art
                {
                    knall = 1300,
                    bauch = 70,
                    fahne = .7f,
                    laut = .98f,
                    gross = true,
                },
                "sniper" => new Art
                {
                    knall = 1800,
                    bauch = 60,
                    fahne = 1.1f,
                    laut = 1,
                    gross = true,
                },
                "mp" => new Art
                {
                    knall = 2900,
                    bauch = 140,
                    fahne = .28f,
                    laut = .64f,
                    blech1 = .022f,
                    blech2 = .046f,
                    blechHz = 3100,
                    blech = .5f,
                },
                "mg" => new Art
                {
                    knall = 1650,
                    bauch = 82,
                    fahne = .6f,
                    laut = .86f,
                    blech1 = .030f,
                    blech2 = .062f,
                    blechHz = 2100,
                    blech = .55f,
                },
                "dmr" => new Art
                {
                    knall = 1950,
                    bauch = 78,
                    fahne = .85f,
                    laut = .92f,
                    blech1 = .032f,
                    blech2 = .070f,
                    blechHz = 2400,
                    blech = .4f,
                    gross = true,
                },
                "rakete" => new Art
                {
                    knall = 700,
                    bauch = 50,
                    fahne = .9f,
                    laut = .9f,
                    gross = true,
                },
                _ => new Art
                {
                    knall = 2100,
                    bauch = 110,
                    fahne = .5f,
                    laut = .8f,
                    blech1 = .026f,
                    blech2 = .056f,
                    blechHz = 2700,
                    blech = .42f,
                },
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

        /// Schuss, nah am Ohr. strasse 0 = trocken … 1 = enge Straße mit Fassaden
        public float[] Schuss(string art, bool leise = false, float strasse = 1)
        {
            var a = A(art);
            Neu(leise ? .45f : .9f + a.fahne * 1.1f);
            int kern = (int)((leise ? .30f : .34f + a.fahne * .5f) * RATE);
            float v = U(.95f, 1.05f),
                g = a.gross ? 1 : 0;
            float lp1 = 0,
                lp2 = 0,
                ph = 0,
                ps = 0,
                fl = 0,
                fr = 0,
                m1 = 0,
                m2 = 0;
            float tDruck = (a.gross ? .036f : .019f) * v,
                tSchlag = a.gross ? .06f : .034f,
                drang = leise ? 1.4f
                : a.gross ? 2.6f
                : 2.1f;
            float mc = 2 * .9965f * (float)Math.Cos(6.2832f * a.blechHz * v / RATE);
            for (int i = 0; i < Math.Min(kern, n); i++)
            {
                float t = i / (float)RATE,
                    w = W(),
                    f = leise ? 1500 * E(-t / .03f) + 260 : a.knall * 3.2f * E(-t / (.014f + g * .01f)) + 240 - g * 60,
                    k = Tief(f);
                lp1 += (w - lp1) * k;
                lp2 += (lp1 - lp2) * k;
                float x = lp2 * (leise ? 1.1f : 2.6f) * E(-t / tDruck) * Math.Min(1, t * 6000); // Druckwelle
                if (!leise)
                {
                    x +=
                        w * .9f * E(-t / .0011f)
                        + (
                            t < .0007f ? 1.4f
                            : t < .0016f ? -1.1f
                            : 0
                        ); // Überschallknall
                    ph += 6.2832f * (a.bauch * .5f + a.bauch * 2.1f * E(-t / .022f)) / RATE;
                    x += S(ph) * 1.25f * E(-t / tSchlag) * Math.Min(1, t * 900); // Schlag
                    ps += 6.2832f * (44 + 40 * E(-t / .05f)) / RATE;
                    x += S(ps) * (.32f + g * .28f) * E(-t / (.055f + g * .035f)) * Math.Min(1, t * 200); // Bauch
                }
                x = (float)Math.Tanh(x * drang) * (leise ? .5f : .86f);
                if (a.blech > 0) // Verschluss hinten und vorn: schwingendes Blech
                {
                    float e = 0;
                    if (t >= a.blech1 && t < a.blech1 + .0035f)
                        e += w * (1 - (t - a.blech1) / .0035f);
                    if (t >= a.blech2 && t < a.blech2 + .0035f)
                        e += w * .75f * (1 - (t - a.blech2) / .0035f);
                    float y = e * .16f + mc * m1 - .9965f * .9965f * m2;
                    m2 = m1;
                    m1 = y;
                    x += (y * .12f + e * .35f) * a.blech * (leise ? 1.2f : .55f);
                }
                float q = Tief(300 + 1500 * E(-t / .09f)),
                    h = leise ? 0 : .42f * Math.Min(1, t * 45) * E(-t / (a.fahne * .24f));
                fl += (W() - fl) * q;
                fr += (W() - fr) * q;
                l[i] += x + fl * h;
                r[i] += x + fr * h;
            }
            if (!leise && strasse > 0)
                Strasse(strasse, 1);
            return Fertig(.95f, .05f);
        }

        /// Rückwürfe der Häuser (Straße etwa 14 m breit) und dichter werdender Hall, beides wird mit der Zeit dumpfer
        void Strasse(float staerke, float fern)
        {
            var q = new float[n];
            for (int i = 0; i < n; i++)
                q[i] = (l[i] + r[i]) * .5f;
            for (int k = 0; k < 9; k++)
            {
                float sek = .038f + k * .043f + U(-.008f, .008f),
                    pegel = staerke * .5f * E(-k * .27f),
                    seite = k % 2 == 0 ? .82f : .22f,
                    hz = 3600 / (1 + k * .5f),
                    c = Tief(hz),
                    lp = 0;
                int d = (int)(sek * RATE);
                for (int i = d; i < n; i++)
                {
                    lp += (q[i - d] - lp) * c;
                    l[i] += lp * pegel * seite;
                    r[i] += lp * pegel * (1 - seite);
                }
            }
            // Nachhall: Kammfilter links und rechts verschieden, dahinter Tiefpass
            int[] kamm = { 1687, 1931, 2293, 2647, 1777, 2081, 2411, 2767 };
            var puffer = new float[8][];
            var dumpf = new float[8];
            var st = new int[8];
            for (int k = 0; k < 8; k++)
                puffer[k] = new float[kamm[k]];
            float al = 0,
                ar = 0,
                weich = Tief(2600);
            for (int i = 0; i < n; i++)
            {
                float hl = 0,
                    hr = 0;
                for (int k = 0; k < 8; k++)
                {
                    var p = puffer[k];
                    float y = p[st[k]];
                    dumpf[k] += (y - dumpf[k]) * .42f;
                    p[st[k]] = q[i] * .25f + dumpf[k] * .80f;
                    if (++st[k] == kamm[k])
                        st[k] = 0;
                    if (k < 4)
                        hl += y;
                    else
                        hr += y;
                }
                float t = i / (float)RATE,
                    auf = Math.Min(1, t * 14) * staerke * .55f * fern;
                al += (hl - al) * weich;
                ar += (hr - ar) * weich;
                l[i] += al * auf;
                r[i] += ar * auf;
            }
        }

        /// Schuss aus der Ferne: dumpfer Schlag, breiter langer Nachhall
        public float[] Fern(string art)
        {
            var a = A(art);
            Neu(1.7f);
            float lp = 0,
                lp2 = 0,
                ph = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)RATE,
                    c = Tief(1300 * E(-t / .05f) + 260);
                lp += (W() - lp) * c;
                lp2 += (lp - lp2) * c;
                ph += 6.2832f * a.bauch * (.45f + .8f * E(-t / .05f)) / RATE;
                float x = (float)Math.Tanh((lp2 * 3 * E(-t / .05f) + S(ph) * .8f * E(-t / .08f)) * Math.Min(1, t * 400) * 1.6f);
                l[i] = r[i] = x;
            }
            Strasse(1.3f, 1.6f);
            return Fertig(.8f, .2f);
        }

        public float[] Explosion()
        {
            Neu(3.2f);
            float lp = 0,
                lp2 = 0,
                ph = 0,
                bl = 0,
                br = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)RATE,
                    w = W(),
                    c = Tief(5200 * E(-t / .045f) + 170);
                lp += (w - lp) * c;
                lp2 += (lp - lp2) * c;
                ph += 6.2832f * (26 + 70 * E(-t / .09f)) / RATE;
                float x = lp2 * 4.2f * E(-t / .16f) + S(ph) * 1.5f * E(-t / .34f) + w * 1.2f * E(-t / .0016f);
                x = (float)Math.Tanh(x * 2.2f * Math.Min(1, t * 5000)) * .9f;
                float q = Tief(900 * E(-t / .5f) + 120),
                    h = .8f * Math.Min(1, t * 9) * E(-t / .7f);
                bl += (W() - bl) * q;
                br += (W() - br) * q;
                l[i] = x + bl * h;
                r[i] = x + br * h;
            }
            Strasse(1, 1.5f);
            for (int k = 0; k < 26; k++)
                Klick(U(.35f, 1.9f), U(700, 3200), U(.02f, .09f), 2.5f, U(-.8f, .8f)); // Trümmer rieseln
            return Fertig(.98f, .4f);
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

        void Ton(float ab, float f0, float f1, float dauer, float laut, bool kantig = false)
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
                x *= laut * E(-k * 5) * Math.Min(1, i / 40f);
                l[o + i] += x;
                r[o + i] += x;
            }
        }

        void Klick(float ab, float hz, float laut, float guete = 3, float seite = 0)
        {
            Rausch(ab, .03f, hz, guete, laut * 1.6f, 1, .0004f, seite);
            Ton(ab, hz / 3, hz / 6, .03f, laut * .3f, true);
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
            return Fertig(.8f, .02f);
        }

        /// putz, ziegel, asphalt, metall, holz, glas, erde, mensch
        public float[] Einschlag(string grund)
        {
            Neu(.6f);
            float p = U(.85f, 1.15f);
            switch (grund)
            {
                case "metall":
                    Klick(0, 4600 * p, .9f, 8);
                    Ton(0, 2900 * p, 2700 * p, .16f, .4f);
                    Ton(0, 4370 * p, 4300 * p, .10f, .25f);
                    Ton(0, 760 * p, 700 * p, .09f, .3f);
                    break;
                case "holz":
                    Rausch(0, .06f, 900 * p, 2.2f, 1);
                    Ton(0, 170 * p, 85, .08f, .7f);
                    Klick(.01f, 2400 * p, .3f);
                    break;
                case "glas":
                    Klick(0, 6200 * p, .8f, 5);
                    for (int i = 0; i < 9; i++)
                        Ton(.01f + U(0, .32f), U(4200, 8200), U(4000, 7000), .05f, U(.08f, .3f));
                    break;
                case "erde":
                    Rausch(0, .10f, 420 * p, .7f, 1.2f);
                    Ton(0, 90, 45, .08f, .6f);
                    break;
                case "mensch":
                    Rausch(0, .08f, 420 * p, .8f, 1.2f);
                    Ton(0, 130 * p, 60, .09f, .9f);
                    Klick(0, 1500 * p, .25f);
                    break;
                default:
                    Klick(0, 2400 * p, .9f, 1.2f);
                    Rausch(0, .07f, 1500 * p, .8f, .9f, .5f);
                    Ton(0, 210 * p, 90, .05f, .4f);
                    for (int i = 0; i < 6; i++)
                        Klick(U(.08f, .45f), U(1800, 4200), U(.03f, .12f));
                    break;
            }
            return Fertig(.85f, .05f);
        }

        float[] Fertig(float spitze, float aus)
        {
            float m = 1e-6f;
            for (int i = 0; i < n; i++)
                m = Math.Max(m, Math.Max(Math.Abs(l[i]), Math.Abs(r[i])));
            var x = new float[n * 2];
            float k = spitze / m,
                e = aus * RATE;
            for (int i = 0; i < n; i++)
            {
                float a = k * Math.Min(1, (n - i) / e);
                x[i * 2] = l[i] * a;
                x[i * 2 + 1] = r[i] * a;
            }
            l = r = null;
            return x;
        }
    }
}
