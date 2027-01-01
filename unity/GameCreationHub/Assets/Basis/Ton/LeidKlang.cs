using System;
using System.Collections.Generic;

namespace Basis.Ton
{
    /// Stimmen Getroffener und Klang eines Körpers, komplett gerechnet: schwingende Kehle mit unregelmäßigen Stößen, Atem und Schleim durch einen
    /// Rachen mit wandernden Formanten. Keine Worte, keine Dateien, keine Unity-Aufrufe. Gleiche Angaben, gleicher Klang. Ergebnis mono −1…1
    public static class LeidKlang
    {
        /// Höher als 12 kHz kommt aus keiner Kehle etwas; spart die Hälfte von Speicher und Rechnung
        public const int RATE = 24000;
        const float TAU = 6.2831853f;

        struct Person { public float hz, trakt, rau, hauch; }
        /// Tonhöhe beim Sprechen, Länge des Rachens (1 = Mann, 1,75 m), Rauheit, Luft in der Stimme
        static readonly Person[] LEUTE =
        {
            new Person { hz = 104, trakt = 1.05f, rau = .30f, hauch = .8f },
            new Person { hz = 128, trakt = .99f, rau = .14f, hauch = 1 },
            new Person { hz = 152, trakt = .94f, rau = .08f, hauch = 1.3f }, // jung
            new Person { hz = 92, trakt = 1.09f, rau = .42f, hauch = .7f },
            new Person { hz = 138, trakt = 1.01f, rau = .22f, hauch = 1.1f },
        };
        public static int Personen => LEUTE.Length;
        /// Art, Fassungen je Person, Lautheit des Clips (LUFS, gespielt mit 1)
        public static readonly (string art, int zahl, float ziel)[] ARTEN =
        {
            ("schmerz", 5, -16), ("tod", 4, -21), ("roecheln", 4, -21), ("schrei", 4, -13), ("wimmern", 4, -22), ("flehen", 4, -19), ("name", 3, -15),
        };
        /// Körperklänge und wie viele Fassungen es gibt
        public static readonly (string art, int zahl)[] DINGE = { ("einschlag", 5), ("helm", 4), ("fall", 4), ("waffenfall", 3) };

        static float S(double x) => (float)Math.Sin(x);
        static float E(float x) => (float)Math.Exp(x);
        static float Grenze(float x, float a, float b) => x < a ? a : x > b ? b : x;

        // ---------- Verläufe ----------
        /// Wert über die Zeit: weiche Übergänge zwischen gesetzten Punkten. Gelesen wird nur vorwärts
        sealed class Spur
        {
            readonly List<(float t, float v)> p = new List<(float t, float v)>();
            int i;
            public Spur(float anfang) => p.Add((0, anfang));
            public Spur Zu(float t, float v) { p.Add((Math.Max(t, p[p.Count - 1].t + .001f), v)); return this; }
            /// Bleibt bis t auf dem letzten Wert
            public Spur Halt(float t) => Zu(t, p[p.Count - 1].v);
            public float Bei(float t)
            {
                while (i + 1 < p.Count && p[i + 1].t <= t) i++;
                if (i + 1 >= p.Count) return p[i].v;
                float k = Grenze((t - p[i].t) / (p[i + 1].t - p[i].t), 0, 1);
                return p[i].v + (p[i + 1].v - p[i].v) * k * k * (3 - 2 * k);
            }
        }

        /// Erste drei Formanten (Hz) eines Mannes. A = aufgerissener Mund, m = Lippen zu, r = tief im Rachen, h = Luft holen
        static (float, float, float) Laut(char v) => v switch
        {
            'a' => (760, 1260, 2550), 'A' => (930, 1430, 2800), 'e' => (540, 1750, 2500), 'ä' => (670, 1660, 2500), 'i' => (310, 2150, 2900),
            'o' => (470, 890, 2450), 'u' => (330, 920, 2300), 'm' => (280, 1080, 2250), 'r' => (600, 1030, 2350), 'h' => (590, 1620, 2750),
            _ => (500, 1420, 2450),
        };

        /// Ein Mensch, der einen Laut macht. Erst Verläufe setzen, dann Rechne
        sealed class Kehle
        {
            readonly Person wer;
            readonly Random z;
            /// hoehe in Vielfachen der Sprechstimme · kraft = Stimme · hauch = Luft durch den Rachen · zisch = Luft durch die Zähne ·
            /// druck 0 weich … 1 gepresst · rau = Stöße verschieden stark · nase = Mund zu · schleim = Blut in der Luftröhre · beben = Zittern der Stimme
            public readonly Spur hoehe = new Spur(1.5f), kraft = new Spur(0), hauch = new Spur(0), zisch = new Spur(0), druck = new Spur(.5f), rau = new Spur(.1f), nase = new Spur(0), schleim = new Spur(0), beben = new Spur(0);
            readonly Spur f1, f2, f3;

