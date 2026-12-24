// PS1-Fläche. Stil.Schalter tauscht damit zur Laufzeit alle undurchsichtigen HDRP/Lit- und HDRP/LayeredLit-Materialien aus und wieder zurück.
// Die Eigenschaften heißen absichtlich wie in HDRP/Lit: So lassen sie sich mit CopyPropertiesFromMaterial übernehmen, und MaterialPropertyBlocks wirken weiter.
Shader "Basis/StilRetro"
{
    Properties
    {
        _BaseColor("Farbe", Color) = (1,1,1,1) _BaseColorMap("Bild", 2D) = "white" {}
        _EmissiveColor("Leuchten", Color) = (0,0,0,1) _EmissiveColorMap("Leuchtbild", 2D) = "white" {} _EmissiveExposureWeight("Belichtung des Leuchtens", Range(0,1)) = 1
        _AlphaCutoff("Schnitt", Range(0,1)) = .5 _CullMode("Seiten", Float) = 2
        _UVBase("UV (4 und 5 = aus der Welt)", Float) = 0 _TexWorldScale("Kacheln je Meter", Float) = 1
        _LayerMaskMap("Schicht-Maske", 2D) = "white" {} _LayerCount("Schichten", Float) = 2 _VertexColorMode("Eckenfarbe", Float) = 0 _UVBlendMask("UV der Maske", Float) = 0
        _BaseColor0("Farbe 0", Color) = (1,1,1,1) _BaseColor1("Farbe 1", Color) = (1,1,1,1) _BaseColor2("Farbe 2", Color) = (1,1,1,1) _BaseColor3("Farbe 3", Color) = (1,1,1,1)
        _BaseColorMap0("Bild 0", 2D) = "white" {} _BaseColorMap1("Bild 1", 2D) = "white" {} _BaseColorMap2("Bild 2", 2D) = "white" {} _BaseColorMap3("Bild 3", 2D) = "white" {}
        _StilNummer("Nummer des Originals", Float) = -1 _StilFigur("1 = Figur", Float) = 0
        _StilPunkte("Bildpunkte je Kachel", Vector) = (64,64,64,64)
    }
    HLSLINCLUDE
    #pragma target 4.5
    #pragma only_renderers vulkan d3d11 metal
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
    TEXTURE2D(_BaseColorMap); SAMPLER(sampler_BaseColorMap); TEXTURE2D(_EmissiveColorMap); SAMPLER(sampler_EmissiveColorMap);
    TEXTURE2D(_LayerMaskMap); SAMPLER(sampler_LayerMaskMap); TEXTURE2D(_BaseColorMap0); SAMPLER(sampler_BaseColorMap0);
    TEXTURE2D(_BaseColorMap1); TEXTURE2D(_BaseColorMap2); TEXTURE2D(_BaseColorMap3);
    CBUFFER_START(UnityPerMaterial)
        float4 _BaseColor, _BaseColorMap_ST, _BaseColorMap_TexelSize, _EmissiveColor, _EmissiveColorMap_ST, _LayerMaskMap_ST;
        float4 _BaseColor0, _BaseColor1, _BaseColor2, _BaseColor3;
        float4 _BaseColorMap0_ST, _BaseColorMap1_ST, _BaseColorMap2_ST, _BaseColorMap3_ST;
        float4 _BaseColorMap0_TexelSize, _BaseColorMap1_TexelSize, _BaseColorMap2_TexelSize, _BaseColorMap3_TexelSize;
        float4 _StilPunkte;
        float _EmissiveExposureWeight, _AlphaCutoff, _CullMode, _UVBase, _TexWorldScale, _LayerCount, _VertexColorMode, _UVBlendMask, _StilNummer, _StilFigur;
    CBUFFER_END
    #include "RetroBild.hlsl"
    struct A { float3 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; float4 farbe : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };

    // Nur Tiefe und Schatten: Ausschnitt mit dem richtigen Bild, sonst nichts
    struct T { float4 cs : SV_Position; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
    T vertTiefe(A i)
    {
        T o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        o.cs = StilEcke(TransformObjectToWorld(i.p)); o.uv = i.uv * _BaseColorMap_ST.xy + _BaseColorMap_ST.zw; return o;
    }
    T vertSchatten(A i)
    {
        T o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        o.cs = TransformWorldToHClip(TransformObjectToWorld(i.p)); o.uv = i.uv * _BaseColorMap_ST.xy + _BaseColorMap_ST.zw; return o;
    }
    void Schneide(float2 uv)
    {
    #ifdef _ALPHATEST_ON
        clip(SAMPLE_TEXTURE2D(_BaseColorMap, sampler_BaseColorMap, uv).a * _BaseColor.a - _AlphaCutoff);
    #endif
    }
    void fragTiefe(T i) { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); Schneide(i.uv); }
    ENDHLSL
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "HDLitShader" "Queue" = "Geometry" }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode" = "ShadowCaster" }
            Cull [_CullMode] ZClip [_ZClip] ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex vertSchatten
            #pragma fragment fragTiefe
            #pragma multi_compile_instancing
            #pragma multi_compile _ DOTS_INSTANCING_ON
            #pragma multi_compile_local_fragment _ _ALPHATEST_ON
            ENDHLSL
        }
        Pass
        {
            Name "DepthForwardOnly" Tags { "LightMode" = "DepthForwardOnly" }
            Cull [_CullMode] ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex vertTiefe
            #pragma fragment fragTiefe
            #pragma multi_compile_instancing
            #pragma multi_compile _ DOTS_INSTANCING_ON
            #pragma multi_compile_local_fragment _ _ALPHATEST_ON
            ENDHLSL
        }
        Pass
        {
            Name "ForwardOnly" Tags { "LightMode" = "ForwardOnly" }
            Cull [_CullMode] ZWrite On ZTest LEqual ColorMask RGBA 0 ColorMask 0 1 ColorMask 0 2 ColorMask 0 3
            Stencil { WriteMask 3 Ref 0 Comp Always Pass Replace } // kein Deferred-Licht auf diese Bildpunkte
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ DOTS_INSTANCING_ON
            #pragma multi_compile_local_fragment _ _ALPHATEST_ON
            #pragma multi_compile_local_fragment _ STIL_SCHICHTEN
            #pragma multi_compile_fragment DECALS_OFF DECALS_3RT DECALS_4RT
            #pragma multi_compile_fragment USE_FPTL_LIGHTLIST USE_CLUSTERED_LIGHTLIST
            #include "RetroLicht.hlsl"
            struct V
            {
                float4 cs : SV_Position; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float4 uv : TEXCOORD2;
                float3 schief : TEXCOORD3; // uv mal w und w: beides zusammen ergibt die Verzerrung der PS1, ohne „noperspective“
                float4 farbe : COLOR; UNITY_VERTEX_OUTPUT_STEREO
            };
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.ws = TransformObjectToWorld(i.p); o.n = TransformObjectToWorldNormal(i.n); o.cs = StilEcke(o.ws);
                float2 uv = i.uv;
                if (_UVBase > 3.5) // aus der Welt gelegt: Blick auf die größte Seite
                {
                    float3 q = GetAbsolutePositionWS(o.ws) * _TexWorldScale, a = abs(o.n);
                    uv = _UVBase < 4.5 || (a.y >= a.x && a.y >= a.z) ? q.xz : a.x > a.z ? q.zy : q.xy;
                }
                o.uv = float4(uv, i.uv1); o.schief = float3(uv * o.cs.w, o.cs.w); o.farbe = i.farbe; return o;
            }
            float3 Bild(TEXTURE2D_PARAM(t, s), float2 uv, float2 schief, float4 st, float4 pixel, float punkte, float3 ton, float weit)
            {
                uv = uv * st.xy + st.zw; schief = schief * st.xy + st.zw;
                float stufe = StilStufe(uv, pixel.zw, punkte);
                float3 c = SAMPLE_TEXTURE2D_LOD(t, s, StilPunkt(uv, schief, pixel.zw, stufe), stufe).rgb, mittel = SAMPLE_TEXTURE2D_LOD(t, s, float2(.5, .5), 16).rgb;
                return StilKontrast(c, mittel, weit) * ton;
            }
            float4 frag(V i, bool vorn : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = i.uv.xy, schief = i.schief.xy / max(i.schief.z, 1e-4); float w = i.cs.w;
            #ifdef _ALPHATEST_ON
                Schneide(uv * _BaseColorMap_ST.xy + _BaseColorMap_ST.zw);
            #endif
                float3 farbe;
            #ifdef STIL_SCHICHTEN
                float4 m = SAMPLE_TEXTURE2D(_LayerMaskMap, sampler_LayerMaskMap, (_UVBlendMask > .5 ? i.uv.zw : uv) * _LayerMaskMap_ST.xy + _LayerMaskMap_ST.zw);
                if (_VertexColorMode > 1.5) m = saturate(m + i.farbe * 2 - 1); else if (_VertexColorMode > .5) m *= saturate(i.farbe);
                // wie LayeredLitData.hlsl: oberste Schicht zuerst, der Rest geht an die nächste
                float g3 = _LayerCount > 3.5 ? m.b : 0, g2 = min(_LayerCount > 2.5 ? m.g : 0, 1 - g3), g1 = min(m.r, 1 - saturate(g3 + g2)), g0 = min(m.a, 1 - saturate(g3 + g2 + g1));
                farbe = g0 * Bild(TEXTURE2D_ARGS(_BaseColorMap0, sampler_BaseColorMap0), uv, schief, _BaseColorMap0_ST, _BaseColorMap0_TexelSize, _StilPunkte.x, _BaseColor0.rgb, w);
                farbe += g1 * Bild(TEXTURE2D_ARGS(_BaseColorMap1, sampler_BaseColorMap0), uv, schief, _BaseColorMap1_ST, _BaseColorMap1_TexelSize, _StilPunkte.y, _BaseColor1.rgb, w);
                farbe += g2 * Bild(TEXTURE2D_ARGS(_BaseColorMap2, sampler_BaseColorMap0), uv, schief, _BaseColorMap2_ST, _BaseColorMap2_TexelSize, _StilPunkte.z, _BaseColor2.rgb, w);
                farbe += g3 * Bild(TEXTURE2D_ARGS(_BaseColorMap3, sampler_BaseColorMap0), uv, schief, _BaseColorMap3_ST, _BaseColorMap3_TexelSize, _StilPunkte.w, _BaseColor3.rgb, w);
            #else
                farbe = Bild(TEXTURE2D_ARGS(_BaseColorMap, sampler_BaseColorMap), uv, schief, _BaseColorMap_ST, _BaseColorMap_TexelSize, _StilPunkte.x, _BaseColor.rgb, w);
            #endif
                farbe = StilDecals(farbe, i.cs.xy);
                float3 n = SafeNormalize(i.n); if (!vorn) n = -n;
                float belichtung = GetCurrentExposureMultiplier();
                float3 aus = farbe * StilLicht(i.cs.xy, i.cs.z, w, i.ws, n) * belichtung;
                if (_StilFigur > .5)
                {
                    // Figuren setzen sich gegen den Dunst dahinter ab: vor hellem Dunst dunkler, vor dunkler Nacht heller (Zahlen aus src/kit/ps1.js)
                    float3 v = GetWorldSpaceNormalizeViewDir(i.ws), dunst = max(EvaluateAmbientProbe(-v), 0) * belichtung;
                    float hell = smoothstep(.05, .22, Luminance(dunst)), fern = smoothstep(4, 18, w), rand = pow(1 - saturate(dot(n, v)), 3) * (1 - smoothstep(10, 22, w));
                    aus *= lerp(1, lerp(1.5, .42, hell), fern * .6 + .4 * (1 - hell));
                    // nach oben heller, damit die Figur Form behält und nicht wie ein Scherenschnitt aussieht
                    aus += float3(.066, .07, .075) * (farbe * 5 + .2) * lerp(.55, 1.35, n.y * .5 + .5) * lerp(.68, 1.3, fern) * (1 - hell);
                    aus += float3(1, .95, .85) * rand * lerp(.1, .035, hell);
                }
                float3 glut = _EmissiveColor.rgb * SAMPLE_TEXTURE2D(_EmissiveColorMap, sampler_EmissiveColorMap, uv * _EmissiveColorMap_ST.xy + _EmissiveColorMap_ST.zw).rgb;
                return float4(aus + glut * lerp(1, belichtung, _EmissiveExposureWeight), 1);
            }
            ENDHLSL
        }
    }
}
