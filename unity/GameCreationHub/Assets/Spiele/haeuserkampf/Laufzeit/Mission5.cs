using System.Collections.Generic;
using Kampf;
using UnityEngine;
using Brett = Kampf.Lage; // Motocross hat eine eigene Klasse „Lage“

/// Mission 5 „Drei Kommandanten“: drei Offiziere in drei besetzten Häusern, Reihenfolge frei, je zwei Leibwachen. Sind zwei
/// gefallen, flieht der dritte quer durchs Viertel. Danach zurück zum Ausgangspunkt, Verfolger im Nacken.
/// Ablauf und Texte aus games/haeuserkampf/missionen/m5.js
public class Mission5 : Mission
{
    public override string Szene => Schauplaetze.Hol("M5");
    const int MAX = 12; // so viele Gegner höchstens gleichzeitig
    static readonly string[] IDS = { "offizier1", "offizier2", "offizier3" };

    class Platz
    {
        /// vor der Tür (oder die Kreuzung), Sitz des Offiziers, Platz der Leibwache im Haus
        public Vector3 vor;
        public Vector3? sitz, wache;
    }
    readonly Platz[] plaetze = new Platz[3];
    readonly Gegner[] offiziere = new Gegner[3];
    List<Vector3> kreuzungen;
    Vector3 start;
    bool geflohen;
    float takt;

    public override void Aufbau(Einsatz M)
    {
        kreuzungen = Plaetze.Kreuzungen(M.Karte);
        start = M.Karte.Ziel("start") ?? M.Karte.Ziel("zurueck") ?? M.Karte.start;
        for (int i = 0; i < 3; i++) plaetze[i] = Finde(M.Karte, i);
        M.Merkort("start", start, 4);
        if (!M.Fortgesetzt) M.Nach(1.5f, () => M.Funk("Mara", "Drei Häuser, drei Kommandanten. Ohne sie hört das auf. Es muss doch irgendwann aufhören."));
    }
    /// Platz des Offiziers aus der Straßendatei. Fehlt er, steht er an einer Kreuzung mit Abstand zu den anderen und zum Start
    Platz Finde(Karte k, int nr)
    {
        var haus = k.gegner.FindAll(g => g.gruppe == IDS[nr]);
        int chef = haus.FindIndex(g => g.typ == "schwer");
        if (chef >= 0)
        {
            var p = new Platz { sitz = haus[chef].ort };
            haus.RemoveAt(chef);
            if (haus.Count > 0) p.wache = haus[0].ort;
            var tuer = k.gegner.FindAll(g => g.gruppe == "wache" + nr);
            p.vor = tuer.Count > 0 ? tuer[0].ort : new Vector3(p.sitz.Value.x, 0, p.sitz.Value.z);
            return p;
        }
        foreach (var q in kreuzungen)
        {
            bool gut = Plaetze.Flach(q, start) > 45;
            for (int i = 0; i < nr; i++) gut &= Plaetze.Flach(q, plaetze[i].vor) > 35;
            if (gut) return new Platz { vor = q };
        }
        return new Platz { vor = kreuzungen[nr % kreuzungen.Count] };
    }

    public override void Phase(string ziel, Einsatz M)
    {
        int nr = System.Array.IndexOf(IDS, ziel);
        if (nr >= 0)
        {
            StelleAuf(M, nr);
            // Die dritte Phase läuft als letzte: Erst dann stehen alle Trupps, und die Streife nimmt den Rest
            if (nr == 2 && !M.Fortgesetzt) Streife(M);
            return;
        }
        if (ziel != "zurueck") return;
        M.Ring("start");
        M.Heile(40);
        M.Munition();
        Verfolger(M);
    }