            public Kehle(Person p, Random zufall, char v) { wer = p; z = zufall; wuerfel = (uint)z.Next(1, int.MaxValue); var (a, b, c) = Laut(v); f1 = new Spur(a); f2 = new Spur(b); f3 = new Spur(c); }
            public float U(float a, float b) => a + (float)z.NextDouble() * (b - a);
            uint wuerfel;
            /// Rauschen −1…1, viel schneller als Random
            float W() { wuerfel ^= wuerfel << 13; wuerfel ^= wuerfel >> 17; wuerfel ^= wuerfel << 5; return (int)wuerfel * (1f / 2147483648f); }
            /// Mund ist bei t in dieser Stellung. Kein Mensch trifft zweimal genau dieselbe
            public void Mund(float t, char v) { var (a, b, c) = Laut(v); float s = U(.95f, 1.05f); f1.Zu(t, a * s); f2.Zu(t, b * U(.95f, 1.05f)); f3.Zu(t, c * U(.97f, 1.03f)); }
            public void MundBleibt(float t) { f1.Halt(t); f2.Halt(t); f3.Halt(t); }
            /// Luft holen von t an: erst schmal, dann weit offen
            public void Ein(float t, float dauer, float stark, float nass = 0)
            {
                MundBleibt(t - .03f); Mund(t + .05f, 'h');
                hauch.Halt(t).Zu(t + dauer * .35f, stark * .6f).Zu(t + dauer * .8f, stark).Zu(t + dauer, 0);
                if (nass > 0) schleim.Halt(t).Zu(t + .05f, nass).Halt(t + dauer);
            }

            /// Schwingkreis zweiter Ordnung, Verstärkung 1 bei 0 Hz (Klatt)
            struct Kreis
            {
                float a, b, c, y1, y2;
                public void Setze(float hz, float breite, float rate)
                {
                    c = -E(-TAU * breite / rate); b = 2 * E(-TAU * .5f * breite / rate) * (float)Math.Cos(TAU * hz / rate); a = 1 - b - c;
                }
                public float Durch(float x) { float y = a * x + b * y1 + c * y2; y2 = y1; y1 = y; return y; }
            }
            /// Gegenstück: löscht eine Frequenz aus
            struct Loch
            {
                float a, b, c, x1, x2;
                public void Setze(float hz, float breite, float rate)
                {
                    float cc = -E(-TAU * breite / rate), bb = 2 * E(-TAU * .5f * breite / rate) * (float)Math.Cos(TAU * hz / rate), aa = 1 - bb - cc;
                    a = 1 / aa; b = -bb / aa; c = -cc / aa;
                }
                public float Durch(float x) { float y = a * x + b * x1 + c * x2; x2 = x1; x1 = x; return y; }
            }

