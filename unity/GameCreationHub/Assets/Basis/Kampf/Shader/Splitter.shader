// Kleine Brocken aus Putz, Ziegel, Holz: undurchsichtig, Farbe je Teilchen, Sonne und Himmelslicht aus HDRP.
// Ströme des Renderers (Netz-Teilchen), genau so: Position, Normal, Color
Shader "Basis/Splitter"
{
    Properties { _Hell("Helligkeit", Float) = 1 }
    HLSLINCLUDE
    #pragma target 4.5
    #define DIRECTIONAL_SHADOW_LOW
    #define PUNCTUAL_SHADOW_LOW
    #define AREA_SHADOW_MEDIUM
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Lighting/LightLoop/HDShadow.hlsl"
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/AmbientProbe.hlsl"
    CBUFFER_START(UnityPerMaterial) float _Hell; CBUFFER_END
    struct A { float3 p : POSITION; float3 n : NORMAL; float4 farbe : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct V { float4 cs : SV_Position; float3 n : TEXCOORD0; float3 farbe : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
    V vert(A i)
    {
        V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        o.cs = TransformWorldToHClip(TransformObjectToWorld(i.p));
        o.n = TransformObjectToWorldNormal(i.n); o.farbe = i.farbe.rgb; return o;
    }
    float4 frag(V i) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
        float3 n = normalize(i.n), licht = max(0, EvaluateAmbientProbe(n));
        if (_DirectionalLightCount > 0)
        {
            DirectionalLightData d = _DirectionalLightDatas[max(_DirectionalShadowIndex, 0)];
            licht += d.color * saturate(dot(n, -d.forward)) * INV_PI;
        }
        return float4(i.farbe * _Hell * licht * GetCurrentExposureMultiplier(), 1);
    }
    ENDHLSL
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "HDUnlitShader" "Queue" = "Transparent-10" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardOnly" Tags { "LightMode" = "ForwardOnly" }
            Blend One Zero ZWrite On ZTest LEqual Cull Back ColorMask RGBA 0 ColorMask 0 1 ColorMask 0 2 ColorMask 0 3
            HLSLPROGRAM
            #pragma only_renderers vulkan d3d11 metal
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
    }
}
