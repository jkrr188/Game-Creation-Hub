using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Kampf;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

/// Baut Waffen, Hände, Stoffe und Wirkungen für die Ego-Shooter. Aufruf im Szenenbau: WaffenBau.Baue()
/// Netze: Basis/Kampf/Modelle/waffen.{json,bytes} (node tools/unity/export-waffen.mjs), Bilder: Basis/Kampf/Modellbau~/waffen-texturen.py.
/// Ergebnis: Assets/Erzeugt/Waffen/Resources/Waffen/*.prefab, geladen mit Resources.Load("Waffen/…")
public static class WaffenBau
{
    const string Quelle = "Assets/Basis/Kampf",
        Aus = "Assets/Erzeugt/Waffen",
        Vorlagen = Aus + "/Resources/Waffen",
        Bilder = Quelle + "/Texturen/";
    static JObject daten;
    static byte[] roh;
    static NetzLager lager;
    static readonly Dictionary<string, Material> stoff = new();
    static readonly Dictionary<string, Mesh> netze = new();

    [MenuItem("Shooter/Waffen bauen")]
    public static void Baue()
    {
        string altAus = Stoffe.Aus;
        Stoffe.Aus = Aus;
        try
        {
            foreach (var o in new[] { "Texturen", "Materialien", "Netze", "Resources/Waffen" })
                Directory.CreateDirectory($"{Aus}/{o}");
            AssetDatabase.Refresh();
            daten = JObject.Parse(File.ReadAllText(Quelle + "/Modelle/waffen.json"));
            Entpacke();
            stoff.Clear();
            netze.Clear();
            lager = ScriptableObject.CreateInstance<NetzLager>();
            AssetDatabase.CreateAsset(lager, Aus + "/Netze/Waffen.asset");
            BaueStoffe();
            foreach (var w in daten["waffen"])
                Waffe(w);
            foreach (var g in daten["geschosse"])
                Geschoss(g);
            foreach (var a in daten["arme"])
                Arm(a);
            Feuer();
            Kleinteile();
            BaueWirkung();
            EditorUtility.SetDirty(lager);
            AssetDatabase.SaveAssets();
            WaffenNetze.Baue(); // geladene Netze statt der gerechneten, siehe Modelle/netze.json
            Debug.Log($"WAFFEN gebaut: {daten["waffen"].Count()} Waffen, {netze.Count} Netze, {stoff.Count} Stoffe");
        }
        finally
        {
            Stoffe.Aus = altAus;
            roh = null;
            daten = null;
        }
    }

    static void Entpacke()
    {
        using var ein = new GZipStream(File.OpenRead(Quelle + "/Modelle/waffen.bytes"), CompressionMode.Decompress);
        using var aus = new MemoryStream();
        ein.CopyTo(aus);
        roh = aus.ToArray();
    }

    // ---------- Stoffe ----------
    static Texture2D Bild(string n, bool normal = false, bool linear = false, bool klemmen = false) => Stoffe.Tex(Bilder + n, normal, linear, klemmen, strom: false);

    static Stoffe.Satz Satz(string farbe, string norm, string maske) =>
        new()
        {
            farbe = farbe == null ? null : Bild(farbe),
            normal = norm == null ? null : Bild(norm, normal: true),
            maske = maske == null ? null : Bild(maske, linear: true),
        };

    /// Der Grundton steht im Browser so, wie er aussehen soll; das Bild darüber ist im Mittel 0,8 hell, darum etwas heller
    static Color Ton(string hex, float k = 1.3f)
    {
        var c = Stoffe.Hex(hex);
        return new Color(Mathf.Min(1, c.r * k), Mathf.Min(1, c.g * k), Mathf.Min(1, c.b * k));
    }

