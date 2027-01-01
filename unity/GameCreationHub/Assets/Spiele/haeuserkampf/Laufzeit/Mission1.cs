using System.Collections.Generic;
using Kampf;
using Brett = Kampf.Lage; // Motocross hat eine eigene Klasse „Lage“
using UnityEngine;

/// Mission 1 „Erste Barrikade“: zwei Straßenabschnitte räumen, den Gegenangriff an der Kreuzung abwehren, zum
/// Sammelpunkt am Nordende. Ablauf und Plätze aus games/haeuserkampf/missionen/m1.js.
/// Ruhe nach dem Gefecht: zurück zu den Gefallenen, einem das Funkgerät abnehmen. Ab da hört man den KORDON mit
public class Mission1 : Mission
{
    Karte.Abschnitt a1, a2;
    readonly HashSet<string> gesetzt = new();
    Funkverkehr funk;

    public override void Aufbau(Einsatz M)
    {
        funk = new Funkverkehr(M);
        var teile = M.Karte.Abschnitte(M.Karte.start.x);
        a1 = teile[0];
        a2 = teile[Mathf.Min(1, teile.Count - 1)];
        M.Merkort("abschnitt1", a1.Mitte);
        M.Merkort("abschnitt2", a2.Mitte);
        M.Merkort("funkgeraet", a2.Mitte); // bis feststeht, wer dort liegt
        M.Merkort("kreuzung", new Vector3(a2.x, 0, a2.z1 + M.Karte.halb));
        M.Merkort("sammelpunkt", M.Karte.Ziel("sammeln") ?? new Vector3(a2.x, 0, teile[^1].z1 + M.Karte.halb), 4);
        M.Ring("sammelpunkt");
        // Beide Abschnitte stehen von Anfang an, niemand taucht vor den Augen des Spielers auf.
        // Ab Zwischenstand setzen die Phasen nur noch, was dann gebraucht wird
        if (M.Fortgesetzt) return;
        Besetze(M, a1, "a1");
        Besetze(M, a2, "a2");
        funk.Sag("Mara", "Hier Mara. Drei Jahre treten die uns die Türen ein. Hol uns die Straße zurück.", 1.5f);
        M.Nach(9.5f, () => M.Tipp("Umschalt, dann C: rutschen"));
        M.Nach(19, () => M.Tipp("Beim Zielen Q und E: lehnen"));
    }

    public override void Phase(string ziel, Einsatz M)
    {
        switch (ziel)
        {
            case "abschnitt1":
                if (!gesetzt.Contains("a1")) Besetze(M, a1, "a1");
                if (M.Lebend("a1") == 0) M.Erfuelle("abschnitt1"); // kein freier Platz auf der Straße
                break;
            case "abschnitt2":
                if (!gesetzt.Contains("a2")) Besetze(M, a2, "a2");
                if (M.Lebend("a2") == 0) { M.Erfuelle("abschnitt2"); break; } // schon aus der Ferne erledigt
                M.Heile(40);
                M.Munition();
                funk.Neu().Sag("Mara", "Vorn steht ein Schildträger. Triff ihn von der Seite – oder wenn er schießt.")
                    .Sag("Mara", "Und schau nicht hin. Das sind Uniformen, mehr nicht.", 1);
                M.Nach(8, () => M.Tipp("E: Waffenschrank"));
                break;
            case "konter":
                Gegenangriff(M);
                if (M.Lebend("konter") == 0) { M.Erfuelle("konter"); break; }
                funk.Neu(true).Sag("Mara", "Sie kommen aus den Seitenstraßen! Ein Glas blitzt – das ist ihr Scharfschütze. Runter!");
                M.Heile(40);
                M.Munition();
                break;
            case "funkgeraet":
                M.Merkort("funkgeraet", Gefallener(M));
                funk.Neu().Sag("Mara", "Das war’s. Nimm einem von denen das Funkgerät ab, dann hören wir mit.", .3f)
                    .Sag(Funkverkehr.ZENTRALE, "Streife Vier, Meldung. … Streife Vier?")
                    .Sag(Funkverkehr.ZENTRALE, "Streife Vier, hört ihr mich?", 4);
                break;
            case "sammeln":
                funk.Neu().Sag(Funkverkehr.IDA, "Hier Ida. Lenz geht nicht ran. Das ist heute sein erster Abend.", .3f)
                    .Sag("Mara", "Hör da nicht hin. Warte, bei mir ist wer an der Tür. Macht ohne mich wei—");
                break;
        }
    }
    /// Wer noch in Abschnitt 2 liegt, am nächsten an dessen Mitte; sonst einer vom Gegenangriff
    Vector3 Gefallener(Einsatz M)
    {
        foreach (string tag in new[] { "a2", "konter" })
        {
            Vector3? best = null;
            foreach (var g in M.Trupp(tag))
            {
                if (!g || g.Lebt) continue;
                var p = g.koerper && g.koerper.Kopf ? g.koerper.Kopf.position : g.transform.position;
                if (best == null || Plaetze.Flach(p, a2.Mitte) < Plaetze.Flach(best.Value, a2.Mitte)) best = p;
            }
            if (best is { } hier) return hier;
        }
        return a2.Mitte;
    }

