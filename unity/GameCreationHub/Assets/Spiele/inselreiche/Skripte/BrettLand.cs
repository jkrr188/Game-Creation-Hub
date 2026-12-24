using System.Collections.Generic;
using Spiele.Inselreiche.Regeln;
using UnityEngine;

namespace Spiele.Inselreiche
{
    /// <summary>Form der Insel: eine Höhenfunktion für alles, daraus die Netze der Felder, der Strände und der Leuchtkanten.</summary>
    public sealed class BrettLand
    {
        public const float Kante = 0.8660254f, Platz = 0.38f, Fuge = 0.022f;
        public const float DrachenHoehe = 1.30f, KraterR = 0.2f, KraterTief = 0.20f;
        const float W3 = 1.7320508f;
        /// <summary>Nachbar jenseits der Kante i; die Kante i liegt zwischen den Ecken i und i + 1 (Ecke k bei k * 60 Grad ab Osten).</summary>
        public static readonly int[,] Weg = { { 1, 0 }, { 0, 1 }, { -1, 1 }, { -1, 0 }, { 0, -1 }, { 1, -1 } };
        const int Halb = 6, Breit = 13;

        readonly Feld[] karte = new Feld[Breit * Breit];
        public readonly List<Feld> land = new List<Feld>();
        readonly Dictionary<int, Vector4[]> gipfel = new Dictionary<int, Vector4[]>();

        public BrettLand(IEnumerable<Feld> felder)
        {
            foreach (Feld f in felder)
            {
                karte[(f.q + Halb) + (f.r + Halb) * Breit] = f;
                if (f.Fest) land.Add(f);
                if (f.land != Landschaft.Fels && f.land != Landschaft.Gold) continue;
                var z = new System.Random(f.nummer * 7919 + 13);
                float dreh = ((float)z.NextDouble() - 0.5f) * 0.5f, gross = f.land == Landschaft.Fels ? 0.86f : 0.40f;
                var g = new Vector4[f.land == Landschaft.Fels ? 4 : 2];
                for (int i = 0; i < 2; i++)
                {
                    float w = dreh + i * Mathf.PI, h = gross * (i == 0 ? 1f : 0.74f);
                    g[i] = new Vector4(Mathf.Cos(w) * 0.66f, Mathf.Sin(w) * 0.66f, 0.39f, h);
                    if (g.Length == 4) { float w2 = w + (i == 0 ? 0.62f : -0.6f); g[2 + i] = new Vector4(Mathf.Cos(w2) * 0.66f, Mathf.Sin(w2) * 0.66f, 0.27f, h * 0.55f); }
                }
                gipfel[f.nummer] = g;
            }
        }

        public Feld Hol(int q, int r) => Mathf.Abs(q) > Halb || Mathf.Abs(r) > Halb ? null : karte[(q + Halb) + (r + Halb) * Breit];
        public Feld Nachbar(Feld f, int kante) => Hol(f.q + Weg[kante, 0], f.r + Weg[kante, 1]);
        public static Vector2 Ecke(int k) { float w = k * Mathf.PI / 3f; return new Vector2(Mathf.Cos(w), Mathf.Sin(w)); }
        public static Vector2 Aussen(int kante) { float w = (kante + 0.5f) * Mathf.PI / 3f; return new Vector2(Mathf.Cos(w), Mathf.Sin(w)); }

        /// <summary>Sechseck unter diesem Punkt (Achsen q, r).</summary>
        public static void Zelle(float x, float z, out int q, out int r)
        {
            float fq = x / 1.5f, fr = z / W3 - fq * 0.5f, fs = -fq - fr;
            q = Mathf.RoundToInt(fq); r = Mathf.RoundToInt(fr); int s = Mathf.RoundToInt(fs);
            float dq = Mathf.Abs(q - fq), dr = Mathf.Abs(r - fr), ds = Mathf.Abs(s - fs);
            if (dq > dr && dq > ds) q = -r - s; else if (dr > ds) r = -q - s;
        }

