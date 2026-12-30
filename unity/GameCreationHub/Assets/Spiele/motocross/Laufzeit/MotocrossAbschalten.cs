using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

/// Zum Messen: einzelne Teile des Bildes weglassen
public partial class Motocross
{
    /// -aus schatten,nebel,gi,spiegel,ao,nach,gras,natur,publikum: Teile weglassen, um zu sehen, was sie kosten. -dauer <s>: kürzer als eine Runde messen
    static void Abschalten(string was)
    {
        if (was == "") return;
        var v = new GameObject("Abgeschaltet").AddComponent<Volume>();
        v.isGlobal = true;
        v.priority = 99;
        var p = v.profile = ScriptableObject.CreateInstance<VolumeProfile>();
        HDShadowSettings Schatten() => p.TryGet<HDShadowSettings>(out var s) ? s : p.Add<HDShadowSettings>();
        foreach (string w in was.Split(','))
        {
            if (w == "schatten") foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) l.shadows = LightShadows.None;
            if (w == "nebel") p.Add<Fog>().enableVolumetricFog.Override(false);
            if (w == "gi") p.Add<GlobalIllumination>().enable.Override(false);
            if (w == "spiegel") p.Add<ScreenSpaceReflection>().enabled.Override(false);
            if (w is "s1024" or "s2048") foreach (var l in FindObjectsByType<HDAdditionalLightData>(FindObjectsSortMode.None)) l.SetShadowResolution(int.Parse(w[1..]));
            if (w is "k1" or "k2") Schatten().cascadeShadowSplitCount.Override(w[1] - '0');
            if (w is "w40" or "w60") Schatten().maxShadowDistance.Override(int.Parse(w[1..]));
            if (w == "ao") p.Add<ScreenSpaceAmbientOcclusion>().intensity.Override(0);
            if (w == "nach") { p.Add<Bloom>().intensity.Override(0); p.Add<FilmGrain>().intensity.Override(0); p.Add<Vignette>().intensity.Override(0); p.Add<ChromaticAberration>().intensity.Override(0); }
            if (w == "bodenschatten" && Terrain.activeTerrain) Terrain.activeTerrain.shadowCastingMode = ShadowCastingMode.Off;
            if (w == "kontakt") p.Add<ContactShadows>().enable.Override(false);
            if (w == "gras") Gras.An = false;
            if (w == "gras" && Terrain.activeTerrain) Terrain.activeTerrain.detailObjectDistance = 0;
            if (w == "natur") FindAnyObjectByType<Natur>()?.gameObject.SetActive(false);
            if (w == "publikum") foreach (var o in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)) if (o.GetType().Name == "Publikum") o.gameObject.SetActive(false);
        }
    }
}
