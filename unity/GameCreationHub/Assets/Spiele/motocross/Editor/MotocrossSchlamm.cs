using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// Schlamm auf Motorrad und Fahrer: Aus den fertigen Stoffen werden Kopien mit einer zweiten Schicht Erde (HDRP/LayeredLit).
/// Wie dicht sie höchstens wird, sagt beim Fahrer ein Bild, am Motorrad die Eckfarbe je nach Teil und Höhe. Wie viel davon schon da ist, bestimmt im Spiel ein einziger Wert (Laufzeit/Schlamm.cs).
/// Gemischt wird nach Höhe (schlamm_hoehe.jpg gegen eine Schwelle): Das gibt weiche Schleier mit kleinen Spritzern. Über die Deckkraft als Dichte wurden es harte Flecken wie Kuhfell
public static class MotocrossSchlamm
{
    /// Größe der Erde und der Flecken in Metern, Glätte trocken … nass, Farbton
    const float ERDE = .60f, FLECKEN = .55f, TROCKEN = .04f, NASS = .34f;
    static readonly Color TON = new(1.08f, .93f, .74f); // warm: Grauer Staub auf Blau sah lila aus
    /// Breite des Übergangs von Schleier zu deckend (Anteil der Höhenkarte)
    const float WEICH = .35f;
    /// So viele Meter decken die Bilder von Fahrer und Helm ab
    const float FAHRERBILD = 2.2f, ARMBILD = .56f, HELMBILD = 1.22f;
    /// Feine Kratzer im Plastik: Größe in Metern, Stärke
    const float KRATZER = .30f, KRATZER_STARK = .55f;
    /// „alu“ bleibt blank: Daraus nimmt Motocross.Metall das Startgatter
    static readonly HashSet<string> TRAEGT = new() { "fahrer", "arme_fahrer", "helm", "plastik", "weiss", "gummi", "schwarzmetall", "nabe", "guss", "magnesium",
        "chrom", "gold", "kruemmer", "dunkelgrau", "sitz", "topfalu", "topfschwarz", "titan", "rohstahl" };
    static readonly string[] ENDUNG = { "_fahrer", "_helm", "_plastik", "_lack", "_tafel", "_felge", "_gabel", "_rahmen" };
    static readonly Dictionary<Material, Material> neu = new();

