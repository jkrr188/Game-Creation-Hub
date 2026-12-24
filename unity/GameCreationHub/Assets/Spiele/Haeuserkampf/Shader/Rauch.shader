// Rauchsäulen und Staub ohne Partikelsystem: jedes Viereck lebt im Shader (steigt, wächst, dreht sich, vergeht).
// UV0 = Ecke, UV1 = Phase, Lebensdauer, Startgröße, Endgröße, UV2 = Steighöhe, Drift X, Drift Z, Dichte
Shader "Haeuserkampf/Rauch"
{
    Properties { _Bild("Bild", 2D) = "white" {} _Farbe("Farbe", Color) = (.16,.145,.13,1) [HDR] _Sonne("Sonne", Color) = (5200,2700,1300,1) [HDR] _Himmel("Himmel", Color) = (900,950,1150,1) }
    HLSLINCLUDE
    #pragma target 4.5
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Lighting/AtmosphericScattering/AtmosphericScattering.hlsl"
    TEXTURE2D(_Bild); SAMPLER(sampler_Bild);
    CBUFFER_START(UnityPerMaterial) float4 _Farbe, _Sonne, _Himmel, _Bild_ST; CBUFFER_END
    struct A { float3 p : POSITION; float2 e : TEXCOORD0; float4 a : TEXCOORD1; float4 b : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct V { float4 cs : SV_Position; float3 ws : TEXCOORD0; float2 uv : TEXCOORD1; float4 l : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
    V vert(A i)
    {
        V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        float t = frac(_Time.y / i.a.y + i.a.x), g = lerp(i.a.z, i.a.w, pow(t, .7));
        float3 m = i.p + float3(i.b.y * t * t, i.b.x * pow(t, .85), i.b.z * t * t); m.xz += float2(sin(t * 7 + i.a.x * 40), cos(t * 6 + i.a.x * 23)) * g * .12;
        float3 c = TransformObjectToWorld(m), r = normalize(float3(UNITY_MATRIX_V[0].x, 0, UNITY_MATRIX_V[0].z)), u = lerp(float3(0,1,0), UNITY_MATRIX_V[1].xyz, .6);
        float w = (i.a.x - .5) * 5 + t * (i.a.x > .5 ? 1.1 : -1.1), s, k; sincos(w, s, k); float2 e = i.e * 2 - 1; float2 d = float2(e.x * k - e.y * s, e.x * s + e.y * k) * g * .5;
        o.ws = c + r * d.x + u * d.y; o.cs = TransformWorldToHClip(o.ws); o.uv = i.e; o.l = float4(t, i.b.w * smoothstep(0, .08, t) * smoothstep(1, .45, t), g, i.a.x); return o;
    }
    float4 zelle(float2 uv, float f) { f = floor(f); float2 z = float2(fmod(f, 8), 7 - floor(f / 8)); return SAMPLE_TEXTURE2D(_Bild, sampler_Bild, (clamp(uv, .01, .99) + z) / 8); }
    float4 frag(V i) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
        float f = frac(i.l.x + i.l.w) * 62.99; float4 s = lerp(zelle(i.uv, f), zelle(i.uv, f + 1 > 62.99 ? 0 : f + 1), frac(f));
        PositionInputs pi = GetPositionInput(i.cs.xy, _ScreenSize.zw, i.cs.z, i.cs.w, i.ws); float3 v = GetWorldSpaceNormalizeViewDir(i.ws);
        float tief = LinearEyeDepth(LoadCameraDepth(i.cs.xy), _ZBufferParams), a = s.a * i.l.y * saturate((tief - i.cs.w) / (i.l.z * .35)) * saturate((i.cs.w - .4) / 1.5);
        float gegen = saturate(dot(-v, normalize(float3(.22, .27, .97)))); // Blick zur Sonne: Ränder glühen
        float3 c = _Farbe.rgb * (_Sonne.rgb * (s.g * s.g * (.25 + 2.2 * pow(gegen, 6)) + s.r * .35) + _Himmel.rgb * (.45 + .75 * s.r)) * (.75 + .5 * s.b);
        c *= GetCurrentExposureMultiplier(); float3 nf, no; EvaluateAtmosphericScattering(pi, v, nf, no); c = c * (1 - no) + nf; return float4(c * a, a);
    }
    ENDHLSL
    SubShader { Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "HDUnlitShader" "Queue" = "Transparent+10" }
        Pass { Name "ForwardOnly" Tags { "LightMode" = "ForwardOnly" } Blend One OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma only_renderers vulkan d3d11 metal
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL } }
}
