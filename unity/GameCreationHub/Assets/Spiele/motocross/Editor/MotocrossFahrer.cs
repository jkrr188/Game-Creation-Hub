using System;
using System.Collections.Generic;
using System.Linq;
using Mx;
using UnityEditor;
using UnityEngine;

/// Setzt den Fahrer zusammen: Netz mit Knochen aus CCBY/fahrer.glb (gebaut von unity/werkzeuge/motocross-fahrer), dazu Helm und Brille.
/// Das Netz ist in der Fahrhaltung gebunden, die Fahrer.cs in Ruhe zeigt: Dort sitzen die Falten genau richtig. Bewegt wird er in Laufzeit/Fahrer.cs
public static class MotocrossFahrer
{
    const string NETZ = MotocrossBau.Spiel + "/CCBY/fahrer.glb", ARME = MotocrossBau.Spiel + "/CCBY/fahrer_arme.glb", EXTRAS = MotocrossBau.Spiel + "/CCBY/fahrer_zusatz.glb", BILDER = MotocrossBau.Spiel + "/Texturen/";
    /// Mitte des Helms über dem Kopfgelenk und seine Breite in Metern. Steht genauso in brille.py
    static readonly Vector3 HELM = new(0, .170f, .030f);
    const float HELM_BREITE = .275f;
    /// So oft wiederholt sich das Gewebe über das ganze Kleidungsbild (rund 2,2 m), Stärke in den Normalen
    const float GEWEBE = 80, GEWEBE_STARK = 1.3f;
    /// Dasselbe für die Ego-Arme: Ihr Bild deckt rund 0,56 m, eine Masche ist dort etwa 2 mm groß
    const float GEWEBE_EGO = 18, GEWEBE_EGO_STARK = .8f;
    /// Vereinfachte Stufen des Netzes für die Ferne (Mesh-LOD): Darum dürfen fünf Gegner denselben Fahrer tragen
    const int STUFEN = 4;

    public static Fahrer Baue(Motorrad r)
    {
        Material();
        var modell = Glb.Haut(NETZ);
        var o = Leer("Fahrer", r.koerper);
        var f = o.gameObject.AddComponent<Fahrer>();
        f.lenkung = r.lenkung;
        f.becken = Leer("Becken", o);
        f.torso = Leer("Torso", o, Fahrer.LENDE);
        f.brust = Leer("Brust", f.torso, Fahrer.BRUST);
        f.kopf = Leer("Kopf", f.brust, Fahrer.HALS);
        var knochen = new Dictionary<string, Transform> { ["Becken"] = f.becken, ["Torso"] = f.torso, ["Brust"] = f.brust, ["Kopf"] = f.kopf };
        f.arme = new[] { Arm(o, -1, knochen, modell), Arm(o, 1, knochen, modell) };
        f.beine = new[] { Bein(o, -1, knochen), Bein(o, 1, knochen) };
        // Reihenfolge der Knochen wie in der Datei, die Gewichte zählen danach
        var reihe = modell.knochen.Select(i => knochen[modell.knoten[i].name]).ToArray();
        f.armeAussen = Haengen(modell, "Arme", o, reihe);
        var beine = Haengen(modell, "Beine", o, reihe);
        f.rumpf = new[] { Haengen(modell, "Rumpf", o, reihe), Helm(f.kopf), Brille(modell, f.kopf) };
        f.armeEgo = EgoArme(f, o, knochen);
        Gegnerstoffe(r);
        Schrank(f, beine);
        return f;
    }

    /// Eigenes, feineres Paar Arme für den Blick aus dem Helm: Die Hand umschließt den Griff, der Zeigefinger liegt auf dem Hebel (gebaut von unity/werkzeuge/motocross-fahrer/ego_*.py)
    static Renderer EgoArme(Fahrer f, Transform o, Dictionary<string, Transform> knochen)
    {
        var modell = Glb.Haut(ARME);
        foreach (var g in f.arme)
        {
            string l = g.s < 0 ? " links" : " rechts";
            g.zeige = new Transform[3];
            var eltern = g.ende;
            for (int i = 0; i < 3; i++)
            {
                string n = $"Zeige{i + 1}{l}";
                eltern = g.zeige[i] = knochen[n] = Leer(n, eltern, modell.Hol(n).ort); // jedes Glied steht im Raum des vorigen
            }
            g.flatter = knochen["Flatter" + l] = Leer("Flatter" + l, o);
        }
        var r = Haengen(modell, "Ego-Arme", o, modell.knochen.Select(i => knochen[modell.knoten[i].name]).ToArray(), false);
        r.enabled = false;
        return r;
    }

