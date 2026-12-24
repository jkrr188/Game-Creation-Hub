// Bildformeln ohne Unity-Zugriffe: so laufen sie unverändert auch im Kontrollbild (three.js, dort mit float2 = vec2 usw.)
// BILD(uv, lod) liest das Rauschbild: R = runde Wolkenbuckel, G = feines Rauschen, B = grobes Rauschen, alles kachelbar

// Leuchten und bewegte Muster, uv 0…1. art: 0 Schein, 1 Funkelkreuz, 2 Portalwirbel, 3 Wasserfall, 4 Lichtstrahl, 5 Ring, 6 Schleier im Tor
float4 SternMuster(float art, float2 uv, float t, float phase)
{
    float2 p = uv * 2.0 - 1.0; float r = length(p);
    if (art < 0.5) { float a = saturate(1.0 - r); return float4(1.0, 1.0, 1.0, a * a * (0.55 + 0.45 * a)); }
    if (art < 1.5)
    {
        float s = 0.55 + 0.45 * sin(t * 2.6 + phase * 6.28), k = 0.0; s = s * s;
        float c = cos(t * 0.5 + phase * 9.0), q = sin(t * 0.5 + phase * 9.0); p = float2(p.x * c - p.y * q, p.x * q + p.y * c);
        k = saturate(1.0 - abs(p.x) * 26.0 * (0.25 + abs(p.y))) * saturate(1.0 - abs(p.y) * (1.15 + 0.7 * (1.0 - s))) + saturate(1.0 - abs(p.y) * 26.0 * (0.25 + abs(p.x))) * saturate(1.0 - abs(p.x) * (1.15 + 0.7 * (1.0 - s)));
        return float4(1.0, 0.97, 0.88, saturate(k * k + pow(saturate(1.0 - r * 3.2), 3.0)) * (0.25 + 0.75 * s));
    }
    if (art < 2.5)
    {
        // zwei gegenläufige Spiralen aus Rauschen, heller Kern, Rand löst sich in Fäden auf
        float w = atan2(p.y, p.x) / 6.28318, l = log(r + 0.05);
        float a = BILD(float2(w * 2.0 + l * 0.55 - t * 0.06, l * 0.42 + t * 0.22), 0.0).g, b = BILD(float2(w * 3.0 - l * 0.4 + t * 0.05, l * 0.6 + t * 0.34), 0.0).r;
        float arm = 0.5 + 0.5 * sin((w * 5.0 + l * 1.7) * 6.28318 - t * 1.6 + a * 5.0);
        float k = saturate(0.30 + 0.55 * arm * a * 1.6 + 0.35 * b * b), kern = exp(-r * r * 16.0), rand = saturate((0.97 - r - 0.22 * a) * 5.0);
        float3 f = lerp(float3(0.10, 0.30, 0.95), float3(0.30, 0.95, 1.0), k); f = lerp(f, float3(0.85, 0.45, 1.0), saturate(b * 1.5 - 0.55) * 0.75);
        return float4(f * (0.40 + 0.85 * k * k) + float3(0.75, 0.88, 1.0) * kern * 0.45, rand * saturate(k * 1.2 + kern));
    }
    if (art < 3.5)
    {
        // Fäden fallen schneller, je tiefer sie sind; unten zerstäubt das Wasser
        float y = 1.0 - uv.y, f = sqrt(y + 0.05) * 2.4 - t * 0.42;
        float a = BILD(float2(uv.x * 1.3 + phase, f * 0.55), 0.0).g, b = BILD(float2(uv.x * 2.7 - phase, f * 0.9 + 0.3), 0.0).r;
        float rand = saturate((0.5 - abs(uv.x - 0.5)) * 7.0 - 0.9 * a), n = saturate(0.42 + 0.9 * (a * b * 1.7 - 0.22));
        return float4(lerp(float3(0.30, 0.58, 0.78), float3(1.0, 1.0, 1.0), n * n), rand * lerp(0.92, n, saturate(y * 1.4)) * saturate((1.0 - y) * 2.2) * saturate(y * 40.0));
    }
    if (art < 4.5)
    {
        float s = 0.55 + 0.45 * BILD(float2(uv.x * 0.6 + phase + t * 0.006, 0.3), 1.0).g + 0.25 * sin(uv.x * 23.0 + phase * 40.0 + t * 0.1);
        float q = saturate(1.0 - abs(p.x)); return float4(1.0, 1.0, 1.0, q * q * (3.0 - 2.0 * q) * s * saturate(uv.y * 2.4) * saturate((1.0 - uv.y) * 1.5));
    }
    if (art < 5.5) { float q = saturate(1.0 - abs(r - 0.78) * 6.5); return float4(1.0, 1.0, 1.0, q * q * saturate((1.0 - r) * 12.0)); }
    float n1 = BILD(float2(uv.x * 0.5 + sin(t * 0.2) * 0.05, uv.y * 0.6 - t * 0.05), 0.0).g, n2 = BILD(float2(uv.x * 0.9 + 0.4, uv.y * 0.7 - t * 0.09), 0.0).r;
    float2 g = float2(p.x, max(0.0, p.y - 0.34) * 1.52); float bogen = saturate((1.0 - length(g)) * 9.0) * saturate(uv.y * 9.0);
    return float4(lerp(float3(0.16, 0.36, 0.95), float3(0.60, 0.42, 1.0), n1) * (0.35 + 0.9 * n2), bogen * (0.42 + 0.45 * n1));
}

