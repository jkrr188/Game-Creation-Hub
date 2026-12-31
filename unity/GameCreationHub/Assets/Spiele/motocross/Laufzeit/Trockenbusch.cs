using UnityEngine;

/// Was in der Roten Grube wächst: niedrige struppige Sträucher in Gruppen, trockene Grasbüschel und verwitterte Äste. Gezeichnet wie der Unterwuchs im Wald, also ohne ein Objekt je Strauch.
/// Früher standen hier zwei Meter breite Laubbüsche: Von oben lag jeder Zweig als helle, flache Platte da. Bild „trockenbusch“ aus unity/werkzeuge/waldstreu/trockenbusch.py, Plätze in Graskarte.cs
public static partial class Unterwuchs
{
    // ---------- Stellschrauben ----------
    /// Sträucher je Quadratmeter an der dichtesten Stelle; dieselbe Dichte und Saat in allen Stufen, damit beim Wechsel nichts springt
    const float BUSCH = .55f, BUSCH_NAH = 13, BUSCH_MITTE = 40, BUSCH_WEIT = 125, HORST = 1.3f, HORST_NAH = 20;
    public static Sorte[] TrockenNah() => new[]
    {
        new Sorte { name = "Strauch", marke = BEEREN, saat = 200, jeQm = BUSCH, bis = BUSCH_NAH, formen = Vier(i => Strauch(i, 0)) },
        new Sorte { name = "Grashorst", marke = KLEINES, saat = 220, jeQm = HORST, bis = HORST_NAH, formen = Vier(i => Horst(i, 5)) },
        new Sorte { name = "Dürrer Ast", marke = KLEINES, saat = 240, jeQm = .10f, bis = 24, formen = Vier(Reisig) },
    };
    public static Sorte[] TrockenMitte() => new[]
    {
        new Sorte { name = "Strauch", marke = BEEREN, saat = 200, jeQm = BUSCH, von = BUSCH_NAH, bis = BUSCH_MITTE, formen = Vier(i => Strauch(i, 1)) },
        new Sorte { name = "Grashorst", marke = KLEINES, saat = 220, jeQm = HORST, von = HORST_NAH, bis = 62, formen = Vier(i => Horst(i, 2)) },
    };
    public static Sorte[] TrockenFern() => new[] { new Sorte { name = "Strauch", marke = BEEREN, saat = 200, jeQm = BUSCH, von = BUSCH_MITTE, bis = BUSCH_WEIT, formen = Vier(i => Strauch(i, 2)) } };
    /// Dieselben Sträucher noch einmal grob, nur für den Schatten: Ohne ihn schwebten sie über dem hellen Lehm
    public static Sorte[] TrockenSchatten() => new[] { new Sorte { name = "Strauch", marke = BEEREN, saat = 200, jeQm = BUSCH, bis = 26, formen = Vier(i => Strauch(i, 2)) } };

    // ---------- Felder im Bild (0…1, unten links ist 0) ----------
    static readonly Vector4 ZWEIG = new(0, .5f, .5f, .5f), DUERR = new(.5f, .5f, .5f, .5f), HALME = new(0, 0, .5f, .5f), DICKICHT = new(.5f, .25f, .25f, .25f), STREU = new(.75f, .25f, .25f, .25f), ASTWERK = new(.5f, 0, .25f, .25f), TOTHOLZ = new(.75f, 0, .25f, .25f);

