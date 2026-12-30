using Mx;
using UnityEngine;

/// Was man vom gewählten Bike sieht und hört: Modell, Teile, Outfit, Klang, Rauch und die Werkstatt. Die Auswahl selbst steht in Motocross.cs und MenueWerkstatt.cs
public partial class Motocross
{
    // ---- Zum Nachstellen in Unity ----
    /// Die Werkstatt steht vor einem Zelt im Fahrerlager. false = am Start wie früher
    const bool IM_LAGER = true;
    /// So weit vor der Zeltmitte steht das Bike (Meter) · dreht es so, dass die Kamera es von schräg vorn rechts vor dem Zelt sieht (Grad)
    const float VOR_ZELT = 5.4f, DREHUNG = -64;
    /// Freier Umkreis, den die Kamera braucht · größtes Gefälle auf 2 m
    const float FREI = 3.3f, GEFAELLE = .5f;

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
        // Das Werksoutfit trägt die Farben des Bikes
        if (gezeigtesOutfit != null) fahrer.Kleide(gezeigtesOutfit, x.id);
        gezeigtesBike = x;
    }
    Outfit gezeigtesOutfit;
    Bike gezeigtesBike;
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
            garageLage = Stellplatz();
            einbau = false;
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
            garageZeit = 0;
            garageDreh = .19f;
        }
        var o = menue.GezeigtesOutfit;
        if (o != garageOutfit) ZeigeOutfit(garageOutfit = o);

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
        if (mitFahrer)
        {
            fahrer.ego = false;
            fahrer.Zeige(garageLage, dt);
        }
        // Mit der Maus gezogen gilt sofort, der Stick dreht mit bis zu 130 Grad je Sekunde
        float ziehen = menue.gezogen - Eingabe.Drehen * 130 * dt;
        menue.gezogen = 0;
        kam.Garage(garageLage, menue.Blickt, ziehen, Menue.FreiMitte, Menue.FreiBreite, dt, neu);
        Rauch(auf ? 1 : .15f, garageZeit < 3);
    }
    partial void VerlasseGarage()
    {
        garageOffen = false;
        garageOutfit = null;
        klang.laut = 0;
        fahrer.gameObject.SetActive(true);
        if (fuhrpark) fuhrpark.Aufbocken(false);
        Rauch(0, false);
    }

    /// Vor dem ersten Zelt, um das herum genug Platz ist. Im Freeride-Park gibt es keine Zelte, dort steht es am Start neben den geparkten Bikes
    Lage Stellplatz()
    {
        var l = Lage.Von(new Fahrwerk(T, werte));
        if (!IM_LAGER) return l;
        foreach (var z in Bewuchs.Lager(T))
        {
            if (z.was != Bewuchs.Bau.Zelt) continue;
            var vorn = new Vector3(Mathf.Sin(z.yaw), 0, Mathf.Cos(z.yaw));
            var p = z.ort + vorn * VOR_ZELT;
            if (!Platz(p)) continue;
            Richte(ref l, p, z.yaw + DREHUNG * Mathf.Deg2Rad);
            break;
        }
        return l;
    }
    bool Platz(Vector3 p)
    {
        float tief = float.MaxValue, hoch = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            float w = i * Mathf.PI / 4, h = T.Sicht(p.x + Mathf.Sin(w) * 2, p.z + Mathf.Cos(w) * 2);
            tief = Mathf.Min(tief, h);
            hoch = Mathf.Max(hoch, h);
        }
        if (hoch - tief > GEFAELLE) return false;
        foreach (var k in b.baeume)
        {
            float dx = k.x - p.x, dz = k.z - p.z, r = FREI + k.w;
            if (dx * dx + dz * dz < r * r) return false;
        }
        return true;
    }
    /// Setzt das Bike mit beiden Rädern auf den Boden
    void Richte(ref Lage l, Vector3 p, float yaw)
    {
        const float RAD = .74f, SEITE = .3f;
        var vorn = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw));
        var rechts = new Vector3(vorn.z, 0, -vorn.x);
        float H(Vector3 q) => T.Sicht(q.x, q.z);
        float v = H(p + vorn * RAD), h = H(p - vorn * RAD);
        p.y = (v + h) / 2;
        l.ort = p;
        l.yaw = yaw;
        l.neig = Mathf.Atan2(v - h, 2 * RAD);
        l.kipp = Mathf.Atan2(H(p + rechts * SEITE) - H(p - rechts * SEITE), 2 * SEITE) * .5f;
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
