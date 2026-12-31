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
        new() { id = "heide", name = "Waldheide", ort = "Abend", text = "Schneller Hang, enge Kehren mit Whoops, Doppelsprünge im Wald.", szene = ORDNER + "Motocross.unity" },
        new() { id = "grube", name = "Rote Grube", ort = "Goldene Stunde", text = "Supercross: Sprünge im Takt, Whoops und enge Anlieger zwischen roten Lehmwänden.", szene = ORDNER + "RoteGrube.unity" },
        new() { id = "wald", name = "Waldkessel", ort = "Nebelmorgen", text = "Enduro-Cross: Stämme, Wurzeln und Steine unter hohen Fichten im Dunst.", szene = ORDNER + "Waldkessel.unity" },
    };
    /// Der Freeride-Park steht nicht in Alle: Dort gibt es keine Runden und keine Gegner, also auch keine Events
    public static readonly StreckenInfo Park = new() { id = "freeride", name = "Freeride", ort = "Bikepark", text = "Ein Berg, 26 Lines, acht Enduro-Trails und fünf Event-Tore.", szene = ORDNER + "Freeride.unity" };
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
    /// F = Flow (blau) · S = Sprünge (rot) · G = große Sprünge (schwarz) · N = Naturpfad (grün) · E = Enduro-Trail (orange)
    public char stil;
    /// Reihenfolge der Hindernisse auf den Geraden, z. B. „wurzeln,stamm,steine“. Bei Enduro immer, sonst nur für Linien mit eigenem Gesicht
    public string thema;
    /// Geschlossene Runde. Nur die erste Linie ist eine
    public bool rund;
    /// x, z, x, z … in Metern
    public float[] wege;
    public float radius = 28;
    /// Ihre Punkte in Strecke.pts: ab bis vor bis
    public int ab, bis;

    /// Schwierigkeit wie im Bikepark: Grün, Blau, Rot. Schwarz ist auf der dunklen Karte und in der Anzeige weiß
    public Color Farbe => stil switch { 'N' => new Color(.36f, .80f, .38f), 'F' => new Color(.30f, .62f, 1), 'S' => new Color(1, .30f, .22f), 'E' => new Color(1, .58f, .12f), _ => new Color(.97f, .96f, .93f) };
    /// Halbe Breite der Fahrbahn
    public float Breite => stil switch { 'G' => 3.7f, 'S' => 3.3f, 'F' => 2.9f, 'E' => 1.25f, _ => 1.9f };
    /// So breit läuft die Fahrbahn ins Gelände aus: Trails und Naturpfade liegen wie eingegraben zwischen Böschungen, die großen Linien offen
    public float Saum => stil switch { 'G' => 13, 'S' => 11, 'F' => 9, 'E' => 3.85f, _ => 7.6f };
    /// Hohlweg: so tief gräbt sich die Linie stellenweise ein (Meter)
    public float Hohl => stil switch { 'E' => 1.1f, 'N' => 1.5f, 'F' => 1.2f, 'S' => .6f, _ => 0 };
    /// Schwung: so weit pendelt die Linie auf langen Geraden zur Seite (Meter), und so lang ist ein Bogen
    public (float weit, float lang) Schwung => stil switch { 'F' => (19, 96), 'N' => (13, 62), 'S' => (14, 118), _ => (0, 0) };
    public float Anlauf => stil switch { 'G' => 20, 'S' => 15, 'F' => 10, _ => 8 };
    /// Sprünge von groß nach klein: Länge der Rampe, Höhe der Kante, Höhe der Landung. Gebaut wird der größte, der auf die Gerade passt
    public (float rampe, float h, float landeH)[] Masse => stil switch
    {
        'G' => new[] { (16f, 3f, 3.5f), (15f, 2.6f, 3f), (13f, 2.1f, 2.6f), (11f, 1.5f, 2f), (10f, 1.1f, 1.6f) },
        'S' => new[] { (13f, 2.1f, 2.6f), (12f, 1.7f, 2.2f), (10f, 1.2f, 1.8f), (9f, .9f, 1.4f) },
        'F' => new[] { (11f, 1.5f, 2f), (9f, 1.2f, 1.6f), (7f, .9f, 1.2f), (6f, .6f, .9f), (5f, .45f, .65f) },
        _ when thema != null => new[] { (7f, .9f, 1.2f), (6f, .6f, .9f), (5f, .45f, .7f), (4f, .38f, .35f) }, // auf kurzen Geraden wenigstens ein Holzkicker
        _ => new[] { (7f, .9f, 1.2f), (6f, .6f, .9f), (5f, .45f, .7f) },
    };
    /// Soll das nr-te Hindernis dieser Linie aus Wellen bestehen?
    public bool Wellig(int nr) => stil == 'F' ? nr % 3 == 2 : stil == 'N' && nr % 2 == 1;

    /// Lange Geraden bekommen Bögen. platz(x, z) = Meter bis zur nächsten anderen Linie: Wo eine zweite danebenliegt, pendelt sie weniger. Die Enden bleiben, wo sie sind
    public void Schwinge(System.Func<float, float, float> platz, int saat)
    {
        var (weit, lang) = Schwung;
        if (stil == 'E') // Trails: Kehren leicht verschieben, damit keine der anderen gleicht
            for (int i = 2; i < wege.Length - 2; i++) wege[i] += 11 * (Bewuchs.Zahl(saat, i, 434) - .5f);
        if (weit <= 0) return;
        var neu = new List<float>();
        int n = wege.Length / 2, zahl = 0;
        for (int i = 0; i < (rund ? n : n - 1); i++)
        {
            int j = (i + 1) % n;
            float ax = wege[2 * i], az = wege[2 * i + 1], dx = wege[2 * j] - ax, dz = wege[2 * j + 1] - az, l = Mathf.Sqrt(dx * dx + dz * dz);
            neu.Add(ax); neu.Add(az);
            int teile = Mathf.RoundToInt(l / lang);
            for (int k = 1; k < teile; k++)
            {
                float t = (k + .28f * (Bewuchs.Zahl(saat, zahl, 431) - .5f)) / teile, x = ax + dx * t, z = az + dz * t;
                float w = (zahl % 2 == 0 ? 1 : -1) * Mathf.Min(weit * (.65f + .5f * Bewuchs.Zahl(saat, zahl, 432)), .3f * Mathf.Max(0, platz(x, z) - 8));
                zahl++;
                if (Mathf.Abs(w) < 3) continue;
                neu.Add(x + dz / l * w); neu.Add(z - dx / l * w);
            }
        }
        if (!rund) { neu.Add(wege[2 * n - 2]); neu.Add(wege[2 * n - 1]); }
        wege = neu.ToArray();
    }
    /// Abstand eines Punkts zum Linienzug der Wegpunkte
    public float ZumZug(float x, float z)
    {
        float d = 1e9f; int n = wege.Length / 2;
        for (int i = 0; i < (rund ? n : n - 1); i++)
        {
            int j = (i + 1) % n;
            float ax = wege[2 * i], az = wege[2 * i + 1], ex = wege[2 * j] - ax, ez = wege[2 * j + 1] - az, t = Mathf.Clamp01(((x - ax) * ex + (z - az) * ez) / (ex * ex + ez * ez));
            ax += ex * t - x; az += ez * t - z; d = Mathf.Min(d, ax * ax + az * az);
        }
        return Mathf.Sqrt(d);
    }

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

