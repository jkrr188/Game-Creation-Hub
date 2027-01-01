using System;
using Basis.Ton;

namespace Kampf
{
    /// Menschen im Häuserkampf: Flüstern, Gespräch, Flehen, eigener Atem, Ton im Ohr und das Handy eines Toten.
    /// Ein kleiner Sprecher (Kehlkopf oder Hauch durch vier wandernde Resonanzen des Mundraums) spricht Silben ohne Worte.
    /// Alles mono. Dauert einige Millisekunden je Sekunde Klang, im Spiel deshalb nebenher rechnen (Menschenklang.cs)
    public static partial class KlangBau
    {
        /// Stellgrößen eines Sprechers je 5 ms, dazwischen wird gleitend gemischt
        sealed class Spur
        {
            public const int TAKT = 200;
            public readonly int n;
            /// Tonhöhe, drei Resonanzen, Anteil Stimme, Hauch und Zischlaut (mit Höhe), 0…1 wie gebrochen die Stimme ist
            public readonly float[] hoehe, f1, f2, f3, stimm, hauch, zisch, zischHz, bruch;
            public Spur(float sekunden, float hz)
            {
                n = (int)(sekunden * TAKT) + 2;
                hoehe = Voll(hz); f1 = Voll(520); f2 = Voll(1450); f3 = Voll(2450); zischHz = Voll(4000);
                stimm = new float[n]; hauch = new float[n]; zisch = new float[n]; bruch = new float[n];
            }
            float[] Voll(float v) { var a = new float[n]; Array.Fill(a, v); return a; }
            public static void Setze(float[] a, float von, float bis, float wert) { for (int i = Math.Max(0, (int)(von * TAKT)); i < bis * TAKT && i < a.Length; i++) a[i] = wert; }
            /// Buckel mit weichen Flanken, der stärkere Wert gewinnt
            public static void Buckel(float[] a, float von, float dauer, float wert, float rein, float raus)
            {
                for (int i = Math.Max(0, (int)(von * TAKT)); i <= (von + dauer) * TAKT && i < a.Length; i++)
                {
                    float t = i / (float)TAKT - von, h = Math.Max(0, Math.Min(1, Math.Min(t / rein, (dauer - t) / raus)));
                    a[i] = Math.Max(a[i], wert * h * h * (3 - 2 * h));
                }
            }
            /// Hin und zurück geglättet, verschiebt also nichts in der Zeit
            public static void Glaette(float[] a, float sekunden)
            {
                float k = 1 - (float)Math.Exp(-1 / (sekunden * TAKT)), v = a[0];
                for (int i = 0; i < a.Length; i++) a[i] = v += (a[i] - v) * k;
                for (int i = a.Length - 1; i >= 0; i--) a[i] = v += (a[i] - v) * k;
            }
        }
        /// Resonanz mit Verstärkung 1 bei 0 Hz, darf sich im Lauf verstellen
        struct Hall
        {
            float a, b, c, y1, y2;
            public void Stelle(float hz, float breite, float rate)
            {
                float r = (float)Math.Exp(-Math.PI * breite / rate);
                c = -r * r;
                b = 2 * r * (float)Math.Cos(TAU * hz / rate);
                a = 1 - b - c;
            }
            public float Durch(float x)
            {
                float y = a * x + b * y1 + c * y2;
                y2 = y1;
                return y1 = y;
            }
        }
        /// Schnelles weißes Rauschen −1…1
        struct Rausch
        {
            uint s;
            public Rausch(Random z) => s = (uint)z.Next(1, int.MaxValue);
            public float Naechster() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (int)s * (1f / 2147483648f); }
        }

        static readonly (float, float, float)[] SELBSTLAUTE = { (730, 1250, 2500), (450, 1950, 2600), (320, 2100, 2850), (480, 920, 2400), (350, 860, 2250), (520, 1450, 2450), (520, 1450, 2450), (590, 1720, 2500) };

