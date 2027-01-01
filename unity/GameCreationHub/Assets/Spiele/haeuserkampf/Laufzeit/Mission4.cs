using System;
using System.Collections.Generic;
using Kampf;
using UnityEngine;

/// Mission 4 „Der Kessel hält“: die große Kreuzung drei Minuten halten (14 m, höchstens 10 s am Stück draußen). 20 s
/// Vorbereitung, dann vier Wellen aus wechselnden Straßen; Welle 2 flankiert durch ein Haus, Welle 3 bringt Rammtrupp und
/// Schildträger, Welle 4 kommt von allen Seiten. Ablauf aus games/haeuserkampf/missionen/m4.js.
/// Ruhe: Danach zieht der KORDON ab. Eine halbe Minute ohne Gegner, auf dem Funk zählen sie durch
public class Mission4 : Mission
{
    const float RADIUS = 14;
    class Gruppe { public string seite; public int zahl; public Func<int, string> typ; }
    class Welle { public float ab; public string text; public Gruppe[] gruppen; }

    static string Normal(int i) => i % 4 == 3 ? "sturm" : "soldat";
    static string MitSchwerem(int i) => i == 0 ? "schwer" : i == 2 ? "schild" : Normal(i);
    static string MitSchuetze(int i) => i == 1 ? "schuetze" : Normal(i);
    static string MitSchild(int i) => i == 0 ? "schild" : Normal(i);
    static Gruppe G(string seite, int zahl, Func<int, string> typ) => new() { seite = seite, zahl = zahl, typ = typ };
    static readonly Welle[] WELLEN =
    {
        new() { ab = 20, text = "Welle 1 – sie kommen von Norden", gruppen = new[] { G("nord", 6, Normal) } },
        new() { ab = 60, text = "Welle 2 – von Osten und aus dem Haus", gruppen = new[] { G("ost", 5, MitSchuetze), G("haus", 3, _ => "sturm") } },
        new() { ab = 100, text = "Welle 3 – von Süden, mit Rammtrupp", gruppen = new[] { G("sued", 7, MitSchwerem) } },
        new()
        {
            ab = 140, text = "Letzte Welle – von allen Seiten",
            gruppen = new[] { G("nord", 3, MitSchild), G("west", 3, MitSchwerem), G("sued", 3, MitSchuetze), G("ost", 3, Normal) },
        },
    };

    Vector3 mitte;
    Nachrueck wellen;
    Funkverkehr funk;
    bool ruhe;

    public override void Aufbau(Einsatz M)
    {
        funk = new Funkverkehr(M);
        mitte = Plaetze.Merke(M, "kreuzung", RADIUS, Plaetze.Kreuzungen(M.Karte)[0]);
        M.Ring("kreuzung");
        wellen = Plaetze.Nachrueck(M);
        // Zwei Munitionskisten in der Stellung: im Vorbeigehen auffüllen, danach 25 s Pause
        var kisten = Plaetze.Dinge("munition");
        if (kisten.Count == 0)
            foreach (int s in new[] { -1, 1 }) kisten.Add(new Plaetze.Ding { ort = mitte + new Vector3(3.6f * s, 0, -1.2f * s), yaw = 20 * s });
        foreach (var k in kisten) Munitionskiste.Stelle(M, k.ort, k.yaw);
        for (int i = 0; i < WELLEN.Length; i++)
        {
            int nr = i;
            M.Nach(WELLEN[i].ab, () => Starte(M, nr));
        }
        funk.Sag("Mara", "Noch 20 Sekunden. Drei Minuten, dann stehen hinter dir die Barrikaden.", 1.5f);
        M.Nach(9, () => M.Tipp("Munition liegt an den grünen Kisten"));
    }

    public override void Schritt(Einsatz M, float dt) => wellen.Schritt(dt);

    public override void Phase(string ziel, Einsatz M)
    {
        if (ziel != "stille") return;
        ruhe = true;
        wellen.Leere();
        Funkverkehr.Rueckzug(M);
        funk.Neu().Sag(Funkverkehr.ZENTRALE, "Abzählen. Trupp Eins?", 2)
            .Sag(Funkverkehr.KORDON, "Trupp Eins, drei Mann. Wir waren acht.")
            .Sag(Funkverkehr.ZENTRALE, "Trupp Zwei? … Trupp Zwei?", .5f)
            .Sag(Funkverkehr.IDA, "Lass gut sein. Da kommt nichts mehr.", 1);
        int zahl = M.Zaehler.abschuesse;
        if (zahl > 1) funk.Sag("Tilo", $"{zahl} Stück. Ich hab mitgezählt.", .5f).Sag("Mara", "Stück, sagt er.");
    }

    void Starte(Einsatz M, int nr)
    {
        if (ruhe) return; // neu geladen, als schon alles vorbei war
        var w = WELLEN[nr];
        string text = w.text;
        foreach (var g in w.gruppen)
        {
            var plaetze = Plaetze.Gruppe(M, "w" + nr + g.seite);
            string seite = g.seite;
            if (plaetze.Count == 0 && seite == "haus")
            {   // ohne offenes Haus kommt die Flanke aus dem Westen
                seite = "west";
                text = "Welle 2 – von Osten und Westen";
            }
            if (plaetze.Count == 0) plaetze = Strasse(M, seite);
            wellen.Reihe(plaetze, M.Staerke(g.zahl), g.typ, "w" + nr + g.seite, "welle");
        }
        M.Tipp(text, 2.8f);
        M.Melde($"Welle {nr + 1} von {WELLEN.Length}");
        if (nr == 1) funk.Sag("Tilo", "Weiter so. Ich zähl mit.", 8).Sag("Mara", "Lass das, Tilo.");
        if (nr == 2) funk.Sag(Funkverkehr.KORDON, "Zentrale, die Hälfte hier ist seit Montag dabei. Die laufen einfach geradeaus.", 8);
        if (nr == WELLEN.Length - 1)
            funk.Neu(true).Sag("Mara", "Sie kommen von überall. Nur noch diese eine Welle – halt durch!")
                .Sag(Funkverkehr.IDA, "Die vor uns sind alle weg. Ich geh da nicht rein.", 3)
                .Sag(Funkverkehr.ZENTRALE, "Das ist ein Befehl, Ida.");
    }
    /// Ersatz: 40 m die Straße hinunter
    List<Vector3> Strasse(Einsatz M, string seite)
    {
        var r = seite switch { "nord" => Vector3.forward, "sued" => Vector3.back, "west" => Vector3.left, _ => Vector3.right };
        var l = Plaetze.Um(M, mitte + r * 40, 10, 10, 18, p => Plaetze.Flach(p, mitte) > RADIUS + 14);
        if (l.Count == 0) l.Add(mitte + r * 30);
        return l;
    }
}
