using System;

namespace Sternensprung
{
    /// Alle Töne von Sternensprung aus Code: kleine Glocken, Marimba, Hüpfer, Staub und eine leise Musik je Level.
    /// Keine Unity-Aufrufe und kein neuer Speicher beim Rechnen. Ein Faden meldet Töne an, der Audio-Faden holt sie ab
    public sealed class SternMischung
    {
        public enum Klang { Sinus, Glocke, Marimba, Weich, Rauschen, Blase, Bass, Flaeche, Trommel }
        struct Note { public Klang art; public float hz, nach, laut, seite, dauer, wartet, zeit, phase, phase2, zustand; public bool an; }

        const int STIMMEN = 56, RING = 128;
        readonly Note[] stimmen = new Note[STIMMEN], ring = new Note[RING];
        volatile int schreib, lies;
        readonly float dt;
        readonly float[] echoL, echoR; int e1;
        // Kleiner heller Raum hinter Glocken und Marimba: vier Schleifen verschiedener Länge, gegenseitig verflochten
        readonly float[][] raum = new float[4][]; readonly int[] raumStelle = new int[4]; readonly float[] raumTief = new float[4];
        uint zufall = 7919;
        /// 0…1
        public volatile float Musik = .5f, Laut = .8f, Dumpf;
        public volatile int Stueck;
        float dumpfL, dumpfR, dumpf, musikLaut;
        double schlag; int sechzehntel = -1;

        public SternMischung(int rate)
        {
            dt = 1f / Math.Max(8000, rate);
            echoL = new float[(int)(.27f / dt)]; echoR = new float[(int)(.27f / dt)];
            float[] sek = { .0297f, .0371f, .0411f, .0437f };
            for (int i = 0; i < 4; i++) raum[i] = new float[(int)(sek[i] / dt)];
        }

        // ---------- Anmelden (Haupt-Faden) ----------
        public void Ton(Klang art, float hz, float dauer, float laut, float nach = 0, float wartet = 0, float seite = 0)
        {
            int s = schreib, n = (s + 1) % RING;
            if (n == lies) return;
            ring[s] = new Note { art = art, hz = hz, nach = nach > 0 ? nach : hz, dauer = dauer, laut = laut, wartet = wartet, seite = seite, an = true };
            schreib = n;
        }
        static float Hz(int halbton) => 440 * (float)Math.Pow(2, (halbton - 69) / 12.0);
        static readonly int[] LEITER = { 0, 2, 4, 7, 9 };