            /// treib = wie stark der Rachen übersteuert (aus voller Kehle: Obertöne statt nur Lautstärke)
            public float[] Rechne(float dauer, float rate, float treib)
            {
                float fein = rate * 2; // doppelt so fein gerechnet, sonst spiegeln sich die Obertöne eines Schreis hörbar
                int n = (int)(dauer * rate) * 2, takt = (int)(fein / 1000);
                var d = new float[n + 64];
                Kreis k1 = default, k2 = default, k3 = default, k4 = default, k5 = default, kn = default; Loch ln = default;
                float phase = 1, periode = 1, stoss = 1, hz = 150, auf = .6f, hell = 0, hellK = .3f, luft1 = 0, luft2 = 0, zi = 0, zi2 = 0, gleich = 0, gleich2 = 0, kratz = 0, kratzZiel = 0;
                float vK = 0, vH = 0, vZ = 0, vS = 0, vR = 0, drift = 0, driftZiel = 0, bebt = 0;
                float gell = 0, gellK = 1 - E(-TAU * 1700 / fein), vD = 0, spalt = 0, spaltDauer = .03f, spaltTiefe = 0; // Schleim: Luft bricht in Stößen durch
                var blase = new float[4]; var blaseHz = new float[4]; var blasePh = new float[4]; var blaseAb = new float[4]; int naechste = 0;
                int schlag = 0, doppelt = 0, bisKratz = 0;
                float bebHz = U(5.2f, 7.4f);
                for (int i = 0; i < n; i++)
                {
                    float t = i / fein;
                    if (i % takt == 0)
                    {
                        // Muskeln halten nichts ruhig: langsames Wandern der Tonhöhe, dazu Zittern um 6 Hz
                        if (i % (takt * 45) == 0) driftZiel = W();
                        drift += (driftZiel - drift) * .03f;
                        float b = beben.Bei(t); bebt += TAU * bebHz * (1 + .25f * drift) / 1000;
                        vK = kraft.Bei(t) * (1 - b * .45f * (.5f + .5f * S(bebt + 1))); vH = hauch.Bei(t); vZ = zisch.Bei(t); vS = schleim.Bei(t); vR = Grenze(rau.Bei(t) + wer.rau * .35f, 0, 1);
                        hz = Math.Max(30, wer.hz * hoehe.Bei(t) * (1 + .025f * drift + b * .055f * S(bebt)));
                        float dr = vD = druck.Bei(t), na = nase.Bei(t), gr = 1 / wer.trakt;
                        auf = .72f - .30f * dr;
                        hellK = 1 - E(-TAU * (700 + 5200 * dr * dr) / fein);
                        // Offene Stimmritze beim Atmen dämpft den ersten Formanten
                        float weit = 1 + 2.2f * Grenze(vH - vK, 0, 1), F1 = f1.Bei(t) * gr;
                        // Beim Schreien öffnet sich der Mund mit der Tonhöhe, der erste Formant bleibt nie unter dem Grundton
                        F1 = Math.Max(F1, hz * 1.02f * (1 - na * .5f));
                        k1.Setze(F1, (70 + F1 * .05f) * weit * (1 + na * .8f), fein); k2.Setze(Math.Max(F1 + 250, f2.Bei(t) * gr), 95 * (1 + .5f * (weit - 1)) * (1 + na * .9f), fein); k3.Setze(f3.Bei(t) * gr, 140, fein);
                        k4.Setze(3450 * gr, 230, fein); k5.Setze(4400 * gr, 330, fein);
                        kn.Setze(270 * gr, 100, fein); ln.Setze(270 * gr + 480 * na, 100 + 40 * na, fein);
                    }
                    // ---- Stimmlippen: jeder Stoß ein wenig anders lang und stark; raue Stimmen schlagen doppelt ----
                    phase += hz / fein / periode;
                    if (phase >= 1)
                    {
                        phase -= 1; schlag++;
                        if (--doppelt < -6 && z.NextDouble() < .25f) doppelt = (int)(vR * U(8, 40)); // mal sauber, mal knarrend
                        float halb = doppelt > 0 && schlag % 2 == 0 ? vR : 0;
                        periode = 1 + (.008f + .05f * vR) * (W() + W()) * .7f + halb * .07f;
                        stoss = (1 + (.04f + .35f * vR) * W()) * (1 - .55f * halb);
                    }
                    float x = phase / auf, puls = x < 1 ? 2 * x - 3 * x * x : 0;
                    hell += (puls * stoss - hell) * hellK;
                    // Kratzen der Taschenfalten: schnelles, unregelmäßiges Flattern der Lautstärke
                    if (--bisKratz <= 0) { bisKratz = (int)(fein / U(70, 190)); kratzZiel = W(); }
                    kratz += (kratzZiel - kratz) * .012f;
                    float stimme = hell * vK * Math.Max(.05f, 1 - vR * (.35f + 1.5f * kratz));
                    // ---- Luft ----
                    float w = W();
                    luft1 += (w - luft1) * .45f;
                    float offen = vK > .02f ? .35f + .9f * (x < 1 ? x * (1 - x) * 4 : 0) : 1;
                    float atem = luft1 * (vH * .42f + vK * .045f * wer.hauch) * offen;
                    // ---- Schleim: Die Luftröhre fällt zu und platzt auf, jedes Mal steigen Blasen ----
                    float tor = 1;
                    if (vS > .01f)
                    {
                        spalt += 1 / (fein * spaltDauer);
                        if (spalt >= 1)
                        {
                            spalt = 0; spaltDauer = 1 / U(14, 38); spaltTiefe = U(.45f, 1) * vS;
                            if (z.NextDouble() < .8f) { int b = naechste = (naechste + 1) & 3; blase[b] = U(.25f, 1) * vS * (vK * .5f + vH * .5f + .05f); blaseHz[b] = U(260, 900); blasePh[b] = 0; blaseAb[b] = U(70, 190); }
                        }
                        tor = 1 - spaltTiefe * (.5f + .5f * (float)Math.Cos(TAU * spalt));
                    }
                    float blubb = 0;
                    for (int b = 0; b < 4; b++)
                    {
                        if (blase[b] < 1e-4f) continue;
                        blasePh[b] += TAU * blaseHz[b] / fein; blaseHz[b] *= 1 + 9f / fein; blase[b] *= 1 - blaseAb[b] / fein;
                        blubb += S(blasePh[b]) * blase[b];
                    }
                    // ---- Rachen, Nase, Lippen ----
                    float q = (stimme + atem) * tor + blubb * .16f;
                    float y = k5.Durch(k4.Durch(k3.Durch(k2.Durch(k1.Durch(ln.Durch(kn.Durch(q)))))));
                    // Gepresste, laute Stimmen gellen zwischen 2 und 5 kHz
                    gell += (y - gell) * gellK; y += (y - gell) * (.7f + 2.6f * vD * vD);
                    // Wirbel an Zähnen und Lippen: nur hohe Luft, geht nicht durch den Rachen
                    luft2 += (w - luft2) * .30f; float oben = w - luft2;
                    zi += (oben - zi) * .55f; zi2 += (zi - zi2) * .25f;
                    y += oben * vH * .024f * tor + (zi - zi2) * vZ * .22f + blubb * .05f;
                    gleich += (y - gleich) * TAU * 95 / fein; y -= gleich; gleich2 += (y - gleich2) * TAU * 80 / fein; y -= gleich2;
                    d[i] = y;
                }
                float hoch = 1e-6f; foreach (float v in d) hoch = Math.Max(hoch, Math.Abs(v));
                for (int i = 0; i < n; i++) d[i] = (float)Math.Tanh(d[i] / hoch * treib);
                return Halbiere(d, n);
            }
            /// Auf die halbe Rate mit steilem Tiefpass
            static float[] Halbiere(float[] x, int n)
            {
                const int M = 23;
                var h = new float[M * 2 + 1]; float s = 0;
                for (int k = -M; k <= M; k++) { float v = k == 0 ? .46f : S(Math.PI * .46 * k) / (float)(Math.PI * k); s += h[k + M] = v * (.54f + .46f * (float)Math.Cos(Math.PI * k / M)); }
                var aus = new float[n / 2];
                for (int i = 0; i < aus.Length; i++)
                {
                    float y = 0;
                    for (int k = -M; k <= M; k++) { int j = i * 2 + k; if (j >= 0 && j < x.Length) y += x[j] * h[k + M]; }
                    aus[i] = y / s;
                }
                return aus;
            }
        }

