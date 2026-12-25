using System;
using System.Collections.Generic;
using Kampf;
using UnityEngine;

namespace Mx
{
    /// Farben und Formen von Motocross für Anzeige und Menü. Grundlage ist Kampf.Zeichner (Schrift Aileron, Einheiten 1080 hoch).
    /// Eigenes Zeichen: die Startnummerntafel. Wer führt, fährt mit roter Tafel, wie in der Meisterschaft
    public static class Zeichen
    {
        public static readonly Color ERDE = new(.055f, .046f, .040f), PAPIER = new(.97f, .96f, .93f), GELB = new(1, .72f, .13f), ROT = new(.90f, .16f, .11f), TINTE = new(.09f, .08f, .08f);
        public static Color Matt => PAPIER.Mit(.86f);
        static readonly Dictionary<string, Texture2D> formen = new();

        /// tafel = Startnummerntafel (oben breit, unten schmal) · kreis · schein (weicher dunkler Fleck hinter Schrift)
        public static void Form(string name, Rect r, Color c)
        {
            if (Event.current.type != EventType.Repaint || c.a <= .002f) return;
            if (!formen.TryGetValue(name, out var t) || !t) formen[name] = t = Baue(name);
            // Kreise zeigen Fahrer und Ampeln: Deren Farben gelten in jedem Stil
            if (name == "tafel" && global::Stil.Kleid.Kontur(r, c, out var gross, out var tusche)) Bild(gross, t, tusche);
            Bild(r, t, name == "kreis" ? c : global::Stil.Kleid.Farbe(c, true));
        }
        public static void Bild(Rect r, Texture2D t, Color c)
        {
            if (Event.current.type != EventType.Repaint || !t) return;
            float s = Zeichner.S;
            GUI.color = c;
            GUI.DrawTexture(new Rect(r.x * s, r.y * s, r.width * s, r.height * s), t);
            GUI.color = Color.white;
        }
        public static void Kreis(float x, float y, float r, Color c) => Form("kreis", new Rect(x - r, y - r, 2 * r, 2 * r), c);

        /// Startnummerntafel mit Zahl
        public static void Tafel(Rect r, string zahl, Color grund, Color schrift)
        {
            Form("tafel", new Rect(r.x + 2, r.y + 4, r.width, r.height), Color.black.Mit(.35f * grund.a));
            Form("tafel", r, grund);
            float gross = r.height * (zahl.Length > 1 ? .56f : .70f);
            Zeichner.Text(r.center.x, r.y + r.height * .47f, zahl, gross, schrift, Schnitt.Fett, Rand.Mitte, false, r.width * .8f);
        }
        /// Drei Sterne, die erreichten gelb
        public static void Sterne(float x, float y, float g, int n, float dunkel = .16f)
        {
            for (int i = 0; i < 3; i++) Zeichner.Form("stern", new Rect(x + i * g * 1.18f, y, g, g), i < n ? GELB : PAPIER.Mit(dunkel));
        }

        static Texture2D Baue(string name)
        {
            const int N = 128;
            return Male(N, (u, v) =>
            {
                float x = u * 2 - 1, y = v * 2 - 1, r = Mathf.Sqrt(x * x + y * y);
                switch (name)
                {
                    case "kreis": return r < .96f ? 1 : 0;
                    case "schein": { float k = Mathf.Clamp01(1 - r); return k * k * (3 - 2 * k); }
                    default:
                        // Tafel: gerade Oberkante mit runden Ecken, zur Unterkante hin schmaler
                        float halb = Mathf.Lerp(.60f, .97f, Mathf.Clamp01((y + 1) / 1.25f)), ax = Mathf.Abs(x), ecke = .22f;
                        if (ax > halb || Mathf.Abs(y) > .97f) return 0;
                        float ex = ax - (halb - ecke), ey = Mathf.Abs(y) - (.97f - ecke);
                        return ex > 0 && ey > 0 && ex * ex + ey * ey > ecke * ecke ? 0 : 1;
                }
            });
        }
        /// Weiße Form mit weicher Kante aus einer Deckung 0…1 (u nach rechts, v nach oben)
        static Texture2D Male(int n, Func<float, float, float> deckung)
        {
            var p = new Color32[n * n];
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
            {
                float a = 0;
                for (int k = 0; k < 16; k++) a += deckung((i + (k % 4 + .5f) / 4) / n, (j + (k / 4 + .5f) / 4) / n);
                p[j * n + i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255 * a / 16));
            }
            return Fertig(n, p);
        }
        public static Texture2D Fertig(int n, Color32[] p)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels32(p);
            t.Apply(true, true);
            return t;
        }
    }
}
