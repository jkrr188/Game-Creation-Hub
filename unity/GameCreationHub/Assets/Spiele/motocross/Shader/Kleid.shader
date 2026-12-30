// Mischt das Farbbild eines Outfits (Laufzeit/Kleidung.cs). Eingang: Anteile R Hauptfarbe, G Akzent, B hell, Rest dunkel. A: 0,5 = frisch, darunter Schatten, darüber Staub
Shader "Motocross/Kleid"
{
    Properties { _MainTex ("Muster", 2D) = "black" {} _Teile ("Teile", 2D) = "black" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            sampler2D _Teile;
            float4 _Farben[20]; // je Kleidungsstück: Haupt, Akzent, hell, dunkel (linear)
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }
            // Dreck vom Fahren: wolkige Flecken und feine Spritzer, auf jedem Outfit gleich
            float zufall(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float wolke(float2 p)
            {
                float2 z = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(zufall(z), zufall(z + float2(1, 0)), f.x), lerp(zufall(z + float2(0, 1)), zufall(z + 1), f.x), f.y);
            }
            float tropfen(float2 p, float viele)
            {
                float2 z = floor(p), f = frac(p) - .5;
                float2 ort = float2(zufall(z + 7), zufall(z + 19)) * .5 - .25;
                float r = zufall(z + 31);
                return r > viele ? 0 : 1 - smoothstep(.10, .20, length(f - ort) + (wolke(p * 5) - .5) * .12);
            }
            float4 frag(v2f i) : SV_Target
            {
                float4 w = tex2D(_MainTex, i.uv);
                int t = clamp((int)round(tex2Dlod(_Teile, float4(i.uv, 0, 0)).r * 255 / 40), 0, 4) * 4;
                float summe = max(1, w.r + w.g + w.b);
                w.rgb /= summe;
                float3 c = _Farben[t].rgb * w.r + _Farben[t + 1].rgb * w.g + _Farben[t + 2].rgb * w.b + _Farben[t + 3].rgb * (1 - w.r - w.g - w.b);
                c *= saturate(.25 + w.a * 1.5);
                float staub = saturate(w.a * 2 - 1);
                c = lerp(c, float3(.216, .133, .069), staub);
                if (t < 16) // der Helm ist geputzt
                {
                    float fleck = wolke(i.uv * 9) * .55 + wolke(i.uv * 23) * .3 + wolke(i.uv * 61) * .15;
                    float nass = max(tropfen(i.uv * 46, .22 + fleck * .3), tropfen(i.uv * 97 + 3, .16 + fleck * .4) * .85);
                    c = lerp(c, float3(.19, .122, .068), saturate((fleck - .46) * 1.9) * .55 + .05);
                    c = lerp(c, float3(.085, .052, .030), nass * .8);
                }
                return float4(c, 1);
            }
            ENDHLSL
        }
    }
}
