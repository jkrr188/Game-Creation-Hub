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