/// Alles, was eine Strecke von der anderen unterscheidet, für den Rechenkern in Strecke.cs. Die Verläufe stehen in StreckeHeide.cs, StreckeGrube.cs, StreckeWald.cs und StreckePark.cs. Wie sie aussieht, steht in Editor/MotocrossOrt.cs
public partial class Streckenplan
{
    public Abschnitt[] teile; public Dictionary<string, string> rollen = new(); // Aufgabe → Name des Hindernisses, siehe Strecke.Rolle
    public float breite = 6, bank = Strecke.NEIGUNG, steilrand = 2.2f, auslauf = Strecke.AUSLAUF; // halbe Fahrbahn, stärkste Querneigung, Wand außen am Anlieger, freie Strecke nach dem letzten Sprung einer Geraden
    public float richtung; // Himmelsrichtung der ersten Geraden in Grad, dreht die ganze Runde
    public bool achsen; // Runde über Geraden in Nord-Süd- und Ost-West-Richtung schließen statt über Paare
    public bool frei; // Runde über alle Geraden schließen, egal wohin sie zeigen (Strecke.Schliessen)
    public int lagerSeite = -1; public float lagerBei; // Fahrerlager: −1 links, 1 rechts neben der Bahn, so viele Meter hinter dem Start
    public Gelaendekern kern; // null = Hügel der Waldheide
    public Linie[] linien; // nur im Freeride-Park, dann bleibt teile leer

    public static Streckenplan Fuer(string id) => id switch { "grube" => Grube(), "wald" => Wald(), "freeride" => Park(), _ => Heide() };

