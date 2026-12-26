using System.Collections.Generic;
using Spiele.Meridian.Regeln;
using UnityEngine;

namespace Spiele.Meridian
{
    /// <summary>
    /// Vorausgerechneter Wurf: bis zu drei Würfel fallen, prallen ab, rollen aus und zeigen am Ende genau die gewünschten Zahlen.
    /// Maße in Würfelkanten: Ablage y = 0, x = rechts, z = vom Betrachter weg. Kein Unity-Physiksystem, damit unity/werkzeuge/meridiantest-wurf dieselbe Rechnung prüft.
    /// </summary>
    public sealed class WuerfelBahn
    {
        /// <summary>Zeit zwischen zwei gespeicherten Bildern.</summary>
        public const float Takt = 1f / 60f;
        /// <summary>Hier dürfen Würfel liegen bleiben: Abstand von der Mittellinie und halbe Tiefe. Näher als Grenze kommt auch im Flug keiner an die andere Seite.</summary>
        public const float Innen = 0.8f, Aussen = 3.25f, Tief = 1.15f, Grenze = 0.5f;

        const int Teile = 5, MaxBilder = 84, Ausklang = 7;
        const float Schwere = 55f, Rund = 0.1f, Kern = 0.5f - Rund, Sprung = 0.3f, Reibung = 0.36f, Traeg = 6f; // Traeg = 1 / Trägheitsmoment eines Würfels mit Masse und Kante 1

        /// <summary>Wohin die Seite mit 1 bis 6 Augen im Würfelmodell zeigt (siehe Katalog.wuerfel).</summary>
        public static readonly Vector3[] Seite = { new Vector3(0, 0, 0), new Vector3(0, 1, 0), new Vector3(0, 0, 1), new Vector3(1, 0, 0), new Vector3(-1, 0, 0), new Vector3(0, 0, -1), new Vector3(0, -1, 0) };

        public struct Aufschlag { public int bild, wuerfel; public float kraft; }

        /// <summary>Je Würfel und Bild. lagen enthält die Augen schon richtig, orte die Würfelmitte.</summary>
        public Vector3[][] orte;
        public Quaternion[][] lagen;
        public int bilder;
        public readonly List<Aufschlag> toene = new List<Aufschlag>();
        /// <summary>So viele Anläufe hat die Rechnung gebraucht. Über 90 = Notlösung ohne Rollen.</summary>
        public int versuche;
        public float Dauer => (bilder - 1) * Takt;

        struct Koerper { public Vector3 p, v, w; public Quaternion q; }
        struct Kontakt { public int a, b; public Vector3 n, ra, rb; public float soll, summe, tief; }

        static readonly Vector3[] proben = Proben();
        readonly Koerper[] k;
        readonly Kontakt[] kontakte = new Kontakt[160];
        int zahlKontakte;

        /// <summary>zahlen = 1 bis 6 je Würfel, seite = -1 linke Hälfte, 1 rechte Hälfte.</summary>
        public WuerfelBahn(int[] zahlen, int seite, Zufall zufall)
        {
            int n = zahlen.Length;
            k = new Koerper[n];
            orte = new Vector3[n][]; lagen = new Quaternion[n][];
            for (int i = 0; i < n; i++) { orte[i] = new Vector3[MaxBilder]; lagen[i] = new Quaternion[MaxBilder]; }
            bool gut = false;
            for (versuche = 1; versuche <= 90 && !gut; versuche++) gut = Versuche(seite, zufall);
            versuche--;
            if (!gut) { versuche = 91; Notloesung(seite); }
            for (int i = 0; i < n; i++) Beschrifte(i, zahlen[i], zufall);
        }

        static Vector3[] Proben()
        {
            // Acht Ecken, dann zwölf Kantenmitten (nur gegen andere Würfel)
            var l = new List<Vector3>();
            for (int i = 0; i < 8; i++) l.Add(new Vector3((i & 1) == 0 ? -Kern : Kern, (i & 2) == 0 ? -Kern : Kern, (i & 4) == 0 ? -Kern : Kern));
            for (int a = -1; a <= 1; a += 2)
                for (int b = -1; b <= 1; b += 2) { l.Add(new Vector3(0, a * Kern, b * Kern)); l.Add(new Vector3(a * Kern, 0, b * Kern)); l.Add(new Vector3(a * Kern, b * Kern, 0)); }
            return l.ToArray();
        }

