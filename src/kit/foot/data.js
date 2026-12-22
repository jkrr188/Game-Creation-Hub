// Zu-Fuß-/Ego-Shooter-Kit: Daten ohne three.js (Spiele und Tests dürfen das direkt importieren).
// Waffen, Aufsätze, Gegner-Werte und footSetup() = fertiger Spec-Baustein inkl. Regler für die Werkstatt-Leiste.

// ---------- Waffen ----------
// rpm = Schuss/min · mag = Magazin · reserve = Ersatzmunition · reload = Nachladezeit (s) · spread = Streuung aus der
// Hüfte (rad) · ads = Streuung beim Zielen · kick = [hoch, seitlich] Rückstoß je Schuss (rad) · recoil = Faktor (Regler)
// range = Reichweite (m) · falloff = [ab m, bis m, Rest-Faktor] · fov = Sichtfeld beim Zielen · mobility = Lauftempo-Faktor
// push = Stoß der Waffe im Bild (Standard 0,55) · car = Faktor für Schaden an Autos (Standard 1)
export const WEAPONS = {
  pistole: { short: 'Pistole', name: 'Pistole', type: 'hitscan', dmg: 26, rpm: 420, modes: ['semi'], mag: 12, reserve: 72, reload: 1.35, spread: 0.014, ads: 0.004, kick: [0.026, 0.008], recoil: 1, range: 90, falloff: [20, 60, 0.6], fov: 58, adsTime: 0.14, mobility: 1, pellets: 1, sound: 'pistole' },
  gewehr: { short: 'Gewehr', name: 'Sturmgewehr', type: 'hitscan', dmg: 23, rpm: 680, modes: ['auto', 'burst', 'semi'], mag: 30, reserve: 150, reload: 2.1, spread: 0.022, ads: 0.0025, kick: [0.014, 0.006], recoil: 1, range: 180, falloff: [35, 110, 0.7], fov: 52, adsTime: 0.2, mobility: 0.93, pellets: 1, sound: 'gewehr' },
  schrotflinte: { short: 'Schrot', name: 'Schrotflinte', type: 'hitscan', dmg: 15, rpm: 72, modes: ['pump'], mag: 6, reserve: 36, reload: 0.5, perShell: true, spread: 0.075, ads: 0.055, kick: [0.07, 0.012], recoil: 1, range: 45, falloff: [8, 28, 0.25], fov: 62, adsTime: 0.18, mobility: 0.95, pellets: 9, sound: 'schrot' },
  scharfschuetze: { short: 'Scharfsch.', name: 'Scharfschützengewehr', type: 'hitscan', dmg: 98, rpm: 46, modes: ['bolt'], mag: 5, reserve: 30, reload: 2.9, spread: 0.06, ads: 0.0002, kick: [0.085, 0.01], recoil: 1, range: 450, falloff: [200, 450, 0.85], fov: 52, adsTime: 0.3, mobility: 0.86, pellets: 1, sound: 'sniper', pierce: 1 },
  granate: { short: 'Granate', name: 'Granate', type: 'grenade', dmg: 130, splash: 6.5, fuse: 2.4, throw: 17, rpm: 70, modes: ['wurf'], mag: 1, reserve: 3, reload: 0.55, spread: 0, ads: 0, kick: [0.01, 0], recoil: 1, range: 0, fov: 70, adsTime: 0.1, mobility: 1, pellets: 1, sound: 'wurf' },
  mp: { short: 'MP', name: 'Maschinenpistole', type: 'hitscan', dmg: 17, rpm: 900, modes: ['auto', 'semi'], mag: 32, reserve: 192, reload: 1.7, spread: 0.018, ads: 0.0045, kick: [0.0095, 0.006], recoil: 1, range: 100, falloff: [16, 50, 0.55], fov: 58, adsTime: 0.13, mobility: 1.04, pellets: 1, push: 0.36, sound: 'mp' },
  mg: { short: 'MG', name: 'Leichtes MG', type: 'hitscan', dmg: 27, rpm: 620, modes: ['auto'], mag: 80, reserve: 240, reload: 4.2, spread: 0.036, ads: 0.0045, kick: [0.017, 0.009], recoil: 1, range: 220, falloff: [45, 130, 0.75], fov: 56, adsTime: 0.32, mobility: 0.8, pellets: 1, push: 0.7, car: 1.3, sound: 'mg' },
  dmr: { short: 'Präzision', name: 'Präzisionsgewehr', type: 'hitscan', dmg: 52, rpm: 260, modes: ['semi'], mag: 15, reserve: 75, reload: 2.3, spread: 0.035, ads: 0.0009, kick: [0.034, 0.008], recoil: 1, range: 320, falloff: [80, 220, 0.8], fov: 42, adsTime: 0.24, mobility: 0.9, pellets: 1, push: 0.95, car: 1.4, sound: 'dmr' },
  raketenwerfer: { short: 'Rakete', name: 'Raketenwerfer', type: 'rocket', dmg: 160, splash: 6, speed: 48, rpm: 40, modes: ['semi'], mag: 1, reserve: 5, reload: 3.0, spread: 0.01, ads: 0.003, kick: [0.09, 0.02], recoil: 1, range: 300, fov: 50, adsTime: 0.3, mobility: 0.8, pellets: 1, sound: 'rakete' },
}
export const WEAPON_IDS = Object.keys(WEAPONS)

