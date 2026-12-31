using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

public partial class Rivale
{
    internal Motorrad rad; internal Fahrer fahrer; internal Lage vor, nun, bild; internal Renderer[] wirft, schilder; internal float wartet, abstand; internal bool sichtbar = true, schatten = true, schild = true; internal readonly Dreck.Spur dreckspur = new();
}

namespace Mx
{
/// Anzeige des Fahrerfelds: Kopien von Motorrad und Fahrer aus der Szene in eigenen Farben, dazu Staub und Motoren.
/// Was weit weg oder hinter der Kamera ist, wird seltener bewegt und wirft keinen Schatten
public partial class Feld
{
    public const int TOENE = 3; const float SCHATTEN = 65, MITTE = 18, SCHILD = 55, WEIT = 380; // MITTE: ab hier kann sein langer Schatten in die dritte Schattenstufe reichen
    /// Lautstärke der Gegner, 0 … 1
    public float laut = .7f;
    Transform eltern; Dreck dreck; Camera kamera; Fernklang[] toene; bool gebaut, geht = true; Vector3 ohrAlt, ohrTempo; bool ohrDa;

    partial void Merke(Rivale r, bool neu) { var l = Lage.Von(r.b); r.vor = neu ? l : r.nun; r.nun = l; if (neu) r.dreckspur.da = false; }

    /// Jedes Bild. t = Anteil zwischen zwei Rechenschritten 0 … 1
    public void Zeige(float t, float dt)
    {
        if (!gebaut && !Baue()) return; if (!kamera) kamera = Camera.main; if (!kamera) return;
        var k = kamera.transform; var auge = k.position; var blick = k.forward;
        for (int i = 0; i < alle.Count; i++)
        {
            var r = alle[i]; if (!r.rad) continue; r.bild = Lage.Zwischen(r.vor, r.nun, t); var weg = r.bild.ort - auge; r.abstand = weg.magnitude;
            bool da = !r.weg && r.abstand < WEIT; if (da != r.sichtbar) { r.sichtbar = da; r.rad.gameObject.SetActive(da); r.fahrer.gameObject.SetActive(da); } if (!da) continue;
            bool schatten = r.abstand < (r.schatten ? SCHATTEN + 5 : SCHATTEN); if (schatten != r.schatten) { r.schatten = schatten; foreach (var x in r.wirft) Fuhrpark.Wirf(x, schatten); }
            if (schatten && r.abstand > MITTE) Schattentakt.Bewegt = true;
            bool schild = r.abstand < (r.schild ? SCHILD + 5 : SCHILD); if (schild != r.schild) { r.schild = schild; foreach (var x in r.schilder) x.enabled = schild; }
            r.rad.Zeige(r.bild, dt); r.wartet += dt;
            // Der Fahrer ist der teure Teil: im Bild nah jedes Mal, weiter weg jedes zweite oder vierte, hinter der Kamera kaum
            bool imBild = r.abstand < 10 || Vector3.Dot(weg, blick) > r.abstand * .35f; int takt = r.bild.sturz || r.nun.sturz != r.vor.sturz ? 1 : !imBild ? 12 : r.abstand < 40 ? 1 : r.abstand < 110 ? 2 : 4;
            if ((Time.frameCount + i) % takt == 0) { r.fahrer.Zeige(r.bild, Mathf.Min(r.wartet, .1f)); r.wartet = 0; }
            if (dreck) { dreck.Gegner(r.dreckspur, r.b, r.bild, r.abstand, r.landung, dt); if (r.b.boden) r.landung = 0; }
        }
        Klinge(k, dt);
    }

    bool Baue()
    {
        if (!geht) return false; var spiel = Object.FindAnyObjectByType<Motocross>(); var rad = spiel ? spiel.rad : null; if (!rad) return false;
        // Liegt der Spieler gerade am Boden, hängt sein Fahrer nicht am Motorrad: ein Bild später noch einmal
        if (!rad.GetComponentInChildren<Fahrer>(true)) return false;
        var stoffe = rad.GetComponent<Rivalenstoffe>(); if (!stoffe) Debug.LogWarning("FELD Szene ist älter als das Fahrerfeld, Gegner tragen die Farben des Spielers: bitte neu bauen");
        eltern = new GameObject("Gegner").transform; eltern.SetParent(rad.transform.parent, false);
        foreach (var r in alle) Kopiere(r, rad, stoffe);
        dreck = spiel.dreck;
        toene = new Fernklang[Mathf.Min(TOENE, alle.Count)]; for (int i = 0; i < toene.Length; i++) { var o = new GameObject("Motor eines Gegners " + (i + 1)); o.transform.SetParent(eltern, false); o.AddComponent<AudioSource>(); toene[i] = o.AddComponent<Fernklang>(); }
        gebaut = true; return true;
    }

