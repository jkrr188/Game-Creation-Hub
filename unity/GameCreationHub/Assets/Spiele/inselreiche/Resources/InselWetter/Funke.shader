// Leuchtpunkte. _Art 0 = Glühwürmchen, 1 = Eisglitzern, 2 = Lichtwirbel beim Rufen, 3 = Funken am Einschlag. a = Phase, Zufall, Größe, Tempo
Shader "Inselreiche/Wetter/Funke"
{
    Properties { [HDR] _Farbe("Farbe", Color) = (420,520,90,1) _Art("Art", Float) = 0 _Zeit("Zeit", Float) = 0 _Menge("Menge", Float) = 1 _Fort("Fortschritt", Float) = 0 _Ort("Ort", Vector) = (0,0,0,0) }
    HLSLINCLUDE
    #pragma target 4.5
    #include "Wetter.hlsl"
    CBUFFER_START(UnityPerMaterial) float4 _Farbe, _Ort; float _Art, _Zeit, _Menge, _Fort; CBUFFER_END
    V vert(A i)
    {
        V o = (V)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); float t = _Zeit * i.a.w, h = 0, g = i.a.z; float3 p = i.p; float2 e = i.e * 2 - 1;
        if (_Art < .5) { p += float3(sin(t + i.a.x * 40) + .5 * sin(t * 1.7 + i.a.y * 9), .35 * sin(t * 1.3 + i.a.y * 30), cos(t * .9 + i.a.x * 17) + .5 * sin(t * 1.4 + 3 * i.a.x)) * .22; h = smoothstep(.1, .9, sin(t * 1.9 + i.a.y * 50)) * step(i.a.y, _Menge); }
        else if (_Art < 1.5) { p.y = lerp(.2, 3.0, frac(p.y - t * .02)); p.xz += .15 * sin(t * .5 + i.a.x * 30); h = pow(saturate(sin(t * 2.2 + i.a.x * 60)), 18) * step(i.a.y, _Menge); g *= 1 + h; }
        else if (_Art < 2.5) { float k = saturate(_Fort * 1.5 - i.a.x * .5), w = i.a.y * 6.2832 + k * k * 8; float r = lerp(1.5 + i.a.w, .10 + .3 * i.a.w, smoothstep(0, .75, k)) ; p = _Ort.xyz + float3(cos(w) * r, lerp(.1, 2.7, k * k), sin(w) * r); h = sin(3.14159 * k) * 1.2; }
        else { float k = saturate(_Fort); p = _Ort.xyz + float3(cos(i.a.x * 6.28) * i.a.w, 1.5 * i.a.y + .4, sin(i.a.x * 6.28) * i.a.w) * k * .9 - float3(0, 1.7 * k * k, 0); h = (1 - k) * (1 - k); }
        float d = length(p - _WorldSpaceCameraPos); g = max(g, d * .0016); setze(o, p + (rechts() * e.x + hoch() * e.y) * g); o.uv = e; o.l = float4(h, 0, 0, 0); return o;
    }
    float4 frag(V i) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); float2 q = i.uv; float r2 = dot(q, q), k = exp(-r2 * 26) + .22 * exp(-r2 * 5) * saturate(1 - r2); if (_Art > .5 && _Art < 1.5) k = exp(-r2 * 40) + .6 * (exp(-abs(q.x) * 26) * exp(-abs(q.y) * 4) + exp(-abs(q.y) * 26) * exp(-abs(q.x) * 4)) * saturate(1 - r2);
        return float4(_Farbe.rgb * k * i.l.x * GetCurrentExposureMultiplier(), 0);
    }
    ENDHLSL
    SubShader { Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "HDUnlitShader" "Queue" = "Transparent+50" "IgnoreProjector" = "True" }
        Pass { Name "ForwardOnly" Tags { "LightMode" = "ForwardOnly" } Blend One OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Off ColorMask RGBA 0 ColorMask 0 1 ColorMask 0 2 ColorMask 0 3
            HLSLPROGRAM
            #pragma only_renderers vulkan d3d11 metal
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL } }
}
