// Grafik-Einstellungen der Werkstatt (Reiter „Stil & Grafik“): Zeilen, Profile (Spiel-Arten) und Umrechnung in PREFS (src/kit/prefs.js).
// Werte-Modell: Standard einer Zeile = Wert des Profils (Spiel-Standard aus game.js `graphics` oder Jonis Profil-Wahl);
// Jonis eigene Änderungen liegen getrennt ('spielwerk-grafik-eigen') und schlagen das Profil → gelber Strich.
const AUTO3 = [['auto', 'Auto', 'Wie Grafikstufe und Stil'], ['on', 'An'], ['off', 'Aus']]
const pct = (key, label, min, max, hint, search, step = 5) => ({ key, label, min, max, step, unit: '%', def: 100, hint, search })

export const GFX_GROUPS = ['Auflösung & Kanten', 'Licht & Schatten', 'Nebel & Sicht', 'Kamera-Effekte', 'Farbe', 'Details']
const G = GFX_GROUPS
export const GFX_ROWS = [
  // Auflösung & Kanten
  { group: G[0], key: 'scale', label: 'Render-Auflösung', type: 'choice', def: 'auto', options: [['auto', 'Auto', 'Wie die Grafikstufe (Kino: volle Auflösung + TAA)'], ['100', 'Nativ 100 %'], ['67', 'Qualität 67 %', 'Hochskalieren: kaum zu sehen, deutlich schneller'], ['58', 'Ausgewogen 58 %'], ['50', 'Leistung 50 %'], ['33', 'Ultra-Leistung 33 %'], ['125', 'Überabtastung 125 %', 'Rechnet größer und verkleinert: glatter, langsamer'], ['150', 'Überabtastung 150 %'], ['200', 'Überabtastung 200 %', 'Für Screenshots']], hint: 'Unter 100 % rechnet das Spiel kleiner und skaliert hoch (FSR 1 oder TAAU), über 100 % feiner als der Bildschirm', search: 'upscaling hochskalieren fsr dlss supersampling auflösung pixel res' },
  { group: G[0], key: 'upscaler', label: 'Hochskalierer', type: 'choice', def: 'auto', options: [['auto', 'Auto', 'TAAU mit TAA, sonst FSR 1'], ['fsr', 'FSR 1', 'AMD FidelityFX: Kanten-scharf hochrechnen + nachschärfen'], ['taau', 'TAAU', 'Sammelt Details über mehrere Bilder (mit TAA)'], ['bilinear', 'Einfach', 'Nur weich vergrößern']], hint: 'Wie das kleiner gerechnete Bild auf volle Größe kommt', search: 'upscaler upscaling hochskalieren fsr taau amd' },
  { group: G[0], key: 'sharp', label: 'Schärfe', min: 0, max: 100, step: 5, unit: '%', def: 0, hint: 'Nachschärfen (RCAS). 0 = nur so viel, wie TAA/FSR brauchen', search: 'sharpen schärfen rcas' },
  { group: G[0], key: 'aa', label: 'Kantenglättung', type: 'choice', def: 'auto', options: [['auto', 'Auto', 'Wie die Grafikstufe'], ['off', 'Aus'], ['fxaa', 'FXAA', 'Schnell'], ['smaa', 'SMAA', 'Schöner, etwas langsamer'], ['taa', 'TAA', 'Zeitlich: ruhigste Kanten, minimal weicher'], ['ssaa', 'SSAA', 'Überabtastung: doppelt so fein rechnen (teuer)']], hint: 'Glättet Treppchen an Kanten', search: 'antialiasing aa taa smaa fxaa ssaa traa' },
  { group: G[0], key: 'pixel', label: 'Pixelgröße (Retro)', type: 'choice', def: 'normal', options: [['fein', 'Fein', 'Rund 360 Bildzeilen: ferne Gegner klarer'], ['normal', 'Normal', 'Rund 250 Bildzeilen'], ['grob', 'Grob', 'Rund 180 Bildzeilen: wie damals am Röhrenfernseher']], hint: 'Wie grob das Bild im Art-Style Retro ist', search: 'retro ps1 pixel auflösung grob fein konsole' },
  { group: G[0], key: 'wackeln', label: 'Wackeln (Retro)', min: 0, max: 200, step: 10, unit: '%', def: 100, hint: 'Wie stark Ecken im Art-Style Retro springen. Im Ego-Shooter bleibt alles nah vor dir ruhig. 0 = aus', search: 'retro ps1 wobble jitter ecken zittern' },
  { group: G[0], key: 'fpsTarget', label: 'Ziel-FPS', type: 'choice', def: 'auto', options: [['auto', 'Auto', 'Unter 40 FPS: Stufe runter'], ['30', '30'], ['60', '60'], ['90', '90'], ['100', '100'], ['120', '120']], hint: 'Festes Ziel passt die automatische Auflösung an (72–100 %, außer Kino und SSAA)', search: 'fps ziel bildrate leistung' },
  // Licht & Schatten
  { group: G[1], key: 'shadows', label: 'Schatten', type: 'choice', def: 'auto', options: [['auto', 'Auto', 'Wie die Grafikstufe'], ['off', 'Aus'], ['1024', '1K', 'Schattenkarte 1024 px'], ['2048', '2K', 'Schattenkarte 2048 px'], ['4096', '4K', 'Schattenkarte 4096 px'], ['8192', '8K', 'Schattenkarte 8192 px, am schärfsten (viel Grafikspeicher)']], hint: 'Schärfe der Schatten. Auto = wie die Grafikstufe (Niedrig: keine). 1K–8K gilt auf jeder Stufe.', search: 'shadow schärfe schattenkarte' },
  { group: G[1], key: 'shadowSoft', label: 'Schatten-Kanten', type: 'choice', def: 'auto', options: [['auto', 'Auto', 'Toon hart, sonst normal, Kino weich'], ['hart', 'Hart'], ['normal', 'Normal', 'PCF'], ['weich', 'Weich', 'PCF mit großem Radius'], ['vsm', 'VSM', 'Sehr weich (Varianz-Schatten)']], hint: 'Wie weich die Schattenränder verlaufen', search: 'soft shadows pcf vsm pcss weich' },
  pct('shadowDist', 'Schatten-Reichweite', 50, 300, 'Wie weit um dich herum Schatten fallen (größer = weiter, aber gröber)', 'shadow distance entfernung'),
  { group: G[1], key: 'csm', label: 'Kaskaden-Schatten', type: 'choice', def: 'auto', options: AUTO3, hint: 'Für große Welten: nah scharf, fern bis ~260 m (3 Schattenkarten). Ohne Lichtstrahlen.', search: 'csm cascaded kaskaden' },
  { group: G[1], key: 'ao', label: 'Ecken-Schatten', type: 'choice', def: 'auto', options: AUTO3, hint: 'Weiche Schatten in Ecken und Ritzen (AO)', search: 'ao gtao umgebungsverdeckung contact kontakt' },
  pct('aoAmt', 'Ecken-Schatten Stärke', 0, 150, 'Wie dunkel Ecken und Kontaktstellen werden', 'ao stärke'),
  { group: G[1], key: 'ssr', label: 'Spiegelungen', type: 'choice', def: 'auto', options: AUTO3, hint: 'Echte Spiegelungen auf Metall, Glas, nassem Boden (SSR). Auto: Ultra/Kino in realistischen Stilen', search: 'ssr reflexion reflections spiegel nass' },
  pct('ssrAmt', 'Spiegelungen Stärke', 0, 150, 'Wie stark Oberflächen spiegeln', 'ssr stärke'),
  { group: G[1], key: 'ssgi', label: 'Indirektes Licht', type: 'choice', def: 'auto', options: AUTO3, hint: 'Licht prallt von Flächen ab und färbt die Umgebung (SSGI). Teuer – Auto nur auf Kino', search: 'gi ssgi global illumination bounce indirekt' },
  pct('giAmt', 'Indirektes Licht Stärke', 0, 200, 'Wie stark das abgeprallte Licht färbt', 'gi stärke'),
  { group: G[1], key: 'rays', label: 'Lichtstrahlen', type: 'choice', def: 'auto', options: AUTO3, hint: 'Sonnenstrahlen im Dunst (God Rays), braucht Schatten', search: 'godrays volumetrisch strahlen licht' },
  pct('raysAmt', 'Lichtstrahlen Stärke', 0, 200, 'Wie dicht die Strahlen sind', 'godrays stärke'),
  pct('sun', 'Sonne', 0, 200, 'Helligkeit der Sonne', 'sonne licht intensität sun'),
  { group: G[1], key: 'sunEl', label: 'Sonnenstand', type: 'choice', def: 'auto', options: [['auto', 'Auto', 'Wie im Spiel'], ['tief', 'Abendsonne', '7°, lange warme Schatten'], ['morgen', 'Morgen', '16°'], ['vormittag', 'Vormittag', '34°'], ['mittag', 'Mittag', '62°, kurze Schatten']], search: 'sonne höhe elevation tageszeit' },
  pct('sky', 'Himmel-Helligkeit', 0, 200, 'Himmel und Umgebungslicht (HDRI)', 'hdri himmel umgebung environment sky'),
  // Nebel & Sicht
  { group: G[2], key: 'view', label: 'Sichtweite', min: 50, max: 250, step: 10, unit: '%', def: 100, hint: 'Wie weit man durch den Dunst sieht', search: 'nebel fog weite draw distance' },
  { group: G[2], key: 'draw', label: 'Sichtgrenze', min: 120, max: 600, step: 10, unit: 'm', def: 600, hint: 'Dahinter wird nichts mehr gezeichnet, davor blendet Dunst weich aus. Spart Leistung für die Nähe. 600 = keine Grenze', search: 'draw distance zeichenweite sichtweite leistung nebel weite' },
  pct('fog', 'Nebel-Dichte', 0, 300, '0 = kein Nebel', 'fog nebel dunst dichte'),
  { group: G[2], key: 'heightFog', label: 'Bodennebel', type: 'choice', def: 'auto', options: AUTO3, hint: 'Zusätzlicher Dunst in Bodennähe (Höhennebel)', search: 'height fog höhennebel boden' },
  { group: G[2], key: 'fogColor', label: 'Nebel-Farbe', type: 'choice', def: 'auto', options: [['auto', 'Auto', 'Wie Stil und Himmel'], ['neutral', 'Grau'], ['warm', 'Warm'], ['kalt', 'Kalt'], ['dunst', 'Dunst-Blau'], ['dunkel', 'Dunkel']], search: 'nebel farbe fog color' },
  // Kamera-Effekte
  { group: G[3], key: 'motion', label: 'Bewegungsunschärfe', type: 'choice', def: 'auto', options: AUTO3, hint: 'Verwischt bei Tempo (Standard nur auf Ultra)', search: 'motion blur' },
  pct('motionAmt', 'Unschärfe-Stärke', 0, 200, 'Wie stark es bei Tempo verwischt (Bewegungsunschärfe)', 'motion blur stärke bewegungsunschärfe'),
  { group: G[3], key: 'dof', label: 'Tiefenunschärfe', type: 'choice', def: 'auto', options: [['auto', 'Auto', 'Kino: dezent, sonst aus'], ['off', 'Aus'], ['dezent', 'Dezent'], ['kino', 'Kino', 'Starker Fokus auf die Spielfigur']], hint: 'Hintergrund unscharf wie bei einer Kamera (im Spiel)', search: 'dof depth of field fokus bokeh' },
  { group: G[3], key: 'bloom', label: 'Glühen', type: 'choice', def: 'auto', options: AUTO3, hint: 'Helle Stellen strahlen (Bloom)', search: 'bloom' },
  pct('bloomAmt', 'Glühen Stärke', 0, 300, 'Wie stark helle Stellen strahlen', 'bloom stärke'),
  pct('bloomThr', 'Glühen ab Helligkeit', 30, 200, 'Kleiner = mehr Stellen glühen', 'bloom schwelle threshold'),
  { group: G[3], key: 'flare', label: 'Linsenreflexe', type: 'choice', def: 'auto', options: AUTO3, hint: 'Lichtflecken in der Linse bei hellen Lichtern (Lens Flare)', search: 'lens flare linse' },
  { group: G[3], key: 'ca', label: 'Farbsäume', min: 0, max: 100, step: 5, unit: '%', def: 0, hint: 'Rot/Blau-Ränder zum Bildrand wie bei echten Linsen (chromatische Aberration)', search: 'chromatic aberration ca linse' },
  { group: G[3], key: 'grain', label: 'Filmkorn & Vignette', type: 'choice', def: 'auto', options: AUTO3, hint: 'Kino-Korn und dunklere Bildränder', search: 'grain film korn' },
  pct('vigAmt', 'Vignette', 0, 200, 'Dunklere Bildränder', 'vignette rand'),
  pct('grainAmt', 'Filmkorn Stärke', 0, 300, 'Wie körnig das Bild ist', 'grain stärke'),
  { group: G[3], key: 'eye', label: 'Auto-Belichtung', type: 'choice', def: 'auto', options: AUTO3, hint: 'Auge passt sich an: dunkel → heller, grell → dunkler (Kino: an)', search: 'eye adaptation exposure belichtung auto' },
  // Farbe
  { group: G[4], key: 'look', label: 'Look', type: 'choice', def: 'auto', options: [['auto', 'Auto', 'Passend zum Art-Style']], hint: 'Farb-Stimmung (wie im Fotomodus)', search: 'look grading lut farbe stimmung' },
  { group: G[4], key: 'tonemap', label: 'Tone-Mapping', type: 'choice', def: 'auto', options: [['auto', 'Auto', 'Wie der Stil (Realistisch: AgX)'], ['agx', 'AgX', 'Natürlich, weiche Lichter'], ['aces', 'ACES', 'Kino-Kontrast, satte Farben'], ['neutral', 'Neutral', 'Khronos PBR Neutral: Farben bleiben echt'], ['cineon', 'Filmisch', 'Cineon-Filmkurve'], ['reinhard', 'Reinhard', 'Weich, flach'], ['linear', 'Linear', 'Ohne Kurve']], hint: 'Wie helles Licht auf den Bildschirm passt', search: 'tonemapping agx aces filmic hdr' },
  { group: G[4], key: 'ev', label: 'Belichtung', min: -2, max: 2, step: 0.1, unit: 'EV', def: 0, digits: 1, hint: 'Heller oder dunkler in Blendenstufen', search: 'exposure belichtung helligkeit' },
  pct('contrast', 'Kontrast', 50, 150, null, 'contrast kontrast'),
  pct('saturation', 'Sättigung', 0, 200, null, 'saturation sättigung farbe'),
  { group: G[4], key: 'temp', label: 'Farbtemperatur', min: -100, max: 100, step: 5, def: 0, hint: 'Minus = kühler (blau), plus = wärmer (gelb)', search: 'temperatur weißabgleich warm kalt' },
  { group: G[4], key: 'tint', label: 'Tönung', min: -100, max: 100, step: 5, def: 0, hint: 'Minus = grüner, plus = magenta', search: 'tint tönung' },
  { group: G[4], key: 'styleFx', label: 'Stil-Effekte', type: 'choice', def: 'auto', options: AUTO3, hint: 'Tusche-Kanten, Raster, Papier, Ölbild, Retro-Pixel, Tilt-Shift, Neon-Kanten – je nach Art-Style', search: 'stil outline kanten tusche pixel retro aquarell comic ölbild kuwahara tilt-shift miniatur' },
  // Details
  { group: G[5], key: 'aniso', label: 'Texturfilter', type: 'choice', def: 'auto', options: [['auto', 'Auto', 'Wie die Grafikstufe'], ['1', 'Aus'], ['2', '2×'], ['4', '4×'], ['8', '8×'], ['16', '16×', 'Am schärfsten auf schrägen Böden']], hint: 'Anisotrope Filterung: Böden bleiben in der Ferne scharf', search: 'anisotrop aniso filter texturen' },
  { group: G[5], key: 'texq', label: 'Texturqualität', type: 'choice', def: 'voll', options: [['voll', 'Voll'], ['halb', 'Halb', 'Spart Grafikspeicher'], ['viertel', 'Viertel']], hint: 'Wirkt für Bilder, die neu geladen werden (Seite neu laden)', search: 'textur qualität vram speicher' },
  { ...pct('relief', 'Boden-Relief', 0, 200, 'Wie plastisch Böden und Wände wirken, dazu feine Zeichnung der Strecke ganz nah', 'normal map relief textur boden struktur nah schärfe'), group: G[5] },
  { ...pct('grass', 'Gras & Steinchen', 0, 300, 'Wie dicht Gras und Steinchen rund um dich stehen (Motorrad)', 'gras grass steine boden dichte vegetation nah'), group: G[5] },
  pct('lod', 'Detail-Entfernung', 25, 300, 'Ab wann Häuser innen und Fahrer vereinfacht werden (LOD)', 'lod detail level entfernung'),
  pct('particles', 'Partikel', 0, 200, 'Menge an Staub, Funken, Rauch', 'partikel staub funken rauch'),
  pct('deco', 'Deko-Dichte', 25, 150, 'Zuschauer, Gras, Blumen, Autos, Bäume (beim nächsten Neustart)', 'deko gras vegetation zuschauer dichte'),
]
for (const r of GFX_ROWS) { r.group ||= G[r.key === 'fog' ? 2 : ['vigAmt', 'grainAmt', 'motionAmt', 'bloomAmt', 'bloomThr'].includes(r.key) ? 3 : ['contrast', 'saturation'].includes(r.key) ? 4 : ['lod', 'particles', 'deco'].includes(r.key) ? 5 : 1]; r.gfx = true }
export const GFX_KEYS = GFX_ROWS.map(r => r.key)
export const GFX_DEF = Object.fromEntries(GFX_ROWS.map(r => [r.key, r.def]))