        static float Zahl(Zufall z, float a, float b) => a + (b - a) * (float)z.Eins();

        static Quaternion Drehung(Zufall z)
        {
            float u = (float)z.Eins(), a = Zahl(z, 0, 2 * Mathf.PI), b = Zahl(z, 0, 2 * Mathf.PI), s = Mathf.Sqrt(1 - u), t = Mathf.Sqrt(u);
            return new Quaternion(s * Mathf.Sin(a), s * Mathf.Cos(a), t * Mathf.Sin(b), t * Mathf.Cos(b));
        }

        bool Versuche(int seite, Zufall z)
        {
            int n = k.Length;
            for (int i = 0; i < n; i++)
            {
                // Aus der Hand von vorn unten, außerhalb des Bildes, leicht zur Mitte hin
                float x = 1.7f + 1.2f * i + Zahl(z, -0.1f, 0.1f);
                k[i].p = new Vector3(seite * x, 1.3f + 0.9f * (i % 2) + Zahl(z, 0, 0.3f), -4.4f - 1.2f * (i % 2));
                k[i].q = Drehung(z);
                k[i].v = new Vector3(seite * (Zahl(z, -0.5f, 0.7f) - 0.45f * i), Zahl(z, 1.5f, 4f), Zahl(z, 9.5f, 12f) + 1.2f * (i % 2));
                k[i].w = new Vector3(Zahl(z, 8f, 20f), Zahl(z, -5f, 5f), Zahl(z, -4f, 4f));
            }
            toene.Clear();
            int ruhig = 0;
            bilder = 0;
            while (bilder < MaxBilder)
            {
                for (int i = 0; i < n; i++)
                {
                    orte[i][bilder] = k[i].p; lagen[i][bilder] = k[i].q;
                    if (float.IsNaN(k[i].p.x + k[i].q.x)) return false;
                    for (int j = 0; j < i; j++) if (Ueberlappt(k[i].p, k[i].q, k[j].p, k[j].q, 0.455f)) return false;
                }
                bilder++;
                if (ruhig >= 3) break;
                bool still = true;
                for (int i = 0; i < n; i++) if (k[i].v.sqrMagnitude > 0.3f || k[i].w.sqrMagnitude > 1f || k[i].p.y > 0.56f) still = false;
                ruhig = still ? ruhig + 1 : 0;
                for (int t = 0; t < Teile; t++) Schritt(Takt / Teile);
            }
            if (ruhig < 3 || bilder < 48) return false;
            // Alle zusammen so verschieben, dass sie im Feld liegen; untereinander ändert sich dadurch nichts
            float links = 99, rechts = -99, vorn = 99, hinten = -99, mitte = 99;
            for (int i = 0; i < n; i++)
            {
                links = Mathf.Min(links, k[i].p.x * seite); rechts = Mathf.Max(rechts, k[i].p.x * seite); vorn = Mathf.Min(vorn, k[i].p.z); hinten = Mathf.Max(hinten, k[i].p.z);
                for (int b = 0; b < bilder; b++) mitte = Mathf.Min(mitte, orte[i][b].x * seite);
            }
            if (rechts - links > Aussen - Innen || hinten - vorn > 2 * Tief) return false;
            float dx = Mathf.Max(0, Mathf.Max(Innen - links, Grenze - mitte)), dz = Mathf.Max(0, -Tief - vorn) - Mathf.Max(0, hinten - Tief);
            if (dx == 0) dx = -Mathf.Min(Mathf.Max(0, rechts - Aussen), mitte - Grenze);
            if (rechts + dx > Aussen + 0.001f || Mathf.Abs(dz) > 1.4f) return false;
            var schub = new Vector3(seite * dx, 0, dz);
            for (int i = 0; i < n; i++) { k[i].p += schub; for (int b = 0; b < bilder; b++) orte[i][b] += schub; }
            for (int i = 0; i < n; i++)
            {
                Vector3 p = k[i].p;
                Vector3 oben = Oben(k[i].q, out float gerade);
                if (gerade < 0.985f) return false;
                // Der Rest einer Schieflage verschwindet in den letzten Bildern, danach liegt er genau eben
                Quaternion richte = Quaternion.FromToRotation(k[i].q * oben, new Vector3(0, 1, 0));
                float hebe = 0.5f - p.y;
                for (int b = 0; b < Ausklang; b++)
                {
                    float g = (b + 1f) / Ausklang;
                    g = g * g * (3 - 2 * g);
                    int s = bilder - Ausklang + b;
                    lagen[i][s] = Quaternion.Slerp(lagen[i][s], richte * lagen[i][s], g);
                    orte[i][s] += new Vector3(0, hebe * g, 0);
                }
                Vector3 ende = orte[i][bilder - 1];
                orte[i][bilder - 1] = new Vector3(ende.x, 0.5f, ende.z);
                Quaternion flach = lagen[i][bilder - 1];
                lagen[i][bilder - 1] = Quaternion.FromToRotation(flach * oben, new Vector3(0, 1, 0)) * flach;
                k[i].p = orte[i][bilder - 1]; k[i].q = lagen[i][bilder - 1];
            }
            for (int i = 0; i < n; i++) for (int j = 0; j < i; j++) if (Ueberlappt(k[i].p, k[i].q, k[j].p, k[j].q, 0.505f)) return false;
            return true;
        }

