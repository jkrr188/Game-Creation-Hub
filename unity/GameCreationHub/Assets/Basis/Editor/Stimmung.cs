using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

/// Gemeinsame Licht-Stimmung für alle Spiele: HDRP-Einstellungen, Sonne, HDRI-Himmel, Nebel, Belichtung, Nachbearbeitung.
/// Ein Spiel gibt nur seine Werte an: Stimmung.Baue(wurzel, "Assets/Erzeugt/…", new() { sonne = …, sicht = 300 })
public static class Stimmung
{
    public class Werte
    {
        public Vector3 sonne = new(15, -167, 0); public Color farbe = new(1, .74f, .48f); public float lux = 34000, himmel = 4000;
        public float sicht = 150, nebelboden = 1, nebelhoehe = 38, waerme = 14, schatten = 120, belichtung = .4f; public Vector2 hell = new(9.5f, 12.6f);
        /// Rundum-Bild (.hdr); die Sonne darin wird gesucht und zum Richtungslicht gedreht. sonne.x sollte zu ihrer Höhe passen
        public string bild = HIMMEL; public Color dunst = new(1, .84f, .68f), dunstlicht = new(1, .86f, .70f); public float kontrast = 4, saettigung = -6;
        /// Mehr Himmelslicht im Schatten, ohne den sichtbaren Himmel aufzuhellen (1 = wie gerechnet)
        public float schattenlicht = 1;
    }

    public static void Pipeline()
    {
        var p = AssetDatabase.LoadAssetAtPath<HDRenderPipelineAsset>(Einrichten.PipelinePfad); var s = new SerializedObject(p); const string R = "m_RenderPipelineSettings.";
        void B(string n, bool w) { var x = s.FindProperty(R + n); if (x == null) Debug.LogError("STIMMUNG HDRP-Feld fehlt: " + n); else x.boolValue = w; }
        void I(string n, int w) { var x = s.FindProperty(R + n); if (x == null) Debug.LogError("STIMMUNG HDRP-Feld fehlt: " + n); else x.intValue = w; }
        void F(string n, float w) { var x = s.FindProperty(R + n); if (x == null) Debug.LogError("STIMMUNG HDRP-Feld fehlt: " + n); else x.floatValue = w; }
        B("supportSSR", true); B("supportSSGI", true); B("supportSSAO", true); B("supportVolumetrics", true); B("supportDitheringCrossFade", true); B("supportWater", false); B("supportSubsurfaceScattering", false); B("supportedLitShaderMode", false);
        I("supportedLitShaderMode", 2); I("hdShadowInitParams.maxDirectionalShadowMapResolution", 4096); I("gpuResidentDrawerSettings.mode", 1); B("gpuResidentDrawerSettings.enableOcclusionCullingInCameras", true); F("gpuResidentDrawerSettings.smallMeshScreenPercentage", .08f); /* rund ein Bildpunkt hoch */ I("decalSettings.atlasWidth", 4096); I("decalSettings.atlasHeight", 4096); I("decalSettings.drawDistance", 120);
        s.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(p);
        var g = new SerializedObject(GraphicsSettings.GetGraphicsSettings()); var brg = g.FindProperty("m_BrgStripping"); if (brg != null) { brg.intValue = 2; g.ApplyModifiedPropertiesWithoutUndo(); } // Varianten für den GPU-Zeichner behalten
        for (int i = 0; i < QualitySettings.count; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = p; QualitySettings.vSyncCount = 1; QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable; QualitySettings.streamingMipmapsActive = true; QualitySettings.streamingMipmapsMemoryBudget = 2048; QualitySettings.lodBias = 1.5f; QualitySettings.meshLodThreshold = 1.5f; }
        PlayerSettings.enableFrameTimingStats = true; PlayerSettings.gcIncremental = true; PlayerSettings.meshDeformation = MeshDeformation.GPUBatched; // Haut rechnet die Grafikkarte, vorher tat es der Prozessor
        Himmel(HIMMEL); AssetDatabase.SaveAssets();
    }
    static void Himmel(string pfad)
    {
        var im = AssetImporter.GetAtPath(pfad) as TextureImporter; if (im && (im.textureShape != TextureImporterShape.TextureCube || im.generateCubemap != TextureImporterGenerateCubemap.Cylindrical || im.maxTextureSize != 4096)) { im.textureShape = TextureImporterShape.TextureCube; im.generateCubemap = TextureImporterGenerateCubemap.Cylindrical; im.sRGBTexture = false; im.maxTextureSize = 4096; im.textureCompression = TextureImporterCompression.CompressedHQ; im.mipmapEnabled = true; im.SaveAndReimport(); }
    }
    const string HIMMEL = "Assets/Basis/CC0/belfast_sunset_puresky/belfast_sunset_puresky.hdr";

