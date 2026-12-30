using System;

namespace Basis.Ton
{
    /// <summary>
    /// Kurze Töne für Menü und Werkstatt, komplett gerechnet: Ticken, Klick, ein Griff je Teil (Ratsche, Rohr, Reifen, Kette …) und Stoff beim Umziehen.
    /// Jeder Ton ist ein fertiger Puffer in Mono, leise gehalten (Spitze höchstens 0,3)
    /// </summary>
    public static class WerkstattKlang
    {
        public enum Art { Tick, Klick, Ratsche, Rohr, Kette, Feder, Reifen, Scheibe, Griff, Plastik, Stoff }

        public static float[] Baue(Art art, int rate)
        {
            var w = new Werk(rate, art switch { Art.Tick => .06f, Art.Klick => .13f, Art.Rohr => .75f, Art.Scheibe => .8f, Art.Stoff => .5f, _ => .6f }, 31 + (int)art * 977);
            switch (art)
            {
                case Art.Tick:
                    w.Schlag(0, .10f, .004f, 3200);
                    w.Stab(0, .05f, .012f, 1850, 3100);
                    break;
                case Art.Klick: // Schalter: herunter und satt einrasten
                    w.Schlag(0, .16f, .004f, 2600);
                    w.Stab(0, .07f, .014f, 1250, 2350);
                    w.Schlag(.038f, .22f, .006f, 1500);
                    w.Stab(.038f, .15f, .024f, 290, 610, 1480);
                    break;
                case Art.Ratsche: // Motorteil: ein Zug mit der Ratsche, dann sitzt die Schraube
                    for (int i = 0; i < 8; i++) Zahn(.02f + i * .034f + i * i * .0011f, .8f + .05f * i);
                    w.Schlag(.44f, .35f, .010f, 1100);
                    w.Stab(.44f, .16f, .045f, 210, 870, 1930);
                    break;
                case Art.Rohr: // Auspuff: hohles Rohr, danach die Schelle
                    w.Schlag(0, .22f, .008f, 1400);
                    w.Stab(0, .20f, .16f, 318, 842, 1571, 2480);
                    Zahn(.30f, .9f); Zahn(.345f, 1); Zahn(.40f, 1.1f);
                    break;
                case Art.Kette: // Glieder laufen übers Ritzel
                    for (int i = 0; i < 13; i++) { float t = i * .029f + .004f * w.Zufall(); w.Schlag(t, .14f + .06f * w.Zufall(), .004f, 3000); w.Stab(t, .05f, .016f, 2100 + 500 * w.Zufall(), 3700); }
                    w.Schlag(.43f, .28f, .008f, 1500);
                    w.Stab(.43f, .12f, .05f, 520, 1390);
                    break;
                case Art.Feder: // Federbein: eintauchen, Öl zischt, zurück
                    w.Stab(0, .20f, .05f, 128, 236);
                    w.Rausch(.01f, .20f, .10f, 2400, 1200);
                    w.Rausch(.22f, .24f, .07f, 1200, 2600);
                    w.Schlag(.45f, .22f, .010f, 700);
                    w.Stab(.45f, .12f, .04f, 165, 410);
                    break;
                case Art.Reifen: // Gummi springt in die Felge, dumpf und satt
                    w.Stab(0, .30f, .06f, 92, 171);
                    w.Schlag(0, .34f, .016f, 520);
                    w.Rausch(.07f, .22f, .06f, 3400, 2500);
                    w.Stab(.33f, .26f, .05f, 118, 214);
                    w.Schlag(.33f, .32f, .012f, 760);
                    break;
                case Art.Scheibe: // Bremsscheibe klingt hell nach
                    w.Schlag(0, .16f, .005f, 2800);
                    w.Stab(0, .15f, .21f, 1130, 2270, 3410, 5120);
                    Zahn(.33f, .8f); Zahn(.38f, 1);
                    break;
                case Art.Griff: // Lenker: zwei Schrauben, Klemme zu
                    Zahn(0, .9f); Zahn(.05f, 1); Zahn(.19f, .9f); Zahn(.24f, 1.1f);
                    w.Schlag(.36f, .28f, .009f, 1200);
                    w.Stab(.36f, .16f, .055f, 385, 1020);
                    break;
                case Art.Plastik: // Verkleidung klappert und rastet ein
                    w.Schlag(0, .30f, .012f, 900);
                    w.Stab(0, .14f, .030f, 430, 690, 1130);
                    w.Schlag(.10f, .20f, .009f, 1300);
                    w.Schlag(.24f, .32f, .008f, 1700);
                    w.Stab(.24f, .14f, .026f, 560, 1240);
                    break;
                case Art.Stoff: // Jersey: zwei Züge, dann der Handschuh
                    w.Rausch(0, .20f, .16f, 1300, 2600);
                    w.Rausch(.17f, .20f, .20f, 2400, 1100);
                    w.Schlag(.38f, .12f, .016f, 620);
                    break;
            }
            return w.Fertig();
            void Zahn(float t, float s) { w.Schlag(t, .20f * s, .003f, 3400); w.Stab(t, .08f * s, .011f, 1720, 2960); }
        }

