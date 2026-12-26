// Leuchtende Streifen auf der Erde: Umrisse, Regionsgrenzen, Seewege, Pfeile. TEXCOORD0.x = Weg in Einheiten, .y = quer 0 bis 1.
// _Muster: 0 = durchgezogen, 1 = wandernde Punkte, 2 = wandernde Pfeilspitzen.
Shader "Meridian/Band"
{
    Properties
    {
        _Farbe("Farbe", Color) = (1,1,1,1) _Nits("Leuchtdichte (Nits)", Float) = 100 _Muster("Muster", Float) = 0 _Tempo("Tempo (Einheiten je Sekunde)", Float) = 0
        _Deckung("Deckt den Untergrund ab", Range(0, 1)) = .55
    }
    HLSLINCLUDE
    #pragma target 4.5
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
    CBUFFER_START(UnityPerMaterial) float4 _Farbe; float _Nits, _Muster, _Tempo, _Deckung; CBUFFER_END
    struct A { float3 p : POSITION; float4 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct V { float4 cs : SV_Position; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
    V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.cs = TransformWorldToHClip(TransformObjectToWorld(i.p)); o.uv = i.uv.xy; return o; }
    float4 frag(V i) : SV_Target
    {
        float quer = abs(i.uv.y * 2 - 1), weg = i.uv.x - _Time.y * _Tempo, a;
        if (_Muster < .5) { float k = 1 - quer; a = smoothstep(0, .55, k) * (.55 + .45 * smoothstep(.45, 1, k)); }
        else if (_Muster < 1.5) { float2 q = float2((frac(weg / .115) - .5) * .115 / .0375, quer); float r = length(q); a = smoothstep(1, .62, r); }
        else { float s = frac(weg / .26 + quer * .32); a = smoothstep(1, .8, quer) * (.42 + .58 * smoothstep(.40, .52, s) * smoothstep(1, .88, s)); }
        a *= _Farbe.a;
        return float4(_Farbe.rgb * a * _Nits * GetCurrentExposureMultiplier(), a * _Deckung);
    }
    ENDHLSL
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "HDUnlitShader" "Queue" = "Transparent+6" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardOnly" Tags { "LightMode" = "ForwardOnly" }
            Blend One OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Off Offset -1, -1 ColorMask RGBA 0 ColorMask 0 1 ColorMask 0 2 ColorMask 0 3
            HLSLPROGRAM
            #pragma only_renderers vulkan d3d11 metal
            #pragma multi_compile_instancing
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
    }
}
