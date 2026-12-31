using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

/// Ferne: ein echtes Gebirge rund um das Tal (1,5 bis 6 km). Flüsse und Rutschungen formen es im Editor aus gehobenem Land (Stromkraft-Erosion, fester Seed),
/// daraus kommen Netz und Bild. Hinter dem ersten Vorberg stehen von selbst die nächsten Ketten, mit Graten, Rinnen und Schutthalden.
/// Sonne, Schatten und Himmelslicht sind ins Bild gerechnet (Leuchtdichte in nits), die Luft davor macht der Nebel aus MotocrossLicht. Rechnet ohne Unity-Objekte.
public static class MotocrossFerne
{
    // ---------- Zahlen zum Nachstellen ----------
    /// Nach jeder Änderung an Form oder Farbe erhöhen: Die Bilder liegen fertig in Erzeugt und werden sonst nicht neu gerechnet
    const int STAND = 15;
    public const int BREIT = 16384, SPALTEN = 1536, ZEILEN = 40;
    /// Bildzeilen je Ring: Die hinteren tragen die großen Wände (zusammen 55 MB in BC7)
    public static readonly int[] HOCH = { 512, 1024, 1024 };
    /// Ringe vom Tal nach außen, jeder ein Netz und ein Bild
    public static readonly float[] RINGE = { 1760, 2450, 3450, 4900 };
    public static int KETTEN => RINGE.Length - 1;
    /// Hellster Wert im Bild (cd/m²)
    public const float NITS = 14000;
    public class Stil
    {
        public float hoch = 1000;                 // höchster Gipfel über dem Tal in Metern
        public float waldgrenze = 520;            // darüber Matten, dann Fels
        public float schnee = 9999;               // ab hier Schneereste
        public float stufen;                      // Höhe der Felsbänke bei Tafelbergen, 0 = keine
        public float offen = .35f;                // so hoch bleibt das Land in Richtung Sonne
        public Vector3 wiese, matte, wald, fels, geroell; // Farbe (linear)
        public int saat;
    }
    static readonly Stil HEIDE = new()
    {
        hoch = 1500, waldgrenze = 640, schnee = 1130, saat = 11,
        wiese = new(.105f, .125f, .040f), matte = new(.130f, .120f, .055f), wald = new(.022f, .036f, .015f), fels = new(.150f, .138f, .124f), geroell = new(.185f, .172f, .155f),
    };
    static readonly Stil PARK = new()
    {
        hoch = 1700, waldgrenze = 720, schnee = 1240, saat = 23,
        wiese = new(.085f, .130f, .035f), matte = new(.110f, .125f, .045f), wald = new(.020f, .038f, .015f), fels = new(.150f, .145f, .140f), geroell = new(.190f, .183f, .173f),
    };
    static readonly Stil GRUBE = new()
    {
        hoch = 800, waldgrenze = -1, stufen = 78, offen = .5f, saat = 37,
        wiese = new(.250f, .120f, .062f), matte = new(.270f, .135f, .070f), wald = new(.060f, .062f, .028f), fels = new(.330f, .125f, .062f), geroell = new(.300f, .140f, .078f),
    };
    public static Stil L => Strecken.Aktiv switch { "grube" => GRUBE, "freeride" => PARK, _ => HEIDE };

