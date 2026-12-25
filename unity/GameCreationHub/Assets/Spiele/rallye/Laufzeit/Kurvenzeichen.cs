using System.Collections.Generic;
using UnityEngine;

namespace Rallye
{
    /// Pfeile für die Kurvenansage, beim Start einmal gezeichnet (weiß, die Farbe kommt beim Anzeigen dazu). Grad 0 = Kehre
    public static class Kurvenzeichen
    {
        static readonly Dictionary<int, Texture2D> bilder = new(); static readonly float[] WINKEL = { 180, 118, 92, 70, 50, 34, 19 };
        public static readonly Color ROT = new(1, .36f, .24f), GELB = new(1, .80f, .20f), GRUEN = new(.52f, .90f, .44f);
        public static Color Farbe(Kurve k) => k.grad <= 1 ? ROT : k.grad <= 3 ? GELB : GRUEN;

        /// Alles vor dem Start zeichnen: Jedes neue Zeichen hielt die Fahrt sonst rund 40 ms an
        public static void Vorab(IEnumerable<Kurve> kurven) { foreach (var k in kurven) Hol(k); Stern(); }
        public static Texture2D Hol(Kurve k)
        {
            int id = (k.kehre ? 0 : k.grad) * 2 + (k.richtung < 0 ? 1 : 0); if (bilder.TryGetValue(id, out var t) && t) return t;
            const int G = 128; float w = WINKEL[id / 2] * Mathf.Deg2Rad, r = Mathf.Lerp(.17f, .42f, 1 - w / Mathf.PI), x = id < 2 ? .30f : w > 1.5f ? .30f : .38f, y = .08f, kurs = 0; var bahn = new List<Vector2> { new(x, y), new(x, y += id < 2 ? .46f : .34f) };
            for (int i = 0; i < 14; i++) { float d = w / 14; x += Mathf.Sin(kurs + d / 2) * r * d; y += Mathf.Cos(kurs + d / 2) * r * d; kurs += d; bahn.Add(new(x, y)); }
            float rest = id < 2 ? .16f : .12f; x += Mathf.Sin(kurs) * rest; y += Mathf.Cos(kurs) * rest; bahn.Add(new(x, y)); var spitze = new Vector2(x + Mathf.Sin(kurs) * .17f, y + Mathf.Cos(kurs) * .17f); var quer = new Vector2(Mathf.Cos(kurs), -Mathf.Sin(kurs)) * .15f; var ende = new Vector2(x, y);
            t = new Texture2D(G, G, TextureFormat.RGBA32, true) { name = "Kurvenzeichen", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave }; var farben = new Color32[G * G];
            for (int j = 0; j < G; j++) for (int i = 0; i < G; i++)
            {
                var p = new Vector2((i + .5f) / G, (j + .5f) / G); if (id % 2 == 1) p.x = 1 - p.x; float d = 9; for (int n = 1; n < bahn.Count; n++) d = Mathf.Min(d, Abstand(p, bahn[n - 1], bahn[n])); float a = Mathf.Clamp01((.052f - d) * G * .8f + .5f); a = Mathf.Max(a, Mathf.Clamp01(Dreieck(p, ende + quer, spitze, ende - quer) * G * .8f + .5f)); farben[j * G + i] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            t.SetPixels32(farben); t.Apply(true, true); bilder[id] = t; return t;
        }
        static Texture2D stern;
        public static Texture2D Stern()
        {
            if (stern) return stern; const int G = 96; stern = new Texture2D(G, G, TextureFormat.RGBA32, true) { name = "Stern", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave }; var farben = new Color32[G * G];
            for (int j = 0; j < G; j++) for (int i = 0; i < G; i++)
            {
                float x = (i + .5f) / G - .5f, y = (j + .5f) / G - .47f, r = Mathf.Sqrt(x * x + y * y), teil = 2 * Mathf.PI / 5, w = Mathf.Abs(Mathf.Repeat(Mathf.Atan2(x, y) + teil / 2, teil) - teil / 2); // eine Zacke, gespiegelt
                Vector2 aussen = new(0, .48f), innen = new(Mathf.Sin(teil / 2) * .20f, Mathf.Cos(teil / 2) * .20f), p = new(Mathf.Sin(w) * r, Mathf.Cos(w) * r), e = innen - aussen; float d = (e.x * (p.y - aussen.y) - e.y * (p.x - aussen.x)) / e.magnitude; farben[j * G + i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(.5f - d * G) * 255));
            }
            stern.SetPixels32(farben); stern.Apply(true, true); return stern;
        }
        static float Abstand(Vector2 p, Vector2 a, Vector2 b) { Vector2 e = b - a, q = p - a; float u = Mathf.Clamp01(Vector2.Dot(q, e) / Mathf.Max(1e-6f, e.sqrMagnitude)); return (q - e * u).magnitude; }
        /// > 0 innen, Abstand zur nächsten Kante. Reihenfolge der Ecken egal
        static float Dreieck(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            static float K(Vector2 p, Vector2 a, Vector2 b) { var e = b - a; return (e.x * (p.y - a.y) - e.y * (p.x - a.x)) / e.magnitude; } float x = K(p, a, b), y = K(p, b, c), z = K(p, c, a); return Mathf.Max(Mathf.Min(x, Mathf.Min(y, z)), Mathf.Min(-x, Mathf.Min(-y, -z)));
        }
    }
}
