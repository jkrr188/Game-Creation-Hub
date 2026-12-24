using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using Bau = Basis.Hub.Editor.HubSzenenBau;

namespace Spiele.Inselreiche
{
    /// <summary>Materialien und Vorlagen für den Katalog. Die Modelle liegen in Modelle/, ihre gemeinsamen Bemalungen in Texturen/.</summary>
    public static partial class Bauplan
    {
        static Material holzTisch, messingRing, deko, flamme, kamin;
        /// <summary>Material-Platz im Modell → Material.</summary>
        static readonly Dictionary<string, Material> plaetze = new Dictionary<string, Material>();

        static readonly Color[] TeamLack = { new Color(1f, 0.13f, 0.07f), new Color(0.10f, 0.40f, 1f) };

        static void Materialien()
        {
            // Boden der Felder: eine Kachel ist 1,5 Einheiten groß, das liest sich wie Miniaturgelände.
            katalog.wiese = Bau.Material("Wiese", "Texturen/wiese", 1.5f, 0.55f, 1.1f);
            katalog.waldboden = Bau.Material("Waldboden", "Texturen/waldboden", 1.5f, 0.55f, 1.2f);
            katalog.acker = Bau.Material("Acker", "Texturen/acker", 1.5f, 0.6f, 1.2f);
            katalog.fels = Bau.Material("Felsboden", "Texturen/fels", 1.5f, 0.75f, 1.3f);
            katalog.strand = Bau.Material("Strand", "Texturen/strand", 1.5f, 0.7f, 1f);
            katalog.goldboden = Bau.Material("Goldboden", "Texturen/goldboden", 1.5f, 0.95f, 1.2f, 1f);
            katalog.asche = Bau.Material("Asche", "Texturen/asche", 1.5f, 0.5f, 1.2f);
            katalog.wasser = Wasser();

            holzTisch = Bau.Material("Tischholz", "Texturen/tisch", 7f, 1f, 1f, 0f, new Color(0.62f, 0.56f, 0.54f));
            katalog.holz = Bau.Material("Holz", "Texturen/tisch", 2.2f, 0.9f, 1f, 0f, new Color(0.82f, 0.76f, 0.72f));
            messingRing = Bau.Material("Messingring", "Texturen/messingring", 1f, 1f, 1f, 1f);
            katalog.messing = Bau.Material("Messing", "Texturen/messing", 1.2f, 1f, 1f, 1f);
            katalog.messing.SetFloat("_Metallic", 1f);
            EditorUtility.SetDirty(katalog.messing);

            // Stoff und Lack leuchten kräftiger als die Schriftfarbe, damit beide Reiche aus Spielersicht sofort auffallen.
            for (int i = 0; i < 2; i++)
                katalog.teamStoff[i] = Bau.Material(i == 0 ? "Team Rot" : "Team Blau", "Texturen/miniatur", 1f, 1f, 1f, 0f, TeamLack[i]);

            plaetze.Clear();
            plaetze["Miniatur"] = Bau.Material("Miniatur", "Texturen/miniatur", 1f, 1f, 1f, 1f);
            plaetze["Team"] = katalog.teamStoff[0];
            plaetze["Natur"] = Bau.Material("Natur", "Texturen/natur", 1f, 0.8f, 1f);
            plaetze["Drache"] = Bau.Material("Drache", "Texturen/drache", 1f, 1f, 1f, 1f);
            plaetze["Deko"] = deko = Bau.Material("Deko", "Texturen/deko", 1f, 1f, 1f, 1f);
            plaetze["Licht"] = Bau.Farbe("Fensterlicht", new Color(1f, 0.70f, 0.36f), 0.4f, 0f, 420f);
            plaetze["Lava"] = Bau.Farbe("Lava", new Color(1f, 0.36f, 0.10f), 0.3f, 0f, 700f);
            plaetze["Gold"] = Bau.Farbe("Minengold", new Color(1f, 0.68f, 0.16f), 0.74f, 1f, 11f); // glimmt leicht, sonst geht Gold im Fels unter
            plaetze["Auge"] = Bau.Farbe("Drachenauge", new Color(1f, 0.62f, 0.14f), 0.85f, 0f, 500f);

            flamme = EigenesMaterial("Kerzenflamme", "Inselreiche/Flamme");
            if (flamme != null) { flamme.SetFloat("_Nits", 1300f); flamme.SetFloat("_Feuer", 0f); }
            kamin = EigenesMaterial("Kaminfeuer", "Inselreiche/Flamme");
            if (kamin != null) { kamin.SetFloat("_Nits", 520f); kamin.SetFloat("_Feuer", 1f); kamin.SetFloat("_Tempo", 0.6f); }
            katalog.hologramm = EigenesMaterial("Hologramm", "Inselreiche/Hologramm");
        }

