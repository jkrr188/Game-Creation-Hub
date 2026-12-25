using UnityEngine;

namespace Sternensprung
{
    /// Anzeigen im Lauf, Menü, Pause, Ergebnis und Regler. Runde Tafeln, große Zahlen, alles auf 1080 Zeilen gerechnet
    public partial class Spiel
    {
        static readonly Color GOLD = new(1, .80f, .16f), HELL = new(1, .99f, .95f), MATT = new(1, .99f, .95f, .72f), GRUEN = new(.45f, .93f, .58f), ORANGE = new(1, .55f, .32f),
            TAFEL = new(.13f, .10f, .27f, .74f), DUNKEL = new(.13f, .10f, .27f), KNOPF = new(.29f, .23f, .52f, .96f);
        static readonly Color[] TON = { new(1, .56f, .36f), new(.33f, .70f, 1), new(.72f, .52f, 1), new(1, .47f, .67f) };
        GUIStyle links, mitte, rechts, rundStil;
        Texture2D rund, stern, kreis, iris;
        float B, menueUhr, textZeit, grossZeit, sternSprung;
        string text = "", gross = "";
        int auswahl;

        void Sag(string s, float t) { text = s; textZeit = t; }
        void Gross(string s) { gross = s; grossZeit = 1.6f; }

