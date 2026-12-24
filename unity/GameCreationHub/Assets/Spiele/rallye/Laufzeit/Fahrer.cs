using System.Collections.Generic;
using UnityEngine;

namespace Rallye
{
    /// Tempo, das jede Stelle verträgt: Kurven nach Seitenhalt, davor rechtzeitig gebremst. Grundlage für Bots, Bremshinweis und Sollzeit
    public class Tempoplan
    {
        public readonly float[] v;
        public Tempoplan(Strecke T, float haftung, float spitze, float quer, float bremsen)
        {
            int n = T.N; v = new float[n]; float g = haftung * Fahrwerk.G;
            for (int i = 0; i < n; i++) { float k = 0; for (int j = Mathf.Max(0, i - 3); j <= Mathf.Min(n - 1, i + 3); j++) k = Mathf.Max(k, Mathf.Abs(T.pts[j].k)); v[i] = Mathf.Min(spitze, Mathf.Sqrt(g * quer / Mathf.Max(k, 1e-4f))); }
            for (int i = n - 2; i >= 0; i--) v[i] = Mathf.Min(v[i], Mathf.Sqrt(v[i + 1] * v[i + 1] + 2 * Mathf.Max(1.5f, g * bremsen + Fahrwerk.G * T.pts[i].steigung)));
        }
        public float Bei(float s) => v[Mathf.Clamp((int)s, 0, v.Length - 1)];
    }

    /// Computerfahrer: sauber mit feinen Eingaben. eifer 1 = am Limit des Plans. vollgas = nimmt nie Gas weg
    public class Bot
    {
        protected readonly Fahrwerk f; protected readonly Tempoplan plan; readonly bool vollgas; protected float haengt;
        public Bot(Fahrwerk f, float eifer = .82f, bool vollgas = false) { this.f = f; this.vollgas = vollgas; plan = new Tempoplan(f.T, f.Mu, f.B.spitze, eifer, .62f); }

        /// Winkel zum Zielpunkt voraus, dazu etwas Mitte halten (rad, rechts +)
        protected float Fehler(float voraus)
        {
            var z = f.T.Bei(f.s + voraus); float innen = Mathf.Clamp(z.k * 26, -1, 1) * (z.breite * .5f - 1.9f), x = z.x + Mathf.Cos(z.yaw) * innen - f.com.x, zz = z.z - Mathf.Sin(z.yaw) * innen - f.com.z; var vorn = f.Vorn;
            float kurs = Mathf.Atan2(vorn.x, vorn.z) + f.Drift * .55f, d = Mathf.Atan2(x, zz) - kurs; return Mathf.Atan2(Mathf.Sin(d), Mathf.Cos(d));
        }
        protected bool Haengt() { haengt = Mathf.Abs(f.Tempo) < 1.5f && f.zeit > 3 ? haengt + Fahrwerk.DT : 0; if (haengt < 2) return false; haengt = 0; return true; }

        public virtual Steuer Denk()
        {
            var e = new Steuer(); float v = Mathf.Max(0, f.Tempo), d = Fehler(4.5f + v * .42f); e.lenken = Mathf.Clamp(d * (2.6f + 9 / (4 + v * .1f)), -1, 1);
            float soll = plan.Bei(f.s + v * .12f); e.gas = vollgas ? 1 : v > soll + 1.2f ? -Mathf.Clamp((v - soll) * .35f, .25f, 1) : Mathf.Clamp((soll - v) * .6f + .15f, 0, 1); if (f.imZiel) e.gas = v > 1 ? -.8f : 0;
            e.zuruecksetzen = Haengt(); return e;
        }
    }

    /// Mensch an der Tastatur: nur ganz oder gar nicht, sieht alles mit Verzögerung, drückt Tasten mindestens 60 ms, bremst nach Gefühl
    public class TastenMensch : Bot
    {
        readonly int reaktion; readonly Queue<Steuer> spaeter = new(); int lenkt, halte; bool bremst; readonly float mut; uint z;
        public TastenMensch(Fahrwerk f, float reaktionMs, float eifer, uint saat) : base(f, eifer) { reaktion = Mathf.RoundToInt(reaktionMs / 1000 * 60); z = saat * 2654435761u | 1; mut = 1; }
        float Z() { z ^= z << 13; z ^= z >> 17; z ^= z << 5; return z % 10000 / 10000f; }
        public override Steuer Denk()
        {
            var e = new Steuer { taste = true }; float v = Mathf.Max(0, f.Tempo), t = reaktion / 60f;
            // Er lenkt auf einen Punkt voraus und rechnet grob mit, wie weit sich der Wagen bis dahin von selbst dreht
            float d = Fehler(6 + v * (.45f + t)) - f.Gier * (t + .10f), an = .075f, aus = .02f; if (halte > 0) halte--; else { int neu = lenkt; if (lenkt == 0) neu = d > an ? 1 : d < -an ? -1 : 0; else if (d * lenkt < aus) neu = d * lenkt < -an ? -lenkt : 0; if (neu != lenkt) { lenkt = neu; halte = 4 + (int)(Z() * 4); } }
            e.lenken = lenkt; float soll = plan.Bei(f.s + v * (t + .15f)) * (.97f + .06f * Z()) * mut; if (bremst ? v < soll - .5f : v > soll + 2) bremst = !bremst; e.gas = bremst ? -1 : v < soll + .3f ? 1 : 0; if (f.imZiel) e.gas = v > 1 ? -1 : 0;
            e.zuruecksetzen = Haengt(); spaeter.Enqueue(e); return spaeter.Count > reaktion ? spaeter.Dequeue() : new Steuer { taste = true };
        }
    }
}