    /// Hellster Punkt im HDRI → Richtung der gemalten Sonne (Höhe, Winkel um Y bei Drehung 0)
    static Vector2 SonneImHimmel(string pfad)
    {
        var b = System.IO.File.ReadAllBytes(pfad); int o = 0, zeilen = 0; string kopf = ""; while (true) { int e = System.Array.IndexOf(b, (byte)'\n', o); var z = System.Text.Encoding.ASCII.GetString(b, o, e - o); o = e + 1; if (z.StartsWith("-Y")) { kopf = z; break; } if (++zeilen > 50) return default; }
        var q = kopf.Split(' '); int h = int.Parse(q[1]), w = int.Parse(q[3]); var zeile = new byte[w * 4]; double best = -1; Vector2 wo = default;
        for (int y = 0; y < h; y++)
        {
            o += 4; for (int k = 0; k < 4; k++) for (int x = 0; x < w;) { int n = b[o++]; if (n > 128) { byte v = b[o++]; for (int i = 0; i < n - 128; i++) zeile[x++ * 4 + k] = v; } else for (int i = 0; i < n; i++) zeile[x++ * 4 + k] = b[o++]; }
            for (int x = 0; x < w; x++) { double l = (zeile[x * 4] + zeile[x * 4 + 1] + zeile[x * 4 + 2]) * System.Math.Pow(2, zeile[x * 4 + 3] - 136); if (l > best) { best = l; wo = new(x / (float)w, y / (float)h); } }
        }
        Debug.Log($"STIMMUNG Sonne im HDRI: Höhe {90 - wo.y * 180:0.0}°, u {wo.x:0.000}, Leuchtdichte {best:0}"); return wo;
    }

