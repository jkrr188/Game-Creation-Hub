using System.Collections.Generic;
using UnityEngine;

namespace Kampf
{
    public enum Schnitt { Normal, Halbfett, Fett }
    public enum Rand { Links, Mitte, Rechts }

    /// Zeichnet Flächen, Schrift und Zeichen für Anzeige und Menüs. Einheiten: 1080 hoch, B breit, unabhängig vom Bildschirm.
    /// Schrift: Aileron (CC0) aus Resources. Läuft in OnGUI: keine Leinwand, keine Handarbeit im Editor.
    public static class Zeichner
    {
        // Papier auf Nacht, eine Akzentfarbe (Signalgelb der Kesselwehr), Rot nur für Gefahr
        public static readonly Color Nacht = new(.062f, .072f, .058f), Papier = new(.93f, .92f, .87f), Signal = new(.87f, .89f, .29f), Rot = new(.92f, .30f, .22f);
        public static Color Mit(this Color c, float a) => new(c.r, c.g, c.b, c.a * a);

        /// Bildschirmpunkte je Einheit und sichtbare Breite in Einheiten
        public static float S { get; private set; } = 1;
        public static float B { get; private set; } = 1920;

        static readonly GUIStyle stil = new() { wordWrap = false, richText = false, clipping = TextClipping.Overflow };
        static readonly GUIContent inhalt = new();
        static readonly Dictionary<string, Texture2D> formen = new();
        static Font[] schriften;

        /// Einmal am Anfang von OnGUI
        public static void Beginne()
        {
            S = Mathf.Max(.25f, Mathf.Min(Screen.height / 1080f, Screen.width / 1440f));
            B = Screen.width / S;
            schriften ??= new[] { Resources.Load<Font>("Schrift/Aileron-Regular"), Resources.Load<Font>("Schrift/Aileron-SemiBold"), Resources.Load<Font>("Schrift/Aileron-Heavy") };
        }
        /// Sichtbare Höhe (1080, bei schmalen Fenstern mehr)
        public static float H => Screen.height / S;
        static bool Malt => Event.current.type == EventType.Repaint;
        static Rect P(Rect r)
        {
            float x = Mathf.Round(r.x * S), y = Mathf.Round(r.y * S);
            return new Rect(x, y, Mathf.Max(1, Mathf.Round(r.xMax * S) - x), Mathf.Max(1, Mathf.Round(r.yMax * S) - y));
        }