    // ---------- Rechenhilfen ----------
    static float Weich(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
    static float Punkt(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
    static Vector3 Eins(Vector3 a) => a * (1 / Mathf.Max(1e-6f, Mathf.Sqrt(Punkt(a, a))));
    static Vector3 Mal(Vector3 a, Vector3 b) => new(a.x * b.x, a.y * b.y, a.z * b.z);
    static Vector3 Misch(Vector3 a, Vector3 b, float t) { t = Mathf.Clamp01(t); return a * (1 - t) + b * t; }
    /// Rauschen in mehreren Größen, 0…1, Mitte 0,5
    static float Fbm(float x, float z, int s, int n) { float v = 0, a = .5f, m = 0; for (int i = 0; i < n; i++) { v += a * Bewuchs.Rausch(x, z, s + i); m += a; a *= .5f; x = x * 2.03f + 7; z = z * 2.03f + 3; } return v / m; }

    // ---------- Höhenfeld ----------
    const int GROB = 640, G = 1280, FEIN = 3200;  // Täler und Kämme · Seitenrinnen und Rutschungen · Netz und Bild
    const float ZELLE = 10, DX = 4;               // Meter je Zelle von G und FEIN
    const float HALB = G * ZELLE / 2;
    static float[] hoehen, schutt, rinne, licht, frei; // Höhe, abgerutschtes Geröll, Wasserläufe, Sonnenschatten, freier Himmel
    static string stand;

    /// Rechnet das Gebirge der aktiven Strecke, falls es noch nicht da ist. sonne = Richtung zur Sonne
    public static void Rechne(Vector3 sonne)
    {
        string s = Strecken.Aktiv + sonne.x.ToString("0.00") + sonne.z.ToString("0.00") + sonne.y.ToString("0.00");
        if (stand == s) return;
        var l = L;
        var grob = Erodiere(l, Mathf.Atan2(sonne.x, sonne.z), out var ab, out var fluss);
        Verfeinere(l, grob, ab, fluss);
        Beleuchte(sonne);
        stand = s;
    }
    /// Strecke ohne Berge: vergisst das Gebirge der vorigen
    public static void Leer() { hoehen = null; stand = null; }
    /// Wie stark sich das Land hebt: 0 im Tal, voll ab gut 3 km. Zur Sonne hin niedriger, damit sie frei steht
    static float Hebung(Stil l, float x, float z, float abend)
    {
        float r = Mathf.Sqrt(x * x + z * z), w = Mathf.Atan2(x, z);
        float fuss = 1500 + 480 * (Fbm(x / 1500 + 31, z / 1500, l.saat, 2) - .3f);
        float u = Weich(fuss, fuss + 800, r) * (.50f + .50f * Weich(2100, 3300, r)) * (.30f + 1.4f * Fbm(x / 2300, z / 2300 + 9, l.saat + 5, 2));
        float weg = Mathf.Abs(Mathf.DeltaAngle(w * Mathf.Rad2Deg, abend * Mathf.Rad2Deg));
        return u * Mathf.Lerp(l.offen, 1, Weich(12, 60, weg));
    }
    /// Flüsse schneiden sich ein, während das Land steigt (implizit nach Braun und Willett). Rechnet auf n × n Zellen, zelle = Kantenlänge gemessen an GROB.
    /// Gibt zurück, wie viel Land (in Zellen von GROB) durch jede Zelle entwässert
    static float[] Schneide(float[] h, float[] hub, int n, float zelle, int schritte, int saat, float staerke = 1)
    {
        const float HAERTE = .8f, KERBE = .42f; // mehr = tiefere Täler; größere KERBE = steilere Spitzen, flachere Talböden
        int alle = n * n; float land = zelle * zelle; var ziel = new int[alle]; var weit = new float[alle]; var A = new float[alle]; var folge = new int[alle];
        var erstes = new int[alle]; var naechstes = new int[alle]; var stapel = new int[alle];
        for (int t = 0; t < schritte; t++)
        {
            Parallel.For(1, n - 1, j => { for (int i = 1; i < n - 1; i++)
            {
                int c = j * n + i, beste = c; float steil = 0, d = 1;
                for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++)
                {
                    if (a == 0 && b == 0) continue; int k = c + b * n + a; float e = a != 0 && b != 0 ? 1.4142f : 1, g = (h[c] - h[k]) / e * (.8f + .4f * Bewuchs.Zahl(c, k - c, saat)); // etwas Zufall, sonst laufen alle Rinnen in acht Richtungen
                    if (h[k] < h[c] && g > steil) { steil = g; beste = k; d = e; }
                }
                ziel[c] = beste; weit[c] = d * zelle;
            } });
            for (int i = 0; i < n; i++) { ziel[i] = i; ziel[(n - 1) * n + i] = (n - 1) * n + i; ziel[i * n] = i * n; ziel[i * n + n - 1] = i * n + n - 1; }
            for (int c = 0; c < alle; c++) { erstes[c] = -1; A[c] = land; }
            for (int c = 0; c < alle; c++) if (ziel[c] != c) { naechstes[c] = erstes[ziel[c]]; erstes[ziel[c]] = c; }
            int zahl = 0; for (int w = 0; w < alle; w++)
            {
                if (ziel[w] != w) continue; int oben = 0; stapel[oben++] = w; // Mündung zuerst, dann flussauf
                while (oben > 0) { int c = stapel[--oben]; folge[zahl++] = c; for (int k = erstes[c]; k >= 0; k = naechstes[k]) stapel[oben++] = k; }
            }
            for (int q = zahl - 1; q >= 0; q--) { int c = folge[q]; if (ziel[c] != c) A[ziel[c]] += A[c]; }
            for (int q = 0; q < zahl; q++) { int c = folge[q]; float o = h[c] + hub[c]; if (ziel[c] == c) { h[c] = o; continue; } float f = staerke * HAERTE * Mathf.Pow(A[c], KERBE) / weit[c]; h[c] = (o + f * h[ziel[c]]) / (1 + f); }
        }
        return A;
    }
    /// Erst die großen Täler in 20-m-Zellen, dann die Rinnen in den Hängen in 10-m-Zellen, danach rutschen zu steile Hänge nach
    static float[] Erodiere(Stil l, float abend, out float[] halden, out float[] fluss)
    {
        var grob = new float[GROB * GROB]; var hebt = new float[GROB * GROB];
        Parallel.For(0, GROB, j => { for (int i = 0; i < GROB; i++)
        {
            float x = (i - GROB / 2) * 2 * ZELLE, z = (j - GROB / 2) * 2 * ZELLE; bool rand = i == 0 || j == 0 || i == GROB - 1 || j == GROB - 1; float u = rand ? 0 : Hebung(l, x, z, abend);
            hebt[j * GROB + i] = u; grob[j * GROB + i] = rand ? 0 : 4 * u + 2.2f * Fbm(x / 1100, z / 1100, l.saat + 12, 5) + .1f * Bewuchs.Zahl(i, j, l.saat); // Gefälle zum Tal: Die Täler laufen vom Kamm zur Strecke
        } });
        Schneide(grob, hebt, GROB, 1, 60, l.saat + 80);
        int n = G * G; var h = new float[n]; var hub = new float[n];
        Parallel.For(1, G - 1, j => { for (int i = 1; i < G - 1; i++) { float x = (i - G / 2) * ZELLE, z = (j - G / 2) * ZELLE; h[j * G + i] = Mathf.Max(0, Weichgelesen(grob, x, z, GROB) + .35f * (Bewuchs.Rausch(x / 31, z / 31, l.saat + 13) - .5f)); hub[j * G + i] = Weichgelesen(hebt, x, z, GROB); } });
        Schneide(h, hub, G, .5f, 16, l.saat + 81);
        // auf Meter bringen: höchster Gipfel = l.hoch, die obersten 0,02 % zählen nicht
        var sorte = (float[])h.Clone(); Array.Sort(sorte); float mal = l.hoch / sorte[(int)(n * .9998f)]; for (int c = 0; c < n; c++) h[c] *= mal;
        var ab = halden = new float[n]; var neu = new float[n]; var weg = new float[n]; var an = new int[n];
        Rutsche(60); fluss = Schneide(h, new float[n], G, .5f, 2, l.saat + 82, .10f); Rutsche(10); // nach dem Rutschen schneidet Wasser neue Rinnen in die glatten Flanken
        void Rutsche(int mal) { for (int t = 0; t < mal; t++)
        {
            // Was steiler liegt als sein Schüttwinkel, gibt an den tiefsten Nachbarn ab. Fels hält bis gut 55 Grad, Schutt liegt bei 30
            Parallel.For(1, G - 1, j => { for (int i = 1; i < G - 1; i++)
            {
                int c = j * G + i; float halt = .50f + .80f * Weich(.25f, .75f, .6f * Bewuchs.Rausch(i * .055f, j * .055f, l.saat + 20) + .4f * Bewuchs.Rausch(i * .21f, j * .21f, l.saat + 21)), viel = 0; int wo = -1;
                for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++) { if (a == 0 && b == 0) continue; int k = c + b * G + a; float e = (a != 0 && b != 0 ? 1.4142f : 1) * ZELLE, zu = h[c] - h[k] - halt * e; if (zu > viel) { viel = zu; wo = k; } }
                an[c] = wo; weg[c] = viel * .32f;
            } });
            for (int c = 0; c < n; c++) if (an[c] > 0 && weg[c] > 0) { h[c] -= weg[c]; h[an[c]] += weg[c]; ab[an[c]] += weg[c]; ab[c] *= .97f; }
        } }
        // Mulden und Halden glätten sich, Grate bleiben scharf
        Parallel.For(1, G - 1, j => { for (int i = 1; i < G - 1; i++) { int c = j * G + i; float m = (h[c - 1] + h[c + 1] + h[c - G] + h[c + G]) * .25f; neu[c] = Mathf.Lerp(h[c], m, h[c] > m ? .12f : .45f); } });
        return neu;
    }
    static float Kubisch(float a, float b, float c, float d, float t) => b + .5f * t * (c - a + t * (2 * a - 5 * b + 4 * c - d + t * (3 * (b - c) + d - a)));
    static float Weichgelesen(float[] f, float x, float z, int n = G)
    {
        float m = n / (G * ZELLE), u = Mathf.Clamp(x * m + n / 2, 1, n - 3), v = Mathf.Clamp(z * m + n / 2, 1, n - 3); int i = (int)u, j = (int)v; float a = u - i, b = v - j;
        float R(int q) { int k = (j + q) * n + i; return Kubisch(f[k - 1], f[k], f[k + 1], f[k + 2], a); }
        return Kubisch(R(-1), R(0), R(1), R(2), b);
    }
    /// Kleine Rinnen, die der Falllinie folgen: Wellen quer zum Hang, je Zelle leicht versetzt
    static float Rinnen(float x, float z, float sx, float sz, int s)
    {
        int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(z); float fx = x - i, fz = z - j, v = 0, m = 0;
        for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++)
        {
            float px = fx - a - .5f - .6f * (Bewuchs.Zahl(i + a, j + b, s) - .5f), pz = fz - b - .5f - .6f * (Bewuchs.Zahl(i + a, j + b, s + 1) - .5f), w = Mathf.Exp(-2.4f * (px * px + pz * pz));
            v += w * Mathf.Cos(6.2832f * (px * sx + pz * sz)); m += w;
        }
        return v / m;
    }
    static void Verfeinere(Stil l, float[] grob, float[] ab, float[] fluss)
    {
        hoehen = new float[FEIN * FEIN]; schutt = new float[FEIN * FEIN]; rinne = new float[FEIN * FEIN];
        var lauf = new float[G * G]; for (int c = 0; c < lauf.Length; c++) lauf[c] = Mathf.Log(Mathf.Max(.25f, fluss[c]));
        Parallel.For(0, FEIN, j => { for (int i = 0; i < FEIN; i++)
        {
            float x = (i - FEIN / 2) * DX, z = (j - FEIN / 2) * DX, r = Mathf.Sqrt(x * x + z * z); int c = j * FEIN + i; if (r < 1300 || r > 6300) continue;
            float vx = 26 * (Bewuchs.Rausch(x / 150, z / 150, l.saat + 30) - .5f), vz = 26 * (Bewuchs.Rausch(x / 150, z / 150, l.saat + 31) - .5f), X = x + vx, Z = z + vz;
            float h = Weichgelesen(grob, X, Z) * Weich(1320, 1620, r), gx = (Weichgelesen(grob, X + 24, Z) - Weichgelesen(grob, X - 24, Z)) / 48, gz = (Weichgelesen(grob, X, Z + 24) - Weichgelesen(grob, X, Z - 24)) / 48, steil = Mathf.Sqrt(gx * gx + gz * gz);
            if (l.stufen <= 0 && steil > .55f && h > l.waldgrenze * .55f)
            {   // Runde Rippen brechen zu ebenen Platten: Jeder Block nimmt Höhe und Neigung seiner Mitte, dazwischen stehen harte Kanten
                const float P = 82, D = 16; Block(X / P, h / 95, Z / P, l.saat + 99, out _, out _, out _, out _, out float wx, out float wz); wx *= P; wz *= P; float mx = X - wx, mz = Z - wz;
                float eben = Weichgelesen(grob, mx, mz) + wx * (Weichgelesen(grob, mx + D, mz) - Weichgelesen(grob, mx - D, mz)) / (2 * D) + wz * (Weichgelesen(grob, mx, mz + D) - Weichgelesen(grob, mx, mz - D)) / (2 * D);
                h += .75f * Mathf.Clamp(eben - h, -34, 34) * Weich(.55f, .85f, steil) * Weich(.55f, .8f, h / l.waldgrenze);
            }
            float halde = Mathf.Clamp01(Weichgelesen(ab, X, Z) / 26) * (1 - Weich(.62f, .90f, steil)); // nur was flach genug liegt, ist eine Halde
            schutt[c] = halde; rinne[c] = Weichgelesen(lauf, X, Z);
            float stark = Mathf.Min(1, steil * 1.5f) * (1 - .75f * halde) * Weich(8, 70, h), rauh = 0;
            if (stark > .02f)
            {
                float k = 1.5f / Mathf.Max(.2f, steil), sx = -gz * k, sz = gx * k; // quer zum Hang
                float wild = .5f + Bewuchs.Rausch(x / 210, z / 210, l.saat + 46), tal = Rinnen(x / 150, z / 150, sx, sz, l.saat + 42), scharf = Rinnen(x / 62, z / 62, sx, sz, l.saat + 40), klein = Rinnen(x / 27, z / 27, sx, sz, l.saat + 44); // schmale Kerben, breite Rippen dazwischen
                rauh = (12 * wild * (.55f - Mathf.Abs(tal)) + 8 * wild * (Mathf.Abs(scharf) - .6f) + 5 * (.5f - Mathf.Abs(klein))) * (l.stufen > 0 ? 1 : 1 - .85f * Weich(.30f, .60f, h / l.waldgrenze)); // im Fels wären gleichmäßige Rinnen ein Faltenvorhang
                float grat = 1 - Mathf.Abs(2 * Bewuchs.Rausch(x / 46, z / 46, l.saat + 50) - 1), zacke = 1 - Mathf.Abs(2 * Bewuchs.Rausch(x / 17, z / 17, l.saat + 51) - 1); rauh += 9 * (grat - .6f) + 5 * (zacke - .6f);
            }
            h = Mathf.Max(0, h + rauh * stark);
            if (l.stufen <= 0 && h > l.waldgrenze * .5f)
            {   // Pfeiler und Türme: gratiges Rauschen, jede Größe sitzt nur auf den Rücken der nächstgrößeren
                float v = 0, a = 1, w = 1, px = x / 230 + 11, pz = z / 230 - 5; for (int o = 0; o < 4; o++) { float q = 1 - Mathf.Abs(2 * Bewuchs.Rausch(px, pz, l.saat + 54 + o) - 1); q *= q * w; v += q * a; w = Mathf.Clamp01(q * 1.7f); a *= .46f; float t = px; px = 1.62f * px + 1.28f * pz + 3; pz = 1.62f * pz - 1.28f * t + 8; }
                h += 74 * (v - .55f) * Weich(.35f, .8f, steil) * Weich(.55f, 1.05f, h / l.waldgrenze) * (1 - .8f * halde);
            }
            if (l.stufen > 0)
            {   // Tafelberge: harte Bänke stehen als Wand, weiche dazwischen als flacher Hang
                float q = (h + 20 * (Fbm(x / 500, z / 500, l.saat + 60, 2) - .5f)) / l.stufen, e = Mathf.Floor(q), f = q - e; f = f < .62f ? f * .42f : .26f + (f - .62f) * 1.947f;
                h = Mathf.Lerp(h, (e + f) * l.stufen, Weich(20, 90, h) * .85f);
            }
            else if (steil > .5f)
            {   // Felsbänder: schräg liegende harte Schichten treten als Stufen aus den Wänden
                float lage = Schicht(l, x, z, h), stark2 = Weich(.5f, .9f, steil) * Weich(.5f, .95f, h / l.waldgrenze) * (1 - halde), wo = Weich(.30f, .58f, Bewuchs.Rausch(x / 260, z / 260, l.saat + 66));
                float hart = Mathf.Min(1.9f, steil) * stark2; h += Bank(lage, 74) * stark2 * wo * .95f;
                // Kantige Blöcke in drei Größen, im Raum gerechnet statt von oben: Pfeiler, Kanzeln und schräge Simse, dazwischen Kamine
                float eins = Block(x / 190, h / 230, z / 190, l.saat + 100, out _, out _, out _, out float kamin), zwei = Block(x / 72, lage / 38, z / 72, l.saat + 101, out _, out _, out _, out float spalt), drei = Block(x / 21, lage / 14, z / 21, l.saat + 102, out _, out _, out _, out _);
                h += hart * (50 * eins + 11 * zwei + 3 * drei - 16 * (1 - Weich(0, .13f, kamin)) - 3 * (1 - Weich(0, .10f, spalt)));
            }
            hoehen[c] = h;
        } });
    }
    /// Lage in der Schichtfolge des Gesteins (Meter). Die Schichten sind gefaltet: Sie fallen überall anders ein, laufen nirgends lange waagrecht
    static float Schicht(Stil l, float x, float z, float h)
        => h + .16f * x + .09f * z + 260 * (Bewuchs.Rausch(x / 830, z / 830, l.saat + 61) - .5f) + 90 * (Bewuchs.Rausch(x / 290, z / 290, l.saat + 62) - .5f) + 30 * (Bewuchs.Rausch(x / 95, z / 95, l.saat + 63) - .5f);
    /// Verschiebung in Metern, die aus gleichmäßigem Hang Absatz und Wand macht
    static float Bank(float h, float hoch) { float f = h / hoch - Mathf.Floor(h / hoch); return hoch * ((f < .7f ? f * .36f : .252f + (f - .7f) * 2.493f) - f); }
    /// Gebrochener Fels: Der Raum zerfällt in Blöcke, jeder steht anders weit vor und ist anders gekippt. Gibt den Vorsprung (rund ±0,8), die Kippung und den Abstand zur nächsten Fuge
    static float Block(float x, float y, float z, int s, out float kx, out float kz, out float eigen, out float fuge) => Block(x, y, z, s, out kx, out kz, out eigen, out fuge, out _, out _);
    /// wx, wz = waagrechter Weg von der Mitte des Blocks bis hierher, in Blöcken
    static float Block(float x, float y, float z, int s, out float kx, out float kz, out float eigen, out float fuge, out float wx, out float wz)
    {
        int i = Mathf.FloorToInt(x - .5f), j = Mathf.FloorToInt(y - .5f), k = Mathf.FloorToInt(z - .5f); float d1 = 99, d2 = 99, px = 0, py = 0, pz = 0; eigen = 0;
        for (int q = 0; q < 8; q++)
        {
            int a = i + (q & 1), b = j + (q >> 1 & 1), c = k + (q >> 2); float e = Bewuchs.Zahl(a + b * 1619, c + b * 31337, s), f = e * 61, g; f -= Mathf.Floor(f); g = f * 53; g -= Mathf.Floor(g);
            float dx = x - a - .1f - .8f * e, dy = y - b - .1f - .8f * f, dz = z - c - .1f - .8f * g, d = dx * dx + dy * dy + dz * dz;
            if (d < d1) { d2 = d1; d1 = d; eigen = e; px = dx; py = dy; pz = dz; } else if (d < d2) d2 = d;
        }
        wx = px; wz = pz; float w = eigen * 97; w -= Mathf.Floor(w); float v = eigen * 211; v -= Mathf.Floor(v); kx = 1.5f * (w - .5f); kz = 1.5f * (v - .5f); fuge = Mathf.Sqrt(d2) - Mathf.Sqrt(d1); float u = eigen * 389; u -= Mathf.Floor(u);
        return u - .5f + kx * px + kz * pz + .5f * py;
    }
    static float Lies(float[] f, float x, float z)
    {
        float u = Mathf.Clamp(x / DX + FEIN / 2, 0, FEIN - 2), v = Mathf.Clamp(z / DX + FEIN / 2, 0, FEIN - 2); int i = (int)u, j = (int)v, k = j * FEIN + i; float a = u - i, b = v - j;
        return (f[k] * (1 - a) + f[k + 1] * a) * (1 - b) + (f[k + FEIN] * (1 - a) + f[k + FEIN + 1] * a) * b;
    }
    /// Sonnenschatten und freier Himmel in halber Feinheit, danach weich gelesen
    static void Beleuchte(Vector3 sonne)
    {
        licht = new float[FEIN * FEIN]; frei = new float[FEIN * FEIN]; float flach = Mathf.Sqrt(sonne.x * sonne.x + sonne.z * sonne.z), sx = sonne.x / flach, sz = sonne.z / flach, hoch = sonne.y / flach;
        var kreis = new (float x, float z)[8]; for (int k = 0; k < 8; k++) kreis[k] = (Mathf.Cos(k * Mathf.PI / 4), Mathf.Sin(k * Mathf.PI / 4));
        Parallel.For(0, FEIN / 2, j => { for (int i = 0; i < FEIN / 2; i++)
        {
            int c = (j * FEIN + i) * 2; float x = (i * 2 - FEIN / 2) * DX, z = (j * 2 - FEIN / 2) * DX, r = Mathf.Sqrt(x * x + z * z), s = 1, a = 0; if (r < 1500 || r > 6000) { Setze(1, 1); continue; }
            float h = hoehen[c] + 3; for (float d = 16; d < 2600 && s > 0; d *= 1.17f) s = Mathf.Min(s, .5f + (h + hoch * d - Lies(hoehen, x + sx * d, z + sz * d)) / (d * .035f + 3));
            foreach (var (kx, kz) in kreis) { float w = 0; for (float d = 22; d < 700; d *= 2.1f) w = Mathf.Max(w, (Lies(hoehen, x + kx * d, z + kz * d) - h) / d); a += 1 / (1 + w * w); }
            Setze(Mathf.Clamp01(s), a / 8);
            void Setze(float p, float q) { licht[c] = licht[c + 1] = licht[c + FEIN] = licht[c + FEIN + 1] = p; frei[c] = frei[c + 1] = frei[c + FEIN] = frei[c + FEIN + 1] = q; }
        } });
    }

    // ---------- Farbe ----------
    /// Höhe des Gebirges über dem Hügelland; x, z von der Mitte aus. 0 im Tal
    public static float Hoehe(float x, float z) => hoehen == null ? 0 : Lies(hoehen, x, z);
    /// Welche Baumspitze steht vor dieser Stelle, von der Strecke aus gesehen? Das Bild liegt auf dem Hang, die Bäume sind aber aufrecht hineingemalt:
    /// schmale Kegel mit Zweigstufen, einer hellen und einer dunklen Seite. Der vorderste gewinnt. klein = Größe an der Baumgrenze
    static bool Baumspitze(Stil l, float x, float z, float h, float gx, float gz, float wald, float klein, out Vector3 n, out float hell, out float eigen)
    {
        const float QUER = 5.0f, TIEF = 5.5f; // Meter von Baum zu Baum am inneren Rand jedes Rings
        n = default; hell = eigen = 0; float r = Mathf.Sqrt(x * x + z * z), ex = x / r, ez = z / r, innen = RINGE[0]; foreach (float q in RINGE) if (q <= r) innen = q;
        int rund = Mathf.RoundToInt(6.2831853f * innen / QUER); float breit = 6.2831853f * r / rund, winkel = Mathf.Repeat(Mathf.Atan2(x, z) / 6.2831853f, 1) * rund;
        float auf = Mathf.Max(.14f, gx * ex + gz * ez - (h + 60) / r); // so viel Baum verdeckt der Hang dahinter je Meter
        float weit = Mathf.Min(42, 21 * klein / auf); int i0 = Mathf.FloorToInt(winkel), j1 = Mathf.FloorToInt(r / TIEF);
        for (int j = Mathf.FloorToInt((r - weit) / TIEF); j <= j1; j++) for (int a = -1; a <= 1; a++)
        {
            int i = ((i0 + a) % rund + rund) % rund; float e = Bewuchs.Zahl(i, j, 403); if (wald < .12f + .8f * e) continue; // nach oben hin löst sich der Wald in einzelne Bäume auf
            float vor = r - (j + Bewuchs.Zahl(i, j, 401)) * TIEF; if (vor < 0) continue; float y = auf * vor, hoch = (12 + 9 * Bewuchs.Zahl(i, j, 404)) * klein; if (y >= hoch) continue;
            float stufe = y * .55f + e * 7; stufe -= Mathf.Floor(stufe); float halb = (hoch * .19f + .5f) * (1 - y / hoch) * (1.12f - .42f * stufe) + .12f, u = (winkel - i0 - a - .15f - .7f * Bewuchs.Zahl(i, j, 402)) * breit / halb; if (u <= -1 || u >= 1) continue;
            float vorn = Mathf.Sqrt(1 - u * u) * .75f; n = Eins(new(ez * u - ex * vorn, .42f + .25f * stufe, -ex * u - ez * vorn)); eigen = e; hell = (.75f + .8f * Bewuchs.Zahl(i, j, 405)) * (.45f + .85f * y / hoch) * (1.12f - .35f * stufe); return true;
        }
        return false;
    }
    /// Farbe des Bodens und Normale nach Neigung, Höhe und Wölbung. grund = Neigung des Hügellands darunter, zurSonne = waagrecht (für Schneereste im Schatten)
    /// amNetz = Höhe, auf der diese Stelle im Netz wirklich zu sehen ist: Danach richten sich Blöcke, Schichten und Körnung. Mit der wahren Höhe zog das grobe Netz jede kleine Stufe zu Schlieren auseinander
    public static Vector3 Farbe(float x, float z, float grundx, float grundz, out Vector3 n, out float wald, Vector3 zurSonne = default, float amNetz = float.NaN)
    {
        const float W = 14; // Meter: so weit reicht der Vergleich, ob eine Stelle Rinne oder Rippe ist
        var l = L; float h = Lies(hoehen, x, z), y = float.IsNaN(amNetz) ? h : amNetz, ho = Lies(hoehen, x + DX, z), hw = Lies(hoehen, x - DX, z), hn = Lies(hoehen, x, z + DX), hs = Lies(hoehen, x, z - DX), gx = (ho - hw) / (2 * DX) + grundx, gz = (hn - hs) / (2 * DX) + grundz;
        float mulde = (Lies(hoehen, x + W, z) + Lies(hoehen, x - W, z) + Lies(hoehen, x, z + W) + Lies(hoehen, x, z - W)) * .25f - h; // Meter: Minus = Rippe, Plus = Rinne
        const float R = 52; float schlucht = Weich(3, 22, (Lies(hoehen, x + R, z) + Lies(hoehen, x - R, z) + Lies(hoehen, x, z + R) + Lies(hoehen, x, z - R)) * .25f - h);
        float steil = Mathf.Sqrt(gx * gx + gz * gz), gross = Fbm(x / 620, z / 620, l.saat + 70, 3), fleck = Bewuchs.Rausch(x / 95, z / 95, l.saat + 74), wand = Weich(.5f, .9f, steil), seite = gx * gx / Mathf.Max(1e-5f, gx * gx + gz * gz), fein = Korn(21, 75), korn = Korn(5.5f, 76), krume = Korn(2.4f, 78);
        // An steilen Wänden von vorn gemessen statt von oben, sonst ziehen sich alle Flecken zu senkrechten Streifen
        float Korn(float m, int s) { float flachher = wand < 1 ? Bewuchs.Rausch(x / m, z / m, l.saat + s) : 0; if (wand <= 0) return flachher; return Mathf.Lerp(flachher, Mathf.Lerp(Bewuchs.Rausch(x / m, y / m, l.saat + s), Bewuchs.Rausch(z / m, y / m, l.saat + s + 20), seite), wand); }
        float bach = Weich(3.6f, 6.4f, Lies(rinne, x, z)), halde = Lies(schutt, x, z), kerbe = Weich(.6f, 4.5f, mulde), rippe = Weich(.6f, 4.5f, -mulde); var c = Misch(l.wiese, l.matte, Weich(.3f, .8f, h / Mathf.Max(60, l.waldgrenze)) + (fleck - .5f)); wald = 0;
        c = c * (.66f + .34f * fein + .34f * korn); float tief = l.waldgrenze > 0 ? 1 - Weich(.45f, 1, h / l.waldgrenze) : 0; // unten hält der Wald den Hang, oben liegt der Fels frei
        float fels = Weich(.66f, .86f, steil - .70f * tief + (fein - .5f) * .30f + (korn - .5f) * .28f + .14f * rippe - .12f * kerbe) * (1 - .75f * Weich(.45f, .9f, tief)), schicht = Schicht(l, x, z, y) + 26 * (Bewuchs.Zahl(Mathf.FloorToInt((x + 40 * fleck) / 170), Mathf.FloorToInt((z + 40 * fleck) / 170), l.saat + 67) - .5f), band = l.stufen > 0 ? Bewuchs.Rausch((h + 26 * gross) / 9, gross * 3 + fleck * .5f, l.saat + 77) : .6f * Bewuchs.Rausch(schicht / 23, fleck * 2, l.saat + 77) + .4f * Bewuchs.Rausch(schicht / 7, fein, l.saat + 79);
        // Fels: Schichten, dunkle Wasserstreifen in den Rinnen, frische helle Kanten auf den Rippen
        float streif = l.stufen > 0 ? .44f : .22f * Weich(.32f, .70f, .6f * Bewuchs.Rausch(x / 130, (z + y) / 130, l.saat + 68) + .4f * fein); // Bänder treten nur stellenweise hervor, dazwischen bricht der Fels ohne Ordnung
        float ton = .38f + .22f * (1 - streif / .44f) + streif * band + .26f * fein + .32f * korn + .20f * krume; ton *= (1 - (l.stufen > 0 ? .36f : .20f) * kerbe) * (1 - .22f * schlucht) * (1 + (l.stufen > 0 ? .20f : .10f) * rippe) * (.70f + .55f * gross);
        float ax = 0, az = 0, bx = 0, bz = 0; // Kippung der kleinen Blöcke
        if (l.waldgrenze > 0 && (fels > .02f || steil > .45f || h > l.waldgrenze * .8f) || l.waldgrenze <= 0 && steil > .3f)
        {   // Bruchflächen von 10 und 4 m mit harten Kanten und dunklen Fugen, im Raum gerechnet: an der Wand so scharf wie am Boden
            Block(x / 11, schicht / 8, z / 11, l.saat + 103, out ax, out az, out float e1, out float f1, out float w1, out float v1); Block(x / 4.6f, y / 4.1f, z / 4.6f, l.saat + 104, out bx, out bz, out float e2, out float f2);
            Block(x / 34, schicht / 19, z / 34, l.saat + 105, out float cx, out float cz, out float e3, out float f3, out float w3, out float v3); float bank = schicht / 26 + .35f * fein, fuge = Mathf.Abs(bank - Mathf.Floor(bank) - .5f) * 2; // e3 = ganze Platten, fuge = dunkle Naht zwischen zwei Bänken
            ton *= (.62f + .30f * e3 + .30f * e1 + .20f * e2) * (.58f + .42f * Weich(0, .11f, f1)) * (.80f + .20f * Weich(0, .16f, f2)) * (.58f + .42f * Weich(0, .09f, f3)) * (1 - .30f * Weich(.90f, .98f, fuge) * Weich(.42f, .60f, fleck * .5f + korn * .5f)) * 1.12f;
            // Jede Platte hat eine Neigung, die ihrer Mitte: ebene Flächen mit harten Kanten statt weicher Wülste
            float flach = .85f * Weich(.45f, .8f, steil) * (l.stufen > 0 ? .5f : 1), gx1 = 0, gz1 = 0; void Mitte(float mx, float mz, float wie) { gx1 += wie * (Lies(hoehen, mx + DX, mz) - Lies(hoehen, mx - DX, mz)) / (2 * DX); gz1 += wie * (Lies(hoehen, mx, mz + DX) - Lies(hoehen, mx, mz - DX)) / (2 * DX); }
            if (flach > 0) { Mitte(x - 34 * w3, z - 34 * v3, .6f); Mitte(x - 11 * w1, z - 11 * v1, .4f); gx = Mathf.Lerp(gx, gx1 + grundx + .55f * cx, flach); gz = Mathf.Lerp(gz, gz1 + grundz + .55f * cz, flach); }
        }
        var stein = Mal(l.fels * ton, new(1 + .16f * (fleck - .4f), 1, 1 - .30f * (fleck - .4f))); stein = Misch(stein, Mal(stein, new(.50f, .56f, .42f)), tief); // im Wald bemoost und im Schatten der Bäume, kein weißer Fleck
        float rau = 1;
        if (l.waldgrenze > 0)
        {
            // Ab der Baumgrenze erst Matten auf flachen Absätzen, weiter oben gibt der Rasen auf
            float oben = h / l.waldgrenze; fels *= 1 - .55f * Weich(.56f, .72f, band) * Weich(1.25f, .8f, steil) * Weich(1.5f, 1.1f, oben); fels = Mathf.Max(fels, Weich(1.55f, 2.3f, oben + .8f * (fleck - .5f) + .45f * (korn - .5f) + steil * .55f - .30f) * .95f);
            float geroell = Mathf.Max(Mathf.Max(halde * 1.5f, schlucht * 1.1f) * Weich(.6f, .95f, oben), bach * Weich(.7f, 1.0f, oben) * .8f) * Weich(.25f, .5f, steil + .3f * korn);
            if (steil > .3f && steil < 1.3f && oben > .5f)
            {   // Schuttkegel: hier flach genug, dass Geröll liegen bleibt, und bergauf steht eine Wand, die es liefert
                float ux = gx / steil, uz = gz / steil, W1 = Lies(hoehen, x + ux * 45, z + uz * 45), W2 = Lies(hoehen, x + ux * 110, z + uz * 110), W3 = Lies(hoehen, x + ux * 210, z + uz * 210);
                float ueber = Mathf.Max(Weich(1.0f, 1.25f, (W2 - W1) / 65), .8f * Weich(1.0f, 1.25f, (W3 - W2) / 100) * Weich(.40f, .60f, fleck * .6f + fein * .4f)); geroell = Mathf.Max(geroell, ueber * Weich(.5f, .68f, oben) * Weich(1.25f, 1.0f, steil) * Weich(.3f, .45f, steil));
            }
            c = Misch(c, l.geroell * (.52f + .40f * korn + .40f * krume), geroell * Weich(.25f, .55f, geroell + .5f * (fein - .5f)));
            fels *= 1 - .85f * Weich(.25f, .6f, geroell) * Weich(1.25f, 1.0f, steil); c = Misch(c, stein, fels); rau = Mathf.Max(Mathf.Max(fels, .35f * geroell), .45f * Weich(.5f, .9f, steil));
            // Wald: ausgefranster Saum. Auf Rippen steigt er hoch, in den Rinnen reißen ihn Lawinen und Bäche weit hinunter
            float grenze = l.waldgrenze * (.84f + .50f * (gross - .5f) + .42f * (fleck - .5f) + .16f * (fein - .5f)) - bach * 210 + 60 * rippe;
            float saum = 1 - Weich(grenze * .80f, grenze * 1.22f, h), licht = Weich(.67f, .73f, .80f * Bewuchs.Rausch(x / 460, z / 460, l.saat + 72) + .20f * fleck + .09f * (fein - .5f) + .03f * (korn - .5f)) * Weich(1.0f, .7f, steil); // wenige große Lichtungen mit ausgefranstem Rand
            c = Misch(c, l.wald * (1.1f + 1.0f * korn), .9f * Weich(.05f, .6f, saum) * (1 - licht) * (1 - .85f * fels * (1 - tief)) * (1 - .6f * Weich(.55f, .9f, oben) * Weich(.60f, .42f, fein * .6f + korn * .4f))); // Lücken zwischen den Bäumen sind Unterholz, keine hellen Wiesenflecken
            // Oberhalb des Waldes: Latschen in Flecken, dazwischen Rasen, immer dünner bis in den Fels
            float latschen = Weich(grenze * 1.55f, grenze * .95f, h + 70 * (fein - .5f)) * Weich(.44f, .56f, korn * .45f + fein * .55f); c = Misch(c, l.wald * (1.5f + 1.2f * korn), .85f * latschen * (1 - .55f * fels));
            float kegel = Weich(.3f, .7f, geroell) * Weich(.52f, .75f, oben) * Weich(1.25f, 1.0f, steil); c = Misch(c, l.geroell * (.75f + .30f * korn + .40f * krume), .9f * kegel); // Schuttkegel am Wandfuß laufen hell in den Wald aus
            wald = saum * (1 - Weich(1.25f, 1.9f, steil - .7f * tief)); wald *= .35f + .65f * Weich(.28f, .42f, gross * .8f + .2f * fleck + steil * .24f); wald = Mathf.Max(wald, .42f * Weich(grenze * 1.45f, grenze, h) * Weich(.42f, .62f, fleck * .6f + fein * .4f) * (1 - .8f * fels)); wald *= 1 - .9f * Weich(.5f, .9f, halde) * Weich(.45f, .7f, oben);
            // Lawinenrinnen ziehen als helle Schneisen durch den Wald herunter, dazwischen Lichtungen und Kahlschläge
            float lawine = Weich(.30f, .62f, bach * .75f + schlucht * .55f + .3f * (fein - .5f)) * Weich(.30f, .55f, oben) * Weich(.44f, .60f, Bewuchs.Rausch(x / 330, z / 330, l.saat + 71)); wald *= 1 - lawine;
            wald *= (1 - licht) * (1 - .85f * kegel); c = Misch(c, Misch(l.matte, l.geroell, .35f * korn + .35f * bach) * (.55f + .45f * korn), lawine * .6f * (1 - fels));
        }
        else
        {
            c = Misch(c, l.geroell * (.52f + .45f * korn + .40f * krume), Mathf.Max(halde * .8f, bach * .7f)); c = Misch(c, Mal(stein, band > .55f ? new Vector3(1.18f, 1.45f, 1.5f) : new Vector3(1, 1, 1)), fels); rau = Mathf.Max(fels, .3f);
            wald = .75f * Weich(.60f, .74f, korn * .6f + fleck * .4f) * (1 - Weich(.35f, .7f, steil)); // Dornbüsche
        }
        if (rau > .05f)
        {   // Risse und Kanten, die das Höhenfeld nicht mehr fasst
float k = rau * Mathf.Min(1.5f, .30f + steil * .75f); gx += k * (.42f * ax + .34f * bx); gz += k * (.42f * az + .34f * bz);
        }
        n = Eins(new(-gx, 1, -gz));
        if (h > l.schnee * .55f)
        {   // Schneereste: in Rinnen und auf Absätzen, auf der Schattenseite tiefer herunter, mit harten Rändern
            float schatten = -(n.x * zurSonne.x + n.z * zurSonne.z), liegt = h + 300 * (fleck - .5f) + 120 * (fein - .5f) + 130 * kerbe + 420 * schlucht + 90 * bach - 150 * rippe + 170 * schatten - 420 * Mathf.Max(0, steil - .75f);
            float s = Weich(l.schnee - 25, l.schnee + 45, liegt + 60 * (korn - .5f)) * Mathf.Max(Weich(.95f, .70f, steil), Weich(.35f, .75f, schlucht) * Weich(1.25f, 1.0f, steil)); c = Misch(c, new Vector3(.66f, .69f, .74f) * (.90f + .12f * korn), s * .94f); n = Eins(Misch(n, Eins(new(-(ho - hw) / (2 * DX), 1.15f, -(hn - hs) / (2 * DX))), s * .8f)); wald *= 1 - s;
        }
        if (wald > .02f)
        {
            c = Misch(c, l.wald * .50f, .9f * Weich(.35f, .85f, wald)); // unter dichten Kronen ist es dunkel
            float klein = l.waldgrenze > 0 ? Mathf.Lerp(1, .5f, Weich(.75f, 1.15f, h / l.waldgrenze)) : .35f; // zur Baumgrenze hin werden sie kleiner
            if (Baumspitze(l, x, z, h, gx, gz, wald, klein, out var nb, out float hell, out float eigen))
            {
                float laub = l.waldgrenze > 0 ? Weich(.62f, .72f, fleck * .6f + eigen * .4f) * tief : 1; // unten mischt sich helleres Laub ein
                c = Mal(l.wald * (hell * (.62f + .45f * fleck + .35f * gross)), new(1 + .7f * laub, 1 + .5f * laub, 1 + .1f * laub)); n = nb; wald = 1;
            }
            else wald *= .4f;
        }
        return c;
    }
    /// Neigung des Hügellands unter dem Gebirge, grund(x, z) = seine Höhe
    static (float x, float z) Neigung(Func<float, float, float> grund, float x, float z) => ((grund(x + 30, z) - grund(x - 30, z)) / 60, (grund(x, z + 30) - grund(x, z - 30)) / 60);

    /// Fertig beleuchtetes Rundum-Bild eines Rings (sRGB, 1 = NITS), unterste Zeile = innen. sonne in Lux (Farbe), himmel ebenso
    public static Color32[] Bild(int k, Vector3 richtung, Vector3 sonne, Vector3 himmel, Vector3 boden, Func<float, float, float> grund, int B = BREIT)
    {
        int H = HOCH[k]; var reihe = Reihen(k); var hoch = new float[SPALTEN, ZEILEN + 1]; for (int i = 0; i < SPALTEN; i++) for (int j = 0; j <= ZEILEN; j++) { float w = i * 2 * Mathf.PI / SPALTEN; hoch[i, j] = Hoehe(Mathf.Sin(w) * reihe[i, j], Mathf.Cos(w) * reihe[i, j]); } var o = new Color32[B * H]; const int GR = 256; var nx = new (float x, float z)[GR + 1, 17]; float r0 = RINGE[k], r1 = RINGE[k + 1];
        for (int a = 0; a <= GR; a++) for (int b = 0; b <= 16; b++) { float w = a * 2 * Mathf.PI / GR, r = Mathf.Lerp(r0, r1, b / 16f); nx[a, b] = Neigung(grund, Mathf.Sin(w) * r, Mathf.Cos(w) * r); }
        var flach = Eins(new(richtung.x, 0, richtung.z));
        Parallel.For(0, H, j => { for (int i = 0; i < B; i++)
        {
            float w = (i + .5f) * 2 * Mathf.PI / B, sp = (i + .5f) * SPALTEN / B, ze = (j + .5f) * ZEILEN / H; int s0 = (int)sp, s1 = (s0 + 1) % SPALTEN, z0 = (int)ze; float fs = sp - s0, fz = ze - z0;
            // dieselbe Lage wie im Netz, Dreieck für Dreieck
            float Im(float[,] f) => fs + fz <= 1 ? f[s0, z0] + fz * (f[s0, z0 + 1] - f[s0, z0]) + fs * (f[s1, z0] - f[s0, z0]) : f[s1, z0 + 1] + (1 - fs) * (f[s0, z0 + 1] - f[s1, z0 + 1]) + (1 - fz) * (f[s1, z0] - f[s1, z0 + 1]);
            float r = Im(reihe), t = Mathf.Clamp01((r - r0) / (r1 - r0)), x = Mathf.Sin(w) * r, z = Mathf.Cos(w) * r; var g = nx[i * GR / B, (int)(t * 16)];
            var c = Farbe(x, z, g.x, g.z, out var n, out float wald, flach, Im(hoch)); float s = Lies(licht, x, z), a = Lies(frei, x, z), sonnig = Mathf.Max(0, Punkt(n, richtung)) * s;
            if (wald > .5f) sonnig = sonnig * .82f + .10f * s; // Nadeln lassen Licht durch
            var hell = Mal(c, sonne * sonnig + himmel * ((.55f + .45f * n.y) * a) + boden * ((.5f - .5f * n.y) * .8f + .10f * (1 - a))) * (1 / Mathf.PI);
            float korn = (Bewuchs.Zahl(i, j, 5) - .5f) / 255; byte P(float v) => (byte)Mathf.Clamp(255 * (Mathf.Pow(Mathf.Clamp01(v / NITS), 1 / 2.2f) + korn) + .5f, 0, 255);
            o[j * B + i] = new Color32(P(hell.x), P(hell.y), P(hell.z), 255); // Korn gegen Streifen
        } }); return o;
    }

    // ---------- Netz ----------
    public const int SEKTOREN = 8;
    /// Ein Achtel eines Rings: Ecken von der Mitte der Strecke aus gesehen, Dreiecke zeigen nach oben. Der innerste Rand hängt unter das Hügelland
    public static (Vector3[] v, Vector2[] u, int[] t) Teil(int k, int sektor, Func<float, float, float> grund)
    {
        int n = SPALTEN / SEKTOREN, Z = ZEILEN + 1; var v = new Vector3[(n + 1) * Z]; var u = new Vector2[v.Length]; var t = new List<int>(); var reihe = Reihen(k);
        for (int i = 0; i <= n; i++)
        {
            float w = (sektor * n + i) * 2 * Mathf.PI / SPALTEN, sx = Mathf.Sin(w), sz = Mathf.Cos(w);
            for (int j = 0; j < Z; j++)
            {
                float r = reihe[(sektor * n + i) % SPALTEN, j];
                float x = sx * r, z = sz * r; v[i * Z + j] = new(x, grund(x, z) + Hoehe(x, z) - (k == 0 && j == 0 ? 30 : 0), z); u[i * Z + j] = new((sektor * n + i) / (float)SPALTEN, j / (float)ZEILEN);
                if (i < n && j < ZEILEN) { int a = i * Z + j, b = a + Z; t.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 }); }
            }
        }
        return (v, u, t.ToArray());
    }
    static float[,] reihen; static string reihenVon;
    /// Abstand jeder Netzzeile von der Mitte, je Speiche. Die Zeilen folgen dem Weg über den Hang statt der Karte: Steile Wände bekommen so viele Ecken und Bildpunkte wie flache Hänge,
    /// sonst zieht sich das Bild dort senkrecht in die Länge. Ecken rücken auf Grate und Kanten (bis knapp eine halbe Zeile weit)
    static float[,] Reihen(int k)
    {
        if (reihen != null && reihenVon == stand + k) return reihen; const int M = 180, NACHBAR = 10; float r0 = RINGE[k], breit = RINGE[k + 1] - r0, m = breit / M; var weg = new float[SPALTEN, M]; var o = new float[SPALTEN, ZEILEN + 1];
        Parallel.For(0, SPALTEN, i => { float w = i * 2 * Mathf.PI / SPALTEN, sx = Mathf.Sin(w), sz = Mathf.Cos(w), vor = Hoehe(sx * r0, sz * r0); for (int q = 0; q < M; q++) { float r = r0 + (q + 1) * m, h = Hoehe(sx * r, sz * r); weg[i, q] = Mathf.Sqrt(m * m + (h - vor) * (h - vor)); vor = h; } });
        Parallel.For(0, SPALTEN, i =>
        {
            var lang = new float[M + 1]; for (int q = 0; q < M; q++) { float s = 0; for (int a = -NACHBAR; a <= NACHBAR; a++) s += weg[(i + a + SPALTEN) % SPALTEN, q] * (NACHBAR + 1 - Mathf.Abs(a)); lang[q + 1] = lang[q] + s; } // Nachbarn mitteln: keine verdrehten Dreiecke
            float w = i * 2 * Mathf.PI / SPALTEN, sx = Mathf.Sin(w), sz = Mathf.Cos(w); var roh = new float[ZEILEN + 1]; int p = 0;
            for (int j = 0; j <= ZEILEN; j++) { float ziel = lang[M] * j / ZEILEN; while (p < M - 1 && lang[p + 1] < ziel) p++; roh[j] = r0 + (p + Mathf.Clamp01((ziel - lang[p]) / (lang[p + 1] - lang[p]))) * m; }
            roh[0] = r0; roh[ZEILEN] = r0 + breit; for (int j = 0; j <= ZEILEN; j++) o[i, j] = j == 0 || j == ZEILEN ? roh[j] : Grat(roh[j], Mathf.Min(roh[j] - roh[j - 1], roh[j + 1] - roh[j]), sx, sz);
        });
        reihenVon = stand + k; return reihen = o;
    }
    /// Stelle auf dem Strahl nahe r, an der das Land am stärksten nach oben knickt
    static float Grat(float r, float zeile, float sx, float sz)
    {
        float best = 0, wo = r; for (int q = -5; q <= 5; q++)
        {
            float s = r + q * .085f * zeile, m = zeile * .5f, knick = Hoehe(sx * s, sz * s) - .5f * (Hoehe(sx * (s - m), sz * (s - m)) + Hoehe(sx * (s + m), sz * (s + m))) - Mathf.Abs(q) * .25f;
            if (knick > best) { best = knick; wo = s; }
        }
        return wo;
    }

