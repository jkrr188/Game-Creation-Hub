// Leuchtpunkte, Lichtringe, Feuer und Rauch ohne Bild. TEXCOORD0.xy = Ecke, .zw = Zufall je Teilchen (nur für Rauch, sonst 0), COLOR = Farbe und Deckkraft.
// _Fleck = 1: deckender Farbfleck statt Licht (Splitter, mit Schwarz ein weicher Schatten).
// Bänder und Ringe setzen u = 0,5 und lassen v quer laufen, dann ergibt derselbe weiche Punkt einen weichen Streifen.
Shader "Meridian/Funken"
{
    Properties
    {
        _Farbe("Farbe", Color) = (1,1,1,1) _Nits("Leuchtdichte (Nits)", Float) = 600 _Weich("Weicher Rand vor Flächen (Einheiten)", Float) = .08
        _Rauch("0 = Lichtpunkt, 1 = Rauchklumpen", Range(0, 1)) = 0 _Kern("Kern", Range(0, 1)) = .5 _Zacken("Flammenzungen", Range(0, 1)) = 0
        _Fleck("1 = deckender Fleck statt Licht", Range(0, 1)) = 0
    }
    HLSLINCLUDE
    #pragma target 4.5
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
    CBUFFER_START(UnityPerMaterial) float4 _Farbe; float _Nits, _Weich, _Rauch, _Kern, _Zacken, _Fleck; CBUFFER_END
    struct A { float3 p : POSITION; float4 farbe : COLOR; float4 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct V { float4 cs : SV_Position; float4 farbe : COLOR; float4 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
    V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.cs = TransformWorldToHClip(TransformObjectToWorld(i.p)); o.farbe = i.farbe * _Farbe; o.uv = i.uv; return o; }
    float wuerfel(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
    float rausch(float2 p) { float2 g = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(wuerfel(g), wuerfel(g + float2(1, 0)), f.x), lerp(wuerfel(g + float2(0, 1)), wuerfel(g + 1), f.x), f.y); }
    float wolke(float2 p) { return rausch(p) * .5 + rausch(p * 2.1 + 7) * .27 + rausch(p * 4.3 + 19) * .15 + rausch(p * 8.7 + 41) * .08; }
    float4 frag(V i) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); float2 e = i.uv.xy * 2 - 1; float saum = smoothstep(0, .3, saturate(1 - dot(e, e)));
        float2 z = frac(i.uv.zw) * 37; // Flammen: Der Punkt wird von aufsteigendem Rauschen verzogen, dadurch entstehen Zungen statt Bälle
        if (_Zacken > 0) { float2 q = e * 1.9 + z + float2(0, -_Time.y * 2.6); e += (float2(rausch(q), rausch(q + 23)) - .5 + (float2(rausch(q * 2.3), rausch(q * 2.3 + 11)) - .5) * .5) * 1.25 * _Zacken; }
        float r2 = dot(e, e), rund = saturate(1 - r2) * lerp(1, saum, _Zacken);
        float tief = LinearEyeDepth(LoadCameraDepth(i.cs.xy), _ZBufferParams), weich = saturate((tief - i.cs.w) / max(_Weich, .001));
        float punkt = rund * rund * (.35 + _Kern * 3 * rund * rund * rund * rund), belichtung = GetCurrentExposureMultiplier();
        float w = wolke(e * 1.7 + z + float2(0, -_Time.y * .15)), o = wolke(e * 1.7 + z + float2(.22, .3)); // o: Dichte Richtung Licht, gibt dem Klumpen Form
        float dicht = saturate((w - .28 + rund * .55 - r2 * .35) * 1.9) * smoothstep(0, .35, rund), a = lerp(0, dicht * i.farbe.a, _Rauch) * weich;
        punkt *= lerp(1, saturate((w - .32 + rund * .5 - r2 * .25) * 2.6), _Zacken);
        float3 klumpen = i.farbe.rgb * (.55 + 1.5 * saturate(w - o + .3)), licht = i.farbe.rgb * punkt + saturate(punkt - 1.1) * .3;
        float4 bild = float4(lerp(licht * i.farbe.a * weich, klumpen * a, _Rauch) * _Nits * belichtung, a);
        float fleck = smoothstep(0, lerp(1, .2, _Kern), rund) * saturate(i.farbe.a) * weich;
        return lerp(bild, float4(i.farbe.rgb * fleck * _Nits * belichtung, fleck), _Fleck);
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
            #pragma multi_compile_instancing
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
    }
}
