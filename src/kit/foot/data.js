// Zu-Fuß-/Ego-Shooter-Kit: Daten ohne three.js (Spiele und Tests dürfen das direkt importieren).
// Waffen, Aufsätze, Gegner-Werte und footSetup() = fertiger Spec-Baustein inkl. Regler für die Werkstatt-Leiste.

// ---------- Waffen ----------
// rpm = Schuss/min · mag = Magazin · reserve = Ersatzmunition · reload = Nachladezeit (s) · spread = Streuung aus der
// Hüfte (rad) · ads = Streuung beim Zielen · kick = [hoch, seitlich] Rückstoß je Schuss (rad) · recoil = Faktor (Regler)
// range = Reichweite (m) · falloff = [ab m, bis m, Rest-Faktor] · fov = Sichtfeld beim Zielen · mobility = Lauftempo-Faktor
export const WEAPONS = {
  pistole: { short: 'Pistole', name: 'Pistole', type: 'hitscan', dmg: 26, rpm: 420, modes: ['semi'], mag: 12, reserve: 72, reload: 1.35, spread: 0.014, ads: 0.004, kick: [0.026, 0.008], recoil: 1, range: 90, falloff: [20, 60, 0.6], fov: 58, adsTime: 0.14, mobility: 1, pellets: 1, sound: 'pistole' },
  gewehr: { short: 'Gewehr', name: 'Sturmgewehr', type: 'hitscan', dmg: 23, rpm: 680, modes: ['auto', 'burst', 'semi'], mag: 30, reserve: 150, reload: 2.1, spread: 0.022, ads: 0.0025, kick: [0.014, 0.006], recoil: 1, range: 180, falloff: [35, 110, 0.7], fov: 52, adsTime: 0.2, mobility: 0.93, pellets: 1, sound: 'gewehr' },
  schrotflinte: { short: 'Schrot', name: 'Schrotflinte', type: 'hitscan', dmg: 15, rpm: 72, modes: ['pump'], mag: 6, reserve: 36, reload: 0.5, perShell: true, spread: 0.075, ads: 0.055, kick: [0.07, 0.012], recoil: 1, range: 45, falloff: [8, 28, 0.25], fov: 62, adsTime: 0.18, mobility: 0.95, pellets: 9, sound: 'schrot' },
  scharfschuetze: { short: 'Scharfsch.', name: 'Scharfschützengewehr', type: 'hitscan', dmg: 98, rpm: 46, modes: ['bolt'], mag: 5, reserve: 30, reload: 2.9, spread: 0.06, ads: 0.0002, kick: [0.085, 0.01], recoil: 1, range: 450, falloff: [200, 450, 0.85], fov: 52, adsTime: 0.3, mobility: 0.86, pellets: 1, sound: 'sniper', pierce: 1 },
  granate: { short: 'Granate', name: 'Granate', type: 'grenade', dmg: 130, splash: 6.5, fuse: 2.4, throw: 17, rpm: 70, modes: ['wurf'], mag: 1, reserve: 3, reload: 0.55, spread: 0, ads: 0, kick: [0.01, 0], recoil: 1, range: 0, fov: 70, adsTime: 0.1, mobility: 1, pellets: 1, sound: 'wurf' },
  raketenwerfer: { short: 'Rakete', name: 'Raketenwerfer', type: 'rocket', dmg: 160, splash: 6, speed: 48, rpm: 40, modes: ['semi'], mag: 1, reserve: 5, reload: 3.0, spread: 0.01, ads: 0.003, kick: [0.09, 0.02], recoil: 1, range: 300, fov: 50, adsTime: 0.3, mobility: 0.8, pellets: 1, sound: 'rakete' },
}
export const WEAPON_IDS = Object.keys(WEAPONS)

