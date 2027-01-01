using System;
using System.Collections.Generic;
using UnityEngine;

// Im namespace Mx: Inselreiche hat eine eigene Klasse Feld, eine globale würde sie dort verdecken
namespace Mx
{
/// Das Fahrerfeld. Rechnung hier (läuft auch ohne Szene), Anzeige in FeldAnzeige.cs, der Kopf jedes Gegners in Rivale.cs.
/// Reihenfolge je 1/60-s-Schritt: erst Fahrwerk des Spielers, dann Feld.Schritt, dann Lage.Von(spieler)
public partial class Feld
{
    /// Können einer Stufe. mut = Anteil des Kurventempos, gas = Vollgas auf Geraden, zoegern = Reaktion am Start (s),
    /// fehler, sturz (je Landung), whip = Häufigkeit, bandVorn/bandHinten = größter Ausgleich für den Abstand zum Spieler
    /// treffer = Anteil eines vollen Treffers, den er in Landungen und Anliegern holt (FahrwerkTreffer.cs)
    /// nachsicht = so viel Tempo nimmt das ganze Feld nach und nach heraus, wenn der Spieler nicht hinterherkommt
    public class Koennen { public float mut, gas, zoegern, fehler, sturz, whip, bandVorn, bandHinten, nachsicht, treffer; }
    public static readonly string[] STUFEN = { "Rookie", "Amateur", "Profi" };
    static readonly Koennen[] KOENNEN =
    {
        new() { mut = .815f, gas = .97f, zoegern = .15f, fehler = 1.5f, sturz = .008f, whip = .5f, bandVorn = .11f, bandHinten = .12f, nachsicht = .55f },
        new() { mut = .90f, gas = .98f, zoegern = .06f, fehler = 1, sturz = .007f, whip = .8f, bandVorn = .11f, bandHinten = .09f, treffer = .25f },
        new() { mut = .945f, gas = 1, zoegern = 0, fehler = .6f, sturz = .004f, whip = 1, bandVorn = .11f, bandHinten = .08f, treffer = .45f },
    };
    public static readonly Charakter[] FAHRER =
    {
        new() { name = "Ricci", nummer = 41, farbe = "#c4161c", akzent = "#f2f2f0", tempo = .026f, whip = .35f, fehler = 1.2f, draengt = 1, linie = 1 },
        new() { name = "Lindqvist", nummer = 5, farbe = "#2f9e3f", akzent = "#f0d020", tempo = .011f, whip = .15f, fehler = .6f, draengt = .3f, linie = -.4f },
        new() { name = "Moreau", nummer = 88, farbe = "#7a35b5", akzent = "#35cfc4", tempo = -.002f, whip = .9f, fehler = 1.1f, draengt = .6f, linie = -1 },
        new() { name = "Kowalski", nummer = 12, farbe = "#ec6410", akzent = "#f4f1ea", tempo = -.015f, whip = .5f, fehler = 1, draengt = .8f, linie = .6f },
        new() { name = "Brandt", nummer = 23, farbe = "#d9dcdf", akzent = "#c4161c", tempo = -.028f, whip = .3f, fehler = .9f, draengt = .2f, linie = 0 },
    };
    /// Je flüssiger die Strecke, desto weniger Zeit verliert ein Mensch, und desto flotter fahren dort die Gegner (mit mxtest abgestimmt)
    static float Zuschlag(string strecke) => strecke switch { "heide" => .008f, "grube" => .010f, _ => .020f };
    internal readonly float zuschlag;
    /// Startplätze neben dem Spieler, der in der Mitte steht
    static readonly float[] PLAETZE = { -1.6f, 1.6f, -3.2f, 3.2f, 4.1f };

    public readonly List<Rivale> alle = new();
    /// Rennlänge. 0 = endlos, sonst setzt das Feld imZiel und zielzeit selbst
    public int runden;
    /// Der Spieler berührt einen Gegner: wer, und wie stark (0 … 1). Für Klang, Kamera und Gamepad
    public Action<Rivale, float> Beruehrung;
    /// Zeit des Spielers im Ziel, 0 = fährt noch
    public float SpielerZeit { get; private set; }

    internal const float SCHUTZ = 2;
    internal struct Mitfahrer { public Fahrwerk b; public Rivale r; public float quer, tempo; public bool liegt, weg; }
    internal readonly Mitfahrer[] mit; internal readonly int zahl; internal readonly Fahrwerk spieler; internal readonly Koennen Stufe;
    readonly Strecke T; int rennen, spielerResets; float spielerSchutz;
    /// So viele Kontakte und Stürze durch Kontakt gab es (für den Fahrtest)
    public int kontakte, kontaktStuerze;

