using UnityEngine;

/// Was der Boden mit den Sinnen macht: Federung und Rauheit werden einmal je Bild gemessen und gehen an Klang, Helm-Kamera und Controller.
/// Der Rechentest übersetzt diese Datei nicht mit, dann bleiben die Aufrufe aus Motocross.cs leer
public partial class Motocross
{
    // ---- Zum Nachstellen: Federgeschwindigkeit (m/s, vorn und hinten zusammen), die als volle Arbeit zählt, und wie schnell das abklingt (1/s) ----
    const float FEDER_VOLL = 2.2f, FEDER_AB = 11, RAU_AB = 3;
    /// Anteil der Vibration: Dreck vom Vordermann. Boden, Federung und durchdrehendes Rad kommen aus Fahrwerk.handTief/handFein
    const float VIB_HAGEL = .35f;
    /// Damit man es auseinanderhält: Der Boden klopft höchstens so stark, nur die Landung schlägt voll zu und übertönt kurz alles Feine.
    /// Der Begrenzer rattert im rechten Griff im Takt des Klangs (Schläge je Sekunde, Stärke)
    const float VIB_BODEN = .6f, VIB_LANDUNG = 1.7f, BEGRENZER_TAKT = 11.3f, BEGRENZER_STARK = .55f;
    /// Atem: so schnell kommt der Fahrer außer Puste und wieder zu sich (Sekunden)
    const float PUSTE_REIN = 14, PUSTE_RAUS = 22;

    // ---- Momente (Fahrwerk.Moment, kick): So fühlen sie sich im Griff an ----
    /// Schub nach einem Treffer: schwillt in so vielen Sekunden an, so stark links und rechts
    const float SCHUB_AUF = .14f, SCHUB_TIEF = .42f, SCHUB_FEIN = .30f;
    /// Abdruck: ein kurzes Schnippen (s, Stärke) · Landung: so lange steht der Schlag voll (s) · schlechte Landung: so scheppert es nach (Schläge je Sekunde)
    const float SCHNIPP = .055f, SCHNIPP_STARK = .85f, SCHLAG_VOLL = .07f, SCHEPPERN = 21;
    /// Anlieger: ab und bis zu dieser Querbeschleunigung (m/s²) walken die Reifen die Erde. Ohne Wall zählt es nur zum Teil
    const float WALKT_AB = 8, WALKT_BIS = 19, OHNE_WALL = .3f;

    Fahrwerk hoert;
    float walken, schubHand, schnippZeit = 9, schnipp, schlagZeit = 9, schlagKraft, schlagGut, flugZeit;

    /// 1 = genau in den Hang, 0 = zu kurz, zu weit, schief oder hart
    static float Satt(Sprung s) => s.note == 2 ? 1 - .03f * s.aufprall : s.note == 1 ? .62f - .025f * s.aufprall : .05f;
    void BeiAufsetzen(Sprung s)
    {
        float gut = Mathf.Clamp01(Satt(s));
        klang.Aufprall(s.aufprall, gut);
        if (dreck) dreck.Aufprall(s.aufprall, gut);
        (schlagZeit, schlagGut, schlagKraft) = (0, gut, Mathf.Clamp01(.5f + s.aufprall / 11) * Mathf.Clamp01(s.aufprall / 2)); // gemessen: Die meisten setzen mit 3 bis 6 m/s auf
    }
    void HoerMoment(string art, float guete)
    {
        if (art == "abdruck")
        {
            klang.Abdruck(guete);
            (schnippZeit, schnipp) = (0, SCHNIPP_STARK * (.5f + .5f * guete));
        }
        else if (art == "knapp") klang.Vorbei(Seite(), guete);
    }
    /// Wo ist es vorbeigezogen? Der nächste Gegner zählt, sonst die Seite, von der man sich gerade weglehnt
    float Seite()
    {
        float nah = 25, seite = b.kipp < 0 ? -1 : 1; // kipp − = rechts
        if (rennen?.feld != null)
            foreach (var r in rennen.feld.alle)
            {
                float dx = r.b.x - b.x, dz = r.b.z - b.z, d = dx * dx + dz * dz;
                if (d < nah) (nah, seite) = (d, Mathf.Sign(dx * Mathf.Cos(b.yaw) - dz * Mathf.Sin(b.yaw)));
            }
        return seite;
    }
    void Momente(float dt)
    {
        if (hoert != b) // neue Strecke, neues Fahrwerk
        {
            hoert = b;
            b.Landung += BeiAufsetzen;
            b.Moment += HoerMoment;
        }
        schnippZeit += dt;
        schlagZeit += dt;
        flugZeit = b.boden || b.sturz > 0 ? 0 : flugZeit + dt;
        int i = b.T.nah[b.T.Zelle(b.x, b.z)];
        bool wall = i >= 0 && Mathf.Abs(b.T.pts[i].k) > .022f;
        float druck = b.boden && b.sturz <= 0 ? Mathf.InverseLerp(WALKT_AB, WALKT_BIS, Mathf.Abs(b.quer)) * (wall ? 1 : OHNE_WALL) * Mathf.Clamp01(Mathf.Abs(b.tempo) / 8) : 0;
        walken = Mathf.Lerp(walken, druck, 1 - Mathf.Exp(-dt * 9));
        float schub = b.boden && b.sturz <= 0 ? b.kick : 0;
        schubHand = schub > schubHand ? Mathf.MoveTowards(schubHand, schub, dt / SCHUB_AUF) : schub;
        klang.kick = schub;
        klang.walken = walken;
        if (dreck) dreck.walken = walken;
    }

