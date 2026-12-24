// Selbstleuchtende Vierecke: Schein um Sterne, Funkeln, Portalwirbel, Wasserfall, Lichtstrahlen, Landering, Teilchen.
// _Farbe ist schon belichtet (1 = weiß im Bild), darum leuchtet es am Tag und in der Nacht gleich stark. Muster: SternKern.hlsl
Shader "Sternensprung/Schein"
{
    Properties
    {
        _Bild("Rauschen", 2D) = "gray" {} [HDR] _Farbe("Farbe", Color) = (1,1,1,1) _Art("0 Schein 1 Funkeln 2 Wirbel 3 Wasser 4 Strahl 5 Ring 6 Schleier", Float) = 0
        _Dreht("0 wie das Netz, 1 zur Kamera, 2 um die Hochachse zur Kamera", Float) = 1 _Deckt("0 addiert, 1 deckt", Range(0, 1)) = 0 _Weich("Weicher Rand am Boden (m)", Float) = .4
        _Licht("Anteil Sonnen- und Himmelslicht", Range(0, 1)) = 0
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
    CBUFFER_START(UnityPerMaterial) float4 _Bild_ST, _Farbe; float _Art, _Dreht, _Deckt, _Weich, _Licht; CBUFFER_END
    #define BILD(u, l) SAMPLE_TEXTURE2D_LOD(_Bild, sampler_Bild, u, l)
    #include "SternKern.hlsl"
    struct A { float3 p : POSITION; float4 farbe : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct V { float4 cs : SV_Position; float3 ws : TEXCOORD0; float3 uv : TEXCOORD1; float4 farbe : COLOR0; UNITY_VERTEX_OUTPUT_STEREO };
    V vert(A i)
    {
        V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        float3 m = TransformObjectToWorld(float3(0, 0, 0)), abs0 = GetAbsolutePositionWS(m); o.ws = TransformObjectToWorld(i.p);
        if (_Dreht > .5)
        {
            float gx = length(TransformObjectToWorldDir(float3(1, 0, 0), false)), gy = length(TransformObjectToWorldDir(float3(0, 1, 0), false));
            float3 r = UNITY_MATRIX_V[0].xyz, u = UNITY_MATRIX_V[1].xyz; if (_Dreht > 1.5) { r = normalize(float3(r.x, 0, r.z)); u = float3(0, 1, 0); }
            o.ws = m + r * i.p.x * gx + u * i.p.y * gy;
        }
        o.cs = TransformWorldToHClip(o.ws); o.uv = float3(i.uv, frac(dot(abs0, float3(.137, .071, .193)))); o.farbe = i.farbe; return o;
    }
    float4 frag(V i) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); float4 k = SternMuster(_Art, i.uv.xy, _Time.y, i.uv.z); float a = k.a * _Farbe.a * i.farbe.a;
        a *= saturate((LinearEyeDepth(LoadCameraDepth(i.cs.xy), _ZBufferParams) - i.cs.w) / max(.01, _Weich)) * saturate((i.cs.w - .15) / .6);
        float3 f = k.rgb * _Farbe.rgb * i.farbe.rgb, v = GetWorldSpaceNormalizeViewDir(i.ws), nf, no;
        if (_Licht > 0)
        {
            float3 l = max(0, EvaluateAmbientProbe(float3(0, 1, 0))); if (_DirectionalLightCount > 0) l += _DirectionalLightDatas[0].color * .22;
            f = lerp(f, k.rgb * _Farbe.rgb * l * GetCurrentExposureMultiplier(), _Licht);
        }
        PositionInputs o = GetPositionInput(i.cs.xy, _ScreenSize.zw, i.cs.z, i.cs.w, i.ws); EvaluateAtmosphericScattering(o, v, nf, no);
        f = f * (1 - no) + nf * _Deckt; return float4(f * a, a * _Deckt);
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
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
    }
}
