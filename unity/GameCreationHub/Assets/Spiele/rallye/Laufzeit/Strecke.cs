using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rallye
{
    /// Punkt der Fahrbahnmitte. yaw und Krümmung k: rechts +. breite = ganze Fahrbahn in Metern.
    /// neigung = Querneigung (Höhe je Meter nach rechts), steigung = Höhe je Meter nach vorn
    public struct Punkt { public float s, x, y, z, yaw, k, breite, neigung, steigung; }

    /// Kurve für den Beifahrer: richtung −1 links, 1 rechts · grad 1 (Kehre) … 6 (fast voll) · wird "enger", "weiter" oder ""
    public class Kurve { public float s, laenge, radius; public int richtung, grad; public string wird = ""; public bool ueberKuppe, kehre; public float Ende => s + laenge; }

    /// Kuppe, über die der Wagen leicht wird (sprung = hebt mit genug Tempo ab)
    public class Kuppe { public float s, h, laenge; public bool sprung; }

    /// Feste Hindernisse neben der Bahn, an denen das Fahrwerk wirklich anstößt. art: "baum" oder "fels"
    public struct Hindernis { public float x, y, z, r; public string art; }

    /// Leitplanke (Asphalt), Steinreihe (Schotter) oder Schneewand mit Stangen (Schnee) an der Talseite. seite −1 links, 1 rechts
    public class Planke { public float von, bis; public int seite; }

    /// Eine Wertungsprüfung von A nach B. Die Kurven stammen aus src/kit/rally/stage.js, dazu kommen Kehren, Kuppen und ein Berg,
    /// der überall zur Fahrbahn passt: Der Berg wird so verschoben, dass er die Straße trägt, daneben bleiben Hang und Tal.
    public class Strecke
    {
        public const float DS = 1, RAND = 150, ZELLE = 4, RASTER = 8, SCHULTER = .7f, BOESCHUNG = 9, AUSLAUF = 110;

        public readonly int variante;
        public readonly string name, ort, Belag;
        /// Haftung der Reifen und Sollzeit in Sekunden (normale Stufe)
        public readonly float Haftung, Sollzeit;
        public float L; public int N; public Punkt[] pts; public Rect Feld; public float Start = 30, Ziel;
        public readonly List<Kurve> Kurven = new();
        public readonly List<Kuppe> Kuppen = new();
        public readonly List<Hindernis> Hindernisse = new();
        public readonly List<Planke> Planken = new();

        // ---------- Streckenplan ----------
        class Teil { public char art; public float lang, grad, r, r2, steigung; public (float an, float h, float lang)[] kuppen = new (float, float, float)[0]; }
        static Teil G(float lang, float steigung, params (float, float, float)[] kuppen) => new() { art = 'G', lang = lang, steigung = steigung, kuppen = kuppen };
        static Teil R(float grad, float r, float steigung, float r2 = 0) => new() { art = 'R', grad = grad, r = r, r2 = r2 > 0 ? r2 : r, steigung = steigung };
        static Teil K(float grad, float r, float steigung, float r2 = 0) { var t = R(grad, r, steigung, r2); t.art = 'L'; return t; }

        /// Kuppen: Meter ab Beginn der Geraden, Höhe, Länge. Kurz und hoch = Sprung
        static Teil[] Plan(int v) => v switch
        {
            // Kozji Pass: Schotter, bergab über den Pass. Mittelschnell, in der Mitte enger, zwei Sprungkuppen
            0 => new[]
            {
                G(150, -.02f), K(43, 62, -.03f), G(62, .01f, (12, .8f, 46)), R(82, 58, -.05f), G(96, -.03f), K(32, 92, -.02f), G(56, .02f),
                K(75, 56, -.04f, 38), G(66, -.05f), R(124, 40, -.03f), G(76, .03f), K(58, 52, -.03f), G(185, -.02f, (70, 1.35f, 42)), R(39, 112, -.05f),
                G(48, -.03f), K(92, 44, -.05f), G(42, 0), R(55, 48, -.03f), G(105, .025f, (40, .9f, 48)), R(70, 34, -.05f), G(46, -.05f), K(110, 27, -.03f),
                G(88, -.03f), R(60, 74, -.02f, 98), G(190, -.03f, (62, 1.3f, 42), (128, .6f, 36)), K(35, 130, -.06f), G(56, -.04f), R(75, 36, -.03f),
                G(64, .02f), K(60, 56, -.04f), G(150, -.02f),
            },
            // Kehrenwand: Asphalt, durchgehend bergauf mit sechs echten Kehren
            1 => new[]
            {
                G(130, .04f), R(62, 62, .05f), G(60, .06f), K(128, 44, .05f), G(72, .07f), R(135, 28, .05f), G(125, .075f),
                K(152, 14.5f, .05f), G(130, .075f, (50, .6f, 44)), R(160, 14, .05f), G(122, .08f), K(165, 15, .05f), G(80, .07f), R(37, 84, .06f), G(44, .06f), K(32, 62, .06f),
                G(66, .07f), R(155, 14.5f, .05f), G(145, .07f, (62, .8f, 46)), K(54, 58, .05f), G(94, .03f, (30, 1.1f, 46)), R(42, 46, .05f), G(74, .06f), K(126, 34, .05f, 26),
                G(108, .06f), R(64, 52, .04f), G(75, .05f), R(88, 30, .05f), G(80, .06f), K(160, 15, .05f), G(96, .07f), R(72, 48, .05f), G(150, .04f),
            },
            // Bijeli Vrh: Schnee, breite schnelle Bögen über den Gipfel, dazwischen zwei enge Stellen
            _ => new[]
            {
                G(160, .02f), K(39, 142, .01f), G(76, -.02f, (14, .8f, 50)), R(83, 84, .01f), G(52, .03f), K(44, 100, .02f), G(135, .03f, (50, 1.0f, 50)), K(52, 104, -.01f),
                G(76, 0), R(105, 74, .02f), G(62, .04f), K(53, 86, .03f), G(150, .05f), R(45, 76, .02f), G(66, .03f), K(95, 50, .02f), G(96, .03f),
                R(110, 44, 0, 58), G(78, .01f), K(60, 92, .02f), G(210, -.005f, (80, 1.55f, 48)), K(40, 124, -.06f), G(60, -.05f), R(78, 58, -.05f), G(56, -.05f),
                K(38, 88, -.05f), G(90, -.06f, (24, .7f, 48)), R(48, 66, -.06f), G(60, -.05f), K(86, 48, -.05f), G(70, -.04f), R(38, 90, -.05f), G(160, -.04f),
            },
        };

        public Strecke(int variante)
        {
            this.variante = variante = Mathf.Clamp(variante, 0, 2);
            (name, ort, Belag, Haftung, Sollzeit) = variante switch
            {
                0 => ("Kozji Pass", "Schotter · Morgen", "schotter", .86f, 130f),
                1 => ("Kehrenwand", "Asphalt · Bergauf", "asphalt", 1.13f, 125f),
                _ => ("Bijeli Vrh", "Schnee · Gipfel", "schnee", .57f, 140f),
            };
            Fahrbahn(); Zellen(); Berg(); Sichern(); Bepflanzen();
        }

        float Breite => variante switch { 0 => 7.6f, 1 => 7.2f, _ => 8.4f };

        void Fahrbahn()
        {
            var kr = new List<float>(); var st = new List<float>(); float s = 0;
            foreach (var t in Plan(variante))
            {
                if (t.art == 'G')
                {
                    foreach (var (an, h, lang) in t.kuppen) Kuppen.Add(new Kuppe { s = s + an + lang / 2, h = h, laenge = lang, sprung = h / (lang * lang) > 7e-4f });
                    // Lange Geraden schlängeln sich ganz leicht (Radius um 300 m), wie es eine Bergstraße tut. Die Richtung am Ende bleibt gleich
                    int n = Mathf.RoundToInt(t.lang), sinn = Kurven.Count % 2 == 0 ? 1 : -1; float wende = t.lang > 70 && s > 1 ? sinn / 300f : 0;
                    for (int i = 0; i < n; i++) { kr.Add(wende * Mathf.Sin((i + .5f) / n * 2 * Mathf.PI)); st.Add(t.steigung); }
                    s += n; continue;
                }
                // Krümmung steigt an, bleibt (oder wandert von r nach r2) und fällt wieder: so muss niemand das Lenkrad reißen
                float a = t.grad * Mathf.Deg2Rad, k1 = 1 / t.r, k2 = 1 / t.r2, ein = Mathf.Clamp(Mathf.Min(t.r * .42f, a * .5f / Mathf.Max(k1, k2)), 6, 26), mitte = Mathf.Max(0, 2 * (a - ein * (k1 + k2) / 2) / (k1 + k2));
                int lang2 = Mathf.RoundToInt(2 * ein + mitte), sg = t.art == 'R' ? 1 : -1, von = kr.Count; float summe = 0;
                for (int i = 0; i < lang2; i++)
                {
                    float u = i + .5f, k = Mathf.Lerp(k1, k2, Mathf.Clamp01((u - ein) / Mathf.Max(1, mitte)));
                    k *= Weich(0, ein, u) * Weich(0, ein, lang2 - u); summe += k; kr.Add(k * sg); st.Add(t.steigung);
                }
                for (int i = von; i < kr.Count; i++) kr[i] *= a / summe;
                float eng = Mathf.Min(t.r, t.r2);
                Kurven.Add(new Kurve { s = s + ein * .3f, laenge = lang2 - ein * .6f, radius = eng, richtung = sg, kehre = eng < 20 && t.grad > 130, grad = Mathf.Clamp(Mathf.RoundToInt((eng - 10) / 16), 1, 6), wird = t.r2 < t.r * .9f ? "enger" : t.r2 > t.r * 1.1f ? "weiter" : "" });
                s += lang2;
            }
            L = s; N = kr.Count + 1; Ziel = L - AUSLAUF; pts = new Punkt[N];
            var steig = Mittel(st, 16); var quer = Mittel(kr, 9); float x = 0, z = 0, yaw = 0, y = 0;
            for (int i = 0; i < N; i++)
            {
                int j = Mathf.Min(i, N - 2); float k = kr[j], S = i * DS;
                pts[i] = new Punkt { s = S, x = x, z = z, yaw = yaw, k = k, breite = Breite, neigung = -Mathf.Clamp(quer[j] * 2.6f, -.062f, .062f), y = y + Welle(S) };
                float m = yaw + k * DS / 2; x += Mathf.Sin(m) * DS; z += Mathf.Cos(m) * DS; y += steig[j] * DS; yaw += k * DS;
            }
            for (int i = 0; i < N; i++) { int a = Mathf.Max(0, i - 1), b = Mathf.Min(N - 1, i + 1); pts[i].steigung = (pts[b].y - pts[a].y) / ((b - a) * DS); }
            foreach (var k in Kurven) k.ueberKuppe = Kuppen.Exists(p => p.s < k.s + 8 && p.s + p.laenge * .6f > k.s - 26);
        }

        /// Kuppen und lange Bodenwellen in der Fahrbahn (feine Rillen nur in Rau)
        float Welle(float s)
        {
            float h = 0; foreach (var k in Kuppen) { float u = (s - k.s) / k.laenge + .5f; if (u > 0 && u < 1) { float c = Mathf.Sin(u * Mathf.PI); h += k.h * c * c; } }
            float stark = variante == 0 ? 1 : variante == 1 ? .45f : .7f, sanft = Weich(20, 90, s);
            float gruppe = Mathf.Clamp01(Mathf.Sin(s * .013f + variante * 2) * 1.6f - .3f); // Wellen kommen in Gruppen, dazwischen ist es glatt
            return h + stark * sanft * (.045f * Mathf.Sin(s * .61f) * gruppe + .10f * Mathf.Sin(s * .155f + 1) + .22f * Mathf.Sin(s * .052f + variante));
        }

        static float[] Mittel(List<float> a, int r)
        {
            int n = a.Count; var eins = new float[n]; var zwei = new float[n];
            void Lauf(Func<int, float> hol, float[] o) { double q = 0; for (int j = -r; j <= r; j++) q += hol(Mathf.Clamp(j, 0, n - 1)); for (int i = 0; i < n; i++) { o[i] = (float)(q / (2 * r + 1)); q += hol(Mathf.Min(i + r + 1, n - 1)) - hol(Mathf.Max(i - r, 0)); } }
            Lauf(i => a[i], eins); Lauf(i => eins[i], zwei); return zwei;
        }

        // ---------- Nächster Streckenpunkt ----------
        int zx, zz; int[] nah;

        /// Für jede 4-m-Zelle den nächsten Streckenpunkt merken: erst entlang der Bahn eintragen, dann nach außen weiterreichen
        void Zellen()
        {
            float ax = 1e9f, bx = -1e9f, az = 1e9f, bz = -1e9f; foreach (var p in pts) { ax = Mathf.Min(ax, p.x); bx = Mathf.Max(bx, p.x); az = Mathf.Min(az, p.z); bz = Mathf.Max(bz, p.z); }
            zx = Mathf.CeilToInt((bx - ax + 2 * RAND) / ZELLE); zz = Mathf.CeilToInt((bz - az + 2 * RAND) / ZELLE); Feld = new Rect(ax - RAND, az - RAND, zx * ZELLE, zz * ZELLE);
            nah = new int[zx * zz]; for (int i = 0; i < nah.Length; i++) nah[i] = -1;
            for (int i = 0; i < N; i++) { int cx = (int)((pts[i].x - Feld.x) / ZELLE), cz = (int)((pts[i].z - Feld.y) / ZELLE); for (int j = -1; j <= 1; j++) for (int k = -1; k <= 1; k++) Biete(cx + k, cz + j, i); }
            for (int d = 0; d < 2; d++)
            {
                for (int j = 0; j < zz; j++) for (int i = 0; i < zx; i++) { Hole(i, j, -1, 0); Hole(i, j, 0, -1); Hole(i, j, -1, -1); Hole(i, j, 1, -1); }
                for (int j = zz - 1; j >= 0; j--) for (int i = zx - 1; i >= 0; i--) { Hole(i, j, 1, 0); Hole(i, j, 0, 1); Hole(i, j, 1, 1); Hole(i, j, -1, 1); }
            }
        }
        void Hole(int i, int j, int di, int dj) { int a = i + di, b = j + dj; if (a >= 0 && b >= 0 && a < zx && b < zz && nah[b * zx + a] >= 0) Biete(i, j, nah[b * zx + a]); }
        void Biete(int i, int j, int p)
        {
            if (i < 0 || j < 0 || i >= zx || j >= zz) return; int c = j * zx + i; float x = Feld.x + (i + .5f) * ZELLE, z = Feld.y + (j + .5f) * ZELLE;
            if (nah[c] < 0 || Weg2(p, x, z) < Weg2(nah[c], x, z)) nah[c] = p;
        }
        float Weg2(int i, float x, float z) { float dx = x - pts[i].x, dz = z - pts[i].z; return dx * dx + dz * dz; }

        /// Nummer des nächsten Streckenpunkts (überall im Feld gültig)
        public int Naechster(float x, float z)
        {
            int i = Mathf.Clamp((int)((x - Feld.x) / ZELLE), 0, zx - 1), j = Mathf.Clamp((int)((z - Feld.y) / ZELLE), 0, zz - 1), b = nah[j * zx + i]; float best = Weg2(b, x, z);
            for (int n = b, r = 0; r < 12; r++) { n++; if (n >= N) break; float q = Weg2(n, x, z); if (q < best) { best = q; b = n; r = 0; } }
            for (int n = b, r = 0; r < 12; r++) { n--; if (n < 0) break; float q = Weg2(n, x, z); if (q < best) { best = q; b = n; r = 0; } }
            return b;
        }
        /// Stufenlos: Meter entlang der Bahn und Meter quer zur Mitte (rechts +)
        public (float s, float quer) Lage(float x, float z)
        {
            int i = Naechster(x, z); float s = pts[i].s, q = Quer(i, x, z), best = 1e9f;
            for (int a = Mathf.Max(0, i - 1); a <= i && a < N - 1; a++)
            {
                var p = pts[a]; var n = pts[a + 1]; float ex = n.x - p.x, ez = n.z - p.z, dx = x - p.x, dz = z - p.z, u = Mathf.Clamp01((dx * ex + dz * ez) / (ex * ex + ez * ez));
                float ox = dx - ex * u, oz = dz - ez * u, w = ox * ox + oz * oz; if (w >= best) continue; best = w; s = p.s + u * DS; q = Mathf.Sqrt(w) * Mathf.Sign(dx * ez - dz * ex);
            }
            return (s, q);
        }
        float Quer(int i, float x, float z) { var p = pts[i]; return (x - p.x) * Mathf.Cos(p.yaw) - (z - p.z) * Mathf.Sin(p.yaw); }
        public float Abstand(float x, float z) => Mathf.Abs(Lage(x, z).quer);

        public Punkt Bei(float s)
        {
            float q = Mathf.Clamp(s / DS, 0, N - 1.001f); int i = (int)q; float t = q - i; var a = pts[i]; var b = pts[i + 1];
            a.s = s; a.x = Mathf.Lerp(a.x, b.x, t); a.z = Mathf.Lerp(a.z, b.z, t); a.y = Bogen(i, t); a.yaw = Mathf.Lerp(a.yaw, b.yaw, t); a.k = Mathf.Lerp(a.k, b.k, t);
            a.neigung = Mathf.Lerp(a.neigung, b.neigung, t); a.steigung = Mathf.Lerp(a.steigung, b.steigung, t); a.breite = Mathf.Lerp(a.breite, b.breite, t); return a;
        }
        /// Höhe der Mitte ohne Knicke zwischen den Punkten
        float Bogen(int i, float t)
        {
            float a = pts[Mathf.Max(0, i - 1)].y, b = pts[i].y, c = pts[Mathf.Min(N - 1, i + 1)].y, d = pts[Mathf.Min(N - 1, i + 2)].y;
            return b + .5f * t * (c - a + t * (2 * a - 5 * b + 4 * c - d + t * (3 * (b - c) + d - a)));
        }
        public Vector3 Ort(float s, float quer, out float yaw)
        {
            var p = Bei(s); yaw = p.yaw; float x = p.x + Mathf.Cos(yaw) * quer, z = p.z - Mathf.Sin(yaw) * quer; return new Vector3(x, Hoch(x, z), z);
        }

        // ---------- Berg ----------
        int bx, bz; float[] rest;

        /// Der freie Berg ohne Straße: großer Hang, darauf Rippen und Rinnen
        float Roh(float x, float z)
        {
            float hang = variante switch { 0 => -.30f * x, 1 => .12f * z - .10f * x, _ => .24f * x };
            float rippen = 15 * Mathf.Sin(z * .0155f + 1.6f * Mathf.Sin(x * .009f)) + 9 * Mathf.Sin(x * .027f + z * .013f + 2) + 5 * Mathf.Sin(z * .041f - x * .031f + variante);
            float klein = 7 * (Rausch(x * .034f, z * .034f, 5) - .5f) + 2.6f * (Rausch(x * .11f, z * .11f, 6) - .5f);
            return hang + (variante == 1 ? .45f : 1) * rippen + klein;
        }
        /// Unterschied zwischen Straße und freiem Berg, weich im Raum verteilt: Berg + Rest = Gelände, das die Straße überall trägt
        void Berg()
        {
            bx = Mathf.CeilToInt(Feld.width / RASTER) + 4; bz = Mathf.CeilToInt(Feld.height / RASTER) + 4; rest = new float[bx * bz]; const int SCHRITT = 8;
            int m = (N - 1) / SCHRITT + 1; var px = new float[m]; var pz = new float[m]; var pd = new float[m];
            for (int i = 0; i < m; i++) { var p = pts[i * SCHRITT]; px[i] = p.x; pz[i] = p.z; pd[i] = p.y - Roh(p.x, p.z); }
            for (int j = 0; j < bz; j++) for (int i = 0; i < bx; i++)
            {
                float x = Feld.x + (i - 1) * RASTER, z = Feld.y + (j - 1) * RASTER; double q = 0, g = 0;
                for (int k = 0; k < m; k++) { double dx = x - px[k], dz = z - pz[k], w = dx * dx + dz * dz + 30; w = 1 / (w * w); q += w * pd[k]; g += w; }
                rest[j * bx + i] = (float)(q / g);
            }
        }
        /// Gelände ohne Fahrbahn und Böschung
        public float Natur(float x, float z)
        {
            float fx = Mathf.Clamp((x - Feld.x) / RASTER + 1, 1, bx - 2.001f), fz = Mathf.Clamp((z - Feld.y) / RASTER + 1, 1, bz - 2.001f); int i = (int)fx, j = (int)fz; float a = fx - i, b = fz - j;
            float Zeile(int r) { int c = r * bx + i; return Glatt(rest[c - 1], rest[c], rest[c + 1], rest[c + 2], a); }
            return Roh(x, z) + Glatt(Zeile(j - 1), Zeile(j), Zeile(j + 1), Zeile(j + 2), b);
        }
        static float Glatt(float a, float b, float c, float d, float t)
        {
            float t2 = t * t, t3 = t2 * t; return (a * (1 - 3 * t + 3 * t2 - t3) + b * (4 - 6 * t2 + 3 * t3) + c * (1 + 3 * t + 3 * t2 - 3 * t3) + d * t3) / 6;
        }

        /// Geländehöhe samt Fahrbahn, Schulter, Graben (Schnee: Schneewand) und Böschung. Überall stetig
        public float Hoch(float x, float z)
        {
            var (s, q) = Lage(x, z); float d = Mathf.Abs(q); if (d > 24) return Natur(x, z); var p = Bei(s); return Hoehe(p, q, d, x, z);
        }
        float Hoehe(in Punkt p, float q, float d, float x, float z)
        {
            float W = p.breite / 2, innen = Mathf.Clamp(q, -W - SCHULTER, W + SCHULTER), h = p.y + p.neigung * innen;
            if (variante == 1) h -= .012f * Mathf.Max(0, d - W * .3f) * (d < W + 1 ? 1 : 0) + (d >= W + 1 ? .012f * (W * .7f + 1) : 0); // Dachprofil: Wasser läuft zum Rand
            float u = d - W - SCHULTER * .4f; if (u <= 0) return h;
            float rand = variante == 2 ? .55f * Weich(0, 1.1f, u) * (1 - Weich(1.5f, 4.5f, u)) : -(variante == 1 ? .22f : .38f) * Weich(0, 1.1f, u) * (1 - Weich(1.4f, 3.2f, u));
            float w = Weich(.9f, BOESCHUNG, u); return h + rand + (w > 0 ? (Natur(x, z) - h) * w : 0);
        }
        /// Kleine Rillen und Steine, die nur Federung und Kamera spüren (Meter), feiner als jedes Netz
        public float Rau(float x, float z)
        {
            float stark = variante == 0 ? 1 : variante == 1 ? .28f : .6f; return stark * ((Rausch(x * .8f, z * .8f, 9) - .5f) * .05f + (Rausch(x * 2.1f, z * 2.1f, 10) - .5f) * .018f);
        }

        // ---------- Rand der Straße ----------
        /// Leitplanken und Steinreihen stehen dort, wo es daneben steil hinuntergeht
        void Sichern()
        {
            float grenze = variante switch { 0 => 4.2f, 1 => 1.7f, _ => 3.2f }; foreach (int seite in new[] { -1, 1 })
            {
                Planke p = null; for (float s = Start + 10; s < Ziel + 40; s += 2)
                {
                    float rand = Ort(s, seite * Bei(s).breite / 2, out _).y; var o = Bei(s); float q = seite * (o.breite / 2 + 9), x = o.x + Mathf.Cos(o.yaw) * q, z = o.z - Mathf.Sin(o.yaw) * q;
                    if (Naechster(x, z) is int n && Mathf.Abs(pts[n].s - s) > 40) continue; if (rand - Hoch(x, z) < grenze) continue;
                    if (p != null && s - p.bis < 14) p.bis = s + 2; else { p = new Planke { von = s - 4, bis = s + 2, seite = seite }; Planken.Add(p); }
                }
            }
            Planken.RemoveAll(p => p.bis - p.von < 14); Planken.Sort((a, b) => a.von.CompareTo(b.von));
        }
        /// Abstand der Planke von der Straßenmitte
        public static float PlankeQuer(in Punkt p) => p.breite / 2 + 1.05f;

        void Bepflanzen()
        {
            uint z = 17u * 7919u + (uint)variante * 104729u; float Z(float a, float b) { z ^= z << 13; z ^= z >> 17; z ^= z << 5; return a + (b - a) * (z % 100000u) / 100000f; }
            float dichte = variante switch { 0 => 9, 1 => 13, _ => 11 }; for (float s = 12; s < L - 4; s += Z(.4f, 1.6f) * dichte) foreach (int seite in new[] { -1, 1 })
            {
                var p = Bei(s + Z(-3, 3)); float q = seite * (p.breite / 2 + Z(4.2f, 15)), x = p.x + Mathf.Cos(p.yaw) * q, zz = p.z - Mathf.Sin(p.yaw) * q; bool fels = Z(0, 1) < (variante == 1 ? .4f : .25f);
                if (Abstand(x, zz) < p.breite / 2 + 4) continue; Hindernisse.Add(new Hindernis { x = x, z = zz, y = Hoch(x, zz), r = fels ? Z(.6f, 1.3f) : Z(.22f, .36f), art = fels ? "fels" : "baum" });
            }
        }

        // ---------- Rechenhilfen ----------
        public static float Weich(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
        /// Glattes Rauschen 0…1, auf jedem Rechner gleich
        public static float Rausch(float x, float y, int saat)
        {
            int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y); float a = x - i, b = y - j; a = a * a * (3 - 2 * a); b = b * b * (3 - 2 * b);
            float W(int u, int v) { unchecked { uint h = (uint)(u * 374761393 + v * 668265263 + saat * 1274126177); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }
            return (W(i, j) * (1 - a) + W(i + 1, j) * a) * (1 - b) + (W(i, j + 1) * (1 - a) + W(i + 1, j + 1) * a) * b;
        }
    }
}