        public Feld Bei(float x, float z) { Zelle(x, z, out int q, out int r); Feld f = Hol(q, r); return f != null && f.Fest ? f : null; }

        /// <summary>Abstand zur nächsten Kante des eigenen Sechsecks (innen positiv).</summary>
        static float Rand(float x, float z)
        {
            float a = Mathf.Abs(z), b = Mathf.Abs(x) * 0.8660254f + Mathf.Abs(z) * 0.5f;
            return Kante - (a > b ? a : b);
        }

        /// <summary>Abstand zum Land, 0 = an oder auf dem Land.</summary>
        public float Weite(float x, float z)
        {
            float best = 1e9f;
            for (int i = 0; i < land.Count; i++)
            {
                float px = Mathf.Abs(x - land[i].X), pz = Mathf.Abs(z - land[i].Z);
                if (px * px + pz * pz > (best + 1.01f) * (best + 1.01f)) continue;
                // Auf die nächste der beiden Kanten falten: qz quer zur Kante, qx entlang
                float qx = px, qz = pz, schraeg = px * 0.8660254f + pz * 0.5f;
                if (schraeg > pz) { qx = px * -0.5f + pz * 0.8660254f; qz = schraeg; }
                float dx = qx - Mathf.Clamp(qx, -0.5f, 0.5f), dz = qz - Kante, w = dz <= 0f ? 0f : Mathf.Sqrt(dx * dx + dz * dz);
                if (w < best) best = w;
            }
            return best;
        }

        /// <summary>Breite des Strands an dieser Stelle.</summary>
        public static float Strandbreite(float x, float z) => 0.38f + 0.12f * BrettNetz.Rausch(x * 1.9f, z * 1.9f, 5) + 0.05f * BrettNetz.Rausch(x * 6.1f, z * 6.1f, 9);

        /// <summary>Höhe von Land und Strand an jeder Stelle.</summary>
        public float Hoehe(float x, float z)
        {
            Feld f = Bei(x, z);
            if (f == null)
            {
                float d = Weite(x, z), t = d / Strandbreite(x, z), l = Mass.Land - Fuge;
                // Kurze Böschung, dann flacher breiter Strand; unter Wasser fällt der Grund ab
                float q = 1f - t, h0 = t < 1f ? l * (0.72f * q * q + 0.28f * q) : -l * (0.28f * -q + 0.9f * q * q);
                return h0 + 0.005f * BrettNetz.Rausch(x * 9f, z * 9f, 3) * Mathf.Clamp01(d * 12f);
            }
            float lx = x - f.X, lz = z - f.Z, e = Rand(lx, lz), r = Mathf.Sqrt(lx * lx + lz * lz);
            float h = Mass.Land - Fuge * (1f - BrettNetz.Weich(0.045f, 0.085f, e));
            // Bis 0.12 vor der Kante bleibt alles flach: Weg, Grenzlinie und Marken liegen dort sauber auf
            float huelle = BrettNetz.Weich(0.12f, 0.27f, e), aussen = BrettNetz.Weich(Platz, Platz + 0.12f, r);
            switch (f.land)
            {
                case Landschaft.Wald:
                    h += huelle * (0.035f + aussen * (0.05f * BrettNetz.Rausch(x * 2.6f, z * 2.6f, 11) + 0.018f * BrettNetz.Rausch(x * 7f, z * 7f, 12)));
                    break;
                case Landschaft.Korn:
                {
                    float w = Furche(f), quer = lx * -Mathf.Sin(w) + lz * Mathf.Cos(w);
                    h += huelle * 0.02f + BrettNetz.Weich(0.09f, 0.15f, e) * aussen * 0.013f * Mathf.Cos(quer * Mathf.PI * 2f / 0.12f);
                    break;
                }
                case Landschaft.Fels:
                case Landschaft.Gold:
                    h += huelle * (0.03f + 0.012f * aussen * BrettNetz.Rausch(x * 6f, z * 6f, 21)) + Fels(f, lx, lz, e);
                    break;
                case Landschaft.Drache: h += Vulkan(lx, lz, e, r); break;
            }
            return h;
        }

