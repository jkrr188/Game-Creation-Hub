using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

/// Feines Relief der Fahrbahn: Spurrillen, aufgeworfene Wülste, Bremswellen, Klumpen. Dieselben Zahlen sieht man (BodenNetz) und spürt man
/// (Fahrwerk), und die Räder verändern sie. Rechnet ohne Unity-Szene, gleiche Saat = gleicher Boden.
/// Das Höhenfeld aus Strecke.cs (Raster 0,5 m) bleibt darunter unverändert: Höhe des Bodens = T.Sicht(x, z) + Hoehe(x, z).
/// Wo die Rillen laufen, wird einmal je Streckenpunkt festgelegt (Rillenplan, unten), eine Kachel legt sie nur noch auf ihr Raster (1–2 ms).
public class Relief
{
    /// Kachel in Metern, Abstand der Messpunkte, Punkte je Kante (die letzte Reihe gehört schon der Nachbarkachel)
    public const float KACHEL = 16, SCHRITT = .125f;
    public const int PUNKTE = 128;
    /// So weit neben dem Fahrbahnrand läuft das Relief aus
    public const float RAND = 2.5f;
    /// Tiefer als so wird keine Rille, höher kein Wulst (Meter)
    public const float TIEF = -.22f, HOCH = .16f;

    // ---- Was ein Rad anrichtet (Rolle) ----
    /// Einsinken je Überfahrt auf fester und auf loser Erde, dazu bei voll durchdrehendem Rad (Meter)
    const float ROLLT_FEST = .0012f, ROLLT_LOSE = .009f, GRAEBT = .030f;
    /// Halbe Breite der Radspur, äußerer Rand des Wulstes daneben, Anteil der Erde, der als Wulst liegen bleibt
    const float RAD = .13f, WULST = .46f, BLEIBT = .92f;
    /// Halbe Länge der Aufstandsfläche
    const float LATSCH = .13f;

    public sealed class Feld
    {
        public int kx, kz;
        /// Höhe in Metern, lose Erde 0…1, Feuchte 0…1. Index = z * PUNKTE + x
        public readonly float[] hoehe = new float[PUNKTE * PUNKTE], locker = new float[PUNKTE * PUNKTE], nass = new float[PUNKTE * PUNKTE];
        /// Bretter und Rundholz auf der Bahn, 0…1. null = keines in dieser Kachel
        public float[] holz;
        /// Zählt bei jeder Verformung hoch: Das Netz weiß daran, was neu zu zeichnen ist
        public volatile int stand;
        /// Dasselbe je Feld von 4 m, Index = z * 4 + x: So wird nur das Stück neu gezeichnet, über das wirklich ein Rad gerollt ist
        public readonly int[] teil = new int[16];
    }
    /// Steht für „gerechnet, aber hier liegt keine Fahrbahn“
    static readonly Feld LEER = new();
    /// So hoch liegt die Oberkante der Bretter über dem Boden. Die Räder rollen darauf, das Netz der Erde bleibt darunter
    public const float BRETTER = .035f;

    public readonly Strecke T;
    public readonly Rillenplan plan;
    // Alle Kacheln des Geländes in einem festen Raster: Ein Punkt findet seine Kachel ohne Suche. null = noch nicht gerechnet
    readonly Feld[] felder;
    readonly int ax, az, breit;

    public Relief(Strecke t, int saat = 7)
    {
        T = t;
        plan = new Rillenplan(t, saat);
        ax = Mathf.FloorToInt(t.x0 / KACHEL) - 1;
        az = Mathf.FloorToInt(t.z0 / KACHEL) - 1;
        breit = Mathf.CeilToInt(t.weit / KACHEL) + 3;
        felder = new Feld[breit * breit];
    }

    /// Kachel holen, beim ersten Mal wird sie gerechnet. null = hier liegt keine Fahrbahn
    public Feld Hole(int kx, int kz)
    {
        int a = kx - ax, b = kz - az;
        if (a < 0 || b < 0 || a >= breit || b >= breit) return null;
        var f = Volatile.Read(ref felder[b * breit + a]) ?? Fuelle(b * breit + a);
        return ReferenceEquals(f, LEER) ? null : f;
    }
    /// Leere Kachel zum Selbstfüllen, auch neben der Fahrbahn (Rechentests)
    public Feld Leere(int kx, int kz)
    {
        var f = new Feld { kx = kx, kz = kz };
        int a = kx - ax, b = kz - az;
        if (a >= 0 && b >= 0 && a < breit && b < breit) felder[b * breit + a] = f;
        return f;
    }
    /// Ist diese Kachel schon fertig? Fragt nur, rechnet nichts
    public bool Fertig(int kx, int kz)
    {
        int a = kx - ax, b = kz - az;
        return a < 0 || b < 0 || a >= breit || b >= breit || Volatile.Read(ref felder[b * breit + a]) != null;
    }
    /// Kachel, wenn sie schon gerechnet ist und Fahrbahn hat, sonst null. Rechnet nichts
    public Feld Vorhanden(int kx, int kz)
    {
        int a = kx - ax, b = kz - az;
        if (a < 0 || b < 0 || a >= breit || b >= breit) return null;
        var f = Volatile.Read(ref felder[b * breit + a]);
        return ReferenceEquals(f, LEER) ? null : f;
    }
    /// Zwei Threads dürfen dieselbe Kachel rechnen, das Ergebnis ist gleich. Es gilt die, die zuerst fertig war: In ihr können schon Spuren sein
    Feld Fuelle(int platz)
    {
        var f = plan.Rechne(platz % breit + ax, platz / breit + az) ?? LEER;
        return Interlocked.CompareExchange(ref felder[platz], f, null) ?? f;
    }

    // ---------- Vorrechnen im Hintergrund ----------
    int laeuft;
    /// Rechnet alle Kacheln im Umkreis um (x, z) nebenher vor, damit Hole im Lauf nie rechnen muss. Kostet nichts, wenn schon alles da ist
    public void Vorrechnen(float x, float z, float umkreis)
    {
        if (Volatile.Read(ref laeuft) != 0) return;
        int mx = Mathf.FloorToInt(x / KACHEL) - ax, mz = Mathf.FloorToInt(z / KACHEL) - az, r = Mathf.CeilToInt(umkreis / KACHEL);
        for (int j = Mathf.Max(0, mz - r); j <= Mathf.Min(breit - 1, mz + r); j++) for (int i = Mathf.Max(0, mx - r); i <= Mathf.Min(breit - 1, mx + r); i++)
        {
            if (Volatile.Read(ref felder[j * breit + i]) != null) continue;
            if (Interlocked.CompareExchange(ref laeuft, 1, 0) == 0) Los(mx, mz, r);
            return;
        }
    }
    /// Erst hier, nicht in Vorrechnen: Sonst legt der Umschlag für den Hintergrund auch dann Speicher an, wenn gar nichts zu tun ist
    void Los(int mx, int mz, int r) => Task.Run(() =>
    {
        try
        {
            // Ring um Ring von innen nach außen: Das Nahe ist zuerst fertig
            for (int d = 0; d <= r; d++) for (int j = Mathf.Max(0, mz - d); j <= Mathf.Min(breit - 1, mz + d); j++) for (int i = Mathf.Max(0, mx - d); i <= Mathf.Min(breit - 1, mx + d); i++)
                if (Mathf.Max(Mathf.Abs(i - mx), Mathf.Abs(j - mz)) == d && Volatile.Read(ref felder[j * breit + i]) == null) Fuelle(j * breit + i);
        }
        finally { Volatile.Write(ref laeuft, 0); }
    });

    // ---------- Lesen ----------
    /// Meter über oder unter T.Sicht(x, z). 0 neben der Fahrbahn
    public float Hoehe(float x, float z)
    {
        float a = x / SCHRITT, b = z / SCHRITT;
        int i = Mathf.FloorToInt(a), j = Mathf.FloorToInt(b), p = i & 127, q = j & 127;
        float u = a - i, v = b - j;
        if (p < 127 && q < 127)
        {
            var f = Hole(i >> 7, j >> 7);
            if (f == null) return 0;
            var h = f.hoehe;
            int c = q * PUNKTE + p;
            float erde = (h[c] * (1 - u) + h[c + 1] * u) * (1 - v) + (h[c + PUNKTE] * (1 - u) + h[c + PUNKTE + 1] * u) * v;
            if ((h = f.holz) == null) return erde;
            return erde + BRETTER * ((h[c] * (1 - u) + h[c + 1] * u) * (1 - v) + (h[c + PUNKTE] * (1 - u) + h[c + PUNKTE + 1] * u) * v);
        }
        return (H(i, j) * (1 - u) + H(i + 1, j) * u) * (1 - v) + (H(i, j + 1) * (1 - u) + H(i + 1, j + 1) * u) * v;
    }
    float H(int i, int j)
    {
        var f = Hole(i >> 7, j >> 7);
        if (f == null) return 0;
        int c = (j & 127) * PUNKTE + (i & 127);
        return f.hoehe[c] + (f.holz == null ? 0 : BRETTER * f.holz[c]);
    }
    /// Lose Erde 0 (fest gefahren) … 1 (tief und locker). Nächster Messpunkt
    public float Locker(float x, float z) { int i = Mathf.RoundToInt(x / SCHRITT), j = Mathf.RoundToInt(z / SCHRITT); var f = Hole(i >> 7, j >> 7); return f == null ? 0 : f.locker[(j & 127) * PUNKTE + (i & 127)]; }
    /// Feuchte 0 (staubtrocken) … 1 (nass). Nächster Messpunkt
    public float Nass(float x, float z) { int i = Mathf.RoundToInt(x / SCHRITT), j = Mathf.RoundToInt(z / SCHRITT); var f = Hole(i >> 7, j >> 7); return f == null ? 0 : f.nass[(j & 127) * PUNKTE + (i & 127)]; }

