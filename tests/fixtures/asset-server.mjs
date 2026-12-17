// Ersatz für Sketchfab und Poly Haven im Selbsttest (kein echtes Netz): Suche, Lizenzen, Download, Vorschaubilder.
import { createServer } from 'node:http'
import { deflateSync, deflateRawSync, crc32 } from 'node:zlib'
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

// Kleines echtes JPEG (16 × 16 graues Rauschen) für Boden-Texturen
export const JPEG = Buffer.from('/9j/4AAQSkZJRgABAQAAAQABAAD/2wBDAA0JCgsKCA0LCgsODg0PEyAVExISEyccHhcgLikxMC4pLSwzOko+MzZGNywtQFdBRkxOUlNSMj5aYVpQYEpRUk//2wBDAQ4ODhMREyYVFSZPNS01T09PT09PT09PT09PT09PT09PT09PT09PT09PT09PT09PT09PT09PT09PT09PT09PT0//wAARCAAQABADASIAAhEBAxEB/8QAHwAAAQUBAQEBAQEAAAAAAAAAAAECAwQFBgcICQoL/8QAtRAAAgEDAwIEAwUFBAQAAAF9AQIDAAQRBRIhMUEGE1FhByJxFDKBkaEII0KxwRVS0fAkM2JyggkKFhcYGRolJicoKSo0NTY3ODk6Q0RFRkdISUpTVFVWV1hZWmNkZWZnaGlqc3R1dnd4eXqDhIWGh4iJipKTlJWWl5iZmqKjpKWmp6ipqrKztLW2t7i5usLDxMXGx8jJytLT1NXW19jZ2uHi4+Tl5ufo6erx8vP09fb3+Pn6/8QAHwEAAwEBAQEBAQEBAQAAAAAAAAECAwQFBgcICQoL/8QAtREAAgECBAQDBAcFBAQAAQJ3AAECAxEEBSExBhJBUQdhcRMiMoEIFEKRobHBCSMzUvAVYnLRChYkNOEl8RcYGRomJygpKjU2Nzg5OkNERUZHSElKU1RVVldYWVpjZGVmZ2hpanN0dXZ3eHl6goOEhYaHiImKkpOUlZaXmJmaoqOkpaanqKmqsrO0tba3uLm6wsPExcbHyMnK0tPU1dbX2Nna4uPk5ebn6Onq8vP09fb3+Pn6/9oADAMBAAIRAxEAPwDJLKQxQ4Axzjp7U0YUkNjnPUEfr+NJhdpAAHqex/yOacMMA5HBHT2yKkD/2Q==', 'base64')

// Radiance-HDR (RGBE, ohne Lauflängen-Kodierung): Himmel-Verlauf mit Sonne, w × h Pixel
export function makeHdr(w = 64, h = 32) {
  const px = Buffer.alloc(w * h * 4)
  const enc = (r, g, b, o) => {
    const m = Math.max(r, g, b); if (m < 1e-32) return
    const e = Math.floor(Math.log2(m)) + 1, k = 256 / 2 ** e
    px[o] = Math.min(255, r * k); px[o + 1] = Math.min(255, g * k); px[o + 2] = Math.min(255, b * k); px[o + 3] = e + 128
  }
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
    const t = y / (h - 1), sun = Math.exp(-(((x / w - 0.7) * 4) ** 2 + ((t - 0.32) * 6) ** 2) * 18)
    let c = t < 0.5 ? [0.04 + 0.9 * t * t * 2, 0.14 + 0.9 * t * t * 2, 0.6 + 0.5 * t] : [0.32 - 0.2 * (t - 0.5), 0.27 - 0.18 * (t - 0.5), 0.2 - 0.14 * (t - 0.5)]
    c = c.map(v => v + sun * 30)
    enc(...c, (y * w + x) * 4)
  }
  return Buffer.concat([Buffer.from(`#?RADIANCE\nFORMAT=32-bit_rle_rgbe\n\n-Y ${h} +X ${w}\n`, 'latin1'), px])
}

