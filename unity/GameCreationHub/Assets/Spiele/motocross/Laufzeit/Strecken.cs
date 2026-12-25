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
    /// Der Freeride-Park steht nicht in Alle: Dort gibt es keine Runden und keine Gegner, also auch keine Events
    public static readonly StreckenInfo Park = new() { id = "freeride", name = "Freeride", ort = "Bikepark", text = "Ein Berg, ein Tal und ein Netz aus Lines. Ohne Uhr, ohne Punkte.", szene = ORDNER + "Freeride.unity" };
    /// Alles, was eine eigene Szene hat
    public static readonly StreckenInfo[] Szenen = Alle.Append(Park).ToArray();
    /// Kennung der Strecke, die gerade geladen ist
    public static string Aktiv = "heide";
    /// Nie null: Unbekannte Kennungen ergeben die Waldheide
    public static StreckenInfo Info(string id) => System.Array.Find(Szenen, s => s.id == id) ?? Alle[0];
}

/// Eine Linie im Freeride-Park: Wegpunkte mit runden Kurven dazwischen. Wo eine Linie auf einer anderen beginnt oder endet, kann man wechseln
public class Linie
{
    public string name;
    /// F = Flow (blau) · S = Sprünge (rot) · G = große Sprünge (schwarz) · N = Naturpfad (grün)
    public char stil;
    /// Geschlossene Runde. Nur die erste Linie ist eine
    public bool rund;
    /// x, z, x, z … in Metern
    public float[] wege;
    public float radius = 28;
    /// Ihre Punkte in Strecke.pts: ab bis vor bis
    public int ab, bis;

    /// Schwierigkeit wie im Bikepark: Grün, Blau, Rot. Schwarz ist auf der dunklen Karte und in der Anzeige weiß
    public Color Farbe => stil switch { 'N' => new Color(.36f, .80f, .38f), 'F' => new Color(.30f, .62f, 1), 'S' => new Color(1, .30f, .22f), _ => new Color(.97f, .96f, .93f) };
    /// Halbe Breite der Fahrbahn
    public float Breite => stil switch { 'G' => 6.5f, 'S' => 6, 'F' => 5.6f, _ => 3.6f };
    public float Anlauf => stil switch { 'G' => 20, 'S' => 18, _ => 15 };
    /// Sprünge von groß nach klein: Länge der Rampe, Höhe der Kante, Höhe der Landung. Gebaut wird der größte, der auf die Gerade passt
    public (float rampe, float h, float landeH)[] Masse => stil switch
    {
        'G' => new[] { (16f, 3f, 3.5f), (15f, 2.6f, 3f), (13f, 2.1f, 2.6f), (11f, 1.5f, 2f), (10f, 1.1f, 1.6f) },
        'S' => new[] { (13f, 2.1f, 2.6f), (12f, 1.7f, 2.2f), (10f, 1.2f, 1.8f), (9f, .9f, 1.4f) },
        'F' => new[] { (11f, 1.4f, 2f), (10f, 1.1f, 1.6f), (9f, .8f, 1.3f) },
        _ => new[] { (9f, 1f, 1.5f), (8f, .7f, 1.1f) },
    };
    /// Soll das nr-te Hindernis dieser Linie aus Wellen bestehen?
    public bool Wellig(int nr) => stil == 'F' ? nr % 3 == 2 : stil == 'N' && nr % 2 == 1;

