using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

/// Motorrad-Werte, bewährt aus dem Browser-Spiel (games/dreckflug-mx, bike: {…}). Tempo in m/s.
[Serializable] public class MotorradWerte
{
    public float spitze = 40, leistung = 23, gas = .9f, bremse = 22, lenkung = 1.6f, grip = 16, schwerkraft = 9.81f, luftNicken = 15, luftDrehen = 8.5f, landehilfe = 3.2f, gewicht = 175, sturzhaerte = 1, sicht = 72, effekte = .6f; // die letzten zwei nur für die Ego-Sicht
    // ---- Charakter des Motors (setzt das gewählte Bike, siehe Mx.Bikes in Bikes.cs). Grundstellung = 450er Viertakter, für den die Strecken geplant sind ----
    public MotorArt motor = MotorArt.Viertakt;
    /// Höchsttempo je Gang in m/s, Platz 0 bleibt leer
    public float[] gaenge = { 0, 10, 16, 23, 30, 37, 48 };
    /// Gasannahme · Bremswirkung ohne Gas · wie leicht das Vorderrad steigt · wie leicht das Heck mit Gas ausbricht
    public float ansprechen = 1, motorbremse = 1, wheelie = 1, heck = 1;
    /// Schwungmasse: klein = dreht sofort hoch und bricht giftig aus, groß = zieht ruhig durch, hebt beim Loslassen der Kupplung das Vorderrad
    public float schwung = 1;
    /// Fahrhilfe am Controller: 1 = geführt wie auf der Tastatur, 0 = gar keine
    public float hilfe = .35f;
    /// Vor Sprüngen sanft auf das geplante Tempo ziehen: Die Sprünge passen sonst nur zum 450er
    public bool sprunghilfe;
    /// So weit darf das Tempo vom geplanten abweichen, bevor die Sprunghilfe eingreift (Anteil). 0 = zieht immer genau hin
    public float sprungrand;
    /// Wie viel Aufprall die Federung schluckt · wie gutmütig das Bike Fehler verzeiht. sturzhaerte (oben) ist der Regler: 0 = kaum Stürze, 2 = jeder Fehler zählt
    public float federweg = 1, standfest = 1;
    // ---- Umbauten aus der Werkstatt (Mx.Tuning), 1 = Serie ----
    /// Kraft bei niedriger und hoher Drehzahl · wie viel Bremse das Vorderrad verträgt, bevor es blockiert
    public float unten = 1, oben = 1, blockiert = 1;
    /// Wie hart Stämme, Steine und Wurzeln durchkommen · wie schnell das Schlingern aufhört · wie viel Schwung eine harte Landung übrig lässt · bis zu diesem Tempo prallt man an gestreiften Stämmen ab (m/s)
    public float schlaege = 1, ruhe = 1, landen = 1, schutz;
    /// Reifen: Halt in loser Erde, auf fester Erde, im Matsch, auf Holz und Stein · zusätzlicher Rollwiderstand auf festem Boden (m/s²)
    public float haltSand = 1, haltFest = 1, haltMatsch = 1, haltFels = 1, walk;
    public MotorradWerte Kopie() => (MotorradWerte)MemberwiseClone();
    static float Weich(float a, float b, float q) { float t = Mathf.Clamp01((q - a) / (b - a)); return t * t * (3 - 2 * t); }
    /// Kraft je nach Drehzahl und Tempo. Viertakt voll aus der Mitte, ganz oben etwas weniger · Zweitakt unten zäh, dann schlägt die Resonanz zu · Elektro sofort alles, oben weniger
    public float Kraft(float drehzahl, float v) => unten == 1 && oben == 1 ? Grundkraft(drehzahl, v) : Grundkraft(drehzahl, v) * Mathf.Lerp(unten, oben, motor == MotorArt.Elektro ? Weich(6, 26, Mathf.Abs(v)) : Weich(.70f, 1f, drehzahl));
    float Grundkraft(float drehzahl, float v) => motor switch
    {
        MotorArt.Zweitakt => Mathf.Lerp(.66f, 1.36f, Weich(.68f, .79f, drehzahl)) * (1 - .26f * Weich(.94f, 1, drehzahl)),
        MotorArt.Elektro => Mathf.Lerp(1.6f, .86f, Weich(5, 27, Mathf.Abs(v))),
        _ => Mathf.Lerp(.98f, 1.12f, Weich(.24f, .42f, drehzahl)) * (1 - .07f * Weich(.60f, .80f, drehzahl)) * (1 - .08f * Weich(.90f, 1, drehzahl)),
    };
    /// Längsbeschleunigung: Gasstellung bestimmt Kraft und Endtempo, dazu Hangabtrieb, Luft- und Rollwiderstand (auch für die Streckenplanung)
    public float Zug(float v, float g, float neigung, float top, float rollen, float kraft = 1) => Mathf.Max(-3 * motorbremse, leistung * kraft * 175 / gewicht * (g - v / top)) - schwerkraft * Mathf.Sin(neigung) - v * Mathf.Abs(v) * .001f - Mathf.Clamp(v, -1, 1) * rollen;
}
public enum MotorArt { Viertakt, Zweitakt, Elektro }

public class Hindernis
{
    public string art = "sprung", name; public float ab, anlauf, rampe, h, landeH = -1, welle, schluck = .9f; public int n, zacken; public bool voll; // zacken = Buckel in der Lücke (1 = Triple), schluck = Anteil der Wellen, den die Federung schluckt
    [NonSerialized] public float bei, v0, theta, vKante, luecke, hang, min, max, s, ende;
    /// Rampe aus Brettern · Felsstufen gehen bergab statt bergauf · nach welcher Seite die Schrägfahrt hängt (1 = links tief, −1 = rechts tief)
    public bool holz, hinab; public int seite = 1;
    /// sprung · wellen · whoops · sand · stamm · wurzeln · steine · stufen · schraeg · knueppel · deck · wand (alle außer dem Sprung: n Stück im Abstand welle) · start
    public float Laenge => art == "sprung" ? rampe + luecke + hang : art == "start" ? 0 : n * welle;
    /// Liegt etwas Hartes auf der Bahn, das die Räder einzeln trifft?
    public bool Hart => art is "stamm" or "wurzeln" or "steine";
    /// Liegt hier Holz statt Erde? Dann gibt es keine Spurrillen
    public bool Bretter => art is "knueppel" or "deck" or "wand";
    /// So schnell fährt ein guter Fahrer hier (m/s), und so schnell geht es mit Mut gerade noch
    public float Ruhig => art switch { "whoops" => 18, "stamm" => 10, "wurzeln" => 13, "steine" => 10, "stufen" => 11, "schraeg" => 13, "knueppel" => 17, _ => 22 };
    public float Mutig => art switch { "whoops" => 23, "stamm" => 13, "wurzeln" => 17, "steine" => 13, "wellen" => 24, "stufen" => 15, "schraeg" => 18, _ => 99 };
}
/// paar = Geraden mit demselben Namen werden gleich lang (sie liegen sich gegenüber, so schließt sich die Runde von selbst); seite = 0 oder 1
public class Abschnitt
{
    public char art; public float a, r, von, lang; public Hindernis[] teile; public string paar; public int seite;
    /// halbe Fahrbahn auf diesem Stück, 0 = Breite der Strecke. Zwischen zwei Breiten läuft sie über etwa 16 m weich
    public float breite;
    /// So viele Meter höher (−: tiefer) endet das Stück als es beginnt, zusätzlich zum Gelände
    public float steig;
    /// Querneigung der Kurve: 1 = Anlieger wie üblich, 1,3 = hoher Wall, 0 = flach, negativ = hängt nach außen (Off-Camber)
    public float neig = 1;
    /// Freie Strecke nach dem letzten Sprung, 0 = wie überall auf dieser Strecke. Hinter einem hohen Table braucht ein Mensch mehr, um die Kurve noch zu kriegen
    public float aus;
    public Abschnitt Aus(float meter) { aus = meter; return this; }
    public Abschnitt Breit(float halb) { breite = halb; return this; }
    public Abschnitt Hoch(float meter) { steig = meter; return this; }
    public Abschnitt Wall(float mal = 1.3f) { neig = mal; return this; }
    public Abschnitt Flach() { neig = .12f; return this; }
    public Abschnitt Haengt() { neig = -.3f; return this; }
}
public struct Punkt { public float x, z, yaw, k, s; }

/// Strecke = Liste aus Geraden und Kurven. Der Planer (aus src/kit/moto.js übertragen) fährt jede Gerade im Kopf ab und legt
/// Lücke und Landehang jedes Sprungs dorthin, wo man mit VOLLEM GAS wirklich aufsetzt. Vor keinem Sprung muss man bremsen.
public class Strecke
{
    public const float DS = .5f, SEITE = 14, BODEN = 6, KRUMM = 1.8f, AUSFAHRT = .92f, NEIGUNG = .46f, TREFFER = .5f, HANG = 7.6f, RASTER = .5f, AUSLAUF = 36, RANDSTREIFEN = 22; public const int FELD = 1025; // Raster 0,5 m → 512 m
    public readonly float W = 6; public readonly float bank = NEIGUNG; readonly float steilrand = 2.2f, auslauf = AUSLAUF; public float L; public int N; public Punkt[] pts; public List<Hindernis> teile = new(); public Abschnitt[] plan;
    public float x0, z0; public float[,] H, F; // H = sichtbarer Boden, F = was das Fahrwerk davon an den Fahrer weitergibt (Wellen schluckt die Federung)
     public float[] lat; public float[] erde; public int[] nah; public float[] tempo, ecken; // tempo = Ideallinie, ecken = nur für Kurven gebremst (Vollgas auf jeder Geraden)
    public readonly MotorradWerte B = new();
    /// Wall des Anliegers: beginnt so weit innen und endet so weit außen vom Bahnrand
    const float WALL_INNEN = 2.8f, WALL_AUSSEN = 1.2f;

