using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Lädt die Bodenbilder aller Unity-Gelände in voller Schärfe, in jedem Spiel von selbst.
/// Das Mipmap-Streaming misst die nötige Schärfe an MeshRenderern. Gelände gehören nicht dazu, deshalb darf es dort bei einer
/// kleinen Fassung bleiben, und der Boden dicht vor der Kamera ist verwaschen. Kosten: rund 5 MB Grafikspeicher je Bild mit 2K
public static class BodenScharf
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Start()
    {
        SceneManager.sceneLoaded -= Geladen;
        SceneManager.sceneLoaded += Geladen;
        Anwenden();
    }

    static void Geladen(Scene s, LoadSceneMode m) => Anwenden();

    static Texture2D[] Bilder() => Resources.FindObjectsOfTypeAll<TerrainLayer>()
        .SelectMany(l => new[] { l.diffuseTexture, l.normalMapTexture, l.maskMapTexture })
        .Where(t => t && t.streamingMipmaps).Distinct().ToArray();

    static void Anwenden()
    {
        foreach (var t in Bilder()) t.requestedMipmapLevel = 0;
    }

    /// Für Messprotokolle: was gerade wirklich geladen ist (Stufe 0 = volle Größe)
    public static string Stand()
    {
        var b = Bilder();
        return b.Length == 0 ? "Bodenbilder ohne Streaming" : $"Bodenbilder {b.Length}, gröbste geladene Stufe {b.Max(t => t.loadedMipmapLevel)}";
    }
}