        /// <summary>Richtung der Ackerfurchen, je Feld anders.</summary>
        public static float Furche(Feld f) => (f.q * 2 + f.r * 5 + 40) % 6 * Mathf.PI / 6f + 0.26f;

        /// <summary>Felsmassive am Ost- und Westrand; Mitte und die Seiten zu den Spielern bleiben frei.</summary>
        float Fels(Feld f, float lx, float lz, float e)
        {
            if (!gipfel.TryGetValue(f.nummer, out Vector4[] g)) return 0f;
            float sx = lx + 0.05f * BrettNetz.Rausch(lx * 5f, lz * 5f, f.nummer), sz = lz + 0.05f * BrettNetz.Rausch(lx * 5f, lz * 5f, f.nummer + 50), h = 0f;
            foreach (Vector4 p in g)
            {
                float d = Mathf.Sqrt((sx - p.x) * (sx - p.x) + (sz - p.y) * (sz - p.y)) / p.z;
                if (d >= 1f) continue;
                float b = p.w * Mathf.Pow(1f - d, 1.15f) * (0.72f + 0.5f * BrettNetz.Grat(sx * 5.5f, sz * 5.5f, f.nummer));
                if (b > h) h = b;
            }
            // Leichte Absätze wie gebrochener Stein
            float stufe = 0.075f, s = h / stufe, ganz = Mathf.Floor(s);
            h = Mathf.Lerp(h, (ganz + BrettNetz.Weich(0.25f, 0.85f, s - ganz)) * stufe, 0.55f);
            return h * BrettNetz.Weich(0.12f, 0.24f, e);
        }

        static float Vulkan(float lx, float lz, float e, float r)
        {
            float w = Mathf.Atan2(lz, lx), kx = Mathf.Cos(w), kz = Mathf.Sin(w);
            float weit = r / Mathf.Max(0.01f, r + Mathf.Max(0f, e - 0.115f)), t = Mathf.Clamp01((weit - 0.2f) / 0.8f);
            float h = DrachenHoehe * (0.52f * (1f - t) + 0.48f * Mathf.Pow(1f - t, 2f));
            // Rinnen und Rippen laufen den Hang hinunter
            float rippe = BrettNetz.Grat(kx * 3.1f + 4f, kz * 3.1f + r * 0.8f, 31), mitte = 4f * t * (1f - t);
            h += mitte * (0.15f * (rippe - 0.5f) + 0.04f * BrettNetz.Rausch(lx * 8f, lz * 8f, 33));
            h += 0.035f * BrettNetz.Rausch(kx * 3f, kz * 3f, 35) * (1f - BrettNetz.Weich(0.25f, 0.4f, r));
            h -= KraterTief * (1f - BrettNetz.Weich(KraterR * 0.45f, KraterR * 1.15f, r));
            return Mathf.Max(0f, h) * BrettNetz.Weich(0.115f, 0.16f, e);
        }

        public Vector3 Normale(float x, float z, float e = 0.012f)
        {
            return new Vector3(Hoehe(x - e, z) - Hoehe(x + e, z), 2f * e, Hoehe(x, z - e) - Hoehe(x, z + e)).normalized;
        }

