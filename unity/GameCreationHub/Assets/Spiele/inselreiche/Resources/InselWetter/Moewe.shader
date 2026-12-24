// Kreisende Möwen mit Flügelschlag. p = Punkt am Vogel (x = Spannweite), a = Bahn (Radius, Höhe, Phase, Tempo), b = Mitte x, z, Helligkeit, Schlag
Shader "Inselreiche/Wetter/Moewe"
{
    Properties { [HDR] _Farbe("Licht", Color) = (92,86,76,1) _Zeit("Zeit", Float) = 0 _Menge("Menge", Float) = 1 }
    HLSLINCLUDE
    #pragma target 4.5
    #include "Wetter.hlsl"
    CBUFFER_START(UnityPerMaterial) float4 _Farbe; float _Zeit, _Menge; CBUFFER_END
    V vert(A i)
    {
        V o = (V)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); float w = _Zeit * i.a.w + i.a.z * 6.2832, x = abs(i.p.x), gleit = smoothstep(-.2, .6, sin(_Zeit * .5 + i.b.w * 40)), s = sin(_Zeit * 9 + i.b.w * 30) * gleit; float3 p = i.p * _Menge; p.y += _Menge * (x * (.22 + .55 * s) - x * x * 1.6 * (.6 - .5 * s)); p.xy = dreh(p.xy, .32 * sign(i.a.w));
        float3 vor = float3(-sin(w), 0, cos(w)) * sign(i.a.w), re = float3(vor.z, 0, -vor.x); float3 ort = float3(i.b.x + cos(w) * i.a.x, i.a.y + .15 * sin(w * 2 + i.b.w * 9), i.b.y + sin(w) * i.a.x) + re * p.x + float3(0, p.y, 0) + vor * p.z; setze(o, ort); o.l = float4(i.b.z * (.75 + .25 * s), 0, 0, 0); return o;
    }
    float4 frag(V i) : SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); clip(_Menge - .02); return float4(_Farbe.rgb * i.l.x * GetCurrentExposureMultiplier(), 1); }
    ENDHLSL
    SubShader { Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "HDUnlitShader" "Queue" = "Transparent+42" "IgnoreProjector" = "True" }
        Pass { Name "ForwardOnly" Tags { "LightMode" = "ForwardOnly" } Blend One OneMinusSrcAlpha ZWrite On ZTest LEqual Cull Off ColorMask RGBA 0 ColorMask 0 1 ColorMask 0 2 ColorMask 0 3
            HLSLPROGRAM
            #pragma only_renderers vulkan d3d11 metal
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL } }
}
