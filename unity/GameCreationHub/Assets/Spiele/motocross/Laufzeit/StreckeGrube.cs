using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Verlauf und Gelände der Roten Grube. Steht für sich, damit eine Änderung hier nur diese Szene neu baut (spiel.json, „szenen“)
public partial class Streckenplan
{
    /// Supercross in der Lehmgrube: schmale Bahnen dicht nebeneinander, jede mit einem anderen Takt, dazwischen Schüsseln, eine flache Kehre und eine enge Schikane.
    /// Zum Merken: der Rote Riese am Boden der Grube, die Kante mit dem Drachenrücken dahinter (vier Rollen bergauf), der Grubensprung mit zwei Zacken in der Lücke.
    /// 'R' dreht gegen den Uhrzeiger, 'L' mit (von oben). Den Rest der Runde schließt Strecke.Schliessen.
    /// Kulissenplan.Grube stellt den Brecher zwischen „Baggerwellen“ und „Takt 6“: beide Namen behalten
    static Streckenplan Grube() => new()
    {
        frei = true, breite = 3.8f, bank = .55f, steilrand = 2.6f, auslauf = 13, lagerBei = 20, kern = new Grubenkern(),
        teile = new[]
        {
            G(Tor(), S("Erdrutsch", 32, 11, 1.2f, 1.8f, true)).Breit(5.6f).Aus(33),
            K('R', 127, 18).Wall(1.25f).Breit(5f),
            // Takt A: Double, Triple, Table
            G(S("Takt 1", 16, 7, .9f, 1.3f), Triple("Takt 2", 8, 7, 1.1f, 1.5f), S("Takt 3", 8, 7, .9f, 1.6f, true)).Aus(41), // mit 114 km/h aus dem Takt: 45 m Platz, so reicht die echte Bremse bis zur Kurve
            K('L', 166, 11.5f).Wall(.85f), // höher wird der Wall zur Schanze: Wer zu weit außen ankam, flog zehn Meter hoch
            G(Whoops("Baggerwellen", 9, 13)),
            K('R', 177, 10).Flach(),
            // Hinunter auf den Boden der Grube
            G(S("Roter Riese", 18, 14, 2.6f, 3f, true)).Hoch(-3).Breit(4.5f).Aus(18),
            K('R', 98, 14).Wall(1.3f).Breit(4.4f),
            // Mit Schwung über die Kante, danach der Drachenrücken: Rollen, die immer höher liegen
            G(S("Kante", 13, 9, 1.5f, 2.3f, true), Wellen("Drachenrücken", 10, 4, 9, .7f)).Hoch(6),
            K('R', 120, 13),
            G(S("Lehmflug", 18, 11, 1.6f, 2.1f, true)).Hoch(-3).Breit(4.4f).Aus(20),
            // Schikane
            K('L', 55, 12).Flach(),
            G(Sand("Lehmgrund", 5, 20, .24f)),
            K('L', 142, 11).Wall(1.2f),
            // Takt B: Table, Quad, Table, Rollen
            G(S("Takt 4", 20, 7, .9f, 1.3f, true), Triple("Takt 5", 8, 8, 1.2f, 1.6f, 2), S("Takt 6", 8, 7, .9f, 1.5f, true), Wellen("Takt 7", 9, 3, 9, .8f)),
            K('R', 135, 16).Wall(),
            G(Triple("Grubensprung", 18, 12, 1.9f, 2.5f, 2)).Breit(4.5f).Aus(18),
            K('R', 64, 18).Haengt().Breit(4.4f),
            G(S("Raus hier", 14, 10, 1.5f, 2.1f, true)).Hoch(1).Breit(4.6f),
            Frei(26).Breit(5.6f),
        },
        rollen = new() { ["erster"] = "Erdrutsch", ["tisch"] = "Roter Riese", ["klippe"] = "Kante", ["gross"] = "Grubensprung", ["wald"] = "Takt 1", ["weit"] = "Lehmflug", ["ziel"] = "Raus hier", ["wellen"] = "Baggerwellen" },
    };
}

