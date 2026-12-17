// Renderer: WebGPU wenn möglich, sonst WebGL2. "#webgl" erzwingt WebGL2.
import * as THREE from 'three/webgpu'

export async function createRenderer(canvas, want = 'auto') {
  const tryMake = async (forceWebGL) => {
    const r = new THREE.WebGPURenderer({ canvas, antialias: true, forceWebGL })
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
      const info = renderer.backend.adapter?.info
      adapter = info ? [info.vendor, info.architecture, info.description].filter(Boolean).join(' ') || 'WebGPU' : 'WebGPU'
    }
  } catch { }
  renderer.setPixelRatio(Math.min(devicePixelRatio || 1, 2))
  return { renderer, backend, adapter }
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
