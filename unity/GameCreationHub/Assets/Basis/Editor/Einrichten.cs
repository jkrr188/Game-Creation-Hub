using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

/// Schritt 0: Projekt auf HDRP, Vulkan und linearen Farbraum stellen. Aufruf: -executeMethod Einrichten.Alles
public static class Einrichten
{
    public const string Ordner = "Assets/Einstellungen";
    public const string PipelinePfad = Ordner + "/HDRP.asset";

    [MenuItem("Häuserkampf/Projekt einrichten")]
    public static void Alles()
    {
        PlayerSettings.companyName = "Game Creation Hub";
        PlayerSettings.productName = "Game Creation Hub";
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneLinux64, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneLinux64, new[] { GraphicsDeviceType.Vulkan });
        PlayerSettings.SplashScreen.show = false;
        PlayerSettings.runInBackground = true;
        EditorSettings.serializationMode = SerializationMode.ForceText;
        if (!AssetDatabase.IsValidFolder(Ordner)) AssetDatabase.CreateFolder("Assets", "Einstellungen");
        var p = AssetDatabase.LoadAssetAtPath<HDRenderPipelineAsset>(PipelinePfad);
        if (!p) { p = ScriptableObject.CreateInstance<HDRenderPipelineAsset>(); AssetDatabase.CreateAsset(p, PipelinePfad); }
        GraphicsSettings.defaultRenderPipeline = p;
        for (int i = 0; i < QualitySettings.count; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = p; }
        AssetDatabase.SaveAssets();
        Debug.Log($"EINRICHTEN ok | Karte: {SystemInfo.graphicsDeviceName} | {SystemInfo.graphicsDeviceType} | {SystemInfo.graphicsMemorySize} MB | {PlayerSettings.colorSpace} | {GraphicsSettings.defaultRenderPipeline}");
    }
}
