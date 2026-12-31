using System;
using System.Collections.Generic;
using UnityEngine;

/// Stellt beim Start auf, was Bewuchs.cs plant. Die Szene bleibt dadurch klein, gezeichnet wird gebündelt über den GPU Resident Drawer.
/// Nur das Gelände rund um die Kamera ist voll da: Unity verwaltet sonst in jedem Bild jede Detailstufe jeder Pflanze, auch 800 m weit weg. Gemessen auf der Waldheide (je drei Läufe im Wechsel, 1440p, Ausgewogen): 89 → 99 Bilder je Sekunde.
/// Weiter draußen steht jeder Baum nur als flaches Bild, dasselbe, das seine letzte Detailstufe ohnehin zeigt
public class Natur : MonoBehaviour
{
    [Serializable] public struct Vorlagen { public Art art; public GameObject[] formen, weit; public Standfuss[] fuss; }
    public Vorlagen[] vorlagen;

    // ---------- Felder ----------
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
            var fuss = q.fuss is { Length: > 0 } ? q.fuss[p.form % q.fuss.Length] : default; // auch die Fernform nimmt den Fuß der nahen, sonst spränge der Baum beim Wechsel
            if (weit) { Stelle(T, p, v[p.form % v.Length], transform, fuss); continue; }
            var f = Hole(p.x, p.z); bool baum = p.art == Art.Fichte; Stelle(T, p, v[p.form % v.Length], baum || p.art == Art.Fels ? f.gross : f.klein, fuss); if (baum && q.weit is { Length: > 0 }) Stelle(T, p, q.weit[p.form % q.weit.Length], f.fern, fuss);
        }
        if (gras) { gras.T = T; var spiel = FindAnyObjectByType<Motocross>(); if (spiel && spiel.rad) gras.rad = spiel.rad.transform; } // das Gras duckt sich im Fahrtwind
        hindernisse.Clear(); hindernisse.AddRange(plan.Hindernisse()); if (!T.frei) return;
        // Die Steine der Enduro-Trails stehen schon in der Szene und kommen mit in die Felder
        var enduro = GameObject.Find("Enduro"); if (enduro) foreach (var g in enduro.GetComponentsInChildren<LODGroup>()) g.transform.SetParent(Hole(g.transform.position.x, g.transform.position.z).klein, true);
    }
    void Stelle(Strecke T, Pflanze p, GameObject vorlage, Transform eltern, Standfuss fuss)
    {
        var o = Instantiate(vorlage, eltern);
        // Bäume wachsen gerade, Steine und Totholz liegen im Hang. Was lebt, wächst zum Licht: Mit 80 % der Neigung standen Büsche waagrecht aus der Wand der Grube
        float neigt = p.art switch { Art.Fichte or Art.Felswand => 0, Art.Busch or Art.Farn or Art.Kraut or Art.Nessel => .3f, _ => .8f };
        bool fels = p.art == Art.Fels; float yaw = fuss.rand is { Length: > 0 } ? Standfest.Drehung(T, p.x, p.z, fuss.schau, p.yaw, fels) : p.yaw;
        var dreh = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, Boden(T, p.x, p.z), neigt)) * Quaternion.Euler(0, yaw, 0);
        if (fels) { var (tief, breit, streckt) = Versenke(T, p, Umriss(vorlage), dreh, fuss.rand); o.transform.SetPositionAndRotation(new(p.x, p.y - tief, p.z), dreh); o.transform.localScale = new Vector3(breit, streckt, breit) * p.groesse; return; }
        // Kein Baum wie der andere: schlanker oder breiter, höher oder gedrungener
        float a = 0, b = 0; if (p.art is Art.Fichte or Art.Busch) { int i = Mathf.RoundToInt(p.x * 7), j = Mathf.RoundToInt(p.z * 7); a = Bewuchs.Zahl(i, j, 401) - .5f; b = Bewuchs.Zahl(i, j, 402) - .5f; } var g = new Vector3(1 + .22f * a, 1 + .26f * b, 1 + .22f * a) * p.groesse;
        var ort = new Vector3(p.x, p.y - (p.art == Art.Fichte ? .12f : .04f) * p.groesse, p.z);
        // Der Fuß ist unten gerade abgeschnitten. Am Hang schwebte seine Talseite: so tief, dass auch dort die Schnittkante im Boden steckt. Außerhalb des Geländes gibt es keinen genauen Boden
        if (p.art == Art.Fichte && fuss.rand is { Length: > 0 } && p.x > T.x0 + 2 && p.z > T.z0 + 2 && p.x < T.x0 + T.weit - 2 && p.z < T.z0 + T.weit - 2)
            ort.y -= Mathf.Clamp(Standfest.Luft(T, fuss.rand, ort, dreh * Vector3.right * g.x, Vector3.up * g.y, dreh * Vector3.forward * g.z) + STECKT, 0, SINKT);
        o.transform.SetPositionAndRotation(ort, dreh); o.transform.localScale = g;
    }
    /// So tief steckt die Schnittkante eines Stamms mindestens im Boden, und so viel tiefer als in der Ebene sinkt ein Baum dafür höchstens (Meter)
    const float STECKT = .04f, SINKT = .7f;
    /// So tief steckt ein Fels im Boden (Teil seiner Höhe), gemessen an der Stelle, wo der Boden unter ihm am tiefsten liegt, und so tief höchstens. BREITER = so viel breiter wird er höchstens
    const float VERSENKT = .32f, HOECHSTENS = .65f, BREITER = 1.18f;
    /// Wie tief der Fels rutscht (Meter), wie viel breiter und wie viel höher er dafür wird. Seine Oberkante bleibt genau, wo sie war: Danach richten sich die Hindernisse in Bewuchs.cs, über die man springt.
    /// Früher zählte nur der Boden unter der Mitte, am Hang hing die untere Hälfte in der Luft und zeigte ihre Schnittfläche. Nur in die Höhe gestreckt sah ein Fels aus wie ein Baumstumpf, deshalb wächst er mit in die Breite
    static (float tief, float breit, float streckt) Versenke(Strecke T, Pflanze p, Bounds b, Quaternion dreh, Vector3[] rand)
    {
        const float FRUEHER = .22f; float h = b.max.y * p.groesse, luft = 0; if (h < .01f) return (FRUEHER * p.groesse, 1, 1); float tief = 0, breit = 1, streckt = 1;
        if (rand is { Length: > 0 }) for (int i = 0; i < 3; i++) // zweimal nachrechnen, denn größer reicht er weiter ins Tal
        {
            luft = Mathf.Max(0, Standfest.Luft(T, rand, new(p.x, p.y, p.z), dreh * Vector3.right * (breit * p.groesse), dreh * Vector3.up * (streckt * p.groesse), dreh * Vector3.forward * (breit * p.groesse)));
            tief = Mathf.Max(FRUEHER * p.groesse, Mathf.Min(luft + RAND * h, HOECHSTENS * h)); streckt = 1 + (tief - FRUEHER * p.groesse) / h; breit = Mathf.Clamp(Mathf.Sqrt(streckt), 1, BREITER);
        }
        else
        {
            for (int i = 0; i < 12; i++) { float w = i * Mathf.PI / 6; var q = dreh * (new Vector3(b.center.x + b.extents.x * .85f * Mathf.Cos(w), b.min.y, b.center.z + b.extents.z * .85f * Mathf.Sin(w)) * p.groesse); luft = Mathf.Max(luft, p.y + q.y - T.Sicht(p.x + q.x, p.z + q.z)); }
            tief = Mathf.Max(FRUEHER * p.groesse, Mathf.Min(luft + VERSENKT * h, HOECHSTENS * h)); streckt = 1 + (tief - FRUEHER * p.groesse) / h;
        }
        return (tief, breit, streckt);
    }
    const float RAND = .12f; // am wirklichen Rand gemessen reicht weniger Reserve
    readonly Dictionary<GameObject, Bounds> umrisse = new();
    /// Maße der feinsten Stufe, vom Ursprung der Vorlage aus
    Bounds Umriss(GameObject vorlage)
    {
        if (umrisse.TryGetValue(vorlage, out var b)) return b; var r = vorlage.TryGetComponent<LODGroup>(out var g) && g.GetLODs() is { Length: > 0 } st && st[0].renderers is { Length: > 0 } rs ? rs[0] : vorlage.GetComponentInChildren<Renderer>(true);
        if (r && r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh)
        {
            var m = vorlage.transform.worldToLocalMatrix * r.transform.localToWorldMatrix; var q = f.sharedMesh.bounds;
            for (int i = 0; i < 8; i++) { var e = m.MultiplyPoint3x4(q.center + Vector3.Scale(q.extents, new((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))); if (i == 0) b = new(e, Vector3.zero); else b.Encapsulate(e); }
        }
        return umrisse[vorlage] = b;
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
