// Regen und Schnee nur über der Insel, jeder Tropfen lebt im Shader. p = Ort im Einheitskreis (y = Schwelle), a = Phase, Tempo, Größe, Zufall
Shader "Inselreiche/Wetter/Fall"
{
    Properties { [HDR] _Farbe("Farbe", Color) = (60,70,85,1) _Zeit("Zeit", Float) = 0 _Menge("Menge", Float) = 1 _Radius("Radius", Float) = 6.6 _Hoehe("Höhe", Float) = 3.2 _Tempo("Tempo", Float) = 5 _Breite("Breite", Float) = .008 _Laenge("Länge, 0 = Flocke", Float) = .3 _Deckung("Deckung", Float) = .4 _Wind("Schräge", Vector) = (0,0,0,0) _Taumel("Taumeln", Float) = 0 }
    HLSLINCLUDE
    #pragma target 4.5
    #include "Wetter.hlsl"
    CBUFFER_START(UnityPerMaterial) float4 _Farbe, _Wind; float _Zeit, _Menge, _Radius, _Hoehe, _Tempo, _Breite, _Laenge, _Deckung, _Taumel; CBUFFER_END
    V vert(A i)
    {
        V o = (V)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        float t = frac(_Zeit * _Tempo * i.a.y / _Hoehe + i.a.x), y = _Hoehe * (1 - t); float3 ort = float3(i.p.x * _Radius, y, i.p.z * _Radius) + float3(_Wind.x, 0, _Wind.z) * _Hoehe * (t - .8);
        float s = _Zeit * (1.1 + i.a.w) + i.a.w * 60; ort.xz += _Taumel * float2(sin(s) + .4 * sin(s * 2.3), cos(s * .83) + .4 * sin(s * 1.9));
        float3 z = ort - _WorldSpaceCameraPos; float d = length(z), px = d * .00075, b = max(_Breite * i.a.z, px), a = step(i.p.y, _Menge) * smoothstep(0, .1, t) * smoothstep(1, .95, t) * smoothstep(1, 3, d) * saturate(_Breite * i.a.z / px) * smoothstep(_Radius + .5, _Radius - .5, length(ort.xz)); float2 e = i.e * 2 - 1;
        if (_Laenge > 0) { float3 f = normalize(float3(_Wind.x, -1, _Wind.z)); ort += f * e.y * _Laenge * .5 * i.a.z + normalize(cross(f, z)) * e.x * b; } else ort += (rechts() * e.x + hoch() * e.y) * b;
        setze(o, ort); o.uv = e; o.l = float4(a * _Deckung * (.6 + .4 * i.a.w), 0, 0, 0); return o;
    }
    float4 frag(V i) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); float2 q = i.uv; float a = _Laenge > 0 ? (1 - q.x * q.x) * smoothstep(-1, .1, -q.y) * smoothstep(1, .8, -q.y) : pow(saturate(1 - dot(q, q)), 1.4);
        a *= i.l.x; return float4(_Farbe.rgb * a * GetCurrentExposureMultiplier(), a * .8);
    }
    ENDHLSL
    SubShader { Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "HDUnlitShader" "Queue" = "Transparent+45" "IgnoreProjector" = "True" }
        Pass { Name "ForwardOnly" Tags { "LightMode" = "ForwardOnly" } Blend One OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Off ColorMask RGBA 0 ColorMask 0 1 ColorMask 0 2 ColorMask 0 3
            HLSLPROGRAM
            #pragma only_renderers vulkan d3d11 metal
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL } }
}
