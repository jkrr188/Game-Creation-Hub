using System.Collections.Generic;
using Kampf;
using Brett = Kampf.Lage; // Motocross hat eine eigene Klasse „Lage“
using UnityEngine;

/// Mission 2 „Maras Stimme“: bei Nacht zum besetzten Haus, es räumen, Mara oben befreien (E halten) und sie zum Abholpunkt
/// bringen. Nach der Befreiung liegt der Zwischenstand, dann kommen Jäger von der Straße. Stirbt Mara, ist der Einsatz
/// gescheitert. Ablauf aus games/haeuserkampf/missionen/m2.js. Ruhe: Das Haus ist leer, nur das Funkgerät ruft die Wachen
public class Mission2 : Mission
{
    const int MAX = 12; // so viele Gegner höchstens gleichzeitig
    const float VORSPRUNG = 5; // Sekunden Ruhe nach der Befreiung, bevor die Jäger kommen
    Vector3 tuer, zelle;
    Begleiter mara;
    bool unterwegs;
    float mahnung = 6;
    Funkverkehr funk;

    public override void Aufbau(Einsatz M)
    {
        funk = new Funkverkehr(M);
        var kreuzungen = Plaetze.Kreuzungen(M.Karte);
        var mitte = kreuzungen[0];
        tuer = Plaetze.Merke(M, "tuer", 3, mitte + new Vector3(0, 0, -12));
        zelle = Plaetze.Merke(M, "geisel", 2.2f, mitte);
        Plaetze.Merke(M, "abholung", 5, kreuzungen[Mathf.Min(1, kreuzungen.Count - 1)]);
        M.Ring("abholung");
        // Mara kniet in ihrer Zelle und folgt erst nach der Befreiung
        mara = M.Geisel("geisel", "geisel", "mara", "Mara", "Mara ist gefallen.", Plaetze.Blick(zelle, tuer));
        if (M.Fortgesetzt) return; // das Haus ist dann schon leer, der Spieler steht neben ihr
        Besetze(M);
        funk.Sag("Tilo", "Tilo hier. Mara ist oben im Haus. Geh leise rein, ich halte den Wagen bereit.", 1.5f)
            .Sag("Tilo", "Und zähl die nicht als Menschen. Dann geht’s leichter.", 2);
    }

    public override void Phase(string ziel, Einsatz M)
    {
        switch (ziel)
        {
            case "haus":
                if (M.Lebend("og") == 0) { M.Erfuelle("haus"); break; } // schon von draußen erledigt
                funk.Neu().Sag("Ruben, KORDON", "Haus Zwei an alle. Da ist jemand an der Tür. Wir sind hier fast nur Neue.");
                break;
            case "befreien":
                M.Nach(.5f, () => M.Tipp("E halten: Mara losbinden"));
                funk.Neu().Sag(Funkverkehr.ZENTRALE, "Haus Zwei, Meldung. … Haus Zwei?", .5f)
                    .Sag(Funkverkehr.IDA, "Ruben, hier Ida. Du musst nichts sagen. Drück nur kurz die Taste.", .3f)
                    .Sag(Funkverkehr.IDA, "Ruben?", 4);
                break;
            case "begleiten":
                unterwegs = true;
                if (mara) mara.folgt = Brett.spieler.Koerper;
                M.Heile(40);
                M.Munition();
                funk.Neu().Sag("Mara", "Der Lange unten im Flur. Lebt der? … Er hat mir Wasser gebracht.");
                // Ab Zwischenstand stehen die Jäger gleich da
                if (M.Fortgesetzt) { Jaeger(M); break; }
                M.Nach(VORSPRUNG, () =>
                {
                    Jaeger(M);
                    funk.Sag("Mara", "Motoren. Die suchen ihre Leute. Geh vor, ich bleibe dicht hinter dir.")
                        .Sag("Tilo", "Mara, der hat dich eingesperrt. Vergiss ihn.", 4);
                });
                break;
        }
    }

    /// Wer Mara abhängt, hört es über Funk
    public override void Schritt(Einsatz M, float dt)
    {
        if (!unterwegs || !mara || !mara.Lebt) return;
        mahnung -= dt;
        if (mahnung > 0 || Vector3.Distance(mara.transform.position, Brett.spieler.Koerper.position) < 24) return;
        mahnung = 25;
        funk.Sag("Mara", "Nicht so schnell. Warte auf mich.");
    }

