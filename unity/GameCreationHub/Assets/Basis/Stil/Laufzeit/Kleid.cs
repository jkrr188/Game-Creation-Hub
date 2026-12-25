using System.Collections.Generic;
using UnityEngine;

namespace Stil
{
    /// Kleidet Anzeigen und Menüs in den laufenden Stil. Die Spiele fragen an ihren zentralen Zeichenstellen nach:
    ///   if (Stil.Kleid.Flaeche(r, farbe)) return;   // danach steht der Code für Realistisch, unverändert
    /// Realistisch: Jede Frage hier antwortet mit false und zeichnet nichts.
    ///   Retro  Pixelschrift, eckige Kästen mit heller und dunkler Kante
    ///   Neon   dunkle Flächen, Türkis und Pink statt Gelb und Rot, leichter Schein
    ///   Comic  kräftige Farben, Tuschekontur um Schrift, Zeichen und Kästen
    /// mass = Bildpunkte je Einheit der Rechtecke. Ohne Angabe rechnet es wie die Spiele mit 1080 Zeilen.
    public static class Kleid
    {
        const float DUNKEL = .3f, KASTEN = 28;
        static readonly Color TUSCHE = new(.06f, .045f, .09f), TUERKIS = new(.10f, .93f, 1), PINK = new(1, .20f, .60f), NACHT = new(.025f, .03f, .085f), KNOCHEN = new(.93f, .91f, .84f);

        public static bool An => Schalter.Aktuell != Schalter.REALISTISCH;
        static bool Retro => Schalter.Aktuell == Schalter.RETRO;
        static bool Neon => Schalter.Aktuell == Schalter.NEON;
        static bool Comic => Schalter.Aktuell == Schalter.COMIC;
        static bool Malt => Event.current.type == EventType.Repaint;
        static float Einheit => Screen.height / 1080f;

        // ---------- Farben ----------
        // Unity nimmt Schriftfarben, wie sie sind, Flächenfarben (GUI.color) aber als lineares Licht: (1; 0,72; 0,13) wird als Fläche blassgelb.
        // Deshalb sind alle Zielfarben hier Bildschirmfarben, und Fuer rechnet sie für Flächen um
        static Color Fuer(Color c, float a, bool flaeche)
        {
            if (flaeche) c = c.linear;
            c.a = a;
            return c;
        }
        static float Hell(Color c) => Mathf.Max(c.r, Mathf.Max(c.g, c.b));

        /// Farbe des Spiels → Farbe im laufenden Stil. Für Schrift und für Flächen (flaeche = true)
        public static Color Farbe(Color c, bool flaeche)
        {
            if (!An || Retro) return c;
            Color.RGBToHSV(c, out float h, out float s, out float v);
            if (v < DUNKEL) return Fuer(Neon ? NACHT : TUSCHE, c.a, flaeche);
            if (Neon)
            {
                if (s < .25f) return Fuer(new Color(.88f, .97f, 1) * Mathf.Min(1, v * 1.04f), c.a, flaeche);
                // Dunkles Gelb steht auf hellem Grund, Türkis wäre dort nicht zu sehen
                if (h > .09f && h < .2f) return Fuer(v < .9f && c.b < .1f ? new Color(.78f, .02f, .42f) : TUERKIS, c.a, flaeche);
                if (h < .045f || h > .9f) return Fuer(PINK, c.a, flaeche);
                if (h < .1f) return Fuer(new Color(1, .46f, .74f), c.a, flaeche);
                if (h < .45f) return Fuer(new Color(.30f, 1, .62f), c.a, flaeche);
                return Fuer(new Color(.68f, .56f, 1), c.a, flaeche);
            }
            if (s < .25f) return Fuer(new Color(1, .985f, .93f) * v, c.a, flaeche);
            // Kräftiger, Schrift nur so weit, dass sie auf dunklem Grund hell genug bleibt
            var k = Color.HSVToRGB(h, Mathf.Min(flaeche ? .95f : .70f, s * 1.25f), v < .9f ? v : 1);
            return Fuer(k, c.a, flaeche);
        }
        /// Grund einer Tafel oder eines Knopfs: Dunkles bekommt den Ton des Stils und deckt stärker, damit die Schrift lesbar bleibt
        static Color Grund(Color c)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            if (v >= .55f) return Farbe(c, true);
            float deckt = 1 - Mathf.Pow(1 - Mathf.Clamp01(c.a), 2.6f);
            if (Retro) return new Color(c.r * .5f, c.g * .5f, c.b * .5f, deckt);
            // Knöpfe sind heller als Tafeln, das bleibt so
            float t = Mathf.InverseLerp(.08f, .38f, v);
            if (Neon) return Fuer(Color.Lerp(NACHT, new Color(.10f, .13f, .31f), t), deckt, true);
            return Fuer(s < .08f ? new Color(.13f, .11f, .17f) : Color.HSVToRGB(h, .58f, Mathf.Lerp(.27f, .44f, t)), deckt, true);
        }