    static Vector3 Eins(Vector3 v) => v * (1 / Mathf.Sqrt(v.x * v.x + v.y * v.y + v.z * v.z + 1e-12f));
    /// Ein Zweig vom Fuß in eine Richtung; rolle dreht seine Fläche um die eigene Achse, außen hängt er etwas. Die Normalen zeigen wie auf einer Kugel, sonst sieht man im Licht jede Fläche einzeln
    static void Trieb(Form o, Vector4 bild, Vector3 fuss, Vector3 weg, float rolle, float lang, float breit, float haengt, int teile, bool spiegel)
    {
        Vector3 quer = Eins(new(weg.z, 0, weg.x * -1)), auf = new(weg.y * quer.z - weg.z * quer.y, weg.z * quer.x - weg.x * quer.z, weg.x * quer.y - weg.y * quer.x); Vector3 seite = quer * Mathf.Cos(rolle) + auf * Mathf.Sin(rolle); int ab = o.v.Count;
        for (int j = 0; j <= teile; j++) for (int i = 0; i < 2; i++)
        {
            float t = j / (float)teile, x = i - .5f; var p = fuss + weg * (lang * t) + seite * (x * breit) - Vector3.up * (haengt * t * t * lang); Punkt(o, p, weg * (.35f + .5f * t) + seite * (x * .5f) + Vector3.up * .55f, Uv(bild, spiegel ? 1 - i : i, t));
        }
        for (int j = 0; j < teile; j++) Viereck(o, ab + j * 2, ab + j * 2 + 1, ab + j * 2 + 2, ab + j * 2 + 3);
    }
    /// Dürres Laub unter dem Strauch. Es verdeckt die Stelle, an der die Zweige aus dem Boden kommen
    static void Laubstreu(Form o, float weit, float dreh)
    {
        int ab = o.v.Count; float c = Mathf.Cos(dreh) * weit, s = Mathf.Sin(dreh) * weit; for (int j = 0; j < 2; j++) for (int i = 0; i < 2; i++) { float x = i * 2 - 1, z = j * 2 - 1; Punkt(o, new(x * c - z * s, .012f, x * s + z * c), Vector3.up, Uv(STREU, i, j)); } Viereck(o, ab, ab + 1, ab + 2, ab + 3);
    }
    /// Dichter Kern: eine buckelige Kuppe voller Blättchen. Ohne sie sah man von oben zwischen den Zweigen hindurch auf den Boden
    static void Kern(Form o, Wuerfel z, float weit, float hoch, int ecken, int ringe)
    {
        int ab = o.v.Count; float dreh = z.Z(0, 6.28f); Punkt(o, new(0, hoch, 0), Vector3.up, Uv(DICKICHT, .5f, .5f)); for (int j = 1; j <= ringe; j++) for (int k = 0; k < ecken; k++)
        {
            float t = j / (float)ringe, h = 1.45f * t, w = dreh + (k + z.Z(-.22f, .22f)) * 6.2832f / ecken, r = Mathf.Sin(h) * z.Z(.84f, 1.14f); Vector3 n = new(Mathf.Cos(w), 0, Mathf.Sin(w)); Punkt(o, n * (r * weit) + Vector3.up * (hoch * (Mathf.Cos(h) * z.Z(.86f, 1.08f)) - .03f * t), n * Mathf.Sin(h) + Vector3.up * (.35f + Mathf.Cos(h)), Uv(DICKICHT, .5f + n.x * t * .49f, .5f + n.z * t * .49f));
        }
        for (int k = 0; k < ecken; k++) { int b = (k + 1) % ecken; o.d.Add(ab); o.d.Add(ab + 1 + b); o.d.Add(ab + 1 + k); for (int j = 0; j < ringe - 1; j++) Viereck(o, ab + 1 + j * ecken + b, ab + 1 + j * ecken + k, ab + 1 + (j + 1) * ecken + b, ab + 1 + (j + 1) * ecken + k); }
    }
    /// 45 bis 80 cm hoch und breiter als hoch. Die Zweige stehen gleichmäßig auf einer halben Kugel verteilt, jeder um seine Achse gedreht: So ist er von der Seite und von oben gleich dicht
    static Form Strauch(int saat, int stufe)
    {
        var o = new Form(); var z = new Wuerfel(saat + 50); float weit = .38f + .065f * saat, hoch = saat == 3 ? .74f : .44f + .055f * saat, dreh = z.Z(0, 6.28f); int zweige = stufe == 0 ? 19 : stufe == 1 ? 12 : 6; bool karg = saat == 2;
        Laubstreu(o, weit * 1.45f, dreh); Kern(o, z, weit * (stufe == 0 ? .56f : stufe == 1 ? .64f : .90f), hoch * (stufe == 0 ? .54f : stufe == 1 ? .60f : .82f), 7 - stufe, stufe == 0 ? 3 : 2);
        for (int k = 0; k < zweige; k++)
        {
            float y = .10f + .86f * (k + .5f) / zweige, r = Mathf.Sqrt(1 - y * y), w = dreh + k * 2.39996f + z.Z(-.25f, .25f), lang = (weit * r + hoch * y) * z.Z(.88f, 1.22f) * (stufe == 2 ? 1.08f : 1); Vector3 weg = Eins(new(Mathf.Cos(w) * r, y, Mathf.Sin(w) * r)); bool duerr = karg ? z.Z() < .75f : z.Z() < .22f;
            Trieb(o, stufe == 0 && karg && k % 5 == 0 ? ASTWERK : duerr ? DUERR : ZWEIG, weg * (lang * -.04f) - Vector3.up * .02f, weg, z.Z(-1.1f, 1.1f), lang, lang * (stufe == 2 ? 1.15f : .95f), .10f + .12f * r, stufe == 0 ? 2 : 1, z.Z() > .5f);
        }
        return o;
    }
    /// Trockener Horst, die Halme fallen nach außen
    static Form Horst(int saat, int karten)
    {
        var o = new Form(); var z = new Wuerfel(saat + 60); float dreh = z.Z(0, 6.28f), hoch = .26f + .055f * saat; for (int k = 0; k < karten; k++) { float w = dreh + k * (karten > 2 ? 6.2832f / karten : 1.6f) + z.Z(-.3f, .3f); if (karten > 2) Karte(o, HALME, w, hoch * z.Z(1.1f, 1.5f), hoch * z.Z(.82f, 1.15f), .01f, k % 2 == 0 ? .75f : .30f, z.Z() > .5f); else Trieb(o, HALME, Vector3.up * -.02f, Eins(new(Mathf.Cos(w) * .3f, 1, Mathf.Sin(w) * .3f)), 0, hoch * 1.05f, hoch * 1.5f, 0, 1, k == 1); } return o;
    }
    /// Verwitterter Ast: zwei liegen krumm am Boden, zwei stecken als kahles Gerippe schräg im Lehm
    static Form Reisig(int saat)
    {
        if (saat % 2 == 0) return Ast(saat, TOTHOLZ); var o = new Form(); var z = new Wuerfel(saat + 70); float dreh = z.Z(0, 6.28f), hoch = .55f + .10f * saat; for (int k = 0; k < 4; k++) { float w = dreh + k * 1.7f; Trieb(o, ASTWERK, Vector3.up * -.03f, Eins(new(Mathf.Cos(w) * .55f, 1 - .15f * k, Mathf.Sin(w) * .55f)), z.Z(-.8f, .8f), hoch * z.Z(.8f, 1.1f), hoch, .05f, 1, k % 2 == 1); } return o;
    }
}
