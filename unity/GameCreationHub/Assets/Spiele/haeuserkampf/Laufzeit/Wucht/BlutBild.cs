using System;
using UnityEngine;

/// Rechnet die Blutbilder: Farbe mit Deckung und Wölbung je Variante. Nur Zahlen, läuft neben dem Spiel in einem eigenen Faden.
/// Zeile 0 ist unten; „oben“ im Bild ist oben am Aufkleber. Gerichtete Arten (Wurf, Schleif) laufen nach oben, Lauf rinnt von oben herab
public class BlutBild
{
    public enum Art { Kern, Fein, Wurf, Tropfen, Lache, Schleif, Lauf }
    public static readonly int[] VARIANTEN = { 3, 2, 2, 3, 3, 2, 2 };

    /// So viel der Bildbreite füllt eine Lache
    public const float FUELLUNG = .56f;

    public readonly Art art;
    public readonly int nr, g;
    public readonly Color32[] farbe, normal;
    readonly float[] deck, dick;
    readonly System.Random z;

    public BlutBild(Art a, int variante)
    {
        art = a; nr = variante;
        g = a is Art.Tropfen or Art.Schleif ? 256 : 512;
        deck = new float[g * g]; dick = new float[g * g];
        z = new System.Random(911 + (int)a * 131 + variante * 17);
        switch (a)
        {
            case Art.Kern: Kern(); break;
            case Art.Fein: Fein(); break;
            case Art.Wurf: Wurf(); break;
            case Art.Tropfen: Tropfen(); break;
            case Art.Lache: Lache(); break;
            case Art.Schleif: Schleif(); break;
            default: Lauf(); break;
        }
        (farbe, normal) = Fertig();
        deck = dick = null;
    }

    float Z(float a, float b) => a + (b - a) * (float)z.NextDouble();
    /// Viele kleine, wenige große
    float Klein(float a, float b, float hoch) => a + (b - a) * Mathf.Pow((float)z.NextDouble(), hoch);

    // ---------- Formen ----------
    /// Ein Tropfen als flache Kappe, lang in Richtung w. Alles in Bildbreiten
    void Kappe(float x, float y, float quer, float lang, float w, float stark, float deckung = 1)
    {
        x *= g; y *= g; quer = Mathf.Max(quer * g, .35f); lang = Mathf.Max(lang * g, quer);
        float c = Mathf.Cos(w), s = Mathf.Sin(w), r = lang + 1.5f;
        int x0 = Mathf.Max(0, (int)(x - r)), x1 = Mathf.Min(g - 1, (int)(x + r) + 1), y0 = Mathf.Max(0, (int)(y - r)), y1 = Mathf.Min(g - 1, (int)(y + r) + 1);
        for (int j = y0; j <= y1; j++)
            for (int i = x0; i <= x1; i++)
            {
                float dx = i - x, dy = j - y, l = (dx * c + dy * s) / lang, q = (dy * c - dx * s) / quer, d = Mathf.Sqrt(l * l + q * q);
                float rand = Mathf.Clamp01((1 - d) * quer + .5f) * deckung;
                if (rand <= 0) continue;
                int k = j * g + i;
                deck[k] = Mathf.Max(deck[k], rand);
                dick[k] = Mathf.Max(dick[k], stark * Mathf.Sqrt(Mathf.Max(0, 1 - d * d)));
            }
    }
    /// Spritzer vom Punkt weg: schmaler Strich, der in einem Tropfen endet
    void Strahl(float x, float y, float w, float weit, float breit, float stark)
    {
        int n = Mathf.Max(3, (int)(weit * g / 3));
        float krumm = Z(-.12f, .12f), ende = Z(.6f, 1);
        for (int i = 0; i < n; i++)
        {
            float u = i / (n - 1f), a = w + krumm * u;
            // reißt zum Ende hin ab
            if (u > ende && z.NextDouble() < .55) continue;
            Kappe(x + Mathf.Cos(a) * weit * u, y + Mathf.Sin(a) * weit * u, breit * (1 - .75f * u), breit * 1.6f, a, stark * (1 - .5f * u));
        }
        Kappe(x + Mathf.Cos(w + krumm) * weit, y + Mathf.Sin(w + krumm) * weit, breit * Z(.5f, .9f), breit * Z(.9f, 1.8f), w + krumm, stark);
    }
    /// Unregelmäßiger Fleck mit gezacktem Rand
    void Fleck(float x, float y, float r, float zack, float stark)
    {
        int q = (int)(r * 1.7f * g) + 2, mx = (int)(x * g), my = (int)(y * g), saat = z.Next(9999);
        for (int j = Mathf.Max(0, my - q); j < Mathf.Min(g, my + q); j++)
            for (int i = Mathf.Max(0, mx - q); i < Mathf.Min(g, mx + q); i++)
            {
                float dx = i / (float)g - x, dy = j / (float)g - y, d = Mathf.Sqrt(dx * dx + dy * dy) / r, w = Mathf.Atan2(dy, dx);
                float rand = 1 + zack * (Wolke(Mathf.Cos(w) * 2.2f + 7, Mathf.Sin(w) * 2.2f + 7, saat, 3) - .5f) * 2 + .22f * (Wolke(dx * 26, dy * 26, saat + 5, 2) - .5f);
                float f = rand - d, a = Mathf.Clamp01(f * r * g * .7f + .5f);
                if (a <= 0) continue;
                int k = j * g + i;
                // innen stellenweise dünn: Wand scheint durch
                float loch = .62f + .5f * Wolke(dx * 15, dy * 15, saat + 9, 3);
                deck[k] = Mathf.Max(deck[k], a * Mathf.Min(1, loch + f * .25f));
                dick[k] = Mathf.Max(dick[k], stark * Mathf.Clamp01(f * 2.4f) * loch);
            }
    }

