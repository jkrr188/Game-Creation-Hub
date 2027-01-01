using System;
using Mx;
using UnityEngine;

/// Was die Fahrer eines Felds unterscheidet
public class Charakter
{
    public string name; public int nummer; public string farbe, akzent;
    /// farbe = Trikot, Helm, Plastik · akzent = Streifen, Gurte, Helmschirm (Texturen: unity/werkzeuge/motocross-gegner.py)
    /// tempo = Zuschlag auf das Kurventempo der Stufe · whip = Anteil der Sprünge mit Whip · fehler = wie oft er patzt (1 = normal)
    public float tempo, whip, fehler;
    /// draengt = sucht früher die Lücke · linie = fährt Kurven innen (+1) oder außen (−1)
    public float draengt, linie;
}

/// Ein Gegner: echtes Fahrwerk und ein eigener Kopf. Er fährt eine eigene Spur, überholt, patzt manchmal und steht nach Stürzen wieder auf.
/// Rechnet ohne Szene und legt je Schritt keinen Speicher an
public partial class Rivale
{
    public string name; public int nummer; public Color farbe;
    public Fahrwerk b;
    /// raus = ausgeschieden (K.-o.-Rennen), imZiel = hat alle Runden gefahren, zielzeit = Sekunden seit dem Start
    public bool raus, imZiel;
    public float zielzeit;
    /// weg = ausgeschieden und schon von der Strecke verschwunden
    public bool weg;
    /// Meter neben der Mitte (+ = rechts), jeden Schritt neu
    public float quer;
    /// stärkster Aufprall seit dem letzten Bild (m/s), für den Staub
    public float landung;

    public const float BREIT = 1.9f, RAND = 1.25f; // seitlicher Abstand beim Überholen · so weit bleibt er vom Bahnrand weg
    readonly Feld feld; readonly Charakter art; readonly int platz; System.Random zufall;
    float mut, reaktion, spur, grund, phase, patzer, patzerDauer, patzerArt, bandGlatt = 1;
    float ausweichen, ausweichZeit, luft, whipSeite, whipStaerke, whipDauer, rausZeit, klemmt; bool gefundenVorn, warLuft, gestuerzt;
    internal float beruehrt, schutz; // Sperrzeit, damit ein Kontakt nur einmal zählt

    public Rivale(Feld f, Charakter c, int platz, Fahrwerk fahrwerk)
    {
        feld = f; art = c; this.platz = platz; b = fahrwerk; name = c.name; nummer = c.nummer; farbe = Feld.Farbe(c.farbe);
        b.aufstehen = b.leise = true; b.sturzDauer = 2.4f;
    }

    float Z(float a, float c) => a + (c - a) * (float)zufall.NextDouble();
    static float Dreh(float a) => Mathf.Atan2(Mathf.Sin(a), Mathf.Cos(a));

    public void Aufstellen(float startplatz, int saat)
    {
        zufall = new System.Random(saat); var s = feld.Stufe;
        mut = s.mut + feld.zuschlag + art.tempo + Z(-.008f, .008f); reaktion = Z(.01f, .16f) + s.zoegern; grund = Mathf.Clamp(startplatz * .72f, -3.4f, 3.4f); phase = Z(0, 6.3f);
        raus = imZiel = weg = warLuft = gestuerzt = false; zielzeit = luft = rausZeit = patzerDauer = ausweichen = ausweichZeit = beruehrt = schutz = landung = klemmt = 0; bandGlatt = 1; patzer = Z(9, 26);
        b.treffer = s.treffer; b.Aufstellen(startplatz); spur = quer = startplatz;
    }

    /// Seitlicher Abstand zur Streckenmitte
    public static float Quer(Fahrwerk b) { int i = b.T.nah[b.T.Zelle(b.x, b.z)]; if (i < 0) return 0; var p = b.T.pts[i]; return (b.x - p.x) * Mathf.Cos(p.yaw) - (b.z - p.z) * Mathf.Sin(p.yaw); }

    public void Schritt()
    {
        if (weg) return; beruehrt -= Fahrwerk.DT;
        if (raus && (rausZeit += Fahrwerk.DT) > 6) { weg = true; return; }
        b.Schritt(Denk()); landung = Mathf.Max(landung, b.aufprall); quer = Quer(b); schutz = b.sturz > 0 ? Feld.SCHUTZ : schutz - Fahrwerk.DT;
    }