// ZIP-Archiv (deflate oder stored) aus [{ name, data, store? }]
export function makeZip(files) {
  const local = [], central = []; let off = 0
  for (const f of files) {
    const name = Buffer.from(f.name, 'utf8'), data = f.store ? f.data : deflateRawSync(f.data), crc = crc32(f.data)
    const lh = Buffer.alloc(30); lh.writeUInt32LE(0x04034b50, 0); lh.writeUInt16LE(20, 4); lh.writeUInt16LE(0x800, 6); lh.writeUInt16LE(f.store ? 0 : 8, 8)
    lh.writeUInt32LE(crc, 14); lh.writeUInt32LE(data.length, 18); lh.writeUInt32LE(f.data.length, 22); lh.writeUInt16LE(name.length, 26)
    const ch = Buffer.alloc(46); ch.writeUInt32LE(0x02014b50, 0); ch.writeUInt16LE(20, 4); ch.writeUInt16LE(20, 6); ch.writeUInt16LE(0x800, 8); ch.writeUInt16LE(f.store ? 0 : 8, 10)
    ch.writeUInt32LE(crc, 16); ch.writeUInt32LE(data.length, 20); ch.writeUInt32LE(f.data.length, 24); ch.writeUInt16LE(name.length, 28); ch.writeUInt32LE(off, 42)
    local.push(lh, name, data); central.push(ch, name); off += 30 + name.length + data.length
  }
  const cd = Buffer.concat(central), end = Buffer.alloc(22)
  end.writeUInt32LE(0x06054b50, 0); end.writeUInt16LE(files.length, 8); end.writeUInt16LE(files.length, 10); end.writeUInt32LE(cd.length, 12); end.writeUInt32LE(off, 16)
  return Buffer.concat([...local, cd, end])
}