#if !OHNE_UNITY
    /// Legt das Gebirge in die Szene. licht = Sonne und Himmel der Strecke
    public static void Bauen(Transform welt, Strecke T, string aus, Func<Mesh, Mesh> lege)
    {
        var q = MotocrossLicht.Fern(); var uhr = System.Diagnostics.Stopwatch.StartNew(); Rechne(q.richtung); float cx = T.x0 + T.weit / 2, cz = T.z0 + T.weit / 2; float Grund(float x, float z) => MotocrossLand.Grund(T, cx + x, cz + z);
        var e = new GameObject("Ferne").transform; e.SetParent(welt, false); e.localPosition = new(cx, 0, cz); int marke = Mathf.RoundToInt(q.richtung.x * 911 + q.richtung.z * 577 + (q.sonne.x + q.sonne.z * 3 + q.himmel.x * 7 + q.himmel.z * 11) * .1f) & 0xffff;
        for (int k = 0; k < KETTEN; k++)
        {
            string p = $"{aus}/Texturen/ferne{k}_{STAND}_{marke:x4}.png"; if (!System.IO.File.Exists(p)) { var t = new Texture2D(BREIT, HOCH[k], TextureFormat.RGB24, false); t.SetPixels32(Bild(k, q.richtung, q.sonne, q.himmel, q.boden, Grund)); System.IO.File.WriteAllBytes(p, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t); UnityEditor.AssetDatabase.ImportAsset(p); }
            var bild = Stoffe.Tex(p, max: BREIT, strom: false); if (UnityEditor.AssetImporter.GetAtPath(p) is UnityEditor.TextureImporter i && i.wrapModeV != TextureWrapMode.Clamp) { i.wrapModeU = TextureWrapMode.Repeat; i.wrapModeV = TextureWrapMode.Clamp; i.SaveAndReimport(); bild = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(p); }
            Stoffe.Glatt("ferne" + k, "#000000", 0, 1, x => { x.SetFloat("_ReceivesSSR", 0); Stoffe.Leuchtet(x, Color.white, NITS, bild); }); // schwarz und metallisch: nur das gerechnete Bild leuchtet, kein doppeltes Licht
            for (int s = 0; s < SEKTOREN; s++)
            {
                var (v, u, t) = Teil(k, s, Grund); var m = new Mesh { name = $"Berge {k + 1}.{s + 1}" }; m.SetVertices(v); m.SetUVs(0, u); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
                var o = new GameObject(m.name); o.transform.SetParent(e, false); o.AddComponent<MeshFilter>().sharedMesh = lege(m); var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = Stoffe.Hol("ferne" + k); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            }
        }
        Debug.Log($"FERNE {Strecken.Aktiv}: {KETTEN * SPALTEN * ZEILEN * 2 / 1000} Tsd. Dreiecke, {uhr.Elapsed.TotalSeconds:0.0} s");
    }
#endif
}
