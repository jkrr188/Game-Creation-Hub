// Schreibt die Waffen, Hände und Ärmel des Shooter-Baukastens (src/kit/foot) als Netze für Unity:
// Aufruf über export-waffen.mjs (bündelt diese Datei), Ziel: Assets/Basis/Kampf/Modelle/{waffen.json,waffen.bytes}
// Aufsätze liegen als eigene Teile bei: jedes Teil weiß, bei welchem Aufsatz es da ist ("an") oder fehlt ("ohne").
// Achsen in der Datei: Unity (x rechts, y oben, z vorn). Griffe, Gelenke und Anker sind schon umgerechnet.
import { mkdirSync, writeFileSync } from 'node:fs'
import { gzipSync } from 'node:zlib'
import { join } from 'node:path'
import * as THREE from 'three/webgpu'
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js'
import { Parts } from '../../src/kit/foot/parts.js'
import { teileFein, verdeckung } from '../../src/kit/foot/verdeckung.js'
import { buildGun, buildProjectile } from '../../src/kit/foot/guns.js'
import { createArm, greife, HALTUNGEN } from '../../src/kit/foot/haende.js'
import { WEAPON_IDS, ATTACHMENTS, ATTACHMENT_IDS } from '../../src/kit/foot/data.js'

const ziel = process.env.WAFFEN_ZIEL
const STIL = 'realistic'
const rund = (x, n = 6) => +x.toFixed(n)
const ort = v => [rund(v.x), rund(v.y), rund(-v.z)]
const dreh = q => [rund(-q.x), rund(-q.y), rund(q.z), rund(q.w)]

// ---------- Netze: gleiche Ecken zusammenlegen, z spiegeln, Umlaufsinn drehen ----------
const bloecke = []
let stelle = 0
function schreib(arr) { const b = Buffer.from(arr.buffer, arr.byteOffset, arr.byteLength); const o = stelle; bloecke.push(b); stelle += b.length; return o }
function netz(g, dazu = {}) {
  const P = g.attributes.position, N = g.attributes.normal, U = g.attributes.uv, W = g.attributes.vw, SI = g.attributes.skinIndex, SW = g.attributes.skinWeight
  const idx = g.index ? g.index.array : null, n = idx ? idx.length : P.count
  const karte = new Map(), pos = [], nor = [], uv = [], vw = [], si = [], sw = [], tri = []
  const q = (v, k) => Math.round(v * k)
  for (let i = 0; i < n; i++) {
    const e = idx ? idx[i] : i
    let k = `${q(P.getX(e), 2e5)},${q(P.getY(e), 2e5)},${q(P.getZ(e), 2e5)},${q(N.getX(e), 200)},${q(N.getY(e), 200)},${q(N.getZ(e), 200)},${q(U.getX(e), 2e4)},${q(U.getY(e), 2e4)}`
    if (W) k += `,${q(W.getX(e), 60)},${q(W.getY(e), 60)}`
    if (SI) k += `,${SI.getX(e)},${q(SW.getX(e), 100)}`
    let j = karte.get(k)
    if (j === undefined) {
      karte.set(k, j = pos.length / 3)
      pos.push(P.getX(e), P.getY(e), -P.getZ(e)); nor.push(N.getX(e), N.getY(e), -N.getZ(e)); uv.push(U.getX(e), U.getY(e))
      vw.push(W ? W.getX(e) : 0, W ? W.getY(e) : 1)
      if (SI) for (const f of ['getX', 'getY', 'getZ', 'getW']) { si.push(SI[f](e)); sw.push(SW[f](e)) }
    }
    tri.push(j)
  }
  for (let i = 0; i < tri.length; i += 3) [tri[i + 1], tri[i + 2]] = [tri[i + 2], tri[i + 1]]
  const o = { ...dazu, ecken: pos.length / 3, dreiecke: tri.length / 3, ort: schreib(new Float32Array(pos)) }
  o.normale = schreib(Int8Array.from(nor, x => Math.round(x * 127)))
  while (stelle % 4) { bloecke.push(Buffer.alloc(1)); stelle++ }
  o.uv = schreib(new Float32Array(uv)); o.vw = schreib(Uint8Array.from(vw, x => Math.round(Math.min(1, Math.max(0, x)) * 255)))
  while (stelle % 4) { bloecke.push(Buffer.alloc(1)); stelle++ }
  if (SI) { o.knochen = schreib(Uint8Array.from(si)); o.gewicht = schreib(new Float32Array(sw)) }
  o.index = schreib(new Uint16Array(tri)) // kein Netz hat mehr als 65 535 Ecken
  while (stelle % 4) { bloecke.push(Buffer.alloc(1)); stelle++ }
  return o
}

