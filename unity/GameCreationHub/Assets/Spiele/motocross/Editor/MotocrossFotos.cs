using System;
using System.Linq;
using UnityEngine;

/// Kamerapunkte für die Prüfbilder. Immer dieselben Stellen, damit Vorher und Nachher vergleichbar sind.
/// Der Hub fotografiert nur die ersten sechs: Die liegen in Fahrerhöhe (1,3 bis 2 m) oder tief hinter dem Motorrad
public static class MotocrossFotos
{
    const float AUGE = 1.6f;   // Augenhöhe im Sattel
    const float TIEF = 1.05f;  // knapp über dem Hinterrad
    const float WEIT = 62;     // Blickwinkel in Grad

    public delegate void Punkt(string titel, Vector3 von, Vector3 auf, float winkel);

    /// Ort neben der Mittellinie, hoch = Meter über dem Boden
    static Vector3 Ort(Strecke T, float s, float quer, float hoch)
    {
        var p = T.Ort(T.frei ? s : Mathf.Repeat(s, T.L), quer, out _);
        return new(p.x, T.Sicht(p.x, p.z) + hoch, p.z);
    }

    // ---------- Rennstrecken ----------
    public static void Rennen(Strecke T, Bewuchs plan, Punkt P)
    {
        Vector3 O(float s, float quer, float hoch) => Ort(T, s, quer, hoch);
        bool heide = T.id == "heide";
        int innen = T.vorlage.lagerSeite;
        Hindernis tisch = T.Rolle("tisch"), gross = T.Rolle(heide ? "wald" : "gross"), wellen = T.Rolle("wellen"), klippe = T.Rolle("klippe");

        P("Start", O(T.Start - 4.6f, .9f, TIEF), O(T.Start + 16, -.3f, 1.5f), WEIT);
        P("Sprung", O(tisch.s - 9, .8f, AUGE), O(tisch.s + tisch.rampe + 6, 0, 1.2f), WEIT);
        P(heide ? "Waldschneise" : gross.name, O(gross.s - 14, 2.4f, 1.7f), O(gross.s + 40, -1.5f, 3), 60);
        P(wellen.name, O(wellen.s - 5, -1, 1.4f), O(wellen.s + 22, .5f, .5f), WEIT);
        var (kurve, seite) = Engste(T);
        P("Anlieger", O(kurve - 10, -seite * 1.2f, AUGE), O(kurve + 5, 0, .6f), 68);
        P(klippe.name, O(klippe.s - 10, -1.2f, AUGE), O(klippe.s + klippe.rampe + 8, 0, 1.5f), WEIT);

        P("Fahrerlager", O(T.Start - 20, -innen * 2, 1.9f), O(T.Start + 18, innen * 12, 1.8f), WEIT);
        P("Überblick", Sichtfeld.Ausweichen(T, plan, O(T.Start + 60, -innen * 14, 26), O(tisch.s, 0, 0)), O(tisch.s, 0, 0), WEIT);
        foreach (var b in plan.stuecke.Where(b => b.nr == 0 && b.was is Kulissenplan.Ding.Brecher or Kulissenplan.Ding.Huette))
        {
            bool brecher = b.was == Kulissenplan.Ding.Brecher;
            float w = b.yaw * Mathf.Deg2Rad + .55f, weit = brecher ? 34 : 13;
            Vector3 von = new(b.ort.x + Mathf.Sin(w) * weit, 0, b.ort.z + Mathf.Cos(w) * weit);
            von.y = T.Sicht(von.x, von.z) + 2;
            var ziel = b.ort + Vector3.up * 2.4f;
            P(brecher ? "Brecheranlage" : "Hütte", Sichtfeld.Ausweichen(T, plan, von, ziel), ziel, 58);
        }
    }
    /// Anfang der engsten Kurve mit Anlieger und die Seite, zu der sie dreht
    static (float s, int seite) Engste(Strecke T)
    {
        float k = 0, s = 0;
        for (int i = 0; i < T.N; i++) if (T.neigAnteil[i] > .7f && Mathf.Abs(T.pts[i].k) > Mathf.Abs(k) + .002f) { k = T.pts[i].k; s = T.pts[i].s; }
        return (s, k > 0 ? 1 : -1);
    }