    // ---------- Arten ----------
    /// Aus nächster Nähe: dichter Fleck, Strahlen, Sprenkel
    void Kern()
    {
        float mx = .5f + Z(-.03f, .03f), my = .52f;
        Fleck(mx, my, Z(.085f, .115f), .5f, .8f);
        for (int i = 0; i < 5; i++) { float w = Z(0, 6.283f), d = Z(.06f, .13f); Fleck(mx + Mathf.Cos(w) * d, my + Mathf.Sin(w) * d, Z(.02f, .05f), .6f, .6f); }
        float seite = Z(0, 6.283f); // nie ganz rund: eine Seite bekommt mehr ab
        for (int i = 0; i < 46; i++)
        {
            float w = Z(0, 6.283f), mehr = .65f + .35f * Mathf.Cos(w - seite);
            Strahl(mx + Mathf.Cos(w) * .05f, my + Mathf.Sin(w) * .05f, w, Klein(.05f, .36f, 1.8f) * mehr, Klein(.0016f, .0062f, 2), .6f);
        }
        for (int i = 0; i < 620; i++)
        {
            float w = Z(0, 6.283f), d = Mathf.Min(.47f, .07f - Mathf.Log(1 - .985f * (float)z.NextDouble()) * .095f * (.75f + .4f * Mathf.Cos(w - seite))), r = Klein(.0011f, .0085f, 4);
            Kappe(mx + Mathf.Cos(w) * d, my + Mathf.Sin(w) * d, r, r * (1 + d * Z(1, 5)), w, .5f);
        }
        Dunst(mx, my, 2600, .13f);
    }
    /// Feiner Nebel, der an der Wand ankommt
    void Fein()
    {
        float mx = .5f, my = .5f;
        for (int i = 0; i < 11; i++) { float w = Z(0, 6.283f), d = Klein(.01f, .17f, 1.2f); Fleck(mx + Mathf.Cos(w) * d, my + Mathf.Sin(w) * d, Klein(.006f, .02f, 2), .5f, .5f); }
        for (int i = 0; i < 560; i++)
        {
            float w = Z(0, 6.283f), d = Mathf.Min(.47f, Mathf.Sqrt(-2 * Mathf.Log(1 - .99f * (float)z.NextDouble())) * .145f), r = Klein(.001f, .0062f, 4);
            Kappe(mx + Mathf.Cos(w) * d, my + Mathf.Sin(w) * d, r, r * (1 + d * Z(0, 4)), w, .45f);
        }
        Dunst(mx, my, 4200, .15f);
    }
    /// Schräg aufgetroffen: Fächer nach oben, Tropfen werden mit der Entfernung länger. Ursprung bei 12 % Höhe
    void Wurf()
    {
        const float X = .5f, Y = .12f;
        for (int i = 0; i < 13; i++) Strahl(X + Streu(.07f), Y + Z(-.03f, .12f), 1.5708f + Streu(.2f), Klein(.05f, .45f, 1.8f), Klein(.0014f, .0048f, 2), .6f);
        for (int i = 0; i < 5; i++) Fleck(X + Streu(.06f), Y + Z(0, .14f), Klein(.01f, .028f, 1.5f), .6f, .6f);
        for (int i = 0; i < 760; i++)
        {
            float w = 1.5708f + Streu(.27f), d = Mathf.Min(.84f, Klein(-.05f, .86f, 1.7f)), r = Klein(.001f, .0068f, 5.5f);
            Kappe(X + Streu(.06f) + Mathf.Cos(w) * d, Y + Streu(.06f) + Mathf.Sin(w) * d, r, r * (1.2f + Mathf.Abs(d) * Z(1, 7)), w, .5f);
        }
        for (int i = 0; i < 1700; i++)
        {
            float w = 1.5708f + Streu(.3f), d = Klein(-.06f, .8f, 1.4f);
            Kappe(X + Streu(.09f) + Mathf.Cos(w) * d, Y + Streu(.07f) + Mathf.Sin(w) * d, .0009f, .002f, w, .15f, Z(.2f, .6f));
        }
    }
    float Streu(float s) => Mathf.Clamp((float)(z.NextDouble() + z.NextDouble() + z.NextDouble() - 1.5) * s * 1.6f, -.52f, .52f);
    void Dunst(float x, float y, int n, float weit)
    {
        for (int i = 0; i < n; i++)
        {
            float w = Z(0, 6.283f), d = Mathf.Min(.48f, Mathf.Sqrt(-2 * Mathf.Log(1 - .99f * (float)z.NextDouble())) * weit);
            Kappe(x + Mathf.Cos(w) * d, y + Mathf.Sin(w) * d, .0008f, .0008f, 0, .12f, Z(.15f, .6f));
        }
    }
    /// Senkrecht gefallen: runde Flecken mit feinem Kranz
    void Tropfen()
    {
        int n = 2 + nr * 2;
        for (int i = 0; i < n; i++)
        {
            float w = Z(0, 6.283f), d = i == 0 ? Z(0, .06f) : Z(.13f, .33f), x = .5f + Mathf.Cos(w) * d, y = .5f + Mathf.Sin(w) * d, r = (i == 0 ? Z(.07f, .1f) : Klein(.018f, .06f, 1.6f)) * (nr == 2 ? .8f : 1);
            Fleck(x, y, r, .1f, .75f);
            for (int k = 0; k < 9; k++)
            {
                float a = Z(0, 6.283f), e = r * Z(1.15f, 2f), q = r * Klein(.03f, .13f, 2);
                Kappe(x + Mathf.Cos(a) * e, y + Mathf.Sin(a) * e, q, q * Z(1, 2.2f), a, .4f);
            }
        }
    }
    /// Stehende Lache: mehrere Ausläufer, scharfer Rand, füllt rund 56 % der Bildbreite (FUELLUNG)
    void Lache()
    {
        int n = 6, saat = z.Next(9999);
        var b = new Vector3[n];
        b[0] = new Vector3(.5f, .5f, .27f);
        for (int i = 1; i < n; i++) { float w = i * 6.283f / (n - 1) + Z(-.5f, .5f), d = Z(.13f, .23f); b[i] = new Vector3(.5f + Mathf.Cos(w) * d, .5f + Mathf.Sin(w) * d, Z(.09f, .175f)); }
        for (int j = 0; j < g; j++)
            for (int i = 0; i < g; i++)
            {
                float x = i / (float)g, y = j / (float)g;
                x += (Wolke(x * 5, y * 5, saat, 3) - .5f) * .1f; y += (Wolke(x * 5, y * 5, saat + 3, 3) - .5f) * .1f;
                float f = 0;
                foreach (var k in b) { float dx = x - k.x, dy = y - k.y; f += Mathf.Exp(-(dx * dx + dy * dy) / (k.z * k.z) * 1.6f); }
                f = f - .42f + (Wolke(x * 16, y * 16, saat + 7, 2) - .5f) * .05f;
                int p = j * g + i;
                deck[p] = Mathf.Clamp01(f * 26 + .5f) * Mathf.Lerp(.86f, 1, Mathf.Clamp01(f * 6));
                dick[p] = Mathf.Sqrt(Mathf.Clamp01(f * 5)) * 1.15f;
            }
    }
    /// Wischspur nach oben, an beiden Enden ausgefranst, damit Stücke ineinander übergehen
    void Schleif()
    {
        int saat = z.Next(9999);
        for (int j = 0; j < g; j++)
            for (int i = 0; i < g; i++)
            {
                float x = i / (float)g, y = j / (float)g, mitte = .5f + (Wolke(y * 2.2f, 3, saat, 2) - .5f) * .1f, q = Mathf.Abs(x - mitte) / (.27f + .08f * Wolke(y * 3, 9, saat + 2, 2));
                float borste = Wolke(x * 34, y * 2.4f, saat + 4, 3), breit = Wolke(x * 9, y * 1.6f, saat + 6, 2);
                float f = (1 - q) * 1.1f + (borste - .5f) * 2.6f + (breit - .5f) * 1.9f - .2f, zu = Mathf.Clamp01(Mathf.Min(y, 1 - y) * 6 - borste * .6f);
                int p = j * g + i;
                deck[p] = Mathf.Clamp01(f * 1.3f) * zu * .85f * (q < 1.25f ? 1 : 0);
                dick[p] = deck[p] * .35f * borste;
            }
    }
    /// Rinnsale von der Oberkante herab, verschieden lang, unten ein Tropfen
    void Lauf()
    {
        int n = 5 + nr * 2;
        for (int i = 0; i < n; i++)
        {
            float x = .5f + Z(-.17f, .17f), lang = Klein(.22f, .93f, 1.5f), r = Z(.0045f, .009f), phase = Z(0, 99);
            int m = (int)(lang * g / 2);
            for (int k = 0; k <= m; k++)
            {
                float u = k / (float)m, y = 1 - u * lang, hin = x + (Wolke(y * 5, phase, 77 + i, 2) - .5f) * .05f;
                Kappe(hin, y, r * (1.15f - .5f * u), r * 1.1f, 1.5708f, .5f + .25f * u, .93f);
                if (k == m) Kappe(hin, y, r * 1.35f, r * 1.7f, 1.5708f, 1);
            }
        }
    }