    /// Panzer, Nackenschutz und Rucksack hängen starr an der Brust. Aus, bis ein Outfit sie trägt
    static Kleidung.Zusatz[] Extras(Transform brust)
    {
        var modell = Glb.Haut(EXTRAS);
        return new[] { Mx.Extra.Panzer, Mx.Extra.Nackenschutz, Mx.Extra.Rucksack }.Select(e =>
        {
            int nr = modell.Hol(e.ToString()).netz;
            Stufen(modell.netze[nr]);
            var o = Leer(e.ToString(), brust).gameObject;
            o.AddComponent<MeshFilter>().sharedMesh = MotocrossBau.Lege(modell.netze[nr]);
            o.AddComponent<MeshRenderer>().sharedMaterials = modell.mats[nr].Select(Stoffe.Hol).ToArray();
            o.SetActive(false);
            return new Kleidung.Zusatz { was = e, o = o };
        }).ToArray();
    }

    /// Alles, was Kleidung.cs zum Umziehen braucht
    static void Schrank(Fahrer f, Renderer beine)
    {
        Texture2D[] Muster(string teil) => Enum.GetNames(typeof(Mx.Stoffmuster)).Select(n => Bild($"{teil}_{n.ToLowerInvariant()}.png", linear: true, strom: false)).ToArray();
        // strom: false – die Muster hängen an keinem Netz, das Nachladen nach Entfernung wüsste nicht, wie scharf sie sein müssen
        var k = f.gameObject.AddComponent<Kleidung>();
        k.mischer = AssetDatabase.LoadAssetAtPath<Shader>(MotocrossBau.Spiel + "/Shader/Kleid.shader");
        k.brille = f.rumpf[2];
        k.bilder = new[]
        {
            new Kleidung.Bild { an = new[] { f.rumpf[0], f.armeAussen, beine }, muster = Muster("fahrer"), teile = Bild("fahrer_teile.png", linear: true, strom: false) },
            new Kleidung.Bild { an = new[] { f.armeEgo }, muster = Muster("fahrer_arme"), teile = Bild("fahrer_arme_teile.png", linear: true, strom: false) },
            new Kleidung.Bild { an = new[] { f.rumpf[1] }, muster = new[] { Bild("helm_muster.png", linear: true, strom: false) }, teile = Bild("helm_teile.png", linear: true, strom: false), groesse = 1024 },
        };
        k.zusaetze = Extras(f.brust);
        f.kleidung = k;
    }

    static Transform Leer(string n, Transform e, Vector3 ort = default)
    {
        var o = new GameObject(n).transform;
        o.SetParent(e, false);
        o.localPosition = ort;
        return o;
    }

    static Fahrer.Glied Arm(Transform o, int s, Dictionary<string, Transform> knochen, Glb.Modell modell)
    {
        string l = s < 0 ? " links" : " rechts";
        Transform K(string n, Transform e) => knochen[n + l] = Leer(n + l, e);
        var g = new Fahrer.Glied { s = s, a = Fahrer.ARM_A, b = Fahrer.ARM_B, wurzel = Leer("Schulter" + l, o) };
        g.oben = K("Oberarm", o);
        g.unten = K("Unterarm", o);
        g.huelse = K("Stulpe", o);
        g.ende = K("Hand", o);
        g.finger = K("Finger", g.ende);
        g.finger.localPosition = modell.Hol("Finger" + l).ort; // Knöchel des Zeigefingers, dort dreht er sich zum Hebel
        return g;
    }

    static Fahrer.Glied Bein(Transform o, int s, Dictionary<string, Transform> knochen)
    {
        string l = s < 0 ? " links" : " rechts";
        Transform K(string n) => knochen[n + l] = Leer(n + l, o);
        var g = new Fahrer.Glied { s = s, a = Fahrer.BEIN_A, b = Fahrer.BEIN_B, wurzel = Leer("Hüftgelenk" + l, o) };
        g.oben = K("Oberschenkel");
        g.unten = K("Unterschenkel");
        g.ende = K("Fuß");
        return g;
    }

