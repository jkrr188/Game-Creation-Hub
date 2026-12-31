using System;
using System.Runtime.InteropServices;
using UnityEngine;

/// Rechnet ein Stück Fahrbahn aus Strecke und Relief in Ecken und Dreiecke um. Kein Unity-Objekt, keine Szene: läuft in jedem Thread.
/// Alle Stücke haben ZELLEN × ZELLEN Zellen, nur ihre Kante ist verschieden lang. Rundum hängt eine Schürze nach unten, damit zwischen
/// feinen und groben Stücken nie ein Spalt klafft. Klumpen und Steinchen stecken als kleine Kuppeln im selben Netz: kein Zeichenaufruf mehr,
/// und sie sitzen auch dann richtig, wenn ein Rad den Boden darunter verschoben hat
public sealed class Bodenkachel
{
    public const int ZELLEN = 64;
    /// So weit neben dem Fahrbahnrand taucht das Netz ins Gelände ein, Schwankung des Rands, Länge des Eintauchens, Tiefe (Meter)
    public const float SAUM = 2.05f, FRANSEN = .34f, TAUCHT = .45f, UNTER = .20f;
    /// So viel liegt das sichtbare Gelände unter der Bahn, bis hier ganz, ab hier gar nicht mehr (Meter neben dem Rand)
    public const float SENKUNG = .50f, SENKT_BIS = .50f, SENKT_AB = 1.50f;
    /// Höchstzahl der Klumpen je Stück und ihre Größe (halbe Breite in Metern): große sieht man bis zur mittleren Stufe, kleine nur ganz nah
    const int KLUMPEN = 380;
    const float GROSS_VON = .030f, GROSS_BIS = .115f, KLEIN_VON = .012f, KLEIN_BIS = .030f;
    /// Extra-Krume in der nächsten Stufe (Meter)
    const float KRUME = .026f;
    public const int MAX_ECKEN = (ZELLEN + 1) * (ZELLEN + 1) + 4 * (ZELLEN + 1) + KLUMPEN * KUPPEL, MAX_INDEX = ZELLEN * ZELLEN * 6 + 4 * ZELLEN * 6 + KLUMPEN * 45;
    const int KUPPEL = 11;

    /// Lage im Speicher wie BodenNetz.FORMAT: Ort, Normale, Tangente, Lagen (R lose, G nass, B Schutt, A fest), UV in Weltmetern,
    /// Fahrspur-UV: quer zur Bahn (−16 … 16 m) und Weg entlang der Bahn, beides je 32 m einmal. Darin liegen die Reifenabdrücke
    public const float SPUR = 32;
    [StructLayout(LayoutKind.Sequential)]
    public struct Ecke { public float x, y, z; public short nx, ny, nz, nw; public sbyte tx, ty, tz, tw; public byte r, g, b, a; public float u, v; public ushort q, s; }

    // ---- Schattennetz: nur Orte, eigenes grobes Raster ----
    /// Das sichtbare Netz hat in der Nähe rund 14 Tausend Dreiecke je Stück und ging damit durch jede Schattenstufe. Der Schatten kommt deshalb aus
    /// diesem Netz: 32 × 32 Zellen (nahe 12,5 cm, dahinter 25 cm), weit weg 16 × 16 (1 m), dazu die größten Klumpen in der Nähe
    public const int WURF = 32, WURF_FERN = 16;
    /// So weit liegt es unter dem sichtbaren Boden, je Stufe (Meter): Sonst beschattet sich die Erde zwischen zwei groben Punkten selbst
    static readonly float[] TIEFER = { .06f, .025f, .010f };
    /// Schürze ringsum (Meter), kleinster Klumpen mit eigenem Schatten (halbe Breite), Höchstzahl je Stück. Kleinere deckt der Kontaktschatten ab
    const float WURF_SCHUERZE = .30f, WURF_KLUMPEN = .045f;
    const int WURF_ZAHL = 48;
    public const int WURF_ECKEN = (WURF + 1) * (WURF + 1) + 4 * (WURF + 1) + WURF_ZAHL * KUPPEL, WURF_INDEX = WURF_ZAHL * 45;
    [StructLayout(LayoutKind.Sequential)]
    public struct Punkt { public float x, y, z; }
    public readonly Punkt[] wurf;
    public int zahlW;
    /// Klumpen im Schattennetz: ihre Dreiecke stehen hinter dem festen Raster
    public readonly ushort[] wurfIndex;
    public int zahlWI;
    /// Dreiecke der beiden Raster samt Schürze. Sie sind für alle Stücke gleich und werden nur einmal je Netz hochgeladen: erst das grobe, dann das feine
    public static readonly ushort[] RASTER = Raster(out FEIN_AB);
    public static readonly int FEIN_AB;

    public readonly Ecke[] ecken;
    public readonly ushort[] index;
    /// Benutzte Ecken und Indizes. 0 Indizes = hier ist keine Fahrbahn
    public int zahlE, zahlI;
    /// Kleinste und größte Höhe, für die Hülle
    public float unten, oben;

