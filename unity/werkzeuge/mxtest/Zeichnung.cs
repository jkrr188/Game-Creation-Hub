// Das Zeichnen für die Ablauf-Prüfung: Zeichner.cs, Zeichen.cs und StreckenBild.cs laufen echt, hier steht nur Unitys GUI darunter.
// Es merkt sich die Schrift im Bild und schreibt auf Wunsch jeden Strich in Bildpunkten auf. Daraus macht malen.py ein Bild wie im Spiel. Aufruf: dotnet run … -- bilder <ordner>
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// Breiten der Buchstaben aus der echten Schriftdatei (nur die Tabellen, die man zum Messen braucht)
public class Schriftmass
{
    readonly Dictionary<int, int> zeichen = new();
    readonly int[] breiten;
    readonly float einheit;
    public Schriftmass(string datei)
    {
        var d = File.ReadAllBytes(datei);
        int U(int o) => d[o] << 8 | d[o + 1];
        int L(int o) => U(o) << 16 | U(o + 2);
        var wo = new Dictionary<string, int>();
        for (int i = 0; i < U(4); i++) wo[Encoding.ASCII.GetString(d, 12 + i * 16, 4)] = L(12 + i * 16 + 8);
        einheit = U(wo["head"] + 18);
        int n = U(wo["hhea"] + 34);
        breiten = new int[n];
        for (int i = 0; i < n; i++) breiten[i] = U(wo["hmtx"] + i * 4);
        int cmap = wo["cmap"];
        for (int t = 0; t < U(cmap + 2); t++)
        {
            int s = cmap + L(cmap + 4 + t * 8 + 4);
            if (U(s) != 4) continue;
            int teile = U(s + 6) / 2, ende = s + 14, ab = ende + teile * 2 + 2, dazu = ab + teile * 2, weit = dazu + teile * 2;
            for (int i = 0; i < teile; i++)
                for (int c = U(ab + i * 2); c <= U(ende + i * 2) && c < 0xffff; c++)
                {
                    int r = U(weit + i * 2), g = r == 0 ? c : U(weit + i * 2 + r + 2 * (c - U(ab + i * 2)));
                    if (r == 0 || g != 0) zeichen[c] = g + U(dazu + i * 2) & 0xffff;
                }
        }
    }
    public float Breite(string s, float g)
    {
        int b = 0;
        foreach (char c in s) b += breiten[Math.Min(zeichen.TryGetValue(c, out int n) ? n : 0, breiten.Length - 1)];
        return b * g / einheit;
    }
}

/// Schreibt mit, was gezeichnet wird
public static class Malbuch
{
    public static StringBuilder blatt;
    /// Hierhin kommen die im Spiel gerechneten Formen und Karten
    public static string ordner;
    /// Schriftzüge des letzten Bildes mit ihrem Platz in Einheiten (1080 hoch), für die Suche nach Überlappungen
    public static readonly List<(string text, Rect ort)> texte = new();
    static Schriftmass[] masse;
    static readonly Dictionary<Texture2D, string> formen = new();
    static string Z(float v) => v.ToString("0.#####", CultureInfo.InvariantCulture);
    static string F(Color c) => $"{Z(c.r)}\t{Z(c.g)}\t{Z(c.b)}\t{Z(c.a)}";
    static string F(Rect r) => $"{Z(r.x)}\t{Z(r.y)}\t{Z(r.width)}\t{Z(r.height)}";
    static string F(Matrix4x4 m) => $"{Z(m.m00)}\t{Z(m.m01)}\t{Z(m.m03)}\t{Z(m.m10)}\t{Z(m.m11)}\t{Z(m.m13)}";
    static bool Malt => blatt != null && Event.current.type == EventType.Repaint;
    public static void Beginne() { blatt?.Clear(); texte.Clear(); }
    static string Name(Texture2D t)
    {
        if (t == Texture2D.whiteTexture) return "weiss";
        if (t.farben == null) return t.name;
        if (formen.TryGetValue(t, out string n)) return n;
        n = "form-" + formen.Count;
        var p = new byte[t.farben.Length * 4];
        for (int i = 0; i < t.farben.Length; i++) { var c = t.farben[i]; (p[i * 4], p[i * 4 + 1], p[i * 4 + 2], p[i * 4 + 3]) = (c.r, c.g, c.b, c.a); }
        if (ordner != null) File.WriteAllBytes(Path.Combine(ordner, $"{n}-{t.width}.roh"), p);
        return formen[t] = n;
    }
    public static void Bild(Rect r, Texture2D t, Rect uv, Color c) { if (Malt && t != null) blatt.AppendLine($"bild\t{Name(t)}\t{F(r)}\t{F(uv)}\t{F(c)}\t{F(GUI.matrix)}"); }
    public static void Schrift(Rect r, string s, GUIStyle g)
    {
        if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(s)) return;
        var c = g.normal.textColor;
        bool schatten = c.r == 0 && c.g == 0 && c.b == 0;
        var zeilen = g.wordWrap ? Zeilen(s, g, r.width) : new List<string> { s };
        float S = Kampf.Zeichner.S, hoch = g.fontSize * GUIStyle.ZEILE;
        int rand = (int)g.alignment % 3;
        float x = rand == 0 ? r.x : rand == 1 ? r.x + r.width / 2 : r.xMax, y = g.wordWrap ? r.y + hoch / 2 : r.y + r.height / 2;
        if (!schatten)
        {
            Buehne.schrift.Add(s);
            Buehne.orte[s] = new Vector2(x, g.wordWrap ? r.y : y);
        }
        foreach (string z in zeilen)
        {
            float b = Breite(z, g.fontSize, g.font.name);
            if (!schatten && c.a > .002f) texte.Add((z, new Rect((rand == 0 ? x : rand == 1 ? x - b / 2 : x - b) / S, (y - g.fontSize * .5f) / S, b / S, g.fontSize / S)));
            if (Malt) blatt.AppendLine($"text\t{Z(x)}\t{Z(y)}\t{g.fontSize}\t{g.font.name}\t{F(c)}\t{rand}\t{F(GUI.matrix)}\t{z}");
            y += hoch;
        }
    }
    public static List<string> Zeilen(string s, GUIStyle g, float b)
    {
        var alle = new List<string>();
        string bisher = "";
        foreach (string wort in s.Split(' '))
        {
            string dann = bisher == "" ? wort : bisher + " " + wort;
            if (bisher != "" && Breite(dann, g.fontSize, g.font.name) > b) { alle.Add(bisher); dann = wort; }
            bisher = dann;
        }
        alle.Add(bisher);
        return alle;
    }
    static readonly string[] SCHNITTE = { "Schrift/Aileron-Regular", "Schrift/Aileron-SemiBold", "Schrift/Aileron-Heavy" };
    public static float Breite(string s, float g, string schrift)
    {
        const string ORT = "GameCreationHub/Assets/Basis/Kampf/Anzeige/Resources/";
        if (masse == null)
        {
            string w = AppContext.BaseDirectory;
            while (!Directory.Exists(Path.Combine(w, "GameCreationHub"))) w = Path.GetDirectoryName(w);
            masse = Array.ConvertAll(SCHNITTE, n => new Schriftmass(Path.Combine(w, ORT + n + ".ttf")));
        }
        return masse[Array.IndexOf(SCHNITTE, schrift)].Breite(s ?? "", g);
    }
}