        /// Setzt eine Silbe: Mitlaut, dann Selbstlaut. ton = Anteil Stimme (0 = geflüstert). Gibt ihr Ende zurück
        static float Setze(Spur s, Random z, float t, float dauer, float laut, float ton, float hauch)
        {
            float vok = t;
            var (a, b, c) = SELBSTLAUTE[z.Next(SELBSTLAUTE.Length)];
            switch (z.Next(6))
            {
                case 0: // p t k: Verschluss, Knall, Hauch
                    float[] platz = { 1100, 3600, 1900 };
                    vok = t + .065f;
                    Spur.Setze(s.zischHz, t, vok, platz[z.Next(3)]);
                    Spur.Buckel(s.zisch, t + .04f, .022f, laut * .55f, .004f, .015f);
                    Spur.Buckel(s.hauch, t + .045f, .05f, laut * .5f, .01f, .03f);
                    break;
                case 1: // s sch ch f
                    vok = t + .075f;
                    Spur.Setze(s.zischHz, t - .02f, vok, new[] { 5200f, 2700, 3300, 4300 }[z.Next(4)]);
                    Spur.Buckel(s.zisch, t, .09f, laut * (ton > 0 ? .3f : .42f), .03f, .03f);
                    break;
                case 2: // m n l: fast zu, aber stimmhaft
                    vok = t + .055f;
                    Spur.Setze(s.f1, t, vok, 280);
                    Spur.Setze(s.f2, t, vok, 1150);
                    Spur.Buckel(s.stimm, t - .01f, .09f, laut * ton * .45f, .02f, .03f);
                    Spur.Buckel(s.hauch, t - .01f, .09f, laut * hauch * .3f, .02f, .03f);
                    break;
                case 3: // b d g w r: kurz enger
                    vok = t + .03f;
                    Spur.Setze(s.f1, t, vok, 300);
                    break;
                case 4: // h
                    vok = t + .04f;
                    Spur.Buckel(s.hauch, t, .08f, laut * .5f, .03f, .03f);
                    break;
            }
            float ende = Math.Max(t + dauer, vok + .07f);
            Spur.Setze(s.f1, vok, ende + .03f, a * (.94f + .12f * (float)z.NextDouble()));
            Spur.Setze(s.f2, vok, ende + .03f, b * (.94f + .12f * (float)z.NextDouble()));
            Spur.Setze(s.f3, vok, ende + .03f, c);
            if (ton > 0) Spur.Buckel(s.stimm, vok, ende - vok + .02f, laut * ton, .03f, .055f);
            Spur.Buckel(s.hauch, vok, ende - vok + .025f, laut * hauch, .025f, .06f);
            return ende;
        }
        /// Ein Atemzug durch den offenen Mund, in `stufen` Stößen (1 = glatt). Einatmen klingt heller
        static void Atemzug(Spur s, Random z, float t, float dauer, float laut, bool ein, int stufen = 1)
        {
            float heller = .95f + .1f * (float)z.NextDouble();
            Spur.Setze(s.f1, t, t + dauer, (ein ? 640 : 500) * heller);
            Spur.Setze(s.f2, t, t + dauer, (ein ? 1750 : 1250) * heller);
            Spur.Setze(s.f3, t, t + dauer, (ein ? 2800 : 2350) * heller);
            Spur.Buckel(s.hauch, t, dauer, laut * (stufen > 1 ? .22f : 1), ein ? dauer * .45f : dauer * .16f, ein ? dauer * .25f : dauer * .75f);
            for (int i = 0; i < stufen && stufen > 1; i++)
            {
                float l = dauer / stufen;
                Spur.Buckel(s.hauch, t + l * (i + .12f * R(z)), l * .95f, laut * (.7f + .3f * (float)z.NextDouble()) * (ein ? .65f + .35f * (i + 1) / stufen : 1 - .6f * i / stufen), l * .35f, l * .5f);
            }
        }