        /// rand = false: ohne den Rand, den große Flächen in Retro, Neon und Comic bekommen (für Flächen, die ineinander liegen)
        public static void Flaeche(Rect r, Color c, bool rand = true)
        {
            if (!Malt || c.a <= .002f || global::Stil.Kleid.Flaeche(r, c, S, rand)) return;
            Echt(r, c);
        }
        /// Fläche in genau dieser Farbe, in jedem Stil: für Farben, die es in der Welt wirklich gibt (Fahrer, Wegschilder, Lack)
        public static void Echt(Rect r, Color c)
        {
            if (!Malt || c.a <= .002f) return;
            GUI.color = c;
            GUI.DrawTexture(P(r), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
        public static void Rahmen(Rect r, Color c, float d = 1)
        {
            Flaeche(new Rect(r.x, r.y, r.width, d), c);
            Flaeche(new Rect(r.x, r.yMax - d, r.width, d), c);
            Flaeche(new Rect(r.x, r.y + d, d, r.height - 2 * d), c);
            Flaeche(new Rect(r.xMax - d, r.y + d, d, r.height - 2 * d), c);
        }
        /// Gedrehter Balken um seine Mitte (0° = waagrecht)
        public static void Strich(Vector2 m, float laenge, float dicke, float grad, Color c)
        {
            if (!Malt || c.a <= .002f) return;
            var alt = GUI.matrix;
            GUIUtility.RotateAroundPivot(grad, m * S);
            GUI.color = global::Stil.Kleid.Farbe(c, true);
            GUI.DrawTexture(new Rect((m.x - laenge / 2) * S, (m.y - dicke / 2) * S, laenge * S, Mathf.Max(1, dicke * S)), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.matrix = alt;
        }

        static GUIStyle Stil(float groesse, Schnitt w, bool umbruch)
        {
            stil.font = schriften[(int)w];
            stil.fontSize = Mathf.Max(6, Mathf.RoundToInt(groesse * S));
            stil.wordWrap = umbruch;
            return stil;
        }
        /// Eine Zeile Schrift, y = Mitte der Zeile. platz = freie Breite, falls bekannt: Danach richtet sich die Größe der Pixelschrift in Retro
        public static void Text(float x, float y, string s, float groesse, Color c, Schnitt w = Schnitt.Normal, Rand rand = Rand.Links, bool schatten = false, float platz = 0)
        {
            if (!Malt || string.IsNullOrEmpty(s) || c.a <= .002f) return;
            var g = Stil(groesse, w, false);
            g.alignment = rand switch { Rand.Links => TextAnchor.MiddleLeft, Rand.Rechts => TextAnchor.MiddleRight, _ => TextAnchor.MiddleCenter };
            const float WEIT = 1200;
            float links = rand switch { Rand.Links => x, Rand.Rechts => x - WEIT, _ => x - WEIT / 2 };
            var r = new Rect(Mathf.Round(links * S), Mathf.Round((y - groesse) * S), WEIT * S, 2 * groesse * S);
            if (global::Stil.Kleid.Text(r, s, g, c, schatten, 1, platz * S)) return;
            if (schatten)
            {
                g.normal.textColor = new Color(0, 0, 0, .55f * c.a);
                float v = Mathf.Max(1, 1.5f * S);
                GUI.Label(new Rect(r.x + v * .5f, r.y + v, r.width, r.height), s, g);
            }
            g.normal.textColor = c;
            GUI.Label(r, s, g);
        }
        public static float Breite(string s, float groesse, Schnitt w = Schnitt.Normal)
        {
            var g = Stil(groesse, w, false);
            float stilbreite = global::Stil.Kleid.Breite(s, g.fontSize);
            if (stilbreite > 0) return stilbreite / S;
            inhalt.text = s;
            return g.CalcSize(inhalt).x / S;
        }
        /// Mehrzeiliger Text ab der oberen linken Ecke, gibt die Höhe zurück
        public static float Absatz(float x, float y, float breite, string s, float groesse, Color c, Schnitt w = Schnitt.Normal)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            var g = Stil(groesse, w, true);
            g.alignment = TextAnchor.UpperLeft;
            float h = global::Stil.Kleid.Hoehe(s, g, breite * S);
            if (h <= 0)
            {
                inhalt.text = s;
                h = g.CalcHeight(inhalt, breite * S);
            }
            if (Malt && !global::Stil.Kleid.Text(new Rect(x * S, y * S, breite * S, h), s, g, c, false, 1, 0)) { g.normal.textColor = c; GUI.Label(new Rect(x * S, y * S, breite * S, h), s, g); }
            return h / S;
        }

        // ---------- Formen ----------
        /// rand (dunkler Bildrand) · links / unten (Verlauf von dieser Seite) · bogen · stern · raute · haken · schloss · dreieck
        public static void Form(string name, Rect r, Color c, float grad = 0)
        {
            if (!Malt || c.a <= .002f) return;
            if (!formen.TryGetValue(name, out var t) || !t) formen[name] = t = Baue(name);
            var alt = GUI.matrix;
            if (grad != 0) GUIUtility.RotateAroundPivot(grad, r.center * S);
            if (!Verlauf(name) && global::Stil.Kleid.Kontur(r, c, out var gross, out var tusche))
            {
                GUI.color = tusche;
                GUI.DrawTexture(new Rect(gross.x * S, gross.y * S, gross.width * S, gross.height * S), t);
            }
            GUI.color = global::Stil.Kleid.Farbe(c, true);
            GUI.DrawTexture(new Rect(r.x * S, r.y * S, r.width * S, r.height * S), t);
            GUI.color = Color.white;
            GUI.matrix = alt;
        }

        static bool Verlauf(string name) => name is "rand" or "saum" or "links" or "unten";

        static Texture2D Baue(string name)
        {
            int b = name is "links" ? 128 : name is "unten" ? 1 : 128, h = name is "links" ? 1 : 128;
            var t = new Texture2D(b, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var p = new Color32[b * h];
            for (int j = 0; j < h; j++) for (int i = 0; i < b; i++)
            {
                float a = 0;
                for (int k = 0; k < 4; k++) a += Deckung(name, (i + .25f + .5f * (k & 1)) / b, (j + .25f + .5f * (k >> 1)) / h) / 4;
                p[j * b + i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(a)));
            }
            t.SetPixels32(p);
            t.Apply(false, true);
            return t;
        }
        /// Deckkraft an einem Punkt der Form (u nach rechts, v nach oben, 0…1)
        public static float Deckung(string name, float u, float v)
        {
            float x = u * 2 - 1, y = v * 2 - 1, r = Mathf.Sqrt(x * x + y * y);
            float Strecke(float ax, float ay, float bx, float by)
            {
                float dx = bx - ax, dy = by - ay, t = Mathf.Clamp01(((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy));
                float qx = x - ax - dx * t, qy = y - ay - dy * t;
                return Mathf.Sqrt(qx * qx + qy * qy);
            }
            switch (name)
            {
                case "saum": { float k = Mathf.Clamp01((r - .92f) / .5f); return k * k; } // wie rand, nur ganz außen
                case "rand": { float k = Mathf.Clamp01((r - .55f) / .85f); return k * k * (3 - 2 * k); }
                case "links": { float k = 1 - u; return k * k * (3 - 2 * k); }
                case "unten": { float k = 1 - v; return k * k * (3 - 2 * k); }
                case "bogen":
                {   // schmaler Bogen oben, zu den Enden dünner
                    float w = Mathf.Abs(Mathf.Atan2(x, y)) / .5f, d = Mathf.Abs(r - .9f);
                    return w < 1 && d < .055f * (1 - w * w) ? 1 - w * .6f : 0;
                }
                case "stern":
                {
                    float w = Mathf.Repeat(Mathf.Atan2(x, y) + Mathf.PI / 5, 2 * Mathf.PI / 5) - Mathf.PI / 5;
                    float ax = r * Mathf.Cos(w), ay = Mathf.Abs(r * Mathf.Sin(w));
                    // Kante von der Spitze (0,96) zur inneren Ecke
                    const float R = .96f, I = .43f;
                    float ex = I * Mathf.Cos(Mathf.PI / 5) - R, ey = I * Mathf.Sin(Mathf.PI / 5);
                    return ex * ay - ey * (ax - R) > 0 ? 1 : 0;
                }
                case "raute": { float d = Mathf.Abs(x) + Mathf.Abs(y); return d < .96f && d > .66f ? 1 : 0; }
                case "raute-voll": return Mathf.Abs(x) + Mathf.Abs(y) < .96f ? 1 : 0;
                case "dreieck": return y > -.7f && y < .8f && Mathf.Abs(x) < (.8f - y) * .55f ? 1 : 0;
                case "haken": return Mathf.Min(Strecke(-.68f, .02f, -.2f, -.5f), Strecke(-.2f, -.5f, .72f, .52f)) < .15f ? 1 : 0;
                case "schloss":
                {
                    bool koerper = Mathf.Abs(x) < .58f && y < .1f && y > -.8f;
                    float bx = Mathf.Abs(x), d = y > .35f ? Mathf.Sqrt(bx * bx + (y - .35f) * (y - .35f)) : bx;
                    return koerper || y >= .1f && d < .42f && d > .25f ? 1 : 0;
                }
                default: return 1;
            }
        }
    }
}