        // ---------- Flächen ----------
        static Rect Punkte(Rect r, float m)
        {
            float x = Mathf.Round(r.x * m), y = Mathf.Round(r.y * m);
            return new Rect(x, y, Mathf.Max(1, Mathf.Round(r.xMax * m) - x), Mathf.Max(1, Mathf.Round(r.yMax * m) - y));
        }
        static void Male(float x, float y, float b, float h, Color c)
        {
            if (b <= 0 || h <= 0 || c.a <= .002f) return;
            GUI.color = c;
            GUI.DrawTexture(new Rect(x, y, b, h), Texture2D.whiteTexture);
        }

        public static bool Flaeche(Rect r, Color c) => An && Flaeche(r, c, Einheit);
        /// Gefülltes Rechteck. Große bekommen den Rand des Stils (rand), schmale Balken und Striche nur die Farbe. Seiten am Bildschirmrand bleiben offen
        public static bool Flaeche(Rect r, Color c, float mass, bool rand = true)
        {
            if (!An) return false;
            if (!Malt || c.a <= .002f) return true;
            var alt = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            var p = Punkte(r, mass);
            bool gross = r.width >= KASTEN && r.height >= KASTEN, ganz = p.x <= 0 && p.y <= 0 && p.xMax >= Screen.width && p.yMax >= Screen.height;
            var grund = gross && !ganz ? Grund(c) : Farbe(c, true);
            // Zarte Flächen (Zeile unter der Maus) bekommen einen zarten Rand
            float da = gross && !ganz && rand ? Mathf.Clamp01((c.a - .05f) * 8) : 0;
            if (da > 0 && !Retro) Rand(p, da, mass);
            Male(p.x, p.y, p.width, p.height, grund);
            if (da > 0 && Retro) Stufe(p, grund, da);
            GUI.color = Color.white;
            GUI.matrix = alt;
            return true;
        }
        /// Vier Streifen außen um die Fläche. Außen, weil die Spiele ihre Zierstreifen innen an die Kante setzen
        static void Ring(Rect p, float d, float unten, Color ol, Color ur)
        {
            bool l = p.x > 0, o = p.y > 0, r = p.xMax < Screen.width, u = p.yMax < Screen.height;
            float x = l ? p.x - d : p.x, b = (r ? p.xMax + unten : p.xMax) - x;
            if (o) Male(x, p.y - d, b, d, ol);
            if (l) Male(p.x - d, p.y, d, p.height, ol);
            if (r) Male(p.xMax, p.y, unten, p.height, ur);
            if (u) Male(x, p.yMax, b, unten, ur);
        }
        static void Rand(Rect p, float da, float mass)
        {
            float e = Mathf.Max(1, Mathf.Round(mass));
            if (Comic) { Ring(p, 3 * e, 5 * e, Fuer(TUSCHE, da, true), Fuer(TUSCHE, da, true)); return; }
            Ring(new Rect(p.x - 4 * e, p.y - 4 * e, p.width + 8 * e, p.height + 8 * e), 3 * e, 3 * e, Fuer(TUERKIS, .05f * da, true), Fuer(PINK, .05f * da, true));
            Ring(new Rect(p.x - 2 * e, p.y - 2 * e, p.width + 4 * e, p.height + 4 * e), 2 * e, 2 * e, Fuer(TUERKIS, .16f * da, true), Fuer(PINK, .16f * da, true));
            Ring(p, 2 * e, 2 * e, Fuer(TUERKIS, .95f * da, true), Fuer(PINK, .95f * da, true));
        }
        /// Retro: helle Kante links oben, dunkle rechts unten, einen groben Bildpunkt breit
        static void Stufe(Rect p, Color c, float da)
        {
            float d = Anzeige.Punkt;
            bool l = p.x > 0, o = p.y > 0, r = p.xMax < Screen.width, u = p.yMax < Screen.height;
            var hell = Color.Lerp(c, new Color(.42f, .40f, .33f), Hell(c) < .3f ? .75f : 0);
            if (Hell(c) >= .3f) hell = Color.Lerp(c, Color.white, .6f);
            var dunkel = new Color(c.r * .28f, c.g * .28f, c.b * .28f);
            hell.a = dunkel.a = da;
            if (u) Male(p.x, p.yMax - d, p.width, d, dunkel);
            if (r) Male(p.xMax - d, p.y, d, p.height, dunkel);
            if (o) Male(p.x, p.y, p.width, d, hell);
            if (l) Male(p.x, p.y, d, p.height, hell);
        }