        /// Spricht die Spur bis `sekunden`. kopf = Größe des Mundraums (1 = Mann), spitz = wie hart die Stimmbänder schließen 0…1
        static float[] Sprecher(Spur s, float rate, Random z, float kopf, float spitz, float sekunden)
        {
            Spur.Glaette(s.f1, .014f); Spur.Glaette(s.f2, .016f); Spur.Glaette(s.f3, .02f);
            const int TEIL = 120; // Abtastwerte zwischen zwei Nachstellungen
            var d = new float[(int)(Math.Min(sekunden, (s.n - 1) / (float)Spur.TAKT) * rate)];
            var rausch = new Rausch(z);
            Hall h1 = default, h2 = default, h3 = default, h4 = default, hz = default, oben = default;
            h4.Stelle(3500 * kopf, 280, rate);
            oben.Stelle(5600 * kopf, 3600, rate); // Hauch zischt auch über den Resonanzen, sonst klingt er wie durchs Telefon
            float phase = 0, alt = 0, altZ = 0, schlag = 1, weit = 1, offen = .72f - .2f * spitz, auf = offen * .66f, zu = offen - auf;
            bool kurz = false;
            float vSt = 0, vHa = 0, vZi = 0, vHz = s.hoehe[0], hub = rate / (TAU * 900), zGleich = 1;
            for (int a = 0; a < d.Length; a += TEIL)
            {
                float p = Math.Min(s.n - 1.001f, a / rate * Spur.TAKT), m = p - (int)p;
                int i = (int)p;
                float W(float[] x) => x[i] + (x[i + 1] - x[i]) * m;
                float st = W(s.stimm), ha = W(s.hauch), zi = W(s.zisch), ho = W(s.hoehe), br = W(s.bruch), zh = s.zischHz[i];
                float still = st > .02f ? 1 : 1.7f; // ohne Stimme sind die Resonanzen breiter
                h1.Stelle(W(s.f1) * kopf, 85 * still, rate);
                h2.Stelle(W(s.f2) * kopf, 110 * still, rate);
                h3.Stelle(W(s.f3) * kopf, 170 * still, rate);
                hz.Stelle(zh, zh * .42f, rate);
                zGleich = 1.1f * 900 / zh * .42f;
                float dSt = (st - vSt) / TEIL, dHa = (ha - vHa) / TEIL, dZi = (zi - vZi) / TEIL, dHz = (ho - vHz) / TEIL;
                for (int k = a; k < a + TEIL && k < d.Length; k++)
                {
                    vSt += dSt; vHa += dHa; vZi += dZi; vHz += dHz;
                    float r = rausch.Naechster(), luft = 0;
                    if (vSt > .0005f)
                    {
                        phase += vHz * weit / rate;
                        if (phase >= 1)
                        {
                            phase -= 1;
                            kurz = !kurz;
                            weit = 1 + .012f * rausch.Naechster() * (1 + 3 * br);
                            schlag = (1 + .06f * rausch.Naechster()) * (kurz ? 1 - .55f * br : 1); // gebrochen: jeder zweite Schlag ist schwach
                        }
                        luft = phase < auf ? .5f - .5f * (float)Math.Cos(Math.PI * phase / auf) : phase < offen ? (float)Math.Cos(Math.PI * .5 * (phase - auf) / zu) : 0;
                        luft *= schlag;
                    }
                    float x = (luft - .4f) * vSt + r * vHa * .16f * (vSt > .02f ? .4f + .9f * luft : 1) + r * 1e-7f; // der Rest hält die Filter in Pausen von winzigen Zahlen fern, die 20-mal langsamer rechnen
                    float y = h4.Durch(h3.Durch(h2.Durch(h1.Durch(x)))) + oben.Durch(r) * vHa * .011f, q = hz.Durch(r);
                    d[k] = (y - alt) * hub + (q - altZ) * hub * zGleich * vZi * .5f; // Abstrahlung an den Lippen
                    alt = y; altZ = q;
                }
                (vSt, vHa, vZi, vHz) = (st, ha, zi, ho); // genau treffen, sonst bleiben winzige Reste stehen
            }
            return d;
        }
        /// Kleine Blasen: nasser Atem, sehr kurz und leise
        static void Blasen(float[] d, float rate, Random z, float t0, float dauer, int zahl, float laut)
        {
            for (int b = 0; b < zahl; b++)
            {
                float hz = 320 + 700 * (float)z.NextDouble(), lang = .006f + .012f * (float)z.NextDouble(), ph = 0, v = laut * (.3f + .7f * (float)z.NextDouble());
                int a = (int)((t0 + dauer * (float)z.NextDouble()) * rate), n = (int)(lang * 1.6f * rate);
                for (int i = 0; i < n && a + i < d.Length; i++)
                {
                    float t = i / rate;
                    ph += TAU * hz * (1 + .5f * t / lang) / rate;
                    d[a + i] += Sin(ph) * Ab(t, lang) * Math.Min(1, t / .0015f) * v;
                }
            }
        }
        /// Anfang und Ende auf null, damit nichts abreißt; räumt Gleichanteil und Rumpeln weg
        static float[] Rand(float[] d, float rate, float unten = 90)
        {
            var t = Filter.Tief(unten, rate);
            int n = (int)(.02f * rate);
            for (int i = 0; i < d.Length; i++) d[i] = (d[i] - t.Durch(d[i])) * Math.Min(1, Math.Min(i, d.Length - 1 - i) / (float)n);
            return d;
        }

