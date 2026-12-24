// Gemeinsame Rechnung der Retro-Flächen (StilRetro.shader, StilRetroGelaende.shader): wackelnde Ecken und grobe Bildpunkte.
#ifndef STIL_RETRO_BILD
#define STIL_RETRO_BILD

// Werte für alle Retro-Flächen zugleich, gesetzt von Stil.Schalter
float4 _StilRaster;  // halbe Zahl der Rasterpunkte in x und y, Stärke 0…1, Kantenlänge eines groben Bildpunkts in echten Bildpunkten
float4 _StilWackeln; // ab hier wackeln Ecken, ab hier ganz, ab hier wieder ruhiger, ab hier still (Meter)
float4 _StilFlaeche; // Verzerrung der Bilder 0…1, Kontrast nah, Kontrast fern, Himmelslicht

/// Ecke auf das grobe Bildraster setzen. Hängt nur vom Ort ab: gemeinsame Ecken bleiben zusammen, es entstehen keine Risse
float4 StilEcke(float3 ws)
{
    float4 c = TransformWorldToHClip(ws);
    float w = max(c.w, .5);
    float2 grob = round(c.xy / w * _StilRaster.xy) / max(_StilRaster.xy, 1) * w;
    float k = smoothstep(_StilWackeln.x, _StilWackeln.y, c.w) * (1 - smoothstep(_StilWackeln.z, _StilWackeln.w, c.w));
    c.xy = lerp(c.xy, grob, k * _StilRaster.z);
    return c;
}

/// Gröbste sinnvolle Verkleinerung: so breit wie auf der alten Konsole, in der Ferne passend zum groben Bildpunkt
float StilStufe(float2 uv, float2 groesse, float punkte)
{
    float2 d = max(abs(ddx(uv)), abs(ddy(uv))) * groesse * _StilRaster.w;
    float fern = log2(max(max(d.x, d.y), 1e-4)), klein = log2(max(groesse.x / max(punkte, 1), 1));
    return floor(max(max(fern, klein), 0) + .5);
}

/// uv = richtig, schief = ohne Tiefenausgleich wie auf der PS1. Der Fehler ist auf etwa fünf Bildpunkte begrenzt, sonst schwimmen große Wände
float2 StilPunkt(float2 uv, float2 schief, float2 groesse, float stufe)
{
    float2 n = max(floor(groesse / exp2(stufe)), 1), d = schief - uv;
    uv += d / (1 + abs(d) * n / 5) * _StilFlaeche.x;
    return (floor(uv * n) + .5) / n;
}

/// Nah kräftiger, fern flacher: ferne Wände flimmern nicht, Figuren heben sich ab
float3 StilKontrast(float3 c, float3 mittel, float weit)
{
    return max(mittel + (c - mittel) * lerp(_StilFlaeche.y, _StilFlaeche.z, smoothstep(14, 55, weit)), 0);
}
#endif
