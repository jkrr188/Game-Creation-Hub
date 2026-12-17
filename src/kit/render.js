// Renderer: WebGPU wenn möglich, sonst WebGL2. "#webgl" erzwingt WebGL2.
import * as THREE from 'three/webgpu'

export async function createRenderer(canvas, want = 'auto') {
  const tryMake = async (forceWebGL) => {
    const r = new THREE.WebGPURenderer({ canvas, antialias: true, forceWebGL, powerPreference: 'high-performance' })
    await r.init()
    return r
  }
  let renderer
  try { renderer = await tryMake(want === 'webgl' || !('gpu' in navigator)) }
  catch (e) { console.warn('WebGPU fehlgeschlagen, nehme WebGL2', e); renderer = await tryMake(true) }
  const backend = renderer.backend?.isWebGPUBackend ? 'webgpu' : 'webgl2'
  let adapter = 'unbekannt'
  try {
    if (backend === 'webgl2') {
      const gl = renderer.backend.gl, ext = gl.getExtension('WEBGL_debug_renderer_info')
      adapter = ext ? gl.getParameter(ext.UNMASKED_RENDERER_WEBGL) : gl.getParameter(gl.RENDERER)
    } else {
      // Eigene Adapter-Abfrage (gleiche Vorgabe „Leistung“) nur für den Namen der Grafikkarte
      const a = await navigator.gpu.requestAdapter({ powerPreference: 'high-performance' })
      const info = a?.info || (await a?.requestAdapterInfo?.())
      adapter = info ? [info.vendor, info.architecture, info.description, info.device].filter(Boolean).join(' ') || 'WebGPU' : 'WebGPU'
      // Chrome nennt bei WebGPU meist nur Hersteller + Architektur („nvidia lovelace“). Den Kartennamen
      // („RTX 4060 Laptop GPU“) liefert ein kurzes WebGL2-Hilfs-Canvas mit gleicher Leistungs-Vorgabe.
      // (nur wenn beide denselben Hersteller nennen – sonst zeigt WebGL evtl. die andere GPU eines Zwei-GPU-Laptops)
      const name = webglName(), vendor = String(info?.vendor || '').toLowerCase()
      if (name && (!vendor || name.toLowerCase().includes(vendor)) && !adapter.toLowerCase().includes(name.toLowerCase())) adapter = adapter === 'WebGPU' ? name : `${adapter} · ${name}`
    }
  } catch { }
  renderer.setPixelRatio(Math.min(devicePixelRatio || 1, 2))
  return { renderer, backend, adapter }
}

function webglName() {
  try {
    const gl = document.createElement('canvas').getContext('webgl2', { powerPreference: 'high-performance' })
    if (!gl) return ''
    const ext = gl.getExtension('WEBGL_debug_renderer_info')
    const n = ext ? gl.getParameter(ext.UNMASKED_RENDERER_WEBGL) : ''
    gl.getExtension('WEBGL_lose_context')?.loseContext()
    return String(n || '')
  } catch { return '' }
}

export function createStats(n = 120) {
  const t = []
  return {
    frame(ms) { t.push(ms); if (t.length > n) t.shift() },
    snapshot() {
      if (!t.length) return { fps: 0, p95FrameMs: 0 }
      const avg = t.reduce((a, b) => a + b, 0) / t.length
      const s = [...t].sort((a, b) => a - b)
      return { fps: Math.round(1000 / avg), p95FrameMs: +s[Math.floor(s.length * 0.95)].toFixed(1) }
    },
  }
}
