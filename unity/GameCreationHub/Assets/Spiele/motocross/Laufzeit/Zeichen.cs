using System;
using System.Collections.Generic;
using Kampf;
using UnityEngine;

namespace Mx
{
    /// Farben und Formen von Motocross für Anzeige und Menü. Grundlage ist Kampf.Zeichner (Schrift Aileron, Einheiten 1080 hoch).
    /// Eigenes Zeichen: die Startnummerntafel. Wer führt, fährt mit roter Tafel, wie in der Meisterschaft.
    /// Kräftige Schrift und Schilder stehen schräg wie das Dekor am Motorrad, Fließtext bleibt gerade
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
            Bild(r, t, name == "kreis" ? c.linear : Satt(c));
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

        // ---------- Schräge Schilder und Schrift: wie die Aufkleber auf dem Motorrad ----------
        /// So weit kippt alles Kräftige nach rechts (Breite je Höhe)
        const float NEIGUNG = .16f;
        static bool Kleidung => global::Stil.Kleid.An;
        /// Flächen- oder Formfarbe, wie sie gemeint ist: Unity liest GUI.color als lineares Licht, GELB wird sonst blass und ERDE graubraun
        static Color Satt(Color c) => Kleidung ? global::Stil.Kleid.Farbe(c, true) : c.linear;

        /// Für Zeichner.Form und Zeichner.Strich: Die kleiden selbst, brauchen in Realistisch aber die satte Farbe
        public static Color Licht(Color c) => Kleidung ? c : c.linear;
        /// Farben, die es in der Welt wirklich gibt (Fahrer, Lines), in jedem Stil gleich
        public static void Echt(Rect r, Color c) => Zeichner.Echt(r, c.linear);

        /// Wie Zeichner.Flaeche, aber mit der satten Farbe
        public static void Flaeche(Rect r, Color c, bool rand = true)
        {
            if (Kleidung) Zeichner.Flaeche(r, c, rand); else Zeichner.Echt(r, c.linear);
        }
        /// Schräges Schild für Zeilen und Knöpfe. In den anderen Stilen ein gerades mit deren Rand
        public static void Schild(Rect r, Color c)
        {
            if (Event.current.type != EventType.Repaint || c.a <= .002f || r.width < 1) return;
            if (Kleidung) { Zeichner.Flaeche(r, c); return; }
            float s = Zeichner.S, x0 = Mathf.Round(r.x * s), x1 = Mathf.Round(r.xMax * s), y = Mathf.Round(r.y * s), h = Mathf.Round(r.yMax * s) - y;
            float k = Mathf.Min(Mathf.Round(h * NEIGUNG), x1 - x0), a = Mathf.Round(x0 - k / 2), b = Mathf.Round(x1 - k / 2);
            var keil = Hol("keil");
            GUI.color = c.linear;
            GUI.DrawTextureWithTexCoords(new Rect(a, y, k, h), keil, new Rect(0, 0, 1, 1));
            GUI.DrawTexture(new Rect(a + k, y, b - a - k, h), Texture2D.whiteTexture);
            GUI.DrawTextureWithTexCoords(new Rect(b, y, k, h), keil, new Rect(1, 1, -1, -1));
            GUI.color = Color.white;
        }
        /// Kräftige, schräge Schrift für Überschriften, Zeilen und Knöpfe. y = Mitte der Zeile
        public static void Schrift(float x, float y, string s, float groesse, Color c, Rand rand = Rand.Links, bool schatten = false, float platz = 0)
        {
            if (Event.current.type != EventType.Repaint) return;
            var alt = GUI.matrix;
            if (!Kleidung)
            {
                var m = Matrix4x4.identity;
                m.m01 = -NEIGUNG;
                m.m03 = NEIGUNG * y * Zeichner.S;
                GUI.matrix = m;
            }
            Zeichner.Text(x, y, s, groesse, c, Schnitt.Fett, rand, schatten, platz);
            GUI.matrix = alt;
        }
        /// Dunkler Verlauf, damit Schrift vor jedem Bild lesbar bleibt: links · rechts · unten · oben (von dieser Seite her)
        public static void Verlauf(string seite, Rect r, float a)
        {
            if (Event.current.type != EventType.Repaint || a <= .002f) return;
            Bild(r, Hol(seite), Satt(ERDE).Mit(a));
        }
        static readonly Dictionary<string, Texture2D> fotos = new();
        /// Vorschaubild einer Strecke (Resources/Vorschau), füllt das Rechteck ohne Verzerren. false = keins da oder der Stil zeigt keine Fotos
        public static bool Foto(string id, Rect r, float a = 1)
        {
            if (Kleidung) return false;
            if (!fotos.TryGetValue(id, out var t) || !t) fotos[id] = t = Resources.Load<Texture2D>("Vorschau/mx-" + id);
            if (!t) return false;
            if (Event.current.type != EventType.Repaint || a <= .002f) return true;
            float soll = r.width / r.height, ist = (float)t.width / t.height, u = Mathf.Min(1, soll / ist), v = Mathf.Min(1, ist / soll);
            Aufnahme(r, t, new Rect((1 - u) / 2, (1 - v) / 2, u, v), a);
            return true;
        }
        /// Bild von Bike oder Fahrer auf einer Karte, mit durchsichtigem Grund, in jedem Stil in seinen echten Farben
        public static void Aufnahme(Rect r, Texture2D t, float a = 1)
        {
            if (Event.current.type == EventType.Repaint && t && a > .002f) Aufnahme(r, t, new Rect(0, 0, 1, 1), a);
        }
        static void Aufnahme(Rect r, Texture2D t, Rect aus, float a)
        {
            float s = Zeichner.S;
            // GUI.DrawTexture hellt ein Foto hier noch einmal auf (linearer Farbraum), Graphics nicht. Dort heißt halbes Grau: unverändert
            Graphics.DrawTexture(new Rect(r.x * s, r.y * s, r.width * s, r.height * s), t, aus, 0, 0, 0, 0, new Color(.5f, .5f, .5f, .5f * a));
        }
        static Texture2D Hol(string name)
        {
            if (!formen.TryGetValue(name, out var t) || !t) formen[name] = t = Baue(name);
            return t;
        }

        /// Startnummerntafel mit Zahl
        public static void Tafel(Rect r, string zahl, Color grund, Color schrift)
        {
            Form("tafel", new Rect(r.x + 2, r.y + 4, r.width, r.height), Color.black.Mit(.35f * grund.a));
            Form("tafel", r, grund);
            float gross = r.height * (zahl.Length > 3 ? .36f : zahl.Length > 2 ? .38f : zahl.Length > 1 ? .56f : .70f);
            Zeichner.Text(r.center.x, r.y + r.height * .47f, zahl, gross, schrift, Schnitt.Fett, Rand.Mitte, false, r.width * .8f);
        }
        public static void Stern(Rect r, Color c)
        {
            if (Kleidung) Zeichner.Form("stern", r, c); else Zeichner.Form("stern", r, c.linear);
        }
        /// Drei Sterne, die erreichten gelb
        public static void Sterne(float x, float y, float g, int n, float dunkel = .16f)
        {
            for (int i = 0; i < 3; i++) Stern(new Rect(x + i * g * 1.18f, y, g, g), i < n ? GELB : PAPIER.Mit(dunkel));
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
                    case "keil": return u > v ? 1 : 0;
                    case "links": case "unten": return Zeichner.Deckung(name, u, v);
                    case "rechts": return Zeichner.Deckung("links", 1 - u, v);
                    case "oben": return Zeichner.Deckung("unten", u, 1 - v);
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