    public Feld(Strecke T, MotorradWerte w, Fahrwerk spieler, int anzahl, int stufe, int runden = 0)
    {
        this.T = T; zuschlag = Zuschlag(T.id); this.spieler = spieler; this.runden = runden; Stufe = KOENNEN[Mathf.Clamp(stufe, 0, 2)]; anzahl = Mathf.Clamp(anzahl, 0, FAHRER.Length); float frei = Baumfrei();
        for (int i = 0; i < anzahl; i++) alle.Add(new Rivale(this, FAHRER[i], i, new Fahrwerk(T, w) { baeume = spieler.baeume, baumFrei = frei, relief = spieler.relief }));
        mit = new Mitfahrer[anzahl + 1]; zahl = anzahl + 1; Neustart();
    }
    /// Kleinster Abstand eines Hindernisses zur Streckenmitte: Näher dran muss kein Gegner nach Bäumen suchen
    float Baumfrei() { float m = 99; foreach (var b in spieler.baeume) m = Mathf.Min(m, T.lat[T.Zelle(b.x, b.z)] - b.w); return Mathf.Max(0, m - 1.5f); }
    public static Color Farbe(string h) { float K(int i) => Convert.ToInt32(h.Substring(i, 2), 16) / 255f; return new Color(K(1), K(3), K(5)); }

    /// Alle zurück ans Startgatter (den Spieler setzt Fahrwerk.Neustart zurück)
    public void Neustart()
    {
        rennen++; SpielerZeit = spielerSchutz = nachsicht = 0; spielerResets = spieler.resets; kontakte = kontaktStuerze = 0; for (int i = 0; i < alle.Count; i++) { alle[i].Aufstellen(PLAETZE[i], rennen * 101 + i * 7 + 3); Merke(alle[i], true); } Sammle();
    }
    /// Anzeige: Lage vor und nach dem Schritt festhalten (FeldAnzeige.cs, fehlt im Rechentest)
    partial void Merke(Rivale r, bool neu);

    /// 0 = das Feld fährt, was es kann … 1 = volle Nachsicht. Wächst in 20 s, solange der Beste davonzieht, und schwindet, sobald der Spieler führt
    internal float nachsicht;
    void Nachsicht()
    {
        if (Stufe.nachsicht <= 0 || SpielerZeit > 0) return;
        float vorn = -999;
        foreach (var r in alle) if (!r.raus) vorn = Mathf.Max(vorn, r.b.prog - spieler.prog);
        float wohin = vorn > 30 ? 1 / 20f : vorn < -15 ? -1 / 20f : 0;
        nachsicht = Mathf.Clamp01(nachsicht + wohin * Fahrwerk.DT);
    }

    /// Tempo über Grund. Fahrwerk.tempo bleibt im Flug auf dem Wert vom Absprung stehen
    static float Fahrt(Fahrwerk b) => Mathf.Sqrt(b.vx * b.vx + b.vz * b.vz);
    void Sammle()
    {
        // Wer liegt oder gerade erst wieder aufgestiegen ist, wird umfahren und kann nicht gerammt werden
        spielerSchutz -= Fahrwerk.DT; if (spieler.sturz > 0 || spieler.resets != spielerResets) spielerSchutz = SCHUTZ; spielerResets = spieler.resets;
        mit[0] = new Mitfahrer { b = spieler, quer = Rivale.Quer(spieler), tempo = Fahrt(spieler), liegt = spielerSchutz > 0 };
        for (int i = 0; i < alle.Count; i++) { var r = alle[i]; mit[i + 1] = new Mitfahrer { b = r.b, r = r, quer = r.quer, tempo = Fahrt(r.b), liegt = r.schutz > 0, weg = r.weg }; }
    }

    /// Vor dem Start je 1/60 s, darf entfallen: Die Gegner spielen am Gatter mit dem Gas
    public void Warten() { warte += Fahrwerk.DT; foreach (var r in alle) { r.b.drehzahl = .24f + .30f * Mathf.Max(0, Mathf.Sin(warte * 5.2f + r.nummer) * Mathf.Sin(warte * 1.7f + r.nummer * 3)); Merke(r, false); } }
    float warte;

