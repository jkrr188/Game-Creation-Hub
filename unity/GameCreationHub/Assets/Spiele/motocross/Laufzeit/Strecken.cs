using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Was Menü und Karriere über eine Strecke wissen. Jede Strecke hat ihre eigene Unity-Szene mit eigenem Licht und eigener Kulisse
public class StreckenInfo { public string id, name, ort, text, szene; }

public static class Strecken
{
    const string ORDNER = "Assets/Spiele/motocross/";
    public static readonly StreckenInfo[] Alle =
    {
        new() { id = "heide", name = "Waldheide", ort = "Abend", text = "Zwölf Sprünge über Hügel und durch den Wald.", szene = ORDNER + "Motocross.unity" },
        new() { id = "grube", name = "Rote Grube", ort = "Goldene Stunde", text = "Enge Anlieger und Sprünge im Takt zwischen roten Lehmwänden.", szene = ORDNER + "RoteGrube.unity" },
        new() { id = "wald", name = "Waldkessel", ort = "Nebelmorgen", text = "Step-ups, Wellen und Pfützen unter hohen Fichten im Dunst.", szene = ORDNER + "Waldkessel.unity" },
    };
    /// Kennung der Strecke, die gerade geladen ist
    public static string Aktiv = "heide";
    /// Nie null: Unbekannte Kennungen ergeben die Waldheide
    public static StreckenInfo Info(string id) => System.Array.Find(Alle, s => s.id == id) ?? Alle[0];
}

/// Alles, was eine Strecke von der anderen unterscheidet, für den Rechenkern in Strecke.cs. Wie sie aussieht, steht in Editor/MotocrossOrt.cs
public class Streckenplan
{
    public Abschnitt[] teile; public Dictionary<string, string> rollen = new(); // Aufgabe → Name des Hindernisses, siehe Strecke.Rolle
    public float breite = 6, bank = Strecke.NEIGUNG, steilrand = 2.2f, auslauf = Strecke.AUSLAUF; // halbe Fahrbahn, stärkste Querneigung, Wand außen am Anlieger, freie Strecke nach dem letzten Sprung einer Geraden
    public float richtung; // Himmelsrichtung der ersten Geraden in Grad, dreht die ganze Runde
    public bool achsen; // Runde über Geraden in Nord-Süd- und Ost-West-Richtung schließen statt über Paare
    public int lagerSeite = -1; public float lagerBei; // Fahrerlager: −1 links, 1 rechts neben der Bahn, so viele Meter hinter dem Start
    public Gelaendekern kern; // null = Hügel der Waldheide

    public static Streckenplan Fuer(string id) => id switch { "grube" => Grube(), "wald" => Wald(), _ => Heide() };

    static Abschnitt G(params Hindernis[] t) => new() { art = 'G', teile = t };
    static Abschnitt P(string paar, int seite, params Hindernis[] t) => new() { art = 'G', teile = t, paar = paar, seite = seite };
    static Abschnitt Frei(float lang, string paar = null, int seite = 0) => new() { art = 'G', lang = lang, teile = new Hindernis[0], paar = paar, seite = seite };
    static Abschnitt K(char art, float grad, float radius) => new() { art = art, a = grad, r = radius, teile = new Hindernis[0] };
    static Hindernis Tor() => new() { art = "start", ab = -28 };
    static Hindernis S(string name, float anlauf, float rampe, float h, float landeH = -1, bool voll = false) => new() { name = name, anlauf = anlauf, rampe = rampe, h = h, landeH = landeH, voll = voll };
    /// Lange runde Wellen zum Drüberrollen. Anders als beim Waschbrett geht hier das ganze Motorrad mit
    static Hindernis Wellen(string name, float anlauf, int n, float lang, float h) => new() { art = "wellen", name = name, anlauf = anlauf, n = n, welle = lang, h = h, schluck = .12f };

