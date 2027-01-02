using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kampf;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// Setzt die geladenen Netze (Basis/Kampf/Modelle/netze) in die fertigen Waffen-Vorlagen von WaffenBau ein.
/// Läuft am Ende von WaffenBau.Baue(). Was wo sitzt, steht in Modelle/netze.json (geschrieben von Basis/Kampf/Modellbau~/waffen-modelle.py):
/// Teile, Anker und Griffe in Waffenlage, dazu „alt“ = gerechnete Teile, die bleiben (Laser, Bremse, Klappvisier …) samt Versatz.
public static class WaffenNetze
{
    const string Quelle = "Assets/Basis/Kampf/Modelle/netze",
        Liste = "Assets/Basis/Kampf/Modelle/netze.json",
        Aus = "Assets/Erzeugt/Waffen",
        Vorlagen = Aus + "/Resources/Waffen";
    static NetzLager lager;
    static JObject daten;
    static readonly Dictionary<string, Material> stoff = new();

    [MenuItem("Shooter/Waffen-Netze einsetzen")]
    public static void Baue()
    {
        if (!File.Exists(Liste))
        {
            Debug.LogWarning("WAFFEN ohne geladene Netze: " + Liste);
            return;
        }
        string altAus = Stoffe.Aus;
        Stoffe.Aus = Aus;
        try
        {
            daten = JObject.Parse(File.ReadAllText(Liste));
            stoff.Clear();
            lager = ScriptableObject.CreateInstance<NetzLager>();
            AssetDatabase.CreateAsset(lager, Aus + "/Netze/WaffenNetze.asset");
            foreach (var p in ((JObject)daten["waffen"]).Properties())
                Waffe(p.Name, p.Value);
            Geschoss("granate", "granate", "nade");
            Geschoss("rakete", "raketenwerfer", "rocket");
            EditorUtility.SetDirty(lager);
            AssetDatabase.SaveAssets();
            Debug.Log($"WAFFEN Netze eingesetzt: {((JObject)daten["waffen"]).Count} Waffen, {stoff.Count} Stoffe");
        }
        finally
        {
            Stoffe.Aus = altAus;
            daten = null;
        }
    }

    // ---------- Stoffe ----------
    static Material Stoff(string n)
    {
        if (stoff.TryGetValue(n, out var m) && m)
            return m;
        // Stoffe der gerechneten Waffen liegen schon als Datei da
        if (n == "scheibe" || n.StartsWith("alt:"))
        {
            string pfad = $"{Aus}/Materialien/waffe_{(n == "scheibe" ? n : n.Substring(4))}.mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(pfad);
            if (!m)
                Debug.LogError("WAFFEN Stoff fehlt: " + pfad);
            return stoff[n] = m;
        }
        string q = $"{Quelle}/{(string)daten["stoffe"][n]["bild"]}_";
        var s = new Stoffe.Satz { farbe = Stoffe.Tex(q + "farbe.jpg", strom: false), normal = Stoffe.Tex(q + "normal.jpg", normal: true, strom: false) };
        // Quelle: R Schatten, G Rauheit, B Metall. HDRP: R Metall, G Schatten, A Glätte
        s.maske = Stoffe.Maske(
            "netz_" + n,
            $"{Aus}/Texturen/netz_{n}_maske.png",
            () =>
            {
                var p = Stoffe.Pixel(q + "orm.jpg", out int w, out int h);
                for (int i = 0; i < p.Length; i++)
                    p[i] = new Color32(p[i].b, p[i].r, 0, (byte)(255 - p[i].g));
                return (p, w, h);
            }
        );
        return stoff[n] = Stoffe.Lit("waffe_netz_" + n, s, 1, Ton(n), 0, 1, 1);
    }

    /// Schwarze Waffen heller, sonst sind sie ein Loch im Bild. Die MP nur wenig: Ihr Lack bekam davon helle Sprenkel wie Stein
    static Color Ton(string n) => n.StartsWith("ar_") || n.StartsWith("dmr") ? new Color(.92f, 1, 1) : n.StartsWith("mp") ? new Color(1.1f, 1.1f, 1.12f) : new Color(1.8f, 1.8f, 1.8f);

