using System;
using System.Collections.Generic;
using UnityEngine;

namespace Falllinie
{
    /// Fahrwerte. Tempo in m/s, Beschleunigungen in m/s²
    [Serializable]
    public class Werte
    {
        public float spitze = 23, antritt = 5, bremse = 11, grip = 12, lenkung = 2.1f;
        public float sprung = 4, whip = 9, landehilfe = 3, pumpen = 1;
        public float sicht = 76, effekte = .6f;
        public const float G = 9.81f, LUFT = .0034f, ROLLEN = .35f, KURBEL = 13.5f;

        /// Beschleunigung längs. Der Antritt lässt mit dem Tempo nach (über 49 km/h dreht die Kurbel leer), dann treibt nur noch der Hang
        public float Zug(float v, float pedal, float neigung, float rollen)
        {
            float tritt = pedal * antritt * Mathf.Max(0, 1 - v / KURBEL);
            float wind = LUFT * (1 - .12f * pedal) * v * Mathf.Abs(v);
            float deckel = Mathf.Max(0, v - spitze) * 2;
            return tritt - G * Mathf.Sin(neigung) - wind - deckel - Mathf.Clamp(v, -1, 1) * rollen;
        }
    }

    /// Ein Streckenteil. art: table, drop, double, steinfeld, wurzeln, wellen, anlieger, northshore
    public class Teil
    {
        public string name, art;
        /// Anfang und Ende in Metern entlang des Wegs
        public float s, ende;
        /// Höhe des Absprungs bzw. der Welle und des Landehügels, Länge der Rampe, der Lücke (bis Landekante) und des Landehangs
        public float h, landeH, rampe, luecke, hang;
        /// Wellenlänge (wellen) · nur anlieger: Krümmung mit Vorzeichen, + = Rechtskurve
        public float welle, k;
        /// Planung: Anfahrtempo ohne Treten, mit Treten, an der Kante, und in welchem Bereich es passt
        public float vRoll, vTritt, vKante, min, max, winkel;
        internal float anlauf, lang, bei;
        public bool Springt => art == "table" || art == "drop" || art == "double" || art == "northshore";
        /// Absprungkante
        public float Kante => s + rampe;
        /// Obere Kante des Landehangs
        public float Landung => s + rampe + luecke;
        internal float Laenge => Springt ? rampe + luecke + hang : lang;
    }

    public struct Tor { public float s, quer; }

    /// breite = ganze Wegbreite, steigung = Höhe je Meter (− = bergab), k + = Rechtskurve, bank = Querneigung der Fahrbahn nach rechts
    public struct Punkt { public float s, x, y, z, yaw, k, breite, steigung, bank; }

    /// Eine Abfahrt am Berghang. Der Hang fällt nach Norden (+Z). Der Weg besteht aus Geraden und Kurven; die Sprünge werden
    /// im Kopf abgefahren: Lücke und Landehang liegen dort, wo man mit dem Tempo des Hangs ohne Bremsen aufsetzt.
    public class Strecke
    {
        public const float DS = .5f, SEITE = 5, HANG = 8.5f, TREFFER = .45f, NEIGUNG = .55f, RAND = 70;
        const float KRUMM = 1.8f, ZELLE = 1;
        public static readonly string[] NAMEN = { "Falllinie", "Kehrenwald", "Kuppenrausch" };

        public readonly int variante;
        public float L, Start, Ziel;
        public int N;
        public Punkt[] pts;
        public readonly List<Tor> Tore = new();
        public readonly List<Teil> Teile = new();
        /// Das Gelände, das gebaut werden soll (Weg + 70 m Rand). Hoch() gilt auch außerhalb
        public Rect Feld;
        /// Höhenunterschied vom Start bis ins Ziel
        public float Hoehenmeter => Ort(Start, 0, out _).y - Ort(Ziel, 0, out _).y;
        public readonly Werte B = new();

        /// Höchstes Tempo je Wegpunkt, mit dem man die nächsten Kurven noch schafft (davor rechtzeitig gebremst)
        public float[] ecken;

