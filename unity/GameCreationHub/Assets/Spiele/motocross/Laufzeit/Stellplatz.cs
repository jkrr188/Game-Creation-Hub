using System.Collections.Generic;
using UnityEngine;

namespace Mx
{
    /// Wo die Werkstatt steht: im Fahrerlager vor einem Zelt, das sowieso in der Szene ist. So kostet sie beim Fahren nichts.
    /// Reine Rechnung, geprüft von unity/werkzeuge/mxtest (Ablauf „Werkstatt“)
    public struct Stellplatz
    {
        // ---- Zum Nachstellen in Unity ----
        /// So weit vor der Zeltmitte steht das Bike (Meter) · so gedreht, dass die Kamera es schräg von vorn rechts sieht und das Zelt dahinter steht (Grad)
        const float VOR_ZELT = 7.8f, DREHUNG = -64;
        /// Freier Umkreis für die Kamera, die im Reiter Outfit ganz herumfährt. Gibt es ihn nirgends, reicht der kleine
        static readonly float[] FREI = { 5.4f, 3.6f };
        /// Größter Höhenunterschied im Umkreis von 2 m
        const float GEFAELLE = .5f;
        /// Im Freeride-Park: so viele Meter hinter dem Start wird gesucht (von, bis)
        static readonly Vector2 HINTER_START = new(22, 90);

        public Vector3 ort;
        /// Alles in Bogenmaß, Bedeutung wie in Lage
        public float yaw, neig, kipp, frei;

        /// null = kein Platz: Dann steht das Bike am Start
        public static Stellplatz? Suche(Strecke T, List<Vector4> hindernisse)
        {
            var lager = Bewuchs.Lager(T);
            foreach (float frei in FREI)
                foreach (var z in lager)
                {
                    if (z.was != Bewuchs.Bau.Zelt) continue;
                    var p = z.ort + new Vector3(Mathf.Sin(z.yaw), 0, Mathf.Cos(z.yaw)) * VOR_ZELT;
                    if (!Eben(T, p) || !Leer(p, frei, hindernisse)) continue;
                    var s = Richte(T, p, z.yaw + DREHUNG * Mathf.Deg2Rad);
                    s.frei = frei;
                    return s;
                }
            // Der Park hat kein Fahrerlager, und auf dem Startdeck stünde die Kamera hinter dem Geländer: ein ebenes, freies Stück der Runde kurz hinter dem Gipfel.
            // Die Kamera blickt zurück, das Startdeck steht dann im Hintergrund
            if (!T.frei) return null;
            foreach (float frei in FREI)
                for (float weit = HINTER_START.x; weit <= HINTER_START.y; weit += 2)
                {
                    var p = T.Ort(T.Start + weit, 0, out float yaw);
                    if (!Eben(T, p) || !Leer(p, frei, hindernisse)) continue;
                    var s = Richte(T, p, yaw + DREHUNG * Mathf.Deg2Rad);
                    s.frei = frei;
                    return s;
                }
            return null;
        }
        static bool Eben(Strecke T, Vector3 p)
        {
            float tief = float.MaxValue, hoch = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                float w = i * Mathf.PI / 4, h = T.Sicht(p.x + Mathf.Sin(w) * 2, p.z + Mathf.Cos(w) * 2);
                tief = Mathf.Min(tief, h);
                hoch = Mathf.Max(hoch, h);
            }
            return hoch - tief <= GEFAELLE;
        }
        static bool Leer(Vector3 p, float frei, List<Vector4> hindernisse)
        {
            foreach (var k in hindernisse)
            {
                float dx = k.x - p.x, dz = k.z - p.z, r = frei + k.w;
                if (dx * dx + dz * dz < r * r) return false;
            }
            return true;
        }
        /// Beide Räder auf dem Boden
        static Stellplatz Richte(Strecke T, Vector3 p, float yaw)
        {
            const float RAD = .74f, SEITE = .3f;
            var vorn = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw));
            var rechts = new Vector3(vorn.z, 0, vorn.x * -1);
            float H(Vector3 q) => T.Sicht(q.x, q.z);
            float v = H(p + vorn * RAD), h = H(p - vorn * RAD), r = H(p + rechts * SEITE), l = H(p - rechts * SEITE);
            p.y = (v + h) / 2;
            return new() { ort = p, yaw = yaw, neig = Mathf.Atan2(v - h, 2 * RAD), kipp = Mathf.Atan2(r - l, 2 * SEITE) };
        }
    }
}
