import { checkStart } from './playcheck.js'

// A fresh preview exercises the rebuilt game while the editor keeps its own run.
export async function inspectPreview(project, baseline = false, high = false) {
  const frame = document.createElement('iframe')
  frame.title = 'Spielprüfung'
  frame.inert = true
  frame.style.cssText = 'position:fixed;left:-1250px;top:0;width:1200px;height:690px;border:none;pointer-events:none'
  frame.src = location.pathname + '#sw-test=' + encodeURIComponent(project) + (high ? '&webgl&q=high' : '&webgl&q=low')
  document.body.append(frame)
  try {
    const until = Date.now() + (high ? 150000 : 85000)
    while (!frame.contentWindow?.__hub?.ready) {
      if (frame.contentWindow?.__hub?.error) throw Error(frame.contentWindow.__hub.error)
      if (Date.now() > until) throw Error('Vorschau nicht rechtzeitig bereit.')
      await new Promise((resolve) => setTimeout(resolve, 150))
    }
    const hub = frame.contentWindow.__hub
    hub.manual = true
    const game = hub.game(),
      spec = hub.spec()
    if (spec.slug !== project) throw Error('Anderes Spiel in der Vorschau.')
    const metrics = {}
    const canvas = frame.contentDocument.querySelector('#c')
    const pic = document.createElement('canvas')
    pic.width = 576
    pic.height = Math.min(640, Math.round((canvas.height * pic.width) / canvas.width))
    const ctx = pic.getContext('2d')
    const h = pic.height
    pic.height = h * 3
    let row = 0
    const capture = () => {
      if (baseline || row >= 3) return
      hub.stepFrames(0)
      ctx.drawImage(canvas, 0, h * row++, pic.width, h)
    }
    const results = checkStart(game, spec.runtime || 'car', spec, metrics, capture)
    if (baseline) return { metrics, results }
    if (row !== 3) throw Error('Bildfolge unvollständig')
    for (const [index, name] of ['Start', 'Bewegung', 'Aktion'].entries()) {
      const pixels = ctx.getImageData(0, index * h, pic.width, h).data
      const colors = new Set()
      for (let n = 0; n < pixels.length; n += 188)
        colors.add((pixels[n] >> 4) * 256 + (pixels[n + 1] >> 4) * 16 + (pixels[n + 2] >> 4))
      results.push({ ok: colors.size > 12, required: true, text: name + ' · ' + colors.size + ' Farbstufen' })
    }
    let image = pic.toDataURL('image/jpeg', 0.72)
    if (image.length >= 340000) image = pic.toDataURL('image/jpeg', 0.42)
    return { results, metrics, image }
  } finally {
    frame.remove()
  }
}