    readonly int n;
    // Zwischenspeicher: Relief in 12,5 cm und auf dem Raster des Netzes (je mit Rand)
    float[] rohH = Array.Empty<float>(), rohL = Array.Empty<float>(), rohN = Array.Empty<float>();
    readonly float[] h, l, w, hang;
    readonly bool[] drin;
    float[] grundX = Array.Empty<float>(), grundZ = Array.Empty<float>(), seite = Array.Empty<float>(), schmal = Array.Empty<float>(), nadel = Array.Empty<float>(), fels = Array.Empty<float>(), klopf = Array.Empty<float>(), eigen = Array.Empty<float>(), offen = Array.Empty<float>(), zugU = Array.Empty<float>(), zugV = Array.Empty<float>();
    static readonly float[] krume = Krume();
    static readonly (float x, float y, float z)[] kuppeln = Kuppeln();
    const int KRUMEN = 512, FORMEN = 24;

    /// mitKlumpen = Platz für Klumpen (nahe Stücke). Das ferne Netz braucht keine
    public Bodenkachel(int zellen = ZELLEN, bool mitKlumpen = true)
    {
        n = zellen;
        int q = (n + 3) * (n + 3);
        h = new float[q]; l = new float[q]; w = new float[q]; hang = new float[q]; drin = new bool[(n + 1) * (n + 1)];
        bool gross = !mitKlumpen;
        ecken = new Ecke[gross ? (n + 1) * (n + 1) + 4 * (n + 1) : MAX_ECKEN];
        index = new ushort[gross ? n * n * 6 + 4 * n * 6 : MAX_INDEX];
        wurf = new Punkt[gross ? 0 : WURF_ECKEN]; wurfIndex = new ushort[gross ? 0 : WURF_ZAHL * 45];
    }

    static float Weich(float a, float b, float x) { float t = (x - a) / (b - a); t = t < 0 ? 0 : t > 1 ? 1 : t; return t * t * (3 - 2 * t); }
    static uint Streu(int x, int z, int s) { uint k = (uint)x * 73856093u ^ (uint)z * 19349663u ^ (uint)s * 83492791u; k ^= k >> 13; k *= 1274126177u; return k ^ k >> 16; }
    static float Zahl(uint k, int s) { k = (k ^ (uint)s * 2654435761u) * 2246822519u; k ^= k >> 15; return (k & 0xffff) / 65536f; }

