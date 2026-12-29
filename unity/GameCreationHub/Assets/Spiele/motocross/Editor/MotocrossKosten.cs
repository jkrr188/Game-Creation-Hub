using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

/// Zählt beim Bauen, was die Grafikkarte entlang der Strecke zeichnen muss: Dinge und Dreiecke im Bild und im Schatten, je Sorte und Detailstufe.
/// Ohne Verdeckung gerechnet, also eher zu viel. Das Ergebnis steht in Library/Hub/kosten-<id>.txt. Damit sieht man, was die Bildrate drückt, ohne zu raten
public static class MotocrossKosten
{
    class Stufe { public float bis; public long bild, schatten; }
    class Sorte { public string name; public float groesse; public Stufe[] stufen; }
    class Summe { public double dinge, bild, schatten; public readonly double[] je = new double[8]; }

    static long Dreiecke(Renderer r) { var m = r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null; if (!m) return 0; long n = 0; for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i) / 3; return n; }
    static Stufe Zaehle(IEnumerable<Renderer> rs, float bis)
    {
        var s = new Stufe { bis = bis }; foreach (var r in rs) { if (!r) continue; long n = Dreiecke(r); if (r.shadowCastingMode != ShadowCastingMode.ShadowsOnly) s.bild += n; if (r.shadowCastingMode != ShadowCastingMode.Off) s.schatten += n; } return s;
    }
    static Sorte Lies(GameObject o, string name)
    {
        if (o.TryGetComponent<LODGroup>(out var g)) return new Sorte { name = name, groesse = g.size, stufen = g.GetLODs().Select(l => Zaehle(l.renderers, l.screenRelativeTransitionHeight)).ToArray() };
        return new Sorte { name = name, groesse = 1, stufen = new[] { Zaehle(o.GetComponentsInChildren<Renderer>(true), 0) } };
    }

    public static void Schreibe(Transform welt, Strecke T, Bewuchs plan)
    {
        float schattenweite = MotocrossOrtSchatten(T.id), hoch = 2 * Mathf.Tan(34 * Mathf.Deg2Rad), breit = hoch * 16 / 9; var dinge = new List<(Sorte s, Vector3 p, float g)>(); var bekannt = new Dictionary<Object, Sorte>();
        var natur = welt.GetComponentInChildren<Natur>(true); if (natur) foreach (var p in plan.alle)
        {
            var q = System.Array.Find(natur.vorlagen, x => x.art == p.art); var v = p.weit && q.weit is { Length: > 0 } ? q.weit : q.formen; if (v == null || v.Length == 0) continue; var o = v[p.form % v.Length]; if (!o) continue;
            if (!bekannt.TryGetValue(o, out var s)) bekannt[o] = s = Lies(o, $"{p.art} {o.name}"); dinge.Add((s, new(p.x, p.y, p.z), p.groesse));
        }
        // Alles andere, was schon in der Szene steht: Gruppen mit Detailstufen einzeln, der Rest nach seinem Elternteil zusammengefasst
        foreach (var g in welt.GetComponentsInChildren<LODGroup>()) { var s = Lies(g.gameObject, $"{g.transform.parent?.name.Split(' ')[0]}/{g.name}"); dinge.Add((s, g.transform.position, Mathf.Max(g.transform.lossyScale.x, g.transform.lossyScale.z))); }
        foreach (var r in welt.GetComponentsInChildren<MeshRenderer>()) if (!r.GetComponentInParent<LODGroup>()) dinge.Add((new Sorte { name = $"{r.transform.parent?.name}/fest", groesse = 1, stufen = new[] { Zaehle(new Renderer[] { r }, 0) } }, r.bounds.center, 1));

        var alle = new Dictionary<string, Summe>(); var orte = new List<(string name, float s)>(); float bis = T.frei ? T.linien[0].bis * Strecke.DS : T.L; for (float s = 20; s < bis; s += 60) orte.Add(("Strecke", s));
        if (T.frei) foreach (var l in T.linien) if (l.stil == 'E') for (float s = l.ab * Strecke.DS + 20; s < l.bis * Strecke.DS - 10; s += 40) orte.Add(("Trail", s));
        var zeilen = new List<string>(); foreach (var teil in orte.GroupBy(o => o.name))
        {
            alle.Clear(); int n = teil.Count(); double schlimm = 0; float wo = 0; foreach (var (_, s) in teil)
            {
                var a = T.Ort(s, 0, out float yaw); a.y = T.Sicht(a.x, a.z) + 1.7f; Vector3 vorn = new(Mathf.Sin(yaw), 0, Mathf.Cos(yaw)), rechts = new(vorn.z, 0, -vorn.x); double hier = 0;
                foreach (var (so, p, g) in dinge)
                {
                    var d = p - a; float weg = Mathf.Max(1, d.magnitude), z = Vector3.Dot(d, vorn), x = Mathf.Abs(Vector3.Dot(d, rechts)), rand = so.groesse * g * .5f; bool im = z > -rand && x < z * breit * .5f + rand + 2, wirft = weg < schattenweite; if (!im && !wirft) continue;
                    float hoehe = so.groesse * g * 1.5f / (hoch * weg); int k = System.Array.FindIndex(so.stufen, q => hoehe >= q.bis); if (k < 0) continue; if (!alle.TryGetValue(so.name, out var e)) alle[so.name] = e = new Summe();
                    if (im) { e.dinge++; e.bild += so.stufen[k].bild; e.je[Mathf.Min(k, 7)] += so.stufen[k].bild; hier += so.stufen[k].bild; } if (wirft) { e.schatten += so.stufen[k].schatten; hier += so.stufen[k].schatten; }
                }
                if (hier > schlimm) { schlimm = hier; wo = s; }
            }
            string Z(double v) => (v / n / 1000).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture); zeilen.Add($"== {T.id} {teil.Key}: im Mittel {alle.Values.Sum(x => x.dinge) / n:0} Dinge, {Z(alle.Values.Sum(x => x.bild))} Tsd. Dreiecke im Bild, {Z(alle.Values.Sum(x => x.schatten))} Tsd. im Schatten, schlimmste Stelle {schlimm / 1000:0} Tsd. bei {wo:0} m");
            foreach (var (name, e) in alle.OrderByDescending(x => x.Value.bild + x.Value.schatten).Take(32)) zeilen.Add($"{name}: {e.dinge / n:0} Dinge, Bild {Z(e.bild)}, Schatten {Z(e.schatten)}, je Stufe {string.Join(" / ", e.je.Take(4).Select(Z))}");
        }
        zeilen.Add("== Dreiecke je Sorte und Stufe (Bild / Schatten, Meter bis zum Umschalten bei Größe 1)"); foreach (var s in bekannt.Values) zeilen.Add($"{s.name}, {s.groesse:0.0} m: {string.Join("  ", s.stufen.Select(q => $"{q.bild}/{q.schatten}{(q.bis > 0 ? $" bis {s.groesse * 1.5f / (hoch * q.bis):0} m" : "")}"))}");
        Directory.CreateDirectory("Library/Hub"); File.WriteAllLines($"Library/Hub/kosten-{T.id}.txt", zeilen);
    }
    static float MotocrossOrtSchatten(string id) => id == "heide" ? 120 : MotocrossOrt.Licht().schatten;
}