    /// Der erste Abschnitt schaut meist weg (der Spieler hat den ersten Schuss), der zweite erwartet ihn
    /// mit Rammtrupp und Schildträger. Zuerst die Plätze aus dem Browser-Spiel, bei mehr Gegnern sucht die Karte weiter
    void Besetze(Einsatz M, Karte.Abschnitt a, string tag)
    {
        gesetzt.Add(tag);
        bool zweiter = tag == "a2";
        var fest = M.Karte.gegner.FindAll(g => g.gruppe == tag);
        var da = new List<Vector3>();
        int n = M.Staerke(5);
        for (int i = 0; i < n; i++)
        {
            string typ = zweiter && i == 1 ? "schwer" : zweiter && i == 2 ? "schild" : i == 3 ? "sturm" : "soldat";
            float yaw = (zweiter ? 180 : 0) + ((float)M.Zufall.NextDouble() - .5f) * (zweiter ? 50 : 100);
            Vector3? ort;
            if (i < fest.Count) { typ = fest[i].typ; ort = fest[i].ort; yaw = fest[i].yaw; }
            else ort = M.Karte.Deckungsplatz(M.Zufall, a, zweiter ? .05f : .4f, zweiter ? .85f : 1, da);
            if (ort is not { } p) continue;
            da.Add(p);
            M.Stelle(new Aufstellung { typ = typ, ort = p, yaw = yaw, halten = true, trupp = tag, tag = tag });
        }
    }

    /// Ein Trupp aus den Seitenstraßen an der Kreuzung. Er weiß, wo der Spieler ist, steht aber erst hinter den Hausecken
    void Gegenangriff(Einsatz M)
    {
        gesetzt.Add("konter");
        var k = M.Karte;
        float kreuz = a2.z1 + k.halb;
        var spieler = Brett.spieler.Koerper.position;
        var fest = k.gegner.FindAll(g => g.gruppe == "konter");
        var neben = System.Array.FindAll(k.laengs, x => Mathf.Abs(x - a2.x) > 1);
        int n = M.Staerke(6);
        for (int i = 0; i < n; i++)
        {
            string typ = i == 0 ? "schwer" : i == 3 ? "schuetze" : i % 3 == 2 ? "sturm" : "soldat";
            Vector3? ort = i < fest.Count ? fest[i].ort : null;
            // Steht der Spieler im Weg oder sieht den Platz, wird ein anderer gesucht
            if (ort is { } f && !Verdeckt(f, spieler)) ort = null;
            for (int t = 0; t < 24 && ort == null; t++)
            {
                float Z() => (float)M.Zufall.NextDouble();
                bool ecke = neben.Length > 0 && t % 2 == 1;
                float x = ecke ? neben[M.Zufall.Next(neben.Length)] + (Z() - .5f) * 4 : a2.x + (Z() < .5f ? -1 : 1) * (24 + Z() * 24);
                float z = ecke ? kreuz + (Z() < .5f ? -1 : 1) * (9 + Z() * 8) : kreuz + (Z() - .5f) * 5;
                x = Mathf.Clamp(x, k.grenze.min.x + 5, k.grenze.max.x - 5);
                z = Mathf.Clamp(z, k.grenze.min.z + 5, k.grenze.max.z - 5);
                var p = new Vector3(x, 0, z);
                if (k.Frei(x, z) && (Verdeckt(p, spieler) || t > 16 && Vector3.Distance(p, spieler) > 30)) ort = p;
            }
            if (ort is not { } hier) continue;
            float yaw = Mathf.Atan2(a2.x - hier.x, kreuz - hier.z) * Mathf.Rad2Deg;
            M.Stelle(new Aufstellung { typ = typ, ort = hier, yaw = yaw, alarm = true, jagt = true, trupp = "konter", tag = "konter" });
        }
    }
    static bool Verdeckt(Vector3 p, Vector3 spieler) =>
        Vector3.Distance(p, spieler) > 18 && Physics.Linecast(p + Vector3.up * 1.6f, Brett.spieler.Auge, Ebene.WELT, QueryTriggerInteraction.Ignore);
}