    static Linie Li(string name, char stil, float radius, params float[] wege) => new() { name = name, stil = stil, radius = radius, wege = wege };
    /// Double mit Buckeln in der Lücke: ein Zacken = Triple, zwei = Quad. Mit vollem Gas geht er in einem Satz
    static Hindernis Triple(string name, float anlauf, float rampe, float h, float landeH, int zacken = 1) { var f = S(name, anlauf, rampe, h, landeH); f.zacken = zacken; return f; }
    /// Tiefer Sand: unregelmäßige weiche Buckel
    public static Hindernis Sand(string name, float anlauf, float laenge, float h = .30f) => new() { art = "sand", name = name, anlauf = anlauf, n = Mathf.Max(1, Mathf.RoundToInt(laenge)), welle = 1, h = h, schluck = .5f };
    static Abschnitt G(params Hindernis[] t) => new() { art = 'G', teile = t };
    static Abschnitt P(string paar, int seite, params Hindernis[] t) => new() { art = 'G', teile = t, paar = paar, seite = seite };
    static Abschnitt Frei(float lang, string paar = null, int seite = 0) => new() { art = 'G', lang = lang, teile = new Hindernis[0], paar = paar, seite = seite };
    static Abschnitt K(char art, float grad, float radius) => new() { art = art, a = grad, r = radius, teile = new Hindernis[0] };
    static Hindernis Tor() => new() { art = "start", ab = -28 };
    static Hindernis S(string name, float anlauf, float rampe, float h, float landeH = -1, bool voll = false) => new() { name = name, anlauf = anlauf, rampe = rampe, h = h, landeH = landeH, voll = voll };
    /// Lange runde Wellen zum Drüberrollen. Anders als beim Waschbrett geht hier das ganze Motorrad mit
    public static Hindernis Wellen(string name, float anlauf, int n, float lang, float h) => new() { art = "wellen", name = name, anlauf = anlauf, n = n, welle = lang, h = h, schluck = .12f };
    /// Kurze steile Wellen in Reihe: mit Tempo und Gewicht hinten fliegt man über die Spitzen
    static Hindernis Whoops(string name, float anlauf, int n, float lang = 4.4f, float h = .7f) => new() { art = "whoops", name = name, anlauf = anlauf, n = n, welle = lang, h = h, schluck = .55f };
    /// n Baumstämme quer über die Bahn
    public static Hindernis Staemme(string name, float anlauf, int n, float abstand, float h = .34f) => new() { art = "stamm", name = name, anlauf = anlauf, n = n, welle = abstand, h = h, schluck = .45f };
    public static Hindernis Wurzeln(string name, float anlauf, float laenge, float h = .16f) => new() { art = "wurzeln", name = name, anlauf = anlauf, n = Mathf.Max(1, Mathf.RoundToInt(laenge)), welle = 1, h = h, schluck = .6f };
    public static Hindernis Steine(string name, float anlauf, float laenge, float h = .26f) => new() { art = "steine", name = name, anlauf = anlauf, n = Mathf.Max(1, Mathf.RoundToInt(laenge)), welle = 1, h = h, schluck = .55f };
}

/// Gelände unter und neben einer Strecke. Neu() bekommt in jedem Planungsdurchgang den Verlauf, danach fragen alle nur noch Höhen ab
public abstract class Gelaendekern
{
    protected Punkt[] pts; protected float cx, cz; float[] hx, hz, kx, kz, kl; // hx, hz = Hülle: das kleinste Vieleck ohne Dellen um die ganze Strecke; kx, kz, kl = ihre Kanten und deren Länge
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
        int n = hx.Length; kx = new float[n]; kz = new float[n]; kl = new float[n]; for (int i = 0; i < n; i++) { int j = (i + 1) % n; kx[i] = hx[j] - hx[i]; kz[i] = hz[j] - hz[i]; kl[i] = Mathf.Sqrt(kx[i] * kx[i] + kz[i] * kz[i]); }
    }
    /// Abstand zur Hülle in Metern: außen positiv, innen negativ
    public float Huelle(float x, float z)
    {
        float d = 1e9f, tief = -1e9f; float[] X = hx, Z = hz, KX = kx, KZ = kz, KL = kl; // läuft für jede Zelle des Geländes: Kanten fertig gerechnet, keine Hilfsaufrufe
        for (int i = 0; i < X.Length; i++)
        {
            float ex = KX[i], ez = KZ[i], px = x - X[i], pz = z - Z[i], l = KL[i], t = (px * ex + pz * ez) / (l * l); if (t < 0) t = 0; else if (t > 1) t = 1;
            float ax = px - ex * t, az = pz - ez * t, q = ax * ax + az * az, s = (px * ez - pz * ex) / l; if (q < d) d = q; if (s > tief) tief = s; // Hülle läuft gegen den Uhrzeiger
        }
        return tief > 0 ? Mathf.Sqrt(d) : -Mathf.Sqrt(d);
    }
    /// Kanten der Hülle mit Außenrichtung und der Außenrichtung der nächsten Kante. Hülle läuft gegen den Uhrzeiger (von oben, x rechts, z oben)
    public IEnumerable<(Vector2 a, Vector2 b, float nx, float nz, float mx, float mz)> Kanten()
    {
        int n = hx.Length; (float x, float z) N(int i) { i %= n; int j = (i + 1) % n; float ex = hx[j] - hx[i], ez = hz[j] - hz[i], l = Mathf.Sqrt(ex * ex + ez * ez); return (ez / l, -ex / l); }
        for (int i = 0; i < n; i++) { int j = (i + 1) % n; var (nx, nz) = N(i); var (mx, mz) = N(i + 1); yield return (new(hx[i], hz[i]), new(hx[j], hz[j]), nx, nz, mx, mz); }
    }
    public float ZurStrecke(float x, float z) { float d = 1e9f; for (int i = 0; i < pts.Length; i += 4) { float dx = x - pts[i].x, dz = z - pts[i].z, q = dx * dx + dz * dz; if (q < d) d = q; } return Mathf.Sqrt(d); }
    protected static float Weich(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
    /// Höhe unter der Strecke und ringsum
    public abstract float Grund(float x, float z);
    /// Kommt nur neben der Strecke dazu, an der Fahrbahn auf null ausgeblendet
    public abstract float Huegel(float x, float z);
}
