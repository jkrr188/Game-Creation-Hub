using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using Bau = Basis.Hub.Editor.HubSzenenBau;

namespace Spiele.Meridian
{
    /// <summary>Materialien der Erde. Die Bilder (8192 x 4096) erzeugt unity/werkzeuge/meridian/erde.py aus echten Geodaten, das Netz lädt Erde.cs beim Start.</summary>
    public static partial class Bauplan
    {
        static void Erdstoffe()
        {
            const string ordner = "Texturen/erde/";
            Texture2D land = Erdbild(ordner + "land_farbe.jpg", true, false, 8192), normal = Erdbild(ordner + "land_normal.jpg", false, true, 8192);
            Texture2D meer = Erdbild(ordner + "meer_farbe.jpg", true, false, 8192), staedte = Erdbild(ordner + "staedte.jpg", true, false, 4096);

            katalog.land = Bau.Farbe("Land", Color.white, 0.36f);
            katalog.land.SetTexture("_BaseColorMap", land);
            katalog.land.SetTexture("_NormalMap", normal);
            katalog.land.SetFloat("_NormalScale", 1f);
            Fertig(katalog.land);

            // Lackiertes Papier wie auf alten Globen: glatt mit Klarlack, die Lichter der Sternwarte spiegeln sich
            katalog.meer = Bau.Farbe("Meer", Color.white, 0.55f);
            katalog.meer.SetTexture("_BaseColorMap", meer);
            katalog.meer.SetColor("_BaseColor", new Color(1.25f, 1.25f, 1.25f)); // das Bild ist dunkel, heller als 1 bleibt weit unter Weiß
            katalog.meer.SetFloat("_CoatMask", 0.18f);
            Fertig(katalog.meer);

            katalog.kante = Bau.Farbe("Plattenrand", new Color(0.24f, 0.185f, 0.13f), 0.45f);

            katalog.nacht = EigenesMaterial("Nacht", "Meridian/Nacht");
            if (katalog.nacht != null) { katalog.nacht.SetTexture("_Staedte", staedte); katalog.nacht.SetFloat("_Blau", 4f); }
            katalog.band = EigenesMaterial("Band", "Meridian/Band");
            katalog.funken = EigenesMaterial("Funken", "Meridian/Funken");
            katalog.wirbel = EigenesMaterial("Wirbel", "Meridian/Wirbel");
            foreach (Material m in new[] { katalog.nacht, katalog.band, katalog.funken, katalog.wirbel }) if (m != null) EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
        }

        static void Fertig(Material m)
        {
            HDMaterial.ValidateMaterial(m);
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssetIfDirty(m);
        }

        /// <summary>Weltkarte: volle Größe, in Ost-West-Richtung wiederholt, hochwertig komprimiert.</summary>
        static Texture2D Erdbild(string pfad, bool farbe, bool normale, int groesse)
        {
            pfad = Bau.Spielordner + "/" + pfad;
            if (!(AssetImporter.GetAtPath(pfad) is TextureImporter imp)) { Bau.Hinweis("Das Bild " + pfad + " fehlt"); return null; }
            TextureImporterType art = normale ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (imp.textureType != art || imp.maxTextureSize != groesse || imp.anisoLevel != 8 || imp.wrapModeU != TextureWrapMode.Repeat || imp.wrapModeV != TextureWrapMode.Clamp || imp.textureCompression != TextureImporterCompression.CompressedHQ || imp.streamingMipmaps)
            {
                imp.textureType = art;
                imp.sRGBTexture = farbe;
                imp.maxTextureSize = groesse;
                imp.wrapModeU = TextureWrapMode.Repeat;
                imp.wrapModeV = TextureWrapMode.Clamp;
                imp.anisoLevel = 8;
                imp.mipmapEnabled = true;
                imp.streamingMipmaps = false;
                imp.filterMode = FilterMode.Trilinear;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(pfad);
        }
    }
}
