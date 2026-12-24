using System.Collections.Generic;
using System.IO;
using Kampf;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

/// Beim Szenenbau, nachdem alle Kollider stehen: NavBau.Baue(grenze, "Assets/Erzeugt/…").
/// Baut das Wegenetz, sammelt die Deckungspunkte und hängt „KI“ (NavLader, Deckungen, Regie) in die Szene
public static class NavBau
{
    const int BEGEHBAR = 0, GESPERRT = 1;

    public static GameObject Baue(Bounds grenze, string zielOrdner)
    {
        if (grenze.size.y < 6) grenze.Expand(new Vector3(0, 6, 0));
        Physics.SyncTransforms(); // eben erst gesetzte Kollider mitnehmen
        var quellen = new List<NavMeshBuildSource>();
        NavMeshBuilder.CollectSources(grenze, Ebene.WELT, NavMeshCollectGeometry.PhysicsColliders, BEGEHBAR, new List<NavMeshBuildMarkup>(), quellen);
        var bloecke = new List<Block>();
        for (int i = quellen.Count - 1; i >= 0; i--)
        {
            var q = quellen[i];
            var k = q.component as Collider;
            if (!k) continue;
            if (k.isTrigger) { quellen.RemoveAt(i); continue; }
            if (!Hindernis(k)) continue;
            q.area = GESPERRT; // niemand läuft über Autos und Dächer
            quellen[i] = q;
            bloecke.Add(AlsBlock(k));
        }
        if (bloecke.Count == 0) Debug.LogWarning("KI: keine Hindernisse erkannt, Dächer wären begehbar");
        var w = NavMesh.GetSettingsByID(0);
        w.agentRadius = .34f;
        w.agentHeight = 1.8f;
        w.agentClimb = .35f;
        w.agentSlope = 42;
        w.minRegionArea = 6; // keine Inseln zwischen Autos
        w.overrideVoxelSize = true;
        w.voxelSize = .1f;
        foreach (var f in w.ValidationReport(grenze)) Debug.LogWarning("KI Wegenetz: " + f);
        var netz = NavMeshBuilder.BuildNavMeshData(w, quellen, new Bounds(grenze.center, grenze.size), Vector3.zero, Quaternion.identity);
        if (!netz) { Debug.LogError("KI: Wegenetz ließ sich nicht bauen, Quellen " + quellen.Count); return null; }
        netz.name = "Wegenetz";
        Directory.CreateDirectory(zielOrdner);
        string pfad = zielOrdner.TrimEnd('/') + "/Wegenetz.asset";
        AssetDatabase.DeleteAsset(pfad);
        AssetDatabase.CreateAsset(netz, pfad);

        var alt = Object.FindFirstObjectByType<NavLader>();
        if (alt) Object.DestroyImmediate(alt.gameObject);
        var o = new GameObject("KI");
        o.AddComponent<NavLader>().netz = netz;
        var d = o.AddComponent<Deckungen>();
        o.AddComponent<Regie>();
        // Deckung gibt es nur, wo man auch hinlaufen kann: kurz laden und fragen
        var geladen = NavMesh.AddNavMeshData(netz);
        foreach (var b in bloecke) DeckungsRaster.Sammle(b, p => Platz(p, b), d.punkte);
        geladen.Remove();
        int ecken = d.punkte.FindAll(p => p.seite != 0).Count;
        Debug.Log($"KI Wegenetz: {quellen.Count} Quellen, {bloecke.Count} Hindernisse, {d.punkte.Count} Deckungspunkte ({ecken} an Ecken) → {pfad}");
        if (d.punkte.Count == 0) Debug.LogWarning("KI: keine einzige Deckung gefunden");
        return o;
    }

    static Vector3? Platz(Vector3 p, Block b)
    {
        if (!NavMesh.SamplePosition(p, out var t, .5f, NavMesh.AllAreas)) return null;
        if (Taktik.Flach(t.position, p) > .3f || Mathf.Abs(t.position.y - b.ort.y) > .6f) return null;
        return t.position;
    }

    /// Steht etwas auf dem Boden, statt Boden zu sein? Gehwegblöcke stecken in der Erde, Treppen und Decken heißen auch so
    static bool Hindernis(Collider k)
    {
        var g = k.bounds;
        if (k is TerrainCollider || g.size.y < .5f || g.min.y < -.5f) return false;
        if (k is MeshCollider && Mathf.Max(g.size.x, g.size.z) > 12) return false;
        string n = k.name.ToLowerInvariant();
        foreach (var w in new[] { "treppe", "stufe", "decke", "boden", "podest", "rampe" }) if (n.Contains(w)) return false;
        return true;
    }

    /// Kollider als aufrechter Quader; auch gekippte Autos stimmen, weil alle acht Ecken zählen
    static Block AlsBlock(Collider k)
    {
        var b = k as BoxCollider;
        if (!b) return new Block { ort = new Vector3(k.bounds.center.x, k.bounds.min.y, k.bounds.center.z), breite = k.bounds.size.x, hoehe = k.bounds.size.y, tiefe = k.bounds.size.z };
        var t = b.transform;
        var vorn = t.forward;
        vorn.y = 0;
        if (vorn.magnitude < .3f) { vorn = t.right; vorn.y = 0; }
        vorn.Normalize();
        var rechts = new Vector3(vorn.z, 0, -vorn.x);
        Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
        for (int i = 0; i < 8; i++)
        {
            var e = t.TransformPoint(b.center + Vector3.Scale(b.size, new Vector3((i & 1) - .5f, (i >> 1 & 1) - .5f, (i >> 2 & 1) - .5f)));
            var l = new Vector3(Vector3.Dot(e, rechts), e.y, Vector3.Dot(e, vorn));
            min = Vector3.Min(min, l);
            max = Vector3.Max(max, l);
        }
        var m = (min + max) / 2;
        return new Block
        {
            ort = rechts * m.x + vorn * m.z + Vector3.up * min.y, yaw = Mathf.Atan2(vorn.x, vorn.z) * Mathf.Rad2Deg,
            breite = max.x - min.x, hoehe = max.y - min.y, tiefe = max.z - min.z,
        };
    }
}
