using System;
using System.Threading.Tasks;
using UnityEngine;

/// Werkstoffe aus den gerechneten Blutbildern. Gerechnet wird einmal je Programmstart in einem eigenen Faden, hochgeladen ein Bild je Bild.
/// Jeder Werkstoff ist eine Kopie des eingebauten Blut-Aufklebers (loch_blut): gleicher Shader, gleiche Schlüsselwörter, nur andere Bilder
public static class BlutStoffe
{
    static readonly int FARBE = Shader.PropertyToID("_BaseColorMap"), NORMAL = Shader.PropertyToID("_NormalMap"), GLATT = Shader.PropertyToID("_Smoothness"), TON = Shader.PropertyToID("_BaseColor");
    // Kern, Fein, Wurf, Tropfen, Lache, Schleif, Lauf
    static readonly float[] GLAETTE = { .68f, .5f, .55f, .72f, .9f, .45f, .8f };
    static Task<BlutBild[]> arbeit;
    static Material[][] stoffe;
    static int fertig;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Anfang() { arbeit = null; stoffe = null; fertig = 0; }

    public static void Beginne()
    {
        // Werkstoffe überleben den Szenenwechsel; hat sie doch jemand weggeräumt, wird neu gerechnet
        if (stoffe != null && Array.TrueForAll(stoffe, r => Array.TrueForAll(r, m => m))) return;
        if (arbeit != null) return; // rechnet noch oder wird gerade hochgeladen
        fertig = 0;
        stoffe = null;
        arbeit = Task.Run(() =>
        {
            int n = 0, k = 0;
            foreach (int v in BlutBild.VARIANTEN) n += v;
            var b = new BlutBild[n];
            for (int a = 0; a < BlutBild.VARIANTEN.Length; a++) for (int v = 0; v < BlutBild.VARIANTEN[a]; v++) b[k++] = new BlutBild((BlutBild.Art)a, v);
            return b;
        });
    }

    static Material[][] neu;
    /// Je Bild einmal: true, sobald alles da ist
    public static bool Weiter(Material vorlage)
    {
        if (stoffe != null) return true;
        if (arbeit == null || !arbeit.IsCompleted || !vorlage) return false;
        if (arbeit.IsFaulted) { Debug.LogError("BLUT Bilder: " + arbeit.Exception?.GetBaseException()); arbeit = null; return false; }
        var alle = arbeit.Result;
        if (fertig == 0) { neu = new Material[BlutBild.VARIANTEN.Length][]; for (int a = 0; a < neu.Length; a++) neu[a] = new Material[BlutBild.VARIANTEN[a]]; }
        var b = alle[fertig];
        var m = new Material(vorlage) { name = $"blut_{b.art}{b.nr}" };
        m.SetTexture(FARBE, Bild(b.g, b.farbe, false));
        m.SetTexture(NORMAL, Bild(b.g, b.normal, true));
        m.SetFloat(GLATT, GLAETTE[(int)b.art]);
        m.SetColor(TON, Color.white);
        neu[(int)b.art][b.nr] = m;
        alle[fertig] = null;
        if (++fertig < alle.Length) return false;
        stoffe = neu;
        neu = null;
        arbeit = null;
        return true;
    }
    static Texture2D Bild(int g, Color32[] p, bool linear)
    {
        var t = new Texture2D(g, g, TextureFormat.RGBA32, true, linear) { name = "blut", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
        t.SetPixels32(p);
        t.Apply(true, true);
        return t;
    }

    /// Zufällige Variante; null, solange noch gerechnet wird
    public static Material Hol(BlutBild.Art a) => stoffe == null ? null : stoffe[(int)a][UnityEngine.Random.Range(0, stoffe[(int)a].Length)];
    /// Eigene Kopie, die nachdunkeln darf
    public static Material Lache(int nr) => new(stoffe[(int)BlutBild.Art.Lache][nr % stoffe[(int)BlutBild.Art.Lache].Length]) { name = "blut_Lache_eigen" };
    /// alter 0 = frisch, 1 = angetrocknet: dunkler, brauner, matter
    public static void Altere(Material m, float alter)
    {
        m.SetColor(TON, Color.Lerp(Color.white, new Color(.52f, .6f, .6f), alter));
        m.SetFloat(GLATT, Mathf.Lerp(.9f, .62f, alter));
    }
}
