using System.Collections.Generic;
using System.Linq;
using Kampf;
using UnityEngine;
using Brett = Kampf.Lage; // Motocross hat eine eigene Klasse „Lage“

/// Mission 6 „Auf Sendung“: bei Nacht und Regen quer durchs Viertel zum Sendewagen, drei Etappen mit eigener Uhr, Verfolger im
/// Nacken. Am Wagen 45 s halten, bis der Sender läuft; drei Trupps rücken nach. Fällt der letzte, ist es still: Nur die Zentrale
/// ruft noch. Ablauf aus games/haeuserkampf/missionen/m6.js
public class Mission6 : Mission
{
    public override string Szene => Schauplaetze.Hol("M6");
    const int MAX = 12; // so viele Gegner höchstens gleichzeitig
    const float JAEGER_ALLE = 20; // Sekunden zwischen zwei Verfolger-Trupps
    const float WELLE_ALLE = 10; // Sekunden zwischen den Trupps am Wagen, danach bleibt Zeit für die Stille
    const float ABBRUCH = 34; // spätestens dann zieht ab, wer noch steht

    List<Vector3> kreuzungen;
    Vector3 ecke, funk, wagen, riegel, tuer;
    Sendewagen sender;
    Nachrueck nach;
    float jagd = JAEGER_ALLE, takt;
    int wellen, lebten;
    bool finale, verfolgt, vorbei;
    Funkverkehr verkehr;

    public override void Aufbau(Einsatz M)
    {
        verkehr = new Funkverkehr(M);
        var k = M.Karte;
        kreuzungen = Plaetze.Kreuzungen(k);
        nach = Plaetze.Nachrueck(M, MAX);
        ecke = k.Ziel("ecke") ?? Naechste(k.start + (k.grenze.center - k.start) * .6f, 30, k.start);
        funk = k.Ziel("funk") ?? kreuzungen[0];
        wagen = k.Ziel("abholung") ?? new Vector3(k.start.x < k.grenze.center.x ? k.grenze.max.x - 8 : k.grenze.min.x + 8, 0, k.grenze.max.z - 20);
        var hauswache = k.gegner.FindAll(g => g.gruppe == "hauswache");
        tuer = hauswache.Count > 0 ? hauswache[0].ort : new Vector3(funk.x, 0, funk.z);
        var sperre = k.gegner.FindAll(g => g.gruppe == "sperre2");
        riegel = sperre.Count > 0 ? Naechste(sperre[0].ort, 0, wagen) : Naechste((tuer + wagen) * .5f, 30, wagen);
        M.Merkort("ecke", ecke, 6);
        M.Merkort("funk", funk, 2.2f);
        M.Merkort("abholung", wagen, 5);
        M.Ring("abholung");
        sender = Sendewagen.Baue(WagenBei(wagen), wagen, M.ringStoff);
        if (!M.Fortgesetzt) Sperrtrupp(M, "sperre1", ecke, k.start);
    }
    /// Kreuzung, die p am nächsten liegt, mit Abstand zu einem zweiten Punkt
    Vector3 Naechste(Vector3 p, float abstand, Vector3 von)
    {
        var l = Plaetze.NachAbstand(kreuzungen, p);
        int i = l.FindIndex(q => Plaetze.Flach(q, von) >= abstand);
        return l[Mathf.Max(0, i)];
    }
    /// Das heile Auto dicht am Sammelpunkt ist der Sendewagen
    static Fahrzeug WagenBei(Vector3 ort) => Autos(ort, 14).FirstOrDefault();
    static IEnumerable<Fahrzeug> Autos(Vector3 um, float weit) =>
        Object.FindObjectsByType<Fahrzeug>(FindObjectsSortMode.None).Where(a => a.Lebt && Plaetze.Flach(a.transform.position, um) < weit)
            .OrderBy(a => Plaetze.Flach(a.transform.position, um));

    /// Sperrtrupp an einer Kreuzung; zwei Autos daneben sind angeschossen: ein paar Treffer und sie gehen hoch
    void Sperrtrupp(Einsatz M, string gruppe, Vector3 um, Vector3 von)
    {
        int zahl = Mathf.Min(M.Staerke(5), 6, MAX - Plaetze.Gegnerzahl());
        if (zahl < 1) return;
        foreach (var a in Autos(um, 13).Where(a => a.leben < 1e5f && Plaetze.Flach(a.transform.position, wagen) > 12).Take(2)) a.leben = Mathf.Min(a.leben, 170);
        Plaetze.Posten(M, gruppe, um, zahl, 6, i => i == 0 && zahl > 4 ? "schwer" : i == 3 ? "schild" : i == 2 ? "sturm" : "soldat", Plaetze.Blick(um, von));
    }

