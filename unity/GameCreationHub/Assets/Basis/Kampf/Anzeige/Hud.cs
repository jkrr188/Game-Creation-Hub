using UnityEngine;
using static Kampf.Zeichner;

namespace Kampf
{
    /// Anzeige im Spiel: knapp, an den Rändern, Schrift Aileron. Maße in Einheiten von 1080 Höhe
    public static class Hud
    {
        const float RAND = 52;

        public static void Zeichne(HudDaten d)
        {
            float mx = B / 2, my = H / 2;
            // Nach einem Tod wird der Rand dunkel. Unter dem Rot, denn das warnt vor dem eigenen Tod
            if (d.schatten > 0) Form("rand", new Rect(0, 0, B, H), Color.black.Mit(.92f * Mathf.Clamp01(d.schatten)));
            float not = Mathf.Clamp01((.38f - d.leben01) / .38f);
            if (not > 0) Form("rand", new Rect(0, 0, B, H), new Color(.55f, .03f, .02f, .85f * not));
            // Dunkler Verlauf oben, sonst gehen Kompass und Ziele im hellen Himmel unter
            float oben = 130 + 230 * d.bannerDa;
            Form("unten", new Rect(0, 0, B, oben), Color.black.Mit(.55f + .1f * d.bannerDa), 180);
            Fadenkreuz(d, mx, my);
            Wunden(d, mx, my);
            foreach (var m in d.marken) Marke(m);
            Kompass(d, mx);
            Ziele(d);
            Waffe(d);
            Koerper(d);
            Texte(d, mx);
        }

        static readonly (int, int)[] SEITEN = { (1, 0), (-1, 0), (0, 1), (0, -1) };
        static readonly int[] ECKEN = { 45, 135, 225, 315 };
        static void Fadenkreuz(HudDaten d, float mx, float my)
        {
            float a = d.fadenkreuz ? 1 - Mathf.Clamp01(d.zielen01 * 2.2f) : 0;
            if (a > 0)
            {
                float l = 5 + Mathf.Min(90, d.streuung);
                foreach (var (x, y) in SEITEN)
                {
                    float w = x != 0 ? 11 : 2, h = x != 0 ? 2 : 11;
                    var r = new Rect(mx + x * (l + 5.5f) - w / 2, my + y * (l + 5.5f) - h / 2, w, h);
                    Flaeche(new Rect(r.x - 1, r.y - 1, r.width + 2, r.height + 2), Color.black.Mit(.35f * a));
                    Flaeche(r, Papier.Mit(.95f * a));
                }
                Flaeche(new Rect(mx - 1.5f, my - 1.5f, 3, 3), Papier.Mit(.8f * a));
            }
            if (d.trefferDa <= 0 || d.stumm) return;
            var c = d.trefferArt switch { 2 => Rot, 1 => Signal, _ => Papier };
            float t = Mathf.Clamp01(d.trefferDa * 2), weg = 13 + (d.trefferArt > 0 ? 3 : 0) + (1 - t) * 3;
            foreach (int g in ECKEN)
            {
                float w = g * Mathf.Deg2Rad;
                var m = new Vector2(mx + Mathf.Cos(w) * weg, my + Mathf.Sin(w) * weg);
                Strich(m, 11, 4, g, Color.black.Mit(.35f * t));
                Strich(m, 10, d.trefferArt == 2 ? 3 : 2, g, c.Mit(t));
            }
        }

        static void Wunden(HudDaten d, float mx, float my)
        {
            foreach (var w in d.wunden) Form("bogen", new Rect(mx - 190, my - 190, 380, 380), Rot.Mit(Mathf.Clamp01(w.da * 1.6f)), w.winkel);
        }

