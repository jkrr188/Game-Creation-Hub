// Auftragsart und Weg für einen Chat-Auftrag bestimmen (PLAN Etappe 2, §2.3).
// Rein (kein Dateizugriff, kein Netz) – der Dienst ruft einordnen() und pfadOptionen() vor jedem Auftrag auf.
// Datei liegt in tools/ und ist damit für den Hub-Claude gesperrt.

export const TYPEN = ['neu', 'feature', 'gefuehl', 'level', 'look', 'fehler', 'sonst']
// schnell = bauen, danach kurz nachprüfen · mittel = bauen, ansehen, einmal nachbessern, dann „Fertig“ · gruendlich = Plan + mehrere Runden
export const WEGE = ['schnell', 'mittel', 'gruendlich']
export const WEG_NAMEN = { schnell: 'schneller Weg', mittel: 'mit Blick aufs Ergebnis', gruendlich: 'gründlicher Weg' }
export const TYP_NAMEN = { neu: 'Neues Spiel', feature: 'Neue Funktion', gefuehl: 'Spielgefühl', level: 'Neuer Inhalt', look: 'Look', fehler: 'Fehler', sonst: 'Sonstiges' }

// Grenze für „langer Auftrag“ (Zeichen) – darüber gründlich.
export const LANG = 400

// Text vereinheitlichen: klein, Umlaute als ae/oe/ue/ss – so passen „Gefühl“ und „gefuehl“ auf dieselbe Regel.
export function norm(text) {
  return String(text || '').toLowerCase()
    .replace(/ä/g, 'ae').replace(/ö/g, 'oe').replace(/ü/g, 'ue').replace(/ß/g, 'ss')
    // Jonis häufige Vertipper: „realitisch“, „realisitsch“, „reallistisch“
    .replace(/\breal{1,2}[a-z]{1,6}(?:sch|ch)(e[rsnm]?)?\b/g, 'realistisch$1')
    .replace(/\s+/g, ' ')
}

