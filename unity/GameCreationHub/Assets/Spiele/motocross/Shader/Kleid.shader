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
            float4 frag(v2f i) : SV_Target
            {
                float4 w = tex2D(_MainTex, i.uv);
                int t = clamp((int)round(tex2Dlod(_Teile, float4(i.uv, 0, 0)).r * 255 / 40), 0, 4) * 4;
                float summe = max(1, w.r + w.g + w.b);
                w.rgb /= summe;
                float3 c = _Farben[t].rgb * w.r + _Farben[t + 1].rgb * w.g + _Farben[t + 2].rgb * w.b + _Farben[t + 3].rgb * (1 - w.r - w.g - w.b);
                if (t < 12) c = lerp(c, dot(c, float3(.2126, .7152, .0722)), .18) * .86; // Stoff ist matter und gebrochener als Lack
                c *= saturate(.25 + w.a * 1.5);
                float staub = saturate(w.a * 2 - 1);
                return float4(lerp(c, float3(.216, .133, .069), staub), 1);
            }
            ENDHLSL
        }
    }
}