        static void Marke(HudDaten.Marke m)
        {
            var c = m.gegner ? Rot : Signal;
            // In Blickmitte zurückhaltend, damit die Marke nie das Ziel verdeckt
            float a = Mathf.Lerp(.95f, .35f, m.blickNaehe) * (1 - m.zielen01 * Mathf.Clamp01(m.blickNaehe * 2.2f) * .92f);
            if (m.rand)
            {
                Form("dreieck", new Rect(m.ort.x - 11, m.ort.y - 11, 22, 22), c.Mit(a), m.winkel);
                return;
            }
            float g = m.gegner ? 13 : 18;
            Form("raute", new Rect(m.ort.x - g / 2 - 1, m.ort.y - g / 2, g + 2, g + 2), Color.black.Mit(.4f * a));
            Form(m.gegner ? "raute-voll" : "raute", new Rect(m.ort.x - g / 2, m.ort.y - g / 2, g, g), c.Mit(a));
            if (m.gegner) return;
            // Dunkle Schilder: Vor hellem Himmel wäre die Schrift sonst nicht zu lesen
            string weit = Mathf.RoundToInt(m.meter) + " m";
            float bT = Breite(m.text, 18, Schnitt.Halbfett) + 16, bM = Breite(weit, 18) + 14;
            if (!string.IsNullOrEmpty(m.text)) Flaeche(new Rect(m.ort.x - bT / 2, m.ort.y - 39, bT, 25), Color.black.Mit(.5f * a));
            Flaeche(new Rect(m.ort.x - bM / 2, m.ort.y + 13, bM, 24), Color.black.Mit(.45f * a));
            Text(m.ort.x, m.ort.y - 26, m.text, 18, Papier.Mit(a), Schnitt.Halbfett, Rand.Mitte, true);
            Text(m.ort.x, m.ort.y + 25, weit, 18, Papier.Mit(.85f * a), Schnitt.Normal, Rand.Mitte, true);
        }

        static readonly string[] HIMMEL = { "N", "NO", "O", "SO", "S", "SW", "W", "NW" };
        static void Kompass(HudDaten d, float mx)
        {
            const float Y = 46, GRAD = 3.4f, HALB = 92;
            float Weg(float r) => Mathf.DeltaAngle(d.blick, r);
            float Da(float w) => Mathf.Clamp01((HALB - Mathf.Abs(w)) / 34);
            for (int g = 0; g < 360; g += 15)
            {
                float w = Weg(g), a = Da(w);
                if (a <= 0) continue;
                float x = mx + w * GRAD;
                if (g % 45 == 0) Text(x, Y, HIMMEL[g / 45], g % 90 == 0 ? 20 : 16, Papier.Mit(a * (g % 90 == 0 ? .95f : .7f)), Schnitt.Halbfett, Rand.Mitte, true);
                else Flaeche(new Rect(x - .75f, Y - 4, 1.5f, 8), Papier.Mit(.55f * a));
            }
            foreach (var (r, gegner) in d.kompass)
            {
                float w = Mathf.Clamp(Weg(r), -HALB + 6, HALB - 6);
                Form("dreieck", new Rect(mx + w * GRAD - 7, Y + 15, 14, 14), gegner ? Rot : Signal);
            }
            if (d.uhr >= 0) Text(mx, Y + 58, Ergebnis.Uhr(Mathf.Ceil(d.uhr)), 36, !d.uhrRuhig && d.uhr < 30 ? Rot : Papier, Schnitt.Fett, Rand.Mitte, true);
        }

        static void Ziele(HudDaten d)
        {
            float y = 46;
            foreach (var z in d.ziele)
            {
                bool vorbei = z.fertig || z.verpasst;
                float g = vorbei ? 18 : 23;
                if (z.fertig) Form("haken", new Rect(RAND, y - 8, 16, 16), Papier.Mit(.6f));
                else Form(z.neben ? "raute" : "raute-voll", new Rect(RAND, y - 8, 16, 16), (z.verpasst ? Papier : Signal).Mit(z.verpasst ? .4f : 1));
                Text(RAND + 28, y, z.text, g, Papier.Mit(vorbei ? .6f : 1), vorbei ? Schnitt.Normal : Schnitt.Halbfett, Rand.Links, true);
                if (!vorbei && !string.IsNullOrEmpty(z.zahl)) Text(RAND + 28 + Breite(z.text, g, Schnitt.Halbfett) + 14, y, z.zahl, g, Signal, Schnitt.Halbfett, Rand.Links, true);
                y += vorbei ? 30 : 36;
            }
            if (d.meldungDa > 0) Text(B - RAND, 46, d.meldung, 20, Papier.Mit(d.meldungDa), Schnitt.Halbfett, Rand.Rechts, true);
        }

