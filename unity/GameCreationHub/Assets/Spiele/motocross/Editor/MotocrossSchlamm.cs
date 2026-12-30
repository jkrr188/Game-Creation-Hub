using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// Schlamm auf Motorrad und Fahrer: Aus den fertigen Stoffen werden Kopien mit einer zweiten Schicht Erde (HDRP/LayeredLit).
/// Wo sie zuerst sitzt, sagt beim Fahrer ein Bild, am Motorrad die Eckfarbe je nach Teil und Höhe. Wie viel es ist, bestimmt im Spiel ein einziger Wert (Laufzeit/Schlamm.cs)
public static class MotocrossSchlamm
{
    /// Größe der Erde und der Flecken in Metern, Glätte trocken … nass, Farbton
    const float ERDE = .45f, FLECKEN = .55f, TROCKEN = .06f, NASS = .50f;
    static readonly Color TON = new(1.12f, .98f, .86f);
    /// Das Bild des Fahrers deckt rund 2,2 m ab
    const float FAHRERBILD = 2.2f;
    /// Feine Kratzer im Plastik: Größe in Metern, Stärke
    const float KRATZER = .30f, KRATZER_STARK = .55f;
    /// „alu“ bleibt blank: Daraus nimmt Motocross.Metall das Startgatter
    static readonly HashSet<string> TRAEGT = new() { "fahrer", "plastik", "weiss", "gummi", "schwarzmetall", "nabe", "guss", "magnesium" };
    static readonly string[] ENDUNG = { "_fahrer", "_plastik", "_lack", "_tafel", "_felge" };
    static readonly Dictionary<Material, Material> neu = new();

    static bool Traegt(string n) => TRAEGT.Contains(n) || (n.StartsWith("bike_") || n.StartsWith("gegner_")) && ENDUNG.Any(n.EndsWith);

    /// Ganz am Ende rufen, wenn alle Farben und Kopien stehen (MotocrossFuhrpark.Baue)
    public static void Baue(Motorrad r, Fuhrpark park)
    {
        neu.Clear();
        foreach (var x in r.GetComponentsInChildren<Renderer>(true))
        {
            if (x is ParticleSystemRenderer) continue;
            x.sharedMaterials = Tausche(x.sharedMaterials);
            if (x is MeshRenderer && x.sharedMaterials.Any(neu.ContainsValue)) Faerbe(r.transform, x);
        }
        foreach (var f in park.faerben) foreach (var s in f.je) s.m = Tausche(s.m);
        if (r.TryGetComponent<Rivalenstoffe>(out var g))
        {
            g.alt = Tausche(g.alt);
            foreach (var s in g.saetze) s.neu = Tausche(s.neu);
        }
        var schlamm = r.gameObject.AddComponent<Schlamm>();
        schlamm.stoffe = neu.Values.ToArray();
        r.schlamm = schlamm;
        Debug.Log($"SCHLAMM {neu.Count} Stoffe mit zweiter Schicht");
    }
    static Material[] Tausche(Material[] m) => m.Select(x => x && x.shader.name == "HDRP/Lit" && Traegt(x.name) ? Zweischichtig(x) : x).ToArray();

    static Material Zweischichtig(Material a)
    {
        if (neu.TryGetValue(a, out var x)) return x;
        bool fahrer = a.name.EndsWith("fahrer"), plastik = a.name.EndsWith("plastik") || a.name.EndsWith("_lack");
        string name = a.name;
        x = Stoffe.Neu(name + "_schlamm", "HDRP/LayeredLit");
        // Schicht 0: der Stoff, wie er war
        foreach (var b in new[] { "_BaseColorMap", "_NormalMap", "_MaskMap", "_DetailMap" })
        {
            x.SetTexture(b + "0", a.GetTexture(b));
            if (b is "_BaseColorMap" or "_DetailMap") x.SetTextureScale(b + "0", a.GetTextureScale(b));
        }
        x.SetColor("_BaseColor0", a.GetColor("_BaseColor"));
        foreach (var z in new[] { "_Metallic", "_Smoothness", "_NormalScale", "_MetallicRemapMin", "_MetallicRemapMax", "_SmoothnessRemapMin", "_SmoothnessRemapMax", "_DetailNormalScale", "_DetailAlbedoScale", "_DetailSmoothnessScale" })
            x.SetFloat(z + "0", a.GetFloat(z));
        if (plastik)
        {
            float kachel = x.GetTextureScale("_BaseColorMap0").x;
            x.SetTexture("_DetailMap0", Stoffe.Tex(MotocrossBau.Spiel + "/Texturen/plastik_kratzer.png", linear: true));
            x.SetTextureScale("_DetailMap0", Vector2.one / (KRATZER * kachel)); // die Detailkarte erbt die Kachelung der Farbe
            x.SetFloat("_DetailNormalScale0", KRATZER_STARK);
            x.SetFloat("_DetailAlbedoScale0", .6f);
            x.SetFloat("_DetailSmoothnessScale0", .8f);
        }
        // Schicht 1: Erde. Ihre Deckkraft (_BaseColor1.a) ist der eine Wert, der beim Fahren wächst
        var erde = Stoffe.Bib("gelaende", "schlamm_nass");
        Stoffe.Schicht(x, 1, erde, fahrer ? ERDE / FAHRERBILD : ERDE, new Color(TON.r, TON.g, TON.b, 0), TROCKEN, NASS, 1.2f);
        x.SetFloat("_MetallicRemapMax1", 0);
        x.SetFloat("_LayerCount", 2);
        x.SetFloat("_OpacityAsDensity1", 1);
        x.SetFloat("_VertexColorMode", fahrer ? 0 : 1);
        x.SetTexture("_LayerMaskMap", Stoffe.Tex(MotocrossBau.Spiel + "/Texturen/" + (fahrer ? "fahrer_schlamm.jpg" : "schlamm_flecken.jpg"), linear: true, klemmen: fahrer));
        x.SetTextureScale("_LayerMaskMap", Vector2.one / (fahrer ? 1 : FLECKEN));
        Stoffe.Fertig(x);
        return neu[a] = x;
    }

    /// Rot der Eckfarbe = wie früh und wie viel Schlamm hier sitzt
    static void Faerbe(Transform rad, Renderer x)
    {
        var netz = x.GetComponent<MeshFilter>().sharedMesh;
        var M = rad.worldToLocalMatrix * x.transform.localToWorldMatrix;
        var p = netz.vertices;
        var n = netz.normals;
        var c = new Color32[p.Length];
        for (int i = 0; i < p.Length; i++)
        {
            float m = Menge(x.name, M.MultiplyPoint3x4(p[i]), M.MultiplyVector(n[i]).normalized);
            c[i] = new Color32((byte)(255 * Mathf.Clamp01(m)), 255, 255, 255);
        }
        netz.colors32 = c;
        EditorUtility.SetDirty(netz);
    }
    /// p im Raum des Motorrads (y ab Boden), n = Flächenrichtung. Unten, hinten und unter den Schutzblechen klebt am meisten
    static float Menge(string teil, Vector3 p, Vector3 n)
    {
        if (teil.EndsWith("rad")) return 1;
        float tief = Mathf.InverseLerp(1.05f, .35f, p.y), unterseite = Mathf.Clamp01(-n.y);
        float m = Mathf.Lerp(.22f, .95f, tief) + unterseite * .45f + Mathf.Clamp01(-n.z) * .10f;
        return teil == "lenkung" && p.y > 1.02f ? .15f + unterseite * .5f : m; // Cockpit bleibt lesbar
    }
}