    static void Stufen(Mesh m)
    {
        try { MeshLodUtility.GenerateMeshLods(m, STUFEN); }
        catch (Exception e) { Debug.LogWarning("FAHRER LOD: " + e.Message); }
        m.RecalculateUVDistributionMetrics();
    }

    static Renderer Haengen(Glb.Modell modell, string name, Transform wurzel, Transform[] knochen, bool mitStufen = true)
    {
        int nr = modell.Hol(name).netz;
        var netz = modell.netze[nr];
        if (mitStufen) Stufen(netz); else netz.RecalculateUVDistributionMetrics();
        var r = Leer(name, wurzel).gameObject.AddComponent<SkinnedMeshRenderer>();
        r.sharedMesh = MotocrossBau.Lege(netz);
        r.bones = knochen;
        r.rootBone = wurzel;
        r.quality = SkinQuality.Bone4;
        r.sharedMaterials = modell.mats[nr].Select(Stoffe.Hol).ToArray();
        r.localBounds = new Bounds(new Vector3(0, .95f, -.1f), new Vector3(2.4f, 2.6f, 2.4f)); // der Fahrer steht im Raum des Motorrads, nicht um den Nullpunkt
        return r;
    }

    static Renderer Starr(string name, Transform kopf, Mesh m, IEnumerable<string> mats)
    {
        var o = Leer(name, kopf, HELM).gameObject;
        o.AddComponent<MeshFilter>().sharedMesh = MotocrossBau.Lege(m);
        var r = o.AddComponent<MeshRenderer>();
        r.sharedMaterials = mats.Select(Stoffe.Hol).ToArray();
        return r;
    }
    static Renderer Helm(Transform kopf)
    {
        var m = Glb.Lies(MotocrossBau.Spiel + "/CCBY/helm.glb", true, null, n => n == "Object_4")[0].mesh;
        var mitte = m.bounds.center;
        float s = HELM_BREITE / m.bounds.size.x;
        m.vertices = m.vertices.Select(p => (p - mitte) * s).ToArray();
        m.RecalculateBounds();
        Stufen(m);
        return Starr("Helm", kopf, m, new[] { "helm" });
    }
    static Renderer Brille(Glb.Modell modell, Transform kopf)
    {
        int nr = modell.Hol("Brille").netz;
        Stufen(modell.netze[nr]);
        return Starr("Brille", kopf, modell.netze[nr], modell.mats[nr]);
    }

    /// Ein einziger Stoff für Trikot, Hose, Handschuhe und Stiefel. Den Schlamm darüber legt MotocrossSchlamm
    static void Material()
    {
        var satz = new Stoffe.Satz { farbe = Bild("fahrer.jpg"), normal = Bild("fahrer_normal.jpg", normal: true), maske = Bild("fahrer_maske.png", linear: true) };
        Stoffe.Lit("fahrer", satz, 1, Color.white, 0, 1, 1, x => Gewebe(x, GEWEBE, GEWEBE_STARK));
        satz = new Stoffe.Satz { farbe = Bild("fahrer_arme_werk.jpg"), normal = Bild("fahrer_arme_normal.jpg", normal: true), maske = Bild("fahrer_arme_maske.png", linear: true) };
        Stoffe.Lit("arme_fahrer", satz, 1, Color.white, 0, 1, 1, x => Gewebe(x, GEWEBE_EGO, GEWEBE_EGO_STARK));
        Stoffe.Glatt("panzer", "#1d1f23", .46f);
        Stoffe.Glatt("gurt", "#101114", .20f, 0, x => Gewebe(x, 25, 1));
        Stoffe.Glatt("rucksack", "#2c2f27", .22f, 0, x => Gewebe(x, 25, 1));
        Stoffe.Glatt("brillenrahmen", "#17181c", .42f);
        Stoffe.Glatt("brille", "#1a0d04", .95f, .3f);
        Stoffe.Glatt("gesicht", "#8d6048", .38f);
    }
    static void Gewebe(Material x, float oft, float stark)
    {
        x.SetTexture("_DetailMap", Stoffe.Tex(BILDER + "fahrer_gewebe.png", linear: true));
        x.SetTextureScale("_DetailMap", Vector2.one * oft);
        x.SetFloat("_DetailNormalScale", stark);
        x.SetFloat("_DetailAlbedoScale", .9f);
        x.SetFloat("_DetailSmoothnessScale", .5f);
    }
    static Texture2D Bild(string n, bool normal = false, bool linear = false, bool strom = true) => Stoffe.Tex(BILDER + n, normal, linear, klemmen: true, strom: strom);