    // ---------- Netze ----------
    static List<Glb.Teil> Lies(string id)
    {
        var l = Glb.Lies($"{Quelle}/{id}.glb");
        foreach (var t in l)
        {
            t.mesh.name = $"netz_{id}_{t.name}";
            if (t.mats[0].StartsWith("alt:")) // die Schichten-Stoffe lesen Abnutzung (R) und Dreck (G) aus der Eckenfarbe
            {
                t.mesh.colors32 = Enumerable.Repeat(new Color32(60, 40, 0, 255), t.mesh.vertexCount).ToArray();
                t.mesh.uv2 = t.mesh.uv;
            }
            AssetDatabase.AddObjectToAsset(t.mesh, lager);
        }
        return l;
    }

    /// Trennt alles hinter z ab und gibt es als eigenes Netz zurück. Die Schnittfläche vorn bekommt einen Deckel
    static Mesh Schnitt(Mesh m, float z)
    {
        var p = m.vertices; var n = m.normals; var u = m.uv; var t = m.triangles;
        var hinten = (p: new List<Vector3>(), n: new List<Vector3>(), u: new List<Vector2>());
        var vorn = (p: new List<Vector3>(), n: new List<Vector3>(), u: new List<Vector2>());
        var rand = new List<Vector3>();
        for (int i = 0; i < t.Length; i += 3)
            foreach (bool h in new[] { true, false })
            {
                // Dreieck an der Ebene kappen (Sutherland-Hodgman), dann als Fächer ablegen
                var e = new List<(Vector3 p, Vector3 n, Vector2 u)>();
                for (int k = 0; k < 3; k++)
                {
                    int a = t[i + k], b = t[i + (k + 1) % 3];
                    bool da = p[a].z < z == h, db = p[b].z < z == h;
                    if (da) e.Add((p[a], n[a], u[a]));
                    if (da == db) continue;
                    float q = (z - p[a].z) / (p[b].z - p[a].z);
                    e.Add((Vector3.Lerp(p[a], p[b], q), Vector3.Lerp(n[a], n[b], q).normalized, Vector2.Lerp(u[a], u[b], q)));
                    if (h) rand.Add(e[^1].p);
                }
                var ziel = h ? hinten : vorn;
                for (int k = 2; k < e.Count; k++)
                    foreach (var c in new[] { e[0], e[k - 1], e[k] }) { ziel.p.Add(c.p); ziel.n.Add(c.n); ziel.u.Add(c.u); }
            }
        // Deckel: Umriss als weitester Punkt je Winkel um die Mitte, nur der Kasten oben, nicht der Griff darunter
        var oben = rand.Where(r => r.y > .02f).ToList();
        var mitte = new Vector3(0, (oben.Min(r => r.y) + oben.Max(r => r.y)) / 2, z);
        var kreis = oben.GroupBy(r => Mathf.FloorToInt((Mathf.Atan2(r.y - mitte.y, r.x) + Mathf.PI) / (Mathf.PI * 2) * 90)).OrderBy(g => g.Key).Select(g => g.OrderByDescending(r => (r - mitte).sqrMagnitude).First()).ToList();
        var fleck = u[Array.FindIndex(p, a => a.y > .1f && a.z > 0 && a.z < .1f)];
        for (int k = 0; k < kreis.Count; k++)
            foreach (var c in new[] { mitte, kreis[(k + 1) % kreis.Count], kreis[k] }) { vorn.p.Add(c); vorn.n.Add((((c - mitte) * 22) + new Vector3(0, .5f, -.8f)).normalized); vorn.u.Add(fleck + new Vector2(c.x, c.y) * .25f); } // gewölbt, sonst sieht er wie ein Loch aus
        void Fuelle(Mesh x, (List<Vector3> p, List<Vector3> n, List<Vector2> u) d)
        {
            x.Clear();
            x.indexFormat = IndexFormat.UInt32;
            x.SetVertices(d.p); x.SetNormals(d.n); x.SetUVs(0, d.u);
            x.SetTriangles(Enumerable.Range(0, d.p.Count).ToArray(), 0);
            x.RecalculateTangents(); x.RecalculateBounds(); x.Optimize();
        }
        var o = new Mesh { name = m.name + "_schaft" };
        Fuelle(o, hinten); Fuelle(m, vorn);
        return o;
    }

