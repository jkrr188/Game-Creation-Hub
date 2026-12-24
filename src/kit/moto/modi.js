// Rennmodi für Motocross (spec.race.modus), eingebunden von src/kit/moto.js:
//   'rennen'  Startgatter, Gegner, Runden (Standard)
//   'ko'      nach jeder Runde fällt der Letzte raus, so viele Runden wie Gegner (Logik in moto.js, koSchritt)
//   'geist'   eine Runde gegen die eigene beste Fahrt: createGeist (durchsichtiges Motorrad, Abstand in Sekunden)
//   'lawine'  Start auf halber Strecke, eine Schneewand jagt bis zur Ziellinie: createLawine
// Physik und HUD bleiben in moto.js; hier stehen nur Aufnahme/Wiedergabe des Geistes und Ort + Bild der Lawine.
import * as THREE from 'three/webgpu'
import { buildBike } from './bike.js'
import { newPose, applyPose } from './race.js'
import { wolkenFeld } from './orte.js'

const clamp = (v, a, b) => Math.max(a, Math.min(b, v))
const wrap = a => Math.atan2(Math.sin(a), Math.cos(a))
export const MODI = ['rennen', 'ko', 'geist', 'lawine']

// ---------- Geist ----------
const HZ = 10, FELDER = ['x', 'y', 'z', 'yaw', 'pitch', 'roll', 'steer', 'stand', 'speed', 'air', 'whip', 'lift'], WINKEL = new Set(['yaw', 'pitch', 'roll'])
const BREITE = FELDER.length + 1 // + zurückgelegte Meter (für den Zeitabstand)

/** createGeist({ root, key, shell }) – key = Strecke (track.version). Gespeichert wird im Spielstand des Spiels
 *  (shell.speicher, Pfad geist.<key>), ohne ihn im localStorage; im Probespiel des Bots (shell.probe) gar nicht. */
export function createGeist({ root, key, shell }) {
  const pfad = ['geist', String(key).replace(/\./g, '-')], lokal = 'spielwerk-geist:' + key
  let alt = null, neu = [], naechst = 0, zeiger = 0, model = null
  const st = newPose()
  try {
    const roh = shell?.speicher ? shell.speicher.get(pfad, null) : JSON.parse(localStorage.getItem(lokal) || 'null')
    const d = typeof roh?.d === 'string' ? roh.d.split(',').map(Number) : []
    if (roh?.zeit > 0 && d.length >= BREITE * 20 && d.length % BREITE === 0 && d.every(Number.isFinite)) alt = { zeit: roh.zeit, d: d.map(v => v / 100), n: d.length / BREITE }
  } catch { /* kaputter Stand: ohne Geist weiter */ }
  if (alt) {
    // Durchsichtig und unbeleuchtet: ein Material für alles. Ohne userData.role lässt der Stil-Wechsel es in Ruhe
    const mat = new THREE.MeshBasicMaterial({ color: 0x7fe9ff, transparent: true, opacity: 0.3, depthWrite: false })
    model = buildBike({ number: 0, dash: false })
    model.bike.traverse(o => { if (!o.isMesh) return; o.material = mat; o.castShadow = o.receiveShadow = false; o.renderOrder = 3; delete o.userData.role })
    model.bike.name = 'geist'; model.bike.visible = false; root.add(model.bike)
  }
  return {
    get da() { return !!alt }, get zeit() { return alt?.zeit ?? null },
    start() { neu = []; naechst = 0; zeiger = 0; if (model) model.bike.visible = false },
    // Eigene Fahrt mitschreiben (t = Rennzeit, pose = Spieler-Pose, prog = Meter seit Start)
    merke(t, pose, prog) {
      if (t < naechst || neu.length > BREITE * HZ * 400) return
      naechst += 1 / HZ // fester Takt: Probe j gehört zur Zeit j / HZ
      for (const k of FELDER) neu.push(Math.round((WINKEL.has(k) ? wrap(pose[k]) : pose[k]) * 100))
      neu.push(Math.round(prog * 100))
    },
    // Sekunden hinter (+) oder vor (−) dem Geist: wann war er an derselben Stelle?
    abstand(prog, t) {
      if (!alt) return null
      while (zeiger < alt.n - 1 && alt.d[(zeiger + 1) * BREITE - 1] < prog) zeiger++
      return t - zeiger / HZ
    },
    zeige(t, dt, clock, eye) {
      if (!model) return
      const f = Math.min(alt.n - 1.001, Math.max(0, t * HZ)), i = Math.floor(f), k = f - i
      FELDER.forEach((name, j) => { const a = alt.d[i * BREITE + j], b = alt.d[(i + 1) * BREITE + j]; st[name] = WINKEL.has(name) ? a + wrap(b - a) * k : a + (b - a) * k })
      st.tp = st.air > 0.5 ? -0.12 : 0.04
      // Direkt vor der Linse würde er das Bild füllen
      model.bike.visible = t * HZ < alt.n + HZ && Math.hypot(st.x - eye.x, st.y + 0.8 - eye.y, st.z - eye.z) > 2.6
      if (model.bike.visible) applyPose(model, st, dt, root, clock)
    },
    weg() { if (model) model.bike.visible = false },
    // Ziel: Abstand zur alten Bestfahrt (null = es gab keine); schnellere Fahrt wird der neue Geist
    fertig(zeit) {
      const diff = alt ? zeit - alt.zeit : null
      if (!shell?.probe && neu.length >= BREITE * 20 && (diff == null || diff < 0)) {
        const stand = { zeit: Math.round(zeit * 100) / 100, d: neu.join(',') }
        try { if (shell?.speicher) shell.speicher.set(pfad, stand); else localStorage.setItem(lokal, JSON.stringify(stand)) } catch { /* Speicher voll oder gesperrt */ }
      }
      return diff
    },
  }
}

