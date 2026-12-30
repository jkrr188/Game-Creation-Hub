using System;
using System.Collections.Generic;
using UnityEngine;

/// Stellt beim Start auf, was Bewuchs.cs plant. Die Szene bleibt dadurch klein, gezeichnet wird gebündelt über den GPU Resident Drawer.
/// Im Freeride-Park (1 × 1 km) ist nur das Gelände rund um die Kamera voll da: Unity verwaltet sonst in jedem Bild jede Detailstufe jeder Pflanze, auch 800 m weit weg.
/// Weiter draußen steht jeder Baum nur als flaches Bild, dasselbe, das seine letzte Detailstufe ohnehin zeigt
public class Natur : MonoBehaviour
{
    [Serializable] public struct Vorlagen { public Art art; public GameObject[] formen, weit; }
    public Vorlagen[] vorlagen;

    // ---------- Felder im Park ----------
    /// Kantenlänge eines Felds. Kleines sieht man höchstens 130 m weit, Bäume wechseln schon bei 110 m zum flachen Bild. LUFT = so viel später verschwindet es wieder
    const float FELD = 24, KLEIN = 135, GROSS = 175, LUFT = 20, SPRUNG = 40;
    class Feld { public Vector2 mitte; public Transform klein, gross, fern; public bool kleinDa, grossDa; }
    readonly Dictionary<Vector2Int, Feld> felder = new();
    readonly List<Feld> liste = new();
    readonly List<Vector2> augen = new(), alteAugen = new();
    Camera[] kameras = new Camera[8];
    int reihe;

    /// Bilder der Pflanzen immer in voller Schärfe: Welche Stufe gebraucht wird, schätzt Unity nach einzelnen Renderern, Gras und gebündelte Bäume zählt es nicht sicher mit. Es sind gut 20 Bilder, höchstens rund 100 MB
    void Scharf()
    {
        var fertig = new HashSet<Texture>(); void Hol(Material m) { if (m && m.HasProperty("_BaseColorMap") && m.GetTexture("_BaseColorMap") is Texture2D t && fertig.Add(t) && t.streamingMipmaps) t.requestedMipmapLevel = 0; }
        foreach (var v in vorlagen) if (v.art is Art.Fichte or Art.Busch or Art.Farn) foreach (var liste in new[] { v.formen, v.weit }) if (liste != null) foreach (var o in liste) if (o) foreach (var r in o.GetComponentsInChildren<Renderer>(true)) foreach (var m in r.sharedMaterials) Hol(m);
        if (TryGetComponent<Gras>(out var g) && g.schichten != null) foreach (var s in g.schichten) Hol(s.stoff);
    }
    public void Pflanze(Strecke T, List<Vector4> hindernisse)
    {
        Scharf();
        // Farn, Nesseln und Kraut stehen schon in den Feldern von Gras.cs. Im Park spart das jede zweite Pflanze
        bool grasDa = TryGetComponent<Gras>(out var gras) && gras.enabled; var plan = Bewuchs.Von(T); foreach (var p in plan.alle)
        {
            if (grasDa && p.art is (Art.Farn or Art.Nessel or Art.Kraut)) continue;
            var q = Array.Find(vorlagen, q => q.art == p.art); bool weit = p.weit && q.weit is { Length: > 0 }; var v = weit ? q.weit : q.formen; if (v == null || v.Length == 0) continue;
            if (!T.frei || weit) { Stelle(T, p, v[p.form % v.Length], transform); continue; }
            var f = Hole(p.x, p.z); bool baum = p.art == Art.Fichte; Stelle(T, p, v[p.form % v.Length], baum || p.art == Art.Fels ? f.gross : f.klein); if (baum && q.weit is { Length: > 0 }) Stelle(T, p, q.weit[p.form % q.weit.Length], f.fern);
        }
        if (gras) { gras.T = T; var spiel = FindAnyObjectByType<Motocross>(); if (spiel && spiel.rad) gras.rad = spiel.rad.transform; } // das Gras duckt sich im Fahrtwind
        hindernisse.Clear(); hindernisse.AddRange(plan.Hindernisse()); if (!T.frei) return;
        // Die Steine der Enduro-Trails stehen schon in der Szene und kommen mit in die Felder
        var enduro = GameObject.Find("Enduro"); if (enduro) foreach (var g in enduro.GetComponentsInChildren<LODGroup>()) g.transform.SetParent(Hole(g.transform.position.x, g.transform.position.z).klein, true);
    }
    void Stelle(Strecke T, Pflanze p, GameObject vorlage, Transform eltern)
    {
        var o = Instantiate(vorlage, eltern);
        var hoch = p.art is Art.Fichte or Art.Felswand ? Vector3.up : Vector3.Slerp(Vector3.up, Boden(T, p.x, p.z), .8f); // Bäume wachsen gerade, Steine liegen im Hang
        o.transform.SetPositionAndRotation(new(p.x, p.y - (p.art == Art.Fels ? .22f : p.art == Art.Fichte ? .12f : .04f) * p.groesse, p.z), Quaternion.FromToRotation(Vector3.up, hoch) * Quaternion.Euler(0, p.yaw, 0)); // Kein Baum wie der andere: schlanker oder breiter, höher oder gedrungener
        float a = 0, b = 0; if (p.art is Art.Fichte or Art.Busch) { int i = Mathf.RoundToInt(p.x * 7), j = Mathf.RoundToInt(p.z * 7); a = Bewuchs.Zahl(i, j, 401) - .5f; b = Bewuchs.Zahl(i, j, 402) - .5f; } o.transform.localScale = new Vector3(1 + .22f * a, 1 + .26f * b, 1 + .22f * a) * p.groesse;
    }
    static Vector3 Boden(Strecke T, float x, float z) => new Vector3(T.Sicht(x - .6f, z) - T.Sicht(x + .6f, z), 1.2f, T.Sicht(x, z - .6f) - T.Sicht(x, z + .6f)).normalized;

