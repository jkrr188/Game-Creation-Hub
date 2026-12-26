using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spiele.Meridian
{
    /// <summary>Hängt die Anzeigen an die Szene: PanelSettings mit Thema, UIDocument, Bild-Einstellungen. Der Bauplan ruft nur <see cref="Baue"/>.</summary>
    public static class OberflaecheBau
    {
        public const string Ordner = "Assets/Spiele/meridian/Resources/MeridianUI/";
        const string Ziel = "Assets/Spiele/meridian/Erzeugt/MeridianPanel.asset";

        public static void Baue(Oberflaeche o)
        {
            PruefeBilder();
            Directory.CreateDirectory(Path.GetDirectoryName(Ziel));
            AssetDatabase.Refresh();
            var thema = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(Ordner + "Thema.tss");
            if (thema == null) Debug.LogError("Meridian: Thema.tss fehlt oder hat einen Fehler, die Anzeigen haben kein Aussehen");
            var p = AssetDatabase.LoadAssetAtPath<PanelSettings>(Ziel);
            bool neu = p == null;
            if (neu) p = ScriptableObject.CreateInstance<PanelSettings>();
            p.themeStyleSheet = thema;
            p.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            p.referenceResolution = new Vector2Int(1920, 1080);
            p.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            p.match = 0.5f;
            p.sortingOrder = 10;
            if (neu) AssetDatabase.CreateAsset(p, Ziel); else EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssets();

            var d = o.GetComponent<UIDocument>();
            if (d == null) d = o.gameObject.AddComponent<UIDocument>();
            d.panelSettings = p;
            o.dokument = d;
            EditorUtility.SetDirty(d);
            EditorUtility.SetDirty(o);
        }

        /// <summary>Falls die Bilder importiert wurden, bevor dieses Skript übersetzt war, hier noch einmal richtig.</summary>
        static void PruefeBilder()
        {
            foreach (string g in AssetDatabase.FindAssets("t:Texture2D", new[] { Ordner.TrimEnd('/') }))
            {
                string pfad = AssetDatabase.GUIDToAssetPath(g);
                if (AssetImporter.GetAtPath(pfad) is TextureImporter t && (t.npotScale != TextureImporterNPOTScale.None || t.textureCompression != TextureImporterCompression.Uncompressed || !t.mipmapEnabled || t.maxTextureSize != 2048)) t.SaveAndReimport();
            }
        }
    }

    /// <summary>Bilder der Anzeigen: unkomprimiert, mit Verkleinerungsstufen, ohne Wiederholung am Rand. Sonst werden Rahmen und feine Striche streifig.</summary>
    sealed class OberflaecheBilder : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(OberflaecheBau.Ordner)) return;
            var t = (TextureImporter)assetImporter;
            t.textureType = TextureImporterType.Default;
            t.sRGBTexture = true;
            t.alphaIsTransparency = true;
            t.npotScale = TextureImporterNPOTScale.None;
            t.mipmapEnabled = true;
            t.streamingMipmaps = false;
            t.filterMode = FilterMode.Trilinear;
            t.wrapMode = TextureWrapMode.Clamp;
            t.maxTextureSize = 2048;
            t.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}