    // ---------- Farbe und Wölbung ----------
    (Color32[], Color32[]) Fertig()
    {
        var f = new Color32[g * g];
        var n = new Color32[g * g];
        int saat = z.Next(9999);
        float stark = art == Art.Lache ? 9 : g / 64f;
        bool oben = art == Art.Lauf;
        for (int j = 0; j < g; j++)
            for (int i = 0; i < g; i++)
            {
                int k = j * g + i;
                // dünn = heller und röter, dick = fast schwarzrot
                float d = Mathf.Clamp01(dick[k]), fleck = .88f + .24f * Wolke(i * 11f / g, j * 11f / g, saat, 3), t = Mathf.Sqrt(d);
                float rand = Mathf.Min(Mathf.Min(i, g - 1 - i), oben ? j : Mathf.Min(j, g - 1 - j)) / 5f;
                f[k] = new Color32(Byte(Mathf.Lerp(116, 62, t) * fleck), Byte(Mathf.Lerp(13, 5, t) * fleck), Byte(Mathf.Lerp(10, 5, t) * fleck), Byte(deck[k] * Mathf.Clamp01(rand) * 255));
                float nx = (Dick(i - 1, j) - Dick(i + 1, j)) * stark, ny = (Dick(i, j - 1) - Dick(i, j + 1)) * stark, l = 1 / Mathf.Sqrt(nx * nx + ny * ny + 1);
                n[k] = new Color32(Byte((nx * l * .5f + .5f) * 255), Byte((ny * l * .5f + .5f) * 255), Byte((l * .5f + .5f) * 255), 255);
            }
        return (f, n);
    }
    float Dick(int i, int j) => dick[Mathf.Clamp(j, 0, g - 1) * g + Mathf.Clamp(i, 0, g - 1)];
    static byte Byte(float v) => (byte)Mathf.Clamp(v + .5f, 0, 255);

    /// Weiches Rauschen 0…1 in Stufen
    static float Wolke(float x, float y, int saat, int stufen)
    {
        float s = 0, a = 1, m = 0;
        for (int i = 0; i < stufen; i++) { s += a * Rausch(x, y, saat + i * 31); m += a; a *= .5f; x *= 2.03f; y *= 2.03f; }
        return s / m;
    }
    static float Rausch(float x, float y, int saat)
    {
        int ix = (int)MathF.Floor(x), iy = (int)MathF.Floor(y);
        float u = x - ix, v = y - iy;
        u *= u * (3 - 2 * u); v *= v * (3 - 2 * v);
        float a = Wuerfel(ix, iy, saat), b = Wuerfel(ix + 1, iy, saat), c = Wuerfel(ix, iy + 1, saat), d = Wuerfel(ix + 1, iy + 1, saat);
        return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
    }
    static float Wuerfel(int x, int y, int s)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + s * 1442695041);
            h = (h ^ h >> 13) * 1274126177;
            return ((h ^ h >> 16) & 0xffffff) / 16777215f;
        }
    }
}
