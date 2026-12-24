// Schreibt die Level von Sternensprung nach unity/GameCreationHub/Assets/Daten/sternensprung/<id>.json.
// Quelle: games/sternensprung (Browser) und tools/unity/sternensprung-finale.mjs (nur Unity). Danach neu bauen und sterntest laufen lassen.
//   node tools/unity/export-sternensprung.mjs
// Browser: rechtshändig, −z ist vorn. Unity: linkshändig, +z ist vorn → z und alle Drehungen wechseln das Vorzeichen.
import { mkdirSync, writeFileSync, existsSync } from 'node:fs'
import { dirname, join } from 'node:path'
import { fileURLToPath, pathToFileURL } from 'node:url'
import { inseln } from '../../games/sternensprung/level/inseln.js'
import { wolken } from '../../games/sternensprung/level/wolken.js'
import { turm } from '../../games/sternensprung/level/turm.js'
import { kampagne } from '../../games/sternensprung/kampagne.js'

const hier = dirname(fileURLToPath(import.meta.url))
const ziel = join(hier, '../../unity/GameCreationHub/Assets/Daten/sternensprung')
const rund = v => Math.round(v * 1e4) / 1e4 + 0 || 0
const V = ([x = 0, y = 0, z = 0] = []) => ({ x: rund(x), y: rund(y), z: rund(-z) })
const breite = ([x = 0, y = 0, z = 0]) => ({ x, y, z })
const zufall = seed => { let s = Math.floor(seed * 7919) * 2654435761 % 2147483647 || 1; return () => (s = s * 16807 % 2147483647) / 2147483647 }

/** Listen { bis, n, bogen } in einzelne Teile auflösen (Brücken behalten ihr Ende) */
function ausrollen(teile) {
  const aus = []
  for (const t of teile) {
    if (!(t.bis && t.n > 1 && t.typ !== 'bruecke')) { aus.push(t); continue }
    for (let i = 0; i < t.n; i++) {
      const u = i / (t.n - 1)
      const pos = t.pos.map((a, k) => a + (t.bis[k] - a) * u)
      pos[1] += (t.bogen || 0) * 4 * u * (1 - u)
      aus.push({ ...t, pos, bis: undefined, n: undefined })
    }
  }
  return aus
}

/** Insel-Rand: Kreis (r) oder abgerundetes Rechteck (size) mit leichten Wellen */
function umriss(t, rnd) {
  const N = Math.max(t.r || 0, ...(t.size || [0])) > 12 ? 56 : 40
  const ph = [rnd() * 6.3, rnd() * 6.3, rnd() * 6.3], welle = t.wellig ?? 0.05
  return Array.from({ length: N }, (_, i) => {
    const a = i / N * Math.PI * 2
    let r = t.r || 6
    if (t.size) {
      const w = t.size[0] / 2, d = (t.size[1] ?? t.size[0]) / 2
      r = (Math.abs(Math.cos(a) / w) ** 4 + Math.abs(Math.sin(a) / d) ** 4) ** -0.25
    }
    return rund(r * (1 + welle * (0.5 * Math.sin(3 * a + ph[0]) + 0.3 * Math.sin(5 * a + ph[1]) + 0.2 * Math.sin(9 * a + ph[2]))))
  })
}