    // ---------- Freeride-Park ----------
    public static void Park(Strecke T, Punkt P, Action<Punkt> bikes)
    {
        Vector3 O(float s, float quer, float hoch) => Ort(T, s, quer, hoch);
        Vector3 Boden(float x, float z, float hoch) => new(x, T.Sicht(x, z) + hoch, z);
        Linie L(string n) => Array.Find(T.linien, l => l.name == n);
        float Von(Linie l) => l.ab * Strecke.DS;
        float Bis(Linie l) => (l.bis - 1) * Strecke.DS;
        Hindernis Sprung(string linie)
        {
            var l = L(linie);
            return T.teile.Where(f => f.art == "sprung" && f.s >= Von(l) && f.s < Bis(l)).OrderByDescending(f => f.h).FirstOrDefault() ?? T.teile.Find(f => f.art == "sprung");
        }
        // Auf einem Trail vor seinem typischen Hindernis, in Augenhöhe und mit Blick die Spur entlang
        void Trail(string name, string art, string titel = null)
        {
            if (L(name) is not { } l) return;
            var da = T.teile.Where(f => f.s >= Von(l) + 40 && f.ende < Bis(l) - 30).ToArray();
            var h = da.FirstOrDefault(f => f.art == art) ?? da.FirstOrDefault(f => f.art is "stamm" or "steine" or "wurzeln");
            float s0 = h?.s ?? (Von(l) + Bis(l)) / 2;
            P(titel ?? name, O(s0 - 4.5f, .35f, 1.65f), O(s0 + 8, 0, .35f), 64);
        }

        Trail("Wurzelgasse", "wurzeln");
        Trail("Steinbach", "steine");
        foreach (var e in Mx.ParkEvents.Alle)
        {
            if (e.art != Mx.ParkArt.Enduro || Mx.ParkEvents.LinieVon(T, e) is not { } bahn) continue;
            float tor = Mx.ParkEvents.TorS(T, e);
            P("Event-Tor", O(Mathf.Max(Von(bahn), tor - 11), -.8f, 1.9f), O(tor, 0, 2.7f), WEIT);
            break;
        }
        var g = Sprung("Talschuss");
        P("Großer Sprung", O(g.s - 12, 1, AUGE), O(g.s + g.rampe + 10, 0, 1.5f), WEIT);
        // Das Tor am Whip-Event und ein Kontrollpunkt der Zeitjagd
        foreach (var e in Mx.ParkEvents.Alle)
        {
            if (Mx.ParkEvents.LinieVon(T, e) == null) continue;
            float tor = Mx.ParkEvents.TorS(T, e);
            if (e.art == Mx.ParkArt.Whip) P("Whip-Tor", O(tor - 12, -1, 1.9f), O(tor + 6, 0, 2.6f), WEIT);
            var weg = Mx.ParkEvents.Weg(T, e, out var kontrollen);
            if (kontrollen.Length > 0) P("Kontrollpunkt", O(T.pts[weg[kontrollen[0]]].s - 11, -.5f, 1.9f), O(T.pts[weg[kontrollen[0]]].s, 0, 2.4f), WEIT);
        }
        P("Gipfel", O(T.Start - 4.6f, -1, 1.8f), Boden(8, 110, 2), 66);
        if (L("Steinbruch") is { } mulde) P("Quarterpipe-Mulde", O(Von(mulde) + 28, 0, 1.9f), Boden(-121, -310, 1), 68);

        Trail("Holzweg", "stamm");
        Trail("Felsband", "stufen");
        Trail("Fuchsbau", "schraeg");
        Trail("Steinbach", "knueppel", "Knüppeldamm");
        // Startplatz von schräg oben, der neue Nordhang mit Brettern und eine Holzwand in der Kurve
        P("Startplatz", Sichtfeld.Ausweichen(T, Bewuchs.Von(T), Boden(-45, 396, 6), Boden(-22, 362, 1)), Boden(-22, 362, 1), 62);
        var brett = Sprung("Nordhang");
        P("Holzsprung", O(brett.s - 8, .8f, 1.8f), O(brett.s + brett.rampe + 6, 0, .9f), 62);
        if (T.teile.Find(f => f.art == "wand" && f.name.StartsWith("Nordhang")) is { } wand) P("Holzwand", O(wand.s - 6, wand.seite * .8f, 1.8f), O(wand.s + 10, -wand.seite * 2, .9f), 66);
        bikes(P);
        var s = L("Schlange");
        int k = s.ab;
        for (int i = s.ab + 60; i < s.bis - 60; i++) if (Mathf.Abs(T.pts[i].k) > .02f) { k = i; break; }
        P("Anlieger", O(k * Strecke.DS - 9, Mathf.Sign(T.pts[k].k) * 1.5f, 1.9f), O(k * Strecke.DS + 22, 0, .8f), 64);

        // Dort, wo ein Naturpfad am tiefsten im Wald steckt
        var plan = Bewuchs.Von(T);
        float dicht = -1, wo = 0;
        foreach (var l in T.linien) if (l.stil == 'N') for (int i = l.ab + 30; i < l.bis - 80; i += 6)
        {
            float w = 0;
            for (int j = 0; j <= 60; j += 12) for (int q = -1; q <= 1; q += 2)
            {
                var p = T.Ort((i + j) * Strecke.DS, q * 13, out _);
                w += plan.Wald(p.x, p.z);
            }
            if (w > dicht) { dicht = w; wo = i * Strecke.DS; }
        }
        P("Waldpfad", O(wo, 0, 1.9f), O(wo + 24, 0, .9f), WEIT);
        var wiese = Sprung("Sprungwiese");
        P("Sprungwiese", O(wiese.s - 24, -1, 1.9f), O(wiese.s + 40, 1, 1), 64);
        P("Überblick", Sichtfeld.Ausweichen(T, plan, Boden(30, -330, 46), Boden(10, 60, 4)), Boden(10, 60, 4), 58);
    }
}
