// Probespiel-Fahrer je Laufzeit: wer das Spiel für den Bot (src/kit/probebot.js) steuert.
// fahrerFuer(art) → Promise<(api, { seed, gott }) => fahrer> oder null, wenn es für diese Laufzeit noch keinen gibt.
// art = __hub.laufzeit(): 'foot', 'trail', 'rally', 'moto', 'huepf', 'car' (Rallye läuft als runtime 'trail').
// Fahrer-Vertrag (kit-api §12): { eingabe(), fertig() → 'sieg'|'tod'|'gescheitert'|null, befreie() → bool, versetzt }.
// Ein neuer Fahrer = eine Zeile hier; geladen wird er erst, wenn jemand ihn braucht.
// Noch ohne Fahrer: 'car' (Auto-Arena, Schrott-Derby).
const FAHRER = {
  foot: () => import('./foot/bot.js').then(m => m.footFahrer),
  trail: () => import('./fahrer/trail.js').then(m => m.trailFahrer),
  rally: () => import('./fahrer/rally.js').then(m => m.rallyFahrer),
  moto: () => import('./fahrer/moto.js').then(m => m.motoFahrer),
  huepf: () => import('./fahrer/huepf.js').then(m => m.huepfFahrer),
}

export async function fahrerFuer(art) {
  const lade = Object.hasOwn(FAHRER, art) ? FAHRER[art] : null
  return lade ? (await lade()) || null : null
}
