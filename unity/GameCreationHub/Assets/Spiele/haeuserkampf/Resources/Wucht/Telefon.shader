// Bildschirm eines Telefons am Boden: leuchtet in jeder Szene gleich hell, egal wie weit das Auge geöffnet ist. _Hell 0 = aus (schwarzes Glas).
// Liegt in Resources, damit er im fertigen Programm steckt (MenschTelefon.cs)
Shader "Haeuserkampf/Telefon"
{
    Properties { _Bild("Bild", 2D) = "black" {} _Hell("Helligkeit", Float) = 0 }
    HLSLINCLUDE
    #pragma target 4.5
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
    TEXTURE2D(_Bild); SAMPLER(sampler_Bild);
    CBUFFER_START(UnityPerMaterial) float4 _Bild_ST; float _Hell; CBUFFER_END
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
        return float4(SAMPLE_TEXTURE2D(_Bild, sampler_Bild, i.uv).rgb * _Hell + .004, 1);
    }
    ENDHLSL
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "HDUnlitShader" "Queue" = "Transparent+5" "IgnoreProjector" = "True" }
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
