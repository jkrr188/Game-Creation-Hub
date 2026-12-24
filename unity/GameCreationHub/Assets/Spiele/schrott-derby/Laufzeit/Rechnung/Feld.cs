using System;
using UnityEngine;

namespace Derby
{
    /// Boden, Mauer, Rampen und Felsen als Formeln. Alles, was sich nie bewegt
    public sealed class Feld
    {
        public readonly Arena A;
        readonly Keil[] keile;

        /// Rampe mit vorgerechneter Drehung. v läuft bergauf, u quer dazu nach rechts
        public struct Keil
        {
            public float x, z, sin, cos, halbB, halbL, hoehe;
            public void Lokal(float px, float pz, out float u, out float v)
            {
                float dx = px - x, dz = pz - z;
                u = dx * cos - dz * sin;
                v = dx * sin + dz * cos;
            }
            public Vector3 Welt(float u, float v) => new Vector3(u * cos + v * sin, 0, -u * sin + v * cos);
            public bool Drin(float u, float v) => Mathf.Abs(u) < halbB && Mathf.Abs(v) < halbL;
            public float Hoch(float v) => (v / halbL * .5f + .5f) * hoehe;
        }

        public Feld(Arena a)
        {
            A = a;
            keile = new Keil[a.rampen.Length];
            for (int i = 0; i < keile.Length; i++)
            {
                var r = a.rampen[i];
                float w = r.yaw * Mathf.Deg2Rad;
                keile[i] = new Keil
                {
                    x = r.x, z = r.z, sin = Mathf.Sin(w), cos = Mathf.Cos(w),
                    halbB = r.breite / 2, halbL = r.laenge / 2, hoehe = r.hoehe,
                };
            }
        }
        public Keil[] Keile => keile;

        /// Bodenhöhe und Normale. oben = nur Flächen, die höchstens so hoch liegen (sonst stünde man neben der Rampe auf ihr)
        public float Hoch(float x, float z, float oben, out Vector3 normal)
        {
            float y = 0;
            normal = Vector3.up;
            foreach (var k in keile)
            {
                k.Lokal(x, z, out float u, out float v);
                if (!k.Drin(u, v)) continue;
                float h = k.Hoch(v);
                if (h <= y || h > oben) continue;
                y = h;
                normal = (Vector3.up - k.Welt(0, k.hoehe / (2 * k.halbL))).normalized;
            }
            return y;
        }
        public float Hoch(float x, float z) => Hoch(x, z, 1e9f, out _);

        /// Strecke bis zu Boden, Rampe, Fels oder Mauer entlang eines Strahls
        public float Strahl(Vector3 von, Vector3 richtung, float weit, out Vector3 normal)
        {
            float best = weit;
            normal = -richtung;
            foreach (var f in A.felsen)
            {
                float t = Kugel(von, richtung, new Vector3(f.x, f.hoehe * .3f, f.z), f.r * .95f);
                if (t < 0 || t >= best) continue;
                best = t;
                normal = (von + richtung * t - new Vector3(f.x, 0, f.z)).normalized;
            }
            float b = von.x * richtung.x + von.z * richtung.z;
            float a = richtung.x * richtung.x + richtung.z * richtung.z;
            float c = von.x * von.x + von.z * von.z - A.halbmesser * A.halbmesser;
            float d = b * b - a * c;
            if (a > 1e-6f && d > 0)
            {
                float t = (-b + Mathf.Sqrt(d)) / a;
                var o = von + richtung * t;
                if (t > 0 && t < best && o.y < A.mauer)
                {
                    best = t;
                    normal = new Vector3(-o.x, 0, -o.z).normalized;
                }
            }
            for (float t = 0; t < best; t += .6f)
            {
                var o = von + richtung * t;
                float h = Hoch(o.x, o.z, 1e9f, out var n);
                if (o.y >= h) continue;
                best = Mathf.Max(0, t - (richtung.y < -.01f ? Mathf.Min(.6f, (h - o.y) / -richtung.y) : .3f));
                normal = n;
                break;
            }
            return best;
        }

        /// Entfernung bis zur Kugel oder −1
        public static float Kugel(Vector3 von, Vector3 richtung, Vector3 mitte, float r)
        {
            var d = mitte - von;
            float b = Vector3.Dot(d, richtung), q = b * b - d.sqrMagnitude + r * r;
            if (q < 0) return -1;
            float t = b - Mathf.Sqrt(q);
            return t > 0 ? t : -1;
        }

        /// Freie Stelle: weit weg von festen Dingen
        public bool Frei(float x, float z, float platz)
        {
            if (x * x + z * z > (A.halbmesser - platz) * (A.halbmesser - platz)) return false;
            foreach (var f in A.felsen)
                if ((f.x - x) * (f.x - x) + (f.z - z) * (f.z - z) < (f.r + platz) * (f.r + platz)) return false;
            foreach (var k in keile)
            {
                k.Lokal(x, z, out float u, out float v);
                if (Mathf.Abs(u) < k.halbB + platz && Mathf.Abs(v) < k.halbL + platz) return false;
            }
            return true;
        }
    }
}