    static void BaueStoffe()
    {
        var lack = Satz("lack.jpg", "lack_normal.png", "lack_maske.png");
        var korn = Satz("lack.jpg", "korn_normal.png", "lack_maske.png");
        var weben = Satz("stoff.jpg", "gewebe_normal.png", "gewebe_maske.png");
        var leder = Satz("leder.jpg", "leder_normal.png", "gewebe_maske.png");
        var maske = Bild("abnutzung.png", linear: true);
        // Drei Schichten: Lack, blankes Metall an gescheuerten Kanten (Eckenfarbe R), Dreck in den Fugen (Eckenfarbe G)
        void Schicht3(string n, Stoffe.Satz s, string ton, float metall, float g0, float g1, float nst, string kante, float kanteMetall, float kachel = .09f)
        {
            var x = Stoffe.Schichten(
                "waffe_" + n,
                maske,
                (s, kachel, Ton(ton), g0, g1, nst),
                (lack, .12f, Ton(kante), .45f, .80f, .6f),
                (korn, .07f, Ton("#1c1915", 1), .05f, .22f, 1)
            );
            x.SetFloat("_VertexColorMode", 1);
            x.SetTextureScale("_LayerMaskMap", Vector2.one * 1.6f);
            for (int i = 0; i < 3; i++)
            {
                float m =
                    i == 0 ? metall
                    : i == 1 ? kanteMetall
                    : 0;
                x.SetFloat("_Metallic" + i, m);
                x.SetFloat("_MetallicRemapMin" + i, 0);
                x.SetFloat("_MetallicRemapMax" + i, m);
            }
            Stoffe.Fertig(x);
            stoff[n] = x;
        }
        Schicht3("stahl", lack, "#36383a", .75f, .30f, .62f, .5f, "#b0aca2", 1);
        Schicht3("schwarz", lack, "#202224", .45f, .24f, .56f, .6f, "#8e8c86", 1);
        Schicht3("kunst", korn, "#25272a", 0, .14f, .42f, 1, "#55575a", 0, .05f);
        Schicht3("sand", korn, "#7d6a4b", 0, .12f, .36f, .9f, "#4a463c", 0, .05f);
        Schicht3("olivb", lack, "#4b5236", .25f, .22f, .5f, .6f, "#9c9a88", 1);
        Schicht3("gummi", korn, "#151618", 0, .04f, .2f, 1.2f, "#2c2d2f", 0, .04f);
        Schicht3("blank", lack, "#a2a5a9", 1, .5f, .8f, .4f, "#d8d8d4", 1);
        // Holz: Maserung aus der Bibliothek, sonst wie Lack
        var h = Stoffe.Bib("innen", "holz_dunkel");
        stoff["holz"] = Stoffe.Lit("waffe_holz", h, .35f, Ton("#a8794f"), .2f, .62f, .8f);
        void Lit(string n, Stoffe.Satz s, float kachel, string ton, float g0, float g1, float nst, float metall = 0, Action<Material> mehr = null) =>
            stoff[n] = Stoffe.Lit(
                "waffe_" + n,
                s,
                kachel,
                Ton(ton),
                g0,
                g1,
                nst,
                x =>
                {
                    x.SetFloat("_Metallic", metall);
                    x.SetFloat("_MetallicRemapMin", 0);
                    x.SetFloat("_MetallicRemapMax", metall);
                    mehr?.Invoke(x);
                }
            );
        Lit("kupfer", lack, .05f, "#b06a3c", .5f, .8f, .3f, 1);
        Lit("brass", lack, .05f, "#c9a14a", .5f, .82f, .3f, 1);
        Lit("klebeband", weben, .03f, "#6b6960", .1f, .5f, .8f);
        Lit("isolier", korn, .05f, "#17181a", .3f, .6f, .5f);
        Lit("rot", korn, .05f, "#9a1f18", .3f, .6f, .5f);
        Lit("gelb", korn, .05f, "#c99a1c", .2f, .5f, .5f);
        Lit("stoff", weben, .045f, "#7f3a22", 0, .5f, 1.2f);
        Lit("stoffoliv", weben, .045f, "#4c4f36", 0, .5f, 1.2f);
        Lit("handruecken", weben, .05f, "#3c3f3b", 0, .6f, 1.1f);
        Lit("handfinger", weben, .05f, "#33352f", 0, .6f, 1.1f);
        Lit("handband", weben, .03f, "#1f2122", 0, .5f, 1);
        Lit("handleder", leder, .035f, "#2e2823", .1f, 1, 1.2f);
        Lit("handplatte", korn, .04f, "#17181a", .25f, .55f, .8f);
        // Ärmel im Tarnmuster der Kesselwehr: 30 cm je Kachel, das Gewebe liegt als feine Zusatzschicht darüber
        var tarn = new Stoffe.Satz
        {
            farbe = Bild("tarn.jpg"),
            normal = weben.normal,
            maske = weben.maske,
        };
        stoff["aermel"] = Stoffe.Lit(
            "waffe_aermel",
            tarn,
            .30f,
            new Color(1, 1, 1),
            0,
            .5f,
            .5f,
            x =>
            {
                x.SetFloat("_Metallic", 0);
                x.SetFloat("_MetallicRemapMax", 0);
            }
        );
        Lit("lens", default, 1, "#0c1a22", 0, .95f, 0, .6f);
        Lit("sight", default, 1, "#8dff5a", 0, .4f, 0, 0, x => Stoffe.Leuchtet(x, new Color(.27f, 1, .1f), 900));
        Lit("beschlag", default, 1, "#a8a498", 0, .3f, 0);
        Lit("laser", default, 1, "#ff2a1a", 0, .5f, 0, 0, x => Stoffe.Leuchtet(x, new Color(1, .03f, .01f), 6000));
        var z = new Stoffe.Satz { farbe = Bild("zeichen.png", klemmen: true) };
        stoff["zeichen"] = Stoffe.Lit(
            "waffe_zeichen",
            z,
            1,
            Color.white,
            0,
            .15f,
            0,
            x =>
            {
                x.SetFloat("_AlphaCutoffEnable", 1);
                x.SetFloat("_AlphaCutoff", .4f);
            }
        );
        var r = Stoffe.Neu("waffe_scheibe", "Basis/Rotpunkt");
        EditorUtility.SetDirty(r);
        stoff["scheibe"] = r;
        Pruefe("Basis/Rotpunkt", "Basis/Glut", "Basis/Blitz", "Basis/Fernrohr", "Basis/Staub", "Basis/Splitter");
    }