        // ---------- Laute ----------
        /// schmerz · schrei · roecheln · wimmern · flehen · name · tod
        public static float[] Stimme(string art, int person, int fassung, float rate = RATE)
        {
            int a = Math.Max(0, Array.FindIndex(ARTEN, x => x.art == art)); art = ARTEN[a].art;
            fassung = ((fassung % ARTEN[a].zahl) + ARTEN[a].zahl) % ARTEN[a].zahl;
            var wer = LEUTE[((person % LEUTE.Length) + LEUTE.Length) % LEUTE.Length];
            var z = new Random(7919 * (a + 1) + 131 * person + 17 * fassung);
            float dauer = 0; Kehle k = null;
            switch (art)
            {
                case "schmerz": k = Schmerz(wer, z, fassung, out dauer); break;
                case "schrei": k = Schrei(wer, z, fassung, out dauer); break;
                case "roecheln": k = Roecheln(wer, z, fassung, out dauer); break;
                case "wimmern": k = Wimmern(wer, z, fassung, out dauer); break;
                case "flehen": k = Flehen(wer, z, fassung, out dauer); break;
                case "name": k = Ruf(wer, z, fassung, out dauer); break;
                case "tod": k = Tod(wer, z, fassung, out dauer); break;
            }
            var d = k.Rechne(dauer, rate, art is "schrei" or "name" ? 1.9f : art == "schmerz" ? 1.4f : .9f);
            if (art is "schrei" or "name" or "schmerz") d = Strasse(d, rate, z, art == "schmerz" ? .10f : .17f);
            return Fertig(d, rate, ARTEN[a].ziel, .06f);
        }

        static Kehle Schmerz(Person p, Random z, int f, out float dauer)
        {
            Kehle k;
            switch (f)
            {
                case 0: // kurzes, offenes „Ah“: Die Stimme springt hoch und fällt
                    k = new Kehle(p, z, 'ä'); k.Mund(.05f, 'A'); k.Mund(.34f, '@'); dauer = .75f;
                    k.hoehe.Zu(.045f, k.U(2.6f, 3.1f)).Zu(.14f, k.U(2.3f, 2.6f)).Zu(.34f, 1.35f); k.kraft.Zu(.012f, .9f).Zu(.06f, 1).Zu(.18f, .75f).Zu(.34f, 0);
                    k.druck.Zu(.02f, .95f).Zu(.34f, .4f); k.rau.Zu(.03f, .55f).Zu(.3f, .3f); k.hauch.Halt(.2f).Zu(.36f, .45f).Zu(.68f, 0);
                    break;
                case 1: // gepresst hinter geschlossenen Zähnen, dann reißt der Mund auf
                    k = new Kehle(p, z, 'm'); k.MundBleibt(.27f); k.Mund(.36f, 'a'); k.Mund(.62f, '@'); dauer = .95f;
                    k.nase.Zu(.001f, .9f).Halt(.26f).Zu(.34f, 0); k.hoehe.Zu(.06f, 1.7f).Zu(.26f, 2.05f).Zu(.36f, 2.4f).Zu(.62f, 1.2f); k.kraft.Zu(.02f, .9f).Halt(.25f).Zu(.34f, .9f).Zu(.62f, 0);
                    k.druck.Zu(.01f, 1).Halt(.3f).Zu(.6f, .3f); k.rau.Zu(.02f, .85f).Halt(.28f).Zu(.5f, .4f); k.hauch.Halt(.36f).Zu(.62f, .6f).Zu(.9f, 0);
                    break;
                case 2: // Die Luft wird aus der Lunge geschlagen, kaum Stimme
                    k = new Kehle(p, z, 'a'); k.Mund(.10f, 'o'); k.Mund(.28f, 'u'); dauer = .95f;
                    k.hoehe.Zu(.02f, 1.55f).Zu(.18f, .85f); k.kraft.Zu(.010f, .75f).Zu(.07f, .5f).Zu(.18f, 0); k.hauch.Zu(.010f, 1.2f).Zu(.10f, .9f).Zu(.34f, 0);
                    k.druck.Zu(.01f, .6f).Zu(.16f, .2f); k.rau.Zu(.01f, .7f);
                    k.Ein(.52f, .32f, .5f); k.hoehe.Halt(.5f).Zu(.55f, 2.4f); k.kraft.Halt(.55f).Zu(.66f, .07f).Zu(.82f, 0); // der nächste Zug klemmt
                    break;
                case 3: // langes „Aargh“, kippt am Ende ins Knarren
                    k = new Kehle(p, z, '@'); k.Mund(.10f, 'A'); k.Mund(.45f, 'a'); k.Mund(.85f, 'r'); dauer = 1.15f;
                    k.hoehe.Zu(.10f, k.U(2.7f, 3.3f)).Zu(.34f, k.U(2.5f, 2.9f)).Zu(.62f, 1.5f).Zu(.88f, .75f); k.kraft.Zu(.02f, .8f).Zu(.12f, 1).Zu(.45f, .9f).Zu(.70f, .5f).Zu(.92f, 0);
                    k.druck.Zu(.05f, 1).Halt(.5f).Zu(.9f, .7f); k.rau.Zu(.1f, .5f).Zu(.5f, .7f).Zu(.9f, 1); k.hauch.Halt(.6f).Zu(.85f, .35f).Zu(1.1f, 0);
                    break;
                default: // Luft zischt durch die Zähne, dann ein Stöhnen
                    k = new Kehle(p, z, 'i'); k.MundBleibt(.32f); k.Mund(.42f, 'm'); k.Mund(.62f, '@'); k.Mund(.95f, 'm'); dauer = 1.25f;
                    k.zisch.Zu(.03f, 1).Zu(.16f, .7f).Zu(.30f, 0); k.hoehe.Halt(.34f).Zu(.5f, 1.9f).Zu(.95f, 1.15f); k.kraft.Halt(.34f).Zu(.42f, .7f).Zu(.62f, .8f).Zu(1.0f, 0);
                    k.nase.Halt(.34f).Zu(.38f, .8f).Zu(.58f, .2f).Zu(.9f, .9f); k.druck.Zu(.35f, .9f).Zu(1, .4f); k.rau.Halt(.34f).Zu(.5f, .6f).Zu(1, .8f); k.hauch.Halt(.8f).Zu(1.02f, .3f).Zu(1.2f, 0); k.beben.Halt(.4f).Zu(.6f, .5f);
                    break;
            }
            return k;
        }

