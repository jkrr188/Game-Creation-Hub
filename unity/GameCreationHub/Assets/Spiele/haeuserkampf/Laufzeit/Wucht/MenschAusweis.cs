using Kampf;
using UnityEngine;
using static Kampf.Zeichner;

/// Der Dienstausweis: erscheint still neben der Bildmitte, wenn man vor jemandem steht, der liegt
public class MenschAusweis
{
    const float WARTE = .35f, HALT = .9f, KARTE = 136, FOTO_B = 78, FOTO_H = 98;
    MenschAkte akte;
    float da, halt, hin, sperre, hoehe;
    static Texture2D foto;

    /// Linke obere Ecke der Spalte rechts der Bildmitte und ihre Breite
    public static Rect Spalte { get { float x = B / 2 + 210; return new Rect(x, H * .5f - 130, Mathf.Min(520, B - 52 - x), 0); } }
    /// Unterkante der Karte, oder der Anfang der Spalte, wenn keine da ist
    public float Unten => akte != null && da > 0 ? Spalte.y + KARTE + hoehe + 14 : Spalte.y + KARTE;

    /// blick = wen der Spieler gerade ansieht (null = niemanden)
    public void Schritt(MenschAkte blick, float dt)
    {
        sperre -= dt;
        if (akte != null)
        {
            halt = blick == akte ? HALT : halt - dt;
            da = Mathf.MoveTowards(da, halt > 0 ? 1 : 0, dt * (halt > 0 ? 1.6f : 2.2f));
            if (da > 0 || halt > 0) return;
            akte.wieder = Time.time + 45;
            akte = null;
            sperre = 4; // nicht von einem zum nächsten blättern
        }
        else if (blick == null || sperre > 0 || Time.time < blick.wieder) hin = 0;
        else if ((hin += dt) > WARTE) { akte = blick; halt = HALT; da = hin = 0; }
    }
    public void Weg() { akte = null; da = hin = 0; }

    public void Zeichne()
    {
        if (akte == null || da <= 0) return;
        var s = Spalte;
        float a = da * da * (3 - 2 * da), b = s.width, x = s.x, y = s.y + (1 - a) * 6;
        var papier = new Color(.80f, .79f, .74f);
        Flaeche(new Rect(x, y, b, KARTE), papier.Mit(.94f * a));
        Flaeche(new Rect(x, y, b, 24), Nacht.Mit(.9f * a), false);
        Text(x + 14, y + 12.5f, "KORDON", 15, Papier.Mit(.9f * a), Schnitt.Fett);
        Text(x + b - 14, y + 12.5f, "Dienstausweis", 14, Papier.Mit(.7f * a), Schnitt.Normal, Rand.Rechts);
        Foto(new Rect(x + 14, y + 31, FOTO_B, FOTO_H), a);
        float tx = x + 14 + FOTO_B + 18, platz = b - (tx - x) - 14;
        string name = akte.person.name;
        float g = 27, breit = Breite(name, g, Schnitt.Halbfett);
        if (breit > platz) g *= platz / breit; // lieber kleiner als abgeschnitten
        Text(tx, y + 54, name, g, Nacht.Mit(a), Schnitt.Halbfett, Rand.Links, false, platz);
        Text(tx, y + 84, akte.alter, 20, Nacht.Mit(.85f * a));
        Text(tx, y + 110, akte.nummer, 16, Nacht.Mit(.6f * a));
        // erst messen, dann der Grund, dann die Schrift
        hoehe = Absatz(x + 16, y, b - 32, akte.person.leben, 21, Color.clear) + 24;
        Flaeche(new Rect(x, y + KARTE, b, hoehe), Color.black.Mit(.62f * a), false);
        Absatz(x + 16, y + KARTE + 11, b - 32, akte.person.leben, 21, Papier.Mit(.95f * a));
    }

    static void Foto(Rect r, float a)
    {
        if (Event.current.type != EventType.Repaint) return;
        if (!foto) foto = Passbild();
        GUI.color = new Color(1, 1, 1, a);
        GUI.DrawTexture(new Rect(Mathf.Round(r.x * S), Mathf.Round(r.y * S), Mathf.Round(r.width * S), Mathf.Round(r.height * S)), foto);
        GUI.color = Color.white;
    }
    /// Graues Passbild: Kopf mit Dienstmütze, für alle dasselbe
    static Texture2D Passbild()
    {
        const int W = 156, HO = 196;
        var t = new Texture2D(W, HO, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        var p = new Color32[W * HO];
        static float Ei(float x, float y, float mx, float my, float rx, float ry, float weich) => Mathf.Clamp01((1 - Mathf.Sqrt((x - mx) * (x - mx) / (rx * rx) + (y - my) * (y - my) / (ry * ry))) / weich);
        for (int j = 0; j < HO; j++) for (int i = 0; i < W; i++)
        {
            float x = (i + .5f) / W * 2 - 1, y = (j + .5f) / HO * 2.5f - 1.25f; // y nach oben
            float v = .66f - .10f * (x * x + y * y) + .03f * x;
            v = Mathf.Lerp(v, .17f + .05f * x, Ei(x, y, 0, -1.32f, .86f, .78f, .05f)); // Schultern
            v = Mathf.Lerp(v, .36f, Mathf.Clamp01((.20f - Mathf.Abs(x)) * 30) * (y > -.75f && y < -.2f ? 1 : 0)); // Hals
            float kopf = Ei(x, y, 0, .06f, .41f, .58f, .06f);
            v = Mathf.Lerp(v, .47f - .10f * x - .05f * y, kopf);
            v = Mathf.Lerp(v, .31f, kopf * Mathf.Max(Ei(x, y, -.16f, .10f, .13f, .07f, .9f), Ei(x, y, .16f, .10f, .13f, .07f, .9f))); // Augenhöhlen
            v = Mathf.Lerp(v, .34f, kopf * Ei(x, y, 0, -.25f, .15f, .045f, .9f)); // Mund
            if (y > .36f) v = Mathf.Lerp(v, .13f + .04f * x, Ei(x, y, 0, .50f, .60f, .38f, .05f)); // Mütze
            v = Mathf.Lerp(v, .07f, Ei(x, y, 0, .36f, .47f, .085f, .15f)); // Schirm
            v += (((i * 73 ^ j * 151) * 2654435761u >> 24) / 255f - .5f) * .035f; // Korn
            byte k = (byte)(255 * Mathf.Clamp01(v));
            p[j * W + i] = new Color32(k, k, (byte)(k * .97f), 255);
        }
        t.SetPixels32(p);
        t.Apply(false, true);
        return t;
    }
}