        /// Ereignisse aus Lauf.Ereignis
        public void Spiele(string was, float wert)
        {
            float bunt = 1 + (Zufall() - .5f) * .06f; // jedes Mal eine Spur anders, sonst nervt es
            switch (was)
            {
                case "sprung": Ton(Klang.Blase, 330 * bunt, .14f, .26f, 620 * bunt); break;
                case "doppel": Ton(Klang.Blase, 440 * bunt, .16f, .26f, 900 * bunt); Ton(Klang.Glocke, 1320 * bunt, .25f, .05f, 0, .03f); break;
                case "salto": Ton(Klang.Blase, 380 * bunt, .24f, .28f, 1150 * bunt); Ton(Klang.Rauschen, 900, .2f, .1f, 2600); break;
                case "weit": Ton(Klang.Blase, 260 * bunt, .22f, .28f, 700 * bunt); Ton(Klang.Rauschen, 600, .25f, .12f, 1800); break;
                case "wand": Ton(Klang.Marimba, 392 * bunt, .16f, .3f); Ton(Klang.Blase, 420 * bunt, .15f, .2f, 780); break;
                case "dash": Ton(Klang.Rauschen, 500, .22f, .55f, 3200); Ton(Klang.Blase, 300 * bunt, .16f, .12f, 760 * bunt); break;
                case "trampolin": Ton(Klang.Blase, 180, .4f, .4f, 720); Ton(Klang.Marimba, 262, .3f, .22f); break;
                case "landen": Ton(Klang.Rauschen, 260 + wert * 8, .09f, Math.Min(.30f, .06f + wert * .013f), 120); if (wert > 8) Ton(Klang.Sinus, 110, .1f, Math.Min(.3f, wert * .014f), 60); break;
                case "stampfStart": Ton(Klang.Blase, 700, .16f, .2f, 300); break;
                case "stampf": Ton(Klang.Sinus, 130, .3f, .5f, 42); Ton(Klang.Rauschen, 700, .22f, .32f, 140); break;
                case "knacks": for (int i = 0; i < 4; i++) Ton(Klang.Rauschen, 1200 + i * 230, .035f, .2f, 700, i * .05f + Zufall() * .02f); break;
                case "quietsch": Ton(Klang.Rauschen, 1500, .12f, .08f, 1000); break;
                case "schritt": // Metall klingt nach, Holz pocht, Gras raschelt nur
                    Ton(Klang.Rauschen, (wert > 1.5f ? 1500 : wert > .5f ? 800 : 1100) * bunt, .06f, .30f + .10f * Zufall(), 300);
                    Ton(Klang.Sinus, (wert > .5f ? 210 : 130) * bunt, .06f, wert > .5f ? .10f : .06f, 80);
                    if (wert > 1.5f) Ton(Klang.Glocke, 1150 * bunt, .09f, .025f);
                    break;
                case "muenze": Ton(Klang.Glocke, Hz(83 + LEITER[(int)wert % 5]), .3f, .15f); Ton(Klang.Glocke, Hz(88 + LEITER[(int)wert % 5]), .4f, .13f, 0, .06f); break;
                case "stern": // jeder Stern eine Stufe höher
                    int basis = 67 + LEITER[(int)wert % 5] + 12 * ((int)wert / 5 % 2);
                    for (int i = 0; i < 4; i++) Ton(Klang.Glocke, Hz(basis + new Stufe(i).Halb), .7f, .22f, 0, i * .07f, i * .3f - .45f);
                    break;
                case "alleSterne": for (int i = 0; i < 8; i++) Ton(Klang.Glocke, Hz(72 + LEITER[i % 5] + 12 * (i / 5)), .9f, .18f, 0, .45f + i * .08f, i % 2 - .5f); break;
                case "checkpoint": Ton(Klang.Marimba, Hz(67), .4f, .34f); Ton(Klang.Marimba, Hz(72), .4f, .34f, 0, .1f); Ton(Klang.Glocke, Hz(79), .9f, .2f, 0, .2f); break;
                case "stachel": Ton(Klang.Weich, 520, .26f, .34f, 190); Ton(Klang.Rauschen, 1500, .1f, .2f, 500); break;
                case "absturz": Ton(Klang.Blase, 760, .55f, .3f, 130); break;
                case "zurueck": Ton(Klang.Glocke, Hz(72), .4f, .14f); Ton(Klang.Glocke, Hz(79), .5f, .14f, 0, .08f); break;
                case "ziel":
                {
                    int[] m = { 60, 64, 67, 72, 71, 72, 76, 79 };
                    for (int i = 0; i < m.Length; i++) { float t = i * .13f + (i > 3 ? .1f : 0); Ton(Klang.Marimba, Hz(m[i]), .6f, .32f, 0, t); Ton(Klang.Glocke, Hz(m[i] + 12), .9f, .14f, 0, t); }
                    foreach (int h in new[] { 60, 64, 67, 72 }) Ton(Klang.Weich, Hz(h), 1.8f, .14f, 0, 1.2f);
                    break;
                }
                case "rakete": Ton(Klang.Rauschen, 420, .5f, .5f, 90, 0, wert); Ton(Klang.Sinus, 90, .22f, .22f, 40, 0, wert); Ton(Klang.Rauschen, 3800, .7f, .14f, 2000, .1f, wert); break;
                case "klick": Ton(Klang.Marimba, Hz(79), .12f, .2f); break;
                case "wahl": Ton(Klang.Marimba, Hz(72 + LEITER[(int)wert % 5]), .14f, .16f); break;
            }
        }
        readonly struct Stufe { readonly int i; public Stufe(int n) => i = n; public int Halb => i == 0 ? 0 : i == 1 ? 4 : i == 2 ? 7 : 12; }
        float Zufall() { zufall = zufall * 1664525u + 1013904223u; return (zufall >> 9) / 8388608f; }

