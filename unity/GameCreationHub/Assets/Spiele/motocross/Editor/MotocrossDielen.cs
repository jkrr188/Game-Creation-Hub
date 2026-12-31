using System.Threading.Tasks;
using UnityEngine;

/// Malt den Bretterbelag im Park: LATTEN Dielen nebeneinander, jede acht Meter lang. Quer im Bild liegt die Breite einer Diele, senkrecht die Stelle quer zur Fahrt.
/// So liegen Reifenspuren, Erde und Schrauben auf allen Dielen an derselben Stelle. Nur Rechnung, das Material legt MotocrossHolz.cs an
public static class MotocrossDielen
{
    public const int LATTEN = 16, B = 2048, H = 4096;
    /// So viele Meter quer zur Fahrt zeigt das Bild, die Mitte der Spur liegt in seiner Mitte
    public const float LANG = 8;
    /// Breite einer Diele im Bild (Meter) · Abstand der Balken darunter, dort sitzen die Schrauben
    const float BREIT = .17f, BALKEN = 1;
    /// Fugen zwischen den neun Brettern in „bretter_verwittert“, Anteil der Bildbreite
    static readonly float[] FUGEN = { .002f, .123f, .242f, .351f, .460f, .561f, .664f, .775f, .884f, .996f };
    /// Mitte der Reifenspuren in Metern neben der Mitte und wie stark man sie sieht
    static readonly (float q, float stark)[] SPUREN = { (-.92f, .5f), (-.34f, .9f), (.05f, 1), (.41f, .8f), (1.08f, .45f) };

    /// Ausschnitt eines Bretts in „bretter_verwittert“ ohne Fuge, für Stangen und einzelne Bretter
    public static (float von, float bis) Brett(int nr) { nr %= 9; float rand = (FUGEN[nr + 1] - FUGEN[nr]) * .07f; return (FUGEN[nr] + rand, FUGEN[nr + 1] - rand); }

    static float Rausch(float x, float z, int s) => Bewuchs.Rausch(x, z, s);
    static float Weich(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }

    /// Aus welchem Punkt des Holzbilds stammt dieser Punkt?
    static int Quelle(int x, int y, int w, int h)
    {
        int latte = x * LATTEN / B;
        var (von, bis) = Brett(latte * 5 + latte / 9);
        float quer = (x % (B / LATTEN) + .5f) / (B / LATTEN), u = Mathf.Lerp(von, bis, latte % 2 == 0 ? quer : 1 - quer);
        float v = (y + .5f) / H * LANG / 1.45f + latte * .371f; // Das Bild ist in der Breite gestreckt, in der Länge deshalb auch
        v -= Mathf.Floor(v);
        return Mathf.Min(h - 1, (int)(v * h)) * w + Mathf.Min(w - 1, (int)(u * w));
    }