        /// Tafel mit runden Ecken (rund = Stil mit der Form als Hintergrund). Retro macht sie eckig
        public static bool Rund(Rect r, Color c, GUIStyle rund, bool rand = true)
        {
            if (!An) return false;
            if (Retro) return Flaeche(r, c, Einheit, rand);
            if (!Malt || c.a <= .002f) return true;
            float da = rand ? Mathf.Clamp01((c.a - .3f) * 4) : 0;
            if (da > 0 && Comic) RundMale(new Rect(r.x - 4, r.y - 4, r.width + 8, r.height + 10), Fuer(TUSCHE, da, true), rund);
            if (da > 0 && Neon)
            {
                RundMale(new Rect(r.x - 7, r.y - 7, r.width + 14, r.height + 14), Fuer(TUERKIS, .10f * da, true), rund);
                RundMale(new Rect(r.x - 2, r.y - 2, r.width + 5, r.height + 5), Fuer(PINK, da, true), rund);
                RundMale(new Rect(r.x - 3, r.y - 3, r.width + 4.5f, r.height + 4.5f), Fuer(TUERKIS, da, true), rund);
            }
            var grund = Grund(c);
            // Unter der Tafel liegt jetzt die Kontur: Durchscheinen würde sie trüben
            if (da > 0) grund.a = Mathf.Max(grund.a, da);
            RundMale(r, grund, rund);
            GUI.color = Color.white;
            return true;
        }
        static void RundMale(Rect r, Color c, GUIStyle rund)
        {
            GUI.color = c;
            rund.Draw(r, false, false, false, false);
        }

        /// Tuschekontur für ein Zeichen (Stern, Haken …): dieselbe Form größer und dunkel darunter
        public static bool Kontur(Rect r, Color c, out Rect gross, out Color farbe)
        {
            gross = r;
            farbe = default;
            if (!Comic || c.a < .3f || Hell(c) < DUNKEL) return false;
            float d = Mathf.Clamp(r.height * .11f, 1.5f, 5);
            gross = new Rect(r.x - d, r.y - d, r.width + 2 * d, r.height + 2 * d);
            farbe = Fuer(TUSCHE, c.a, true);
            return true;
        }

        // ---------- Pixelschrift ----------
        /// Alle Zeichen der Pixelschrift. Kommt in einem Text ein anderes vor (etwa ★), nimmt der ganze Text die normale Schrift
        const string ZEICHEN = " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]_abcdefghijklmnopqrstuvwxyz|\u00a0§«°·»ÄÖ×Üßäéöüẞ–—‘’‚“”„•…€←→\u2212■□▲▼◆✓✕✚⤒";
        /// Breite der Pixelschrift je Zeichen in Zehnteln der Schriftgröße, bei Größen von 10, 20, 30 … also ganze Bildpunkte
        const string PIXEL = "424666623366352666666666662355566666666664666666666666666663636665665662453666665556666652466526666666666668222444366666888888676";
        /// Breite von Aileron Regular in Hundertsteln. Danach entscheidet sich, ob die Pixelschrift passt
        static readonly byte[] NORMAL =
        {
            22, 24, 34, 58, 58, 74, 65, 18, 31, 31, 56, 58, 22, 27, 22, 30, 58, 58, 58, 58, 58, 58, 58, 58, 58, 58, 22, 22, 58, 58, 58, 50, 85, 64, 63, 70, 71, 59, 57, 71, 73, 26, 54,
            61, 57, 87, 72, 74, 60, 73, 62, 58, 61, 68, 62, 95, 62, 58, 59, 31, 30, 29, 50, 53, 61, 53, 61, 55, 29, 61, 59, 24, 23, 52, 25, 85, 59, 59, 61, 61, 33, 46, 31, 59, 51, 78,
            48, 51, 46, 25, 22, 56, 56, 30, 20, 56, 64, 74, 58, 68, 61, 53, 55, 59, 59, 60, 50, 100, 25, 25, 22, 42, 42, 39, 36, 62, 58, 60, 60, 60, 60, 60, 60, 60, 60, 60, 60, 60, 60,
        };
        static readonly Dictionary<char, byte> stelle = new();
        static Font Pixel => Retro ? Anzeige.Schrift : null;

