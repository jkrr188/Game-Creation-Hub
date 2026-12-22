// Bau-Kit: Auswahl nach Abstand und Blickseite. Das ganze Viertel liegt in EINEM Mesh je Material; damit trotzdem nicht jede
// Fensterbank in 150 m Entfernung gerechnet wird, teilt auswahlGruppe() jedes Mesh in Stücke (Raster × Reichweite × Fassade) und
// schiebt nur die sichtbaren in den Index. Dazu ein einziges Schatten-Mesh (Ebene 1) statt eines Schatten-Aufrufs je Material.
//
// Marke an Batch.seg (geo.js), alles freiwillig:
//   { n: [nx, nz, c] }       Fassade: von hinten (Kamera hinter der Ebene n·p = c) wird das Stück weggelassen
//   { x, z, von, bis }       Fern-/Nahform: sichtbar von `von` bis `bis` Meter Abstand zum Punkt (x, z)
//   { fein: true }           nur Aufsatz (Leisten, Zierrat): kleine Teile fallen in der Ferne auch bei Wandmaterialien weg
//   { …, licht: true }       steht auf jeden Abstand im Schatten-Mesh (mittlere Autoform)
//   { schatten: false }      wirft keinen Schatten;  { nurSchatten: true } = steht nur im Schatten-Mesh
import * as THREE from 'three/webgpu'
import { bauMesh, BAU_MATS } from './mats.js'

const RASTER = 24, RAND = 2.5
// Reichweite eines Teils in Metern (bei normalem Blickwinkel): s = zweitgrößte Kante, l = größte
function reichweite(key, s, l, fein) {
  if (/^rahmen|^fensterbank/.test(key)) return s < 0.22 ? 80 : 0
  if (key === 'metall_schwarz' || key === 'zink' || key === 'mast') return s < 0.12 ? (l > 0.8 ? 75 : 45) : 0
  if (key === 'schutt' || key === 'bretter' || key === 'papier' || key === 'wrack') return s < 0.36 ? Math.max(28, Math.min(140, s * (key === 'schutt' ? 300 : 420))) : 0
  if (/^ziegel/.test(key)) return s < 1.1 ? Math.max(55, s * 130) : 0 // Flecken abgeplatzten Putzes
  if (key === 'griff' || key === 'chrom' || key === 'kunststoff') return s < 0.1 ? 40 : 0
  return fein && s < 0.32 ? 95 : 0
}
const STUFEN = [28, 40, 55, 80, 110, 140]
const stufe = m => { if (!m) return 0; for (const s of STUFEN) if (m <= s) return s; return 0 }