/// Abgebaute Lehmgrube: flacher Boden mit einem tieferen Kessel in der Mitte, ringsum senkrechte Wände in drei Stufen, dazwischen Abraumkegel
public partial class Grubenkern : Gelaendekern
{
    public const float ABSTAND = 30; // Fuß der ersten Wand, von der Hülle der Strecke aus
    /// Stufen der Wand: wo sie steht (Meter hinter dem Fuß), wie hoch sie ist
    public static readonly (float ab, float hoch)[] STUFEN = { (0, 7), (8.5f, 6), (17, 5) };
    public const float STEIL = 1.7f; // so viele Meter braucht eine Stufe bis oben
    /// Wo Stufe i an dieser Stelle beginnt, Meter hinter dem Fuß: Die Absätze sind verschieden breit
    public float Stufe(int i, float x, float z) => STUFEN[i].ab * (.8f + .5f * Bewuchs.Rausch(x * .025f, z * .025f, 214 + i));
    Vector4[] kegel; // Mitte x, z, Höhe, Halbmesser

    public override void Neu(Punkt[] p, float W, string id)
    {
        base.Neu(p, W, id); var neu = new List<Vector4>();
        for (int j = -7; j <= 7; j++) for (int i = -7; i <= 7; i++)
        {
            float x = cx + (i + .7f * (Bewuchs.Zahl(i, j, 201) - .5f)) * 34, z = cz + (j + .7f * (Bewuchs.Zahl(i, j, 202) - .5f)) * 34, h = 2.6f + 5f * Bewuchs.Zahl(i, j, 203), r = h * 1.75f;
            if (Bewuchs.Zahl(i, j, 204) > .62f || Huelle(x, z) > ABSTAND - r - 3 || ZurStrecke(x, z) < r + W + 9) continue; neu.Add(new(x, z, h, r));
        }
        kegel = neu.ToArray();
    }
    /// Meter hinter dem Fuß der untersten Wand, mit Buchten und Regenrinnen
    public float HinterFuss(float x, float z) => HinterFuss(x, z, Huelle(x, z));
    /// huelle = Huelle(x, z), wenn sie schon gerechnet ist
    float HinterFuss(float x, float z, float huelle) => huelle - ABSTAND - 9 * Bewuchs.Rausch(x * .017f, z * .017f, 211) - 2.2f * (Bewuchs.Rausch(x * .11f, z * .11f, 212) - .5f) - .9f * (Bewuchs.Rausch(x * .33f, z * .33f, 213) - .5f);
    public override float Grund(float x, float z)
    {
        float dx = x - cx, dz = z - cz, h = Strecke.BODEN + 2.4f * Mathf.Sin(x * .021f + .6f) * Mathf.Cos(z * .018f + 1.1f) + 1.0f * Mathf.Sin((x - z) * .033f) - 7.5f * Mathf.Exp(-(dx * dx + dz * dz) / (95 * 95));
        float aussen = Huelle(x, z); if (aussen < ABSTAND - 8) return h; float d = HinterFuss(x, z, aussen);
        h += 1.6f * Weich(-9, 0, d); // Schuttfuß vor der Wand
        for (int i = 0; i < STUFEN.Length; i++) { float a = Stufe(i, x, z); h += STUFEN[i].hoch * Weich(a, a + STEIL, d); }
        return h + Mathf.Min(Mathf.Max(0, d - 20) * .09f, 6) + 2.5f * Weich(18, 40, d) * (Bewuchs.Rausch(x * .03f, z * .03f, 219) - .3f);
    }
    public override float Huegel(float x, float z)
    {
        float h = .5f * Bewuchs.Rausch(x * .07f, z * .07f, 221), flaeche = Flaeche(x, z); foreach (var k in kegel) { float dx = x - k.x, dz = z - k.y, r = Mathf.Sqrt(dx * dx + dz * dz); if (r > k.w * 1.3f) continue; r += (Bewuchs.Rausch(x * .22f, z * .22f, 222) - .5f) * 1.8f; float t = Mathf.Clamp01(1 - r / k.w); h = Mathf.Max(h, k.z * (t < .85f ? t : .85f + (t - .85f) * .45f)); } return flaeche + Mathf.Max(h, Haufen(x, z));
    }
}