// „ein (cooles, neues …) Rennspiel“: das Ding, das gebaut werden soll, ist selbst ein Spiel („ein Haus ins Spiel“ zählt nicht)
const EIN_SPIEL = String.raw`(?:ein|eine|einen|n|ne|nen) (?:(?:[\w-]+es|[\w-]+en|neu|3d|2d|richtig|echt|ganz) ){0,3}(?!mini|bei|vor|nach|end)[\w-]*(?:spiel|game|shooter|racer|plattformer|platformer|jump.?n.?run)\b`
// Große Zutaten: neue Waffe, Gegner-Art, Boss, System … – das ist mehr als ein Regler
const DING = String.raw`[\w-]*(?:waffen?|gegner(?:typ|art|typen|arten)?|(?:end)?boss|bosse|feinde?|fahrzeuge?|autos?|motorrad|motorraeder|panzer|drohnen?|faehigkeit(?:en)?|power-?ups?|upgrades?|system|modus|mechanik|werkstatt|shop|laden|inventar|arena|combos?|item|items|begleiter|wetter|tag-nacht-wechsel|flammenwerfer|raketenwerfer|granaten?)`
// Regeln in Reihenfolge (PLAN §2.3, erweitert um Schreibvarianten). Alle Muster arbeiten auf norm(text).
const REGELN = [
  ['neu', new RegExp(String.raw`\b(?:bau|baue|bauen|erstell|erstelle|mach|mache|entwickle|entwickel|programmier|programmiere|will|moechte|wuensche?) (?:mir |uns |dir |mal |bitte )*${EIN_SPIEL}`), 'Neues Spiel erkannt'],
  ['fehler', /fehler|\bbugs?\b|\bbuggy|kaputt|geht nicht|gehen nicht|funktioniert nicht|klappt nicht|absturz|abgestuerzt|\bhaengt|\bhaengen|stuerzt|friert|eingefroren|falsch|wackel|ruckel|zitter|flacker|laggt|\blag\b|ruckt|komisch|seltsam|(schwarz|weiss|leer)(er|es)? (bild|bildschirm)|(bild|bildschirm) (ist |bleibt )?(ganz |komplett )?(schwarz|weiss|leer)|\berror\b|typeerror|referenceerror|undefined|\bfps\b|bildrate|framerate|stottert|stottern/, 'Fehler erkannt'],
  ['neu', /\b(neue?s?|eigene?s?) (3d-?)?(spiel|game)\b/, 'Neues Spiel erkannt'],
  ['level', /\b(neue?[sn]?|weitere?[sn]?|zusaetzliche?[sn]?|zweite?[sn]?|dritte?[sn]?|noch (ein|eine|einen)|mehr) (level|levels|mission|missionen|strecke|strecken|pruefung|pruefungen|wertungspruefung|abschnitt|abschnitte|welt|welten|einsatz|einsaetze|karte|map)\b/, 'Neuer Inhalt erkannt'],
  ['feature', new RegExp(String.raw`\b(?:neue?[rsnm]?|weitere?[rsnm]?|zusaetzliche?[rsnm]?|zweite?[rsnm]?|noch eine?n?) (?:[\w-]+ ){0,2}${DING}\b`), 'Neue Funktion erkannt'],
  ['feature', new RegExp(String.raw`\b(?:fueg\w*|bau\w*|ergaenz\w*|erstell\w*|integrier\w*|pack\w*)\b[^.!?]*\b(?:ein|eine|einen|n|ne|nen) (?:[\w-]+ ){0,2}${DING}\b[^.!?]*\b(?:hinzu|ein|dazu|rein)\b`), 'Neue Funktion erkannt'],
  ['feature', /^(?!.*(\blook|grafik|aussehen|aussieht|textur|steuer|lenk))(?=.*\b(spiel|game|alles)\b).*(\b(viel|deutlich|wesentlich|richtig viel) besser\b|hochwertiger|abwechslungsreicher|umfangreicher|mehr (abwechslung|tiefe|umfang))/, 'Größerer Ausbau erkannt'],
  ['look', /\blook|\bstil\b|\bstile\b|\bstils\b|aussehe?n|aussieht|ausschau|schaut aus|optisch|optik|haesslich|detail(?:s|liert|reich)|grafik|\blicht|beleuchtung|\bsonne|himmel|nebel|\bfarbe|\bfarben|farbig|textur|realistisch|\bretro\b|schoen(?:er|e)?\b|huebsch|atmosphaere|stimmung|schatten|\bhdri\b|sonnenuntergang|abendsonne|\bbeautiful|\bpretti|\bpretty\b|\bnicer\b|\bugly\b|\brealis(?:tic|m)|\bgraphics?\b|\bvisuals?\b|\bdetailed\b|\btextures?\b|\blighting\b|\bcolou?rs?\b|\bsky\b|\bfog\b|\bshadows?\b/, 'Look-Wunsch erkannt'],
  ['gefuehl', /gefuehl|\blenk|sprung|sprueng|spring|steuer|schneller|langsamer|staerker|schwaecher|rueckstoss|\btempo|physik|regler|\bwerte\b|traeger|traege|schwammig|direkter|griffig|\bgrip\b|beschleunig|bremse|bremsen|federung|schwerer|leichter|einfacher|schwieriger|zu schwer\b|zu leicht\b|zu stark|zu schwach|zu schnell|zu langsam|empfindlich|sensibel|maus/, 'Spielgefühl erkannt'],
]
const GRUENDLICH = /komplett|ganz neu|umbauen|umbau\b|ueberarbeite|richtig gut|richtig schoen|fertig mach|fertig stellen|fertigstellen|grundlegend|von grund auf|vollstaendig/

