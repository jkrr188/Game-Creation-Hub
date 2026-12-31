using Mx;
using UnityEngine;

/// Was man vom gewählten Bike sieht und hört: Modell, Klang, Rauch und die Garage. Die Auswahl selbst steht in Motocross.cs und Menue.cs
public partial class Motocross
{
    Fuhrpark fuhrpark;
    Bike garageBike;
    Lage garageLage;
    bool garageOffen;
    float garageZeit, garageDreh;

    partial void ZeigeBike(Bike x)
    {
        if (!fuhrpark) fuhrpark = rad.GetComponent<Fuhrpark>();
        if (fuhrpark) fuhrpark.Setze(x.id);
        if (rad.TryGetComponent<Stil.Lichtbahn>(out var bahn)) bahn.Faerbe(Feld.Farbe(x.farbe), Feld.Farbe(x.akzent));
        klang.Setze(x.motor, x.hubraum);
    }

    /// Das Bike steht aufgebockt am Start, ohne Fahrer. Beim Wechseln gibt jemand zweimal kurz Gas
    partial void ZeigeGarage(Bike x, float dt)
    {
        if (!garageOffen)
        {
            garageOffen = true;
            garageBike = null;
            garageLage = Lage.Von(new Fahrwerk(T, werte));
            fahrer.gameObject.SetActive(false);
            if (fuhrpark) fuhrpark.Aufbocken(true);
        }
        if (garageBike != x)
        {
            garageBike = x;
            ZeigeBike(x);
            garageZeit = 0;
            garageDreh = .19f;
        }
        garageZeit += dt;
        bool auf = garageZeit is > .35f and < .62f or > 1.05f and < 1.5f;
        garageDreh += ((auf ? .95f : .19f) - garageDreh) * (1 - Mathf.Exp(-dt * (auf ? 7 : 4)));
        klang.drehzahl = garageDreh;
        klang.gas = auf ? 1 : 0;
        klang.tempo = klang.schlupf = klang.whip = klang.innen = 0;
        klang.boden = true;
        klang.schaltet = false;
        klang.laut = .42f * Mathf.Clamp01(3.4f - garageZeit);
        rad.Zeige(garageLage, dt);
        kam.Garage(garageLage, dt);
        Rauch(auf ? 1 : .15f, garageZeit < 3);
    }
    partial void VerlasseGarage()
    {
        garageOffen = false;
        klang.laut = 0;
        fahrer.gameObject.SetActive(true);
        if (fuhrpark) fuhrpark.Aufbocken(false);
        Rauch(0, false);
    }

    /// Zweitakter verbrennen Öl mit: beim Gasgeben unten herum am dichtesten
    partial void ZeigeQualm(bool ego) => Rauch(b.gas * Mathf.Lerp(1, .45f, b.drehzahl), !ego && b.sturz <= 0);
    void Rauch(float gas, bool an)
    {
        if (!fuhrpark || !fuhrpark.qualm) return;
        var e = fuhrpark.qualm.emission;
        e.enabled = an;
        e.rateOverTime = 5 + 34 * gas;
    }

    /// Im Park steht neben dem Start eine Reihe geparkter Bikes: nicht hindurchfahren
    partial void Geparkt()
    {
        foreach (var g in FindObjectsByType<Geparkt>(FindObjectsSortMode.None))
        {
            var p = g.transform.position;
            b.baeume.Add(new Vector4(p.x, p.y, p.z, .9f));
        }
    }
}
