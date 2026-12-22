// Funktionen, die IN der Hub-Seite laufen (tools/spielpruefung.mjs reicht sie über seite.auswerten(fn, arg) hinein).
// Sie liegen bewusst in tools/ und nicht in src/: der Hub-Claude darf src/** ändern, die Prüfung soll aber nicht der
// Selbstauskunft des Spiels glauben. Deshalb: keine Importe, keine Variablen von außerhalb, nur lesen – jeder Treiber
// (Playwright, Electron) serialisiert die Funktion als Text.

// Fakten über das geladene Spiel, nur aus window.__hub gelesen (gameDef, spec, shell, laufzeit, styles, scene).
// → { pitchLen, keys, tune:{n,gruppen}, stile, touch, himmel, licht, shell:{menue,pause,musik,speicher,ergebnisSchirm},
//     umfang:{art,n}, zielTypen[], laufzeit, titel }
export function FAKTEN_FN() {
  const H = window.__hub || {}
  const lies = f => { try { return f() } catch { return null } }
  const def = lies(() => H.gameDef()) || {}
  const spec = lies(() => H.spec()) || def
  const laufzeit = lies(() => H.laufzeit()) || (['trail', 'foot', 'huepf', 'moto'].includes(def.runtime) ? def.runtime : 'car')
  const tune = Array.isArray(def.tune) ? def.tune.filter(r => r && typeof r === 'object') : []
  const gruppen = new Set(tune.map(r => r.group).filter(Boolean))
  const K = def.kampagne && Array.isArray(def.kampagne.missionen) ? def.kampagne : null

  // Umfang: Missionen der Kampagne, sonst Strecken (Regler route.variant, z. B. Rallye-Prüfungen), sonst Level
  let umfang = { art: 'einzeln', n: 1 }
  const strecken = tune.find(r => r.key === 'route.variant' && Array.isArray(r.options))
  if (K && K.missionen.length) umfang = { art: 'missionen', n: K.missionen.length }
  else if (strecken) umfang = { art: 'strecken', n: strecken.options.length }
  else if (Array.isArray(def.levels) && def.levels.length) umfang = { art: 'level', n: def.levels.length }
  else if (def.level && Array.isArray(def.level.teile)) umfang = { art: 'level', n: 1 }

  const zielTypen = new Set()
  for (const m of K ? K.missionen : []) for (const z of Array.isArray(m && m.ziele) ? m.ziele : []) if (z && typeof z.typ === 'string') zielTypen.add(z.typ)

  // Himmel/Licht: im Spiel festgelegt (world.sky / world.light / world.zeit) oder vom Stil in die Szene gesetzt
  // (Himmels-Bild bzw. Umgebungslicht, Sonne) – eine bloße Hintergrundfarbe zählt nicht als Himmel
  const welt = (spec && spec.world) || def.world || {}
  const szene = lies(() => H.scene())
  let sonne = false
  if (szene && typeof szene.traverse === 'function') lies(() => szene.traverse(o => { if (o.isDirectionalLight && o.intensity > 0) sonne = true }))
  const himmel = !!(welt.sky || welt.zeit || (szene && ((szene.background && szene.background.isTexture) || szene.environment)))
  const licht = !!(welt.light || welt.zeit || sonne)

  const shell = H.shell || null
  const frei = ((spec && spec.rules) || def.rules || {}).mode === 'free'
  return {
    titel: String(def.title || ''),
    laufzeit,
    pitchLen: typeof def.pitch === 'string' ? def.pitch.trim().length : 0,
    keys: Array.isArray(def.keys) ? def.keys.length : 0,
    tune: { n: tune.length, gruppen: gruppen.size },
    stile: (lies(() => H.styles()) || []).length,
    touch: Array.isArray(def.touchLabels) || ['foot', 'huepf', 'moto', 'rally'].includes(laufzeit),
    himmel, licht,
    // spec.shell === false: das Spiel bringt ein eigenes Menü mit (Motocross: rideMenu), Musik kommt trotzdem vom Hub
    shell: {
      menue: !!shell || def.shell === false,
      pause: !!shell,
      musik: !!((shell && shell.musik) || lies(() => H.musik())),
      speicher: !!(shell && shell.fortschritt),
      ergebnisSchirm: !!shell || !frei,
    },
    umfang,
    zielTypen: [...zielTypen],
  }
}

// Pixel-Statistik eines Bildes (Data-URL, z. B. JPEG-Screenshot): auf 64×36 verkleinert in ein 2D-Canvas.
// → Promise<{ mittel, sd, dunkel, weiss, farben }>: Helligkeit 0–255 (Mittelwert, Standardabweichung), Anteil
//   der Pixel dunkler als 16 bzw. heller als 240, Zahl der Farbstufen (je Kanal 16 Stufen).
export function PIXEL_FN(dataUrl) {
  return new Promise((fertig, fehler) => {
    const img = new Image()
    img.onerror = () => fehler(new Error('Bild lässt sich nicht lesen'))
    img.onload = () => {
      const W = 64, H = 36, c = document.createElement('canvas')
      c.width = W; c.height = H
      const x = c.getContext('2d', { willReadFrequently: true })
      x.drawImage(img, 0, 0, W, H)
      const d = x.getImageData(0, 0, W, H).data, n = W * H, farben = new Set()
      let summe = 0, quadrat = 0, dunkel = 0, weiss = 0
      for (let i = 0; i < d.length; i += 4) {
        const r = d[i], g = d[i + 1], b = d[i + 2], l = 0.2126 * r + 0.7152 * g + 0.0722 * b
        summe += l; quadrat += l * l
        if (l < 16) dunkel++
        if (l > 240) weiss++
        farben.add((r >> 4) << 8 | (g >> 4) << 4 | (b >> 4))
      }
      const mittel = summe / n, sd = Math.sqrt(Math.max(0, quadrat / n - mittel * mittel))
      const r2 = v => Math.round(v * 100) / 100
      fertig({ mittel: r2(mittel), sd: r2(sd), dunkel: r2(dunkel / n), weiss: r2(weiss / n), farben: farben.size })
    }
    img.src = dataUrl
  })
}
