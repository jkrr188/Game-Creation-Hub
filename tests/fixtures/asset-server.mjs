// Ersatz für Sketchfab und Poly Haven im Selbsttest (kein echtes Netz): Suche, Lizenzen, Download, Vorschaubilder.
import { createServer } from 'node:http'
import { deflateSync, crc32 } from 'node:zlib'
import { createHash } from 'node:crypto'

export const SF_TOKEN = 'test-token-1234567890abcdef'
export const UID = { cc0: 'a'.repeat(31) + '1', by: 'b'.repeat(31) + '2', nc: 'c'.repeat(31) + '3', sa: 'd'.repeat(31) + '4', noglb: 'e'.repeat(31) + '5' }

// Würfel-Geometrie (24 Ecken mit Normalen) als glTF-Puffer: Breite w, Höhe h, Länge l
function boxBuffers(w, h, l) {
  const P = [], N = [], I = []
  const faces = [[0, 1, 2, 1], [0, 1, 2, -1], [1, 2, 0, 1], [1, 2, 0, -1], [2, 0, 1, 1], [2, 0, 1, -1]]
  const half = [w / 2, h / 2, l / 2]
  for (const [a, b, c, s] of faces) {
    const base = P.length / 3
    for (const [u, v] of [[-1, -1], [1, -1], [1, 1], [-1, 1]]) {
      const p = [0, 0, 0], n = [0, 0, 0]
      p[a] = s * half[a]; p[b] = u * half[b]; p[c] = v * half[c] * s; n[a] = s
      P.push(...p); N.push(...n)
    }
    I.push(base, base + 1, base + 2, base, base + 2, base + 3)
  }
  const pos = Buffer.from(new Float32Array(P).buffer), nor = Buffer.from(new Float32Array(N).buffer), idx = Buffer.from(new Uint16Array(I).buffer)
  const bin = Buffer.concat([pos, nor, idx, Buffer.alloc((4 - idx.length % 4) % 4)])
  const json = {
    asset: { version: '2.0', generator: 'spielwerk-test' },
    scene: 0, scenes: [{ nodes: [0] }], nodes: [{ mesh: 0, name: 'Testmodell' }],
    meshes: [{ primitives: [{ attributes: { POSITION: 0, NORMAL: 1 }, indices: 2, material: 0 }] }],
    materials: [{ pbrMetallicRoughness: { baseColorFactor: [0.95, 0.45, 0.1, 1], metallicFactor: 0.2, roughnessFactor: 0.6 } }],
    buffers: [{ byteLength: bin.length }],
    bufferViews: [{ buffer: 0, byteOffset: 0, byteLength: pos.length, target: 34962 }, { buffer: 0, byteOffset: pos.length, byteLength: nor.length, target: 34962 }, { buffer: 0, byteOffset: pos.length + nor.length, byteLength: idx.length, target: 34963 }],
    accessors: [
      { bufferView: 0, componentType: 5126, count: 24, type: 'VEC3', min: [-w / 2, -h / 2, -l / 2], max: [w / 2, h / 2, l / 2] },
      { bufferView: 1, componentType: 5126, count: 24, type: 'VEC3' },
      { bufferView: 2, componentType: 5123, count: 36, type: 'SCALAR' },
    ],
  }
  return { json, bin }
}
// Kleinstes gültiges GLB: ein Quader (0,5 × 0,8 × 2 m)
export function makeGlb() {
  const { json, bin } = boxBuffers(0.5, 0.8, 2)
  let js = Buffer.from(JSON.stringify(json)); js = Buffer.concat([js, Buffer.alloc((4 - js.length % 4) % 4, 0x20)])
  const head = Buffer.alloc(12); head.write('glTF', 0, 'latin1'); head.writeUInt32LE(2, 4); head.writeUInt32LE(12 + 8 + js.length + 8 + bin.length, 8)
  const ch = (type, data) => { const b = Buffer.alloc(8); b.writeUInt32LE(data.length, 0); b.writeUInt32LE(type, 4); return Buffer.concat([b, data]) }
  return Buffer.concat([head, ch(0x4E4F534A, js), ch(0x004E4942, bin)])
}
export function makeGltf(name) {
  const { json, bin } = boxBuffers(1, 1.2, 0.8)
  json.buffers[0].uri = `${name}.bin`
  json.images = [{ uri: `textures/${name}_diff.png` }]; json.textures = [{ source: 0 }]
  json.materials[0].pbrMetallicRoughness.baseColorTexture = { index: 0 }
  return { gltf: Buffer.from(JSON.stringify(json)), bin }
}
// PNG-Vorschaubild: Verlauf in Werkstatt-Farben mit einer Silhouette, damit die Karten im Foto echt aussehen
export function makePng(w = 480, h = 360, hue = 30) {
  const raw = Buffer.alloc((w * 4 + 1) * h)
  const hsl = (H, S, L) => { const k = n => (n + H / 30) % 12, a = S * Math.min(L, 1 - L), f = n => L - a * Math.max(-1, Math.min(k(n) - 3, 9 - k(n), 1)); return [f(0) * 255, f(8) * 255, f(4) * 255] }
  for (let y = 0; y < h; y++) {
    raw[y * (w * 4 + 1)] = 0
    for (let x = 0; x < w; x++) {
      const t = y / h, nx = (x - w / 2) / (w * 0.32), ny = (y - h * 0.58) / (h * 0.22)
      let c = hsl(hue + 200, 0.25, 0.82 - t * 0.25)
      if (y > h * 0.72) c = hsl(hue, 0.35, 0.42 - (y / h - 0.72) * 0.4)
      const wheel = [[-0.7, 0.55], [0.7, 0.55]].some(([cx, cy]) => Math.hypot(nx - cx, (ny - cy) * 0.75) < 0.38)
      if (wheel || (Math.abs(nx) < 0.75 && ny > -0.6 && ny < 0.3 && ny > -0.6 + Math.abs(nx) * 0.2)) c = hsl(hue, 0.8, wheel ? 0.13 : 0.5)
      const o = y * (w * 4 + 1) + 1 + x * 4; raw[o] = c[0]; raw[o + 1] = c[1]; raw[o + 2] = c[2]; raw[o + 3] = 255
    }
  }
  const chunk = (type, data) => { const len = Buffer.alloc(4); len.writeUInt32BE(data.length); const td = Buffer.concat([Buffer.from(type, 'latin1'), data]); const crc = Buffer.alloc(4); crc.writeUInt32BE(crc32(td)); return Buffer.concat([len, td, crc]) }
  const ihdr = Buffer.alloc(13); ihdr.writeUInt32BE(w, 0); ihdr.writeUInt32BE(h, 4); ihdr[8] = 8; ihdr[9] = 6
  return Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', ihdr), chunk('IDAT', deflateSync(raw)), chunk('IEND', Buffer.alloc(0))])
}