    static float Weich(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
    /// neig = Anteil der üblichen Querneigung, siehe Abschnitt.neig
    public float KurvenTempo(float r, float neig = 1) => .9f * Mathf.Sqrt(r * (B.grip + Mathf.Min(bank, 20 / r) * neig * B.schwerkraft));
    /// Halbe Fahrbahn je Punkt. T.lat rechnet sie schon ein: Der Rand liegt überall bei lat = W, egal wie breit die Bahn dort ist
    public float[] halb;
    /// Anteil der üblichen Querneigung je Punkt, −0,3 … 1,3
    public float[] neigAnteil;
    /// Halbe Fahrbahn bei s. Wer etwas neben die Bahn stellt, nimmt Halb(s) + Abstand statt W + Abstand
    public float Halb(float s) => HalbBei(Index(s));
    public float HalbBei(int punkt) => frei ? LinieBei(punkt).Breite : halb[punkt];
    /// Punkt so viele Meter außerhalb des Fahrbahnrands. seite −1 = links, 1 = rechts
    public Vector3 Rand(float s, int seite, float meter, out float yaw) => Ort(s, seite * (Halb(s) + meter), out yaw);
    public static float Landeverlust(float aufprall) => Mathf.Clamp((aufprall - 7) * .05f, 0, .35f);
    /// Flug ab der Kante. ziel(x) = Höhe über der Kante, bei der man x Meter weiter aufsetzt
    static (float x, float hv, float vy) Flug(float v, float theta, Func<float, float> ziel, float g)
    {
        float x = 0, y = 0, hv = v * Mathf.Cos(theta), vy = v * Mathf.Sin(theta);
        for (int i = 0; i < 600 && !(vy < 0 && y <= ziel(x)); i++) { vy -= g / 60; float k = 1 - .0015f * new Vector2(hv, vy).magnitude / 60; hv *= k; vy *= k; x += hv / 60; y += vy / 60; }
        return (x, hv, vy);
    }
    /// grund(x) = Gelände x Meter hinter der Kante, bezogen auf das Gelände unter der Kante
    float Einpassen(Hindernis f, Func<float, float> grund)
    {
        float v = f.vKante, g = B.schwerkraft, th = f.theta; f.hang = f.landeH * HANG; float Weite(float q, float hoch) => Flug(v * q, th, x => grund(x) + hoch - f.h, g).x; var hit = Flug(v, th, x => grund(x) + f.landeH * Mathf.Pow(1 - TREFFER, 1.3f) - f.h, g); f.luecke = Mathf.Round(Mathf.Max(6, hit.x - TREFFER * f.hang));
        float Suche(Func<float, bool> ok) { float a = .3f, c = 1.8f; for (int i = 0; i < 18; i++) { float q = (a + c) / 2; if (ok(q)) c = q; else a = q; } return c; }
        float lo = Suche(q => Weite(q, f.landeH) >= f.luecke + .5f), hi = Suche(q => Weite(q, f.landeH * .1f) >= f.luecke + .85f * f.hang); float Fuss(float q) => Mathf.Sqrt(Mathf.Max(16, f.v0 * f.v0 + v * v * (q * q - 1)));
        f.min = Fuss(lo); f.max = Fuss(hi); float w = Mathf.Atan(1.3f / HANG * Mathf.Pow(1 - TREFFER, .3f) - (grund(hit.x + 1) - grund(hit.x - 1)) / 2), auf = -hit.vy * Mathf.Cos(w) - hit.hv * Mathf.Sin(w);
        return (hit.hv * Mathf.Cos(w) - hit.vy * Mathf.Sin(w)) * (1 - Landeverlust(auf));
    }

    /// hoch(s) = Geländehöhe unter der Strecke aus dem vorigen Durchgang: bergauf wird man langsamer, bergab fliegt man weiter
    void Planen(Func<float, float> hoch)
    {
        float v = B.spitze * .8f; for (int si = 0; si < plan.Length; si++)
        {
            var seg = plan[si]; if (seg.art != 'G') continue; var kurve = plan[(si - 1 + plan.Length) % plan.Length]; float u = 0; if (si == 0) v = 27; /* Mitte zwischen stehendem Start und fliegender Runde */ if (kurve.art != 'G') v = Mathf.Min(KurvenTempo(kurve.r, kurve.neig) * AUSFAHRT, B.spitze * .85f); float Steig(float x) => (hoch(seg.von + x + 1) - hoch(seg.von + x - 1)) / 2;
            void Fahr(float l, Func<float, float> neig) { for (float x = 0; x < l; x += .25f) v = Mathf.Sqrt(Mathf.Max(25, v * v + .5f * B.Zug(v, 1, Mathf.Atan(neig(x) + Steig(u + x)), B.spitze, .3f))); }
            foreach (var f in seg.teile)
            {
                if (f.art == "start") { f.bei = f.ab; continue; }
                Fahr(f.anlauf, _ => 0); u += f.anlauf; f.bei = u; if (f.art != "sprung") v = Mathf.Min(v, f.Mutig); f.v0 = v;
                if (f.art == "sprung")
                {
                    float Neig(float x) => KRUMM * f.h / f.rampe * Mathf.Pow(x / f.rampe, KRUMM - 1);
                    Fahr(f.rampe, Neig); float kante = seg.von + u + f.rampe; f.theta = Mathf.Atan(Neig(f.rampe - 1.2f) + Steig(u + f.rampe)); f.vKante = v; if (f.landeH < 0) f.landeH = f.h; v = Einpassen(f, x => hoch(kante + x) - hoch(kante)); u += f.rampe + f.luecke + TREFFER * f.hang; float rest = f.hang * (1 - TREFFER); Fahr(rest, _ => -.8f / HANG); u += rest;
                }
                else { Fahr(f.Laenge, _ => 0); v = Mathf.Min(v, f.Mutig); u += f.Laenge; }
            }
            seg.a = seg.teile.Length > 0 ? u + (seg.aus > 0 ? seg.aus : auslauf) : seg.lang;
        }
        // Gegenüberliegende Geraden gleich lang machen. Verlängert wird die erste der kürzeren Seite, also der Auslauf nach ihren Sprüngen
        foreach (var g in plan.Where(q => q.paar != null).GroupBy(q => q.paar))
        {
            float[] l = { g.Where(q => q.seite == 0).Sum(q => q.a), g.Where(q => q.seite == 1).Sum(q => q.a) };
            int kurz = l[0] < l[1] ? 0 : 1; g.First(q => q.seite == kurz).a += l[1 - kurz] - l[kurz];
        }
        // Runde schließen: im Kopf abfahren und passend ausgerichtete Geraden um den Rest verlängern
        float X = 0, Z = 0, yaw = 0; var ri = new List<(Abschnitt s, float x, float z)>();
        foreach (var s in plan)
        {
            if (s.art == 'G') { ri.Add((s, Mathf.Sin(yaw), Mathf.Cos(yaw))); X += Mathf.Sin(yaw) * s.a; Z += Mathf.Cos(yaw) * s.a; continue; }
            float sg = s.art == 'L' ? 1 : -1, y1 = yaw + sg * s.a * Mathf.Deg2Rad; X += sg * s.r * (Mathf.Cos(yaw) - Mathf.Cos(y1)); Z += sg * s.r * (Mathf.Sin(y1) - Mathf.Sin(yaw)); yaw = y1;
        }
        if (vorlage.frei) Schliessen(ri, -X, -Z);
        if (vorlage.achsen) for (int i = ri.Count - 1; i >= 0; i--) if (-Mathf.Sign(X) * ri[i].x > .99f) { ri[i].s.a += Mathf.Abs(X); break; }
        if (vorlage.achsen) for (int i = ri.Count - 1; i >= 0; i--) if (-Mathf.Sign(Z) * ri[i].z > .99f) { ri[i].s.a += Mathf.Abs(Z); break; }
        float s0 = 0; foreach (var g in plan) { g.von = s0; s0 += g.art == 'G' ? g.a : g.a * Mathf.Deg2Rad * g.r; }
    }

    /// Runde schließen, wenn die Geraden in beliebige Richtungen zeigen: Den Rest (X, Z) teilen sich alle, die hineinzeigen, so gerecht wie möglich.
    /// Gesucht ist die kleinste Summe der Quadrate der Verlängerungen: e = max(0, a·x + b·z) je Gerade, a und b kommen aus ein paar Newton-Schritten
    static void Schliessen(List<(Abschnitt s, float x, float z)> geraden, float X, float Z)
    {
        double a = 0, b = 0;
        for (int d = 0; d < 60; d++)
        {
            double fx = -X, fz = -Z, xx = 1e-3, xz = 0, zz = 1e-3;
            foreach (var g in geraden)
            {
                double e = a * g.x + b * g.z; if (e < 0 || d == 0) e = System.Math.Max(e, 0); if (e <= 0 && d > 0) continue;
                fx += e * g.x; fz += e * g.z; xx += g.x * g.x; xz += g.x * g.z; zz += g.z * g.z;
            }
            double det = xx * zz - xz * xz, halb = d < 10 ? 1 : .6;
            a -= halb * (zz * fx - xz * fz) / det; b -= halb * (xx * fz - xz * fx) / det;
            if (fx * fx + fz * fz < 1e-4 && d > 0) break;
        }
        foreach (var g in geraden) g.s.a += Mathf.Max(0, (float)(a * g.x + b * g.z));
    }

    /// u = Meter ab dem Anfang, q = Meter neben der Mitte (nur Wurzeln und Steine sind quer ungleich)
    /// So viele Meter braucht eine Felsstufe nach oben · Startrampe: hinten hinauf bis hier, vorn hinunter ab hier (Meter ab ihrem Anfang)
    const float STUFE = 1.0f, DECK_AUF = 6, DAMM_AUF = 2, DAMM_AUS = 7; /* Knüppeldamm: Meter bis nach oben, Meter bis zur Querneigung davor und dahinter */ public const float DECK_AB = 13;
    static float Hoehe(Hindernis f, float u, float q = 0)
    {
        if (f.art is "wellen" or "whoops") return f.h * .5f * (1 - Mathf.Cos(2 * Mathf.PI * u / f.welle));
        if (f.art == "sand") { float auf = Weich(0, 5, Mathf.Min(u, f.Laenge - u)), a = f.s + u; return f.h * auf * (.7f * Weich(.25f, .75f, Bewuchs.Rausch(a * .30f, q * .12f, 74)) + .3f * Bewuchs.Rausch(a * .8f, q * .6f, 75)); }
        if (f.art == "stamm") { float d = Mathf.Abs(Mathf.Repeat(u, f.welle) - f.welle / 2); return d >= 1 ? 0 : f.h * .5f * (1 + Mathf.Cos(Mathf.PI * d)); }
        if (f.Hart) { float rand = Weich(0, 2, Mathf.Min(u, f.Laenge - u)), a = f.s + u; return f.h * rand * (f.art == "wurzeln" ? Weich(.38f, .72f, Bewuchs.Rausch(a * .75f + q * .3f, q * .16f, 71)) : Weich(.35f, .75f, Bewuchs.Rausch(a * .5f, q * .5f, 73))); }
        // Felsstufe: auf einem Meter hoch, dann flach auslaufend. Bergab dasselbe rückwärts
        if (f.art == "stufen") { float x = Mathf.Repeat(u, f.welle); if (f.hinab) x = f.welle - x; return f.h * Weich(0, STUFE, x) * (1 - Weich(1.9f, f.welle, x)); }
        if (f.art == "schraeg") return f.seite * f.h * Mathf.Clamp(q / 1.5f, -1.4f, 1.4f) * Weich(0, 3, Mathf.Min(u, f.Laenge - u));
        if (f.art == "knueppel") return f.h * Weich(0, DAMM_AUF, Mathf.Min(u, f.Laenge - u));
        if (f.art == "deck") return f.h * Weich(0, DECK_AUF, u) * (1 - Weich(DECK_AB, f.Laenge, u));
        if (f.art != "sprung") return 0;
        if (u <= f.rampe) return f.h * Mathf.Pow(Mathf.Max(0, u) / f.rampe, KRUMM); float v = u - f.rampe, zurueck = f.landeH * 1.8f;
        float kante = f.voll ? 0 : f.h * (1 - Weich(.4f, 2.4f, v)); // hinter der Kante fällt die Erde steil, aber nicht senkrecht: Senkrecht wäre im 0,5-m-Raster eine Zackenlinie
       
        if (f.zacken > 0 && v < f.luecke) { float je = f.luecke / (f.zacken + 1), d = Mathf.Abs(Mathf.Repeat(v + je / 2, je) - je / 2), hoch = .8f * Mathf.Min(f.h, f.landeH); if (v > je / 2 && v < f.luecke - je / 2 && d < 4) return Mathf.Max(kante, Mathf.Max(.25f * hoch, hoch * .5f * (1 + Mathf.Cos(Mathf.PI * d / 4)))); }
        if (v < f.luecke) return f.voll ? f.h + (f.landeH - f.h) * v / f.luecke : Mathf.Max(Mathf.Max(kante, .55f * Mathf.Min(f.h, f.landeH) * Weich(0, 5, v)), v > f.luecke - zurueck ? f.landeH * (v - f.luecke + zurueck) / zurueck : 0); // halb gefüllt: zu kurz tut weh, wirft aber nicht ab
        return f.landeH * Mathf.Pow(Mathf.Max(0, 1 - (v - f.luecke) / f.hang), 1.3f);
    }

    public readonly string id; public readonly Streckenplan vorlage;
    /// Freeride-Park: viele Linien statt einer Runde. pts enthält dann alle Linien hintereinander, die ersten N Punkte sind die geschlossene Runde
    public readonly bool frei; public readonly Linie[] linien;
    /// Raster und Kantenlänge des Geländes in Metern
    public readonly int feld = FELD; public readonly float weit = 512;
    /// nurKarte = Linien und Sprünge ohne Höhenfeld, für die kleine Karte im Menü
    public Strecke(string id = null, bool nurKarte = false)
    {
        this.id = id ??= Strecken.Aktiv; vorlage = Streckenplan.Fuer(id); W = vorlage.breite; bank = vorlage.bank; steilrand = vorlage.steilrand; auslauf = vorlage.auslauf;
        if (vorlage.linien != null) { frei = true; linien = vorlage.linien; feld = 2049; weit = 1024; Park(nurKarte); return; }
        // Sprünge und Gelände hängen voneinander ab (bergab fliegt man weiter, dadurch verschiebt sich die Strecke): ein paar Durchgänge, bis beides passt
        plan = vorlage.teile; float[] unten = null; for (int d = 0; d < 6; d++)
        {
            float Hoch(float s) { if (unten == null) return 0; float q = Mathf.Repeat(s, L) / L * N; int i = Mathf.Min((int)q, N - 1); return Mathf.Lerp(unten[i], unten[(i + 1) % N], q - i); }
            Planen(Hoch); Punkte(); vorlage.kern?.Neu(pts, W, id); Formen(); unten = grund = Unterbau();
        }
        foreach (var g in plan) foreach (var f in g.teile) { f.s = g.von + f.bei; f.ende = f.s + f.Laenge; teile.Add(f); }
        x0 = Mathf.Floor((ax + bx) / 2 - 256); z0 = Mathf.Floor((az + bz) / 2 - 256); if (nurKarte) return; if (Mathf.Max(bx - ax, bz - az) > 512 - 2 * RANDSTREIFEN) throw new Exception($"Strecke passt nicht ins Gelände: {bx - ax:0} × {bz - az:0} m. " + string.Join(", ", plan.Select((g, i) => $"{i}{g.art} {(g.art == 'G' ? g.a : g.a * Mathf.Deg2Rad * g.r):0}"))); (vorlage.kern as Grubenkern)?.Boden(W, Start + vorlage.lagerBei, vorlage.lagerSeite); Gelaende(); Tempo();
    }
    float ax, bx, az, bz; float[] grund;
    void Punkte()
    {
        var P = new List<Punkt>(); float x = 0, z = 0, yaw = vorlage.richtung * Mathf.Deg2Rad;
        foreach (var g in plan)
        {
            bool kurve = g.art != 'G'; float len = kurve ? g.a * Mathf.Deg2Rad * g.r : g.a; int n = Mathf.RoundToInt(len / DS); float ds = len / n, k = kurve ? (g.art == 'L' ? 1 : -1) / g.r : 0;
            for (int i = 0; i < n; i++) { P.Add(new Punkt { x = x, z = z, yaw = yaw, k = k, s = g.von + i * ds }); float m = yaw + k * ds / 2; x += Mathf.Sin(m) * ds; z += Mathf.Cos(m) * ds; yaw += k * ds; }
        }
        N = P.Count; var e = plan[^1]; L = e.von + (e.art == 'G' ? e.a : e.a * Mathf.Deg2Rad * e.r); pts = P.ToArray(); for (int i = 0; i < N; i++) { pts[i].x -= x * i / N; pts[i].z -= z * i / N; }
        ax = pts.Min(p => p.x); bx = pts.Max(p => p.x); az = pts.Min(p => p.z); bz = pts.Max(p => p.z);
    }
    /// Gleitendes Mittel über ±r Punkte. Jeder Punkt zählt mit: Mit nur jedem vierten entstanden an Kurvenein- und -ausgängen bis 16 cm hohe Stufen
    float[] Mittel(Func<int, float> hol, int r)
    {
        var o = new float[N]; double q = 0; for (int j = -r; j <= r; j++) q += hol((j + N) % N);
        for (int i = 0; i < N; i++) { o[i] = (float)(q / (2 * r + 1)); q += hol((i + r + 1) % N) - hol((i - r + N) % N); } return o;
    }
    // ---------- Breite, Querneigung und Höhenverlauf je Abschnitt ----------
    /// Die Höhenmeter der Abschnitte verformen das Gelände ringsum mit: Die Bahn liegt in der Landschaft und nicht auf einem Damm
    const float FORM_RASTER = 8, FORM_WEITE = 13, FORM_REST = .6f; const int FORM = 88;
    float[] form, steigung; float formX, formZ;
    void Formen()
    {
        halb = new float[N]; neigAnteil = new float[N]; steigung = new float[N];
        float bei = 0, drift = plan.Sum(g => g.steig);
        foreach (var g in plan)
        {
            float lang = g.art == 'G' ? g.a : g.a * Mathf.Deg2Rad * g.r;
            for (int i = 0; i < N; i++)
            {
                float t = (pts[i].s - g.von) / lang;
                if (t < 0 || t >= 1) continue;
                halb[i] = g.breite > 0 ? g.breite : W;
                neigAnteil[i] = g.neig;
                steigung[i] = bei + g.steig * Weich(0, 1, t) - drift * pts[i].s / L; // was übrig bleibt, verteilt sich auf die ganze Runde
            }
            bei += g.steig;
        }
        for (int d = 0; d < 2; d++) halb = Mittel(i => halb[i], 8);
        steigung = Mittel(i => steigung[i], 16);
        formX = (ax + bx) / 2 - FORM * FORM_RASTER / 2; formZ = (az + bz) / 2 - FORM * FORM_RASTER / 2;
        form = new float[FORM * FORM];
        if (plan.All(g => g.steig == 0)) return;
        Parallel.For(0, FORM, j =>
        {
            for (int i = 0; i < FORM; i++)
            {
                float x = formX + i * FORM_RASTER, z = formZ + j * FORM_RASTER, sum = 0, gewicht = .8f;
                for (int k = 0; k < N; k += 8)
                {
                    float dx = pts[k].x - x, dz = pts[k].z - z, q = (dx * dx + dz * dz) / (2 * FORM_WEITE * FORM_WEITE);
                    if (q > 9) continue;
                    float w = Mathf.Exp(-q);
                    sum += w * steigung[k];
                    gewicht += w;
                }
                form[j * FORM + i] = sum / gewicht;
            }
        });
    }
    float Formung(float x, float z)
    {
        if (form == null) return 0;
        float fx = Mathf.Clamp((x - formX) / FORM_RASTER, 0, FORM - 1.001f), fz = Mathf.Clamp((z - formZ) / FORM_RASTER, 0, FORM - 1.001f);
        int i = (int)fx, j = (int)fz;
        // kubisch gemischt: Sonst sähe man das 8-m-Gitter als Karomuster auf der Wiese
        static float B(int n, float t) => n switch { 0 => (1 - t) * (1 - t) * (1 - t), 1 => 3 * t * t * t - 6 * t * t + 4, 2 => -3 * t * t * t + 3 * t * t + 3 * t + 1, _ => t * t * t } / 6;
        float a = fx - i, b = fz - j, o = 0;
        for (int n = 0; n < 4; n++) for (int m = 0; m < 4; m++) o += B(n, b) * B(m, a) * form[Mathf.Clamp(j + n - 1, 0, FORM - 1) * FORM + Mathf.Clamp(i + m - 1, 0, FORM - 1)];
        return o;
    }
    /// Wo sich zwei Bahnstücke nahe kommen, springt der nächste Punkt von einem zum anderen und mit ihm die Höhe. Neben der Fahrbahn wird deshalb
    /// weichgezeichnet, je weiter vom Rand, desto breiter. Die Fahrbahn selbst bleibt Punkt für Punkt, wie sie geplant ist
    void Weichzeichnen()
    {
        const int MAX = 9; int n = feld; float[] weichH = new float[n * n], glatt = new float[n * n]; var hat = new bool[n * n]; var sum = new double[(n + 1) * (n + 1)];
        for (int j = 0; j < n; j++) { double zeile = 0; for (int i = 0; i < n; i++) { zeile += H[j, i]; sum[(j + 1) * (n + 1) + i + 1] = sum[j * (n + 1) + i + 1] + zeile; } }
        Parallel.For(0, n, j =>
        {
            float M(int r, int i) { int a = Mathf.Max(0, i - r), b = Mathf.Min(n, i + r + 1), c = Mathf.Max(0, j - r), d = Mathf.Min(n, j + r + 1); return (float)((sum[d * (n + 1) + b] - sum[c * (n + 1) + b] - sum[d * (n + 1) + a] + sum[c * (n + 1) + a]) / ((b - a) * (d - c))); }
            for (int i = 0; i < n; i++)
            {
                float m = lat[j * n + i] - W; if (m < .6f || m > SEITE + 1) continue;
                float saum = frei ? LinieBei(nah[j * n + i]).Saum : SEITE;
                float r = Mathf.Min(MAX, (m - .6f) * 1.6f) * (1 - Weich(.7f * saum, saum, m)); int k = (int)r;
                float neu = Mathf.Lerp(M(k, i), M(k + 1, i), r - k), schluck = H[j, i] - F[j, i]; weichH[j * n + i] = neu - schluck; glatt[j * n + i] = neu; hat[j * n + i] = true;
            }
        });
        Parallel.For(0, n, j => { for (int i = 0; i < n; i++) if (hat[j * n + i]) { H[j, i] = glatt[j * n + i]; F[j, i] = weichH[j * n + i]; } });
    }

    /// Höhe der Fahrbahn ohne Sprünge: das Gelände darunter, geglättet
    float[] Unterbau() { var roh = pts.Select((p, i) => Grund(p.x, p.z) + FORM_REST * (steigung[i] - Formung(p.x, p.z))).ToArray(); var eins = Mittel(i => roh[i], 32); var o = Mittel(i => eins[i], 32);
        foreach (var g in plan) foreach (var f in g.teile) if (f.art == "sprung")
            { int a = Mathf.RoundToInt((g.von + f.bei - 4) / L * N), b = Mathf.RoundToInt((g.von + f.bei + f.Laenge) / L * N); float ha = o[(a + N) % N], hb = o[b % N]; for (int i = a; i <= b; i++) o[(i + N) % N] = Mathf.Lerp(ha, hb, (i - a) / (float)(b - a)); } // unter einem Sprung läuft das Gelände gerade durch
        return Mittel(i => o[i], 8); }

    /// Grundgelände ohne Strecke: Hügel und Mulden, durch die es spürbar bergauf und bergab geht, zum Rand hin höhere Hügel
    float Grund(float x, float z) => Huegelland(x, z) + Formung(x, z);
    float Huegelland(float x, float z)
    {
        if (vorlage.kern != null) return vorlage.kern.Grund(x, z);
        float e = Mathf.Min(Mathf.Min(x - ax, z - az), Mathf.Min(bx - x, bz - z)) + 60;
        return BODEN + 4.6f * Mathf.Sin(x * .0215f + 1.1f) * Mathf.Cos(z * .019f + .4f) + 1.7f * Mathf.Sin((x + z) * .031f) + .7f * Mathf.Sin(x * .05f - z * .034f + 2) + (13 + 4 * Mathf.Sin(x * .085f + z * .06f) + 2.8f * Mathf.Sin(x * .16f - z * .12f)) * (1 - Weich(0, 34, e)) + Mathf.Max(0, -e) * .12f;
    }
    void Gelaende()
    {
        var neig = Mittel(i => -Mathf.Clamp(pts[i].k * 20, -bank, bank) * neigAnteil[i], 24); var weich = Mittel(i => neig[i], 20); neig = weich; // Querneigung langsam auf- und abbauen, sonst hebt man am Kurvenausgang ab
        nah = new int[FELD * FELD]; Array.Fill(nah, -1); var best = new float[FELD * FELD]; Array.Fill(best, 1e9f); int R = Mathf.CeilToInt((halb.Max() + SEITE) / RASTER);
        const int BAND = 16; Parallel.For(0, (FELD + BAND - 1) / BAND, b => // streifenweise: Jeder Streifen sieht die Punkte in derselben Reihenfolge, so gewinnt überall derselbe
        {
            int von = b * BAND, bis = Mathf.Min(FELD, von + BAND) - 1; for (int i = 0; i < N; i++)
            {
                var p = pts[i]; int cx = Mathf.RoundToInt((p.x - x0) / RASTER), cz = Mathf.RoundToInt((p.z - z0) / RASTER); if (cz + R < von || cz - R > bis) continue;
                for (int iz = Mathf.Max(von, cz - R); iz <= Mathf.Min(bis, cz + R); iz++) for (int ix = cx - R; ix <= cx + R; ix++) { float dx = ix * RASTER + x0 - p.x, dz = iz * RASTER + z0 - p.z, q = Mathf.Sqrt(dx * dx + dz * dz) - halb[i]; int k = iz * FELD + ix; if (q < best[k]) { best[k] = q; nah[k] = i; } } // nächster Rand, nicht nächste Mitte: Neben der breiten Startgeraden bliebe sonst eine Kante stehen
            }
        });
        H = new float[FELD, FELD]; F = new float[FELD, FELD]; lat = new float[FELD * FELD]; erde = new float[FELD * FELD];
        Parallel.For(0, FELD, iz => { for (int ix = 0; ix < FELD; ix++)
        {
            int k = iz * FELD + ix, i = nah[k]; float X = ix * RASTER + x0, Z = iz * RASTER + z0, amb = Grund(X, Z), huegel = vorlage.kern != null ? vorlage.kern.Huegel(X, Z) : .32f * (5.5f * Mathf.Sin(X * .0105f + 1.3f) * Mathf.Cos(Z * .0125f - .4f) + 2.4f * Mathf.Sin(X * .026f + Z * .019f) + 3);
            F[iz, ix] = H[iz, ix] = amb + huegel; lat[k] = 999; if (i < 0) continue;
            var p = pts[i]; float W = halb[i], dx = X - p.x, dz = Z - p.z, q = dx * Mathf.Cos(p.yaw) - dz * Mathf.Sin(p.yaw), dc = Mathf.Clamp(q, -W, W), laengs = dx * Mathf.Sin(p.yaw) + dz * Mathf.Cos(p.yaw), ad = best[k] + W;
            int i2 = (i + (laengs >= 0 ? 1 : N - 1)) % N; var p2 = pts[i2]; float l2 = (X - p2.x) * Mathf.Sin(p2.yaw) + (Z - p2.z) * Mathf.Cos(p2.yaw), u = Mathf.Abs(laengs - l2) < .05f ? 0 : Mathf.Clamp01(laengs / (laengs - l2)), s = p.s + Mathf.Sign(laengs) * u * DS, ne = Mathf.Lerp(neig[i], neig[i2], u); // zwischen zwei Streckenpunkten stufenlos
            var f = teile.Find(t => s >= t.s && s < t.ende); float fh = f == null ? 0 : Hoehe(f, s - f.s, q), h = Mathf.Lerp(grund[i], grund[i2], u) + ne * dc, hp = huegel * Weich(W + 5, W + SEITE, ad);
            float lippe = Mathf.Abs(ne) * steilrand * Weich(W - WALL_INNEN, W + WALL_AUSSEN, Mathf.Sign(ne) * q); // Anlieger: außen steiler werdende Wand, ihr Kamm steht knapp hinter dem Bahnrand und fängt auf
            float fs = fh * (1 - Weich(W - .2f, W + 1.4f + fh * .85f, ad)), w = Weich(W, W + SEITE, ad); H[iz, ix] = h + (amb - h) * w + lippe * (1 - Weich(W + 1.6f, W + 8, ad)) + fs + hp; F[iz, ix] = H[iz, ix] - (f != null && f.art != "sprung" ? fs * f.schluck : 0); lat[k] = ad - W + this.W;
            erde[k] = Mathf.Max(1 - Weich(W, W + 2.5f, ad), Mathf.Max(Mathf.Clamp01(fs / .4f), Mathf.Clamp01((H[iz, ix] - fs - hp - amb - .6f) / 1.5f) * (1 - Weich(W + 2.5f, W + 5, ad)))); // weiter außen sind Dämme längst zugewachsen
        } });
        if (vorlage.kern == null) Ausritte();
        Weichzeichnen();
    }

    /// Reifenspuren in der Wiese: Hinter manchen Kurven kommt immer wieder einer von der Bahn ab und fährt in weitem Bogen zurück.
    /// von, bis = Meter auf der Runde, seite wie bei Rand, weit = so weit geht es höchstens hinaus. Dort steht nichts am Rand (MotocrossStreckenrand)
    public readonly List<(float von, float bis, int seite, float weit)> ausritte = new();
    void Ausritte()
    {
        const float HALB = .32f, ERDE = .85f; // halbe Breite einer Spur in Metern, so nackt ist sie
        ausritte.Clear();
        int nr = 0;
        for (int i = 0; i < N; i++)
        {
            if (Mathf.Abs(pts[i].k) < .02f) continue;
            int seite = pts[i].k > 0 ? -1 : 1; // außen
            while (i < N - 1 && Mathf.Abs(pts[i].k) >= .02f) i++;
            float von = pts[i].s - 3, lang = 30 + 14 * Bewuchs.Zahl(nr, 1, 460), weit = 5.5f + 3 * Bewuchs.Zahl(nr, 2, 460);
            if (nr++ % 2 == 1 || von + lang > L - 30) continue;
            ausritte.Add((von, von + lang, seite, weit));
            int zahl = 2 + (int)(3 * Bewuchs.Zahl(nr, 3, 460));
            for (int n = 0; n < zahl; n++)
            {
                float ab = von + 5 * Bewuchs.Zahl(nr, n, 461), l = lang * (.62f + .30f * Bewuchs.Zahl(nr, n, 462)), w = weit * (.45f + .55f * Bewuchs.Zahl(nr, n, 463));
                for (float s = 0; s < l; s += .3f)
                {
                    var p = Rand(ab + s, seite, -1 + (w + 1) * Mathf.Sin(Mathf.PI * s / l) + .3f * Mathf.Sin(s * .7f + n), out _);
                    int cx = Mathf.RoundToInt((p.x - x0) / RASTER), cz = Mathf.RoundToInt((p.z - z0) / RASTER);
                    for (int b = cz - 1; b <= cz + 1; b++) for (int a = cx - 1; a <= cx + 1; a++)
                    {
                        if (a < 0 || b < 0 || a >= FELD || b >= FELD) continue;
                        float dx = x0 + a * RASTER - p.x, dz = z0 + b * RASTER - p.z, e = ERDE * (1 - Weich(HALB * .6f, HALB * 2.2f, Mathf.Sqrt(dx * dx + dz * dz)));
                        erde[b * FELD + a] = Mathf.Max(erde[b * FELD + a], e);
                    }
                }
            }
        }
    }

    // ---------- Freeride-Park ----------
    /// Erst alle Linien ziehen und auf das Gelände legen, dann auf jede freie Gerade den größten Sprung setzen, der dort mit vollem Gas aufgeht
    void Park(bool nurKarte)
    {
        for (int i = 0; i < linien.Length; i++) { var l = linien[i]; l.Schwinge((x, z) => linien.Where(o => o != l).Min(o => o.ZumZug(x, z)), i + 1); }
        var P = new List<Punkt>(); foreach (var l in linien) { if (P.Count > 0 && !l.rund) { Fange(l, 0, P); Fange(l, l.wege.Length - 2, P); } l.ab = P.Count; l.Ziehe(P); l.bis = P.Count; }
        pts = P.ToArray(); N = linien[0].bis; L = N * DS; for (int i = 0; i < pts.Length; i++) pts[i].s = i * DS; plan = new Abschnitt[0]; x0 = z0 = -weit / 2;
        ax = pts.Min(p => p.x); bx = pts.Max(p => p.x); az = pts.Min(p => p.z); bz = pts.Max(p => p.z); if (Mathf.Max(Mathf.Max(-ax, bx), Mathf.Max(-az, bz)) > weit / 2 - RANDSTREIFEN) throw new Exception("Freeride-Linien passen nicht ins Gelände");
        var kern = (Parkkern)vorlage.kern; kern.Neu(pts, W, id); grund = pts.Select(p => kern.Grund(p.x, p.z)).ToArray(); teile.Add(new Hindernis { art = "start", name = "Start", s = 10, ende = 10 }); teile.Add(new Hindernis { art = "deck", name = "Startrampe", n = 19, welle = 1, h = 1.1f, schluck = 0, s = 1, ende = 20 });
        foreach (var l in linien) { int glatt = l.stil switch { 'E' => 7, 'N' => 13, 'F' => 20, _ => 28 }; Hohlweg(l); Glaette(grund, l, glatt); Glaette(grund, l, glatt); Anschluss(l, l.ab, 1); Anschluss(l, l.bis - 1, -1); }
        var zu = Besetzt(); for (int i = 0; i < 24 / DS; i++) zu[i] = true; /* die Startrampe */ foreach (var l in linien) { Bestuecke(l, zu); if (System.Array.IndexOf(Parkkern.HOLZWAENDE, l.name) >= 0) Holzwand(l); Glaette(grund, l, 6); } ParkTempo(); if (!nurKarte) ParkGelaende(kern);
    }
    /// Anfang oder Ende einer Linie genau auf die frühere Linie setzen, an der sie abzweigt: Deren Bögen haben den Punkt verschoben
    static void Fange(Linie l, int e, List<Punkt> P)
    {
        float x = l.wege[e], z = l.wege[e + 1], best = 26 * 26; int q = -1;
        for (int i = 0; i < P.Count; i++) { float dx = P[i].x - x, dz = P[i].z - z, d = dx * dx + dz * dz; if (d < best) { best = d; q = i; } }
        foreach (var p in Parkkern.PLAETZE) if ((p.x - x) * (p.x - x) + (p.z - z) * (p.z - z) < p.r * p.r) return; // auf den Plätzen laufen alle frei zusammen
        if (q >= 0) { l.wege[e] = P[q].x; l.wege[e + 1] = P[q].z; }
    }
    /// Stellenweise liegt die Linie tiefer als das Gelände: ein Hohlweg mit Böschungen links und rechts. An den Enden nie
    void Hohlweg(Linie l)
    {
        if (l.Hohl <= 0) return;
        for (int i = l.ab; i < l.bis; i++) { float s = i * DS, ende = l.rund ? 1 : Weich(10, 40, Mathf.Min(i - l.ab, l.bis - 1 - i) * DS); grund[i] -= l.Hohl * ende * Weich(.40f, .60f, Bewuchs.Rausch(s * .013f, l.ab * .37f, 433)); }
    }
    /// Gleitendes Mittel über ±r Punkte einer Linie
    void Glaette(float[] w, Linie l, int r)
    {
        int n = l.bis - l.ab; var o = new float[n]; float Hol(int i) => w[l.ab + (l.rund ? (i % n + n) % n : Mathf.Clamp(i, 0, n - 1))]; double q = 0; for (int j = -r; j <= r; j++) q += Hol(j);
        for (int i = 0; i < n; i++) { o[i] = (float)(q / (2 * r + 1)); q += Hol(i + r + 1) - Hol(i - r); } Array.Copy(o, 0, w, l.ab, n);
    }
    /// Beginnt oder endet eine Linie auf einer früheren, übernimmt sie dort deren Höhe: Beim Abbiegen spürt man keine Stufe
    void Anschluss(Linie l, int e, int hin)
    {
        if (l.ab == 0) return; float best = 14 * 14; int q = -1; for (int i = 0; i < l.ab; i++) { float dx = pts[i].x - pts[e].x, dz = pts[i].z - pts[e].z, d = dx * dx + dz * dz; if (d < best) { best = d; q = i; } }
        if (q < 0) return; float dh = grund[q] - grund[e]; for (int i = e, k = 0; i >= l.ab && i < l.bis && k < 90; i += hin, k++) grund[i] += dh * (1 - Weich(8, 45, k * DS));
    }
    /// Hier kommt kein Sprung hin: neben einer anderen Linie, an Abzweigen und auf den Plätzen
    bool[] Besetzt()
    {
        var zu = new bool[pts.Length]; const int G = 3;
        foreach (var l in linien) Parallel.For(0, (l.bis - l.ab + G - 1) / G, nr =>
        {
            int i = l.ab + nr * G; var p = pts[i]; bool da = false; foreach (var q in Parkkern.PLAETZE) da |= (p.x - q.x) * (p.x - q.x) + (p.z - q.z) * (p.z - q.z) < (q.r + 7) * (q.r + 7);
            foreach (var o in linien) { if (da || o == l) continue; float r = l.Breite + o.Breite + 6; for (int j = o.ab; j < o.bis; j += G) { float dx = pts[j].x - p.x, dz = pts[j].z - p.z; if (dx * dx + dz * dz < r * r) { da = true; break; } } }
            if (da) for (int j = i; j < Mathf.Min(l.bis, i + G); j++) zu[j] = true;
        });
        return zu;
    }
    /// Hindernis aus dem Thema einer Linie, passend für so viele Meter Platz. null = hier soll ein Sprung hin
    Hindernis Thema(Linie l, float s, float platz, int nr)
    {
        bool trail = l.stil == 'E'; string art = l.thema.Split(',')[nr % l.thema.Split(',').Length].Trim(), name = $"{l.name} {nr + 1}"; int Stueck(float je, int max) => Mathf.Clamp((int)(platz / je), 1, max);
        var f = art switch
        {
            "sprung" => null,
            "stamm" => Streckenplan.Staemme(name, 4, Stueck(5, 3), 5),
            "steine" => Streckenplan.Steine(name, 4, Mathf.Min(platz, 12)),
            "sand" => Streckenplan.Sand(name, 4, Mathf.Min(platz, 16), .26f),
            "huegel" => Streckenplan.Wellen(name, 4, Stueck(7, 3), 7, .6f),
            "stufen" => new Hindernis { art = "stufen", name = name, n = Stueck(trail ? 4.5f : 6, 3), welle = trail ? 4.5f : 6, h = trail ? .38f : .42f, schluck = .15f },
            "schraeg" => new Hindernis { art = "schraeg", name = name, n = Stueck(1, 14), welle = 1, h = trail ? .36f : .30f, schluck = 0, seite = nr % 2 == 0 ? 1 : -1 },
            "knueppel" => new Hindernis { art = "knueppel", name = name, n = Stueck(1, 14), welle = 1, h = .20f, schluck = 0 },
            _ => Streckenplan.Wurzeln(name, 4, Mathf.Min(platz, 10)),
        };
        if (f == null) return null; f.s = s; f.ende = s + f.Laenge; int a = Index(s), b = Mathf.Min(Index(f.ende), l.bis - 1); f.hinab = grund[b] < grund[a]; return f;
    }
    const float TAKT = 2.5f; // Meter zwischen zwei Hindernissen eines Trails: kurz genug, dass der Rhythmus nicht abreißt
    /// Enduro-Trail: auf jede freie Gerade die nächsten Hindernisse aus dem Thema der Linie. Keine Sprünge, dafür Technik
    void Trail(Linie l, bool[] zu)
    {
        int n = l.bis - l.ab, nr = 0; float weg = 0; bool Frei(int k) => !zu[l.ab + k] && Mathf.Abs(pts[l.ab + k].k) < 1e-4f;
        for (int i = 0; i < n; i++)
        {
            if (!Frei(i)) { weg = 0; continue; } weg += DS; if (weg < TAKT) continue; int bis = i; while (bis + 1 < n && Frei(bis + 1)) bis++; float platz = (bis - i) * DS - 1.5f; if (platz < 5) continue;
            var f = Thema(l, (l.ab + i) * DS, platz, nr); if (f == null) { nr++; continue; } teile.Add(f); nr++; i += Mathf.RoundToInt(f.Laenge / DS); weg = 0;
        }
    }
    /// Holzwand in die weiteste Kurve einer Linie: Der Anlieger bekommt Bretter (Editor/MotocrossHolz.cs), der Boden bleibt, wie er ist
    void Holzwand(Linie l)
    {
        int best = -1, zahl = 0; for (int i = l.ab; i < l.bis;) { float k = pts[i].k; int j = i; while (j < l.bis && Mathf.Abs(pts[j].k - k) < 1e-5f) j++; if (Mathf.Abs(k) > .02f && j - i > zahl && !teile.Exists(f => f.ende > i * DS && f.s < j * DS)) { best = i; zahl = j - i; } i = j; }
        if (zahl * DS < 9) return; int n = Mathf.FloorToInt(zahl * DS - 3); teile.Add(new Hindernis { art = "wand", name = l.name + " Holzwand", n = n, welle = 1, h = 0, schluck = 0, s = best * DS + 1.5f, ende = best * DS + 1.5f + n, seite = pts[best].k > 0 ? 1 : -1 });
    }
    void Bestuecke(Linie l, bool[] zu)
    {
        if (l.stil == 'E') { Trail(l, zu); return; }
        int n = l.bis - l.ab, nr = 0; var cap = new float[n]; for (int i = 0; i < n; i++) { float k = Mathf.Abs(pts[l.ab + i].k); cap[i] = k > 1e-4f ? KurvenTempo(1 / k) * AUSFAHRT : B.spitze * .9f; }
        for (int r = 0; r < 2; r++) for (int i = n - 1; i >= 0; i--) if (i + 1 < n || l.rund) { float c = cap[(i + 1) % n]; cap[i] = Mathf.Min(cap[i], Mathf.Sqrt(c * c + 20 * DS)); }
        float Hoch(float s) { float q = s / DS - l.ab; q = l.rund ? Mathf.Repeat(q, n) : Mathf.Clamp(q, 0, n - 1); int i = Mathf.Min((int)q, n - 1), j = l.rund ? (i + 1) % n : Mathf.Min(i + 1, n - 1); return Mathf.Lerp(grund[l.ab + i], grund[l.ab + j], q - i); }
        float v = l.rund ? 22 : 17, weg = 0;
        for (int i = 0; i < n; i++)
        {
            float s = (l.ab + i) * DS; v = Mathf.Min(cap[i], Mathf.Sqrt(Mathf.Max(36, v * v + 2 * DS * B.Zug(v, 1, Mathf.Atan((Hoch(s + 1) - Hoch(s - 1)) / 2), B.spitze, .3f)))); bool Frei(int k) => !zu[l.ab + k] && Mathf.Abs(pts[l.ab + k].k) < 1e-4f;
            if (!Frei(i)) { weg = 0; continue; } weg += DS; if (weg < l.Anlauf) continue; int bis = i; while (bis + 1 < n && Frei(bis + 1)) bis++; float platz = (bis - i) * DS;
            // Hinter der Geraden kommt eine Kurve: nach dem Aufsetzen muss noch Platz zum Bremsen sein
            Hindernis f = l.thema != null ? platz > 9 ? Thema(l, s, platz - 5, nr) : null : l.Wellig(nr) && platz > 40 ? Wellen(l, s, platz, nr) : null; f ??= Springt(l, s, v, platz, nr, Hoch, cap, i) ?? (l.stil != 'G' && platz > 24 ? Wellen(l, s, platz, nr) : null);
            if (f == null && l.thema != null && platz > 9) f = Thema(l, s, platz - 5, ++nr); // kein Platz für einen Sprung, dann das Nächste aus dem Thema
            if (f == null) { weg = -1e9f; continue; } // auf dieser Geraden passt nichts mehr
            teile.Add(f); nr++; i += Mathf.RoundToInt((f.ende - f.s) / DS); weg = 0; v = f.art == "sprung" ? f.max : Mathf.Min(v, 26); if (f.art == "sprung") f.max = f.vKante * 1.5f;
        }
    }
    static Hindernis Wellen(Linie l, float s, float platz, int nr)
    {
        float lang = l.stil == 'N' ? 9 : 11, rest = l.stil == 'N' ? 11 : 13; int n = Mathf.Min(l.stil == 'N' ? 4 : 5, (int)((platz - rest) / lang)); // hinter der letzten Welle Platz zum Landen vor der Kurve
        return new Hindernis { art = "wellen", name = $"{l.name} {nr + 1}", n = n, welle = lang, h = l.stil == 'N' ? .55f : .75f, schluck = .12f, s = s, ende = s + n * lang };
    }
    /// Der größte Sprung, der ab s auf die Gerade passt. max trägt kurz das Tempo nach der Landung zurück
    Hindernis Springt(Linie l, float s, float v, float platz, int nr, Func<float, float> hoch, float[] cap, int hier)
    {
        var masse = l.Masse; for (int m = l.stil == 'S' && nr % 2 == 1 ? 1 : 0; m < masse.Length; m++)
        {
            var (rampe, h, landeH) = masse[m]; var f = new Hindernis { name = $"{l.name} {nr + 1}", anlauf = l.Anlauf, rampe = rampe, h = h, landeH = landeH, voll = l.stil is not ('S' or 'G') || nr % 2 == 0, zacken = l.stil is 'S' or 'G' && nr % 2 == 1 ? 1 : 0, s = s, v0 = v }; float ha = hoch(s - 4), lang = rampe + 45, steig = 0, nach = v; float Neig(float x) => KRUMM * h / rampe * Mathf.Pow(x / rampe, KRUMM - 1);
            for (int d = 0; d < 4; d++)
            {
                steig = (hoch(s + lang) - ha) / (lang + 4); float vk = v; // unter dem Sprung läuft das Gelände gerade durch
                for (float x = 0; x < rampe; x += .25f) vk = Mathf.Sqrt(Mathf.Max(25, vk * vk + .5f * B.Zug(vk, 1, Mathf.Atan(Neig(x) + steig), B.spitze, .3f)));
                f.theta = Mathf.Atan(Neig(rampe - 1.2f) + steig); f.vKante = vk; nach = Einpassen(f, x => steig * x); lang = f.Laenge;
            }
            int e = hier + Mathf.CeilToInt((lang + 14) / DS); if (lang + (l.stil is 'S' or 'G' ? 14 : l.thema != null ? 6 : 8) > platz || Mathf.Abs(steig) > .30f || nach > cap[e % cap.Length] + 2.5f) continue;
            f.holz = l.stil == 'N' || l.stil == 'S' && nr % 2 == 0 || l.stil == 'F' && nr % 5 == 1; f.ende = s + lang; f.max = nach; int a = Mathf.RoundToInt((s - 4) / DS), b = Mathf.RoundToInt(f.ende / DS), n = l.bis - l.ab; float hb = hoch(f.ende);
            for (int i = a; i <= b; i++) grund[l.ab + (l.rund ? (i - l.ab + n) % n : Mathf.Clamp(i - l.ab, 0, n - 1))] = Mathf.Lerp(ha, hb, (i - a) / (float)(b - a)); return f;
        }
        return null;
    }
    void ParkTempo()
    {
        int M = pts.Length; tempo = new float[M]; ecken = new float[M]; float top = B.spitze * .9f; for (int i = 0; i < M; i++) { float k = Mathf.Abs(pts[i].k); tempo[i] = k > 1e-4f ? Mathf.Min(top, KurvenTempo(1 / k)) : top; ecken[i] = k > 1e-4f ? KurvenTempo(1 / k) : B.spitze * 1.5f; }
        foreach (var f in teile) if (f.art == "sprung") for (float s = f.s - 6; s < f.s + f.rampe; s += .5f) { int i = Index(s); tempo[i] = Mathf.Min(tempo[i], f.v0 * 1.02f); } else for (float s = f.s; s < f.ende; s += .5f) { int i = Index(s); tempo[i] = Mathf.Min(tempo[i], f.Ruhig); ecken[i] = Mathf.Min(ecken[i], f.Mutig); }
        // Auf dem Trail begrenzt der Lenker das Tempo, nicht der Seitenhalt
        foreach (var l in linien) if (l.stil == 'E') for (int i = l.ab; i < l.bis; i++) { float k = Mathf.Abs(pts[i].k), eng = k > 1e-4f ? .9f / k : 99; tempo[i] = Mathf.Min(tempo[i], Mathf.Min(13, eng)); ecken[i] = Mathf.Min(ecken[i], Mathf.Min(15, eng * 1.1f)); }
        void Bremsen(float[] t, float b, bool[] auf = null) { foreach (var l in linien) for (int r = 0; r < 2; r++) for (int i = l.bis - 1; i >= l.ab; i--) if ((i + 1 < l.bis || l.rund) && (auf == null || !auf[i])) { float c = t[i + 1 < l.bis ? i + 1 : l.ab]; t[i] = Mathf.Min(t[i], Mathf.Sqrt(c * c + 2 * b * DS)); } }
        Bremsen(tempo, 7.5f); Bremsen(ecken, 8, Aufsetzer());
    }
    /// Wo zwei Linien zusammenkommen, füllt sich der Winkel zwischen ihnen: Statt eines Straßenkreuzes entsteht ein ausgefahrener Platz, in den jede Linie wie ein Trichter mündet.
    /// a, b = Meter neben den beiden nächsten Linien. Ergebnis = so viel näher liegt der Boden an der Fahrbahn
    const float TRICHTER = 14, BREITER = .30f; // Meter · so viel schwankt die Breite der Fahrbahn
    static float Trichter(float a, float b, float x, float z, float fern)
    {
        float k = TRICHTER * Mathf.Lerp(.2f, 1, fern) * (.55f + .9f * Bewuchs.Rausch(x * .07f, z * .07f, 451)), h = Mathf.Clamp01((k - (b - a)) / k);
        return h * h * k * .25f * Weich(-1.5f, 1, a);
    }
    /// 0 am Gipfel, 1 weiter unten: Oben bleiben die Abfahrten schmal, dazwischen soll Gras stehen und kein Platz aus Erde
    static float Gipfelfern(float x, float z) { var g = Parkkern.PLAETZE[0]; return Weich(30, 70, Mathf.Sqrt((x - g.x) * (x - g.x) + (z - g.z) * (z - g.z))); }
    /// Höhenfeld des Parks. An Kreuzungen und Abzweigen mischen sich die Fahrbahnen nach Abstand, deshalb bleibt überall alles stufenlos
    void ParkGelaende(Parkkern kern)
    {
        int Z = linien.Length, M = pts.Length; var neig = new float[M]; for (int i = 0; i < M; i++) neig[i] = -Mathf.Clamp(pts[i].k * 20, -bank, bank); foreach (var l in linien) { Glaette(neig, l, 22); Glaette(neig, l, 16); }
        // Ein Knüppeldamm liegt quer waagerecht: Sonst liefe die Neigung der letzten Kurve hinein, und auf einer Seite versänken die Stämme
        foreach (var f in teile) if (f.art == "knueppel")
        {
            var l = LinieBei(Index(f.s)); int von = Mathf.Max(l.ab, Index(f.s - DAMM_AUS)), bis = Mathf.Min(l.bis - 1, Index(f.ende + DAMM_AUS));
            for (int i = von; i <= bis; i++) neig[i] *= Weich(0, DAMM_AUS, Mathf.Max(f.s - i * DS, i * DS - f.ende));
        }
        var si = pts.Select(p => Mathf.Sin(p.yaw)).ToArray(); var co = pts.Select(p => Mathf.Cos(p.yaw)).ToArray(); var hind = new Hindernis[M]; foreach (var f in teile) if (f.Laenge > 0) for (float s = f.s; s < f.ende; s += DS) hind[Index(s)] = f;
        // Die Fahrbahn ist mal breiter, mal schmaler. Nicht an Sprüngen und nicht auf den Trails
        var mehr = new float[M]; foreach (var l in linien)
        {
            if (l.stil == 'E') continue; for (int i = l.ab; i < l.bis; i++) mehr[i] = hind[i] != null ? 0 : l.Breite * BREITER * Mathf.Clamp(3 * (Bewuchs.Rausch(i * DS * .035f, l.ab * .61f, 453) - .5f), -1, 1); Glaette(mehr, l, 10);
        }
        // 1. Je Linie der nächste Punkt zu jeder Zelle in ihrem Rechteck
        int[] kx = new int[Z], kz = new int[Z], kb = new int[Z], kh = new int[Z]; var weite = new float[Z][]; var punkt = new int[Z][];
        Parallel.For(0, Z, z =>
        {
            var l = linien[z]; int R = Mathf.CeilToInt((l.Breite * (1 + BREITER) + l.Saum + 1) / RASTER); float lx = 1e9f, hx = -1e9f, lz = 1e9f, hz = -1e9f; for (int i = l.ab; i < l.bis; i++) { lx = Mathf.Min(lx, pts[i].x); hx = Mathf.Max(hx, pts[i].x); lz = Mathf.Min(lz, pts[i].z); hz = Mathf.Max(hz, pts[i].z); }
            int X0 = Mathf.Max(0, Mathf.FloorToInt((lx - x0) / RASTER) - R - 1), X1 = Mathf.Min(feld - 1, Mathf.CeilToInt((hx - x0) / RASTER) + R + 1), Z0 = Mathf.Max(0, Mathf.FloorToInt((lz - z0) / RASTER) - R - 1), Z1 = Mathf.Min(feld - 1, Mathf.CeilToInt((hz - z0) / RASTER) + R + 1), b = X1 - X0 + 1, h = Z1 - Z0 + 1;
            var w = new float[b * h]; Array.Fill(w, 1e9f); var q = new int[b * h];
            for (int i = l.ab; i < l.bis; i++)
            {
                float px = (pts[i].x - x0) / RASTER - X0, pz = (pts[i].z - z0) / RASTER - Z0; int cx = Mathf.RoundToInt(px), cz = Mathf.RoundToInt(pz);
                for (int iz = Mathf.Max(0, cz - R); iz <= Mathf.Min(h - 1, cz + R); iz++) for (int ix = Mathf.Max(0, cx - R); ix <= Mathf.Min(b - 1, cx + R); ix++) { float dx = ix - px, dz = iz - pz, d = dx * dx + dz * dz; int k = iz * b + ix; if (d < w[k]) { w[k] = d; q[k] = i; } }
            }
            kx[z] = X0; kz[z] = Z0; kb[z] = b; kh[z] = h; weite[z] = w; punkt[z] = q;
        });
        // 2. Zeile für Zeile zusammensetzen
        H = new float[feld, feld]; F = new float[feld, feld]; lat = new float[feld * feld]; erde = new float[feld * feld]; nah = new int[feld * feld];
        Parallel.For(0, feld, iz =>
        {
            float[] rand = new float[Z], dazu = new float[Z], wellen = new float[Z], da = new float[Z]; var ganz = new bool[Z]; // ganz = bleibt auch neben anderen Linien in voller Höhe: die Startrampe
            for (int ix = 0; ix < feld; ix++)
            {
                int c = iz * feld + ix, zahl = 0, ni = -1, wer = 0; float X = ix * RASTER + x0, Y = iz * RASTER + z0, amb = kern.Grund(X, Y), huegel = kern.Huegel(X, Y), rest = 1, sw = 0, sh = 0, lo = 999, lo2 = 999, e = kern.Blank(X, Y), spr = 0, weg = 1, fern = Gipfelfern(X, Y), schmal = Mathf.Lerp(.3f, 1, fern);
                for (int z = 0; z < Z; z++)
                {
                    int a = ix - kx[z], b = iz - kz[z]; if (a < 0 || b < 0 || a >= kb[z] || b >= kh[z]) continue; var l = linien[z]; float ad = Mathf.Sqrt(weite[z][b * kb[z] + a]) * RASTER, saum = l.Saum, m = ad - l.Breite - mehr[punkt[z][b * kb[z] + a]]; if (m >= saum) continue; weg = Mathf.Min(weg, Weich(.25f * saum, saum - .5f, m));
                    int i = punkt[z][b * kb[z] + a]; var p = pts[i]; float dx = X - p.x, dz = Y - p.z, q = dx * co[i] - dz * si[i], laengs = dx * si[i] + dz * co[i]; int i2 = i + (laengs >= 0 ? 1 : -1); if (i2 >= l.bis) i2 = l.rund ? l.ab : i; else if (i2 < l.ab) i2 = l.rund ? l.bis - 1 : i;
                    float l2 = (X - pts[i2].x) * si[i2] + (Y - pts[i2].z) * co[i2], u = i2 == i || Mathf.Abs(laengs - l2) < .05f ? 0 : Mathf.Clamp01(laengs / (laengs - l2)), s = p.s + Mathf.Sign(laengs) * u * DS, ne = Mathf.Lerp(neig[i], neig[i2], u);
                    var f = hind[i] ?? hind[i2]; float fh = f == null || s < f.s || s >= f.ende ? 0 : Hoehe(f, s - f.s, q), h = Mathf.Lerp(grund[i], grund[i2], u) + ne * Mathf.Clamp(q, -l.Breite, l.Breite), fs = fh * (1 - Weich(-.2f, Mathf.Min(1.4f + fh * .85f, saum), m)), w = 1 - Weich(0, saum, m);
                    float lippe = Mathf.Abs(ne) * steilrand * Weich(l.Breite - Mathf.Min(WALL_INNEN, .7f * l.Breite), l.Breite + WALL_AUSSEN, Mathf.Sign(ne) * q) * (1 - Weich(Mathf.Min(1.6f, .3f * saum), Mathf.Min(8, saum), m));
                    rand[zahl] = m; ganz[zahl] = f != null && f.art == "deck"; dazu[zahl] = lippe + fs; wellen[zahl] = f != null && f.art != "sprung" ? fs * f.schluck : 0; zahl++; rest *= 1 - w; sw += w * w; sh += w * w * h; da[zahl - 1] = 1 - Weich(.45f * saum, .9f * saum, m); if (m < lo) { lo2 = lo; lo = m; ni = i; wer = zahl - 1; } else lo2 = Mathf.Min(lo2, m); e = Mathf.Max(e, Mathf.Max(1 - Weich(0, l.stil == 'E' ? .5f : (l.stil == 'N' ? 1.6f : 2.5f) * schmal, m), Mathf.Clamp01(fs / .4f)));
                }
                if (lo2 < 30)
                {   // Am Ende ihres Saums verschwindet eine Linie aus der Rechnung. Bis dahin muss der Trichter ausgelaufen sein, sonst reißt die Fahrbahn mitten im Weg ab
                    float trichter = 0;
                    for (int j = 0; j < zahl; j++) if (j != wer && da[j] > 0) trichter = Mathf.Max(trichter, Trichter(lo, rand[j], X, Y, fern) * da[wer] * da[j]);
                    lo -= trichter;
                    e = Mathf.Max(e, 1 - Weich(0, 2 * schmal, lo)); }
                float y = sw > 0 ? amb * rest + (1 - rest) * sh / sw : amb, schluck = 0; if (zahl > 0) e = Mathf.Max(e, Mathf.Clamp01((y - amb - .6f) / 1.5f) * (1 - Weich(5, 11, lo)));
                for (int j = 0; j < zahl; j++) { float platz = 1; for (int o = 0; o < zahl; o++) if (o != j && !ganz[j]) platz *= Weich(.5f, 6, rand[o]); spr += dazu[j] * platz; schluck += wellen[j] * platz; } // Anlieger und Sprünge hören dort auf, wo eine andere Linie kreuzt
                H[iz, ix] = y + spr + huegel * weg; F[iz, ix] = H[iz, ix] - schluck; nah[c] = ni; lat[c] = ni < 0 ? 999 : lo + W; erde[c] = e;
            }
        });
        Weichzeichnen();
    }

    /// Bremsen für die Kurve hinter einem Sprung geht erst nach der Landung: Vor keinem Sprung wird gebremst, und in der Luft greift kein Reifen. true = hier setzt man gerade auf, weiter zurück reicht der Bremsweg nicht
    bool[] Aufsetzer() { var a = new bool[pts.Length]; foreach (var f in teile) if (f.max > 0) a[Index(f.s + f.rampe + f.luecke + f.hang * .5f)] = true; return a; }

    /// Kleine Löcher und Rillen, die nur Federung und Kamera spüren (± 5 cm), feiner als das Höhenraster
    public static float Rau(float x, float z) => (Bewuchs.Rausch(x * .85f, z * .85f, 9) - .5f) * .16f + (Bewuchs.Rausch(x * 2.3f, z * 2.3f, 10) - .5f) * .05f;
    public float Hoch(float x, float z) => Lies(F, x, z);
    public float Sicht(float x, float z) => Lies(H, x, z);
    float Lies(float[,] H, float x, float z)
    {
        float fx = Mathf.Clamp((x - x0) / RASTER, 0, feld - 1.001f), fz = Mathf.Clamp((z - z0) / RASTER, 0, feld - 1.001f); int i = (int)fx, j = (int)fz; float a = fx - i, b = fz - j;
        return (H[j, i] * (1 - a) + H[j, i + 1] * a) * (1 - b) + (H[j + 1, i] * (1 - a) + H[j + 1, i + 1] * a) * b;
    }
    public float Neigung(float x, float z, float yaw, float d0, float d1) { float sx = Mathf.Sin(yaw), cz = Mathf.Cos(yaw); return Mathf.Atan((Hoch(x + sx * d1, z + cz * d1) - Hoch(x + sx * d0, z + cz * d0)) / (d1 - d0)); }
    public int Zelle(float x, float z) => Mathf.Clamp(Mathf.RoundToInt((z - z0) / RASTER), 0, feld - 1) * feld + Mathf.Clamp(Mathf.RoundToInt((x - x0) / RASTER), 0, feld - 1);
    public int Index(float s) => frei && s >= L ? Mathf.Min((int)(s / DS + .01f), pts.Length - 1) : Mathf.Clamp((int)(Mathf.Repeat(s, L) / L * N), 0, N - 1);
    /// d Meter weiter auf derselben Linie: Die Runde geht im Kreis, Abzweige hören an ihrem Ende auf
    public float Vor(float s, float d) { if (!frei) return s + d; if (s < L) return Mathf.Repeat(s + d, L); var l = LinieBei(Index(s)); return Mathf.Clamp(s + d, l.ab * DS, (l.bis - 1) * DS); }
    /// Zu welcher Linie gehört dieser Punkt?
    public Linie LinieBei(int punkt) { foreach (var l in linien) if (punkt < l.bis) return l; return linien[linien.Length - 1]; }
    public Vector3 Ort(float s, float quer, out float yaw) { var p = pts[Index(s)]; yaw = p.yaw; float x = p.x + Mathf.Cos(p.yaw) * quer, z = p.z - Mathf.Sin(p.yaw) * quer; return new(x, Hoch(x, z), z); }
    public float Start => teile[0].s;
    /// Sprung nach seiner Aufgabe statt nach seinem Namen: tisch (breit und hoch, für Whips), klippe, gross, ziel, weit, wellen, erster, wald.
    /// Jede Strecke hat zu jeder Aufgabe ein Hindernis, die Namen sind überall andere
    public Hindernis Rolle(string rolle) => vorlage.rollen.TryGetValue(rolle, out var n) && teile.Find(f => f.name == n) is { } g ? g : teile.Find(f => f.art == "sprung");
    public Hindernis Bei(float s, float vor = 0, float nach = 0) => teile.Find(f => f.Laenge > 0 && s >= f.s - vor && s < f.ende + nach);

    /// Tempo-Profil der Ideallinie: Kurven nach Seitenhalt, vor Sprüngen Planungstempo, rückwärts gebremst
    void Tempo()
    {
        tempo = new float[N]; ecken = new float[N]; float top = B.spitze * .9f; for (int i = 0; i < N; i++) { float k = Mathf.Abs(pts[i].k); tempo[i] = k > 1e-4f ? Mathf.Min(top, KurvenTempo(1 / k, neigAnteil[i])) : top; ecken[i] = k > 1e-4f ? KurvenTempo(1 / k, neigAnteil[i]) : B.spitze * 1.5f; }
        foreach (var f in teile) { if (f.art == "sprung") for (float s = f.s - 6; s < f.s + f.rampe; s += .5f) { int i = Index(s); tempo[i] = Mathf.Min(tempo[i], f.v0 * 1.02f); } else for (float s = f.s; s < f.ende; s += .5f) { int i = Index(s); tempo[i] = Mathf.Min(tempo[i], f.Ruhig); ecken[i] = Mathf.Min(ecken[i], f.Mutig); } }
        void Bremsen(float[] t, float b, bool[] auf = null) { for (int r = 0; r < 2; r++) for (int i = N - 1; i >= 0; i--) if (auf == null || !auf[i]) { float n = t[(i + 1) % N]; t[i] = Mathf.Min(t[i], Mathf.Sqrt(n * n + 2 * b * (L / N))); } }
        Bremsen(tempo, 7.5f); Bremsen(ecken, 8, Aufsetzer());
    }
}