// ---------- Lawine ----------
const TEMPO = { leicht: 17, normal: 19.5, schwer: 21.5 }, VORSPRUNG = 46, TIEFE = 18

/** createLawine({ T, root, side, stufe }) – Schneewand quer über die Strecke. s = Front in Metern seit Start (wie b.prog). */
export function createLawine({ T, root, side, stufe }) {
  const tempo = TEMPO[stufe] || TEMPO.normal, N = 110, breit = T.W + 11
  // Brocken: Rollen-Material, folgt damit dem Stil (Toon, Retro, Realistisch …)
  const brocken = new THREE.InstancedMesh(new THREE.DodecahedronGeometry(1, 0), new THREE.MeshBasicMaterial(), N)
  brocken.userData.role = 'rock'; brocken.userData.matOpts = { color: 0xf4f8ff }; brocken.frustumCulled = false; brocken.name = 'lawine'; root.add(brocken)
  const staub = wolkenFeld(root, 84, { opacity: 0.62, name: 'lawinen-staub' })
  const teile = Array.from({ length: N }, () => ({ d: (Math.random() * 2 - 1) * breit, b: Math.random() ** 1.4 * TIEFE, s: 0.45 + Math.random() ** 2 * 1.7, ph: Math.random() * 6.3, w: 3 + Math.random() * 4 }))
  const wolken = Array.from({ length: 84 }, (_, i) => ({ d: (Math.random() * 2 - 1) * (breit + 4), b: i < 30 ? Math.random() * 4 - 1 : 3 + Math.random() * (TIEFE + 8), s: i < 30 ? 2.4 + Math.random() * 2.4 : 6 + Math.random() * 5, ph: Math.random() * 6.3, y: i < 30 ? 0.8 : 2.5 + Math.random() * 5 }))
  const M = new THREE.Matrix4(), P = new THREE.Vector3(), Q = new THREE.Quaternion(), E = new THREE.Euler(), S = new THREE.Vector3(), WEISS = new THREE.Color(0xf6faff), GRAU = new THREE.Color(0xcfdcec), c = new THREE.Color()
  let s = 0, log = [], naechst = -1, viel = 1
  return {
    get s() { return s },
    start(prog) { s = prog - VORSPRUNG; log = []; naechst = -1 },
    /** Ein Schritt: läuft mit Grundtempo, zieht bei großem Vorsprung an und lässt nach einem Sturz etwas Luft. → Abstand in m */
    step(dt, prog, { sturz = false, halt = false } = {}) {
      const gap = prog - s
      if (!halt) s += (tempo + clamp((gap - VORSPRUNG) * 0.25, -4, 10)) * (sturz ? 0.7 : 1) * dt
      return prog - s
    },
    // Ort je Zeitpunkt mitschreiben, damit die Wiederholung die Wand an der richtigen Stelle zeigt
    merke(t) { if (t >= naechst) { naechst = t + 0.1; log.push(t, s) } },
    beiZeit(t) { let i = log.length - 2; while (i > 0 && log[i] > t) i -= 2; return i >= 0 ? log[i + 1] : s },
    setQuality(q) { viel = q === 'low' ? 0.5 : q === 'medium' ? 0.75 : 1 },
    setStyle: staub.setStyle,
    render(camera, clock, bei = s) {
      brocken.count = Math.round(N * viel)
      for (let i = 0; i < brocken.count; i++) {
        const t = teile[i], p = side(bei - t.b, t.d), hoch = Math.min(5.5, t.b * 0.42) * (1 - 0.35 * Math.abs(t.d) / breit)
        P.set(p.x, p.y + hoch * 0.8 + t.s * 0.35 + Math.abs(Math.sin(clock * t.w + t.ph)) * (t.b < 4 ? 1.3 : 0.5), p.z)
        brocken.setMatrixAt(i, M.compose(P, Q.setFromEuler(E.set(clock * t.w + t.ph, t.ph, clock * t.w * 0.6)), S.set(t.s, t.s * 0.85, t.s)))
      }
      brocken.instanceMatrix.needsUpdate = true
      staub.beginne(camera)
      wolken.forEach((w, i) => {
        if (i >= wolken.length * viel) return staub.leer(i)
        const p = side(bei - w.b, w.d), puls = 1 + 0.16 * Math.sin(clock * 2.6 + w.ph)
        staub.setze(i, p.x, p.y + w.y + Math.sin(clock * 1.7 + w.ph) * 0.6, p.z, w.s * puls, w.s * puls, c.copy(GRAU).lerp(WEISS, clamp(w.y / 6, 0, 1)), w.ph + clock * 0.25)
      })
      staub.fertig()
    },
  }
}