        /// Geflüsterte Worte eines Sterbenden: behauchte Silben mit Pausen und nassem, flachem Atem dazwischen. Wird schwächer
        public static float[] Fluestern(int silben, int saat, float rate)
        {
            var z = new Random(saat);
            silben = Math.Max(2, silben);
            var s = new Spur(silben * .68f + 3.4f, 100);
            var nass = new System.Collections.Generic.List<(float t, float dauer, float laut)>();
            float t = .06f, kraft = 1;
            void Luft(float dauer, float laut, bool ein)
            {
                Atemzug(s, z, t, dauer, laut, ein, ein ? 2 : 1);
                nass.Add((t, dauer, laut));
                t += dauer;
            }
            Luft(.34f, .34f, true);
            t += .05f;
            for (int i = 0; i < silben;)
            {
                int wort = Math.Min(silben - i, 2 + z.Next(3));
                for (int k = 0; k < wort; k++, i++)
                {
                    float betont = k == 0 ? 1 : .6f + .3f * (float)z.NextDouble();
                    t = Setze(s, z, t, (.15f + .08f * (float)z.NextDouble()) * (1.25f - .25f * kraft) * (k == wort - 1 ? 1.35f : 1), kraft * betont, 0, 1) + .02f;
                }
                kraft = Math.Max(.34f, kraft - .1f - .12f * (float)z.NextDouble());
                t += .12f + .16f * (float)z.NextDouble();
                if (i >= silben) break;
                Luft(.24f + .1f * (float)z.NextDouble(), .2f + .2f * kraft, true); // flach: Er bekommt kaum Luft
                t += .06f + .18f * (float)z.NextDouble();
            }
            Luft(1.15f, .3f * kraft + .12f, false);
            var d = Sprecher(s, rate, z, 1, 0, t + .1f);
            float voll = 1e-6f;
            foreach (float x in d) voll = Math.Max(voll, Math.Abs(x));
            foreach (var (wann, dauer, laut) in nass) Blasen(d, rate, z, wann + dauer * .2f, dauer * .8f, (int)(dauer * 26), voll * .3f * laut);
            return Lautheit.Bringe(Rand(d, rate, 420), 1, rate, -23);
        }

        /// Ruhiges Gespräch zweier Streifen, leise und ungehetzt. Gerade Saat = tiefere, ungerade = hellere Stimme
        public static float[] Gemurmel(int silben, int saat, float rate)
        {
            var z = new Random(saat);
            silben = Math.Max(2, silben);
            bool hell = (saat & 1) != 0;
            float grund = hell ? 128 : 96, t = .05f;
            var s = new Spur(silben * .3f + 1.6f, grund);
            for (int i = 0; i < silben;)
            {
                int satz = silben - i <= 9 ? silben - i : 5 + z.Next(4);
                float von = t;
                var betont = new System.Collections.Generic.List<(float t, float hoch)>();
                for (int k = 0; k < satz; k++, i++)
                {
                    bool stark = k % 3 == 1, letzte = k == satz - 1;
                    if (stark) betont.Add((t + .07f, .07f + .07f * (float)z.NextDouble()));
                    t = Setze(s, z, t, (letzte ? .24f : stark ? .17f : .12f) + .03f * R(z), (stark ? 1 : .7f) * (letzte ? .65f : 1) * (1 - .2f * k / satz), 1, .28f) + (z.Next(4) == 0 ? .05f : .01f);
                }
                // Satzmelodie: fällt, Betonungen heben sich ein wenig ab, am Ende sinkt sie ganz
                for (int f = (int)(von * Spur.TAKT); f < (t + .1f) * Spur.TAKT && f < s.n; f++)
                {
                    float jetzt = f / (float)Spur.TAKT, weg = (jetzt - von) / (t - von), m = 1.13f - .24f * weg - .1f * Math.Max(0, weg - .85f) / .15f;
                    foreach (var (wann, hoch) in betont) { float q = (jetzt - wann) / .09f; m += hoch * (float)Math.Exp(-q * q); }
                    s.hoehe[f] = grund * m;
                }
                t += .3f + .3f * (float)z.NextDouble();
            }
            Spur.Glaette(s.hoehe, .02f);
            var d = Sprecher(s, rate, z, hell ? 1.07f : .98f, .35f, t + .1f);
            int echo = (int)(.047f * rate);
            for (int i = d.Length - 1; i >= echo; i--) d[i] += d[i - echo] * .14f; // Straße
            return Lautheit.Bringe(Rand(d, rate), 1, rate, -19);
        }

