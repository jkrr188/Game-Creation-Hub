using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using Bau = Basis.Hub.Editor.HubSzenenBau;

namespace Spiele.Meridian
{
    /// <summary>
    /// Materialien und Vorlagen für den Katalog. Modelle und Bilder erzeugt unity/werkzeuge/meridian/figuren.py.
    /// Alle Figuren teilen sich das Bild Texturen/figuren (Schatten in den Ritzen, helle Kanten), die Farbe kommt aus der Tönung.
    /// </summary>
    public static partial class Bauplan
    {
        /// <summary>Der Vulkan hat kein Maß im Vertrag.</summary>
        const float VulkanHoehe = 0.30f;

        /// <summary>Material-Platz im Modell → Material.</summary>
        static readonly Dictionary<string, Material> plaetze = new Dictionary<string, Material>();

        static readonly string[] LackName = { "Lack Rubin", "Lack Saphir", "Lack Smaragd", "Lack Bernstein", "Lack Amethyst", "Lack Onyx" };

        static void Materialien()
        {
            for (int i = 0; i < 6; i++) katalog.lack[i] = Lack(LackName[i], Mass.Farbe[i], 0f, 0.5f);
            // Unbemaltes Zinn: hebt sich vom elfenbeinfarbenen freien Land ab.
            katalog.lackFrei = Lack("Lack Zinn", new Color(0.56f, 0.56f, 0.55f), 0.7f, 0f);
            katalog.messing = Bau.Material("Messing", "Texturen/messing", 1.4f, 1f, 1f, 1f);

            plaetze.Clear();
            plaetze["Lack"] = katalog.lack[0];
            plaetze["Messing"] = Bau.Material("Messing Figur", "Texturen/figuren", 1f, 1.1f, 1f, 1f, new Color(1f, 0.80f, 0.46f));
            plaetze["Dunkel"] = Bau.Material("Dunkel Figur", "Texturen/figuren", 1f, 0.95f, 1f, 0.35f, new Color(0.25f, 0.26f, 0.29f));
            plaetze["Stein"] = Bau.Material("Stein Figur", "Texturen/figuren", 1f, 0.45f, 1f, 0f, new Color(0.62f, 0.60f, 0.57f));
            plaetze["Elfenbein"] = Bau.Material("Elfenbein Figur", "Texturen/figuren", 1f, 0.8f, 1f, 0f, new Color(0.92f, 0.86f, 0.74f));
            plaetze["Basalt"] = Bau.Material("Basalt Figur", "Texturen/figuren", 1f, 0.4f, 1f, 0f, new Color(0.34f, 0.30f, 0.28f));
            plaetze["Licht"] = Bau.Farbe("Fensterlicht", new Color(1f, 0.74f, 0.42f), 0.4f, 0f, 260f);
            plaetze["Lava"] = Bau.Farbe("Lava", new Color(1f, 0.34f, 0.08f), 0.3f, 0f, 700f);
            plaetze["Augen"] = Bau.Farbe("Würfelaugen", new Color(0.95f, 0.92f, 0.84f), 0.55f, 0f, 5f);

            // Große Teile: Ring, Sonnenarm, Geräte, Schränke. Ihre Bilder liegen in echten Maßen.
            plaetze["Raummessing"] = katalog.messing;
            plaetze["Raumdunkel"] = Bau.Farbe("Schwarzlack", new Color(0.10f, 0.105f, 0.12f), 0.62f, 0f);
            plaetze["Skala"] = Bau.Material("Gradskala", "Texturen/ring", 1f, 1f, 1f, 1f);
            plaetze["Sonne"] = Bau.Farbe("Sonnenkugel", new Color(1f, 0.70f, 0.32f), 0.4f, 0f, 900f);
            plaetze["Mond"] = Bau.Farbe("Mondkugel", new Color(0.74f, 0.77f, 0.82f), 0.6f, 0.6f);
            plaetze["Holz"] = Bau.Material("Schrankholz", "rep:holz_dunkel", 7f, 0.8f, 1f, 0f, new Color(0.62f, 0.52f, 0.46f));
            plaetze["Buchrot"] = Bau.Farbe("Buch rot", new Color(0.26f, 0.10f, 0.085f), 0.3f);
            plaetze["Buchblau"] = Bau.Farbe("Buch blau", new Color(0.10f, 0.14f, 0.21f), 0.3f);
            plaetze["Buchgruen"] = Bau.Farbe("Buch grün", new Color(0.11f, 0.18f, 0.14f), 0.3f);
            plaetze["Buchbraun"] = Bau.Farbe("Buch braun", new Color(0.27f, 0.18f, 0.11f), 0.3f);
            plaetze["Pergament"] = Bau.Farbe("Pergament", new Color(0.50f, 0.42f, 0.31f), 0.2f);
        }

