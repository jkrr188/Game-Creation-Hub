// Schleier der Nacht mit Stadtlichtern. Liegt auf denselben Netzen wie Land und Meer (eigenes Teilnetz), deshalb stimmt er auf Bergen und beim Ausrollen.
// TEXCOORD0.xy = Ort auf der Weltkarte: u von 169,5 Grad West nach Osten, v vom Südpol zum Nordpol.
Shader "Meridian/Nacht"
{
    Properties
    {
        _Staedte("Stadtlichter", 2D) = "black" {}
        _Sonne("Länge der Sonne (Grad)", Float) = 0 _Finster("Überall Nacht", Range(0, 1)) = 0
        _Dichte("Deckkraft der Nacht", Range(0, 1)) = .74 _Blau("Nachthimmel (Nits)", Float) = 2.4 _Stadt("Stadtlichter (Nits)", Float) = 120
    }
    HLSLINCLUDE
    #pragma target 4.5
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
    TEXTURE2D(_Staedte); SAMPLER(sampler_Staedte);
    CBUFFER_START(UnityPerMaterial) float4 _Staedte_ST; float _Sonne, _Finster, _Dichte, _Blau, _Stadt; CBUFFER_END
    struct A { float3 p : POSITION; float4 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct V { float4 cs : SV_Position; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
    V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.cs = TransformWorldToHClip(TransformObjectToWorld(i.p)); o.uv = i.uv.xy; return o; }
    float4 frag(V i) : SV_Target
    {
        float l = radians(i.uv.x * 360 - 169.5 - _Sonne), b = (i.uv.y - .5) * 3.14159265;
        float hoch = cos(b) * cos(l); // Höhe der Sonne: 1 = im Zenit, 0 = am Horizont
        float dunkel = max(smoothstep(.09, -.13, hoch), _Finster), rand = exp(-hoch * hoch * 130) * (1 - _Finster);
        float3 stadt = SAMPLE_TEXTURE2D(_Staedte, sampler_Staedte, i.uv).rgb;
        stadt = stadt * stadt * stadt * float3(1, .60, .26) * smoothstep(.35, 1, dunkel) * _Stadt;
        float3 licht = float3(.16, .30, 1) * _Blau * dunkel + float3(1, .42, .14) * rand * 4 + stadt;
        return float4(licht * GetCurrentExposureMultiplier(), dunkel * _Dichte);
    }
    ENDHLSL
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "HDUnlitShader" "Queue" = "Transparent+1" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardOnly" Tags { "LightMode" = "ForwardOnly" }
            Blend One OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Back Offset -1, -1 ColorMask RGBA 0 ColorMask 0 1 ColorMask 0 2 ColorMask 0 3
            HLSLPROGRAM
            #pragma only_renderers vulkan d3d11 metal
            #pragma multi_compile_instancing
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
    }
}
