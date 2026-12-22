// Zu-Fuß-Kit + Bau-Kit: Stadtviertel (world.viertel) und einzelne Häuser (world.haeuser) in die Fuß-Welt setzen.
// Feste Kollision (ein Rapier-Körper), Türen als kinematische Körper (gehen für Spieler UND Gegner auf),
// Glas in eigener Gruppe (blockiert Laufen, nicht Kugeln/Sicht), Boden-Art je Tag, Deckungspunkte an Autos/Tonnen/Möbeln.
import { viertel, haus, bauRapier, licht, Batch, auswahlGruppe, seeded, setzeNacht, szene, kriegsluft, lichtkegel } from '../bau/index.js'

const SURF = { moebel: 'holz', tuer: 'holz', baum: 'holz', auto: 'metall', kabine: 'metall', mast: 'metall', tonne: 'metall', zaun: 'metall', gelaender: 'metall', treppe: 'stein', sandsack: 'erde', barrikade: 'holz', schutt: 'stein', wagen: 'metall' }
const COVER = new Set(['auto', 'tonne', 'moebel', 'zaun', 'sandsack', 'barrikade', 'wagen'])

/** ctx: { W, tier, R, world, root, group(tag) → Kollisionsgruppen, surfOf (Map), cover(x, z, w, d, yaw, h, yUnten, punkte? [[lx, lz, nx, nz]]) } */
export function buildBau({ W, tier, R, world, root, group, surfOf, cover, auge, sonne }) {
  const parts = [], sammel = W.viertel && auge ? new Batch() : null // alles Unbewegte draußen in einer Sammel-Geometrie
  if (W.viertel) parts.push(viertel({ tier, ...W.viertel, sammel }))
  for (const h of W.haeuser || []) parts.push(haus({ tier, ...h }))
  if (!parts.length) return null
  const phys = [], extra = []
  function koerper(b) {
    const p = bauRapier(R, world, b, { groups: d => group(d.tag) })
    const descs = b.colliders.filter(d => d.type === 'box')
    p.colliders.forEach((c, i) => {
      const d = descs[i]; if (!d) return
      // Hausböden (über Straßenniveau) klingen nach Holz, Straße/Gehweg nach Stein
      surfOf.set(c.handle, d.tag === 'boden' ? (d.center[1] > -0.2 ? 'holz' : 'stein') : d.tag === 'glas' ? 'glas' : SURF[d.tag] || 'stein')
      const h = d.halfExtents[1] * 2
      if (d.auto) (d.auto.cols ||= []).push(c)
      if (d.tag === 'auto') { // Autos: Deckung neben Haube und Kofferraum (dort schießt man drüber) und hinter Bug/Heck
        const w = d.auto.w / 2 + 0.6, l = d.auto.l / 2 + 0.6, q = d.auto.l * 0.37
        cover(d.auto.x, d.auto.z, 0, 0, d.auto.yaw * 180 / Math.PI, h, 0, [[w, q, 1, 0], [w, -q, 1, 0], [-w, q, -1, 0], [-w, -q, -1, 0], [0, l, 0, 1], [0, -l, 0, -1]])
      } else if (COVER.has(d.tag) && h >= 0.9 && h < 2.4 && !d.quat && !d.dynamic) cover(d.center[0], d.center[2], d.halfExtents[0] * 2, d.halfExtents[2] * 2, (d.rotationY || 0) * 180 / Math.PI, h, d.center[1] - d.halfExtents[1])
    })
    phys.push(p)
  }
  for (const b of parts) { root.add(b.group); koerper(b) }
  // Straßenkampf-Szenen (bau/aufstand.js) nachträglich in das Viertel stellen, alle eines Aufrufs in EINER Geometrie.
  // liste = [{ name, x, z, yaw (Grad), … }] → [{ x, z, yaw (rad), w, l }] (belegte Flächen)
  function szenen(liste) {
    const batch = new Batch(), out = { colliders: [], feuer: [], rauch: [], lichter: [], kegel: [], hindernisse: [] }
    liste.forEach(({ name, yaw = 0, ...o }, i) => { const s = szene(name, { tier, seed: 11 + i * 7, ...o, batch, yaw: yaw * Math.PI / 180 }); for (const k in out) out[k].push(...s[k]) })
    koerper(out)
    const g = auswahlGruppe(batch, { tier, name: 'szenen', auge, sonne }); batch.buckets.clear()
    if (out.feuer.length) { const l = kriegsluft({ feuer: out.feuer, rauch: tier === 'low' ? out.rauch.slice(0, 2) : out.rauch }); g.add(l) }
    if (out.kegel.length && licht.nacht > 0.4 && tier !== 'low') g.add(lichtkegel(out.kegel))
    root.add(g); extra.push(g); if (tier !== 'low') city?.lichtDazu?.(out.lichter)
    return out.hindernisse
  }
  const city = W.viertel ? parts[0] : null
  const houses = [...(city?.haeuser || []), ...parts.filter(b => b !== city)]
  // Grenze: Viertel-Rand (unsichtbare Mauern). Einzelne Häuser: Platz ringsum (world.platz, Standard 25 m), damit man hinein kommt
  let bounds = null
  const platz = W.platz ?? 25
  for (const b of parts) {
    const bb = b.bounds || (() => { const r = (b.radius || 8) + platz, x = b.group.position.x, z = b.group.position.z; return { x0: x - r, x1: x + r, z0: z - r, z1: z + r } })()
    bounds = bounds ? { x0: Math.min(bounds.x0, bb.x0), x1: Math.max(bounds.x1, bb.x1), z0: Math.min(bounds.z0, bb.z0), z1: Math.max(bounds.z1, bb.z1) } : { ...bb }
  }
  // Umland: Häuserreihen rund um das Viertel (nur Kulisse, ohne Kollision/Innenleben), damit am Rand Stadt statt Leere ist
  const kulisse = []
  if (city && W.umland !== false && tier !== 'low') {
    const v = W.viertel, b = city.bounds, seed = (v.seed ?? 1) * 31 + 7
    const strip = (bl, k, legen) => { const s = viertel({ ...v, tier, seed: seed + k, bloecke: bl, begehbar: 0, autos: 0.35, baeume: 0.4, lichter: 0, backen: true, sammel, blick: b, legen }); s.group.traverse(o => { if (o.isMesh) o.castShadow = o.userData.castShadow = false }); root.add(s.group); kulisse.push(s) }
    const nx = v.bloecke?.[0] ?? 3, nz = v.bloecke?.[1] ?? 3, mx = (b.x0 + b.x1) / 2, mz = (b.z0 + b.z1) / 2
    strip([nx + 2, 1], 0, (w, d) => [mx, b.z0 - 1 - d / 2]); strip([nx + 2, 1], 1, (w, d) => [mx, b.z1 + 1 + d / 2]) // Nord/Süd: über die ganze Breite (+ Ecken)
    strip([1, nz], 2, w => [b.x0 - 1 - w / 2, mz]); strip([1, nz], 3, w => [b.x1 + 1 + w / 2, mz])                // West/Ost
  }
  // Ferner Häuserring (alle Stufen, ein Mesh je Material, ohne Schatten): schließt jede Straße, die das Viertel verlässt,
  // mit einer Fassade ab – auf Niedrig direkt am Rand, sonst hinter der Kulisse
  if (city && W.umland !== false) {
    let r = { ...city.bounds }
    for (const { bounds: q } of kulisse) r = { x0: Math.min(r.x0, q.x0), x1: Math.max(r.x1, q.x1), z0: Math.min(r.z0, q.z0), z1: Math.max(r.z1, q.z1) }
    ring(r, (W.viertel.seed ?? 1) * 53 + 3, W.viertel.krieg > 0 ? 0.08 : 0.35, sammel)
  }
  if (sammel) { const g = sammel.gruppe = auswahlGruppe(sammel, { tier, name: 'stadt', auge, sonne }); sammel.buckets.clear(); root.add(g); kulisse.push({ group: g, bounds }) }
  return {
    city, houses, parts, bounds, kulisse, szenen,
    setNass(v) { licht.nass.value = Math.max(0, Math.min(1, +v || 0)) }, // nasse Straße mit Pfützen (world.nass)
    setNacht: setzeNacht,
    // jeden Physik-Schritt: Türen (Spieler + Gegner), Innenleben nah/fern, Lichter; dann Tür-Körper nachziehen
    update(dt, pos, others) {
      // Spieler in einem Haus: Innenleben der anderen Häuser nur noch ganz nah (12 m) → viel weniger Draw-Calls drinnen
      const inH = houses.find(h => h.inside) || null
      if (city) city.fremdDrinnen = !!inH && !city.haeuser.includes(inH)
      for (const h of houses) if (!city?.haeuser.includes(h)) h.lodNah = inH && inH !== h ? 12 : null
      for (const b of parts) b.update(dt, pos, others); for (const p of phys) p.sync()
    },
    get drinnen() { return houses.find(h => h.inside) || null },
    dispose() { for (const p of phys) p.dispose(); for (const b of [...parts, ...kulisse]) root.remove(b.group); for (const g of extra) root.remove(g) },
  }
}

