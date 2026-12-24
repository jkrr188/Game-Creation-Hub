using Kampf;
using UnityEngine;
using static Kampf.Zeichner;

namespace Rausch
{
    /// Zeichnet die Combo rechts neben der Bildmitte: große Zahl mit Schlag, ablaufender Balken, Punkte der Kette.
    /// Dazu ein kurzes Aufblitzen am Bildrand. Alle Zeiten in Sekunden, gerechnet in Tick
    public class ComboAnzeige
    {
        static readonly Color ORANGE = new(1, .56f, .16f), PINK = new(1, .24f, .58f), GRUEN = new(.42f, .95f, .62f);
        readonly Combo combo;
        float seitSchlag = 9, seitEnde = 9, seitHeilung = 9, seitWort = 9;
        int letzteStufe, letztePunkte, letzteKette;
        string wort;

        public ComboAnzeige(Combo c)
        {
            combo = c;
            c.Getroffen += s =>
            {
                seitSchlag = 0;
                letzteStufe = s.stufe;
                letztePunkte = s.punkte;
                if (s.heilt) seitHeilung = 0;
                string neu = s.stufe switch { 5 => "Im Rausch", 8 => "Nicht zu stoppen", Combo.HOECHSTENS => "Voller Rausch", _ => null };
                if (neu == null || neu == wort && seitWort < 8) return;
                wort = neu;
                seitWort = 0;
            };
            c.Vorbei += stufe => { seitEnde = 0; letzteStufe = stufe; letzteKette = c.Kette; };
        }

        public void Tick(float dt)
        {
            seitSchlag += dt;
            seitEnde += dt;
            seitHeilung += dt;
            seitWort += dt;
        }

        /// 1 im Moment des Abschusses, nach einer Viertelsekunde 0 (auch für das Bild-Volumen)
        public float Blitz => letzteStufe >= 2 ? Mathf.Clamp01(1 - seitSchlag / .26f) : 0;

        public static Color Farbe(int stufe) =>
            stufe < 5 ? Color.Lerp(Signal, ORANGE, Mathf.Clamp01((stufe - 2) / 3f)) : Color.Lerp(ORANGE, PINK, Mathf.Clamp01((stufe - 5) / 3f));

        /// wucht = Regler: 0 ohne Aufblitzen, 1 wie gedacht
        public void Zeichne(float wucht = 1)
        {
            var bild = new Rect(0, 0, B, H);
            var farbe = Farbe(letzteStufe);
            float blitz = Blitz * Blitz;
            if (blitz > 0) Form("saum", bild, farbe.Mit(Mathf.Min(1, blitz * wucht * (.06f + .18f * combo.Hitze))));
            if (seitHeilung < .7f) Form("saum", bild, GRUEN.Mit(.06f * (1 - seitHeilung / .7f)));
            float x = B - 52, y = H * .40f;
            if (combo.Stufe >= 2) Laufend(x, y, farbe);
            else if (seitEnde < 1.1f) Gerissen(x, y);
            if (seitHeilung < 1.2f)
            {
                float a = Mathf.Clamp01((1.2f - seitHeilung) * 2.5f);
                Text(52, H - 142 - 26 * Aus(seitHeilung / .5f), $"+{Combo.HEILUNG:0} Leben", 26, GRUEN.Mit(a), Schnitt.Fett, Rand.Links, true);
            }
            if (wort != null && seitWort < 1.5f)
            {
                float da = Mathf.Clamp01(seitWort * 9), a = Mathf.Min(da, Mathf.Clamp01((1.5f - seitWort) * 3));
                float groesse = Mathf.Lerp(104, 62, Aus(da)), breit = Breite(wort, groesse, Schnitt.Fett);
                // Dunkles Schild und helle Schrift: vor pinken Neonkanten sonst nicht zu lesen
                Flaeche(new Rect(B / 2 - breit / 2 - 28, H * .30f - groesse * .62f, breit + 56, groesse * 1.24f), Nacht.Mit(.72f * a));
                Flaeche(new Rect(B / 2 - breit / 2 - 28, H * .30f + groesse * .62f - 4, breit + 56, 4), farbe.Mit(a));
                Text(B / 2, H * .30f, wort, groesse, Color.Lerp(farbe, Color.white, .55f).Mit(a), Schnitt.Fett, Rand.Mitte);
            }
        }

        void Laufend(float x, float y, Color farbe)
        {
            // Die Zahl springt groß herein und zittert, je heißer desto stärker
            float schlag = Mathf.Clamp01(1 - seitSchlag / .22f), hitze = combo.Hitze;
            float g = (104 + 40 * hitze) * (1 + (.45f + .35f * hitze) * schlag * schlag);
            float z = seitSchlag < .3f ? (1 - seitSchlag / .3f) * (3 + 7 * hitze) : 0;
            float zx = Mathf.Sin(seitSchlag * 95) * z, zy = Mathf.Cos(seitSchlag * 78) * z;
            bool knapp = combo.Rest < 1.5f && combo.Rest % .3f < .13f; // kurz vor Schluss blinkt sie
            var c = knapp ? Papier : Color.Lerp(farbe, Color.white, schlag * .8f);
            Text(x + zx, y + zy, "×" + combo.Stufe, g, c, Schnitt.Fett, Rand.Rechts, true);
            float unten = y + 74;
            const float BREIT = 260;
            var r = new Rect(x - BREIT, unten, BREIT, 10);
            Flaeche(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), Color.black.Mit(.45f));
            float w = BREIT * Mathf.Clamp01(combo.Rest01);
            Flaeche(new Rect(r.xMax - w, r.y, w, r.height), Color.Lerp(farbe, Color.white, schlag));
            Text(x, unten + 32, Ergebnis.Tausend(combo.Kette), 26, Papier, Schnitt.Halbfett, Rand.Rechts, true);
            if (seitSchlag < .9f)
            {   // der letzte Abschuss steigt neben der Zahl auf
                float t = seitSchlag / .9f;
                float neben = Breite("×" + combo.Stufe, g, Schnitt.Fett) + 26;
                Text(x - neben, y + 18 - 44 * Aus(t), "+" + letztePunkte, 32, farbe.Mit(1 - t * t), Schnitt.Fett, Rand.Rechts, true);
            }
        }
        void Gerissen(float x, float y)
        {
            float t = seitEnde / 1.1f, a = 1 - t * t;
            Text(x, y + 30 * t * t, "×" + letzteStufe, 96, Papier.Mit(.45f * a), Schnitt.Fett, Rand.Rechts, true);
            Text(x, y + 106, "+" + Ergebnis.Tausend(letzteKette), 28, Papier.Mit(a), Schnitt.Halbfett, Rand.Rechts, true);
        }
        static float Aus(float t) { t = 1 - Mathf.Clamp01(t); return 1 - t * t * t; }
    }
}