/** auswahlGruppe(batch, { tier, name, auge (Kamera), sonne: () => DirectionalLight|null }) → Group (userData.auswahl) */
export function auswahlGruppe(batch, { tier = 'medium', name = 'bau', auge, sonne } = {}) {
  const group = new THREE.Group(); group.name = name
  const teile = [], schatten = [] // teile: { mesh, voll, idx, r: [{ a, n, box…, seg, lim }] }
  const segNr = new Map(), nr = s => { let n = segNr.get(s); if (n == null) segNr.set(s, (n = segNr.size + 1)); return n }
  for (const [key, b] of batch.buckets) {
    if (!b.idx.length) continue
    const def = BAU_MATS[key], stuecke = new Map(), P = b.pos, I = b.idx
    for (let k = 0; k < b.ruf.length; k++) {
      const i0 = b.ruf[k], i1 = k + 1 < b.ruf.length ? b.ruf[k + 1] : I.length; if (i1 <= i0) continue
      let x0 = 1e9, y0 = 1e9, z0 = 1e9, x1 = -1e9, y1 = -1e9, z1 = -1e9
      for (let i = i0; i < i1; i++) { const v = I[i] * 3, x = P[v], y = P[v + 1], z = P[v + 2]; if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; if (z < z0) z0 = z; if (z > z1) z1 = z }
      const e = [x1 - x0, y1 - y0, z1 - z0].sort((p, q) => q - p), g = b.marke[k], ort = g && g.x != null
      const lim = ort ? 0 : stufe(reichweite(key, e[1], e[0], g?.fein))
      const id = (g ? nr(g) : 0) + '|' + lim + (ort ? '' : '|' + Math.floor((x0 + x1) / 2 / RASTER) + '|' + Math.floor((z0 + z1) / 2 / RASTER))
      let s = stuecke.get(id)
      if (!s) stuecke.set(id, (s = { key, rufe: [], n: 0, lim, g, an: true, x0, y0, z0, x1, y1, z1 }))
      s.rufe.push(i0, i1); s.n += i1 - i0
      s.x0 = Math.min(s.x0, x0); s.y0 = Math.min(s.y0, y0); s.z0 = Math.min(s.z0, z0); s.x1 = Math.max(s.x1, x1); s.y1 = Math.max(s.y1, y1); s.z1 = Math.max(s.z1, z1)
    }
    const wirft = !def.em && def.role !== 'glass' && !def.po && !(def.alpha && !def.cut), sammeln = wirft && !def.cut && !def.zwei, ohne = /^rahmen|^felge$/.test(key)
    const nv = P.length / 3, T = nv > 65535 ? Uint32Array : Uint16Array, r = [...stuecke.values()]
    if (sammeln && !ohne) schatten.push([P, I, r.filter(s => s.g?.schatten !== false && (!s.lim || s.lim >= (key === 'schutt' ? 80 : 55)) && !(s.g?.bis && s.g.fern))])
    const sicht = r.filter(s => !s.g?.nurSchatten), voll = new T(sicht.reduce((a, s) => a + s.n, 0)); let o = 0
    if (!voll.length) continue
    for (const s of sicht) { s.a = o; for (let i = 0; i < s.rufe.length; i += 2) for (let j = s.rufe[i]; j < s.rufe[i + 1]; j++) voll[o++] = I[j] }
    const geo = new THREE.BufferGeometry()
    geo.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); geo.setAttribute('normal', new THREE.Float32BufferAttribute(b.nor, 3)); geo.setAttribute('uv', new THREE.Float32BufferAttribute(b.uv, 2))
    if (b.vc) geo.setAttribute('color', new THREE.Float32BufferAttribute(b.col, 3))
    geo.setIndex(new THREE.BufferAttribute(voll.slice(), 1)); geo.computeBoundingSphere(); geo.computeBoundingBox()
    const mesh = bauMesh(key, geo, { tier })
    if (sammeln || !wirft || sicht.every(s => s.g?.schatten === false)) mesh.castShadow = mesh.userData.castShadow = false
    group.add(mesh); teile.push({ mesh, geo, voll, r: sicht, licht: false })
  }
  // Schatten: nur Lagen, eigenes Mesh auf Ebene 1 (die Sonnenkamera sieht sie, die Spielkamera nicht)
  const sn = schatten.reduce((a, [, , r]) => a + r.length, 0)
  if (sn) {
    let nv = 0, ni = 0; for (const [P, , r] of schatten) { nv += P.length / 3; for (const s of r) ni += s.n }
    const pos = new Float32Array(nv * 3), voll = new Uint32Array(ni), r = []; let v0 = 0, o = 0
    for (const [P, I, q] of schatten) {
      pos.set(P, v0 * 3)
      for (const s of q) { const a = o; for (let i = 0; i < s.rufe.length; i += 2) for (let j = s.rufe[i]; j < s.rufe[i + 1]; j++) voll[o++] = I[j] + v0; r.push({ ...s, a, rufe: null, an: true }) }
      v0 += P.length / 3
    }
    const geo = new THREE.BufferGeometry(); geo.setAttribute('position', new THREE.BufferAttribute(pos, 3)); geo.setIndex(new THREE.BufferAttribute(voll.slice(), 1)); geo.computeBoundingSphere()
    const m = new THREE.Mesh(geo, new THREE.MeshBasicNodeMaterial()); m.name = 'schatten'; m.castShadow = m.userData.castShadow = true; m.receiveShadow = false; m.userData.ownMat = true; m.layers.set(1); m.raycast = () => { }
    group.add(m); teile.push({ mesh: m, geo, voll, r, licht: true })
  }
  for (const t of teile) for (const s of t.r) s.rufe = null

  const c = new THREE.Vector3(1e9, 0, 0), L = new THREE.Vector3(), warte = new Set(); let zoom = 0, sonneAn = null
  const zoomStufe = () => { const z = 0.767 / Math.tan((auge.fov || 75) * Math.PI / 360); return z < 1.4 ? 1 : z < 2.2 ? 1.7 : z < 4 ? 3 : 8 }
  function sichtbar(s) {
    const g = s.g, dx = Math.max(s.x0 - c.x, 0, c.x - s.x1), dy = Math.max(s.y0 - c.y, 0, c.y - s.y1), dz = Math.max(s.z0 - c.z, 0, c.z - s.z1)
    if (g?.n && c.x * g.n[0] + c.z * g.n[1] < g.n[2] - RAND) return false
    if (g?.x != null) { const d = Math.hypot(g.x - c.x, g.z - c.z) / zoom; if (d < (g.von || 0) || (g.bis && d >= g.bis)) return false }
    if (!s.lim) return true
    const m = s.lim * zoom * (s.an ? 1.06 : 1); return dx * dx + dy * dy + dz * dz < m * m
  }
  function imLicht(s, halb) { // Abstand quer zum Sonnenstrahl: nur was über dem Schattenbild liegt, kann hineinwerfen
    if (s.g?.x != null && !s.g.licht) { const d = Math.hypot(s.g.x - c.x, s.g.z - c.z); if (s.g.nurSchatten ? false : d < (s.g.von || 0) || (s.g.bis && d >= s.g.bis)) return false }
    const x = (s.x0 + s.x1) / 2 - c.x, y = (s.y0 + s.y1) / 2 - c.y, z = (s.z0 + s.z1) / 2 - c.z, k = x * L.x + y * L.y + z * L.z
    return Math.hypot(x - L.x * k, y - L.y * k, z - L.z * k) < halb * 1.42 + 5 + Math.hypot(s.x1 - s.x0, s.y1 - s.y0, s.z1 - s.z0) / 2
  }
  function packe(t) {
    const ix = t.geo.index, A = ix.array; let o = 0
    for (const s of t.r) if (s.an) { A.set(t.voll.subarray(s.a, s.a + s.n), o); o += s.n }
    t.geo.setDrawRange(0, o); ix.clearUpdateRanges?.(); if (o) { ix.addUpdateRange?.(0, o); ix.needsUpdate = true }
    t.mesh.visible = o > 0
  }
  function waehle(alles = false) {
    const z = zoomStufe(), sun = sonne?.() || null, p = auge.position, weit = c.distanceToSquared(p)
    if (alles || weit > 9 || z !== zoom || sun !== sonneAn) {
      c.copy(p); zoom = z; sonneAn = sun
      let halb = 0
      if (sun?.shadow) { L.copy(sun.position).sub(sun.target.position).normalize(); halb = sun.shadow.camera.right || 45; if (!(sun.shadow.camera.layers.mask & 2)) sun.shadow.camera.layers.enable(1) }
      for (const t of teile) {
        let neu = false
        for (const s of t.r) { const an = t.licht ? !!halb && imLicht(s, halb) : sichtbar(s); if (an !== s.an) { s.an = an; neu = true } }
        if (neu) warte.add(t)
      }
      if (alles || weit > 100) { for (const t of warte) packe(t); warte.clear() } // Sprung: sofort
    }
    let k = 0; for (const t of warte) { packe(t); warte.delete(t); if (++k > 1) break } // sonst höchstens zwei Meshes je Bild neu laden
  }
  if (auge) {
    const wache = new THREE.Object3D(); wache.name = 'auswahl'
    wache.updateMatrixWorld = () => waehle() // läuft vor jedem Bild (auch im Fotomodus), ohne eigene Schleife
    group.add(wache)
  }
  group.userData.auswahl = { teile, waehle }
  return group
}