        /// Flehen: höher, brüchig und behaucht, zwischen wenigen Silben schnappt er nach Luft
        public static float[] Flehen(int silben, int saat, float rate)
        {
            var z = new Random(saat);
            silben = Math.Max(2, silben);
            float grund = 178 + 26 * (float)z.NextDouble(), t = .04f;
            var s = new Spur(silben * .42f + 2f, grund);
            Atemzug(s, z, t, .2f, .5f, true);
            t += .2f;
            for (int i = 0, g = 0; i < silben; g++)
            {
                int wort = Math.Min(silben - i, 2 + z.Next(3));
                float von = t, hoch = 1.1f - .035f * g + .06f * R(z);
                for (int k = 0; k < wort; k++, i++)
                {
                    bool bricht = z.Next(3) == 0;
                    float a = t;
                    t = Setze(s, z, t, .11f + .07f * (float)z.NextDouble() + (k == wort - 1 ? .07f : 0), (.8f + .2f * (float)z.NextDouble()) * (1 - .1f * k), 1, .75f) + .006f;
                    if (!bricht) continue;
                    // Die Stimme kippt für einen Moment weg, es bleibt fast nur Hauch
                    float mitte = a + (t - a) * .62f;
                    Spur.Buckel(s.bruch, a, t - a, 1, .03f, .03f);
                    for (int f = (int)(mitte * Spur.TAKT); f < (mitte + .045f) * Spur.TAKT && f < s.n; f++) { s.stimm[f] *= .25f; s.hauch[f] = Math.Min(1, s.hauch[f] * 1.3f); }
                }
                for (int f = (int)(von * Spur.TAKT); f < (t + .08f) * Spur.TAKT && f < s.n; f++) s.hoehe[f] = grund * (hoch - .17f * (f / (float)Spur.TAKT - von) / (t - von));
                t += .03f;
                if (i >= silben) break;
                float luft = .15f + .09f * (float)z.NextDouble();
                Atemzug(s, z, t, luft, .55f, true);
                t += luft + .02f;
            }
            Atemzug(s, z, t, .5f, .75f, false, 4);
            t += .5f;
            // Zittern: unruhig, nicht wie ein Triller
            float gang = 0, ph = 0;
            for (int f = 0; f < s.n; f++)
            {
                gang += R(z) * .012f - gang * .05f;
                ph += (6.2f + 30 * gang) / Spur.TAKT;
                float zittert = Sin(ph * TAU);
                s.hoehe[f] *= 1 + gang + .022f * zittert;
                s.stimm[f] *= .85f + .15f * zittert;
            }
            Spur.Glaette(s.hoehe, .008f);
            Spur.Glaette(s.stimm, .004f);
            var d = Sprecher(s, rate, z, 1.05f, .15f, t + .1f);
            int echo = (int)(.11f * rate);
            for (int i = d.Length - 1; i >= echo; i--) d[i] += d[i - echo] * .12f;
            return Lautheit.Bringe(Rand(d, rate, 130), 1, rate, -15);
        }