    /// Wie weit das Gelände hier unter die Bahn gesenkt wird. m = Meter neben dem Rand, enge = Breite des Saums (1 = normal)
    public static float Senkung(float m, float enge) => SENKUNG * (1 - Weich(SENKT_BIS * enge, SENKT_AB * enge, m));
    /// Schmalster Saum, den Enge liefert
    const float ENGSTE = .36f;
    /// So tief liegt das sichtbare Gelände an diesem Punkt des Höhenfelds unter der Bahn (Meter). Es zählt der schmalste Saum ringsum: Wo ein schmaler Weg auf einen
    /// breiten trifft, springt die Breite von Punkt zu Punkt. Das Netz mischt sie dazwischen, das Gelände läge sonst daneben offen. Test: mxtest „Boden …“
    public static float Gesenkt(Strecke T, int zelle)
    {
        float m = T.lat[zelle] - T.W;
        if (m >= SENKT_AB) return 0;
        if (m <= SENKT_BIS * ENGSTE) return SENKUNG;
        int F = T.feld, alt = T.nah[zelle];
        float enge = Enge(T, alt);
        if (T.frei) for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++)
        {
            int c = zelle + j * F + i;
            if (c < 0 || c >= F * F || T.nah[c] == alt) continue;
            alt = T.nah[c];
            enge = Mathf.Min(enge, Enge(T, alt));
        }
        return Senkung(m, enge);
    }
    /// Schmale Trails haben einen schmalen Saum, sonst läge neben dem Pfad überall Erde. Im Park wird jeder Weg außerdem alle paar Meter schmaler und breiter:
    /// Mal ist nur die Spur offen, mal ist der Rand ausgefahren. Betrifft nur das Bild, gefahren wird auf derselben Breite
    public static float Enge(Strecke T, int punkt)
    {
        if (punkt < 0 || !T.frei) return 1;
        float s = punkt * Strecke.DS, rausch = .65f * Bewuchs.Rausch(s * .045f, 3, 471) + .35f * Bewuchs.Rausch(s * .17f, 7, 472), offen = Weich(.30f, .70f, rausch);
        return T.LinieBei(punkt).stil switch { 'E' => ENGSTE + .12f * offen, 'N' => .40f + .30f * offen, 'F' => .45f + .40f * offen, _ => .55f + .45f * offen };
    }

    /// Stück mit der Ecke (x0, z0) und dieser Kante rechnen. klumpen: 0 keine, 1 große, 2 alle
    public void Rechne(Relief r, float x0, float z0, float kante, int klumpen)
    {
        var T = r.T; float s = kante / n; int B = n + 3;
        zahlE = zahlI = zahlW = zahlWI = 0; unten = 1e9f; oben = -1e9f;
        Hole(r, x0, z0, s);

        // Geländeraster 0,5 m: Steigung an den Knoten (sonst sähe man jede Zelle als flache Platte) und Abstand zum Fahrbahnrand
        const float G = Strecke.RASTER; int gx = Mathf.FloorToInt((x0 - s - T.x0) / G), gz = Mathf.FloorToInt((z0 - s - T.z0) / G), gn = Mathf.CeilToInt((kante + 2 * s) / G) + 2, F = T.feld;
        if (grundX.Length < gn * gn) { grundX = new float[gn * gn]; grundZ = new float[gn * gn]; offen = new float[gn * gn]; seite = new float[gn * gn]; schmal = new float[gn * gn]; nadel = new float[gn * gn]; fels = new float[gn * gn]; klopf = new float[gn * gn]; eigen = new float[gn * gn]; zugU = new float[gn * gn]; zugV = new float[gn * gn]; }
        var plan = r.plan; bool park = plan.nadel != null; bool wald = park && Waldrand(plan, x0, z0, kante);
        bool nah = false; float enge = 1, art = .5f; int punktAlt = -2;
        for (int j = 0; j < gn; j++) for (int i = 0; i < gn; i++)
        {
            int a = Mathf.Clamp(gx + i, 1, F - 2), b = Mathf.Clamp(gz + j, 1, F - 2), k = j * gn + i, c = b * F + a;
            grundX[k] = (T.H[b, a + 1] - T.H[b, a - 1]) / (2 * G); grundZ[k] = (T.H[b + 1, a] - T.H[b - 1, a]) / (2 * G);
            seite[k] = T.lat[c] - T.W; if (T.nah[c] != punktAlt) { punktAlt = T.nah[c]; enge = Enge(T, punktAlt); art = park && punktAlt >= 0 ? Zahl(Streu(T.LinieBei(punktAlt).ab, 7, 3), 4) : .5f; } schmal[k] = enge; eigen[k] = art; offen[k] = Gesenkt(T, c);
            if (park) { int p = T.nah[c]; nadel[k] = p < 0 ? 0 : plan.nadel[p]; fels[k] = p < 0 ? 0 : plan.fels[p]; klopf[k] = p < 0 ? 0 : plan.schaufel[p]; }
            if (park)
            {   // Das Bild wird unmerklich verzogen, damit sich nirgends dieselben Flecken im selben Abstand aneinanderreihen
                float x = T.x0 + (gx + i) * G, z = T.z0 + (gz + j) * G;
                zugU[k] = VERZUG * (Welle(x * .075f + 70, z * .075f) + .35f * Welle(x * .21f, z * .21f + 40) - .67f); zugV[k] = VERZUG * (Welle(x * .075f, z * .075f + 90) + .35f * Welle(x * .21f + 60, z * .21f) - .67f);
            }
            nah |= seite[k] < SAUM + FRANSEN + TAUCHT;
        }
        if (!nah) return;

        // An der Grenze zwischen Waldfeld und freiem Feld wechselt das Material: Bis dorthin läuft die vierte Lage aus
        float saum0(float x, float z) => Mathf.Min(1, Mathf.Min(Mathf.Min(randW ? (x - feldX) * .4f : 1, randO ? (feldX + Rillenplan.WALDFELD - x) * .4f : 1), Mathf.Min(randS ? (z - feldZ) * .4f : 1, randN ? (feldZ + Rillenplan.WALDFELD - z) * .4f : 1)));

        // Höhen und Steigungen auf dem Raster des Netzes
        for (int j = 0; j < n + 1; j++) for (int i = 0; i < n + 1; i++)
        {
            float x = x0 + i * s, z = z0 + j * s, fx = (x - T.x0) / G - gx, fz = (z - T.z0) / G - gz; int a = (int)fx, b = (int)fz; fx -= a; fz -= b; int k = b * gn + a;
            float A = (1 - fx) * (1 - fz), C = fx * (1 - fz), D = (1 - fx) * fz, E = fx * fz;
            float m = seite[k] * A + seite[k + 1] * C + seite[k + gn] * D + seite[k + gn + 1] * E, eng = schmal[k] * A + schmal[k + 1] * C + schmal[k + gn] * D + schmal[k + gn + 1] * E;
            float gradX = grundX[k] * A + grundX[k + 1] * C + grundX[k + gn] * D + grundX[k + gn + 1] * E, gradZ = grundZ[k] * A + grundZ[k + 1] * C + grundZ[k + gn] * D + grundZ[k + gn + 1] * E;
            int q = (j + 1) * B + i + 1, e = j * (n + 1) + i;
            // Rand: franst aus und taucht ins Gelände. Mitten auf der Bahn ändert sich nichts, dort muss das Netz genau auf dem Relief liegen
            float taucht = 0;
            if (m > .8f * eng)
            {
                float ab = (SAUM + FRANSEN * 2 * (Welle(x, z) - .5f)) * eng;
                float t = (m - ab) / TAUCHT; taucht = t <= 0 ? 0 : t >= 1 ? 1 : t * t * (3 - 2 * t);
            }
            // Solange das Gelände darunter abgesenkt ist, bleibt das Netz darüber: An Abzweigen steigt der Abstand zum Rand so schnell, dass es sonst zu früh abtaucht
            float loch = offen[k] * A + offen[k + 1] * C + offen[k + gn] * D + offen[k + gn + 1] * E;
            if (loch > .004f) taucht = Mathf.Min(taucht, Mathf.Clamp01((loch + h[q] - .01f) / UNTER));
            drin[e] = taucht < 1 || loch > .004f;
            float y = T.Sicht(x, z) + h[q] - UNTER * taucht;
            if (loch > .004f && m > .8f * eng) y = Mathf.Max(y, T.Sicht(x, z) - loch + .005f); // eine tiefe Rille am Rand reicht sonst bis unter das Gelände
            float nx = -(gradX + (h[q + 1] - h[q - 1]) / (2 * s)), nz = -(gradZ + (h[q + B] - h[q - B]) / (2 * s)), nl = 1 / Mathf.Sqrt(nx * nx + nz * nz + 1);
            // Tangente entlang der Ost-Achse (u), senkrecht auf der Normale
            float ty = -nx, tl = 1 / Mathf.Sqrt(1 + ty * ty);
            // Lagen: lose Krume, feuchter Grund, Schutt
            float locker = l[q], nass = w[q], stein = Weich(.62f, .88f, Welle(x * .9f + 50, z * .9f + 20) + r.plan.art.schutt * .42f) * r.plan.art.schutt * Weich(.25f, .7f, locker);
            float ziehU = 0, ziehV = 0;
            if (park)
            {
                float fe = fels[k] * A + fels[k + 1] * C + fels[k + gn] * D + fels[k + gn + 1] * E, na = nadel[k] * A + nadel[k + 1] * C + nadel[k + gn] * D + nadel[k + gn + 1] * E;
                float kl = klopf[k] * A + klopf[k + 1] * C + klopf[k + gn] * D + klopf[k + gn + 1] * E;
                float fleck = Welle(x * .55f + 9, z * .55f + 31), klein = Welle(x * 1.9f + 3, z * 1.9f + 17);
                // Jeder Weg hat seinen eigenen Boden: von trocken und kiesig (0) bis feucht und lehmig (1)
                float eig = eigen[k] * A + eigen[k + 1] * C + eigen[k + gn] * D + eigen[k + gn + 1] * E;
                // Vierte Lage: im Wald Nadeln, die der Fahrtwind an den Rand fegt, sonst Schutt. Am Grat liegt er auch in der Spur
                if (wald) stein = .9f * na * Weich(.34f, .72f, locker + .75f * (fleck - .5f) + .45f * (klein - .5f) + .22f * Weich(-.6f, .4f, m)) * (1 - .8f * Weich(.5f, 1.7f, m / eng));
                else stein = Mathf.Max(stein + .55f * (1 - eig) * Weich(.52f, .80f, .5f * fleck + .5f * klein) * Weich(.10f, .45f, locker), .9f * fe * Weich(.36f, .80f, .45f * fleck + .35f * klein + .55f * (locker - .1f)));
                stein *= saum0(x, z);
                // Wo alle fahren, ist die Erde verdichtet: dunkler und glatter als daneben
                nass = Mathf.Max(nass, .28f + .34f * (1 - Weich(.06f, .36f, locker)) * (.45f + .9f * fleck) * (1 - .5f * fe) * (1 - .60f * kl)); // geklopfter Lehm trocknet hell ab, sonst läge auf jeder Kante eine dunkle Matte
                // Nasse Stellen fransen aus und trocknen fleckig ab, sonst lägen sie da wie der Schatten einer Wolke
                nass = Mathf.Min(nass, .70f) + .15f * (klein - .5f) + .16f * (fleck - .5f);
                // Kämme trocknen aus und werden hell, in den Rillen bleibt es dunkel und feucht
                nass += .22f * (eig - .5f) - Mathf.Clamp(4 * h[q], -.18f, .30f);
                nass *= 1 - .30f * kl;
                ziehU = zugU[k] * A + zugU[k + 1] * C + zugU[k + gn] * D + zugU[k + gn + 1] * E; ziehV = zugV[k] * A + zugV[k + 1] * C + zugV[k + gn] * D + zugV[k + gn + 1] * E;
            }
            float lose = Mathf.Clamp01(1.25f * (locker - .14f + (m > 0 ? .42f * Weich(0, 1.1f, m / eng) * (.7f + .6f * Welle(z * .8f, x * .8f)) : 0))), feucht = Weich(.30f, .88f, nass);
            // Am Saum gleicht sich die Erde dem Gelände daneben an (lose Krume), und an steilen Außenseiten liegt das Netz etwas höher:
            // Das Gelände ist dort gröber und stach sonst in Zacken hindurch
            if (m > .5f * eng)
            {
                float aussen = Weich(1.1f, 1.95f, m / eng), steil = Weich(.25f, .7f, Mathf.Sqrt(gradX * gradX + gradZ * gradZ));
                lose += (1 - lose) * aussen; feucht *= 1 - aussen; stein *= 1 - aussen;
                y += .06f * steil * Weich(.5f, 1.2f, m / eng) * (1 - taucht);
            }
            ref var v = ref ecken[e];
            v.x = x - x0; v.y = y; v.z = z - z0; v.u = x + ziehU; v.v = z + ziehV; Spur(T, x, z, ref v);
            v.nx = (short)(nx * nl * 32767); v.ny = (short)(nl * 32767); v.nz = (short)(nz * nl * 32767); v.nw = 0;
            v.tx = (sbyte)(tl * 127); v.ty = (sbyte)(ty * tl * 127); v.tz = 0; v.tw = -127;
            v.r = (byte)(lose * 255); v.g = (byte)(feucht * 255); v.b = (byte)(stein * 255); v.a = (byte)((1 - .55f * Mathf.Max(lose, Mathf.Max(feucht, stein))) * 255);
            if (drin[e]) { if (y < unten) unten = y; if (y > oben) oben = y; }
        }
        zahlE = (n + 1) * (n + 1);
        for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
        {
            int a = j * (n + 1) + i, b = a + n + 1; if (!(drin[a] || drin[a + 1] || drin[b] || drin[b + 1])) continue;
            // Diagonale entlang der kleineren Krümmung: Rillen, die schräg zum Raster laufen, bekommen keine Sägezähne
            if (Mathf.Abs(ecken[a].y - ecken[b + 1].y) <= Mathf.Abs(ecken[a + 1].y - ecken[b].y)) { Drei(a, b, b + 1); Drei(a, b + 1, a + 1); }
            else { Drei(a, b, a + 1); Drei(a + 1, b, b + 1); }
        }
        if (zahlI == 0) { zahlE = 0; return; }
        float schuerze = Mathf.Max(.20f, s * 1.2f);
        for (int rand = 0; rand < 4; rand++)
        {
            int erste = zahlE; int Ecke1(int i) => rand switch { 0 => i, 1 => n * (n + 1) + i, 2 => i * (n + 1), _ => i * (n + 1) + n };
            for (int i = 0; i <= n; i++) { ref var v = ref ecken[zahlE++]; v = ecken[Ecke1(i)]; v.y -= schuerze; }
            for (int i = 0; i < n; i++)
            {
                int a = Ecke1(i), b = Ecke1(i + 1); if (!drin[a] && !drin[b]) continue;
                if (rand is 0 or 3) { Drei(a, b, erste + i + 1); Drei(a, erste + i + 1, erste + i); } else { Drei(b, a, erste + i); Drei(b, erste + i, erste + i + 1); }
            }
        }
        unten -= schuerze; oben += .1f;
        if (wurf.Length > 0) Wirf(kante, klumpen); // die fernen Stücke rechnet der Bau ohne Schattennetz
        if (klumpen > 0 && n == ZELLEN) Streue(r, x0, z0, kante, s, klumpen);
    }
    /// So weit verzieht sich das Bild des Bodens im Park (Meter)
    const float VERZUG = 1.7f;
    // Ecke des Felds von 32 m, in dem dieses Stück liegt, und an welchen Seiten der Nachbar den anderen Boden hat
    float feldX, feldZ; bool randW, randO, randS, randN, imWald;
    bool Waldrand(Rillenplan plan, float x0, float z0, float kante)
    {
        const int F = Rillenplan.WALDFELD; int a = Mathf.FloorToInt((x0 + kante / 2) / F), b = Mathf.FloorToInt((z0 + kante / 2) / F); feldX = a * F; feldZ = b * F; imWald = plan.Waldfeld(a, b);
        randW = plan.Waldfeld(a - 1, b) != imWald; randO = plan.Waldfeld(a + 1, b) != imWald; randS = plan.Waldfeld(a, b - 1) != imWald; randN = plan.Waldfeld(a, b + 1) != imWald; return imWald;
    }
    /// Schattennetz aus den schon gerechneten Ecken: jede zweite (weit weg jede vierte), das Relief dabei über die Nachbarn gemittelt
    void Wirf(float kante, int klumpen)
    {
        int g = klumpen == 0 ? WURF_FERN : WURF, je = n / g, B = n + 3; float tiefer = TIEFER[klumpen];
        for (int j = 0; j <= g; j++) for (int i = 0; i <= g; i++)
        {
            int q = (j * je + 1) * B + i * je + 1; ref readonly var v = ref ecken[j * je * (n + 1) + i * je];
            float mittel = h[q] * .25f + (h[q - 1] + h[q + 1] + h[q - B] + h[q + B]) * .125f + (h[q - B - 1] + h[q - B + 1] + h[q + B - 1] + h[q + B + 1]) * .0625f;
            wurf[zahlW++] = new Punkt { x = v.x, y = v.y + mittel - h[q] - tiefer, z = v.z };
        }
        for (int rand = 0; rand < 4; rand++) for (int i = 0; i <= g; i++) { var p = wurf[Randpunkt(rand, i, g)]; p.y -= WURF_SCHUERZE; wurf[zahlW++] = p; }
    }
    static int Randpunkt(int rand, int i, int g) => rand switch { 0 => i, 1 => g * (g + 1) + i, 2 => i * (g + 1), _ => i * (g + 1) + g };
    static ushort[] Raster(out int fein)
    {
        var l = new System.Collections.Generic.List<ushort>(); fein = 0; void D(int a, int b, int c) { l.Add((ushort)a); l.Add((ushort)b); l.Add((ushort)c); }
        foreach (int g in new[] { WURF_FERN, WURF })
        {
            if (g == WURF) fein = l.Count;
            for (int j = 0; j < g; j++) for (int i = 0; i < g; i++) { int a = j * (g + 1) + i, b = a + g + 1; D(a, b, b + 1); D(a, b + 1, a + 1); }
            for (int rand = 0; rand < 4; rand++) for (int i = 0; i < g; i++)
            {
                int a = Randpunkt(rand, i, g), b = Randpunkt(rand, i + 1, g), e = (g + 1) * (g + 1) + rand * (g + 1) + i;
                if (rand is 0 or 3) { D(a, b, e + 1); D(a, e + 1, e); } else { D(b, a, e); D(b, e, e + 1); }
            }
        }
        return l.ToArray();
    }
    /// Ort in Fahrbahnrichtung: vom nächsten Streckenpunkt aus gerechnet
    static void Spur(Strecke T, float x, float z, ref Ecke v)
    {
        int n = T.nah[T.Zelle(x, z)]; if (n < 0) { v.q = v.s = 0; return; }
        ref readonly var p = ref T.pts[n]; float dx = x - p.x, dz = z - p.z, si = Mathf.Sin(p.yaw), co = Mathf.Cos(p.yaw), quer = (dx * co - dz * si) / SPUR + .5f, s = (n * Strecke.DS + dx * si + dz * co) / SPUR; s -= Mathf.Floor(s);
        v.q = (ushort)(Mathf.Clamp01(quer) * 65535); v.s = (ushort)(s * 65535);
    }
    void Drei(int a, int b, int c) { index[zahlI++] = (ushort)a; index[zahlI++] = (ushort)b; index[zahlI++] = (ushort)c; }

    /// Weiches Rauschen 0…1 mit Flecken von etwa 60 cm, ohne Winkelfunktionen
    static float Welle(float x, float z)
    {
        x *= 1.6f; z *= 1.6f; int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(z); float a = x - i, b = z - j; a = a * a * (3 - 2 * a); b = b * b * (3 - 2 * b);
        return (Zahl(Streu(i, j, 5), 1) * (1 - a) + Zahl(Streu(i + 1, j, 5), 1) * a) * (1 - b) + (Zahl(Streu(i, j + 1, 5), 1) * (1 - a) + Zahl(Streu(i + 1, j + 1, 5), 1) * a) * b;
    }

    // ---------- Relief auf das Raster des Netzes ----------
    /// Fein (6,25 cm): weich zwischen den Messpunkten, dazu Krume. 12,5 cm: genau. Gröber: gemittelt, damit schmale Rillen nicht flimmern
    void Hole(Relief r, float x0, float z0, float s)
    {
        const float S = Relief.SCHRITT; int B = n + 3, i0 = Mathf.RoundToInt(x0 / S), j0 = Mathf.RoundToInt(z0 / S);
        if (s < S * .75f)
        {
            // Rand 3 Messpunkte: einer für die Normalen, zwei für die Kurve
            int R = n / 2 + 7; Roh(r, i0 - 3, j0 - 3, R);
            for (int j = 0; j < B; j++) for (int i = 0; i < B; i++)
            {
                int hx = i - 1 + 6, hz = j - 1 + 6, a = hx >> 1, b = hz >> 1, k = b * R + a, q = j * B + i; bool mx = (hx & 1) == 1, mz = (hz & 1) == 1;
                h[q] = !mx && !mz ? rohH[k] : mx && !mz ? Mitte(rohH, k, 1) : !mx ? Mitte(rohH, k, R) : (Mitte(rohH, k, R) + Mitte(rohH, k + 1, R)) * .5625f - (Mitte(rohH, k - 1, R) + Mitte(rohH, k + 2, R)) * .0625f;
                int dx = mx ? 1 : 0, dz = mz ? R : 0; l[q] = (rohL[k] + rohL[k + dx] + rohL[k + dz] + rohL[k + dx + dz]) * .25f; w[q] = (rohN[k] + rohN[k + dx] + rohN[k + dz] + rohN[k + dx + dz]) * .25f;
                int gx = 2 * i0 + i - 1, gz = 2 * j0 + j - 1; h[q] += KRUME * krume[(gz & KRUMEN - 1) * KRUMEN + (gx & KRUMEN - 1)] * l[q] * l[q];
            }
            return;
        }
        int je = Mathf.RoundToInt(s / S), W = je; // je = Messpunkte je Netzpunkt, W = Reichweite des Mittels
        if (je == 1)
        {
            Roh(r, i0 - 1, j0 - 1, B); Array.Copy(rohH, h, B * B); Array.Copy(rohL, l, B * B); Array.Copy(rohN, w, B * B); return;
        }
        W = je - 1; int RR = (B - 1) * je + 1 + 2 * W; Roh(r, i0 - je - W, j0 - je - W, RR); float teiler = 1f / ((W + 1) * (W + 1) * (W + 1) * (W + 1));
        for (int j = 0; j < B; j++) for (int i = 0; i < B; i++)
        {
            int c = (j * je + W) * RR + i * je + W; float a = 0, b = 0, d = 0;
            for (int v = -W; v <= W; v++) for (int u = -W; u <= W; u++) { float g = (W + 1 - Math.Abs(u)) * (W + 1 - Math.Abs(v)); int k = c + v * RR + u; a += g * rohH[k]; b += g * rohL[k]; d += g * rohN[k]; }
            int q = j * B + i; h[q] = a * teiler; l[q] = b * teiler; w[q] = d * teiler;
        }
    }
    static float Mitte(float[] f, int k, int d) => (f[k] + f[k + d]) * .5625f - (f[k - d] + f[k + 2 * d]) * .0625f;
    /// Quadrat von b × b Messpunkten aus den Kacheln kopieren
    void Roh(Relief r, int i0, int j0, int b)
    {
        if (rohH.Length < b * b) { rohH = new float[b * b]; rohL = new float[b * b]; rohN = new float[b * b]; }
        const int P = Relief.PUNKTE;
        for (int kz = j0 >> 7; kz <= j0 + b - 1 >> 7; kz++) for (int kx = i0 >> 7; kx <= i0 + b - 1 >> 7; kx++)
        {
            var f = r.Hole(kx, kz); int a0 = Mathf.Max(i0, kx * P), a1 = Mathf.Min(i0 + b, kx * P + P), lang = a1 - a0;
            for (int j = Mathf.Max(j0, kz * P); j < Mathf.Min(j0 + b, kz * P + P); j++)
            {
                int ziel = (j - j0) * b + a0 - i0, von = (j - kz * P) * P + a0 - kx * P;
                if (f == null) { Array.Clear(rohH, ziel, lang); Array.Clear(rohL, ziel, lang); Array.Clear(rohN, ziel, lang); continue; }
                Array.Copy(f.hoehe, von, rohH, ziel, lang); Array.Copy(f.locker, von, rohL, ziel, lang); Array.Copy(f.nass, von, rohN, ziel, lang);
            }
        }
    }

    // ---------- Klumpen und Steinchen ----------
    void Streue(Relief r, float x0, float z0, float kante, float s, int klumpen)
    {
        int zahl = 0; bool wald = r.plan.nadel != null && imWald; float schutt = wald ? 0 : r.plan.art.schutt, /* im Waldfeld wäre die Lage der Steine Nadeln */ brocken = r.plan.art.brocken;
        for (int klasse = 0; klasse < klumpen; klasse++)
        {
            // Große je 40 cm einer, kleine je 20 cm: Feste Plätze in der Welt, so ist in jeder Detailstufe derselbe Klumpen am selben Ort
            float feld = klasse == 0 ? .4f : .2f; int a0 = Mathf.CeilToInt(x0 / feld), a1 = Mathf.CeilToInt((x0 + kante) / feld), b0 = Mathf.CeilToInt(z0 / feld), b1 = Mathf.CeilToInt((z0 + kante) / feld);
            for (int b = b0; b < b1; b++) for (int a = a0; a < a1; a++)
            {
                uint k = Streu(a, b, klasse + 11); float x = (a + .8f * Zahl(k, 1)) * feld, z = (b + .8f * Zahl(k, 2)) * feld, fx = (x - x0) / s, fz = (z - z0) / s; int i = (int)fx, j = (int)fz; if (i < 0 || j < 0 || i >= n || j >= n) continue;
                int e = j * (n + 1) + i; if (!drin[e] || !drin[e + n + 2] || !drin[e + 1] || !drin[e + n + 1]) continue;
                float locker = l[(j + 1) * (n + 3) + i + 1], wahl = Zahl(k, 3);
                // In Gruppen, vor allem auf losem Wulst und Wall. Im festen Rillengrund liegt nichts
                if (wahl > (locker - .30f) * (locker - .30f) * (klasse == 0 ? 2.4f : 3.2f) * brocken * (.35f + 1.3f * Welle(x * .7f, z * .7f)) || locker < .3f) continue;
                if (++zahl > KLUMPEN) return;
                fx -= i; fz -= j; float y = (ecken[e].y * (1 - fx) + ecken[e + 1].y * fx) * (1 - fz) + (ecken[e + n + 1].y * (1 - fx) + ecken[e + n + 2].y * fx) * fz;
                float t = Zahl(k, 4); t *= t * t; float g = klasse == 0 ? Mathf.Lerp(GROSS_VON, GROSS_BIS, t) : Mathf.Lerp(KLEIN_VON, KLEIN_BIS, t);
                Kuppel(x - x0, y, z - z0, x, z, g, k, Zahl(k, 5) < schutt * .8f, ecken[e], klumpen == 2 && g > WURF_KLUMPEN);
            }
        }
    }
    /// Unregelmäßige Kuppel aus 11 Ecken und 15 Dreiecken, unten offen, zu einem Drittel im Boden
    void Kuppel(float x, float y, float z, float wx, float wz, float g, uint k, bool stein, Ecke boden, bool wirft)
    {
        int form = (int)(Zahl(k, 6) * FORMEN) * KUPPEL, erste = zahlE; float dreh = Zahl(k, 7) * 6.283f, co = Mathf.Cos(dreh) * g, si = Mathf.Sin(dreh) * g, hoch = g * (stein ? .75f : .95f) * (.75f + .5f * Zahl(k, 8));
        ushort sq = boden.q, ss = boden.s; byte cr = stein ? (byte)30 : (byte)110, cb = stein ? (byte)255 : (byte)0, cg = (byte)(stein ? 0 : boden.g * .7f + 30 * Zahl(k, 9)), ca = (byte)(stein ? 40 : 235); // Klumpen sind fester Lehm: Die Krümel der losen Lage machten sie struppig
        for (int i = 0; i < KUPPEL; i++)
        {
            var p = kuppeln[form + i]; float px = p.x * co - p.z * si, pz = p.x * si + p.z * co, py = p.y * hoch, nx = px / g, nz = pz / g, ny = p.y * .9f + .25f, nl = 1 / Mathf.Sqrt(nx * nx + ny * ny + nz * nz); nx *= nl; ny *= nl; nz *= nl;
            float wickel = i == 0 ? 1 : i < 6 ? 1.15f : 1.95f; // das Bild wickelt sich um den Klumpen. Von oben aufgelegt zog es an den Seiten Streifen wie auf einem Tannenzapfen
            float tl = 1 / Mathf.Sqrt(ny * ny + nx * nx + 1e-6f); ref var v = ref ecken[zahlE++];
            v.x = x + px; v.y = y + py; v.z = z + pz; v.nx = (short)(nx * 32767); v.ny = (short)(ny * 32767); v.nz = (short)(nz * 32767); v.nw = 0;
            v.tx = (sbyte)(ny * tl * 127); v.ty = (sbyte)(-nx * tl * 127); v.tz = 0; v.tw = -127; v.r = cr; v.g = cg; v.b = cb; v.a = ca; v.u = wx + px * wickel; v.v = wz + pz * wickel; v.q = sq; v.s = ss;
        }
        int ab = zahlI;
        for (int i = 0; i < 5; i++) { int a = erste + 1 + i, b = erste + 1 + (i + 1) % 5; Drei(erste, b, a); Drei(a, b, b + 5); Drei(a, b + 5, a + 5); }
        if (!wirft || zahlWI + 45 > wurfIndex.Length) return;
        for (int i = ab; i < zahlI; i++) wurfIndex[zahlWI++] = (ushort)(index[i] - erste + zahlW);
        for (int i = 0; i < KUPPEL; i++) { ref readonly var v = ref ecken[erste + i]; wurf[zahlW++] = new Punkt { x = v.x, y = v.y, z = v.z }; }
    }
    static (float, float, float)[] Kuppeln()
    {
        var z = new System.Random(41); float Z(float a, float b) => a + (b - a) * (float)z.NextDouble(); var o = new (float, float, float)[FORMEN * KUPPEL];
        for (int f = 0; f < FORMEN; f++)
        {
            float lang = Z(.75f, 1.25f), quer = Z(.65f, .95f); o[f * KUPPEL] = (Z(-.25f, .25f), Z(.85f, 1.05f), Z(-.25f, .25f));
            for (int i = 0; i < 5; i++)
            {
                float w = (i + Z(-.22f, .22f)) * 1.2566f, r = Z(.62f, .92f), w2 = w + Z(-.15f, .15f), r2 = Z(.85f, 1.12f);
                o[f * KUPPEL + 1 + i] = (Mathf.Cos(w) * r * lang, Z(.38f, .72f), Mathf.Sin(w) * r * quer); o[f * KUPPEL + 6 + i] = (Mathf.Cos(w2) * r2 * lang, -.55f, Mathf.Sin(w2) * r2 * quer);
            }
        }
        return o;
    }
    /// Krume: Krümel von 6 bis 18 cm auf 32 m, nahtlos, Mittel 0, größte Höhe 1
    static float[] Krume()
    {
        const int N = KRUMEN; const float S = Relief.SCHRITT / 2; var o = new float[N * N]; var z = new System.Random(77); float Z(float a, float b) => a + (b - a) * (float)z.NextDouble();
        for (int k = 0; k < 42000; k++)
        {
            float r = Mathf.Lerp(.05f, .13f, Z(0, 1) * Z(0, 1)), hoch = r / .13f * Z(.5f, 1), x = Z(0, N), y = Z(0, N); int g = Mathf.CeilToInt(r / S);
            for (int j = -g; j <= g; j++) for (int i = -g; i <= g; i++) { int a = (int)x + i, b = (int)y + j; float dx = (a - x) * S, dy = (b - y) * S, q = (dx * dx + dy * dy) / (r * r); if (q >= 1) continue; int c = (b & N - 1) * N + (a & N - 1); o[c] = Mathf.Max(o[c], hoch * (1 - q)); }
        }
        double m = 0; foreach (float v in o) m += v; float mitte = (float)(m / o.Length); for (int i = 0; i < o.Length; i++) o[i] -= mitte; return o;
    }
}