        /// false = ein Zeichen fehlt. Ziffern sind in beiden Schriften gleich breit, eine laufende Uhr springt also nicht zwischen zwei Größen
        static bool Miss(string s, out float pixel, out float normal)
        {
            if (stelle.Count == 0) for (int i = 0; i < ZEICHEN.Length; i++) stelle[ZEICHEN[i]] = (byte)i;
            pixel = normal = 0;
            foreach (char c in s)
            {
                if (!stelle.TryGetValue(c, out byte i)) return false;
                pixel += (PIXEL[i] - '0') * .1f;
                normal += NORMAL[i] * .01f;
            }
            return true;
        }
        /// Größe der Pixelschrift: das Vielfache von 10 Bildpunkten, das der gewünschten Größe am nächsten kommt und noch passt.
        /// platz = freie Breite in Bildpunkten, 0 = unbekannt: Dann darf der Text kaum breiter werden als in der normalen Schrift. 0 zurück = normale Schrift nehmen
        static int Groesse(string s, float px, float platz)
        {
            if (!Pixel || string.IsNullOrEmpty(s) || !Miss(s, out float pixel, out float normal)) return 0;
            // Ohne Angabe: Kleine Beschriftungen haben Luft neben sich, und unter 20 Bildpunkten wäre die Pixelschrift nicht zu lesen
            float breit = normal * px, darf = platz > 0 ? Mathf.Max(platz, breit) : breit * (px < 22 * Einheit ? 1.36f : 1.12f);
            int mindest = Screen.height < 900 ? 10 : 20;
            // Ohne Angabe abrunden, sonst stünden in einer Liste kurze Namen größer da als lange
            float auf = platz > 0 || px < 22 * Einheit ? .5f : .1f;
            for (int n = Mathf.Max(mindest, Mathf.FloorToInt(px / 10 + auf) * 10); n >= mindest && n >= px * .62f; n -= 10)
                if (pixel * n <= darf) return n;
            return 0;
        }

        // ---------- Schrift ----------
        static readonly GUIStyle zeile = new() { wordWrap = false, richText = false, clipping = TextClipping.Overflow }, absatz = new() { wordWrap = true, richText = false };
        static readonly GUIContent inhalt = new();

        /// Breite einer Zeile in Bildpunkten, 0 = der Stil ändert nichts daran
        public static float Breite(string s, float px)
        {
            int n = Retro ? Groesse(s, px, 0) : 0;
            if (n == 0) return 0;
            Miss(s, out float pixel, out _);
            return pixel * n;
        }

        /// Schrift im Rechteck. g = Schrift, Größe (in Einheiten), Ausrichtung und Umbruch des Spiels, bleibt unverändert. frei = der Text steht nicht auf einer Tafel
        public static bool Text(Rect r, string s, GUIStyle g, Color c, bool frei = true) => An && Text(r, s, g, c, frei, Einheit, r.width * Einheit);
        /// platz = Breite in Bildpunkten, die der Text höchstens haben darf, 0 = unbekannt
        public static bool Text(Rect r, string s, GUIStyle g, Color c, bool frei, float mass, float platz)
        {
            if (!An) return false;
            if (!Malt || string.IsNullOrEmpty(s) || c.a <= .002f) return true;
            var alt = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            if (g.wordWrap) Umbruch(new Rect(r.x * mass, r.y * mass, r.width * mass, r.height * mass), s, g, c, frei, mass);
            else Zeile(new Rect(r.x * mass, r.y * mass, r.width * mass, r.height * mass), s, g, c, frei, mass, platz);
            GUI.matrix = alt;
            return true;
        }
        static void Zeile(Rect r, string s, GUIStyle g, Color c, bool frei, float mass, float platz)
        {
            int px = Mathf.Max(6, Mathf.RoundToInt(g.fontSize * mass)), n = Retro ? Groesse(s, px, platz) : 0;
            if (n == 0)
            {
                zeile.font = g.font;
                zeile.fontStyle = g.fontStyle;
                zeile.fontSize = px;
                zeile.alignment = g.alignment;
                Schreibe(r, s, zeile, Farbe(c, false), frei, px, false);
                return;
            }
            // Von Hand ausgerichtet: Nur auf ganzen Bildpunkten bleibt die Pixelschrift scharf
            Miss(s, out float pixel, out _);
            float quer = (int)g.alignment % 3 / 2f, hoch = (int)g.alignment / 3 / 2f, b = pixel * n;
            zeile.font = Pixel;
            zeile.fontStyle = FontStyle.Normal;
            zeile.fontSize = n;
            zeile.alignment = TextAnchor.UpperLeft;
            Schreibe(new Rect(Mathf.Round(r.x + (r.width - b) * quer), Mathf.Round(r.y + (r.height - 1.1f * n) * hoch), b + n, 1.2f * n), s, zeile, c, frei, n, true);
        }
        static void Umbruch(Rect r, string s, GUIStyle g, Color c, bool frei, float mass)
        {
            bool pixel = Richte(s, g, mass);
            absatz.alignment = g.alignment;
            Schreibe(r, s, absatz, pixel ? c : Farbe(c, false), frei, absatz.fontSize, pixel);
        }
        /// Stellt den mehrzeiligen Stil ein, true = Pixelschrift. Sie läuft breiter, deshalb hier immer abgerundet
        static bool Richte(string s, GUIStyle g, float mass)
        {
            int px = Mathf.Max(6, Mathf.RoundToInt(g.fontSize * mass)), n = Mathf.Max(Screen.height < 900 ? 10 : 20, px / 10 * 10);
            bool pixel = Pixel && n >= px * .62f && Miss(s, out _, out _);
            absatz.font = pixel ? Pixel : g.font;
            absatz.fontStyle = pixel ? FontStyle.Normal : g.fontStyle;
            absatz.fontSize = pixel ? n : px;
            return pixel;
        }
        /// Höhe eines Absatzes in Bildpunkten, 0 = der Stil ändert nichts daran
        public static float Hoehe(string s, GUIStyle g, float breite)
        {
            if (!Retro || string.IsNullOrEmpty(s) || !Richte(s, g, 1)) return 0;
            inhalt.text = s;
            return absatz.CalcHeight(inhalt, breite);
        }