        /// Aus voller Kehle. Kein gehaltener Ton: Die Stimme überschlägt sich, bricht, holt nach Luft
        static Kehle Schrei(Person p, Random z, int f, out float dauer)
        {
            var k = new Kehle(p, z, f == 2 ? 'e' : 'a');
            float hoch = k.U(3.3f, 3.9f) * (float)Math.Pow(125 / p.hz, .35f), t = 0;
            void Stoss(float lang, float h, float ende)
            {
                float a = t;
                k.Mund(a + .07f, 'A'); k.Mund(a + lang * .6f, 'A'); k.Mund(a + lang, 'ä');
                k.hoehe.Zu(a + .01f, h * .62f).Zu(a + .09f, h);
                // Wo die Kraft reißt, springt die Tonhöhe
                for (float s = a + .09f + k.U(.12f, .22f); s < a + lang * .75f; s += k.U(.12f, .26f)) { float v = h * k.U(.78f, 1.14f); k.hoehe.Halt(s).Zu(s + k.U(.012f, .05f), v); k.rau.Zu(s, k.U(.45f, 1)); }
                k.hoehe.Zu(a + lang, h * ende);
                k.kraft.Halt(a + .002f).Zu(a + .03f, .8f).Zu(a + .14f, 1).Zu(a + lang * .7f, .9f).Zu(a + lang, 0);
                k.druck.Zu(a + .03f, 1).Halt(a + lang * .8f).Zu(a + lang, .5f);
                k.hauch.Halt(a).Zu(a + .1f, .3f).Zu(a + lang, .5f).Zu(a + lang + .16f, 0);
                t = a + lang + .2f;
            }
            switch (f)
            {
                case 0: Stoss(k.U(1.3f, 1.6f), hoch, .5f); k.Ein(t, .38f, .9f); t += .45f; break;
                case 1: Stoss(.55f, hoch * .92f, .8f); k.Ein(t - .05f, .24f, .9f); t += .24f; Stoss(k.U(1.0f, 1.2f), hoch * 1.06f, .45f); break;
                case 2: // kippt in ein Schluchzen
                    Stoss(.95f, hoch, .6f);
                    for (int i = 0; i < 3; i++) { k.Ein(t - .06f, .11f, .6f); t += .07f; k.Mund(t + .05f, 'ä'); k.hoehe.Zu(t, hoch * .62f).Zu(t + .2f, hoch * (.50f - .05f * i)); k.kraft.Halt(t).Zu(t + .03f, .5f - .1f * i).Zu(t + .2f, 0); k.druck.Zu(t, .5f); t += .28f; }
                    break;
                default: // Blut läuft nach, der Schrei ertrinkt
                    Stoss(1.1f, hoch * .96f, .4f); k.schleim.Halt(.35f).Zu(.8f, .7f).Zu(1.2f, 1); k.Ein(t - .05f, .5f, .8f, 1); k.schleim.Halt(t + .45f).Zu(t + .5f, 0); t += .5f; break;
            }
            dauer = t + .1f;
            return k;
        }

        /// Blut in der Lunge: nasser Zug, Stocken, Stimme ganz unten im Knarren
        static Kehle Roecheln(Person p, Random z, int f, out float dauer)
        {
            var k = new Kehle(p, z, 'r');
            float t = .02f; int zuege = f == 3 ? 3 : 2;
            k.rau.Zu(.01f, .9f); k.druck.Zu(.01f, .55f);
            for (int i = 0; i < zuege; i++)
            {
                float ein = k.U(.38f, .62f), aus = k.U(.65f, 1.05f) * (f == 3 ? .7f : 1);
                k.Ein(t, ein, k.U(.7f, .95f), k.U(.65f, .9f));
                if (f is 1 or 3) { k.hoehe.Halt(t + ein * .3f).Zu(t + ein * .5f, k.U(1.7f, 2.3f)); k.kraft.Halt(t + ein * .4f).Zu(t + ein * .7f, .10f).Zu(t + ein, 0); } // Ziehen in der Enge
                t += ein + k.U(.06f, .2f);
                k.Mund(t + .05f, 'r'); k.Mund(t + aus * .6f, z.Next(2) == 0 ? 'a' : 'o'); k.Mund(t + aus, 'r');
                k.hoehe.Halt(t - .01f).Zu(t, k.U(.62f, .8f)).Zu(t + aus * .4f, k.U(.7f, 1.0f)).Zu(t + aus, .5f);
                k.kraft.Halt(t).Zu(t + .05f, .55f).Zu(t + aus * .5f, k.U(.35f, .6f)).Zu(t + aus, 0);
                k.hauch.Halt(t).Zu(t + .06f, .5f).Zu(t + aus * .7f, .4f).Zu(t + aus + .1f, 0);
                k.schleim.Halt(t).Zu(t + .04f, 1).Halt(t + aus).Zu(t + aus + .08f, .5f);
                t += aus + k.U(.12f, .35f);
            }
            if (f == 2) { k.Ein(t, .2f, .6f, 1); t += .24f; k.Mund(t + .02f, 'a'); k.hoehe.Zu(t, 1.3f).Zu(t + .16f, .8f); k.kraft.Zu(t, 0).Zu(t + .008f, .9f).Zu(t + .12f, 0); k.hauch.Zu(t, 0).Zu(t + .008f, 1.3f).Zu(t + .22f, 0); t += .3f; } // hustet es hoch
            dauer = t + .1f;
            return k;
        }

