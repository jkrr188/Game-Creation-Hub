import { checkStart } from './playcheck.js'

// A fresh preview exercises the rebuilt game while the editor keeps its own run.
export async function inspectPreview(project) {
  const frame = document.createElement('iframe')
  frame.title = 'Spielprüfung'
  frame.inert = true
  frame.style.cssText = 'position:fixed;left:-1250px;top:0;width:1200px;height:690px;border:none;pointer-events:none'
  frame.src = location.pathname + '#sw-test=' + encodeURIComponent(project) + '&webgl&q=low'
  document.body.append(frame)
  try {
    const until = Date.now() + 85000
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
    const results = checkStart(game, spec.runtime || 'car', spec)
    hub.stepFrames(0)
    const canvas = frame.contentDocument.querySelector('#c')
    const pic = document.createElement('canvas')
    pic.width = 640
    pic.height = Math.min(640, Math.round((canvas.height * 640) / canvas.width))
    const ctx = pic.getContext('2d')
    ctx.drawImage(canvas, 0, 0, pic.width, pic.height)
    const pixels = ctx.getImageData(0, 0, pic.width, pic.height).data,
      colors = new Set()
    for (let n = 0; n < pixels.length; n += 188)
      colors.add((pixels[n] >> 4) * 256 + (pixels[n + 1] >> 4) * 16 + (pixels[n + 2] >> 4))
    results.push({ ok: colors.size > 12, required: true, text: 'Gerendertes Bild · ' + colors.size + ' Farbstufen' })
    return { results, image: pic.toDataURL('image/jpeg', 0.65) }
  } finally {
    frame.remove()
  }
}