        class Stueck { public float grad, radius, von, lang; public float? bauAuslauf; public Teil[] teile; public bool Kurve => radius > 0; public float K => Mathf.Sign(grad) / radius; }
        Stueck[] plan;
        float breite, gefaelle;
        float[] basis, bank;
        int[] nah; int nx, nz;

        // ---------- Die drei Abfahrten ----------
        static Stueck Ger(float auslauf, params Teil[] t) => new() { lang = auslauf, teile = t };
        /// + = rechts herum
        static Stueck Kur(float grad, float radius) => new() { grad = grad, radius = radius, teile = new Teil[0] };
        static Teil Table(string n, float anlauf, float h, float rampe) => new() { name = n, art = "table", anlauf = anlauf, h = h, landeH = h * .9f, rampe = rampe };
        static Teil Double(string n, float anlauf, float h, float rampe) => new() { name = n, art = "double", anlauf = anlauf, h = h, landeH = h, rampe = rampe };
        static Teil Drop(string n, float anlauf, float h) => new() { name = n, art = "drop", anlauf = anlauf, h = h, landeH = h * .75f, rampe = 13 };
        static Teil Holz(string n, float anlauf, float h, float lang) => new() { name = n, art = "northshore", anlauf = anlauf, h = h, landeH = h * .8f, rampe = lang };
        static Teil Feld_(string n, string art, float anlauf, float lang) => new() { name = n, art = art, anlauf = anlauf, lang = lang };
        static Teil Wellen(string n, float anlauf, int zahl, float h = .55f, float welle = 9)
            => new() { name = n, art = "wellen", anlauf = anlauf, lang = zahl * welle, h = h, welle = welle };