function baustein(t, rnd) {
  const b = { art: t.typ, pos: V(t.pos), gier: rund(-(t.yaw || 0)) }
  const bewegt = !!(t.weg?.length || t.dreh)
  if (t.weg?.length) Object.assign(b, { weg: t.weg.map(V), tempo: t.tempo ?? 2.5, rund: !!t.rund, phase: t.start ?? 0 })
  if (t.dreh) b.dreh = -t.dreh
  switch (t.typ) {
    case 'insel':
      b.r = t.r || Math.max(...t.size) / 2
      b.umriss = umriss(t, rnd)
      b.tiefe = rund(t.tiefe ?? Math.max(3, b.r * 0.95))
      b.gras = true
      break
    case 'block': case 'wackel': case 'band': {
      const standard = { block: [3, 1, 3], wackel: [2.6, 0.6, 2.6], band: [2.4, 0.5, 8] }[t.typ]
      b.groesse = breite(t.size || standard)
      b.mat = t.mat || { wackel: 'wackel', band: 'metall' }[t.typ] || (bewegt ? 'metall' : 'stein')
      b.gras = t.typ === 'block' && (t.gras ?? b.mat === 'stein')
      if (t.typ === 'band') b.tempo = t.tempo ?? 3
      if (t.typ === 'wackel') Object.assign(b, { halt: t.halt ?? 0.55, zurueck: t.zurueck ?? 3 })
      break
    }
    case 'scheibe':
      Object.assign(b, { r: t.r || 1.8, hoehe: t.h || 0.6, mat: t.mat || (bewegt ? 'metall' : 'stein') })
      b.gras = b.mat !== 'metall' && (t.gras ?? true)
      break
    case 'bruecke':
      b.bis = V(t.bis.map((v, k) => v - t.pos[k])); b.breite = t.breite || 1.8; b.mat = 'holz'
      break
    case 'trampolin': b.r = t.r || 1.1; b.kraft = t.kraft ?? 7; break
    case 'stacheln': { const [w, d] = t.size || [3, 3]; b.groesse = { x: w, y: 0.2, z: d }; break }
    case 'balken': Object.assign(b, { laenge: t.laenge || 7, hoehe: t.hoehe ?? 0.9, dreh: -(t.dreh ?? 70) }); break
    case 'deko': b.sorte = t.art || 'baum'; b.s = t.s || 1; break
  }
  return b
}

const WEG = ['insel', 'block', 'scheibe', 'band', 'wackel', 'bruecke', 'trampolin', 'checkpoint', 'ziel']
/** Bäume, Felsen und Pilze am Rand der Inseln: nie auf Wegen, neben Sternen oder Fahnen */
function deko(teile, quelle, start, rnd) {
  const aus = []
  const fern = (a, b) => Math.hypot(a.x - b.x, a.z - b.z)
  const meide = [{ p: start, r: 2.5 }]
  for (const b of teile) {
    if (b.art === 'insel') continue
    const r = { stern: 1.4, muenze: 1.4, ziel: 3.5, balken: (b.laenge || 0) / 2 + 1 }[b.art] ?? 2.4
    meide.push({ p: b.pos, r })
    if (b.art === 'bruecke') meide.push({ p: { x: b.pos.x + b.bis.x, y: b.pos.y + b.bis.y, z: b.pos.z + b.bis.z }, r: 2.4 })
  }
  const weg = [start, ...teile.filter(b => WEG.includes(b.art)).map(b => b.pos)]
  const wegAbstand = p => {
    let m = 1e9
    for (let i = 1; i < weg.length; i++) {
      const a = weg[i - 1], b = weg[i], dx = b.x - a.x, dz = b.z - a.z, l2 = dx * dx + dz * dz || 1
      if (Math.sqrt(l2) > 40 || (Math.abs(a.y - p.y) > 4 && Math.abs(b.y - p.y) > 4)) continue
      const u = Math.min(1, Math.max(0, ((p.x - a.x) * dx + (p.z - a.z) * dz) / l2))
      m = Math.min(m, Math.hypot(p.x - a.x - dx * u, p.z - a.z - dz * u))
    }
    return m
  }
  teile.forEach((insel, n) => {
    if (insel.art !== 'insel' || quelle[n]?.deko === false) return
    const frei = (p, r) => meide.every(m => Math.abs(m.p.y - p.y) > 3 || fern(m.p, p) > m.r + r)
    const ort = (von, bis) => {
      const i = Math.floor(rnd() * insel.umriss.length), a = i / insel.umriss.length * Math.PI * 2
      const r = insel.umriss[i] * (von + rnd() * (bis - von))
      return { x: rund(insel.pos.x + Math.cos(a) * r), y: insel.pos.y, z: rund(insel.pos.z + Math.sin(a) * r) }
    }
    const dazu = (sorte, pos, s) => aus.push({ art: 'deko', pos, gier: rund(rnd() * 360), sorte, s: rund(s) })
    const r0 = quelle[n].size ? Math.min(...quelle[n].size) / 2 : insel.r, flaeche = Math.PI * r0 * r0
    const baeume = quelle[n].baeume ?? Math.min(5, Math.floor(flaeche / 45)), da = []
    for (let i = 0; i < 60 && da.length < baeume; i++) {
      const p = ort(0.5, 0.82)
      if (!frei(p, 1.4) || wegAbstand(p) < 3.2 || da.some(q => fern(p, q) < 3)) continue
      da.push(p)
      dazu(quelle[n].baumart || (rnd() < 0.25 ? 'kirsche' : rnd() < 0.35 ? 'tanne' : 'baum'), p, 0.8 + rnd() * 0.5)
    }
    for (let i = 0; i < Math.round(flaeche / 70) + 1; i++) {
      const p = ort(0.6, 0.88)
      if (frei(p, 0.8) && wegAbstand(p) > 2 && da.every(q => fern(p, q) > 1.6)) { da.push(p); dazu('fels', p, 0.6 + rnd() * 0.7) }
    }
    const p = ort(0.5, 0.8)
    if (rnd() < 0.6 && frei(p, 0.8) && wegAbstand(p) > 1.6 && da.every(q => fern(p, q) > 1.4)) dazu('pilz', p, 0.8 + rnd() * 0.6)
  })
  return aus
}