// Wolkenmeer: Höhenbild als Schicht von 0 (oben) bis −dick, der Sehstrahl läuft hindurch und sammelt weiche Dichte.
// von/richtung in Metern, y = 0 ist die Oberseite. Ergebnis: Farbe (mit Deckung verrechnet) und Deckung
float WolkenHoch(float2 q, float t, float lod)
{
    float a = BILD(q / 210.0 + float2(t * 0.0011, t * 0.0006), lod).r, b = BILD(q / 67.0 + float2(-t * 0.002, t * 0.0013), lod).r, c = BILD(q / 640.0 + 0.37, lod).b;
    return saturate(a * 0.62 + b * 0.24 + c * 0.42 - 0.16);
}
float4 Wolkenmeer(float3 von, float3 richtung, float dick, float t, float wackel, float weit, float3 zurSonne, float3 sonne, float3 himmel, float3 tiefe)
{
    float s0 = von.y > 0.0 ? von.y / max(0.0001, -richtung.y) : 0.0, lang = min(dick / max(0.03, -richtung.y), 260.0);
    if (richtung.y > -0.002 && von.y > 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float3 f = float3(0.0, 0.0, 0.0); float deck = 0.0, dt = lang / 24.0, s = s0 + dt * wackel, lod = saturate((s0 - 60.0) / 500.0) * 3.0;
    float vor = pow(saturate(dot(richtung, zurSonne)), 6.0);
    for (int i = 0; i < 24; i++)
    {
        float3 p = von + richtung * s; float h = (WolkenHoch(p.xz, t, lod) - 1.0) * dick, d = h - p.y;
        if (d > 0.0 && p.y < 0.01)
        {
            float a = 1.0 - exp(-d * dt * 0.10);
            float h1 = (WolkenHoch(p.xz + zurSonne.xz * 9.0, t, lod + 0.5) - 1.0) * dick - (p.y + zurSonne.y * 9.0), h2 = (WolkenHoch(p.xz + zurSonne.xz * 26.0, t, lod + 1.0) - 1.0) * dick - (p.y + zurSonne.y * 26.0);
            float licht = exp(-max(0.0, h1) * 0.24 - max(0.0, h2) * 0.13), oben = saturate(1.0 + p.y / dick);
            float3 c = lerp(tiefe, himmel, oben * oben) + sonne * licht * (0.35 + 0.65 * oben) * (0.75 + 1.6 * vor * exp(-d * 0.3));
            f += c * a * (1.0 - deck); deck += a * (1.0 - deck);
        }
        s += dt; if (deck > 0.985) break;
    }
    float fern = 1.0 - smoothstep(weit * 0.35, weit, s0); return float4(f, deck) * fern;
}