        // ---------- Musik ----------
        // Je Stück: Grundton, Schläge je Minute, vier Akkorde (Grundton in Halbtönen, Moll?), Motiv als Stufen der Leiter (−1 = Pause)
        static readonly int[] GRUND = { 53, 50, 57, 52 }, TEMPO = { 104, 112, 92, 120 };
        static readonly int[][] AKKORD = { new[] { 0, 7, 9, 5 }, new[] { 0, 5, 9, 7 }, new[] { 9, 5, 0, 7 }, new[] { 9, 7, 5, 7 } };
        static readonly int[][] MOTIV =
        {
            new[] { 4, -1, 2, 3, -1, 2, -1, 1, 2, -1, 0, -1, -1, -1, 1, -1, 4, -1, 2, 3, -1, 5, -1, 4, 3, -1, 2, -1, -1, -1, -1, -1 },
            new[] { 5, -1, 4, -1, 2, -1, 4, -1, 3, -1, -1, 2, 1, -1, -1, -1, 5, -1, 4, -1, 6, -1, 5, -1, 4, -1, -1, 2, 3, -1, -1, -1 },
            new[] { 2, -1, -1, 4, -1, -1, 3, -1, -1, -1, 2, -1, 1, -1, -1, -1, 2, -1, -1, 4, -1, -1, 6, -1, -1, -1, 5, -1, 4, -1, -1, -1 },
            new[] { 4, 4, -1, 5, -1, 4, 2, -1, 3, -1, 4, -1, 2, -1, 1, -1, 4, 4, -1, 5, -1, 7, 6, -1, 5, -1, 4, -1, 5, -1, -1, -1 },
        };
        void Nur(Klang a, float hz, float dauer, float laut, float seite)
        {
            for (int i = 0; i < STIMMEN; i++)
                if (!stimmen[i].an) { stimmen[i] = new Note { art = a, hz = hz, nach = hz, dauer = dauer, laut = laut * musikLaut * (.62f + .16f * Zufall()), seite = seite, an = true }; return; }
        }
        void Takt(int n)
        {
            int s = ((Stueck % 4) + 4) % 4, takt = n / 16, k = n % 16, akkord = AKKORD[s][takt % 4], grund = GRUND[s];
            bool moll = akkord is 9 or 2 or 4; int terz = moll ? 3 : 4;
            if (k == 0 || k == 10) Nur(Klang.Bass, Hz(grund - 12 + akkord % 12), k == 0 ? .6f : .4f, k == 0 ? .52f : .42f, 0);
            if (k == 0 || k == 8 && takt % 4 == 3) Nur(Klang.Trommel, 48, .20f, .34f, 0);
            if (k == 0) for (int i = 0; i < 3; i++) Nur(Klang.Flaeche, Hz(grund + 12 + akkord + (i == 1 ? terz : i == 2 ? 7 : 0) - (akkord > 6 ? 12 : 0)), 60f / TEMPO[s] * 4.6f, .10f, i * .5f - .5f);
            // Begleitung: gebrochener Akkord auf der Marimba, setzt alle acht Takte zwei aus
            if (k % 2 == 0 && takt % 8 < 6) { int i = k / 2 % 4; Nur(Klang.Marimba, Hz(grund + 12 + akkord % 12 + (i == 1 ? terz : i == 2 ? 7 : i == 3 ? 12 : 0)), .26f, k % 4 == 0 ? .17f : .12f, (i - 1.5f) * .4f); }
            if (k % 2 == 0) Nur(Klang.Rauschen, 7200, k % 4 == 2 ? .05f : .025f, k % 4 == 2 ? .075f : .03f, .35f); // Schüttelei
            if (k % 8 == 4 && takt % 8 > 1) Nur(Klang.Rauschen, 2100, .06f, .085f, -.2f); // Besen
            // Melodie: zwei Takte Motiv, erst nach vier Takten; im zweiten Durchgang spielt die Marimba eine Oktave tiefer mit
            if (takt % 16 < 4 || takt % 16 >= 12 && takt % 2 == 1) return;
            int m = MOTIV[s][n % 32]; if (m < 0) return;
            int ton = grund + 24 + LEITER[m % 5] + 12 * (m / 5);
            Nur(Klang.Glocke, Hz(ton), .6f, .20f, -.15f);
            if (takt % 16 >= 8) Nur(Klang.Marimba, Hz(ton - 12), .4f, .12f, .25f);
        }