    /// Rampen sind lang und flach, weil man sie mit 90 bis 125 km/h trifft: steiler hieße nur höher und länger in der Luft
    static Streckenplan Heide() => new()
    {
        achsen = true,
        teile = new[]
        {
            G(Tor(), S("Holeshot", 54, 15, 2, voll: true)),
            K('R', 90, 27),
            G(S("Bergsprung", 40, 13, 1.9f, 3.2f, true), S("Klippe", 38, 13, 2, 2.6f, true)),
            K('R', 172, 23),
            G(new Hindernis { art = "wellen", name = "Waschbrett", anlauf = 22, n = 9, welle = 3.2f, h = .5f }, S("Whip-Table", 30, 12, 2.4f, voll: true)),
            K('L', 164, 25),
            G(S("Rhythmus 1", 30, 10, 1.4f, 2, true), S("Rhythmus 2", 24, 10, 1.2f, 2, true), S("Rhythmus 3", 24, 10, 1.2f, 2, true)),
            K('R', 82, 34),
            G(S("Waldsprung", 30, 11, 1.7f, 2.2f, true), S("Talsprung", 26, 11, 1.4f, 2.2f)),
            K('R', 90, 27),
            G(S("Vollgas-Sprung", 66, 16, 2.8f, 3, true)),
            K('R', 30, 56), Frei(10), K('L', 60, 56), Frei(10), K('R', 30, 56),
            Frei(52), K('R', 90, 28),
            G(S("Weitsprung", 28, 14, 2f, 2.7f), S("Zielsprung", 25, 13, 1.8f, 2.4f, true)),
        },
        rollen = new() { ["erster"] = "Holeshot", ["tisch"] = "Whip-Table", ["klippe"] = "Klippe", ["gross"] = "Vollgas-Sprung", ["wald"] = "Waldsprung", ["weit"] = "Weitsprung", ["ziel"] = "Zielsprung", ["wellen"] = "Waschbrett" },
    };

    /// Lehmgrube: zwei gleiche Hälften aus langer Geraden, engem Anlieger, hinunter in den Kessel, Gegenkurve und wieder heraus. Kurze Sprünge im Takt
    static Streckenplan Grube() => new()
    {
        breite = 7, bank = .55f, steilrand = 2.6f, auslauf = 28, lagerBei = 118, kern = new Grubenkern(),
        teile = new[]
        {
            P("lang", 0, Tor(), S("Erdrutsch", 45, 13, 1.9f, 2.4f, true), S("Takt 1", 20, 10, 1.3f, 1.8f, true), S("Takt 2", 18, 10, 1.2f, 1.8f, true)),
            K('R', 140, 27),
            P("runter", 0, S("Grubensprung", 32, 13, 2.2f, 2.8f, true), S("Takt 3", 20, 10, 1.3f, 1.8f, true)),
            K('L', 100, 28),
            P("rauf", 0, S("Kante", 30, 12, 1.9f, 3f, true), Wellen("Baggerwellen", 14, 5, 13, .55f)),
            K('R', 140, 27),
            P("lang", 1, S("Roter Riese", 50, 16, 3f, 3.6f, true), S("Takt 4", 24, 10, 1.3f, 1.8f, true), S("Takt 5", 18, 10, 1.2f, 1.8f, true)),
            K('R', 140, 27),
            P("runter", 1, S("Lehmflug", 32, 12, 2f, 2.6f, true), S("Takt 6", 20, 10, 1.3f, 1.8f, true)),
            K('L', 100, 28),
            P("rauf", 1, S("Raus hier", 32, 13, 2.1f, 3f, true), S("Takt 7", 20, 10, 1.3f, 1.8f, true)),
            K('R', 140, 27),
            Frei(40, "lang", 0),
        },
        rollen = new() { ["erster"] = "Erdrutsch", ["tisch"] = "Roter Riese", ["klippe"] = "Kante", ["gross"] = "Grubensprung", ["wald"] = "Takt 1", ["weit"] = "Lehmflug", ["ziel"] = "Raus hier", ["wellen"] = "Baggerwellen" },
    };

    /// Nasser Waldkessel: bergauf mit zwei Step-ups, weite Linkskehre, schräg zurück, viele Wellen quer durch den Grund, bergab der große Sprung
    static Streckenplan Wald() => new()
    {
        breite = 6.5f, bank = .5f, auslauf = 28, richtung = 90, lagerSeite = 1, lagerBei = 118, kern = new Waldkern(),
        teile = new[]
        {
            P("lang", 0, Tor(), S("Wurzelsprung", 44, 13, 1.8f, 2.8f, true), S("Hochstand", 26, 14, 2.2f, 3.6f, true), Wellen("Wurzelwellen", 18, 3, 14, .6f)),
            K('L', 150, 27),
            P("schraeg", 0, S("Schneise", 40, 13, 2.2f, 2.7f, true)),
            K('R', 90, 27),
            P("quer", 0, S("Windwurf", 32, 12, 1.8f, 2.4f, true), Wellen("Kesselwellen", 18, 9, 14, .62f)),
            K('L', 120, 27),
            P("lang", 1, S("Baumwipfel", 30, 16, 2.8f, 3.4f, true), S("Farnhüpfer", 22, 11, 1.4f, 2f, true), S("Moosbuckel", 20, 10, 1.2f, 1.8f, true)),
            K('L', 150, 27),
            P("schraeg", 1, S("Kesselrand", 40, 13, 2f, 3f, true)),
            K('R', 90, 27),
            P("quer", 1, S("Nebelflug", 24, 12, 1.8f, 2.4f, true), S("Lichtung", 22, 10, 1.3f, 1.8f, true), Wellen("Hohlweg", 14, 2, 14, .6f)),
            K('L', 120, 27),
            Frei(40, "lang", 0),
        },
        rollen = new() { ["erster"] = "Wurzelsprung", ["tisch"] = "Baumwipfel", ["klippe"] = "Hochstand", ["gross"] = "Schneise", ["wald"] = "Farnhüpfer", ["weit"] = "Kesselrand", ["ziel"] = "Nebelflug", ["wellen"] = "Kesselwellen" },
    };
}