/// Der Boden der Grube neben der Strecke: Lkw-Pisten, flache Abbaustufen, Abraumhaufen in Reihen und Schlammsenken.
/// Alles steckt im Gelände und in der Mischung der Bodenlagen, kostet also beim Zeichnen nichts. Die Formen beginnen erst weit neben
/// der Bahn und nie im Auslauf (zahm), deshalb fährt sich die Strecke wie vorher
public partial class Grubenkern
{
    const float RING = 15.5f;               // so weit außerhalb der Hülle läuft die Piste um die Grube
    const float OBEN = 38;                  // Feldweg auf der Ebene, Meter hinter dem Wandfuß
    public const float PISTE = 4.6f;        // halbe Breite der Lkw-Piste samt Rand
    const float ABSATZ = .95f;              // Höhe einer Abbaustufe
    const float GITTER = 4; const int GN = 131; // Raster der Maske zahm
    float[] zahm;                           // 1 = hier darf das Gelände Formen haben, 0 = an der Bahn oder im Auslauf
    List<Vector4>[] haufen;                 // Abraumhaufen nach 32-m-Feldern: Mitte x, z, Höhe, Halbmesser
    public Vector4[] mulden { get; private set; } // Schlammsenken: Mitte x, z, Tiefe, Halbmesser
    const int EIMER = 32; const float FELD = 32;

    float lager; int seite; // Fahrerlager: Meter auf der Runde, −1 links, 1 rechts. Zelte und Werkstatt brauchen dort ebenen Boden
    float NebenDemLager(float x, float z, float W)
    {
        var p = pts[(int)(Mathf.Repeat(lager / Strecke.DS, pts.Length))]; float dx = x - p.x, dz = z - p.z, c = Mathf.Cos(p.yaw), s = Mathf.Sin(p.yaw), quer = (dx * c - dz * s) * seite;
        return Weich(0, 8, Mathf.Max(Mathf.Abs(dx * s + dz * c) - 36, Mathf.Max(-quer, quer - W - 44)));
    }

