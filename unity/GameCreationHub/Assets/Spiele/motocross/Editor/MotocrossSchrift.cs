using System.Linq;
using UnityEngine;

/// Schrift als Bild: für die Schilder im Freeride-Park und die Namen auf allen Bikes. Eigene Datei, weil MotocrossPark.cs nur den Park betrifft
public static partial class MotocrossPark
{
    const int ZH = 256; // Höhe einer Zeile in Bildpunkten
    /// Texte in der Hausschrift, weiß auf schwarz, einer je Feld (Reihe 0 unten, die oberste Reihe muss leer bleiben). links und platz = Beginn und größte Breite in Bildpunkten, quer = schmaler setzen, wenn das Bild später gestreckt wird.
    /// null, wenn die Schrift fehlt: Dann bleiben die Zeichen allein
    public static byte[] Schrift(string[] namen, int spalten, int reihen, int zb, float links, float platz, float quer)
    {
        int B = spalten * zb, H = reihen * ZH;
        const int G = 160; var f = Resources.Load<Font>("Schrift/Aileron-Heavy"); if (!f) { Debug.LogError("FREERIDE Schrift für die Schilder fehlt"); return null; }
        f.RequestCharactersInTexture(string.Concat(namen), G); var rt = RenderTexture.GetTemporary(B, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear); var vorher = RenderTexture.active; var stoff = new Material(f.material) { color = Color.white };
        Graphics.SetRenderTarget(rt); GL.Clear(true, true, Color.black); GL.PushMatrix(); GL.LoadPixelMatrix(0, B, 0, H); stoff.SetPass(0); GL.Begin(GL.QUADS); GL.Color(Color.white);
        for (int nr = 0; nr < namen.Length; nr++)
        {
            float lang = 0; foreach (char c in namen[nr]) if (f.GetCharacterInfo(c, out var i, G)) lang += i.advance; float k = Mathf.Min(quer < 1 ? 1.35f : .86f, platz / Mathf.Max(1, lang * quer)), x = nr % spalten * zb + links + (quer < 1 ? (platz - lang * k * quer) / 2 : 0), y = nr / spalten * ZH + ZH / 2f - G * .35f * k;
            foreach (char c in namen[nr])
            {
                if (!f.GetCharacterInfo(c, out var i, G)) continue; void E(Vector2 uv, float a, float b) { GL.TexCoord(uv); GL.Vertex3(x + a * k * quer, y + b * k, 0); }
                E(i.uvBottomLeft, i.minX, i.minY); E(i.uvTopLeft, i.minX, i.maxY); E(i.uvTopRight, i.maxX, i.maxY); E(i.uvBottomRight, i.maxX, i.minY); x += i.advance * k * quer;
            }
        }
        GL.End(); GL.PopMatrix(); var t = new Texture2D(B, H, TextureFormat.RGBA32, false, true); t.ReadPixels(new Rect(0, 0, B, H), 0, 0); t.Apply(); RenderTexture.active = vorher; RenderTexture.ReleaseTemporary(rt); Object.DestroyImmediate(stoff);
        var o = t.GetPixels32().Select(c => c.r).ToArray(); Object.DestroyImmediate(t); long unten = 0, oben = 0; for (int i = 0; i < B * ZH; i++) { unten += o[i]; oben += o[o.Length - 1 - i]; }
        if (unten + oben == 0) { Debug.LogError("FREERIDE Schrift der Schilder blieb leer"); return null; }
        if (oben > unten) for (int y = 0; y < H / 2; y++) for (int x = 0; x < B; x++) (o[y * B + x], o[(H - 1 - y) * B + x]) = (o[(H - 1 - y) * B + x], o[y * B + x]); // manche Grafiktreiber liefern das Bild kopfüber
        return o;
    }
}