/// Gelände unter und neben einer Strecke. Neu() bekommt in jedem Planungsdurchgang den Verlauf, danach fragen alle nur noch Höhen ab
public abstract class Gelaendekern
{
    protected Punkt[] pts; protected float cx, cz; float[] hx, hz; // hx, hz = Hülle: das kleinste Vieleck ohne Dellen um die ganze Strecke
    public virtual void Neu(Punkt[] p, float W, string id)
    {
        pts = p; var q = p.Where((_, i) => i % 6 == 0).OrderBy(a => a.x).ThenBy(a => a.z).ToArray(); var h = new List<Punkt>();
        for (int runde = 0; runde < 2; runde++)
        {
            int ab = h.Count; foreach (var a in runde == 0 ? q : q.Reverse())
            {
                while (h.Count >= ab + 2 && (h[^1].x - h[^2].x) * (a.z - h[^2].z) - (h[^1].z - h[^2].z) * (a.x - h[^2].x) <= .01f) h.RemoveAt(h.Count - 1);
                h.Add(a);
            }
            h.RemoveAt(h.Count - 1);
        }
        hx = h.Select(a => a.x).ToArray(); hz = h.Select(a => a.z).ToArray(); cx = (hx.Min() + hx.Max()) / 2; cz = (hz.Min() + hz.Max()) / 2;
    }
    /// Abstand zur Hülle in Metern: außen positiv, innen negativ
    public float Huelle(float x, float z)
    {
        float d = 1e9f, tief = -1e9f; int n = hx.Length;
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n; float ex = hx[j] - hx[i], ez = hz[j] - hz[i], px = x - hx[i], pz = z - hz[i], l = Mathf.Sqrt(ex * ex + ez * ez), t = Mathf.Clamp01((px * ex + pz * ez) / (l * l));
            float ax = px - ex * t, az = pz - ez * t; d = Mathf.Min(d, ax * ax + az * az); tief = Mathf.Max(tief, (px * ez - pz * ex) / l); // Hülle läuft gegen den Uhrzeiger
        }
        return tief > 0 ? Mathf.Sqrt(d) : -Mathf.Sqrt(d);
    }
    /// Kanten der Hülle mit Außenrichtung und der Außenrichtung der nächsten Kante. Hülle läuft gegen den Uhrzeiger (von oben, x rechts, z oben)
    public IEnumerable<(Vector2 a, Vector2 b, float nx, float nz, float mx, float mz)> Kanten()
    {
        int n = hx.Length; (float x, float z) N(int i) { i %= n; int j = (i + 1) % n; float ex = hx[j] - hx[i], ez = hz[j] - hz[i], l = Mathf.Sqrt(ex * ex + ez * ez); return (ez / l, -ex / l); }
        for (int i = 0; i < n; i++) { int j = (i + 1) % n; var (nx, nz) = N(i); var (mx, mz) = N(i + 1); yield return (new(hx[i], hz[i]), new(hx[j], hz[j]), nx, nz, mx, mz); }
    }
    public float ZurStrecke(float x, float z) { float d = 1e9f; for (int i = 0; i < pts.Length; i += 4) { float dx = x - pts[i].x, dz = z - pts[i].z; d = Mathf.Min(d, dx * dx + dz * dz); } return Mathf.Sqrt(d); }
    protected static float Weich(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
    /// Höhe unter der Strecke und ringsum
    public abstract float Grund(float x, float z);
    /// Kommt nur neben der Strecke dazu, an der Fahrbahn auf null ausgeblendet
    public abstract float Huegel(float x, float z);
}