        static void Waffe(HudDaten d)
        {
            if (string.IsNullOrEmpty(d.waffe)) return;
            float x = B - RAND, y = H - RAND;
            bool leer = d.magazin <= Mathf.Max(1, d.magazinVoll / 5);
            string rest = d.reserve.ToString();
            float bR = Breite(rest, 28);
            Text(x, y - 46, rest, 28, Papier.Mit(.75f), Schnitt.Normal, Rand.Rechts, true);
            Text(x - bR - 14, y - 56, d.magazin.ToString(), 66, leer ? Rot : Papier, Schnitt.Fett, Rand.Rechts, true);
            // Patronen im Magazin: Man sieht aus dem Augenwinkel, wie viel noch da ist
            float breit = 236, luecke = d.magazinVoll > 45 ? 1 : 2, p = breit / Mathf.Max(1, d.magazinVoll);
            for (int i = 0; i < d.magazinVoll; i++)
                Flaeche(new Rect(x - (i + 1) * p + luecke, y - 14, Mathf.Max(1, p - luecke), 12), i < d.magazin ? (leer ? Rot : Papier).Mit(.95f) : Papier.Mit(.22f));
            float yw = y - 112, bM = Breite(d.modus, 19);
            Text(x, yw, d.modus, 19, Papier.Mit(.7f), Schnitt.Normal, Rand.Rechts, true);
            Text(x - bM - 12, yw, d.waffe, 19, Papier, Schnitt.Halbfett, Rand.Rechts, true);
            if (d.granaten <= 0) return;
            string n = d.granaten.ToString();
            Text(x, yw - 30, n, 19, Papier, Schnitt.Halbfett, Rand.Rechts, true);
            Text(x - Breite(n, 19, Schnitt.Halbfett) - 10, yw - 30, d.granaten == 1 ? "Granate" : "Granaten", 19, Papier.Mit(.7f), Schnitt.Normal, Rand.Rechts, true);
        }

        static void Koerper(HudDaten d)
        {
            float y = H - RAND;
            float a = Mathf.Max(d.lebenZeigen, .35f);
            var c = d.leben01 < .3f ? Rot : Papier;
            Text(RAND, y - 36, Mathf.CeilToInt(d.leben01 * 100).ToString(), 40, c.Mit(a), Schnitt.Fett, Rand.Links, true);
            Balken(new Rect(RAND, y - 8, 230, 6), d.leben01, c.Mit(a));
            if (d.ausdauer01 < .985f) Flaeche(new Rect(RAND, y + 4, 230 * d.ausdauer01, 2), (d.ausdauer01 < .15f ? Rot : Papier).Mit(.8f));
        }
        static void Balken(Rect r, float v, Color c)
        {
            Flaeche(new Rect(r.x - 1, r.y - 1, r.width + 2, r.height + 2), Color.black.Mit(.4f * c.a));
            Flaeche(new Rect(r.x, r.y, r.width * Mathf.Clamp01(v), r.height), c);
        }