    float gabelAlt, daempferAlt, federt, rau, puste = .3f;
    int folien;

    partial void SinneBild(float dt)
    {
        if (dt <= 0) return;
        Momente(dt);
        // Weg der Federung aufsummiert und abklingend: ergibt eine Geschwindigkeit, die nicht davon abhängt, wie viele Rechenschritte in ein Bild fallen
        float weg = Mathf.Abs(b.gabel - gabelAlt) + Mathf.Abs(b.daempfer - daempferAlt);
        (gabelAlt, daempferAlt) = (b.gabel, b.daempfer);
        federt = federt * Mathf.Exp(-dt * FEDER_AB) + weg * FEDER_AB;
        float arbeit = Mathf.Clamp01(federt / FEDER_VOLL);
        rau = Mathf.Lerp(rau, b.boden ? arbeit : 0, 1 - Mathf.Exp(-dt * RAU_AB));
        bool nahe = b.y - T.Sicht(b.x, b.z) < 2;

        kam.helm.drehzahl = b.drehzahl;
        kam.helm.rau = rau;
        klang.federn = arbeit;
        klang.rau = rau;
        klang.nass = nahe && relief != null ? relief.Nass(b.x, b.z) : 0;
        klang.wald = umgebung.Waldig;
        klang.hagel = dreck ? dreck.Hagel : 0;
        float muehe = Mathf.Clamp01(.2f + Mathf.Abs(b.tempo) / 60 + rau * .5f + Mathf.Abs(b.kipp) * .3f);
        puste = Mathf.Lerp(puste, muehe, 1 - Mathf.Exp(-dt / (muehe > puste ? PUSTE_REIN : PUSTE_RAUS)));
        klang.atem = puste * Mathf.Min(1, werte.effekte / .6f);
        if (!dreck || dreck.Folien == folien) return;
        folien = dreck.Folien;
        klang.Ritsch();
    }

    /// tief = der schwere Motor im linken Griff (Schläge), hoch = der feine im rechten (Kribbeln). In der Luft ist es fast still: So spürt man den Flug
    partial void Fuehle(ref float tief, ref float hoch)
    {
        float grund = Mathf.Max(0, tief - ruettel) * VIB_BODEN; // gemessen: Boden bis .47
        if (schlagZeit < .5f && b.sturz <= 0)
        {
            // Satt: ein voller, kurzer Schlag und Ruhe. Schlecht: Er klingt länger nach, und der feine Motor scheppert
            tief = schlagKraft * (schlagZeit < SCHLAG_VOLL ? 1 : Mathf.Exp(-(schlagZeit - SCHLAG_VOLL) / Mathf.Lerp(.13f, .045f, schlagGut)));
            tief = Mathf.Max(tief, grund * Mathf.Clamp01(schlagZeit / .25f));
            float nach = (1 - schlagGut) * schlagKraft * Mathf.Exp(-schlagZeit / .16f);
            hoch = Mathf.Max(hoch * .3f, Mathf.Repeat(schlagZeit * SCHEPPERN, 1) < .5f ? nach : 0);
        }
        else tief = Mathf.Max(ruettel * VIB_LANDUNG, grund); // Sturz und Berührung
        tief = Mathf.Max(tief, Mathf.Max(SCHUB_TIEF * schubHand, .22f * walken));
        hoch = Mathf.Max(hoch, SCHUB_FEIN * schubHand * (.7f + .3f * b.gas));
        hoch = Mathf.Clamp01(hoch + VIB_HAGEL * (dreck ? dreck.Hagel : 0));
        if (bike.motor != MotorArt.Elektro && b.boden && b.drehzahl > .985f && b.gas > .7f)
            hoch = Mathf.Repeat(Time.time * BEGRENZER_TAKT, 1) < .5f ? Mathf.Max(hoch, BEGRENZER_STARK) : hoch * .2f;
        if (schlagZeit > .5f) hoch *= 1 - .8f * Mathf.InverseLerp(.35f, .8f, ruettel);
        if (flugZeit > .12f) tief = hoch = 0; // ganz still: Erst dadurch wirkt der Schlag
        if (schnippZeit < SCHNIPP) (tief, hoch) = (Mathf.Max(tief, schnipp * .35f), schnipp);
        tief = Mathf.Clamp01(tief);
        hoch = Mathf.Clamp01(hoch);
    }
}
