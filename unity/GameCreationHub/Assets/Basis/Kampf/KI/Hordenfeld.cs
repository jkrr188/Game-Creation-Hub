using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kampf
{
    /// Ein Strömungsfeld für viele Verfolger: Von jeder Zelle steht fest, wohin es zum Ziel geht. Einmal rechnen, alle lesen mit;
    /// darum kostet die vierzigste Figur fast nichts und niemand bleibt an einer Ecke hängen. Kennt keine Szene, ohne Unity prüfbar.
    public class Hordenfeld
    {
        public const float ZELLE = .5f;
        /// Bis hier läuft man eine Kante hinauf, bis dort klettert man
        public const float STUFE = .45f, KLETTERN = 1.6f;
        const float FALL = 3.2f;
        const int GERADE = 10, SCHRAEG = 14, KLETTERKOSTEN = 90, EIMER = 128, FERN = int.MaxValue;

        /// Boden einer Fläche: begehbare Zellen und ihre Höhe. Mehrere Felder teilen sich einen
        public class Boden
        {
            public readonly int nx, nz;
            public readonly float x0, z0;
            public readonly float[] hoehe;
            public readonly bool[] frei;
            /// Aufschlag neben Wänden, damit die Horde Abstand hält
            internal readonly byte[] eng;

            /// Höhe einer Zelle, über die niemand hinwegsteigt (Wand, Mast)
            public const float WAND = 99;
            /// pruefe(x, z) → begehbar?, Höhe des Bodens (WAND, wenn dort etwas Hohes steht)
            public Boden(Vector3 min, Vector3 max, Func<float, float, (bool frei, float hoehe)> pruefe)
            {
                x0 = min.x;
                z0 = min.z;
                nx = Mathf.Max(1, Mathf.CeilToInt((max.x - min.x) / ZELLE));
                nz = Mathf.Max(1, Mathf.CeilToInt((max.z - min.z) / ZELLE));
                hoehe = new float[nx * nz];
                frei = new bool[nx * nz];
                eng = new byte[nx * nz];
                for (int z = 0; z < nz; z++) for (int x = 0; x < nx; x++) (frei[z * nx + x], hoehe[z * nx + x]) = pruefe(x0 + (x + .5f) * ZELLE, z0 + (z + .5f) * ZELLE);
                for (int z = 0; z < nz; z++) for (int x = 0; x < nx; x++)
                {
                    if (!frei[z * nx + x]) continue;
                    for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) if (!Drin(x + a, z + b) || !frei[(z + b) * nx + x + a]) eng[z * nx + x] = 8;
                }
            }
            public bool Drin(int x, int z) => x >= 0 && z >= 0 && x < nx && z < nz;
            public int Zelle(Vector3 p)
            {
                int x = Mathf.FloorToInt((p.x - x0) / ZELLE), z = Mathf.FloorToInt((p.z - z0) / ZELLE);
                return Drin(x, z) ? z * nx + x : -1;
            }
            public Vector3 Mitte(int c) => new(x0 + (c % nx + .5f) * ZELLE, hoehe[c], z0 + (c / nx + .5f) * ZELLE);
            public bool Frei(Vector3 p) { int c = Zelle(p); return c >= 0 && frei[c]; }

            /// Nächste begehbare Zelle, auf ähnlicher Höhe zuerst. −1 = nichts in der Nähe
            public int Naechste(Vector3 p, int weit = 8)
            {
                int cx = Mathf.FloorToInt((p.x - x0) / ZELLE), cz = Mathf.FloorToInt((p.z - z0) / ZELLE), best = -1;
                float note = float.MaxValue;
                for (int a = -weit; a <= weit; a++) for (int b = -weit; b <= weit; b++)
                {
                    if (!Drin(cx + a, cz + b)) continue;
                    int c = (cz + b) * nx + cx + a;
                    if (!frei[c]) continue;
                    float n = a * a + b * b + 3 * Mathf.Abs(hoehe[c] - p.y);
                    if (n < note) { note = n; best = c; }
                }
                return best;
            }
            /// Höhe zwischen den Zellmitten; Nachbarn jenseits einer Kante zählen nicht mit
            public float Hoehe(Vector3 p, float alt)
            {
                float u = (p.x - x0) / ZELLE - .5f, v = (p.z - z0) / ZELLE - .5f;
                int x = Mathf.FloorToInt(u), z = Mathf.FloorToInt(v);
                float summe = 0, gewicht = 0;
                for (int i = 0; i < 4; i++)
                {
                    int a = x + (i & 1), b = z + (i >> 1);
                    if (!Drin(a, b)) continue;
                    int c = b * nx + a;
                    if (!frei[c] || Mathf.Abs(hoehe[c] - alt) > STUFE) continue;
                    float w = (1 - Mathf.Abs(u - a)) * (1 - Mathf.Abs(v - b)) + 1e-4f;
                    summe += hoehe[c] * w;
                    gewicht += w;
                }
                return gewicht > 0 ? summe / gewicht : alt;
            }
            /// Kommt man von a geradeaus nach b, ohne Wand und ohne hohe Kante?
            public bool Gerade(Vector3 a, Vector3 b)
            {
                float dx = b.x - a.x, dz = b.z - a.z, l = Mathf.Sqrt(dx * dx + dz * dz);
                int n = Mathf.Max(1, Mathf.CeilToInt(l / (ZELLE * .5f))), alt = Zelle(a);
                for (int i = 1; i <= n; i++)
                {
                    int c = Zelle(new Vector3(a.x + dx * i / n, 0, a.z + dz * i / n));
                    if (c < 0 || !frei[c] || alt >= 0 && Mathf.Abs(hoehe[c] - hoehe[alt]) > STUFE) return false;
                    alt = c;
                }
                return true;
            }
        }

        public readonly Boden boden;
        /// Kosten bis zum Ziel in Zehnteln einer Zelle; FERN = kein Weg
        int[] fertig, neu;
        readonly List<int>[] eimer = new List<int>[EIMER];
        int stand, offen, zielNeu = -1;
        public int Ziel { get; private set; } = -1;
        public bool Bereit => Ziel >= 0;
        bool rechnet;
        static readonly (int x, int z, int k)[] NACHBARN = { (1, 0, GERADE), (-1, 0, GERADE), (0, 1, GERADE), (0, -1, GERADE), (1, 1, SCHRAEG), (1, -1, SCHRAEG), (-1, 1, SCHRAEG), (-1, -1, SCHRAEG) };

        public Hordenfeld(Boden b)
        {
            boden = b;
            fertig = new int[b.nx * b.nz];
            neu = new int[b.nx * b.nz];
            Array.Fill(fertig, FERN);
            for (int i = 0; i < EIMER; i++) eimer[i] = new List<int>(64);
        }

        /// Ziel verlegen. Gerechnet wird in Schritt; bis dahin gilt das alte Feld weiter
        public void Setze(Vector3 p)
        {
            int c = boden.Naechste(p);
            if (c < 0 || rechnet || c == Ziel) return;
            zielNeu = c;
            Array.Fill(neu, FERN);
            for (int i = 0; i < EIMER; i++) eimer[i].Clear();
            neu[c] = 0;
            eimer[0].Add(c);
            offen = 1;
            stand = 0;
            rechnet = true;
        }
        /// Höchstens so viele Zellen in diesem Schritt (Rechenzeit gleichmäßig verteilen)
        public void Schritt(int zellen)
        {
            while (rechnet && zellen > 0)
            {
                if (offen == 0) { (fertig, neu) = (neu, fertig); Ziel = zielNeu; rechnet = false; return; }
                var l = eimer[stand % EIMER];
                if (l.Count == 0) { stand++; continue; }
                int c = l[l.Count - 1];
                l.RemoveAt(l.Count - 1);
                offen--;
                if (neu[c] != stand) continue; // inzwischen billiger erreicht
                zellen--;
                int cx = c % boden.nx, cz = c / boden.nx;
                foreach (var (x, z, k) in NACHBARN)
                {
                    if (!boden.Drin(cx + x, cz + z)) continue;
                    int b = (cz + z) * boden.nx + cx + x;
                    if (!boden.frei[b]) continue;
                    // Gelaufen wird von b nach c
                    int kosten = Kante(b, c, x != 0 && z != 0, k);
                    if (kosten < 0) continue;
                    int neuW = stand + kosten + boden.eng[b];
                    if (neuW >= neu[b]) continue;
                    Merke(b, neuW);
                }
                for (int r = 0; r < 4; r++)
                {   // über den gesperrten Streifen an einer Kante: hinauf oder hinunter
                    int b = Drueber(c, NACHBARN[r].x, NACHBARN[r].z);
                    if (b < 0) continue;
                    int kosten = Kante(b, c, false, 0);
                    if (kosten > 0 && stand + kosten < neu[b]) Merke(b, stand + kosten);
                }
            }
        }
        void Merke(int b, int w)
        {
            neu[b] = w;
            eimer[w % EIMER].Add(b);
            offen++;
        }
        /// Neben jeder Kiste ist ein Streifen gesperrt (dort passt kein Körper hin). Die freie Zelle dahinter, wenn sie höher oder tiefer
        /// liegt und nichts Hohes dazwischen steht, sonst −1
        int Drueber(int c, int dx, int dz)
        {
            int cx = c % boden.nx, cz = c / boden.nx;
            for (int s = 1; s <= 3; s++)
            {
                if (!boden.Drin(cx + dx * s, cz + dz * s)) return -1;
                int b = (cz + dz * s) * boden.nx + cx + dx * s;
                if (!boden.frei[b]) { if (boden.hoehe[b] > boden.hoehe[c] + KLETTERN) return -1; continue; }
                return s > 1 && Mathf.Abs(boden.hoehe[b] - boden.hoehe[c]) > STUFE ? b : -1;
            }
            return -1;
        }
        int Kante(int von, int nach, bool schraeg, int k)
        {
            float h = boden.hoehe[nach] - boden.hoehe[von];
            if (Mathf.Abs(h) <= STUFE)
            {
                if (!schraeg) return k;
                // nicht über Ecken schneiden
                int a = nach / boden.nx * boden.nx + von % boden.nx, b = von / boden.nx * boden.nx + nach % boden.nx;
                return boden.frei[a] && boden.frei[b] ? k : -1;
            }
            if (schraeg || h > KLETTERN || h < -FALL) return -1;
            return h > 0 ? KLETTERKOSTEN : 25;
        }

        /// Weglänge zum Ziel in Metern, unendlich = kein Weg
        public float Weit(Vector3 p)
        {
            int c = boden.Zelle(p);
            if (c >= 0 && !boden.frei[c]) c = boden.Naechste(p, 2);
            return c < 0 || fertig[c] == FERN ? float.PositiveInfinity : fertig[c] * ZELLE / GERADE;
        }
        /// Nächste Wegmarke von p aus. kante = dort geht es eine hohe Kante hinauf oder hinunter
        public bool Weiter(Vector3 p, out Vector3 marke, out bool kante)
        {
            marke = p;
            kante = false;
            int c = boden.Zelle(p);
            if (c < 0 || !boden.frei[c]) { c = boden.Naechste(p, 3); if (c < 0) return false; marke = boden.Mitte(c); return true; }
            if (fertig[c] == FERN) return false;
            if (c == Ziel) return true;
            // Drei Zellen voraus: glatter Lauf statt Treppen
            int jetzt = c;
            for (int s = 0; s < 3; s++)
            {
                int n = Besser(jetzt);
                if (n < 0) break;
                if (Mathf.Abs(boden.hoehe[n] - boden.hoehe[jetzt]) > STUFE)
                {
                    if (s > 0) break; // erst bis an die Kante
                    marke = boden.Mitte(n);
                    kante = true;
                    return true;
                }
                if (s > 0 && !boden.Gerade(p, boden.Mitte(n))) break;
                jetzt = n;
            }
            marke = boden.Mitte(jetzt);
            return true;
        }
        int Besser(int c)
        {
            int best = -1, note = fertig[c], cx = c % boden.nx, cz = c / boden.nx;
            foreach (var (x, z, k) in NACHBARN)
            {
                if (!boden.Drin(cx + x, cz + z)) continue;
                int b = (cz + z) * boden.nx + cx + x;
                if (!boden.frei[b] || fertig[b] >= note || Kante(c, b, x != 0 && z != 0, k) < 0) continue;
                note = fertig[b];
                best = b;
            }
            for (int r = 0; r < 4; r++)
            {
                int b = Drueber(c, NACHBARN[r].x, NACHBARN[r].z);
                if (b < 0 || fertig[b] >= note || Kante(c, b, false, 0) < 0) continue;
                note = fertig[b];
                best = b;
            }
            return best;
        }
    }
}