        /// <summary>Über 0 = Hauptmaterial des Felds, darunter das zweite (Wiese, Hang).</summary>
        float Sorte(Feld f, float lx, float lz)
        {
            float r = Mathf.Sqrt(lx * lx + lz * lz), x = lx + f.X, z = lz + f.Z;
            switch (f.land)
            {
                case Landschaft.Wald: return 0.24f - BrettNetz.Rausch3(x * 2.1f, z * 2.1f, 41);
                case Landschaft.Korn: return r - 0.33f - 0.05f * BrettNetz.Rausch(x * 6f, z * 6f, 43);
                case Landschaft.Fels: case Landschaft.Gold: return Fels(f, lx, lz, Rand(lx, lz)) - 0.03f;
                case Landschaft.Drache: return 0.56f + 0.13f * BrettNetz.Rausch3(x * 4f, z * 4f, 47) - r;
                default: return 1f;
            }
        }

        /// <summary>Über 0 = Schneekappe: hohe Lagen, an steilen Wänden erst weiter oben.</summary>
        static float Schnee(Vector3 p, Vector3 n, Feld f) => p.y - Mass.Land - 0.36f - 0.16f * (1f - n.y) - 0.07f * BrettNetz.Rausch(p.x * 9f + f.nummer, p.z * 9f, 57);

        // ---------- Netze ----------

        static Vector2 AmRand(int sektor, float anteil) => Vector2.Lerp(Ecke(sektor), Ecke(sektor + 1), anteil);

        float Sandbreite(Feld f, int sektor, float s)
        {
            float B(int k) { Feld n = Nachbar(f, (k + 6) % 6); return n != null && n.Fest ? 0.088f : 0.11f; }
            float m = B(sektor), a = (B(sektor - 1) + m) * 0.5f, b = (B(sektor + 1) + m) * 0.5f;
            float w = s < 0.5f ? Mathf.Lerp(a, m, BrettNetz.Weich(0f, 0.4f, s)) : Mathf.Lerp(m, b, BrettNetz.Weich(0.6f, 1f, s));
            Vector2 p = AmRand(sektor, s);
            return w * (1f + 0.26f * BrettNetz.Rausch((p.x + f.X) * 4.3f + f.nummer * 0.7f * (m > 0.1f ? 1f : 0f), (p.y + f.Z) * 4.3f, 51));
        }

