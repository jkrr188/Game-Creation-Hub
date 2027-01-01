using System.Collections.Generic;
using Kampf;
using Brett = Kampf.Lage; // Motocross hat eine eigene Klasse „Lage“
using UnityEngine;

/// Mission 2 „Maras Stimme“: bei Nacht zum besetzten Haus, es räumen, Mara oben befreien (E halten) und sie zum Abholpunkt
/// bringen. Nach der Befreiung liegt der Zwischenstand, dann kommen Jäger von der Straße. Stirbt Mara, ist der Einsatz
/// gescheitert. Ablauf und Texte aus games/haeuserkampf/missionen/m2.js.
public class Mission2 : Mission
{
    const int MAX = 12; // so viele Gegner höchstens gleichzeitig
    Vector3 tuer, zelle;
    Begleiter mara;
    bool unterwegs;
    float mahnung = 6;

    public override void Aufbau(Einsatz M)
    {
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
        M.Nach(1.5f, () => M.Funk("Tilo", "Tilo hier, ich warte am Wagen. Mara ist oben im Haus. Geh leise rein, dann sterben weniger."));
    }

    public override void Phase(string ziel, Einsatz M)
    {
        switch (ziel)
        {
            case "haus":
                if (M.Lebend("og") == 0) M.Erfuelle("haus"); // schon von draußen erledigt
                break;
            case "befreien":
                M.Nach(.5f, () => M.Tipp("E halten: Mara losbinden"));
                break;
            case "begleiten":
                unterwegs = true;
                if (mara) mara.folgt = Brett.spieler.Koerper;
                M.Heile(40);
                M.Munition();
                Jaeger(M);
                M.Funk("Mara", "Du bist da. Ich hab sie schreien hören. Geh vor, ich bleibe dicht hinter dir.");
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
        M.Funk("Mara", "Nicht so schnell! Meine Beine wollen noch nicht.");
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