    static GameObject Teil(string name, Transform eltern, Mesh m, Material mat, ShadowCastingMode schatten)
    {
        var o = new GameObject(name);
        o.transform.SetParent(eltern, false);
        o.AddComponent<MeshFilter>().sharedMesh = m;
        var r = o.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = schatten;
        r.receiveShadows = true;
        r.allowOcclusionWhenDynamic = false;
        r.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
        return o;
    }

    static void Waffe(string id, JToken w)
    {
        string pfad = $"{Vorlagen}/{id}.prefab";
        if (!File.Exists(pfad))
        {
            Debug.LogError("WAFFEN Vorlage fehlt: " + pfad);
            return;
        }
        var o = PrefabUtility.LoadPrefabContents(pfad);
        try
        {
            var m = o.GetComponent<WaffenModell>();
            var gruppen = new Dictionary<string, Transform> { ["base"] = o.transform };
            for (int i = 0; i < o.transform.childCount; i++)
            {
                var k = o.transform.GetChild(i);
                if (!k.GetComponent<MeshRenderer>())
                    gruppen[k.name] = k;
            }
            var teile = Alte(o, m, w["alt"]);
            foreach (var t in Lies(id))
            {
                var e = w["teile"][t.name];
                string g = (string)e["gruppe"],
                    an = (string)e["an"],
                    ohne = (string)e["ohne"];
                if (!gruppen.TryGetValue(g, out var eltern))
                {
                    eltern = new GameObject(g).transform;
                    eltern.SetParent(o.transform, false);
                    gruppen[g] = eltern;
                }
                if (id == "mp" && t.name.StartsWith("base_") && t.mesh.bounds.min.z < -.3f)
                {
                    // Beim Zielen läge der Schaft dicht vor dem Auge: eigenes Teil, die Ansicht blendet es dann aus
                    var hinten = Schnitt(t.mesh, -.052f);
                    AssetDatabase.AddObjectToAsset(hinten, lager);
                    m.schaft = Teil("Schaft", eltern, hinten, Stoff(t.mats[0]), ShadowCastingMode.Off);
                }
                var x = Teil(t.name, eltern, t.mesh, Stoff(t.mats[0]), ShadowCastingMode.Off);
                if (an != "" || ohne != "")
                    teile.Add(new SichtTeil { teil = x, an = an, ohne = ohne == "" ? Array.Empty<string>() : ohne.Split(',') });
            }
            // Gruppen ohne Inhalt weg, sonst bewegt die Ansicht leere Teile (und lässt leere Magazine fallen)
            foreach (var n in gruppen.Keys.Where(n => n != "base" && gruppen[n].childCount == 0).ToArray())
            {
                UnityEngine.Object.DestroyImmediate(gruppen[n].gameObject);
                gruppen.Remove(n);
            }
            Transform G(string n) => gruppen.TryGetValue(n, out var t) ? t : null;
            m.teile = teile.ToArray();
            m.magazin = G("mag");
            m.schlitten = G("slide");
            m.verschluss = G("verschluss");
            m.spannhebel = G("spann");
            m.abzug = G("abzug");
            m.pumpe = G("pump");
            m.kammer = G("bolt");
            m.rakete = G("rocket");
            m.granate = G("nade");
            m.patrone = G("patrone");
            m.deckel = G("deckel");
            m.deckelachse = V(w["deckelachse"]);
            m.huefte = V(w["huefte"]);
            m.anker = LiesAnker(w["anker"]);
            m.griffe = Griffe(w["griffe"]);
            m.aufsaetze = w["aufsaetze"]
                .Select(a => new AufsatzTeil
                {
                    id = (string)a["id"],
                    platz = (string)a["platz"],
                    anker = LiesAnker(a["anker"]),
                    griffe = Griffe(a["griffe"]),
                })
                .ToArray();
            PrefabUtility.SaveAsPrefabAsset(o, pfad);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(o);
        }
    }