// → { typ, pfad: 'schnell'|'gruendlich', grund }
export function einordnen({ text = '', typ, develop, mode } = {}) {
  const t = norm(text)
  let art = null, grund = ''
  if (TYPEN.includes(typ)) { art = typ; grund = 'Typ von der Oberfläche' }
  else if (develop === true) { art = 'neu'; grund = '„Mit Claude entwickeln“: neues Spiel' }
  else {
    for (const [k, re, g] of REGELN) if (re.test(t)) { art = k; grund = g; break }
    if (!art) { art = 'sonst'; grund = 'Keine besondere Auftragsart erkannt' }
  }
  let pfad, warum
  if (art === 'neu' || art === 'level' || art === 'feature') { pfad = 'gruendlich'; warum = '' }
  else if (String(text || '').length > LANG) { pfad = 'gruendlich'; warum = 'langer Auftrag' }
  else if (GRUENDLICH.test(t)) { pfad = 'gruendlich'; warum = 'großer Umbau gewünscht' }
  // Offene Wünsche („mach die Gegner cooler“, „Grafik schöner“) sieht Claude sich an, bevor „Fertig“ kommt; Werte und Fehler bleiben schnell.
  else { pfad = art === 'look' || art === 'sonst' ? 'mittel' : 'schnell'; warum = '' }
  // Modus erzwingt den Weg. Ausnahme: „Mit Claude entwickeln“ (neues Spiel) ist nie ein kleiner Auftrag.
  if (mode === 'schnell' && develop !== true && pfad !== 'schnell') { pfad = 'schnell'; warum = 'Modus Schnell' }
  if ((mode === 'gruendlich' || mode === 'meisterwerk') && pfad !== 'gruendlich') { pfad = 'gruendlich'; warum = mode === 'meisterwerk' ? 'Modus Meisterwerk' : 'Modus Gründlich' }
  return { typ: art, pfad, grund: warum ? `${grund} – ${warum}` : grund }
}

const MIN = 60000
// Modell/Denken je Modus (wie MODES in tools/hub-server.mjs). Normal hängt vom Weg ab.
const MODUS_MODELL = {
  schnell: { model: 'sonnet', effort: 'low', ultracode: false },
  gruendlich: { model: 'opus', effort: 'high', ultracode: false },
  meisterwerk: { model: 'opus', effort: 'xhigh', ultracode: true },
}
const NORMAL_MODELL = {
  schnell: { model: 'opus', effort: 'medium', ultracode: false },
  mittel: { model: 'opus', effort: 'high', ultracode: false },
  gruendlich: { model: 'opus', effort: 'high', ultracode: false },
}

// → { model, effort, ultracode, plan, planModel, planEffort, pruefTiefe, nachpruefung, maxFixRunden, wandMs, budget }
// wandMs = bis dahin darf noch eine Prüf-Runde beginnen (Bauen und Fotografieren in Unity dauert Minuten)
export function pfadOptionen({ pfad, mode = 'normal', settings = {}, budget } = {}) {
  const weg = WEGE.includes(pfad) ? pfad : 'schnell'
  let modell
  if (mode === 'eigen') modell = { model: settings.model || '', effort: settings.effort || '', ultracode: settings.ultracode === true }
  else modell = { ...(MODUS_MODELL[mode] || NORMAL_MODELL[weg]) }
  const o = { ...modell, plan: false, planModel: null, planEffort: null, pruefTiefe: 'kurz', nachpruefung: true, maxFixRunden: 0, wandMs: 16 * MIN, budget: null }
  if (weg === 'mittel') Object.assign(o, { nachpruefung: false, maxFixRunden: 1, wandMs: 30 * MIN })
  else if (weg === 'gruendlich') {
    Object.assign(o, { plan: true, planModel: 'opus', planEffort: 'medium', pruefTiefe: 'voll', nachpruefung: false, maxFixRunden: 2, wandMs: 60 * MIN })
    if (mode === 'gruendlich') Object.assign(o, { maxFixRunden: 3, wandMs: 90 * MIN })
    if (mode === 'meisterwerk') Object.assign(o, { maxFixRunden: 6, wandMs: 180 * MIN, budget: Number(budget) > 0 && Number.isFinite(Number(budget)) ? Number(budget) : 60000 })
  }
  return o
}