        /// Mund zu, hoch und dünn, in Stößen wie ein Schluchzen
        static Kehle Wimmern(Person p, Random z, int f, out float dauer)
        {
            var k = new Kehle(p, z, 'm');
            float t = .03f, hoch = k.U(2.1f, 2.7f) * (float)Math.Pow(125 / p.hz, .4f);
            k.nase.Zu(.01f, .75f); k.druck.Zu(.01f, .62f); k.beben.Zu(.01f, .7f); k.rau.Zu(.01f, .12f);
            int boegen = f == 1 ? 3 : 2;
            for (int b = 0; b < boegen; b++)
            {
                if (f == 2 || f == 3 && b == 1) // abgehackt
                    for (int i = 0, m = z.Next(3, 6); i < m; i++)
                    {
                        float l = k.U(.09f, .15f), h = hoch * (1.08f - .09f * i);
                        k.hoehe.Zu(t, h * 1.08f).Zu(t + l, h * .9f); k.kraft.Halt(t).Zu(t + .025f, .75f - .08f * i).Zu(t + l, 0); k.hauch.Halt(t + l * .6f).Zu(t + l, .22f).Zu(t + l + .06f, 0); t += l + k.U(.05f, .1f);
                    }
                else // langer Bogen, am Ende geht der Mund ein Stück auf
                {
                    float l = k.U(.6f, 1.0f);
                    k.hoehe.Zu(t, hoch * .85f).Zu(t + l * .3f, hoch * k.U(1, 1.12f)).Zu(t + l * .7f, hoch * .92f).Zu(t + l, hoch * .68f);
                    k.kraft.Halt(t).Zu(t + .09f, .6f).Zu(t + l * .6f, .7f).Zu(t + l, 0); k.hauch.Halt(t + l * .4f).Zu(t + l * .9f, .2f).Zu(t + l + .08f, 0);
                    k.MundBleibt(t + l * .45f); k.Mund(t + l * .75f, '@'); k.nase.Halt(t + l * .45f).Zu(t + l * .75f, .45f).Halt(t + l).Zu(t + l + .05f, 1);
                    t += l + .08f;
                }
                // Luft holen in zwei, drei Rucken
                k.nase.Halt(t); k.nase.Zu(t + .04f, .3f);
                for (int i = 0, m = z.Next(2, 4); i < m; i++) { float l = k.U(.08f, .15f); k.Ein(t, l, .38f + .12f * i); t += l + .03f; }
                k.Mund(t + .08f, 'm'); k.nase.Halt(t).Zu(t + .06f, 1); t += k.U(.12f, .25f);
            }
            dauer = t;
            return k;
        }

        /// Melodie eines Flehens ohne ein Wort: weiche Silben, hoch angesetzt und fallend, die Stimme zittert
        static Kehle Flehen(Person p, Random z, int f, out float dauer)
        {
            var k = new Kehle(p, z, 'm');
            const string VOKALE = "aäe@oaä";
            float t = .03f, hoch = k.U(1.9f, 2.3f);
            k.druck.Zu(.01f, .5f); k.beben.Zu(.01f, .55f); k.rau.Zu(.01f, .22f); k.nase.Zu(.01f, .8f);
            int saetze = f == 3 ? 3 : 2;
            for (int s = 0; s < saetze; s++)
            {
                int silben = z.Next(2, 5) + (f == 1 ? 1 : 0);
                for (int i = 0; i < silben; i++)
                {
                    bool letzte = i == silben - 1;
                    float zu = k.U(.035f, .07f), l = letzte ? k.U(.28f, .46f) : k.U(.10f, .17f), h = hoch * (1.14f - .30f * i / silben) * k.U(.93f, 1.07f);
                    k.nase.Zu(t + zu * .5f, .9f).Zu(t + zu + .03f, .12f); k.Mund(t + zu * .4f, z.Next(3) == 0 ? 'u' : 'm'); char v = VOKALE[z.Next(VOKALE.Length)]; k.Mund(t + zu + .05f, v);
                    k.hoehe.Zu(t + zu, h * .96f).Zu(t + zu + l * .35f, h * (letzte ? 1.12f : 1.03f)).Zu(t + zu + l, h * (letzte ? .66f : .92f));
                    k.kraft.Zu(t + zu * .5f, .38f).Zu(t + zu + .035f, .85f).Zu(t + zu + l * .7f, .75f).Zu(t + zu + l, letzte ? 0 : .35f);
                    k.hauch.Zu(t + zu + l * .5f, .14f).Zu(t + zu + l, letzte ? .4f : .12f);
                    t += zu + l;
                }
                k.hauch.Zu(t + .1f, 0); t += .12f;
                k.Ein(t, .2f, .6f); if (z.Next(2) == 0) { t += .22f; k.Ein(t, .13f, .7f); t += .16f; } else t += .25f;
                t += .04f; hoch *= k.U(.92f, 1.1f);
            }
            dauer = t + .05f;
            return k;
        }