    /// Ein Schritt von 1/60 s, nur nach dem Start
    public void Schritt()
    {
        Sammle(); Nachsicht(); foreach (var r in alle) r.Schritt();
        for (int i = 0; i < zahl; i++) for (int j = i + 1; j < zahl; j++) Beruehre(i, j);
        if (runden > 0) Ziel(); foreach (var r in alle) if (!r.weg) Merke(r, false);
    }
    void Ziel()
    {
        float ziel = T.Start + runden * T.L; if (SpielerZeit <= 0 && spieler.prog >= ziel) SpielerZeit = spieler.gesamt;
        foreach (var r in alle) if (!r.imZiel && !r.raus && r.b.prog >= ziel) { r.imZiel = true; r.zielzeit = r.b.gesamt; }
    }

    const float LANG = 2.0f, SCHMAL = .80f, HOCH = 1.1f; // Umriss eines Motorrads mit Fahrer: so nah dürfen sich zwei kommen
    /// Kontakt zweier Fahrer. Seitlich schiebt man sich weg, beim Auffahren verliert der Hintere Tempo. Wer drüber fliegt, trifft nicht
    void Beruehre(int i, int j)
    {
        Fahrwerk a = mit[i].b, c = mit[j].b; float dx = c.x - a.x, dz = c.z - a.z; if (dx * dx + dz * dz > 9 || Mathf.Abs(c.y - a.y) > HOCH || mit[i].liegt || mit[j].liegt || a.sturz > 0 || c.sturz > 0 || mit[i].weg || mit[j].weg) return;
        float yaw = a.hd, si = Mathf.Sin(yaw), co = Mathf.Cos(yaw), laengs = dx * si + dz * co, seit = dx * co - dz * si, uL = LANG - Mathf.Abs(laengs), uS = SCHMAL - Mathf.Abs(seit);
        if (i == 0 && uS <= 0 && Mathf.Abs(laengs) < 1.2f && uS > -.9f && a.tempo > 10 && Mathf.Abs(Fahrt(a) - Fahrt(c)) > 3.5f) a.Knapp(1 + uS * .7f); /* Lenker an Lenker vorbei */
        if (uL <= 0 || uS <= 0) return;
        float s = seit >= 0 ? 1 : -1, stoss; bool spielerSchuld = false, neu = (mit[i].r?.beruehrt ?? 0) <= 0 && mit[j].r.beruehrt <= 0;
        if (uL < uS * 1.3f)
        {   // Auffahren: Der Hintere wird langsamer, der Vordere bekommt einen Schubs
            var hinten = laengs > 0 ? a : c; var vorn = laengs > 0 ? c : a; float rel = Mathf.Max(0, Fahrt(hinten) - Fahrt(vorn)); stoss = rel; spielerSchuld = hinten == spieler; hinten.Ruecke(0, -Mathf.Min(uL, .06f));
            if (rel > .1f) { hinten.Anstoss(0, -rel * .7f - .1f); vorn.Anstoss(0, rel * .25f); }
            if (neu) { a.Anstoss(-s * .35f, 0); c.Anstoss(s * .35f, 0); }
        }
        else
        {   // Lenker an Lenker
            float zu = Mathf.Max(0, -s * ((c.vx - a.vx) * co - (c.vz - a.vz) * si)), weg = Mathf.Min(uS, .05f) * .5f; stoss = zu; a.Ruecke(-s * weg, 0); c.Ruecke(s * weg, 0);
            float druck = Mathf.Min(1.6f, zu * .55f + (neu ? .3f : 0) + uS * .25f); a.Anstoss(-s * druck, 0); c.Anstoss(s * druck, 0);
        }
        if (neu) { kontakte++; if (i == 0) Beruehrung?.Invoke(mit[j].r, Mathf.Clamp01(.15f + stoss / 8)); if (stoss > 9) { if (i > 0) Umwerfen(i, 3); else if (spielerSchuld && stoss > 17) Umwerfen(0, 1); Umwerfen(j, 3); } }
        if (mit[i].r != null) mit[i].r.beruehrt = .3f; mit[j].r.beruehrt = .3f;
    }
    /// Nur richtig harte Treffer werfen um, Gegner jedes dritte Mal. Den Spieler nur, wenn er selbst mit über 60 km/h Unterschied hinten auffährt
    void Umwerfen(int i, int jedes) { if ((i * 37 + kontakte) % jedes != 0) return; kontaktStuerze++; mit[i].b.Stuerzen("schief"); }

    /// 1 = vorn. Im Ziel zählt die Zeit, sonst der Weg
    public int Platz { get { int p = 1; foreach (var r in alle) if (!r.raus && (SpielerZeit > 0 ? r.imZiel && r.zielzeit < SpielerZeit : r.imZiel || r.b.prog > spieler.prog)) p++; return p; } }
    /// Gegner scheidet aus, fährt an den Rand und verschwindet nach 6 Sekunden
    public void Raus(Rivale r) { if (r != null) r.raus = true; }
}
}