        /// Sammelt Schläge, klingende Stäbe und Rauschen in einem Puffer
        sealed class Werk
        {
            readonly float[] o; readonly float rate; uint z;
            public Werk(int rate, float sek, int saat) { this.rate = rate; o = new float[(int)(sek * rate)]; z = (uint)saat; }
            public float Zufall() { z ^= z << 13; z ^= z >> 17; z ^= z << 5; return z / (float)uint.MaxValue; }
            /// Kurzes Rauschen durch einen Tiefpass bei hz, klingt in „klang“ Sekunden ab
            public void Schlag(float t, float stark, float klang, float hz)
            {
                float a = 0, b = 0, k = Math.Min(.7f, 6.2832f * hz / rate);
                for (int i = (int)(t * rate), n = 0; i < o.Length; i++, n++)
                {
                    float s = n / rate, h = (float)Math.Exp(-s / klang); if (h < .001f) return;
                    a += (Zufall() * 2 - 1 - a) * k; b += (a - b) * k;
                    o[i] += b * 1.8f * h * stark * Math.Min(1, s * 4000);
                }
            }
            /// Angeschlagenes Metall: jeder höhere Teilton leiser und kürzer
            public void Stab(float t, float stark, float klang, params float[] hz)
            {
                for (int j = 0; j < hz.Length; j++)
                {
                    float st = stark / (1 + .8f * j), kl = klang / (1 + .5f * j);
                    double w = 2 * Math.PI * hz[j] / rate;
                    for (int i = (int)(t * rate), n = 0; i < o.Length; i++, n++)
                    {
                        float s = n / rate, h = (float)Math.Exp(-s / kl); if (h < .001f) break;
                        o[i] += (float)Math.Sin(w * n) * h * st * Math.Min(1, s * 1500);
                    }
                }
            }
            /// Zischen, dessen Farbe von hz0 nach hz1 wandert
            public void Rausch(float t, float dauer, float stark, float hz0, float hz1)
            {
                float a = 0, b = 0, tief = 0; int n1 = (int)(dauer * rate);
                for (int i = (int)(t * rate), n = 0; i < o.Length && n < n1; i++, n++)
                {
                    float q = n / (float)n1, k = Math.Min(.7f, 6.2832f * (hz0 + (hz1 - hz0) * q) / rate);
                    a += (Zufall() * 2 - 1 - a) * k; b += (a - b) * k; tief += (b - tief) * k * .25f;
                    o[i] += (b - tief) * 4 * q * (1 - q) * stark * 1.6f;
                }
            }
            public float[] Fertig()
            {
                float spitze = 0; int rand = Math.Min(o.Length, (int)(.012f * rate));
                for (int i = 0; i < rand; i++) o[o.Length - 1 - i] *= i / (float)rand; // endet immer bei null
                foreach (float x in o) spitze = Math.Max(spitze, Math.Abs(x));
                if (spitze > .3f) for (int i = 0; i < o.Length; i++) o[i] *= .3f / spitze;
                return o;
            }
        }
    }
}
