// Kleine Ringe auf dem Wasser. a = Phase, Dauer, Größe, Zufall
Shader "Inselreiche/Wetter/Ringe"
{
    Properties { [HDR] _Farbe("Farbe", Color) = (55,65,75,1) _Zeit("Zeit", Float) = 0 _Menge("Menge", Float) = 1 _Radius("Radius", Float) = 7.3 _Y("Höhe", Float) = .045 }
    HLSLINCLUDE
    #pragma target 4.5
    #include "Wetter.hlsl"
    CBUFFER_START(UnityPerMaterial) float4 _Farbe; float _Zeit, _Menge, _Radius, _Y; CBUFFER_END
    V vert(A i)
    {
        V o = (V)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); float t = _Zeit / i.a.y + i.a.x, z = fmod(floor(t), 511), f = frac(t); float r = _Radius * sqrt(zufall(float2(z, i.a.w * 917))), w = 6.2832 * zufall(float2(i.a.w * 613, z + 7)); float2 e = i.e * 2 - 1;
        setze(o, float3(r * cos(w), _Y, r * sin(w)) + float3(e.x, 0, e.y) * i.a.z * (.15 + .85 * f)); o.uv = e; o.l = float4(step(i.p.y, _Menge) * (1 - f) * (1 - f), f, 0, 0); return o;
    }
    float4 frag(V i) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); float r = length(i.uv), b = max(fwidth(r) * 1.2, .09), a = exp(-pow((r - .82) / b, 2)) + .5 * exp(-pow((r - .45) / b, 2)); a = saturate(a) * i.l.x * step(r, 1) * .75; return float4(_Farbe.rgb * a * GetCurrentExposureMultiplier(), a * .35);
    }
    ENDHLSL
    SubShader { Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "HDUnlitShader" "Queue" = "Transparent+6" "IgnoreProjector" = "True" }
        Pass { Name "ForwardOnly" Tags { "LightMode" = "ForwardOnly" } Blend One OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Off ColorMask RGBA 0 ColorMask 0 1 ColorMask 0 2 ColorMask 0 3
            HLSLPROGRAM
            #pragma only_renderers vulkan d3d11 metal
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL } }
}
