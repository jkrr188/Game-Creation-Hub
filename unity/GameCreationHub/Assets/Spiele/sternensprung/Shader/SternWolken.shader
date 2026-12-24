// Wolken: Durchgang 0 mit _Meer = 1 zeichnet das Wolkenmeer (Sehstrahl durch ein Höhenbild, SternKern.hlsl), mit _Meer = 0 gemalte Wolkenballen
// (Vierecke, die zur Kamera schauen; UV1 = Ecke in Metern, Bild: RG = Wölbung, B = Dicke, A = Deckung wie Basis/Staub).
// Sonne, Himmelslicht und Belichtung kommen aus HDRP
Shader "Sternensprung/Wolken"
{
    Properties
    {
        _Bild("Rauschen oder Wolkenbild", 2D) = "gray" {} _Meer("1 = Wolkenmeer", Float) = 0 [HDR] _Farbe("Farbe", Color) = (1,1,1,1) [HDR] _Schatten("Farbe in der Tiefe", Color) = (.5,.5,.6,1)
        _Dick("Dicke (m)", Float) = 16 _Weit("Sicht (m)", Float) = 1100 _Weich("Weicher Rand (m)", Float) = 3 _Glut("Gegenlicht", Range(0, 3)) = 1
    }
    HLSLINCLUDE
    #pragma target 4.5
    #define DIRECTIONAL_SHADOW_LOW
    #define PUNCTUAL_SHADOW_LOW
    #define AREA_SHADOW_MEDIUM
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Lighting/LightLoop/HDShadow.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Lighting/AtmosphericScattering/AtmosphericScattering.hlsl"
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/AmbientProbe.hlsl"
    TEXTURE2D(_Bild); SAMPLER(sampler_Bild);
    CBUFFER_START(UnityPerMaterial) float4 _Bild_ST, _Farbe, _Schatten; float _Meer, _Dick, _Weit, _Weich, _Glut; CBUFFER_END
    #define BILD(u, l) SAMPLE_TEXTURE2D_LOD(_Bild, sampler_Bild, u, l)
    #include "SternKern.hlsl"
    struct A { float3 p : POSITION; float4 farbe : COLOR; float2 uv : TEXCOORD0; float2 ecke : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct V { float4 cs : SV_Position; float3 ws : TEXCOORD0; float2 uv : TEXCOORD1; float4 farbe : COLOR0; float hoch : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
    V vert(A i)
    {
        V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.ws = TransformObjectToWorld(i.p);
        if (_Meer < .5) o.ws += UNITY_MATRIX_V[0].xyz * i.ecke.x + UNITY_MATRIX_V[1].xyz * i.ecke.y;
        o.cs = TransformWorldToHClip(o.ws); o.uv = i.uv; o.farbe = i.farbe; o.hoch = GetAbsolutePositionWS(TransformObjectToWorld(float3(0, 0, 0))).y; return o;
    }
    float4 frag(V i) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); float3 v = GetWorldSpaceNormalizeViewDir(i.ws), zur = float3(0, 1, 0), sonne = 0, nf, no; float belichtet = GetCurrentExposureMultiplier();
        if (_DirectionalLightCount > 0) { zur = -_DirectionalLightDatas[0].forward; sonne = _DirectionalLightDatas[0].color * belichtet; }
        float tief = LinearEyeDepth(LoadCameraDepth(i.cs.xy), _ZBufferParams); PositionInputs o = GetPositionInput(i.cs.xy, _ScreenSize.zw, i.cs.z, i.cs.w, i.ws);
        if (_Meer > .5)
        {
            float3 kam = GetAbsolutePositionWS(GetCurrentViewPosition()); kam.y -= i.hoch;
            float3 oben = max(0, EvaluateAmbientProbe(float3(0, 1, 0))) * belichtet; float w = InterleavedGradientNoise(i.cs.xy, (int)_TaaFrameInfo.z);
            float4 c = Wolkenmeer(kam, -v, _Dick, _Time.y, w, _Weit, zur, sonne * .30 * _Farbe.rgb, oben * _Farbe.rgb, oben * _Schatten.rgb);
            c *= saturate((tief - i.cs.w) / _Weich); return c;
        }
        float4 b = SAMPLE_TEXTURE2D(_Bild, sampler_Bild, i.uv); float2 q = b.rg * 2 - 1;
        float3 n = normalize(UNITY_MATRIX_V[0].xyz * q.x + UNITY_MATRIX_V[1].xyz * q.y + v * sqrt(saturate(1 - dot(q, q))));
        float a = b.a * i.farbe.a * saturate((tief - i.cs.w) / _Weich) * saturate((i.cs.w - 2) / 10), c0 = dot(-v, zur), p = min(.64 / pow(max(1.36 - 1.2 * c0, .01), 1.5), 5);
        float3 f = max(0, EvaluateAmbientProbe(n)) * belichtet * lerp(_Schatten.rgb, 1, smoothstep(-.7, .5, n.y)) * 1.15 + sonne * (.10 + pow(saturate(dot(n, zur) * .66 + .34), 1.3) * .54 + p * _Glut * .08 * exp(-2 * b.b));
        f *= _Farbe.rgb; EvaluateAtmosphericScattering(o, v, nf, no); f = f * (1 - no) + nf; return float4(f * a, a);
    }
    ENDHLSL
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "HDUnlitShader" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardOnly" Tags { "LightMode" = "ForwardOnly" }
            Blend One OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Off ColorMask RGBA 0 ColorMask 0 1 ColorMask 0 2 ColorMask 0 3
            HLSLPROGRAM
            #pragma only_renderers vulkan d3d11 metal
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
    }
}