import { GRADES } from '../kit/looks.js'
GFX_ROWS.find(r => r.key === 'look').options.push(...Object.entries(GRADES).map(([k, g]) => [k, g.name]))

// Profile je Spiel-Art: nur Abweichungen vom neutralen Standard. „auto“-Effekte bleiben an die Grafikstufe gebunden.
export const PROFILES = {
  ausgewogen: { name: 'Ausgewogen', hint: 'Alles nach Grafikstufe', v: {} },
  rennspiel: { name: 'Rennspiel', hint: 'Tempo-Gefühl: Bewegungsunschärfe, Glühen, Ziel 60 FPS', v: { motion: 'on', motionAmt: 130, bloomAmt: 125, fpsTarget: '60', ca: 10, dof: 'off', sharp: 20, vigAmt: 110 } },
  shooter: { name: 'Shooter', hint: 'Klar und direkt: keine Unschärfe, SMAA statt TAA (kein Nachziehen), Ziel 90 FPS für wenig Eingabeverzögerung', v: { motion: 'off', dof: 'off', flare: 'off', aa: 'smaa', upscaler: 'fsr', sharp: 35, bloomAmt: 80, vigAmt: 60, grainAmt: 60, fpsTarget: '90' } },
  huepf: { name: 'Hüpfspiel', hint: 'Hell und bunt: Glühen, weiche Tiefenunschärfe, satte Farben', v: { bloomAmt: 115, saturation: 112, dof: 'dezent', motion: 'off', vigAmt: 70, sky: 110 } },
  strategie: { name: 'Strategie/Übersicht', hint: 'Weite Sicht: lange Schatten-Reichweite, mehr Details, nichts verwischt', v: { motion: 'off', dof: 'off', view: 160, shadowDist: 180, lod: 160, sharp: 25, vigAmt: 50, grainAmt: 50 } },
  foto: { name: 'Foto/Kino', hint: 'Wie ein Film: Tiefenunschärfe, Linsenreflexe, Korn, Auto-Belichtung, TAA', v: { dof: 'kino', flare: 'on', grain: 'on', grainAmt: 130, vigAmt: 130, eye: 'on', aa: 'taa', sharp: 15, motion: 'off', shadowSoft: 'weich', ssr: 'on', rays: 'on' } },
  leistung: { name: 'Leistung', hint: 'Flüssig auf schwachen Geräten: 67 % mit FSR 1, ohne teure Effekte', v: { scale: '67', ao: 'off', ssr: 'off', ssgi: 'off', rays: 'off', motion: 'off', dof: 'off', flare: 'off', shadowSoft: 'hart', particles: 70, deco: 70, lod: 70 } },
  qualitaet: { name: 'Qualität', hint: 'Mehr als die Stufe: Ecken-Schatten, Spiegelungen, Strahlen, weiche Schatten, 16× Filter', v: { ao: 'on', bloom: 'on', ssr: 'on', rays: 'on', shadowSoft: 'weich', aniso: '16', lod: 140, sharp: 15 } },
}
export const profileOf = key => PROFILES[key] ? key : 'ausgewogen'
// Standardwerte eines Profils (+ Extra-Werte aus game.js graphics)
export function profileDefaults(key, extra = {}) {
  const v = { ...GFX_DEF, ...PROFILES[profileOf(key)].v }
  for (const [k, x] of Object.entries(extra || {})) if (k in GFX_DEF && typeof x === typeof GFX_DEF[k]) v[k] = x
  return v
}
// Ansicht-Werte → PREFS des Kits
const PCT = ['shadowDist', 'aoAmt', 'ssrAmt', 'giAmt', 'raysAmt', 'sun', 'sky', 'view', 'fog', 'motionAmt', 'bloomAmt', 'bloomThr', 'ca', 'vigAmt', 'grainAmt', 'contrast', 'saturation', 'lod', 'particles', 'deco', 'sharp', 'relief', 'grass', 'wackeln']
export function toPrefs(v) {
  const p = {}
  for (const k of GFX_KEYS) p[k] = v[k]
  for (const k of PCT) p[k] = v[k] / 100
  p.shadows = v.shadows === 'auto' || v.shadows === 'off' ? v.shadows : +v.shadows
  p.temp = v.temp / 100; p.tint = v.tint / 100
  p.aniso = v.aniso === 'auto' ? 'auto' : +v.aniso
  p.texq = { voll: 1, halb: 0.5, viertel: 0.25 }[v.texq] || 1
  p.scale = v.scale === 'auto' ? 'auto' : +v.scale
  p.fpsTarget = v.fpsTarget === 'auto' ? 'auto' : +v.fpsTarget
  return p
}
// Muss Niedrig trotzdem nachbearbeiten? Nur, wenn Joni selbst etwas dafür gewählt hat (Profile allein nicht).
const ON_KEYS = ['ao', 'bloom', 'motion', 'grain', 'ssr', 'ssgi', 'rays', 'flare', 'eye']
export function lowPipe(own) {
  return ON_KEYS.some(k => own[k] === 'on') || ['fxaa', 'smaa', 'taa'].includes(own.aa) || (own.scale && own.scale !== 'auto' && +own.scale < 100)
    || (own.look && own.look !== 'auto') || (own.tonemap && own.tonemap !== 'auto') || own.styleFx === 'on'
    || ['ev', 'temp', 'tint', 'ca', 'sharp'].some(k => own[k] != null && own[k] !== 0) || ['contrast', 'saturation'].some(k => own[k] != null && own[k] !== 100)
    || (own.dof && own.dof !== 'auto' && own.dof !== 'off')
}