    bool versperrt; // direkt davor steht jemand
    Steuer Denk()
    {
        const float DT = Fahrwerk.DT; var T = b.T; var e = new Steuer { pad = true };
        if (reaktion > 0) { reaktion -= DT; return e; }
        if (b.sturz > 0) { warLuft = false; ausweichZeit = 0; spur = Mathf.Clamp(quer, -3, 3); return e; }
        if (!b.boden) return Fliegen(e);
        if (warLuft) { warLuft = false; if (Landung()) return e; }

        // Rampe oder kurz davor: Spur halten, Vollgas. Die Sprünge sind auf Vollgas abgestimmt
        bool rampe = false, sprung = false; foreach (var f in T.teile) if (f.max > 0) { if (b.s > f.s - 9 && b.s < f.s + f.rampe + 1) rampe = true; if (b.s > f.s - 32 && b.s < f.s + f.rampe + 1) sprung = true; }
        int i = Mathf.Max(0, T.nah[T.Zelle(b.x, b.z)]); float k = T.pts[T.Index(b.s + b.tempo * .4f)].k, kurve = Mathf.Clamp(k * 30, -1, 1);

        Patzen(sprung);
        float bremse = 99, wunsch = Linie(kurve); if (!raus) wunsch = Verkehr(wunsch, kurve, ref bremse);
        float halb = T.Halb(b.s), rand = halb - RAND; if (raus) wunsch = (quer < 0 ? -1 : 1) * (halb - .3f); else wunsch = Mathf.Clamp(wunsch, -rand, rand);
        if (!rampe || klemmt > 1) spur = Mathf.MoveTowards(spur, wunsch, DT * (1.8f + art.draengt * 1.4f) * Mathf.Clamp(b.tempo / 12, klemmt > 1 ? .5f : 0, 1)); b.spur = spur;
        // Hinter einem Stehenden eingeklemmt: Lenken geht im Stand nicht, also mit den Füßen zur Seite schieben, bis die Spur frei ist
        klemmt = b.tempo < 1.5f && (gefundenVorn || versperrt) ? klemmt + DT : 0;
        if (klemmt > 1 && Mathf.Abs(spur - quer) > .1f) b.Ruecke(Mathf.Sign(spur - quer) * .9f * DT, 0);

        // Lenken: auf einen Punkt voraus in der eigenen Spur
        var p = T.pts[T.Index(b.s + 7.5f + b.tempo * .25f)]; float px = p.x + Mathf.Cos(p.yaw) * spur, pz = p.z - Mathf.Sin(p.yaw) * spur;
        e.lenken = Mathf.Clamp(Dreh(Mathf.Atan2(px - b.x, pz - b.z) - b.yaw) * 2.2f, -1, 1);

        // Tempo: Bremsprofil der Kurven mal Können, dazu ein kleiner Ausgleich für den Abstand zum Spieler
        bandGlatt += (Band() - bandGlatt) * DT * .5f; float ziel = T.ecken[i] * mut * bandGlatt; if (patzerDauer > 0 && patzerArt < .5f) ziel *= .82f;
        float ruhig = feld.nachsicht * feld.Stufe.nachsicht; if (ruhig > 0 && !sprung) ziel = Mathf.Min(ziel * (1 - ruhig * .6f), b.B.spitze * .92f * (1 - ruhig)); // Anfänger bleiben dran, vor Sprüngen fährt trotzdem jeder voll
        if (imZiel) ziel = Mathf.Min(ziel, sprung ? 24 : 15); if (raus) ziel = 6; ziel = Mathf.Min(ziel, bremse);
        float zu = b.tempo - ziel; e.gas = rampe && !raus ? 1 : zu > .8f ? -Mathf.Clamp(zu * .35f, .25f, 1) : zu > 0 ? .3f : 1;
        if (e.gas > .9f && !sprung) e.gas = Mathf.Lerp(feld.Stufe.gas, 1, Mathf.Clamp01((bandGlatt - 1) * 25));
        return e;
    }

    /// Eigene Linie: Grundspur, die langsam wandert, Kurven innen oder außen. Patzer tragen ihn weit nach außen
    float Linie(float kurve)
    {
        float w = grund + Mathf.Sin(b.prog * .009f + phase) * .9f + art.linie * kurve * 1.3f; if (patzerDauer > 0 && patzerArt >= .5f) w -= kurve * 4; if (imZiel) w = (quer < 0 ? -1 : 1) * (b.T.Halb(b.s) - 1.7f); return w;
    }

    void Patzen(bool sprung)
    {
        if (patzerDauer > 0) { patzerDauer -= Fahrwerk.DT; return; }
        if (sprung || imZiel || (patzer -= Fahrwerk.DT * art.fehler * feld.Stufe.fehler) > 0) return;
        patzer = Z(12, 34); patzerDauer = Z(.6f, 1.3f); patzerArt = Z(0, 1);
    }

    /// Unauffällig zusammenhalten: Wer weit vorn ist, fährt Kurven einen Hauch langsamer, wer zurückliegt, etwas schneller
    float Band()
    {
        var s = feld.Stufe; float vor = b.prog - feld.spieler.prog; if (imZiel || feld.SpielerZeit > 0) return 1;
        return vor > 0 ? 1 - Mathf.Clamp01((vor - 8) / 90) * s.bandVorn : 1 + Mathf.Clamp01((-vor - 8) / 90) * s.bandHinten;
    }