    void Kopiere(Rivale r, Motorrad rad, Rivalenstoffe stoffe)
    {
        // Der Elternknoten braucht selbst einen darüber: Dorthin löst sich ein gestürzter Fahrer (Fahrer.Stuerze)
        var o = Object.Instantiate(rad.gameObject, eltern); o.name = "Gegner " + r.nummer + " " + r.name; o.SetActive(true); r.rad = o.GetComponent<Motorrad>(); r.fahrer = o.GetComponentInChildren<Fahrer>(true); r.fahrer.ego = false; r.fahrer.gameObject.SetActive(true);
        // Alle Gegner fahren den 450er, egal welches Bike der Spieler gewählt hat
        if (o.TryGetComponent<Fuhrpark>(out var park)) { park.Setze(Bikes.Standard.id, false); park.Aufbocken(false); park.OhneRauch(); Object.Destroy(park); }
        Fuhrpark.Stufen(o.GetComponent<LODGroup>(), true);
        if (o.TryGetComponent<Stil.Lichtbahn>(out var bahn)) bahn.Faerbe(r.farbe); // Band im Stil Neon
        var teile = o.GetComponentsInChildren<Renderer>(true); var wirft = new List<Renderer>(); var satz = stoffe ? stoffe.Fuer(r.nummer) : null;
        foreach (var x in teile)
        {
            // Am Bike werfen nur die groben Netze (Fuhrpark.SCHATTEN), was dort ohne Schatten gebaut ist, bleibt so. Der Fahrer kann mitten in der Ego-Sicht kopiert sein, darum neu
            bool fahrer = x.GetComponentInParent<Fahrer>(true); x.enabled = true; if (fahrer) x.shadowCastingMode = ShadowCastingMode.On; if (x.shadowCastingMode != ShadowCastingMode.Off) wirft.Add(x);
            if (satz == null || Fuhrpark.NurSchatten(x)) continue; var m = x.sharedMaterials;
            for (int i = 0; i < m.Length; i++) { int n = System.Array.IndexOf(stoffe.alt, Stil.Schalter.Original(m[i])); if (n >= 0 && satz.neu[n]) m[i] = satz.neu[n]; } x.sharedMaterials = m;
        }
        var s = new List<Renderer>(); if (satz != null) { var eigene = o.GetComponent<Rivalenstoffe>(); Schild(s, stoffe.schildVorn, eigene.ortVorn, satz.schild); Schild(s, stoffe.schildSeite, eigene.ortSeite, satz.schild); Object.Destroy(eigene); }
        r.wirft = wirft.ToArray(); r.schilder = s.ToArray(); Stil.Schalter.Melde(o); if (r.fahrer) Stil.Schalter.Melde(r.fahrer.gameObject); r.sichtbar = r.schatten = r.schild = true;
    }
    static void Schild(List<Renderer> liste, Mesh netz, Transform ort, Material stoff)
    {
        if (!netz || !ort || !stoff) return; var o = new GameObject("Startnummer"); o.transform.SetParent(ort, false); o.AddComponent<MeshFilter>().sharedMesh = netz; var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = stoff; r.shadowCastingMode = ShadowCastingMode.Off; liste.Add(r);
    }

    /// Die drei nächsten Gegner sind zu hören. Wechselt die Reihenfolge, wird erst ausgeblendet, dann umgesetzt
    void Klinge(Transform ohr, float dt)
    {
        if (dt > 0) { var v = (ohr.position - ohrAlt) / dt; ohrTempo = !ohrDa || v.sqrMagnitude > 6400 ? default : Vector3.Lerp(ohrTempo, v, 1 - Mathf.Exp(-8 * dt)); ohrAlt = ohr.position; ohrDa = true; }
        for (int i = 0; i < toene.Length; i++)
        {
            var ton = toene[i]; if (ton.wer != null && !ton.wer.weg && Rang(ton.wer) < toene.Length) { ton.Hoere(ton.wer.b, ton.wer.bild.ort, ohr.position, ohrTempo, laut); continue; }
            ton.Aus(); if (ton.wer != null && !ton.Leise) continue; ton.wer = null; foreach (var r in alle) if (!r.weg && Rang(r) < toene.Length && !Vergeben(r)) { ton.wer = r; break; }
        }
    }
    int Rang(Rivale r) { int n = 0; foreach (var x in alle) if (x != r && !x.weg && (x.abstand < r.abstand || x.abstand == r.abstand && x.nummer < r.nummer)) n++; return n; }
    bool Vergeben(Rivale r) { foreach (var t in toene) if (t.wer == r) return true; return false; }

    /// Nur beim Messen: alle Gegner samt Staub und Ton unsichtbar
    public void Verstecke(bool weg) { if (eltern) eltern.gameObject.SetActive(!weg); }
    /// Alles aus der Szene nehmen
    public void Weg()
    {
        foreach (var r in alle) { if (r.fahrer) Object.Destroy(r.fahrer.gameObject); if (r.rad) Object.Destroy(r.rad.gameObject); r.rad = null; r.fahrer = null; } if (eltern) Object.Destroy(eltern.gameObject); gebaut = geht = false; dreck = null; toene = null;
    }
}
}