        // ---------- Rechnen (Audio-Faden) ----------
        public void Naechster(out float l, out float r)
        {
            while (lies != schreib)
            {
                var n = ring[lies]; lies = (lies + 1) % RING; int frei = 0; float alt = -1;
                for (int i = 0; i < STIMMEN; i++) { if (!stimmen[i].an) { frei = i; break; } float a = stimmen[i].zeit / stimmen[i].dauer; if (a > alt) { alt = a; frei = i; } }
                stimmen[frei] = n;
            }
            musikLaut += (Musik - musikLaut) * dt * 2;
            schlag += dt * TEMPO[((Stueck % 4) + 4) % 4] / 15.0;
            // Leichter Schwung: Jedes zweite Sechzehntel kommt etwas später
            int jetzt = (int)schlag; if ((jetzt & 1) == 1 && schlag - jetzt < .16) jetzt--;
            if (musikLaut > .01f && jetzt != sechzehntel) { sechzehntel = jetzt; Takt(sechzehntel); }
            l = r = 0; float nassL = 0, nassR = 0;
            for (int i = 0; i < STIMMEN; i++)
            {
                ref var n = ref stimmen[i];
                if (!n.an) continue;
                if (n.wartet > 0) { n.wartet -= dt; continue; }
                float y = Rechne(ref n) * n.laut, li = y * Math.Min(1, 1 - n.seite), re = y * Math.Min(1, 1 + n.seite);
                l += li; r += re;
                if (n.art is Klang.Glocke or Klang.Marimba) { nassL += re; nassR += li; }
            }
            float eL = echoL[e1], eR = echoR[e1];
            echoL[e1] = nassL * .32f + eR * .34f; echoR[e1] = nassR * .32f + eL * .34f; e1 = (e1 + 1) % echoL.Length;
            l += eL; r += eR;
            float s0 = 0, s1 = 0, rein = (nassL + nassR) * .22f + (eL + eR) * .2f;
            for (int i = 0; i < 4; i++)
            {
                var p = raum[i]; int o = raumStelle[i]; float y = p[o];
                raumTief[i] += (y - raumTief[i]) * .5f; p[o] = rein + raumTief[i] * .80f + 1e-18f;
                if (++o == p.Length) o = 0; raumStelle[i] = o;
                if ((i & 1) == 0) s0 += y; else s1 += y;
            }
            l += s0 * .34f; r += s1 * .34f;
            // Pause und Absturz: alles etwas dumpfer
            dumpf += (Dumpf - dumpf) * dt * 8; float k = 1 - .93f * dumpf;
            dumpfL += (l - dumpfL) * k; dumpfR += (r - dumpfR) * k;
            l = Weich(dumpfL * Laut * 1.35f); r = Weich(dumpfR * Laut * 1.35f);
        }
        /// Leise Werte fast unverändert, zusammen nie über 0,95
        static float Weich(float x) => .95f * (float)Math.Tanh(x);
        /// Sinus als Näherung, Phase in Umdrehungen
        static float Sin(float p)
        {
            p = (p - (int)p) * 2 - 1;
            float y = -4 * p * (1 - (p < 0 ? -p : p));
            return y * (.775f + .225f * (y < 0 ? -y : y));
        }
        float Rechne(ref Note n)
        {
            float u = n.zeit / n.dauer;
            if (u >= 1) { n.an = false; return 0; }
            n.zeit += dt;
            float hz = n.hz + (n.nach - n.hz) * u, auf = Math.Min(1, n.zeit * 400), ab = 1 - u;
            const float V = 6.2831853f;
            if (n.art == Klang.Rauschen)
            {
                // Rauschen durch einen Schwingfilter bei hz
                float f = Math.Min(1.2f, V * hz * dt), x = Zufall() * 2 - 1;
                n.phase += f * n.zustand; n.zustand += f * (x - n.phase - n.zustand * .9f);
                return n.zustand * auf * ab * ab * 1.6f;
            }
            n.phase += hz * dt; if (n.phase > 1) n.phase -= 1;
            float s = Sin(n.phase);
            switch (n.art)
            {
                case Klang.Glocke:
                    n.phase2 += hz * 2.756f * dt; if (n.phase2 > 1) n.phase2 -= 1;
                    return (s + Sin(n.phase2) * .35f * ab * ab * ab) * auf * (float)Math.Exp(-4.5f * u) * Math.Min(1, ab * 8);
                case Klang.Marimba:
                    n.phase2 += hz * 3.98f * dt; if (n.phase2 > 1) n.phase2 -= 1;
                    return (s + Sin(n.phase2) * .5f * (float)Math.Exp(-u * 22)) * auf * (float)Math.Exp(-5 * u) * Math.Min(1, ab * 8);
                case Klang.Bass: // gezupft: Obertöne sterben zuerst
                    return (s + Sin(n.phase * 2) * .45f * ab * ab + Sin(n.phase * 3) * .28f * ab * ab * ab * ab) * Math.Min(1, n.zeit * 220) * (float)Math.Exp(-2.6f * u) * Math.Min(1, ab * 8);
                case Klang.Flaeche: // zwei leicht verstimmte Stimmen, weich auf und ab
                    n.phase2 += hz * 1.0045f * dt; if (n.phase2 > 1) n.phase2 -= 1;
                    return (s + Sin(n.phase2) + (Sin(n.phase * 2) + Sin(n.phase2 * 2)) * .22f + Sin(n.phase2 * 3) * .10f) * .5f * Math.Min(1, u * 5) * Math.Min(1, ab * 5);
                case Klang.Trommel: // weicher Fußtritt: fällt schnell in die Tiefe
                    n.phase2 += hz * (1 + 2.4f * (float)Math.Exp(-n.zeit * 45)) * dt; if (n.phase2 > 1) n.phase2 -= 1;
                    return Sin(n.phase2) * auf * ab * ab;
                case Klang.Weich: return (s + Sin(n.phase * 2) * .25f) * Math.Min(1, u * 6) * Math.Min(1, ab * 3);
                case Klang.Blase: return (s + Sin(n.phase * 2) * .18f) * auf * ab;
                default: return s * auf * ab * ab;
            }
        }
    }
}