function exportiere(L, { id, name, ort, text, stimmung, soll }, seed) {
  const rnd = zufall(seed), quelle = ausrollen(L.teile)
  const teile = quelle.map(t => baustein(t, rnd))
  const start = V(L.start)
  teile.push({ art: 'ziel', pos: V(L.ziel), gier: rund(-(L.zielYaw ?? 0)) })
  teile.push(...deko(teile, quelle, start, zufall(seed + 40)))
  teile.forEach((b, i) => { b.nr = i })
  const min = { x: 1e9, y: 1e9, z: 1e9 }, max = { x: -1e9, y: -1e9, z: -1e9 }
  for (const b of teile) for (const k of ['x', 'y', 'z']) { min[k] = Math.min(min[k], b.pos[k]); max[k] = Math.max(max[k], b.pos[k]) }
  const paar = f => ({ x: rund(f('x')), y: rund(f('y')), z: rund(f('z')) })
  const level = {
    id, name, ort, text, stimmung, soll, start, startGier: rund(-(L.yaw ?? 0)), tief: rund(L.tief ?? min.y - 22),
    mitte: paar(k => (min[k] + max[k]) / 2), ausdehnung: paar(k => max[k] - min[k]), teile,
  }
  mkdirSync(ziel, { recursive: true })
  const kopf = JSON.stringify({ ...level, teile: undefined }).slice(0, -1)
  writeFileSync(join(ziel, id + '.json'), kopf + ',"teile":[\n' + teile.map(b => JSON.stringify(b)).join(',\n') + '\n]}\n')
  const zahl = art => teile.filter(b => b.art === art).length
  console.log(`${id}: ${teile.length} Bausteine, ${zahl('stern')} Sterne, ${zahl('checkpoint')} Checkpoints, ${zahl('deko')} Deko`)
}

const mission = id => {
  const m = kampagne.missionen.find(x => x.id === id), z = m.par.zeit
  return { id, name: m.name, ort: m.ort, text: m.text, soll: [z, Math.round(z * 0.8), Math.round(z * 0.65)] }
}
exportiere(inseln, { ...mission('inseln'), stimmung: 'abendrot' }, 1)
exportiere(wolken, { ...mission('wolken'), stimmung: 'mittag' }, 2)
exportiere(turm, { ...mission('turm'), stimmung: 'daemmerung' }, 3)
const finale = join(hier, 'sternensprung-finale.mjs')
if (existsSync(finale)) {
  const { finale: L, angaben } = await import(pathToFileURL(finale))
  exportiere(L, angaben, 4)
}
