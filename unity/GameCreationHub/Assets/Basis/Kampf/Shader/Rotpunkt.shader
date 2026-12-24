// Scheibe des Rotpunktvisiers: leicht getöntes Glas und ein Leuchtpunkt, der im Unendlichen liegt (parallaxefrei).
// Er steht immer dort, wohin die Waffe zeigt (+Z des Netzes), egal wo das Auge ist
Shader "Basis/Rotpunkt"
{
    Properties { _Nits("Nits", Float) = 9000 _Radius("Halber Winkel (rad)", Float) = .0016 _Farbe("Punkt", Color) = (1,.05,.02,1) _Glas("Glas", Color) = (.35,.55,.6,.10) }
    HLSLINCLUDE
    #pragma target 4.5
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
    CBUFFER_START(UnityPerMaterial) float4 _Farbe, _Glas; float _Nits, _Radius; CBUFFER_END
    struct A { float3 p : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct V { float4 cs : SV_Position; float3 os : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO };
    V vert(A i)
    {
        V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        o.os = i.p; o.cs = TransformWorldToHClip(TransformObjectToWorld(i.p)); return o;
    }
    float4 frag(V i) : SV_Target
    {
        UNITY_SETUP_INSTANCE_ID(i); UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
        float3 auge = TransformWorldToObject(GetPrimaryCameraPosition()), d = i.os - auge; float2 w = d.xy / max(d.z, 1e-5);
        float r = length(w), px = max(length(float2(ddx(w.x), ddy(w.y))), 1e-6); // mindestens anderthalb Bildpunkte groß
        float punkt = 1 - smoothstep(max(_Radius, px * 1.5) - px, max(_Radius, px * 1.5) + px, r), hof = exp(-r * r / (_Radius * _Radius * 22)) * .05;
        float3 c = _Glas.rgb * _Glas.a * .02 + _Farbe.rgb * _Nits * (punkt + hof) * GetCurrentExposureMultiplier();
        return float4(c, _Glas.a + punkt * .8);
    }
    ENDHLSL
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "HDUnlitShader" "Queue" = "Transparent+10" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardOnly" Tags { "LightMode" = "ForwardOnly" }
            Blend One OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Off ColorMask RGBA 0 ColorMask 0 1 ColorMask 0 2 ColorMask 0 3
            HLSLPROGRAM
            #pragma only_renderers vulkan d3d11 metal
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
    }
}
