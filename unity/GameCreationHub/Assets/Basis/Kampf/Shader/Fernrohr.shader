// Blick durchs Zielfernrohr: schwarzer Rand mit weichem Schatten, Strichkreuz mit Punkten, rot beleuchtete Mitte
Shader "Basis/Fernrohr"
{
    Properties { _Nits("Nits der Mitte", Float) = 5000 }
    HLSLINCLUDE
    #pragma target 4.5
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
    CBUFFER_START(UnityPerMaterial) float _Nits; CBUFFER_END
    struct A { float3 p : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct V { float4 cs : SV_Position; UNITY_VERTEX_OUTPUT_STEREO };
    V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.cs = TransformWorldToHClip(TransformObjectToWorld(i.p)); return o; }
    float Strich(float d, float halb, float px) { return 1 - smoothstep(halb - px, halb + px, abs(d)); }
    float4 frag(V i) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
        float px = 2 * _ScreenSize.w; float2 p = (i.cs.xy * _ScreenSize.zw * 2 - 1) * float2(_ScreenSize.x * _ScreenSize.w, 1); // Bildmitte 0, Höhe −1…1
        float r = length(p), rand = smoothstep(.84, .93, r), dunkel = smoothstep(.55, .9, r) * .55;
        float2 q = abs(p); float dick = step(.30, r), k = Strich(p.x, max(px * .6, dick * .008), px * .7) * step(.012, q.y) + Strich(p.y, max(px * .6, dick * .008), px * .7) * step(.012, q.x);
        for (int n = 1; n < 6; n++) k += (1 - smoothstep(.0045 - px, .0045 + px, length(float2(p.x, q.y - n * .05)))) + (1 - smoothstep(.0045 - px, .0045 + px, length(float2(q.x - n * .05, p.y))));
        float mitte = 1 - smoothstep(max(px, .0035) - px, max(px, .0035) + px, r); k = saturate(k) * (1 - rand);
        return float4(float3(1, .06, .03) * _Nits * mitte * GetCurrentExposureMultiplier(), saturate(max(max(rand, dunkel), k)) * (1 - mitte));
    }
    ENDHLSL
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "HDUnlitShader" "Queue" = "Transparent+100" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardOnly" Tags { "LightMode" = "ForwardOnly" }
            Blend One OneMinusSrcAlpha ZWrite Off ZTest Always Cull Off ColorMask RGBA 0 ColorMask 0 1 ColorMask 0 2 ColorMask 0 3
            HLSLPROGRAM
            #pragma only_renderers vulkan d3d11 metal
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
    }
}
