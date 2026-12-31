using Mx;
using UnityEngine;

/// Was man vom gewählten Bike sieht und hört: Modell, Teile, Outfit, Klang, Rauch und die Werkstatt. Die Auswahl selbst steht in Motocross.cs und MenueWerkstatt.cs
public partial class Motocross
{
    /// Die Werkstatt steht im Fahrerlager vor einem Zelt (Stellplatz.cs). false = am Start wie früher
    const bool IM_LAGER = true;
    /// Die Belichtung misst in der Bildmitte das dunkle Zelt und dreht auf: Boden, Himmel und Alu brannten aus. Blendenstufen dagegen
    const float WERKSTATT_DUNKLER = .9f;

    Fuhrpark fuhrpark;
    Bike garageBike;
    Outfit garageOutfit;
    string garageTeile;
    Lage garageLage;
    bool garageOffen, garageFahrer;
    float garageZeit, garageDreh;

    partial void ZeigeBike(Bike x, Aufbau a)
    {
        if (!fuhrpark) fuhrpark = rad.GetComponent<Fuhrpark>();
        if (fuhrpark) fuhrpark.Setze(x.id, a);
        if (rad.TryGetComponent<Stil.Lichtbahn>(out var bahn)) bahn.Faerbe(Feld.Farbe(x.farbe), Feld.Farbe(x.akzent));
        klang.Setze(x.motor, x.hubraum);
        (klang.auspuff, auspuffLaut) = a.Hol(Steck.Auspuff).id switch { "titan" => (1, 1.08f), "leise" => (-1, .72f), _ => (0f, 1f) };
        // Das Werksoutfit trägt die Farben des Bikes
        if (gezeigtesOutfit != null) fahrer.Kleide(gezeigtesOutfit, x.id);
        gezeigtesBike = x;
    }
    Outfit gezeigtesOutfit;
    Bike gezeigtesBike;
    float stufenSicht = 1;
    partial void Bikestufen()
    {
        if (stufenSicht == Einstellungen.Weite.Zahl) return;
        stufenSicht = Einstellungen.Weite.Zahl;
        Fuhrpark.Stufen(rad.GetComponent<LODGroup>(), false, stufenSicht);
    }
    partial void ZeigeOutfit(Outfit o)
    {
        gezeigtesOutfit = o;
        fahrer.Kleide(o, (gezeigtesBike ?? bike).id);
    }

    /// Das Bike steht aufgebockt im Fahrerlager. Nach dem Wechseln und Einbauen gibt jemand zweimal kurz Gas.
    /// Im Reiter Outfit sitzt der Fahrer drauf
    partial void ZeigeGarage(float dt)
    {
        var x = menue.vorschau;
        var a = menue.Gezeigt;
        bool neu = !garageOffen, mitFahrer = menue.Blickt == Mx.Blick.Fahrer;
        if (neu)
        {
            garageOffen = true;
            garageBike = null;
            garageOutfit = null;
            garageLage = GarageLage();
            // Liegt die Matte, steht das Bike auf ihr statt im Gras
            if (fuhrpark && fuhrpark.platz) garageLage = fuhrpark.platz.Lege(garageLage, (x, z) => T.Sicht(x, z) + relief.Hoehe(x, z), !T.frei);
            Guete.Dunkler(WERKSTATT_DUNKLER);
            einbau = false;
            Guete.Schnitt(); // die Kamera springt ins Fahrerlager, da fällt eine andere Bildgüte nicht auf
        }
        if (neu || mitFahrer != garageFahrer)
        {
            garageFahrer = mitFahrer;
            fahrer.gameObject.SetActive(mitFahrer);
            if (fuhrpark) fuhrpark.Aufbocken(!mitFahrer);
        }
        string teile = string.Join(",", a.teile);
        bool anderes = garageBike != x;
        if (anderes || teile != garageTeile)
        {
            garageBike = x;
            garageTeile = teile;
            ZeigeBike(x, a);
        }
        if (anderes || einbau)
        {
            einbau = false;
            garageZeit = anderes ? .1f - klang.Anlassen() : 0; // neues Bike: erst anlassen, dann Gas
            garageDreh = .19f;
        }
        var o = menue.GezeigtesOutfit;
        if (o != garageOutfit) ZeigeOutfit(garageOutfit = o);

        garageZeit += dt;
        bool auf = garageZeit is > .35f and < .62f or > 1.05f and < 1.5f;
        garageDreh += ((auf ? .95f : .19f) - garageDreh) * (1 - Mathf.Exp(-dt * (auf ? 7 : 4)));
        klang.drehzahl = garageDreh;
        klang.gas = auf ? 1 : 0;
        klang.tempo = klang.schlupf = klang.whip = klang.innen = klang.federn = klang.rau = klang.hagel = 0;
        klang.boden = true;
        klang.schaltet = false;
        klang.laut = .42f * auspuffLaut * Mathf.Clamp01(3.4f - garageZeit);
        rad.Zeige(garageLage, dt);
        if (mitFahrer)
        {
            fahrer.ego = false;
            fahrer.Zeige(garageLage, dt);
        }
        // Mit der Maus gezogen gilt sofort, der Stick dreht mit bis zu 130 Grad je Sekunde
        float ziehen = menue.gezogen - Eingabe.Drehen * 130 * dt;
        menue.gezogen = 0;
        kam.Garage(garageLage, menue.Blickt, ziehen, Menue.FreiMitte, Menue.FreiBreite, dt, neu);
        Rauch(auf ? 1 : .15f, garageDreh, garageZeit < 3);
    }
    readonly Werkstattlicht buehne = new();
    partial void ZeigeWerkstattlicht(bool an, float dt) => buehne.Zeige(an, inGarage ? garageLage.ort : bild.ort, kamera, dt);
    partial void VerlasseGarage()
    {
        garageOffen = false;
        garageOutfit = null;
        klang.laut = 0;
        Guete.Dunkler(0);
        Guete.Schnitt();
        fahrer.gameObject.SetActive(true);
        if (fuhrpark) fuhrpark.Aufbocken(false);
        if (fuhrpark && fuhrpark.platz) fuhrpark.platz.Weg();
        Rauch(0, 0, false);
    }

    /// Im Fahrerlager, im Freeride-Park hinter dem Gipfel (Stellplatz.cs)
    Lage GarageLage()
    {
        var l = Lage.Von(new Fahrwerk(T, werte));
        if (!IM_LAGER || Stellplatz.Suche(T, b.baeume) is not { } s) return l;
        l.ort = s.ort;
        l.yaw = s.yaw;
        l.neig = s.neig;
        l.kipp = s.kipp;
        var g = Terrain.activeTerrain;
        Debug.Log($"WERKSTATT {l.ort} gerechnet {T.Sicht(l.ort.x, l.ort.z):F2}, Gelände {(g ? g.SampleHeight(l.ort) + g.transform.position.y : 0):F2}, Abstand zur Bahn {T.lat[T.Zelle(l.ort.x, l.ort.z)] - T.W:F1}, luft {l.luft}, gabel {l.gabel:F2}, daempfer {l.daempfer:F2}, neig {l.neig * Mathf.Rad2Deg:F1}");
        return l;
    }

    partial void ZeigeQualm(bool ego) => Rauch(b.gas, b.drehzahl, !ego && b.sturz <= 0);
    void Rauch(float gas, float drehzahl, bool an) { if (fuhrpark) fuhrpark.Rauche(gas, drehzahl, an, Time.deltaTime); }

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
