using System.Collections.Generic;
using UnityEngine;

namespace Kampf
{
    public enum Grund
    {
        Putz,
        Ziegel,
        Asphalt,
        Metall,
        Holz,
        Glas,
        Erde,
        Mensch,
    }

    /// Freiwillige Angabe an einem Collider (oder darüber), woraus er ist. Ohne sie raten wir aus PhysicsMaterial, Stoff und Namen
    public class Untergrund : MonoBehaviour
    {
        public Grund grund = Grund.Putz;

        // Reihenfolge zählt: das erste passende Wort gewinnt
        static readonly (string wort, Grund g)[] WORTE =
        {
            ("glas", Grund.Glas),
            ("scheibe", Grund.Glas),
            ("fenster_licht", Grund.Glas),
            ("glass", Grund.Glas),
            ("blech", Grund.Metall),
            ("metall", Grund.Metall),
            ("metal", Grund.Metall),
            ("stahl", Grund.Metall),
            ("rost", Grund.Metall),
            ("eisen", Grund.Metall),
            ("lack", Grund.Metall),
            ("auto", Grund.Metall),
            ("container", Grund.Metall),
            ("laterne", Grund.Metall),
            ("gelaender", Grund.Metall),
            ("fass", Grund.Metall),
            ("tonne", Grund.Metall),
            ("zinn", Grund.Metall),
            ("kupfer", Grund.Metall),
            ("holz", Grund.Holz),
            ("wood", Grund.Holz),
            ("tuer", Grund.Holz),
            ("diele", Grund.Holz),
            ("moebel", Grund.Holz),
            ("kiste", Grund.Holz),
            ("palette", Grund.Holz),
            ("laden", Grund.Holz),
            ("laminat", Grund.Holz),
            ("parkett", Grund.Holz),
            ("ziegel", Grund.Ziegel),
            ("backstein", Grund.Ziegel),
            ("klinker", Grund.Ziegel),
            ("brick", Grund.Ziegel),
            ("asphalt", Grund.Asphalt),
            ("fahrbahn", Grund.Asphalt),
            ("strasse", Grund.Asphalt),
            ("straße", Grund.Asphalt),
            ("gehweg", Grund.Asphalt),
            ("pflaster", Grund.Asphalt),
            ("kopfstein", Grund.Asphalt),
            ("beton", Grund.Asphalt),
            ("bordstein", Grund.Asphalt),
            ("erde", Grund.Erde),
            ("gras", Grund.Erde),
            ("sand", Grund.Erde),
            ("kies", Grund.Erde),
            ("boden_w", Grund.Erde),
            ("terrain", Grund.Erde),
            ("sack", Grund.Erde),
        };
        static readonly Dictionary<long, Grund> gemerkt = new();
        static readonly List<Material> stoffe = new();
        static readonly Dictionary<Mesh, int[]> enden = new();

        public static Grund Von(in RaycastHit h)
        {
            var c = h.collider;
            if (!c)
                return Grund.Putz;
            if (c.gameObject.layer == Ebene.TREFFER)
                return Grund.Mensch;
            // Ein großes Netz kann mehrere Stoffe haben: dann zählt die getroffene Fläche
            int flaeche = c is MeshCollider mc && mc.sharedMesh ? Flaeche(mc.sharedMesh, h.triangleIndex) : 0;
            long k = ((long)c.GetInstanceID() << 8) | (uint)(flaeche & 255);
            if (gemerkt.TryGetValue(k, out var g))
                return g;
            if (gemerkt.Count > 4000)
                gemerkt.Clear();
            return gemerkt[k] = Rate(c, flaeche);
        }

        static int Flaeche(Mesh m, int dreieck)
        {
            if (dreieck < 0 || m.subMeshCount < 2)
                return 0;
            if (!enden.TryGetValue(m, out var e))
            {
                e = new int[m.subMeshCount];
                for (int i = 0; i < e.Length; i++)
                {
                    var s = m.GetSubMesh(i);
                    e[i] = (s.indexStart + s.indexCount) / 3;
                }
                enden[m] = e;
            }
            for (int i = 0; i < e.Length; i++)
                if (dreieck < e[i])
                    return i;
            return 0;
        }

        static Grund Rate(Collider c, int flaeche)
        {
            var u = c.GetComponentInParent<Untergrund>();
            if (u)
                return u.grund;
            if (c is TerrainCollider)
                return Grund.Erde;
            if (c.sharedMaterial && Wort(c.sharedMaterial.name, out var g))
                return g;
            var r = c.GetComponent<Renderer>();
            if (!r)
                r = c.GetComponentInChildren<Renderer>();
            if (!r && c.transform.parent)
                r = c.transform.parent.GetComponent<Renderer>();
            if (r)
            {
                r.GetSharedMaterials(stoffe);
                if (stoffe.Count > 0)
                {
                    var m = stoffe[Mathf.Min(flaeche, stoffe.Count - 1)];
                    if (m && Wort(m.name, out g))
                        return g;
                }
            }
            for (var t = c.transform; t; t = t.parent)
                if (Wort(t.name, out g))
                    return g;
            return Grund.Putz;
        }

        static bool Wort(string n, out Grund g)
        {
            n = n.ToLowerInvariant();
            if (n.Contains("putz"))
            {
                g = Grund.Putz;
                return true;
            }
            foreach (var (w, x) in WORTE)
                if (n.Contains(w))
                {
                    g = x;
                    return true;
                }
            g = Grund.Putz;
            return false;
        }
    }
}