        /// Ruft nach jemandem: zwei Silben, die zweite lang, am Ende bricht sie
        static Kehle Ruf(Person p, Random z, int f, out float dauer)
        {
            var k = new Kehle(p, z, 'm');
            float hoch = k.U(2.5f, 2.9f), l = k.U(.55f, .8f), t = .02f;
            k.rau.Zu(.01f, .25f); k.nase.Zu(.01f, .7f); k.druck.Zu(.01f, .75f);
            for (int r = 0; r < (f == 2 ? 2 : 1); r++)
            {
                k.nase.Zu(t + .03f, .7f).Zu(t + .07f, 0); k.Mund(t + .09f, f == 1 ? 'o' : 'a'); k.Mund(t + .2f, 'm'); k.Mund(t + .3f, f == 0 ? 'A' : 'ä'); k.Mund(t + .26f + l, '@');
                k.hoehe.Zu(t + .02f, hoch * .8f).Zu(t + .15f, hoch * .86f).Zu(t + .30f, hoch * 1.18f).Zu(t + .25f + l * .6f, hoch * 1.1f).Zu(t + .27f + l * .6f, hoch * (r == 0 ? 1.35f : .9f)).Zu(t + .26f + l, hoch * .7f);
                k.kraft.Zu(t + .02f, .3f).Zu(t + .08f, .85f).Zu(t + .17f, .6f).Zu(t + .21f, .35f).Zu(t + .29f, 1).Zu(t + .26f + l * .7f, .85f).Zu(t + .26f + l, 0);
                k.beben.Zu(t + .3f, .15f).Zu(t + .26f + l, .7f); k.rau.Zu(t + .4f, .35f).Zu(t + .26f + l, .7f); k.hauch.Halt(t + .4f).Zu(t + .26f + l, .5f).Zu(t + .42f + l, 0);
                t += .48f + l; if (f == 2 && r == 0) { k.Ein(t - .04f, .24f, .8f); t += .26f; k.beben.Zu(t, .2f); l *= 1.2f; hoch *= .93f; }
            }
            dauer = t + .1f;
            return k;
        }

        /// Der letzte Atem: Die Stimme fällt ins Knarren, dann geht nur noch Luft, immer weniger. Danach kommt nichts mehr
        static Kehle Tod(Person p, Random z, int f, out float dauer)
        {
            var k = new Kehle(p, z, f == 1 ? '@' : 'a');
            float t = .01f, nass = f is 1 or 3 ? .8f : .15f;
            if (f == 2) { k.Ein(t, .26f, .8f); t += .34f; } // schnappt noch einmal
            float st = k.U(.3f, .55f), aus = k.U(.9f, 1.4f);
            k.Mund(t + .08f, f == 3 ? 'o' : 'a'); k.Mund(t + st, '@'); k.Mund(t + st + aus * .6f, 'r');
            k.hoehe.Zu(t, k.U(1.3f, 1.7f)).Zu(t + st * .5f, .95f).Zu(t + st, .5f).Zu(t + st + .25f, .34f);
            k.kraft.Halt(t).Zu(t + .03f, .7f).Zu(t + st * .5f, .5f).Zu(t + st, .25f).Zu(t + st + .22f, 0);
            k.druck.Zu(t, .5f).Zu(t + st, .25f); k.rau.Zu(t, .3f).Zu(t + st, 1);
            k.schleim.Halt(t).Zu(t + st * .6f, nass).Halt(t + st + aus * .6f).Zu(t + st + aus, nass * .3f);
            k.hauch.Halt(t).Zu(t + .1f, .45f).Zu(t + st + .1f, .6f).Zu(t + st + aus * .5f, .26f).Zu(t + st + aus * .8f, .09f).Zu(t + st + aus, 0);
            dauer = t + st + aus + .1f;
            return k;
        }

        /// Kurzer Nachklang der Häuser, sonst klebt die Stimme trocken im Ohr
        static float[] Strasse(float[] x, float rate, Random z, float stark)
        {
            var aus = new float[x.Length + (int)(.45f * rate)];
            Array.Copy(x, aus, x.Length);
            var dumpf = new float[x.Length]; float lp = 0, tief = 0;
            for (int i = 0; i < x.Length; i++) { lp += (x[i] - lp) * .42f; tief += (lp - tief) * .06f; dumpf[i] = lp - tief; }
            for (int e = 0; e < 26; e++)
            {
                float t = .018f + .40f * (float)Math.Pow((e + z.NextDouble()) / 26, 1.5), g = stark * E(-t * 7.5f) * (z.Next(2) == 0 ? 1 : -1) * (.7f + .6f * (float)z.NextDouble());
                int o = (int)(t * rate);
                for (int i = 0; i < x.Length && o + i < aus.Length; i++) aus[o + i] += dumpf[i] * g;
            }
            return aus;
        }

