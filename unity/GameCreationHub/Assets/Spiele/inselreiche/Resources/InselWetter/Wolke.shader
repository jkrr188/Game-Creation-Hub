// Miniaturwolken aus weichen Ballen. p = Wolkenmitte, a = Ballen (Versatz, Größe), b = Phase, Zelle, Schwelle, Tempo um die Insel
Shader "Inselreiche/Wetter/Wolke"
{
    Properties { _Bild("Bild", 2D) = "black" {} [HDR] _Sonne("Sonne", Color) = (90,80,65,1) [HDR] _Himmel("Himmel", Color) = (30,34,42,1) _Licht("Zum Licht", Vector) = (.5,.7,.4,0) _Menge("Menge", Float) = 1 _Deckung("Deckung", Float) = 1 _Durch("Deckung vor dem Brett", Float) = .08 _Zeit("Zeit", Float) = 0 _Flach("Flach", Float) = 1 [HDR] _Blitz("Blitz", Color) = (0,0,0,0) _BlitzOrt("Blitzort", Vector) = (0,3,0,0) }
    HLSLINCLUDE
    #pragma target 4.5
    #include "Wetter.hlsl"
    TEXTURE2D(_Bild); SAMPLER(sampler_Bild);
    CBUFFER_START(UnityPerMaterial) float4 _Bild_ST, _Sonne, _Himmel, _Licht, _Blitz, _BlitzOrt; float _Menge, _Deckung, _Durch, _Zeit, _Flach; CBUFFER_END
    V vert(A i)
    {
        V o = (V)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        float w = _Zeit * i.b.w, da = smoothstep(i.b.z, i.b.z + .3, _Menge * 1.3); float3 m = i.p, v = i.a.xyz; m.xz = dreh(m.xz, w); v.xz = dreh(v.xz, w);
        m.y += sin(_Time.y * .4 + i.b.z * 30) * .05; v *= .5 + .5 * da; v += .035 * i.a.w * sin(_Time.y * float3(.5, .43, .57) + i.b.x * 40);
        float3 ort = m + v; float g = i.a.w * (.45 + .55 * da), dw = (i.b.x - .5) * 1.1 + .07 * sin(_Time.y * .23 + i.b.x * 50); float2 e = i.e * 2 - 1, d = dreh(e, dw) * g * .5; d.y *= _Flach;
        setze(o, ort + rechts() * d.x + hoch() * d.y); o.uv = (i.e * .985 + .0075 + float2(fmod(i.b.y, 2), floor(i.b.y * .5))) * .5;
        float nah = length(ort - _WorldSpaceCameraPos), k = ueberBrett(ort); o.l = float4(da * _Deckung * lerp(1, _Durch, k) * smoothstep(1.2, 4, nah), g, sin(dw), cos(dw)); float3 gr = SafeNormalize(v + float3(0, .05, 0)); o.m = float4(gr, saturate(v.y * 1.1 + .45)); o.n = float4(ort, 0); return o;
    }
    float4 frag(V i) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); float4 b = SAMPLE_TEXTURE2D(_Bild, sampler_Bild, i.uv); float a = b.a * i.l.x; if (a < .002) discard;
        float3 z = normalize(_WorldSpaceCameraPos - i.ws); float2 q = b.rg * 2 - 1; q = float2(q.x * i.l.w - q.y * i.l.z, q.x * i.l.z + q.y * i.l.w);
        float3 n = SafeNormalize(rechts() * q.x + hoch() * q.y + z * sqrt(saturate(1 - dot(q, q)))); n = normalize(n + i.m.xyz * .75); float3 zl = normalize(_Licht.xyz);
        float auf = saturate(dot(n, zl) * .62 + .38), gegen = pow(saturate(dot(-z, zl)), 5) * (1 - b.a) * 1.4, d2 = dot(i.ws - _BlitzOrt.xyz, i.ws - _BlitzOrt.xyz);
        float3 c = _Sonne.rgb * (auf * auf * (.35 + .65 * b.b) * (.4 + .6 * i.m.w) * 1.25 + gegen) + _Himmel.rgb * (.62 + .38 * n.y) * (.55 + .45 * b.b) + _Blitz.rgb * exp(-d2 * .7) * (.35 + .65 * (1 - b.b));
        a *= weich(i, .12 + i.l.y * .22); return float4(c * a * GetCurrentExposureMultiplier(), a);
    }
    ENDHLSL
    SubShader { Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "HDUnlitShader" "Queue" = "Transparent+40" "IgnoreProjector" = "True" }
        Pass { Name "ForwardOnly" Tags { "LightMode" = "ForwardOnly" } Blend One OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Off ColorMask RGBA 0 ColorMask 0 1 ColorMask 0 2 ColorMask 0 3
            HLSLPROGRAM
            #pragma only_renderers vulkan d3d11 metal
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL } }
}