    public override void Phase(string ziel, Einsatz M)
    {
        switch (ziel)
        {
            case "ecke":
                verkehr.Sag("Mara", "Lauf. Sobald der Sender steht, spreche ich zur ganzen Stadt.", 1)
                    .Sag("Mara", "Ich weiß nur noch nicht, was ich sage.", 1);
                M.Nach(7, () => M.Tipp($"Lauf, in {JAEGER_ALLE - 7:0} s setzen Verfolger nach!", 2.6f));
                break;
            case "funk":
                Versorge(M, 30);
                Hausbesatzung(M);
                verkehr.Neu().Sag(Funkverkehr.IDA, "Zentrale, hier Ida. Wie viele sind wir noch?", 2)
                    .Sag(Funkverkehr.ZENTRALE, "Genug. Zurück auf Position.");
                break;
            case "abholung":
                Versorge(M, 30);
                verkehr.Neu(true).Sag("Tilo", "Hab dich. Der Sendewagen steht am Nordrand. Komm schnell, ich werfe den Generator an.")
                    .Sag("Tilo", "Sag ihnen, wir haben gewonnen, Mara. Das wollen die Leute hören.", 2)
                    .Sag("Mara", "Dann sag du es ihnen.");
                sender.laeuft = .02f;
                Sperrtrupp(M, "sperre2", riegel, tuer);
                int zahl = Mathf.Min(M.Staerke(3), 3, MAX - Plaetze.Gegnerzahl());
                if (zahl > 0) Plaetze.Posten(M, "wagen", wagen, zahl, 7, _ => "soldat");
                break;
            case "stellung":
                finale = true;
                Versorge(M, 40);
                verkehr.Neu(true).Sag("Tilo", "45 Sekunden, dann sind wir auf Sendung. Halt sie mir vom Leib!")
                    .Sag(Funkverkehr.IDA, "Ich seh den Wagen. Da steht nur einer. War das die ganze Zeit nur einer?", 2);
                Welle(M, 0);
                M.Nach(WELLE_ALLE, () => Welle(M, 1));
                M.Nach(2 * WELLE_ALLE, () => Welle(M, 2));
                M.Nach(ABBRUCH, () =>
                {
                    if (vorbei) return;
                    vorbei = true;
                    nach.Leere();
                    Funkverkehr.Rueckzug(M);
                    verkehr.Neu(true).Sag(Funkverkehr.ZENTRALE, "Alle zurück. Es ist vorbei. Ida, Meldung.")
                        .Sag(Funkverkehr.ZENTRALE, "Ida? Drück nur kurz die Taste.", .5f);
                });
                break;
        }
    }
    static void Versorge(Einsatz M, float leben)
    {
        M.Heile(leben);
        M.Munition();
    }
    /// Zwei im Erdgeschoss, zwei vor der Tür
    void Hausbesatzung(Einsatz M)
    {
        int frei = MAX - Plaetze.Gegnerzahl();
        var drinnen = M.Karte.gegner.FindAll(g => g.gruppe == "funk");
        int zahl = Mathf.Min(M.Staerke(2), 2, Mathf.Min(frei, drinnen.Count));
        for (int i = 0; i < zahl; i++)
            M.Stelle(new Aufstellung { typ = drinnen[i].typ, ort = drinnen[i].ort, yaw = Plaetze.Blick(drinnen[i].ort, tuer), halten = true, trupp = "haus" });
        int draussen = Mathf.Min(M.Staerke(2), 3, frei - zahl);
        if (draussen > 0) Plaetze.Posten(M, "hauswache", tuer, draussen, 4, _ => "soldat");
    }

    /// Tauchen hinter dem Spieler auf (vom aktuellen Ziel abgewandt, über 22 m weg) und verlieren die Spur nie
    void Verfolger(Einsatz M)
    {
        int zahl = Mathf.Min(M.Staerke(2), MAX - Plaetze.Gegnerzahl(), 5 - M.Lebend("jagd"));
        if (zahl < 1 || Brett.spieler == null) return;
        var hier = Brett.spieler.Koerper.position;
        var vor = (M.OrtVon(M.Kette.Aktuell?.werte.ort) ?? wagen) - hier;
        var orte = new List<Vector3>();
        foreach (var k in kreuzungen)
            orte.AddRange(Plaetze.Um(M, k, 9, 9, 8, p => Plaetze.Flach(p, hier) is >= 22 and <= 75 && (p.x - hier.x) * vor.x + (p.z - hier.z) * vor.z <= 0));
        if (Plaetze.Trupp(M, "jagd", orte, zahl, i => i == 1 ? "sturm" : "soldat") == 0 || verfolgt) return;
        verfolgt = true;
        M.Tipp("Verfolger hinter dir!", 2.4f);
    }

    /// Finale: drei Trupps kurz hintereinander aus den Straßen, die zum Wagen führen
    void Welle(Einsatz M, int nr)
    {
        wellen = nr + 1;
        var orte = new List<Vector3>();
        foreach (var k in kreuzungen) orte.AddRange(Plaetze.Um(M, k, 9, 9, 6, p => Plaetze.Flach(p, wagen) is >= 28 and <= 70));
        nach.Reihe(orte, M.Staerke(nr == 2 ? 3 : 4), i => nr == 2 && i == 0 ? "schwer" : nr == 1 && i == 0 ? "schild"
            : nr == 0 && i == 3 ? "schuetze" : i % 3 == 2 ? "sturm" : "soldat", "finale", "finale");
        if (nr > 0) M.Tipp(nr == 1 ? "Zweiter Trupp, mit Schild" : "Letzter Trupp, ein Schwerer vorneweg", 2.4f);
    }

    public override void Schritt(Einsatz M, float dt)
    {
        if (!finale)
        {
            if ((jagd -= dt) > 0) return;
            jagd = JAEGER_ALLE;
            Verfolger(M);
            return;
        }
        nach.Schritt(dt);
        sender.laeuft = Mathf.Clamp(M.Kette.Aktuell?.Fortschritt ?? 1, .05f, .99f);
        if ((takt -= dt) > 0) return;
        takt = .2f;
        int lebend = Plaetze.Gegnerzahl();
        if (!vorbei && lebten > 0 && lebend == 0 && wellen >= 3 && nach.Wartend == 0)
        {
            vorbei = true;
            M.Tipp("Die Straße gehört uns.", 2);
            verkehr.Neu().Sag(Funkverkehr.ZENTRALE, "Ida, Meldung.", 1)
                .Sag(Funkverkehr.ZENTRALE, "Ida? Du musst nichts sagen. Drück nur kurz die Taste.")
                .Sag("Mara", "Der Sender läuft. Gib mir noch einen Moment.");
        }
        lebten = lebend;
    }
}
