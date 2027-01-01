using System;
using Mx;
using UnityEngine;

/// Belohnung und Nervenkitzel: verbindet gelungene Momente aus dem Fahrwerk mit Flow, Kette, Anzeige, Publikum und Spielstand.
/// Aufgerufen aus MotocrossEvents.cs. Der Rechentest übersetzt diese Datei nicht mit, die Regeln selbst (Flow, Kette, Absprunggefuehl, Zwischenzeiten, Zweikampf) schon
public partial class Motocross
{
    /// So viel lauter werden Wald, Tribüne und Menge bei vollem Flow
    const float KULISSE = .45f;
    /// Der Hinweis zum Abdrücken kommt so viele Meter vor der Rampe
    const float HINWEIS = 45;

    /// Nur im Park
    Kette kette;
    Absprunggefuehl gefuehl;
    Zwischenzeiten zwischen;
    Rennen verbunden;
    float publikum, medailleEben;
    bool Spieler => bot == null && !probe;
    string ZwischenSchluessel => "mx3-zwischen-" + T.id;
    /// Duckt sich der Fahrer so tief, dass er sich abdrücken kann? Dieselbe Grenze wie im Fahrwerk
    bool Tief => ein.vorn || ein.sim && ein.gewicht < -.6f;

    void GefuehlAn()
    {
        gefuehl = new Absprunggefuehl { Urteil = BeiAbdruck };
        b.Moment += BeiMoment;
        b.Absprung += () => gefuehl.Absprung(Tief, b.vy);
        if (T.frei)
        {
            kette = new Kette(T, b)
            {
                Bestwert = stand.BesteKette,
                Melde = (wo, wert) => bot == null && stand.MeldeKette(wo, wert),
                AmEnde = BeiLinienende, Verloren = w => anzeige?.KetteWeg(w),
                Vorbei = (w, neu) => { if (neu && w >= 1000) anzeige?.Sag("Längste Kette", Wertung.Tausender(w) + " Punkte im Park", 2.4f, Zeichen.GELB); },
            };
            b.Sturz += _ => kette.Sturz();
            b.Schlag += (art, stark) => { if (art == "stamm" && stark < .6f) kette.Gelungen(art, 1 - stark); }; // leicht darüber statt dagegen
            b.Landung += s => kette.Landung(s, rennen?.flow.WhipGrad ?? 0); // nach BeiLandung, der Flow kennt den Whip dann schon
            return;
        }
        zwischen = new Zwischenzeiten { Stelle = d => anzeige?.Zwischen(d) };
        if (!probe) zwischen.Lies(PlayerPrefs.GetString(ZwischenSchluessel, ""));
        b.Runde += t => { if (zwischen.Runde(t, b.rundeGueltig) && Spieler) PlayerPrefs.SetString(ZwischenSchluessel, zwischen.AlsText()); };
    }
    void GefuehlNeu()
    {
        kette?.Leere();
        gefuehl.Neustart();
        zwischen?.Neustart();
        publikum = 0;
        if (rennen == null || rennen == verbunden) return;
        verbunden = rennen; // jedes Event hat sein eigenes Rennen samt Flow
        rennen.flow.Gelungen += (art, g) => kette?.Gelungen(art, g);
        rennen.flow.Hoeher += BeiStufe;
        rennen.zweikampf.Vorbei += BeiUeberholen;
    }

    void BeiMoment(string art, float guete)
    {
        if (rennen == null || rennen.phase != Phase.Fahrt) return;
        rennen.flow.Treffer(art, guete);
        gefuehl.Moment(art, guete);
        if (art is "scrub" or "anlieger" && guete > .6f) Zuschauer.Jubel(new(b.x, b.y, b.z), .25f + .4f * rennen.flow.wert);
    }
    void BeiAbdruck(float wo)
    {
        if (rennen == null || rennen.phase != Phase.Fahrt || bot != null) return;
        bool sass = gefuehl.Sass(wo);
        anzeige.Abgedrueckt(wo, sass, gefuehl.ZuKurz);
        if (!sass || probe || stand.abgedrueckt >= Spielstand.GELERNT) return;
        if (++stand.abgedrueckt == Spielstand.GELERNT) SichereStand();
    }
    /// Je höher der Flow, desto mehr Leute gehen mit
    void BeiStufe(int stufe)
    {
        Zuschauer.Jubel(new(b.x, b.y, b.z), .3f + .2f * stufe);
        if (!T.frei) umgebung.Jubel(.25f + .2f * stufe);
    }
    void BeiUeberholen(Rivale r, float guete)
    {
        if (bot != null && !probe) return;
        rennen.flow.Treffer("vorbei", guete);
        anzeige.Bonus((guete > .9f ? "Ganz eng an " : "Vorbei an ") + r.name + (guete > .9f ? " vorbei" : ""));
        Zuschauer.Jubel(new(b.x, b.y, b.z), .4f + .4f * guete);
        umgebung.Jubel(.35f + .3f * rennen.flow.wert);
    }
    void BeiLinienende(LinienFahrt f)
    {
        if (bot != null || Time.time < medailleEben) return; // eben gab es schon eine Medaille, das reicht
        anzeige.Fazit(f);
        if (f.rekord) Zuschauer.Jubel(new(b.x, b.y, b.z), .8f);
    }

    /// Nach jedem Rechenschritt
    void GefuehlSchritt()
    {
        if (rennen.phase != Phase.Fahrt) return;
        gefuehl.lernt = stand.abgedrueckt < Spielstand.GELERNT;
        gefuehl.Schritt(Tief, b.boden);
        kette?.Schritt();
        if (park?.lauf != null) medailleEben = Time.time + 4;
        if (zwischen != null && rennen.lauf.modus is Modus.Rennen or Modus.Frei)
            zwischen?.Schritt(Mathf.Repeat(b.prog - T.Start, T.L) / T.L, b.rundenzeit, b.rundeGueltig, b.bestzeit);
    }
    /// Jedes Bild, nach Umgebung und Klang
    void GefuehlBild()
    {
        anzeige.kette = kette;
        anzeige.Hinweis(Spieler && stand.abgedrueckt < Spielstand.GELERNT && Einstellungen.Texte.An && rennen.phase == Phase.Fahrt && b.boden && b.sturz <= 0 && VorSprung(), gefuehl.Gespannt);
        publikum = Mathf.Lerp(publikum, rennen.phase == Phase.Fahrt ? rennen.flow.wert : 0, 1 - Mathf.Exp(-1.2f * Time.deltaTime));
        umgebung.laut *= 1 + KULISSE * publikum * publikum;
    }
    bool VorSprung()
    {
        if (T.frei && (!b.AufBahn || Mathf.Cos(b.hd - T.pts[T.Index(b.s)].yaw) < .7f)) return false;
        foreach (var f in T.teile) if (f.max > 0 && b.s > f.s - HINWEIS && b.s < f.s + f.rampe + 1) return true;
        return false;
    }
}
