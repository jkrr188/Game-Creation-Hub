using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Falllinie
{
    public enum Gewaechs { Fichte, Fels, Farn, Stumpf, Stamm }

    /// weit = steht so weit weg vom Weg, dass immer die einfachste Stufe reicht. neigung = Lehnen in Grad
    public struct Pflanze { public Gewaechs art; public int form; public bool weit; public float x, y, z, yaw, groesse, neigung; }

    /// Wo im Bergwald was steht: reine Rechnung ohne Unity-Objekte, bei gleicher Strecke immer gleich.
    /// Bepflanzung.cs stellt danach die Modelle auf, das Fahrwerk bekommt die festen Hindernisse.
    public class Wald
    {
        /// Meter zwischen Wegrand und festem Kern eines Hindernisses: überall, außen in Kurven, neben Flug und Landung
        public const float FREI = 1.35f, FREI_KURVE = 3.2f, FREI_SPRUNG = 2.4f;
        /// So weit über das Feld der Strecke hinaus stehen noch einzelne Bäume, dahinter nur noch Wipfelfläche
        public const float AUSSEN = 70;
        /// Weiter vom Weg weg fährt niemand hin: Dort prüft das Fahrwerk keine Bäume mehr
        const float WEIT_HINDERNIS = 32;
        public readonly List<Pflanze> alle = new();
        readonly Strecke T;
        readonly List<Vector4> lichtungen = new(); // x, z, Halbmesser, Stärke

        static uint Misch(int x, int z, int s)
        {
            uint h = unchecked((uint)x * 374761393u + (uint)z * 668265263u + (uint)s * 2246822519u);
            h = unchecked((h ^ (h >> 13)) * 1274126177u);
            h = unchecked((h ^ (h >> 16)) * 2654435769u);
            return h ^ (h >> 15);
        }
        public static float Zahl(int x, int z, int s) => Misch(x, z, s) / 4294967296f;
        public static float Weich(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }

        /// Merkt sich den Plan der letzten Strecke: Fahrwerk und Bepflanzung fragen beide danach
        static Wald letzter;
        public static Wald Von(Strecke T) => letzter != null && letzter.T == T ? letzter : letzter = new Wald(T);

        /// Feste Hindernisse als (x, Oberkante, z, Halbmesser). Halbmesser ist der harte Kern ohne Zuschlag für den Lenker
        public static List<Vector4> Hindernisse(Strecke T)
        {
            var o = new List<Vector4>();
            foreach (var p in Von(T).alle)
            {
                if (p.art == Gewaechs.Farn || p.weit || Von(T).Fern(p.x, p.z) > WEIT_HINDERNIS) continue;
                float hoch = p.art switch
                {
                    Gewaechs.Fichte => 14 * p.groesse, Gewaechs.Fels => 1.0f * p.groesse, Gewaechs.Stumpf => .75f * p.groesse, _ => .5f * p.groesse,
                };
                if (p.art == Gewaechs.Stamm)
                {   // liegender Stamm: Reihe von Kreisen
                    float si = Mathf.Sin(p.yaw * Mathf.Deg2Rad), co = Mathf.Cos(p.yaw * Mathf.Deg2Rad);
                    for (int i = -2; i <= 2; i++) o.Add(new Vector4(p.x + co * i * .75f * p.groesse, p.y + hoch, p.z - si * i * .75f * p.groesse, .42f * p.groesse));
                    continue;
                }
                o.Add(new Vector4(p.x, p.y + hoch, p.z, Halbmesser(p)));
            }
            foreach (var p in Pfosten(T)) o.Add(new Vector4(p.x, p.y + 3, p.z, .12f));
            return o;
        }

        /// Fester Kern in Metern (Stamm, Stein), nicht die Krone
        public static float Halbmesser(Pflanze p) => p.art switch
        {
            Gewaechs.Fichte => (p.form < 2 ? .34f : .15f) * p.groesse, Gewaechs.Fels => 1.05f * p.groesse,
            Gewaechs.Stamm => 1.9f * p.groesse, Gewaechs.Stumpf => .55f * p.groesse, _ => .1f,
        };

        /// Pfosten von Start- und Zielbogen, 1,3 m neben dem Weg
        public static IEnumerable<Vector3> Pfosten(Strecke T)
        {
            foreach (float s in new[] { T.Start + 3, T.Ziel })
                foreach (int q in new[] { -1, 1 }) yield return T.Ort(s, q * (T.pts[T.Index(s)].breite / 2 + 1.45f), out _);
        }

        /// 0 = offene Lichtung, 1 = dichter Wald
        public float Dichte(float x, float z)
        {
            float d = 1;
            foreach (var l in lichtungen)
            {
                float dx = x - l.x, dz = z - l.y, r = Mathf.Sqrt(dx * dx + dz * dz) + (Strecke.Rausch(x * .09f, z * .09f, 31) - .5f) * 9;
                d = Mathf.Min(d, 1 - l.w * (1 - Weich(l.z * .72f, l.z, r)));
            }
            float n = Strecke.Rausch(x * .018f, z * .018f, 32) * .65f + Strecke.Rausch(x * .06f, z * .06f, 33) * .35f;
            return d * (.30f + .70f * Weich(.28f, .46f, n));
        }

        /// Grober Abstand zur Wegmitte in Metern, auch weit draußen (Strecke.Lage kennt nur die Nähe)
        float Fern(float x, float z)
        {
            float d = 1e9f;
            for (int i = 0; i < T.N; i += 12)
            {
                float dx = T.pts[i].x - x, dz = T.pts[i].z - z;
                d = Mathf.Min(d, dx * dx + dz * dz);
            }
            return Mathf.Sqrt(d);
        }

        /// Abstand zum Wegrand in Metern (große Zahl, wenn weit weg) und nötiger freier Streifen
        float Rand(float x, float z, out float frei)
        {
            frei = FREI;
            if (!T.Lage(x, z, out float s, out float quer)) return 99;
            var p = T.pts[T.Index(s)];
            for (float d = -14; d <= 4; d += 3)
            {   // außen an Kurven und kurz dahinter trägt es einen hinaus
                float k = T.pts[T.Index(s + d)].k;
                if (Mathf.Abs(k) > .012f && k * quer < 0) frei = FREI_KURVE;
            }
            var t = T.Bei(s, 1, 6);
            if (t != null && t.Springt && s > t.Kante - 2) frei = Mathf.Max(frei, FREI_SPRUNG);
            if (s < T.Start + 8 || s > T.Ziel - 12) frei = Mathf.Max(frei, 3.4f);
            return Mathf.Abs(quer) - p.breite / 2;
        }

        Wald(Strecke t)
        {
            T = t;
            // Lichtungen: Start, Ziel und an den großen Sprüngen, zum Tal hin geöffnet, damit man hinausschaut
            void Licht(float s, float talab, float r, float stark) { var p = T.Ort(s, 0, out _); lichtungen.Add(new Vector4(p.x, p.z + talab, r, stark)); }
            Licht(T.Start + 4, 6, 19, 1);
            Licht(T.Ziel + 4, 12, 30, 1);
            float zuletzt = -99;
            foreach (var teil in T.Teile)
            {
                bool gross = teil.Springt && teil.h >= 1.2f;
                if (!gross && teil.name != "Lichtung" && teil.name != "Heuwiese" || teil.s - zuletzt < 60) continue;
                zuletzt = teil.s;
                Licht(teil.Landung, 14, teil.name is "Aussicht" or "Felskante" or "Kanzel" ? 34 : 24, .94f);
            }

            Streue(1, 4.3f, AUSSEN, Baum);
            Streue(2, 6.5f, 0, Stein);
            Streue(4, 15, 0, Totholz);
            Streue(3, 1.7f, 0, Farn);
            Ausduennen();
        }

        Pflanze? Baum(float x, float z, float rand, float frei, int i, int j)
        {
            float w = Dichte(x, z), q = Zahl(i, j, 11), aussen = Aussen(x, z);
            if (q > w * .86f) return null;
            float fern = rand < 90 ? rand : Fern(x, z);
            // vorn dicht, dahinter sieht man nur noch Stämme und Wipfel, da reicht weniger
            float dicht = fern < 16 ? .86f : fern < 34 ? .70f : fern < 75 ? .44f : .34f;
            if (q > w * dicht) return null;
            float v = Zahl(i, j, 12);
            bool jung = w < .5f || rand < frei + 1.2f && v < .55f;
            int form = jung ? v < .3f ? 2 : 3 : v < .48f ? 0 : v < .90f ? 1 : 2;
            float gross = jung ? .55f + .6f * Zahl(i, j, 13) : .80f + .42f * Zahl(i, j, 13);
            return new Pflanze { art = Gewaechs.Fichte, form = form, groesse = gross, weit = fern > 75 || aussen > 0, neigung = 3.5f * Zahl(i, j, 14) };
        }

        Pflanze? Stein(float x, float z, float rand, float frei, int i, int j)
        {
            float hang = Mathf.Max(Mathf.Abs(T.Hoch(x + 2, z) - T.Hoch(x - 2, z)), Mathf.Abs(T.Hoch(x, z + 2) - T.Hoch(x, z - 2))) / 4;
            float n = Strecke.Rausch(x * .035f, z * .035f, 35);
            float p = .05f + .40f * Weich(.52f, .72f, n) + .16f * Weich(.28f, .6f, hang);
            if (rand < 7) p += .10f; // am Weg liegt mehr herum, das gibt Tempo-Gefühl
            if (Zahl(i, j, 21) > p) return null;
            float k = Zahl(i, j, 23);
            return new Pflanze { art = Gewaechs.Fels, form = (int)(Zahl(i, j, 22) * 13), groesse = .22f + 1.25f * k * k * k };
        }

        Pflanze? Totholz(float x, float z, float rand, float frei, int i, int j)
        {
            if (Zahl(i, j, 41) > .55f * Dichte(x, z)) return null;
            bool stamm = Zahl(i, j, 42) < .45f;
            return new Pflanze { art = stamm ? Gewaechs.Stamm : Gewaechs.Stumpf, groesse = (stamm ? .85f : .45f) + .4f * Zahl(i, j, 43) };
        }

        Pflanze? Farn(float x, float z, float rand, float frei, int i, int j)
        {
            if (rand > 26) return null; // weiter weg sieht man ihn nicht
            float n = Strecke.Rausch(x * .07f, z * .07f, 36), dicht = .12f + .75f * Weich(.42f, .62f, n);
            if (Zahl(i, j, 31) > dicht * (rand < 9 ? .62f : .30f)) return null;
            return new Pflanze { art = Gewaechs.Farn, form = (int)(Zahl(i, j, 32) * 4), groesse = .75f + .85f * Zahl(i, j, 33) };
        }

        float Aussen(float x, float z)
        {
            var f = T.Feld;
            return Mathf.Max(Mathf.Max(f.x - x, x - f.x - f.width), Mathf.Max(f.y - z, z - f.y - f.height));
        }

        void Streue(int saat, float weit, float aussen, Func<float, float, float, float, int, int, Pflanze?> was)
        {
            float x0 = T.Feld.x - aussen, z0 = T.Feld.y - aussen;
            int nx = (int)((T.Feld.width + 2 * aussen) / weit), nz = (int)((T.Feld.height + 2 * aussen) / weit);
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    float x = x0 + (i + .08f + .84f * Zahl(i, j, saat * 100 + 1)) * weit, z = z0 + (j + .08f + .84f * Zahl(i, j, saat * 100 + 2)) * weit;
                    if (aussen <= 0 && Aussen(x, z) > -2) continue;
                    float rand = Rand(x, z, out float frei);
                    if (rand < (saat == 3 ? .55f : frei)) continue;
                    if (was(x, z, rand, frei, i + saat * 7919, j) is not { } p) continue;
                    if (saat != 3 && rand < frei + Halbmesser(p)) continue; // der ganze Kern bleibt draußen
                    p.x = x;
                    p.z = z;
                    p.y = T.Hoch(x, z);
                    p.yaw = Zahl(i, j, saat * 100 + 3) * 360;
                    alle.Add(p);
                }
        }

        /// Was sich gegenseitig durchdringen würde, weicht: große Dinge zuerst
        void Ausduennen()
        {
            var netz = new Dictionary<(int, int), List<(float x, float z, float r)>>();
            var gut = new List<Pflanze>();
            foreach (var p in alle.OrderBy(p => p.art is Gewaechs.Fels or Gewaechs.Stamm or Gewaechs.Stumpf ? 0 : p.art == Gewaechs.Fichte ? 1 : 2))
            {
                float r = Halbmesser(p) + (p.art == Gewaechs.Fichte ? .35f : .1f);
                int cx = Mathf.FloorToInt(p.x / 6), cz = Mathf.FloorToInt(p.z / 6);
                bool frei = true;
                for (int i = -1; i <= 1 && frei; i++)
                    for (int j = -1; j <= 1 && frei; j++)
                    {
                        if (!netz.TryGetValue((cx + i, cz + j), out var l)) continue;
                        foreach (var o in l)
                            if ((o.x - p.x) * (o.x - p.x) + (o.z - p.z) * (o.z - p.z) < (r + o.r) * (r + o.r)) { frei = false; break; }
                    }
                if (!frei) continue;
                gut.Add(p);
                if (p.art == Gewaechs.Farn) continue;
                if (!netz.TryGetValue((cx, cz), out var m)) netz[(cx, cz)] = m = new List<(float, float, float)>();
                m.Add((p.x, p.z, r));
            }
            alle.Clear();
            alle.AddRange(gut);
        }
    }
}