// ---------- Waffen ----------
// Teile einer Fassung abfangen, bevor sie verschmolzen werden
let fang = null
const altMerged = Parts.prototype.merged
Parts.prototype.merged = function () { if (fang) { fang.push(...this.list.map(p => ({ ...p, g: p.g.clone() }))) } return altMerged.call(this) }
const kennung = p => {
  const a = p.g.attributes.position.array; let h = 0
  for (let i = 0; i < a.length; i++) h = (Math.imul(h, 31) + Math.round(a[i] * 1e5)) | 0
  return `${p.group}|${p.key}|${a.length}|${h}`
}
function fassung(id, a) { fang = []; const gun = buildGun(id, a, STIL); const teile = fang; fang = null; return { teile: teile.map(p => ({ ...p, k: kennung(p) })), gun } }

// Griffpunkte einer Fassung (wie baue() in viewmodel.js)
function griffe(gun) {
  const H = gun.userData.info.hand, G = {}
  for (const k of Object.keys(H)) { const h = H[k]; G[k] = { ...greife(k !== 'rechts' && k !== 'kammer', h.m, h.finger, h.flaeche, h.abstand), haltung: h.haltung } }
  const l = G.links || G.rechts
  const neu = (von, x, y, z, haltung = von.haltung, rx = 0, ry = 0, rz = 0) => ({
    ort: von.ort.clone().add(new THREE.Vector3(x, y, z)), dreh: new THREE.Quaternion().setFromEuler(new THREE.Euler(rx, ry, rz)).multiply(von.dreh), haltung,
  })
  if (!G.links) G.links = neu(l, -0.42, -0.4, 0.2, 'offen')
  const m = G.mag || G.lade || l
  G.gurt = { ort: new THREE.Vector3(-0.17, -0.36, 0.13), dreh: m.dreh.clone().premultiply(new THREE.Quaternion().setFromEuler(new THREE.Euler(-0.5, 0.35, 0.3))), haltung: G.lade ? 'patrone' : 'magazin' }
  if (G.mag) G.unter = neu(G.mag, -0.012, -0.075, 0.012, 'magazin', 0.12, 0, 0.1)
  if (G.lade) G.vorlade = neu(G.lade, -0.045, -0.085, 0.02)
  if (G.spann) G.zug = neu(G.spann, 0, 0, gun.userData.groups.slide ? 0.028 : 0.066)
  G.aus = neu(l, -0.1, -0.06, 0.12, 'kugel', 0.5, 0.2, 0.4); G.hoch = neu(l, -0.13, 0.13, 0.16, 'kugel', 1.4, 0.2, 0.3); G.vor = neu(l, -0.06, 0.1, -0.12, 'offen', 0.2, -0.1, 0.2)
  return Object.fromEntries(Object.entries(G).map(([k, g]) => [k, { ort: ort(g.ort), dreh: dreh(g.dreh), haltung: g.haltung || '' }]))
}
function anker(gun) {
  const i = gun.userData.info, o = { sichtX: rund(i.sightX || 0), sichtY: rund(i.sightY), zielZ: rund(-(i.adsZ ?? -0.2)) }
  for (const [de, en] of [['muendung', 'muzzle'], ['auswurf', 'eject'], ['laser', 'laser'], ['kammerachse', 'bolt']]) if (i[en]) o[de] = ort(i[en])
  return o
}

const aus = { waffen: [], haltungen: {}, arme: [], geschosse: [] }
for (const id of WEAPON_IDS) {
  const passt = ATTACHMENT_IDS.filter(a => ATTACHMENTS[a].fits.includes(id)), grund = fassung(id, []), namen = new Set(grund.teile.map(p => p.k))
  const varianten = passt.map(a => ({ a, ...fassung(id, [a]) }))
  // Welche Aufsätze entfernen ein Grundteil?
  const ohne = new Map()
  for (const v of varianten) { const da = new Set(v.teile.map(p => p.k)); for (const k of namen) if (!da.has(k)) ohne.set(k, [...(ohne.get(k) || []), v.a]) }
  const i = grund.gun.userData.info
  const w = { id, huefte: ort(new THREE.Vector3(...i.hip)), zweihand: !!i.twoHand, linksAn: i.leftGroup || '', anker: anker(grund.gun), griffe: griffe(grund.gun), aufsaetze: [], netze: [] }
  const sammle = (teile, an) => {
    const by = new Map()
    for (const p of teile) {
      const o = an ? '' : (ohne.get(p.k) || []).join(','), neu = an ? !namen.has(p.k) : true
      const k = `${p.group}|${p.key}|${o}|${neu ? 1 : 0}`; if (!by.has(k)) by.set(k, []); by.get(k).push(p.g)
    }
    const liste = [...by].map(([k, gs]) => ({ k: k.split('|'), g: teileFein(gs.length === 1 ? gs[0] : mergeGeometries(gs, false), 0.034) }))
    verdeckung(liste.map(x => x.g))
    for (const { k, g } of liste) if (k[3] === '1') w.netze.push(netz(g, { gruppe: k[0], stoff: k[1], an: an || '', ohne: k[2] }))
  }
  sammle(grund.teile, '')
  for (const v of varianten) { sammle(v.teile, v.a); w.aufsaetze.push({ id: v.a, platz: ATTACHMENTS[v.a].platz, anker: anker(v.gun), griffe: griffe(v.gun) }) }
  aus.waffen.push(w)
  console.log(id.padEnd(15), 'Dreiecke', w.netze.filter(n => !n.an).reduce((s, n) => s + n.dreiecke, 0), 'mit allen Aufsätzen', w.netze.reduce((s, n) => s + n.dreiecke, 0), 'Netze', w.netze.length)
}