    public static void Baue(Transform wurzel, string aus, Werte w)
    {
        var so = new GameObject("Sonne"); so.transform.SetParent(wurzel); so.transform.rotation = Quaternion.Euler(w.sonne); so.AddHDLight(LightType.Directional); var l = so.GetComponent<Light>(); var hd = so.GetComponent<HDAdditionalLightData>();
        l.color = w.farbe; l.lightUnit = LightUnit.Lux; l.intensity = w.lux; l.useColorTemperature = false; l.shadows = LightShadows.Soft; hd.SetShadowResolutionOverride(true); hd.SetShadowResolution(4096); hd.angularDiameter = .7f; hd.interactsWithSky = false; hd.volumetricDimmer = 1; hd.EnableShadows(true); hd.useContactShadow.useOverride = true; hd.useContactShadow.@override = true;

        string pfad = aus + "/Stimmung.asset"; AssetDatabase.DeleteAsset(pfad); var v = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(v, pfad); T Add<T>() where T : VolumeComponent { var c = v.Add<T>(true); c.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(c, v); foreach (var q in c.parameters) q.overrideState = false; return c; }
        var u = Add<VisualEnvironment>(); u.skyType.Override((int)SkyType.HDRI); u.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
        Himmel(w.bild); var sonne = SonneImHimmel(w.bild); float soll = w.sonne.y + 180; // Himmelsrichtung, aus der das Licht kommt
        var h = Add<HDRISky>(); h.hdriSky.Override(AssetDatabase.LoadAssetAtPath<Cubemap>(w.bild)); h.skyIntensityMode.Override(SkyIntensityMode.Lux); h.desiredLuxValue.Override(w.himmel); h.updateMode.Override(EnvironmentUpdateMode.OnChanged); h.rotation.Override(Mathf.Repeat(DrehungFuer(sonne.x, soll), 360));
        var e = Add<Exposure>(); e.mode.Override(ExposureMode.AutomaticHistogram); e.meteringMode.Override(MeteringMode.CenterWeighted); e.limitMin.Override(w.hell.x); e.limitMax.Override(w.hell.y); e.compensation.Override(w.belichtung); e.adaptationMode.Override(AdaptationMode.Progressive); e.histogramPercentages.Override(new Vector2(30, 85));
        var f = Add<Fog>(); f.enabled.Override(true); f.colorMode.Override(FogColorMode.SkyColor); f.meanFreePath.Override(w.sicht); f.baseHeight.Override(w.nebelboden); f.maximumHeight.Override(w.nebelhoehe); f.maxFogDistance.Override(2500); f.enableVolumetricFog.Override(true); f.tint.Override(w.dunst); f.albedo.Override(w.dunstlicht); f.anisotropy.Override(.62f); f.depthExtent.Override(110); f.globalLightProbeDimmer.Override(.75f); f.multipleScatteringIntensity.Override(.5f); f.denoisingMode.Override(FogDenoisingMode.Both);
        if (w.schattenlicht != 1) { var il = Add<IndirectLightingController>(); il.indirectDiffuseLightingMultiplier.Override(w.schattenlicht); }
        var gi = Add<GlobalIllumination>(); gi.enable.Override(true); gi.quality.Override((int)ScalableSettingLevelParameter.Level.Medium); gi.fullResolutionSS.Override(false); // halbe Auflösung spart gut 3 ms
        var sr = Add<ScreenSpaceReflection>(); sr.enabled.Override(true); sr.usedAlgorithm.Override(ScreenSpaceReflectionAlgorithm.PBRAccumulation); sr.quality.Override((int)ScalableSettingLevelParameter.Level.Medium); sr.reflectSky.Override(true);
        var ao = Add<ScreenSpaceAmbientOcclusion>(); ao.intensity.Override(1.1f); ao.radius.Override(1.6f); ao.directLightingStrength.Override(.15f);
        var ks = Add<ContactShadows>(); ks.enable.Override(true); ks.length.Override(.12f); ks.maxDistance.Override(45);
        var sh = Add<HDShadowSettings>(); sh.maxShadowDistance.Override(w.schatten); sh.cascadeShadowSplitCount.Override(3); sh.cascadeShadowSplit0.Override(.09f); sh.cascadeShadowSplit1.Override(.32f);
        var tm = Add<Tonemapping>(); tm.mode.Override(TonemappingMode.ACES); var bl = Add<Bloom>(); bl.intensity.Override(.16f); bl.scatter.Override(.72f); bl.threshold.Override(0);
        var wb = Add<WhiteBalance>(); wb.temperature.Override(w.waerme); wb.tint.Override(3); var ca = Add<ColorAdjustments>(); ca.contrast.Override(w.kontrast); ca.saturation.Override(w.saettigung); var sm = Add<ShadowsMidtonesHighlights>(); sm.shadows.Override(new Vector4(.96f, .99f, 1.06f, .05f)); sm.highlights.Override(new Vector4(1.05f, 1, .94f, 0));
        var vi = Add<Vignette>(); vi.intensity.Override(.20f); vi.smoothness.Override(.5f); var fg = Add<FilmGrain>(); fg.type.Override(FilmGrainLookup.Thin1); fg.intensity.Override(.16f); var ch = Add<ChromaticAberration>(); ch.intensity.Override(.03f);
        EditorUtility.SetDirty(v); var vg = new GameObject("Stimmung"); vg.transform.SetParent(wurzel); var vol = vg.AddComponent<Volume>(); vol.isGlobal = true; vol.sharedProfile = v; vol.priority = 1;
    }
    // Unity legt die Bildmitte (u = 0,5) eines Rundum-Bilds nach +Z; HDRP dreht den Himmel mit „rotation“ entgegengesetzt zum Kompass
    static float DrehungFuer(float u, float soll) => (u - .5f) * 360 - soll;

    public static void Sonde(Transform w, Vector3 p, Vector3 g)
    {
        var o = new GameObject("Spiegelsonde"); o.transform.SetParent(w); o.transform.position = p; var r = o.AddComponent<ReflectionProbe>(); r.mode = ReflectionProbeMode.Realtime; r.refreshMode = ReflectionProbeRefreshMode.OnAwake; var h = o.AddComponent<HDAdditionalReflectionData>();
        h.mode = ProbeSettings.Mode.Realtime; h.realtimeMode = ProbeSettings.RealtimeMode.OnEnable; h.influenceVolume.shape = InfluenceShape.Box; h.influenceVolume.boxSize = g; h.influenceVolume.boxBlendDistancePositive = h.influenceVolume.boxBlendDistanceNegative = Vector3.one * 3;
    }
    /// Kantenglättung und Effekte für eine Spielkamera
    public static void Kamera(GameObject o)
    {
        var h = o.AddComponent<HDAdditionalCameraData>(); h.antialiasing = HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing; h.TAAQuality = HDAdditionalCameraData.TAAQualityLevel.High; h.taaSharpenStrength = .45f; h.customRenderingSettings = true;
        foreach (var x in new[] { FrameSettingsField.SSGI, FrameSettingsField.SSR, FrameSettingsField.ContactShadows, FrameSettingsField.Volumetrics, FrameSettingsField.ReprojectionForVolumetrics, FrameSettingsField.Decals, FrameSettingsField.MotionVectors, FrameSettingsField.ObjectMotionVectors, FrameSettingsField.SSAO }) { h.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)x] = true; h.renderingPathCustomFrameSettings.SetEnabled(x, true); }
    }
}