        /// <summary>Netz eines Felds, Ursprung in der Feldmitte auf y = 0. Teil 0 Hauptmaterial, 1 zweites Material, 2 Weg und Sand, 3 Schnee (nur Gebirge).</summary>
        public BrettNetz Feldnetz(Feld f)
        {
            int n = f.land == Landschaft.Drache ? 52 : f.land == Landschaft.Korn ? 42 : f.land == Landschaft.Wald ? 28 : 38;
            const int weg = 4;
            var b = new BrettNetz(f.land == Landschaft.Fels ? 4 : 3);
            var werte = new List<float>(); var kalt = new List<float>();
            var start = new int[n + 1];
            for (int k = 0; k <= n; k++)
            {
                start[k] = b.ecken.Count;
                int zahl = Mathf.Max(1, 6 * k);
                for (int i = 0; i < zahl; i++)
                {
                    int sek = k == 0 ? 0 : i / k; float s = k == 0 ? 0f : (i % k) / (float)k;
                    Vector2 rand = AmRand(sek, s);
                    float innen = 1f - Sandbreite(f, sek, s) / Kante;
                    float a = k <= n - weg ? innen * k / (n - weg) : Mathf.Lerp(innen, 1f, (k - n + weg) / (float)weg);
                    // Der Vulkan braucht oben runde Ringe statt Sechsecke
                    if (f.land == Landschaft.Drache && k > 0) rand = Vector2.Lerp(rand.normalized * 0.93f, rand, BrettNetz.Weich(0.45f, 0.95f, a));
                    Setze(rand.x * a, rand.y * a);
                }
            }
            float Kalt(int i) => f.land != Landschaft.Fels ? -1f : Schnee(b.ecken[i], b.normalen[i], f);
            void Setze(float lx, float lz) { Punkt(b, f, lx, lz); werte.Add(Sorte(f, lx, lz)); kalt.Add(Kalt(b.ecken.Count - 1)); }

            var schnitte = new[] { new Dictionary<long, int>(), new Dictionary<long, int>() };
            int Schnitt(int a, int c, int lage)
            {
                if (a > c) (a, c) = (c, a);
                List<float> wert = lage == 0 ? werte : kalt; long k = (long)a << 32 | (uint)c;
                if (schnitte[lage].TryGetValue(k, out int i)) return i;
                float t = Mathf.Clamp(wert[a] / (wert[a] - wert[c]), 0.02f, 0.98f);
                Vector3 p = Vector3.Lerp(b.ecken[a], b.ecken[c], t);
                Punkt(b, f, p.x, p.z); i = b.ecken.Count - 1;
                werte.Add(lage == 0 ? 0f : 1f); kalt.Add(lage == 1 ? 0f : Kalt(i));
                return schnitte[lage][k] = i;
            }
            // Zerlegt ein Dreieck an der Nulllinie: erst Hauptmaterial gegen Wiese (lage 0), dann Schnee gegen Fels (lage 1)
            void Teile(int a, int c, int d, int lage)
            {
                List<float> wert = lage == 0 ? werte : kalt;
                bool x = wert[a] > 0f, y = wert[c] > 0f, z = wert[d] > 0f;
                if (x == y && y == z) { Fertig(a, c, d, x, lage); return; }
                int allein = x == y ? d : y == z ? a : c, m = allein == a ? c : allein == c ? d : a, o = allein == a ? d : allein == c ? a : c;
                bool haupt = wert[allein] > 0f; int s1 = Schnitt(allein, m, lage), s2 = Schnitt(allein, o, lage);
                Fertig(allein, s1, s2, haupt, lage); Fertig(s1, m, o, !haupt, lage); Fertig(s1, o, s2, !haupt, lage);
            }
            void Fertig(int a, int c, int d, bool ja, int lage)
            {
                if (lage == 0 && ja && f.land == Landschaft.Fels) { Teile(a, c, d, 1); return; }
                b.teil = lage == 1 ? (ja ? 3 : 0) : ja ? 0 : 1; b.DreieckRichtig(a, c, d);
            }
            for (int k = 1; k <= n; k++)
                for (int sek = 0; sek < 6; sek++)
                    for (int i = 0; i < k; i++)
                    {
                        int a0 = start[k] + (sek * k + i) % (6 * k), a1 = start[k] + (sek * k + i + 1) % (6 * k);
                        int In(int j) => k == 1 ? start[0] : start[k - 1] + (sek * (k - 1) + j) % (6 * (k - 1));
                        if (k > n - weg) { b.teil = 2; b.DreieckRichtig(In(i), a0, a1); if (i < k - 1) b.DreieckRichtig(In(i), a1, In(i + 1)); }
                        else { Teile(In(i), a0, a1, 0); if (i < k - 1) Teile(In(i), a1, In(i + 1), 0); }
                    }
            // Schürze, nur beim Aufsteigen und Anheben zu sehen
            b.teil = 2;
            for (int i = 0; i < 6 * n; i++)
            {
                Vector3 p = b.ecken[start[n] + i], q = b.ecken[start[n] + (i + 1) % (6 * n)], aus = new Vector3(p.x + q.x, 0f, p.z + q.z).normalized;
                int s = b.ecken.Count; float u = i * 1f / n;
                b.Ecke(p, aus, new Vector2(u, p.y)); b.Ecke(q, aus, new Vector2(u + 1f / n, q.y));
                b.Ecke(new Vector3(q.x, -0.5f, q.z), aus, new Vector2(u + 1f / n, -0.5f)); b.Ecke(new Vector3(p.x, -0.5f, p.z), aus, new Vector2(u, -0.5f));
                b.DreieckRichtig(s, s + 1, s + 2); b.DreieckRichtig(s, s + 2, s + 3);
            }
            return b;
        }

