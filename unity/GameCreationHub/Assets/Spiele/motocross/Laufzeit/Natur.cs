using System;
using System.Collections.Generic;
using UnityEngine;

/// Stellt beim Start auf, was Bewuchs.cs plant. Die Szene bleibt dadurch klein, gezeichnet wird gebündelt über den GPU Resident Drawer.
public class Natur : MonoBehaviour
{
    [Serializable] public struct Vorlagen { public Art art; public GameObject[] formen, weit; }
    public Vorlagen[] vorlagen;

    public void Pflanze(Strecke T, List<Vector4> hindernisse)
    {
        var plan = new Bewuchs(T); foreach (var p in plan.alle)
        {
            var q = Array.Find(vorlagen, q => q.art == p.art); var v = p.weit && q.weit is { Length: > 0 } ? q.weit : q.formen; if (v == null || v.Length == 0) continue; var o = Instantiate(v[p.form % v.Length], transform);
            var hoch = p.art is Art.Fichte or Art.Felswand ? Vector3.up : Vector3.Slerp(Vector3.up, Boden(T, p.x, p.z), .8f); // Bäume wachsen gerade, Steine liegen im Hang
            o.transform.SetPositionAndRotation(new(p.x, p.y - (p.art == Art.Fels ? .22f : p.art == Art.Fichte ? .12f : .04f) * p.groesse, p.z), Quaternion.FromToRotation(Vector3.up, hoch) * Quaternion.Euler(0, p.yaw, 0)); o.transform.localScale = Vector3.one * p.groesse;
        }
        hindernisse.Clear(); hindernisse.AddRange(plan.Hindernisse());
    }
    static Vector3 Boden(Strecke T, float x, float z) => new Vector3(T.Sicht(x - .6f, z) - T.Sicht(x + .6f, z), 1.2f, T.Sicht(x, z - .6f) - T.Sicht(x, z + .6f)).normalized;
}
