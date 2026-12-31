// Was Pflanzen anders machen als HDRP/Lit: Eckpunkte im Wind, Gras auf dem Gelände, Farbstreuung je Pflanze, weiche Wechsel ohne Kanten.
// Alle Werte ohne eigenes Materialfeld kommen einmal je Bild aus Laufzeit/Gras.cs. Ohne Gras.cs sind sie 0: Dann steht alles still.

float4 _MxWind;        // xy = Richtung, z = Stärke (0…1), w = Zeit in Sekunden
float4 _MxGrasFeld;    // xy = Ecke des Geländes, z = 1 / Kantenlänge, w = Punkte der Höhenkarte je Kante
float4 _MxGrasHub;     // x = tiefster Punkt, y = Höhenspanne, z = Weite der Sicht in Metern, w = Dichte
float4 _MxGrasDruck;   // xyz = Motorrad, w = Reichweite des Fahrtwinds in Metern (0 = in der Luft)
float4 _MxGrasFrei;    // xy = Mitte der Werkstatt, z = bis hier kein Gras, w = ab hier wieder alles; 0 = keine offen (Laufzeit/Boxenplatz.cs)
float4 _MxGrasStaub;   // rgb = mittlere Farbe der losen Erde, a = wie stark sie auf den Halmen liegt
float4 _MxGrasTon;     // rgb = mittlere Farbe der gemalten Wiese: Dorthin läuft das Gras in der Ferne, sonst sähe man, wo es aufhört
TEXTURE2D(_MxGrasHoehe);
TEXTURE2D(_MxGrasMaskeA); // kurz, hoch, trocken, Kraut
TEXTURE2D(_MxGrasMaskeB); // Farn, Blüten, Staub, niedergedrückt
TEXTURE2D(_MxGrasMaskeC); // Nadelstreu, Moos, Heidelbeere, Kleines (Laufzeit/Unterwuchs.cs: Art 8 und 9)

// ---------- Farbstreuung ----------
// Der Ton muss vor der Lichtrechnung in die Grundfarbe, danach wäre das Licht vom Himmel schon mit der alten Farbe verrechnet
static float3 mxTon = 1;
float4 MxGrundfarbe() { return float4(_BaseColor.rgb * mxTon, _BaseColor.a); }
#undef _BaseColor
#define _BaseColor MxGrundfarbe()
// Schnittkante der Deckkraft als Vielfaches der gebauten. Für Bäume bleibt sie überall gleich: Sie fiel einmal bis 240 m auf ein Drittel, da liefen alle Lücken zwischen den Zweigen zu
static float mxSchnitt = 1;
float MxSchnittkante() { return _AlphaCutoff * mxSchnitt; }
#undef _AlphaCutoff
#define _AlphaCutoff MxSchnittkante()
// Nadeln verschwimmen in den kleinen Bildstufen zu Klumpen. Eine Stufe schärfer lesen, das Flimmern glättet die Kantenglättung über die Zeit
#if defined(MX_KARTE)
#define _GlobalMipBias (_GlobalMipBias - .4)
#elif defined(_ALPHATEST_ON) && !defined(MX_GRAS)
#define _GlobalMipBias (_GlobalMipBias - 1)
#endif
#define GetSurfaceAndBuiltinData MxLitOberflaeche
#include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Lit/LitData.hlsl"
#undef GetSurfaceAndBuiltinData

