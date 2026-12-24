// Lichtbild: leuchtender Rand, wandernde Zeilen, heller Saum an der Schnittkante. Zwei Durchgänge je Objekt: Der erste (TransparentBackface, läuft in HDRP
// direkt vor dem zweiten) schreibt nur die Tiefe, damit innere Flächen nicht durchscheinen. Werte je Objekt per MaterialPropertyBlock, geht mit RenderMeshInstanced.
Shader "Inselreiche/Hologramm"
{
    Properties
    {
        _Farbe("Farbe", Color) = (.30,.92,1,1) _Staerke("Leuchtdichte (Nits)", Float) = 250
        _Schnitt("Obere Schnitthöhe (Welt-Y, 999 = aus)", Float) = 999 _Schnitt2("Untere Schnitthöhe (Welt-Y, -999 = aus)", Float) = -999
        _Deckung("Deckung", Range(0, 1)) = .35 _Zeilen("Abtastzeilen", Range(0, 1)) = .5 _Innen("Helligkeit der Flächen (klein = nur der Rand leuchtet)", Range(0, 1)) = 1
    }
    HLSLINCLUDE
    #pragma target 4.5
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
    CBUFFER_START(UnityPerMaterial) float4 _Farbe; float _Staerke, _Schnitt, _Schnitt2, _Deckung, _Zeilen, _Innen; CBUFFER_END
    struct A { float3 p : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct V { float4 cs : SV_Position; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float y : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO };
    V vert(A i)
    {
        V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        o.ws = TransformObjectToWorld(i.p); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n); o.y = GetAbsolutePositionWS(o.ws).y; return o;
    }
    void schneide(float y) { clip(min(_Schnitt - y, y - _Schnitt2)); }
    float4 tiefe(V i) : SV_Target { UNITY_SETUP_INSTANCE_ID(i); UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); schneide(i.y); return 0; }
    float4 frag(V i, bool vorn : SV_IsFrontFace) : SV_Target
    {
        UNITY_SETUP_INSTANCE_ID(i); UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); schneide(i.y);
        float3 v = GetWorldSpaceNormalizeViewDir(i.ws), n = SafeNormalize(i.n); n = vorn ? n : -n;
        float t = _Time.y, rand = pow(1 - saturate(abs(dot(n, v))), lerp(2.1, 2.6, _Innen));
        float form = .13 + .10 * saturate(n.y * .7 + .3) + .06 * saturate(dot(n, normalize(float3(-.6, .2, -.5)))); form *= _Innen; // sanftes Licht, damit man die Form liest
        // Zeilen in Welthöhe, laufen langsam nach unten; aus der Ferne blenden sie aus, statt zu flimmern
        float zeile = .5 + .5 * sin((i.y + t * .05) * 110), fein = saturate(1.6 - fwidth(i.y) * 55);
        float zeilen = lerp(1, .45 + 1.1 * zeile * zeile, _Zeilen * fein);
        float welle = frac((i.y - t * .55) / 2.7), band = exp(-welle * 16) * _Zeilen; // heller Abtaststreifen steigt auf
        float saum = 0;
        if (_Schnitt < 900) { float d = _Schnitt - i.y; saum += exp(-d * 34) * 2.6 + exp(-d * 7) * .35; }
        if (_Schnitt2 > -900) { float d = i.y - _Schnitt2; saum += exp(-d * 34) * 2.6 + exp(-d * 7) * .35; }
        float zuck = 1 - .10 * _Zeilen * (sin(t * 37) * sin(t * 23.3) > .55) - .05 * sin(t * 6.1); // leises Flackern
        float weich = .22 + .78 * smoothstep(0, .07, LinearEyeDepth(LoadCameraDepth(i.cs.xy), _ZBufferParams) - i.cs.w);
        float hell = ((form + rand * 1.05) * zeilen + band * (.18 + rand * .5)) * zuck + saum;
        float3 f = _Farbe.rgb * hell; f += saturate(hell - .8) * .35 * _Innen * (.35 + _Farbe.rgb); // helle Stellen gehen ins Weiße
        float d = saturate(_Deckung * (.55 + .45 * zeilen) + rand * _Deckung * .5) * weich;
        return float4(f * _Staerke * _Farbe.a * weich * GetCurrentExposureMultiplier(), d * _Farbe.a);
    }
    ENDHLSL
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "HDUnlitShader" "Queue" = "Transparent+10" "IgnoreProjector" = "True" }
        Pass
        {
            Name "TransparentBackface" Tags { "LightMode" = "TransparentBackface" }
            ColorMask 0 ZWrite On ZTest LEqual Cull Off Offset 1, 1
            HLSLPROGRAM
            #pragma only_renderers vulkan d3d11 metal
            #pragma multi_compile_instancing
            #pragma vertex vert
            #pragma fragment tiefe
            ENDHLSL
        }
        Pass
        {
            Name "ForwardOnly" Tags { "LightMode" = "ForwardOnly" }
            Blend One OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Off ColorMask RGBA 0 ColorMask 0 1 ColorMask 0 2 ColorMask 0 3
            HLSLPROGRAM
            #pragma only_renderers vulkan d3d11 metal
            #pragma multi_compile_instancing
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
    }
}
