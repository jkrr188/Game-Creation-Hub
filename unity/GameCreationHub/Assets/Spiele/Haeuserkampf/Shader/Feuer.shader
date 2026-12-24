// Flammen: Bildfolge in Schleife, Farbe aus der Hitze. UV0 = Ecke, UV1 = Phase, Breite, Höhe, Helligkeit
Shader "Haeuserkampf/Feuer"
{
    Properties { _Bild("Bild", 2D) = "white" {} _Nits("Nits", Float) = 11000 }
    HLSLINCLUDE
    #pragma target 4.5
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
    TEXTURE2D(_Bild); SAMPLER(sampler_Bild);
    CBUFFER_START(UnityPerMaterial) float4 _Bild_ST; float _Nits; CBUFFER_END
    struct A { float3 p : POSITION; float2 e : TEXCOORD0; float4 a : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct V { float4 cs : SV_Position; float2 uv : TEXCOORD0; float2 l : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
    V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); float3 c = TransformObjectToWorld(i.p), r = normalize(float3(UNITY_MATRIX_V[0].x, 0, UNITY_MATRIX_V[0].z)); o.cs = TransformWorldToHClip(c + r * (i.e.x - .5) * i.a.y + float3(0, i.e.y * i.a.z, 0)); o.uv = i.a.x > .5 ? float2(1 - i.e.x, i.e.y) : i.e; o.l = i.a.xw; return o; }
    float2 zelle(float2 uv, float f) { f = floor(f); float2 z = float2(fmod(f, 8), 7 - floor(f / 8)); return SAMPLE_TEXTURE2D(_Bild, sampler_Bild, (clamp(uv, .01, .99) + z) / 8).ra; }
    float4 frag(V i) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); float f = frac(_Time.y * .42 + i.l.x) * 63.99; float2 s = lerp(zelle(i.uv, f), zelle(i.uv, fmod(f + 1, 64)), frac(f)); float h = s.x;
        float3 c = lerp(float3(.45, .035, .002), float3(1, .30, .035), smoothstep(.05, .45, h)); c = lerp(c, float3(1, .72, .30), smoothstep(.4, .95, h));
        float tief = LinearEyeDepth(LoadCameraDepth(i.cs.xy), _ZBufferParams), a = s.y * saturate((tief - i.cs.w) / .3); return float4(c * _Nits * (.12 + h * h) * i.l.y * a * GetCurrentExposureMultiplier(), a * .45);
    }
    ENDHLSL
    SubShader { Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "HDUnlitShader" "Queue" = "Transparent+20" }
        Pass { Name "ForwardOnly" Tags { "LightMode" = "ForwardOnly" } Blend One OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma only_renderers vulkan d3d11 metal
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL } }
}