        /// <summary>Falls die Rechnung nie aufgeht: gerade herunterfallen und liegen bleiben.</summary>
        void Notloesung(int seite)
        {
            bilder = 30;
            toene.Clear();
            for (int i = 0; i < k.Length; i++)
            {
                toene.Add(new Aufschlag { bild = 14, wuerfel = i, kraft = 1f });
                for (int b = 0; b < bilder; b++)
                {
                    float t = b / 14f, y = t < 1 ? 4f * (1 - t * t) : 0.4f * Mathf.Sin(Mathf.Clamp01((b - 14) / 15f) * Mathf.PI);
                    orte[i][b] = new Vector3(seite * (0.9f + 1.15f * i), 0.5f + Mathf.Max(0, y), 0);
                    lagen[i][b] = Quaternion.AngleAxis(Mathf.Min(1, t) * 360f, new Vector3(1, 0, 0));
                }
            }
        }

        // ---------- Körper ----------

        void Schritt(float h)
        {
            int n = k.Length;
            zahlKontakte = 0;
            for (int i = 0; i < n; i++)
            {
                k[i].v += new Vector3(0, -Schwere * h, 0);
                k[i].v *= 1 - 0.15f * h; k[i].w *= 1 - 1.8f * h;
                for (int e = 0; e < 8; e++)
                {
                    Vector3 arm = k[i].q * proben[e];
                    float tief = Rund - (k[i].p.y + arm.y);
                    if (tief > 0) Merke(i, -1, new Vector3(0, 1, 0), arm - new Vector3(0, Rund, 0), default, tief);
                }
                for (int j = 0; j < n; j++) if (j != i) Beruehre(i, j);
            }
            for (int runde = 0; runde < 6; runde++) for (int c = 0; c < zahlKontakte; c++) Loese(ref kontakte[c]);
            for (int i = 0; i < n; i++)
            {
                k[i].p += k[i].v * h;
                float w = k[i].w.magnitude;
                if (w > 1e-4f) k[i].q = Quaternion.AngleAxis(w * h * Mathf.Rad2Deg, k[i].w / w) * k[i].q;
                Quaternion q = k[i].q;
                float l = 1 / Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
                k[i].q = new Quaternion(q.x * l, q.y * l, q.z * l, q.w * l);
            }
            // Eindringen sanft herausschieben, ohne Schwung zu geben
            for (int c = 0; c < zahlKontakte; c++)
            {
                Kontakt t = kontakte[c];
                float s = Mathf.Max(0, t.tief - 0.004f) * 0.22f;
                if (t.b < 0) k[t.a].p += t.n * s; else { k[t.a].p += t.n * (s * 0.5f); k[t.b].p -= t.n * (s * 0.5f); }
            }
        }

