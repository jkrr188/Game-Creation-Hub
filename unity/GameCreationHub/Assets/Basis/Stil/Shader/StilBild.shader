// Vollbild-Rechnungen der Stile, gezeichnet von Stil.BildPass und Stil.DunstPass (Custom Pass).
// 0 Retro: grobe Bildpunkte, geordnetes Dithering, 15 Bit Farbe · 1 Comic · 2 Neon · 3 zurück auf volle Größe · 4 Dunst mit kurzer Sicht · 5 Gegner für Neon ausstanzen
Shader "Hidden/Basis/StilBild"
{
    HLSLINCLUDE
    #pragma target 4.5
    #pragma only_renderers vulkan d3d11 metal
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipeline/RenderPass/CustomPass/CustomPassCommon.hlsl"
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/AmbientProbe.hlsl"
    TEXTURE2D_X(_StilQuelle); TEXTURE2D_X_FLOAT(_StilTiefe);
    float4 _StilMass;  // Breite und Höhe der Quelle, Kantenlänge eines groben Bildpunkts, Farbstufen je Kanal
    float4 _StilTiefeMass; // Breite und Höhe der Tiefe: kleiner als das Bild, wenn HubAufloesung hochrechnet
    float4 _StilTon;   // Sättigung, Kontrast, Randabdunklung, Dithering 0…1
    float4 _StilNeon;  // Laub beruhigen, Leuchtfarben behalten, Himmel dämpfen, hohes Gras nah vor der Kamera beruhigen (je 0…1)
    float4 _StilDunst; // Anfang, Ende (Meter), Stärke, Helligkeit

    TEXTURE2D_X(_StilGegner); float _StilGegnerDa; // wo lebende Gegner zu sehen sind, 0 = keine da

    float3 Hol(int2 p) { return LOAD_TEXTURE2D_X(_StilQuelle, clamp(p, 0, int2(_StilMass.xy) - 1)).rgb; }
    float Weit(int2 p) { return LinearEyeDepth(LOAD_TEXTURE2D_X(_StilTiefe, clamp(int2((p + .5) * _StilTiefeMass.xy / _StilMass.xy), 0, int2(_StilTiefeMass.xy) - 1)).r, _ZBufferParams); }
    float3 Toene(float3 c, float2 uv) // c in sRGB
    {
        c = lerp(Luminance(c).xxx, c, _StilTon.x); c = saturate(c);
        c += (_StilTon.y - 1) * (c - .5) * 4 * c * (1 - c); // Schwarz und Weiß bleiben stehen, nachts säuft nichts ab
        float2 r = uv - .5; return saturate(c * (1 - _StilTon.z * smoothstep(.2, .7, dot(r, r) * 1.6)));
    }

    float4 fragRetro(Varyings i) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
        int2 zelle = int2(i.positionCS.xy); int f = (int)_StilMass.z; int2 ecke = zelle * f;
        // Mittel aus vier Proben der Zelle: dünne Kanten blitzen beim Bewegen nicht auf
        int a = f / 4, b = max(f - 1 - f / 4, 0);
        float3 c = (Hol(ecke + int2(a, a)) + Hol(ecke + int2(b, a)) + Hol(ecke + int2(a, b)) + Hol(ecke + int2(b, b))) * .25;
        c = Toene(LinearToSRGB(saturate(c)), (ecke + f * .5) / _StilMass.xy);
        // geordnetes 4×4-Muster wie der Grafikchip der PS1
        const float4x4 M = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
        float muster = (M[zelle.y & 3][zelle.x & 3] + .5) / 16 - .5;
        c = saturate(floor(c * _StilMass.w + muster * _StilTon.w + .5) / _StilMass.w);
        return float4(SRGBToLinear(c), 1);
    }

    /// Knick der Entfernung: Ränder von Figuren und Dingen, nicht schräge Böden
    float Kante(int2 p, int b)
    {
        float m = Weit(p); if (m > 160) return 0; // Himmel und Ferne: keine Kanten, spart viel Rechenzeit
        float x = Weit(p + int2(b, 0)) + Weit(p - int2(b, 0)) - 2 * m, y = Weit(p + int2(0, b)) + Weit(p - int2(0, b)) - 2 * m;
        return smoothstep(.012, .035, max(abs(x), abs(y)) / max(m, .1)) * (1 - smoothstep(60, 160, m));
    }
    /// 0…1: Steht hier Laub, Gras oder ein Gewirr aus kleinen Teilen? Rundum viele Kanten, bei Grün reichen wenige. schein = Mittel der Kanten ringsum
    float Gewirr(int2 p, int b, out float schein, out float gruen)
    {
        float dicht = 0; float3 c = Hol(p); schein = 0;
        for (int k = 0; k < 8; k++)
        {
            float w = k * .7854 + .39; int2 q = p + int2(float2(cos(w), sin(w)) * b * (k & 1 ? 4 : 8)); float e = Kante(q, b * 2);
            schein += e / 8; dicht += step(.4, e) / 8; c += Hol(q);
        }
        gruen = smoothstep(-.02, .10, (c.g - .5 * (c.r + c.b)) / max(max(c.r, c.g), max(c.b, 1e-3)));
        return max(smoothstep(lerp(.4, .2, _StilNeon.w), lerp(.8, .45, _StilNeon.w), dicht), gruen * smoothstep(.05, .3, dicht));
    }
    /// Flächen beruhigen, Kanten behalten (Kuwahara, vier Ecken): wie mit dem Pinsel gefüllt
    float3 Ruhig(int2 p, int s)
    {
        float3 best = 0; float klein = 1e9;
        for (int q = 0; q < 4; q++)
        {
            int2 r = int2(q & 1 ? s : -s, q & 2 ? s : -s); float3 summe = 0, quadrat = 0;
            for (int y = 0; y < 3; y++) for (int x = 0; x < 3; x++) { float3 c = Hol(p + r * int2(x, y)); summe += c; quadrat += c * c; }
            summe /= 9; float3 streu = abs(quadrat / 9 - summe * summe); float g = streu.r + streu.g + streu.b;
            if (g < klein) { klein = g; best = summe; }
        }
        return best;
    }
    float4 fragComic(Varyings i) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
        int2 p = int2(i.positionCS.xy); int b = max(1, (int)round(_StilMass.y / 900));
        float3 c = Toene(LinearToSRGB(saturate(Ruhig(p, b))), i.positionCS.xy / _StilMass.xy);
        float l = max(Luminance(c), 1e-3), n = l * 5, s = (floor(n) + smoothstep(.42, .58, frac(n))) / 5; // fünf Stufen mit schmalem Übergang
        c = saturate(c * lerp(1, max(s, lerp(.06, .13, _StilNeon.x)) / l, .8)); // im Freien keine schwarzen Flecken in dunkler Erde
        // Rasterpunkte im Schatten, 45 Grad gedreht
        float2 r = mul(float2x2(.7071, -.7071, .7071, .7071), i.positionCS.xy) / (_StilMass.y / 1080 * 7); r = frac(r) - .5;
        c *= 1 - .22 * (1 - smoothstep(.12, .3, l)) * (1 - smoothstep(.22, .34, length(r)));
        float tusche = max(Kante(p, b), .6 * Kante(p, b * 2)), schein, gruen;
        if (_StilNeon.x > 0 && tusche > .01) tusche *= 1 - .8 * _StilNeon.x * Gewirr(p, b, schein, gruen); // jeder Halm mit Tusche umrandet wäre nur noch schwarz
        return float4(SRGBToLinear(lerp(c, float3(.035, .03, .05), tusche)), 1);
    }
    float4 fragNeon(Varyings i) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
        int2 p = int2(i.positionCS.xy); int b = max(1, (int)round(_StilMass.y / 1080));
        float weit = Weit(p), schein, gruen;
        // Hüfthohes Gras: Große Halme nah vor der Kamera erkennt nur ein weiterer Suchkreis. Waffe und Hände (unter 1,2 m) bleiben, wie sie sind
        int kreis = _StilNeon.w > 0 && weit > 1.2 ? (int)round(clamp(16 / weit, 1, 4)) : 1;
        float wirr = Gewirr(p, b * kreis, schein, gruen); schein /= kreis * kreis; // sonst liegt um jeden nahen Rand ein breiter Schein
        float3 c = saturate(Hol(p)); float l = Luminance(c), scharf = Kante(p, b);
        // In Laub und Gras leuchtet fast nichts, sonst geht der Weg im Funkeln unter
        float ruhig = 1 - _StilNeon.x * wirr;
        ruhig *= 1 - .88 * _StilNeon.w * gruen * smoothstep(1.2, 1.6, weit);
        // Lebende Gegner in Rot: Türkis und Pink sind die Welt, Rot ist Gefahr
        float feind = 0;
        if (_StilGegnerDa > 0)
        {
            int2 g = int2(_StilMass.xy) - 1; int d = b * 2;
            feind = max(LOAD_TEXTURE2D_X(_StilGegner, p).r, max(max(LOAD_TEXTURE2D_X(_StilGegner, min(p + int2(d, 0), g)).r, LOAD_TEXTURE2D_X(_StilGegner, max(p - int2(d, 0), 0)).r),
                max(LOAD_TEXTURE2D_X(_StilGegner, min(p + int2(0, d), g)).r, LOAD_TEXTURE2D_X(_StilGegner, max(p - int2(0, d), 0)).r)));
            ruhig = max(ruhig, feind);
        }
        float3 strich = lerp(float3(.05, .85, 1), float3(1, .12, .75), smoothstep(8, 45, weit)); strich = lerp(strich, float3(1, .07, .06), feind);
        float3 aus = lerp(l * float3(.16, .13, .34), c * .42, .38); // Nacht, aber die Farben der Dinge bleiben erkennbar
        aus += c * smoothstep(.55, .95, l) * .6 + strich * (scharf * .95 + schein * .5) * ruhig;
        aus = lerp(aus, max(aus, float3(.2, .008, .015) + l * float3(.6, .05, .05)), feind);
        // Was selbst leuchtet, behält seine Farbe, ohne den Weißanteil der hellen Belichtung: Leuchtspuren, Feuer, Lampen
        float hoch = max(1e-3, max(c.r, max(c.g, c.b))), tief = min(c.r, min(c.g, c.b));
        // Sonnige rote Erde ist auch satt und hell, soll aber nicht glitzern: Orange zählt nur schwach. Lichtbahnen und Leuchtkanten sind deshalb gelb statt orange
        float erde = step(c.b, c.g) * smoothstep(.2, .3, c.g / hoch) * (1 - smoothstep(.62, .76, c.g / hoch));
        aus = lerp(aus, saturate(c - tief * .93) * 1.5, _StilNeon.y * (1 - .75 * erde) * smoothstep(.65, .92, hoch) * smoothstep(.25, .5, (hoch - tief) / max(hoch, 1e-3)));
        // Heller Tageshimmel wird Nacht, die Wolken bleiben als violetter Schimmer, ferne Berge als Umriss davor
        float himmel = _StilNeon.z * max(step(_ProjectionParams.z * .95, weit), .8 * smoothstep(150, 500, weit));
        aus = lerp(aus, l * l * float3(.11, .035, .20) + float3(.010, .007, .032), himmel);
        return float4(saturate(aus), 1);
    }
    // Gegner ausstanzen: nur, was wirklich zu sehen ist. Verglichen wird mit der Tiefe des fertigen Bildes, darum braucht es keinen Tiefenpuffer
    struct GegnerEin { float3 ort : POSITION; };
    struct GegnerAus { float4 positionCS : SV_POSITION; };
    GegnerAus vertGegner(GegnerEin e) { GegnerAus a; a.positionCS = TransformWorldToHClip(TransformObjectToWorld(e.ort)); return a; }
    float4 fragGegner(GegnerAus a) : SV_Target { float w = a.positionCS.w; clip(Weit(int2(a.positionCS.xy)) + .12 + w * .015 - w); return 1; }
    float4 fragHoch(Varyings i) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
        return float4(LOAD_TEXTURE2D_X(_StilQuelle, uint2(i.positionCS.xy) / (uint)_StilMass.z).rgb, 1);
    }
    float4 fragDunst(Varyings i) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
        float tiefe = LoadCameraDepth(uint2(i.positionCS.xy));
        PositionInputs o = GetPositionInput(i.positionCS.xy, _ScreenSize.zw, tiefe, UNITY_MATRIX_I_VP, UNITY_MATRIX_V);
        float3 blick = -GetWorldSpaceNormalizeViewDir(o.positionWS), flach = SafeNormalize(float3(blick.x, .06, blick.z));
        // Der Himmel verschwindet nur am Horizont, dort hat er dann genau die Farbe des Dunstes
        float a = tiefe == UNITY_RAW_FAR_CLIP_VALUE ? 1 - smoothstep(.02, .22, blick.y) : smoothstep(_StilDunst.x, _StilDunst.y, length(o.positionWS));
        return float4(max(EvaluateAmbientProbe(flach), 0) * _StilDunst.w * GetCurrentExposureMultiplier(), a * _StilDunst.z);
    }
    ENDHLSL
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" }
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            Name "Retro"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment fragRetro
            ENDHLSL
        }
        Pass
        {
            Name "Comic"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment fragComic
            ENDHLSL
        }
        Pass
        {
            Name "Neon"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment fragNeon
            ENDHLSL
        }
        Pass
        {
            Name "Hoch"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment fragHoch
            ENDHLSL
        }
        Pass
        {
            Name "Dunst" Blend SrcAlpha OneMinusSrcAlpha ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment fragDunst
            ENDHLSL
        }
        Pass
        {
            Name "Gegner"
            HLSLPROGRAM
            #pragma vertex vertGegner
            #pragma fragment fragGegner
            ENDHLSL
        }
    }
}