    /// Punkte im Abstand Strecke.DS anhängen: Geraden, dazwischen Kreisbögen
    public void Ziehe(List<Punkt> P)
    {
        int n = wege.Length / 2, seiten = rund ? n : n - 1; float X(int i) => wege[2 * (i % n)]; float Z(int i) => wege[2 * (i % n) + 1];
        float Lang(int i) { float a = X(i + 1) - X(i), b = Z(i + 1) - Z(i); return Mathf.Sqrt(a * a + b * b); }
        float Yaw(int i) => Mathf.Atan2(X(i + 1) - X(i), Z(i + 1) - Z(i));
        var tang = new float[n]; var bogen = new float[n]; var winkel = new float[n];
        for (int i = 0; i < n; i++)
        {
            if (!rund && (i == 0 || i == n - 1)) continue; int vor = (i + n - 1) % n; float w = Yaw(i) - Yaw(vor); w = Mathf.Atan2(Mathf.Sin(w), Mathf.Cos(w)); if (Mathf.Abs(w) < .01f) continue;
            float t = Mathf.Tan(Mathf.Abs(w) / 2); tang[i] = Mathf.Min(radius * t, .46f * Mathf.Min(Lang(vor), Lang(i))); bogen[i] = tang[i] / t; winkel[i] = w;
        }
        var stuecke = new List<(float lang, float x, float z, float yaw, float k)>(); float alles = 0;
        for (int i = 0; i < seiten; i++)
        {
            int j = (i + 1) % n; float yaw = Yaw(i), sx = Mathf.Sin(yaw), cz = Mathf.Cos(yaw), von = tang[i], lang = Lang(i) - von - tang[j]; stuecke.Add((lang, X(i) + sx * von, Z(i) + cz * von, yaw, 0)); alles += lang;
            if (bogen[j] <= 0) continue; float b = Mathf.Abs(winkel[j]) * bogen[j]; stuecke.Add((b, X(j) - sx * tang[j], Z(j) - cz * tang[j], yaw, winkel[j] / b)); alles += b;
        }
        int zahl = Mathf.RoundToInt(alles / Strecke.DS), s = 0; float schritt = alles / zahl, ab0 = 0; if (!rund) zahl++;
        for (int i = 0; i < zahl; i++)
        {
            float u = i * schritt; while (s < stuecke.Count - 1 && u > ab0 + stuecke[s].lang) ab0 += stuecke[s++].lang; var q = stuecke[s]; u -= ab0;
            float yaw = q.yaw + q.k * u; bool gerade = Mathf.Abs(q.k) < 1e-6f;
            P.Add(new Punkt { x = q.x + (gerade ? Mathf.Sin(q.yaw) * u : (Mathf.Cos(q.yaw) - Mathf.Cos(yaw)) / q.k), z = q.z + (gerade ? Mathf.Cos(q.yaw) * u : (Mathf.Sin(yaw) - Mathf.Sin(q.yaw)) / q.k), yaw = yaw, k = q.k });
        }
    }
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
    public Linie[] linien; // nur im Freeride-Park, dann bleibt teile leer

    public static Streckenplan Fuer(string id) => id switch { "grube" => Grube(), "wald" => Wald(), "freeride" => Park(), _ => Heide() };

    static Linie Li(string name, char stil, float radius, params float[] wege) => new() { name = name, stil = stil, radius = radius, wege = wege };
    /// Freeride: Oben am Gipfel gehen vier Linien los, in der Mitte (10, 60) treffen sich vier und gehen drei weiter, dazu Abzweige und Querverbindungen.
    /// Norden ist oben. Die Runde kommt am Ende wieder auf den Gipfel, so hört das Fahren nie auf
    static Streckenplan Park()
    {
        var runde = Li("Große Runde", 'F', 29, -32, 382, 15, 245, 325, 190, 365, 40, 255, -60, 330, -190, 250, -350, 60, -300, -70, -385, -250, -340, -215, -180, -365, -80, -360, 90, -235, 160, -290, 290, -190, 385, -45, 420); runde.rund = true;
        return new()
        {
            breite = 6, bank = .5f, steilrand = 2.4f, kern = new Parkkern(), teile = new Abschnitt[0],
            linien = new[]
            {
                runde,
                Li("Falllinie", 'S', 30, -27, 365, -75, 215, 10, 60),
                Li("Schlange", 'F', 24, 3, 280, 30, 190, 85, 130, 10, 60),
                Li("Hexenwald", 'N', 20, -31, 368, -140, 290, -115, 180, -170, 70, -70, 25, 10, 60),
                Li("Talschuss", 'G', 34, 10, 60, 35, -180, 21, -325),
                Li("Ostkurve", 'F', 26, 10, 60, 110, 45, 150, -40, 272, -90),
                Li("Westflug", 'S', 28, 10, 60, -85, -25, -110, -125, -244, -160),
                Li("Kammflug", 'G', 34, -26, 366, 140, 330, 300, 330, 374, 242, 337, 146),
                Li("Sprungwiese", 'S', 28, 300, -138, 245, -215, 130, -190, 32, -216, -229, -244),
                Li("Murmelbahn", 'F', 24, 200, 212, 245, 130, 205, 30, 140, -20),
                Li("Heimweg", 'F', 26, 165, -328, 105, -255, 100, -110, 70, -10, 10, 60),
                Li("Sattel", 'N', 24, -262, 145, -185, 186, -58, 184),
                Li("Quertreiber", 'N', 22, -290, -130, -265, -30, -185, -10, -100, 38),
                Li("Wildwest", 'N', 26, -110, -375, -245, -415, -370, -355, -400, -210, -364, -35),
            },
        };
    }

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

/// Freeride-Park: ein Berg im Norden, Schultern im Westen und Osten, davor ein weites Tal. Neben den Linien liegen Erdkicker, Kuppen und
/// Buckelwiesen, über die man überall springen kann. Am Rand steigt der Boden zu bewaldeten Hängen an
public class Parkkern : Gelaendekern
{
    /// Ebene Plätze aus Erde, auf denen mehrere Linien zusammenkommen: Mitte und Halbmesser
    public static readonly (float x, float z, float r)[] PLAETZE = { (-28, 371, 17), (10, 60, 16) };
    static readonly (float x, float z, float h, float r)[] BERGE = { (-30, 365, 50, 215), (-365, 150, 17, 140), (315, 245, 22, 150), (30, 65, 9, 115), (25, -235, -5, 170), (-330, -300, 9, 110), (300, -330, 8, 110) };
    /// Buckelwiesen: Mitte, Halbmesser, Richtung der Wellen (Bogenmaß)
    static readonly (float x, float z, float r, float yaw)[] WIESEN = { (190, -130, 40, .5f), (-185, -78, 34, 1.1f), (-215, 232, 32, 2.6f), (190, 278, 34, 1.3f), (-10, -270, 30, .2f), (-300, 20, 34, .1f) };
    public struct Buckel { public float x, z, h, r, sx, cz; public bool rampe; }
    const int ZELLEN = 13; const float ZELLE = 36;
    readonly Buckel[,] buckel = new Buckel[2 * ZELLEN + 1, 2 * ZELLEN + 1];