        void Entwurf()
        {
            if (variante == 1)
            {   // eng, steil, Wurzeln und Steine: hier wird gebremst und gezirkelt
                breite = 3.6f; gefaelle = .265f;
                plan = new[]
                {
                    Ger(12, Wellen("Einrollen", 22, 3)),
                    Kur(72, 14), Ger(12, Feld_("Wurzelteppich", "wurzeln", 14, 22)),
                    Kur(-146, 10), Ger(12, Feld_("Steinrutsche", "steinfeld", 12, 18)),
                    Kur(148, 9.5f), Ger(14, Drop("Baumstumpf-Drop", 22, 1.2f)),
                    Kur(-144, 10), Ger(12, Feld_("Wurzelgasse", "wurzeln", 10, 16), Wellen("Mulden", 8, 3, .45f, 8)),
                    Kur(142, 10), Ger(8), Kur(-34, 16), Ger(5), Kur(36, 16), Ger(5), Kur(-34, 16), Ger(12, Feld_("Geröll", "steinfeld", 8, 16)),
                    Kur(-108, 11), Ger(14, Holz("Hühnerleiter", 16, 1.1f, 18)),
                    Kur(146, 10), Ger(12, Feld_("Wurzeltreppe", "wurzeln", 12, 26)),
                    Kur(-146, 9.5f), Ger(14, Table("Waldtable", 26, .8f, 5)),
                    Kur(144, 10.5f), Ger(12, Feld_("Felsband", "steinfeld", 12, 22)),
                    Kur(-142, 10), Ger(12, Wellen("Rollen", 12, 4, .45f, 8)),
                    Kur(142, 11), Ger(12, Feld_("Wurzelsprint", "wurzeln", 12, 20)),
                    Kur(-144, 10), Ger(14, Drop("Felsstufe", 24, 1.4f)),
                    Kur(142, 10), Ger(10), Kur(-36, 15), Ger(5), Kur(36, 15), Ger(14, Feld_("Letzte Wurzeln", "wurzeln", 6, 18)),
                    Kur(-68, 14), Ger(48, Table("Zielsprung", 24, .9f, 5)),
                };
                return;
            }
            if (variante == 2)
            {   // Sprung auf Sprung
                breite = 4.8f; gefaelle = .185f;
                plan = new[]
                {
                    Ger(14, Table("Aufwärmer", 48, 1f, 5.5f)),
                    Kur(36, 26), Ger(14, Table("Table eins", 26, 1.3f, 6), Table("Table zwei", 24, 1.4f, 6)),
                    Kur(-74, 24), Ger(14, Wellen("Schwung", 14, 4), Double("Doppeldecker", 20, 1.5f, 6.5f)),
                    Kur(72, 24), Ger(14, Drop("Kanzel", 24, 1.8f), Table("Flieger", 28, 1.6f, 7)),
                    Kur(-70, 26), Ger(14, Double("Rhythmus eins", 22, 1f, 6), Double("Rhythmus zwei", 16, .9f, 6), Table("Rhythmus drei", 16, .9f, 6)),
                    Kur(72, 24), Ger(14, Holz("Rampe im Wald", 18, 1.3f, 20), Wellen("Kuppen", 20, 5)),
                    Kur(-72, 24), Ger(14, Table("Whip-Table", 32, 1.9f, 7.5f), Drop("Felskante", 28, 2f)),
                    Kur(70, 26), Ger(14, Double("Großer Double", 32, 1.8f, 7.5f), Table("Nachbrenner", 26, 1.4f, 6.5f)),
                    Kur(-34, 28), Ger(50, Drop("Letzte Kante", 26, 1.6f), Table("Zielflug", 28, 1.7f, 7)),
                };
                return;
            }
            // flüssig: weite Anlieger, alles ohne Bremse
            breite = 4.4f; gefaelle = .20f;
            plan = new[]
            {
                Ger(14, Wellen("Startwellen", 28, 4)),
                Kur(52, 24), Ger(14, Table("Erster Table", 34, 1f, 5.5f)),
                Kur(-104, 21), Ger(16, Wellen("Pumptrack", 22, 5)),
                Kur(106, 20), Ger(14, Table("Lichtung", 30, 1.3f, 6), Drop("Wurzelkante", 24, 1.4f)),
                Kur(-108, 20), Ger(14, Feld_("Steinfeld", "steinfeld", 30, 18), Table("Hangsprung", 24, 1.2f, 6)),
                Kur(54, 30), Ger(14, Double("Falllinien-Double", 34, 1.3f, 6.5f)),
                Kur(-56, 26), Ger(14, Holz("Holzsteg", 28, 1.2f, 20)),
                Kur(112, 20), Ger(16, Wellen("Bachbett", 26, 6)),
                Kur(-112, 21), Ger(14, Feld_("Wurzelpassage", "wurzeln", 26, 20), Table("Waldrand", 24, 1.4f, 6)),
                Kur(108, 22), Ger(14, Drop("Aussicht", 32, 1.9f)),
                Kur(-110, 21), Ger(14, Wellen("Hangwellen", 24, 5), Table("Heuwiese", 26, 1.3f, 6)),
                Kur(110, 22), Ger(16, Feld_("Felsplatten", "steinfeld", 30, 16)),
                Kur(-54, 30), Ger(50, Table("Zielsprung", 34, 1.6f, 7)),
            };
        }

        public Strecke(int variante = 0)
        {
            this.variante = Mathf.Clamp(variante, 0, 2);
            Entwurf();
            // Sprünge und Gelände hängen voneinander ab (steiler = schneller = weiter): ein paar Durchgänge, bis beides passt
            for (int d = 0; d < 7; d++) { Planen(); Punkte(); Unterbau(); }
            int nr = 0;
            foreach (var g in plan)
            {
                foreach (var t in g.teile) { t.s = g.von + t.bei; t.ende = t.s + t.Laenge; Teile.Add(t); }
                if (g.Kurve) Teile.Add(new Teil { name = $"Anlieger {++nr}", art = "anlieger", s = g.von, ende = g.von + g.lang, k = g.K });
            }
            Start = 5; Ziel = L - 34;
            Raster(); Fertig(); Torlauf();
        }

        // ---------- Planung ----------
        /// So schnell trägt der Anlieger, mit 10 % Reserve
        public float KurvenTempo(float radius) => .9f * Mathf.Sqrt(radius * (B.grip + Mathf.Min(NEIGUNG, 11 / radius) * Werte.G));
        public static float Landeverlust(float aufprall) => Mathf.Clamp((aufprall - 6) * .05f, 0, .35f);

        /// Höhe des Unterbaus aus dem vorigen Durchgang (ohne Sprünge)
        float Grund(float s)
        {
            if (basis == null) return -s * gefaelle * .6f;
            float q = Mathf.Clamp(s / DS, 0, N - 1.001f); int i = (int)q;
            return Mathf.Lerp(basis[i], basis[i + 1], q - i);
        }

