// Mündungsfeuer: ein Kanal aus blitz.png (R Stern, G Zunge, B Schein) als reines Leuchten
Shader "Basis/Blitz"
{
    Properties { _Bild("Bild", 2D) = "black" {} _Kanal("Kanal", Vector) = (1,0,0,0) _Nits("Nits", Float) = 40000 _Farbe("Farbe", Color) = (1,.55,.2,1) }
    HLSLINCLUDE
    #pragma target 4.5
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
    TEXTURE2D(_Bild); SAMPLER(sampler_Bild);
    CBUFFER_START(UnityPerMaterial) float4 _Bild_ST, _Kanal, _Farbe; float _Nits; CBUFFER_END
    struct A { float3 p : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct V { float4 cs : SV_Position; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
    V vert(A i)
    {
        V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        o.cs = TransformWorldToHClip(TransformObjectToWorld(i.p)); o.uv = i.uv; return o;
    }
    float4 frag(V i) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
        float k = dot(SAMPLE_TEXTURE2D(_Bild, sampler_Bild, i.uv).rgb, _Kanal.rgb);
        float3 c = lerp(_Farbe.rgb, float3(1, .88, .66), smoothstep(.35, .95, k)); // innen fast weiß
        return float4(c * _Nits * k * k * min(GetCurrentExposureMultiplier(), .0007) /* nachts nicht das ganze Bild ausbrennen */, 0);
    }
    ENDHLSL
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "HDUnlitShader" "Queue" = "Transparent+30" "IgnoreProjector" = "True" }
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