// ---------- Aufsätze ----------
// fits = passt auf diese Waffen · platz = Einbauplatz (je Platz wirkt nur einer). Wirkung als Faktoren auf die Waffenwerte.
export const ATTACHMENTS = {
  zielfernrohr: { name: 'Zielfernrohr', platz: 'Optik', fits: ['gewehr', 'scharfschuetze', 'pistole', 'dmr'], fov: 0.42, adsTime: 1.35, ads: 0.6, hint: 'Mehr Zoom beim Zielen' },
  rotpunkt: { name: 'Rotpunkt', platz: 'Optik', fits: ['gewehr', 'mp', 'mg', 'dmr', 'schrotflinte'], fov: 0.86, adsTime: 0.88, ads: 0.8, hint: 'Freie Sicht, schneller im Visier' },
  schalldaempfer: { name: 'Schalldämpfer', platz: 'Mündung', fits: ['pistole', 'gewehr', 'scharfschuetze', 'mp', 'dmr'], dmg: 0.9, range: 0.85, loud: 0.3, flash: 0.15, kick: 0.92, hint: 'Leiser, kaum Mündungsfeuer, etwas weniger Schaden' },
  muendungsbremse: { name: 'Mündungsbremse', platz: 'Mündung', fits: ['gewehr', 'mp', 'mg', 'dmr', 'scharfschuetze'], kick: 0.68, loud: 1.25, flash: 1.3, hint: 'Viel weniger Rückstoß, aber lauter' },
  erweitertes_magazin: { name: 'Erweitertes Magazin', platz: 'Magazin', fits: ['pistole', 'gewehr', 'schrotflinte', 'scharfschuetze', 'mp', 'mg', 'dmr'], mag: 1.5, reload: 1.12, mobility: 0.98, hint: '+50 % Schuss, etwas langsamer nachladen' },
  schnellmagazin: { name: 'Schnellmagazin', platz: 'Magazin', fits: ['pistole', 'gewehr', 'mp', 'mg', 'dmr', 'scharfschuetze'], reload: 0.68, hint: 'Ein Drittel schneller nachladen' },
  griff: { name: 'Griff', platz: 'Vorderschaft', fits: ['gewehr', 'schrotflinte', 'raketenwerfer', 'mp', 'mg'], kick: 0.62, spread: 0.85, hint: 'Weniger Rückstoß' },
  laser: { name: 'Laser', platz: 'Seite', fits: ['pistole', 'gewehr', 'schrotflinte', 'mp'], spread: 0.6, hint: 'Genauer aus der Hüfte' },
  panzermunition: { name: 'Panzermunition', platz: 'Munition', fits: ['pistole', 'gewehr', 'mp', 'mg', 'dmr', 'scharfschuetze'], dmg: 1.15, car: 2, kick: 1.15, mag: 0.8, hint: '+15 % Schaden, Autos doppelt, kleineres Magazin' },
}
export const ATTACHMENT_IDS = Object.keys(ATTACHMENTS)
// Scharfschützengewehr hat das Fernrohr ab Werk (in loadout abschaltbar)
const FACTORY = { scharfschuetze: { zielfernrohr: true } }

// Aufsätze einer Waffe aus spec.loadout: { gewehr: { griff: true } } oder { gewehr: ['griff'] }
export function attachmentsOf(spec, id) {
  const l = spec?.loadout?.[id], on = {}, werk = FACTORY[id] || {}
  if (Array.isArray(l)) for (const a of l) on[a] = true
  else if (l && typeof l === 'object') Object.assign(on, l)
  // Je Einbauplatz gewinnt der erste gewählte; ein Teil ab Werk gilt nur, wenn es nicht abgeschaltet und der Platz frei ist
  const platz = new Set(), an = new Set()
  for (const src of [on, werk]) for (const a of ATTACHMENT_IDS) {
    const A = ATTACHMENTS[a]
    if (!src[a] || (src === werk && on[a] === false) || !A.fits.includes(id) || platz.has(A.platz)) continue
    platz.add(A.platz); an.add(a)
  }
  return ATTACHMENT_IDS.filter(a => an.has(a))
}