        /// Gefälle des Wegs ohne Wellen und Sprünge (Höhe je Meter)
        public float Grundsteigung(float s) => (Grund(s + 1) - Grund(s - 1)) / 2;

        void Planen()
        {
            float vr = 2, vt = 2, s0 = 0;
            void Fahr(float lang, Func<float, float> steig, float grenze = 99)
            {
                for (float x = 0; x < lang; x += .25f)
                {
                    float w = Mathf.Atan(steig(x));
                    vr = Mathf.Min(grenze, Mathf.Sqrt(Mathf.Max(9, vr * vr + .5f * B.Zug(vr, 0, w, Werte.ROLLEN))));
                    vt = Mathf.Min(grenze, Mathf.Sqrt(Mathf.Max(9, vt * vt + .5f * B.Zug(vt, 1, w, Werte.ROLLEN))));
                }
            }
            foreach (var g in plan)
            {
                g.von = s0;
                float Steig(float x) => (Grund(g.von + x + 1) - Grund(g.von + x - 1)) / 2;
                if (g.Kurve)
                {
                    g.lang = Mathf.Abs(g.grad) * Mathf.Deg2Rad * g.radius;
                    Fahr(g.lang, Steig, KurvenTempo(g.radius)); s0 += g.lang; continue;
                }
                float u = 0;
                foreach (var t in g.teile)
                {
                    float u0 = u; Fahr(t.anlauf, x => Steig(u0 + x)); u += t.anlauf; t.bei = u; t.vRoll = vr; t.vTritt = vt;
                    if (!t.Springt)
                    {
                        float u1 = u, bremst = t.art == "steinfeld" ? .06f : t.art == "wurzeln" ? .04f : 0;
                        Fahr(t.lang, x => Steig(u1 + x) + bremst); u += t.lang; continue;
                    }
                    float ur = u; Fahr(t.rampe, x => Steig(ur + x) + RampenSteigung(t, x)); u += t.rampe;
                    float kante = g.von + u, v = (vr + vt) / 2;
                    t.winkel = Mathf.Atan(RampenSteigung(t, t.rampe - .6f) + Steig(u)); t.vKante = v;
                    float nachher = Einpassen(t, x => Grund(kante + x) - Grund(kante));
                    vr *= nachher / v; vt *= nachher / v;
                    float rest = t.hang * (1 - TREFFER), ul = u + t.luecke + t.hang * TREFFER;
                    Fahr(rest, x => Steig(ul + x) - .8f / HANG); u += t.luecke + t.hang;
                }
                g.bauAuslauf ??= g.lang;
                float aus = g.bauAuslauf.Value, ue = u; Fahr(aus, x => Steig(ue + x)); g.lang = u + aus; s0 += g.lang;
            }
            L = s0;
        }

        static float RampenSteigung(Teil t, float x)
        {
            x = Mathf.Clamp(x, 0, t.rampe);
            if (t.art == "table" || t.art == "double") return KRUMM * t.h / t.rampe * Mathf.Pow(x / t.rampe, KRUMM - 1);
            float auf = AufLaenge(t), q = x / auf; return q < 1 ? t.h / auf * 6 * q * (1 - q) : 0; // Drop und Steg: erst hinauf, dann eben bis zur Kante
        }
        static float AufLaenge(Teil t) => t.art == "drop" ? t.rampe - 3 : Mathf.Min(11, t.rampe * .6f);

        /// Flug ab der Kante; ziel(x) = Höhe über der Kante, auf der man x Meter weiter aufsetzt
        static (float x, float hv, float vy) Flug(float v, float winkel, Func<float, float> ziel)
        {
            float x = 0, y = 0, hv = v * Mathf.Cos(winkel), vy = v * Mathf.Sin(winkel);
            for (int i = 0; i < 400 && !(vy < 0 && y <= ziel(x)); i++) { vy -= Werte.G / 60; x += hv / 60; y += vy / 60; }
            return (x, hv, vy);
        }