    Feld Hole(float x, float z)
    {
        var k = new Vector2Int(Mathf.FloorToInt(x / FELD), Mathf.FloorToInt(z / FELD)); if (felder.TryGetValue(k, out var f)) return f;
        Transform Ast(string name, bool an) { var o = new GameObject(name); o.transform.SetParent(transform, false); o.SetActive(an); return o.transform; }
        f = new Feld { mitte = new((k.x + .5f) * FELD, (k.y + .5f) * FELD), klein = Ast("Klein", false), gross = Ast("Nah", false), fern = Ast("Fern", true) }; felder[k] = f; liste.Add(f); return f;
    }

    /// Nach allen Bewegungen: In ruhiger Fahrt wechselt höchstens ein Feld je Bild, nach einem Sprung der Kamera sofort alles
    void LateUpdate() { long uhr = Messuhr.Los(); Umschalten(); Messuhr.Stopp(Messuhr.Teil.Bewuchs, ref uhr); }
    void Umschalten()
    {
        if (liste.Count == 0) return; int n = Camera.allCamerasCount; if (kameras.Length < n) kameras = new Camera[n]; n = Camera.GetAllCameras(kameras); augen.Clear(); for (int i = 0; i < n; i++) { var p = kameras[i].transform.position; augen.Add(new(p.x, p.z)); }
        bool sofort = false; foreach (var a in augen) { float d = 1e9f; foreach (var b in alteAugen) d = Mathf.Min(d, (a - b).sqrMagnitude); if (d > SPRUNG * SPRUNG) sofort = true; } alteAugen.Clear(); alteAugen.AddRange(augen);
        if (sofort) { foreach (var f in liste) while (Wechsle(f)) { } return; }
        // Höchstens ein Viertel der Felder je Bild ansehen: Bei 35 m/s liegt jedes Feld so nach zwei Metern wieder an der Reihe
        for (int i = liste.Count / 4 + 1; i > 0; i--) { reihe = (reihe + 1) % liste.Count; if (Wechsle(liste[reihe])) { reihe = (reihe + liste.Count - 1) % liste.Count; return; } }
    }
    /// Schaltet eine Hälfte des Felds um, wenn nötig
    bool Wechsle(Feld f)
    {
        float d = 1e9f; foreach (var a in augen) d = Mathf.Min(d, (a - f.mitte).sqrMagnitude); d = Mathf.Sqrt(d);
        bool gross = d < GROSS + (f.grossDa ? LUFT : 0), klein = d < KLEIN + (f.kleinDa ? LUFT : 0);
        if (gross != f.grossDa) { f.grossDa = gross; f.gross.gameObject.SetActive(gross); f.fern.gameObject.SetActive(!gross); return true; }
        if (klein != f.kleinDa) { f.kleinDa = klein; f.klein.gameObject.SetActive(klein); return true; }
        return false;
    }
}