    /// Andere Fahrer: vorbeifahren, wenn es geht, sonst dahinter bleiben. Gibt die Wunschspur zurück
    float Verkehr(float wunsch, float kurve, ref float bremse)
    {
        ausweichZeit -= Fahrwerk.DT; float naechster = 99, neben = 0; versperrt = false; Feld.Mitfahrer ziel = default; bool gefunden = false;
        for (int n = 0; n < feld.zahl; n++)
        {
            var o = feld.mit[n]; if (o.b == b || o.weg) continue; float ds = Vor(o), dq = quer - o.quer, a = Mathf.Abs(dq);
            // nebeneinander: Platz lassen
            if (Mathf.Abs(ds) < 2.6f && a < 1.5f && !o.liegt) neben += (dq >= 0 ? 1 : -1) * (1.7f - a) * (ds >= 0 ? 1 : .5f);
            if (ds < .5f || o.b.boden == false && !o.liegt) continue;
            if (ds < 3 && a < 1.2f && o.tempo < 1.5f) versperrt = true;
            float rel = b.tempo - o.tempo, weit = 6 + art.draengt * 5 + Mathf.Max(0, rel) * 1.6f; if (o.liegt) weit = 34;
            if (ds < weit && ds < naechster && Mathf.Abs(spur - o.quer) < BREIT - .3f && (rel > .2f || ds < 6 || o.liegt)) { naechster = ds; ziel = o; gefunden = true; }
            // gleiche Spur und zu schnell: bremsen, statt hineinzufahren
            if (a < 1.0f && rel > 0 && !o.liegt) { float platz = ds - 2.4f; if (rel * rel / 19 + rel * .12f > platz) bremse = Mathf.Min(bremse, o.tempo + Mathf.Max(0, platz) * 1.5f - .2f); }
        }
        gefundenVorn = gefunden || bremse < 1.5f; if (gefunden) { ausweichen = Luecke(ziel, kurve); ausweichZeit = .7f; } if (ausweichZeit > 0) wunsch = ausweichen; return wunsch + neben;
    }
    float Vor(Feld.Mitfahrer o) { float ds = o.b.s - b.s, L = b.T.L; return ds - Mathf.Round(ds / L) * L; }

    /// Links oder rechts vorbei? Kurzer Weg, freie Spur und die Innenseite der nächsten Kurve zählen
    float Luecke(Feld.Mitfahrer o, float kurve)
    {
        float rand = b.T.Halb(b.s) - RAND, beste = spur, preis = 1e9f;
        for (int seite = -1; seite <= 1; seite += 2)
        {
            float q = o.quer + seite * BREIT, c = Mathf.Abs(q - quer) - seite * kurve * .8f; if (Mathf.Abs(q) > rand) c += 3 + (Mathf.Abs(q) - rand) * 4;
            for (int n = 0; n < feld.zahl; n++) { var x = feld.mit[n]; if (x.b == b || x.b == o.b || x.weg) continue; float ds = Vor(x); if (ds > -3 && ds < 9 && Mathf.Abs(x.quer - q) < 1.4f) c += 4; }
            if (ausweichZeit > 0 && Mathf.Abs(q - ausweichen) < 1) c -= 1; // nicht hin und her
            if (c < preis) { preis = c; beste = q; }
        }
        return Mathf.Clamp(beste, -rand, rand);
    }

    Steuer Fliegen(Steuer e)
    {
        if (!warLuft)
        {
            warLuft = true; luft = 0; whipSeite = 0; bool gross = false; foreach (var f in b.T.teile) if (f.max > 0 && b.s > f.s && b.s < f.s + f.rampe + 4) gross = true;
            if (gross && !raus && zufall.NextDouble() < art.whip * feld.Stufe.whip) { whipSeite = zufall.NextDouble() < .5 ? -1 : 1; whipStaerke = Z(.45f, 1); whipDauer = Z(.35f, .85f); }
        }
        luft += Fahrwerk.DT; e.gas = .5f; if (luft < whipDauer) e.lenken = whipSeite * whipStaerke; return e;
    }

    /// Nach langen Sprüngen geht selten etwas schief, höchstens einmal je Rennen. true = gestürzt
    bool Landung()
    {
        float weite = luft; luft = 0; if (weite < .8f || imZiel || raus || gestuerzt) return false;
        if (zufall.NextDouble() > feld.Stufe.sturz * art.fehler * (whipSeite != 0 ? 1.6f : 1)) return false; gestuerzt = true; b.Stuerzen("schief"); return true;
    }
}