        // ---------- Körper ----------
        /// einschlag · helm · fall · waffenfall
        public static float[] Koerper(string art, int fassung, float rate = RATE)
        {
            var z = new Random(art.Length * 977 + art[0] * 31 + fassung);
            float U(float a, float b) => a + (float)z.NextDouble() * (b - a);
            var d = new float[(int)((art switch { "einschlag" => .36f, "helm" => .55f, "fall" => 1.3f, _ => 1.15f }) * rate)];
            // Rauschen, das beim Abklingen dumpfer wird
            void Rausch(float ab, float lang, float hz, float laut, float an = .0006f, float unten = 0)
            {
                int o = (int)(ab * rate); float l1 = 0, l2 = 0, h = 0, kh = 1 - E(-TAU * unten / rate);
                for (int i = 0; i < lang * 1.5f * rate && o + i < d.Length; i++)
                {
                    float t = i / rate, q = t / lang, k = 1 - E(-TAU * Math.Min(hz * (1 - .55f * Math.Min(1, q)), rate * .4f) / rate);
                    l1 += ((float)z.NextDouble() * 2 - 1 - l1) * k; l2 += (l1 - l2) * k; h += (l2 - h) * kh;
                    d[o + i] += (l2 - h) * laut * E(-4.6f * q) * Math.Min(1, t / an);
                }
            }
            void Ton(float ab, float f0, float f1, float lang, float laut, float an = .0006f)
            {
                int o = (int)(ab * rate); double ph = 0;
                for (int i = 0; i < lang * 1.5f * rate && o + i < d.Length; i++)
                {
                    float t = i / rate, q = Math.Min(1, t / lang); ph += TAU * (f1 + (f0 - f1) * E(-5 * q)) / rate;
                    d[o + i] += S(ph) * laut * E(-4.6f * t / lang) * Math.Min(1, t / an);
                }
            }
            void Nass(float ab, float bis, int zahl, float laut) { for (int i = 0; i < zahl; i++) { float f = U(480, 1500); Ton(U(ab, bis), f, f * U(1.3f, 1.9f), U(.008f, .02f), laut * U(.3f, 1), .002f); } }
            void Schale(float ab, float hz, float laut, float lang) // Helm: harte Schale, schiefe Eigentöne, rasch gedämpft
            {
                Rausch(ab, .006f, 9500, 1.5f * laut, .0001f, 1200);
                foreach (var (f, g, l) in new[] { (1f, .55f, 1f), (1.72f, .5f, .8f), (2.63f, .42f, .62f), (3.81f, .30f, .45f), (5.3f, .16f, .3f) }) Ton(ab, hz * f * U(.96f, 1.04f) * 1.015f, hz * f, lang * l, g * laut * U(.7f, 1.2f), .0002f);
            }
            float ziel;
            switch (art)
            {
                case "einschlag": // dumpf und kurz: Weste, Fleisch, Luft
                    Ton(0, U(150, 185), U(58, 72), .10f, 1.1f); Rausch(0, .055f, U(620, 900), 3.2f); Rausch(0, .012f, 3800, .9f, .0002f, 500);
                    Nass(.006f, .06f, 7, .16f); Rausch(.02f, .11f, 2600, .28f, .012f, 700);
                    ziel = -17; break;
                case "helm":
                    Schale(0, U(820, 1060), 1, U(.10f, .15f)); Ton(0, 240, 110, .05f, .6f); Rausch(.002f, .04f, 900, 1.2f);
                    Nass(.012f, .07f, 5, .12f); Schale(U(.05f, .09f), U(1500, 2100), .10f, .05f); // Riemen, Visier
                    ziel = -15; break;
                case "fall": // Knie, Rumpf, zuletzt der Helm; die Ausrüstung schlägt nach
                {
                    float b = U(.10f, .2f), c = b + U(.07f, .16f);
                    Ton(0, 120, 62, .09f, .5f); Rausch(0, .08f, 520, 1.6f, .003f);
                    Ton(b, U(92, 108), 44, .17f, 1); Rausch(b, .14f, 430, 3.4f, .003f); Rausch(b, .09f, 1700, .7f, .003f, 400);
                    Schale(c, U(700, 900), fassung % 2 == 0 ? .30f : .18f, .07f); Ton(c, 180, 90, .06f, .5f);
                    for (int i = 0; i < 9; i++) Ton(b + U(0, .3f), U(1700, 4300), U(1700, 4300), U(.012f, .03f), U(.02f, .07f));
                    Rausch(.02f, .6f, 2400, .20f, .05f, 900); Rausch(c + .12f, .3f, 1800, .12f, .08f, 700); // Stoff, ein Arm rutscht nach
                    ziel = -18; break;
                }
                default: // Waffe: Stahl und Kunststoff auf Pflaster, springt ein paarmal
                {
                    float t = .005f, g = 1, hz = U(430, 560);
                    for (int s = 0; s < 4; s++)
                    {
                        Rausch(t, .018f, 5200, 1.3f * g, .0002f, 500); Ton(t, 260, 130, .05f, .55f * g);
                        foreach (float f in new[] { 1, 1.93f, 3.1f, 4.7f, 7.2f }) Ton(t, hz * f * U(.97f, 1.03f), hz * f * U(.97f, 1.03f), U(.05f, .13f) / (float)Math.Sqrt(f), .28f * g * U(.5f, 1));
                        Rausch(t + .03f, .05f, 6500, .18f * g, .01f, 2200); // Riemen und Bügel
                        t += U(.13f, .2f) * (float)Math.Pow(.72, s) + .03f; g *= U(.38f, .6f);
                    }
                    Rausch(t, .16f, 3000, .22f, .02f, 900); // rutscht aus
                    ziel = -18; break;
                }
            }
            float lp = 0; for (int i = 0; i < d.Length; i++) { lp += (d[i] - lp) * TAU * 32 / rate; d[i] = (float)Math.Tanh((d[i] - lp) * .9f); }
            return Fertig(d, rate, ziel, .08f);
        }

        static float[] Fertig(float[] d, float rate, float ziel, float aus)
        {
            int an = (int)(.0015f * rate), e = (int)(aus * rate);
            for (int i = 0; i < an && i < d.Length; i++) d[i] *= i / (float)an;
            for (int i = 0; i < e && i < d.Length; i++) { float k = i / (float)e; d[d.Length - 1 - i] *= k * k * (3 - 2 * k); }
            return Lautheit.Bringe(d, 1, rate, ziel, .86f);
        }
    }
}