        static void Texte(HudDaten d, float mx)
        {
            if (d.bannerDa > 0)
            {
                Text(mx, 172, d.bannerTitel, 40, Papier.Mit(d.bannerDa), Schnitt.Fett, Rand.Mitte, true);
                Text(mx, 214, d.bannerText, 23, Papier.Mit(.95f * d.bannerDa), Schnitt.Halbfett, Rand.Mitte, true);
            }
            if (d.balken >= 0)
            {
                Text(mx, H * .62f, d.balkenText, 20, Papier, Schnitt.Halbfett, Rand.Mitte, true);
                Balken(new Rect(mx - 130, H * .62f + 22, 260, 6), d.balken, Signal);
            }
            else if (!string.IsNullOrEmpty(d.benutzen)) Taste(mx, H * .62f, "E", d.benutzen);
            else if (d.hinweisDa > 0 && !Ruht(d)) Tipp(mx, H * .70f, d.hinweis, d.hinweisDa);
            if (Ruht(d)) Nachruf(mx, d);
            Untertitel(mx, H - 178, d.funkWer, d.funkText, d.funkDa);
            if (d.rufDa > 0 && !string.IsNullOrEmpty(d.ruf))
            {
                if (d.stumm) { float b = Breite(d.ruf, 20, Schnitt.Normal); Flaeche(new Rect(mx - b / 2 - 14, H - 121, b + 28, 34), Nacht.Mit(.5f * d.rufDa)); }
                Text(mx, H - 104, d.ruf, 20, Papier.Mit(.85f * d.rufDa), Schnitt.Normal, Rand.Mitte, true);
            }
        }
        static bool Ruht(HudDaten d) => d.nachrufDa > 0 && !string.IsNullOrEmpty(d.nachrufName);
        /// Wer hier liegt: zwei ruhige Zeilen zwischen Taste/Balken und Untertitel. Ein dreizeiliger Funkspruch schiebt sie nach oben
        static void Nachruf(float mx, HudDaten d)
        {
            float a = Mathf.Clamp01(d.nachrufDa), y = H * .73f + 16;
            if (d.funkDa > 0 && !string.IsNullOrEmpty(d.funkText)) y = Mathf.Min(y, H - 178 - Funkhoehe(d.funkText, out _) - 10 - 36);
            float b = Mathf.Max(Breite(d.nachrufName, 24, Schnitt.Halbfett), Breite(d.nachrufText, 20, Schnitt.Normal));
            Flaeche(new Rect(mx - b / 2 - 22, y - 54, b + 44, 76), Nacht.Mit(.45f * a)); // über Ärmel und hellem Boden sonst nicht zu lesen
            Text(mx, y - 31, d.nachrufName, 24, Papier.Mit(a), Schnitt.Halbfett, Rand.Mitte, true);
            Text(mx, y, d.nachrufText, 20, Papier.Mit(.85f * a), Schnitt.Normal, Rand.Mitte, true);
        }
        static void Taste(float mx, float y, string taste, string text)
        {
            float b = Breite(text, 22, Schnitt.Halbfett), x = mx - (b + 46) / 2;
            Flaeche(new Rect(x, y - 17, 34, 34), Papier);
            Text(x + 17, y, taste, 21, Nacht, Schnitt.Fett, Rand.Mitte);
            Text(x + 46, y, text, 22, Papier, Schnitt.Halbfett, Rand.Links, true);
        }
        static void Tipp(float mx, float y, string text, float a)
        {
            float b = Breite(text, 21, Schnitt.Halbfett);
            Flaeche(new Rect(mx - b / 2 - 18, y - 21, b + 36, 42), Nacht.Mit(.72f * a));
            Text(mx, y, text, 21, Papier.Mit(a), Schnitt.Halbfett, Rand.Mitte);
        }
        const float FUNK = 25;
        /// Höhe des Textes im Untertitel, b = seine Breite
        static float Funkhoehe(string text, out float b)
        {
            const float MAX = 860;
            float ganz = Breite(text, FUNK);
            b = Mathf.Min(MAX, ganz + 6);
            return b < MAX ? 34 : 34 * Mathf.Ceil(ganz / (MAX * .94f));
        }
        /// Funkspruch als Untertitel: Name in der Akzentfarbe, Text auf dunklem Grund, höchstens drei Zeilen
        static void Untertitel(float mx, float unten, string wer, string text, float a)
        {
            if (a <= 0 || string.IsNullOrEmpty(text)) return;
            const float G = FUNK;
            float name = Breite(wer, G, Schnitt.Halbfett) + 18, h = Funkhoehe(text, out float b);
            float x = mx - (name + b) / 2;
            Flaeche(new Rect(x - 20, unten - h - 10, name + b + 40, h + 20), Nacht.Mit(.66f * a));
            Text(x, unten - h + 17, wer, G, Signal.Mit(a), Schnitt.Halbfett);
            Absatz(x + name, unten - h + 2, b, text, G, Papier.Mit(a));
        }
    }
}
