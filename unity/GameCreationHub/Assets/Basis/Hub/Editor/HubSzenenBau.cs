using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Basis.Hub.Editor
{
    /// <summary>Einstellungen für <see cref="HubSzenenBau.Himmel"/>. Die Vorgaben passen zu einem klaren Tag mit tiefer Sonne.</summary>
    public sealed class HimmelWerte
    {
        /// <summary>null = berechneter Himmel, passend zur Sonne. Sonst Pfad einer .hdr-Datei (im Spielordner oder ab Assets/).</summary>
        public string hdri = null;
        /// <summary>Helligkeit des Bild-Himmels in Blendenstufen (EV), nur mit hdri.</summary>
        public float hdriBelichtung = 12f;
        /// <summary>Drehung des Bild-Himmels in Grad, damit seine Sonne zum Licht passt.</summary>
        public float hdriDrehung = 0f;
        /// <summary>Farbe des fernen Bodens unter dem Horizont.</summary>
        public Color bodenTon = new Color(0.16f, 0.14f, 0.11f);
        /// <summary>Echte 3D-Wolken. Sehen gut aus, kosten aber etwa 2–3 ms pro Bild.</summary>
        public bool wolken = false;

        /// <summary>Freie Weglänge im Nebel in Metern: kleiner = dichter. 0 = kein Nebel.</summary>
        public float nebelSicht = 350f;
        public float nebelUnten = 0f;
        /// <summary>Höhe über nebelUnten, in der der Nebel ausläuft.</summary>
        public float nebelHoehe = 45f;
        /// <summary>Bis zu dieser Entfernung wird der Nebel räumlich berechnet (Lichtstrahlen).</summary>
        public float nebelTiefe = 90f;
        public Color nebelFarbe = Color.white;

        /// <summary>Grenzen der automatischen Belichtung in EV100. Draußen am Tag 9–14, Innenräume 3–8, Nacht -1–4.</summary>
        public float belichtungMin = 7f, belichtungMax = 14f;
        /// <summary>Heller (+) oder dunkler (-) in Blendenstufen.</summary>
        public float korrektur = 0.2f;

        public bool ssgi = true;
        public bool ssr = true;
        public float schattenWeite = 120f;
        public float umgebungsSchatten = 0.7f;

        public float bluete = 0.18f;
        public float kontrast = 8f;
        public float saettigung = 4f;
        /// <summary>Wärmer (+) oder kälter (-), -100 bis 100.</summary>
        public float waerme = 0f;
        public float vignette = 0.2f;
        public float korn = 0.12f;
        public float bewegungsunschaerfe = 0.25f;
    }

    /// <summary>
    /// Bausteine für Szenen aus Code ([HubSzene]). Alle Maße in Metern, X = Ost, Y = oben, Z = Nord.
    /// "fuss" ist immer die Mitte der Unterseite. Alles, was hier entsteht, liegt in Assets/Spiele/&lt;slug&gt;/Erzeugt
    /// und wird beim nächsten Lauf überschrieben, nicht verdoppelt.
    /// </summary>
    public static class HubSzenenBau
    {
        static readonly HashSet<string> fertig = new HashSet<string>();
        static readonly List<string> hinweise = new List<string>();

        /// <summary>Ordner des Spiels, zum Beispiel Assets/Spiele/motocross.</summary>
        public static string Spielordner { get; private set; } = "";
        public static string Erzeugtordner => Spielordner + "/Erzeugt";
        /// <summary>Dinge, die nicht wie gewünscht gingen. Der Hub zeigt sie nach dem Szenenbau.</summary>
        public static IReadOnlyList<string> Hinweise => hinweise;

        /// <summary>Stellt den Spielordner ein. Das Werkzeug ruft das vor dem Bauplan auf.</summary>
        public static void Beginne(string slug)
        {
            Spielordner = "Assets/Spiele/" + slug;
            fertig.Clear();
            hinweise.Clear();
        }

        public static void Hinweis(string text)
        {
            if (!hinweise.Contains(text)) hinweise.Add(text);
        }

        /// <summary>Grund, warum das Projekt gerade keine HDRP-Szene bauen kann, sonst null.</summary>
        public static string PipelineFehler()
        {
            if (!(GraphicsSettings.currentRenderPipeline is HDRenderPipelineAsset))
                return "Im Unity-Projekt ist HDRP nicht eingestellt (Project Settings > Graphics: HDRP-Asset eintragen).";
            return Shader.Find("HDRP/Lit") == null ? "Der Shader HDRP/Lit fehlt. Ist das Paket High Definition RP installiert?" : null;
        }

        // ---------- Licht ----------

        /// <summary>
        /// Die Sonne. hoehe = Grad über dem Horizont, richtung = wo sie steht (0 = Nord, 90 = Ost, 180 = Süd, 270 = West).
        /// Mit dem berechneten Himmel sind 100000 lx und etwa 5800 K immer richtig: Er macht tiefe Sonne selbst schwächer und wärmer.
        /// Mit HDRI-Himmel tiefe Sonne von Hand setzen, etwa 20000 lx und 4000 K.
        /// </summary>
        public static Light Sonne(float hoehe = 14f, float richtung = 235f, float lux = 100000f, float kelvin = 5800f)
        {
            var go = new GameObject("Sonne");
            go.transform.rotation = Quaternion.Euler(hoehe, richtung + 180f, 0f);
            HDAdditionalLightData hd = go.AddHDLight(LightType.Directional);
            Light licht = go.GetComponent<Light>();
            licht.lightUnit = LightUnit.Lux;
            licht.intensity = lux;
            licht.useColorTemperature = true;
            licht.color = Color.white;
            licht.colorTemperature = kelvin;
            licht.shadows = LightShadows.Soft;
            hd.angularDiameter = 0.53f;
            hd.SetShadowResolutionOverride(false);
            hd.SetShadowResolutionLevel((int)ScalableSettingLevelParameter.Level.High);
            KontaktSchatten(hd);
            RenderSettings.sun = licht;
            return licht;
        }

        /// <summary>Runde Lampe. 800 lm = helle Glühbirne; draußen bei Tag braucht es mehrere tausend, damit man sie sieht.</summary>
        public static Light Lampe(string name, Vector3 ort, float lumen = 1500f, float kelvin = 2700f, float reichweite = 10f, bool schatten = false)
        {
            var go = new GameObject(name);
            go.transform.position = ort;
            HDAdditionalLightData hd = go.AddHDLight(LightType.Point);
            Light licht = go.GetComponent<Light>();
            licht.lightUnit = LightUnit.Lumen;
            licht.intensity = LightUnitUtils.ConvertIntensity(licht, lumen, LightUnit.Lumen, LightUnit.Candela);
            licht.useColorTemperature = true;
            licht.colorTemperature = kelvin;
            licht.range = reichweite;
            licht.shadows = schatten ? LightShadows.Soft : LightShadows.None;
            hd.shapeRadius = 0.05f;
            return licht;
        }

        static void KontaktSchatten(HDAdditionalLightData hd)
        {
            hd.useContactShadow.useOverride = true;
            hd.useContactShadow.@override = true;
        }

        /// <summary>Himmel, Nebel, Belichtung und Bildlook für die ganze Szene. Das Profil liegt in Erzeugt/Himmel.asset.</summary>
        public static Volume Himmel(HimmelWerte w = null)
        {
            w = w ?? new HimmelWerte();
            PruefePipeline(w);
            VolumeProfile p = LeeresProfil(Erzeugtordner + "/Himmel.asset");

            var umgebung = Teil<VisualEnvironment>(p);
            umgebung.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
            Cubemap bild = string.IsNullOrEmpty(w.hdri) ? null : HimmelBild(Voll(w.hdri));
            if (bild != null)
            {
                umgebung.skyType.Override((int)SkyType.HDRI);
                var himmel = Teil<HDRISky>(p);
                himmel.hdriSky.Override(bild);
                himmel.skyIntensityMode.Override(SkyIntensityMode.Exposure);
                himmel.exposure.Override(w.hdriBelichtung);
                himmel.rotation.Override(Mathf.Repeat(w.hdriDrehung, 360f));
            }
            else
            {
                umgebung.skyType.Override((int)SkyType.PhysicallyBased);
                var himmel = Teil<PhysicallyBasedSky>(p);
                himmel.groundTint.Override(w.bodenTon);
            }

            var wolken = Teil<VolumetricClouds>(p);
            wolken.enable.Override(w.wolken);
            if (w.wolken) wolken.cloudPreset = VolumetricClouds.CloudPresets.Sparse;

            var belichtung = Teil<Exposure>(p);
            belichtung.mode.Override(ExposureMode.AutomaticHistogram);
            belichtung.limitMin.Override(w.belichtungMin);
            belichtung.limitMax.Override(w.belichtungMax);
            belichtung.compensation.Override(w.korrektur);

            var nebel = Teil<Fog>(p);
            nebel.enabled.Override(w.nebelSicht > 0f);
            if (w.nebelSicht > 0f)
            {
                nebel.colorMode.Override(FogColorMode.SkyColor);
                nebel.meanFreePath.Override(Mathf.Max(1f, w.nebelSicht));
                nebel.baseHeight.Override(w.nebelUnten);
                nebel.maximumHeight.Override(w.nebelUnten + w.nebelHoehe);
                nebel.maxFogDistance.Override(5000f);
                nebel.enableVolumetricFog.Override(true);
                nebel.depthExtent.Override(w.nebelTiefe);
                nebel.albedo.Override(w.nebelFarbe);
                // Streut nach vorn: Lichtstrahlen gegen die Sonne.
                nebel.anisotropy.Override(0.6f);
                nebel.denoisingMode.Override(FogDenoisingMode.Both);
            }

            var schatten = Teil<HDShadowSettings>(p);
            schatten.maxShadowDistance.Override(w.schattenWeite);
            schatten.cascadeShadowSplitCount.Override(4);
            schatten.cascadeShadowSplit0.Override(0.07f);
            schatten.cascadeShadowSplit1.Override(0.18f);
            schatten.cascadeShadowSplit2.Override(0.42f);

            var kontakt = Teil<ContactShadows>(p);
            kontakt.enable.Override(true);
            kontakt.length.Override(0.12f);
            kontakt.maxDistance.Override(50f);
            Stufe(kontakt, ScalableSettingLevelParameter.Level.Medium);
            Teil<MicroShadowing>(p).enable.Override(true);

            var ao = Teil<ScreenSpaceAmbientOcclusion>(p);
            ao.intensity.Override(w.umgebungsSchatten);
            ao.radius.Override(1.5f);
            ao.directLightingStrength.Override(0.1f);
            Stufe(ao, ScalableSettingLevelParameter.Level.Medium);

            var ssgi = Teil<GlobalIllumination>(p);
            ssgi.enable.Override(w.ssgi);
            ssgi.tracing.Override(RayCastingMode.RayMarching);
            Stufe(ssgi, ScalableSettingLevelParameter.Level.Medium);

            var ssr = Teil<ScreenSpaceReflection>(p);
            ssr.enabled.Override(w.ssr);
            ssr.tracing.Override(RayCastingMode.RayMarching);
            ssr.usedAlgorithm.Override(ScreenSpaceReflectionAlgorithm.PBRAccumulation);
            Stufe(ssr, ScalableSettingLevelParameter.Level.Medium);

            Teil<Tonemapping>(p).mode.Override(TonemappingMode.ACES);

            var bluete = Teil<Bloom>(p);
            bluete.intensity.Override(w.bluete);
            bluete.scatter.Override(0.7f);
            Stufe(bluete, ScalableSettingLevelParameter.Level.High);

            var farbe = Teil<ColorAdjustments>(p);
            farbe.contrast.Override(w.kontrast);
            farbe.saturation.Override(w.saettigung);
            Teil<WhiteBalance>(p).temperature.Override(w.waerme);

            var rand = Teil<Vignette>(p);
            rand.intensity.Override(w.vignette);
            rand.smoothness.Override(0.45f);

            var korn = Teil<FilmGrain>(p);
            korn.type.Override(FilmGrainLookup.Thin1);
            korn.intensity.Override(w.korn);

            Teil<MotionBlur>(p).intensity.Override(w.bewegungsunschaerfe);
            Teil<DepthOfField>(p).focusMode.Override(DepthOfFieldMode.Off);

            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssetIfDirty(p);

            var go = new GameObject("Himmel");
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 0f;
            volume.sharedProfile = p;
            return volume;
        }

        static T Teil<T>(VolumeProfile p) where T : VolumeComponent
        {
            var t = p.Add<T>();
            AssetDatabase.AddObjectToAsset(t, p);
            return t;
        }

        static void Stufe(VolumeComponentWithQuality t, ScalableSettingLevelParameter.Level stufe)
        {
            t.quality.Override((int)stufe);
        }

        static VolumeProfile LeeresProfil(string pfad)
        {
            Ordner(Erzeugtordner);
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(pfad);
            if (p == null)
            {
                p = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(p, pfad);
                return p;
            }
            p.components.Clear();
            foreach (UnityEngine.Object o in AssetDatabase.LoadAllAssetsAtPath(pfad))
                if (o != null && o != p) UnityEngine.Object.DestroyImmediate(o, true);
            return p;
        }

        static void PruefePipeline(HimmelWerte w)
        {
            if (!(GraphicsSettings.currentRenderPipeline is HDRenderPipelineAsset hdrp)) return;
            RenderPipelineSettings s = hdrp.currentPlatformRenderPipelineSettings;
            if (w.ssgi && !s.supportSSGI) Hinweis("Im HDRP-Asset ist \"Screen Space Global Illumination\" aus, das indirekte Licht fehlt");
            if (w.ssr && !s.supportSSR) Hinweis("Im HDRP-Asset ist \"Screen Space Reflection\" aus, Spiegelungen fehlen");
            if (w.umgebungsSchatten > 0f && !s.supportSSAO) Hinweis("Im HDRP-Asset ist \"Screen Space Ambient Occlusion\" aus");
            if (w.nebelSicht > 0f && !s.supportVolumetrics) Hinweis("Im HDRP-Asset ist \"Volumetric Fog\" aus, Lichtstrahlen fehlen");
            if (w.wolken && !s.supportVolumetricClouds) Hinweis("Im HDRP-Asset ist \"Volumetric Clouds\" aus, die Wolken fehlen");
            if (!s.supportMotionVectors) Hinweis("Im HDRP-Asset ist \"Motion Vectors\" aus, die Kantenglättung zieht dann Schlieren");
        }

        static Cubemap HimmelBild(string pfad)
        {
            if (!(AssetImporter.GetAtPath(pfad) is TextureImporter imp))
            {
                Hinweis("Himmelsbild " + pfad + " fehlt, der berechnete Himmel springt ein");
                return null;
            }
            if (imp.textureShape != TextureImporterShape.TextureCube || imp.maxTextureSize != 2048)
            {
                imp.textureShape = TextureImporterShape.TextureCube;
                imp.maxTextureSize = 2048;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Cubemap>(pfad);
        }

        /// <summary>
        /// Spiegelungen für einen Bereich, wo das Bild selbst keine liefern kann. Wird beim Laden der Szene einmal aufgenommen.
        /// mitte = Aufnahmepunkt, groesse = Bereich in Metern.
        /// </summary>
        public static ReflectionProbe Reflexionssonde(string name, Vector3 mitte, Vector3 groesse)
        {
            var go = new GameObject(name);
            go.transform.position = mitte;
            var sonde = go.AddComponent<ReflectionProbe>();
            var hd = go.AddComponent<HDAdditionalReflectionData>();
            hd.mode = ProbeSettings.Mode.Realtime;
            hd.realtimeMode = ProbeSettings.RealtimeMode.OnEnable;
            hd.influenceVolume.shape = InfluenceShape.Box;
            hd.influenceVolume.boxSize = groesse;
            Vector3 rand = Vector3.Min(groesse * 0.15f, Vector3.one * 2f);
            hd.influenceVolume.boxBlendDistancePositive = rand;
            hd.influenceVolume.boxBlendDistanceNegative = rand;
            return sonde;
        }

        // ---------- Kamera ----------

        /// <summary>Hauptkamera mit zeitlicher Kantenglättung (TAA). blickwinkel = senkrecht in Grad.</summary>
        public static Camera Kamera(Vector3 ort, Vector3 blickAuf, float blickwinkel = 60f, Transform eltern = null)
        {
            var go = new GameObject("Kamera") { tag = "MainCamera" };
            go.transform.SetPositionAndRotation(ort, Blick(ort, blickAuf));
            if (eltern != null) go.transform.SetParent(eltern, true);
            var kamera = go.AddComponent<Camera>();
            kamera.fieldOfView = blickwinkel;
            kamera.nearClipPlane = 0.05f;
            kamera.farClipPlane = 3000f;
            var hd = go.AddComponent<HDAdditionalCameraData>();
            hd.clearColorMode = HDAdditionalCameraData.ClearColorMode.Sky;
            hd.antialiasing = HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
            hd.TAAQuality = HDAdditionalCameraData.TAAQualityLevel.High;
            hd.dithering = true;
            hd.stopNaNs = true;
            go.AddComponent<AudioListener>();
            return kamera;
        }

        /// <summary>Blickpunkt für die Bilder der Hub-Prüfung. blickwinkel 0 = wie die Spielkamera.</summary>
        public static FotoPunkt FotoPunkt(string titel, Vector3 ort, Vector3 blickAuf, float blickwinkel = 0f)
        {
            var go = new GameObject("Foto " + titel);
            go.transform.SetPositionAndRotation(ort, Blick(ort, blickAuf));
            var f = go.AddComponent<FotoPunkt>();
            f.titel = titel;
            f.blickwinkel = blickwinkel;
            return f;
        }

        static Quaternion Blick(Vector3 ort, Vector3 ziel)
        {
            Vector3 r = ziel - ort;
            return r.sqrMagnitude < 1e-6f ? Quaternion.identity : Quaternion.LookRotation(r.normalized, Vector3.up);
        }

        // ---------- Material ----------

        /// <summary>
        /// HDRP/Lit-Material aus einem Ordner mit Bildern: color, normal, rough, ao, metal, disp (.jpg oder .png),
        /// auch mit Vorsatz wie erde_color.jpg. ordner = "Texturen/boden" im Spielordner oder ein Pfad ab Assets/.
        /// kachelMeter = Kantenlänge einer Kachel (scale_m in assets/library/library.json).
        /// glaette dämpft den Glanz (1 = wie im Bild, 0,5 = matter, für Nässe das Bild selbst wechseln).
        /// tiefeCm > 0 nutzt disp für echte Tiefe (Parallax, kostet Leistung).
        /// </summary>
        public static Material Material(string name, string ordner, float kachelMeter = 2f, float glaette = 1f,
            float normalStaerke = 1f, float metall = 0f, Color? toenung = null, float tiefeCm = 0f)
        {
            string quelle = Voll(ordner);
            Material m = HoleMaterial(name);
            m.SetColor("_BaseColor", toenung ?? Color.white);
            m.SetFloat("_Metallic", metall);
            m.SetFloat("_Smoothness", 0.3f * glaette);

            string farbe = Finde(quelle, "color", "albedo", "basecolor", "diff", "diffuse");
            if (farbe == null) Hinweis("Kein Farbbild (color.jpg) in " + quelle + ", das Material " + name + " bleibt einfarbig");
            else m.SetTexture("_BaseColorMap", Bild(farbe, TextureImporterType.Default, true));
            float n = 1f / Mathf.Max(0.01f, kachelMeter);
            m.SetTextureScale("_BaseColorMap", new Vector2(n, n));

            string normal = Finde(quelle, "normal", "nor_gl", "normalgl", "nor");
            m.SetTexture("_NormalMap", normal == null ? null : Bild(normal, TextureImporterType.NormalMap, false));
            m.SetFloat("_NormalScale", normalStaerke);

            Texture2D maske = MaskenBild(name, Finde(quelle, "rough", "roughness"), Finde(quelle, "ao", "ambientocclusion"),
                Finde(quelle, "metal", "metallic", "metalness"), metall);
            m.SetTexture("_MaskMap", maske);
            if (maske != null)
            {
                m.SetFloat("_MetallicRemapMin", 0f);
                m.SetFloat("_MetallicRemapMax", 1f);
                m.SetFloat("_SmoothnessRemapMin", 0f);
                m.SetFloat("_SmoothnessRemapMax", Mathf.Clamp01(glaette));
                m.SetFloat("_AORemapMin", 0f);
                m.SetFloat("_AORemapMax", 1f);
            }

            string hoehe = tiefeCm > 0f ? Finde(quelle, "disp", "displacement", "height") : null;
            m.SetTexture("_HeightMap", hoehe == null ? null : Bild(hoehe, TextureImporterType.Default, false));
            m.SetFloat("_DisplacementMode", hoehe == null ? 0f : 2f); // 2 = Pixel
            m.SetFloat("_HeightPoMAmplitude", tiefeCm);
            return Speichere(m);
        }

        /// <summary>Einfarbiges Material. leuchten in Nits lässt es selbst leuchten (Lampenglas bei Tag etwa 20000, bei Nacht 500).</summary>
        public static Material Farbe(string name, Color farbe, float glaette = 0.35f, float metall = 0f, float leuchten = 0f)
        {
            Material m = HoleMaterial(name);
            m.SetColor("_BaseColor", farbe);
            m.SetFloat("_Smoothness", glaette);
            m.SetFloat("_Metallic", metall);
            m.SetFloat("_UseEmissiveIntensity", 0f);
            m.SetColor("_EmissiveColor", farbe.linear * Mathf.Max(0f, leuchten));
            return Speichere(m);
        }

        /// <summary>Material für <see cref="Gras"/>: Halme, unten dunkel, oben hell, mit leichten Farbunterschieden.</summary>
        public static Material GrasMaterial(string name, Color unten, Color oben)
        {
            const int b = 16, h = 64;
            var bild = new Texture2D(b, h, TextureFormat.RGBA32, false);
            var pixel = new Color[b * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < b; x++)
                {
                    float t = y / (h - 1f);
                    Color c = Color.Lerp(unten, oben, Mathf.Pow(t, 0.8f));
                    float v = Mathf.PerlinNoise(x * 0.73f + 5.1f, 2.7f);
                    c = Color.Lerp(c, new Color(c.r * 1.25f, c.g * 1.02f, c.b * 0.75f), v * 0.7f) * Mathf.Lerp(0.82f, 1.12f, Mathf.PerlinNoise(x * 1.31f, 9.4f));
                    c.a = 1f;
                    pixel[y * b + x] = c;
                }
            bild.SetPixels(pixel);
            string pfad = SchreibePng(name + "_farbe", bild);
            UnityEngine.Object.DestroyImmediate(bild);

            Material m = HoleMaterial(name);
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BaseColorMap", Bild(pfad, TextureImporterType.Default, true));
            m.SetFloat("_Smoothness", 0.25f);
            m.SetFloat("_DoubleSidedEnable", 1f);
            m.SetFloat("_DoubleSidedNormalMode", 2f); // Rückseite behält die Richtung nach oben
            return Speichere(m);
        }

        /// <summary>Gibt es diesen Bilder-Ordner im Spielordner?</summary>
        public static bool Vorhanden(string ordner)
        {
            return Directory.Exists(Platte(Voll(ordner)));
        }

        static Material HoleMaterial(string name)
        {
            string pfad = Erzeugtordner + "/Material/" + Dateiname(name) + ".mat";
            Shader lit = Shader.Find("HDRP/Lit");
            if (lit == null) throw new InvalidOperationException("Der Shader HDRP/Lit fehlt.");
            var m = AssetDatabase.LoadAssetAtPath<Material>(pfad);
            if (m == null)
            {
                Ordner(Erzeugtordner + "/Material");
                m = new Material(lit);
                AssetDatabase.CreateAsset(m, pfad);
            }
            else
            {
                // Alte Einstellungen vollständig weg, die Datei (und alle Verweise darauf) bleibt.
                var frisch = new Material(lit) { name = m.name };
                m.shader = lit;
                m.CopyPropertiesFromMaterial(frisch);
                UnityEngine.Object.DestroyImmediate(frisch);
            }
            m.enableInstancing = true;
            return m;
        }

        static Material Speichere(Material m)
        {
            HDMaterial.ValidateMaterial(m);
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssetIfDirty(m);
            return m;
        }

        static string Finde(string ordner, params string[] arten)
        {
            string platte = Platte(ordner);
            if (!Directory.Exists(platte)) { Hinweis("Der Ordner " + ordner + " fehlt"); return null; }
            string[] dateien = Directory.GetFiles(platte).Select(Path.GetFileName).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            foreach (string art in arten)
                foreach (string d in dateien)
                {
                    string endung = Path.GetExtension(d).ToLowerInvariant();
                    if (endung != ".jpg" && endung != ".jpeg" && endung != ".png") continue;
                    string kern = Path.GetFileNameWithoutExtension(d).ToLowerInvariant();
                    if (kern == art || kern.EndsWith("_" + art, StringComparison.Ordinal) || kern.EndsWith("-" + art, StringComparison.Ordinal))
                        return ordner + "/" + d;
                }
            return null;
        }

        /// <summary>Lädt ein Bild und stellt den Import passend ein (Datenbilder ohne Farbraum).</summary>
        static Texture2D Bild(string pfad, TextureImporterType art, bool farbe)
        {
            if (!(AssetImporter.GetAtPath(pfad) is TextureImporter imp))
            {
                AssetDatabase.ImportAsset(pfad);
                imp = AssetImporter.GetAtPath(pfad) as TextureImporter;
                if (imp == null) { Hinweis("Das Bild " + pfad + " lässt sich nicht einlesen"); return null; }
            }
            // Unity schaltet sRGB bei Normalen-Bildern selbst ab.
            bool passt = imp.textureType == art && imp.anisoLevel == 8 && imp.maxTextureSize == 2048 && imp.mipmapEnabled
                && imp.wrapMode == TextureWrapMode.Repeat && (art == TextureImporterType.NormalMap || imp.sRGBTexture == farbe);
            if (!passt)
            {
                imp.textureType = art;
                if (art != TextureImporterType.NormalMap) imp.sRGBTexture = farbe;
                imp.mipmapEnabled = true;
                imp.anisoLevel = 8;
                imp.maxTextureSize = 2048;
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(pfad);
        }

        /// <summary>HDRP-Maske: R = Metall, G = Umgebungsschatten, B = Detail, A = Glätte (Gegenteil von Rauheit).</summary>
        static Texture2D MaskenBild(string name, string rauh, string ao, string metall, float metallWert)
        {
            if (rauh == null && ao == null && metall == null) return null;
            string ziel = Erzeugtordner + "/Material/" + Dateiname(name) + "_maske_m"
                + Mathf.RoundToInt(Mathf.Clamp01(metallWert) * 100f).ToString(CultureInfo.InvariantCulture) + ".png";
            DateTime stand = File.Exists(Platte(ziel)) ? File.GetLastWriteTimeUtc(Platte(ziel)) : DateTime.MinValue;
            bool frisch = new[] { rauh, ao, metall }.Where(x => x != null).All(x => File.GetLastWriteTimeUtc(Platte(x)) <= stand);
            if (!frisch)
            {
                Color32[] r = Pixel(rauh, out int rb, out int rh);
                Color32[] a = Pixel(ao, out int ab, out int ah);
                Color32[] m = Pixel(metall, out int mb, out int mh);
                int b = Mathf.Max(rb, ab, mb), h = Mathf.Max(rh, ah, mh);
                if (b == 0 || h == 0) return null;
                byte festMetall = (byte)Mathf.RoundToInt(Mathf.Clamp01(metallWert) * 255f);
                var aus = new Color32[b * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < b; x++)
                    {
                        byte rau = r == null ? (byte)180 : r[y * rh / h * rb + x * rb / b].r;
                        byte occ = a == null ? (byte)255 : a[y * ah / h * ab + x * ab / b].r;
                        byte met = m == null ? festMetall : m[y * mh / h * mb + x * mb / b].r;
                        aus[y * b + x] = new Color32(met, occ, 128, (byte)(255 - rau));
                    }
                var bild = new Texture2D(b, h, TextureFormat.RGBA32, false);
                bild.SetPixels32(aus);
                Ordner(Erzeugtordner + "/Material");
                File.WriteAllBytes(Platte(ziel), bild.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(bild);
                AssetDatabase.ImportAsset(ziel);
            }
            return Bild(ziel, TextureImporterType.Default, false);
        }

        static Color32[] Pixel(string pfad, out int b, out int h)
        {
            b = h = 0;
            if (pfad == null) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!t.LoadImage(File.ReadAllBytes(Platte(pfad)))) { Hinweis("Das Bild " + pfad + " ist kaputt"); return null; }
                b = t.width;
                h = t.height;
                return t.GetPixels32();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(t);
            }
        }

        static string SchreibePng(string name, Texture2D bild)
        {
            string pfad = Erzeugtordner + "/Material/" + Dateiname(name) + ".png";
            byte[] neu = bild.EncodeToPNG();
            Ordner(Erzeugtordner + "/Material");
            if (File.Exists(Platte(pfad)) && File.ReadAllBytes(Platte(pfad)).SequenceEqual(neu)) return pfad;
            File.WriteAllBytes(Platte(pfad), neu);
            AssetDatabase.ImportAsset(pfad);
            return pfad;
        }

        // ---------- Formen ----------

        /// <summary>
        /// Gelände als Gitter, Mitte bei (0, 0). hoehe(x, z) gibt die Höhe in Metern (null = eben).
        /// raster = Abstand der Punkte in Metern.
        /// </summary>
        public static GameObject Boden(string name, float breite, float laenge, Material material,
            Func<float, float, float> hoehe = null, float raster = 1f)
        {
            if (hoehe == null) { hoehe = (x, z) => 0f; raster = Mathf.Max(raster, Mathf.Max(breite, laenge) / 20f); }
            int nx = Mathf.Clamp(Mathf.CeilToInt(breite / raster), 1, 1000), nz = Mathf.Clamp(Mathf.CeilToInt(laenge / raster), 1, 1000);
            var orte = new Vector3[(nx + 1) * (nz + 1)];
            var normalen = new Vector3[orte.Length];
            var uv = new Vector2[orte.Length];
            var ecken = new int[nx * nz * 6];
            float e = Mathf.Min(breite / nx, laenge / nz) * 0.5f;
            for (int j = 0, i = 0; j <= nz; j++)
                for (int k = 0; k <= nx; k++, i++)
                {
                    float x = (k / (float)nx - 0.5f) * breite, z = (j / (float)nz - 0.5f) * laenge;
                    orte[i] = new Vector3(x, hoehe(x, z), z);
                    normalen[i] = new Vector3(hoehe(x - e, z) - hoehe(x + e, z), 2f * e, hoehe(x, z - e) - hoehe(x, z + e)).normalized;
                    uv[i] = new Vector2(x, z);
                }
            for (int j = 0, t = 0; j < nz; j++)
                for (int k = 0; k < nx; k++)
                {
                    int a = j * (nx + 1) + k, b = a + nx + 1;
                    ecken[t++] = a; ecken[t++] = b; ecken[t++] = a + 1;
                    ecken[t++] = a + 1; ecken[t++] = b; ecken[t++] = b + 1;
                }
            var netz = new Mesh();
            if (orte.Length > 65000) netz.indexFormat = IndexFormat.UInt32;
            netz.vertices = orte;
            netz.normals = normalen;
            netz.uv = uv;
            netz.triangles = ecken;
            netz.RecalculateTangents();
            netz = Netz("boden_" + name, netz);

            GameObject go = Ding(name, netz, material, Vector3.zero, Quaternion.identity, null);
            go.AddComponent<MeshCollider>().sharedMesh = netz;
            return Fest(go);
        }

        /// <summary>
        /// Quader mit leicht gebrochenen Kanten (fase in Metern), damit sie Licht fangen. Textur in echten Metern, mit Kollision.
        /// fuss = Mitte der Unterseite, drehung = Grad um die Hochachse. fest = bewegt sich nie.
        /// </summary>
        public static GameObject Quader(string name, Vector3 fuss, Vector3 groesse, Material material, float drehung = 0f,
            float fase = 0.02f, Transform eltern = null, bool fest = true)
        {
            return Quader(name, fuss, groesse, material, Quaternion.Euler(0f, drehung, 0f), fase, eltern, fest);
        }

        /// <summary>Quader mit freier Drehung um den Fußpunkt (Bögen, Rampen, umgestürzte Teile).</summary>
        public static GameObject Quader(string name, Vector3 fuss, Vector3 groesse, Material material, Quaternion drehung,
            float fase = 0.02f, Transform eltern = null, bool fest = true)
        {
            groesse = Vector3.Max(groesse, Vector3.one * 0.005f);
            fase = Mathf.Clamp(fase, 0f, Mathf.Min(groesse.x, groesse.y, groesse.z) * 0.3f);
            string netzName = "quader_" + Mass(groesse.x) + "x" + Mass(groesse.y) + "x" + Mass(groesse.z) + "_" + Mass(fase);
            Mesh netz = VonHeute(netzName) ?? Netz(netzName, QuaderNetz(groesse, fase));
            GameObject go = Ding(name, netz, material, fuss, drehung, eltern);
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, groesse.y * 0.5f, 0f);
            box.size = groesse;
            return fest ? Fest(go) : go;
        }

        /// <summary>Runde Säule oder Kegelstumpf, mit Kollision. radiusOben &lt; 0 = wie unten. Bis 8 Seiten bleiben die Kanten scharf.</summary>
        public static GameObject Zylinder(string name, Vector3 fuss, float radius, float hoehe, Material material,
            float radiusOben = -1f, int seiten = 28, Transform eltern = null, bool fest = true)
        {
            if (radiusOben < 0f) radiusOben = radius;
            seiten = Mathf.Clamp(seiten, 3, 96);
            string netzName = "zylinder_" + Mass(radius) + "_" + Mass(radiusOben) + "x" + Mass(hoehe) + "_" + seiten;
            Mesh netz = VonHeute(netzName) ?? Netz(netzName, ZylinderNetz(radius, radiusOben, hoehe, seiten));
            GameObject go = Ding(name, netz, material, fuss, Quaternion.identity, eltern);
            var c = go.AddComponent<MeshCollider>();
            c.sharedMesh = netz;
            c.convex = true;
            return fest ? Fest(go) : go;
        }

        /// <summary>Unregelmäßiger Stein. Gleicher Keim = gleiche Form. Zehn bis dreißig Prozent im Boden versenken.</summary>
        public static GameObject Fels(string name, Vector3 fuss, Vector3 groesse, Material material, int keim = 1,
            float drehung = 0f, Transform eltern = null, bool fest = true)
        {
            string netzName = "fels_" + Mass(groesse.x) + "x" + Mass(groesse.y) + "x" + Mass(groesse.z) + "_" + keim.ToString(CultureInfo.InvariantCulture);
            Mesh netz = VonHeute(netzName) ?? Netz(netzName, FelsNetz(groesse, keim));
            GameObject go = Ding(name, netz, material, fuss, Quaternion.Euler(0f, drehung, 0f), eltern);
            var c = go.AddComponent<MeshCollider>();
            c.sharedMesh = netz;
            c.convex = true;
            return fest ? Fest(go) : go;
        }

        /// <summary>
        /// Wiese aus echten Halmen auf einem Rechteck (mitte/groesse in x und z). hoehe = dieselbe Funktion wie beim Boden,
        /// wo(x, z) = false lässt Stellen frei (Wege, Häuser). dichte = Büschel je Quadratmeter.
        /// Vier Stücke werden vielfach wiederverwendet und in der Ferne ausgeblendet.
        /// </summary>
        public static Transform Gras(string name, Vector2 mitte, Vector2 groesse, Material material,
            Func<float, float, float> hoehe = null, Func<float, float, bool> wo = null,
            float dichte = 9f, float halmHoehe = 0.28f, int keim = 1)
        {
            const float stueck = 1.5f;
            const int sorten = 4;
            hoehe = hoehe ?? ((x, z) => 0f);
            wo = wo ?? ((x, z) => true);
            Transform gruppe = Gruppe(name);
            var netze = new Mesh[sorten];
            for (int i = 0; i < sorten; i++)
            {
                string netzName = "gras_" + Mass(dichte) + "_" + Mass(halmHoehe) + "_" + keim + "_" + i;
                netze[i] = VonHeute(netzName) ?? Netz(netzName, GrasNetz(stueck, Mathf.RoundToInt(dichte * stueck * stueck), halmHoehe, keim * 31 + i));
            }
            var zufall = new System.Random(keim);
            int nx = Mathf.Max(1, Mathf.RoundToInt(groesse.x / stueck)), nz = Mathf.Max(1, Mathf.RoundToInt(groesse.y / stueck));
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    float x = mitte.x + (i + 0.5f - nx * 0.5f) * stueck + (float)(zufall.NextDouble() - 0.5) * 0.3f;
                    float z = mitte.y + (j + 0.5f - nz * 0.5f) * stueck + (float)(zufall.NextDouble() - 0.5) * 0.3f;
                    int sorte = zufall.Next(sorten);
                    float dreh = zufall.Next(4) * 90f, gross = 0.8f + (float)zufall.NextDouble() * 0.5f;
                    if (!wo(x, z)) continue;
                    const float e = 0.4f;
                    var oben = new Vector3(hoehe(x - e, z) - hoehe(x + e, z), 2f * e, hoehe(x, z - e) - hoehe(x, z + e)).normalized;
                    Quaternion lage = Quaternion.FromToRotation(Vector3.up, oben) * Quaternion.Euler(0f, dreh, 0f);
                    GameObject go = Ding("Gras", netze[sorte], material, new Vector3(x, hoehe(x, z) - 0.02f, z), lage, gruppe);
                    go.transform.localScale = new Vector3(1f, gross, 1f);
                    var r = go.GetComponent<MeshRenderer>();
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    var lod = go.AddComponent<LODGroup>();
                    lod.SetLODs(new[] { new LOD(0.03f, new Renderer[] { r }) });
                    lod.RecalculateBounds();
                }
            return gruppe;
        }

        /// <summary>Leeres Objekt zum Ordnen.</summary>
        public static Transform Gruppe(string name, Transform eltern = null)
        {
            var go = new GameObject(name);
            if (eltern != null) go.transform.SetParent(eltern, false);
            return go.transform;
        }

        /// <summary>Speichert ein selbst gebautes Netz in Erzeugt/Netze (überschreibt den alten Stand) und gibt das gespeicherte zurück.</summary>
        public static Mesh Netz(string name, Mesh netz)
        {
            string datei = Dateiname(name);
            string pfad = Erzeugtordner + "/Netze/" + datei + ".asset";
            netz.name = datei;
            fertig.Add(pfad);
            var alt = AssetDatabase.LoadAssetAtPath<Mesh>(pfad);
            if (alt == null)
            {
                Ordner(Erzeugtordner + "/Netze");
                AssetDatabase.CreateAsset(netz, pfad);
                return netz;
            }
            EditorUtility.CopySerialized(netz, alt);
            UnityEngine.Object.DestroyImmediate(netz);
            EditorUtility.SetDirty(alt);
            return alt;
        }

        /// <summary>In diesem Lauf schon gebautes Netz, sonst null.</summary>
        static Mesh VonHeute(string name)
        {
            string pfad = Erzeugtordner + "/Netze/" + Dateiname(name) + ".asset";
            if (!fertig.Contains(pfad)) return null;
            var m = AssetDatabase.LoadAssetAtPath<Mesh>(pfad);
            return m == null ? null : m;
        }

        /// <summary>
        /// Fertiges 3D-Modell (.fbx/.obj) aus einem Ordner, mit den Bildern daneben als HDRP-Material, zum Beispiel "CC0/boulder_01"
        /// (geladen mit tools/unity/hub.mjs holen). fuss = Mitte der Unterseite, groesse = Faktor zur echten Größe. Mit Kollision.
        /// </summary>
        public static GameObject Modell(string name, string ordner, Vector3 fuss, float drehung = 0f, float groesse = 1f,
            Transform eltern = null, bool fest = true)
        {
            string quelle = Voll(ordner), datei = null;
            if (Directory.Exists(Platte(quelle)))
                datei = Directory.GetFiles(Platte(quelle)).Where(f => f.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)
                    || f.EndsWith(".obj", StringComparison.OrdinalIgnoreCase)).OrderBy(f => f, StringComparer.Ordinal).FirstOrDefault();
            var vorlage = datei == null ? null : AssetDatabase.LoadAssetAtPath<GameObject>(quelle + "/" + Path.GetFileName(datei));
            if (vorlage == null) throw new InvalidOperationException("Kein 3D-Modell (.fbx) in " + quelle);

            var halter = new GameObject(name);
            if (eltern != null) halter.transform.SetParent(eltern, false);
            var modell = (GameObject)PrefabUtility.InstantiatePrefab(vorlage);
            modell.transform.SetParent(halter.transform, false);
            string matName = "modell_" + Dateiname(ordner);
            string matPfad = Erzeugtordner + "/Material/" + Dateiname(matName) + ".mat";
            // Zehn gleiche Steine: Material nur einmal rechnen
            Material material = fertig.Add(matPfad) ? Material(matName, ordner, 1f) : AssetDatabase.LoadAssetAtPath<Material>(matPfad);

            Bounds? kasten = null;
            foreach (Renderer r in modell.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterials = Enumerable.Repeat(material, Mathf.Max(1, r.sharedMaterials.Length)).ToArray();
                if (kasten == null) kasten = r.bounds;
                else { Bounds b = kasten.Value; b.Encapsulate(r.bounds); kasten = b; }
                var netz = r.GetComponent<MeshFilter>();
                if (netz != null && netz.sharedMesh != null) r.gameObject.AddComponent<MeshCollider>().sharedMesh = netz.sharedMesh;
            }
            if (kasten != null)
            {
                Vector3 unten = new Vector3(kasten.Value.center.x, kasten.Value.min.y, kasten.Value.center.z) - halter.transform.position;
                modell.transform.position -= unten;
            }
            halter.transform.localScale = Vector3.one * Mathf.Max(0.001f, groesse);
            halter.transform.localPosition = fuss;
            halter.transform.localRotation = Quaternion.Euler(0f, drehung, 0f);
            return fest ? Fest(halter) : halter;
        }

        /// <summary>Markiert ein Objekt samt Kindern als unbewegt (Zusammenfassen, Verdecken, Spiegelungen).</summary>
        public static GameObject Fest(GameObject go)
        {
            const StaticEditorFlags f = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic
                | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, f);
            return go;
        }

        static GameObject Ding(string name, Mesh netz, Material material, Vector3 ort, Quaternion drehung, Transform eltern)
        {
            var go = new GameObject(name);
            if (eltern != null) go.transform.SetParent(eltern, false);
            go.transform.localPosition = ort;
            go.transform.localRotation = drehung;
            go.AddComponent<MeshFilter>().sharedMesh = netz;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        // ---------- Netze rechnen ----------

        sealed class NetzBau
        {
            readonly List<Vector3> orte = new List<Vector3>(), normalen = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> ecken = new List<int>();

            public int Punkt(Vector3 ort, Vector3 normale, Vector2 t)
            {
                orte.Add(ort);
                normalen.Add(normale);
                uv.Add(t);
                return orte.Count - 1;
            }

            /// <summary>Dreieck; die Reihenfolge wird so gedreht, dass die Vorderseite zur Normalen zeigt.</summary>
            public void Dreieck(int a, int b, int c)
            {
                Vector3 vorn = Vector3.Cross(orte[b] - orte[a], orte[c] - orte[a]);
                bool richtig = Vector3.Dot(vorn, normalen[a] + normalen[b] + normalen[c]) >= 0f;
                ecken.Add(a);
                ecken.Add(richtig ? b : c);
                ecken.Add(richtig ? c : b);
            }

            public Mesh Fertig()
            {
                var m = new Mesh();
                if (orte.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(orte);
                m.SetNormals(normalen);
                m.SetUVs(0, uv);
                m.SetTriangles(ecken, 0);
                m.RecalculateBounds();
                m.RecalculateTangents();
                return m;
            }
        }

        /// <summary>Texturlage in Metern, von der Fläche aus gesehen, zu der die Normale am ehesten zeigt.</summary>
        static Vector2 Kachel(Vector3 p, int achse, float vorzeichen)
        {
            switch (achse)
            {
                case 0: return new Vector2(p.z * vorzeichen, p.y);
                case 1: return new Vector2(p.x, p.z * vorzeichen);
                default: return new Vector2(-p.x * vorzeichen, p.y);
            }
        }

        static Mesh QuaderNetz(Vector3 g, float f)
        {
            var n = new NetzBau();
            Vector3 h = g * 0.5f, hoch = new Vector3(0f, h.y, 0f);

            // Punkt auf der Fläche "achse", an der Ecke mit den Vorzeichen s, um die Fase eingerückt.
            Vector3 P(Vector3 s, int achse)
            {
                Vector3 p = Vector3.zero;
                for (int i = 0; i < 3; i++) p[i] = s[i] * (i == achse ? h[i] : h[i] - f);
                return p + hoch;
            }
            Vector3 N(Vector3 s, int achse)
            {
                Vector3 v = Vector3.zero;
                v[achse] = s[achse];
                return v;
            }
            int E(Vector3 s, int achse, int textur) => n.Punkt(P(s, achse), N(s, achse), Kachel(P(s, achse), textur, s[textur]));
            void Viereck(int a, int b, int c, int d) { n.Dreieck(a, b, c); n.Dreieck(a, c, d); }

            for (int a = 0; a < 3; a++)
            {
                int u = (a + 1) % 3, v = (a + 2) % 3;
                for (int sa = -1; sa <= 1; sa += 2)
                {
                    Vector3 S(int su, int sv) { Vector3 s = Vector3.zero; s[a] = sa; s[u] = su; s[v] = sv; return s; }
                    Viereck(E(S(-1, -1), a, a), E(S(1, -1), a, a), E(S(1, 1), a, a), E(S(-1, 1), a, a));
                    if (f <= 0f) continue;
                    // Kante zwischen den Flächen a und u, entlang v.
                    for (int su = -1; su <= 1; su += 2)
                        Viereck(E(S(su, -1), a, a), E(S(su, 1), a, a), E(S(su, 1), u, a), E(S(su, -1), u, a));
                }
            }
            if (f > 0f)
                for (int i = 0; i < 8; i++)
                {
                    var s = new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
                    n.Dreieck(E(s, 0, 0), E(s, 1, 0), E(s, 2, 0));
                }
            return n.Fertig();
        }

        static Mesh ZylinderNetz(float ru, float ro, float h, int seiten)
        {
            var n = new NetzBau();
            float neigung = (ru - ro) / Mathf.Max(0.001f, h);
            float umfang = 2f * Mathf.PI * Mathf.Max(ru, ro);
            int mu = n.Punkt(Vector3.zero, Vector3.down, Vector2.zero), mo = n.Punkt(new Vector3(0f, h, 0f), Vector3.up, Vector2.zero);
            // Wenige Seiten = Kanten sollen scharf sein (Pfeiler, Kristalle): jede Fläche bekommt ihre eigene Normale.
            if (seiten <= 8)
            {
                Vector3 Rand(int i) { float w = i / (float)seiten * 2f * Mathf.PI; return new Vector3(Mathf.Cos(w), 0f, Mathf.Sin(w)); }
                for (int i = 0; i < seiten; i++)
                {
                    Vector3 a = Rand(i), b = Rand(i + 1), hoch = new Vector3(0f, h, 0f);
                    float kante = (b - a).magnitude, bu = kante * ru, bo = kante * ro;
                    // Neigung der ebenen Fläche: Abstand Mitte–Kante statt Mitte–Ecke.
                    float inkreis = Mathf.Cos(Mathf.PI / seiten);
                    Vector3 mitte = (a + b).normalized;
                    Vector3 flach = new Vector3(mitte.x, neigung * inkreis, mitte.z).normalized;
                    int p0 = n.Punkt(a * ru, flach, new Vector2(-bu * 0.5f, 0f)), p1 = n.Punkt(b * ru, flach, new Vector2(bu * 0.5f, 0f));
                    int p2 = n.Punkt(a * ro + hoch, flach, new Vector2(-bo * 0.5f, h)), p3 = n.Punkt(b * ro + hoch, flach, new Vector2(bo * 0.5f, h));
                    n.Dreieck(p0, p2, p1);
                    n.Dreieck(p1, p2, p3);
                    n.Dreieck(mu, n.Punkt(a * ru, Vector3.down, new Vector2(a.x, a.z) * ru), n.Punkt(b * ru, Vector3.down, new Vector2(b.x, b.z) * ru));
                    n.Dreieck(mo, n.Punkt(a * ro + hoch, Vector3.up, new Vector2(a.x, a.z) * ro), n.Punkt(b * ro + hoch, Vector3.up, new Vector2(b.x, b.z) * ro));
                }
                return n.Fertig();
            }
            int[] vorher = null;
            for (int i = 0; i <= seiten; i++)
            {
                float t = i / (float)seiten, w = t * 2f * Mathf.PI;
                var r = new Vector3(Mathf.Cos(w), 0f, Mathf.Sin(w));
                Vector3 normale = new Vector3(r.x, neigung, r.z).normalized;
                Vector3 unten = r * ru, oben = r * ro + new Vector3(0f, h, 0f);
                int[] jetzt =
                {
                    n.Punkt(unten, normale, new Vector2(t * umfang, 0f)),
                    n.Punkt(oben, normale, new Vector2(t * umfang, h)),
                    n.Punkt(unten, Vector3.down, new Vector2(unten.x, unten.z)),
                    n.Punkt(oben, Vector3.up, new Vector2(oben.x, oben.z)),
                };
                if (vorher != null)
                {
                    n.Dreieck(vorher[0], vorher[1], jetzt[0]);
                    n.Dreieck(jetzt[0], vorher[1], jetzt[1]);
                    n.Dreieck(mu, vorher[2], jetzt[2]);
                    n.Dreieck(mo, vorher[3], jetzt[3]);
                }
                vorher = jetzt;
            }
            return n.Fertig();
        }

        static float Rauschen(Vector3 p)
        {
            return (Mathf.PerlinNoise(p.x + 31.7f, p.y + 11.3f) + Mathf.PerlinNoise(p.y + 57.1f, p.z + 83.9f) + Mathf.PerlinNoise(p.z + 19.4f, p.x + 71.6f)) / 3f;
        }

        static Mesh FelsNetz(Vector3 groesse, int keim)
        {
            // Würfel fein teilen und zur Kugel aufblasen, dann verbeulen und mit Ebenen abschlagen (flache Bruchkanten).
            const int teile = 14;
            var zufall = new System.Random(keim);
            float Z(float a, float b) => a + (b - a) * (float)zufall.NextDouble();
            var versatz = new Vector3(Z(0f, 90f), Z(0f, 90f), Z(0f, 90f));
            var ebenen = new List<Vector4>();
            for (int i = 0; i < 9; i++)
            {
                Vector3 r = new Vector3(Z(-1f, 1f), Z(-0.6f, 1f), Z(-1f, 1f)).normalized;
                ebenen.Add(new Vector4(r.x, r.y, r.z, Z(0.68f, 0.9f)));
            }
            Vector3 Form(Vector3 r)
            {
                Vector3 p = r * (0.88f + 0.34f * (Rauschen(r * 1.6f + versatz) - 0.5f) + 0.10f * (Rauschen(r * 5f + versatz) - 0.5f));
                foreach (Vector4 e in ebenen)
                {
                    var en = new Vector3(e.x, e.y, e.z);
                    float drueber = Vector3.Dot(p, en) - e.w;
                    if (drueber > 0f) p -= en * (drueber * 0.92f);
                }
                p.y = Mathf.Max(p.y, -0.55f);
                return Vector3.Scale(new Vector3(p.x, p.y + 0.55f, p.z), new Vector3(groesse.x * 0.5f, groesse.y / 1.4f, groesse.z * 0.5f));
            }

            var n = new NetzBau();
            for (int a = 0; a < 3; a++)
                for (int s = -1; s <= 1; s += 2)
                {
                    int u = (a + 1) % 3, v = (a + 2) % 3;
                    var reihe = new int[teile + 1, teile + 1];
                    Vector3 R(float x, float y) { Vector3 r = Vector3.zero; r[a] = s; r[u] = x; r[v] = y; return r.normalized; }
                    for (int j = 0; j <= teile; j++)
                        for (int i = 0; i <= teile; i++)
                        {
                            float x = i * 2f / teile - 1f, y = j * 2f / teile - 1f;
                            const float d = 0.06f;
                            Vector3 p = Form(R(x, y));
                            Vector3 normale = Vector3.Cross(Form(R(x + d, y)) - Form(R(x - d, y)), Form(R(x, y + d)) - Form(R(x, y - d)));
                            if (Vector3.Dot(normale, R(x, y)) < 0f) normale = -normale;
                            normale = normale.sqrMagnitude < 1e-12f ? R(x, y) : normale.normalized;
                            reihe[i, j] = n.Punkt(p, normale, Kachel(p, a, s));
                        }
                    for (int j = 0; j < teile; j++)
                        for (int i = 0; i < teile; i++)
                        {
                            n.Dreieck(reihe[i, j], reihe[i + 1, j], reihe[i + 1, j + 1]);
                            n.Dreieck(reihe[i, j], reihe[i + 1, j + 1], reihe[i, j + 1]);
                        }
                }
            return n.Fertig();
        }

        static Mesh GrasNetz(float stueck, int bueschel, float halmHoehe, int keim)
        {
            var n = new NetzBau();
            var zufall = new System.Random(keim);
            float Z(float a, float b) => a + (b - a) * (float)zufall.NextDouble();
            for (int i = 0; i < bueschel; i++)
            {
                var fuss = new Vector3(Z(-0.5f, 0.5f) * stueck, 0f, Z(-0.5f, 0.5f) * stueck);
                int halme = zufall.Next(5, 9);
                for (int k = 0; k < halme; k++)
                {
                    float w = Z(0f, Mathf.PI * 2f), h = halmHoehe * Z(0.55f, 1.25f), breit = Z(0.006f, 0.012f), bogen = h * Z(0.15f, 0.65f);
                    var weg = new Vector3(Mathf.Cos(w), 0f, Mathf.Sin(w));
                    var quer = new Vector3(-weg.z, 0f, weg.x) * breit;
                    Vector3 a = fuss + weg * Z(0f, 0.05f), b = a + weg * (bogen * 0.35f) + Vector3.up * (h * 0.6f), c = a + weg * bogen + Vector3.up * h;
                    // Normalen fast nach oben: Die Wiese nimmt das Licht des Bodens an und flimmert nicht.
                    Vector3 normale = (Vector3.up + weg * 0.35f).normalized;
                    float spalte = (zufall.Next(16) + 0.5f) / 16f;
                    int p0 = n.Punkt(a - quer, normale, new Vector2(spalte, 0.02f)), p1 = n.Punkt(a + quer, normale, new Vector2(spalte, 0.02f));
                    int p2 = n.Punkt(b - quer * 0.8f, normale, new Vector2(spalte, 0.6f)), p3 = n.Punkt(b + quer * 0.8f, normale, new Vector2(spalte, 0.6f));
                    int p4 = n.Punkt(c, normale, new Vector2(spalte, 0.98f));
                    n.Dreieck(p0, p2, p1);
                    n.Dreieck(p1, p2, p3);
                    n.Dreieck(p2, p4, p3);
                }
            }
            return n.Fertig();
        }

        // ---------- Pfade ----------

        static string Voll(string pfad)
        {
            pfad = pfad.Replace('\\', '/').Trim('/');
            return pfad.StartsWith("Assets/", StringComparison.Ordinal) || pfad.StartsWith("Packages/", StringComparison.Ordinal) ? pfad : Spielordner + "/" + pfad;
        }

        static string Platte(string assetPfad)
        {
            return Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPfad);
        }

        static void Ordner(string pfad)
        {
            if (AssetDatabase.IsValidFolder(pfad)) return;
            string eltern = Path.GetDirectoryName(pfad).Replace('\\', '/');
            Ordner(eltern);
            AssetDatabase.CreateFolder(eltern, Path.GetFileName(pfad));
        }

        static string Dateiname(string name)
        {
            char[] c = name.Trim().Select(x => char.IsLetterOrDigit(x) || x == '_' || x == '-' ? x : '_').ToArray();
            return c.Length == 0 ? "ohne-namen" : new string(c);
        }

        /// <summary>Meter als Millimeter-Zahl für Dateinamen.</summary>
        static string Mass(float m)
        {
            return Mathf.RoundToInt(m * 1000f).ToString(CultureInfo.InvariantCulture);
        }
    }
}
