// Gras und Bäume im Wind. Licht und Oberfläche kommen unverändert aus HDRP/Lit, nur die Eckpunkte bewegen sich und die Farbe streut:
// alles Eigene steht in PflanzeDaten.hlsl. Die Eigenschaften heißen wie in HDRP/Lit, damit ein fertig geprüftes Lit-Material nur den Shader wechselt
// (Editor/MotocrossPflanzen.cs, Windig). Nur undurchsichtig, nur Deferred. Fehlt der Shader oder hat er Fehler, bleibt es bei HDRP/Lit ohne Wind.
Shader "Motocross/Pflanze"
{
    Properties
    {
        _BaseColor("BaseColor", Color) = (1,1,1,1)
        _BaseColorMap("BaseColorMap", 2D) = "white" {}
        _Metallic("Metallic", Range(0.0, 1.0)) = 0
        _Smoothness("Smoothness", Range(0.0, 1.0)) = 0.5
        _MaskMap("MaskMap", 2D) = "white" {}
        _MetallicRemapMin("MetallicRemapMin", Float) = 0.0
        _MetallicRemapMax("MetallicRemapMax", Float) = 1.0
        _SmoothnessRemapMin("SmoothnessRemapMin", Float) = 0.0
        _SmoothnessRemapMax("SmoothnessRemapMax", Float) = 1.0
        _AlphaRemapMin("AlphaRemapMin", Float) = 0.0
        _AlphaRemapMax("AlphaRemapMax", Float) = 1.0
        _AORemapMin("AORemapMin", Float) = 0.0
        _AORemapMax("AORemapMax", Float) = 1.0
        _NormalMap("NormalMap", 2D) = "bump" {}
        _NormalMapOS("NormalMapOS", 2D) = "white" {}
        _NormalScale("NormalScale", Range(0.0, 8.0)) = 1
        _BentNormalMap("BentNormalMap", 2D) = "bump" {}
        _BentNormalMapOS("BentNormalMapOS", 2D) = "white" {}
        _HeightMap("HeightMap", 2D) = "black" {}
        _HeightAmplitude("HeightAmplitude", Float) = 0.02
        _HeightCenter("HeightCenter", Range(0.0, 1.0)) = 0.5
        _HeightMapParametrization("HeightMapParametrization", Int) = 0
        _HeightOffset("HeightOffset", Float) = 0
        _HeightMin("HeightMin", Float) = -1
        _HeightMax("HeightMax", Float) = 1
        _HeightTessAmplitude("HeightTessAmplitude", Float) = 2.0
        _HeightTessCenter("HeightTessCenter", Range(0.0, 1.0)) = 0.5
        _HeightPoMAmplitude("HeightPoMAmplitude", Float) = 2.0
        _DetailMap("DetailMap", 2D) = "linearGrey" {}
        _DetailAlbedoScale("DetailAlbedoScale", Range(0.0, 2.0)) = 1
        _DetailNormalScale("DetailNormalScale", Range(0.0, 2.0)) = 1
        _DetailSmoothnessScale("DetailSmoothnessScale", Range(0.0, 2.0)) = 1
        _TangentMap("TangentMap", 2D) = "bump" {}
        _TangentMapOS("TangentMapOS", 2D) = "white" {}
        _Anisotropy("Anisotropy", Range(-1.0, 1.0)) = 0
        _AnisotropyMap("AnisotropyMap", 2D) = "white" {}
        _SubsurfaceMask("SubsurfaceMask", Range(0.0, 1.0)) = 1.0
        _SubsurfaceMaskMap("SubsurfaceMaskMap", 2D) = "white" {}
        _TransmissionMask("TransmissionMask", Range(0.0, 1.0)) = 1.0
        _TransmissionMaskMap("TransmissionMaskMap", 2D) = "white" {}
        _Thickness("Thickness", Float) = 1.0
        _ThicknessMap("ThicknessMap", 2D) = "white" {}
        _ThicknessRemap("ThicknessRemap", Vector) = (0, 1, 0, 0)
        _IridescenceThickness("IridescenceThickness", Range(0.0, 1.0)) = 1.0
        _IridescenceThicknessMap("IridescenceThicknessMap", 2D) = "white" {}
        _IridescenceThicknessRemap("IridescenceThicknessRemap", Vector) = (0, 1, 0, 0)
        _IridescenceMask("IridescenceMask", Range(0.0, 1.0)) = 1.0
        _IridescenceMaskMap("IridescenceMaskMap", 2D) = "white" {}
        _CoatMask("CoatMask", Range(0.0, 1.0)) = 0.0
        _CoatMaskMap("CoatMaskMap", 2D) = "white" {}
        _EnergyConservingSpecularColor("EnergyConservingSpecularColor", Float) = 1.0
        _SpecularColor("SpecularColor", Color) = (1, 1, 1, 1)
        _SpecularColorMap("SpecularColorMap", 2D) = "white" {}
        _SpecularOcclusionMode("SpecularOcclusionMode", Int) = 1
        _EmissiveColor("EmissiveColor", Color) = (0, 0, 0)
        _EmissiveColorLDR("EmissiveColorLDR", Color) = (0, 0, 0)
        _EmissiveColorMap("EmissiveColorMap", 2D) = "white" {}
        _AlbedoAffectEmissive("AlbedoAffectEmissive", Float) = 0.0
        _EmissiveIntensityUnit("EmissiveIntensityUnit", Int) = 0
        _UseEmissiveIntensity("UseEmissiveIntensity", Int) = 0
        _EmissiveIntensity("EmissiveIntensity", Float) = 1
        _EmissiveExposureWeight("EmissiveExposureWeight", Range(0.0, 1.0)) = 1.0
        _UseShadowThreshold("UseShadowThreshold", Float) = 0.0
        _AlphaCutoffEnable("AlphaCutoffEnable", Float) = 0.0
        _AlphaCutoff("AlphaCutoff", Range(0.0, 1.0)) = 0.5
        _AlphaCutoffShadow("AlphaCutoffShadow", Range(0.0, 1.0)) = 0.5
        _AlphaCutoffPrepass("AlphaCutoffPrepass", Range(0.0, 1.0)) = 0.5
        _AlphaCutoffPostpass("AlphaCutoffPostpass", Range(0.0, 1.0)) = 0.5
        _TransparentDepthPrepassEnable("TransparentDepthPrepassEnable", Float) = 0.0
        _TransparentBackfaceEnable("TransparentBackfaceEnable", Float) = 0.0
        _TransparentDepthPostpassEnable("TransparentDepthPostpassEnable", Float) = 0.0
        _TransparentSortPriority("TransparentSortPriority", Float) = 0
        _RefractionModel("RefractionModel", Int) = 0
        _Ior("Ior", Range(1.0, 2.5)) = 1.5
        _TransmittanceColor("TransmittanceColor", Color) = (1.0, 1.0, 1.0)
        _TransmittanceColorMap("TransmittanceColorMap", 2D) = "white" {}
        _ATDistance("ATDistance", Float) = 1.0
        _TransparentWritingMotionVec("TransparentWritingMotionVec", Float) = 0.0
        _PerPixelSorting("PerPixelSorting", Float) = 0.0
        _StencilRef("StencilRef", Int) = 0
        _StencilWriteMask("StencilWriteMask", Int) = 3
        _StencilRefGBuffer("StencilRefGBuffer", Int) = 2
        _StencilWriteMaskGBuffer("StencilWriteMaskGBuffer", Int) = 3
        _StencilRefDepth("StencilRefDepth", Int) = 0
        _StencilWriteMaskDepth("StencilWriteMaskDepth", Int) = 8
        _StencilRefMV("StencilRefMV", Int) = 32
        _StencilWriteMaskMV("StencilWriteMaskMV", Int) = 32
        _SurfaceType("SurfaceType", Float) = 0.0
        _BlendMode("BlendMode", Float) = 0.0
        _SrcBlend("SrcBlend", Float) = 1.0
        _DstBlend("DstBlend", Float) = 0.0
        _DstBlend2("DstBlend2", Float) = 0.0
        _AlphaSrcBlend("AlphaSrcBlend", Float) = 1.0
        _AlphaDstBlend("AlphaDstBlend", Float) = 0.0
        _ZWrite("ZWrite", Float) = 1.0
        _TransparentZWrite("TransparentZWrite", Float) = 0.0
        _CullMode("CullMode", Float) = 2.0
        _CullModeForward("CullModeForward", Float) = 2.0
        _TransparentCullMode("TransparentCullMode", Int) = 2
        _OpaqueCullMode("OpaqueCullMode", Int) = 2
        _ZTestDepthEqualForOpaque("ZTestDepthEqualForOpaque", Int) = 4
        _ZTestGBuffer("ZTestGBuffer", Int) = 4
        _ZTestTransparent("ZTestTransparent", Int) = 4
        _EnableFogOnTransparent("EnableFogOnTransparent", Float) = 1.0
        _EnableBlendModePreserveSpecularLighting("EnableBlendModePreserveSpecularLighting", Float) = 1.0
        _DoubleSidedEnable("DoubleSidedEnable", Float) = 0.0
        _DoubleSidedNormalMode("DoubleSidedNormalMode", Float) = 1
        _DoubleSidedConstants("DoubleSidedConstants", Vector) = (1, 1, -1, 0)
        _DoubleSidedGIMode("DoubleSidedGIMode", Float) = 0
        _UVBase("UVBase", Float) = 0
        _ObjectSpaceUVMapping("ObjectSpaceUVMapping", Float) = 0.0
        _TexWorldScale("TexWorldScale", Float) = 1.0
        _InvTilingScale("InvTilingScale", Float) = 1
        _UVMappingMask("UVMappingMask", Color) = (1, 0, 0, 0)
        _NormalMapSpace("NormalMapSpace", Float) = 0
        _MaterialID("MaterialID", Int) = 1
        _TransmissionEnable("TransmissionEnable", Float) = 1.0
        _DisplacementMode("DisplacementMode", Int) = 0
        _DisplacementLockObjectScale("DisplacementLockObjectScale", Float) = 1.0
        _DisplacementLockTilingScale("DisplacementLockTilingScale", Float) = 1.0
        _DepthOffsetEnable("DepthOffsetEnable", Float) = 0.0
        _EnableGeometricSpecularAA("EnableGeometricSpecularAA", Float) = 0.0
        _SpecularAAScreenSpaceVariance("SpecularAAScreenSpaceVariance", Range(0.0, 1.0)) = 0.1
        _SpecularAAThreshold("SpecularAAThreshold", Range(0.0, 1.0)) = 0.2
        _PPDMinSamples("PPDMinSamples", Range(1.0, 64.0)) = 5
        _PPDMaxSamples("PPDMaxSamples", Range(1.0, 64.0)) = 15
        _PPDLodThreshold("PPDLodThreshold", Range(0.0, 16.0)) = 5
        _PPDPrimitiveLength("PPDPrimitiveLength", Float) = 1
        _PPDPrimitiveWidth("PPDPrimitiveWidth", Float) = 1
        _InvPrimScale("InvPrimScale", Vector) = (1, 1, 0, 0)
        _UVDetail("UVDetail", Float) = 0
        _UVDetailsMappingMask("UVDetailsMappingMask", Color) = (1, 0, 0, 0)
        _LinkDetailsWithBase("LinkDetailsWithBase", Float) = 1.0
        _EmissiveColorMode("EmissiveColorMode", Float) = 1
        _UVEmissive("UVEmissive", Float) = 0
        _ObjectSpaceUVMappingEmissive("ObjectSpaceUVMappingEmissive", Float) = 0.0
        _TexWorldScaleEmissive("TexWorldScaleEmissive", Float) = 1.0
        _UVMappingMaskEmissive("UVMappingMaskEmissive", Color) = (1, 0, 0, 0)
        _EmissionColor("EmissionColor", Color) = (1, 1, 1)
        _MainTex("MainTex", 2D) = "white" {}
        _Color("Color", Color) = (1,1,1,1)
        _Cutoff("Cutoff", Range(0.0, 1.0)) = 0.5
        _SupportDecals("SupportDecals", Float) = 1.0
        _ReceivesSSR("ReceivesSSR", Float) = 1.0
        _ReceivesSSRTransparent("ReceivesSSRTransparent", Float) = 0.0
        _AddPrecomputedVelocity("AddPrecomputedVelocity", Float) = 0.0
        _RayTracing("RayTracing", Float) = 0
        _DiffusionProfile("DiffusionProfile", Int) = 0
        _DiffusionProfileAsset("DiffusionProfileAsset", Vector) = (0, 0, 0, 0)
        _DiffusionProfileHash("DiffusionProfileHash", Float) = 0
    }

    HLSLINCLUDE
    #pragma target 4.5
    #pragma shader_feature_local _ALPHATEST_ON
    #pragma shader_feature_local _DOUBLESIDED_ON
    // MX_GRAS: Rasenstück, das auf dem Gelände liegt. MX_FERN: flache Karten ferner Bäume. MX_WALD: dieselben, viele in einem Netz (MotocrossLand). MX_KARTE: eine Fläche je Baum mit acht Ansichten, dreht sich zur Kamera (MotocrossBaeume). Keins davon: Baum, Busch, Kraut
    #pragma shader_feature_local _ MX_GRAS MX_FERN MX_WALD MX_KARTE

    #define SUPPORT_GLOBAL_MIP_BIAS
    #define _DEFERRED_CAPABLE_MATERIAL
    #define PREFER_HALF 0
    #define HAVE_MESH_MODIFICATION
    // Die Bewegung braucht in jedem Durchgang dieselben Angaben, sonst passen Tiefe und Bild nicht aufeinander
    #define ATTRIBUTES_NEED_NORMAL
    #define ATTRIBUTES_NEED_TEXCOORD0
    #define ATTRIBUTES_NEED_TEXCOORD1
    #ifdef MX_GRAS
    #define ATTRIBUTES_NEED_TEXCOORD2
    #define ATTRIBUTES_NEED_TEXCOORD3
    #endif
    #define ATTRIBUTES_NEED_COLOR

    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipeline/ShaderPass/FragInputs.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipeline/ShaderPass/ShaderPass.cs.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Lit/LitProperties.hlsl"
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "HDLitShader" }

        Pass
        {
            Name "GBuffer"
            Tags { "LightMode" = "GBuffer" }
            Cull [_CullMode]
            ZTest [_ZTestGBuffer]
            Stencil { WriteMask [_StencilWriteMaskGBuffer] Ref [_StencilRefGBuffer] Comp Always Pass Replace }

            HLSLPROGRAM
            #pragma only_renderers d3d11 vulkan metal
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma multi_compile _ DOTS_INSTANCING_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fragment _ PROBE_VOLUMES_L1 PROBE_VOLUMES_L2
            #pragma multi_compile_fragment DECALS_OFF DECALS_3RT DECALS_4RT
            #pragma multi_compile_fragment _ DECAL_SURFACE_GRADIENT
            #pragma multi_compile_fragment _ RENDERING_LAYERS
            #pragma shader_feature_local_fragment _MATERIAL_FEATURE_TRANSMISSION
            #pragma shader_feature_local_fragment _MASKMAP
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _NORMALMAP_TANGENT_SPACE
            #pragma shader_feature_local _DISABLE_DECALS
            // Ausgeschnitten wird schon im Tiefenbild davor
            #define SHADERPASS_GBUFFER_BYPASS_ALPHA_TEST
            #define SHADERPASS SHADERPASS_GBUFFER
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Material.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Lit/Lit.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Lit/ShaderPass/LitSharePass.hlsl"
            #include "PflanzeDaten.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipeline/ShaderPass/ShaderPassGBuffer.hlsl"
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            Cull [_CullMode]
            ZClip [_ZClip]
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma only_renderers d3d11 vulkan metal
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma multi_compile _ DOTS_INSTANCING_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #define SHADERPASS SHADERPASS_SHADOWS
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Material.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Lit/Lit.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Lit/ShaderPass/LitDepthPass.hlsl"
            #include "PflanzeDaten.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipeline/ShaderPass/ShaderPassDepthOnly.hlsl"
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull [_CullMode]
            AlphaToMask [_AlphaCutoffEnable]
            Stencil { WriteMask [_StencilWriteMaskDepth] Ref [_StencilRefDepth] Comp Always Pass Replace }
            ZWrite On

            HLSLPROGRAM
            #pragma only_renderers d3d11 vulkan metal
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma multi_compile _ DOTS_INSTANCING_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile _ WRITE_NORMAL_BUFFER
            #pragma multi_compile _ WRITE_DECAL_BUFFER WRITE_RENDERING_LAYER
            #pragma shader_feature_local_fragment _MATERIAL_FEATURE_TRANSMISSION
            #pragma shader_feature_local_fragment _MASKMAP
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _NORMALMAP_TANGENT_SPACE
            #pragma shader_feature_local _DISABLE_DECALS
            #define SHADERPASS SHADERPASS_DEPTH_ONLY
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Material.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Lit/Lit.hlsl"
            #ifdef WRITE_NORMAL_BUFFER
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Lit/ShaderPass/LitSharePass.hlsl"
            #else
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Lit/ShaderPass/LitDepthPass.hlsl"
            #endif
            #include "PflanzeDaten.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipeline/ShaderPass/ShaderPassDepthOnly.hlsl"
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }

        Pass
        {
            Name "MotionVectors"
            Tags { "LightMode" = "MotionVectors" }
            Cull [_CullMode]
            AlphaToMask [_AlphaCutoffEnable]
            Stencil { WriteMask [_StencilWriteMaskMV] Ref [_StencilRefMV] Comp Always Pass Replace }
            ZWrite On

            HLSLPROGRAM
            #pragma only_renderers d3d11 vulkan metal
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma multi_compile _ DOTS_INSTANCING_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile _ WRITE_NORMAL_BUFFER
            #pragma multi_compile _ WRITE_DECAL_BUFFER_AND_RENDERING_LAYER
            #pragma shader_feature_local_fragment _MATERIAL_FEATURE_TRANSMISSION
            #pragma shader_feature_local_fragment _MASKMAP
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _NORMALMAP_TANGENT_SPACE
            #pragma shader_feature_local _DISABLE_DECALS
            #ifdef WRITE_DECAL_BUFFER_AND_RENDERING_LAYER
            #define WRITE_DECAL_BUFFER
            #endif
            #define SHADERPASS SHADERPASS_MOTION_VECTORS
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Material.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Lit/Lit.hlsl"
            #ifdef WRITE_NORMAL_BUFFER
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Lit/ShaderPass/LitSharePass.hlsl"
            #else
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Lit/ShaderPass/LitMotionVectorPass.hlsl"
            #endif
            #include "PflanzeDaten.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipeline/ShaderPass/ShaderPassMotionVectors.hlsl"
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }
    }
    FallBack "Hidden/HDRP/FallbackError"
}