    // ---------- Fahrerfeld ----------
    /// Umgefärbte Stoffe für das Fahrerfeld (Laufzeit/Feld.cs): Kopien der Stoffe des Spielers mit eigenem Bild.
    /// Kleidung kommt aus unity/werkzeuge/motocross-fahrer/farbe.py, Helm, Plastik und Nummer aus unity/werkzeuge/motocross-gegner.py
    static void Gegnerstoffe(Motorrad r)
    {
        var s = r.gameObject.AddComponent<Rivalenstoffe>();
        string[] bilder = { "fahrer", "helm", "plastik" };
        s.alt = bilder.Append("ocker").Select(Stoffe.Hol).ToArray();
        s.saetze = Feld.FAHRER.Select(c =>
        {
            Texture2D Eigen(string n) => Stoffe.Tex($"{BILDER}gegner/{c.nummer}_{n}.jpg", klemmen: n != "plastik");
            var neu = bilder.Select(n =>
            {
                var x = Kopie($"gegner_{c.nummer}_{n}", n);
                x.SetTexture("_BaseColorMap", Eigen(n));
                Stoffe.Fertig(x);
                return x;
            }).ToList();
            var akzent = Kopie($"gegner_{c.nummer}_akzent", "ocker");
            akzent.SetColor("_BaseColor", Stoffe.Hex(c.akzent));
            Stoffe.Fertig(akzent);
            neu.Add(akzent);
            var schild = Stoffe.Lit($"gegner_{c.nummer}_schild", new Stoffe.Satz { farbe = Eigen("nummer") }, 1, Color.white, 0, .55f);
            return new Rivalenstoffe.Satz { nummer = c.nummer, neu = neu.ToArray(), schild = schild };
        }).ToArray();
        (s.schildVorn, s.ortVorn) = Schild(r, "lenkung", true);
        (s.schildSeite, s.ortSeite) = Schild(r, "rahmen", false);
    }
    static Material Kopie(string n, string von)
    {
        var x = Stoffe.Neu(n, "HDRP/Lit");
        x.CopyPropertiesFromMaterial(Stoffe.Hol(von));
        x.enableInstancing = true;
        return x;
    }

    /// Schneidet die weißen Schildflächen aus dem Motorrad aus und hebt sie 3 mm an. So folgt die Startnummer genau der Form
    static (Mesh, Transform) Schild(Motorrad r, string teil, bool vorn)
    {
        var f = r.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(x => x.name == teil);
        int unter = f ? Array.FindIndex(f.GetComponent<MeshRenderer>().sharedMaterials, m => m && m.name == "weiss") : -1;
        if (unter < 0) { Debug.LogWarning("FELD kein Schild gefunden an " + teil); return (null, null); }
        var p = f.sharedMesh.vertices;
        var n = f.sharedMesh.normals;
        var d = f.sharedMesh.GetTriangles(unter);
        List<Vector3> v = new(), no = new();
        List<Vector2> u = new();
        var t = new List<int>();
        for (int i = 0; i < d.Length; i += 3)
        {
            var N = (n[d[i]] + n[d[i + 1]] + n[d[i + 2]]).normalized;
            var m = (p[d[i]] + p[d[i + 1]] + p[d[i + 2]]) / 3;
            if (vorn ? N.z < .3f : Mathf.Abs(N.x) < .6f || N.x * m.x < 0) continue;
            for (int k = 0; k < 3; k++)
            {
                var q = p[d[i + k]];
                t.Add(v.Count);
                v.Add(q + N * .003f);
                no.Add(n[d[i + k]]);
                u.Add(vorn ? new(.5f - (q.x - .012f) / .24f, (q.y - 1.05f) / .24f + .5f) : new((q.z + .56f) * Mathf.Sign(m.x) / .27f + .5f, (q.y - .81f) / .27f + .5f));
            }
        }
        var g = new Mesh { name = "Startnummer " + teil };
        g.SetVertices(v); g.SetNormals(no); g.SetUVs(0, u); g.SetTriangles(t, 0);
        g.RecalculateTangents(); g.RecalculateBounds(); g.UploadMeshData(false);
        return (MotocrossBau.Lege(g), f.transform);
    }
}
