// Wetterzeichen als kleines Hologramm über dem Brett. Bild = Abstandsfelder, 3x2
Shader "Inselreiche/Wetter/Zeichen"
{
    Properties { _Bild("Zeichen", 2D) = "black" {} [HDR] _Farbe("Farbe", Color) = (120,360,400,1) _Ort("Ort", Vector) = (0,2.6,0,0) _Zelle("Zelle", Float) = 0 _Groesse("Größe", Float) = 1.1 _Auf("Sichtbar", Float) = 0 }
    HLSLINCLUDE
    #pragma target 4.5
    #include "Wetter.hlsl"
    TEXTURE2D(_Bild); SAMPLER(sampler_Bild);
    CBUFFER_START(UnityPerMaterial) float4 _Bild_ST, _Farbe, _Ort; float _Zelle, _Groesse, _Auf; CBUFFER_END
    V vert(A i) { V o = (V)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); float2 e = i.e * 2 - 1; e.x *= saturate(_Auf * 1.3); setze(o, _Ort.xyz + (rechts() * e.x + hoch() * e.y) * _Groesse); o.uv = i.e; return o; }
    float4 frag(V i) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); float2 u = i.uv; float s = SAMPLE_TEXTURE2D(_Bild, sampler_Bild, (clamp(u, .01, .99) + float2(fmod(_Zelle, 3), floor(_Zelle / 3))) / float2(3, 2)).r, w = max(fwidth(s), .01), in_ = smoothstep(.5 - w, .5 + w, s), rand = 1 - smoothstep(0, .09, abs(s - .5));
        float zeile = .72 + .28 * sin(i.cs.y * 1.4 - _Time.y * 14), lauf = exp(-pow((frac(u.y - _Time.y * .55) - .5) * 9, 2)), schein = smoothstep(.02, .5, s) * .22; float h = (in_ * .55 * zeile + rand * .9 + schein + in_ * lauf * .6) * saturate(_Auf); return float4(_Farbe.rgb * h * GetCurrentExposureMultiplier(), h * .25);
    }
    ENDHLSL
    SubShader { Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "HDUnlitShader" "Queue" = "Transparent+55" "IgnoreProjector" = "True" }
        Pass { Name "ForwardOnly" Tags { "LightMode" = "ForwardOnly" } Blend One OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Off ColorMask RGBA 0 ColorMask 0 1 ColorMask 0 2 ColorMask 0 3
            HLSLPROGRAM
            #pragma only_renderers vulkan d3d11 metal
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL } }
}