// GLB aus mehreren Teilen [{ P, N, I, color, t: [x, y, z] }] (Positionen/Normalen flach, Indizes Uint16)
function glbFrom(parts, name = 'Welt') {
  const bufs = [], views = [], accs = [], meshes = [], nodes = []; let off = 0
  const add = (arr, target) => { const b = Buffer.from(arr.buffer); views.push({ buffer: 0, byteOffset: off, byteLength: b.length, target }); bufs.push(b, Buffer.alloc((4 - b.length % 4) % 4)); off += b.length + (4 - b.length % 4) % 4; return views.length - 1 }
  parts.forEach((p, i) => {
    const P = new Float32Array(p.P), mn = [0, 1, 2].map(k => Math.min(...p.P.filter((_, j) => j % 3 === k))), mx = [0, 1, 2].map(k => Math.max(...p.P.filter((_, j) => j % 3 === k)))
    accs.push({ bufferView: add(P, 34962), componentType: 5126, count: P.length / 3, type: 'VEC3', min: mn, max: mx })
    accs.push({ bufferView: add(new Float32Array(p.N), 34962), componentType: 5126, count: P.length / 3, type: 'VEC3' })
    accs.push({ bufferView: add(new Uint16Array(p.I), 34963), componentType: 5123, count: p.I.length, type: 'SCALAR' })
    meshes.push({ primitives: [{ attributes: { POSITION: accs.length - 3, NORMAL: accs.length - 2 }, indices: accs.length - 1, material: i }] })
    nodes.push({ mesh: i, name: p.name || `Teil ${i}`, translation: p.t || [0, 0, 0] })
  })
  const bin = Buffer.concat(bufs)
  const json = {
    asset: { version: '2.0', generator: 'spielwerk-test' }, scene: 0, scenes: [{ nodes: nodes.map((_, i) => i) }], nodes, meshes,
    materials: parts.map(p => ({ pbrMetallicRoughness: { baseColorFactor: p.color, metallicFactor: 0, roughnessFactor: 0.9 } })),
    buffers: [{ byteLength: bin.length }], bufferViews: views, accessors: accs,
  }
  let js = Buffer.from(JSON.stringify(json)); js = Buffer.concat([js, Buffer.alloc((4 - js.length % 4) % 4, 0x20)])
  const head = Buffer.alloc(12); head.write('glTF', 0, 'latin1'); head.writeUInt32LE(2, 4); head.writeUInt32LE(12 + 8 + js.length + 8 + bin.length, 8)
  const ch = (type, data) => { const b = Buffer.alloc(8); b.writeUInt32LE(data.length, 0); b.writeUInt32LE(type, 4); return Buffer.concat([b, data]) }
  return Buffer.concat([head, ch(0x4E4F534A, js), ch(0x004E4942, bin)])
}
// Test-Welt zum Drauffahren: 100 × 100 m Platte (in 10-m-Kacheln), ein Block 10 × 2 × 10 m und eine Rampe hinauf
export function makeWorldGlb() {
  const P = [], N = [], I = [], n = 10, s = 100
  for (let j = 0; j <= n; j++) for (let i = 0; i <= n; i++) { P.push(-s / 2 + i * s / n, 0, -s / 2 + j * s / n); N.push(0, 1, 0) }
  for (let j = 0; j < n; j++) for (let i = 0; i < n; i++) { const a = j * (n + 1) + i, b = a + n + 1; I.push(a, b, a + 1, a + 1, b, b + 1) }
  const { json, bin } = boxBuffers(10, 2, 10)
  const f32 = (acc) => [...new Float32Array(bin.buffer.slice(bin.byteOffset + json.bufferViews[acc].byteOffset, bin.byteOffset + json.bufferViews[acc].byteOffset + json.bufferViews[acc].byteLength))]
  const idx = [...new Uint16Array(bin.buffer.slice(bin.byteOffset + json.bufferViews[2].byteOffset, bin.byteOffset + json.bufferViews[2].byteOffset + json.bufferViews[2].byteLength))]
  // Rampe: Keil 6 m breit, 10 m lang, 2 m hoch (vorne flach, hinten auf Block-Höhe)
  const R = [-3, 0, 0, 3, 0, 0, 3, 2, 10, -3, 2, 10, -3, 0, 10, 3, 0, 10], RN = [0, 0.98, -0.2, 0, 0.98, -0.2, 0, 0.98, -0.2, 0, 0.98, -0.2, 0, 0, 1, 0, 0, 1]
  return glbFrom([
    { name: 'Boden', P, N, I, color: [0.42, 0.44, 0.4, 1] },
    { name: 'Block', P: f32(0), N: f32(1), I: idx, color: [0.9, 0.45, 0.12, 1], t: [25, 1, 25] },
    { name: 'Rampe', P: R, N: RN, I: [0, 3, 1, 1, 3, 2, 0, 4, 3, 1, 2, 5, 4, 5, 3, 3, 5, 2], color: [0.75, 0.7, 0.6, 1], t: [25, 0, 10] },
  ])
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
  const hdr = makeHdr(), zips = {}
  const acgZip = id => zips[id] ||= id === 'EvilZip001' ? makeZip([{ name: 'EvilZip001_1K-JPG_Color.jpg', data: JPEG }, { name: '../evil.jpg', data: JPEG }])
    : id === 'BombZip001' ? makeZip([{ name: 'BombZip001_1K-JPG_Color.jpg', data: Buffer.alloc(33 * 1048576) }])
      : makeZip(['Color', 'NormalGL', 'NormalDX', 'Roughness', 'AmbientOcclusion', 'Displacement'].map(k => ({ name: `${id}_1K-JPG_${k}.jpg`, data: JPEG })).concat([{ name: `${id}_1K-JPG.usdc`, data: Buffer.from('usd'), store: true }]))
  const acgAsset = id => ({
    assetId: id, displayName: { Asphalt099: 'Asphalt 099', EvilZip001: 'Böses Archiv', BombZip001: 'Riesen-Archiv' }[id], dataType: 'Material', tags: ['asphalt', 'road'], shortLink: `https://ambientcg.com/a/${id}`,
    previewImage: { '512-JPG-242424': `${base}/acgmedia/${id}.png`, '256-PNG': `${base}/acgmedia/${id}.png` },
    downloadFolders: { default: { downloadFiletypeCategories: { zip: { downloads: [
      { attribute: '1K-JPG', downloadLink: `${base}/acg/get?file=${id}_1K-JPG.zip`, fileName: `${id}_1K-JPG.zip`, size: acgZip(id).length },
      { attribute: '2K-JPG', downloadLink: `${base}/acg/get?file=${id}_2K-JPG.zip`, fileName: `${id}_2K-JPG.zip`, size: 99e6 }] } } } },
  })
  const phTex = id => Object.fromEntries([['Diffuse', 'diff'], ['nor_gl', 'nor_gl'], ['Rough', 'rough'], ['AO', 'ao'], ['nor_dx', 'nor_dx']].map(([k, f]) => [k, { '1k': { jpg: { url: `${base}/dl/${id}_${f}_1k.jpg`, size: JPEG.length, md5: md5(JPEG) } } }]))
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
    if (p === '/acg/api/v2/full_json') {
      const id = u.searchParams.get('id'), known = ['Asphalt099', 'EvilZip001', 'BombZip001']
      if (id) return json({ foundAssets: known.includes(id) ? [acgAsset(id)] : [] })
      return json({ foundAssets: ['Asphalt099', 'EvilZip001'].map(acgAsset).concat([{ assetId: 'Kaputt Name!', dataType: 'Material' }, { assetId: 'Hdri001', dataType: 'HDRI' }]) })
    }
    if ((m = p.match(/^\/acg\/get$/))) { const f = u.searchParams.get('file') || ''; s.writeHead(302, { location: `${base}/acgdl/${f}` }); return s.end() }
    if ((m = p.match(/^\/acgdl\/(\w+)_1K-JPG\.zip$/))) return bin(acgZip(m[1]), 'application/zip')
    if ((m = p.match(/^\/acgmedia\/(\w+)\.png$/))) return bin(pngFor(m[1]), 'image/png')
    if (p === '/polyhaven/assets' && u.searchParams.get('t') === 'textures') return json({
      asphalt_test: { name: 'Asphalt Test', type: 1, tags: ['asphalt', 'road', 'drift'], categories: ['floor', 'road'], authors: { 'Boden Bauerin': 'All' }, download_count: 9 },
      gravel_test: { name: 'Gravel Test', type: 1, tags: ['gravel'], categories: ['floor'], authors: { 'Kies Kai': 'All' }, download_count: 3 },
    })
    if (p === '/polyhaven/assets' && u.searchParams.get('t') === 'hdris') return json({
      sunset_test: { name: 'Sunset Test', type: 0, tags: ['sunset', 'sky', 'clear'], categories: ['outdoor', 'skies'], authors: { 'Himmel Hanna': 'All' }, download_count: 7 },
    })
    if (p === '/polyhaven/files/asphalt_test') return json(phTex('asphalt_test'))
    if (p === '/polyhaven/files/sunset_test') return json({ hdri: { '1k': { hdr: { url: `${base}/dl/sunset_test_1k.hdr`, size: hdr.length, md5: md5(hdr) } }, '2k': { hdr: { url: `${base}/dl/sunset_test_2k.hdr`, size: 9 * 1048576 } } } })
    if ((m = p.match(/^\/dl\/asphalt_test_\w+_1k\.jpg$/))) return bin(JPEG, 'image/jpeg')
    if (p === '/dl/sunset_test_1k.hdr') return bin(hdr, 'application/octet-stream')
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
    res({ base, log, glb, hdr, close: () => srv.close(), env: { SPIELWERK_SKETCHFAB_API: `${base}/sketchfab/v3`, SPIELWERK_POLYHAVEN_API: `${base}/polyhaven`, SPIELWERK_POLYHAVEN_CDN: `${base}/phcdn`, SPIELWERK_AMBIENTCG_API: `${base}/acg` } })
  }))
}

// Einzeln starten (für Fotos von Hand): node tests/fixtures/asset-server.mjs
if (import.meta.url === `file://${process.argv[1]}`) startAssetFixture().then(f => console.log(Object.entries(f.env).map(([k, v]) => `${k}=${v}`).join(' ')))