    // ---------- Verformen ----------
    /// Ein Rad rollt hier. richtung = Fahrtrichtung (Länge 1), druck 0…1,5 (1 = normale Last), schlupf 0…1 (durchdrehen, rutschen), weg = Meter seit dem letzten Aufruf.
    /// Drückt eine Rille ein, wirft die Kanten auf und holt feuchte Erde hoch. Wie oft gerufen wird, ist egal: Jeder Punkt bekommt je Überfahrt gleich viel ab
    public void Rolle(float x, float z, Vector2 richtung, float druck, float schlupf, float weg)
    {
        if (druck <= 0 || weg <= 1e-4f) return;
        weg = Mathf.Min(weg, 1.2f);
        schlupf = Mathf.Clamp01(schlupf);
        float sx = richtung.x, sz = richtung.y, hin = weg + LATSCH;
        // Rechteck um das Stück Weg, das hinter dem Rad liegt
        float ex = x - sx * weg, ez = z - sz * weg, r = WULST + LATSCH;
        int i0 = Mathf.CeilToInt((Mathf.Min(x, ex) - r) / SCHRITT), i1 = Mathf.FloorToInt((Mathf.Max(x, ex) + r) / SCHRITT);
        int j0 = Mathf.CeilToInt((Mathf.Min(z, ez) - r) / SCHRITT), j1 = Mathf.FloorToInt((Mathf.Max(z, ez) + r) / SCHRITT);
        float weggenommen = 0, seiten = 0;
        for (int gang = 0; gang < 2; gang++) // erst eindrücken, dann dieselbe Menge daneben verteilen
        {
            if (gang == 1 && (weggenommen <= 0 || seiten <= 0)) return;
            float je = gang == 0 ? 0 : weggenommen * BLEIBT / seiten;
            Feld f = null;
            int fx = int.MinValue, fz = 0, teilAlt = -1;
            for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
            {
                float dx = i * SCHRITT - x, dz = j * SCHRITT - z, l = dx * sx + dz * sz;
                if (l > LATSCH || l < -hin) continue;
                float quer = dx * sz - dz * sx;
                if (quer < 0) quer = -quer;
                if (quer >= WULST) continue;
                // Anteil der Aufstandsfläche, der auf diesem Wegstück über den Punkt gegangen ist
                float anteil = (Mathf.Min(l + LATSCH, 0) - Mathf.Max(l - LATSCH, -weg)) / (2 * LATSCH);
                if (anteil <= 0) continue;
                int kx = i >> 7, kz = j >> 7;
                if (kx != fx || kz != fz) { f = Hole(kx, kz); fx = kx; fz = kz; teilAlt = -1; if (f != null && gang == 0) f.stand++; }
                if (f == null) continue;
                int c = (j & 127) * PUNKTE + (i & 127), teil = ((j & 127) >> 5) * 4 + ((i & 127) >> 5);
                if (f.holz != null && f.holz[c] > .05f) continue; // in Bretter gräbt sich kein Reifen
                if (teil != teilAlt) { f.teil[teil]++; teilAlt = teil; }
                float u = quer / RAD;
                if (gang == 0)
                {
                    float lose = f.locker[c];
                    if (u < 1.35f)
                    {
                        // Je tiefer die Rille schon ist, desto fester ihr Grund
                        float h = f.hoehe[c], rest = Mathf.Clamp01(1 - h / TIEF), form = 1 - u * u / 1.8225f;
                        float ab = anteil * form * rest * druck * (Mathf.Lerp(ROLLT_FEST, ROLLT_LOSE, lose) + GRAEBT * schlupf * (.35f + .65f * lose));
                        f.hoehe[c] = Mathf.Max(TIEF, h - ab);
                        weggenommen += h - f.hoehe[c];
                        f.locker[c] = Mathf.Clamp01(lose + anteil * form * (.5f * schlupf * (1 - lose) - .10f * druck * (1 - schlupf)));
                        // Von unten kommt feuchte Erde hoch, so weit es unten feucht ist
                        float unten = plan.FeuchteTief;
                        if (f.nass[c] < unten) f.nass[c] += (unten - f.nass[c]) * Mathf.Min(1, ab * 60);
                    }
                    else seiten += anteil * Seite(quer) * Mathf.Clamp01(1 - f.hoehe[c] / HOCH);
                }
                else if (u >= 1.35f)
                {
                    float w = anteil * Seite(quer) * Mathf.Clamp01(1 - f.hoehe[c] / HOCH), auf = Mathf.Min(je * w, .05f);
                    f.hoehe[c] = Mathf.Min(HOCH, f.hoehe[c] + auf);
                    f.locker[c] = Mathf.Min(1, f.locker[c] + auf * 14);
                    float unten = plan.FeuchteTief;
                    if (f.nass[c] < unten) f.nass[c] += (unten - f.nass[c]) * Mathf.Min(.5f, auf * 25);
                }
            }
        }
    }
    /// Querschnitt des Wulstes: steigt steil neben dem Reifen an und läuft nach außen aus
    static float Seite(float quer) { float t = (quer - RAD * 1.35f) / (WULST - RAD * 1.35f); return t <= 0 || t >= 1 ? 0 : (1 - t) * (1 - t) * Mathf.Min(1, .25f + t * 5); }

    /// Frisch gerichtete Bahn (neues Rennen): Nur Kacheln mit Reifenspuren werden neu gerechnet, sobald sie wieder jemand braucht
    public void Neu()
    {
        for (int i = 0; i < felder.Length; i++) if (felder[i] is { } f && f.stand > 0) Volatile.Write(ref felder[i], null);
    }
}

/// Wie eine gefahrene Motocross-Bahn aussieht: Zu jedem Streckenpunkt steht hier, wo quer zur Fahrbahn die Rillen liegen, wie tief sie sind,
/// wo Bremswellen, Landemulden und aufgeschobene Erde liegen. Relief.cs holt sich daraus seine Kacheln.
///   Gerade    zerfahren: Schlaglöcher, Buckel, Aushub, dazu nur ein bis drei flache Hauptlinien, die sich treffen, kreuzen und enden
///   Kurve     eine tiefe Rille am Anlieger, eine innen, streckenweise eine hohe an der Wand, dazwischen lose Erde. Nie Stufe an Stufe wie eine Terrasse
///   Bremszone Wellen quer zur Bahn, ungleich lang und hoch, dazwischen Löcher
///   Absprung  auf den letzten Metern zwei bis vier Rillen bis zur Kante, jede verschieden tief
///   Landung   ausgefahrene Mulde mit Löchern und losem Rand
/// Alle Zahlen zum Nachstellen stehen in CHARAKTER
public sealed class Rillenplan
{
    /// tief = alle Rillen, wellen = Bremswellen, klumpen = Höhe der Klumpen, locker/nass = Grundwert, rillennass = so viel feuchter ist der Rillengrund,
    /// flecken = feuchte und trockene Stellen im Großen, schutt = Anteil Steinchen, wall = lose Erde am Bahnrand in Metern,
    /// brocken = wie viele Klumpen und Steinchen obenauf liegen,
    /// rillen = wie viele der Rillen es überhaupt gibt (1 = Rennstrecke, 0 = nur die Hauptlinie), loecher = Schlaglöcher und Zerfahrenes
    public struct Charakter { public float tief, wellen, klumpen, locker, nass, rillennass, flecken, schutt, wall, rillen, loecher, brocken; }
    public static Charakter Fuer(string id) => id switch
    {
        // Trocken und hart: flachere Rillen, viel loser Schutt
        "grube" => new() { tief = .72f, wellen = 1.15f, klumpen = .80f, locker = .44f, nass = .05f, rillennass = .18f, flecken = .16f, schutt = .55f, wall = .085f, rillen = .80f, loecher = .9f, brocken = 1 },
        // Schlamm: tiefe weiche Rinnen, überall feucht
        "wald" => new() { tief = 1.30f, wellen = .60f, klumpen = 1.05f, locker = .52f, nass = .50f, rillennass = .50f, flecken = .34f, schutt = .03f, wall = .100f, rillen = 1.15f, loecher = 1, brocken = .30f },
        // Park: den ganzen Sommer gefahren. Eine ausgefahrene Linie mit ein bis zwei Nebenspuren, außen lose Erde. Was je Gegend anders ist, steht in Belag()
        "freeride" => new() { tief = 1.05f, wellen = .60f, klumpen = 1, locker = .40f, nass = .24f, rillennass = .42f, flecken = .32f, schutt = .16f, wall = .105f, rillen = .90f, loecher = .85f, brocken = .58f },
        // Heide: lehmig, morgens gewässert
        _ => new() { tief = 1.05f, wellen = 1, klumpen = 1, locker = .44f, nass = .24f, rillennass = .42f, flecken = .30f, schutt = .12f, wall = .095f, rillen = 1, loecher = 1, brocken = .8f },
    };