export function startAssetFixture() {
  const glb = makeGlb(), png = {}, md5 = b => createHash('md5').update(b).digest('hex')
  const pngFor = k => png[k] ||= makePng(480, 360, [...k].reduce((a, c) => a + c.charCodeAt(0) * 37, 0) % 360)
  const gl = makeGltf('dirt_bike_test'), tex = makePng(64, 64, 20)
  const log = []
  let base = ''
  const sfModel = (uid, name, license, faces, user = 'Testbauer') => ({
    uid, name, viewerUrl: `https://sketchfab.com/3d-models/test-${uid}`, isDownloadable: true, faceCount: faces, license, user: { username: user.toLowerCase(), displayName: user },
    thumbnails: { images: [{ url: `${base}/media/${uid}-200.png`, width: 200, height: 150 }, { url: `${base}/media/${uid}-480.png`, width: 480, height: 360 }, { url: `${base}/media/${uid}-1024.png`, width: 1024, height: 768 }] },
    archives: { glb: { size: glb.length } },
  })
  const models = () => [
    sfModel(UID.cc0, 'Dirt Bike Enduro 450', { slug: 'cc0', label: 'CC0 Public Domain' }, 12400, 'Moto Lena'),
    sfModel(UID.by, 'Motocross Helm (rot)', { label: 'CC Attribution' }, 3200, 'Helmfabrik'), // ohne slug: tolerant erkennen
    sfModel(UID.nc, 'NC Bike nicht frei', { slug: 'by-nc', label: 'CC Attribution-NonCommercial' }, 8000),
    sfModel(UID.sa, 'SA Bike nicht frei', { label: 'CC Attribution-ShareAlike' }, 9000),
    sfModel(UID.noglb, 'Rampe aus Holz', { slug: 'by', label: 'CC Attribution' }, 640, 'Holzwerk'),
  ]
  const srv = createServer((q, s) => {
    const u = new URL(q.url, base), p = u.pathname
    log.push(p + u.search)
    const json = (v, code = 200) => { s.writeHead(code, { 'content-type': 'application/json' }); s.end(JSON.stringify(v)) }
    const bin = (b, type) => { s.writeHead(200, { 'content-type': type, 'content-length': b.length }); s.end(b) }
    if (p === '/sketchfab/v3/search') return json({ results: models(), next: null })
    let m = p.match(/^\/sketchfab\/v3\/models\/([a-f0-9]{32})(\/download)?$/)
    if (m) {
      const mod = models().find(x => x.uid === m[1]); if (!mod) return json({ detail: 'Not found' }, 404)
      if (m[2]) {
        if (q.headers.authorization !== `Token ${SF_TOKEN}`) return json({ detail: 'Invalid token' }, 401)
        if (m[1] === UID.noglb) return json({ gltf: { url: `${base}/files/x.zip`, size: 10 } })
        return json({ glb: { url: `${base}/files/bike.glb`, size: glb.length, expires: 300 }, gltf: { url: `${base}/files/x.zip`, size: 10 } })
      }
      return json({ ...mod, license: { ...mod.license, slug: mod.license.slug || (mod.license.label === 'CC Attribution' ? 'by' : 'by-sa') } })
    }
    if (p === '/files/bike.glb') return bin(glb, 'model/gltf-binary')
    if (p === '/polyhaven/assets') return json({
      dirt_bike_test: { name: 'Dirt Bike Test', type: 2, tags: ['bike', 'motocross', 'dirt', 'offroad'], categories: ['vehicles'], authors: { 'Test Autorin': 'All' }, polycount: 3200, download_count: 50 },
      Barrel_01: { name: 'Barrel 01', type: 2, tags: ['barrel', 'oil'], categories: ['props'], authors: { 'Fass Bauer': 'All' }, polycount: 900, download_count: 10 },
      redirect_asset: { name: 'Umleitung', type: 2, tags: ['zzz'], categories: ['props'], authors: { X: 'All' }, polycount: 10, download_count: 0 },
      broken_asset: { name: 'Kaputt', type: 2, tags: ['zzz'], categories: ['props'], authors: { X: 'All' }, polycount: 10, download_count: 0 },
      evil_asset: { name: 'Evil Bike', type: 2, tags: ['evil', 'bike', 'dirt'], categories: ['props'], authors: { X: 'All' }, polycount: 10, download_count: 1 },
    })
    if (p === '/polyhaven/files/dirt_bike_test') return json({ gltf: { '1k': { gltf: { url: `${base}/dl/dirt_bike_test_1k.gltf`, size: gl.gltf.length, md5: md5(gl.gltf), include: { 'dirt_bike_test.bin': { url: `${base}/dl/dirt_bike_test.bin`, size: gl.bin.length, md5: md5(gl.bin) }, 'textures/dirt_bike_test_diff.png': { url: `${base}/dl/tex.png`, size: tex.length, md5: md5(tex) } } } } } })
    if (p === '/polyhaven/files/evil_asset') return json({ gltf: { '1k': { gltf: { url: `${base}/dl/dirt_bike_test_1k.gltf`, size: 10, include: { '../evil.txt': { url: `${base}/dl/tex.png`, size: 10 } } } } } })
    if (p === '/polyhaven/files/redirect_asset') return json({ gltf: { '1k': { gltf: { url: `${base}/dl/umleitung`, size: 10 } } } })
    if (p === '/polyhaven/files/broken_asset') return json({ gltf: { '1k': { gltf: { url: `${base}/dl/kaputt.gltf`, size: 10 } } } })
    if (p === '/dl/umleitung') { s.writeHead(302, { location: 'https://evil.example/x.gltf' }); return s.end() }
    if (p === '/dl/kaputt.gltf') return bin(Buffer.from('{"asset": kaputt'), 'model/gltf+json')
    if (p === '/dl/dirt_bike_test_1k.gltf') return bin(gl.gltf, 'model/gltf+json')
    if (p === '/dl/dirt_bike_test.bin') return bin(gl.bin, 'application/octet-stream')
    if (p === '/dl/tex.png') return bin(tex, 'image/png')
    if ((m = p.match(/^\/(?:media|phcdn\/asset_img\/thumbs)\/([\w-]+)\.png$/))) return bin(pngFor(m[1]), 'image/png')
    if (p === '/media/seite.html') { s.writeHead(200, { 'content-type': 'text/html' }); return s.end('<h1>kein Bild</h1>') }
    s.writeHead(404); s.end()
  })
  return new Promise(res => srv.listen(0, '127.0.0.1', () => {
    base = `http://127.0.0.1:${srv.address().port}`
    res({ base, log, glb, close: () => srv.close(), env: { SPIELWERK_SKETCHFAB_API: `${base}/sketchfab/v3`, SPIELWERK_POLYHAVEN_API: `${base}/polyhaven`, SPIELWERK_POLYHAVEN_CDN: `${base}/phcdn` } })
  }))
}

// Einzeln starten (für Fotos von Hand): node tests/fixtures/asset-server.mjs
if (import.meta.url === `file://${process.argv[1]}`) startAssetFixture().then(f => console.log(Object.entries(f.env).map(([k, v]) => `${k}=${v}`).join(' ')))