        /// Legt Lücke und Landehang zum Tempo passend fest und gibt das Tempo nach der Landung zurück
        float Einpassen(Teil t, Func<float, float> grund)
        {
            float v = t.vKante; t.hang = Mathf.Max(8.5f, t.landeH * HANG);
            float Weite(float q, float hoch) => Flug(v * q, t.winkel, x => grund(x) + hoch - t.h).x;
            var hit = Flug(v, t.winkel, x => grund(x) + t.landeH * Mathf.Pow(1 - TREFFER, 1.3f) - t.h);
            t.luecke = Mathf.Max(1.5f, Mathf.Round((hit.x - TREFFER * t.hang) * 2) / 2);
            float Suche(Func<float, bool> ok) { float a = .3f, c = 2.2f; for (int i = 0; i < 18; i++) { float q = (a + c) / 2; if (ok(q)) c = q; else a = q; } return c; }
            t.min = v * Suche(q => Weite(q, t.landeH) >= t.luecke + .3f);
            t.max = v * Suche(q => Weite(q, t.landeH * .1f) >= t.luecke + .9f * t.hang);
            float relativ = -1.3f * t.landeH / t.hang * Mathf.Pow(1 - TREFFER, .3f), w = Mathf.Atan(relativ + (grund(hit.x + 1) - grund(hit.x - 1)) / 2);
            float auf = hit.hv * Mathf.Sin(w) - hit.vy * Mathf.Cos(w);
            return (hit.hv * Mathf.Cos(w) + hit.vy * Mathf.Sin(w)) * (1 - Landeverlust(auf));
        }

        /// Form eines Teils über dem Unterbau, u Meter nach seinem Anfang
        static float Hoehe(Teil t, float u)
        {
            if (t.art == "wellen") return t.h * .5f * (1 - Mathf.Cos(2 * Mathf.PI * u / t.welle));
            if (!t.Springt) return 0;
            if (u <= t.rampe)
            {
                if (t.art == "table" || t.art == "double") return t.h * Mathf.Pow(Mathf.Max(0, u) / t.rampe, KRUMM);
                float auf = AufLaenge(t), q = Mathf.Clamp01(u / auf); return t.h * q * q * (3 - 2 * q);
            }
            float v = u - t.rampe;
            if (v < t.luecke)
            {
                if (t.art == "table") return t.h + (t.landeH - t.h) * v / t.luecke;
                // Lücke halb gefüllt: zu kurz tut weh, wirft aber nicht ab
                float grube = .4f * Mathf.Min(t.h, t.landeH), zurueck = Mathf.Min(t.landeH * 2.2f, t.luecke * .6f);
                float vorn = Mathf.Lerp(t.h, grube, Mathf.Clamp01(v / Mathf.Min(1.2f, t.luecke * .3f)));
                float hinten = Mathf.Lerp(grube, t.landeH, Mathf.Clamp01((v - t.luecke + zurueck) / zurueck));
                return Mathf.Max(vorn, hinten);
            }
            return t.landeH * Mathf.Pow(Mathf.Max(0, 1 - (v - t.luecke) / t.hang), 1.3f);
        }

