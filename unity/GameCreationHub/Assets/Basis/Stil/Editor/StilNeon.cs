using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// Bausteine für den Stil Neon, beim Szenenbau nach StilBau.Baue(…) angehängt. In den anderen Stilen ist davon nichts zu sehen und nichts zu rechnen:
///   StilNeon.Bahn(wagen, farbe, .16f, .12f, links, rechts);          Lichtbahn hinter einem Fahrzeug, Orte im Raum des Fahrzeugs
///   var k = new StilNeon.Kanten(); k.Linie(punkte); k.Fertig(eltern, "Leuchtkanten", StilNeon.GELB);    feste Leuchtkanten in einem Netz
public static class StilNeon
{
    /// Farben mit fester Bedeutung: Türkis = Rand und fester Boden, Pink = Bauwerk, Gelb = hier springt man ab, Orange = hält nicht, Rot = Gefahr, Grün = fährt
    public const string TUERKIS = "tuerkis", PINK = "pink", GELB = "gelb", ORANGE = "orange", ROT = "rot", GRUEN = "gruen", WEISS = "weiss";
    static readonly Dictionary<string, Color> FARBEN = new()
    {
        [TUERKIS] = new(.02f, 1.5f, 2.1f), [PINK] = new(2.3f, .06f, 1.3f), [GELB] = new(2.2f, 1.7f, .04f), [ORANGE] = new(2.2f, .85f, .03f),
        [ROT] = new(2.2f, .08f, .06f), [GRUEN] = new(.25f, 2.1f, .35f), [WEISS] = new(1.9f, 1.9f, 1.9f),
    };

    /// Selbstleuchtend, ohne Licht und Schatten. Liegt als Datei im Projekt, sonst fehlte der Shader im fertigen Programm
    public static Material Stoff(string farbe)
    {
        const string AUS = "Assets/Erzeugt/Stil";
        Directory.CreateDirectory(AUS);
        string pfad = $"{AUS}/Neon-{farbe}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(pfad);
        if (!m) AssetDatabase.CreateAsset(m = new Material(Shader.Find("HDRP/Unlit")), pfad);
        m.SetColor("_UnlitColor", FARBEN[farbe]);
        EditorUtility.SetDirty(m);
        return m;
    }

    /// Lichtbahn anhängen. Die Farbe kann das Spiel später mit Faerbe(…) wechseln
    public static Stil.Lichtbahn Bahn(Component fahrzeug, Color farbe, float hoch, float breit, params Vector3[] punkte)
    {
        var b = fahrzeug.gameObject.AddComponent<Stil.Lichtbahn>();
        b.punkte = punkte;
        b.farbe = farbe;
        b.hoch = hoch;
        b.breit = breit;
        b.stoff = Stoff(WEISS);
        EditorUtility.SetDirty(b);
        return b;
    }

    /// Sammelt Linien und legt sie als ein Netz mit Dachprofil ab. Zwischen Linien ist nichts verbunden
    public class Kanten
    {
        readonly List<Vector3> ecken = new();
        readonly List<int> dreiecke = new();
        readonly Vector3[] ring = new Vector3[3];
        public int Punkte => ecken.Count / 3;

        /// punkte = Unterkante der Leiste. rund = letzter Punkt schließt an den ersten an (dann den ersten nicht wiederholen)
        public Kanten Linie(IReadOnlyList<Vector3> punkte, bool rund = false, float hoch = .16f, float breit = .14f)
        {
            int n = punkte.Count, ab = ecken.Count;
            if (n < 2) return this;
            for (int i = 0; i < n; i++)
            {
                Vector3 vor = rund ? punkte[(i + 1) % n] : punkte[Mathf.Min(i + 1, n - 1)], nach = rund ? punkte[(i + n - 1) % n] : punkte[Mathf.Max(i - 1, 0)];
                var d = (vor - nach).normalized;
                // Senkrechte Stücke (Torpfosten) stehen mit dem Grat nach vorn
                var quer = Vector3.Cross(Mathf.Abs(d.y) > .9f ? Vector3.forward : Vector3.up, d).normalized;
                Stil.Lichtband.Ring(ring, 0, punkte[i], quer, Vector3.Cross(d, quer), breit, hoch);
                ecken.AddRange(ring);
            }
            for (int i = 0; i < (rund ? n : n - 1); i++) Stil.Lichtband.Flaechen(dreiecke, ab + i * 3, ab + (i + 1) % n * 3);
            if (rund) return this;
            int e = ab + n * 3 - 3;
            dreiecke.AddRange(new[] { ab, ab + 1, ab + 2, e, e + 2, e + 1 }); // Enden schließen
            return this;
        }
        /// Rechteck, jede Seite für sich: So bleiben die Ecken scharf
        public Kanten Rahmen(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float hoch = .16f, float breit = .14f)
        {
            var p = new[] { a, b, c, d };
            for (int i = 0; i < 4; i++) Linie(new[] { p[i], p[(i + 1) % 4] }, false, hoch, breit);
            return this;
        }

        public GameObject Fertig(Transform eltern, string name, string farbe)
        {
            if (ecken.Count == 0) return null;
            var m = new Mesh { name = name, indexFormat = ecken.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(ecken);
            m.SetTriangles(dreiecke, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            var o = new GameObject(name);
            o.transform.SetParent(eltern, false);
            o.AddComponent<MeshFilter>().sharedMesh = m;
            var r = o.AddComponent<MeshRenderer>();
            r.sharedMaterial = Stoff(farbe);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.enabled = false;
            o.AddComponent<Stil.Leuchtspur>(); // schaltet das Bild nur in Neon ein
            return o;
        }
    }
}
