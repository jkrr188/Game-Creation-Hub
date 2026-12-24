// Legt sich auf alles innerhalb des Messingrings: wandernde Wolkenschatten, Raureif, Nässe, Blitzlicht. Ort kommt aus der Tiefe.
Shader "Inselreiche/Wetter/Schleier"
{
    Properties { _Bild("Rauschen", 2D) = "gray" {} _Zeit("Zeit", Float) = 0 _Rand("Rand", Float) = 7.5 _Schatten("Wolkenschatten", Float) = 0 _Frost("Reif", Float) = 0 _Nass("Nässe", Float) = 0 [HDR] _Reif("Reiffarbe", Color) = (62,72,86,1) [HDR] _Blitz("Blitz", Color) = (0,0,0,0) _BlitzOrt("Blitzort", Vector) = (0,0,0,0) }
    HLSLINCLUDE
    #pragma target 4.5
    #include "Wetter.hlsl"
    TEXTURE2D(_Bild); SAMPLER(sampler_Bild);
    CBUFFER_START(UnityPerMaterial) float4 _Bild_ST, _Reif, _Blitz, _BlitzOrt; float _Zeit, _Rand, _Schatten, _Frost, _Nass; CBUFFER_END
    V vert(A i) { V o = (V)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); setze(o, i.p); return o; }
    float4 frag(V i) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); float tief = LoadCameraDepth(i.cs.xy); PositionInputs q = GetPositionInput(i.cs.xy, _ScreenSize.zw, tief, UNITY_MATRIX_I_VP, UNITY_MATRIX_V); float3 rel = q.positionWS, p = GetAbsolutePositionWS(rel);
        float3 n = normalize(cross(ddy(rel), ddx(rel))); if (dot(n, rel) > 0) n = -n;
        float r = length(p.xz), da = smoothstep(_Rand, _Rand - .15, r) * step(p.y, 3.5) * step(-.6, p.y); if (da <= 0) discard;
        float4 g = SAMPLE_TEXTURE2D_LOD(_Bild, sampler_Bild, p.xz * .058 + _Zeit * float2(.012, .007), 0), h = SAMPLE_TEXTURE2D_LOD(_Bild, sampler_Bild, p.xz * .31, 0);
        float dunkel = _Schatten * smoothstep(.50, .66, g.r) + _Nass * (.6 + .4 * h.g); float reif = _Frost * smoothstep(.45, .85, n.y) * smoothstep(.30, .62, h.r * .5 + h.b * .35 + saturate(p.y - .1) * .30) * smoothstep(.06, .13, p.y);
        float2 k = floor(p.xz * 42); float z = zufall(k), funkeln = step(.985, z) * pow(saturate(sin(_Zeit * (1.5 + z * 40 % 2) + z * 900)), 12) * reif; // einzelne Kristalle blinken
        float a = saturate(dunkel) * (1 - reif), a2 = saturate(reif); float3 c = _Reif.rgb * a2 * (.75 + .25 * h.g) + funkeln * 420 + _Blitz.rgb * exp(-dot(p - _BlitzOrt.xyz, p - _BlitzOrt.xyz) * .06) * (.35 + .65 * saturate(n.y));
        return float4(c * da * GetCurrentExposureMultiplier(), saturate(a + a2) * da);
    }
    ENDHLSL
    SubShader { Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "HDUnlitShader" "Queue" = "Transparent+5" "IgnoreProjector" = "True" }
        Pass { Name "ForwardOnly" Tags { "LightMode" = "ForwardOnly" } Blend One OneMinusSrcAlpha ZWrite Off ZTest Always Cull Front ColorMask RGBA 0 ColorMask 0 1 ColorMask 0 2 ColorMask 0 3
            HLSLPROGRAM
            #pragma only_renderers vulkan d3d11 metal
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL } }
}