// Fertige Werte einer Waffe: Tabelle + spec.weapons[id] + Aufsätze. Wird bei jedem Schuss neu gelesen (Regler live).
export function weaponStats(spec, id) {
  const base = WEAPONS[id]; if (!base) return null
  const w = { id, ...base, ...spec?.weapons?.[id] }
  w.kick = [...(Array.isArray(w.kick) ? w.kick : base.kick)]
  w.attach = attachmentsOf(spec, id)
  w.loud = 1; w.flash = 1; w.car = w.car ?? 1; w.scope = false; w.laser = false
  for (const a of w.attach) {
    const A = ATTACHMENTS[a]
    for (const k of ['dmg', 'range', 'adsTime', 'ads', 'spread', 'reload', 'mobility', 'loud', 'flash', 'car']) if (A[k] != null) w[k] *= A[k]
    if (A.kick) { w.kick[0] *= A.kick; w.kick[1] *= A.kick }
    if (A.mag) w.mag = Math.round(w.mag * A.mag)
    if (A.fov) w.fov = Math.max(8, w.fov * A.fov)
    if (a === 'zielfernrohr') w.scope = true
    if (a === 'laser') w.laser = true
  }
  w.kick[0] *= w.recoil ?? 1; w.kick[1] *= w.recoil ?? 1
  w.interval = 60 / Math.max(1, w.rpm)
  return w
}

// ---------- Spieler + Gegner (Standardwerte) ----------
export const PLAYER = { hp: 100, speed: 4.4, sprint: 1.6, crouch: 0.5, jump: 5.2, gravity: 15, fov: 75, regen: 9, regenDelay: 5, stamina: 6, height: 1.8, sens: 1 }
export const ENEMY = { hp: 100, damage: 9, accuracy: 0.5, reaction: 0.55, sight: 48, speed: 3.4, burst: 4, cover: true }

// Gegner-Arten: spawnEnemy({ typ: 'schwer' }). hp/tempo/ziel/salve = Faktoren auf spec.enemies · zaeh = geht unter Beschuss
// nicht in Deckung · nah = drängt auf kurze Entfernung · squad = Uniform
export const TYPEN = {
  soldat: { name: 'Soldat' },
  schwer: { name: 'Schwerer', hp: 3.2, tempo: 0.68, ziel: 1.1, salve: 3, zaeh: true, squad: 'schwer', gross: 1.05 },
  sturm: { name: 'Stürmer', hp: 0.75, tempo: 1.4, ziel: 0.8, salve: 1, nah: true, squad: 'sturm' },
  // Schild fängt Kugeln von vorn ab (schild = was er aushält, dreh = rad/s). Lücken: Unterschenkel, Seite, Rücken – und
  // das offene Fenster, sobald er schießt oder schwere Treffer den Schild zur Seite drücken
  schild: { name: 'Schildträger', hp: 1.25, tempo: 0.6, ziel: 0.8, salve: 1, nah: true, zaeh: true, schild: 320, dreh: 1.15, punkte: 2, squad: 'pol_schild' },
  // Einzelschüsse aus der Ferne. Sein Zielfernrohr blitzt vor jedem Schuss eine Sekunde lang auf: Zeit für Deckung
  schuetze: { name: 'Scharfschütze', hp: 0.8, tempo: 0.9, ziel: 1.7, schaden: 2.6, fern: true, vorlauf: 1, punkte: 2, squad: 'pol_schuetze' },
}

