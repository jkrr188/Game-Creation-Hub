using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// Richtet die Umschaltung der Stile beim Szenenbau ein:
///   StilBau.Baue(welt, kamera, "haeuserkampf", "realistisch", "neon", "comic", "retro");
///   StilBau.Baue(welt, kamera, "rallye", "realistisch:Werks-Rallye", "retro:32-Bit Rallye");
/// Hinter dem Doppelpunkt steht ein eigener Anzeigename. Der erste Stil ist die Vorgabe. Das Ergebnis lässt sich noch anpassen (Raster, Dunst …).
public static class StilBau
{
    const string AUS = "Assets/Erzeugt/Stil", QUELLE = "Assets/Basis/Stil";
    static readonly Dictionary<string, string> NAMEN = new() { ["realistisch"] = "Realistisch", ["retro"] = "Retro", ["comic"] = "Comic", ["neon"] = "Neon" };

    public static Stil.Schalter Baue(Transform welt, Camera kamera, string spiel, params string[] stile)
    {
        var o = new GameObject("Stil");
        o.transform.SetParent(welt, false);
        var s = o.AddComponent<Stil.Schalter>();
        s.kamera = kamera; s.spiel = spiel;
        var liste = new List<Stil.Schalter.Eintrag>();
        foreach (var x in stile.Length > 0 ? stile : new[] { "realistisch", "retro" })
        {
            var teile = x.Split(new[] { ':' }, 2);
            if (!NAMEN.TryGetValue(teile[0], out var name)) { Debug.LogError("STIL unbekannt: " + x); continue; }
            liste.Add(new Stil.Schalter.Eintrag { id = teile[0], name = teile.Length > 1 ? teile[1] : name });
        }
        s.stile = liste.ToArray();
        s.retro = Stoff("StilRetro");
        s.gelaende = Stoff("StilRetroGelaende");
        s.bild = Stoff("StilBild");
        s.schrift = Schrift();
        EditorUtility.SetDirty(s);
        return s;
    }

    /// Leuchtende Fahrbahnkante für Neon: links türkis, rechts pink. punkte = Boden am Rand, etwa jeden Meter einer.
    /// Steht als niedrige Wand auf dem Boden, flach gemalt wäre sie aus der Ferne nicht zu sehen
    public static void Leuchtspur(Transform eltern, string name, IReadOnlyList<Vector3> punkte, bool links, float hoch = .22f)
    {
        if (punkte.Count < 2) return;
        var ecken = new Vector3[punkte.Count * 2];
        var dreiecke = new List<int>();
        for (int i = 0; i < punkte.Count; i++)
        {
            ecken[i * 2] = punkte[i] + Vector3.down * .06f;
            ecken[i * 2 + 1] = punkte[i] + Vector3.up * hoch;
            if (i == 0) continue;
            int a = i * 2 - 2, b = a + 1, c = a + 2, d = a + 3;
            dreiecke.AddRange(new[] { a, b, c, c, b, d, a, c, b, c, d, b }); // von beiden Seiten
        }
        var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.SetVertices(ecken);
        m.SetTriangles(dreiecke, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        var o = new GameObject(name);
        o.transform.SetParent(eltern, false);
        o.AddComponent<MeshFilter>().sharedMesh = m;
        var r = o.AddComponent<MeshRenderer>();
        r.sharedMaterial = Leuchtstoff(links);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.enabled = false;
        o.AddComponent<Stil.Leuchtspur>();
    }
    static Material Leuchtstoff(bool links)
    {
        Directory.CreateDirectory(AUS);
        string pfad = $"{AUS}/Leuchtspur-{(links ? "links" : "rechts")}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(pfad);
        if (!m) AssetDatabase.CreateAsset(m = new Material(Shader.Find("HDRP/Unlit")), pfad);
        m.SetColor("_UnlitColor", links ? new Color(.02f, 1.5f, 2.1f) : new Color(2.3f, .06f, 1.3f));
        EditorUtility.SetDirty(m);
        return m;
    }

    /// Material mit dem Shader anlegen. Übersetzt er nicht, bleibt das Feld leer: Dann fehlt der Effekt, aber nichts wird rosa
    static Material Stoff(string name)
    {
        var shader = AssetDatabase.LoadAssetAtPath<Shader>($"{QUELLE}/Shader/{name}.shader");
        if (!shader) { Debug.LogError("STIL Shader fehlt: " + name); return null; }
        Directory.CreateDirectory(AUS);
        string pfad = $"{AUS}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(pfad);
        if (!m) { m = new Material(shader); AssetDatabase.CreateAsset(m, pfad); }
        m.shader = shader; m.enableInstancing = true;
        for (int i = 0; i < m.passCount; i++) ShaderUtil.CompilePass(m, i, true);
        EditorUtility.SetDirty(m);
        if (!ShaderUtil.ShaderHasError(shader)) return m;
        Debug.LogError($"STIL Shader {name} hat Fehler, der Stil läuft ohne ihn");
        return null;
    }

    static Font Schrift()
    {
        string pfad = $"{QUELLE}/Schrift/Strassenblock.ttf";
        if (AssetImporter.GetAtPath(pfad) is not TrueTypeFontImporter i) { Debug.LogError("STIL Schrift fehlt: " + pfad); return null; }
        if (i.fontRenderingMode != FontRenderingMode.HintedRaster || i.fontTextureCase != FontTextureCase.Dynamic || i.fontSize != 20)
        {
            i.fontRenderingMode = FontRenderingMode.HintedRaster; i.fontTextureCase = FontTextureCase.Dynamic; i.fontSize = 20; i.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Font>(pfad);
    }
}
