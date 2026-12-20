import { detailRange, groundDetail, tussock, vergeMaterial } from '../alpine.js'
import * as T from 'three/webgpu'
import { spruce } from '../moto/gear.js'
import { clamp } from './stage.js'

export async function landscape(root, c, r, seed) {
  const snow = r.variant === 2,
    tar = r.variant === 1,
    w = c.width
  const texture = async (path) => {
    try {
      const t = await new T.TextureLoader().loadAsync('./assets/library/' + path + '/color.jpg')
      t.colorSpace = T.SRGBColorSpace
      t.wrapS = t.wrapT = T.RepeatWrapping
      t.anisotropy = 4
      return t
    } catch {
      return null
    }
  }
  const [track, grass, rock] = await Promise.all([
    texture(c.texture),
    texture(snow ? 'gelaende/schnee' : 'gelaende/gras_wild'),
    texture('gelaende/fels'),
  ])
  const mat = (map, color) =>
    new T.MeshStandardMaterial({ map, color, vertexColors: true, side: T.DoubleSide, roughness: 0.92 })
  const surface = mat(track, tar ? 0xd4d8db : snow ? 0xf9fcff : 0xf9d9b0)
  const bank = mat(grass, snow ? 0xd8e6ff : 0xb3bb79),
    cliff = mat(rock, snow ? 0xccd0db : 0x958473)
  const white = new T.MeshStandardMaterial({ color: 0xf6ede1 }),
    steel = new T.MeshStandardMaterial({ color: 0x959995, metalness: 0.39 }),
    dark = new T.MeshStandardMaterial({ color: 0x231e21 }),
    red = new T.MeshStandardMaterial({ color: 0xe83214 }),
    needle = new T.MeshStandardMaterial({ color: snow ? 0x91a297 : 0x26513d }),
    tree = spruce(),
    box = new T.BoxGeometry(),
    stone = new T.IcosahedronGeometry(1, 0)
  const boulder = cliff.clone()
  boulder.vertexColors = false
  const chunks = [],
    tufts = tussock(),
    blades = vergeMaterial()
  let detailed = false
  const dummy = new T.Object3D()
  let rand = seed | 0
  const rng = () => (rand = (Math.imul(rand, 1664525) + 1013904223) >>> 0) / 4294967296
  for (let start = -40; start < c.length + 60; start += 80) {
    const group = new T.Group()
    root.add(group)
    chunks.push({ start, group })
    const end = Math.min(start + 80, c.length + 60)
    function ribbon(offsets, material, height, tile = 6) {
      const positions = [],
        colors = [],
        uv = [],
        indices = []
      for (let s = start; s <= end; s++) {
        const a = c.at(s)
        for (let j = 0; j < offsets.length; j++) {
          const l = offsets[j],
            p = c.at(s, l),
            k = positions.length / 3,
            m = offsets.length
          const [rise, tone] = height(s, l, j)
          positions.push(p.x, p.y + rise, p.z)
          uv.push(l / tile, s / tile)
          const daylight = 0.95 + 0.05 * Math.sin(s * 0.53 + l * 0.62)
          const shade = tone * daylight
          colors.push(shade, shade, shade)
          if (s > start && j) indices.push(k - m - 1, k - 1, k, k - m - 1, k, k - m)
        }
      }
      const geo = new T.BufferGeometry()
      for (const [name, v, n] of [
        ['position', positions, 3],
        ['uv', uv, 2],
        ['color', colors, 3],
      ])
        geo.setAttribute(name, new T.Float32BufferAttribute(v, n))
      geo.setIndex(indices)
      geo.computeVertexNormals()
      const m = new T.Mesh(geo, material)
      m.receiveShadow = true
      group.add(m)
    }
    const offsets = [-w, -w + 0.46, -2.62, -2.05, -1.62, -0.52, 0, 0.52, 1.62, 2.05, 2.62, w - 0.46, w]
    ribbon(
      offsets,
      surface,
      (s, l, j) => [0, [0.45, 0.95, 0.94, 0.62, 0.76, 1, 1.06, 1, 0.76, 0.62, 0.94, 0.95, 0.45][j]],
      4,
    )
    const batches = new Map()
    function prop(geo, material, d, l, h, x, y, z, turn = 0, tilt = 0) {
      const a = c.at(d, l)
      dummy.position.set(a.x, a.y + h, a.z)
      dummy.scale.set(x, y, z)
      dummy.rotation.set(-a.slope, a.h + turn, tilt, 'YXZ')
      dummy.updateMatrix()
      const key = geo.uuid + material.uuid
      if (!batches.has(key)) batches.set(key, { geo, material, items: [] })
      batches.get(key).items.push(dummy.matrix.clone())
    }
    for (const sign of [-1, 1]) {
      const hill = sign === 1
      const edge = [w, w + 1, w + 2.6, w + 5, w + 9, w + 15, w + 24].map((v) => v * sign)
      if (sign < 0) edge.reverse()
      const rise = (s, l) => {
        const a = Math.max(0, Math.abs(l) - w - 2)
        return (
          a * (hill ? 0.64 + 0.25 * Math.sin(s * 0.069) + 0.12 * Math.cos(s * 0.16) : -0.35) +
          Math.min(1, a) * Math.sin(s * 0.51 + l) * 0.28
        )
      }
      ribbon(edge, hill ? cliff : bank, (s, l) => [rise(s, l), 0.79 + 0.16 * Math.sin(0.22 * s + l)], 5)
      for (let s = start; s < end; s++) {
        if (!snow)
          for (let j = 0; j < 3; j++) {
            const d = s + j * 0.33,
              l = sign * (w + 0.38 + 1.25 * (1 + Math.sin(d * 3.1 + sign * 7)))
            const k = 0.48 + 0.36 * (1 + Math.sin(d * 2.7 + sign))
            prop(tufts, blades, d, l, rise(d, l) - 0.02, k, k, k, d)
          }
        if (s % 12 === 0) {
          prop(box, white, s, sign * (w + 0.55), 0.47, 0.14, 0.95, 0.16)
          prop(box, red, s, sign * (w + 0.55), 0.77, 0.16, 0.17, 0.18)
        }
        if (!hill && s % 4 === 0) {
          prop(box, steel, s, sign * (w + 2.16), 0.52, 0.23, 0.34, 4.35)
          prop(box, dark, s, sign * (w + 2.16), 0.37, 0.14, 0.75, 0.19)
        }
        if (tar && s % 10 === 0) prop(box, white, s, 0, 0.015, 0.1, 0.02, 3)
        if (tar && s % 2 === 0) prop(box, white, s, sign * (w - 0.29), 0.014, 0.1, 0.02, 2.05)
        if (s % 2 === 0) {
          const l = sign * (w + 4 + rng() * 12),
            size = 0.68 + rng() * 1.14,
            base = rise(s, l)
          prop(tree, needle, s, l, base - 0.29, size, size, size, rng() * 6)
          prop(box, dark, s, l, base + size * 0.87, 0.24 * size, 2.6 * size, 0.24 * size)
          if (hill) {
            const lane = w + 4.9 + rng() * 2,
              h = 1.1 + rng() * 2.2
            prop(stone, boulder, s, lane, rise(s, lane) - 0.44, h * 0.84, h, 2.42, rng(), rng() * 0.7)
          }
        }
        if (!tar) {
          const l = sign * (w - 0.23 + rng() * 1.67),
            size = 0.04 + rng() * 0.16
          prop(stone, boulder, s, l, 0, size, size * 0.59, size * 1.23, rng())
        }
      }
    }
    for (const n of c.notes) {
      if (n.s >= start && n.s < end) {
        const side = -n.dir
        for (let j = 0; j < 4; j++) {
          const s = n.s + 6 + j * 7,
            l = side * (w + 1.23)
          prop(box, dark, s, l, 0.85, 0.11, 1.7, 0.1)
          prop(box, white, s, l, 1.58, 1.25, 1.04, 0.09, n.dir * -0.27)
          for (const dir of [-1, 1])
            prop(box, red, s - 0.07, l, 1.58 + dir * 0.21, 0.65, 0.19, 0.075, n.dir * -0.27, n.dir * dir * -0.8)
        }
      }
    }
    for (const d of [14, c.length]) {
      if (d < start || d >= end) continue
      for (const sign of [-1, 1]) {
        prop(box, dark, d, sign * (w + 0.35), 2.7, 0.55, 5.4, 0.56)
        for (let j = 0; j < 6; j++)
          prop(box, j % 2 ? white : red, d, sign * (w + 0.35), 0.47 + j * 0.64, 0.6, 0.6, 0.59)
      }
      prop(box, dark, d, 0, 5.22, 2 * w + 1.4, 1.32, 0.56)
      const canvas = document.createElement('canvas')
      canvas.width = 1024
      canvas.height = 128
      const ctx = canvas.getContext('2d')
      ctx.fillStyle = '#151a23'
      ctx.fillRect(0, 0, 1024, 128)
      ctx.fillStyle = '#ffe254'
      ctx.font = 'italic 900 84px sans-serif'
      ctx.textAlign = 'center'
      ctx.fillText(d === 14 ? 'PASS 17   /   START' : 'PASS 17   /   ZIEL', 512, 95)
      const map = new T.CanvasTexture(canvas)
      map.colorSpace = T.SRGBColorSpace
      const banner = new T.Mesh(new T.PlaneGeometry(2 * w, 1.18), new T.MeshBasicMaterial({ map }))
      const a = c.at(d - 0.35)
      banner.position.set(a.x, a.y + 5.22, a.z)
      banner.rotation.y = a.h + Math.PI
      group.add(banner)
    }
    for (const { geo, material, items } of batches.values()) {
      const m = new T.InstancedMesh(geo, material, items.length)
      items.forEach((v, i) => m.setMatrixAt(i, v))
      if (geo === tufts) chunks.at(-1).grass = m
      m.receiveShadow = true
      m.castShadow = geo === tree || geo === stone
      group.add(m)
    }
  }
  // Far ridge sits across the valley, independent of the tight bends in the foreground.
  const mountains = new T.InstancedMesh(
    new T.ConeGeometry(1, 1, 8),
    new T.MeshStandardMaterial({ color: snow ? 0xabc2d7 : 0x697977, flatShading: true }),
    80,
  )
  for (let j = 0; j < 80; j++) {
    const d = (j * c.length) / 80,
      a = c.at(d)
    dummy.position.set(a.x - 185 - rng() * 70, a.y - 15, d * 0.84)
    dummy.rotation.set(0, rng() * 3, 0.18)
    dummy.scale.set(107, 105 + rng() * 165, 98)
    dummy.updateMatrix()
    mountains.setMatrixAt(j, dummy.matrix)
  }
  root.add(mountains)
  return (s, quality) => {
    if (!detailed && detailRange(quality) >= 75) {
      groundDetail(surface, c.texture, tar ? 0.32 : 0.56)
      groundDetail(cliff, 'gelaende/fels', 0.72)
      detailed = true
    }
    const reach = detailRange(quality)
    for (const chunk of chunks)
      if (chunk.grass) chunk.grass.visible = reach > 0 && Math.abs(chunk.start + 40 - s) < reach + 40
    const far = quality === 'low' ? 240 : quality === 'medium' ? 340 : 520
    for (const { start, group } of chunks) group.visible = start + 80 > s - far * 0.52 && start < s + far
  }
}