    /// Einmal, wenn der Verlauf feststeht: Die Planung davor braucht nur Grund()
    public void Boden(float W, float lagerBei, int lagerSeite)
    {
        lager = lagerBei; seite = lagerSeite;
        zahm = new float[GN * GN];
        for (int j = 0; j < GN; j++) for (int i = 0; i < GN; i++)
        {
            float x = cx + (i - GN / 2) * GITTER, z = cz + (j - GN / 2) * GITTER;
            if (Huelle(x, z) < ABSTAND + 50) zahm[j * GN + i] = Weich(W + 9, W + 17, ZurStrecke(x, z)) * (Auslauf(x, z, 34) ? 0 : NebenDemLager(x, z, W));
        }
        haufen = new List<Vector4>[EIMER * EIMER];
        var tief = new List<Vector4>();
        bool Frei(float x, float z, float r) => Huelle(x, z) < ABSTAND - r - 6 && NebenDemLager(x, z, W) > .9f && ZurStrecke(x, z) > r + W + 9 && !Auslauf(x, z, 30 + r) && Mathf.Abs(Piste(x, z)) > r + 3.6f;
        for (int j = -13; j <= 13; j++) for (int i = -13; i <= 13; i++)
        {
            float x = cx + (i + .8f * (Bewuchs.Zahl(i, j, 241) - .5f)) * 19, z = cz + (j + .8f * (Bewuchs.Zahl(i, j, 242) - .5f)) * 19, was = Bewuchs.Zahl(i, j, 243);
            if (was < .42f)
            {
                float r = 5 + 3.5f * Bewuchs.Zahl(i, j, 244);
                if (Frei(x, z, r) && tief.All(m => Fern(m, x, z) > m.w + r + 8) && kegel.All(k => Fern(k, x, z) > k.w + r)) tief.Add(new(x, z, .75f + .035f * r, r));
            }
            else if (was < .92f) Reihe(x, z, i, j, (X, Z, r) => Frei(X, Z, r) && ZurStrecke(X, Z) > r + W + 14, tief); // mehr Abstand als die Senken: Wer von der Bahn kommt, soll nicht in den Haufen fahren
        }
        mulden = tief.ToArray();
    }
    static float Fern(Vector4 k, float x, float z) => Mathf.Sqrt((x - k.x) * (x - k.x) + (z - k.y) * (z - k.y));
    /// Wie Kipper abladen: Ladungen verschiedener Größe übereinander, vom Radlader zu einem unregelmäßigen Wall zusammengeschoben
    void Reihe(float x, float z, int i, int j, System.Func<float, float, float, bool> frei, List<Vector4> tief)
    {
        float w = Bewuchs.Zahl(i, j, 245) * Mathf.PI, c = Mathf.Cos(w), s = Mathf.Sin(w);
        for (int q = 0; q < 2; q++) for (int k = -2; k <= 2; k++)
        {
            int nr = q * 5 + k + 2; float u = k * 3.1f + 2.6f * (Bewuchs.Zahl(i * 11 + nr, j, 246) - .5f), v = (q - .5f) * 3.6f + 2.2f * (Bewuchs.Zahl(i * 11 + nr, j, 247) - .5f), z0 = Bewuchs.Zahl(i * 11 + nr, j, 248);
            float X = x + c * u + s * v, Z = z - s * u + c * v, h = .7f + 2.0f * z0 * z0 * (1.2f - .1f * k * k), r = .5f + h * 1.55f; // in der Mitte am höchsten, so wachsen die Ladungen zu einem Wall zusammen
            if (Bewuchs.Zahl(i * 11 + nr, j, 249) < .22f || !frei(X, Z, r) || tief.Any(m => Fern(m, X, Z) < m.w + r)) continue;
            int e = Eimer(X, Z); (haufen[e] ??= new()).Add(new(X, Z, h, r));
        }
    }
    int Eimer(float x, float z) => Mathf.Clamp((int)((z - cz) / FELD + EIMER / 2), 0, EIMER - 1) * EIMER + Mathf.Clamp((int)((x - cx) / FELD + EIMER / 2), 0, EIMER - 1);

    /// Außen an Kurven und dahinter bleibt der Boden glatt, dorthin rutscht man. Wie Bewuchs.Auslauf, nur ohne fertige Strecke
    bool Auslauf(float x, float z, float weit)
    {
        float d = weit * weit; int n = -1, N = pts.Length;
        for (int i = 0; i < N; i += 4) { float dx = x - pts[i].x, dz = z - pts[i].z, e = dx * dx + dz * dz; if (e < d) { d = e; n = i; } }
        if (n < 0) return false;
        var p = pts[n]; float quer = (x - p.x) * Mathf.Cos(p.yaw) - (z - p.z) * Mathf.Sin(p.yaw);
        for (int i = -80; i <= 16; i += 4) { float k = pts[(n + i + N) % N].k; if (Mathf.Abs(k) > .01f && k * quer < 0) return true; }
        return false;
    }
    float Zahm(float x, float z)
    {
        float u = Mathf.Clamp((x - cx) / GITTER + GN / 2, 0, GN - 1.01f), v = Mathf.Clamp((z - cz) / GITTER + GN / 2, 0, GN - 1.01f); int i = (int)u, j = (int)v, o = j * GN + i; u -= i; v -= j;
        return Mathf.Lerp(Mathf.Lerp(zahm[o], zahm[o + 1], u), Mathf.Lerp(zahm[o + GN], zahm[o + GN + 1], u), v);
    }

