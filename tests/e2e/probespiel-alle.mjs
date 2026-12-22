// Selbsttest Probespiel-Fahrer (src/kit/fahrer/*.js) im gebauten Hub (dist/hub, vorher „npm run build“; tools/check.mjs
// baut vor Browser-Tests selbst): je Laufzeit ein Spiel, der Bot spielt unverwundbar (gott) so schnell wie möglich durch.
//   downhill (trail) · rallye (rally) · sternensprung (huepf) · dreckflug-mx (moto)
// Erwartet: Zieleinlauf ('sieg'); Motocross und Hüpfspiel dürfen auch in die Zeitgrenze laufen ('zeit'), wenn der Bot
// dabei höchstens 6-mal versetzt wurde. Immer: 0 Fehler im Spiel und auf der Seite, je Spiel unter 90 s,
// __hub.laufzeit() wie erwartet und der Knopf „Probespiel starten“ im System-Reiter ist da.
// Allein: npm run build && node tests/e2e/probespiel-alle.mjs [slug …]
import { existsSync } from 'node:fs'
import { join, resolve } from 'node:path'
import { serviereDist, starteBrowser, oeffneSpiel, probeLauf } from '../../tools/probespiel-kern.mjs'

const t0 = Date.now()
let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }
const DIST = resolve('dist/hub')
if (!existsSync(join(DIST, 'index.html'))) { console.log('dist/hub fehlt – erst „npm run build“.'); process.exit(1) }

const MAX_SCHRITTE = 10800 // 3 Minuten Spielzeit
const SPIELE = [
  { slug: 'downhill', laufzeit: 'trail', zeitOk: false },
  { slug: 'rallye', laufzeit: 'rally', zeitOk: false },
  { slug: 'sternensprung', laufzeit: 'huepf', zeitOk: true },
  { slug: 'dreckflug-mx', laufzeit: 'moto', zeitOk: true },
]
const nur = process.argv.slice(2)
const liste = nur.length ? SPIELE.filter(s => nur.includes(s.slug)) : SPIELE

const browser = await starteBrowser({ treiber: 'playwright' })
const srv = await serviereDist(DIST)
try {
  for (const spiel of liste) {
    const ts = Date.now()
    let seite = null
    try {
      seite = await oeffneSpiel(browser, srv.url, spiel.slug, { breite: 960, hoehe: 540, timeoutMs: 120000 })
      const lage = await seite.auswerten(async () => {
        const H = window.__hub
        // der Knopf erscheint, sobald der Fahrer geladen ist (main.js lädt ihn ohne auf ihn zu warten)
        for (let i = 0; i < 50 && document.getElementById('sysProbe')?.hidden !== false; i++) await new Promise(r => setTimeout(r, 100))
        return { fehler: H.error || null, slug: H.spec?.().slug, laufzeit: H.laufzeit?.(), knopf: document.getElementById('sysProbe')?.hidden === false, probespiel: typeof H.probespiel === 'function' }
      })
      check(!lage.fehler && lage.slug === spiel.slug, `${spiel.slug}: Hub startet das Spiel (${lage.fehler || lage.slug})`)
      check(lage.laufzeit === spiel.laufzeit, `${spiel.slug}: Laufzeit ${lage.laufzeit} (erwartet ${spiel.laufzeit})`)
      check(lage.probespiel && lage.knopf, `${spiel.slug}: Probespiel und Knopf „Probespiel starten“ im System-Reiter`)
      const vorher = seite.fehler.length
      const b = await probeLauf(seite, { gott: true, maxSchritte: MAX_SCHRITTE })
      const sek = (Date.now() - ts) / 1000
      const seitenFehler = seite.fehler.slice(vorher)
      if (b.abbruch) { check(false, `${spiel.slug}: Probespiel läuft (${b.abbruch})`); continue }
      const ziel = b.grund === 'sieg' || (spiel.zeitOk && b.grund === 'zeit' && b.versetzt <= 6)
      console.log(`  ${spiel.slug}: ${b.grund} nach ${b.schritte} Schritten (${Math.round(b.simSek)} s Spielzeit), versetzt ${b.versetzt}, Schritt p95 ${b.schrittMs.p95.toFixed(2)} ms, ${sek.toFixed(1)} s · ${b.stelle}`)
      check(ziel, `${spiel.slug}: Bot kommt ins Ziel (${b.grund}${b.grund === 'zeit' ? ', versetzt ' + b.versetzt : ''})`)
      check(b.fehler.length === 0, `${spiel.slug}: 0 Fehler im Spiel (${b.fehler.map(f => f.hook + ': ' + f.msg).join(' · ') || 'keine'})`)
      check(seitenFehler.length === 0, `${spiel.slug}: 0 Fehler auf der Seite (${seitenFehler.slice(0, 3).join(' · ') || 'keine'})`)
      check(sek < 90, `${spiel.slug}: unter 90 s (${sek.toFixed(1)} s mit Laden)`)
    } catch (e) {
      check(false, `${spiel.slug}: ${String(e?.message || e)}`)
    } finally {
      await seite?.schliessen()
    }
  }
} finally {
  await browser.schliessen(); await srv.close()
}
console.log(`\n${((Date.now() - t0) / 1000).toFixed(1)} s`)
console.log(fail ? `${fail} FEHLER` : 'PROBESPIEL ALLE GRÜN')
process.exit(fail ? 1 : 0)
