using System.Linq;
using Basis.Hub;
using Kampf;
using Nachtflut;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

/// Baut Nachtflut komplett neu: Insel (InselBau), Körper, Waffen, Spieler mit Taschenlampe, Hordenregie, Ablauf, Klang.
///   Menü „Nachtflut / Insel neu bauen“ oder Unity -batchmode -executeMethod NachtflutBau.Bauen
/// Alles Erzeugte landet in Assets/Erzeugt (nicht im Repo).
public static class NachtflutBau
{
    public const string Szene = "Assets/Spiele/nachtflut/Nachtflut.unity";
    const string AUS = "Assets/Erzeugt/nachtflut-spiel", DATEN = "Assets/Daten/";
    static Transform welt, insel;
    static NetzLager lager;

    [MenuItem("Nachtflut/Insel neu bauen")]
    public static void Bauen()
    {
        var uhr = System.Diagnostics.Stopwatch.StartNew();
        void Zeit(string n) => Debug.Log($"NACHTFLUT Zeit {n}: {uhr.Elapsed.TotalSeconds:0.0} s");
        Stimmung.Pipeline();
        WaffenBau.Baue();
        FigurenBau.Baue(); // legt den Ordner der Vorlagen neu an, darum vor den Infizierten
        InfizierteBau.Baue();
        Zeit("Waffen und Körper");
        Stoffe.Neustart(AUS, "Assets/Spiele/haeuserkampf/CC0");
        Material();
        var szene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        welt = new GameObject("Welt").transform;
        AssetDatabase.DeleteAsset(AUS + "/Netze.asset");
        lager = ScriptableObject.CreateInstance<NetzLager>();
        AssetDatabase.CreateAsset(lager, AUS + "/Netze.asset");
        insel = InselBau.Baue(welt);
        Zeit("Insel");
        var spieler = SpielBau.Spieler(welt, new Vector3(0, 0, -7), 0);
        Ablauf(spieler);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(szene, Szene);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Szene, true) };
        Zeit("fertig");
        Debug.Log($"NACHTFLUT fertig: {Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Length} Objekte, {Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Length} Lichter");
    }

    static void Material()
    {
        Stoffe.Glatt("ring", "#0a2016", .2f, 0, x => Stoffe.Leuchtet(x, new Color(.45f, 1, .62f), 420));
        Stoffe.Glatt("impuls", "#04120c", .2f, 0, x => { Stoffe.Leuchtet(x, new Color(.35f, .9f, 1), 2600); x.SetFloat("_DoubleSidedEnable", 1); });
        Stoffe.Glatt("kiste", "#4c5334", .3f);
        Stoffe.Glatt("band", "#c9b23c", .35f, 0, x => Stoffe.Leuchtet(x, new Color(1, .82f, .25f), 60));
    }

    /// Ablauf, Regie, Bühne, Klang und Lampe. Alle Verweise stehen danach fest in der Szene
    static void Ablauf(Kaempfer spieler)
    {
        var o = new GameObject("Ablauf");
        o.transform.SetParent(welt);
        var d = o.AddComponent<KampfDaten>();
        d.waffen = Text("haeuserkampf/waffen");
        d.aufsaetze = Text("haeuserkampf/aufsaetze");
        d.gegner = Text("nachtflut/gegner");
        d.spieler = Text("nachtflut/spieler");
        d.missionen = Text("nachtflut/missionen");
        d.strasse = Text("nachtflut/insel");

        var regie = new GameObject("Hordenregie").AddComponent<Hordenregie>();
        regie.transform.SetParent(welt);
        regie.flaeche = new Bounds(new Vector3(0, 1.5f, 0), new Vector3(74, 3, 74));
        regie.rund = 36.4f;
        regie.tiefste = InselForm.MEER - .5f; // bis zum Knie im Wasser

        var klang = new GameObject("Inselklang").AddComponent<Inselklang>();
        klang.transform.SetParent(welt);
        var buehne = Buehnenbau(klang, Lampenbau(spieler));

        var a = o.AddComponent<Nachtflut.Nachtflut>();
        a.kamera = spieler.kamera;
        a.kaempfer = spieler;
        a.waffen = spieler.waffen;
        a.einsatz = o.AddComponent<Einsatz>();
        a.einsatz.ringStoff = Stoffe.Hol("ring");
        a.buehne = buehne;
        StilBau.Baue(welt, spieler.kamera, "nachtflut", "realistisch", "retro", "neon", "comic").neon = new(.9f, 1, .6f, 1);
        NachtflutNeon.Baue(welt);
        // Langsame Fahrten hinter der Missionswahl, je Anfang und Ende
        a.menueblicke = new[]
        {
            Blick(o.transform, "Fahrt 1 von", new Vector3(-3.4f, 1.9f, -34), -4, 6), Blick(o.transform, "Fahrt 1 bis", new Vector3(-2.2f, 1.8f, -30), -5, 2),
            Blick(o.transform, "Fahrt 2 von", new Vector3(9.5f, 1.8f, -2), 0, 116), Blick(o.transform, "Fahrt 2 bis", new Vector3(11.5f, 1.7f, -3), 0, 108),
            Blick(o.transform, "Fahrt 3 von", new Vector3(7, 2.4f, -19), -3, 222), Blick(o.transform, "Fahrt 3 bis", new Vector3(5, 2.1f, -20), -1, 212),
        };
        // Der Prüflauf im Hub bekommt zu den Punkten der Insel noch die Sicht vom Start
        var f = Blick(o.transform, "Foto Start", new Vector3(0, 1.7f, -7), 0, 0).gameObject.AddComponent<FotoPunkt>();
        f.titel = "Start";
        f.blickwinkel = 60;
    }
    static Transform Blick(Transform eltern, string n, Vector3 p, float nick, float yaw)
    {
        var b = new GameObject(n).transform;
        b.SetParent(eltern);
        b.SetPositionAndRotation(p, Quaternion.Euler(nick, yaw, 0));
        return b;
    }
    static TextAsset Text(string n)
    {
        var t = AssetDatabase.LoadAssetAtPath<TextAsset>(DATEN + n + ".json");
        if (!t) Debug.LogError("NACHTFLUT Daten fehlen: " + DATEN + n + ".json");
        return t;
    }

    static Light Leuchte(string name, Transform eltern, LightType art, Color farbe, float candela, float weite, bool schatten)
    {
        var o = new GameObject(name);
        o.transform.SetParent(eltern, false);
        o.AddHDLight(art);
        var l = o.GetComponent<Light>();
        l.color = farbe;
        l.lightUnit = LightUnit.Candela;
        l.intensity = candela;
        l.range = weite;
        l.shadows = schatten ? LightShadows.Soft : LightShadows.None;
        if (!schatten) return l;
        var h = o.GetComponent<HDAdditionalLightData>();
        h.EnableShadows(true);
        h.SetShadowResolutionOverride(true);
        h.SetShadowResolution(512);
        return l;
    }
    /// Kegel unter dem Lauf, dazu ein schwacher breiter Rand. Die Lampe ist auf die Nacht der Insel eingestellt (Belichtung um EV 6)
    static Lampe Lampenbau(Kaempfer spieler)
    {
        var o = new GameObject("Taschenlampe");
        o.transform.SetParent(welt);
        var p = o.AddComponent<Lampe>();
        p.kaempfer = spieler;
        p.licht = Leuchte("Kegel", o.transform, LightType.Spot, new Color(1, .95f, .86f), 30000, 42, true);
        p.licht.spotAngle = 42;
        p.licht.innerSpotAngle = 12;
        p.licht.GetComponent<HDAdditionalLightData>().volumetricDimmer = .7f;
        p.rand = Leuchte("Rand", o.transform, LightType.Spot, new Color(1, .93f, .84f), 1400, 16, false);
        p.rand.spotAngle = 78;
        p.rand.innerSpotAngle = 20;
        p.rand.GetComponent<HDAdditionalLightData>().volumetricDimmer = 0;
        p.klick = o.AddComponent<AudioSource>();
        p.klick.playOnAwake = false;
        p.klick.spatialBlend = 0;
        p.klick.volume = .35f;
        return p;
    }

    static Buehne Buehnenbau(Inselklang klang, Lampe lampe)
    {
        var o = new GameObject("Bühne");
        o.transform.SetParent(welt);
        var b = o.AddComponent<Buehne>();
        b.inselDaten = Text("nachtflut/insel");
        b.klang = klang;
        b.lampe = lampe;
        b.boot = insel.Find("Boot");
        // InselBau legt diese Teile unter festen Namen an
        var teile = insel.GetComponentsInChildren<Transform>(true);
        GameObject Teil(string name)
        {
            var t = teile.FirstOrDefault(x => x.name == name);
            if (!t) Debug.LogError("NACHTFLUT: „" + name + "“ fehlt in der Insel");
            return t ? t.gameObject : null;
        }
        b.batterien = new[] { Teil("Batterie b1"), Teil("Batterie b2"), Teil("Batterie b3") };
        b.relais = new[] { Teil("Relais 1"), Teil("Relais 2"), Teil("Relais 3") };
        if (!b.boot) Debug.LogError("NACHTFLUT: Boot fehlt in der Insel");

        // Impuls: ein Reif, der vom Mast nach außen läuft (Radius 1, wird im Spiel gestreckt)
        var reif = new Netz();
        const int N = 64;
        for (int i = 0; i < N; i++)
        {
            Vector3 P(int k) => new(Mathf.Sin(k * 2 * Mathf.PI / N), 0, Mathf.Cos(k * 2 * Mathf.PI / N));
            Vector3 p = P(i), q = P(i + 1), oben = Vector3.up * .07f;
            reif.Flaeche("impuls", p, p + oben, q + oben, q, (p + q).normalized);
        }
        var r = Setze("Impuls", reif, o.transform);
        r.transform.localPosition = Vector3.up * .5f;
        r.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        b.impuls = r.transform;
        var blitz = Teil("Impulslicht");
        if (blitz) b.mastlicht = blitz.GetComponent<Light>();

        var k = new Netz();
        k.Kasten("kiste", new Vector3(0, .12f, 0), new Vector3(.34f, .22f, .22f), .012f);
        k.Kasten("band", new Vector3(0, .15f, 0), new Vector3(.35f, .035f, .23f), .004f);
        b.kiste = Setze("Munition", k, o.transform);
        b.kiste.SetActive(false);
        return b;
    }
    static GameObject Setze(string name, Netz n, Transform eltern)
    {
        var m = n.AlsMesh(name, out var stoffe);
        AssetDatabase.AddObjectToAsset(m, lager);
        var o = new GameObject(name);
        o.transform.SetParent(eltern, false);
        o.AddComponent<MeshFilter>().sharedMesh = m;
        o.AddComponent<MeshRenderer>().sharedMaterials = stoffe.Select(Stoffe.Hol).ToArray();
        return o;
    }

    /// Bilder: Unity -batchmode -executeMethod NachtflutBau.Bilder -fotos <ordner> (ohne -quit), siehe Nachtflut.Aufnahmen
    public static void Bilder()
    {
        ShaderUtil.allowAsyncCompilation = false;
        EditorSceneManager.OpenScene(Szene);
        EditorSettings.enterPlayModeOptionsEnabled = true;
        EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
        EditorApplication.EnterPlaymode();
    }
    public static void BauenUndBilder() { Bauen(); Bilder(); }

    /// Spiel bauen: Unity -batchmode -executeMethod NachtflutBau.Programm -quit → Build/nachtflut
    public static void Programm()
    {
        var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { Szene }, locationPathName = "Build/nachtflut/nachtflut", target = BuildTarget.StandaloneLinux64, options = BuildOptions.None,
        });
        Debug.Log($"NACHTFLUT Programm: {r.summary.result}, {r.summary.totalSize / 1000000} MB, {r.summary.totalTime.TotalSeconds:0} s");
        if (r.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