        // ---------- Zeichnen ----------
        static Texture2D Male(int n, System.Func<float, float, float> deckung)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var c = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                c[y * n + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(deckung((x + .5f) / n * 2 - 1, (y + .5f) / n * 2 - 1))));
            t.SetPixels32(c); t.Apply(); return t;
        }
        static float Zacken(float x, float y)
        {
            float a = Mathf.Repeat(Mathf.Atan2(x, y) / (Mathf.PI * 2) * 5 + .5f, 1) - .5f, r = Mathf.Sqrt(x * x + y * y);
            // gerade Kante zwischen Spitze (r .92) und Tal (r .46)
            float w = Mathf.Abs(a) * Mathf.PI * 2 / 5, px = r * Mathf.Cos(w), py = r * Mathf.Sin(w), tx = .46f * Mathf.Cos(Mathf.PI / 5), ty = .46f * Mathf.Sin(Mathf.PI / 5);
            float nx = ty, ny = .92f - tx, l = Mathf.Sqrt(nx * nx + ny * ny);
            return .5f - ((px - .92f) * nx + py * ny) / l * 40;
        }
        void Vorbereiten()
        {
            if (rund) return;
            rund = Male(64, (x, y) => { float dx = Mathf.Max(0, Mathf.Abs(x) - .12f), dy = Mathf.Max(0, Mathf.Abs(y) - .12f); return (.86f - Mathf.Sqrt(dx * dx + dy * dy)) * 32 + .5f; });
            stern = Male(96, Zacken);
            kreis = Male(64, (x, y) => (.94f - Mathf.Sqrt(x * x + y * y)) * 32);
            iris = Male(256, (x, y) => (Mathf.Sqrt(x * x + y * y) - .5f) * 90);
            links = new(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Overflow, wordWrap = false };
            mitte = new(links) { alignment = TextAnchor.MiddleCenter };
            rechts = new(links) { alignment = TextAnchor.MiddleRight };
            rundStil = new() { border = new(30, 30, 30, 30), normal = { background = rund } };
        }
        void Tafel(Rect r, Color c, bool rand = true) { if (Event.current.type != EventType.Repaint || Stil.Kleid.Rund(r, c, rundStil, rand)) return; GUI.color = c; rundStil.Draw(r, false, false, false, false); GUI.color = Color.white; }
        static void Flaeche(Rect r, Color c) { if (Stil.Kleid.Flaeche(r, c)) return; GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = Color.white; }
        void Zeichen(Texture2D t, float x, float y, float g, Color c, float drehung = 0)
        {
            var m = GUI.matrix;
            if (drehung != 0) GUIUtility.RotateAroundPivot(drehung, new(x, y));
            GUI.color = new(.1f, .05f, .2f, c.a * .45f); GUI.DrawTexture(new(x - g / 2, y - g / 2 + g * .06f, g, g), t);
            GUI.color = c; GUI.DrawTexture(new(x - g / 2, y - g / 2, g, g), t); GUI.color = Color.white;
            GUI.matrix = m;
        }
        void Schrift(Rect r, string s, int groesse, Color c, GUIStyle g, bool fett = true)
        {
            g.fontSize = groesse; g.fontStyle = fett ? FontStyle.Bold : FontStyle.Normal;
            if (Stil.Kleid.Text(r, s, g, c)) return;
            float t = Mathf.Max(1.5f, groesse * .06f);
            g.normal.textColor = g.hover.textColor = new(.1f, .05f, .2f, c.a * .6f); GUI.Label(new(r.x, r.y + t, r.width, r.height), s, g);
            g.normal.textColor = g.hover.textColor = c; GUI.Label(r, s, g);
        }
        bool Knopf(Rect r, string s, bool an)
        {
            bool d = an || r.Contains(Event.current.mousePosition);
            Tafel(r, d ? GOLD : KNOPF); Schrift(r, s, 27, d ? DUNKEL : HELL, mitte);
            if (!GUI.Button(r, GUIContent.none, GUIStyle.none)) return false;
            klang.Spiele("klick"); return true;
        }

        void OnGUI()
        {
            if (bild || lauf == null) return;
            Vorbereiten();
            float s = Screen.height / 1080f; B = Screen.width / s;
            var grund = GUI.matrix; GUI.matrix = Matrix4x4.Scale(new(s, s, 1));
            if (phase == Phase.Menue) MenueZeigen();
            else
            {
                if (blende > 0) Blende();
                if (phase == Phase.Ergebnis && ergebnisZeit > 2.2f) ErgebnisZeigen(); else LaufZeigen();
                if (pause) PauseZeigen();
            }
            if (regler) ReglerZeigen();
            GUI.matrix = grund;
        }

        /// Runde Blende wie im Trickfilm: schließt sich um die Stelle, an der Pip verschwunden ist
        void Blende()
        {
            float g = (1 - Mathf.SmoothStep(0, 1, blende)) * B * 2.6f, x = B / 2, y = 540;
            var c = new Color(.10f, .06f, .20f);
            if (g < 4) { Flaeche(new(0, 0, B, 1080), c); return; }
            GUI.color = c; GUI.DrawTexture(new(x - g / 2, y - g / 2, g, g), iris); GUI.color = Color.white;
            if (g < B) { Flaeche(new(0, 0, x - g / 2 + 1, 1080), c); Flaeche(new(x + g / 2 - 1, 0, B, 1080), c); }
            if (g < 1080) { Flaeche(new(0, 0, B, y - g / 2 + 1), c); Flaeche(new(0, y + g / 2 - 1, B, 1080), c); }
        }

        void LaufZeigen()
        {
            // Sterne und Münzen
            bool alle = lauf.sterne == lauf.sterneGesamt;
            Tafel(new(36, 30, 236, 84), TAFEL);
            Zeichen(stern, 84, 72, 62 + sternSprung * 34, GOLD, sternSprung * 72);
            Schrift(new(126, 30, 80, 84), lauf.sterne.ToString(), 48, alle ? GOLD : HELL, links);
            Schrift(new(lauf.sterne > 9 ? 184 : 158, 36, 90, 84), "/ " + lauf.sterneGesamt, 28, MATT, links);
            if (lauf.muenzenGesamt > 0)
            {
                Tafel(new(36, 122, 150, 56), TAFEL); Zeichen(kreis, 70, 150, 30, GOLD);
                Schrift(new(98, 122, 80, 56), lauf.muenzen.ToString(), 27, HELL, links);
            }
            // Zeit
            Tafel(new(B / 2 - 135, 26, 270, 96), TAFEL);
            Schrift(new(B / 2 - 130, 26, 260, 62), Wertung.Uhr(lauf.zeit), 44, HELL, mitte);
            Schrift(new(B / 2 - 130, 82, 260, 32), !wertbar ? "Training, zählt nicht" : bestzeit > 0 ? "Bestzeit " + Wertung.Uhr(bestzeit) : "Ziel " + Wertung.Uhr(Wertung.Soll(level[nr], 0)), 19, MATT, mitte, false);
            // Checkpoints als Punkte
            int n = lauf.checkpoints.Count;
            if (n > 0)
            {
                Tafel(new(B - 60 - n * 34, 34, 24 + n * 34, 48), TAFEL);
                for (int i = 0; i < n; i++) Zeichen(kreis, B - 31 - (n - i) * 34 + 17, 58, 22, i <= lauf.checkpoint ? GRUEN : new Color(1, 1, 1, .25f));
            }
            if (grossZeit > 0)
            {
                float u = 1 - grossZeit / 1.6f, g = u < .12f ? Mathf.Lerp(.5f, 1.12f, u / .12f) : Mathf.Lerp(1.12f, 1, (u - .12f) / .1f);
                Schrift(new(B / 2 - 600, 330, 1200, 120), gross, Mathf.RoundToInt(74 * g), Mit(GOLD, Mathf.Clamp01(grossZeit * 3)), mitte);
            }
            if (textZeit > 0) Schrift(new(B / 2 - 600, 190, 1200, 60), text, 36, Mit(HELL, Mathf.Clamp01(textZeit * 3)), mitte);
            if (lauf.fertig && ergebnisZeit > .3f) Schrift(new(B / 2 - 700, 300, 1400, 160), alle ? "Perfekt!" : "Geschafft!", 120, GOLD, mitte);
            if (hinweis > 0 && phase == Phase.Lauf && !pause)
            {
                float a = Mathf.Clamp01(hinweis);
                Tafel(new(B / 2 - 700, 968, 1400, 82), Mit(TAFEL, .6f * a));
                Schrift(new(B / 2 - 690, 972, 1380, 40), "WASD laufen · Leertaste springen, in der Luft noch einmal · Umschalt Dash · C Stampfer", 23, Mit(HELL, a), mitte);
                Schrift(new(B / 2 - 690, 1008, 1380, 34), "Umdrehen und springen = Salto · Dash und springen = Weitsprung · R zum Checkpoint · Esc Pause", 20, Mit(MATT, a * .8f), mitte, false);
            }
        }
        static Color Mit(Color c, float a) { c.a = a; return c; }

        // ---------- Menü ----------
        static bool Links => Taste(k => k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame) || Pad(p => p.dpad.left.wasPressedThisFrame || p.leftStick.left.wasPressedThisFrame);
        static bool Rechts => Taste(k => k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame) || Pad(p => p.dpad.right.wasPressedThisFrame || p.leftStick.right.wasPressedThisFrame);
        static bool Hoch => Taste(k => k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) || Pad(p => p.dpad.up.wasPressedThisFrame || p.leftStick.up.wasPressedThisFrame);
        static bool Runter => Taste(k => k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) || Pad(p => p.dpad.down.wasPressedThisFrame || p.leftStick.down.wasPressedThisFrame);
        static bool Ja => Taste(k => k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame) || Pad(p => p.buttonSouth.wasPressedThisFrame);

        void MenueTasten(float dt)
        {
            menueUhr += dt;
            if (menueUhr < .2f || regler) return;
            if (Rechts) Blaettern(1); else if (Links) Blaettern(-1); else if (Ja) Los();
        }
        void Blaettern(int d) { Waehle((nr + d + level.Length) % level.Length); klang.Spiele("wahl", nr); }

        void MenueZeigen()
        {
            Schrift(new(84, 60, 1300, 150), "Sternensprung", 118, HELL, links);
            Schrift(new(92, 196, 1100, 44), "Hüpf mit Pip über schwebende Inseln, sammle Sterne und spring durchs Portal.", 25, HELL, links, false);
            int n = level.Length; float w = Mathf.Min(430, (B - 180 - (n - 1) * 26) / n), y = 640;
            for (int i = 0; i < n; i++)
            {
                bool an = i == nr; var l = level[i]; var r = new Rect(90 + i * (w + 26), an ? y - 18 : y, w, 272); var ton = TON[i % TON.Length];
                if (an) Tafel(new(r.x - 5, r.y - 5, r.width + 10, r.height + 10), GOLD);
                Tafel(r, an ? DUNKEL : TAFEL, !an);
                Tafel(new(r.x + 22, r.y + 20, 62, 62), ton); Schrift(new(r.x + 22, r.y + 20, 62, 60), (i + 1).ToString(), 34, HELL, mitte);
                Schrift(new(r.x + 100, r.y + 18, w - 116, 40), l.name, 30, HELL, links); Schrift(new(r.x + 100, r.y + 52, w - 116, 30), l.ort, 20, ton, links);
                links.wordWrap = true; Schrift(new(r.x + 24, r.y + 92, w - 48, 82), l.text, 19, MATT, links, false); links.wordWrap = false;
                int st = PlayerPrefs.GetInt(Merk(i, "sterne"), 0), alle = System.Array.FindAll(l.teile, b => b.art == "stern").Length; float bz = PlayerPrefs.GetFloat(Merk(i, "best"), -1);
                Zeichen(stern, r.x + 44, r.y + 226, 40, st > 0 ? GOLD : new Color(1, 1, 1, .25f)); Schrift(new(r.x + 72, r.y + 204, 110, 44), $"{st} / {alle}", 25, HELL, links);
                Schrift(new(r.x + w - 224, r.y + 204, 200, 44), bz > 0 ? Wertung.Uhr(bz) : "neu", 25, bz > 0 ? HELL : MATT, rechts);
                if (bz > 0) Medaillen(r.x + w - 118, r.y + 182, 22, Medaille(l, bz));
                if (!regler && GUI.Button(r, GUIContent.none, GUIStyle.none)) { if (an) Los(); else { Waehle(i); klang.Spiele("wahl", i); } }
            }
            if (Knopf(new(90, 946, 300, 72), "Los!", true)) Los();
            if (Knopf(new(410, 946, 220, 72), "Regler (F2)", false)) regler = !regler;
            if (Knopf(new(650, 946, 200, 72), "Beenden", false)) Application.Quit();
            Schrift(new(880, 946, B - 960, 72), "Pfeile: Level wählen · Enter: Start · T: Stil", 20, HELL, links, false);
        }
        /// 0…3: unter der gemütlichen, flinken, blitzschnellen Sollzeit
        static int Medaille(Level l, float zeit) { int m = 0; for (int i = 0; i < l.soll.Length; i++) if (zeit <= l.soll[i]) m = i + 1; return m; }
        void Medaillen(float x, float y, float g, int n) { for (int i = 0; i < 3; i++) Zeichen(kreis, x + i * g * 1.4f + g * 1.6f, y, g, i < n ? GOLD : new Color(1, 1, 1, .22f)); }

        // ---------- Pause ----------
        static readonly string[] PAUSE = { "Weiter", "Zum Checkpoint", "Neu anfangen", "Regler (F2)", "Zum Menü", "Beenden" };
        void PauseTasten()
        {
            if (regler) return;
            if (Runter) { auswahl = (auswahl + 1) % PAUSE.Length; klang.Spiele("wahl", auswahl); }
            if (Hoch) { auswahl = (auswahl + PAUSE.Length - 1) % PAUSE.Length; klang.Spiele("wahl", auswahl); }
            if (Ja) PauseTu(auswahl);
        }
        void PauseTu(int i)
        {
            switch (i)
            {
                case 0: pause = false; break;
                case 1: pause = false; zurueckTaste = true; break;
                case 2: Los(); break;
                case 3: regler = !regler; break;
                case 4: Waehle(nr); break;
                default: Application.Quit(); break;
            }
            ein = default; menueBild = Time.frameCount;
        }
        void PauseZeigen()
        {
            Flaeche(new(0, 0, B, 1080), new(.10f, .06f, .20f, .55f)); Schrift(new(B / 2 - 400, 200, 800, 130), "Pause", 96, HELL, mitte);
            for (int i = 0; i < PAUSE.Length; i++) if (Knopf(new(B / 2 - 200, 370 + i * 86, 400, 70), PAUSE[i], i == auswahl) && !regler) PauseTu(i);
        }

        // ---------- Ergebnis ----------
        void ErgebnisTasten(float dt)
        {
            if (ergebnisZeit < 2.4f || regler || Basis.Hub.HubPruefung.Aktiv) return;
            if (Taste(k => k.nKey.wasPressedThisFrame || k.rKey.wasPressedThisFrame) || Pad(p => p.buttonWest.wasPressedThisFrame)) Los();
            else if (Taste(k => k.escapeKey.wasPressedThisFrame) || Pad(p => p.buttonEast.wasPressedThisFrame)) Waehle(nr);
            else if (Ja) Weiter();
        }
        void Weiter() { if (nr + 1 < level.Length) { Waehle(nr + 1); Los(); } else Waehle(nr); }

        void ErgebnisZeigen()
        {
            float x = B / 2 - 400, t = ergebnisZeit - 2.2f; bool alle = lauf.sterne == lauf.sterneGesamt; var l = level[nr];
            Tafel(new(x, 150, 800, 760), Mit(DUNKEL, .92f));
            Schrift(new(x, 172, 800, 90), alle ? "Perfekt!" : "Geschafft!", 74, GOLD, mitte); Schrift(new(x, 254, 800, 36), l.name, 25, MATT, mitte);
            // Sterne ploppen nacheinander auf
            int n = lauf.sterneGesamt; float g = Mathf.Min(66, 700f / n);
            for (int i = 0; i < n; i++)
            {
                float u = Mathf.Clamp01((t - i * .12f) * 5), gr = g * (u < 1 ? u * 1.25f : 1);
                if (gr > 1) Zeichen(stern, B / 2 + (i - (n - 1) / 2f) * g * 1.06f, 344, gr, i < lauf.sterne ? GOLD : new Color(1, 1, 1, .20f));
            }
            Schrift(new(x + 40, 400, 720, 100), Wertung.Uhr(lauf.zeit), 82, HELL, mitte);
            string bz = !wertbar ? "Training mit geänderten Werten, zählt nicht" : rekord ? $"Neue Bestzeit! {altBest - lauf.zeit:0.00} s schneller" : altBest < 0 ? "Deine erste Bestzeit" : $"Bestzeit {Wertung.Uhr(bestzeit)}";
            Schrift(new(x + 40, 492, 720, 40), bz, 26, rekord ? GRUEN : MATT, mitte);
            int m = Medaille(l, lauf.zeit);
            for (int i = 0; i < l.soll.Length; i++)
            {
                float mx = x + 100 + i * 210; bool da = i < m;
                Tafel(new(mx, 552, 190, 92), da ? new Color(1, .8f, .16f, .22f) : new Color(1, 1, 1, .07f)); Zeichen(kreis, mx + 34, 598, 30, da ? GOLD : new Color(1, 1, 1, .2f));
                Schrift(new(mx + 60, 558, 130, 44), Wertung.STUFEN[i], 21, da ? HELL : MATT, links); Schrift(new(mx + 60, 594, 130, 40), "unter " + Wertung.Uhr(l.soll[i]).Split(',')[0], 19, MATT, links, false);
            }
            string mehr = (lauf.muenzenGesamt > 0 ? $"{lauf.muenzen} von {lauf.muenzenGesamt} Münzen · " : "") + (lauf.stuerze == 0 ? "ohne Absturz" : $"{lauf.stuerze}× abgestürzt");
            Schrift(new(x + 40, 662, 720, 40), mehr, 23, MATT, mitte, false); Schrift(new(x + 40, 700, 720, 60), Wertung.Punkte(lauf, 0) + " Punkte", 38, GOLD, mitte);
            bool letztes = nr + 1 >= level.Length;
            if (Knopf(new(x + 50, 796, 220, 72), "Nochmal (N)", false)) Los(); if (Knopf(new(x + 290, 796, 270, 72), letztes ? "Zum Menü" : "Weiter (Enter)", true)) Weiter(); if (Knopf(new(x + 580, 796, 170, 72), "Menü", false)) Waehle(nr);
        }

        // ---------- Regler ----------
        void ReglerZeigen()
        {
            float x = B - 640, h = 150 + REGLER.Length * 58; Tafel(new(x, 60, 600, h), Mit(DUNKEL, .95f)); Schrift(new(x + 30, 72, 400, 56), "Regler", 38, GOLD, links);
            if (GUI.Button(new(x + 500, 80, 80, 44), GUIContent.none, GUIStyle.none)) regler = false; Schrift(new(x + 480, 76, 100, 48), "F2 zu", 21, MATT, mitte);
            for (int i = 0; i < REGLER.Length; i++)
            {
                var r = REGLER[i]; float y = 132 + i * 58, v = r.hol(werte), neu = v;
                Schrift(new(x + 30, y, 250, 50), r.name, 22, HELL, links);
                if (r.schalter) { if (Knopf(new(x + 290, y + 3, 120, 44), v > .5f ? "An" : "Aus", v > .5f)) neu = v > .5f ? 0 : 1; }
                else { neu = GUI.HorizontalSlider(new(x + 290, y + 16, 180, 22), v, r.min, r.max); Schrift(new(x + 460, y, 118, 50), (v * r.faktor).ToString(r.max * r.faktor < 20 ? "0.0" : "0") + " " + r.einheit, 20, MATT, rechts, false); }
                if (Mathf.Abs(neu - v) < 1e-5f) continue;
                r.setz(werte, neu); PlayerPrefs.SetFloat("stern-r-" + r.key, neu); if (!werte.Wertung()) wertbar = false;
            }
            if (Knopf(new(x + 30, 60 + h - 66, 300, 50), "Alles auf Standard", false)) { var std = new HeldWerte(); foreach (var r in REGLER) { r.setz(werte, r.hol(std)); PlayerPrefs.DeleteKey("stern-r-" + r.key); } }
        }
    }
}