// ---------- Aufsätze ----------
// fits = passt auf diese Waffen. Wirkung als Faktoren auf die Waffenwerte.
export const ATTACHMENTS = {
  zielfernrohr: { name: 'Zielfernrohr', fits: ['gewehr', 'scharfschuetze', 'pistole'], fov: 0.42, adsTime: 1.35, ads: 0.6 },
  schalldaempfer: { name: 'Schalldämpfer', fits: ['pistole', 'gewehr', 'scharfschuetze'], dmg: 0.9, range: 0.85, loud: 0.3, flash: 0.15, kick: 0.92 },
  erweitertes_magazin: { name: 'Erweitertes Magazin', fits: ['pistole', 'gewehr', 'schrotflinte', 'scharfschuetze'], mag: 1.5, reload: 1.12, mobility: 0.98 },
  griff: { name: 'Griff', fits: ['gewehr', 'schrotflinte', 'raketenwerfer'], kick: 0.62, spread: 0.85 },
  laser: { name: 'Laser', fits: ['pistole', 'gewehr', 'schrotflinte'], spread: 0.6 },
}
export const ATTACHMENT_IDS = Object.keys(ATTACHMENTS)
// Scharfschützengewehr hat das Fernrohr ab Werk (in loadout abschaltbar)
const FACTORY = { scharfschuetze: { zielfernrohr: true } }

// Aufsätze einer Waffe aus spec.loadout: { gewehr: { griff: true } } oder { gewehr: ['griff'] }
export function attachmentsOf(spec, id) {
  const l = spec?.loadout?.[id], on = { ...FACTORY[id] }
  if (Array.isArray(l)) for (const a of l) on[a] = true
  else if (l && typeof l === 'object') Object.assign(on, l)
  return ATTACHMENT_IDS.filter(a => on[a] && ATTACHMENTS[a].fits.includes(id))
}

// Fertige Werte einer Waffe: Tabelle + spec.weapons[id] + Aufsätze. Wird bei jedem Schuss neu gelesen (Regler live).
export function weaponStats(spec, id) {
  const base = WEAPONS[id]; if (!base) return null
  const w = { id, ...base, ...spec?.weapons?.[id] }
  w.kick = [...(Array.isArray(w.kick) ? w.kick : base.kick)]
  w.attach = attachmentsOf(spec, id)
  w.loud = 1; w.flash = 1; w.scope = false; w.laser = false
  for (const a of w.attach) {
    const A = ATTACHMENTS[a]
    for (const k of ['dmg', 'range', 'adsTime', 'ads', 'spread', 'reload', 'mobility', 'loud', 'flash']) if (A[k] != null) w[k] *= A[k]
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
    { group: 'Waffe', key: `weapons.${main}.rpm`, label: 'Feuerrate', min: 30, max: 1200, step: 10, unit: 'Schuss/min' },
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
    keys: [['W A S D', 'laufen'], ['Maus', 'zielen · links schießen'], ['Maus rechts', 'Kimme/Visier'], ['Leertaste', 'springen'], ['Shift', 'sprinten'], ['C / Strg', 'ducken'], ['R', 'nachladen'], ['1–6 · Rad', 'Waffe'], ['G', 'Granate'], ['B', 'Feuermodus']],
  }
}
function attachHint(a) {
  return { zielfernrohr: 'Mehr Zoom beim Zielen', schalldaempfer: 'Leiser, kaum Mündungsfeuer, etwas weniger Schaden', erweitertes_magazin: '+50 % Schuss, etwas langsamer nachladen', griff: 'Weniger Rückstoß', laser: 'Genauer aus der Hüfte' }[a]
}

// Anzahl wie im Auto-Kit: 3 · '2+wave' · '1+2*wave'
export function evalCount(expr, wave) { if (typeof expr === 'number') return expr; const m = String(expr).match(/^(\d+)\s*\+\s*(?:(\d+)\s*\*\s*)?wave$/); return m ? +m[1] + (+(m[2] || 1)) * wave : 3 }

// ---------- Tageszeit (world.zeit) ----------
// Fertige Stimmungen: Himmel + Sonne + Nacht-Wert (Fenster/Laternen im Bau-Kit). world.sky/world.light ändern einzelne Werte.
export const ZEITEN = {
  tag: { sky: { hdri: 'lib:mittag_wolken', intensity: 1 }, light: { elevation: 38, azimuth: 150, color: 0xfff0dc, intensity: 3.4 }, nacht: 0 },
  abend: { sky: { hdri: 'lib:abendrot', intensity: 0.6, rotateY: 95 }, light: { elevation: 9, azimuth: 35, color: 0xff9c55, intensity: 4.4, exposure: 0.95, fog: 0.5 }, nacht: 0.75 },
  nacht: { sky: { hdri: 'lib:abendrot', intensity: 0.07, rotateY: 95 }, light: { elevation: 32, azimuth: 210, color: 0x8ea6d8, intensity: 0.55, exposure: 1.35, sky: 0x2a3550, fog: 0.6 }, nacht: 1 },
}
