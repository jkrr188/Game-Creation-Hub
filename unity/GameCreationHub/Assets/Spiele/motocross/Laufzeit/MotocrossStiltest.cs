using System.Collections;
using System.IO;
using Mx;
using Stil;
using UnityEngine;
using UnityEngine.InputSystem;

/// „-stiltest bild.png“: wechselt mit der Taste T durch alle Stile, im Rennen mit Gegnern, in der Garage, nach einem Bike-Wechsel
/// und nach dem Laden einer anderen Strecke. Schreibt Bilder und PROBE-Zeilen neben die angegebene Datei
public partial class Motocross
{
    static bool nachStrecke;

    partial void Stiltest(string datei) => StartCoroutine(nachStrecke ? StilNachStrecke(datei) : StilImRennen(datei));

    /// Stil Nummer n, nach dem letzten wieder der erste (dann bleibt name leer)
    partial void SetzeStil(int n, ref string name)
    {
        var alle = Schalter.Da.stile;
        if (n < alle.Length) name = alle[n].id;
        Schalter.Setze(alle[n % alle.Length].id);
    }
    IEnumerator Stilrunde(string datei, string wo, bool bilder)
    {
        for (int i = 0; i < Schalter.Da.stile.Length; i++)
        {
            string soll = Schalter.Da.stile[(System.Array.FindIndex(Schalter.Da.stile, s => s.id == Schalter.Aktuell) + 1) % Schalter.Da.stile.Length].id;
            yield return Tipp(Key.T);
            yield return new WaitForSeconds(1.5f);
            string rest = Schalter.Reste(out int zahl);
            Pruef($"{wo}: T schaltet auf {soll}, falsche Flächen {rest}", Schalter.Aktuell == soll && zahl == 0, zahl);
            if (bilder) yield return Bild(Neben(datei, wo + "-" + soll));
        }
    }
    IEnumerator StilImRennen(string datei)
    {
        Geraete();
        yield return new WaitForSeconds(3);
        yield return Bild(Neben(datei, "start"));
        menue.OeffneGarage();
        yield return new WaitForSeconds(1);
        yield return Stilrunde(datei, "garage", true);
        // In Retro das Bike wechseln und damit ins Rennen: Alles Neue muss den Stil schon haben
        Schalter.Setze(Schalter.RETRO);
        NimmBike(Bikes.Finde("furie") ?? Bikes.Standard);
        yield return Raffe(Eigenes, 9, null);
        yield return new WaitForSeconds(1);
        string rest = Schalter.Reste(out int zahl);
        Pruef("Rennen in Retro begonnen, falsche Flächen " + rest, zahl == 0, zahl);
        yield return Stilrunde(datei, "rennen", true);
        Schalter.Setze(Schalter.RETRO);
        nachStrecke = true;
        vorWechsel = befund;
        Starte(System.Array.Find(Kampagne.Alle, l => l.strecke != T.id && l.gegner > 0));
    }
    IEnumerator StilNachStrecke(string datei)
    {
        befund.AddRange(vorWechsel);
        vorWechsel = null;
        nachStrecke = false;
        Geraete();
        bot = new Bot(b);
        yield return new WaitForSeconds(6);
        string rest = Schalter.Reste(out int zahl);
        Pruef($"Neue Strecke {T.id}: Stil {Schalter.Aktuell} geblieben, falsche Flächen {rest}", Schalter.Aktuell == Schalter.RETRO && zahl == 0, zahl);
        yield return Stilrunde(datei, "strecke", true);
        Schluss(datei);
    }
}