    /// Meter quer zur Mitte der nächsten Piste, mit Vorzeichen: der Ring um die Grube, gewundene Wege im Innenfeld (Höhenlinien eines Rauschens)
    /// und ein Feldweg oben auf der Ebene
    public float Piste(float x, float z)
    {
        float u = Huelle(x, z), ring = u - RING - 7 * (Bewuchs.Rausch(x * .021f, z * .021f, 231) - .5f);
        if (u > ABSTAND) return HinterFuss(x, z, u) - OBEN - 16 * (Bewuchs.Rausch(x * .016f, z * .016f, 233) - .5f);
        const float F = .0125f; float n = Bewuchs.Rausch(x * F, z * F, 232) - .5f, a = Bewuchs.Rausch((x + 2) * F, z * F, 232) - .5f - n, b = Bewuchs.Rausch(x * F, (z + 2) * F, 232) - .5f - n, innen = n * 2 / Mathf.Max(.012f, Mathf.Sqrt(a * a + b * b));
        return Mathf.Abs(innen) < Mathf.Abs(ring) ? innen : ring;
    }
    /// Abbaustufen und Senken: verschiebt den ganzen Boden, auch unter Kegeln und Haufen
    float Flaeche(float x, float z)
    {
        float frei = Zahm(x, z); if (frei <= 0) return 0;
        float u = Huelle(x, z); if (u > ABSTAND + 45) return 0;
        float t = Bewuchs.Rausch(x * .017f, z * .017f, 251) * 4.4f, stufe = Mathf.Floor(t); t -= stufe;
        float rand = .72f + .16f * (Bewuchs.Rausch(x * .16f, z * .16f, 252) - .5f), schraeg = .44f * Weich(.38f, .60f, Bewuchs.Rausch(x * .03f, z * .03f, 258)), /* stellenweise ist die Kante abgerutscht und läuft als flache Rampe aus */ h = ABSATZ * (stufe - 2 + Weich(rand - schraeg, rand + .16f, t)) * (1 - Weich(ABSTAND - 14, ABSTAND - 4, u));
        foreach (var m in mulden)
        {
            float dx = x - m.x, dz = z - m.y, r = dx * dx + dz * dz; if (r > m.w * m.w * 1.7f) continue;
            r = (Mathf.Sqrt(r) + 2.4f * (Bewuchs.Rausch(x * .23f, z * .23f, 253) - .5f)) / m.w; float tal = 1 - Weich(.30f, 1.05f, r);
            h = Mathf.Lerp(h, Grund(m.x, m.y) - Grund(x, z), Weich(0, .6f, tal)) - m.z * tal; // der Grund der Senke liegt waagerecht, auch am Hang
            h += .28f * Weich(.8f, 1, r) * (1 - Weich(1, 1.28f, r)); // flacher Wulst aus herausgeschobenem Schlamm
        }
        return h * frei;
    }
    /// Alle Abraumhaufen: Mitte x, z, Höhe, Halbmesser
    public IEnumerable<Vector4> Abraumhaufen() => haufen.Where(l => l != null).SelectMany(l => l);
    float Haufen(float x, float z)
    {
        float h = 0; int ex = Mathf.Clamp((int)((x - cx) / FELD + EIMER / 2), 1, EIMER - 2), ez = Mathf.Clamp((int)((z - cz) / FELD + EIMER / 2), 1, EIMER - 2);
        for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++)
        {
            var l = haufen[(ez + b) * EIMER + ex + a]; if (l == null) continue;
            foreach (var k in l)
            {
                float r = Fern(k, x, z); if (r > k.w * 1.5f) continue;
                r += (Bewuchs.Rausch(x * .31f, z * .31f, 254) - .5f) * 2.4f + (Bewuchs.Rausch(x * .83f, z * .83f, 257) - .5f) * 1.5f; float t = Mathf.Clamp01(1 - r / k.w);
                // Gerader Hang bis zur Abrisskante, oben eine schiefe, zerwühlte Fläche statt einer runden Kuppe
                float oben = .45f + .8f * (Bewuchs.Rausch(x * .47f, z * .47f, 258) - .25f); h = Mathf.Max(h, k.z * Mathf.Min(t * 1.7f, oben + .15f * t));
            }
        }
        // Räumwall am Rand der Piste, wo nicht schon Haufen liegen
        float d = Mathf.Abs(Mathf.Abs(Piste(x, z)) - PISTE - .9f); if (d < 1.3f && Huelle(x, z) < ABSTAND - 5) h = Mathf.Max(h, .55f * (1 - Weich(0, 1.3f, d)) * Weich(.40f, .56f, Bewuchs.Rausch(x * .05f, z * .05f, 255)) * (.6f + .8f * Bewuchs.Rausch(x * .8f, z * .8f, 256)));
        return h * Zahm(x, z);
    }

    // ---------- Farben des Bodens ----------
    static float Band(float d, float mitte, float halb) => 1 - Weich(halb * .45f, halb, Mathf.Abs(d - mitte));
    /// Verdichteter, heller Belag der Pisten, 0…1: je Richtung zwei Radspuren, dazwischen halb verdeckt. fein = Rauschen 0…1 für ausgefranste Ränder
    public float Fahrspur(float x, float z, float fein)
    {
        float d = Mathf.Abs(Piste(x, z)); if (d > PISTE + 1.5f) return 0;
        if (Huelle(x, z) > ABSTAND) return .8f * Mathf.Clamp01(Band(d, .95f, .75f) + (fein - .55f) * .7f); // Feldweg: nur zwei Spuren im Sand
        // Die Laster fahren nie genau in derselben Spur: Sie schwankt, läuft zusammen, und stellenweise ist die ganze Piste blank
        float breit = Bewuchs.Rausch(x * .031f, z * .031f, 265), blank = Weich(.42f, .68f, Bewuchs.Rausch(x * .045f, z * .045f, 261)), dicht = .45f + .6f * Bewuchs.Rausch(x * .15f, z * .15f, 266);
        d += (fein - .5f) * 1.1f; float grund = (.35f + .55f * blank) * (1 - Weich(PISTE - 2.4f + 1.6f * breit, PISTE - .4f + 1.4f * breit, d)), rad = Mathf.Max(Band(d, .7f + .9f * breit, .9f), .8f * Band(d, 2.6f + breit, .9f)) * dicht;
        return Mathf.Clamp01(Mathf.Max(grund, rad) + (fein - .5f) * .25f * grund);
    }
    /// Grauer und ockerfarbener Abraum statt rotem Lehm, −1…1: große Flecken, Schlieren vom Schieben, Pistenränder, Haufen, trockene Ränder der Senken
    public float Abraum(float x, float z)
    {
        float gross = (Bewuchs.Rausch(x * .022f, z * .022f, 13) - .48f) * 4.2f, w = 9 * Bewuchs.Rausch(x * .021f, z * .021f, 262);
        float schlieren = (Bewuchs.Rausch((x * .8f + z * .6f + w) * .21f, (z * .8f - x * .6f + w) * .022f, 263) - .62f) * 3.2f + (Bewuchs.Rausch(x * .13f, z * .13f, 264) - .5f) * 2.1f, rand = .9f * Band(Mathf.Abs(Piste(x, z)), PISTE + .8f, 1.6f), h = Haufen(x, z) * (1.9f * Bewuchs.Rausch(x * .055f, z * .055f, 267) - .1f); // jede Reihe hat ihre eigene Farbe
        foreach (var m in mulden) { float r = Fern(m, x, z) / m.w; if (r < 1.6f) rand = Mathf.Max(rand, (1 - Weich(.9f, 1.55f, r)) * .95f); }
        return Mathf.Clamp(Mathf.Max(Mathf.Max(gross, schlieren), Mathf.Max(rand, h)), -1, 1);
    }
    /// Kann hier etwas wachsen oder liegen? Nicht auf den Pisten und nicht im Tümpel
    public bool Offen(float x, float z) => Mathf.Abs(Piste(x, z)) > (Huelle(x, z) > ABSTAND ? 2 : PISTE - .4f) && mulden.All(m => Fern(m, x, z) > m.w * .8f);
    /// Feuchte Mulden 0…1: dort hält sich trockenes Gras
    public float Mulde(float x, float z)
    {
        float o = 0; foreach (var m in mulden) { float r = Fern(m, x, z) / m.w; o = Mathf.Max(o, Weich(.95f, 1.1f, r) * (1 - Weich(1.25f, 1.9f, r))); }
        return o;
    }
}
