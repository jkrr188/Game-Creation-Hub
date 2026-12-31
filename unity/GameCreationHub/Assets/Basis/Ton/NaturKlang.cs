using System;

namespace Basis.Ton
{
    /// <summary>
    /// Leise Umgebung, komplett berechnet: Blätter im Abendwind, Vögel (Amsel, Rotkehlchen, Ringeltaube) mit Waldhall,
    /// Publikum mit Gemurmel, Jubel, Klatschen und Pfiffen. Stereo, ohne Unity-Aufrufe, ohne neuen Speicher im Audio-Thread.
    /// </summary>
    public sealed class NaturKlang
    {
        const int STIMMEN = 14, VOEGEL = 4, Takt = 32;

        /// <summary>0 = offene Wiese, 1 = mitten im Wald.</summary>
        public volatile float Wald = .5f;
        /// <summary>0 = Zuschauer weit weg, 1 = direkt an der Tribüne.</summary>
        public volatile float Publikum;
        /// <summary>Wo die Zuschauer stehen: −1 links … 1 rechts.</summary>
        public volatile float Seite;
        /// <summary>1 = im Helm: Umgebung dumpfer und leiser.</summary>
        public volatile float Innen;
        public volatile float Laut = 1f;

        readonly float rate, dt, kWeich, kAuf, kBoe, kKlatsch, kHelm, kFern;
        volatile float jubelWunsch;
        float wald, nah, seite, innen, leise, boe, boeZiel, jubel, jubelZiel, jubelZeit, klatschL, klatschR, helmL, helmR, tiefL, tiefR, pfiffZeit, pfiffPhase, pfiffDauer, pfiffHz, fernL, fernR;
        int bisRegel, bisBoe; uint zufall;
        Filter blattL, blattR, laubL, laubR, klatschFL, klatschFR, massL, massR;
        readonly Stimme[] stimmen = new Stimme[STIMMEN]; readonly Vogel[] voegel = new Vogel[VOEGEL];
        readonly float[] hallL, hallR; readonly int maske, h1, h2, h3, h4; int stelle;

        // Sänger im Publikum: Stimmband-Puls durch zwei Formanten, Silbe für Silbe neu gewürfelt
        struct Stimme { public float grund, hz, zielHz, phase, pegel, zielPegel, links, rechts, bis; public Filter f1, f2; }
        struct Vogel { public int art, rest, silbe; public float bis, zeit, dauer, von, nach, trill, tiefe, phase, staerke, links, rechts; }

        public NaturKlang(int abtastrate, int saat = 5)
        {
            if (abtastrate < 8000) throw new ArgumentOutOfRangeException(nameof(abtastrate));
            rate = abtastrate; dt = 1f / rate; zufall = unchecked((uint)saat * 2654435761u) | 1u; float K(float sek) => 1f - (float)Math.Exp(-1.0 / (sek * rate));
            kWeich = K(.35f); kAuf = K(.018f); kBoe = K(1.1f); kKlatsch = K(.006f); kHelm = K(1 / (6.2832f * 900)); kFern = K(1 / (6.2832f * 2600));
            blattL.Stelle(3100, .5f, rate); blattR.Stelle(3500, .5f, rate); laubL.Stelle(620, .5f, rate); laubR.Stelle(540, .5f, rate); klatschFL.Stelle(1500, 1.1f, rate); klatschFR.Stelle(1750, 1.1f, rate); massL.Stelle(700, .7f, rate); massR.Stelle(760, .7f, rate);
            int g = 1024; while (g < rate * .3f) g *= 2; hallL = new float[g]; hallR = new float[g]; maske = g - 1; h1 = (int)(.0713f * rate); h2 = (int)(.1371f * rate); h3 = (int)(.0897f * rate); h4 = (int)(.1693f * rate);
            for (int i = 0; i < STIMMEN; i++) { bool frau = i % 3 == 0; stimmen[i].grund = (frau ? 195f : 112f) * (1f + .22f * Rausch()); stimmen[i].hz = stimmen[i].zielHz = stimmen[i].grund; float q = Rausch(); stimmen[i].links = .5f - .4f * q; stimmen[i].rechts = .5f + .4f * q; stimmen[i].bis = Zufall(); stimmen[i].f1.Stelle(600, 5, rate); stimmen[i].f2.Stelle(1300, 6, rate); }
            for (int i = 0; i < VOEGEL; i++) { voegel[i].art = i == 3 ? 0 : i; float q = i == 0 ? -.6f : i == 1 ? .7f : i == 2 ? .15f : -.1f; voegel[i].links = .5f - .45f * q; voegel[i].rechts = .5f + .45f * q; voegel[i].staerke = i == 3 ? .35f : 1f; voegel[i].bis = .4f + i * 2.3f; }
        }