        // ---------- Verlauf ----------
        void Punkte()
        {
            N = Mathf.CeilToInt(L / DS) + 1; var k = new float[N]; pts = new Punkt[N];
            foreach (var g in plan) if (g.Kurve)
                for (int i = Mathf.CeilToInt(g.von / DS); i < N && i * DS < g.von + g.lang; i++) k[i] = g.K;
            k = Mittel(k, 7); // Kurven beginnen und enden weich
            float x = 0, z = 0, yaw = 0;
            for (int i = 0; i < N; i++)
            {
                pts[i] = new Punkt { s = i * DS, x = x, z = z, yaw = yaw, k = k[i], breite = breite };
                float m = yaw + k[i] * DS / 2; x += Mathf.Sin(m) * DS; z += Mathf.Cos(m) * DS; yaw += k[i] * DS;
            }
        }
        /// Gleitendes Mittel über ±r Punkte, an den Enden bleibt der Randwert stehen
        static float[] Mittel(float[] a, int r)
        {
            int n = a.Length; var o = new float[n]; double q = 0; float H(int i) => a[Mathf.Clamp(i, 0, n - 1)];
            for (int j = -r; j <= r; j++) q += H(j);
            for (int i = 0; i < n; i++) { o[i] = (float)(q / (2 * r + 1)); q += H(i + r + 1) - H(i - r); }
            return o;
        }
        /// Höhe des Wegs ohne Sprünge: der Hang darunter, geglättet; unter Sprüngen läuft er gerade durch
        void Unterbau()
        {
            var o = new float[N]; for (int i = 0; i < N; i++) o[i] = Hang(pts[i].x, pts[i].z);
            // am Anfang und Ende geht es im selben Gefälle weiter, statt flach auszulaufen
            o = Mittel(Mittel(o, 16), 12);
            foreach (var g in plan) foreach (var t in g.teile)
            {
                if (!t.Springt) continue;
                int a = Mathf.Clamp((int)((g.von + t.bei - 3) / DS), 0, N - 1), b = Mathf.Clamp((int)((g.von + t.bei + t.Laenge) / DS), 0, N - 1);
                float ha = o[a], hb = o[b]; for (int i = a; i <= b; i++) o[i] = Mathf.Lerp(ha, hb, (i - a) / (float)(b - a));
            }
            basis = Mittel(o, 4);
        }