    void StelleAuf(Einsatz M, int nr)
    {
        if (offiziere[nr]) return;
        var p = plaetze[nr];
        string id = IDS[nr], wache = "wache" + nr;
        var ort = p.sitz ?? p.vor;
        if (!p.sitz.HasValue)
            for (int t = 0; t < 12 && !M.Karte.Frei(ort.x, ort.z, .7f); t++)
                ort = p.vor + new Vector3(((float)M.Zufall.NextDouble() - .5f) * 6, 0, ((float)M.Zufall.NextDouble() - .5f) * 6);
        // Nur der Offizier trägt das Ziel, seine Leute zählen nicht mit
        offiziere[nr] = M.Stelle(new Aufstellung { typ = "schwer", ort = ort, yaw = Plaetze.Blick(ort, start), halten = true, trupp = wache, tag = id });
        if (M.Lebend(id) == 0) { M.Erfuelle(id); return; } // der Platz war nicht zu besetzen: Das Ziel darf nicht hängen bleiben
        int frei = MAX - Plaetze.Gegnerzahl();
        if (p.wache is { } w && frei-- > 0) M.Stelle(new Aufstellung { typ = "soldat", ort = w, yaw = Plaetze.Blick(w, p.vor), halten = true, trupp = wache });
        int draussen = Mathf.Min(p.sitz.HasValue ? 1 : 2, frei);
        if (draussen > 0) Plaetze.Posten(M, wache, p.vor, draussen, p.sitz.HasValue ? 3.5f : 5, _ => nr == 1 ? "schild" : "soldat");
    }

    /// Streife an der Kreuzung auf dem Weg vom Start zu den Häusern, nur beim frischen Einsatz
    void Streife(Einsatz M)
    {
        int zahl = Mathf.Min(M.Staerke(3), 3, MAX - Plaetze.Gegnerzahl());
        if (zahl < 1) return;
        Vector3? um = null;
        float best = float.PositiveInfinity;
        foreach (var k in kreuzungen)
        {
            float haus = float.PositiveInfinity;
            foreach (var p in plaetze) haus = Mathf.Min(haus, Plaetze.Flach(p.vor, k));
            float weg = Plaetze.Flach(k, start);
            if (weg < 25 || haus < 12 || weg + haus >= best) continue;
            best = weg + haus;
            um = k;
        }
        if (um is { } hier) Plaetze.Posten(M, "streife", hier, zahl, 5, i => i == 2 ? "sturm" : i == 1 ? "schuetze" : "soldat");
    }

    /// Auf dem Rückweg kommen sie von den nächsten Kreuzungen und wissen, wo der Spieler ist
    void Verfolger(Einsatz M)
    {
        M.Funk("Mara", "Das waren alle drei. Ich dachte, ich freue mich. Raus da, der Rest ist dir auf den Fersen!");
        int zahl = Mathf.Min(M.Staerke(4), MAX - Plaetze.Gegnerzahl());
        var spieler = Brett.spieler?.Koerper.position ?? start;
        var orte = new List<Vector3>();
        foreach (var k in Plaetze.NachAbstand(kreuzungen, spieler).GetRange(0, Mathf.Min(3, kreuzungen.Count)))
            orte.AddRange(Plaetze.Um(M, k, 9, 9, 10, p => Plaetze.Flach(p, spieler) > 20));
        Plaetze.Trupp(M, "verfolger", orte, zahl, i => i % 3 == 2 ? "sturm" : i == 3 ? "schuetze" : "soldat");
    }

    /// Sind zwei Offiziere erledigt, flieht der dritte zu einer fernen Kreuzung, weg vom Spieler
    public override void Schritt(Einsatz M, float dt)
    {
        if (geflohen || (takt -= dt) > 0) return;
        takt = .25f;
        int erledigt = 0;
        foreach (var z in M.Kette.ziele)
            if (z.stand == Zielkette.Stand.Geschafft && System.Array.IndexOf(IDS, z.werte.id) >= 0) erledigt++;
        if (erledigt != 2) return;
        var letzter = System.Array.Find(offiziere, g => g && g.Kaempft);
        if (!letzter) return;
        geflohen = true;
        var hier = letzter.transform.position;
        var spieler = Brett.spieler?.Koerper.position ?? start;
        var weg = kreuzungen.FindAll(k => Plaetze.Flach(k, hier) is >= 50 and <= 110);
        if (weg.Count == 0) weg = kreuzungen;
        weg = Plaetze.NachAbstand(weg, spieler);
        if (letzter is Polizist p) p.Flieh(weg[^1]);
        M.Tipp("Der letzte Kommandant flieht!", 2.8f);
        M.Funk("Tilo", "Der Letzte rennt weg! Lass ihn nicht aus dem Viertel. Tut mir leid. Er darf nicht.");
    }
}
