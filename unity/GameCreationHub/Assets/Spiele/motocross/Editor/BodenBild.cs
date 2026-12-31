using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

/// Bodenbilder aus dem Repertoire für große Flächen herrichten: Alles, was größer als ein Sechstel der Kachel ist, wiederholt sich aus der
/// Ferne als Ziegelmuster. Genau das kommt heraus, Krümel und Steine bleiben. Die eigenen Bilder in Material/Boden/ sind schon so gerechnet
public static class BodenBild
{
    /// Feld für die grobe Welle und wie weich sie gerechnet wird (Felder)
    const int G = 64; const float WEICH = 1.7f;

    /// Halbiert, bis keine Kante länger ist als grenze
    public static void Kleiner(ref Color32[] p, ref int w, ref int h, int grenze)
    {
        while (w > grenze && w % 2 == 0 && h % 2 == 0)
        {
            int B = w / 2, H = h / 2, W = w; var a = p; var o = new Color32[B * H];
            Parallel.For(0, H, y => { for (int x = 0; x < B; x++) { int k = 2 * y * W + 2 * x; Color32 q = a[k], r = a[k + 1], s = a[k + W], t = a[k + W + 1]; o[y * B + x] = new Color32((byte)(q.r + r.r + s.r + t.r + 2 >> 2), (byte)(q.g + r.g + s.g + t.g + 2 >> 2), (byte)(q.b + r.b + s.b + t.b + 2 >> 2), 255); } });
            p = o; w = B; h = H;
        }
    }
    /// Grobe Flecken heraus (Farbe und Helligkeit), das Mittel bleibt. einfarbig 0…1 = Farbton jedes Bildpunkts zum Mittel hin
    public static void Farbe(Color32[] p, int w, int h, float einfarbig)
    {
        var (r, mr) = Grob(p, w, h, 0); var (g, mg) = Grob(p, w, h, 1); var (b, mb) = Grob(p, w, h, 2); float mitte = Mathf.Max(1, (mr + mg + mb) / 3);
        Parallel.For(0, h, y =>
        {
            for (int x = 0; x < w; x++)
            {
                ref var c = ref p[y * w + x]; float R = c.r * mr / Mathf.Max(mr * .3f, Lies(r, x, y, w, h)), Gr = c.g * mg / Mathf.Max(mg * .3f, Lies(g, x, y, w, h)), B = c.b * mb / Mathf.Max(mb * .3f, Lies(b, x, y, w, h)), hell = (R + Gr + B) / 3 / mitte;
                c = new Color32(Byte(Mathf.Lerp(R, mr * hell, einfarbig)), Byte(Mathf.Lerp(Gr, mg * hell, einfarbig)), Byte(Mathf.Lerp(B, mb * hell, einfarbig)), 255);
            }
        });
    }
    /// Grobe Welle aus einem Höhenbild (Rot). Die Krümel bekommen dafür etwas mehr Hub
    public static void Hoehe(Color32[] p, int w, int h)
    {
        var (r, m) = Grob(p, w, h, 0);
        Parallel.For(0, h, y => { for (int x = 0; x < w; x++) { ref var c = ref p[y * w + x]; byte v = Byte(m + (c.r - Lies(r, x, y, w, h)) * 1.5f); c = new Color32(v, v, v, 255); } });
    }
    public static void Schreibe(string datei, Color32[] p, int w, int h, bool linear = false)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false, linear); t.SetPixels32(p); File.WriteAllBytes(datei, t.EncodeToJPG(94)); Object.DestroyImmediate(t); AssetDatabase.ImportAsset(datei);
    }

    static byte Byte(float v) => (byte)Mathf.Clamp(v + .5f, 0, 255);
    /// Weich gemitteltes Bild eines Kanals auf G × G Feldern, nahtlos, dazu das Mittel
    static (float[] feld, float mitte) Grob(Color32[] p, int w, int h, int kanal)
    {
        var a = new float[G * G]; var n = new int[G * G]; double summe = 0;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { var c = p[y * w + x]; int k = y * G / h * G + x * G / w, v = kanal == 0 ? c.r : kanal == 1 ? c.g : c.b; a[k] += v; n[k]++; summe += v; }
        for (int i = 0; i < a.Length; i++) a[i] /= Mathf.Max(1, n[i]);
        for (int lauf = 0; lauf < 2; lauf++)
        {
            var o = new float[G * G]; bool quer = lauf == 0;
            for (int y = 0; y < G; y++) for (int x = 0; x < G; x++) { float v = 0, g = 0; for (int d = -5; d <= 5; d++) { float e = Mathf.Exp(-d * d / (2 * WEICH * WEICH)); v += e * a[quer ? y * G + (x + d + G) % G : (y + d + G) % G * G + x]; g += e; } o[y * G + x] = v / g; }
            a = o;
        }
        return (a, (float)(summe / ((double)w * h)));
    }
    static float Lies(float[] f, int x, int y, int w, int h)
    {
        float u = (x + .5f) * G / w - .5f + G, v = (y + .5f) * G / h - .5f + G; int i = (int)u, j = (int)v; float a = u - i, b = v - j; int i1 = (i + 1) % G, j1 = (j + 1) % G; i %= G; j %= G;
        return (f[j * G + i] * (1 - a) + f[j * G + i1] * a) * (1 - b) + (f[j1 * G + i] * (1 - a) + f[j1 * G + i1] * a) * b;
    }
}