// ---------- Baustein für neue Spiele ----------
// footSetup({ main: 'gewehr', weapons: [...], attach: [...] }) → { runtime, camera, player, weapons, loadout, enemies, tune, keys, touchLabels }
// Einfach in den Spec streuen:  defineGame({ title, pitch, style, ...footSetup({ main: 'gewehr' }), world: {...}, on: {...} })
// tune = 12 Regler (Waffe 5 · Aufsätze ≤ 3 · Spieler 3 · Gegner 1; mit eigener attach-Liste bis 4 Aufsätze = 13), jeder key steht mit Standardwert im Ergebnis.
export function footSetup({ main = 'gewehr', weapons = ['pistole', 'gewehr', 'schrotflinte', 'scharfschuetze', 'raketenwerfer', 'granate'], attach, on = [], enemies = true } = {}) {
  if (!weapons.includes(main)) weapons = [main, ...weapons]
  const fits = ATTACHMENT_IDS.filter(a => ATTACHMENTS[a].fits.includes(main))
  // Aufsätze: eingeschaltete (on) zuerst; ohne eigene Liste höchstens 3, damit der Gegner-Regler immer Platz hat (12 Regler)
  const prio = ['griff', 'zielfernrohr', 'schalldaempfer', 'laser', 'erweitertes_magazin']
  const att = [...new Set([...on, ...(attach || prio)])].filter(a => fits.includes(a)).slice(0, attach ? 4 : 3)
  const W = WEAPONS[main]
  const tune = [
    { group: 'Waffe', key: `weapons.${main}.dmg`, label: 'Schaden', min: 5, max: 150, step: 1, hint: `${W.name}: Schaden je Treffer (Kopf ×2)` },
    { group: 'Waffe', key: `weapons.${main}.rpm`, label: 'Feuerrate', min: 30, max: 1200, step: 10, unit: '/min' },
    { group: 'Waffe', key: `weapons.${main}.recoil`, label: 'Rückstoß', min: 0, max: 3, step: 0.05, show: 100, unit: '%' },
    { group: 'Waffe', key: `weapons.${main}.mag`, label: 'Magazin', min: 1, max: 100, step: 1, unit: 'Schuss' },
    { group: 'Waffe', key: `weapons.${main}.reload`, label: 'Nachladen', min: 0.3, max: 5, step: 0.05, unit: 's' },
    ...att.map(a => ({ group: 'Aufsätze', key: `loadout.${main}.${a}`, label: ATTACHMENTS[a].name, type: 'toggle', hint: attachHint(a) })),
    { group: 'Spieler', key: 'player.speed', label: 'Lauftempo', min: 2, max: 9, step: 0.1, show: 3.6, unit: 'km/h' },
    { group: 'Spieler', key: 'player.jump', label: 'Sprungkraft', min: 2, max: 10, step: 0.1, unit: 'm/s' },
    { group: 'Spieler', key: 'player.fov', label: 'Sichtfeld', min: 60, max: 100, step: 1, unit: '°' },
  ]
  if (enemies) tune.push({ group: 'Gegner', key: 'enemies.accuracy', label: 'Treffsicherheit', min: 0, max: 1, step: 0.05, show: 100, unit: '%' })
  const loadout = { weapons: [...weapons], start: main, [main]: Object.fromEntries(att.map(a => [a, on.includes(a)])) }
  return {
    runtime: 'foot', camera: ['ego'],
    player: { ...PLAYER },
    weapons: { [main]: { dmg: W.dmg, rpm: W.rpm, recoil: 1, mag: W.mag, reload: W.reload } },
    loadout,
    enemies: { ...ENEMY },
    tune,
    touchLabels: ['', '', ''],
    keys: [['W A S D', 'laufen'], ['Maus', 'zielen · links schießen'], ['Maus rechts', 'Kimme/Visier'], ['Leertaste', 'springen'], ['Shift', 'sprinten'], ['C / Strg', 'ducken'], ['R', 'nachladen'], ['1–9 · Rad', 'Waffe'], ['G', 'Granate'], ['B', 'Feuermodus']],
  }
}
const attachHint = a => ATTACHMENTS[a].hint

// ---------- Waffenschrank (Taste E) ----------
// spec.loadout.schrank: true (alle Waffen) oder Liste · spec.loadout.max = Waffen gleichzeitig (ohne Granate, Standard 3)
export const schrankIds = spec => { const s = spec?.loadout?.schrank; return s ? (Array.isArray(s) ? s : WEAPON_IDS).filter(id => WEAPONS[id]) : [] }
// Aufsatz ein/aus: der andere auf demselben Platz geht raus. Schreibt spec.loadout[id] als { aufsatz: true|false }
export function setzeAufsatz(spec, id, a, an) {
  const da = attachmentsOf(spec, id), neu = {}
  for (const x of ATTACHMENT_IDS) if (ATTACHMENTS[x].fits.includes(id)) neu[x] = x === a ? an : da.includes(x) && !(an && ATTACHMENTS[x].platz === ATTACHMENTS[a]?.platz)
  spec.loadout[id] = neu
}
// Waffe einpacken/ablegen. Ist die Tasche voll, ersetzt sie die Waffe in der Hand (wie beim Aufheben). → neue Liste
export function packe(liste, id, { max = 3, hand } = {}) {
  const lang = liste.filter(x => WEAPONS[x]?.type !== 'grenade')
  if (liste.includes(id)) return id !== 'granate' && lang.length <= 1 ? liste : liste.filter(x => x !== id)
  if (id === 'granate') return [...liste, id]
  if (lang.length >= max) { const weg = lang.includes(hand) ? hand : lang[lang.length - 1]; return liste.map(x => x === weg ? id : x) }
  return [...lang, id, ...liste.filter(x => WEAPONS[x]?.type === 'grenade')]
}