    static bool Traegt(string n) => MotocrossBike.TraegtSchlamm(n) || TRAEGT.Contains(n) || (n.StartsWith("bike_") || n.StartsWith("gegner_")) && ENDUNG.Any(n.EndsWith);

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
        foreach (var t in park.tausche) t.m = Tausche(new[] { t.m })[0]; // Tuning-Teile werden genauso dreckig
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
        bool arme = a.name == "arme_fahrer", fahrer = a.name.EndsWith("fahrer"), helm = a.name.EndsWith("helm"), plastik = helm || a.name.EndsWith("plastik") || a.name.EndsWith("_lack");
        bool dekor = MotocrossBike.IstDekor(a.name);
        float bild = arme ? ARMBILD : fahrer ? FAHRERBILD : helm ? HELMBILD : dekor ? MotocrossBike.DEKOR : 1; // UV in Metern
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
            x.SetTextureScale("_DetailMap0", Vector2.one * bild / (KRATZER * kachel)); // die Detailkarte erbt die Kachelung der Farbe
            x.SetFloat("_DetailNormalScale0", KRATZER_STARK);
            x.SetFloat("_DetailAlbedoScale0", .6f);
            x.SetFloat("_DetailSmoothnessScale0", .8f);
        }
        // Schicht 1: Erde
        var erde = Stoffe.Bib("gelaende", "erde_trocken");
        Stoffe.Schicht(x, 1, erde, ERDE / bild, new Color(TON.r, TON.g, TON.b, 1), TROCKEN, NASS, 1.2f);
        x.SetFloat("_MetallicRemapMax1", 0);
        x.SetFloat("_LayerCount", 2);
        x.SetFloat("_OpacityAsDensity1", 0);
        // Die Mitte der Höhenkarte (_HeightCenter1) ist der eine Wert, der sich beim Fahren ändert. Hier nur so eingetragen, dass HDRP beim Prüfen dieselbe Mitte ausrechnet
        x.SetFloat("_UseHeightBasedBlend", 1);
        x.SetFloat("_HeightTransition", WEICH);
        x.SetTexture("_HeightMap1", Stoffe.Tex(MotocrossBau.Spiel + "/Texturen/schlamm_hoehe.jpg", linear: true));
        x.SetFloat("_DisplacementMode", 0);
        x.SetFloat("_HeightMapParametrization1", 0);
        x.SetFloat("_HeightMin1", -100 * Schlamm.SAUBER);
        x.SetFloat("_HeightMax1", 100 - 100 * Schlamm.SAUBER);
        x.SetFloat("_HeightOffset1", 0);
        x.SetFloat("_VertexColorMode", fahrer ? 0 : 1);
        x.SetTexture("_LayerMaskMap", Stoffe.Tex(MotocrossBau.Spiel + "/Texturen/" + (arme ? "fahrer_arme_schlamm.jpg" : fahrer ? "fahrer_schlamm.jpg" : "schlamm_flecken.jpg"), linear: true, klemmen: fahrer));
        x.SetTextureScale("_LayerMaskMap", Vector2.one * (fahrer ? 1 : dekor ? bild / FLECKEN : 1 / FLECKEN));
        Stoffe.Fertig(x);
        x.SetFloat("_HeightAmplitude1", 1);
        x.SetFloat("_HeightCenter1", Schlamm.SAUBER);
        return neu[a] = x;
    }

    /// Rot der Eckfarbe = wie dicht der Schlamm hier höchstens wird
    /// anderes = weiteres Netz für denselben Platz (Takte der Kette)
    public static void Faerbe(Transform rad, Renderer x, Mesh anderes = null)
    {
        var netz = anderes ? anderes : x.GetComponent<MeshFilter>().sharedMesh;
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
    /// Höchste Deckung: Cockpit, Helm, Staubschleier oben, dicht unten. Dazwischen läuft sie von OBEN bis UNTEN (Meter über dem Boden) aus
    /// Sauber gewaschen am Start: Felgen, Speichen und Metall bleiben lesbar, nur die Reifen tragen Erde. Motorrad = Anteil der Menge am ganzen Rad
    const float REIFEN = .92f, FELGE = .50f, MOTORRAD = 1.10f;
    const float COCKPIT = .14f, HELM = .16f, STAUB = .10f, DICHT = .92f, OBEN = 1.05f, UNTEN = .42f;
    /// Zuschlag für Unterseiten, Rückseiten und alles, was tief im Fahrtwind steht (Gabelschützer, Motor vorn, Kühler)
    const float UNTERSEITE = .60f, HINTEN = .10f, FAHRTWIND = .60f;
    /// p im Raum des Motorrads (y ab Boden), n = Flächenrichtung. Unten, hinten und unter den Schutzblechen klebt am meisten
    static float Menge(string teil, Vector3 p, Vector3 n)
    {
        if (teil.Contains("reifen")) return REIFEN;
        if (teil.StartsWith("vorderrad") || teil.StartsWith("hinterrad")) return FELGE;
        if (teil == "Helm") return HELM + .10f * Mathf.Clamp01(-n.y);
        float unterseite = Mathf.Clamp01(-n.y);
        if (p.y > 1.02f && teil.StartsWith("lenkung")) return COCKPIT + unterseite * .5f; // bleibt lesbar
        float tief = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(OBEN, UNTEN, p.y));
        return MOTORRAD * Mathf.Min(DICHT, Mathf.Lerp(STAUB, DICHT, tief) + unterseite * UNTERSEITE + Mathf.Clamp01(-n.z) * HINTEN + Mathf.Clamp01(n.z) * tief * FAHRTWIND);
    }
}