        void Punkt(BrettNetz b, Feld f, float lx, float lz)
        {
            float x = lx + f.X, z = lz + f.Z, h = Hoehe(x, z);
            var u = new Vector2(x, z);
            if (f.land == Landschaft.Drache)
            {
                // Am steilen Hang läuft das Bild nach außen mit, sonst zieht es sich
                float r = Mathf.Sqrt(lx * lx + lz * lz), mehr = 0.55f * Mathf.Max(0f, DrachenHoehe - h) * BrettNetz.Weich(0.1f, 0.3f, r);
                if (r > 0.001f) u += new Vector2(lx, lz) / r * mehr;
            }
            else if (gipfel.TryGetValue(f.nummer, out Vector4[] g))
            {
                Vector4 p = g[lx * g[0].x + lz * g[0].y > 0f ? 0 : 1];
                var d = new Vector2(lx - p.x, lz - p.y); float w = d.magnitude, hoch = h - Mass.Land;
                if (w > 0.001f) u += d / w * Mathf.Max(0f, p.w - hoch) * 0.6f * BrettNetz.Weich(0f, 0.12f, w) * BrettNetz.Weich(0.45f, 0.3f, w);
            }
            b.Ecke(new Vector3(lx, h, lz), Normale(x, z), u);
        }

        /// <summary>Strand auf einem Wasser-Sechseck neben Land (Achsen q, r), null = zu weit draußen.</summary>
        public BrettNetz Strandnetz(int q, int r)
        {
            bool nah = false;
            for (int i = 0; i < 6; i++) { Feld g = Hol(q + Weg[i, 0], r + Weg[i, 1]); nah |= g != null && g.Fest; }
            if (!nah) return null;
            const int n = 30;
            float mx = 1.5f * q, mz = W3 * (r + q * 0.5f);
            var b = new BrettNetz();
            var start = new int[n + 1];
            for (int k = 0; k <= n; k++)
            {
                start[k] = b.ecken.Count;
                for (int i = 0; i < Mathf.Max(1, 6 * k); i++)
                {
                    Vector2 p = k == 0 ? Vector2.zero : AmRand(i / k, i % k / (float)k) * k / n;
                    float x = p.x + mx, z = p.y + mz;
                    // Genau auf der Kante gilt die Landhöhe, sonst klafft die Naht
                    b.Ecke(new Vector3(p.x, Hoehe(x, z), p.y), Normale(x, z), new Vector2(x, z));
                }
            }
            void Drei(int a, int c, int d) { if (b.ecken[a].y > -0.3f || b.ecken[c].y > -0.3f || b.ecken[d].y > -0.3f) b.DreieckRichtig(a, c, d); }
            for (int k = 1; k <= n; k++)
                for (int s = 0; s < 6; s++)
                    for (int i = 0; i < k; i++)
                    {
                        int a0 = start[k] + (s * k + i) % (6 * k), a1 = start[k] + (s * k + i + 1) % (6 * k);
                        int In(int j) => k == 1 ? start[0] : start[k - 1] + (s * (k - 1) + j) % (6 * (k - 1));
                        Drei(In(i), a0, a1); if (i < k - 1) Drei(In(i), a1, In(i + 1));
                    }
            return b;
        }

        /// <summary>Punkt über dem Gelände.</summary>
        public Vector3 Auf(float x, float z, float ueber = 0f) => new Vector3(x, Hoehe(x, z) + ueber, z);

        /// <summary>Geschlossene Reihe rund um das Feld, Abstand einwärts von der Kante, relativ zur Feldmitte.</summary>
        public List<Vector3> Umriss(Feld f, float einwaerts, int jeKante, float ueber)
        {
            var l = new List<Vector3>();
            float a = 1f - einwaerts / Kante;
            for (int i = 0; i < 6; i++)
                for (int j = 0; j < jeKante; j++)
                {
                    Vector2 p = AmRand(i, j / (float)jeKante) * a;
                    l.Add(Lokal(f, p, ueber));
                }
            return l;
        }