// Anzahl wie im Auto-Kit: 3 · '2+wave' · '1+2*wave'
export function evalCount(expr, wave) { if (typeof expr === 'number') return expr; const m = String(expr).match(/^(\d+)\s*\+\s*(?:(\d+)\s*\*\s*)?wave$/); return m ? +m[1] + (+(m[2] || 1)) * wave : 3 }

// ---------- Tageszeit (world.zeit) ----------
// Fertige Stimmungen: Himmel + Sonne + Nacht-Wert (Fenster/Laternen im Bau-Kit). world.sky/world.light ändern einzelne Werte.
// Sonne steht am Nordende der Längsstraßen (Blickrichtung der Kampagne): lange Schatten kommen einem entgegen.
// sky.rotateY passt zur Sonne: Leuchten im Bild 'abendrot' steht bei azimuth 52 + rotateY, in 'mittag_wolken' bei 56 + rotateY.
export const ZEITEN = {
  tag: { sky: { hdri: 'lib:mittag_wolken', intensity: 0.85, rotateY: 90 }, light: { elevation: 38, azimuth: 146, color: 0xffe9cc, intensity: 3.6, fog: 2.2, dunst: 0xa39d92 }, nacht: 0 },
  abend: { sky: { hdri: 'lib:abendrot', intensity: 0.62, rotateY: 114 }, light: { elevation: 15, azimuth: 167, color: 0xff8f47, intensity: 6, exposure: 0.95, fog: 3.2, dunst: 0xb8754a }, nacht: 0.75 },
  nacht: { sky: { hdri: 'lib:abendrot', intensity: 0.065, rotateY: 114 }, light: { elevation: 34, azimuth: 215, color: 0x8aa8e8, intensity: 1.7, exposure: 1.35, sky: 0x24304e, fog: 2.4, dunst: 0x1a1c26 }, nacht: 1 },
}

// ---------- Kleinkram, den mehrere Module der Laufzeit teilen ----------
export const MODE_NAMES = { auto: 'Dauerfeuer', burst: 'Feuerstoß', semi: 'Einzelfeuer', pump: 'Pumpe', bolt: 'Repetierer', wurf: 'Wurf' }
export const CAR = { hp: 420, splash: 5.5, dmg: 130 } // Autos aus dem Bau-Kit: unter 50 % qualmen sie, bei 0 brennen sie und explodieren
export const POW = { kill: ['PENG!', 'ZACK!', 'PAFF!', 'WUMMS!'], kopf: ['BÄM!', 'KNACK!'], boom: ['KRAWUMM!', 'KA-BUMM!'] } // Comic-Lautmalerei
const STYLE_SQUAD = { comic: 'comic', neon: 'neon' } // Stile mit eigener Uniform
// Uniform je Stil; Infizierte, Zivilisten, Polizei (pol_…) und Rebellen behalten sie (ihre Stil-Farben stehen in figur.js)
export const squadFor = (sq, style) => sq === 'infected' || sq === 'zivil' || sq === 'rebell' || sq?.startsWith('pol_') || !STYLE_SQUAD[style] ? sq : STYLE_SQUAD[style] + (sq === 'schwer' ? '_schwer' : '')

// ---------- Schwierigkeit (spec.rules.difficulty) ----------
// Faktoren: schaden/genau/reaktion/hp auf die Gegner-Werte, regen auf die Erholung des Spielers (beides wirkt in der
// Laufzeit), anzahl auf Truppgrößen und punkte auf die Wertung (beides liest die Einsatz-Bindung).
export const SCHWIERIGKEIT = {
  leicht: { name: 'Rekrut', schaden: 0.6, genau: 0.7, reaktion: 1.4, hp: 0.85, anzahl: 0.8, regen: 1.5, punkte: 0.8 },
  normal: { name: 'Soldat', schaden: 1, genau: 1, reaktion: 1, hp: 1, anzahl: 1, regen: 1, punkte: 1 },
  schwer: { name: 'Veteran', schaden: 1.4, genau: 1.25, reaktion: 0.7, hp: 1.15, anzahl: 1.25, regen: 0.6, punkte: 1.3 },
}
