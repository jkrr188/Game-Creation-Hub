// Waffenschrank (Taste E, Handy-Knopf SCHRANK): Waffen und Aufsätze im Spiel wählen.
import { WEAPONS, ATTACHMENTS, ATTACHMENT_IDS, attachmentsOf, weaponStats, schrankIds, setzeAufsatz, packe } from './data.js'

const urLoadout = new WeakMap() // Ausrüstung aus game.js, bevor der Waffenschrank etwas ändert („Zurücksetzen“)
const entzogen = new WeakMap()  // Aufsätze, die eine Sperre abgenommen hat ('waffe:aufsatz'): kommen zurück, sobald sie frei sind

export function createSchrank(S) {
  const { spec, sfx, fhud, g, stage } = S
  // ---------- Waffenschrank (Taste E, Handy-Knopf SCHRANK) ----------
  // Waffen und Aufsätze im Spiel wählen. Das Spiel steht so lange still (eigener Schalter, nicht g.paused). Die Wahl liegt im
  // Browser (spielwerk-schrank:<slug>) und wird in spec.loadout geschrieben, dort lesen alle Waffenwerte live.
  // Freischaltung (Kampagne): g.frei(key) mit 'waffe:<id>' / 'aufsatz:<id>' sperrt Einträge, g.freiGrund(key) nennt, was sie öffnet.
  // Gesperrtes steht grau im Schrank und lässt sich nicht wählen. Ohne g.frei ist alles frei.
  const lager = schrankIds(spec), lagerKey = `spielwerk-schrank:${spec.slug || spec.title}`
  const offenW = id => S.frei('waffe:' + id), offenA = a => S.frei('aufsatz:' + a)
  const grund = key => g.freiGrund?.(key) || ''
  let schrankAuf = false, schrankSel = null
  if (lager.length && !urLoadout.has(spec.loadout)) urLoadout.set(spec.loadout, JSON.stringify(spec.loadout))
  // Gesperrte Aufsätze abnehmen (auch die ab Werk). Was die Sperre abgenommen hat, kommt zurück, sobald es frei ist und der Platz leer blieb.
  function sperre() {
    if (!g.frei || !lager.length) return
    let weg = entzogen.get(spec.loadout); if (!weg) entzogen.set(spec.loadout, weg = new Set())
    for (const k of [...weg]) {
      const [id, a] = k.split(':'); if (!offenA(a)) continue
      weg.delete(k)
      if (!attachmentsOf(spec, id).some(x => ATTACHMENTS[x].platz === ATTACHMENTS[a].platz)) setzeAufsatz(spec, id, a, true)
    }
    for (const id of lager) for (const a of attachmentsOf(spec, id)) if (!offenA(a)) { setzeAufsatz(spec, id, a, false); weg.add(id + ':' + a) }
  }
  function ladeSchrank() {
    if (!lager.length) return
    let s = null; try { s = JSON.parse(localStorage.getItem(lagerKey)) } catch { }
    if (s && typeof s === 'object') {
      // Steckt in der gespeicherten Auswahl eine gesperrte Waffe, gilt die Startausrüstung; der Speicher bleibt, wie er ist
      const da = new Set([...lager, ...S.loadout()]), w = Array.isArray(s.waffen) ? [...new Set(s.waffen)].filter(id => da.has(id)) : []
      if (w.some(id => WEAPONS[id].type !== 'grenade') && w.every(offenW)) spec.loadout.weapons = w
      for (const id of lager) { const m = s.mods?.[id]; if (m && typeof m === 'object' && !Array.isArray(m)) spec.loadout[id] = Object.fromEntries(Object.entries(m).filter(([a, v]) => ATTACHMENTS[a] && typeof v === 'boolean')) }
    }
    sperre()
  }
  // Setzt das Spiel g.frei erst im Hook start (Einsatz ohne Hub-Kampagne), zieht der Schrank hier nach: gesperrte Waffen
  // bleiben daheim, gesperrte Aufsätze kommen ab. Mit Hub-Kampagne steht g.frei von Anfang an und hier ändert sich nichts.
  S.on('start', () => {
    const pl = S.pl
    if (!g.frei || !pl || !lager.length) return
    sperre()
    const offen = pl.weapons.filter(offenW)
    if (offen.length < pl.weapons.length && offen.some(id => WEAPONS[id].type !== 'grenade')) {
      const hand = S.waffen.curId()
      pl.weapons = offen; pl.cur = Math.max(0, offen.indexOf(offen.includes(hand) ? hand : spec.loadout.start))
    }
    S.waffen.magKappen(); S.curW = S.waffen.stats()
  })
  function merkeSchrank() {
    const mods = {}; for (const id of lager) if (spec.loadout[id]) mods[id] = Object.fromEntries(ATTACHMENT_IDS.filter(a => ATTACHMENTS[a].fits.includes(id)).map(a => [a, attachmentsOf(spec, id).includes(a)]))
    try { localStorage.setItem(lagerKey, JSON.stringify({ waffen: S.pl.weapons, mods })) } catch { }
  }
  function setzeWaffen(liste, hand) {
    const pl = S.pl
    const alt = S.waffen.curId(), soll = hand && WEAPONS[hand].type !== 'grenade' ? hand : alt
    spec.loadout.weapons = [...liste]; pl.weapons = [...liste]
    for (const id of liste) if (!pl.ammo[id]) { const w = weaponStats(spec, id); pl.ammo[id] = { mag: w.mag, reserve: w.reserve } } // nur beim ersten Mal voll
    pl.cur = Math.max(0, liste.indexOf(soll))
    if (S.waffen.curId() !== alt) { pl.swapT = 0.42; pl.reloadT = 0; pl.burst = 0; pl.autoReload = null }
  }
  function schrankDaten() {
    const pl = S.pl
    const id = schrankSel, w = weaponStats(spec, id), roh = weaponStats({ weapons: spec.weapons, loadout: { [id]: Object.fromEntries(ATTACHMENT_IDS.map(a => [a, false])) } }, id)
    const z = (v, d = 0) => v.toLocaleString('de-DE', { maximumFractionDigits: d }), an = attachmentsOf(spec, id)
    const genau = x => 1 - Math.min(1, Math.sqrt(x.ads / 0.06)), ruhig = x => 1 - Math.min(1, x.kick[0] / 0.1)
    const zeile = (t, f, txt) => [t, f(w), f(roh), txt]
    const werte = [zeile('Schaden', x => x.dmg * (x.pellets || 1) / 160, w.pellets > 1 ? `${z(w.dmg)} × ${w.pellets}` : z(w.dmg))]
    if (w.splash) werte.push(zeile('Umkreis', x => x.splash / 8, z(w.splash, 1) + ' m'))
    if (w.type === 'grenade') werte.push(zeile('Vorrat', x => (x.reserve + 1) / 8, z(w.reserve + 1)))
    else {
      werte.push(zeile('Feuerrate', x => x.rpm / 950, z(w.rpm) + '/min'))
      if (w.type !== 'rocket') werte.push(zeile('Genauigkeit', genau, z(genau(w) * 100) + ' %'), zeile('Kontrolle', ruhig, z(ruhig(w) * 100) + ' %'))
      werte.push(zeile('Reichweite', x => x.range / 450, z(w.range) + ' m'), zeile('Magazin', x => x.mag / 100, z(w.mag)), zeile('Nachladen', x => 1 - Math.min(1, x.reload / 5), z(w.reload, 1) + ' s'))
    }
    const plaetze = new Map()
    for (const a of ATTACHMENT_IDS) { const A = ATTACHMENTS[a]; if (!A.fits.includes(id)) continue; if (!plaetze.has(A.platz)) plaetze.set(A.platz, []); plaetze.get(A.platz).push(offenA(a) ? { id: a, name: A.name, hint: A.hint, an: an.includes(a) } : { id: a, name: A.name, hint: A.hint, an: false, gesperrt: true, grund: grund('aufsatz:' + a) }) }
    const lang = pl.weapons.filter(x => WEAPONS[x].type !== 'grenade').length
    return { titel: `${lang} von ${spec.loadout.max || 3} Waffen dabei`, waffen: lager.map(x => offenW(x) ? { id: x, name: WEAPONS[x].name, an: pl.weapons.includes(x) } : { id: x, name: WEAPONS[x].name, an: false, gesperrt: true, grund: grund('waffe:' + x) }), sel: id, name: w.name, werte, plaetze: [...plaetze] }
  }
  function schrank(a, v) {
    const pl = S.pl
    if (!lager.length || !pl) return
    if (a === 'auf') {
      if (schrankAuf || !pl.alive || g.over || g.paused || !S.eingabe.running() || stage.classList.contains('photo')) return
      const hand = S.waffen.curId(), wahl = lager.includes(hand) && offenW(hand) ? hand : lager.find(offenW)
      if (!wahl) return // alles gesperrt: nichts zu wählen
      schrankAuf = true; schrankSel = wahl
      S.eingabe.leeren(); pl.nadeHeld = false; pl.sprint = false
      if (S.eingabe.locked) document.exitPointerLock?.()
    } else if (!schrankAuf) return
    else if (a === 'zu') { schrankAuf = false; S.eingabe.leeren(); fhud.schrank.zeige(null); sfx.swap(); S.eingabe.lock(); return }
    else if ((a === 'wahl' || a === 'packen') && (!lager.includes(v) || !offenW(v))) return // gesperrt oder unbekannt: nichts ändert sich
    else if (a === 'mod' && (!ATTACHMENTS[v] || !offenA(v))) return
    else if (a === 'wahl') schrankSel = v
    else if (a === 'packen') { schrankSel = v; const neu = packe(pl.weapons, v, { max: spec.loadout.max || 3, hand: S.waffen.curId() }); setzeWaffen(neu, neu.includes(v) ? v : null) }
    else if (a === 'mod') setzeAufsatz(spec, schrankSel, v, !attachmentsOf(spec, schrankSel).includes(v))
    else if (a === 'neu') {
      const ur = JSON.parse(urLoadout.get(spec.loadout))
      for (const id of lager) if (ur[id]) spec.loadout[id] = ur[id]; else delete spec.loadout[id]
      const liste = (ur.weapons || S.loadout()).filter(id => WEAPONS[id] && offenW(id))
      if (liste.some(id => WEAPONS[id].type !== 'grenade')) setzeWaffen(liste, ur.start)
      sperre()
      if (!offenW(schrankSel)) schrankSel = S.waffen.curId()
    }
    S.waffen.magKappen(); S.curW = S.waffen.stats()
    S.viewmodel?.vorbau?.(S.pl.weapons.map(id => weaponStats(spec, id))) // neue Waffen jetzt bauen, solange das Spiel steht
    if (a === 'neu') { try { localStorage.removeItem(lagerKey) } catch { } } else if (a === 'packen' || a === 'mod') merkeSchrank()
    sfx.swap(); fhud.schrank.zeige(schrankDaten())
  }
  // Ein Regler der Werkstatt hat Waffen oder Aufsätze geändert: Schrank-Speicher und offener Dialog ziehen nach
  function nachRegler(key) {
    if (/^loadout\./.test(key) && lager.length) { let da = false; try { da = !!localStorage.getItem(lagerKey) } catch { } if (da) merkeSchrank() }
    if (schrankAuf) fhud.schrank.zeige(schrankDaten())
  }
  return { aktion: schrank, get auf() { return schrankAuf }, laden: ladeSchrank, merken: merkeSchrank, daten: schrankDaten, nachRegler, lager }
}
