// Leuchtendes Band entlang eines Wegs: Blitze und Sternschnuppen. e = Seite, Weg 0..1, a = Richtung und Breite, b.x = Helligkeit
Shader "Inselreiche/Wetter/Strahl"
{
    Properties { [HDR] _Farbe("Farbe", Color) = (900,1000,1400,1) _Kopf("Kopf", Float) = 1 _Schweif("Schweif", Float) = 10 _Helle("Helligkeit", Float) = 1 }
    HLSLINCLUDE
    #pragma target 4.5
    #include "Wetter.hlsl"
    CBUFFER_START(UnityPerMaterial) float4 _Farbe; float _Kopf, _Schweif, _Helle; CBUFFER_END
    V vert(A i)
    {
        V o = (V)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); float3 z = i.p - _WorldSpaceCameraPos; float k = saturate((_Kopf - i.e.y) / _Schweif), da = step(i.e.y, _Kopf), b = max(i.a.w * lerp(1, .25, k), length(z) * .0011);
        setze(o, i.p + SafeNormalize(cross(i.a.xyz, z)) * i.e.x * b); o.uv = i.e; o.l = float4(da * pow(1 - k, 2) * i.b.x, k, 0, 0); return o;
    }
    float4 frag(V i) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); float x = i.uv.x * i.uv.x, k = exp(-x * 30) + .16 * exp(-x * 4) * saturate(1 - x); float3 c = lerp(_Farbe.rgb, dot(_Farbe.rgb, .4), exp(-x * 60) * .7); return float4(c * k * i.l.x * _Helle * GetCurrentExposureMultiplier(), 0);
    }
    ENDHLSL
    SubShader { Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "HDUnlitShader" "Queue" = "Transparent+48" "IgnoreProjector" = "True" }
        Pass { Name "ForwardOnly" Tags { "LightMode" = "ForwardOnly" } Blend One OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Off ColorMask RGBA 0 ColorMask 0 1 ColorMask 0 2 ColorMask 0 3
            HLSLPROGRAM
            #pragma only_renderers vulkan d3d11 metal
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL } }
}
