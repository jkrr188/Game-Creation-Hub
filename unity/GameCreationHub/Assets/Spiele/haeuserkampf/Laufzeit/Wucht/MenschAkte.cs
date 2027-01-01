using Kampf;
using UnityEngine;

/// Eine erfundene Person aus Resources/Wucht/menschen.json
public class MenschPerson
{
    public class Anruf { public string von, text; } // ohne text klingelt es
    public string name, leben, kurz;
    public int alter;
    public Anruf anruf;
    /// Nur bei denen, die in der Geschichte einen Platz haben (Lenz, Ruben, die Offiziere)
    public string mission, tag;
}

/// Ein Name auf der Liste am Schluss. Steht auch im Spielstand
public class MenschEintrag
{
    public const int TOT = 0, VERBLUTET = 1, AM_BODEN = 2, HAENDE = 3, ERGEBEN_LEBT = 4, VERLETZT_LEBT = 5;
    public string name, kurz;
    public int alter, art;
    /// War schon auf einer Liste zu lesen (voriger Versuch ab Zwischenstand)
    public bool gezeigt;
}

/// Was über einen Gegner in der Szene bekannt ist: wer er ist, und wie es ihm ergeht
public class MenschAkte
{
    public readonly MenschPerson person;
    public readonly Gegner gegner;
    /// Fertige Zeilen für die Anzeige, damit beim Zeichnen nichts anfällt
    public readonly string alter, nummer, vorname, ruf;
    public readonly Transform huefte;

    // Verlauf
    public Leidstand stand;
    public float standSeit = -99, trefferZeit = -99, totSeit = -1;
    /// ergab = hatte die Hände schon oben, als ihn der Schuss zu Boden brachte
    public bool letzterVomSpieler, totVomSpieler, gezaehlt, ergab;
    public bool Tot => totSeit >= 0;
    // Anzeige
    public float wieder;
    public bool gewuerfelt;

    public MenschAkte(MenschPerson p, Gegner g, int nr)
    {
        person = p;
        gegner = g;
        alter = p.alter + " Jahre";
        string z = nr % 8 + 1 + "-" + (11 + nr * 37 % 88);
        nummer = "Dienst-Nr. " + z;
        ruf = z;
        int leer = p.name.IndexOf(' ');
        vorname = leer > 0 ? p.name[..leer] : p.name;
        // Hüfte = oberster Körper der Ragdoll; die Laufkapsel der KI bleibt am Ort des Todes stehen
        foreach (var r in g.GetComponentsInChildren<Rigidbody>(true)) if (r.name != "Laufkapsel") { huefte = r.transform; break; }
    }

    public Vector3 Ort => huefte ? huefte.position : gegner.transform.position;
    public Vector3 Kopf => gegner.koerper && gegner.koerper.Kopf ? gegner.koerper.Kopf.position : Ort;
    public bool Liegt => Tot || stand == Leidstand.AmBoden;
}