        /// Eigener Atem nach dem Töten: stockend ein, lang und zitternd aus, als Schleife. Beginnt und endet still
        public static float[] Zitteratem(float sekunden, float rate)
        {
            var z = new Random(71);
            var s = new Spur(sekunden + .1f, 100);
            int zuege = Math.Max(1, (int)Math.Round(sekunden / 3.1f));
            float takt = sekunden / zuege;
            for (int i = 0; i < zuege; i++)
            {
                float t = i * takt + .04f, ein = takt * (.27f + .04f * (float)z.NextDouble()), aus = takt * (.5f + .05f * (float)z.NextDouble());
                Atemzug(s, z, t, ein, .8f, true, 3 + z.Next(2));
                Atemzug(s, z, t + ein + takt * .05f, aus, 1, false);
                // Das Ausatmen bebt, erst stärker, dann ruhiger
                float ph = (float)z.NextDouble(), a = t + ein + takt * .05f;
                for (int f = (int)(a * Spur.TAKT); f < (a + aus) * Spur.TAKT && f < s.n; f++)
                {
                    float weg = (f / (float)Spur.TAKT - a) / aus;
                    ph += (7.5f - 2 * weg + R(z)) / Spur.TAKT;
                    s.hauch[f] *= 1 - .6f * (1 - .5f * weg) * (.5f + .5f * Sin(ph * TAU));
                }
            }
            Spur.Glaette(s.hauch, .008f);
            var d = Sprecher(s, rate, z, .96f, 0, sekunden);
            return Lautheit.Bringe(Rand(d, rate, 160), 1, rate, -24);
        }

        /// Ton im Ohr, als Schleife: zwei dicht liegende Sinustöne, die langsam gegeneinander schweben. Der Clip ist selbst bei voller Lautstärke leise
        public static float[] Tinnitus(float sekunden, float rate)
        {
            var d = new float[(int)(sekunden * rate)];
            // Ganze Schwingungen je Schleife, damit die Naht verschwindet
            double k1 = Math.Round(5380.0 * d.Length / rate), k2 = k1 + Math.Max(1, Math.Round(.9 * d.Length / rate));
            for (int i = 0; i < d.Length; i++)
            {
                double w = 2 * Math.PI * i / d.Length;
                d[i] = (float)(Math.Sin(w * k1) + .38 * Math.Sin(w * k2 + 1));
            }
            return Lautheit.Bringe(d, 1, rate, -28);
        }

        /// Handy in einer Jackentasche: einmal Klingeln mit zweimal Vibration, am Ende Pause, als Schleife
        public static float[] Handy(float rate)
        {
            var z = new Random(5);
            var d = new float[(int)(2.9f * rate)];
            // Tonfolge aus dem kleinen Lautsprecher (erfunden): steigt, hängt, fällt zurück
            var (ton, takt) = (new[] { 831f, 988, 1245, 988, 0, 831, 1109, 932 }, .135f);
            for (int i = 0; i < ton.Length; i++)
            {
                if (ton[i] == 0) continue;
                foreach (var (viel, l) in new[] { (1f, 1f), (2f, .28f), (3f, .16f) }) Ton(d, rate, .08f + i * takt, .17f, ton[i] * viel, ton[i] * viel, l * 1.5f);
            }
            var stoff = Filter.Tief(1500, rate, .6f);
            var stoff2 = Filter.Tief(2600, rate, .6f);
            for (int i = 0; i < d.Length; i++) d[i] = stoff2.Durch(stoff.Durch(d[i] + 1e-7f * R(z)));
            // Motor läuft an, brummt und klappert bei jeder Umdrehung gegen den Stoff
            var klapp = Filter.Band(620, rate, 1.1f);
            var rausch = new Rausch(z);
            foreach (float t0 in new[] { .05f, .72f })
            {
                float ph = 0, hart = 1;
                for (int i = 0, a = (int)(t0 * rate); i < .56f * rate; i++)
                {
                    float t = i / rate, an = Math.Min(1, t / .07f) * Math.Max(0, Math.Min(1, (.54f - t) / .1f));
                    float vor = ph;
                    ph += (172 - 55 * (1 - an) + 2.5f * Sin(t * 41)) / rate;
                    if ((int)ph != (int)vor) hart = .45f + .55f * Math.Abs(rausch.Naechster());
                    float w = ph % 1, schlag = w < .22f ? Sin(w / .22f * TAU / 2) : 0;
                    d[a + i] += an * an * (.26f * Sin(ph * TAU) + .2f * Sin(ph * 2 * TAU + .6f) + .12f * Sin(ph * 3 * TAU) + klapp.Durch(rausch.Naechster() * schlag * hart) * 1.3f);
                }
            }
            return Lautheit.Bringe(Rand(d, rate, 70), 1, rate, -19);
        }
    }
}
