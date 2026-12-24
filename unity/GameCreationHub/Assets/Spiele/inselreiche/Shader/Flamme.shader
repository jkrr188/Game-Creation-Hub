// Kerzenflamme und Kaminfeuer ohne Bild: Quad (UV 0 bis 1), dreht sich um die Hochachse zur Kamera. Größe = Skalierung des Objekts.
Shader "Inselreiche/Flamme"
{
    Properties
    {
        _Nits("Helligkeit in Nits", Float) = 1200
        _Feuer("0 = Kerze, 1 = Kamin", Range(0, 1)) = 0
        _Tempo("Tempo", Float) = 1
    }
    HLSLINCLUDE
    #pragma target 4.5
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
    CBUFFER_START(UnityPerMaterial) float _Nits; float _Feuer; float _Tempo; CBUFFER_END
    struct A { float3 p : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct V { float4 cs : SV_Position; float2 uv : TEXCOORD0; float ph : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
    float zufall(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
    float rausch(float2 p)
    {
        float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
        return lerp(lerp(zufall(i), zufall(i + float2(1, 0)), f.x), lerp(zufall(i + float2(0, 1)), zufall(i + 1), f.x), f.y);
    }
    float wolke(float2 p) { return rausch(p) * .55 + rausch(p * 2.1 + 7.3) * .3 + rausch(p * 4.3 + 1.9) * .15; }
    V vert(A i)
    {
        V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        float4x4 m = GetObjectToWorldMatrix();
        float3 fuss = float3(m._m03, m._m13, m._m23);
        float breit = length(float3(m._m00, m._m10, m._m20)), hoch = length(float3(m._m01, m._m11, m._m21));
        float3 welt = GetAbsolutePositionWS(fuss);
        float ph = frac(welt.x * .37 + welt.z * .73 + welt.y * .19) * 40;
        // Waagerecht zur Kamera; von oben gesehen kippt die Flamme etwas mit, sonst wäre sie dort nur ein Strich.
        float3 zu = -normalize(fuss), r = normalize(cross(float3(0, 1, 0), zu) + float3(1e-4, 0, 0));
        float3 hin = normalize(cross(zu, r)); float3 auf = normalize(lerp(float3(0, 1, 0), hin, .45 * (1 - _Feuer)));
        o.cs = TransformWorldToHClip(fuss + r * ((i.uv.x - .5) * breit) + auf * (i.uv.y * hoch) + zu * .02);
        o.uv = i.uv; o.ph = ph; return o;
    }
    float4 frag(V i) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
        float t = _Time.y * _Tempo + i.ph; float2 u = float2(i.uv.x * 2 - 1, i.uv.y);
        // Kerze: Tropfen, der leise zittert
        float zug = (rausch(float2(t * 1.7, 3.1)) - .5) * .55 + (rausch(float2(t * 6.3, 9.7)) - .5) * .16;
        float hoehe = .84 + .10 * rausch(float2(t * 2.9, 5.5)); float y = u.y / hoehe; float x = u.x - zug * y * y;
        float breite = .40 * pow(saturate(y * 3.1 + .06), .62) * pow(saturate(1.02 - y), .72);
        float d = abs(x) / max(breite, .001); float kern = saturate(1 - d * d) * step(y, 1.02);
        float schein = exp(-dot(float2(x * 1.5, (u.y - .38) * 1.9), float2(x * 1.5, (u.y - .38) * 1.9)) * 5.5) * .085;
        float innen = smoothstep(0, .75, kern) * smoothstep(0, .30, y); float dunkel = smoothstep(.22, .04, length(float2(x * 1.6, y - .10)));
        float3 k = lerp(float3(1, .30, .045), float3(1, .74, .36), innen) * smoothstep(0, .30, kern) * (1 - .75 * dunkel);
        k += float3(.05, .16, .60) * .30 * smoothstep(.24, .0, y) * smoothstep(0, .5, kern); k += float3(1, .42, .10) * schein;
        // Kamin: aufsteigende Zungen
        float n = wolke(float2(u.x * 2.1 + i.ph, u.y * 2.3 - t * 1.55)); float n2 = wolke(float2(u.x * 4.7 - i.ph, u.y * 3.4 - t * 2.5));
        float rand = 1 - pow(abs(u.x + (n - .5) * .55 * u.y), 2.2); float h = saturate(rand) * (n * .95 + n2 * .55 + .30) - u.y * 1.18; h = smoothstep(.0, .62, h) * smoothstep(0, .05, u.y);
        float3 f = lerp(float3(.55, .05, .004), float3(1, .34, .05), smoothstep(.05, .5, h)); f = lerp(f, float3(1, .74, .34), smoothstep(.5, 1, h)); f *= h * h * 1.25 + h * .10;
        float flackern = .88 + .24 * rausch(float2(t * 5.1, 1.7));
        float3 c = lerp(k, f, _Feuer) * flackern; float a = saturate(lerp(smoothstep(0, .4, kern) * .55, h * .6, _Feuer));
        return float4(c * _Nits * GetCurrentExposureMultiplier(), a);
    }
    ENDHLSL
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "HDUnlitShader" "Queue" = "Transparent+20" }
        Pass
        {
            Name "ForwardOnly" Tags { "LightMode" = "ForwardOnly" }
            Blend One OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma only_renderers vulkan d3d11 metal
            #pragma multi_compile_instancing
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
    }
}
