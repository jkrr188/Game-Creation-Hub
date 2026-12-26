// Wirbelsturm von oben: eine Scheibe mit Spiralarmen, Auge in der Mitte und fernem Wetterleuchten. TEXCOORD0.xy = Ort auf der Scheibe.
Shader "Meridian/Wirbel"
{
    Properties { _Kraft("Stärke", Range(0, 1)) = 1 _Nits("Helligkeit der Wolken (Nits)", Float) = 62 _Dreh("Drehung (Bogenmaß je Sekunde)", Float) = .55 }
    HLSLINCLUDE
    #pragma target 4.5
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
    CBUFFER_START(UnityPerMaterial) float _Kraft, _Nits, _Dreh; CBUFFER_END
    struct A { float3 p : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct V { float4 cs : SV_Position; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
    V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.cs = TransformWorldToHClip(TransformObjectToWorld(i.p)); o.uv = i.uv; return o; }
    float wuerfel(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
    float rausch(float2 p) { float2 g = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(wuerfel(g), wuerfel(g + float2(1, 0)), f.x), lerp(wuerfel(g + float2(0, 1)), wuerfel(g + 1), f.x), f.y); }
    float wolke(float2 p) { return rausch(p) * .5 + rausch(p * 2.1 + 7) * .27 + rausch(p * 4.3 + 19) * .15 + rausch(p * 8.7 + 41) * .08; }
    float dichte(float2 e, float r)
    {
        float w = atan2(e.y, e.x) - _Time.y * _Dreh + 5.2 * log(r + .06); // logarithmische Spirale, drehend
        float2 q = float2(cos(w), sin(w)) * r;
        float arm = .5 + .5 * cos(w * 2), n = wolke(q * 5.5 + 3);
        float d = saturate((arm * .75 + n * .95 - .62) * 1.7);
        d = max(d, smoothstep(.34, .16, r) * (.55 + .6 * n)); // dichter Kern
        return d * smoothstep(.035, .10, r) * smoothstep(1, .55, r + (n - .5) * .35);
    }
    float4 frag(V i) : SV_Target
    {
        float2 e = i.uv * 2 - 1; float r = length(e), d = dichte(e, r), s = dichte(e + float2(-.05, .06), length(e + float2(-.05, .06)));
        float hell = .62 + .75 * saturate(d - s + .25); // Licht von links oben
        float t = _Time.y * 1.7, takt = floor(t), blitz = step(.62, wuerfel(float2(takt, 3))) * exp(-frac(t) * 9) * exp(-dot(e - (float2(wuerfel(takt.xx), wuerfel(float2(takt, 9))) - .5), e - (float2(wuerfel(takt.xx), wuerfel(float2(takt, 9))) - .5)) * 9);
        float a = d * .93 * _Kraft;
        float3 c = lerp(float3(.50, .58, .70), float3(1, .99, .97), saturate(hell)) * hell * _Nits + float3(.7, .82, 1) * blitz * 420;
        return float4(c * a * GetCurrentExposureMultiplier(), a);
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
            #pragma multi_compile_instancing
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
    }
}