// Häuserring als reine Kulisse: Blöcke entlang der Außenkante von rect (Fassade + Fensterreihen nach innen, Flachdach)
const RING_FASS = ['putz_creme', 'putz_ocker', 'putz_grau', 'putz_weiss', 'ziegel_rot', 'ziegel_hell', 'beton', 'putz_alt']
function ring(rect, seed, an, sammel) {
  const r = seeded(seed), B = new Batch(sammel), D = 14, gap = 1
  const side = (ax, az, ux, uz, len, yaw, ecke) => { // entlang a + u·t, Front zeigt nach innen (lokal +z); ecke = über die Ecken hinaus
    const e0 = ecke ? D + gap : 0
    let t = -e0
    while (t < len + e0 - 0.5) {
      const w = Math.min(r.range(10, 18), len + e0 - t), fl = r.int(4, 8), fh = 3.1, H = fl * fh + 0.6
      const m = t + w / 2, cx = ax + ux * m - Math.sin(yaw) * (D / 2 + gap), cz = az + uz * m - Math.cos(yaw) * (D / 2 + gap)
      const fass = r.pick(RING_FASS), cols = Math.max(1, Math.floor((w - 1) / 2.8)), lit = r() * an
      B.at(cx, 0, cz, yaw, b => {
        b.box({ pz: fass, px: fass, nx: fass, py: 'flachdach' }, [0, H / 2, 0], [w, H, D])
        b.box('sockel', [0, 0.3, D / 2 + 0.02], [w, 0.6, 0.04])
        for (let e = 0; e < fl; e++) for (let k = 0; k < cols; k++) {
          const x = -w / 2 + w * (k + 0.5) / cols, y = e * fh + (e ? 0.95 : 1.1)
          b.box({ pz: r() < lit ? 'glas_licht' : r() < 0.5 ? 'glas_tag' : 'glas_dunkel' }, [x, y + 0.75, D / 2 + 0.012], [1.25, 1.5, 0.01])
          b.box({ pz: 'fensterbank', py: 'fensterbank' }, [x, y - 0.03, D / 2 + 0.05], [1.4, 0.05, 0.08])
        }
      })
      t += w
    }
  }
  B.seg = { schatten: false }
  const { x0, x1, z0, z1 } = rect
  side(x0, z0, 1, 0, x1 - x0, 0, true)            // Nord (−z), Front nach +z, mit Ecken
  side(x1, z1, -1, 0, x1 - x0, Math.PI, true)     // Süd (+z)
  side(x1, z0, 0, 1, z1 - z0, -Math.PI / 2)       // Ost (+x), Front nach −x
  side(x0, z1, 0, -1, z1 - z0, Math.PI / 2)       // West (−x)
}