    /// Farbe und Maske (R Metall, G Schatten, A Glätte) aus dem Holzbild
    public static (Color32[] farbe, Color32[] maske) Male(Color32[] holz, int w, int h)
    {
        var farbe = new Color32[B * H];
        var maske = new Color32[B * H];
        Parallel.For(0, H, y =>
        {
            const int BREITE = B / LATTEN;
            float q = ((y + .5f) / H - .5f) * LANG;
            for (int x = 0; x < B; x++)
            {
                int latte = x / BREITE;
                float i = (x % BREITE + .5f) / BREITE, m = i * BREIT;
                var p = holz[Quelle(x, y, w, h)];
                Vector3 c = new(p.r / 255f, p.g / 255f, p.b / 255f);
                // Jede Diele hat ihren eigenen Ton: mal grau und alt, mal frisch ersetzt und gelber
                float alt = Bewuchs.Zahl(latte, 3, 821), hell = .86f + .34f * Bewuchs.Zahl(latte, 5, 822);
                c = Vector3.Scale(c, Vector3.Lerp(new(1.12f, .98f, .82f), new(.98f, .95f, .90f), alt)) * hell * 1.08f;
                float fein = Rausch(q * 9 + latte * 7, m * 60 + latte, 823), grob = Rausch(q * 1.3f + latte * .35f, latte * .6f, 824);
                // Kanten: vom Fahren rund und hell, ganz außen die dunkle Fuge
                float kante = Mathf.Min(m, BREIT - m), fuge = 1 - Weich(.0015f, .005f, kante + (fein - .5f) * .002f);
                c *= 1 + .22f * (1 - Weich(.004f, .016f, kante + (fein - .5f) * .010f));
                // Wo gefahren wird, ist das Holz blank gerieben, und Erde sitzt in der Maserung
                float mitte = 1 - Weich(.7f, 2.1f, Mathf.Abs(q) + (grob - .5f) * .8f);
                c *= 1 + .10f * mitte;
                float erde = Mathf.Clamp01(.80f * mitte * Weich(.34f, .68f, .6f * grob + .4f * fein) + .16f * Weich(.5f, .8f, grob)), nass = 0;
                foreach (var (spur, stark) in SPUREN)
                {
                    float d = Mathf.Abs(q - spur - .05f * (Bewuchs.Zahl(latte, 9, 825) - .5f));
                    if (d > .085f) continue;
                    // Erde aus den Stollen: verwischt und lückenhaft, die Blöcke ahnt man nur noch
                    float takt = m / BREIT * 3 + (d < .032f ? 0 : .5f) + (fein - .5f) * .5f, stollen = Weich(.12f, .42f, Mathf.Abs(takt - Mathf.Floor(takt) - .5f));
                    float wisch = Rausch(q * 26 + latte * 3, m * 14 + latte * 5, 827), da = stark * (1 - Weich(.045f, .085f, d + (fein - .5f) * .03f));
                    da *= (.62f + .38f * stollen) * Weich(.20f, .52f, wisch) * Weich(.15f, .50f, Rausch(latte * .45f + spur * 9, m * 5, 826));
                    erde = Mathf.Max(erde, .88f * da);
                    nass = Mathf.Max(nass, .5f * da);
                }
                float brocken = .82f + .36f * fein;
                c = Vector3.Lerp(c, new Vector3(.36f, .275f, .20f) * brocken, erde);
                // Zwei Schrauben links und rechts jedes Stoßes, darum ein Hauch Rost, der mit dem Regen ausläuft
                float balken = Mathf.Round(q / BALKEN) * BALKEN, vomStoss = Mathf.Abs(Mathf.Abs(q - balken) - .045f), seite = Mathf.Min(Mathf.Abs(i - .24f), Mathf.Abs(i - .76f)) * BREIT;
                float weit = Mathf.Sqrt(vomStoss * vomStoss + seite * seite), kopf = 1 - Weich(.0045f, .0062f, weit), rost = .55f * (1 - Weich(.004f, .016f, Mathf.Sqrt(vomStoss * vomStoss * .10f + seite * seite)));
                c = Vector3.Lerp(c, Vector3.Scale(c, new(.72f, .50f, .36f)), rost * (1 - erde));
                c = Vector3.Lerp(c, new(.16f, .145f, .135f), kopf * (1 - .6f * erde));
                c *= 1 - .88f * fuge;
                static byte Z(float v) => (byte)(Mathf.Clamp01(v) * 255 + .5f);
                farbe[y * B + x] = new Color32(Z(c.x), Z(c.y), Z(c.z), 255);
                maske[y * B + x] = new Color32(Z(.7f * kopf * (1 - erde)), Z(1 - .8f * fuge), 0, Z(Mathf.Lerp(.24f + .14f * mitte, .12f + .30f * nass, erde) + .25f * kopf));
            }
        });
        return (farbe, maske);
    }
    /// Normalen: dieselben Ausschnitte. In jeder zweiten Diele ist das Bild gespiegelt, dort kippt Rot
    public static Color32[] Normalen(Color32[] normal, int w, int h)
    {
        var o = new Color32[B * H];
        Parallel.For(0, H, y =>
        {
            for (int x = 0; x < B; x++)
            {
                var p = normal[Quelle(x, y, w, h)];
                o[y * B + x] = x * LATTEN / B % 2 == 0 ? p : new Color32((byte)(255 - p.r), p.g, p.b, 255);
            }
        });
        return o;
    }
}
