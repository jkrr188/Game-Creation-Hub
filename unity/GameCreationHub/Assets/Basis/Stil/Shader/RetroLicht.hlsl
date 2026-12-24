// Einfaches Licht der Retro-Flächen. Sonne, Schatten, Lampen, Himmelslicht und Belichtung kommen aus HDRP,
// damit alles zu den nicht getauschten Flächen passt. Bindet auch die HDRP-Dateien dafür ein.
#ifndef STIL_RETRO_LICHT
#define STIL_RETRO_LICHT
#define DIRECTIONAL_SHADOW_LOW
#define PUNCTUAL_SHADOW_LOW
#define AREA_SHADOW_MEDIUM
#include "Packages/com.unity.render-pipelines.high-definition/Runtime/Lighting/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.high-definition/Runtime/Lighting/LightLoop/LightLoopDef.hlsl"
#include "Packages/com.unity.render-pipelines.high-definition/Runtime/Lighting/PunctualLightCommon.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/AmbientProbe.hlsl"
TEXTURE2D_X(_DBufferTexture0);

/// Einfaches Licht ohne Glanz: Himmel, Sonne mit Schatten, Lampen. Ergebnis mal Farbe = Leuchtdichte (noch ohne Belichtung)
float3 StilLicht(float2 ss, float tiefe, float w, float3 ws, float3 n)
{
    float3 licht = max(EvaluateAmbientProbe(n), 0) * _StilFlaeche.w;
    HDShadowContext schatten = InitShadowContext();
    for (uint i = 0; i < _DirectionalLightCount; i++)
    {
        DirectionalLightData d = _DirectionalLightDatas[i];
        float3 zur = -d.forward;
        float nl = saturate(dot(n, zur));
        float s = 1;
        if (nl > 0 && d.shadowIndex >= 0 && (int)i == _DirectionalShadowIndex)
            s = lerp(1, GetDirectionalShadowAttenuation(schatten, ss, ws, n, d.shadowIndex, zur), d.shadowDimmer);
        licht += d.color * (d.diffuseDimmer * nl * s * INV_PI);
    }
    PositionInputs ort = GetPositionInput(ss, _ScreenSize.zw, tiefe, w, ws, uint2(ss) / GetTileSize());
    uint anfang, zahl;
    GetCountAndStart(ort, LIGHTCATEGORY_PUNCTUAL, anfang, zahl);
    zahl = min(zahl, 16);
    for (uint k = 0; k < zahl; k++)
    {
        LightData l = FetchLight(anfang, k);
        float3 L; float4 weit;
        GetPunctualLightVectors(ws, l, L, weit);
        float a = PunctualLightAttenuation(weit, l.rangeAttenuationScale, l.rangeAttenuationBias, l.angleScale, l.angleOffset);
        // etwas Licht auch auf abgewandte Flächen: wie die Eckenbeleuchtung der alten Spiele, Figuren unter Lampen bleiben lesbar
        licht += l.color * (a * l.diffuseDimmer * saturate(dot(n, L) * .8 + .2) * INV_PI);
    }
    return licht;
}

/// Decals (Markierungen, Risse, Einschüsse) aus dem HDRP-Zwischenspeicher
float3 StilDecals(float3 farbe, float2 ss)
{
#if defined(DECALS_3RT) || defined(DECALS_4RT)
    float4 d = LOAD_TEXTURE2D_X(_DBufferTexture0, uint2(ss));
    farbe = farbe * d.a + d.rgb;
#endif
    return farbe;
}
#endif