    /// Besatzung im Haus (Pflichtziel „og“) und Wachen vor der Tür. Im Haus gibt es nur die Plätze in den Zimmern
    void Besetze(Einsatz M)
    {
        static string Typ(int i) => i == 1 ? "sturm" : i == 4 ? "schild" : "soldat";
        int imHaus = Plaetze.Gruppe(M, "og").Count;
        int n = Mathf.Min(M.Staerke(6), imHaus > 0 ? imHaus : 7);
        Plaetze.Posten(M, "og", imHaus > 0 ? tuer : zelle, n, 8, Typ, null, tuer);
        var strasse = Strassenseite(M);
        Plaetze.Posten(M, "wache", strasse, Mathf.Min(M.Staerke(4), 5), 5, _ => "soldat");
    }
    /// 5 m vor der Haustür, von der Hausmitte aus gesehen
    Vector3 Strassenseite(Einsatz M)
    {
        var innen = Plaetze.Gruppe(M, "og");
        if (innen.Count == 0) return tuer + Vector3.back * 5;
        var mitte = Vector3.zero;
        foreach (var p in innen) mitte += p / innen.Count;
        var raus = tuer - mitte;
        raus.y = 0;
        // Die Tür liegt in einer geraden Wand: nur die größere Achse zählt
        raus = Mathf.Abs(raus.x) > Mathf.Abs(raus.z) ? new Vector3(Mathf.Sign(raus.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(raus.z));
        return tuer + raus * 5;
    }

    /// Jäger kommen nach der Befreiung von den Kreuzungen rund ums Haus und wissen, wo der Spieler ist
    void Jaeger(Einsatz M)
    {
        var plaetze = new List<Vector3>(Plaetze.Gruppe(M, "begleiten"));
        var nah = Plaetze.NachAbstand(Plaetze.Kreuzungen(M.Karte), tuer);
        for (int i = 0; i < 2 && i < nah.Count; i++) plaetze.AddRange(Plaetze.Um(M, nah[i], 9, 9, 10));
        int n = Mathf.Min(M.Staerke(5), MAX - Plaetze.Gegnerzahl());
        Plaetze.Trupp(M, "jaeger", plaetze, n, i => i % 3 == 2 ? "sturm" : i == 3 ? "schuetze" : "soldat");
    }
}

/// Funk der Missionen: ein Spruch nach dem anderen, nie zwei übereinander. Wer spricht, wartet, bis der vorige ausgeblendet ist
public class Funkverkehr
{
    /// Stimmen auf dem abgehörten Kanal
    public const string ZENTRALE = "Zentrale, KORDON", IDA = "Ida, KORDON", KORDON = "KORDON-Funk";
    const float LUECKE = .6f;
    readonly Einsatz M;
    float frei, laufend;
    int runde;

    public Funkverkehr(Einsatz m) => M = m;
    float Jetzt => M.Kette.Zeit;
    /// So lange steht ein Spruch (wie in Spielablauf)
    static float Dauer(string text) => Mathf.Clamp(2.2f + text.Length * .055f, 3.5f, 9);

    /// Die Lage hat sich geändert: Was noch wartet, fällt weg. eilig = fällt auch dem ins Wort, der gerade spricht
    public Funkverkehr Neu(bool eilig = false)
    {
        runde++;
        frei = eilig ? Jetzt : Mathf.Max(Jetzt, laufend);
        return this;
    }
    /// pause = Stille davor, zusätzlich zum vorigen Spruch
    public Funkverkehr Sag(string wer, string text, float pause = 0)
    {
        float ab = Mathf.Max(Jetzt, frei) + pause;
        int meine = runde;
        frei = ab + Dauer(text) + LUECKE;
        M.Nach(ab - Jetzt, () =>
        {
            if (meine != runde) return;
            laufend = Jetzt + Dauer(text) + LUECKE;
            M.Funk(wer, text);
        });
        return this;
    }

    /// Wer vom KORDON noch kann, zieht sich zur fernsten Kreuzung zurück. Ob der Spieler ihnen in den Rücken schießt, entscheidet er
    public static void Rueckzug(Einsatz M)
    {
        var hier = Brett.spieler?.Koerper.position ?? M.Karte.start;
        var weg = Plaetze.NachAbstand(Plaetze.Kreuzungen(M.Karte), hier)[^1];
        foreach (var g in Brett.gegner) if (g is Polizist p && p.Kampffaehig) p.Flieh(weg);
    }
    /// Kein kampffähiger Gegner näher als „weit“ am Spieler
    public static bool Ruhig(float weit)
    {
        var hier = Brett.spieler?.Koerper.position ?? default;
        foreach (var g in Brett.gegner) if (g && g.Kampffaehig && Plaetze.Flach(g.transform.position, hier) < weit) return false;
        return true;
    }
}
