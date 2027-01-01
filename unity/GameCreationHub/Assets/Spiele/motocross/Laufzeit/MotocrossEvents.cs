using System;
using Mx;
using UnityEngine;

/// Verbindet die Events im Freeride-Park (Regeln in ParkEvents.cs) mit Anzeige, Ton und Spielstand, dazu die Schläge vom Boden.
/// Der Rechentest übersetzt diese Datei nicht mit, dann bleiben die Aufrufe aus Motocross.cs leer
public partial class Motocross
{
    /// Nur im Park
    ParkRunde park;

    partial void EventsAn()
    {
        GefuehlAn();
        kam.baeume = b.baeume;
        b.Schlag += BeiSchlag;
        if (T.frei)
        {
            park = new ParkRunde(T, b) { Los = ParkLos, Fertig = ParkFertig, Abbruch = ParkAbbruch, Zurueckgesetzt = ParkZurueck, Kontrolle = ParkKontrolle };
            b.Sturz += _ => park.Sturz();
            b.Landung += s =>
            {
                string text = park.Landung(s);
                if (text != "") anzeige?.Bonus(text);
            };
        }
        menue.park = Array.ConvertAll(ParkEvents.Alle, e =>
        {
            var grenzen = park?.Grenzen(e); // im Menü einer anderen Strecke ist der Park nicht gerechnet
            return new ParkZeile
            {
                id = e.id, name = e.name, was = e.text,
                Wert = v => ParkEvents.Text(e.art, v),
                Ziel = stufe => grenzen == null ? "" : ParkEvents.Ziel(e.art, grenzen, stufe),
            };
        });
    }
    partial void EventsNeu()
    {
        park?.Leere();
        if (anzeige != null) anzeige.park = null;
        GefuehlNeu();
    }
    partial void EventSchritt()
    {
        GefuehlSchritt();
        if (park != null && (bot == null || vorLinien != null) && rennen.phase == Phase.Fahrt) park.Schritt();
    }
    partial void EventBild()
    {
        GefuehlBild();
        if (park?.lauf is not { } l) { anzeige.park = null; return; }
        if (anzeige.park != null && Time.frameCount % 5 != 0) return; // Texte ändern sich höchstens alle Zehntelsekunde
        int naechste = l.Naechste;
        string dazu = l.e.art == ParkArt.Punkte && l.folge > 1 ? $"   Folge {l.folge}" : l.e.art == ParkArt.Enduro && l.strafe > 0 ? $"   {l.strafe:0} s Strafe" : "";
        string weg = "";
        if (park.Weiter(out float meter, out float grad))
        {   // Wo der Weg die Line wechselt, sagt eine eigene Zeile, wohin es geht
            string wohin = Mathf.Abs(grad) < 25 ? "" : Mathf.Abs(grad) > 140 ? ", umdrehen" : grad < 0 ? ", links" : ", rechts";
            weg = $"{(l.tor < l.tore ? $"Tor {l.tor + 1} von {l.tore}" : "Ziel")} in {Mathf.Round(meter / 10) * 10:0} m{wohin}";
        }
        anzeige.park = new ParkStand
        {
            name = l.e.name, wert = ParkEvents.Text(l.e.art, l.Wert, 1), stufe = naechste, weg = weg,
            ziel = (l.e.art != ParkArt.Enduro && l.Medaille == 3 ? "Gold erreicht" : naechste == 0 ? "Keine Medaille mehr" : ParkEvents.Ziel(l.e.art, l.grenzen, naechste)) + dazu,
        };
    }
    partial void SturzKlein(ref string klein)
    {
        if (park?.lauf is { e: { art: ParkArt.Enduro } }) klein = $"+{ParkEvents.STRAFE:0} s";
    }

    void ParkLos(ParkLauf l)
    {
        toene.Los();
        anzeige.Sag("Los!", l.e.text, 2.4f, Zeichen.GELB);
    }
    void ParkZurueck(ParkLauf l)
    {
        if (l.e.art == ParkArt.Enduro) anzeige.Bonus($"Zurückgesetzt   +{ParkEvents.STRAFE:0} s");
    }
    void ParkKontrolle(ParkLauf l, bool getroffen)
    {
        if (getroffen) toene.Los();
        anzeige.Bonus(getroffen ? $"Tor {l.tor} von {l.tore}   {Wertung.Uhr(l.Wert, 1)}" : $"Tor verpasst   +{ParkEvents.STRAFE:0} s");
    }
    void ParkAbbruch(string warum) => anzeige.Sag("Abgebrochen", warum, 2);
    void ParkFertig(ParkLauf l)
    {
        int stufe = l.Medaille;
        bool gewertet = l.Wert > 0, rekord = gewertet && bot == null && menue.stand.MeldePark(l.e.id, stufe, l.Wert, l.e.art == ParkArt.Enduro);
        if (gewertet && bot == null) SichereStand(); // die Vorführung sammelt keine Medaillen
        toene.Ziel(stufe > 0);
        if (stufe > 0) umgebung.Jubel(.5f + .15f * stufe);
        string klein = !gewertet ? (l.e.art == ParkArt.Whip ? "Kein sauberer Whip" : "Kein sauberer Sprung") : ParkEvents.Text(l.e.art, l.Wert);
        if (rekord) klein += "   Neuer Rekord";
        else if (stufe < 3) klein += "   " + ParkEvents.Ziel(l.e.art, l.grenzen, stufe + 1);
        anzeige.Medaille(stufe, l.e.name, klein);
    }

    /// Stamm, Steine, Wurzeln oder durchgeschlagene Federung: hören und spüren, aber leiser als eine Landung
    void BeiSchlag(string art, float staerke)
    {
        klang.Aufprall(staerke * 8);
        ruettel = Mathf.Max(ruettel, staerke * .55f);
        kam.wackel = Mathf.Max(kam.wackel, staerke * .28f);
    }
}
