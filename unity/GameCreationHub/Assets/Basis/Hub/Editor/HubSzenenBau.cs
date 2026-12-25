using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// Das Repertoire (Assets/Basis/Repertoire/Editor) baut auf denselben Helfern auf.
[assembly: InternalsVisibleTo("Basis.Repertoire.Editor")]

namespace Basis.Hub.Editor
{
    /// <summary>Einstellungen für <see cref="HubSzenenBau.Himmel"/>. Die Vorgaben passen zu einem klaren Tag mit tiefer Sonne.</summary>
    public sealed class HimmelWerte
    {
        /// <summary>null = berechneter Himmel, passend zur Sonne. Sonst Pfad einer .hdr-Datei (im Spielordner oder ab Assets/).</summary>
        public string hdri = null;
        /// <summary>Helligkeit des Bild-Himmels in Blendenstufen (EV), nur mit hdri.</summary>
        public float hdriBelichtung = 12f;
        /// <summary>Beleuchtungsstärke des Bild-Himmels in Lux, über 0 gilt sie statt hdriBelichtung. Tiefe Sonne etwa 4000, Mittag 20000.</summary>
        public float hdriLux = 0f;
        /// <summary>
        /// Lux, die das Bild ungeändert auf den Boden wirft. 0 = 1 annehmen (dann ist hdriLux nur ein Faktor, je nach Bild 2- bis 5-mal zu hell).
        /// Repertoire.Stimmung rechnet den Wert aus dem Bild, damit stimmt hdriLux.
        /// </summary>
        public float hdriOberlicht = 0f;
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

    /// <summary>Eine Schicht für <see cref="HubSzenenBau.BodenGemisch"/>. kachelMeter 0 = aus dem Katalog des Repertoires ("rep:…"), sonst 2 m.</summary>
    public sealed class BodenLage
    {
        public string ordner;
        public float kachelMeter = 2f, glaette = 0.8f, normalStaerke = 1f;
        public Color toenung = Color.white;
        public BodenLage(string ordner, float kachelMeter = 0f, Color? toenung = null, float glaette = 0.8f, float normalStaerke = 1f)
        {
            this.ordner = ordner; this.kachelMeter = kachelMeter; this.toenung = toenung ?? Color.white; this.glaette = glaette; this.normalStaerke = normalStaerke;
        }
    }

    /// <summary>
    /// Bausteine für Szenen aus Code ([HubSzene]). Alle Maße in Metern, X = Ost, Y = oben, Z = Nord.
    /// "fuss" ist immer die Mitte der Unterseite. Alles, was hier entsteht, liegt in Assets/Spiele/&lt;slug&gt;/Erzeugt
    /// und wird beim nächsten Lauf überschrieben, nicht verdoppelt.
    /// </summary>
    public static class HubSzenenBau
    {
        internal static readonly HashSet<string> fertig = new HashSet<string>();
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
            vorlagen.Clear();
            RepertoireKatalog.Vergiss();
        }

