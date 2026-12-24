// Glühende Teilchen: Feuerball (Bildfolge staub.png: B = Dicke, A = Deckung), Funken und Leuchtspuren (_Punkt = 1).
// Ströme wie Basis/Staub: Position, Color, UV, UV2, AnimBlend, SizeX. Farbe: r = Hitze, g = Ruß (deckt ab), a = Deckung
Shader "Basis/Glut"
{
    Properties { _Bild("Bild", 2D) = "white" {} _Nits("Nits", Float) = 30000 _Punkt("1 = Strich statt Bild", Float) = 0 _Weich("Weicher Rand in Metern", Float) = .3 }
    HLSLINCLUDE
    #pragma target 4.5
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
    TEXTURE2D(_Bild); SAMPLER(sampler_Bild);
    CBUFFER_START(UnityPerMaterial) float4 _Bild_ST; float _Nits, _Punkt, _Weich; CBUFFER_END
    struct A { float3 p : POSITION; float4 farbe : COLOR; float4 uv : TEXCOORD0; float2 mehr : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct V { float4 cs : SV_Position; float4 uv : TEXCOORD0; float4 farbe : TEXCOORD1; float misch : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
    V vert(A i)
    {
        V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        o.cs = TransformWorldToHClip(TransformObjectToWorld(i.p)); o.uv = i.uv; o.farbe = i.farbe; o.misch = i.mehr.x; return o;
    }
    // Hitze 0…1 zu Farbe: dunkles Rot, Orange, gelbliches Weiß
    float3 Heiss(float h)
    {
        float3 c = lerp(float3(.32, .02, .001), float3(1, .26, .03), smoothstep(.05, .5, h));
        return lerp(c, float3(1, .78, .42), smoothstep(.45, 1, h));
    }
    float4 frag(V i) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
        if (_Punkt > .5)
        {
            float2 e = i.uv.xy * 2 - 1; float a = saturate(1 - abs(e.x)) * saturate((1 - abs(e.y)) * 4) * i.farbe.a;
            return float4(Heiss(i.farbe.r) * _Nits * a * min(GetCurrentExposureMultiplier(), .0016) /* nachts nicht das ganze Bild ausbrennen */, 0);
        }
        float4 b = lerp(SAMPLE_TEXTURE2D(_Bild, sampler_Bild, i.uv.xy), SAMPLE_TEXTURE2D(_Bild, sampler_Bild, i.uv.zw), i.misch);
        float tief = LinearEyeDepth(LoadCameraDepth(i.cs.xy), _ZBufferParams), a = b.a * i.farbe.a * saturate((tief - i.cs.w) / _Weich);
        float h = saturate(i.farbe.r * (.55 + b.b * .9) - (1 - i.farbe.r) * .5);
        return float4(Heiss(h) * _Nits * h * h * a * min(GetCurrentExposureMultiplier(), .0016) /* nachts nicht das ganze Bild ausbrennen */, saturate(a * i.farbe.g));
    }
    ENDHLSL
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "HDUnlitShader" "Queue" = "Transparent+20" "IgnoreProjector" = "True" }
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
