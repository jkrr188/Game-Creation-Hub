import { Scene, Mesh, MeshStandardMaterial, Matrix4, BufferGeometry, DoubleSide } from 'three/webgpu'
import { GLTFExporter } from 'three/addons/exporters/GLTFExporter.js'

// Geometrie im Weltkoordinatensystem festhalten. Keine Spielobjekte, Skripte oder Nutzerdaten serialisieren.
export async function exportScene(source, slug) {
  if (!source) throw Error('Vorschau noch nicht bereit.')
  const scene = new Scene(), shapes = new Map(), colors = new Map()
  scene.name = slug
  const transform = new Matrix4()
  let bytes = 0, skipped = 0
  function material(m) {
    if (!colors.has(m)) colors.set(m, new MeshStandardMaterial({
      color: m.color?.clone() || 0x999999, roughness: m.roughness ?? 0.8, metalness: m.metalness ?? 0,
      vertexColors: !!m.vertexColors, side: DoubleSide,
    }))
    return colors.get(m)
  }
  function geometry(g) {
    if (shapes.has(g)) return shapes.get(g)
    const shape = new BufferGeometry()
    for (const key of ['position', 'normal', 'uv', 'color']) {
      const attr = g.getAttribute(key)
      if (!attr) continue
      bytes += attr.array.byteLength
      shape.setAttribute(key, attr)
    }
    if (g.index) { bytes += g.index.array.byteLength; shape.setIndex(g.index) }
    if (bytes > 96 * 1024 * 1024) throw Error('Mehr als 96 MB Geometrie. Versuche eine kompaktere Welt.')
    for (const group of g.groups) shape.addGroup(group.start, group.count, group.materialIndex)
    shapes.set(g, shape)
    return shape
  }
  source.updateMatrixWorld(true)
  source.traverseVisible(obj => {
    if (!obj.isMesh) return
    const mats = Array.isArray(obj.material) ? obj.material : [obj.material]
    if (!obj.geometry?.attributes.position || obj.isSkinnedMesh || obj.isBatchedMesh || mats.some(m => !m || !m.visible || m.opacity < 0.3 || m.isShaderMaterial)) {
      skipped++; return
    }
    const shape = geometry(obj.geometry)
    const mat = Array.isArray(obj.material) ? mats.map(material) : material(obj.material)
    const count = obj.isInstancedMesh ? obj.count : 1
    if (scene.children.length + count > 25000) throw Error('Mehr als 25.000 Objekte. Versuche eine kompaktere Welt.')
    for (let i = 0; i < count; i++) {
      const mesh = new Mesh(shape, mat)
      mesh.name = obj.name || obj.userData.role || 'Mesh'
      mesh.matrixAutoUpdate = false
      mesh.matrix.copy(obj.matrixWorld)
      if (obj.isInstancedMesh) { obj.getMatrixAt(i, transform); mesh.matrix.multiply(transform) }
      scene.add(mesh)
    }
  })
  if (!scene.children.length) throw Error('Keine exportierbaren Objekte.')
  const data = await new GLTFExporter().parseAsync(scene, { binary: true })
  const a = document.createElement('a')
  a.href = URL.createObjectURL(new Blob([data], { type: 'model/gltf-binary' }))
  a.download = slug + '.glb'
  a.click()
  setTimeout(() => URL.revokeObjectURL(a.href), 30000)
  return scene.children.length + ' Objekte · ' + (data.byteLength / 1048576).toFixed(1) + ' MB · ' + skipped + ' Meshes übersprungen'
}