        /// <summary>Lack einer bemalten Figur. klar = Klarlack darüber, gibt den scharfen Glanz.</summary>
        static Material Lack(string name, Color farbe, float metall, float klar)
        {
            Material m = Bau.Material(name, "Texturen/figuren", 1f, 1f, 1f, metall, farbe);
            m.SetFloat("_CoatMask", klar);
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

            katalog.soldat = V("soldat", Mass.Soldat);
            katalog.panzer = V("panzer", Mass.Panzer);
            katalog.laeufer = V("laeufer", Mass.Laeufer);
            katalog.bunker = V("bunker", Mass.Bunker);
            katalog.hauptstadt = V("hauptstadt", Mass.Hauptstadt);
            katalog.flugzeug = V("flugzeug", Mass.Flugzeug);
            katalog.vulkan = V("vulkan", VulkanHoehe);
            // Der Ursprung des Würfels ist seine Mitte: über y = 0 liegt die halbe Kante.
            katalog.wuerfel = V("wuerfel", Mass.Wuerfel * 0.5f);
        }

        /// <summary>
        /// Modell als ausgeschaltete Vorlage. Der Ursprung im Modell ist die Unterkante (y = 0), beim Würfel die Mitte.
        /// hoehe = Höhe über y = 0, daraus ergibt sich der Maßstab.
        /// </summary>
        static GameObject Vorlage(string name, string pfad, float hoehe, Transform eltern)
        {
            GameObject modell = Modell(pfad);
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
        static GameObject Modell(string pfad)
        {
            pfad = Bau.Spielordner + "/" + pfad + ".fbx";
            if (!(AssetImporter.GetAtPath(pfad) is ModelImporter imp)) { Bau.Hinweis("Das Modell " + pfad + " fehlt"); return null; }
            Importiere(imp);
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
            return plaetze["Stein"];
        }

        static void Importiere(ModelImporter imp)
        {
            if (imp.isReadable && imp.animationType == ModelImporterAnimationType.None && !imp.importCameras && imp.importTangents == ModelImporterTangents.CalculateMikk) return;
            imp.globalScale = 1f;
            imp.useFileScale = true;
            imp.isReadable = true;
            imp.importCameras = false;
            imp.importLights = false;
            imp.importNormals = ModelImporterNormals.Import;
            imp.importTangents = ModelImporterTangents.CalculateMikk;
            imp.meshCompression = ModelImporterMeshCompression.Off;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            imp.animationType = ModelImporterAnimationType.None;
            imp.importAnimation = false;
            imp.SaveAndReimport();
        }

        // ---------- Kleine Helfer ----------

        /// <summary>Voller Pfad auf der Festplatte zu einem Pfad ab Assets/.</summary>
        static string Platte(string assetPfad) => Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPfad);

        /// <summary>Legt ein Netz mit Material in die Szene, unbewegt.</summary>
        static GameObject Lege(string name, Mesh netz, Material material, Vector3 ort, Transform eltern)
        {
            var go = new GameObject(name);
            if (eltern != null) go.transform.SetParent(eltern, false);
            go.transform.localPosition = ort;
            go.AddComponent<MeshFilter>().sharedMesh = netz;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return Bau.Fest(go);
        }
    }
}
