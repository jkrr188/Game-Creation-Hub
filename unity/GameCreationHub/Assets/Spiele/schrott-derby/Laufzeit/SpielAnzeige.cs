using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Derby
{
    /// Anzeigen im Gefecht, Menü, Pause und Ergebnis. Gezeichnet in 1080 Zeilen, wächst mit dem Fenster
    public partial class Spiel
    {
        static readonly Color GELB = new Color(1, .77f, .13f), HELL = new Color(.96f, .94f, .89f), ROT = new Color(1, .30f, .20f), GRUEN = new Color(.60f, .90f, .36f);
        static readonly Color MATT = new Color(.96f, .94f, .89f, .66f), TAFEL = new Color(.07f, .065f, .06f, .82f), BLAU = new Color(.36f, .78f, 1);

        struct Meldung { public string text; public float zeit, dauer; public Color farbe; public int gross; }
        struct Punktzahl { public Vector3 ort; public string text; public float zeit; public Color farbe; }
        readonly List<Meldung> meldungen = new List<Meldung>();
        readonly List<Punktzahl> zahlen = new List<Punktzahl>();
        float schaden, nochmal, B;
        int knopf;
        GUIStyle links, mitte, rechts;
        Font fett, normal;
        Texture2D rand, scheibe, streifen, kreuz;

        void Sag(string text, float dauer, Color farbe, int gross)
        {
            // Gleich große Meldungen ersetzen einander, damit sich nichts stapelt
            meldungen.RemoveAll(m => m.gross == gross);
            meldungen.Add(new Meldung { text = text, dauer = dauer, farbe = farbe, gross = gross });
            if (meldungen.Count > 4) meldungen.RemoveAt(0);
        }
        void Zahl(Vector3 ort, string text, Color farbe)
        {
            if (zahlen.Count > 8) zahlen.RemoveAt(0);
            zahlen.Add(new Punktzahl { ort = ort + Vector3.up * 1.6f, text = text, farbe = farbe });
        }

        // ---------- Zeichnen ----------
        /// 12345 → 12.345, ohne die Sprachdaten des Systems
        static string Tausender(int n) => n < 1000 ? n.ToString() : n < 1000000 ? $"{n / 1000}.{n % 1000:000}" : $"{n / 1000000}.{n / 1000 % 1000:000}.{n % 1000:000}";
        static void Kasten(Rect r, Color c)
        {
            if (Stil.Kleid.Flaeche(r, c)) return;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
        static void Bild(Rect r, Texture t, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(r, t);
            GUI.color = Color.white;
        }
        void Schrift(Rect r, string s, int gross, Color c, GUIStyle g, bool dick = true)
        {
            g.font = dick ? fett : normal;
            g.fontSize = gross;
            if (Stil.Kleid.Text(r, s, g, c)) return;
            g.normal.textColor = g.hover.textColor = new Color(0, 0, 0, c.a * .6f);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), s, g);
            g.normal.textColor = g.hover.textColor = c;
            GUI.Label(r, s, g);
        }
        /// Warnstreifen, das Zeichen des Spiels
        void Streifen(Rect r, Color c)
        {
            GUI.color = c;
            GUI.DrawTextureWithTexCoords(r, streifen, new Rect(0, 0, r.width / 48, 1));
            GUI.color = Color.white;
        }
        void Balken(Rect r, float anteil, Color c)
        {
            Kasten(r, new Color(0, 0, 0, .55f));
            Kasten(new Rect(r.x + 2, r.y + 2, (r.width - 4) * Mathf.Clamp01(anteil), r.height - 4), c);
        }
        bool Knopf(Rect r, string s, int nummer)
        {
            bool drauf = r.Contains(Event.current.mousePosition);
            if (drauf && Mouse.current is { } m && m.delta.ReadValue().sqrMagnitude > 0) knopf = nummer;
            bool an = knopf == nummer;
            Kasten(r, an ? GELB : new Color(.16f, .15f, .14f, .94f));
            if (an) Streifen(new Rect(r.x, r.yMax - 6, r.width, 6), Color.white);
            Schrift(r, s, 27, an ? new Color(.09f, .08f, .07f) : HELL, mitte);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        void Einrichten()
        {
            fett = Resources.Load<Font>("Schrift/Aileron-Heavy");
            normal = Resources.Load<Font>("Schrift/Aileron-SemiBold");
            links = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Overflow, wordWrap = false };
            mitte = new GUIStyle(links) { alignment = TextAnchor.MiddleCenter };
            rechts = new GUIStyle(links) { alignment = TextAnchor.MiddleRight };
            rand = Male(128, 128, (x, y) => new Color(1, 1, 1, Mathf.Clamp01(Mathf.Pow(new Vector2((x - .5f) * 1.9f, (y - .5f) * 1.9f).magnitude, 3) - .12f)));
            scheibe = Male(256, 256, (x, y) =>
            {
                float r = new Vector2(x - .5f, y - .5f).magnitude * 2;
                float ring = Mathf.Clamp01(1 - Mathf.Abs(r - .95f) * 40);
                return new Color(1, 1, 1, r > 1 ? 0 : Mathf.Max(ring, .10f * Mathf.Clamp01((1 - r) * 40)));
            });
            streifen = Male(48, 8, (x, y) => Mathf.Repeat(x * 2 + y * .33f, 1) < .5f ? new Color(.10f, .09f, .08f) : new Color(1, .77f, .13f));
            streifen.wrapMode = TextureWrapMode.Repeat;
            kreuz = Male(64, 64, (x, y) =>
            {
                float dx = Mathf.Abs(x - .5f), dy = Mathf.Abs(y - .5f), r = new Vector2(dx, dy).magnitude;
                bool ring = r > .40f && r < .47f && Mathf.Min(dx, dy) > .12f, punkt = r < .05f;
                return new Color(1, 1, 1, ring || punkt ? 1 : 0);
            });
        }
        static Texture2D Male(int b, int h, System.Func<float, float, Color> f)
        {
            var t = new Texture2D(b, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++) for (int x = 0; x < b; x++) t.SetPixel(x, y, f((x + .5f) / b, (y + .5f) / h));
            t.Apply();
            return t;
        }

        void OnGUI()
        {
            if (foto || G == null) return;
            if (links == null) Einrichten();
            float s = Screen.height / 1080f;
            B = Screen.width / s;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
            if (phase == Phase.Menue) { MenueZeigen(); return; }
            Gefechtsanzeige(s);
            if (phase == Phase.Ende && endeZeit > 1.4f) EndeZeigen();
            if (pause) PauseZeigen();
        }

        /// Punkt in der Welt → Anzeige. false = hinter der Kamera
        bool Auf(Vector3 p, float s, out Vector2 o)
        {
            var b = kamera.WorldToScreenPoint(p);
            float bx = kamera.pixelWidth, by = kamera.pixelHeight;
            o = new Vector2(b.x / bx * Screen.width / s, (1 - b.y / by) * Screen.height / s);
            return b.z > .5f;
        }

        void Gefechtsanzeige(float s)
        {
            var ich = G.ich;
            float echt = Time.unscaledDeltaTime * (Event.current.type == EventType.Repaint ? 1 : 0);
            schaden = Mathf.Max(0, schaden - echt * 1.3f);
            float not = ich.lebt && ich.leben < 30 ? .20f + .10f * Mathf.Sin(uhr * 7) : 0;
            if (schaden + not > .01f) Bild(new Rect(0, 0, B, 1080), rand, new Color(.9f, .08f, .03f, Mathf.Clamp01(schaden * .8f + not)));

            Gegnerbalken(s);
            if (ich.lebt && sicht.blick != Blick.Oben) Fadenkreuz(s);

            // Punkte und Combo
            Schrift(new Rect(44, 30, 500, 64), Tausender(G.punkte), 58, HELL, links);
            Schrift(new Rect(46, 92, 500, 28), best > 0 ? $"Bestwert {Tausender(best)}" : "Noch kein Bestwert", 19, MATT, links, false);
            if (G.combo > 1)
            {
                float a = Mathf.Clamp01(G.comboZeit / 3);
                Schrift(new Rect(44, 126, 300, 52), $"×{G.combo}", 48, GELB, links);
                Kasten(new Rect(46, 182, 190, 6), new Color(0, 0, 0, .5f));
                Streifen(new Rect(46, 182, 190 * a, 6), Color.white);
            }

            // Welle und wie viele noch fahren
            if (G.welle > 0)
            {
                Schrift(new Rect(B / 2 - 300, 26, 600, 40), $"WELLE {G.welle}", 32, HELL, mitte);
                Schrift(new Rect(B / 2 - 300, 64, 600, 28), G.Uebrig > 0 ? $"noch {G.Uebrig} Gegner" : "Feld frei", 20, MATT, mitte, false);
            }
            foreach (var w in G.wagen)
            {
                if (!w.boss || !w.lebt) continue;
                Schrift(new Rect(B / 2 - 300, 96, 600, 28), "SCHROTTKÖNIG", 20, ROT, mitte);
                Balken(new Rect(B / 2 - 300, 126, 600, 18), w.leben / w.voll, ROT);
                break;
            }

            // Leben, Nachbrenner, Raketen
            Streifen(new Rect(44, 950, 380, 6), Color.white);
            Kasten(new Rect(44, 956, 380, 84), TAFEL);
            Schrift(new Rect(60, 958, 110, 56), Mathf.CeilToInt(ich.leben).ToString(), 48, ich.leben < 30 ? ROT : HELL, links);
            Balken(new Rect(164, 974, 244, 24), ich.leben / ich.voll, ich.leben < 30 ? ROT : ich.leben < 60 ? GELB : GRUEN);
            Balken(new Rect(164, 1006, 244, 14), ich.nitro, BLAU);
            Schrift(new Rect(60, 1006, 100, 26), "Schub", 17, MATT, links, false);

            float rx = B - 424;
            Streifen(new Rect(rx, 950, 380, 6), Color.white);
            Kasten(new Rect(rx, 956, 380, 84), TAFEL);
            Schrift(new Rect(rx + 170, 956, 140, 62), Mathf.RoundToInt(Mathf.Abs(ich.f.Tempo) * 3.6f).ToString(), 54, HELL, rechts);
            Schrift(new Rect(rx + 316, 976, 60, 34), "km/h", 18, MATT, links, false);
            Schrift(new Rect(rx + 16, 958, 90, 56), ich.raketen.ToString(), 48, ich.raketen > 0 ? GELB : ROT, links);
            Schrift(new Rect(rx + 16, 1010, 160, 24), "Raketen", 17, MATT, links, false);
            float laden = 1 - Mathf.Clamp01(ich.raketePause / Mathf.Max(.1f, regeln.raketePause));
            Kasten(new Rect(rx + 96, 1020, 96 * laden, 5), laden < 1 ? MATT : GELB);

            Ringkarte();
            Meldungen(echt);
            for (int i = zahlen.Count - 1; i >= 0; i--)
            {
                var z = zahlen[i];
                z.zeit += echt;
                zahlen[i] = z;
                if (z.zeit > 1.3f) { zahlen.RemoveAt(i); continue; }
                if (!Auf(z.ort + Vector3.up * (z.zeit * 1.8f), s, out var o)) continue;
                var c = z.farbe;
                c.a = Mathf.Clamp01((1.3f - z.zeit) * 2.5f);
                Schrift(new Rect(o.x - 200, o.y - 30, 400, 60), z.text, 38, c, mitte);
            }
            if (G.zeit < 9 && bot == null && !pause)
            {
                float a = Mathf.Clamp01(9 - G.zeit);
                Schrift(new Rect(B / 2 - 700, 1000, 1400, 34), "W/S Gas und Bremse · A/D lenken · Leertaste Handbremse · Maus zielt · Klick MG · Rechtsklick Rakete · Q Schub", 21, new Color(.96f, .94f, .89f, a), mitte, false);
            }
            if (ich.lebt && ich.f.kopfueber > .4f) Schrift(new Rect(B / 2 - 300, 620, 600, 40), "R: aufrichten", 30, HELL, mitte);
        }

        void Meldungen(float echt)
        {
            float y = 250;
            for (int i = 0; i < meldungen.Count; i++)
            {
                var m = meldungen[i];
                m.zeit += echt;
                meldungen[i] = m;
                if (m.zeit > m.dauer) continue;
                float auf = Mathf.Clamp01(m.zeit * 9);
                var c = m.farbe;
                c.a = auf * Mathf.Clamp01((m.dauer - m.zeit) * 4);
                Schrift(new Rect(B / 2 - 800, y, 1600, m.gross + 12), m.text, Mathf.RoundToInt(m.gross * (1.25f - .25f * auf)), c, mitte);
                y += m.gross + 18;
            }
            meldungen.RemoveAll(m => m.zeit > m.dauer);
        }

        void Fadenkreuz(float s)
        {
            var ich = G.ich;
            float weit = 38;
            Wagen ziel = null;
            foreach (var w in G.wagen)
            {
                if (w.spieler || !w.lebt || w.einfahrt) continue;
                var d = w.f.p - ich.f.p;
                if (d.magnitude < 85 && Mathf.Abs(Mathf.DeltaAngle(ich.f.Yaw + ich.turm, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg)) < 4 && (ziel == null || d.magnitude < weit)) { ziel = w; weit = d.magnitude; }
            }
            var p = ziel != null ? ziel.Mitte : ich.Muendung + ich.ZielRichtung * weit;
            if (!Auf(p, s, out var o)) return;
            float g = ziel != null ? 60 : 44;
            Bild(new Rect(o.x - g / 2, o.y - g / 2, g, g), kreuz, ziel != null ? ROT : new Color(1, 1, 1, .8f));
        }

        void Gegnerbalken(float s)
        {
            foreach (var b in bilder.Values)
            {
                var w = b.W;
                if (w.spieler || !w.lebt || w.boss || b.balken <= 0) continue;
                if (!Auf(b.zeig.ort + Vector3.up * (w.f.M.h + .7f), s, out var o)) continue;
                Balken(new Rect(o.x - 42, o.y - 5, 84, 10), w.leben / w.voll, w.typ == "buggy" ? GELB : ROT);
            }
        }

        /// Runde Karte: oben ist die Richtung, in die man schaut
        void Ringkarte()
        {
            const float g = 190;
            var r = new Rect(B - 44 - g, 34, g, g);
            Bild(r, scheibe, new Color(.96f, .94f, .89f, .75f));
            float yaw = -(G.ich.f.Yaw + (sicht.blick == Blick.Oben ? -G.ich.f.Yaw : zielWinkel)) * Mathf.Deg2Rad, sin = Mathf.Sin(yaw), cos = Mathf.Cos(yaw);
            void Punkt(Vector3 p, float gross, Color c)
            {
                float x = p.x * cos + p.z * sin, z = p.z * cos - p.x * sin, k = g * .475f / G.F.A.halbmesser;
                Kasten(new Rect(r.center.x + x * k - gross / 2, r.center.y - z * k - gross / 2, gross, gross), c);
            }
            foreach (var d in G.dinge) if (d.da && d.art == Dingart.Fass) Punkt(d.p, 3, new Color(1, .5f, .2f, .7f));
            foreach (var h in G.geschenke) Punkt(h.p, 7, h.leben ? GRUEN : BLAU);
            foreach (var w in G.wagen)
            {
                if (w.spieler) continue;
                if (w.wrack) Punkt(w.f.p, 5, new Color(.6f, .6f, .6f, .5f));
                else Punkt(w.f.p, w.boss ? 13 : 8, w.typ == "buggy" ? GELB : ROT);
            }
            Punkt(G.ich.f.p, 10, HELL);
        }

        // ---------- Menü ----------
        void MenueTasten()
        {
            if (nochmal > 0 && (nochmal -= Time.unscaledDeltaTime) <= 0) { Menue(); return; }
            Waehle(5);
            if (Taste(k => k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame) || Pad(p => p.dpad.left.wasPressedThisFrame)) Stufe(stufe - 1);
            if (Taste(k => k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame) || Pad(p => p.dpad.right.wasPressedThisFrame)) Stufe(stufe + 1);
            if (!Bestaetigt()) return;
            if (knopf == 0) Los();
            else if (knopf < 4) Stufe(knopf - 1);
            else Application.Quit();
        }
        void Waehle(int n)
        {
            if (Taste(k => k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) || Pad(p => p.dpad.down.wasPressedThisFrame)) knopf = (knopf + 1) % n;
            if (Taste(k => k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) || Pad(p => p.dpad.up.wasPressedThisFrame)) knopf = (knopf + n - 1) % n;
        }
        static bool Bestaetigt() => Taste(k => k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame) || Pad(p => p.buttonSouth.wasPressedThisFrame);
        void Stufe(int n)
        {
            stufe = Mathf.Clamp(n, 0, 2);
            PlayerPrefs.SetInt("schrottderby-stufe", stufe);
        }

        void MenueZeigen()
        {
            Kasten(new Rect(0, 0, 760, 1080), new Color(.05f, .045f, .04f, .78f));
            Streifen(new Rect(760, 0, 14, 1080), Color.white);
            Schrift(new Rect(80, 96, 700, 110), "SCHROTT", 112, HELL, links);
            Schrift(new Rect(80, 196, 700, 110), "DERBY", 112, GELB, links);
            Schrift(new Rect(84, 316, 620, 36), "Rammen, ballern, Fässer hochjagen. Welle um Welle.", 23, MATT, links, false);
            if (Knopf(new Rect(84, 400, 560, 84), "Ins Feld", 0)) Los();
            Schrift(new Rect(84, 520, 560, 30), "SCHWIERIGKEIT", 19, MATT, links);
            for (int i = 0; i < 3; i++)
            {
                var r = new Rect(84 + i * 190, 556, 180, 62);
                if (Knopf(r, Regeln.STUFEN[i], i + 1)) Stufe(i);
                if (i == stufe) Kasten(new Rect(r.x, r.yMax + 6, r.width, 5), GELB);
            }
            int punkte = PlayerPrefs.GetInt(BestSchluessel, 0), w = PlayerPrefs.GetInt(WelleSchluessel, 0);
            Schrift(new Rect(84, 646, 620, 36), punkte > 0 ? $"Bestwert {Tausender(punkte)} Punkte, Welle {w}" : "Auf dieser Stufe noch kein Bestwert", 23, HELL, links, false);
            if (Knopf(new Rect(84, 716, 240, 58), "Beenden", 4)) Application.Quit();
            string[] t =
            {
                "W / S   Gas, Bremse       A / D   lenken       Leertaste   Handbremse",
                "Maus oder Pfeile   zielen       Klick oder Shift   MG",
                "Rechtsklick oder E   Rakete       Q oder Strg   Schub",
                "C   Kamera       R   aufrichten       Esc   Pause",
            };
            for (int i = 0; i < t.Length; i++) Schrift(new Rect(84, 850 + i * 36, 660, 32), t[i], 19, MATT, links, false);
        }

        void PauseZeigen()
        {
            Kasten(new Rect(0, 0, B, 1080), new Color(.04f, .035f, .03f, .66f));
            Schrift(new Rect(B / 2 - 400, 280, 800, 110), "PAUSE", 92, HELL, mitte);
            for (int i = 0; i < PAUSE.Length; i++) if (Knopf(new Rect(B / 2 - 210, 420 + i * 80, 420, 66), PAUSE[i], i)) { PauseTat(i); return; }
        }
        static readonly string[] PAUSE = { "Weiter", "Neu starten", "Kamera wechseln", "Zum Menü", "Beenden" };
        void PauseTat(int tat)
        {
            if (tat == 0) pause = false;
            else if (tat == 1) Los();
            else if (tat == 2) { KameraWeiter(); pause = false; }
            else if (tat == 3) Menue();
            else if (tat == 4) Application.Quit();
        }

        void EndeZeigen()
        {
            float x = B / 2 - 380;
            Kasten(new Rect(0, 0, B, 1080), new Color(.04f, .035f, .03f, .5f * Mathf.Clamp01(endeZeit - 1.4f)));
            Streifen(new Rect(x, 210, 760, 14), Color.white);
            Kasten(new Rect(x, 224, 760, 610), new Color(.07f, .065f, .06f, .93f));
            Schrift(new Rect(x + 44, 244, 680, 100), "WRACK!", 88, ROT, links);
            Schrift(new Rect(x + 44, 344, 680, 76), $"{Tausender(G.punkte)} Punkte", 58, GELB, links);
            Schrift(new Rect(x + 44, 414, 680, 34), rekord ? "Neuer Bestwert!" : $"Bestwert {Tausender(best)}", 24, rekord ? GRUEN : MATT, links, false);
            var z = new[]
            {
                ("Welle", G.welle.ToString()), ("Abschüsse", G.abschuesse.ToString()), ("Volltreffer", G.volltreffer.ToString()),
                ("Beste Combo", "×" + G.besteCombo), ("Stufe", Regeln.STUFEN[regeln.stufe]),
            };
            for (int i = 0; i < z.Length; i++)
            {
                float y = 470 + i * 46;
                Schrift(new Rect(x + 44, y, 340, 44), z[i].Item1, 24, MATT, links, false);
                Schrift(new Rect(x + 380, y, 336, 44), z[i].Item2, 28, HELL, rechts);
            }
            if (Knopf(new Rect(x + 44, 736, 400, 72), "Nochmal (Enter)", 0)) Los();
            else if (Knopf(new Rect(x + 464, 736, 252, 72), "Menü (Esc)", 1)) Menue();
        }
    }
}