// ---------- Geschosse in der Welt ----------
for (const art of ['granate', 'rakete']) { const g = buildProjectile(art, STIL); aus.geschosse.push({ id: art, netze: g.children.map(m => netz(m.geometry, { gruppe: 'base', stoff: m.userData.footMat.replace('#vm', ''), an: '', ohne: '' })) }) }

// ---------- Arme: Handschuh mit 25 Gelenken, Ärmel mit zwei Gliedern, Anbauten ----------
const FARBNAME = { '3c3f3b': 'handruecken', '272320': 'handleder', '33352f': 'handfinger', '17181a': 'handplatte', '1f2122': 'handband', a29b87: 'klebeband' }
const FARBEN = Object.entries(FARBNAME).map(([h, n]) => [new THREE.Color(parseInt(h, 16)), n])
const farbname = (r, g, b) => { let best = null, d = 9; for (const [c, n] of FARBEN) for (const k of [1, 0.72]) { const e = Math.abs(c.r * k - r) + Math.abs(c.g * k - g) + Math.abs(c.b * k - b); if (e < d) { d = e; best = n } } return best }
for (const links of [true, false]) {
  const arm = createArm(links, STIL), G = arm.mesh.geometry, C = G.attributes.color, I = G.index.array, je = {}
  // Stulpe des Handschuhs schmaler: sonst sticht sie beim Beugen durch den Ärmel
  const P = G.attributes.position
  for (let i = 0; i < P.count; i++) { const k = 1 - 0.24 * Math.min(1, Math.max(0, (P.getZ(i) - 0.012) / 0.02)); P.setXY(i, P.getX(i) * k, P.getY(i) * k) }
  for (let i = 0; i < I.length; i += 3) {
    const namen = [0, 1, 2].map(k => farbname(C.getX(I[i + k]), C.getY(I[i + k]), C.getZ(I[i + k]))), n = namen[1] === namen[2] ? namen[1] : namen[0]
    ;(je[n] ||= []).push(I[i], I[i + 1], I[i + 2])
  }
  const teilnetz = (g, index) => { const t = g.clone(); t.setIndex(index); return t }
  const a = { links, gelenke: arm.bones.map(b => ({ eltern: arm.bones.indexOf(b.parent), ort: ort(b.position), dreh: dreh(b.quaternion) })), hand: [], aermel: [], anbauten: [] }
  for (const [n, l] of Object.entries(je)) a.hand.push(netz(teilnetz(G, l), { gruppe: 'hand', stoff: n, an: '', ohne: '' }))
  a.aermel.push(netz(arm.aermel.geometry, { gruppe: 'aermel', stoff: 'aermel', an: '', ohne: '' }))
  arm.aermel.skeleton.bones[0].getObjectByName('anbauten').traverse(m => { if (m.isMesh) a.anbauten.push(netz(m.geometry, { gruppe: 'anbau', stoff: m.userData.footMat.replace('#vm', ''), an: '', ohne: '' })) })
  aus.arme.push(a)
  for (const h of Object.keys(HALTUNGEN)) { arm.haltung(h, 1); (aus.haltungen[h] ||= {})[links ? 'links' : 'rechts'] = arm.bones.map(b => dreh(b.quaternion)) }
}

mkdirSync(ziel, { recursive: true })
const roh = Buffer.concat(bloecke), gz = gzipSync(roh, { level: 9 })
writeFileSync(join(ziel, 'waffen.bytes'), gz)
writeFileSync(join(ziel, 'waffen.json'), JSON.stringify(aus))
console.log('roh', (roh.length / 1e6).toFixed(1), 'MB · gepackt', (gz.length / 1e6).toFixed(1), 'MB · Beschreibung', (JSON.stringify(aus).length / 1e3).toFixed(0), 'kB')
