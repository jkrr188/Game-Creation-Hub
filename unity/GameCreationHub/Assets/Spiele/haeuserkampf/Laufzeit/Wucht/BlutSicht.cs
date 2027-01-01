using UnityEngine;

/// Ein paar Tropfen auf dem Blick nach einem Treffer aus nächster Nähe: rinnen ruckweise ein Stück, verblassen. Liegt hinter der Anzeige
/// (GUI.depth) und lässt die Bildmitte frei. Ohne Tropfen ist das Bauteil abgeschaltet und kostet nichts
public class BlutSicht : MonoBehaviour
{
    const int ZAHL = 14, KANTE = 96;
    struct Tropf { public float x, y, von, gross, alter, dauer, tempo, warte, schief; public int bild; }
    readonly Tropf[] t = new Tropf[ZAHL];
    int nr;
    // weich = unscharf vor dem Auge · grob = Retro · hart = Comic
    Texture2D[] weich, grob, hart;
    Texture2D spur;

    void Awake()
    {
        useGUILayout = false;
        enabled = false;
        weich = new Texture2D[3]; grob = new Texture2D[3]; hart = new Texture2D[3];
        for (int i = 0; i < 3; i++) { weich[i] = Bild(KANTE, i, .30f); grob[i] = Bild(12, i, .2f); hart[i] = Bild(KANTE, i, .02f); grob[i].filterMode = FilterMode.Point; }
        spur = new Texture2D(16, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "blut_spur" };
        var p = new Color32[16 * 32];
        for (int j = 0; j < 32; j++) for (int i = 0; i < 16; i++) { float q = Mathf.Abs(i - 7.5f) / 8; p[j * 16 + i] = new Color(.3f, .02f, .018f, Mathf.Clamp01(1 - q * q * 1.1f) * Mathf.Lerp(.55f, .08f, j / 31f)); }
        spur.SetPixels32(p);
        spur.Apply(false, true);
    }
    void OnDestroy() { foreach (var r in new[] { weich, grob, hart }) foreach (var b in r) Destroy(b); Destroy(spur); }

    /// Unregelmäßiger Tropfen, zum Rand dunkler, mit hellem Rest oben; weich = Breite des Randes
    static Texture2D Bild(int g, int saat, float weich)
    {
        var p = new Color32[g * g];
        for (int j = 0; j < g; j++)
            for (int i = 0; i < g; i++)
            {
                float x = (i + .5f) / g * 2 - 1, y = (j + .5f) / g * 2 - 1, w = Mathf.Atan2(y, x);
                float rand = .52f + .06f * Mathf.Sin(w * 2 + saat * 2.1f) + .05f * Mathf.Sin(w * 3 + saat * 4.7f), d = Mathf.Sqrt(x * x + y * y) / rand;
                // kleiner Nebentropfen
                float nx = x - .78f * Mathf.Cos(saat * 2.3f + 1), ny = y - .78f * Mathf.Sin(saat * 2.3f + 1), d2 = Mathf.Sqrt(nx * nx + ny * ny) / .11f;
                float a = Mathf.Max(Mathf.SmoothStep(0, 1, (1 - d) / weich + .5f), .8f * Mathf.SmoothStep(0, 1, (1 - d2) / (weich * 2) + .5f));
                float aussen = Mathf.Clamp01(Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) * 8 - 7), kern = Mathf.Clamp01(1 - d), hell = Mathf.Clamp01(1 - ((x + .12f) * (x + .12f) + (y - .24f) * (y - .24f)) * 9) * .1f;
                p[j * g + i] = new Color(Mathf.Lerp(.24f, .38f, kern) + hell, .018f + hell * .4f, .015f + hell * .35f, a * (1 - aussen) * Mathf.Lerp(.95f, .74f, kern));
            }
        var t = new Texture2D(g, g, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "blut_sicht" };
        t.SetPixels32(p);
        t.Apply(false, true);
        return t;
    }

    public void Spritz(int zahl)
    {
        for (int i = 0; i < zahl; i++)
        {
            ref var n = ref t[nr = (nr + 1) % ZAHL];
            // Rand des Blicks: Mitte und Zielpunkt bleiben frei
            float w = Random.value * 6.283f, r = Random.Range(.33f, .6f);
            n.x = .5f + Mathf.Cos(w) * r * .85f;
            n.y = n.von = Mathf.Clamp(.5f + Mathf.Sin(w) * r * .8f, .04f, .9f);
            float k = Random.value;
            n.gross = Mathf.Lerp(.01f, .06f, k * k);
            n.alter = 0;
            n.dauer = Random.Range(3.5f, 7);
            n.warte = Random.Range(.25f, 1.2f);
            // nur die schweren laufen
            n.tempo = n.gross > .022f ? n.gross * Random.Range(.9f, 1.9f) : 0;
            n.schief = Random.value * 9;
            n.bild = Random.Range(0, 3);
        }
        enabled = true;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        bool da = false;
        for (int i = 0; i < ZAHL; i++)
        {
            ref var n = ref t[i];
            if (n.dauer <= 0) continue;
            n.alter += dt;
            if (n.alter >= n.dauer) { n.dauer = 0; continue; }
            da = true;
            if (n.tempo <= 0 || n.alter < n.warte) continue;
            float ruck = Mathf.Max(0, Mathf.Sin(n.alter * 2.3f + n.schief) + .35f), matt = 1 - n.alter / n.dauer;
            n.y += n.tempo * ruck * matt * dt;
        }
        if (!da) enabled = false;
    }

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        GUI.depth = 100;
        float b = Screen.width, h = Screen.height;
        string stil = Stil.Schalter.Aktuell;
        bool retro = stil == Stil.Schalter.RETRO;
        var bilder = retro ? grob : stil == Stil.Schalter.COMIC ? hart : weich;
        var alt = GUI.color;
        for (int i = 0; i < ZAHL; i++)
        {
            ref var n = ref t[i];
            if (n.dauer <= 0) continue;
            float u = n.alter / n.dauer, a = .8f * Mathf.Clamp01(n.alter * 25) * (1 - Mathf.SmoothStep(0, 1, (u - .35f) / .65f)), g = n.gross * h * 2, x = n.x * b, y = n.y * h, lauf = y - n.von * h;
            if (retro) { float q = Mathf.Max(1, Mathf.Round(h / 360)); x = Mathf.Round(x / q) * q; y = Mathf.Round(y / q) * q; }
            GUI.color = new Color(1, 1, 1, a);
            if (lauf > 1) GUI.DrawTexture(new Rect(x - g * .16f, y - lauf, g * .32f, lauf), spur);
            // läuft er, zieht er sich in die Länge
            float lang = g * (1 + Mathf.Min(.35f, lauf / (g + 1) * .3f));
            GUI.DrawTexture(new Rect(x - g / 2, y - lang / 2, g, lang), bilder[n.bild]);
        }
        GUI.color = alt;
    }
}