        /// <summary>Ecken und Kanten von Würfel a gegen den gerundeten Würfel b.</summary>
        void Beruehre(int a, int b)
        {
            if ((k[a].p - k[b].p).sqrMagnitude > 3f) return;
            Quaternion zurueck = Quaternion.Inverse(k[b].q);
            foreach (Vector3 probe in proben)
            {
                Vector3 arm = k[a].q * probe, l = zurueck * (k[a].p + arm - k[b].p);
                var nah = new Vector3(Mathf.Clamp(l.x, -Kern, Kern), Mathf.Clamp(l.y, -Kern, Kern), Mathf.Clamp(l.z, -Kern, Kern));
                Vector3 d = l - nah;
                float weit = d.magnitude;
                if (weit > 2 * Rund) continue;
                if (weit < 1e-4f)
                {
                    // Schon im Kern: zur nächsten Seite hinaus
                    float ax = Kern - Mathf.Abs(l.x), ay = Kern - Mathf.Abs(l.y), az = Kern - Mathf.Abs(l.z);
                    d = ax < ay && ax < az ? new Vector3(Mathf.Sign(l.x), 0, 0) : ay < az ? new Vector3(0, Mathf.Sign(l.y), 0) : new Vector3(0, 0, Mathf.Sign(l.z));
                    weit = -Mathf.Min(ax, Mathf.Min(ay, az));
                }
                else d = d / weit;
                Vector3 normale = k[b].q * d;
                Merke(a, b, normale, arm - normale * Rund, k[a].p + arm - normale * Rund - k[b].p, 2 * Rund - weit);
            }
        }

        void Merke(int a, int b, Vector3 n, Vector3 ra, Vector3 rb, float tief)
        {
            if (zahlKontakte >= kontakte.Length) return;
            float vn = Vector3.Dot(Tempo(a, b, ra, rb), n);
            kontakte[zahlKontakte++] = new Kontakt { a = a, b = b, n = n, ra = ra, rb = rb, tief = tief, soll = vn < -1.4f ? -vn * Sprung : 0 };
            if (vn < -3f && bilder > 0 && (toene.Count == 0 || bilder - toene[toene.Count - 1].bild > 3)) toene.Add(new Aufschlag { bild = bilder, wuerfel = a, kraft = Mathf.Clamp01(-vn / 14f) });
        }

        Vector3 Tempo(int a, int b, Vector3 ra, Vector3 rb)
        {
            Vector3 v = k[a].v + Vector3.Cross(k[a].w, ra);
            return b < 0 ? v : v - k[b].v - Vector3.Cross(k[b].w, rb);
        }

        void Loese(ref Kontakt c)
        {
            float neu = Mathf.Max(0, c.summe + (c.soll - Vector3.Dot(Tempo(c.a, c.b, c.ra, c.rb), c.n)) / Masse(c, c.n)), stoss = neu - c.summe;
            c.summe = neu;
            Stosse(c, c.n * stoss);
            Vector3 v = Tempo(c.a, c.b, c.ra, c.rb), quer = v - c.n * Vector3.Dot(v, c.n);
            float s = quer.magnitude;
            if (s < 1e-4f) return;
            quer = quer / s;
            Stosse(c, quer * -Mathf.Min(s / Masse(c, quer), Reibung * Mathf.Max(0, stoss) + Reibung * 0.2f * c.summe));
        }

        float Masse(Kontakt c, Vector3 n) => (1 + Traeg * Vector3.Cross(c.ra, n).sqrMagnitude) + (c.b < 0 ? 0 : 1 + Traeg * Vector3.Cross(c.rb, n).sqrMagnitude);

        void Stosse(Kontakt c, Vector3 j)
        {
            k[c.a].v += j; k[c.a].w += Vector3.Cross(c.ra, j) * Traeg;
            if (c.b >= 0) { k[c.b].v -= j; k[c.b].w -= Vector3.Cross(c.rb, j) * Traeg; }
        }

        // ---------- Lage und Augen ----------

        /// <summary>Welche Achse des Würfels zeigt nach oben?</summary>
        static Vector3 Oben(Quaternion q, out float gerade)
        {
            Vector3 beste = Seite[1];
            gerade = -2;
            for (int s = 1; s <= 6; s++) { float d = (q * Seite[s]).y; if (d > gerade) { gerade = d; beste = Seite[s]; } }
            return beste;
        }

