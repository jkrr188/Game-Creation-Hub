// Niedrige Schwaden: flache Lagen übereinander, die das Land umfließen und an Bergen weich auslaufen. a.x = Höhe, a.y = Drehtempo, a.z = Zufall
Shader "Inselreiche/Wetter/Nebel"
{
    Properties { _Bild("Rauschen", 2D) = "gray" {} [HDR] _Sonne("Sonne", Color) = (80,66,52,1) [HDR] _Himmel("Himmel", Color) = (30,34,40,1) _Licht("Zum Licht", Vector) = (.5,.3,.4,0) _Zeit("Zeit", Float) = 0 _Menge("Menge", Float) = 1 _Rand("Rand", Float) = 7.45 _Mitte("Deckung in der Mitte", Float) = .42 }
    HLSLINCLUDE
    #pragma target 4.5
    #include "Wetter.hlsl"
    TEXTURE2D(_Bild); SAMPLER(sampler_Bild);
    CBUFFER_START(UnityPerMaterial) float4 _Bild_ST, _Sonne, _Himmel, _Licht; float _Zeit, _Menge, _Rand, _Mitte; CBUFFER_END
    V vert(A i) { V o = (V)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); setze(o, float3(i.p.x * _Rand, i.a.x, i.p.z * _Rand)); o.l = i.a; return o; }
    float dichte(float2 p, float4 l, out float fein)
    {
        float2 q = dreh(p, _Zeit * l.y) * .085 + l.z, w = SAMPLE_TEXTURE2D(_Bild, sampler_Bild, q * .7 + _Zeit * float2(.0031, -.0023)).rg - .5; float4 s = SAMPLE_TEXTURE2D(_Bild, sampler_Bild, q + w * .16 + _Zeit * float2(-.002, .0035)); fein = s.b;
        return smoothstep(.40, .78, s.r * .72 + s.g * .20 + s.b * .10);
    }
    float4 frag(V i) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); float2 p = i.ws.xz; float r = length(p), rand = smoothstep(_Rand, _Rand - 1.1, r); if (rand <= 0) discard; float f, g; float3 zl = normalize(_Licht.xyz); float d = dichte(p, i.l, f), d2 = dichte(p + zl.xz * .45, i.l, g);
        float a = d * rand * lerp(_Mitte, 1, smoothstep(2.2, 6.2, r)) * weich(i, .20) * (.42 - .22 * i.l.x) * _Menge; float hell = saturate(.55 + (d - d2) * 1.3); // Seite zum Licht heller
        float3 z = normalize(_WorldSpaceCameraPos - i.ws); float3 c = _Sonne.rgb * (hell * (.7 + .3 * f) + .9 * pow(saturate(dot(-z, zl)), 4)) + _Himmel.rgb * (.7 + .3 * f); return float4(c * a * GetCurrentExposureMultiplier(), a);
    }
    ENDHLSL
    SubShader { Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "HDUnlitShader" "Queue" = "Transparent+12" "IgnoreProjector" = "True" }
        Pass { Name "ForwardOnly" Tags { "LightMode" = "ForwardOnly" } Blend One OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Off ColorMask RGBA 0 ColorMask 0 1 ColorMask 0 2 ColorMask 0 3
            HLSLPROGRAM
            #pragma only_renderers vulkan d3d11 metal
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL } }
}