        /// <summary>
        /// Meer: undurchsichtig und glatt. Farbbild, Normalen und Detail-Wellen sind gesetzt, damit der Bau diese Shader-Variante enthält;
        /// das Brett tauscht zur Laufzeit _BaseColorMap und verschiebt _BaseColorMap_ST und _DetailMap_ST.
        /// </summary>
        static Material Wasser()
        {
            Material m = Bau.Material("Wasser", "Texturen/wasser", 2.6f, 1f, 0.55f);
            m.SetFloat("_Smoothness", 0.93f);
            m.SetFloat("_Metallic", 0f);
            m.SetTexture("_DetailMap", Bild("Texturen/wasser/detail.png", false, 512, TextureWrapMode.Repeat));
            m.SetTextureScale("_DetailMap", new Vector2(0.9f, 0.9f));
            m.SetFloat("_LinkDetailsWithBase", 0f);
            m.SetFloat("_DetailAlbedoScale", 0f);
            m.SetFloat("_DetailNormalScale", 0.6f);
            m.SetFloat("_DetailSmoothnessScale", 0f);
            HDMaterial.ValidateMaterial(m);
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssetIfDirty(m);
            return m;
        }

        /// <summary>Material mit eigenem Shader in Erzeugt/Material. Fehlt der Shader noch, gibt es null und einen Hinweis.</summary>
        static Material EigenesMaterial(string name, string shader)
        {
            Shader s = Shader.Find(shader);
            if (s == null) { Bau.Hinweis("Der Shader " + shader + " fehlt, das Material " + name + " bleibt leer"); return null; }
            string pfad = Bau.Erzeugtordner + "/Material/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(pfad);
            if (m == null) { m = new Material(s); AssetDatabase.CreateAsset(m, pfad); }
            else m.shader = s;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Lädt ein Bild aus dem Spielordner (oder ab Assets/) und stellt den Import ein.</summary>
        static Texture2D Bild(string pfad, bool farbe, int groesse, TextureWrapMode rand, bool deckung = false)
        {
            if (!pfad.StartsWith("Assets/", StringComparison.Ordinal)) pfad = Bau.Spielordner + "/" + pfad;
            if (!(AssetImporter.GetAtPath(pfad) is TextureImporter imp)) { Bau.Hinweis("Das Bild " + pfad + " fehlt"); return null; }
            if (imp.sRGBTexture != farbe || imp.maxTextureSize != groesse || imp.wrapMode != rand || imp.anisoLevel != 8 || imp.mipMapsPreserveCoverage != deckung)
            {
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = farbe;
                imp.maxTextureSize = groesse;
                imp.wrapMode = rand;
                imp.anisoLevel = 8;
                imp.mipmapEnabled = true;
                imp.mipMapsPreserveCoverage = deckung;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(pfad);
        }

        // ---------- Vorlagen ----------

        static void Vorlagen(Transform spiel)
        {
            Transform alle = Bau.Gruppe("Vorlagen", spiel);
            GameObject V(string name, float hoehe) => Vorlage(name, "Modelle/" + name, hoehe, alle);

            katalog.nadelbaeume = new[] { V("nadelbaum_a", Mass.Baum), V("nadelbaum_b", Mass.Baum * 0.85f), V("nadelbaum_c", Mass.Baum * 1.15f) };
            katalog.laubbaeume = new[] { V("laubbaum_a", Mass.Baum * 0.9f), V("laubbaum_b", Mass.Baum * 0.78f), V("laubbaum_c", Mass.Baum) };
            katalog.buesche = new[] { V("busch_a", 0.13f), V("busch_b", 0.11f) };
            katalog.felsen = new[] { V("felsen_a", 0.13f), V("felsen_b", 0.12f), V("felsen_c", 0.11f) };
            katalog.berge = new[] { V("berg_a", 0.82f), V("berg_b", 0.66f), V("berg_c", 0.72f) };
            katalog.getreide = V("getreide", 0.18f);
            katalog.muehle = V("muehle", 0.52f);
            katalog.mine = V("mine", 0.52f);
            katalog.drachenberg = V("drachenberg", 1.09f);

            katalog.haeuser = new[] { V("haus_a", Mass.Haus), V("haus_b", Mass.Haus * 1.17f), V("haus_c", Mass.Haus * 1.23f), V("haus_d", Mass.Haus * 1.4f), V("haus_e", Mass.Haus * 0.93f) };
            katalog.burg = V("burg", Mass.Burg);
            katalog.hafen = V("hafen", 0.40f);
            katalog.schiff = V("schiff", 0.60f);
            katalog.fahne = V("fahne", 0.55f);
            katalog.wunder = new[] { V("wunder_1", 0.77f), V("wunder_2", 1.21f), V("wunder_3", 1.545f) };
            katalog.ritter = V("ritter", Mass.Ritter);
            katalog.drache = Drache(alle);
        }

        /// <summary>
        /// Modell als ausgeschaltete Vorlage. Der Ursprung im Modell ist die Unterkante (y = 0); was tiefer liegt (Pfähle, Felsfüße, Kiel), steckt mit Absicht im Boden.
        /// hoehe = Höhe über y = 0, daraus ergibt sich der Maßstab.
        /// </summary>
        static GameObject Vorlage(string name, string pfad, float hoehe, Transform eltern)
        {
            GameObject modell = Modell(pfad, false);
            if (modell == null) return null;
            var halter = new GameObject(name);
            modell.transform.SetParent(halter.transform, false);
            Bounds kasten = Kasten(modell);
            float s = kasten.max.y > 0.001f ? hoehe / kasten.max.y : 1f;
            modell.transform.localScale *= s;
            modell.transform.localPosition *= s;
            halter.transform.SetParent(eltern, false);
            halter.SetActive(false);
            return halter;
        }

        static Bounds Kasten(GameObject go)
        {
            Renderer[] r = go.GetComponentsInChildren<Renderer>(true);
            if (r.Length == 0) return new Bounds(Vector3.zero, Vector3.zero);
            Bounds b = r[0].bounds;
            foreach (Renderer x in r) b.Encapsulate(x.bounds);
            return b;
        }

        /// <summary>Legt ein Modell in die Szene und gibt ihm die Materialien nach dem Namen der Plätze. Import-Einstellungen setzt es selbst.</summary>
        static GameObject Modell(string pfad, bool bewegt)
        {
            pfad = Bau.Spielordner + "/" + pfad + ".fbx";
            if (!(AssetImporter.GetAtPath(pfad) is ModelImporter imp)) { Bau.Hinweis("Das Modell " + pfad + " fehlt"); return null; }
            Importiere(imp, bewegt);
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(pfad);
            if (fbx == null) { Bau.Hinweis("Das Modell " + pfad + " lässt sich nicht einlesen"); return null; }
            GameObject go = UnityEngine.Object.Instantiate(fbx);
            go.name = fbx.name;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterials = r.sharedMaterials.Select(m => Platz(m, pfad)).ToArray();
            return go;
        }

        static Material Platz(Material m, string pfad)
        {
            string name = m == null ? "" : m.name.Replace(" (Instance)", "").Split('.')[0];
            if (plaetze.TryGetValue(name, out Material neu)) return neu;
            Bau.Hinweis("Unbekannter Material-Platz \"" + name + "\" in " + pfad);
            return plaetze["Miniatur"];
        }

        static readonly string[] Clips = { "Schlaf", "Flug", "Feuer", "Bruellen" };

        static void Importiere(ModelImporter imp, bool bewegt)
        {
            ModelImporterAnimationType art = bewegt ? ModelImporterAnimationType.Legacy : ModelImporterAnimationType.None;
            if (!imp.isReadable || imp.animationType != art || imp.importCameras || imp.importTangents != ModelImporterTangents.CalculateMikk)
            {
                imp.globalScale = 1f;
                imp.useFileScale = true;
                // Lesbar: Das Brett fasst Bäume und Häuser zur Laufzeit zu großen Netzen zusammen.
                imp.isReadable = true;
                imp.importCameras = false;
                imp.importLights = false;
                imp.importNormals = ModelImporterNormals.Import;
                imp.importTangents = ModelImporterTangents.CalculateMikk;
                imp.meshCompression = ModelImporterMeshCompression.Off;
                imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                imp.animationType = art;
                imp.importAnimation = bewegt;
                imp.SaveAndReimport();
            }
            if (!bewegt || imp.clipAnimations.Length > 0) return;
            // "Skelett|Schlaf" wird "Schlaf"; Schlaf und Flug laufen im Kreis.
            var clips = new List<ModelImporterClipAnimation>();
            foreach (ModelImporterClipAnimation c in imp.defaultClipAnimations)
            {
                string kurz = c.name.Split('|').Last();
                if (!Clips.Contains(kurz) || clips.Any(x => x.name == kurz)) continue;
                bool kreis = kurz == "Schlaf" || kurz == "Flug";
                c.name = kurz;
                c.loopTime = kreis;
                c.wrapMode = kreis ? WrapMode.Loop : WrapMode.ClampForever;
                clips.Add(c);
            }
            if (clips.Count == 0) { Bau.Hinweis("Der Drache hat keine Bewegungen"); return; }
            imp.clipAnimations = clips.ToArray();
            imp.SaveAndReimport();
        }

        /// <summary>Spannweite des Drachen im Modell bei 1,5 Höhe (Flügelspitzen). Am Netz gemessen, weil die Grenzen eines Skeletts alle Bewegungen umfassen.</summary>
        const float Spannweite = 2.561f;

        static GameObject Drache(Transform eltern)
        {
            const string pfad = "Modelle/drache";
            GameObject modell = Modell(pfad, true);
            if (modell == null) return null;
            var halter = new GameObject("drache");
            modell.transform.SetParent(halter.transform, false);
            var haut = modell.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (haut != null)
            {
                haut.updateWhenOffscreen = true;
                Mesh netz = haut.sharedMesh;
                Matrix4x4[] bind = netz.bindposes;
                if (bind.Length > 0 && haut.bones.Length > 0 && haut.bones[0] != null)
                {
                    Vector3 g = netz.bounds.size;
                    float breit = Mathf.Max(g.x, g.y, g.z) * (haut.bones[0].localToWorldMatrix * bind[0]).lossyScale.x;
                    if (breit > 0.0001f) modell.transform.localScale *= Mass.Drache / 1.5f * Spannweite / breit;
                }
            }
            var film = modell.GetComponent<Animation>();
            if (film == null) film = modell.AddComponent<Animation>();
            film.cullingType = AnimationCullingType.AlwaysAnimate;
            var da = new List<string>();
            foreach (AnimationClip c in AssetDatabase.LoadAllAssetsAtPath(Bau.Spielordner + "/" + pfad + ".fbx").OfType<AnimationClip>())
            {
                if (c.name.StartsWith("__", StringComparison.Ordinal) || !Clips.Contains(c.name)) continue;
                if (film.GetClip(c.name) == null) film.AddClip(c, c.name);
                da.Add(c.name);
                if (c.name == "Schlaf") film.clip = c;
            }
            film.playAutomatically = true;
            katalog.drachenClips = Clips.Select(n => da.Contains(n) ? n : "").ToArray();
            halter.transform.SetParent(eltern, false);
            halter.SetActive(false);
            return halter;
        }

        static string Platte(string assetPfad) => Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPfad);
    }
}