    /// Räumt die gerechneten Teile weg, bis auf die unter „alt“: die bekommen ihren neuen Platz
    static List<SichtTeil> Alte(GameObject o, WaffenModell m, JToken alt)
    {
        var bleibt = new List<SichtTeil>();
        foreach (var r in o.GetComponentsInChildren<MeshRenderer>(true))
        {
            var t = r.transform;
            string gruppe = t.parent == o.transform ? "base" : t.parent.name,
                st = t.name.Split(' ')[0];
            var s = Array.Find(m.teile, x => x.teil == t.gameObject);
            string an = s?.an ?? "",
                ohne = s == null ? "" : string.Join(",", s.ohne);
            var a = alt.FirstOrDefault(x =>
                (string)x["an"] == an
                && (string)x["ohne"] == ohne
                && (x["gruppe"].Type == JTokenType.Null || (string)x["gruppe"] == gruppe)
                && (x["stoffe"].Type == JTokenType.Null || x["stoffe"].Any(y => (string)y == st))
            );
            if (a == null)
            {
                UnityEngine.Object.DestroyImmediate(t.gameObject);
                continue;
            }
            t.localPosition = V(a["ort"]);
            t.localScale = new Vector3(1, 1, (float)a["lang"]);
            if (s != null)
                bleibt.Add(s);
        }
        return bleibt;
    }

    /// Fliegende Granate und Rakete: dasselbe Netz wie in der Hand, um seine Mitte
    static void Geschoss(string id, string waffe, string gruppe)
    {
        var e = daten["waffen"][waffe];
        if (e == null)
            return;
        var o = new GameObject("Geschoss_" + id) { layer = Ebene.LOSE };
        foreach (var t in Glb.Lies($"{Quelle}/{waffe}.glb"))
        {
            if ((string)e["teile"][t.name]["gruppe"] != gruppe)
            {
                UnityEngine.Object.DestroyImmediate(t.mesh);
                continue;
            }
            t.mesh.name = $"wurf_{id}_{t.name}";
            AssetDatabase.AddObjectToAsset(t.mesh, lager);
            var x = Teil(t.name, o.transform, t.mesh, Stoff(t.mats[0]), ShadowCastingMode.On);
            x.layer = Ebene.LOSE;
            x.transform.localPosition = -t.mesh.bounds.center;
        }
        PrefabUtility.SaveAsPrefabAsset(o, $"{Vorlagen}/Geschoss_{id}.prefab");
        UnityEngine.Object.DestroyImmediate(o);
    }

    // ---------- Kleinkram ----------
    static Vector3 V(JToken t) => t == null || t.Type == JTokenType.Null ? default : new Vector3((float)t[0], (float)t[1], (float)t[2]);

    static Quaternion Q(JToken t) => new((float)t[0], (float)t[1], (float)t[2], (float)t[3]);

    static Anker LiesAnker(JToken a) =>
        new()
        {
            sichtX = (float)a["sichtX"],
            sichtY = (float)a["sichtY"],
            zielZ = (float)a["zielZ"],
            muendung = V(a["muendung"]),
            auswurf = V(a["auswurf"]),
            laser = V(a["laser"]),
            kammerachse = V(a["kammerachse"]),
            hatAuswurf = a["auswurf"] != null,
            hatLaser = a["laser"] != null,
        };

    static Griff[] Griffe(JToken g) =>
        ((JObject)g)
            .Properties()
            .Select(p => new Griff
            {
                name = p.Name,
                ort = V(p.Value["ort"]),
                dreh = Q(p.Value["dreh"]),
                haltung = (string)p.Value["haltung"],
            })
            .ToArray();
}