        /// <summary>Jubel brandet auf und klingt aus. Neuer, stärkerer Jubel hebt einen laufenden an.</summary>
        /// <param name="staerke">0…1: 0,3 = ein paar Rufe, 1 = alle stehen</param>
        public void Jubel(float staerke) { staerke = Anteil(staerke); if (staerke > jubelWunsch) jubelWunsch = staerke; }

        float Rausch() { zufall ^= zufall << 13; zufall ^= zufall >> 17; zufall ^= zufall << 5; return (int)zufall * (1f / 2147483648f); }
        float Zufall() => .5f + .5f * Rausch();
        static float Anteil(float x) => x > 0f ? x < 1f ? x : 1f : 0f;
        static float Pegel(float x) => x > 0f ? x < 2f ? x : 2f : 0f;       // der Regler geht über 100 %, der Deckel hält die Spitzen
        static float Sinus(float p) { p = p * 2f - 1f; float y = 4f * p * (1f - (p < 0f ? -p : p)); return y * (.775f + .225f * (y < 0 ? -y : y)); }

        /// <summary>Addiert den Klang auf den Puffer (verschränkte Kanäle).</summary>
        public void Fuelle(float[] daten, int kanaele)
        {
            if (kanaele < 1) return; float ziel = Pegel(Laut); if (ziel <= 0f && leise < 1e-4f) return;
            for (int i = 0; i + kanaele <= daten.Length; i += kanaele) { Naechster(out float l, out float r); if (kanaele == 1) daten[i] += (l + r) * .5f; else for (int k = 0; k < kanaele; k++) daten[i + k] += (k & 1) == 0 ? l : r; }
        }

        void Regle()
        {
            bisRegel = Takt; const float T = Takt; float w = jubelWunsch; if (w > 0f) { jubelWunsch = 0f; jubelZiel = Math.Max(w, jubelZiel); jubelZeit = Math.Max(jubelZeit, .9f + 1.9f * w); if (w > .45f && pfiffZeit <= 0f) { pfiffDauer = pfiffZeit = .55f; pfiffHz = 1900f + 500f * Zufall(); } }
            jubelZeit -= T * dt; if (jubelZeit <= 0f) jubelZiel = 0f; jubel += (jubelZiel - jubel) * T * dt / (jubelZiel > jubel ? .16f : 1.1f);
            pfiffZeit -= T * dt; if (jubel > .35f && pfiffZeit < -.5f && Zufall() < .0012f) { pfiffDauer = pfiffZeit = .35f + .4f * Zufall(); pfiffHz = 1800f + 700f * Zufall(); }
            if ((bisBoe -= Takt) <= 0) { bisBoe = (int)(rate * (1.2f + 2.5f * Zufall())); boeZiel = Zufall(); }

            for (int i = 0; i < STIMMEN; i++)
            {
                ref var s = ref stimmen[i]; s.bis -= T * dt; if (s.bis > 0f) { s.hz += (s.zielHz - s.hz) * T * dt / .07f; continue; }
                float laut = jubel * (.6f + .8f * Zufall()); bool ruft = Zufall() < laut;
                s.bis = ruft ? .30f + .55f * Zufall() : .09f + .16f * Zufall(); s.zielPegel = ruft ? .9f + .8f * Zufall() : Zufall() < .42f ? 0f : .12f + .25f * Zufall();
                s.zielHz = s.grund * (ruft ? 1.7f + .9f * Zufall() : 1f + .18f * Rausch()); // „Jaaa!“ liegt gut eine Quinte über der Sprechstimme und fällt am Ende
                float offen = Zufall(); s.f1.Stelle(ruft ? 720f + 220f * offen : 330f + 420f * offen, 5f, rate); s.f2.Stelle(ruft ? 1150f + 450f * Zufall() : 850f + 1200f * Zufall(), 6f, rate);
            }
            for (int i = 0; i < VOEGEL; i++) { ref var v = ref voegel[i]; v.bis -= T * dt; if (v.bis <= 0f) Singe(ref v); }
        }