        /// <summary>Dreht das Würfelbild im Körper so, dass am Ende die gewünschte Zahl oben liegt. Ein Würfel sieht von außen danach gleich aus.</summary>
        void Beschrifte(int i, int zahl, Zufall z)
        {
            Vector3 oben = Oben(lagen[i][bilder - 1], out _), quer = Seite[1];
            int ab = z.Bis(6);
            for (int s = 0; s < 6; s++) { quer = Seite[1 + (ab + s) % 6]; if (Mathf.Abs(Vector3.Dot(quer, oben)) < 0.5f) break; }
            Vector3 augen = Seite[zahl < 1 ? 1 : zahl > 6 ? 6 : zahl];
            Quaternion bild = Quaternion.LookRotation(quer, oben) * Quaternion.Inverse(Quaternion.LookRotation(Quer(augen), augen));
            for (int b = 0; b < bilder; b++) lagen[i][b] = lagen[i][b] * bild;
        }

        static Vector3 Quer(Vector3 achse) => Mathf.Abs(achse.y) > 0.5f ? new Vector3(0, 0, 1) : new Vector3(0, 1, 0);

        /// <summary>Lage, bei der die Zahl in Richtung blick zeigt: von den vier möglichen die, die am nächsten an jetzt liegt.</summary>
        public static Quaternion Zeige(int zahl, Vector3 blick, Vector3 auf, Quaternion jetzt)
        {
            Vector3 augen = Seite[zahl < 1 ? 1 : zahl > 6 ? 6 : zahl];
            Quaternion grund = Quaternion.LookRotation(auf, blick), innen = Quaternion.Inverse(Quaternion.LookRotation(Quer(augen), augen)), beste = grund * innen;
            float nah = -1;
            for (int i = 0; i < 4; i++)
            {
                Quaternion q = grund * Quaternion.AngleAxis(i * 90f, new Vector3(0, 1, 0)) * innen;
                float d = Mathf.Abs(q.x * jetzt.x + q.y * jetzt.y + q.z * jetzt.z + q.w * jetzt.w);
                if (d > nah) { nah = d; beste = q; }
            }
            return beste;
        }

        /// <summary>Überschneiden sich zwei Würfel mit dieser halben Kante? (Trennachsen)</summary>
        public static bool Ueberlappt(Vector3 pa, Quaternion qa, Vector3 pb, Quaternion qb, float halb)
        {
            Vector3 d = pb - pa;
            if (d.sqrMagnitude > halb * halb * 12f) return false;
            Vector3 a0 = qa * new Vector3(1, 0, 0), a1 = qa * new Vector3(0, 1, 0), a2 = qa * new Vector3(0, 0, 1), b0 = qb * new Vector3(1, 0, 0), b1 = qb * new Vector3(0, 1, 0), b2 = qb * new Vector3(0, 0, 1);
            bool Trennt(Vector3 n)
            {
                if (n.sqrMagnitude < 1e-4f) return false;
                float r = Mathf.Abs(Vector3.Dot(a0, n)) + Mathf.Abs(Vector3.Dot(a1, n)) + Mathf.Abs(Vector3.Dot(a2, n)) + Mathf.Abs(Vector3.Dot(b0, n)) + Mathf.Abs(Vector3.Dot(b1, n)) + Mathf.Abs(Vector3.Dot(b2, n));
                return Mathf.Abs(Vector3.Dot(d, n)) > r * halb;
            }
            if (Trennt(a0) || Trennt(a1) || Trennt(a2) || Trennt(b0) || Trennt(b1) || Trennt(b2)) return false;
            return !(Trennt(Vector3.Cross(a0, b0)) || Trennt(Vector3.Cross(a0, b1)) || Trennt(Vector3.Cross(a0, b2)) || Trennt(Vector3.Cross(a1, b0)) || Trennt(Vector3.Cross(a1, b1)) || Trennt(Vector3.Cross(a1, b2))
                || Trennt(Vector3.Cross(a2, b0)) || Trennt(Vector3.Cross(a2, b1)) || Trennt(Vector3.Cross(a2, b2)));
        }
    }
}