        // ---------- Gelände ----------
        /// Der Berghang ohne Weg. Fällt nach Norden, mal steiler, mal flacher, mit Rippen und Mulden; zu den Seiten steigt er leicht an
        float Hang(float x, float z)
        {
            float v = variante * 1.7f;
            float berg = 260 - gefaelle * z - gefaelle * 16 * Mathf.Sin(z * .017f + v) * .55f;
            float rippen = 2.6f * Mathf.Sin(x * .024f + .8f + v) * Mathf.Cos(z * .015f + v) + 1.1f * Mathf.Sin(x * .041f - z * .033f + v);
            float seite = Mathf.Max(0, Mathf.Abs(x - 20) - 140); return berg + rippen + seite * seite * .0006f;
        }
        static float Weich(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
        /// Glattes Zufallsfeld 0…1
        public static float Rausch(float x, float z, int saat = 1)
        {
            int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(z); float a = x - i, b = z - j; a = a * a * (3 - 2 * a); b = b * b * (3 - 2 * b);
            float W(int p, int q) { uint h = unchecked((uint)(p * 374761393 + q * 668265263 + saat * 144665)); h = unchecked((h ^ (h >> 13)) * 1274126177u); return ((h ^ (h >> 16)) & 0xffff) / 65535f; }
            return Mathf.Lerp(Mathf.Lerp(W(i, j), W(i + 1, j), a), Mathf.Lerp(W(i, j + 1), W(i + 1, j + 1), a), b);
        }
        void Raster()
        {
            float ax = 1e9f, bx = -1e9f, az = 1e9f, bz = -1e9f;
            foreach (var p in pts) { ax = Mathf.Min(ax, p.x); bx = Mathf.Max(bx, p.x); az = Mathf.Min(az, p.z); bz = Mathf.Max(bz, p.z); }
            Feld = new Rect(Mathf.Floor(ax - RAND), Mathf.Floor(az - RAND), Mathf.Ceil(bx - ax + 2 * RAND), Mathf.Ceil(bz - az + 2 * RAND));
            nx = Mathf.CeilToInt(Feld.width / ZELLE) + 1; nz = Mathf.CeilToInt(Feld.height / ZELLE) + 1; nah = new int[nx * nz]; Array.Fill(nah, -1);
            var best = new float[nx * nz]; Array.Fill(best, 1e9f); int R = 30;
            for (int i = 0; i < N; i += 2)
            {
                int cx = Mathf.RoundToInt((pts[i].x - Feld.x) / ZELLE), cz = Mathf.RoundToInt((pts[i].z - Feld.y) / ZELLE);
                for (int b = Mathf.Max(0, cz - R); b <= Mathf.Min(nz - 1, cz + R); b++) for (int a = Mathf.Max(0, cx - R); a <= Mathf.Min(nx - 1, cx + R); a++)
                {
                    float dx = Feld.x + a * ZELLE - pts[i].x, dz = Feld.y + b * ZELLE - pts[i].z, q = dx * dx + dz * dz; int c = b * nx + a;
                    if (q < best[c]) { best[c] = q; nah[c] = i; }
                }
            }
            bank = new float[N]; for (int i = 0; i < N; i++) bank[i] = -Mathf.Clamp(pts[i].k * 11, -NEIGUNG, NEIGUNG);
            bank = Mittel(Mittel(bank, 8), 6); // Querneigung langsam auf- und abbauen
        }
        /// Nächster Wegpunkt oder −1, wenn der Weg weiter als etwa 30 m weg ist
        public int Naechster(float x, float z)
        {
            int a = Mathf.RoundToInt((x - Feld.x) / ZELLE), b = Mathf.RoundToInt((z - Feld.y) / ZELLE);
            if (a < 0 || b < 0 || a >= nx || b >= nz) return -1;
            int i = nah[b * nx + a]; if (i < 0) return -1;
            float D(int k) { float dx = x - pts[k].x, dz = z - pts[k].z; return dx * dx + dz * dz; }
            float d = D(i); while (i > 0 && D(i - 1) < d) d = D(--i); while (i < N - 1 && D(i + 1) < d) d = D(++i);
            return i;
        }
        /// Lage zum Weg: s in Metern, quer + = rechts der Mitte. false = weit weg
        public bool Lage(float x, float z, out float s, out float quer)
        {
            int i = Naechster(x, z); s = quer = 0; if (i < 0) return false;
            var p = pts[i]; float dx = x - p.x, dz = z - p.z, si = Mathf.Sin(p.yaw), co = Mathf.Cos(p.yaw), laengs = dx * si + dz * co;
            quer = dx * co - dz * si; s = p.s; int j = Mathf.Clamp(i + (laengs >= 0 ? 1 : -1), 0, N - 1); if (j == i) return true;
            // zwischen zwei Wegpunkten stufenlos
            var o = pts[j]; float l2 = (x - o.x) * Mathf.Sin(o.yaw) + (z - o.z) * Mathf.Cos(o.yaw), u = Mathf.Abs(laengs - l2) < 1e-4f ? 0 : Mathf.Clamp01(laengs / (laengs - l2));
            quer = Mathf.Lerp(quer, (x - o.x) * Mathf.Cos(o.yaw) - (z - o.z) * Mathf.Sin(o.yaw), u); s = Mathf.Lerp(p.s, o.s, u); return true;
        }
        /// Abstand zur Wegmitte in Metern (999 = weit weg)
        public float Abstand(float x, float z) => Lage(x, z, out _, out float q) ? Mathf.Abs(q) : 999;

        /// Berghang samt Weg, Anliegern und Sprüngen
        public float Hoch(float x, float z)
        {
            float wild = Hang(x, z) + (Rausch(x * .17f, z * .17f) - .5f) * 1.1f + (Rausch(x * .55f, z * .55f, 2) - .5f) * .3f;
            if (!Lage(x, z, out float s, out float q)) return wild;
            int i = Naechster(x, z); float dx = x - pts[i].x, dz = z - pts[i].z, ab = Mathf.Sqrt(dx * dx + dz * dz);
            float halb = Halb(s); if (ab > halb + SEITE + 3) return wild;
            float f = Mathf.Clamp(s / DS, 0, N - 1.001f); int k = (int)f; f -= k;
            float ne = Mathf.Lerp(bank[k], bank[k + 1], f), a = Mathf.Abs(q), h = Mathf.Lerp(basis[k], basis[k + 1], f) + ne * Mathf.Clamp(q, -halb, halb);
            float mulde = -.07f * (1 - Mathf.Clamp01(a / halb) * Mathf.Clamp01(a / halb));
            float aussen = Mathf.Clamp(Mathf.Sign(ne) * q / halb, 0, 1.6f), wand = Mathf.Abs(ne) * 1.9f * Weich(.45f, 1.5f, aussen); // Anlieger werden außen steiler
            float o = 0; var t = Bei(s); if (t != null) { o = Hoehe(t, s - t.s); float steg = t.art == "northshore" && s < t.Kante + .1f ? .12f : .5f + o * .8f; o *= 1 - Weich(halb - .05f, halb + steg, a); }
            float weg = h + mulde + wand + o; return Mathf.Lerp(weg, wild, Weich(halb + .2f + .7f * Mathf.Clamp01(wand * 5), halb + SEITE, Mathf.Max(a, ab)));
        }
        /// Halbe Wegbreite: Der Holzsteg ist schmal, an Sprüngen ist der Weg etwas breiter
        float Halb(float s)
        {
            float h = breite / 2;
            foreach (var t in Teile)
            {
                if (s < t.s - 6 || s > t.ende + 6 || !t.Springt) continue;
                float nah = Weich(t.s - 6, t.s, s) * (1 - Weich(t.ende, t.ende + 6, s));
                if (t.art == "northshore") nah *= 1 - Weich(t.Kante, t.Kante + 2, s);
                return h + nah * (t.art == "northshore" ? 1.1f - h : .4f);
            }
            return h;
        }
        /// Sprung, Wellen, Stein- oder Wurzelfeld an dieser Stelle (Anlieger zählen nicht)
        public Teil Bei(float s, float vor = 0, float nach = 0)
        {
            foreach (var t in Teile) if (t.art != "anlieger" && s >= t.s - vor && s < t.ende + nach) return t;
            return null;
        }
        void Fertig()
        {
            for (int i = 0; i < N; i++)
            {
                pts[i].breite = 2 * Halb(pts[i].s); pts[i].bank = bank[i];
                pts[i].y = Hoch(pts[i].x, pts[i].z);
            }
            ecken = new float[N];
            for (int i = N - 1; i >= 0; i--)
            {
                float k = Mathf.Abs(pts[i].k), v = k > .004f ? Mathf.Min(40, KurvenTempo(1 / k) * 1.06f) : 40, n = i < N - 1 ? ecken[i + 1] : 40;
                ecken[i] = Mathf.Min(v, Mathf.Sqrt(n * n + 2 * 6 * DS));
            }
            for (int i = 0; i < N; i++) { int a = Mathf.Max(0, i - 1), b = Mathf.Min(N - 1, i + 1); pts[i].steigung = (pts[b].y - pts[a].y) / ((b - a) * DS); }
        }
        public int Index(float s) => Mathf.Clamp(Mathf.RoundToInt(s / DS), 0, N - 1);
        /// Punkt auf dem Weg: s Meter nach dem Anfang, quer Meter rechts der Mitte
        public Vector3 Ort(float s, float quer, out float yaw)
        {
            var p = pts[Index(s)]; float r = s - p.s; yaw = p.yaw + p.k * r;
            float x = p.x + Mathf.Sin(p.yaw) * r + Mathf.Cos(yaw) * quer, z = p.z + Mathf.Cos(p.yaw) * r - Mathf.Sin(yaw) * quer;
            return new Vector3(x, Hoch(x, z), z);
        }
        /// Steigungswinkel in Richtung yaw
        public float Neigung(float x, float z, float yaw, float d0, float d1)
        {
            float si = Mathf.Sin(yaw), co = Mathf.Cos(yaw);
            return Mathf.Atan((Hoch(x + si * d1, z + co * d1) - Hoch(x + si * d0, z + co * d0)) / (d1 - d0));
        }

        /// Elf Tore, gleichmäßig verteilt, nie in Rampe oder Flug
        void Torlauf()
        {
            for (int i = 1; i <= 11; i++)
            {
                float s = Start + (Ziel - Start) * i / 12f;
                // die nächste freie Stelle: auf einer Geraden, 6 m nach der Kurve, nicht in Rampe oder Flug
                bool Frei(float q) => Mathf.Abs(pts[Index(q)].k) < .002f && Mathf.Abs(pts[Index(q - 6)].k) < .002f && !Teile.Exists(t => t.Springt && q > t.s - 12 && q < t.ende + 4);
                for (int n = 0; n < 80; n++) { float q = s + (n % 2 == 0 ? 1 : -1) * (n + 1) / 2 * .75f; if (Frei(q)) { s = q; break; } }
                Tore.Add(new Tor { s = s, quer = Mathf.Sin(s) * pts[Index(s)].breite * .17f });
            }
        }
    }
}