        // Nächste Silbe. Eine Strophe hat ein paar Silben, danach ist länger Ruhe
        void Singe(ref Vogel v)
        {
            if (v.rest <= 0) { v.rest = v.art == 0 ? 4 + (int)(4 * Zufall()) : v.art == 1 ? 9 + (int)(8 * Zufall()) : 5; v.silbe = 0; v.bis = v.art == 0 ? 2.5f + 4f * Zufall() : v.art == 1 ? 4f + 5f * Zufall() : 7f + 8f * Zufall(); return; }
            v.rest--; v.zeit = 0f; v.trill = 0f; v.tiefe = 0f;
            if (v.art == 0) { float h = 1700f + 1100f * Zufall(); v.von = h; v.nach = h * (1f + .28f * Rausch()); v.dauer = .13f + .20f * Zufall(); if (v.rest == 0) { v.von *= 2.1f; v.nach = v.von * 1.2f; v.trill = 38f; v.tiefe = .12f; v.dauer = .22f; } v.bis = v.dauer + .05f + .09f * Zufall(); }   // Amsel: flötend, am Ende ein Zwitschern
            else if (v.art == 1) { float h = 5600f - 1900f * v.silbe / 16f + 900f * Rausch(); v.von = h; v.nach = h * (.78f + .3f * Zufall()); v.dauer = .045f + .07f * Zufall(); v.bis = v.dauer + .015f + .04f * Zufall(); } // Rotkehlchen: hoch und perlend, fällt ab
            else { bool lang = v.silbe == 1 || v.silbe == 2; v.von = lang ? 505f : 460f; v.nach = v.von * .95f; v.dauer = lang ? .48f : .2f; v.trill = 24f; v.tiefe = .012f; v.bis = v.dauer + .10f; }   // Ringeltaube: gu-guuh-guuh-gu-gu
            v.silbe++;
        }

