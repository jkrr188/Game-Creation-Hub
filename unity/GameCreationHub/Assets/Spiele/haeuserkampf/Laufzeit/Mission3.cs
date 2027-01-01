using System.Collections.Generic;
using Kampf;
using UnityEngine;

/// Mission 3 „Zwei Zünder“: zwei Sprengsätze in Parallelstraßen binnen vier Minuten entschärfen (je E 4 s halten, Reihenfolge
/// frei, ein Treffer bricht ab). Nach dem ersten rücken zwei Trupps aus den Querstraßen an. Läuft die Uhr ab, geht hoch,
/// was noch scharf ist. Ablauf aus games/haeuserkampf/missionen/m3.js.
/// Ruhe: Sind beide stumm, zieht der KORDON ab, und der Weg zurück führt an den Gefallenen vorbei
public class Mission3 : Mission
{
    const int MAX = 12; // so viele Gegner höchstens gleichzeitig
    static readonly string[] IDS = { "auto", "sperre" };
    readonly Vector3[] orte = new Vector3[2];
    readonly Sprengsatz[] zuender = new Sprengsatz[2];
    Funkverkehr funk;

    public override void Aufbau(Einsatz M)
    {
        funk = new Funkverkehr(M);
        var k = M.Karte;
        var kreuzungen = Plaetze.Kreuzungen(k);
        var dinge = Plaetze.Dinge("zuender");
        for (int i = 0; i < 2; i++)
        {
            // Ersatz: zwischen zwei Querstraßen, der zweite Zünder eine Straße weiter
            var ersatz = kreuzungen[Mathf.Min(i, kreuzungen.Count - 1)] + new Vector3(0, 0, 22);
            orte[i] = Plaetze.Merke(M, IDS[i], 2.4f, ersatz);
            Lege(M, i, dinge);
        }
        M.Merkort("start", k.start, 4);
        Plaetze.Posten(M, "wache0", orte[0], Mathf.Min(M.Staerke(5), 6), 8, i => i == 2 ? "schuetze" : i == 3 ? "sturm" : "soldat");
        Plaetze.Posten(M, "wache1", orte[1], Mathf.Min(M.Staerke(5), 6), 8, i => i == 0 ? "schwer" : i == 2 ? "schild" : i == 3 ? "sturm" : "soldat");
        funk.Sag("Mara", "Vier Minuten, zwei Zünder. Schalt erst die Wachen aus, dann ruhige Hände.", 1.5f)
            .Sag(Funkverkehr.KORDON, "Posten Zwei an Zentrale. Was steht hier eigentlich in der Kiste?", 6)
            .Sag(Funkverkehr.ZENTRALE, "Nicht anfassen. Stehen bleiben.");
        M.Nach(9, () => M.Tipp("Treffer bricht das Entschärfen ab"));
    }

    void Lege(Einsatz M, int nr, List<Plaetze.Ding> dinge)
    {
        var ort = orte[nr] + Vector3.up * .12f;
        float yaw = Plaetze.Blick(orte[nr], M.Karte.start);
        float nah = 4;
        foreach (var d in dinge)
        {
            float weg = Plaetze.Flach(d.ort, orte[nr]);
            if (weg >= nah) continue;
            nah = weg;
            ort = d.ort;
            yaw = d.yaw;
        }
        var z = zuender[nr] = Sprengsatz.Stelle(M, IDS[nr], ort, yaw, nr == 0 ? Wagen(ort) : null);
        z.Entschaerft += () => Entschaerft(M, nr);
    }
    static Fahrzeug Wagen(Vector3 ort)
    {
        Fahrzeug best = null;
        float nah = 3;
        foreach (var f in Object.FindObjectsByType<Fahrzeug>(FindObjectsSortMode.None))
        {
            float weg = Plaetze.Flach(f.transform.position, ort);
            if (f.Lebt && weg < nah) { nah = weg; best = f; }
        }
        return best;
    }

    void Entschaerft(Einsatz M, int nr)
    {
        M.Melde("Zünder entschärft");
        if (!M.Laeuft || !zuender[1 - nr].Scharf) return;
        M.Heile(40);
        M.Munition();
        Flanke(M, orte[1 - nr]);
    }

    /// Zwei Trupps aus den Querstraßen nördlich und südlich des Zünders, der noch scharf ist
    void Flanke(Einsatz M, Vector3 ziel)
    {
        float? nord = null, sued = null;
        foreach (float z in M.Karte.quer)
        {
            if (z > ziel.z + 6 && (nord == null || z < nord)) nord = z;
            if (z < ziel.z - 6 && (sued == null || z > sued)) sued = z;
        }
        int trupps = 0;
        foreach (var quer in new[] { nord, sued })
        {
            if (quer is not { } z) continue;
            var plaetze = new List<Vector3>();
            foreach (int seite in new[] { -1, 1 }) plaetze.AddRange(Plaetze.Um(M, new Vector3(ziel.x + seite * 16, 0, z), 16, 6, 12));
            int platz = (MAX - Plaetze.Gegnerzahl()) / (trupps == 0 && sued != null && nord != null ? 2 : 1);
            int n = Mathf.Min(M.Staerke(3), platz);
            if (n < 1 || plaetze.Count == 0) continue;
            if (Plaetze.Trupp(M, "flanke" + trupps, plaetze, n, i => i == 2 ? "sturm" : "soldat") > 0) trupps++;
        }
        if (trupps == 0) return;
        funk.Neu(true).Sag("Mara", "Einer ist stumm. Da kommen welche aus den Querstraßen – lauf zum anderen.")
            .Sag(Funkverkehr.IDA, "Da stehen noch Leute von uns an der Ladung! Wer holt die raus?", 3);
    }

    public override void Phase(string ziel, Einsatz M)
    {
        if (ziel != "zurueck") return;
        M.Ring("start");
        Funkverkehr.Rueckzug(M);
        funk.Neu().Sag(Funkverkehr.IDA, "Alle zurück. Das waren Sprengladungen, und die Posten wussten nichts davon.", .8f)
            .Sag("Mara", "Die standen daneben und wussten es nicht.", 1)
            .Sag("Tilo", "Hätten sie auf uns geschossen? Ja. Also hör auf damit.")
            .Sag("Mara", "Ich hab nur gesagt, dass sie es nicht wussten.", 1);
    }
}
