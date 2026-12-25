using UnityEngine;
using UnityEngine.InputSystem;

namespace Rallye
{
    /// Anzeigen, Menü, Pause und Ergebnis
    public partial class Spiel
    {
        static readonly Color GOLD = new(1, .80f, .22f), HELL = new(.97f, .97f, .95f), MATT = new(.97f, .97f, .95f, .70f), ORANGE = new(1, .52f, .26f), GRUEN = new(.55f, .92f, .48f), TAFEL = new(.05f, .085f, .14f, .80f);
        GUIStyle links, mitte, rechts; float B;
        static void Kasten(Rect r, Color c) { if (Stil.Kleid.Flaeche(r, c)) return; GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = Color.white; }
        void Tafel(Rect r, bool rechteKante = false) { Kasten(r, TAFEL); Kasten(new(rechteKante ? r.xMax - 5 : r.x, r.y, 5, r.height), GOLD); }
        void Schrift(Rect r, string s, int gross, Color c, GUIStyle g, bool fett = true)
        {
            g.fontSize = gross; g.fontStyle = fett ? FontStyle.Bold : FontStyle.Normal; if (Stil.Kleid.Text(r, s, g, c)) return; g.normal.textColor = g.hover.textColor = new Color(0, 0, 0, c.a * .5f); GUI.Label(new(r.x + 2, r.y + 2, r.width, r.height), s, g); g.normal.textColor = g.hover.textColor = c; GUI.Label(r, s, g);
        }
        bool Knopf(Rect r, string s, bool an = false)
        {
            bool d = r.Contains(Event.current.mousePosition) || an; Kasten(r, d ? GOLD : new Color(.14f, .19f, .27f, .95f)); Schrift(r, s, 25, d ? new Color(.07f, .1f, .16f) : Color.white, mitte); return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        void OnGUI()
        {
            if (foto || T == null) return; links ??= new(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Overflow, wordWrap = false }; mitte ??= new(links) { alignment = TextAnchor.MiddleCenter }; rechts ??= new(links) { alignment = TextAnchor.MiddleRight };
            float s = Screen.height / 1080f; B = Screen.width / s; GUI.matrix = Matrix4x4.Scale(new(s, s, 1)); if (phase == Phase.Menue) MenueZeigen(); else { if (phase != Phase.Ergebnis || imZielSeit < 1.2f) Fahranzeige(); else ErgebnisZeigen(); if (pause) PauseZeigen(); } if (regler) Regeln();
        }

        void Fahranzeige()
        {
            // Uhr, Abstand zur Bestzeit, Fortschritt
            Tafel(new(40, 34, 340, 128)); Schrift(new(64, 38, 300, 28), T.name.ToUpperInvariant(), 18, GOLD, links); Schrift(new(64, 62, 300, 56), Wertung.Uhr(f.Gesamtzeit), 46, HELL, links); float weg = Mathf.Clamp01((f.s - T.Start) / (T.Ziel - T.Start));
            if (GegenGeist() is { } g) Schrift(new(250, 66, 116, 50), Wertung.Abstand(g), 25, g <= 0 ? GRUEN : ORANGE, rechts); Schrift(new(64, 118, 300, 28), bestzeit > 0 ? "Bestzeit " + Wertung.Uhr(bestzeit) : "Soll " + Wertung.Uhr(Wertung.Sollzeit(T, stufe)), 18, MATT, links, false);
            Kasten(new(45, 154, 335, 8), new(1, 1, 1, .14f)); Kasten(new(45, 154, 335 * weg, 8), GOLD); foreach (float x in new[] { 1 / 3f, 2 / 3f }) Kasten(new(45 + 335 * x, 152, 2, 12), HELL);
            // Tempo, Gang, Drehzahl
            float rx = B - 380; Tafel(new(rx, 916, 340, 126), true); Schrift(new(rx + 14, 922, 90, 96), f.gang < 0 ? "R" : f.gang.ToString(), 62, GOLD, mitte); Schrift(new(rx + 92, 916, 160, 104), Mathf.RoundToInt(Mathf.Abs(f.Tempo) * 3.6f).ToString(), 70, HELL, rechts); Schrift(new(rx + 260, 954, 70, 40), "km/h", 20, MATT, links, false);
            float dz = Mathf.Clamp01(f.drehzahl / 7750); Kasten(new(rx, 1030, 335, 12), new(1, 1, 1, .14f)); Kasten(new(rx, 1030, 335 * dz, 12), dz > .86f ? Kurvenzeichen.ROT : GOLD);
            // Strafe und Schaden nur, wenn es welche gibt
            if (f.strafe > 0 || f.kontakte > 0) { Tafel(new(40, 986, 340, 56)); Schrift(new(64, 986, 310, 56), $"+{f.strafe:0} s Strafe · Schaden {f.schaden:0} %", 20, HELL, links, false); }
            if (phase != Phase.Ergebnis) Ansagetafel();
            if (phase == Phase.Countdown && !pause) { int n = Mathf.CeilToInt(start); Schrift(new(B / 2 - 200, 330, 400, 220), n.ToString(), 170, n == 1 ? GRUEN : GOLD, mitte); }
            if (textZeit > 0) { var c = textFarbe; c.a = Mathf.Clamp01(textZeit * 3); Schrift(new(B / 2 - 600, 262, 1200, 60), text, 38, c, mitte); if (textZeit2 > 0 && text2 != "") Schrift(new(B / 2 - 600, 312, 1200, 46), text2, 30, c, mitte); }
            if (!wertbar && phase != Phase.Ergebnis) Schrift(new(40, 168, 500, 26), fortgesetzt ? "Nach dem Neuladen fortgesetzt, zählt nicht als Bestzeit" : "Training: Fahrwerte geändert, zählt nicht als Bestzeit", 16, MATT, links, false);
            if (hilfe > 0 && !pause) { float a = Mathf.Clamp01(hilfe); Kasten(new(B / 2 - 520, 962, 1000, 80), new(.05f, .085f, .14f, .62f * a)); Schrift(new(B / 2 - 520, 966, 1000, 36), "W Gas · S Bremse · A/D lenken · Leertaste Handbremse", 22, new(.97f, .97f, .95f, a), mitte); Schrift(new(B / 2 - 520, 1000, 1000, 36), "C Kamera · R zurücksetzen (+3 s) · N Neustart · F2 Regler · Esc Pause", 19, new(.97f, .97f, .95f, .75f * a), mitte, false); }
        }

        /// Kurvenansage des Beifahrers: Zeichen, Text, Entfernung und ob gebremst werden muss. Bleibt immer sichtbar, auch ohne Stimme
        void Ansagetafel()
        {
            float w = 430, x = B / 2 - w / 2; if (zeigt == null) { Tafel(new(x + 90, 34, 250, 76)); Schrift(new(x + 90, 34, 250, 76), $"Ziel in {Mathf.Max(0, Mathf.Ceil((T.Ziel - f.s) / 10) * 10):0} m", 26, HELL, mitte); return; }
            var k = zeigt; float d = Mathf.Max(0, k.s - f.s); var farbe = Kurvenzeichen.Farbe(k); float soll = plan.Bei(k.s + k.laenge * .5f); bool bremsen = f.Tempo > plan.Bei(f.s + f.Tempo * .4f) + 2.5f; Kasten(new(x, 34, w, 140), TAFEL); Kasten(new(x, 34, w, 5), bremsen ? Kurvenzeichen.ROT : farbe);
            GUI.color = farbe; GUI.DrawTexture(new(x + 12, 46, 120, 120), Kurvenzeichen.Hol(k)); GUI.color = Color.white; Schrift(new(x + 142, 46, 280, 46), (k.kehre ? "Kehre " : "") + (k.richtung < 0 ? "Links" : "Rechts") + (k.kehre ? "" : " " + k.grad), 36, HELL, links);
            string zusatz = (k.ueberKuppe ? "über Kuppe  " : "") + (k.laenge > 95 ? "lang  " : "") + (k.wird != "" ? "wird " + k.wird : ""); Schrift(new(x + 142, 90, 280, 32), zusatz, 21, GOLD, links); Schrift(new(x + 142, 122, 280, 40), d < 5 ? "Jetzt" : $"{Mathf.Ceil(d / 10) * 10:0} m" + (bremsen ? " · Bremsen" : $" · ca. {soll * 3.6f:0} km/h"), 23, bremsen ? ORANGE : MATT, links);
            if (danach != null && danach.s - k.Ende < 90) { Kasten(new(x + w + 8, 34, 92, 92), new(.05f, .085f, .14f, .62f)); var c = Kurvenzeichen.Farbe(danach); c.a = .85f; GUI.color = c; GUI.DrawTexture(new(x + w + 16, 40, 76, 76), Kurvenzeichen.Hol(danach)); GUI.color = Color.white; } if (sprungNah) { Kasten(new(x, 180, w, 44), new(.05f, .085f, .14f, .8f)); Schrift(new(x, 180, w, 44), "Achtung, Sprung", 24, ORANGE, mitte); }
        }

        // ---------- Menü ----------
        void MenueTasten(float dt)
        {
            menueUhr += dt; if (menueUhr < .15f || regler) return; if (Taste(x => x.rightArrowKey.wasPressedThisFrame || x.dKey.wasPressedThisFrame) || Pad(x => x.dpad.right.wasPressedThisFrame)) wahl = (wahl + 1) % 3; if (Taste(x => x.leftArrowKey.wasPressedThisFrame || x.aKey.wasPressedThisFrame) || Pad(x => x.dpad.left.wasPressedThisFrame)) wahl = (wahl + 2) % 3;
            if (Taste(x => x.upArrowKey.wasPressedThisFrame || x.wKey.wasPressedThisFrame) || Pad(x => x.dpad.up.wasPressedThisFrame)) Stufe(stufe + 1); if (Taste(x => x.downArrowKey.wasPressedThisFrame || x.sKey.wasPressedThisFrame) || Pad(x => x.dpad.down.wasPressedThisFrame)) Stufe(stufe - 1);
            if (Taste(x => x.enterKey.wasPressedThisFrame || x.numpadEnterKey.wasPressedThisFrame || x.spaceKey.wasPressedThisFrame) || Pad(x => x.buttonSouth.wasPressedThisFrame)) Wechsle(wahl, true);
        }
        void Stufe(int n) { stufe = Mathf.Clamp(n, 0, 2); PlayerPrefs.SetInt("pass17-stufe", stufe); }
        /// Im Menü fährt die Kamera langsam um den Wagen am Start
        void MenueBild(float dt)
        {
            Uebernimm(ref bild, nun); f.drehzahl = Fahrwerk.LEERLAUF; if (wagen) wagen.Zeige(bild, false, dt); Toene(); klang.innen = 0; float w = nun.haltung.eulerAngles.y + 205 + Mathf.Sin(uhr * .09f) * 34; var o = nun.ort + Quaternion.Euler(0, w, 0) * new Vector3(0, 0, -6.4f) + Vector3.up * 1.55f; float boden = T.Hoch(o.x, o.z) + .5f; if (o.y < boden) o.y = boden;
            kamera.transform.SetPositionAndRotation(o, Quaternion.LookRotation(nun.ort + Vector3.up * 1.15f - o)); kamera.fieldOfView = 46; kamera.nearClipPlane = .15f;
        }
        /// Gezeichnet statt geschrieben: Nicht jede Schrift hat ein Sternzeichen
        void Sterne(float x, float y, float g, int n) { for (int i = 0; i < 3; i++) { GUI.color = i < n ? GOLD : new Color(1, 1, 1, .20f); GUI.DrawTexture(new(x + i * g * 1.12f, y, g, g), Kurvenzeichen.Stern()); } GUI.color = Color.white; }
        void MenueZeigen()
        {
            Kasten(new(0, 0, B, 1080), new(.02f, .04f, .08f, .30f)); Schrift(new(90, 70, 900, 40), "WERTUNGSPRÜFUNGEN  /  ZEITFAHREN", 22, GOLD, links); Schrift(new(84, 104, 1200, 130), "PASS 17", 118, HELL, links); float w = Mathf.Min(520, (B - 240) / 3), y = 610;
            for (int i = 0; i < 3; i++)
            {
                var r = new Rect(90 + i * (w + 30), y, w, 290); bool an = i == wahl; Kasten(r, new Color(TAFEL.r, TAFEL.g, TAFEL.b, an ? .94f : .74f)); Kasten(new(r.x, r.y, r.width, an ? 7 : 3), an ? GOLD : new Color(1, 1, 1, .3f)); Schrift(new(r.x + 24, r.y + 20, w - 48, 28), $"WP {i + 1}  ·  {Wertung.ORTE[i]}", 18, GOLD, links); Schrift(new(r.x + 24, r.y + 50, w - 48, 54), Wertung.PRUEFUNGEN[i], 40, HELL, links);
                links.wordWrap = true; Schrift(new(r.x + 24, r.y + 106, w - 48, 80), Wertung.TEXTE[i], 20, MATT, links, false); links.wordWrap = false; float bz = PlayerPrefs.GetFloat("pass17-" + i + "-best", -1); Schrift(new(r.x + 24, r.y + 198, w - 48, 30), bz > 0 ? "Bestzeit " + Wertung.Uhr(bz) : "Noch nicht gefahren", 21, HELL, links, false); Sterne(r.x + 24, r.y + 236, 34, PlayerPrefs.GetInt("pass17-" + i + "-sterne", 0));
                // Die Regler-Tafel liegt über der dritten Karte: Solange sie offen ist, gehört der Klick ihr
                if (!regler && GUI.Button(r, GUIContent.none, GUIStyle.none)) { if (an) Wechsle(i, true); wahl = i; }
            }
            for (int i = 0; i < 3; i++) if (Knopf(new(90 + i * 170, 930, 160, 58), Wertung.STUFEN[i], i == stufe)) Stufe(i); if (Knopf(new(630, 930, 340, 58), "Prüfung starten", true)) Wechsle(wahl, true); if (Knopf(new(990, 930, 170, 58), "Regler (F2)")) regler = !regler; if (Knopf(new(1180, 930, 170, 58), "Beenden")) Application.Quit();
            Schrift(new(90, 1004, 1400, 34), "Pfeile wählen · Enter startet · W/S oder Trigger Gas und Bremse · A/D oder Stick lenken · Leertaste oder A Handbremse · C Kamera · R zurücksetzen", 19, MATT, links, false);
        }

        static readonly string[] PAUSE = { "Weiter", "Neustart", "Regler (F2)", "Zum Menü", "Beenden" };
        int knopf;
        void PauseTasten()
        {
            if (Taste(x => x.downArrowKey.wasPressedThisFrame || x.sKey.wasPressedThisFrame) || Pad(x => x.dpad.down.wasPressedThisFrame)) knopf = (knopf + 1) % PAUSE.Length;
            if (Taste(x => x.upArrowKey.wasPressedThisFrame || x.wKey.wasPressedThisFrame) || Pad(x => x.dpad.up.wasPressedThisFrame)) knopf = (knopf + PAUSE.Length - 1) % PAUSE.Length;
            bool ja = Taste(x => x.enterKey.wasPressedThisFrame || x.numpadEnterKey.wasPressedThisFrame || x.spaceKey.wasPressedThisFrame) || Pad(x => x.buttonSouth.wasPressedThisFrame);
            if (ja) PauseTat(knopf);
        }
        void PauseTat(int i)
        {
            if (i == 0) pause = false;
            else if (i == 1) Los(3);
            else if (i == 2) regler = !regler;
            else if (i == 3) Menue();
            else Application.Quit();
        }
        void PauseZeigen()
        {
            Kasten(new(0, 0, B, 1080), new(.02f, .04f, .08f, .62f));
            Schrift(new(B / 2 - 400, 300, 800, 110), "Pause", 84, HELL, mitte);
            for (int i = 0; i < PAUSE.Length; i++) if (Knopf(new(B / 2 - 180, 440 + i * 76, 360, 62), PAUSE[i], i == knopf)) PauseTat(i);
        }

        void ErgebnisTasten()
        {
            if (imZielSeit < 1.4f) return; if (Taste(x => x.nKey.wasPressedThisFrame || x.rKey.wasPressedThisFrame) || Pad(x => x.buttonWest.wasPressedThisFrame)) Los(3); else if (Taste(x => x.escapeKey.wasPressedThisFrame) || Pad(x => x.buttonEast.wasPressedThisFrame)) Menue(); else if (Taste(x => x.enterKey.wasPressedThisFrame) || Pad(x => x.buttonSouth.wasPressedThisFrame)) { if (variante < 2) Wechsle(variante + 1, true); else Menue(); }
        }
        void ErgebnisZeigen()
        {
            float x = B / 2 - 380; Kasten(new(0, 0, B, 1080), new(.02f, .04f, .08f, .45f)); Tafel(new(x, 170, 760, 740)); Schrift(new(x + 40, 196, 680, 30), $"{T.name.ToUpperInvariant()}  ·  {Wertung.STUFEN[stufe].ToUpperInvariant()}", 21, GOLD, links); Schrift(new(x + 36, 226, 700, 110), Wertung.Uhr(f.Gesamtzeit), 92, HELL, links); Sterne(x + 510, 250, 62, ergebnis.sterne);
            string bz = !wertbar ? "Training, zählt nicht" : rekord ? $"Neue Bestzeit! {Wertung.Abstand(f.Gesamtzeit - altBest)} s" : altBest < 0 ? "Erste Bestzeit" : $"{Wertung.Uhr(bestzeit)} ({Wertung.Abstand(f.Gesamtzeit - bestzeit)} s)"; float soll = Wertung.Sollzeit(T, stufe);
            var z = new (string, string, Color)[] { ("Bestzeit", bz, rekord ? GRUEN : HELL), ("Sollzeit", Wertung.Uhr(soll) + (ergebnis.zeitziel ? " geschafft" : " verpasst"), ergebnis.zeitziel ? GRUEN : ORANGE), ("Sektor 1 / 2", f.zwischen.Count > 1 ? Wertung.Uhr(f.zwischen[0]) + " / " + Wertung.Uhr(f.zwischen[1]) : "–", HELL), ("Kontakte", f.kontakte.ToString(), f.kontakte > 1 ? ORANGE : HELL), ("Strafe", $"+{f.strafe:0} s", f.strafe > 0 ? ORANGE : HELL), ("Punkte", ergebnis.punkte.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', '.'), GOLD) };
            for (int i = 0; i < z.Length; i++) { float y = 356 + i * 58; Kasten(new(x + 40, y + 54, 680, 1), new(1, 1, 1, .14f)); Schrift(new(x + 40, y, 300, 54), z[i].Item1, 24, MATT, links, false); Schrift(new(x + 240, y, 480, 54), z[i].Item2, 26, z[i].Item3, rechts); }
            string hin = ergebnis.sterne == 3 ? "Drei Sterne. Sauber." : !ergebnis.zeitziel ? "Für drei Sterne: unter der Sollzeit bleiben, höchstens ein Kontakt." : "Für drei Sterne: höchstens ein Kontakt."; Schrift(new(x + 40, 712, 680, 40), hin, 20, MATT, links, false);
            if (Knopf(new(x + 40, 780, 210, 64), "Nochmal (N)")) Los(3); if (variante < 2 && Knopf(new(x + 270, 780, 250, 64), "Nächste (Enter)", true)) Wechsle(variante + 1, true); if (Knopf(new(x + 540, 780, 180, 64), "Menü (Esc)")) Menue();
        }

        void Regeln()
        {
            var r0 = new Rect(B - 480, 60, 440, 130 + REGLER.Length * 66); Kasten(r0, new(.05f, .085f, .14f, .95f)); Schrift(new(r0.x + 24, r0.y + 12, 390, 40), "Regler (F2 schließt)", 24, GOLD, links); var std = new WagenWerte();
            for (int i = 0; i < REGLER.Length; i++)
            {
                var r = REGLER[i]; float y = r0.y + 60 + i * 66, w = r.hol(werte), n = w; string zahl = r.schalter ? w > .5f ? "an" : "aus" : (w * r.faktor).ToString(r.max * r.faktor > 40 ? "0" : "0.0") + " " + r.einheit; Schrift(new(r0.x + 24, y, 390, 30), r.name + ": " + zahl, 20, Mathf.Approximately(w, r.hol(std)) ? MATT : HELL, links, false);
                if (r.schalter) { if (Knopf(new(r0.x + 24, y + 32, 150, 30), w > .5f ? "Ausschalten" : "Einschalten")) n = w > .5f ? 0 : 1; } else n = GUI.HorizontalSlider(new(r0.x + 24, y + 36, 390, 20), w, r.min, r.max); if (n == w) continue; r.setz(werte, n); PlayerPrefs.SetFloat("pass17-r-" + r.key, n); if (!werte.Wertung) wertbar = false;
            }
            if (Knopf(new(r0.x + 24, r0.yMax - 58, 390, 44), "Standard")) foreach (var r in REGLER) { r.setz(werte, r.hol(std)); PlayerPrefs.DeleteKey("pass17-r-" + r.key); }
        }
    }
}