    static void Pruefe(params string[] l)
    {
        foreach (var n in l)
        {
            var s = Shader.Find(n);
            if (!s)
                Debug.LogError("WAFFEN Shader fehlt: " + n);
            else
            {
                ShaderUtil.CompilePass(new Material(s), 0, true);
                if (ShaderUtil.ShaderHasError(s))
                    Debug.LogError("WAFFEN Shader übersetzt nicht: " + n);
            }
        }
    }

    static Material Stoff(string n)
    {
        if (stoff.TryGetValue(n, out var m))
            return m;
        Debug.LogError("WAFFEN Stoff fehlt: " + n);
        return stoff["schwarz"];
    }

    // ---------- Netze ----------
    static Vector3 V(JToken t) => t == null ? default : new Vector3((float)t[0], (float)t[1], (float)t[2]);

    static Quaternion Q(JToken t) => new((float)t[0], (float)t[1], (float)t[2], (float)t[3]);

    static float F(int o) => BitConverter.ToSingle(roh, o);

    static Mesh Lies(JToken n, string name, Matrix4x4[] bind = null)
    {
        int e = (int)n["ecken"],
            d = (int)n["dreiecke"],
            o = (int)n["ort"],
            no = (int)n["normale"],
            u = (int)n["uv"],
            w = (int)n["vw"],
            ix = (int)n["index"];
        var v = new Vector3[e];
        var nn = new Vector3[e];
        var uv = new Vector2[e];
        var c = new Color32[e];
        for (int i = 0; i < e; i++)
        {
            v[i] = new Vector3(F(o + i * 12), F(o + i * 12 + 4), F(o + i * 12 + 8));
            nn[i] = new Vector3((sbyte)roh[no + i * 3], (sbyte)roh[no + i * 3 + 1], (sbyte)roh[no + i * 3 + 2]).normalized;
            uv[i] = new Vector2(F(u + i * 8), F(u + i * 8 + 4));
            c[i] = new Color32(roh[w + i * 2], (byte)(255 - roh[w + i * 2 + 1]), 0, 255); // Abnutzung, Dreck in Fugen
        }
        var t = new int[d * 3];
        for (int i = 0; i < t.Length; i++)
            t[i] = BitConverter.ToUInt16(roh, ix + i * 2);
        var m = new Mesh { name = name, indexFormat = IndexFormat.UInt16 };
        m.vertices = v;
        m.normals = nn;
        m.uv = uv;
        m.uv2 = uv;
        m.colors32 = c;
        if (n["knochen"] != null)
        {
            int k = (int)n["knochen"],
                g = (int)n["gewicht"];
            var bw = new BoneWeight[e];
            for (int i = 0; i < e; i++)
                bw[i] = new BoneWeight
                {
                    boneIndex0 = roh[k + i * 4],
                    boneIndex1 = roh[k + i * 4 + 1],
                    boneIndex2 = roh[k + i * 4 + 2],
                    boneIndex3 = roh[k + i * 4 + 3],
                    weight0 = F(g + i * 16),
                    weight1 = F(g + i * 16 + 4),
                    weight2 = F(g + i * 16 + 8),
                    weight3 = F(g + i * 16 + 12),
                };
            m.boneWeights = bw;
            m.bindposes = bind;
        }
        m.triangles = t;
        m.RecalculateBounds();
        m.RecalculateTangents();
        return Lege(m);
    }

