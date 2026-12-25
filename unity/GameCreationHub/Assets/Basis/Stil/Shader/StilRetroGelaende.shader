// PS1-Boden für Unity-Gelände (Terrain). Liest dieselben Werte wie HDRP/TerrainLit; ab basemapDistance zeichnet HDRP das Gelände selbst weiter.
// Ecken wackeln hier nicht: Straße und Boden bleiben ruhig, Fahrzeuge und Figuren stehen fest darauf.
Shader "Basis/StilRetroGelaende"
{
    Properties
    {
        [HideInInspector] _TerrainHolesTexture("Löcher", 2D) = "white" {} [HideInInspector] _MainTex("Bild", 2D) = "white" {} [HideInInspector] _Color("Farbe", Color) = (1,1,1,1)
        _HeightTransition("Übergang", Range(0,1)) = 0 _StilBreite("Breite des Geländes (m)", Float) = 500
    }
    HLSLINCLUDE
    #pragma target 4.5
    #pragma only_renderers vulkan d3d11 metal
    #pragma multi_compile_local _ _TERRAIN_8_LAYERS
    #pragma multi_compile _ _ALPHATEST_ON
    #pragma multi_compile_instancing
    #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/TerrainLit/TerrainLit_Splatmap_Includes.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
    #include "RetroBild.hlsl"
    CBUFFER_START(UnityTerrain)
        UNITY_TERRAIN_CB_VARS
    #ifdef UNITY_INSTANCING_ENABLED
        float4 _TerrainHeightmapRecipSize, _TerrainHeightmapScale;
    #endif
    CBUFFER_END
    float _StilBreite;
    #ifdef UNITY_INSTANCING_ENABLED
        TEXTURE2D(_TerrainHeightmapTexture); TEXTURE2D(_TerrainNormalmapTexture);
    #endif
    UNITY_INSTANCING_BUFFER_START(Terrain)
    UNITY_DEFINE_INSTANCED_PROP(float4, _TerrainPatchInstanceData)
    UNITY_INSTANCING_BUFFER_END(Terrain)
    TEXTURE2D(_TerrainHolesTexture); SAMPLER(sampler_TerrainHolesTexture);
    TEXTURE2D(_Control0); SAMPLER(sampler_Control0); SAMPLER(sampler_Splat0);
    TEXTURE2D(_Splat0); TEXTURE2D(_Splat1); TEXTURE2D(_Splat2); TEXTURE2D(_Splat3);
    #ifdef _TERRAIN_8_LAYERS
        TEXTURE2D(_Control1); TEXTURE2D(_Splat4); TEXTURE2D(_Splat5); TEXTURE2D(_Splat6); TEXTURE2D(_Splat7);
    #endif
    struct A { float3 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct V { float4 cs : SV_Position; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
    V vert(A i)
    {
        V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    #ifdef UNITY_INSTANCING_ENABLED // wie ApplyMeshModification in TerrainLitData.hlsl
        float4 teil = UNITY_ACCESS_INSTANCED_PROP(Terrain, _TerrainPatchInstanceData);
        float2 wo = (i.p.xy + teil.xy) * teil.z;
        i.p.xz = wo * _TerrainHeightmapScale.xz;
        i.p.y = UnpackHeightmap(_TerrainHeightmapTexture.Load(int3(wo, 0))) * _TerrainHeightmapScale.y;
        i.n = _TerrainNormalmapTexture.Load(int3(wo, 0)).rgb * 2 - 1;
        i.uv = wo * _TerrainHeightmapRecipSize.zw;
    #endif
        o.ws = TransformObjectToWorld(i.p); o.n = TransformObjectToWorldNormal(i.n); o.cs = TransformWorldToHClip(o.ws); o.uv = i.uv; return o;
    }
    void Loch(float2 uv)
    {
    #ifdef _ALPHATEST_ON
        clip(SAMPLE_TEXTURE2D(_TerrainHolesTexture, sampler_TerrainHolesTexture, uv).r - .5);
    #endif
    }
    void fragTiefe(V i) { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); Loch(i.uv); }
    ENDHLSL
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" "SplatCount" = "8" "MaskMapR" = "Metallic" "MaskMapG" = "AO" "MaskMapB" = "Height" "MaskMapA" = "Smoothness" "TerrainCompatible" = "True" }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode" = "ShadowCaster" }
            Cull Back ZClip [_ZClip] ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragTiefe
            ENDHLSL
        }
        Pass
        {
            Name "DepthForwardOnly" Tags { "LightMode" = "DepthForwardOnly" }
            Cull Back ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragTiefe
            ENDHLSL
        }
        Pass
        {
            Name "ForwardOnly" Tags { "LightMode" = "ForwardOnly" }
            Cull Back ZWrite On ZTest LEqual ColorMask RGBA 0 ColorMask 0 1 ColorMask 0 2 ColorMask 0 3
            Stencil { WriteMask 3 Ref 0 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fragment DECALS_OFF DECALS_3RT DECALS_4RT
            #pragma multi_compile_fragment USE_FPTL_LIGHTLIST USE_CLUSTERED_LIGHTLIST
            #include "RetroLicht.hlsl"
            float3 Schicht(TEXTURE2D_PARAM(t, s), float2 uv, float4 st, float3 ton, float anteil, float weit)
            {
                uv = uv * st.xy + st.zw;
                float2 groesse = StilGroesse(t);
                float punkte = clamp(exp2(round(log2(24 * _StilBreite / max(st.x, 1e-3)))), 16, 128);
                float stufe = StilStufe(uv, groesse, punkte), korn = StilKorn(uv, groesse, punkte, stufe);
                if (anteil < .01) return 0;
                float3 c = SAMPLE_TEXTURE2D_LOD(t, s, StilPunkt(uv, uv, groesse, stufe), korn).rgb, mittel = SAMPLE_TEXTURE2D_LOD(t, s, float2(.5, .5), 16).rgb;
                return StilKontrast(c, mittel, weit) * ton * anteil;
            }
            #define SCHICHT(i, a) Schicht(TEXTURE2D_ARGS(_Splat##i, sampler_Splat0), i_uv, _Splat##i##_ST, _DiffuseRemapScale##i.rgb, a, w)
            float4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); Loch(i.uv);
                float2 i_uv = i.uv; float w = i.cs.w;
                float4 m = SAMPLE_TEXTURE2D(_Control0, sampler_Control0, (i.uv * (_Control0_TexelSize.zw - 1) + .5) * _Control0_TexelSize.xy);
                float3 farbe = SCHICHT(0, m.x) + SCHICHT(1, m.y) + SCHICHT(2, m.z) + SCHICHT(3, m.w);
            #ifdef _TERRAIN_8_LAYERS
                m = SAMPLE_TEXTURE2D(_Control1, sampler_Control0, (i.uv * (_Control1_TexelSize.zw - 1) + .5) * _Control1_TexelSize.xy);
                farbe += SCHICHT(4, m.x) + SCHICHT(5, m.y) + SCHICHT(6, m.z) + SCHICHT(7, m.w);
            #endif
                farbe = StilDecals(farbe, i.cs.xy);
                return float4(farbe * StilLicht(i.cs.xy, i.cs.z, w, i.ws, SafeNormalize(i.n)) * GetCurrentExposureMultiplier(), 1);
            }
            ENDHLSL
        }
    }
    Dependency "BaseMapShader" = "Hidden/HDRP/TerrainLit_Basemap"
    Dependency "BaseMapGenShader" = "Hidden/HDRP/TerrainLit_BasemapGen"
}