        /// <summary>
        /// Für Spiele mit mehreren Szenen und eigener Bau-Methode: Soll diese Szene jetzt gebaut werden? Der Hub nennt mit -hubSzenen
        /// nur die Kennungen (spiel.json "szenen"), die sich geändert haben. Ohne Angabe immer true.
        /// </summary>
        public static bool Gewaehlt(string kennung)
        {
            string nur = HubDatei.Argument("-hubSzenen");
            return string.IsNullOrEmpty(nur) || System.Array.IndexOf(nur.Split(','), kennung) >= 0;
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
                himmel.skyIntensityMode.Override(w.hdriLux > 0f ? SkyIntensityMode.Lux : SkyIntensityMode.Exposure);
                himmel.desiredLuxValue.Override(Mathf.Max(1f, w.hdriLux));
                if (w.hdriOberlicht > 0f) himmel.upperHemisphereLuxValue.Override(w.hdriOberlicht);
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

        internal static T Teil<T>(VolumeProfile p) where T : VolumeComponent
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
            // Ein Himmel, den schon ein anderes Spiel eingestellt hat, bleibt, wie er ist: Sonst stellen ihn sich beide bei jedem Bau gegenseitig um.
            if (imp.textureShape != TextureImporterShape.TextureCube)
            {
                bool rep = RepertoireKatalog.IstDatei(pfad);
                imp.textureShape = TextureImporterShape.TextureCube;
                imp.maxTextureSize = rep ? 8192 : 4096;
                if (rep) imp.textureCompression = TextureImporterCompression.CompressedHQ;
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
            // Veraltete Skript-Zuordnung (Library/ScriptMapper): Unity schriebe ein Ersatz-Skript in die Szene, und das fertige Spiel könnte sie nicht lesen.
            if (!EditorUtility.IsPersistent(MonoScript.FromMonoBehaviour(f)))
            {
                UnityEngine.Object.DestroyImmediate(go);
                Hinweis("Die Foto-Punkte fehlen: Unity findet ihr Skript nicht. Unity schließen, Library/ScriptMapper und Library/ScriptAssemblies löschen, neu bauen");
                return null;
            }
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
        /// "rep:&lt;id&gt;" = Material aus dem Repertoire (4K, Kachelmaß, Tönung und Glanz aus dem Katalog).
        /// kachelMeter = Kantenlänge einer Kachel (scale_m in assets/library/library.json), 0 = aus dem Katalog, sonst 2 m.
        /// glaette dämpft den Glanz (1 = wie im Bild, 0,5 = matter, für Nässe das Bild selbst wechseln).
        /// tiefeCm > 0 nutzt disp für echte Tiefe (Parallax, kostet Leistung).
        /// </summary>
        public static Material Material(string name, string ordner, float kachelMeter = 0f, float glaette = 1f,
            float normalStaerke = 1f, float metall = 0f, Color? toenung = null, float tiefeCm = 0f)
        {
            string quelle = Voll(ordner);
            RepertoireEintrag eintrag = RepertoireKatalog.Zu(ordner);
            if (kachelMeter <= 0f) kachelMeter = eintrag != null && eintrag.kachelMeter > 0f ? eintrag.kachelMeter : 2f;
            if (eintrag != null)
            {
                toenung = toenung ?? eintrag.toenung;
                glaette *= eintrag.glaette;
            }
            Material m = HoleMaterial(name);
            m.SetColor("_BaseColor", toenung ?? Color.white);
            m.SetFloat("_Metallic", metall);
            m.SetFloat("_Smoothness", 0.3f * glaette);

            string farbe = Finde(quelle, FarbArten);
            if (farbe == null) Hinweis("Kein Farbbild (color.jpg) in " + quelle + ", das Material " + name + " bleibt einfarbig");
            else m.SetTexture("_BaseColorMap", Bild(farbe, TextureImporterType.Default, true));
            float n = 1f / Mathf.Max(0.01f, kachelMeter);
            m.SetTextureScale("_BaseColorMap", new Vector2(n, n));

            string normal = Finde(quelle, NormalArten);
            m.SetTexture("_NormalMap", normal == null ? null : Bild(normal, TextureImporterType.NormalMap, false));
            m.SetFloat("_NormalScale", normalStaerke);

            Texture2D maske = MaskenBild(name, Finde(quelle, "rough", "roughness"), Finde(quelle, "ao", "ambientocclusion"),
                Finde(quelle, "metal", "metallic", "metalness"), metall, Finde(quelle, "arm"));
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
            m.SetTexture("_HeightMap", hoehe == null ? null : HoehenBild(hoehe));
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
            // Fast matt: Mit Glanz spiegeln die nach oben gerichteten Normalen den Himmel und die Wiese wird blau.
            m.SetFloat("_Smoothness", 0.06f);
            Durchscheinend(m, 0.5f);
            m.SetFloat("_DoubleSidedEnable", 1f);
            m.SetFloat("_DoubleSidedNormalMode", 2f); // Rückseite behält die Richtung nach oben
            return Speichere(m);
        }

        /// <summary>
        /// Boden aus bis zu vier Lagen, die ineinander übergehen (HDRP/LayeredLit), für ein Gelände aus <see cref="Boden"/> mit denselben Maßen.
        /// anteile(x, z) gibt die Deckung der oberen Lagen: r = zweite, g = dritte, b = vierte; der Rest zeigt die erste.
        /// </summary>
        public static Material BodenGemisch(string name, float breite, float laenge, Func<float, float, Color> anteile, params BodenLage[] lagen)
        {
            return GemischMaterial(name, breite, laenge, anteile, false, lagen);
        }

        /// <summary>
        /// nachHoehe = Vorstufe für das Mischen nach Höhe (Repertoire.Untergrund): Die Lagen teilen sich die Fläche dann genau auf,
        /// weil HDRP dabei auch die erste Lage nach ihrem Anteil gewichtet.
        /// </summary>
        internal static Material GemischMaterial(string name, float breite, float laenge, Func<float, float, Color> anteile, bool nachHoehe, BodenLage[] lagen)
        {
            if (lagen.Length < 2 || lagen.Length > 4) throw new ArgumentException("BodenGemisch braucht zwei bis vier Lagen");
            const int n = 2048;
            var farben = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    Color c = anteile(((x + 0.5f) / n - 0.5f) * breite, ((y + 0.5f) / n - 0.5f) * laenge);
                    if (nachHoehe) c = Aufteilen(c, lagen.Length);
                    else c.a = 1f; // Lage 1 darf überall sein
                    farben[y * n + x] = c;
                }
            var bild = new Texture2D(n, n, TextureFormat.RGBA32, false);
            bild.SetPixels32(farben);
            string pfad = SchreibePng(name + "_lagen", bild);
            UnityEngine.Object.DestroyImmediate(bild);

            Material m = HoleMaterial(name, "HDRP/LayeredLit");
            m.SetFloat("_LayerCount", lagen.Length);
            m.SetTexture("_LayerMaskMap", Bild(pfad, TextureImporterType.Default, false));
            m.SetFloat("_UVBlendMask", 0f);
            m.SetColor("_UVMappingMaskBlendMask", new Color(1f, 0f, 0f, 0f));
            m.SetTextureScale("_LayerMaskMap", new Vector2(1f / breite, 1f / laenge));
            m.SetTextureOffset("_LayerMaskMap", new Vector2(0.5f, 0.5f));
            for (int i = 0; i < lagen.Length; i++)
            {
                BodenLage l = lagen[i];
                string quelle = Voll(l.ordner);
                RepertoireEintrag eintrag = RepertoireKatalog.Zu(l.ordner);
                float kachel = l.kachelMeter > 0f ? l.kachelMeter : eintrag != null && eintrag.kachelMeter > 0f ? eintrag.kachelMeter : 2f;
                Color ton = eintrag != null && eintrag.toenung != null ? l.toenung * eintrag.toenung.Value : l.toenung;
                float glanz = eintrag != null ? l.glaette * eintrag.glaette : l.glaette;
                string farbe = Finde(quelle, FarbArten), normal = Finde(quelle, NormalArten);
                if (farbe == null) Hinweis("Kein Farbbild in " + quelle + ", die Lage " + (i + 1) + " von " + name + " bleibt einfarbig");
                else m.SetTexture("_BaseColorMap" + i, Bild(farbe, TextureImporterType.Default, true));
                if (normal != null) m.SetTexture("_NormalMap" + i, Bild(normal, TextureImporterType.NormalMap, false));
                m.SetTexture("_MaskMap" + i, MaskenBild(name + "_" + (i + 1), Finde(quelle, "rough", "roughness"), Finde(quelle, "ao", "ambientocclusion"), null, 0f, Finde(quelle, "arm")));
                m.SetTextureScale("_BaseColorMap" + i, Vector2.one / Mathf.Max(0.01f, kachel));
                m.SetColor("_BaseColor" + i, ton);
                m.SetFloat("_NormalScale" + i, l.normalStaerke);
                m.SetFloat("_SmoothnessRemapMin" + i, 0f);
                m.SetFloat("_SmoothnessRemapMax" + i, Mathf.Clamp01(glanz));
                m.SetFloat("_UVBase" + i, 0f);
            }
            return Speichere(m);
        }

        /// <summary>Macht aus der Deckung der oberen Lagen (r, g, b) Anteile, die zusammen 1 ergeben; a = Rest für Lage 1. Obere Lagen gehen vor.</summary>
        static Color Aufteilen(Color c, int lagen)
        {
            float b = lagen > 3 ? Mathf.Clamp01(c.b) : 0f;
            float g = lagen > 2 ? Mathf.Min(Mathf.Clamp01(c.g), 1f - b) : 0f;
            float r = Mathf.Min(Mathf.Clamp01(c.r), 1f - b - g);
            return new Color(r, g, b, Mathf.Clamp01(1f - r - g - b));
        }

        /// <summary>Gibt es diesen Bilder-Ordner im Spielordner?</summary>
        public static bool Vorhanden(string ordner)
        {
            return RepertoireKatalog.IstVerweis(ordner) ? RepertoireKatalog.Vorhanden(ordner) : Directory.Exists(Platte(Voll(ordner)));
        }

        internal static Material HoleMaterial(string name, string shader = "HDRP/Lit")
        {
            string pfad = Erzeugtordner + "/Material/" + Dateiname(name) + ".mat";
            Shader lit = Shader.Find(shader);
            if (lit == null) throw new InvalidOperationException("Der Shader " + shader + " fehlt.");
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

        internal static Material Speichere(Material m)
        {
            HDMaterial.ValidateMaterial(m);
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssetIfDirty(m);
            return m;
        }

        internal static readonly string[] FarbArten = { "color", "farbe", "albedo", "basecolor", "diff", "diffuse" };
        internal static readonly string[] NormalArten = { "normal", "nor_gl", "normalgl", "normal_gl", "nor" };

        /// <summary>Bilddateien eines Ordners (auch in textures/) als "Pfad im Projekt" → "Name ohne Endung und ohne _2k".</summary>
        internal static List<KeyValuePair<string, string>> Bilder(string ordner)
        {
            var liste = new List<KeyValuePair<string, string>>();
            if (!Directory.Exists(Platte(ordner))) { Hinweis("Der Ordner " + ordner + " fehlt"); return liste; }
            foreach (string o in new[] { ordner, ordner + "/textures" })
            {
                if (!Directory.Exists(Platte(o))) continue;
                foreach (string d in Directory.GetFiles(Platte(o)).Select(Path.GetFileName).OrderBy(x => x, StringComparer.Ordinal))
                {
                    string endung = Path.GetExtension(d).ToLowerInvariant();
                    if (endung != ".jpg" && endung != ".jpeg" && endung != ".png") continue;
                    string kern = Path.GetFileNameWithoutExtension(d).ToLowerInvariant();
                    foreach (string stufe in new[] { "_1k", "_2k", "_4k" }) if (kern.EndsWith(stufe, StringComparison.Ordinal)) kern = kern.Substring(0, kern.Length - 3);
                    liste.Add(new KeyValuePair<string, string>(o + "/" + d, kern));
                }
            }
            return liste;
        }

        internal static string Finde(string ordner, params string[] arten)
        {
            return FindeSatz(Bilder(ordner), null, arten);
        }

        /// <summary>satz = Vorsatz der Dateinamen, wenn ein Ordner mehrere Materialien hat (fichte_zweige_farbe.png), sonst null.</summary>
        internal static string FindeSatz(List<KeyValuePair<string, string>> bilder, string satz, params string[] arten)
        {
            foreach (string art in arten)
                foreach (KeyValuePair<string, string> b in bilder)
                    if (satz != null ? b.Value == satz + "_" + art
                        : b.Value == art || b.Value.EndsWith("_" + art, StringComparison.Ordinal) || b.Value.EndsWith("-" + art, StringComparison.Ordinal))
                        return b.Key;
            return null;
        }

        /// <summary>Lädt ein Bild und stellt den Import passend ein (Datenbilder ohne Farbraum).</summary>
        internal static Texture2D Bild(string pfad, TextureImporterType art, bool farbe, bool ausstanzen = false)
        {
            if (!(AssetImporter.GetAtPath(pfad) is TextureImporter imp))
            {
                AssetDatabase.ImportAsset(pfad);
                imp = AssetImporter.GetAtPath(pfad) as TextureImporter;
                if (imp == null) { Hinweis("Das Bild " + pfad + " lässt sich nicht einlesen"); return null; }
            }
            if (RepertoireKatalog.IstDatei(pfad))
            {
                StelleRepertoireBild(imp, art, farbe, ausstanzen, TextureWrapMode.Repeat, 4096);
                return AssetDatabase.LoadAssetAtPath<Texture2D>(pfad);
            }
            // Unity schaltet sRGB bei Normalen-Bildern selbst ab.
            bool passt = imp.textureType == art && imp.anisoLevel == 8 && imp.maxTextureSize == 2048 && imp.mipmapEnabled
                && imp.mipMapsPreserveCoverage == ausstanzen && imp.wrapMode == TextureWrapMode.Repeat && (art == TextureImporterType.NormalMap || imp.sRGBTexture == farbe);
            if (!passt)
            {
                imp.textureType = art;
                if (art != TextureImporterType.NormalMap) imp.sRGBTexture = farbe;
                imp.mipmapEnabled = true;
                // Sonst werden ausgestanzte Blätter in der Ferne immer dünner.
                imp.mipMapsPreserveCoverage = ausstanzen;
                imp.alphaTestReferenceValue = 0.4f;
                imp.anisoLevel = 8;
                imp.maxTextureSize = 2048;
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(pfad);
        }

        /// <summary>
        /// Import für Bilder aus dem Repertoire: volle Größe, beste Kompression (BC7, Normalen BC5), scharf bei flachem Blick,
        /// und Unity lädt nur die Stufen, die im Bild gebraucht werden (Mip-Streaming).
        /// </summary>
        internal static void StelleRepertoireBild(TextureImporter imp, TextureImporterType art, bool farbe, bool ausstanzen, TextureWrapMode rand, int groesse)
        {
            bool srgb = art == TextureImporterType.Default && farbe;
            bool passt = imp.textureType == art && imp.anisoLevel == 16 && imp.maxTextureSize == groesse && imp.mipmapEnabled && imp.streamingMipmaps
                && imp.textureCompression == TextureImporterCompression.CompressedHQ && imp.wrapMode == rand && imp.mipMapsPreserveCoverage == ausstanzen
                && imp.textureShape == TextureImporterShape.Texture2D && imp.alphaIsTransparency == farbe && (art != TextureImporterType.Default || imp.sRGBTexture == srgb);
            if (passt) return;
            // Eine .meta, in der nur die Kennung steht, liest Unity als Würfelbild ein: Das Material bliebe weiß.
            imp.textureShape = TextureImporterShape.Texture2D;
            imp.textureType = art;
            if (art == TextureImporterType.Default) imp.sRGBTexture = srgb;
            if (art == TextureImporterType.SingleChannel)
            {
                // Höhen brauchen nur einen Kanal (BC4, halb so groß). HDRP liest Rot.
                var werte = new TextureImporterSettings();
                imp.ReadTextureSettings(werte);
                werte.singleChannelComponent = TextureImporterSingleChannelComponent.Red;
                imp.SetTextureSettings(werte);
            }
            imp.mipmapEnabled = true;
            imp.streamingMipmaps = true;
            imp.mipMapsPreserveCoverage = ausstanzen;
            imp.alphaTestReferenceValue = 0.4f;
            // Zieht Farbe unter den durchsichtigen Rand, sonst haben Blätter und Flecken einen hellen Saum.
            imp.alphaIsTransparency = farbe;
            imp.anisoLevel = 16;
            imp.maxTextureSize = groesse;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.wrapMode = rand;
            imp.SaveAndReimport();
        }

        /// <summary>Höhenbild (disp). Aus dem Repertoire einkanalig in 2K: Höhen sind weich, 4K sähe man nicht.</summary>
        internal static Texture2D HoehenBild(string pfad)
        {
            if (!RepertoireKatalog.IstDatei(pfad)) return Bild(pfad, TextureImporterType.Default, false);
            if (!(AssetImporter.GetAtPath(pfad) is TextureImporter imp)) { Hinweis("Das Bild " + pfad + " lässt sich nicht einlesen"); return null; }
            StelleRepertoireBild(imp, TextureImporterType.SingleChannel, false, false, TextureWrapMode.Repeat, 2048);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(pfad);
        }

        /// <summary>Pfad der Maske zu einem Bild aus dem Repertoire: daneben, putz_arm.jpg → putz_maske.png. So rechnet sie nur das erste Spiel.</summary>
        static string RepertoireMaske(string bild)
        {
            string kern = Path.GetFileNameWithoutExtension(bild);
            foreach (string stufe in new[] { "_1k", "_2k", "_4k" }) if (kern.EndsWith(stufe, StringComparison.OrdinalIgnoreCase)) kern = kern.Substring(0, kern.Length - 3);
            foreach (string art in new[] { "_arm", "_rough", "_roughness", "_ao" }) if (kern.EndsWith(art, StringComparison.OrdinalIgnoreCase)) { kern = kern.Substring(0, kern.Length - art.Length); break; }
            return Path.GetDirectoryName(bild).Replace('\\', '/') + "/" + kern + "_maske.png";
        }

        /// <summary>HDRP-Maske: R = Metall, G = Umgebungsschatten, B = Detail, A = Glätte (Gegenteil von Rauheit).</summary>
        internal static Texture2D MaskenBild(string name, string rauh, string ao, string metall, float metallWert, string arm = null)
        {
            string pfad = MaskenDatei(name, rauh, ao, metall, metallWert, arm);
            return pfad == null ? null : Bild(pfad, TextureImporterType.Default, false);
        }

        /// <summary>Ältere Masken wurden anders gerechnet und entstehen neu. Bei jeder Änderung an der Rechnung hochsetzen.</summary>
        static readonly DateTime MaskenStand = new DateTime(2026, 12, 24, 18, 46, 0, DateTimeKind.Utc);

        /// <summary>Rechnet die Maske, wenn sie fehlt oder älter als ihre Quellen ist, und gibt ihren Pfad zurück (null = keine Quellen).</summary>
        internal static string MaskenDatei(string name, string rauh, string ao, string metall, float metallWert, string arm = null)
        {
            if (arm != null && rauh == null) rauh = arm; else arm = null; // arm = Schatten, Rauheit, Metall in einem Bild
            if (rauh == null && ao == null && metall == null) return null;
            string ersteQuelle = rauh ?? ao ?? metall;
            bool rep = RepertoireKatalog.IstDatei(ersteQuelle);
            string ziel = rep ? RepertoireMaske(ersteQuelle) : Erzeugtordner + "/Material/" + Dateiname(name) + "_maske_m"
                + Mathf.RoundToInt(Mathf.Clamp01(metallWert) * 100f).ToString(CultureInfo.InvariantCulture) + ".png";
            DateTime stand = File.Exists(Platte(ziel)) ? File.GetLastWriteTimeUtc(Platte(ziel)) : DateTime.MinValue;
            bool frisch = new[] { rauh, ao, metall }.Where(x => x != null).All(x => File.GetLastWriteTimeUtc(Platte(x)) <= stand) && stand >= MaskenStand;
            if (!frisch)
            {
                Color32[] r = Pixel(rauh, out int rb, out int rh);
                Color32[] a = Pixel(ao, out int ab, out int ah);
                Color32[] m = Pixel(metall, out int mb, out int mh);
                int b = Mathf.Max(rb, ab, mb), h = Mathf.Max(rh, ah, mh);
                if (b == 0 || h == 0) return null;
                // Manche Vorlagen haben keinen Schattenkanal und füllen ihn mit Schwarz. Als Maske wäre das Modell überall voll verschattet, also pechschwarz.
                // Der Mittelwert zählt: JPEG-Rauschen macht einzelne Punkte bis 67 hell (echte Schattenkanäle liegen im Mittel über 100).
                bool ohneSchatten = arm != null && r != null && r.Average(p => (double)p.r) < 8.0;
                byte festMetall = (byte)Mathf.RoundToInt(Mathf.Clamp01(metallWert) * 255f);
                byte detail = rep ? (byte)255 : (byte)128; // Anteil der Detailkarte
                var aus = new Color32[b * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < b; x++)
                    {
                        Color32 rc = r == null ? new Color32(180, 180, 180, 255) : r[y * rh / h * rb + x * rb / b];
                        byte rau = arm != null ? rc.g : rc.r;
                        byte occ = ohneSchatten ? (byte)255 : arm != null ? rc.r : a == null ? (byte)255 : a[y * ah / h * ab + x * ab / b].r;
                        byte met = arm != null ? rc.b : m == null ? festMetall : m[y * mh / h * mb + x * mb / b].r;
                        aus[y * b + x] = new Color32(met, occ, detail, (byte)(255 - rau));
                    }
                var bild = new Texture2D(b, h, TextureFormat.RGBA32, false);
                bild.SetPixels32(aus);
                if (!rep) Ordner(Erzeugtordner + "/Material");
                File.WriteAllBytes(Platte(ziel), bild.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(bild);
                AssetDatabase.ImportAsset(ziel);
            }
            return ziel;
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

        internal static string SchreibePng(string name, Texture2D bild)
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

        /// <summary>
        /// Alte Mauer von Fußpunkt zu Fußpunkt mit gebrochener Krone, Textur läuft ohne Stoß durch, mit Kollision.
        /// hoehe(m) = Höhe über dem Fuß nach m Metern. bruch = wie stark die Krone Stein für Stein springt (0 = glatt).
        /// </summary>
        public static GameObject Mauer(string name, Vector3 von, Vector3 bis, Func<float, float> hoehe, float dicke, Material material,
            float bruch = 0.12f, int keim = 1, Transform eltern = null)
        {
            var zufall = new System.Random(keim);
            float Z(float a, float b) => a + (b - a) * (float)zufall.NextDouble();
            Vector3 strecke = bis - von;
            float lang = strecke.magnitude, h2 = dicke * 0.5f;
            var n = new NetzBau();
            void Viereck(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normale, Func<Vector3, Vector2> t)
            {
                int i = n.Punkt(a, normale, t(a)), j = n.Punkt(b, normale, t(b)), k = n.Punkt(c, normale, t(c)), l = n.Punkt(d, normale, t(d));
                n.Dreieck(i, j, k); n.Dreieck(i, k, l);
            }
            float vorher = 0f;
            for (float x = 0f; x < lang - 0.001f;)
            {
                float x2 = lang - x < 0.4f ? lang : Mathf.Min(lang, x + (zufall.Next(4) == 0 ? Z(0.55f, 0.95f) : Z(0.16f, 0.42f)));
                float h = Mathf.Max(0.05f, hoehe((x + x2) * 0.5f) + Z(-bruch, bruch));
                // Vorder- und Rückseite, Krone; dazu die Stirnseite zum niedrigeren Nachbarn. Oben leicht schräg, kein Stein liegt gerade.
                float s1 = Z(-0.03f, 0.03f) * Mathf.Min(1f, bruch * 10f), s2 = -s1;
                Viereck(new Vector3(x, 0, -h2), new Vector3(x2, 0, -h2), new Vector3(x2, h + s2, -h2), new Vector3(x, h + s1, -h2), Vector3.back, v => new Vector2(v.x, v.y));
                Viereck(new Vector3(x, 0, h2), new Vector3(x2, 0, h2), new Vector3(x2, h + s2, h2), new Vector3(x, h + s1, h2), Vector3.forward, v => new Vector2(-v.x + 0.7f, v.y));
                Viereck(new Vector3(x, h + s1, -h2), new Vector3(x2, h + s2, -h2), new Vector3(x2, h + s2, h2), new Vector3(x, h + s1, h2), Vector3.up, v => new Vector2(v.x, v.z));
                float unten = Mathf.Min(vorher, h + s1), oben = Mathf.Max(vorher, h + s1);
                Vector3 seite = h + s1 > vorher ? Vector3.left : Vector3.right;
                Viereck(new Vector3(x, unten, -h2), new Vector3(x, oben, -h2), new Vector3(x, oben, h2), new Vector3(x, unten, h2), seite, v => new Vector2(v.z, v.y));
                vorher = h + s2;
                x = x2;
            }
            Viereck(new Vector3(lang, 0, -h2), new Vector3(lang, vorher, -h2), new Vector3(lang, vorher, h2), new Vector3(lang, 0, h2), Vector3.right, v => new Vector2(v.z, v.y));

            Mesh netz = Netz("mauer_" + name + "_" + Mass(von.x) + "_" + Mass(von.z) + "_" + Mass(bis.x) + "_" + Mass(bis.z), n.Fertig());
            float winkel = Mathf.Atan2(-strecke.z, strecke.x) * Mathf.Rad2Deg;
            GameObject go = Ding(name, netz, material, von, Quaternion.Euler(0f, winkel, 0f), eltern);
            go.AddComponent<MeshCollider>().sharedMesh = netz;
            return Fest(go);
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
        internal static Mesh VonHeute(string name)
        {
            string pfad = Erzeugtordner + "/Netze/" + Dateiname(name) + ".asset";
            if (!fertig.Contains(pfad)) return null;
            var m = AssetDatabase.LoadAssetAtPath<Mesh>(pfad);
            return m == null ? null : m;
        }

        /// <summary>
        /// Fertiges 3D-Modell (.fbx/.obj) aus einem Ordner, mit den Bildern daneben als HDRP-Material, zum Beispiel "CC0/boulder_01"
        /// (geladen mit tools/unity/hub.mjs holen). fuss = Mitte der Unterseite, groesse = Faktor zur echten Größe. Mit Kollision.
        /// "rep:&lt;id&gt;" = Modell aus dem Repertoire: jeder Material-Platz bekommt seine eigenen Bilder, schwere Netze bekommen Detailstufen.
        /// teil = nur dieses Objekt aus einem Satz (Name wie im Katalog unter "teile").
        /// </summary>
        public static GameObject Modell(string name, string ordner, Vector3 fuss, float drehung = 0f, float groesse = 1f,
            Transform eltern = null, bool fest = true, string teil = null)
        {
            if (RepertoireKatalog.IstVerweis(ordner) || !string.IsNullOrEmpty(teil)) return ModellMitPlaetzen(name, ordner, fuss, drehung, groesse, eltern, fest, teil);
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

        /// <summary>Modell mit eigenem Material je Platz, wahlweise nur ein Teil daraus, schwere Netze mit Detailstufen.</summary>
        static GameObject ModellMitPlaetzen(string name, string ordner, Vector3 fuss, float drehung, float groesse, Transform eltern, bool fest, string teil)
        {
            string datei = ModellDateien(ordner, out string bildOrdner).First();
            var vorlage = AssetDatabase.LoadAssetAtPath<GameObject>(datei);
            if (vorlage == null) throw new InvalidOperationException("Das Modell " + datei + " lässt sich nicht einlesen");
            RepertoireEintrag eintrag = RepertoireKatalog.Zu(ordner);

            var halter = new GameObject(name);
            GameObject modell = UnityEngine.Object.Instantiate(vorlage, halter.transform, false);
            modell.name = vorlage.name;
            MacheStarr(modell, Path.GetFileNameWithoutExtension(datei));
            if (!string.IsNullOrEmpty(teil))
            {
                string[] objekte = null;
                eintrag?.objekte.TryGetValue(teil, out objekte);
                BehalteTeil(modell, teil, objekte, datei);
            }

            string kern = Path.GetFileNameWithoutExtension(datei);
            foreach (MeshRenderer r in modell.GetComponentsInChildren<MeshRenderer>(true))
            {
                var filter = r.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null) continue;
                r.sharedMaterials = r.sharedMaterials.Select(m => SortenMaterial(bildOrdner, kern, m == null ? "" : m.name, null, 1f, eintrag)).ToArray();
                // Kollision nur mit der feinsten Stufe, und mit dem Netz vor dem Vereinfachen.
                if (!System.Text.RegularExpressions.Regex.IsMatch(r.name, "_LOD[1-9][0-9]*$")) r.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
                if (r.GetComponentInParent<LODGroup>(true) == null) filter.sharedMesh = MitDetailstufen(filter.sharedMesh, "modell_" + kern + "_" + r.name, r.name);
            }

            Bounds? kasten = null;
            foreach (Renderer r in modell.GetComponentsInChildren<Renderer>(true))
            {
                if (kasten == null) kasten = r.bounds;
                else { Bounds b = kasten.Value; b.Encapsulate(r.bounds); kasten = b; }
            }
            if (kasten != null) modell.transform.position -= new Vector3(kasten.Value.center.x, kasten.Value.min.y, kasten.Value.center.z);
            if (eltern != null) halter.transform.SetParent(eltern, false);
            halter.transform.localScale = Vector3.one * Mathf.Max(0.001f, groesse * (eintrag == null ? 1f : eintrag.massstab));
            halter.transform.localPosition = fuss;
            halter.transform.localRotation = Quaternion.Euler(0f, drehung, 0f);
            return fest ? Fest(halter) : halter;
        }

        /// <summary>
        /// Wirft aus einem Satz alles weg bis auf das Objekt mit diesem Namen (samt Unterobjekten und Detailstufen).
        /// objekte = Namen aller Objekte des Teils laut Katalog, null = das Teil ist genau ein Objekt.
        /// </summary>
        static void BehalteTeil(GameObject modell, string teil, string[] objekte, string datei)
        {
            Renderer[] alle = modell.GetComponentsInChildren<Renderer>(true);
            string Ohne(string n) => System.Text.RegularExpressions.Regex.Replace(n, "_LOD[0-9]+$", "");
            bool Passt(Transform t, bool genau)
            {
                for (; t != null && t != modell.transform; t = t.parent)
                    if (genau ? (objekte ?? new[] { teil }).Any(o => string.Equals(Ohne(t.name).Trim(), Ohne(o).Trim(), StringComparison.OrdinalIgnoreCase)) : t.name.IndexOf(teil, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                return false;
            }
            HashSet<Renderer> bleibt = new HashSet<Renderer>(alle.Where(r => Passt(r.transform, true)));
            if (bleibt.Count == 0)
            {
                // Kein genauer Treffer: Der Name darf auch ein eindeutiges Stück sein.
                string[] treffer = alle.Where(r => Passt(r.transform, false)).Select(r => Ohne(r.name)).Distinct().ToArray();
                if (treffer.Length == 1) bleibt = new HashSet<Renderer>(alle.Where(r => Passt(r.transform, false)));
            }
            if (bleibt.Count == 0)
                throw new InvalidOperationException("Das Teil \"" + teil + "\" gibt es in " + datei + " nicht (oder nicht eindeutig). Vorhanden: "
                    + string.Join(", ", alle.Select(r => Ohne(r.name)).Distinct().OrderBy(n => n, StringComparer.Ordinal).Take(40)));
            foreach (Renderer r in alle)
            {
                if (bleibt.Contains(r)) continue;
                var filter = r.GetComponent<MeshFilter>();
                UnityEngine.Object.DestroyImmediate(r);
                if (filter != null) UnityEngine.Object.DestroyImmediate(filter);
            }
            foreach (LODGroup g in modell.GetComponentsInChildren<LODGroup>(true))
            {
                // Eine Gruppe, der Stufen fehlen, würde das Teil ausblenden.
                LOD[] stufen = g.GetLODs();
                LOD[] rest = stufen.Select(l => new LOD(l.screenRelativeTransitionHeight, l.renderers.Where(r => r != null).ToArray()) { fadeTransitionWidth = l.fadeTransitionWidth })
                    .Where(l => l.renderers.Length > 0).ToArray();
                if (rest.Length == 0) { UnityEngine.Object.DestroyImmediate(g); continue; }
                g.SetLODs(rest);
                g.RecalculateBounds();
            }
        }

        /// <summary>Die .fbx eines Ordners (oder die eine angegebene) und der Ordner mit den Bildern dazu.</summary>
        static string[] ModellDateien(string ordner, out string bildOrdner)
        {
            string quelle = Voll(ordner);
            bool einzeln = quelle.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);
            bildOrdner = einzeln ? Path.GetDirectoryName(quelle).Replace('\\', '/') : quelle;
            string[] dateien = einzeln ? new[] { quelle }
                : Directory.Exists(Platte(quelle)) ? Directory.GetFiles(Platte(quelle), "*.fbx").Select(f => quelle + "/" + Path.GetFileName(f)).OrderBy(f => f, StringComparer.Ordinal).ToArray() : new string[0];
            if (dateien.Length == 0) throw new InvalidOperationException("Kein 3D-Modell (.fbx) in " + quelle + (RepertoireKatalog.IstVerweis(ordner) ? ". Laden: " + RepertoireKatalog.LadeBefehl(ordner) : ""));
            return dateien;
        }

        /// <summary>
        /// Manche Modelle (Schraubstock, Felge) haben Gelenke oder Formstufen. Requisiten bewegen sich nicht: Aus dem verformbaren Netz wird ein
        /// starres in Ruhelage, sonst bekäme es weder Material noch Kollision und bliebe weiß.
        /// </summary>
        static void MacheStarr(GameObject modell, string kern)
        {
            foreach (SkinnedMeshRenderer alt in modell.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (alt.sharedMesh == null) continue;
                GameObject go = alt.gameObject;
                Material[] stoffe = alt.sharedMaterials;
                string netzName = "starr_" + kern + "_" + go.name;
                Mesh netz = VonHeute(netzName);
                if (netz == null)
                {
                    netz = Netz(netzName, Ruhelage(alt));
                }
                UnityEngine.Object.DestroyImmediate(alt);
                go.AddComponent<MeshFilter>().sharedMesh = netz;
                go.AddComponent<MeshRenderer>().sharedMaterials = stoffe;
            }
        }

        /// <summary>
        /// Das Netz in Ruhelage. Je nach Aufbau der Datei rechnet BakeMesh den Maßstab anders (die Felge wurde 100-mal zu klein),
        /// deshalb gewinnt die Fassung, deren Größe zur Grenze des Originals passt.
        /// </summary>
        static Mesh Ruhelage(SkinnedMeshRenderer alt)
        {
            float soll = GroessteSeite(alt.bounds.size);
            var mit = new Mesh();
            alt.BakeMesh(mit, true);
            var ohne = new Mesh();
            alt.BakeMesh(ohne, false);
            var fassungen = new[] { mit, ohne, UnityEngine.Object.Instantiate(alt.sharedMesh) };
            Matrix4x4 lage = alt.transform.localToWorldMatrix;
            Mesh beste = fassungen.OrderBy(n => Mathf.Abs(Mathf.Log(Mathf.Max(GroessteSeite(Weltgroesse(n, lage)), 1e-6f) / Mathf.Max(soll, 1e-6f)))).First();
            foreach (Mesh n in fassungen) if (n != beste) UnityEngine.Object.DestroyImmediate(n);
            return beste;
        }

        static float GroessteSeite(Vector3 v) => Mathf.Max(v.x, Mathf.Max(v.y, v.z));

        static Vector3 Weltgroesse(Mesh netz, Matrix4x4 lage)
        {
            netz.RecalculateBounds();
            Bounds b = netz.bounds;
            Vector3 x = lage.MultiplyVector(new Vector3(b.size.x, 0f, 0f)), y = lage.MultiplyVector(new Vector3(0f, b.size.y, 0f)), z = lage.MultiplyVector(new Vector3(0f, 0f, b.size.z));
            return new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x), Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y), Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
        }

        /// <summary>
        /// Schwere Netze ohne Detailstufen: Unity rechnet welche, sonst kostet ein Stein in der Ferne so viel wie vorn.
        /// Das Ergebnis liegt in Erzeugt/Netze, leichte Netze kommen unverändert zurück.
        /// </summary>
        static Mesh MitDetailstufen(Mesh netz, string netzName, string wofuer)
        {
            if (Dreiecke(netz) <= 2500 || netz.lodCount > 1) return netz;
            Mesh mitStufen = VonHeute(netzName);
            if (mitStufen != null) return mitStufen;
            Mesh kopie = UnityEngine.Object.Instantiate(netz);
            try { MeshLodUtility.GenerateMeshLods(kopie, 5); }
            catch (Exception e) { Hinweis("Keine Detailstufen für " + wofuer + ": " + e.Message); }
            return Netz(netzName, kopie);
        }

        /// <summary>
        /// Macht aus einem Ordner (oder einer .fbx) mit Pflanzen, Bäumen oder Steinen Vorlagen für <see cref="Streuen"/> und <see cref="Setze"/>:
        /// jede Spielart im Modell ist eine Vorlage, Mitte unten im Ursprung, mit Detailstufen. PNG-Farbbilder mit Durchsicht werden ausgestanzt.
        /// weite = ab hier (Meter) verschwindet ein Stück der Größe 1. stamm > 0 = Kollision als Säule mit diesem Radius, fest = Kollision als Netz.
        /// maxDreiecke > 0 lässt aufwendigere Spielarten weg (für Gras, das hundertfach steht).
        /// "rep:&lt;id&gt;" = aus dem Repertoire: weite und stamm kommen aus dem Katalog, wenn sie hier 0 sind (sonst 60 m, keine Säule); stamm -1 = nie.
        /// Die Vorlagen räumt das Werkzeug nach dem Bauplan selbst weg.
        /// </summary>
        public static GameObject[] Sorten(string ordner, float weite = 0f, float stamm = 0f, bool fest = false, Color? toenung = null, float glaette = 0.6f, int maxDreiecke = 0)
        {
            string[] dateien = ModellDateien(ordner, out string bildOrdner);
            RepertoireEintrag eintrag = RepertoireKatalog.Zu(ordner);
            if (weite <= 0f) weite = eintrag != null && eintrag.weite > 0f ? eintrag.weite : 60f;
            if (stamm == 0f && eintrag != null && !fest) stamm = eintrag.stamm;

            var fertigeSorten = new List<GameObject>();
            foreach (string datei in dateien)
            {
                var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(datei);
                if (fbx == null) throw new InvalidOperationException("Das Modell " + datei + " lässt sich nicht einlesen");
                GameObject ganz = UnityEngine.Object.Instantiate(fbx);
                MacheStarr(ganz, Path.GetFileNameWithoutExtension(datei));
                foreach (LODGroup alt in ganz.GetComponentsInChildren<LODGroup>(true)) UnityEngine.Object.DestroyImmediate(alt);
                MeshRenderer[] teile = ganz.GetComponentsInChildren<MeshRenderer>(true);
                foreach (MeshRenderer r in teile)
                    r.sharedMaterials = r.sharedMaterials.Select(x => SortenMaterial(bildOrdner, Path.GetFileNameWithoutExtension(datei), x == null ? "" : x.name, toenung, glaette, eintrag)).ToArray();

                // name_LOD0, name_LOD1 … gehören zusammen, alles andere ist eine eigene Spielart.
                foreach (IGrouping<string, MeshRenderer> art in teile.GroupBy(r => System.Text.RegularExpressions.Regex.Replace(r.name, "_LOD[0-9]+$", "")).OrderBy(g => g.Key, StringComparer.Ordinal))
                {
                    MeshRenderer[] stufen = art.OrderBy(r => r.name, StringComparer.Ordinal).ToArray();
                    if (maxDreiecke > 0 && Dreiecke(stufen[0]) > maxDreiecke) continue;
                    if (stufen.Length == 1)
                    {
                        var filter = stufen[0].GetComponent<MeshFilter>();
                        // Zwei Einträge des Repertoires dürfen gleich benannte Objekte haben, deshalb steht dort die Kennung davor.
                        string netzName = "sorte_" + (eintrag == null ? "" : eintrag.id + "_") + art.Key.Replace("(Clone)", "");
                        filter.sharedMesh = MitDetailstufen(filter.sharedMesh, netzName, art.Key);
                    }
                    var halter = new GameObject(art.Key);
                    Bounds b = stufen[0].bounds;
                    halter.transform.position = new Vector3(b.center.x, b.min.y, b.center.z);
                    foreach (MeshRenderer r in stufen) r.transform.SetParent(halter.transform, true);
                    halter.transform.position = Vector3.zero;

                    float groesse = Mathf.Max(b.size.x, b.size.y, b.size.z);
                    float ende = Mathf.Clamp(groesse / (Mathf.Max(1f, weite) * 1.155f), 0.002f, 0.5f); // Bildhöhe bei 60 Grad
                    var lod = halter.AddComponent<LODGroup>();
                    lod.fadeMode = LODFadeMode.CrossFade;
                    lod.animateCrossFading = false;
                    lod.SetLODs(stufen.Select((r, i) =>
                    {
                        float hoch = i == stufen.Length - 1 ? ende : Mathf.Max(ende * (stufen.Length - i), 0.5f * Mathf.Pow(0.42f, i));
                        return new LOD(hoch, new Renderer[] { r }) { fadeTransitionWidth = 0.15f };
                    }).ToArray());
                    lod.RecalculateBounds();

                    if (stamm > 0f)
                    {
                        var k = halter.AddComponent<CapsuleCollider>();
                        k.radius = stamm; k.height = Mathf.Max(b.size.y * 0.8f, stamm * 2f); k.center = new Vector3(0f, k.height * 0.5f, 0f);
                    }
                    else if (fest) stufen[0].gameObject.AddComponent<MeshCollider>().sharedMesh = stufen[0].GetComponent<MeshFilter>().sharedMesh;
                    halter.SetActive(false);
                    vorlagen.Add(halter);
                    Debug.Log("Hub-Sorte " + art.Key + ": " + b.size.x.ToString("0.00") + " x " + b.size.y.ToString("0.00") + " x " + b.size.z.ToString("0.00") + " m, Dreiecke " + string.Join("/", stufen.Select(Dreiecke)));
                    fertigeSorten.Add(halter);
                }
                UnityEngine.Object.DestroyImmediate(ganz);
            }
            return fertigeSorten.ToArray();
        }

        internal static long Dreiecke(MeshRenderer r)
        {
            return Dreiecke(r.GetComponent<MeshFilter>().sharedMesh);
        }

        static long Dreiecke(Mesh m)
        {
            long d = 0;
            for (int i = 0; i < m.subMeshCount; i++) d += m.GetIndexCount(i) / 3;
            return d;
        }

        static readonly List<GameObject> vorlagen = new List<GameObject>();

        /// <summary>Räumt die Vorlagen aus <see cref="Sorten"/> weg. Das Werkzeug ruft das nach dem Bauplan auf.</summary>
        public static void Beende()
        {
            foreach (GameObject v in vorlagen) if (v != null) UnityEngine.Object.DestroyImmediate(v);
            vorlagen.Clear();
        }

        /// <summary>
        /// Material zu einem Material-Platz im Modell: sucht den passenden Bildersatz (fichte_zweige → fichte_zweige_farbe.png).
        /// eintrag = Eintrag aus dem Repertoire oder null; damit gelten Metall aus der Maske, Durchsicht nur bei echtem Alpha, Glas und Laub mit mehr Farbe im Gegenlicht.
        /// </summary>
        static Material SortenMaterial(string ordner, string datei, string platz, Color? toenung, float glaette, RepertoireEintrag eintrag = null)
        {
            List<KeyValuePair<string, string>> bilder = Bilder(ordner);
            platz = platz.ToLowerInvariant();
            var versuche = new List<string> { platz, datei.ToLowerInvariant() + "_" + platz.Split('_').Last() };
            if (eintrag != null)
            {
                // Blender hängt .001 an doppelte Namen, und Leerzeichen gibt es in Dateinamen nicht.
                string schlicht = System.Text.RegularExpressions.Regex.Replace(platz, @"\.[0-9]{3}$", "");
                versuche.Add(schlicht);
                versuche.Add(System.Text.RegularExpressions.Regex.Replace(schlicht, "[^a-z0-9_]+", "_"));
                versuche.Add(eintrag.id + "_" + schlicht);
                toenung = toenung ?? eintrag.toenung;
                glaette *= eintrag.glaette;
            }
            string satz = versuche.FirstOrDefault(v => FindeSatz(bilder, v, FarbArten) != null);
            // Bei mehreren Sätzen wäre "irgendein Bild" fast immer das falsche.
            bool ratlos = eintrag != null && satz == null && (IstGlas(platz) || bilder.Count(b => FarbArten.Any(f => b.Value.EndsWith("_" + f, StringComparison.Ordinal))) > 1);
            string name = "sorte_" + Path.GetFileName(ordner) + (satz != null ? "_" + satz : ratlos ? "_" + platz : "") + (toenung == null ? "" : "_" + ColorUtility.ToHtmlStringRGB(toenung.Value))
                + (eintrag == null ? "" : "_g" + Mass(glaette));
            string pfad = Erzeugtordner + "/Material/" + Dateiname(name) + ".mat";
            if (!fertig.Add(pfad)) return AssetDatabase.LoadAssetAtPath<Material>(pfad);
            if (ratlos) return OhneBilder(name, platz, ordner, toenung);

            Material m = HoleMaterial(name);
            m.SetColor("_BaseColor", toenung ?? Color.white);
            string farbe = FindeSatz(bilder, satz, FarbArten), normal = FindeSatz(bilder, satz, NormalArten);
            if (farbe == null) Hinweis("Kein Farbbild für " + platz + " in " + ordner);
            bool blatt = farbe != null && farbe.EndsWith(".png", StringComparison.OrdinalIgnoreCase);
            if (eintrag != null && farbe != null) blatt = MitDurchsicht(ref farbe, FindeSatz(bilder, satz, "alpha", "opacity"));
            if (farbe != null) m.SetTexture("_BaseColorMap", Bild(farbe, TextureImporterType.Default, true, blatt));
            if (normal != null) m.SetTexture("_NormalMap", Bild(normal, TextureImporterType.NormalMap, false));
            string arm = FindeSatz(bilder, satz, "arm");
            Texture2D maske = MaskenBild(name, FindeSatz(bilder, satz, "rough", "roughness"), FindeSatz(bilder, satz, "ao"), null, 0f, arm);
            m.SetTexture("_MaskMap", maske);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_MetallicRemapMax", eintrag != null && arm != null && !blatt ? 1f : 0f);
            m.SetFloat("_Smoothness", 0.3f * glaette);
            m.SetFloat("_SmoothnessRemapMin", 0f);
            m.SetFloat("_SmoothnessRemapMax", Mathf.Clamp01(glaette));
            if (blatt)
            {
                m.SetFloat("_AlphaCutoffEnable", 1f);
                m.SetFloat("_AlphaCutoff", 0.4f);
                m.SetFloat("_DoubleSidedEnable", 1f);
                // Rückseite dreht die Normale um. Fernkarten und Gras behalten sie: sonst wird von zwei Seiten der halbe Baum dunkel, und Büschel im Schatten werden schwarz.
                bool behalten = platz.EndsWith("_fern", StringComparison.Ordinal) || platz.StartsWith("gras_", StringComparison.Ordinal);
                m.SetFloat("_DoubleSidedNormalMode", behalten ? 2f : 0f);
                if (eintrag == null) Durchscheinend(m, 0.35f);
                else if (eintrag.IstPflanze) Laub(m, glaette);
            }
            return Speichere(m);
        }

        static bool IstGlas(string platz)
        {
            return platz.Contains("glas");
        }

        /// <summary>Material-Platz ohne eigene Bilder: Glas wird Glas, alles andere neutral grau mit Hinweis.</summary>
        static Material OhneBilder(string name, string platz, string ordner, Color? toenung)
        {
            Material m = HoleMaterial(name);
            m.SetFloat("_Metallic", 0f);
            if (IstGlas(platz))
            {
                m.SetColor("_BaseColor", new Color(0.75f, 0.8f, 0.8f, 0.18f));
                m.SetFloat("_Smoothness", 0.95f);
                m.SetFloat("_DoubleSidedEnable", 1f);
                HDMaterial.SetSurfaceType(m, true);
                return Speichere(m);
            }
            m.SetColor("_BaseColor", toenung ?? new Color(0.35f, 0.35f, 0.35f));
            m.SetFloat("_Smoothness", 0.35f);
            Hinweis("Keine Bilder für den Material-Platz " + platz + " in " + ordner + ", er bleibt grau");
            return Speichere(m);
        }

        /// <summary>
        /// Hat das Farbbild echte Durchsicht? Liegt sie in einem eigenen Bild (_alpha), entsteht daneben einmal ein gemeinsames.
        /// </summary>
        static bool MitDurchsicht(ref string farbe, string alpha)
        {
            if (AssetImporter.GetAtPath(farbe) is TextureImporter imp && farbe.EndsWith(".png", StringComparison.OrdinalIgnoreCase) && imp.DoesSourceTextureHaveAlpha()) return true;
            if (alpha == null) return false;
            string ziel = Path.GetDirectoryName(farbe).Replace('\\', '/') + "/" + Path.GetFileNameWithoutExtension(farbe) + "_ausgestanzt.png";
            if (!File.Exists(Platte(ziel)) || File.GetLastWriteTimeUtc(Platte(ziel)) < File.GetLastWriteTimeUtc(Platte(farbe)))
            {
                Color32[] f = Pixel(farbe, out int b, out int h), a = Pixel(alpha, out int ab, out int ah);
                if (f == null || a == null) return false;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < b; x++) f[y * b + x].a = a[y * ah / h * ab + x * ab / b].r;
                var bild = new Texture2D(b, h, TextureFormat.RGBA32, false);
                bild.SetPixels32(f);
                File.WriteAllBytes(Platte(ziel), bild.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(bild);
                AssetDatabase.ImportAsset(ziel);
            }
            farbe = ziel;
            return true;
        }

        /// <summary>
        /// Laub aus dem Repertoire: leuchtet gegen die Sonne gelbgrün statt blass. Dickere Blätter schlucken im Laub-Profil von HDRP mehr Blau als Rot und Grün,
        /// und wenig Glanz verhindert, dass flache Blätter den hellen Himmel spiegeln (das war der graue Schleier).
        /// </summary>
        static void Laub(Material m, float glaette)
        {
            Durchscheinend(m, 0.85f);
            m.SetFloat("_TransmissionMask", 1f);
            m.SetFloat("_SmoothnessRemapMax", Mathf.Clamp01(glaette) * 0.6f);
            // Die Schatten-Maske der Bilder macht das Innere der Krone sonst schwarz.
            m.SetFloat("_AORemapMin", 0.35f);
        }

        /// <summary>Licht scheint durch die Blätter: macht Wiese und Bäume gegen die Sonne lebendig. dicke 0 = viel, 1 = wenig.</summary>
        internal static void Durchscheinend(Material m, float dicke)
        {
            var profil = AssetDatabase.LoadAssetAtPath<DiffusionProfileSettings>("Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipelineResources/FoliageDiffusionProfile.asset");
            if (profil == null) return;
            m.SetFloat("_MaterialID", 5f);
            m.SetFloat("_TransmissionEnable", 1f);
            m.SetFloat("_Thickness", dicke);
            HDMaterial.SetDiffusionProfile(m, profil);
        }

        /// <summary>Stellt eine Vorlage aus <see cref="Sorten"/> auf. fuss = Mitte der Unterseite.</summary>
        public static GameObject Setze(string name, GameObject sorte, Vector3 fuss, float drehung = 0f, float groesse = 1f, Transform eltern = null, Quaternion? lage = null)
        {
            GameObject go = UnityEngine.Object.Instantiate(sorte, eltern, false);
            go.name = name;
            go.SetActive(true);
            go.transform.localPosition = fuss;
            go.transform.localRotation = (lage ?? Quaternion.identity) * Quaternion.Euler(0f, drehung, 0f);
            go.transform.localScale = Vector3.one * groesse;
            return go;
        }

        /// <summary>
        /// Legt etwas Langes (Stamm, Balken) so auf den Boden, dass es der Bodenform folgt und nirgends schwebt.
        /// tiefer = wie viele Meter es zusätzlich einsinkt.
        /// </summary>
        public static GameObject Lege(string name, GameObject sorte, float x, float z, Func<float, float, float> hoehe,
            float drehung = 0f, float groesse = 1f, float tiefer = 0.08f, Transform eltern = null)
        {
            GameObject go = Setze(name, sorte, new Vector3(x, hoehe(x, z), z), drehung, groesse, eltern);
            var filter = go.GetComponentInChildren<MeshFilter>(true);
            Vector3[] punkte = filter.sharedMesh.vertices;
            const int stuecke = 10;
            // Abstand der Unterseite zum Boden, Stück für Stück entlang der langen Seite.
            float[] Luft(Vector3 entlang, out float halb)
            {
                Matrix4x4 m = filter.transform.localToWorldMatrix;
                Vector3[] welt = punkte.Select(p => m.MultiplyPoint3x4(p)).ToArray();
                float[] s = welt.Select(p => Vector3.Dot(p - go.transform.position, entlang)).ToArray();
                float a = s.Min(), b = s.Max();
                var luft = Enumerable.Repeat(float.MaxValue, stuecke).ToArray();
                for (int i = 0; i < welt.Length; i++)
                {
                    int k = Mathf.Clamp((int)((s[i] - a) / Mathf.Max(0.001f, b - a) * stuecke), 0, stuecke - 1);
                    luft[k] = Mathf.Min(luft[k], welt[i].y - hoehe(welt[i].x, welt[i].z));
                }
                halb = (b - a) * 0.5f;
                return luft;
            }
            Quaternion yaw = Quaternion.Euler(0f, drehung, 0f);
            float Laenge(Vector3 d) { Matrix4x4 m = filter.transform.localToWorldMatrix; float[] s = punkte.Select(p => Vector3.Dot(m.MultiplyPoint3x4(p), d)).ToArray(); return s.Max() - s.Min(); }
            Vector3 achse = Laenge(yaw * Vector3.right) > Laenge(yaw * Vector3.forward) ? yaw * Vector3.right : yaw * Vector3.forward;
            for (int runde = 0; runde < 2; runde++)
            {
                float[] luft = Luft(achse, out float halb);
                float mittel = 0f, oben = 0f, unten = 0f; int zahl = 0;
                for (int k = 0; k < stuecke; k++) if (luft[k] < 1000f) { mittel += luft[k]; zahl++; }
                mittel /= Mathf.Max(1, zahl);
                for (int k = 0; k < stuecke; k++)
                    if (luft[k] < 1000f) { float t = ((k + 0.5f) / stuecke * 2f - 1f) * halb; oben += t * (luft[k] - mittel); unten += t * t; }
                go.transform.rotation = Quaternion.AngleAxis(Mathf.Atan(oben / Mathf.Max(0.001f, unten)) * Mathf.Rad2Deg, Vector3.Cross(Vector3.up, achse)) * go.transform.rotation;
            }
            // Vier von fünf Stücken berühren den Boden: kleine Aststümpfe drücken sich hinein, statt alles hochzuhalten.
            float[] rest = Luft(achse, out _).Where(l => l < 1000f).OrderBy(l => l).ToArray();
            go.transform.position += Vector3.down * (rest[Mathf.Clamp(rest.Length * 4 / 5, 0, rest.Length - 1)] + tiefer);
            return go;
        }

        /// <summary>
        /// Verteilt Vorlagen aus <see cref="Sorten"/> auf einem Rechteck: höchstens eine je abstand × abstand Meter, zufällig versetzt und gedreht.
        /// wo(x, z) = Wahrscheinlichkeit 0 bis 1. klein/gross = Größe, tiefer = Meter im Boden, anlehnen = 0 (aufrecht) bis 1 (liegt am Hang an).
        /// </summary>
        public static Transform Streuen(string name, GameObject[] sorten, Vector2 mitte, Vector2 groesse, float abstand,
            Func<float, float, float> hoehe = null, Func<float, float, float> wo = null, float klein = 0.8f, float gross = 1.2f,
            float tiefer = 0f, float anlehnen = 0f, bool schatten = true, int keim = 1)
        {
            hoehe = hoehe ?? ((x, z) => 0f);
            Transform gruppe = Gruppe(name);
            var zufall = new System.Random(keim);
            float Z(float a, float b) => a + (b - a) * (float)zufall.NextDouble();
            int nx = Mathf.Max(1, Mathf.FloorToInt(groesse.x / abstand)), nz = Mathf.Max(1, Mathf.FloorToInt(groesse.y / abstand));
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    float x = mitte.x + (i + 0.5f - nx * 0.5f + Z(-0.45f, 0.45f)) * abstand, z = mitte.y + (j + 0.5f - nz * 0.5f + Z(-0.45f, 0.45f)) * abstand;
                    GameObject sorte = sorten[zufall.Next(sorten.Length)];
                    float dreh = Z(0f, 360f), g = Z(klein, gross), wurf = Z(0f, 1f);
                    if (wo != null && wurf >= wo(x, z)) continue;
                    const float e = 0.4f;
                    var oben = new Vector3(hoehe(x - e, z) - hoehe(x + e, z), 2f * e, hoehe(x, z - e) - hoehe(x, z + e)).normalized;
                    Quaternion lage = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, oben), anlehnen);
                    GameObject go = Setze(sorte.name, sorte, new Vector3(x, hoehe(x, z) - tiefer * g, z), dreh, g, gruppe, lage);
                    if (!schatten) foreach (Renderer r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                }
            return gruppe;
        }

        /// <summary>Markiert ein Objekt samt Kindern als unbewegt (Zusammenfassen, Verdecken, Spiegelungen).</summary>
        public static GameObject Fest(GameObject go)
        {
            // Ohne BatchingStatic: Der GPU-Zeichner von HDRP (GPU Resident Drawer) fasst selbst zusammen und kann zusammengebackene Netze nicht nehmen.
            const StaticEditorFlags f = StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, f);
            return go;
        }

        internal static GameObject Ding(string name, Mesh netz, Material material, Vector3 ort, Quaternion drehung, Transform eltern)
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
                    float w = Z(0f, Mathf.PI * 2f), h = halmHoehe * Z(0.55f, 1.25f), breit = Z(0.0035f, 0.0075f), bogen = h * Z(0.15f, 0.65f);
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

        internal static string Voll(string pfad)
        {
            pfad = pfad.Replace('\\', '/').Trim('/');
            if (RepertoireKatalog.IstVerweis(pfad)) return RepertoireKatalog.Ordner(pfad);
            return pfad.StartsWith("Assets/", StringComparison.Ordinal) || pfad.StartsWith("Packages/", StringComparison.Ordinal) ? pfad : Spielordner + "/" + pfad;
        }

        internal static string Platte(string assetPfad)
        {
            return Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPfad);
        }

        internal static void Ordner(string pfad)
        {
            if (AssetDatabase.IsValidFolder(pfad)) return;
            string eltern = Path.GetDirectoryName(pfad).Replace('\\', '/');
            Ordner(eltern);
            AssetDatabase.CreateFolder(eltern, Path.GetFileName(pfad));
        }

        internal static string Dateiname(string name)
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