/// Abgebaute Lehmgrube: flacher Boden mit einem tieferen Kessel in der Mitte, ringsum senkrechte Wände in drei Stufen, dazwischen Abraumkegel
public class Grubenkern : Gelaendekern
{
    public const float ABSTAND = 30; // Fuß der ersten Wand, von der Hülle der Strecke aus
    /// Stufen der Wand: wo sie steht (Meter hinter dem Fuß), wie hoch sie ist
    public static readonly (float ab, float hoch)[] STUFEN = { (0, 7), (8.5f, 6), (17, 5) };
    public const float STEIL = 1.7f; // so viele Meter braucht eine Stufe bis oben
    /// Wo Stufe i an dieser Stelle beginnt, Meter hinter dem Fuß: Die Absätze sind verschieden breit
    public float Stufe(int i, float x, float z) => STUFEN[i].ab * (.8f + .5f * Bewuchs.Rausch(x * .025f, z * .025f, 214 + i));
    readonly List<Vector4> kegel = new(); // Mitte x, z, Höhe, Halbmesser

    public override void Neu(Punkt[] p, float W, string id)
    {
        base.Neu(p, W, id); kegel.Clear();
        for (int j = -7; j <= 7; j++) for (int i = -7; i <= 7; i++)
        {
            float x = cx + (i + .7f * (Bewuchs.Zahl(i, j, 201) - .5f)) * 34, z = cz + (j + .7f * (Bewuchs.Zahl(i, j, 202) - .5f)) * 34, h = 2.6f + 5f * Bewuchs.Zahl(i, j, 203), r = h * 1.75f;
            if (Bewuchs.Zahl(i, j, 204) > .62f || Huelle(x, z) > ABSTAND - r - 3 || ZurStrecke(x, z) < r + W + 9) continue; kegel.Add(new(x, z, h, r));
        }
    }
    /// Meter hinter dem Fuß der untersten Wand, mit Buchten und Regenrinnen
    public float HinterFuss(float x, float z) => Huelle(x, z) - ABSTAND - 9 * Bewuchs.Rausch(x * .017f, z * .017f, 211) - 2.2f * (Bewuchs.Rausch(x * .11f, z * .11f, 212) - .5f) - .9f * (Bewuchs.Rausch(x * .33f, z * .33f, 213) - .5f);
    public override float Grund(float x, float z)
    {
        float dx = x - cx, dz = z - cz, h = Strecke.BODEN + 2.4f * Mathf.Sin(x * .021f + .6f) * Mathf.Cos(z * .018f + 1.1f) + 1.0f * Mathf.Sin((x - z) * .033f) - 7.5f * Mathf.Exp(-(dx * dx + dz * dz) / (95 * 95));
        if (Huelle(x, z) < ABSTAND - 8) return h; float d = HinterFuss(x, z);
        h += 1.6f * Weich(-9, 0, d); // Schuttfuß vor der Wand
        for (int i = 0; i < STUFEN.Length; i++) { float a = Stufe(i, x, z); h += STUFEN[i].hoch * Weich(a, a + STEIL, d); }
        return h + Mathf.Min(Mathf.Max(0, d - 20) * .09f, 6) + 2.5f * Weich(18, 40, d) * (Bewuchs.Rausch(x * .03f, z * .03f, 219) - .3f);
    }
    public override float Huegel(float x, float z)
    {
        float h = .5f * Bewuchs.Rausch(x * .07f, z * .07f, 221); foreach (var k in kegel) { float dx = x - k.x, dz = z - k.y, r = Mathf.Sqrt(dx * dx + dz * dz); if (r > k.w * 1.3f) continue; r += (Bewuchs.Rausch(x * .22f, z * .22f, 222) - .5f) * 1.8f; float t = Mathf.Clamp01(1 - r / k.w); h = Mathf.Max(h, k.z * (t < .85f ? t : .85f + (t - .85f) * .45f)); } return h;
    }
}

/// Waldkessel: Der Boden steigt nach Osten an, ringsum stehen runde bewaldete Hänge, dazwischen Buckel und Senken
public class Waldkern : Gelaendekern
{
    public override float Grund(float x, float z)
    {
        float h = Strecke.BODEN + 4 + (x - cx) * .042f + (z - cz) * .012f + 3.4f * Mathf.Sin(x * .0205f + 2.1f) * Mathf.Cos(z * .0175f + .9f) + 1.5f * Mathf.Sin((x + z) * .029f + 1);
        float d = Huelle(x, z) - 10; if (d > 0) h += (15 + 7 * Mathf.Sin(x * .028f + z * .021f)) * Weich(0, 85, d) + d * .10f; return h;
    }
    public override float Huegel(float x, float z) => 2.6f * Bewuchs.Rausch(x * .035f, z * .035f, 231) + .9f * Bewuchs.Rausch(x * .13f, z * .13f, 232);
}