    /// Rillen je Fahrbahn, Streckenpunkte je Meter
    const int R = 7;
    const float DS = Strecke.DS;
    /// Rauschtafel: 32 m, 12,5 cm je Punkt, wiederholt sich nahtlos
    const int TAFEL = 256;

    public readonly Charakter art;
    /// So feucht ist die Erde ein paar Zentimeter unter der Oberfläche
    public float FeuchteTief => Mathf.Clamp01(art.nass + art.rillennass * .55f);

    readonly Strecke T;
    readonly int saat, M;
    struct Bahn { public int ab, bis; public bool rund, trail; public float halb; }
    readonly List<Bahn> bahnen = new();
    // Je Punkt: Bahn, halbe Breite, Richtung
    readonly byte[] welche;
    readonly float[] si, co;
    /// Überstand der Bretter neben der Spur · eine Holzwand beginnt bei diesem Anteil der halben Breite und reicht so weit darüber hinaus
    public const float UEBER = .40f, WAND_AB = .30f, WAND_UEBER = 1.05f;
    // Je Punkt und Rille: Ort quer, Tiefe, halbe Breite
    readonly float[] ort, tief, weit;
    /// Mitte der Linie, die alle fahren: Dort ist die Erde fest und blank, die Krümel liegen daneben
    readonly float[] linie;
    // Je Punkt: Bremswellen, Mulde, Wall links und rechts, Mittel über die Bahnbreite, Rillen auf Absprüngen (0…1)
    readonly float[] welle, mulde, wallL, wallR, mittel;
    // Je Punkt: Schlaglöcher 0…1, Lage im Wellenzug und wie schnell er weiterläuft (ungleich lange Bremswellen)
    readonly float[] loch, zug, takt;
    /// Je Punkt: Hier liegt Holz auf der Bahn (0…1). Darunter ist der Boden eben, sonst ragt Erde durch die Bretter
    readonly float[] brett;
    /// Je Punkt: Oberkante des Holzes 0 oder 1, und von wo bis wo es quer liegt (Meter, rechts = plus)
    readonly float[] holzDa, holzVon, holzBis;
    /// Nur im Park, sonst null. Je Punkt 0…1: Waldboden mit Nadeln, Fels am Grat, Lehm in der Nässe
    public readonly float[] nadel, fels, lehm;
    /// Je Punkt 0…1: Kante des Absprungs und Kuppe der Landung, von Hand mit der Schaufel glatt geklopft
    public readonly float[] schaufel;
    /// Felder von 32 m, die im Wald liegen. Dort trägt das Netz ein anderes Material: Nadeln statt Schutt (BodenNetz)
    readonly HashSet<long> waldfelder = new();
    // Je Punkt: halbe Fahrbahn (am Start breiter), Anteil Sandstück 0…1
    readonly float[] halbe, sand;
    /// Welche Streckenpunkte reichen in welche Kachel? Punkte aufsteigend
    readonly Dictionary<long, List<int>> kacheln = new();
    readonly float[] klumpen = new float[TAFEL * TAFEL], buckel = new float[TAFEL * TAFEL];
    /// Schlaglöcher mit aufgeworfenem Rand (Meter) · Körnung −1…1: glatt gewalzt oder lose · zerfahrene Erde −1…1, Flecken von 40 bis 150 cm
    readonly float[] loecher = new float[TAFEL * TAFEL], korn = new float[TAFEL * TAFEL], wirr = new float[TAFEL * TAFEL];

