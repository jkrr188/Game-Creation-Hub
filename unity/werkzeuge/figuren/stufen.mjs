// Fernstufen: vereinfacht jedes Netz einer GLB mit meshoptimizer (MIT, npm) und schreibt <name>_0, _1, _2 zurück.
// node stufen.mjs <datei.glb> <d0> <d1> <d2>   (Dreiecke je Stufe; für Waffen als Anteil 0…1)
import fs from 'node:fs'
const { MeshoptSimplifier: M } = await import(process.env.MESHOPT || '/tmp/swarm/tmp-figuren/laden/meshopt/package/meshopt_simplifier.js')
await M.ready
const [datei, ...ziele] = process.argv.slice(2), b = fs.readFileSync(datei), nj = b.readUInt32LE(12)
const j = JSON.parse(b.subarray(20, 20 + nj)), bin = b.subarray(28 + nj), K = { SCALAR: 1, VEC2: 2, VEC3: 3, VEC4: 4, MAT4: 16 }, T = { 5126: Float32Array, 5123: Uint16Array, 5125: Uint32Array }
const lies = i => { const a = j.accessors[i], v = j.bufferViews[a.bufferView], c = T[a.componentType]; return new c(bin.buffer.slice(bin.byteOffset + v.byteOffset, bin.byteOffset + v.byteOffset + a.count * K[a.type] * c.BYTES_PER_ELEMENT)) }
if (j.meshes.some(m => /_1$/.test(m.name))) { console.log('hat schon Stufen'); process.exit(0) }
const alt = j.accessors, stuecke = [], neu = { accessors: [], bufferViews: [] }; let lang = 0
const feld = (a, typ, grenzen) => {
  const roh = Buffer.from(a.buffer, a.byteOffset, a.byteLength), n = K[typ], ac = { bufferView: neu.bufferViews.length, componentType: a instanceof Float32Array ? 5126 : a instanceof Uint16Array ? 5123 : 5125, count: a.length / n, type: typ }
  if (grenzen) { ac.min = [1e9, 1e9, 1e9]; ac.max = [-1e9, -1e9, -1e9]; for (let i = 0; i < a.length; i++) { ac.min[i % 3] = Math.min(ac.min[i % 3], a[i]); ac.max[i % 3] = Math.max(ac.max[i % 3], a[i]) } }
  neu.bufferViews.push({ buffer: 0, byteOffset: lang, byteLength: roh.length }); neu.accessors.push(ac); stuecke.push(roh); lang += roh.length; const rest = -lang & 3; if (rest) { stuecke.push(Buffer.alloc(rest)); lang += rest }
  return neu.accessors.length - 1
}
for (const s of j.skins || []) s.inverseBindMatrices = feld(lies(s.inverseBindMatrices), 'MAT4')
const netze = [], ergebnis = []
for (const m of j.meshes) {
  const ganz = m.primitives.reduce((s, p) => s + alt[p.indices].count / 3, 0), name = m.name.replace(/_0$/, ''), zahlen = []
  ziele.forEach((z, stufe) => {
    const anteil = Math.min(1, z > 1 ? z / ganz : +z), prim = []; let summe = 0
    for (const p of m.primitives) {
      const A = Object.fromEntries(Object.entries(p.attributes).map(([k, i]) => [k, lies(i)])), idx = lies(p.indices), n = A.POSITION.length / 3
      const at = new Float32Array(n * 5); for (let i = 0; i < n; i++) { at.set(A.NORMAL.subarray(i * 3, i * 3 + 3), i * 5); at.set(A.TEXCOORD_0.subarray(i * 2, i * 2 + 2), i * 5 + 3) }
      const soll = Math.max(12, Math.floor(idx.length / 3 * anteil)) * 3
      let [neuIdx] = anteil >= 1 ? [idx] : M.simplifyWithAttributes(new Uint32Array(idx), A.POSITION, 3, at, 5, stufe ? [.25, .25, .25, .6, .6] : [.5, .5, .5, 1.5, 1.5], null, soll, 1, stufe > 1 ? ['Permissive'] : [])
      if (neuIdx.length > soll * 1.25 && stufe) [neuIdx] = M.simplifySloppy(new Uint32Array(idx), A.POSITION, 3, null, soll, 1)
      const um = new Int32Array(n).fill(-1), behalten = []; const ix = new Uint32Array(neuIdx.length)
      neuIdx.forEach((v, i) => { if (um[v] < 0) { um[v] = behalten.length; behalten.push(v) } ix[i] = um[v] })
      const nimm = (a, k) => { const r = new a.constructor(behalten.length * k); behalten.forEach((v, i) => { for (let q = 0; q < k; q++) r[i * k + q] = a[v * k + q] }); return r }
      const at2 = {}; for (const [k, a] of Object.entries(A)) { const t = alt[p.attributes[k]].type; at2[k] = feld(nimm(a, K[t]), t, k === 'POSITION') }
      prim.push({ attributes: at2, indices: feld(behalten.length < 65535 ? new Uint16Array(ix) : ix, 'SCALAR'), material: p.material }); summe += ix.length / 3
    }
    netze.push({ name: `${name}_${stufe}`, primitives: prim }); zahlen.push(summe)
  })
  ergebnis.push(`${name} ${ganz} → ${zahlen.join(' / ')}`)
}
// Knoten: erste Stufe behält den Platz, die anderen hängen daneben
j.meshes.forEach((m, mi) => {
  const i = j.nodes.findIndex(k => k.mesh === mi && !k.fertig), k = j.nodes[i], name = m.name.replace(/_0$/, ''); k.mesh = mi * ziele.length; k.fertig = 1; k.name = k.skin != null ? name + '_0' : name
  for (let s = 1; s < ziele.length; s++) { const q = { name: `${name}_${s}`, mesh: mi * ziele.length + s, fertig: 1 }; if (k.skin != null) { q.skin = k.skin; j.scenes[0].nodes.push(j.nodes.length) } else (k.children ??= []).push(j.nodes.length); j.nodes.push(q) }
})
j.nodes.forEach(k => delete k.fertig); j.meshes = netze; Object.assign(j, neu); j.buffers = [{ byteLength: lang }]
let t = Buffer.from(JSON.stringify(j)); t = Buffer.concat([t, Buffer.alloc(-t.length & 3, 32)]); const kopf = Buffer.alloc(20), k2 = Buffer.alloc(8), daten = Buffer.concat(stuecke)
kopf.writeUInt32LE(0x46546C67, 0); kopf.writeUInt32LE(2, 4); kopf.writeUInt32LE(28 + t.length + daten.length, 8); kopf.writeUInt32LE(t.length, 12); kopf.writeUInt32LE(0x4E4F534A, 16); k2.writeUInt32LE(daten.length, 0); k2.writeUInt32LE(0x004E4942, 4)
fs.writeFileSync(datei, Buffer.concat([kopf, t, k2, daten])); console.log(ergebnis.join('\n'))