        Vector3 Lokal(Feld f, Vector2 p, float ueber)
        {
            float x = p.x + f.X, z = p.y + f.Z, h = Hoehe(x, z);
            // Bänder schweben über der höchsten Stelle in der Nähe, damit sie nicht im Hang verschwinden
            for (int i = 0; i < 4; i++) h = Mathf.Max(h, Hoehe(x + (i < 2 ? 0.03f : -0.03f), z + (i % 2 == 0 ? 0.03f : -0.03f)));
            return new Vector3(p.x, h + ueber, p.y);
        }

        /// <summary>Fläche über dem Gelände (für Markierung, Welle und Brand).</summary>
        public BrettNetz Decke(Feld f, float einwaerts, float ueber, int n = 16)
        {
            var b = new BrettNetz(); var start = new int[n + 1]; float a = 1f - einwaerts / Kante;
            for (int k = 0; k <= n; k++)
            {
                start[k] = b.ecken.Count;
                for (int i = 0; i < Mathf.Max(1, 6 * k); i++)
                {
                    Vector2 p = k == 0 ? Vector2.zero : AmRand(i / k, i % k / (float)k) * a * k / n;
                    b.Ecke(Lokal(f, p, ueber), Vector3.up, p);
                }
            }
            for (int k = 1; k <= n; k++)
                for (int s = 0; s < 6; s++)
                    for (int i = 0; i < k; i++)
                    {
                        int a0 = start[k] + (s * k + i) % (6 * k), a1 = start[k] + (s * k + i + 1) % (6 * k);
                        int In(int j) => k == 1 ? start[0] : start[k - 1] + (s * (k - 1) + j) % (6 * (k - 1));
                        b.DreieckRichtig(In(i), a0, a1); if (i < k - 1) b.DreieckRichtig(In(i), a1, In(i + 1));
                    }
            return b;
        }

        /// <summary>
        /// Leuchtende Grenze: nur Kanten, hinter denen ein anderes Reich liegt. gleich(kante) = Nachbar gehört dazu. innen und aussen = Abstand von der Kante.
        /// flach = Linie quer immer waagerecht über dem höchsten Punkt ihrer Breite; Höhen hängen nur vom Ort ab, deshalb treffen sich Nachbarstücke genau.
        /// </summary>
        public BrettNetz Grenze(Feld f, System.Func<int, bool> gleich, float innen, float aussen, float ueber, bool flach)
        {
            var b = new BrettNetz();
            for (int i = 0; i < 6; i++)
            {
                if (gleich(i)) continue;
                Vector2 P(float ab, bool ende)
                {
                    int ecke = ende ? i + 1 : i, neben = (ende ? i + 1 : i + 5) % 6;
                    // Läuft das Reich nebenan weiter, endet das Band genau auf der gemeinsamen Kante
                    if (gleich(neben)) return Vector2.Lerp(Ecke(ecke), Ecke(ende ? i + 2 : i - 1), ab / Kante);
                    return Ecke(ecke) * (1f - ab / Kante);
                }
                const int n = 14;
                var l = new List<Vector3>(); var r = new List<Vector3>();
                Vector2 a0 = P(aussen, false), a1 = P(aussen, true), i0 = P(innen, false), i1 = P(innen, true);
                for (int k = 0; k <= n; k++)
                {
                    Vector3 u = Lokal(f, Vector2.Lerp(a0, a1, k / (float)n), ueber), v = Lokal(f, Vector2.Lerp(i0, i1, k / (float)n), ueber);
                    if (flach) u.y = v.y = Mathf.Max(Mathf.Max(u.y, v.y), Mass.Land + ueber);
                    else { u.y = Mathf.Min(u.y, Mass.Land + ueber + 0.1f); v.y = Mathf.Min(v.y, Mass.Land + ueber + 0.1f); } // sonst zieht der Saum steile Gebirge wie ein Zelt ein
                    l.Add(u); r.Add(v);
                }
                b.Band(l, r, false);
            }
            return b;
        }