        public void Naechster(out float l, out float r)
        {
            if (--bisRegel <= 0) Regle();
            wald += (Anteil(Wald) - wald) * kWeich; nah += (Anteil(Publikum) - nah) * kWeich; innen += (Anteil(Innen) - innen) * kAuf; leise += (Pegel(Laut) - leise) * kAuf; boe += (boeZiel - boe) * kBoe;
            float s0 = Seite; seite += ((s0 >= -1f ? s0 <= 1f ? s0 : 1f : -1f) - seite) * kWeich; float ra = Rausch(), rb = Rausch();

            // Blätter: helles Rascheln schwillt mit der Böe, darunter das Rauschen der Kronen
            float b = (.25f + .75f * boe * boe) * (.35f + .65f * wald); l = blattL.Band(ra) * b * .060f + laubL.Band(ra) * b * .060f; r = blattR.Band(rb) * b * .060f + laubR.Band(rb) * b * .060f;

            // Vögel, mit Waldhall: zwei Rückwürfe über Kreuz
            float vl = 0f, vr = 0f; for (int i = 0; i < VOEGEL; i++)
            {
                ref var v = ref voegel[i]; if (v.zeit >= v.dauer) continue; v.zeit += dt; float q = Math.Min(1f, v.zeit / v.dauer), hz = v.von + (v.nach - v.von) * q; if (v.trill > 0f) { float t = v.zeit * v.trill; hz *= 1f + v.tiefe * Sinus(t - (int)t); }
                v.phase += hz * dt; if (v.phase >= 1f) v.phase -= 1f; float h = 4f * q * (1f - q), y = Sinus(v.phase) * h * (v.art == 2 ? .034f : .034f) * v.staerke; vl += y * v.links; vr += y * v.rechts;
            }
            vl *= .3f + .7f * wald; vr *= .3f + .7f * wald; stelle = (stelle + 1) & maske; float el = hallL[(stelle - h1) & maske] + hallR[(stelle - h4) & maske] * .7f, er = hallR[(stelle - h3) & maske] + hallL[(stelle - h2) & maske] * .7f;
            fernL += (el - fernL) * kFern; fernR += (er - fernR) * kFern; hallL[stelle] = vl + fernR * .38f + 1e-18f; hallR[stelle] = vr + fernL * .38f + 1e-18f; l += vl * .7f + fernL * .55f; r += vr * .7f + fernR * .55f;

            // Publikum
            float da = .04f + .96f * nah * nah; if (da * (1f + jubel) > .041f || jubel > .01f)
            {
                float pl = 0f, pr = 0f, hauch = ra * .05f; for (int i = 0; i < STIMMEN; i++)
                {
                    ref var s = ref stimmen[i]; s.pegel += (s.zielPegel - s.pegel) * kAuf * .5f; s.phase += s.hz * dt; if (s.phase >= 1f) s.phase -= 1f;
                    float p = s.phase, puls = (p < .4f ? 6.25f * p * (.4f - p) * 4f : 0f) - .27f + hauch, y = (s.f1.Band(puls) + s.f2.Band(puls) * .7f) * s.pegel; pl += y * s.links; pr += y * s.rechts;
                }
                float masse = jubel * jubel; pl += massL.Band(rb) * (.10f + .9f * masse); pr += massR.Band(ra) * (.10f + .9f * masse);   // die vielen, die man nicht einzeln hört
                float dichte = jubel * 95f * dt; if (Zufall() < dichte) klatschL += .3f + .7f * Zufall(); if (Zufall() < dichte) klatschR += .3f + .7f * Zufall(); klatschL -= klatschL * kKlatsch; klatschR -= klatschR * kKlatsch;
                pl += klatschFL.Band(ra * klatschL) * 1.1f; pr += klatschFR.Band(rb * klatschR) * 1.1f;
                if (pfiffZeit > 0f) { float q = 1f - pfiffZeit / pfiffDauer; pfiffPhase += pfiffHz * (1f + .35f * q * q) * dt; if (pfiffPhase >= 1f) pfiffPhase -= 1f; float y = (Sinus(pfiffPhase) + ra * .1f) * 4f * q * (1f - q) * .30f * jubel; pl += y * .5f; pr += y; }
                tiefL += (pl - tiefL) * kFern; tiefR += (pr - tiefR) * kFern; float fern = 1f - nah; pl += (tiefL - pl) * fern; pr += (tiefR - pr) * fern;
                float g = .20f * da; l += (pl * (1f - .6f * Math.Max(0f, seite)) + pr * .25f * Math.Max(0f, -seite)) * g; r += (pr * (1f + .6f * Math.Min(0f, seite)) + pl * .25f * Math.Max(0f, seite)) * g;
            }

            helmL += (l - helmL) * kHelm; helmR += (r - helmR) * kHelm; float zu = .75f * innen; l = Deckel((l + (helmL - l) * zu) * leise); r = Deckel((r + (helmR - r) * zu) * leise);
        }

        /// Höchstens 0,2: Zusammen mit dem Motorrad (höchstens 0,97 × Lautstärke 0,8) bleibt die Summe unter 1
        static float Deckel(float x) { if (!(x > -10f && x < 10f)) return 0f; float q = x * 5f; return q > -.6f && q < .6f ? x : (q < 0 ? -.2f : .2f) * (.6f + .4f * (float)Math.Tanh(((q < 0 ? -q : q) - .6f) / .4f)); }

        struct Filter
        {
            float g, k, a, ic1, ic2;
            public void Stelle(float f, float guete, float rate) { g = (float)Math.Tan(Math.PI * Math.Min(.45f, f / rate)); k = 1f / guete; a = 1f / (1f + g * (g + k)); }
            public float Band(float x) { float v3 = x - ic2, v1 = a * ic1 + g * a * v3, v2 = ic2 + g * v1; ic1 = 2 * v1 - ic1 + 1e-18f; ic2 = 2 * v2 - ic2; return v1 * k; }
        }
    }
}