float MxZufall(float2 p) { p = frac(p * float2(.1031, .1130)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }

void GetSurfaceAndBuiltinData(FragInputs input, float3 V, inout PositionInputs posInput, out SurfaceData surfaceData, out BuiltinData builtinData)
{
#if defined(MX_FERN) && SHADERPASS != SHADERPASS_GBUFFER && defined(VARYINGS_NEED_POSITION_WS)
    // Ferne Bäume sind drei gekreuzte Karten. Nur die zugewandte ist zu sehen, die anderen lösen sich auf: Sonst sieht man das Kreuz
    float3 flach = cross(ddx(input.positionRWS), ddy(input.positionRWS));
    // Nur die Richtung in der Ebene zählt: Von unten oder oben gesehen lösten sich sonst alle drei Karten halb auf
    float zu = abs(dot(flach.xz * rsqrt(max(dot(flach.xz, flach.xz), 1e-20)), V.xz * rsqrt(max(dot(V.xz, V.xz), 1e-6))));
    clip(smoothstep(.45, .82, zu) - InterleavedGradientNoise(posInput.positionSS + .5, 0) - .001);
#endif
#ifdef VARYINGS_NEED_COLOR
    mxTon = input.color.rgb;
#ifdef MX_GRAS
    // Aus der Nähe ist kein Halm wie der andere, und jeder sechste ist trocken. Streifen quer durchs Bild des Büschels, input.color.a = 1 nur bei grünem Gras
    float halm = frac(sin(floor(input.texCoord0.x * 260 + 5 * sin(input.texCoord0.y * 37))) * 43758.55), nahe = input.color.a * (1 - saturate((posInput.linearDepth - 5) / 14));
    mxTon *= lerp(1, .78 + .44 * halm, nahe) * lerp(1, float3(2.2, 1.45, 3), .7 * nahe * step(.83, halm));
#endif
#endif
#ifdef MX_GRAS
    mxSchnitt = lerp(1.4, 1, saturate(posInput.linearDepth / 25)); // nah schmalere Halme
#endif
    MxLitOberflaeche(input, V, posInput, surfaceData, builtinData);
#if defined(_ALPHATEST_ON) && !defined(MX_GRAS)
    // Karten mit Blättern und Nadeln haben fast keinen Glanz: Gegen die Sonne malt HDRP sonst jede streifend beschienene Karte weiß.
    // Nur ohne Durchlicht: Mit Durchlicht rechnet HDRP den Glanz am Rand immer voll, dort steht keine Glanzfarbe im Puffer
    surfaceData.materialFeatures |= MATERIALFEATUREFLAGS_LIT_SPECULAR_COLOR;
    surfaceData.specularColor = .001;
    surfaceData.metallic = 0;
#endif
#ifdef MX_KARTE
    surfaceData.materialFeatures |= MATERIALFEATUREFLAGS_LIT_SPECULAR_COLOR;
    surfaceData.specularColor = .001;
    surfaceData.metallic = 0;
#endif
}

// ---------- Wind ----------
// Böen laufen als breite Wellen über das Land, jede Pflanze zittert dazu für sich
float MxBoe(float2 ort)
{
    float laengs = dot(ort, _MxWind.xy), quer = dot(ort, float2(-_MxWind.y, _MxWind.x)), t = _MxWind.w;
    return .55 + .45 * sin(laengs * .055 - t * .8 + 1.4 * sin(quer * .041 + t * .17));
}

// Zeigt eine Normale vom Betrachter weg, rechnet HDRP im Gegenlicht einen Glanz, der jeden Halm weiß macht. Deshalb schaut jede ein wenig herüber
float3 MxZugewandt(float3 normal, float3 stelleRel, float mind = .32) { float3 schau = -normalize(stelleRel + 1e-4); return normalize(normal + schau * max(0, mind - dot(normal, schau))); }

#ifdef MX_GRAS
// ---------- Gras ----------
// uv1 = Wurzel des Büschels im Feld, uv2 = (Zufall, Art; .3 = Flor aus kurzem Gras), uv3 = von–bis in Metern: So weit ist dieses Büschel in dieser Stufe zu sehen.
// Jedes Büschel hat eigene Grenzen, deshalb gibt es nirgends eine Linie, an der die Stufe wechselt
// Mittlere Farbe der Bilder (linear) und Ton in der Nähe je Art: kurz, hoch, trocken, Kraut, Farn, Blüten
static const float3 MX_MITTEL[6] = { float3(.077, .092, .018), float3(.104, .126, .031), float3(.213, .146, .075), float3(.150, .150, .036), float3(.064, .105, .012), float3(.120, .130, .025) };
static const float3 MX_TON[6] = { float3(1.18, 1.10, 1.75), float3(1.00, .90, 1.25), float3(1.02, 1.18, .95), float3(1.05, 1.05, 1), float3(1.15, 1.10, 1.10), float3(1.1, 1.1, 1) };
float MxHoehe(float2 ort)
{
    float2 uv = ((ort - _MxGrasFeld.xy) * _MxGrasFeld.z * (_MxGrasFeld.w - 1) + .5) / _MxGrasFeld.w;
    return _MxGrasHub.x + _MxGrasHub.y * SAMPLE_TEXTURE2D_LOD(_MxGrasHoehe, s_linear_clamp_sampler, uv, 0).r;
}
AttributesMesh ApplyMeshModification(AttributesMesh input, float3 timeParameters)
{
    // Jedes Feld benutzt dasselbe Netz: gespiegelt, gedreht und mit verschobenen Zufallszahlen, sonst stünde alle 8 m dasselbe Büschel
    float feld = MxZufall(round(GetAbsolutePositionWS(TransformObjectToWorld(float3(0, 0, 0))).xz * 2)); float2 platz = input.uv1.xy;
    platz *= float2(feld > .5 ? -1 : 1, frac(feld * 2) > .5 ? -1 : 1); if (frac(feld * 4) > .5) platz = platz.yx;
    float zufall = frac(input.uv2.x + feld * 7.13), zufall2 = frac(zufall * 57.31), art = input.uv2.y;
    float3 wurzelRel = TransformObjectToWorld(float3(platz.x, 0, platz.y)), eckeRel = TransformObjectToWorld(input.positionOS + float3(platz.x - input.uv1.x, 0, platz.y - input.uv1.y));
    float3 lokal = eckeRel - wurzelRel;
    float2 wurzel = GetAbsolutePositionWS(wurzelRel).xz, uv = (wurzel - _MxGrasFeld.xy) * _MxGrasFeld.z;
    float4 a = SAMPLE_TEXTURE2D_LOD(_MxGrasMaskeA, s_linear_clamp_sampler, uv, 0), b = SAMPLE_TEXTURE2D_LOD(_MxGrasMaskeB, s_linear_clamp_sampler, uv, 0);
    bool liegt = art > 5.5; // Nadeln, Laub, Zapfen und Moos: kein Wind, kein Staub, eigene Farben
    float4 c = liegt ? SAMPLE_TEXTURE2D_LOD(_MxGrasMaskeC, s_linear_clamp_sampler, uv, 0) : 0;
    float dichte = (liegt ? (art < 6.5 ? c.r : art < 7.5 ? c.g : art < 8.5 ? c.b : c.a) : art < .5 ? a.r : art < 1.5 ? a.g : art < 2.5 ? a.b : art < 3.5 ? a.a : art < 4.5 ? b.r : b.g) * _MxGrasHub.w;
    bool flor = art > .2 && art < .5; float wiese = art < .5 ? _MxGrasTon.w > 0 && input.uv3.x > 8 ? max(_MxGrasTon.w, .8) : _MxGrasTon.w : 0; /* kurze Karten ab 13 m haben die Farbe des Bodens */ if (flor) dichte = smoothstep(.02, .36, a.r + .5 * (a.g + a.b)) * _MxGrasHub.w; // reicht weiter als die Büschel, so läuft die Wiese in die Erde aus
    if (_MxGrasFrei.w > 0) dichte *= smoothstep(_MxGrasFrei.z, _MxGrasFrei.w, length(wurzel - _MxGrasFrei.xy) + .7 * (zufall2 - .5));
    float weg = length(wurzelRel.xz), ferne = weg / max(1, _MxGrasHub.z);

    // Größe: am Rand eines Flecks klein, zur Kamera hin weg, in der Ferne dünnt es aus. Weiter weg stehen weniger, dafür etwas größere Büschel
    float gross = smoothstep(0, art < .5 && _MxGrasTon.w > .5 ? .45 : .22, dichte - zufall) * (.72 + .56 * zufall2) * smoothstep(.35, 1.1, weg) * saturate(4 * (1 - ferne) - 1.6 * zufall2);
    gross *= (1 + .45 * saturate(weg / 70)) * step(input.uv3.x, weg) * step(weg, input.uv3.y);
    if (gross < .08) { input.positionOS = float3(input.uv1.x, -500, input.uv1.y); input.color = 1; return input; } // alle Ecken in einem Punkt: kostet kein Bild

    // Auf der Erde neben der Bahn stehen nur echte Büschel. Karten sah man dort von schräg oben als grüne Balken und Kreuze: Der Flor schrumpft bis 8 m weg, kurze Büschel aus Karten bleiben ganz fort
    if (art < .5) gross *= 1 - smoothstep(.60, .88, b.b) * (flor ? smoothstep(4, 8, weg) : input.uv3.x > 8 ? 1 - smoothstep(30, 55, weg) : smoothstep(10, 16, weg));
    if (gross < .08) { input.positionOS = float3(input.uv1.x, -500, input.uv1.y); input.color = 1; return input; }

    // Karten (ab 13 m) lehnen schon nach außen. Ganz platt gedrückt lagen sie im Fahrerlager als dunkle Sterne auf dem Boden: Sie geben nur wenig nach
    bool karte = art < 2.5 && input.uv3.x > 8; if (karte) lokal.xz *= 1 - .30 * b.a;
    // Rote Grube (nur dort ist _MxGrasTon.w 0): Karten stehen steiler, wie die Horste daneben. Breit nach außen gelehnt lagen sie von oben als Fladen auf dem Lehm
    bool duerr = !liegt && art < 2.5 && _MxGrasTon.w <= 0; if (duerr && karte) lokal *= float3(.74, 1.12, .74);
    float druck = liegt ? 0 : b.a * (karte ? .4 : 1), hoch = lokal.y, biegt = liegt ? 0 : hoch * hoch / (.35 + hoch), w = zufall * 6.2832;
    lokal *= gross;
    // Jedes Büschel etwas anders gebaut: hoch und schmal bis niedrig und breit. Sonst erkennt man dieselben fünf Formen wieder
    float bau = frac(zufall * 91.3 + feld * 3.7); if (!liegt) { lokal.y *= lerp(.78, 1.24, bau); lokal.xz *= lerp(1.16, .88, bau); }
    lokal.y *= 1 + .8 * wiese * smoothstep(35, 110, weg); // ferne Kuppen behalten einen zerzausten Umriss, sonst sind sie glatt wie gemalt
    // Niedergedrückt am Bahnrand: flach und wirr
    lokal.y *= 1 - .68 * druck * (art < .5 ? .15 + .70 * zufall2 : .6 + .4 * zufall2); // kurzes Gras liegt nicht überall gleich tief, sonst sieht jedes Büschel aus wie ein flacher Stern
    lokal.xz += float2(cos(w * 5), sin(w * 5)) * (biegt * druck * .75 * gross);
    // Wind
    float t = _MxWind.w, kraft = _MxWind.z * MxBoe(wurzel) * (1 + .35 * sin(t * (2.1 + zufall) + w + dot(wurzel, _MxWind.xy) * .7));
    lokal.xz += (_MxWind.xy * kraft * .55 + float2(sin(t * 5.3 + w), cos(t * 4.7 + w)) * .035 * _MxWind.z) * biegt * gross;
    lokal.y -= kraft * kraft * .10 * biegt * gross;
    // Fahrtwind: weicht dem Motorrad aus und duckt sich
    float2 ab = wurzel - _MxGrasDruck.xz; float nah = saturate(1 - length(ab) / max(.01, _MxGrasDruck.w)); nah *= nah;
    lokal.xz += ab / max(.2, length(ab)) * (nah * biegt * 1.1 * gross); lokal.y *= liegt ? 1 : 1 - .55 * nah;

    float2 stelle = wurzel + lokal.xz;
    float3 rel = float3(wurzelRel.x + lokal.x, GetCameraRelativePositionWS(float3(0, MxHoehe(stelle) + (liegt ? .014 : -.03), 0)).y + lokal.y, wurzelRel.z + lokal.z);
    input.positionOS = TransformWorldToObject(rel);
    // Weiches Licht: Halme schauen fast wie der Boden unter ihnen, sonst flimmert die Wiese, und ferne Hänge wären fleckig
    float3 boden = normalize(float3(MxHoehe(wurzel - float2(1, 0)) - MxHoehe(wurzel + float2(1, 0)), 2, MxHoehe(wurzel - float2(0, 1)) - MxHoehe(wurzel + float2(0, 1))));
    float3 normal = normalize(lerp(TransformObjectToWorldNormal(input.normalOS), boden, lerp(art > 7.5 ? .35 : .72, .97, saturate(ferne * 3))));
    // Kurzes Gras dreht sich nur wenig herüber: Mit .32 bekam es bei tiefer Sonne im Gegenlicht gar kein Licht mehr und lag dreimal so dunkel auf dem Boden
    input.normalOS = TransformWorldToObjectNormal(MxZugewandt(normal, rel, art < .5 ? .18 : .32));

    float fleck = .5 + .25 * sin(wurzel.x * .083 + 1.3 * sin(wurzel.y * .061)) + .25 * sin(wurzel.y * .117 + 1.7 * sin(wurzel.x * .047));
    float3 ton = lerp(float3(.80, .96, .72), float3(1.20, 1.08, .84), saturate(fleck * .7 + zufall2 * .3)) * (.86 + .28 * zufall);
    float staub = b.b * _MxGrasStaub.a * (1 - .45 * saturate(lokal.y * 1.6));
    int nr = min(5, (int)(art + .5)); if (liegt) { ton = lerp(1, ton, .5); staub = 0; } else ton *= MX_TON[nr] * (nr > 2 ? lerp(float3(1.30, 1.10, .80), float3(.70, .84, .90), bau) : 1); ton = lerp(ton, _MxGrasStaub.rgb / MX_MITTEL[nr], staub); if (!liegt) ton = lerp(ton, _MxGrasTon.rgb * lerp(float3(.90, .97, .90), float3(1.42, 1.14, .92), saturate(a.b * 1.2)) * (.66 + .30 * fleck + .36 * zufall2) * lerp(float3(1.14, 1.02, .80), float3(.84, .99, 1.02), saturate(fleck * .5 + .5 * bau)) / MX_MITTEL[nr], .94 * smoothstep(.07, .42, ferne) * (nr > 2 ? saturate(4 * _MxGrasTon.w - 1) : 1)); // Im Waldkessel (w = .3) ist die erste Bodenschicht braune Nadelstreu: Farn und Kraut wurden fern grau statt grün
    // In der Grube wächst nichts Grünes: Kurz und Hoch haben grüne Bilder und leuchteten neben den dürren Sträuchern. Alle drei bekommen Stroh bis Graugrün, so hell wie Laufzeit/Trockenbusch.cs, nah wie fern
    if (duerr) ton = lerp(ton, lerp(float3(.122, .102, .056), float3(.190, .140, .068), saturate(.55 * fleck + .60 * zufall2)) * (.84 + .32 * zufall) / MX_MITTEL[nr], lerp(.70, .92, saturate(weg / 28)));
    if (!liegt) {
        // Das kurze Gras war nur .6-mal so hell wie der Boden daneben: So lag jedes Büschel als Fladen darauf. Der Fuß hat jetzt fast die Bodenfarbe, die Spitze behält ihr Grün
        ton = lerp(ton, _MxGrasTon.rgb * lerp(float3(.80, .87, .56), float3(1.06, 1.03, .70), saturate(fleck * .6 + zufall2 * .5)) / MX_MITTEL[nr], wiese * (flor ? .8 : lerp(.85, .62, saturate(hoch * gross * 4))) * lerp(.6, 1, saturate(weg / 18)) * (1 - staub));
        float oben = saturate(hoch * gross * 2.6), nahe = 1 - saturate(ferne * 2.5);
        ton *= lerp(lerp(.68, 1.12, oben), lerp(lerp(.30, .72, max(wiese, art < .5 ? 1.15 * b.a : 0)), 1.12 + .16 * saturate(hoch * gross * 2.6 - 1), oben), nahe); // Fuß dunkel, Spitzen hell
    }
    input.color = float4(ton, !liegt && !duerr && nr < 2 ? 1 - .5 * wiese : 0);
    return input;
}

#elif defined(MX_WALD)
// ---------- Ferner Wald ----------
// Hunderte Bäume in einem Netz: kein Wind, nur die Normalen zum Betrachter gedreht. Sonst leuchtet im Gegenlicht jede zweite Karte weiß
AttributesMesh ApplyMeshModification(AttributesMesh input, float3 timeParameters)
{
    input.normalOS = TransformWorldToObjectNormal(MxZugewandt(TransformObjectToWorldNormal(input.normalOS), TransformObjectToWorld(input.positionOS)));
    input.color = 1;
    return input;
}

#else
// ---------- Bäume, Büsche, Kraut ----------
AttributesMesh ApplyMeshModification(AttributesMesh input, float3 timeParameters)
{
    float3 fussRel = TransformObjectToWorld(float3(0, 0, 0)), rel = TransformObjectToWorld(input.positionOS);
    float2 fuss = GetAbsolutePositionWS(fussRel).xz; float zufall = MxZufall(fuss), zufall2 = frac(zufall * 91.7), hoch = max(0, rel.y - fussRel.y), t = _MxWind.w;
    float boe = MxBoe(fuss), w = zufall * 6.2832, unten = TransformObjectToWorldNormal(input.normalOS).y;
    // Der Stamm neigt sich ab der Mitte ein wenig: 20 m Höhe etwa 25 cm in der Böe. Büsche geben im Verhältnis mehr nach
    float neigt = _MxWind.z * hoch * hoch / (9 + hoch) * .022 * (boe + .45 * sin(t * (.9 + .3 * zufall2) + w));
    rel.xz += _MxWind.xy * neigt;
#if defined(_ALPHATEST_ON) && !defined(MX_FERN) && !defined(MX_KARTE)
    // Zweige und Blätter zittern, außen mehr als am Stamm
    float aussen = saturate(length(rel.xz - fussRel.xz) * .5), p = dot(input.positionOS, float3(2.3, 1.7, 2.9)) + w;
    float3 zittern = float3(sin(t * 2.7 + p), .6 * sin(t * 3.3 + p * 1.3), cos(t * 2.3 + p));
    rel += zittern * (.022 * _MxWind.z * (.35 + .65 * boe) * aussen);
#endif
#ifdef MX_KARTE
    // Bild 4 × 2: acht Ansichten im Abstand von 45 Grad. Die Fläche steht senkrecht und schaut immer zur Kamera, jeder Baum wechselt das Bild an einer etwas anderen Stelle
    float3 zurKamera = normalize(float3(-fussRel.x, 0, -fussRel.z) + float3(1e-4, 0, 0)), blick = TransformWorldToObjectDir(zurKamera);
    float2 gross = float2(length(TransformObjectToWorldDir(float3(1, 0, 0), false)), length(TransformObjectToWorldDir(float3(0, 1, 0), false)));
    float ansicht = floor(atan2(blick.x, blick.z) / (.25 * PI) + .5 + .5 * (zufall2 - .5)); ansicht -= 8 * floor(ansicht / 8);
    bool zweite = input.uv0.x > .4; // die gekreuzte Fläche braucht nur MotocrossLand
    rel = fussRel + float3(-zurKamera.z, 0, zurKamera.x) * (zweite ? 0 : -input.positionOS.x * gross.x) + float3(0, zweite ? 0 : input.positionOS.y * gross.y, 0);
    hoch = max(0, rel.y - fussRel.y); rel.xz += _MxWind.xy * (_MxWind.z * hoch * hoch / (9 + hoch) * .022 * (boe + .45 * sin(t * (.9 + .3 * zufall2) + w)));
    input.uv0.xy += float2(fmod(ansicht, 4) * .25, ansicht > 3.5 ? -.5 : 0);
#endif
    float3 ort = input.positionOS;
#ifdef MX_KARTE
    // Die Karte steht in der Mitte des Baums, sein grobes Schattennetz ringsum: So lag sie halb im eigenen Schatten und war ein schwarzer Scherenschnitt.
    // Sie rückt deshalb auf ihren Sehstrahlen um einen Kronenhalbmesser zur Kamera. Im Bild ändert das nichts, nur der Schatten trifft sie nicht mehr, solange die Sonne nicht genau dahinter steht
    float vor = abs(input.positionOS.x) * gross.x * 1.2;
    input.positionOS = TransformWorldToObject(rel * (1 - vor / max(length(fussRel), vor * 4)));
#else
    input.positionOS = TransformWorldToObject(rel);
#endif
#if defined(MX_FERN) || defined(MX_KARTE)
    // Die Karte bekommt das Licht eines runden Baums: links und rechts zur Seite, in der Mitte zum Betrachter, oben zum Himmel
    float2 schau = -normalize(fussRel.xz + 1e-4), seite = (rel.xz - fussRel.xz) / (1.2 + .12 * hoch);
    float3 rund = normalize(float3(seite * .9 + schau * .75, .62).xzy);
    input.normalOS = TransformWorldToObjectNormal(rund);
#elif defined(_ALPHATEST_ON)
    // Zweige schauen mehr nach oben als ihr Netz: Mit der Sonne im Rücken waren Kronen sonst mintweiß, im Schatten schwarz. So bekommen alle Seiten Licht vom Himmel
    input.normalOS = TransformWorldToObjectNormal(MxZugewandt(normalize(TransformObjectToWorldNormal(input.normalOS) + float3(0, .28 * smoothstep(1.5, 5, input.positionOS.y), 0)), rel));
#endif
    float3 ton = lerp(float3(.82, .93, 1.02), float3(1.17, 1.05, .86), zufall) * (.78 + .42 * zufall2);
#if defined(_ALPHATEST_ON) && !defined(MX_FERN) && !defined(MX_KARTE)
    // Innen in der Krone ist es dunkel, und kein Zweig ist so hell wie der nächste: Sonst wird der Baum in der Mitte der Entfernung eine grüne Fläche. Büsche und Kraut sind dafür zu klein
    float3 k = ort * 1.9 + zufall * 17; float zweig = sin(k.x + 1.7 * sin(k.y * 1.3)) * sin(k.z * 1.1 + 1.3 * sin(k.x * .7)) + .6 * sin(k.y * 2.7 + 2 * sin(k.z)), gross = smoothstep(2.5, 6, ort.y);
    // Dunkler Kern: Was hinter dem Stamm hängt, sieht man nur durch die Lücken, dort und unter den Ästen ist Schatten. Im Gegenlicht war die Krone sonst durch und durch gleich hell
    float2 weit = rel.xz - fussRel.xz; float hinten = smoothstep(-.6, 1.8, dot(weit, normalize(fussRel.xz + 1e-4)));
    ton *= lerp(1, lerp(.44, 1.05, smoothstep(0, 2.1, length(ort.xz))) * (1 + .26 * zweig) * lerp(1, .48, hinten) * lerp(.72, 1, smoothstep(-.5, .4, unten)), gross);
#endif
    input.color = float4(_MxGrasHub.w > 0 ? ton : 1, 1);
    return input;
}
#endif
