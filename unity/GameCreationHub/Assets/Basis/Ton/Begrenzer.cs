using System;

namespace Basis.Ton
{
    /// Sicherung ganz am Ende: Treffen Explosion, Motor und Schüsse zusammen, würde Unity über 1 hart abschneiden (das knistert).
    /// Hier wird stattdessen für einen Augenblick alles leiser. Unter der Schwelle bleibt jeder Wert unverändert.
    /// Schaut 2 ms voraus, rechnet ohne Unity und ohne neuen Speicher
    public sealed class Begrenzer
    {
        const float SCHWELLE = .89f;
        const int KANAELE = 8;
        readonly float[] vor;
        readonly int laenge;
        readonly float kRunter, kHoch;
        int stelle, bis;
        float faktor = 1, ziel = 1;
        /// Um wie viel gerade leiser gemacht wird (1 = gar nicht)
        public float Faktor => faktor;

        public Begrenzer(int rate)
        {
            laenge = Math.Max(8, rate / 500);
            vor = new float[laenge * KANAELE];
            kRunter = 1 - (float)Math.Exp(-5.0 / laenge);
            kHoch = 1 - (float)Math.Exp(-1.0 / (.12 * rate));
        }
        public void Rechne(float[] x, int kan)
        {
            if (kan < 1 || kan > KANAELE) return;
            for (int i = 0; i + kan <= x.Length; i += kan)
            {
                float hoch = 0;
                for (int k = 0; k < kan; k++)
                {
                    float v = x[i + k], b = v < 0 ? -v : v;
                    if (!(b < 1e4f)) v = b = 0; // NaN aus einem kaputten Klang darf nicht alles stumm machen
                    if (b > hoch) hoch = b;
                    int o = stelle * KANAELE + k;
                    x[i + k] = vor[o];
                    vor[o] = v;
                }
                if (++stelle == laenge) stelle = 0;
                float soll = hoch > SCHWELLE ? SCHWELLE / hoch : 1;
                if (soll <= ziel) { ziel = soll; bis = laenge * 2; }
                else if (bis > 0) bis--;
                else ziel += (1 - ziel) * kHoch;
                faktor += (ziel - faktor) * (ziel < faktor ? kRunter : kHoch * 4);
                for (int k = 0; k < kan; k++)
                {
                    float v = x[i + k] * faktor;
                    x[i + k] = v > .98f ? .98f : v < -.98f ? -.98f : v;
                }
            }
        }
    }
}
