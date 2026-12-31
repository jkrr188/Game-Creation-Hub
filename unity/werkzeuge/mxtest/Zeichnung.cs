// Der Zeichner für die Ablauf-Prüfung: merkt sich die Schrift im Bild und schreibt auf Wunsch alles, was gezeichnet wird, als Liste auf.
// Daraus macht malen.py ein Bild wie im Spiel (lineare Farben): So sieht man Menüseiten ohne Unity. Aufruf: dotnet run … -- bilder <ordner>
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
    /// Schriftzüge des letzten Bildes mit ihrem Platz, für die Suche nach Überlappungen
    public static readonly List<(string text, Rect ort)> texte = new();
    static Schriftmass[] masse;
    static string Z(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);
    static string F(Color c) => $"{Z(c.r)}\t{Z(c.g)}\t{Z(c.b)}\t{Z(c.a)}";
    static bool Malt => blatt != null && Event.current.type == EventType.Repaint;
    public static void Flaeche(Rect r, Color c) { if (Malt) blatt.AppendLine($"flaeche\t{Z(r.x)}\t{Z(r.y)}\t{Z(r.width)}\t{Z(r.height)}\t{F(c)}"); }
    public static void Form(string n, Rect r, Color c) { if (Malt) blatt.AppendLine($"{n}\t{Z(r.x)}\t{Z(r.y)}\t{Z(r.width)}\t{Z(r.height)}\t{F(c)}"); }
    public static void Text(float x, float y, string s, float g, Color c, int schnitt, int rand)
    {
        if (!Malt || c.a <= .002f) return;
        float b = Breite(s, g, schnitt);
        texte.Add((s, new Rect(rand == 0 ? x : rand == 1 ? x - b / 2 : x - b, y - g * .5f, b, g)));
        blatt.AppendLine($"text\t{Z(x)}\t{Z(y)}\t{Z(g)}\t{schnitt}\t{F(c)}\t{rand}\t{s}");
    }
    public static float Breite(string s, float g, int schnitt)
    {
        const string ORT = "GameCreationHub/Assets/Basis/Kampf/Anzeige/Resources/Schrift/Aileron-";
        if (masse == null)
        {
            string w = AppContext.BaseDirectory;
            while (!Directory.Exists(Path.Combine(w, "GameCreationHub"))) w = Path.GetDirectoryName(w);
            masse = Array.ConvertAll(new[] { "Regular", "SemiBold", "Heavy" }, n => new Schriftmass(Path.Combine(w, ORT + n + ".ttf")));
        }
        return masse[schnitt].Breite(s ?? "", g);
    }
}

namespace Mx
{
    public static class Zeichen
    {
        // Farben wie in Laufzeit/Zeichen.cs
        public static readonly Color ERDE = new(.055f, .046f, .040f), PAPIER = new(.97f, .96f, .93f), GELB = new(1, .72f, .13f), ROT = new(.90f, .16f, .11f), TINTE = new(.09f, .08f, .08f);
        public static Color Matt => Kampf.Zeichner.Mit(PAPIER, .86f);
        public static void Form(string n, Rect r, Color c) => Malbuch.Form(n, r, c);
        public static void Kreis(float x, float y, float r, Color c) => Form("kreis", new Rect(x - r, y - r, 2 * r, 2 * r), c);
        public static void Tafel(Rect r, string zahl, Color a, Color b)
        {
            Form("tafel", r, Satt(a));
            Malbuch.Text(r.center.x, r.y + r.height * .47f, zahl, r.height * (zahl.Length > 2 ? .44f : zahl.Length > 1 ? .56f : .70f), b, 2, 1);
        }
        /// Wie Color.linear: Zeichen.cs malt Flächen so, dass sie satt wirken
        static Color Satt(Color c) => new(Mathf.Pow(c.r, 2.2f), Mathf.Pow(c.g, 2.2f), Mathf.Pow(c.b, 2.2f), c.a);
        public static void Stern(Rect r, Color c) => Form("stern", r, Satt(c));
        public static void Flaeche(Rect r, Color c, bool rand = true) => Malbuch.Flaeche(r, Satt(c));
        public static void Schild(Rect r, Color c) => Form("schild", r, Satt(c));
        public static void Verlauf(string seite, Rect r, float a) => Form(seite, r, Kampf.Zeichner.Mit(Satt(ERDE), a));
        public static bool Foto(string id, Rect r, float a = 1) { Form("foto:" + id, r, new Color(1, 1, 1, a)); return true; }
        public static void Schrift(float x, float y, string s, float g, Color c, Kampf.Rand rand = Kampf.Rand.Links, bool schatten = false, float platz = 0) {
            float b = Malbuch.Breite(s, g, 2);
            Kampf.Zeichner.Text(x, y, s, platz > 0 && b > platz ? g * platz / b : g, c, Kampf.Schnitt.Fett, rand);
        }
        public static void Sterne(float x, float y, float g, int n, float dunkel = .16f) { for (int i = 0; i < 3; i++) Form("stern", new Rect(x + i * g * 1.18f, y, g, g), i < n ? GELB : Kampf.Zeichner.Mit(PAPIER, dunkel)); }
    }
}
namespace Kampf
{
    public enum Schnitt { Normal, Halbfett, Fett }
    public enum Rand { Links, Mitte, Rechts }
    /// Merkt sich, welche Schrift gerade im Bild steht
    public static class Zeichner
    {
        public static float S => 1;
        public static float B = 1920;
        public static float H => 1080;
        public static Color Mit(this Color c, float a) => new(c.r, c.g, c.b, c.a * a);
        public static void Beginne() { if (Event.current.type == EventType.Repaint) { Malbuch.blatt?.Clear(); Malbuch.texte.Clear(); } }
        public static void Flaeche(Rect r, Color c, bool rand = true) => Malbuch.Flaeche(r, c);
        public static void Echt(Rect r, Color c) => Malbuch.Flaeche(r, c);
        public static void Form(string n, Rect r, Color c, float grad = 0) => Malbuch.Form(n, r, c);
        public static float Breite(string s, float g, Schnitt w = Schnitt.Normal) => Malbuch.Breite(s, g, (int)w);
        public static void Text(float x, float y, string s, float g, Color c, Schnitt w = Schnitt.Normal, Rand rand = Rand.Links, bool schatten = false, float platz = 0)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(s)) return;
            Merke(x, y, s);
            // platz: zu lange Schrift wird kleiner, wie im Spiel
            float b = platz > 0 ? Breite(s, g, w) : 0;
            Malbuch.Text(x, y, s, b > platz ? g * platz / b : g, c, (int)w, (int)rand);
        }
        static void Merke(float x, float y, string s)
        {
            Buehne.schrift.Add(s);
            Buehne.orte[s] = new Vector2(x, y);
        }
        public static float Absatz(float x, float y, float b, string s, float g, Color c, Schnitt w = Schnitt.Normal)
        {
            const float ZEILE = 1.2f; // Zeilenhöhe von Aileron
            if (string.IsNullOrEmpty(s)) return 0;
            if (Event.current.type == EventType.Repaint) Merke(x, y, s);
            int n = 0;
            void Zeile(string z) => Malbuch.Text(x, y + (n++ + .5f) * g * ZEILE, z, g, c, (int)w, 0);
            string bisher = "";
            foreach (string wort in s.Split(' '))
            {
                string dann = bisher == "" ? wort : bisher + " " + wort;
                if (bisher != "" && Breite(dann, g, w) > b) { Zeile(bisher); dann = wort; }
                bisher = dann;
            }
            Zeile(bisher);
            return n * g * ZEILE;
        }
    }
}