        /// <summary>Uferlinie als geschlossene Punktreihen bei Höhe 0 (für Schaum), dazu die Richtung aufs Meer.</summary>
        public List<List<Vector4>> Ufer(float weiter)
        {
            // Marschierende Quadrate auf dem Feld „Weite geteilt durch Strandbreite“
            const float z = 0.07f, R = 6.9f; int n = Mathf.CeilToInt(2f * R / z);
            var w = new float[(n + 1) * (n + 1)];
            for (int j = 0; j <= n; j++) for (int i = 0; i <= n; i++) { float x = i * z - R, y = j * z - R; w[i + j * (n + 1)] = Weite(x, y) - Strandbreite(x, y) - weiter; }
            var nach = new Dictionary<long, long>(); var ort = new Dictionary<long, Vector2>();
            long S(int i, int j, int achse) // Punkt auf der Gitterkante
            {
                long k = ((long)(i + j * (n + 1)) << 1) | (uint)achse;
                if (!ort.ContainsKey(k))
                {
                    float a = w[i + j * (n + 1)], c = achse == 0 ? w[i + 1 + j * (n + 1)] : w[i + (j + 1) * (n + 1)], t = a / (a - c);
                    ort[k] = new Vector2((i + (achse == 0 ? t : 0f)) * z - R, (j + (achse == 1 ? t : 0f)) * z - R);
                }
                return k;
            }
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    int m = (w[i + j * (n + 1)] < 0 ? 1 : 0) | (w[i + 1 + j * (n + 1)] < 0 ? 2 : 0) | (w[i + 1 + (j + 1) * (n + 1)] < 0 ? 4 : 0) | (w[i + (j + 1) * (n + 1)] < 0 ? 8 : 0);
                    if (m == 0 || m == 15) continue;
                    long u() => S(i, j, 0); long r() => S(i + 1, j, 1); long o() => S(i, j + 1, 0); long l() => S(i, j, 1);
                    // Land immer links der Laufrichtung
                    switch (m)
                    {
                        case 1: nach[u()] = l(); break;
                        case 2: nach[r()] = u(); break;
                        case 3: nach[r()] = l(); break;
                        case 4: nach[o()] = r(); break;
                        case 5: nach[u()] = l(); nach[o()] = r(); break;
                        case 6: nach[o()] = u(); break;
                        case 7: nach[o()] = l(); break;
                        case 8: nach[l()] = o(); break;
                        case 9: nach[u()] = o(); break;
                        case 10: nach[r()] = u(); nach[l()] = o(); break;
                        case 11: nach[r()] = o(); break;
                        case 12: nach[l()] = r(); break;
                        case 13: nach[u()] = r(); break;
                        case 14: nach[l()] = u(); break;
                    }
                }
            var alle = new List<List<Vector4>>(); var fertig = new HashSet<long>();
            foreach (long s in new List<long>(nach.Keys))
            {
                if (fertig.Contains(s)) continue;
                var p = new List<Vector2>(); long k = s;
                while (fertig.Add(k)) { p.Add(ort[k]); if (!nach.TryGetValue(k, out k)) break; }
                if (p.Count < 8) continue;
                for (int g = 0; g < 3; g++) { var q = new List<Vector2>(p); for (int i = 0; i < p.Count; i++) p[i] = (q[(i + p.Count - 1) % p.Count] + q[i] * 2f + q[(i + 1) % p.Count]) * 0.25f; }
                var linie = new List<Vector4>();
                for (int i = 0; i < p.Count; i++)
                {
                    Vector2 t = (p[(i + 1) % p.Count] - p[(i + p.Count - 1) % p.Count]).normalized;
                    linie.Add(new Vector4(p[i].x, p[i].y, t.y, -t.x));
                }
                alle.Add(linie);
            }
            return alle;
        }
    }
}