    static Mesh Lege(Mesh m)
    {
        AssetDatabase.AddObjectToAsset(m, lager);
        netze[m.name] = m;
        return m;
    }

    static GameObject Teil(string name, Transform eltern, Mesh m, Material mat)
    {
        var o = new GameObject(name);
        o.transform.SetParent(eltern, false);
        o.AddComponent<MeshFilter>().sharedMesh = m;
        var r = o.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        Leise(r);
        return o;
    }

    /// Kein Schattenwurf: die Ego-Waffe ist verkleinert, ihr Schatten wäre falsch. Schatten der Welt fallen auf sie
    static void Leise(Renderer r)
    {
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = true;
        r.allowOcclusionWhenDynamic = false;
        r.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
    }

    static GameObject Sichere(GameObject o, string name)
    {
        o.name = name;
        var p = PrefabUtility.SaveAsPrefabAsset(o, $"{Vorlagen}/{name}.prefab");
        UnityEngine.Object.DestroyImmediate(o);
        return p;
    }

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

    static void Waffe(JToken w)
    {
        string id = (string)w["id"];
        var o = new GameObject(id);
        var m = o.AddComponent<WaffenModell>();
        m.id = id;
        m.huefte = V(w["huefte"]);
        m.zweihand = (bool)w["zweihand"];
        m.linksAn = (string)w["linksAn"];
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
        var gruppen = new Dictionary<string, Transform> { ["base"] = o.transform };
        var teile = new List<SichtTeil>();
        int i = 0;
        foreach (var n in w["netze"])
        {
            string g = (string)n["gruppe"],
                s = (string)n["stoff"],
                an = (string)n["an"],
                ohne = (string)n["ohne"];
            if (s == "laser" && an == "rotpunkt")
                continue; // den Leuchtpunkt malt der Shader der Scheibe
            if (!gruppen.TryGetValue(g, out var t))
            {
                t = new GameObject(g).transform;
                t.SetParent(o.transform, false);
                gruppen[g] = t;
            }
            var x = Teil(s + (an != "" ? " (" + an + ")" : ""), t, Lies(n, $"{id}_{i++}_{g}_{s}"), Stoff(s));
            if (an != "" || ohne != "")
                teile.Add(
                    new SichtTeil
                    {
                        teil = x,
                        an = an,
                        ohne = ohne == "" ? Array.Empty<string>() : ohne.Split(','),
                    }
                );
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
        Sichere(o, id);
    }

    static void Geschoss(JToken g)
    {
        string id = (string)g["id"];
        var o = new GameObject(id) { layer = Ebene.LOSE };
        int i = 0;
        foreach (var n in g["netze"])
        {
            var t = Teil((string)n["stoff"], o.transform, Lies(n, $"wurf_{id}_{i++}"), Stoff((string)n["stoff"]));
            t.layer = Ebene.LOSE;
            t.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
        }
        Sichere(o, "Geschoss_" + id);
    }

    // ---------- Arme ----------
    static void Arm(JToken a)
    {
        bool links = (bool)a["links"];
        string seite = links ? "links" : "rechts",
            name = links ? "ArmL" : "ArmR";
        var o = new GameObject(name);
        var arm = o.AddComponent<EgoArm>();
        arm.hand = new GameObject("hand").transform;
        arm.hand.SetParent(o.transform, false);
        var gl = new List<Transform>();
        foreach (var g in a["gelenke"])
        {
            var t = new GameObject("g" + gl.Count).transform;
            int e = (int)g["eltern"];
            t.SetParent(e < 0 ? arm.hand : gl[e], false);
            t.localPosition = V(g["ort"]);
            t.localRotation = Q(g["dreh"]);
            gl.Add(t);
        }
        arm.gelenke = gl.ToArray();
        var bind = gl.Select(t => t.worldToLocalMatrix * arm.hand.localToWorldMatrix).ToArray();
        int i = 0;
        foreach (var n in a["hand"])
            Haut((string)n["stoff"], arm.hand, Lies(n, $"{name}_hand{i++}", bind), arm.gelenke);
        arm.aermel = new GameObject("aermel").transform;
        arm.aermel.SetParent(o.transform, false);
        var b0 = new GameObject("unterarm").transform;
        b0.SetParent(arm.aermel, false);
        arm.ellbogen = new GameObject("oberarm").transform;
        arm.ellbogen.SetParent(b0, false);
        arm.ellbogen.localPosition = new Vector3(0, 0, -EgoRechnung.UNTERARM);
        var kn = new[] { b0, arm.ellbogen };
        var b2 = kn.Select(t => t.worldToLocalMatrix * arm.aermel.localToWorldMatrix).ToArray();
        foreach (var n in a["aermel"])
            Haut("aermel", arm.aermel, Lies(n, name + "_aermel", b2), kn);
        i = 0;
        foreach (var n in a["anbauten"])
            Teil((string)n["stoff"], b0, Lies(n, $"{name}_anbau{i++}"), Stoff((string)n["stoff"]));
        arm.haltungen = ((JObject)daten["haltungen"]).Properties().Select(h => new EgoArm.Haltung { name = h.Name, dreh = h.Value[seite].Select(Q).ToArray() }).ToArray();
        Sichere(o, name);
    }

    static void Haut(string stoffName, Transform e, Mesh m, Transform[] knochen)
    {
        var o = new GameObject(stoffName);
        o.transform.SetParent(e, false);
        var r = o.AddComponent<SkinnedMeshRenderer>();
        r.sharedMesh = m;
        r.bones = knochen;
        r.rootBone = e;
        r.sharedMaterial = Stoff(stoffName);
        r.quality = SkinQuality.Bone4;
        r.localBounds = new Bounds(Vector3.zero, Vector3.one * 2);
        r.updateWhenOffscreen = false;
        Leise(r);
    }

    // ---------- Mündungsfeuer, Fernrohr, Laser ----------
    static Mesh Viereck(string n, float b, float h, Matrix4x4 m)
    {
        var x = new Mesh { name = n };
        x.vertices = new[] { new Vector3(-b / 2, -h / 2), new Vector3(b / 2, -h / 2), new Vector3(b / 2, h / 2), new Vector3(-b / 2, h / 2) }
            .Select(p => m.MultiplyPoint3x4(p))
            .ToArray();
        x.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
        x.normals = Enumerable.Repeat(m.MultiplyVector(Vector3.back).normalized, 4).ToArray();
        x.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        x.RecalculateBounds();
        return Lege(x);
    }

    static Material Eigen(string n, string shader, Action<Material> tu)
    {
        var x = Stoffe.Neu(n, shader);
        tu(x);
        x.enableInstancing = false;
        EditorUtility.SetDirty(x);
        return x;
    }

    static void Feuer()
    {
        var bild = Bild("blitz.png", linear: true, klemmen: true);
        Material M(string n, Vector4 kanal, float nits, string farbe) =>
            Eigen(
                "blitz_" + n,
                "Basis/Blitz",
                x =>
                {
                    x.SetTexture("_Bild", bild);
                    x.SetVector("_Kanal", kanal);
                    x.SetFloat("_Nits", nits);
                    x.SetColor("_Farbe", Stoffe.Hex(farbe));
                }
            );
        var o = new GameObject("Blitz");
        Teil("schein", o.transform, Viereck("blitz_schein", .62f, .62f, Matrix4x4.Translate(new Vector3(0, 0, .02f))), M("schein", new(0, 0, 1, 0), 9000, "#ff8a35"));
        var kern = new GameObject("kern").transform;
        kern.SetParent(o.transform, false);
        Teil("stern", kern, Viereck("blitz_stern", .2f, .2f, Matrix4x4.Translate(new Vector3(0, 0, .012f))), M("stern", new(1, 0, 0, 0), 60000, "#ff8c33"));
        var zunge = M("zunge", new(0, 1, 0, 0), 45000, "#ff7a22");
        for (int i = 0; i < 3; i++)
            Teil(
                "zunge" + i,
                kern,
                Viereck(
                    "blitz_zunge" + i,
                    .2f,
                    .085f,
                    Matrix4x4.Rotate(Quaternion.Euler(0, 0, i * 60 + 12)) * Matrix4x4.Translate(new Vector3(0, 0, .092f)) * Matrix4x4.Rotate(Quaternion.Euler(0, -90, 0))
                ),
                zunge
            );
        Sichere(o, "Blitz");
    }

    static void Kleinteile()
    {
        var f = new GameObject("Fernrohr") { layer = Ebene.WAFFE };
        var q = Teil("bild", f.transform, Viereck("fernrohr", 1, 1, Matrix4x4.Translate(new Vector3(0, 0, .05f))), Eigen("fernrohr", "Basis/Fernrohr", _ => { }));
        q.layer = Ebene.WAFFE;
        Sichere(f, "Fernrohr");
        Material L(string n, float nits) =>
            Eigen(
                n,
                "Basis/Glut",
                x =>
                {
                    x.SetFloat("_Punkt", 1);
                    x.SetFloat("_Nits", nits);
                }
            );
        Sichere(Teil("Laserstrahl", null, Strich("laserstrahl", new Color(.12f, 0, 0, .10f)), L("laserstrahl", 700)), "Laserstrahl");
        Sichere(
            Teil(
                "Laserpunkt",
                null,
                Viereck("laserpunkt", 1, 1, Matrix4x4.identity),
                Eigen(
                    "laserpunkt",
                    "Basis/Blitz",
                    x =>
                    {
                        x.SetTexture("_Bild", Bild("blitz.png", linear: true, klemmen: true));
                        x.SetVector("_Kanal", new(0, 0, 1, 0));
                        x.SetColor("_Farbe", new Color(1, .02f, .01f));
                        x.SetFloat("_Nits", 30000);
                    }
                )
            ),
            "Laserpunkt"
        );
    }

    /// Zwei gekreuzte Streifen der Länge 1 entlang +Z, Ströme wie der Partikel-Shader Basis/Glut sie liest
    static Mesh Strich(string n, Color c)
    {
        var v = new List<Vector3>();
        var u = new List<Vector4>();
        var t = new List<int>();
        for (int k = 0; k < 2; k++)
        {
            int o = v.Count;
            var s = (k == 0 ? Vector3.right : Vector3.up) * .5f;
            v.AddRange(new[] { -s, s, s + Vector3.forward, -s + Vector3.forward });
            u.AddRange(new[] { new Vector4(0, .15f, 0, 0), new Vector4(1, .15f, 0, 0), new Vector4(1, .85f, 0, 0), new Vector4(0, .85f, 0, 0) });
            t.AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3 });
        }
        var m = new Mesh { name = n };
        m.SetVertices(v);
        m.SetUVs(0, u);
        m.SetUVs(1, v.Select(_ => Vector2.zero).ToList());
        m.SetColors(v.Select(_ => c).ToList());
        m.SetTriangles(t, 0);
        m.RecalculateBounds();
        return Lege(m);
    }

    // ---------- Wirkung in der Welt ----------
    static (ParticleSystem, ParticleSystemRenderer) Anlage(Transform e, string n, int max, float schwer, Material m)
    {
        var o = new GameObject(n);
        o.transform.SetParent(e, false);
        var p = o.AddComponent<ParticleSystem>();
        var h = p.main;
        h.maxParticles = max;
        h.simulationSpace = ParticleSystemSimulationSpace.World;
        h.gravityModifier = schwer;
        h.playOnAwake = true;
        h.loop = true;
        h.startSpeed = 0;
        h.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        var em = p.emission;
        em.enabled = false;
        var sh = p.shape;
        sh.enabled = false;
        var r = o.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = true;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        r.maxParticleSize = 1.5f;
        return (p, r);
    }

    static readonly List<ParticleSystemVertexStream> STROEME = new()
    {
        ParticleSystemVertexStream.Position,
        ParticleSystemVertexStream.Color,
        ParticleSystemVertexStream.UV,
        ParticleSystemVertexStream.UV2,
        ParticleSystemVertexStream.AnimBlend,
        ParticleSystemVertexStream.SizeX,
    };

    static ParticleSystem Wolke(Transform e, string n, int max, float schwer, Material m, float wachs, float bremse, (float t, float a)[] deck, Gradient farbe = null)
    {
        var (p, r) = Anlage(e, n, max, schwer, m);
        r.SetActiveVertexStreams(STROEME);
        r.sortMode = ParticleSystemSortMode.Distance;
        var h = p.main;
        h.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
        var g = p.sizeOverLifetime;
        g.enabled = true;
        g.size = new ParticleSystem.MinMaxCurve(
            wachs,
            new AnimationCurve(new Keyframe(0, 1 / wachs, 0, 3), new Keyframe(.25f, .62f, .9f, .9f), new Keyframe(1, 1, .2f, 0))
        );
        var c = p.colorOverLifetime;
        c.enabled = true;
        if (farbe == null)
        {
            farbe = new Gradient();
            farbe.SetKeys(new[] { new GradientColorKey(Color.white, 0) }, deck.Select(d => new GradientAlphaKey(d.a, d.t)).ToArray());
        }
        c.color = farbe;
        var l = p.limitVelocityOverLifetime;
        l.enabled = true;
        l.limit = .25f;
        l.dampen = bremse;
        var w = p.rotationOverLifetime;
        w.enabled = true;
        w.z = new ParticleSystem.MinMaxCurve(-.5f, .5f);
        var t = p.textureSheetAnimation;
        t.enabled = true;
        t.mode = ParticleSystemAnimationMode.Grid;
        t.numTilesX = t.numTilesY = 4;
        t.animation = ParticleSystemAnimationType.SingleRow;
        t.rowMode = ParticleSystemAnimationRowMode.Random;
        t.frameOverTime = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0, 1, .74f));
        return p;
    }

    static void BaueWirkung()
    {
        var o = new GameObject("Wirkung");
        var w = o.AddComponent<Wirkung>();
        var bild = Bild("staub.png", linear: true, klemmen: true);
        // Löcher in der Reihenfolge von Grund; Erde bekommt keins
        Material D(string n, float glatt, float a = 1) =>
            Stoffe.Decal("loch_" + n, Bild($"loch_{n}.png", klemmen: true), Bild($"loch_{n}_normal.png", normal: true, klemmen: true), Color.white, glatt, a);
        var leer = D("asphalt", .1f);
        w.loch = new[] { D("putz", .08f), D("ziegel", .08f), leer, D("metall", .55f), D("holz", .15f), D("glas", .3f), leer, D("blut", .62f, .92f) };
        w.brand = Stoffe.Decal("loch_brand", Bild("brand.png", klemmen: true), null, Color.white, .05f, .95f);
        // Blutlache unter einem Liegenden: nass, aber kein Spiegel, sonst ist sie unter hellem Himmel rosa
        w.lache = D("lache", .76f, .97f);
        // Deckkraft aus dem Farbbild: Sonst glänzt das ganze Quadrat statt nur der Pfütze. Ebenso beim Blutspritzer
        foreach (var x in new[] { w.lache, w.loch[7] })
        {
            x.SetFloat("_NormalBlendSrc", 0);
            x.SetFloat("_MaskBlendSrc", 0);
            x.SetFloat("_DrawOrder", 40); // über Fahrbahnlinien und Schmutz
            Stoffe.Fertig(x);
        }
        Material S(string n, Color f, float dichte, float glut) =>
            Eigen(
                "wolke_" + n,
                "Basis/Staub",
                x =>
                {
                    x.SetTexture("_Bild", bild);
                    x.SetColor("_Farbe", f);
                    x.SetFloat("_Dichte", dichte);
                    x.SetFloat("_Weich", .35f);
                    x.SetFloat("_Nah", .25f);
                    x.SetFloat("_Glut", glut);
                }
            );
        w.staub = Wolke(o.transform, "Staub", 500, -.004f, S("staub", Color.white, .85f, .8f), 3.6f, .16f, new[] { (0f, .9f), (.08f, 1f), (.4f, .55f), (1f, 0f) });
        var rot = S("nebel", Color.white, 1, .8f);
        rot.SetFloat("_Ton", 1);
        w.nebel = Wolke(o.transform, "Blutnebel", 120, .05f, rot, 3.2f, .16f, new[] { (0f, .9f), (.08f, 1f), (.4f, .55f), (1f, 0f) });
        w.qualm = Wolke(o.transform, "Qualm", 160, -.05f, S("qualm", Color.white, 1, .5f), 2.6f, .10f, new[] { (0f, .4f), (.08f, 1f), (.5f, .7f), (1f, 0f) });
        var heiss = new Gradient();
        heiss.SetKeys(
            new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(.62f, 1, 0), .35f), new GradientColorKey(new Color(.12f, 1, 0), 1) },
            new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.95f, .4f), new GradientAlphaKey(0, 1) }
        );
        w.glut = Wolke(
            o.transform,
            "Glut",
            140,
            -.12f,
            Eigen(
                "glut",
                "Basis/Glut",
                x =>
                {
                    x.SetTexture("_Bild", bild);
                    x.SetFloat("_Nits", 26000);
                }
            ),
            2.1f,
            .14f,
            null,
            heiss
        );
        var (fu, fr) = Anlage(
            o.transform,
            "Funken",
            500,
            1,
            Eigen(
                "funken",
                "Basis/Glut",
                x =>
                {
                    x.SetFloat("_Punkt", 1);
                    x.SetFloat("_Nits", 42000);
                }
            )
        );
        w.funken = fu;
        fr.SetActiveVertexStreams(STROEME);
        fr.renderMode = ParticleSystemRenderMode.Stretch;
        fr.velocityScale = .022f;
        fr.lengthScale = 1.5f;
        var fc = fu.colorOverLifetime;
        fc.enabled = true;
        var fg = new Gradient();
        fg.SetKeys(
            new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(.35f, 0, 0), 1) },
            new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, .5f), new GradientAlphaKey(0, 1) }
        );
        fc.color = fg;
        var fl = fu.limitVelocityOverLifetime;
        fl.enabled = true;
        fl.limit = 3;
        fl.dampen = .06f;
        // Splitter: kleine Brocken, Farbe je Teilchen. HDRP/Lit kennt keine Eckenfarbe, darum ein eigener kleiner Shader
        var (sp, sr) = Anlage(o.transform, "Splitter", 400, 1, Eigen("splitter", "Basis/Splitter", _ => { }));
        w.splitter = sp;
        sr.renderMode = ParticleSystemRenderMode.Mesh;
        sr.alignment = ParticleSystemRenderSpace.World;
        sr.enableGPUInstancing = false;
        sr.SetMeshes(new[] { Brocken(1), Brocken(2), Brocken(3) });
        sr.SetActiveVertexStreams(
            new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Color }
        );
        var sm = sp.main;
        sm.startRotation3D = true;
        sm.startRotationX = sm.startRotationY = sm.startRotationZ = new ParticleSystem.MinMaxCurve(0, 6.28f);
        var so = sp.rotationOverLifetime;
        so.enabled = true;
        so.separateAxes = true;
        so.x = so.y = so.z = new ParticleSystem.MinMaxCurve(-9, 9);
        var sg = sp.sizeOverLifetime;
        sg.enabled = true;
        sg.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 1), new Keyframe(.8f, 1), new Keyframe(1, 0)));
        // Leuchtspur, Hülse, Feuer an Gegnerwaffen, Blitzlicht
        w.spur = Teil(
            "Spur",
            null,
            Strich("spur", new Color(.95f, 0, 0, 1)),
            Eigen(
                "spur",
                "Basis/Glut",
                x =>
                {
                    x.SetFloat("_Punkt", 1);
                    x.SetFloat("_Nits", 24000);
                }
            )
        );
        w.spur = Sichere(w.spur, "Spur");
        w.huelse = Sichere(HuelseBau(), "Huelse");
        w.blitz = AssetDatabase.LoadAssetAtPath<GameObject>(Vorlagen + "/Blitz.prefab");
        var lo = new GameObject("Blitzlicht");
        lo.transform.SetParent(o.transform, false);
        var hd = lo.AddHDLight(LightType.Point);
        var li = lo.GetComponent<Light>();
        li.color = new Color(1, .66f, .34f);
        li.useColorTemperature = false;
        li.shadows = LightShadows.None;
        li.range = 16;
        li.intensity = 60000;
        hd.affectsVolumetric = false;
        hd.fadeDistance = 90;
        hd.shapeRadius = .05f;
        lo.SetActive(false);
        w.licht = li;
        Sichere(o, "Wirkung");
    }

    static Mesh Brocken(int saat)
    {
        var n = new Netz();
        n.Brocken("x", Vector3.zero, new Vector3(1, .55f, .75f), new System.Random(saat));
        var m = n.AlsMesh("splitter_" + saat, out _);
        return Lege(m);
    }

    static GameObject HuelseBau()
    {
        var n = new Netz();
        (float z, float r)[] p =
        {
            (-.0225f, .0002f),
            (-.0225f, .0046f),
            (-.0215f, .0056f),
            (-.0195f, .0056f),
            (-.0185f, .0047f),
            (-.0172f, .0055f),
            (.012f, .0051f),
            (.0165f, .0036f),
            (.0225f, .0035f),
            (.0205f, .0024f),
        };
        for (int i = 0; i + 1 < p.Length; i++)
            if (Mathf.Abs(p[i].z - p[i + 1].z) > 1e-5f)
                n.Rohr("m", new Vector3(0, 0, p[i].z), new Vector3(0, 0, p[i + 1].z), p[i].r, p[i + 1].r, 12, i == 1);
        var o = Teil("Huelse", null, Lege(n.AlsMesh("huelse", out _)), Stoff("brass"));
        o.layer = Ebene.LOSE;
        return o;
    }
}