    static float Roh(float x, float z)
    {
        float h = 9 + 2.4f * Mathf.Sin(x * .021f + 1.1f) * Mathf.Cos(z * .019f + .4f) + 1.1f * Mathf.Sin((x + z) * .033f);
        foreach (var b in BERGE) { float dx = x - b.x, dz = z - b.z; h += b.h * Mathf.Exp(-(dx * dx + dz * dz) / (b.r * b.r)); }
        return h;
    }
    public override void Neu(Punkt[] p, float W, string id)
    {
        base.Neu(p, W, id);
        for (int j = -ZELLEN; j <= ZELLEN; j++) for (int i = -ZELLEN; i <= ZELLEN; i++)
        {
            float x = (i + .7f * (Bewuchs.Zahl(i, j, 401) - .5f)) * ZELLE, z = (j + .7f * (Bewuchs.Zahl(i, j, 402) - .5f)) * ZELLE, q = Bewuchs.Zahl(i, j, 403); bool rampe = Bewuchs.Zahl(i, j, 404) < .55f;
            var b = new Buckel { x = x, z = z, rampe = rampe, h = rampe ? 1.5f + .9f * q : 1.6f + 2.4f * q }; b.r = rampe ? 8.5f + 3 * q : b.h * 3.3f + 2; float frei = rampe ? 11 : b.r;
            if (Bewuchs.Zahl(i, j, 405) > .62f || Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) > 415 || ZurStrecke(x, z) < frei + W + 9) continue;
            // Kicker zeigen bergab, auf der Ebene irgendwohin
            float gx = Roh(x + 4, z) - Roh(x - 4, z), gz = Roh(x, z + 4) - Roh(x, z - 4), yaw = Mathf.Sqrt(gx * gx + gz * gz) > .3f ? Mathf.Atan2(-gx, -gz) : 6.2832f * Bewuchs.Zahl(i, j, 406); b.sx = Mathf.Sin(yaw); b.cz = Mathf.Cos(yaw); buckel[j + ZELLEN, i + ZELLEN] = b;
        }
    }
    static float Form(Buckel b, float x, float z)
    {
        float dx = x - b.x, dz = z - b.z; if (!b.rampe) { float d = Mathf.Sqrt(dx * dx + dz * dz); return d >= b.r ? 0 : b.h * .5f * (1 + Mathf.Cos(Mathf.PI * d / b.r)); }
        float l = dx * b.sx + dz * b.cz, q = Mathf.Abs(dx * b.cz - dz * b.sx); if (q > 7 || l < -b.r || l > 1.5f * b.r) return 0;
        return b.h * (1 - Weich(3, 7, q)) * (l < 0 ? Mathf.Pow(1 + l / b.r, 1.6f) : Mathf.Pow(1 - l / (1.5f * b.r), 1.4f));
    }
    IEnumerable<Buckel> Nahe(float x, float z, int weit)
    {
        int i = Mathf.RoundToInt(x / ZELLE) + ZELLEN, j = Mathf.RoundToInt(z / ZELLE) + ZELLEN;
        for (int b = Mathf.Max(0, j - weit); b <= Mathf.Min(2 * ZELLEN, j + weit); b++) for (int a = Mathf.Max(0, i - weit); a <= Mathf.Min(2 * ZELLEN, i + weit); a++) if (buckel[b, a].h > 0) yield return buckel[b, a];
    }
    /// Höchster Buckel an dieser Stelle und der Anteil nackter Erde darauf
    (float h, float erde) Hoechster(float x, float z)
    {
        int i = Mathf.RoundToInt(x / ZELLE) + ZELLEN, j = Mathf.RoundToInt(z / ZELLE) + ZELLEN; float h = 0, e = 0;
        for (int b = Mathf.Max(0, j - 1); b <= Mathf.Min(2 * ZELLEN, j + 1); b++) for (int a = Mathf.Max(0, i - 1); a <= Mathf.Min(2 * ZELLEN, i + 1); a++)
        {
            var k = buckel[b, a]; if (k.h <= 0) continue; float f = Form(k, x, z); h = Mathf.Max(h, f); e = Mathf.Max(e, k.rampe ? Weich(.12f, .45f, f / k.h) : .8f * Weich(.72f, .95f, f / k.h));
        }
        return (h, e);
    }
    static float Wiese((float x, float z, float r, float yaw) w, float x, float z, out float anteil)
    {
        float dx = x - w.x, dz = z - w.z, d = Mathf.Sqrt(dx * dx + dz * dz); anteil = d >= w.r ? 0 : 1 - Weich(.55f * w.r, w.r, d); return anteil <= 0 ? 0 : anteil * .6f * (1 - Mathf.Cos(6.2832f / 15 * (dx * Mathf.Sin(w.yaw) + dz * Mathf.Cos(w.yaw))));
    }
    public override float Grund(float x, float z)
    {
        float h = Roh(x, z); foreach (var p in PLAETZE) { float dx = x - p.x, dz = z - p.z, d = Mathf.Sqrt(dx * dx + dz * dz); if (d < p.r + 30) h = Mathf.Lerp(Roh(p.x, p.z), h, Weich(p.r, p.r + 30, d)); }
        float e = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) - 434; if (e > -12) { e += 12 * (Bewuchs.Rausch(x * .02f, z * .02f, 411) - .5f); h += (25 + 6 * Mathf.Sin(x * .021f + z * .017f)) * Weich(0, 80, e); } return h;
    }
    public override float Huegel(float x, float z)
    {
        float h = 1.4f * Bewuchs.Rausch(x * .028f, z * .028f, 412) + .5f * Bewuchs.Rausch(x * .1f, z * .1f, 413) + Hoechster(x, z).h; foreach (var w in WIESEN) h += Wiese(w, x, z, out _); return h;
    }
    /// Nackte Erde neben den Linien, 0…1: Plätze, Kicker und platt gefahrene Buckelwiesen
    public float Blank(float x, float z)
    {
        float e = Hoechster(x, z).erde, q = 5 * (Bewuchs.Rausch(x * .16f, z * .16f, 414) - .5f); foreach (var p in PLAETZE) { float dx = x - p.x, dz = z - p.z; e = Mathf.Max(e, 1 - Weich(p.r - 3, p.r + 3, Mathf.Sqrt(dx * dx + dz * dz) + q)); }
        foreach (var w in WIESEN) { Wiese(w, x, z, out float a); if (a > 0) e = Mathf.Max(e, a * Weich(.42f, .62f, Bewuchs.Rausch(x * .06f, z * .06f, 415))); } return e;
    }
    /// Hier darf nichts Hartes stehen: auf Kuppen und Kickern, im Anlauf davor und dort, wo man landet
    public bool Gesperrt(float x, float z)
    {
        foreach (var w in WIESEN) { float dx = x - w.x, dz = z - w.z; if (dx * dx + dz * dz < w.r * w.r) return true; } foreach (var p in PLAETZE) { float dx = x - p.x, dz = z - p.z; if (dx * dx + dz * dz < (p.r + 12) * (p.r + 12)) return true; }
        foreach (var b in Nahe(x, z, 2)) { float dx = x - b.x, dz = z - b.z; if (!b.rampe) { if (dx * dx + dz * dz < (b.r + 4) * (b.r + 4)) return true; continue; } float l = dx * b.sx + dz * b.cz; if (l > -34 && l < 58 && Mathf.Abs(dx * b.cz - dz * b.sx) < 9) return true; } return false;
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