namespace UnityEngine
{
    public enum TextAnchor { UpperLeft, UpperCenter, UpperRight, MiddleLeft, MiddleCenter, MiddleRight }
    public enum TextClipping { Overflow }
    public class Font : Object { }
    public class GUIContent { public string text; }
    public class GUIStyleState { public Color textColor; }
    public class GUIStyle
    {
        public const float ZEILE = 1.2f; // Zeilenhöhe von Aileron
        public bool wordWrap, richText;
        public TextClipping clipping;
        public TextAnchor alignment;
        public Font font;
        public int fontSize;
        public GUIStyleState normal = new();
        public Vector2 CalcSize(GUIContent c) => new(Malbuch.Breite(c.text, fontSize, font.name), fontSize * ZEILE);
        public float CalcHeight(GUIContent c, float b) => Malbuch.Zeilen(c.text, this, b).Count * fontSize * ZEILE;
    }
    /// Nur, was zwei Dimensionen brauchen
    public struct Matrix4x4
    {
        public float m00, m01, m03, m10, m11, m13;
        public float mal { set => m00 = m11 = value; }
        public static Matrix4x4 identity => new() { mal = 1 };
        public Matrix4x4 inverse
        {
            get
            {
                float d = m00 * m11 - m01 * m10;
                return new() { m00 = m11 / d, m01 = -m01 / d, m10 = -m10 / d, m11 = m00 / d, m03 = (m01 * m13 - m11 * m03) / d, m13 = (m10 * m03 - m00 * m13) / d };
            }
        }
        public Vector2 MultiplyPoint3x4(Vector2 p) => new(p.x * m00 + p.y * m01 + m03, p.x * m10 + p.y * m11 + m13);
    }
    public static class GUIUtility
    {
        public static void RotateAroundPivot(float grad, Vector2 p)
        {
            float c = Mathf.Cos(grad * Mathf.Deg2Rad), s = Mathf.Sin(grad * Mathf.Deg2Rad);
            GUI.matrix = new() { m00 = c, m01 = -s, m10 = s, m11 = c, m03 = p.x - c * p.x + s * p.y, m13 = p.y - s * p.x - c * p.y };
        }
    }
    public static class GUI
    {
        public static Matrix4x4 matrix = Matrix4x4.identity;
        public static Color color = Color.white;
        static readonly Rect GANZ = new(0, 0, 1, 1);
        public static void DrawTexture(Rect r, Texture2D t) => Malbuch.Bild(r, t, GANZ, color);
        public static void DrawTextureWithTexCoords(Rect r, Texture2D t, Rect uv) => Malbuch.Bild(r, t, uv, color);
        public static void Label(Rect r, string s, GUIStyle g) => Malbuch.Schrift(r, s, g);
        public static float HorizontalSlider(Rect r, float v, float min, float max) => v;
    }
    public static class Graphics
    {
        /// Halbes Grau heißt hier: unverändert
        public static void DrawTexture(Rect r, Texture2D t, Rect uv, int a, int b, int c, int d, Color farbe) => Malbuch.Bild(r, t, uv, new Color(farbe.r * 2, farbe.g * 2, farbe.b * 2, farbe.a * 2));
    }
}
namespace Stil
{
    /// Realistisch: antwortet immer mit nein
    public static class Kleid
    {
        public static bool An => false;
        public static Color Farbe(Color c, bool flaeche) => c;
        public static bool Flaeche(Rect r, Color c, float mass, bool rand = true) => false;
        public static bool Kontur(Rect r, Color c, out Rect gross, out Color farbe) { gross = r; farbe = c; return false; }
        public static float Breite(string s, float px) => 0;
        public static float Hoehe(string s, GUIStyle g, float breite) => 0;
        public static bool Text(Rect r, string s, GUIStyle g, Color c, bool frei, float mass, float platz) => false;
    }
}