        static void Schreibe(Rect r, string s, GUIStyle g, Color c, bool frei, int px, bool pixel)
        {
            bool hell = Hell(c) >= DUNKEL * 1.6f;
            // Überschriften tragen Kontur und Schein auch auf einer Tafel
            if (!hell || !frei && (pixel || px < 40 * Einheit)) { Druck(r, 0, 0, s, g, c); return; }
            var kante = new Color(0, 0, 0, c.a);
            // Blasse Schrift ließe ihre eigene dunkle Kante durchscheinen
            if (pixel || Comic) c.a = Mathf.Sqrt(c.a);
            if (pixel)
            {   // harte schwarze Kante, auf kleinen Größen nur nach rechts unten. Bei großen halb so breit wie ein Schriftpunkt, sonst laufen die Ziffern zu
                float p = Mathf.Max(Mathf.Min(2, px / 10), px / 20);
                Druck(r, p, p, s, g, kante);
                Druck(r, p, 0, s, g, kante);
                Druck(r, 0, p, s, g, kante);
                if (px >= 30) { Druck(r, -p, 0, s, g, kante); Druck(r, 0, -p, s, g, kante); }
            }
            else if (Comic)
            {
                float d = Mathf.Clamp(px * .065f, 1.5f, 6);
                var t = TUSCHE;
                t.a = kante.a;
                Druck(r, -d, -d * .7f, s, g, t); Druck(r, d, -d * .7f, s, g, t); Druck(r, -d, d, s, g, t); Druck(r, d, d, s, g, t);
                if (px >= 26) { Druck(r, 0, -d, s, g, t); Druck(r, 0, d * 1.5f, s, g, t); Druck(r, -d, 0, s, g, t); Druck(r, d * 1.3f, 0, s, g, t); }
            }
            else
            {
                float v = Mathf.Max(1, px * .05f);
                Druck(r, v * .6f, v, s, g, new Color(0, 0, .03f, .75f * c.a));
                if (Neon && px >= 30)
                {   // leichter Schein, weiße Schrift scheint pink, bunte in ihrer Farbe
                    Color.RGBToHSV(c, out _, out float satt, out _);
                    var schein = satt < .25f ? PINK : c;
                    schein.a = .20f * c.a;
                    float d = Mathf.Clamp(px * .05f, 1.5f, 4);
                    Druck(r, -d, 0, s, g, schein); Druck(r, d, 0, s, g, schein); Druck(r, 0, -d, s, g, schein); Druck(r, 0, d, s, g, schein);
                }
            }
            Druck(r, 0, 0, s, g, c);
        }
        static void Druck(Rect r, float x, float y, string s, GUIStyle g, Color c)
        {
            g.normal.textColor = g.hover.textColor = c;
            GUI.Label(new Rect(r.x + x, r.y + y, r.width, r.height), s, g);
        }
    }
}
