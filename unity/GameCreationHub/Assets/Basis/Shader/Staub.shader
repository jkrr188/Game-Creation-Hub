// Beleuchteter Staub für Partikelsysteme in HDRP: leuchtet im Gegenlicht, liegt im Schatten der Bäume, läuft weich in Boden und Motorrad aus.
// Sonne, Schatten, Himmelslicht und Nebel kommen aus HDRP, es gibt keine eigenen Lichtwerte.
// Bild (unity/werkzeuge/staub/textur.py): RG = Wölbung, B = Dicke, A = Deckung. Ströme des Renderers, genau so: Position, Color, UV, UV2, AnimBlend, SizeX
Shader "Basis/Staub"
{
    Properties
    {
        _Bild("Bild", 2D) = "black" {} _Farbe("Farbe", Color) = (.63,.54,.44,1) _Dichte("Dichte", Range(0, 1)) = .5
        _Weich("Weicher Rand (Anteil der Größe)", Range(.01, 1)) = .3 _Nah("Ausblenden vor der Kamera (m)", Range(.05, 4)) = 1.4
        _Glut("Gegenlicht", Range(0, 2)) = 1 _Punkt("1 = runder Punkt statt Bild", Float) = 0
        _Ton("1 = Farbe des Teilchens zählt mit", Float) = 0 _Fern("1 = Punkte vor Himmel und Ferne ausblenden", Float) = 0
    }
    HLSLINCLUDE
    #pragma target 4.5
    #define DIRECTIONAL_SHADOW_LOW // Schatten wird nur an den Ecken der Vierecke geholt
    #define PUNCTUAL_SHADOW_LOW
    #define AREA_SHADOW_MEDIUM
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Lighting/LightLoop/HDShadow.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Lighting/AtmosphericScattering/AtmosphericScattering.hlsl"
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/AmbientProbe.hlsl"
    TEXTURE2D(_Bild); SAMPLER(sampler_Bild);
    CBUFFER_START(UnityPerMaterial) float4 _Bild_ST, _Farbe; float _Dichte, _Weich, _Nah, _Glut, _Punkt, _Ton, _Fern; CBUFFER_END
    struct A { float3 p : POSITION; float4 farbe : COLOR; float4 uv : TEXCOORD0; float2 mehr : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct V { float4 cs : SV_Position; float3 ws : TEXCOORD0; float4 uv : TEXCOORD1; float4 l : TEXCOORD2; float3 ton : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO }; // l: Bildwechsel, Deckung, weicher Rand in Metern, Sonne (0 = Schatten)
    V vert(A i)
    {
        V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        o.ws = TransformObjectToWorld(i.p); o.cs = TransformWorldToHClip(o.ws); o.uv = i.uv; o.ton = lerp(1, i.farbe.rgb, _Ton); float sonne = 1;
        if (_DirectionalShadowIndex >= 0)
        {
            DirectionalLightData d = _DirectionalLightDatas[_DirectionalShadowIndex];
            if (d.shadowIndex >= 0) { HDShadowContext s = InitShadowContext(); sonne = GetDirectionalShadowAttenuation(s, float2(0, 0), o.ws, -d.forward, d.shadowIndex, -d.forward); }
        }
        o.l = float4(i.mehr.x, i.farbe.a * _Dichte * saturate((o.cs.w - .3) / _Nah), clamp(i.mehr.y * _Weich, .02, 1.5), sonne); return o;
    }
    float4 frag(V i) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); float3 v = GetWorldSpaceNormalizeViewDir(i.ws), n = v; float dick = 0, a;
        if (_Punkt > .5) { float2 e = i.uv.xy * 2 - 1; a = saturate(1 - dot(e, e)); a *= a * (1 - _Fern * smoothstep(30, 90, LinearEyeDepth(LoadCameraDepth(i.cs.xy), _ZBufferParams))); } // vor Himmel und Ferne sähe jeder Punkt wie ein Fleck auf der Linse aus
        else
        {
            float4 b = lerp(SAMPLE_TEXTURE2D(_Bild, sampler_Bild, i.uv.xy), SAMPLE_TEXTURE2D(_Bild, sampler_Bild, i.uv.zw), i.l.x); a = b.a; dick = b.b;
            float3 px = ddx(i.ws), py = ddy(i.ws); float2 ux = ddx(i.uv.xy), uy = ddy(i.uv.xy); float s = ux.x * uy.y - ux.y * uy.x < 0 ? -1 : 1; // Achsen des gedrehten Vierecks
            float2 w = b.rg * 2 - 1; n = SafeNormalize(w.x * SafeNormalize((px * uy.y - py * ux.y) * s) + w.y * SafeNormalize((py * ux.x - px * uy.x) * s) + sqrt(saturate(1 - dot(w, w))) * v);
            float rand = saturate((LinearEyeDepth(LoadCameraDepth(i.cs.xy), _ZBufferParams) - i.cs.w) / i.l.z); a *= rand * rand * (3 - 2 * rand);
        }
        a = saturate(a * i.l.y); float3 licht = max(0, EvaluateAmbientProbe(n));
        if (_DirectionalLightCount > 0)
        {
            DirectionalLightData d = _DirectionalLightDatas[max(_DirectionalShadowIndex, 0)]; float3 zur = -d.forward;
            float c = dot(-v, zur), p = min(.64 / pow(max(1.36 - 1.2 * c, .01), 1.5), 5); // Henyey-Greenstein, g = 0,6: Blick zur Sonne = hell, gedeckelt
            licht += d.color * i.l.w * (saturate(dot(n, zur) * .6 + .4) * .16 + p * _Glut * .0796 * exp(-1.6 * dick));
        }
        float3 f = _Farbe.rgb * i.ton * licht * GetCurrentExposureMultiplier(), nf, no; PositionInputs o = GetPositionInput(i.cs.xy, _ScreenSize.zw, i.cs.z, i.cs.w, i.ws);
        EvaluateAtmosphericScattering(o, v, nf, no); f = f * (1 - no) + nf; return float4(f * a, a);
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