    static float Weich(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
    float Rausch(float x, float z, int s) => Bewuchs.Rausch(x, z, saat * 31 + s);
    static long Schluessel(int kx, int kz) => ((long)kx << 32) ^ (uint)kz;

    public Rillenplan(Strecke t, int saat)
    {
        T = t; this.saat = saat;
        art = Fuer(t.id);
        M = t.pts.Length;
        if (t.frei) foreach (var l in t.linien) bahnen.Add(new Bahn { ab = l.ab, bis = l.bis, rund = l.rund, trail = l.stil == 'E', halb = l.Breite });
        else bahnen.Add(new Bahn { ab = 0, bis = t.N, rund = true, halb = t.W });
        welche = new byte[M]; si = new float[M]; co = new float[M];
        ort = new float[M * R]; tief = new float[M * R]; weit = new float[M * R];
        welle = new float[M]; mulde = new float[M]; wallL = new float[M]; wallR = new float[M]; mittel = new float[M]; linie = new float[M]; halbe = new float[M]; sand = new float[M]; loch = new float[M]; brett = new float[M]; holzDa = new float[M]; holzVon = new float[M]; holzBis = new float[M]; zug = new float[M]; takt = new float[M];
        for (int i = 0; i < M; i++) halbe[i] = t.HalbBei(i);
        for (int i = 0; i < M; i++) { si[i] = Mathf.Sin(t.pts[i].yaw); co[i] = Mathf.Cos(t.pts[i].yaw); }
        schaufel = new float[M];
        if (t.frei && t.vorlage.kern is Parkkern kern) { nadel = new float[M]; fels = new float[M]; lehm = new float[M]; Belag(kern); }
        Parallel.For(0, bahnen.Count, b => Lege(b));
        Verteile();
        Tafeln();
    }

    // ---------- Einmal je Strecke ----------
    /// Park: Jede Gegend hat ihren Boden. Unter Bäumen liegen Nadeln auf weichem, feuchtem Humus, am Grat und an den Felskanten kommt der Fels durch, am Bach ist es Lehm
    void Belag(Parkkern kern)
    {
        var plan = Bewuchs.Von(T);
        plan.Waldboden(0, 0); // legt den Schirm der Bäume an, danach darf jeder Thread lesen
        Parallel.For(0, bahnen.Count, nr =>
        {
            var b = bahnen[nr];
            string name = T.linien[nr].name;
            int n = b.bis - b.ab;
            float[] na = new float[n], fe = new float[n], le = new float[n];
            for (int i = 0; i < n; i++)
            {
                if (i % 4 != 0) { na[i] = na[i - 1]; fe[i] = fe[i - 1]; le[i] = le[i - 1]; continue; }
                int c = b.ab + i;
                var p = T.pts[c];
                float weg = halbe[c] + 2.5f, wald = .8f * plan.Wald(p.x, p.z);
                for (int q = -1; q <= 1; q += 2) wald = Mathf.Max(wald, plan.Waldboden(p.x + q * weg * co[c], p.z - q * weg * si[c]));
                float hoch = T.Sicht(p.x, p.z);
                fe[i] = Mathf.Max(kern.Felsig(p.x, p.z), Weich(43, 52, hoch) * (.45f + .55f * Weich(.35f, .6f, Rausch(p.x * .02f, p.z * .02f, 90))));
                if (name is "Felsband" or "Steinbruch" or "Kammflug") fe[i] = Mathf.Max(fe[i], .65f);
                le[i] = Mathf.Max(kern.Feucht(p.x, p.z), name is "Steinbach" or "Tannengrund" ? .7f : 0);
                na[i] = Weich(.22f, .62f, wald) * (1 - .8f * fe[i]);
            }
            na = Glatt(na, 9, b.rund); fe = Glatt(fe, 9, b.rund); le = Glatt(le, 9, b.rund);
            Array.Copy(na, 0, nadel, b.ab, n); Array.Copy(fe, 0, fels, b.ab, n); Array.Copy(le, 0, lehm, b.ab, n);
        });
        var summe = new Dictionary<long, (float wald, int zahl)>();
        for (int i = 0; i < M; i++)
        {
            long k = Schluessel(Mathf.FloorToInt(T.pts[i].x / WALDFELD), Mathf.FloorToInt(T.pts[i].z / WALDFELD));
            summe.TryGetValue(k, out var s);
            summe[k] = (s.wald + nadel[i], s.zahl + 1);
        }
        foreach (var s in summe) if (s.Value.wald > .4f * s.Value.zahl) waldfelder.Add(s.Key);
        for (int nr = 0; nr < bahnen.Count; nr++) if (T.linien[nr].stil is 'E' or 'N') Wurzle(nr);
    }
    /// Dünne Wurzel quer über einen Waldpfad: ihr Verlauf am Boden (x = Ost, y = Nord) und ihre halbe Dicke am Anfang. Man sieht sie (MotocrossEnduro) und spürt sie als kleinen Schlag
    public struct Wurzel { public Vector2[] weg; public float dick; }
    public readonly List<Wurzel> wurzeln = new();
    readonly Dictionary<long, List<int>> wurzelKacheln = new();
    /// Abstand der Gruppen (Meter) · Halbmesser des Buckels über einer Wurzel · seine größte Höhe
    const float WURZEL_AB = 5, WURZEL_BIS = 13, WURZEL_RUND = .15f, WURZEL_HOCH = .030f;
    void Wurzle(int nr)
    {
        var b = bahnen[nr];
        var z = new System.Random(900 + nr);
        float Z(float von, float bis) => von + (bis - von) * (float)z.NextDouble();
        for (float s = (b.ab * DS) + 12; s < b.bis * DS - 12; s += Z(WURZEL_AB, WURZEL_BIS))
        {
            int c = Mathf.RoundToInt(s / DS);
            bool frei = nadel[c] > .5f;
            foreach (var f in T.teile) if (s > f.s - 4 && s < f.ende + 4) frei = false; // auf Hindernissen und Rampen nicht
            if (!frei) continue;
            for (int zahl = 1 + z.Next(3); zahl > 0; zahl--)
            {
                float seite = z.Next(2) * 2 - 1, von = seite * (halbe[c] + Z(.2f, .6f)), bis = seite * halbe[c] * Z(-1, .35f), ab = Z(-1.3f, 1.3f), schraeg = Z(-1.1f, 1.1f), art1 = Z(0, 50);
                int n = Mathf.Max(5, Mathf.CeilToInt(Mathf.Abs(bis - von) / .17f));
                var weg = new Vector2[n + 1];
                for (int i = 0; i <= n; i++)
                {
                    float t = i / (float)n, q = Mathf.Lerp(von, bis, t), l = ab + schraeg * t + .9f * (Rausch(q * .55f + art1, 3.7f, 95) - .5f) + .24f * (Rausch(q * 2.1f + art1, 8.1f, 96) - .5f);
                    weg[i] = new Vector2(T.pts[c].x + si[c] * l + co[c] * q, T.pts[c].z + co[c] * l - si[c] * q);
                }
                wurzeln.Add(new Wurzel { weg = weg, dick = Z(.028f, .052f) });
                var kacheln1 = new HashSet<long>();
                foreach (var p in weg) for (int k = 0; k < 4; k++) kacheln1.Add(Schluessel(Mathf.FloorToInt((p.x + (k % 2 * 2 - 1) * WURZEL_RUND) / Relief.KACHEL), Mathf.FloorToInt((p.y + (k / 2 * 2 - 1) * WURZEL_RUND) / Relief.KACHEL)));
                foreach (long k in kacheln1) { if (!wurzelKacheln.TryGetValue(k, out var l)) wurzelKacheln[k] = l = new(); l.Add(wurzeln.Count - 1); }
            }
        }
    }
    /// So dick ist sie an dieser Stelle noch, 0…1. An beiden Enden taucht sie ab
    public static float Staerke(Wurzel w, int i) { float t = i / (float)(w.weg.Length - 1); return (1 - .6f * t) * Weich(0, .12f, t) * Weich(1, .85f, t); }
    /// Buckel über den Wurzeln in eine Kachel drücken
    void Wurzelbuckel(Relief.Feld f, float X0, float Z0)
    {
        if (!wurzelKacheln.TryGetValue(Schluessel(f.kx, f.kz), out var hier)) return;
        const int P = Relief.PUNKTE;
        const float S = Relief.SCHRITT;
        var hoch = new float[P * P];
        foreach (int nr in hier)
        {
            var w = wurzeln[nr];
            for (int k = 0; k + 1 < w.weg.Length; k++)
            {
                Vector2 a = w.weg[k], e = w.weg[k + 1];
                float ex = e.x - a.x, ez = e.y - a.y, ll = Mathf.Max(1e-6f, ex * ex + ez * ez), ha = Mathf.Min(WURZEL_HOCH, w.dick) * Staerke(w, k), he = Mathf.Min(WURZEL_HOCH, w.dick) * Staerke(w, k + 1);
                int i0 = Mathf.Max(0, Mathf.CeilToInt((Mathf.Min(a.x, e.x) - WURZEL_RUND - X0) / S)), i1 = Mathf.Min(P - 1, Mathf.FloorToInt((Mathf.Max(a.x, e.x) + WURZEL_RUND - X0) / S));
                int j0 = Mathf.Max(0, Mathf.CeilToInt((Mathf.Min(a.y, e.y) - WURZEL_RUND - Z0) / S)), j1 = Mathf.Min(P - 1, Mathf.FloorToInt((Mathf.Max(a.y, e.y) + WURZEL_RUND - Z0) / S));
                for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
                {
                    float x = X0 + i * S - a.x, z = Z0 + j * S - a.y, t = Mathf.Clamp01((x * ex + z * ez) / ll), dx = x - ex * t, dz = z - ez * t, d = (dx * dx + dz * dz) / (WURZEL_RUND * WURZEL_RUND);
                    if (d < 1) hoch[j * P + i] = Mathf.Max(hoch[j * P + i], Mathf.Lerp(ha, he, t) * (1 - d));
                }
            }
        }
        for (int i = 0; i < hoch.Length; i++) if (hoch[i] > 0 && f.locker[i] > 0) f.hoehe[i] = Mathf.Min(Relief.HOCH, f.hoehe[i] + hoch[i]);
    }
    public const int WALDFELD = 32;
    public bool Waldfeld(int x, int z) => waldfelder.Contains(Schluessel(x, z));
    /// Klopfspuren der Schaufel: kleine ebene Flächen von etwa 35 × 50 cm, jede etwas anders geneigt. Meter um 0
    static float Schaufel(float quer, float laengs, int saat)
    {
        float v = laengs / .5f;
        int j = Mathf.FloorToInt(v);
        float u = quer / .36f + Bewuchs.Zahl(j, saat, 91);
        int i = Mathf.FloorToInt(u);
        u -= i + .5f; v -= j + .5f;
        return (Bewuchs.Zahl(i, j, 92) - .5f) * .024f + (Bewuchs.Zahl(i, j, 93) - .5f) * .055f * u + (Bewuchs.Zahl(i, j, 94) - .5f) * .045f * v;
    }
    /// Gleitendes Mittel über ±r Punkte einer Bahn
    static float[] Glatt(float[] w, int r, bool rund)
    {
        int n = w.Length; var o = new float[n]; double q = 0;
        float Hol(int i) => w[rund ? (i % n + n) % n : Mathf.Clamp(i, 0, n - 1)];
        for (int j = -r; j <= r; j++) q += Hol(j);
        for (int i = 0; i < n; i++) { o[i] = (float)(q / (2 * r + 1)); q += Hol(i + r + 1) - Hol(i - r); }
        return o;
    }
    // Rillen von links nach rechts, Anteile der halben Breite. Auf Geraden verteilt, in Kurven gebündelt. Für Linkskurven gespiegelt, so kreuzt sich nie eine
    static readonly float[] GERADE = { -.68f, -.43f, -.20f, .03f, .24f, .45f, .67f }, RECHTS = { -.86f, -.60f, -.40f, -.06f, .36f, .56f, .72f }, ABSPRUNG = { -.62f, -.40f, -.20f, .02f, .22f, .43f, .64f };
    // Tiefe in Metern
    static readonly float[] T_GERADE = { .042f, .052f, .062f, .050f, .066f, .054f, .040f }, T_RECHTS = { .090f, .150f, .050f, .025f, .045f, .165f, .050f }, T_ABSPRUNG = { .060f, .095f, .125f, .095f, .130f, .085f, .055f };

    void Lege(int nr)
    {
        var b = bahnen[nr]; int n = b.bis - b.ab; var pts = T.pts;
        for (int i = b.ab; i < b.bis; i++) welche[i] = (byte)nr;
        float[] kr = new float[n], kurve = new float[n], sprung = new float[n], bremse = new float[n], land = new float[n], hart = new float[n], holz = new float[n], glatt0 = new float[n], zug0 = new float[n], sandW = new float[n];
        for (int i = 0; i < n; i++) kr[i] = pts[b.ab + i].k;
        kr = Glatt(Glatt(kr, 9, b.rund), 9, b.rund);
        for (int i = 0; i < n; i++) kurve[i] = Mathf.Sign(kr[i]) * Weich(.004f, .026f, Mathf.Abs(kr[i]));
        kurve = Glatt(kurve, 6, b.rund);
        // Bremsen heißt: Das Tempoprofil fällt auf den nächsten Metern deutlich
        for (int i = 0; i < n && !b.trail; i++)
        {
            int j = b.rund ? (i + 10) % n : Mathf.Min(i + 10, n - 1);
            float v0 = T.tempo[b.ab + i], v1 = T.tempo[b.ab + j];
            bremse[i] = Weich(4, 9, (v0 * v0 - v1 * v1) / (2 * 10 * DS));
        }
        bremse = Glatt(bremse, 5, b.rund);
        foreach (var f in T.teile)
        {
            if (f.Laenge <= 0) continue;
            int s0 = Mathf.RoundToInt(f.s / T.L * T.N); if (T.frei) s0 = Mathf.RoundToInt(f.s / DS);
            if (s0 < b.ab || s0 >= b.bis) continue;
            void Trage(float[] w, float von, float bis, float wert)
            {
                for (int i = Mathf.FloorToInt((f.s + von) / DS); i <= Mathf.CeilToInt((f.s + bis) / DS); i++) { int k = i - b.ab; if (b.rund) k = (k % n + n) % n; if (k >= 0 && k < n) w[k] = Mathf.Max(w[k], wert); }
            }
            if (f.art == "sprung")
            {
                Trage(sprung, Mathf.Min(-1, f.rampe - 9), f.rampe + .5f, 1); Trage(zug0, -9, f.rampe + 3, 1);
                if (f.holz) { Trage(hart, 0, f.rampe, 1); Trage(holz, 0, f.rampe, 1); }
                if (T.frei && !f.holz) { Trage(glatt0, f.rampe - 2.4f, f.rampe + .3f, 1); Trage(glatt0, f.rampe + f.luecke - .4f, f.rampe + f.luecke + 1.2f, .75f); }
                Trage(land, f.rampe + f.luecke + .15f * f.hang, f.rampe + f.luecke + f.hang * .95f, 1);
            }
            if (f.art == "stamm") for (int k = 0; k < f.n; k++)
            {   // Rillen enden am Stamm, das Rad rollt über seine Oberkante (Editor/MotocrossEnduro.cs legt ihn genau dorthin)
                float ort = T.frei ? (f.s + (k + .5f) * f.welle) / DS : (f.s + (k + .5f) * f.welle) / T.L * T.N, rest = ort - Mathf.Floor(ort);
                int von = rest > .85f ? Mathf.CeilToInt(ort) : Mathf.FloorToInt(ort), bis = rest < .15f ? von : Mathf.CeilToInt(ort);
                for (int i = von - 4; i <= bis + 4; i++)
                {
                    int c = b.rund ? b.ab + ((i - b.ab) % n + n) % n : i;
                    if (c < b.ab || c >= b.bis) continue;
                    if (i >= von && i <= bis) holz[c - b.ab] = 1;
                    holzVon[c] = -halbe[c] - UEBER;
                    holzBis[c] = halbe[c] + UEBER;
                }
            }
            if (f.holz || f.Bretter)
            {   // Eine Holzwand liegt nur außen in der Kurve, alles andere über die ganze Breite (Editor/MotocrossHolz.cs)
                int lang = Mathf.CeilToInt((f.art == "sprung" ? f.rampe : f.ende - f.s) / DS) + 3;
                for (int k = Mathf.Max(b.ab, s0 - 3); k < Mathf.Min(b.bis, s0 + lang); k++)
                {
                    float halb = halbe[k];
                    holzVon[k] = f.art != "wand" ? -halb - UEBER : f.seite < 0 ? halb * WAND_AB : -halb - WAND_UEBER;
                    holzBis[k] = f.art != "wand" ? halb + UEBER : f.seite < 0 ? halb + WAND_UEBER : -halb * WAND_AB;
                }
            }
            if (f.art != "sprung") { if (f.Bretter) Trage(holz, 0, f.ende - f.s, 1); Trage(f.art == "sand" ? sandW : hart, 0, f.ende - f.s, f.art == "sand" ? .55f : f.Hart || f.Bretter ? 1 : .45f); }
        }
        var sprungW = Glatt(sprung, 7, b.rund); zug0 = Glatt(Glatt(zug0, 9, b.rund), 7, b.rund); // die Rillen sortieren sich schon vor der Rampe, sonst hätten sie dort einen Knick
        sandW = Glatt(sandW, 5, b.rund); for (int i = 0; i < n; i++) sand[b.ab + i] = Mathf.Max(sandW[i], b.trail ? 0 : .15f * Mathf.Abs(kurve[i])); // Sandstück: tief und locker. In Kurven liegt lose Erde zwischen den Rillen
        glatt0 = Glatt(glatt0, 1, b.rund);
        for (int i = 0; i < n; i++) schaufel[b.ab + i] = glatt0[i] * (1 - hart[i]);
        var landW = Glatt(land, 5, b.rund); hart = Glatt(hart, 3, b.rund); var holzRoh = holz; holz = Glatt(holz, 3, b.rund); // auf Brettern gibt es keine Rillen
        for (int i = 0; i < n; i++)
        {   // einen Meter vor und hinter dem Holz schon eben, danach läuft das Relief aus
            float nah = 0;
            for (int k = -2; k <= 2; k++) nah = Mathf.Max(nah, holzRoh[b.rund ? (i + k + n) % n : Mathf.Clamp(i + k, 0, n - 1)]);
            brett[b.ab + i] = nah;
            holzDa[b.ab + i] = holzRoh[i];
        }
        for (int mal = 0; mal < 2; mal++)
        {
            var weich = Glatt(brett[b.ab..b.bis], 2, b.rund);
            for (int i = 0; i < n; i++) brett[b.ab + i] = Mathf.Max(holzRoh[i], weich[i]);
        }
        var q = new float[n]; var d = new float[n]; var w = new float[n]; var links = new float[n]; var fest = new float[n];
        for (int r = 0; r < R; r++)
        {
            float saum = r * 17.3f + nr * 101.7f, laune = .8f + .4f * Rausch(r * 3.7f + .4f, nr * 1.3f + .7f, 60);
            for (int i = 0; i < n; i++)
            {
                float s = i * DS, naht = b.rund ? Weich(0, 24, Mathf.Min(i, n - i) * DS) : 1; // am Start einer Runde treffen Anfang und Ende aufeinander
                if (b.trail)
                {
                    // Enduro: eine schmale ausgefahrene Spur, die um Hindernisse herum pendelt, daneben ab und zu eine zweite
                    float pendel = naht * (.55f * (Rausch(s * .07f, 3.1f + nr, 61) - .5f) + .22f * (Rausch(s * .19f, 8.4f + nr, 61) - .5f)) - .22f * kurve[i];
                    q[i] = r == 3 ? pendel : r == 4 ? pendel + .62f + .25f * naht * (Rausch(s * .1f, 21 + nr, 62) - .5f) : r == 2 ? pendel - .66f - .2f * naht * (Rausch(s * .09f, 31 + nr, 62) - .5f) : 0;
                    d[i] = r == 3 ? .125f * (.75f + .5f * naht * Rausch(s * .11f, 41 + nr, 63)) * (1 - .55f * hart[i]) : r is 2 or 4 ? .045f * Weich(.52f, .66f, Rausch(s * .05f, r * 9 + nr, 64)) * naht * (1 - .6f * hart[i]) : 0;
                    w[i] = r == 3 ? .27f : .21f;
                    continue;
                }
                float k = kurve[i], ak = Mathf.Abs(k), sp = sprungW[i], la = zug0[i];
                float eck = k >= 0 ? RECHTS[r] : -RECHTS[R - 1 - r], eckTief = k >= 0 ? T_RECHTS[r] : T_RECHTS[R - 1 - r];
                float ruhe = 1 - .80f * la; // auf der Rampe wandert fast nichts
                // Auf Geraden wandert jede Spur weit umher: So kreuzen sie sich. In Kurven zwingt der Bogen sie zusammen
                float wandern = naht * ruhe * ((2.9f - 1.9f * ak) * (Rausch(s * .024f, saum, 65) - .5f) + .75f * (1 - .4f * ak) * (Rausch(s * .085f, saum + 5, 65) - .5f));
                q[i] = halbe[b.ab + i] * Mathf.Lerp(Mathf.Lerp(GERADE[r], ABSPRUNG[r], la), eck, ak * (1 - la)) + wandern;
                int eckNr = k >= 0 ? r : R - 1 - r; // 0 hoch an der Wand · 1 Hauptrille am Anlieger · 5 Hauptrille innen
                // Zusammenlaufen: Streckenweise zieht die Nachbarspur diese hier in sich hinein, danach trennen sie sich wieder
                if (r > 0) q[i] = Mathf.Lerp(q[i], links[i], .97f * naht * (1 - .7f * la) * (eckNr is 1 or 5 ? 1 - ak : 1) * Weich(.53f, .66f, Rausch(s * .030f, saum + 200, 73)));
                float klar = eckNr is 1 or 5 ? ak * (1 - la) : 0; // die beiden Kurvenlinien laufen sauber durch: Man soll sie sehen und treffen wollen
                // Gibt es die Spur hier? Auf Geraden ein bis drei, vor Absprüngen zwei bis vier, in Kurven gut die Hälfte. Dazwischen verläuft sie sich
                float Da(float schwelle, float lang, int k0) => Weich(schwelle, schwelle + .09f, Rausch(s * lang, saum + k0, 66));
                float mehr = (art.rillen - 1) * .22f, haupt = r == 3 ? 1 : 0;
                // Im Park vor Kurven flachere Rillen und keine Löcher zwischen den Bremswellen: Alles zusammen hebelt am Controller über den Lenker
                float gerade = T_GERADE[r] * (T.frei ? Mathf.Lerp(1.55f, .7f, bremse[i]) : 1) * Mathf.Lerp(.5f, Mathf.Max((T.frei ? .85f : .55f) * haupt * Da(T.frei ? .26f : .36f, .03f, 60), Da(.60f - mehr, .026f, 40)), naht);
                float bogen = eckTief * Mathf.Lerp(.8f, eckNr is 1 or 5 ? .82f + .18f * Da(.38f, .03f, 90) : .06f + .94f * Da((eckNr == 0 ? .47f : .62f) - mehr, .035f, 90), naht);
                float t0 = Mathf.Lerp(gerade, bogen, ak) + .030f * bremse[i] * (1 - ak) * Da(.48f - mehr, .05f, 110);
                t0 = Mathf.Lerp(t0, T_ABSPRUNG[r] * (.08f + .97f * Mathf.Max(.6f * haupt, Da(.52f - mehr, .017f, 150))), sp);
                t0 = Mathf.Lerp(t0, t0 * .5f, landW[i] * .8f);
                d[i] = t0 * (1 - .55f * hart[i]) * (1 - .9f * holz[i]) * laune * art.tief;
                // Flache Hauptlinien sind breit ausgefahren, tiefe Rillen schmal, und jede wechselt ihre Breite
                w[i] = Mathf.Lerp(.24f + .30f * Weich(.32f, .72f, Rausch(s * .06f, saum + 120, 68)), .19f + .13f * Weich(.35f, .75f, Rausch(s * .07f, saum + 120, 68)), Mathf.Max(ak, sp)) + .06f * landW[i];
                w[i] = Mathf.Lerp(w[i], .23f, .8f * klar); fest[i] = klar;
            }
            Array.Copy(q, links, n);
            var qg = Glatt(q, 4, b.rund); var dg = Glatt(d, 4, b.rund);
            for (int i = 0; i < n; i++)
            {
                // Wo eine Spur quer zur Fahrtrichtung zieht, fährt sie kaum jemand gleich: flacher
                float schraeg = Mathf.Abs(qg[b.rund ? (i + 4) % n : Mathf.Min(i + 4, n - 1)] - qg[b.rund ? (i + n - 4) % n : Mathf.Max(i - 4, 0)]) / (8 * DS);
                int c = (b.ab + i) * R + r;
                ort[c] = Mathf.Clamp(qg[i], -halbe[b.ab + i] + .3f, halbe[b.ab + i] - .3f);
                tief[c] = Mathf.Min(dg[i] / (1 + 30 * schraeg * schraeg), .19f) * (b.rund ? 1 : Weich(0, 6, Mathf.Min(i, n - 1 - i) * DS));
                if (fels != null) tief[c] *= (1 - .55f * fels[b.ab + i]) * (1 + .12f * nadel[b.ab + i]) * (1 - .35f * schaufel[b.ab + i]); // auf Fels gräbt sich nichts ein, die geklopfte Kante hält lange
                weit[c] = w[i];
                // Ausgebrochen, zugeschüttet, vertieft: alle ein bis drei Meter anders, ab und zu eine Lücke
                float t1 = i * DS, bruch = (b.rund ? Weich(0, 12, Mathf.Min(i, n - i) * DS) : 1) * (b.trail ? .5f : 1 - .65f * fest[i]);
                tief[c] *= Mathf.Lerp(1, (.62f + .72f * Rausch(t1 * .62f, saum + 230, 74)) * (1 - .80f * Weich(.66f, .80f, Rausch(t1 * .21f, saum + 260, 75))), bruch);
                weit[c] *= Mathf.Lerp(1, .78f + .5f * Rausch(t1 * .48f, saum + 290, 76), bruch);
                ort[c] += bruch * .16f * (Rausch(t1 * .55f, saum + 320, 77) - .5f);
            }
        }
        for (int i = 0; i < n; i++)
        {
            int c = b.ab + i; float s = i * DS, naht = b.rund ? Weich(0, 12, Mathf.Min(i, n - i) * DS) : 1;
            // Bremswellen, dazu auf der ganzen Bahn stellenweise flache Schläge
            float schlag = naht * Weich(.50f, .72f, Rausch(s * .045f, 71 + nr, 78));
            welle[c] = b.trail ? 0 : (.050f * bremse[i] * (.55f + .45f * schlag) * (1 - .7f * sprungW[i]) + .010f * Mathf.Abs(kurve[i]) + .016f * schlag * (1 - zug0[i])) * (1 - hart[i]) * art.wellen;
            takt[c] = 2 * Mathf.PI * DS / Mathf.Lerp(1.5f, 2.9f, Rausch(s * .09f, 81 + nr, 79)); zug[c] = i == 0 ? 0 : zug[c - 1] + takt[c - 1];
            loch[c] = art.loecher * (1 - hart[i]) * (b.trail ? .5f : (1 - .85f * sprungW[i]) * Mathf.Clamp01(.15f + .85f * Weich(.42f, .64f, Rausch(s * .038f, 91 + nr, 80)) + (T.frei ? 0 : .5f) * bremse[i] + .7f * landW[i]));
            mulde[c] = b.trail ? 0 : .045f * landW[i] * (1 - sprungW[i]);
            // Auf Geraden pendelt die Linie langsam, in Kurven läuft sie am Anlieger
            linie[c] = b.trail ? ort[c * R + 3] : halbe[c] * Mathf.Lerp(.75f * naht * (Rausch(s * .017f, 51 + nr, 72) - .5f), -Mathf.Sign(kurve[i]) * .52f, Mathf.Abs(kurve[i]));
            float klein = b.trail ? .55f : 1, wurf = T.frei ? 1.35f : .8f;
            if (fels != null) { welle[c] *= 1 - .5f * fels[c]; loch[c] *= 1 - .4f * fels[c]; }
            // Lose Erde wandert in Kurven nach außen, auf Geraden liegt sie auf beiden Seiten gleich
            wallL[c] = klein * art.wall * (.45f + .9f * naht * Rausch(s * .16f, 7 + nr, 69) + wurf * Mathf.Max(0, kurve[i]));
            wallR[c] = klein * art.wall * (.45f + .9f * naht * Rausch(s * .16f, 27 + nr, 69) + wurf * Mathf.Max(0, -kurve[i]));
        }
        // Mittel über die Breite: Es wird abgezogen, damit Absprung und Landung für die Sprungplanung bleiben, wo sie sind
        const int PROBEN = 40;
        for (int i = b.ab; i < b.bis; i++)
        {
            float summe = 0;
            for (int p = 0; p < PROBEN; p++) summe += Quer((p + .5f) / PROBEN * 2 * halbe[i] - halbe[i], i, i, 0, out _, out _) - mulde[i] * Mulde((p + .5f) / PROBEN * 2 - 1);
            mittel[i] = summe / PROBEN;
        }
        var glatt = new float[n]; Array.Copy(mittel, b.ab, glatt, 0, n); glatt = Glatt(glatt, 2, b.rund); Array.Copy(glatt, 0, mittel, b.ab, n);
    }
    static float Mulde(float u) => u <= -.8f || u >= .8f ? 0 : (1 - u * u / .64f) * (1 - u * u / .64f);

    /// Alle Rillen samt Wülsten an der Stelle quer, zwischen den Punkten a und e. grund 0…1 = wie tief in einer Rille, kamm 0…1 = auf einem Wulst
    float Quer(float quer, int a, int e, float t, out float grund, out float kamm)
    {
        float tiefste = 0, hoch = 0, innen = 0, u1 = 1 - t; a *= R; e *= R;
        for (int r = 0; r < R; r++)
        {
            float d = tief[a + r] * u1 + tief[e + r] * t; if (d < .002f) continue;
            float w = weit[a + r] * u1 + weit[e + r] * t, u = (quer - ort[a + r] * u1 - ort[e + r] * t) / w; if (u < 0) u = -u;
            if (u >= 2.4f) continue;
            if (u < 1.05f) { float v = 1 - u * u / 1.1025f; v = v * v * (1.5f - .5f * v); if (v * d > tiefste) tiefste = v * d; if (v > innen) innen = v; }
            if (u > .7f) { float v = (u - .7f) / 1.7f; v = 6.75f * v * (1 - v) * (1 - v) * d * .50f; hoch += v * (1 - hoch * 7 > 0 ? 1 - hoch * 7 : 0); } // Wulst: steil zur Rille, flach nach außen
        }
        grund = innen * Mathf.Min(1, tiefste * 14); kamm = Mathf.Min(1, hoch * 22) * (1 - innen);
        return hoch * (1 - innen) - tiefste;
    }

    void Verteile()
    {
        for (int i = 0; i < M; i++)
        {
            float r = halbe[i] + Relief.RAND + .6f; var p = T.pts[i];
            for (int kz = Mathf.FloorToInt((p.z - r) / Relief.KACHEL); kz <= Mathf.FloorToInt((p.z + r) / Relief.KACHEL); kz++) for (int kx = Mathf.FloorToInt((p.x - r) / Relief.KACHEL); kx <= Mathf.FloorToInt((p.x + r) / Relief.KACHEL); kx++)
            {
                long k = Schluessel(kx, kz); if (!kacheln.TryGetValue(k, out var l)) kacheln[k] = l = new(); l.Add(i);
            }
        }
    }
    public bool Beruehrt(int kx, int kz) => kacheln.ContainsKey(Schluessel(kx, kz));

    /// Klumpen: Tausende runde und eckige Brocken von 10 bis 34 cm als Höhenbild, dazu flache Buckel von 1 bis 3 m
    void Tafeln()
    {
        const float S = Relief.SCHRITT; const int MASKE = TAFEL - 1; var z = new System.Random(saat * 7 + 1); float Z(float a, float b) => a + (b - a) * (float)z.NextDouble();
        for (int n = 0; n < 5200; n++)
        {
            float gross = Z(0, 1); gross *= gross * gross; float r = .09f + .17f * gross, h = r * Z(.16f, .30f), x = Z(0, TAFEL), y = Z(0, TAFEL), dreh = Z(0, 3.14f), c = Mathf.Cos(dreh), s = Mathf.Sin(dreh), lang = Z(1, 1.6f); int g = Mathf.CeilToInt(r * lang / S) + 1;
            for (int j = -g; j <= g; j++) for (int i = -g; i <= g; i++)
            {
                int px = Mathf.FloorToInt(x) + i, py = Mathf.FloorToInt(y) + j; float dx = (px - x) * S, dy = (py - y) * S, a = (dx * c + dy * s) / lang, e = dy * c - dx * s, q = (a * a + e * e) / (r * r); if (q >= 1) continue;
                int k = (py & MASKE) * TAFEL + (px & MASKE); klumpen[k] = Mathf.Max(klumpen[k], h * (1 - q) * (1.6f - .6f * (1 - q)));
            }
        }
        double m = 0; foreach (float v in klumpen) m += v; float mitte = (float)(m / klumpen.Length); for (int i = 0; i < klumpen.Length; i++) klumpen[i] -= mitte;
        // Schlaglöcher: rund bis länglich, 50 bis 150 cm, ausgebrochener Rand, der Aushub liegt auf einer Seite
        for (int n = 0; n < 260; n++)
        {
            float r = Mathf.Lerp(.26f, .78f, Z(0, 1) * Z(0, 1)), h = r * Z(.10f, .19f), x = Z(0, TAFEL), y = Z(0, TAFEL), dreh = Z(0, 6.28f), c = Mathf.Cos(dreh), s = Mathf.Sin(dreh), lang = Z(1, 1.7f), p1 = Z(0, 6), p2 = Z(0, 6); int g = Mathf.CeilToInt(r * lang * 1.7f / S) + 1;
            for (int j = -g; j <= g; j++) for (int i = -g; i <= g; i++)
            {
                int px = Mathf.FloorToInt(x) + i, py = Mathf.FloorToInt(y) + j; float dx = (px - x) * S, dy = (py - y) * S, a = (dx * c + dy * s) / lang, e = dy * c - dx * s, w = Mathf.Atan2(e, a), q = Mathf.Sqrt(a * a + e * e) / (r * (1 + .14f * Mathf.Sin(3 * w + p1) + .10f * Mathf.Sin(5 * w + p2))); if (q >= 1.7f) continue;
                int k = (py & MASKE) * TAFEL + (px & MASKE); float v = q < 1 ? -h * (1 - q * q) * (1.35f - .35f * q) : h * .42f * (1 - (q - 1.3f) * (q - 1.3f) / .16f) * (.55f + .45f * Mathf.Cos(w)); if (q >= 1 && v < 0) v = 0;
                loecher[k] = v < 0 ? Mathf.Min(loecher[k], v) : loecher[k] < 0 ? loecher[k] : Mathf.Max(loecher[k], v);
            }
        }
        Null(loecher); Rauschbild(korn, 5, 5, .62f, 31); Rauschbild(wirr, 24, 3, .6f, 57);
        // Buckel aus Wellen, die in die Tafel passen: nahtlos
        var wellen = new (int a, int b, float f, float g)[26]; for (int i = 0; i < wellen.Length; i++) { float len = Z(9, 30), w = Z(0, 6.28f); wellen[i] = (Mathf.RoundToInt(len * Mathf.Cos(w)), Mathf.RoundToInt(len * Mathf.Sin(w)), Z(0, 6.28f), 1 / len); }
        Parallel.For(0, TAFEL, j => { for (int i = 0; i < TAFEL; i++) { float v = 0; foreach (var w in wellen) v += w.g * Mathf.Sin((w.a * i + w.b * j) * (2 * Mathf.PI / TAFEL) + w.f); buckel[j * TAFEL + i] = v * .034f; } });
    }

    static void Null(float[] f) { double m = 0; foreach (float v in f) m += v; float mitte = (float)(m / f.Length); for (int i = 0; i < f.Length; i++) f[i] -= mitte; }
    /// Nahtloses Rauschen um 0, meist zwischen −1 und 1. raster = Flecken je Tafel in der gröbsten Lage
    void Rauschbild(float[] ziel, int raster, int lagen, float weiter, int s0)
    {
        Parallel.For(0, TAFEL, y => { for (int x = 0; x < TAFEL; x++)
        {
            float v = 0, g = 1;
            for (int o = 0; o < lagen; o++, g *= weiter)
            {
                int r = raster << o; float a = x * r / (float)TAFEL, b = y * r / (float)TAFEL; int i = (int)a, j = (int)b; a -= i; b -= j; a = a * a * (3 - 2 * a); b = b * b * (3 - 2 * b);
                float P(int u, int w) => Rausch(u % r * 1.37f + .41f, w % r * 1.61f + .27f, s0 + o) - .5f;
                v += g * ((P(i, j) * (1 - a) + P(i + 1, j) * a) * (1 - b) + (P(i, j + 1) * (1 - a) + P(i + 1, j + 1) * a) * b);
            }
            ziel[y * TAFEL + x] = v;
        } });
        Null(ziel); double q = 0; foreach (float v in ziel) q += v * v; float teiler = .5f / (float)Math.Sqrt(q / ziel.Length); for (int i = 0; i < ziel.Length; i++) ziel[i] = Mathf.Clamp(ziel[i] * teiler, -1.3f, 1.3f);
    }

    // ---------- Eine Kachel ----------
    const int ZELLE = 4, ZELLEN = Relief.PUNKTE / ZELLE;
    /// null = hier liegt keine Fahrbahn. Rechnet nur mit eigenen Feldern, darf also in jedem Thread laufen
    public Relief.Feld Rechne(int kx, int kz)
    {
        if (!kacheln.TryGetValue(Schluessel(kx, kz), out var liste)) return null;
        var laeufe = Laeufe(liste); int L = laeufe.Count;
        const int P = Relief.PUNKTE; const float S = Relief.SCHRITT, RAND = Relief.RAND;
        // 1. Je Durchfahrt der nächste Streckenpunkt zu jeder Zelle von 0,5 m
        float X0 = kx * Relief.KACHEL, Z0 = kz * Relief.KACHEL; var pts = T.pts; var naechster = new int[L * ZELLEN * ZELLEN];
        for (int l = 0; l < L; l++)
        {
            var lauf = laeufe[l]; int alt = 0;
            for (int cz = 0; cz < ZELLEN; cz++) for (int cx = 0; cx < ZELLEN; cx++)
            {
                float x = X0 + (cx + .5f) * ZELLE * S, z = Z0 + (cz + .5f) * ZELLE * S; int best = alt; float d = 1e9f;
                for (int i = 0; i < lauf.Count; i++) { var p = pts[lauf[i]]; float dx = x - p.x, dz = z - p.z, q = dx * dx + dz * dz; if (q < d) { d = q; best = i; } }
                naechster[(l * ZELLEN + cz) * ZELLEN + cx] = lauf[best]; alt = best;
            }
        }
        // 2. Feuchte und trockene Stellen im Großen, auf 2 m gerechnet
        const int G = 9; var fleck = new float[G * G]; for (int j = 0; j < G; j++) for (int i = 0; i < G; i++) { float x = X0 + i * 2, z = Z0 + j * 2; fleck[j * G + i] = (Rausch(x * .055f, z * .055f, 70) - .5f) * 1.5f + (Rausch(x * .19f, z * .19f, 71) - .5f) * .7f; }
        // 3. Punkt für Punkt
        var f = new Relief.Feld { kx = kx, kz = kz }; bool etwas = false; float grundLocker = art.locker, grundNass = art.nass;
        int tx = (kx & 1) * P, tz = (kz & 1) * P; // die Tafel ist zwei Kacheln breit
        for (int j = 0; j < P; j++) for (int i = 0; i < P; i++)
        {
            float x = X0 + i * S, z = Z0 + j * S, sw = 0, sh = 0, sandig = 0, sl = 0, sn = 0, voll = 0, wallSumme = 0, innenMax = 0, lochSumme = 0, eben = 0, brettAuf = 0, wald = 0, stein = 0, tonig = 0, geklopft = 0; int k = (j + tz) * TAFEL + i + tx; float kn = korn[k], wr = wirr[k];
            for (int l = 0; l < L; l++)
            {
                int n = naechster[(l * ZELLEN + j / ZELLE) * ZELLEN + i / ZELLE]; ref readonly var p = ref pts[n]; float dx = x - p.x, dz = z - p.z, laengs = (dx * si[n] + dz * co[n]) / DS;
                var b = bahnen[welche[n]]; float halb = halbe[n], grob = dx * co[n] - dz * si[n]; if (grob > halb + RAND + .5f || grob < -halb - RAND - .5f) continue;
                // Zwischen zwei Streckenpunkten stufenlos
                int s0 = Mathf.FloorToInt(laengs); float t = laengs - s0; int a = n + s0, e = a + 1;
                if (b.rund) { int zahl = b.bis - b.ab; a = b.ab + ((a - b.ab) % zahl + zahl) % zahl; e = a + 1 == b.bis ? b.ab : a + 1; }
                else { if (a < b.ab) { if (laengs < -3) continue; a = e = b.ab; t = 0; } else if (e >= b.bis) { if (a > b.bis + 2) continue; a = e = b.bis - 1; t = 0; } }
                float cq = co[a] * (1 - t) + co[e] * t, sq = si[a] * (1 - t) + si[e] * t, px = pts[a].x * (1 - t) + pts[e].x * t, pz = pts[a].z * (1 - t) + pts[e].z * t;
                if (a > e || a == e) { px = p.x; pz = p.z; cq = co[n]; sq = si[n]; }
                float quer = (x - px) * cq - (z - pz) * sq, m = (quer < 0 ? -quer : quer) - halb; if (m >= RAND) continue;
                float w = m <= 0 ? 1 : 1 - Weich(.2f, RAND, m), rand = m < -1 ? 0 : Weich(-1, .5f, m);
                float h = Quer(quer + wr * .055f, a, e, t, out float grund, out float kamm); // ausgebrochene Kanten
                h -= mulde[a] * Mulde(quer / halb); h -= mittel[a] * (1 - rand);
                float klopf = schaufel[a] <= 0 ? 0 : Weich(.25f, .75f, schaufel[a] + .30f * wr + .18f * kn) * (1 - Weich(-.8f, .1f, m)); // ausgefranst, sonst liegt ein Streifen quer über der Bahn
                if (klopf > .01f) { h += klopf * (1 - grund) * Schaufel(quer, (a + t) * DS, welche[a]); geklopft = Mathf.Max(geklopft, klopf); }
                if (fels != null) { wald += w * nadel[a]; stein += w * fels[a]; tonig += w * lehm[a]; }
                float bw = welle[a];
                if (bw > .001f && m < 0) { float v = zug[a] + t * takt[a] + .45f * quer + 1.5f * kn, sin = Mathf.Sin(v); h += bw * Mathf.Clamp01(.75f + .9f * kn) * (sin + .28f * Mathf.Sin(2 * v + .9f)) * (1 - Weich(.45f, .92f, 1 + m / halb)) * (1 - .35f * grund); }
                // Wall aus loser Erde: zur Bahn hin steil, nach außen flach
                float wh = quer < 0 ? wallL[a] : wallR[a], mitteW = (b.trail ? -.15f : .15f) + kn * (b.trail ? .12f : .42f), u = (m - mitteW) / (m < mitteW ? .75f : 1.5f); float wall = u <= -1 || u >= 1 ? 0 : (1 - u * u) * (1 - u * u);
                wallSumme = Mathf.Max(wallSumme, wall * wh); innenMax = Mathf.Max(innenMax, 1 - Weich(-1.2f, -.1f, m));
                if (brett[a] > 0 && holzBis[a] > holzVon[a])
                {
                    float vorbei = Mathf.Max(holzVon[a] - quer, quer - holzBis[a]);
                    eben = Mathf.Max(eben, Mathf.Lerp(brett[a], brett[e], t) * (1 - Weich(.1f, .9f, vorbei)));
                    brettAuf = Mathf.Max(brettAuf, Mathf.Lerp(holzDa[a], holzDa[e], t) * (1 - Weich(0, .15f, vorbei)));
                }
                sw += w; sh += w * h * (1 - rand * .85f); float blank = (quer - linie[a]) / (b.trail ? .55f : 1.35f); blank = blank * blank; blank = blank < 1 ? (1 - blank) * (1 - blank) : 0;
                // Längs verwischt: Jeder Reifen zieht die Erde ein Stück mit. Aus der Ferne liest man daran die Fahrtrichtung
                float bahnweg = (a + t) * .13f; int reihe = (int)bahnweg, spalte = Mathf.FloorToInt((quer + .10f * wr) * 8) & TAFEL - 1; bahnweg -= reihe;
                float strich = korn[(reihe + 40 & TAFEL - 1) * TAFEL + spalte] * (1 - bahnweg) + korn[(reihe + 41 & TAFEL - 1) * TAFEL + spalte] * bahnweg;
                lochSumme = Mathf.Max(lochSumme, loch[a] * (1 - Weich(-1.3f, -.3f, m)) * (1 - .7f * grund));
                // Neben der Linie bleibt die Erde liegen, die alle zur Seite werfen
                sl += w * (kamm * .36f - grund * .40f + wall * .42f - blank * .30f + .24f * Weich(-.75f * halb, .2f, m + kn * 1.1f) + .20f * strich + 2.2f * bw); sn += w * (grund * art.rillennass - kamm * .14f - wall * .12f + 3 * bw + .05f * strich); // Bremszonen sind aufgerissen: dunkler und feuchter
                voll = Mathf.Max(voll, w); sandig = Mathf.Max(sandig, w * sand[a]);
            }
            if (sw <= 0) continue;
            etwas = true; int c = j * P + i; float teiler = Mathf.Max(1, sw), saum = Mathf.Min(1, voll * 1.6f);
            float locker = Mathf.Clamp01(grundLocker + sandig + sl / teiler + kn * .38f + loecher[k] * lochSumme * 4), g = i / 16f, gj = j / 16f; int gi = (int)g, gk = (int)gj; g -= gi; gj -= gk;
            float fl = (fleck[gk * G + gi] * (1 - g) + fleck[gk * G + gi + 1] * g) * (1 - gj) + (fleck[(gk + 1) * G + gi] * (1 - g) + fleck[(gk + 1) * G + gi + 1] * g) * gj;
            if (fels != null)
            {
                wald /= teiler; stein /= teiler; tonig /= teiler;
                // Geklopfter Lehm ist fest und glatt. Fels hat kaum lose Erde, Humus ist weich
                locker = Mathf.Clamp01(locker + .07f * wald - .14f * stein - .05f * tonig) * (1 - .75f * geklopft);
                lochSumme *= 1 - .85f * geklopft;
            }
            float ruhig = 1 - .8f * geklopft;
            float hoehe = sh / teiler + wallSumme * (1 - innenMax) + (buckel[k] * .55f * ruhig + loecher[k] * lochSumme + wr * .022f * art.loecher * ruhig * (.25f + locker) + klumpen[k] * art.klumpen * locker * locker * 1.9f) * saum;
            // Feucht ist der Rillengrund nur stellenweise: dort, wo ohnehin Wasser steht. Sonst dunkler, matter Lehm
            float pfuetze = Weich(.12f, .42f, fl + .22f * kn);
            f.hoehe[c] = Mathf.Clamp(hoehe * (1 - eben) * (voll < .5f ? voll * 2 : 1), Relief.TIEF, Relief.HOCH);
            f.locker[c] = locker * saum * (1 - eben);
            if (brettAuf > 0) (f.holz ??= new float[P * P])[c] = brettAuf;
            f.nass[c] = Mathf.Clamp01(grundNass + sn / teiler * (sn > 0 ? .30f + .70f * pfuetze : 1) + fl * art.flecken);
            // Feuchte Stellen: im Schatten der Bäume fleckig, am Bach fast überall, die geklopfte Kante wird gewässert. Der Grat ist trocken
            if (fels != null) f.nass[c] = Mathf.Clamp(f.nass[c] + .30f * wald * pfuetze + .05f * wald + .26f * tonig * Mathf.Clamp01(.55f + .55f * wr + .35f * kn) + .07f * geklopft - .12f * stein, 0, .80f);
        }
        if (etwas) Wurzelbuckel(f, X0, Z0);
        return etwas ? f : null;
    }
    /// Zerlegt die Punkte einer Kachel in zusammenhängende Durchfahrten. An der Naht einer Runde gehören Anfang und Ende zusammen
    List<List<int>> Laeufe(List<int> l)
    {
        var o = new List<List<int>>(); List<int> da = null; int vor = -9;
        foreach (int i in l) { if (i != vor + 1 || welche[i] != welche[vor]) o.Add(da = new()); da.Add(i); vor = i; }
        for (int k = 0; k < o.Count; k++)
        {
            var b = bahnen[welche[o[k][0]]]; if (!b.rund || o[k][0] != b.ab) continue;
            int letzter = o.FindIndex(x => x[^1] == b.bis - 1); if (letzter < 0 || letzter == k) continue;
            o[letzter].AddRange(o[k]); o.RemoveAt(k); break;
        }
        return o;
    }
}
