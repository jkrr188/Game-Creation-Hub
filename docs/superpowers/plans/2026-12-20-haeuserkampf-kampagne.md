# Etappe 1 – Häuserkampf-Kampagne

> Veraltet: beschreibt den Hub mit Browser-Spielen, die am 24.12.2026 entfernt wurden (letzter Stand: Commit `5f1dc3b`).

## Vision
Häuserkampf wird das Vorzeige-Spiel: Startbildschirm mit sechs Missionen und drei Schwierigkeitsgraden, ein Klick auf "Einsatz starten" (Ton, Musik und Maus-Fang im selben Klick), Sprinten, Rutschen und Lehnen, Waffen mit Wucht, Gegner, die als Trupp über ein echtes Wegenetz flankieren, Wertung mit Sternen, Freischaltungen und gespeicherter Fortschritt. Ein Bot spielt jede Mission durch und meldet Fehler, Schrittzeit und Bildrate.

Gewählte Struktur (Gerüst aus Plan 1 und 3, einzelne Ideen aus Plan 2):
- Erst die 1552-Zeilen-Closure src/kit/foot/index.js verhaltensgleich schneiden und dabei ALLE Nahtstellen einbauen. Danach fasst niemand mehr index.js an; alles Weitere hängt sich über einen Ereignis-Bus (g.on) und das Kontextobjekt S ein.
- Missionswechsel = Neustart der Laufzeit über den vorhandenen Weg startGameWithHooks mit einer Auswahl { mission, stufe }. Kein neuer Reset-Pfad.
- Das Menü liegt im vorhandenen #startOv, die Welt der gewählten Mission ist dahinter schon geladen. window.__hub.ready, stepFrames, game() und alle Hub-IDs bleiben, deshalb laufen bestehende Tests ohne Menü-Klick weiter.
- Schwierigkeit ist ein Faktor beim Lesen der Werte (E()/P()), keine Spec-Änderung. Regler und Tests, die spec().enemies.* live schreiben, bleiben gültig.
- Die Missionslogik (Zustandsmaschine, Wertung, Speicher, Wegenetz, Menü, Musik, Bot) liegt laufzeitneutral in src/kit, die Shooter-Bindung in src/kit/foot/einsatz.js.
- npm run check wird nicht länger: Häuserkampf-Test 2 statt 3 Läufe, der Bot spielt dort nur Mission 1 ohne Zeichnen. Alle sechs Missionen laufen über npm run bot.

Gestrichen (YAGNI): eigenes Telemetrie-Modul (der Bot misst selbst), Raster-Wegenetz (das Bau-Kit liefert Räume, Türen, Treppen als Daten), neue Gegnertypen Scharfschütze/Offizier, Umgebungs-Klangschicht, automatisches Lehnen, eigener Browser-Test für den Bot, Bot in playcheck.js, Änderungen an modules.js und CREDITS.md, Multiple-Choice-Rückfragen im Hub-Chat (Etappe 2), tools/hub-server.mjs (bleibt unberührt).

Parallel-Wellen:
- Welle 1: T1, T2, T3, T4, T9
- Welle 2: T5, T6, T7, T8, T10
- Welle 3: T11
- Welle 4: T12, T13
- Welle 5: T14

Gegen den Code geprüft (nur gelesen, nichts ausgeführt, Arbeitskopie unverändert). Abweichungen von den Vorplänen:
- __hub.drawInfo() liefert heute nur { far } (main.js:443), keine Zeichenaufrufe. T10 ergänzt sie.
- ZEITEN kennt nur tag, abend, nacht (data.js:147). "Morgen" und "Dämmerung" gehen nur über world.light.
- liveSpec ist eine flache Kopie (main.js:539); enemies, player, rules, loadout teilen sich das Objekt mit dem Spiel-Modul. missionSpec kopiert deshalb entlang des Patch-Pfads.
- tests/docs.mjs begrenzt docs/kit-api.md auf 350 Zeilen (heute 269) und ruft on.start/on.tick mit einem Attrappen-g ohne city und ohne g.on auf.
- tests/e2e/haeuserkampf.mjs:50 erwartet "Häuser 0/3", das Spiel liefert "Abschnitt 1/3". Der Test ist also nach Lektüre veraltet; ob er rot ist, misst T1.

Aus dem Memory (zwei Notizen gelesen): Joni spielt in der Electron-App auf einem RTX-Laptop und Zielgefühl/Eingabeverzögerung des Shooters haben hohe Priorität. Deshalb gibt es den Probespiel-Knopf in der App statt nur ein Kommandozeilen-Werkzeug, und der Blick-Pfad (takeLook in render) bleibt unangetastet. Die zweite Notiz erlaubt das Mergen nach main nur bei komplett grünem Selbsttest; sinnvolle Merge-Punkte wären nach T1, nach Welle 2 und nach T14. Das entscheidet die Hauptsitzung.

## Architektur (verbindlich)
Pfade relativ zu /tmp/claude-0/s/881283582050/scratchpad/lf.

DATEI-REGEL: Jede Datei hat zu jedem Zeitpunkt genau einen Besitzer. T1 legt die foot-Module an und gibt sie ab; wer sie später ändert, hängt per dependsOn an T1. Aufgaben derselben Welle teilen keine Datei. src/kit/foot/index.js gehört nur T1, src/hub/main.js nur T10, src/kit/foot/hud.js nur T8. tests/e2e/haeuserkampf.mjs wandert T1 -> T11 -> T14.

A) SCHNITT src/kit/foot/ (T1). Jedes Modul exportiert createX(S), das Ergebnis hängt unter S.<name>; Querverweise laufen erst beim Aufruf über S (z. B. S.ki.damageEnemy). Jedes Modul hat eigene Scratch-Vektoren und eigene Rays.
- kontext.js: createKontext({ R, scene, camera, renderer, spec, audio, hud }) -> S = { R, world, spec, root, scene, camera, renderer, audio, hud, fx, sfx, fhud, g, pl, enemies (Set), coverPts, surfOf, carOf, byCol, cars, markers, rnd (nur Simulation), rndBild (nur render), pick(a) über rnd, P(), E() (je Schritt einmal gemischt, mit Schwierigkeits-Faktor; S.frisch() verwirft), stufe(), style(), quality(), on(name, fn) -> abmelden, call(name, ...a), later(fn, ms) Echtzeit, after(sek, fn) Simulationszeit, tickZeit(dt), view { roll, offX, offY, fovAdd }, stats { schuesse, treffer, kopf, kills, schaden, erlitten, alarme }, fehler [], I (letzte Eingabe), nav: null }
  call(name, ...a): erst spec.on[name], dann Bus-Hörer, jeder in try/catch (console.error + Toast + S.fehler.push({ hook, msg, zeit }), höchstens 50). Rückgabe = erster Wert ungleich undefined.
- welt.js: createWelt(S) -> { build(), addBox(o), addCollider(o, opts), addObject(obj, o), removeObject(obj), groundY(x, z, from), losTo(a, b, skip), underfoot(), applyGroundTex(), dispose() }
- bewegung.js: createBewegung(S) -> { makePlayer(restore), movePlayer(dt, I), setCrouch(on), standBlocked(), teleport(x, y, z, yaw), eyePos(out), shotEye(out), hurtPlayer(n, src, why) }
- eingabe.js: createEingabe(S, stage) -> { readInput(), takeLook(), setInput(i), running(), lock(), dispose() }
- waffen.js: createWaffen(S) -> { stats(), weaponStep(dt, I), fire(), reload(), selectWeapon(i), spreadNow(), stepProjs(dt), explode(pos, w, car), suppress(a, b), give(what, n), magKappen(), wirf(pos, vel, { src }) }
- effekte.js: createEffekte(S) -> { impact(pos, normal, surf), tracer(a, b, eigen), shell(pos, dir), update(dt), dispose() }
- ki.js: createKi(S) -> { spawnEnemy(o), stepEnemy(e, dt, i), damageEnemy(e, n, info), killEnemy(e, info), alertEnemy(e, from, delay), findCover(e), enemyShoot(e), startWave(), liste() }
- autos.js: createAutos(S) -> { damageCar(c, n, src), blowCar(c), stepCars(dt) }
- schrank.js: createSchrank(S) -> { aktion(a, v), auf (Getter), laden(), merken(), daten(), lager }
- viewmodel.js: createViewmodel(S) -> { vm, rebuild(), update(dt), muzzleWorld(out), dispose() }
- bild.js: createBild(S) -> { render(dt), keepPrev(), setAlpha(a), applyLook() }; addiert S.view auf die Kamera.
- index.js: nur runFoot (Verdrahtung, step-Reihenfolge wie heute Z.1326-1364, Rückgabe-API wie heute Z.1477-1551). Re-Exporte bleiben.

B) NAHTSTELLEN in T1 (danach bleibt index.js zu)
- g.on(name, fn) = S.on. Neue Ereignisse: 'step' (dt, nach Hook tick), 'use' (Taste E; Rückgabe true = verbraucht, sonst Waffenschrank), 'hit' ({ e, zone, dmg, kill, kopf, dist }), 'dispose'. Der Rückgabewert von 'gameOver' (Objekt) wird in die Optionen von hud.gameOver gemischt (heute index.js:787-789).
- g.spec (liveSpec), g.shell (hud.shell oder null), g.input (S.I, mit use und lean), g.stats, g.after(sek, fn), g.schwierigkeit, g.ziel = null, g.spannung = 0, g.frei = null (Funktion key -> bool für den Schrank).
- g.enemies(): nur e.alive && !e.begleiter, Liste je Schritt gecacht.
- data.js: export const SCHWIERIGKEIT = { leicht: { name: 'Rekrut', schaden: .6, genau: .7, reaktion: 1.4, hp: .85, anzahl: .8, regen: 1.5, punkte: .8 }, normal: { name: 'Soldat', alle 1 }, schwer: { name: 'Veteran', schaden: 1.4, genau: 1.25, reaktion: .7, hp: 1.15, anzahl: 1.25, regen: .6, punkte: 1.3 } }. Quelle: spec.rules.difficulty, je Schritt gelesen.
- running(): hud.shell?.laeuft?.() ?? !document.querySelector('#startOv:not(.hidden)'). init: hud.shell?.beimStart?.(() => S.eingabe.lock()), in dispose abgemeldet.
- Zeitgeber: Pump-Klang und Hülse über after() (Simulationszeit). Das Ende-Overlay bleibt auf later() (Echtzeit), weil Tests darauf warten.
- pl.lean = 0, pl.slideT = 0. API neu: errors() -> S.fehler, lock(), stats(), foot.nav = () => S.nav.

C) KIT-KERN, rein, ohne three/DOM (T2)
- src/kit/speicher.js
  createSpeicher(slug, { version = 1 } = {}) -> { get(pfad, ersatz), set(pfad, wert), alles(), reset() }. Schlüssel spielwerk-save:<slug>, jeder Zugriff in try/catch, Rückfall auf Arbeitsspeicher.
  createFortschritt(speicher, kampagne) -> { mission(id) -> { geschafft, sterne, bestZeit, bestPunkte }, offen(id), melde(id, ergebnis) -> { sterne, rekord, neu: [key] }, frei(key), freiListe(), sterneGesamt(), letzte() -> { mission, stufe }, merke({ mission, stufe }), reset() }. key = 'waffe:<id>' oder 'aufsatz:<id>'.
- src/kit/mission.js
  defineKampagne({ titel, startFrei: [key], sterneFrei: [{ ab, keys }], missionen: [Mission] }) -> geprüfte Kampagne.
  Mission = { id, name, ort, text, patch, par: { zeit, punkte }, schaltetFrei: [key], ziele: [Ziel], aufbau(g, M), phase: { [zielId](g, M) } }.
  Ziel = { id, typ, text, ort?, r?, dauer?, tag?, wer?, frist?, maxDraussen?, abbruchBeiTreffer?, optional?, parallel?, checkpoint? }. typ: 'ausschalten' | 'erreichen' | 'benutzen' | 'halten' | 'begleiten'.
  missionSpec(spec, { mission, stufe }) -> neue Spec. Kopiert nur entlang des Patch-Pfads, setzt rules.mode 'free', rules.difficulty = stufe, einsatz = { id, stufe }. Original und Spiel-Modul bleiben unverändert.
  createMission(def, env) -> { start(zustand), tick(dt), erfuelle(id), scheitere(grund), unterbrich(id), ziele() -> [{ id, text, status, fortschritt, rest }], aktuell(), status ('laeuft' | 'geschafft' | 'gescheitert'), grund, zeit, zustand() }. env = { spieler() -> { pos, hp }, lebend(tag), pos(wer), haelt(id), ort(key) -> { x, y, z, r }, melde(name, daten) } mit name 'ziel' | 'fertig' | 'checkpoint' | 'sieg' | 'gescheitert'.
  werte(stats, def, stufe) -> { punkte, sterne (1 geschafft, 2 ab 60 % par.punkte, 3 ab 100 %), zeilen: [{ label, wert, punkte }] }.
- src/kit/wegenetz.js
  createNetz() -> { knoten(x, y, z, tag) -> id, kante(a, b, kosten), naechster(x, y, z, { maxDy = 1.5 }) -> id | -1, weg(von, zu, { strafe(a, b) }) -> [id] | null, pos(id) -> [x, y, z], groesse() }. A* mit Binär-Heap.

D) MUSIK (T3)
- src/kit/audio.js: dritter Bus 'music' am Master, setMix({ sfx, engine, music }), mix.music Standard 0.6, neu ctx() und bus(name).
- src/kit/musik.js: createMusik(audio) -> { start(stueck), stopp(blendeSek = 1), intensitaet(v), akzent(name), tick(), laeuft, dispose() }. stueck 'menue' | 'einsatz', akzent 'sieg' | 'niederlage' | 'ziel'. export takt(stueck, nr, intensitaet) -> Noten (rein).

E) MENÜ (T4)
- src/kit/menue.js: createMenue({ startSlot, endeSlot, pauseSlot, titel, auf(aktion, daten) }) -> { zeige(schirm, daten), zu(schirm), offen(), dispose() }
  'missionen' { missionen: [{ id, name, ort, text, offen, sterne, bestZeit }], gewaehlt, stufe, stufen: [{ id, name }], sterneGesamt } -> Aktionen 'mission' (id), 'stufe' (id), 'einstellungen'
  'pause' { ziele: [{ text, status }], checkpoint } -> 'weiter', 'neustart', 'checkpoint', 'einstellungen', 'menue'
  'einstellungen' { zeilen: [{ key, label, typ: 'bereich' | 'schalter' | 'wahl', wert, min, max, schritt, optionen }] } -> 'einstellung' ({ key, wert }), 'zurueck'
  'abschluss' { geschafft, sterne, zeilen, neu: [name], naechste, checkpoint } -> 'naechste', 'checkpoint', 'menue'

F) HUB-NAHT (T10)
- hud.shell = { kampagne, fortschritt, musik, auswahl() -> { mission, stufe }, neustart(auswahl, { checkpoint } = {}), laeuft(), beimStart(fn) -> abmelden }. Nur gesetzt, wenn game.kampagne existiert.
- window.__hub zusätzlich: probespiel(opts), neustart(auswahl), errors(), shell, autopilot (Funktion oder null), drawInfo() mit calls und tris. Alles Bestehende bleibt.
- index.html: #swStart (in #startOv vor #playBtn), #swEnde (in #overOv nach #overTxt), #swPause (eigene Fläche über der Bühne). Keine ID wird umbenannt.

G) SHOOTER-BINDUNG (T8)
- src/kit/foot/einsatz.js: starteEinsatz(g, kampagne, { zustand } = {}) -> { mission, zustand(), ergebnis(), dispose() } | null (null, wenn g.on fehlt, also im Doku-Test). Kein three-Import, nur g.
  M für aufbau/phase = { ort(key, pos, r), tag(e, name), trupp(n, fn), geisel(ortKey) -> e, ring(ortKey, farbe), nach(sek, fn), erfuelle(id), scheitere(grund), start({ x, z, yaw }) }.
- hud.js neu: fhud.ziele(liste), fhud.timer(sek | null), fhud.balken(text, v | null), fhud.banner(titel, unter), fhud.benutzen(text | null), hitmarker(kill, head, info). Schrank-Daten je Eintrag optional { gesperrt: true, grund }.
- ki.js (T7): spawnEnemy({ ..., begleiter: true, squad: 'zivil' }) -> e mit e.folge (null oder Ziel mit .pos).

H) BOT (T9)
- src/kit/probebot.js: spieleDurch({ api, fahrer, maxSchritte = 14400, pause = 240 }) -> Promise<{ ok, grund: 'sieg' | 'tod' | 'zeit' | 'haenger' | 'fehler', schritte, simSek, schrittMs: { avg, p95, max }, fehler, versetzt }>; createAutopilot(fahrer) -> () => inp.
  Fahrer-Vertrag: { eingabe() -> inp, fertig() -> 'sieg' | 'tod' | null, befreie() -> bool, versetzt }.
- src/kit/foot/bot.js: footFahrer(api, { seed = 1, gott = false } = {}) -> Fahrer.

I) SPIEL (T11-T13)
- games/haeuserkampf/strasse.js: heutige Fabrik street(arcade), wörtlich verschoben.
- games/haeuserkampf/game.js: export { street } from './strasse.js' (games/strassenrausch/game.js bleibt 2 Zeilen); Standard-Export = Kampagnen-Spec.
- games/haeuserkampf/kampagne.js: defineKampagne mit m1 bis m6.
- games/haeuserkampf/orte.js: kampfstrasse(g), kreuzung(g, n), haus(g, { etagen, n }), rand(g, seite), frei(g, x, z).
- games/haeuserkampf/missionen/m1.js bis m6.js.

J) TASTEN: Q/E beim Zielen = links/rechts lehnen. E ohne Zielen = Benutzen (halten), wenn ein Ziel in Reichweite ist, sonst Waffenschrank. Ducken im Sprint = Rutschen. Handy: Knopf BENUTZEN erscheint nur am Ziel; kein Lehnen auf dem Handy. Bot und Tests: inp.lean (-1..1), inp.use.

K) LEISTUNGSZIEL: spec.leistung = { low: 60, medium: 60, high: 90, ultra: 60 } (echte Bilder je Sekunde, p95-Bildzeit höchstens 1,5-fache Sollzeit; gemessen in der App mit dem Probespiel-Knopf). Im Selbsttest unter SwiftShader zählen stattdessen: 0 Fehler, Schrittzeit p95, Zeichenaufrufe und Dreiecke auf Niedrig.

## Missionen
- m1 Straße frei: Zwei Straßenabschnitte räumen, den Gegenangriff an der Kreuzung abwehren, dann den Sammelpunkt am Nordende erreichen. | Ort: Innere Längsstraße des Viertels, Abend, leicht nass (heutige Welt; die Welt-Regler wirken hier voll) | Übernimmt Besetzen und Gegenangriff aus dem heutigen Spiel und ist die Referenz für Bot und Leistungsbudget. Drei kurze Einblendungen (Rutschen, Lehnen, Waffenschrank). Start frei: Gewehr mit Griff, Pistole, Granate. Schaltet MP und Rotpunkt frei. Par 3:30.
- m2 Hausbesuch: Haustür erreichen, Obergeschoss räumen, Geisel befreien (E 2 s halten) und zum Abholpunkt an der Kreuzung begleiten. | Ort: Viertel bei Nacht, begehbares Haus mit 2 Etagen | Die Geisel folgt über das Wegenetz und duckt sich bei Beschuss; stirbt sie, ist der Einsatz gescheitert. Checkpoint nach der Befreiung, danach kommen 5 Jäger von der Straße. Schaltet Schrotflinte und Schalldämpfer frei. Par 5:00.
- m3 Zünder: Beide Sprengsätze binnen 4:00 entschärfen (je E 4 s halten, Reihenfolge frei). | Ort: Viertel mit anderem Seed bei Tag, nass 0.6; zwei Sprengsätze in Parallelstraßen (an einer Betonsperre und an einem Auto) | Timer im HUD, Piepen wird schneller, die Musik zieht an. Ein Treffer unterbricht das Entschärfen. Läuft die Zeit ab, gibt es eine echte Explosion über die vorhandene Auto-Sprengung. Verteidiger halten Deckung, zwei Trupps flankieren. Schaltet DMR und Zielfernrohr frei. Par 3:30.
- m4 Kreuzung halten: Die Zone (14 m) 3:00 halten, höchstens 10 s am Stück draußen. Vier Wellen aus wechselnden Straßen. | Ort: Zentrale Kreuzung, Abend mit dichterem Dunst; vier zusätzliche Betonsperren, zwei Munitionskisten | Härtetest für Trupp-KI und Leistung: 20 s Vorbereitung mit Waffenschrank, Welle 2 flankiert durch ein Haus, Welle 3 bringt einen Schweren und Granaten, Welle 4 kommt von allen Seiten. Höchstens 12 Gegner gleichzeitig, der Rest rückt nach. Schaltet MG und erweitertes Magazin frei. Par 2400 Punkte.
- m5 Drei Offiziere: Drei markierte Offiziere in freier Reihenfolge ausschalten, danach zurück zum Ausgangspunkt. | Ort: Ganzes Viertel bei Tag, drei verschiedene begehbare Häuser | Drei Markierungen gleichzeitig. Offiziere sind Schwere mit je zwei Leibwachen; der letzte flieht (vorhandenes e.runner). Belohnt Lehnen und Raum-für-Raum-Vorgehen. Schaltet Scharfschützengewehr und Laser frei. Par 5:00.
- m6 Letzter Wagen: In 3:30 zum Abholpunkt am Rand durchschlagen, dort 45 s halten, bis die Abholung da ist. | Ort: Diagonal durchs Viertel, Nacht, nass 0.8, viele Autos; Sperren erzwingen einen Weg durch ein Haus | Verfolger strömen von hinten nach, Sperrtrupps warten vorn, Autos lösen Kettenreaktionen aus. Zwei Checkpoints, im Finale volle Musik und Zeitlupe beim letzten Abschuss. Schaltet Raketenwerfer und Mündungsbremse frei. Über Sterne: ab 9 das Schnellmagazin, ab 14 die Panzermunition. Par 4:30.

## T1 Ausgangslage sichern, foot/index.js schneiden, alle Nahtstellen einbauen
Dateien: tests/e2e/haeuserkampf.mjs, src/kit/foot/index.js, src/kit/foot/kontext.js, src/kit/foot/welt.js, src/kit/foot/bewegung.js, src/kit/foot/eingabe.js, src/kit/foot/waffen.js, src/kit/foot/effekte.js, src/kit/foot/ki.js, src/kit/foot/autos.js, src/kit/foot/schrank.js, src/kit/foot/viewmodel.js, src/kit/foot/bild.js, src/kit/foot/data.js
Hängt ab von: []

Schritt 0, Ausgangslage:
- npm run build, dann einmal node tests/e2e/foot.mjs und node tests/e2e/haeuserkampf.mjs; Ergebnis notieren. tests/e2e/hub.mjs wird hier nicht gefahren.
- tests/e2e/haeuserkampf.mjs an das heutige Spiel anpassen: 'Häuser 0/3' -> /^Abschnitt 1\/3/, e.haus -> e.abschnitt bzw. e.welle, 'Sammelpunkt' -> /Gegenangriff/, 'Geschafft!' -> 'Straße frei!', Marker >= 3 -> >= 1. Den Lauf 'Bild' in den Desktop-Lauf ziehen (3 -> 2 Läufe).
- Grundwerte festhalten: Dauer von stepFrames(600) minus stepFrames(1) auf Niedrig, Laufzeit beider Tests.

Schritt 1, reiner Umbau ohne Verhaltensänderung:
- runFoot entlang der Abschnittskommentare in die Module aus Architektur A schneiden, je Modul ein Commit in der Reihenfolge effekte, autos, schrank, welt, viewmodel, eingabe, bild, bewegung, waffen, ki.
- Jedes Modul bekommt eigene Scratch-Vektoren und eigene Rays (heute geteilt: ray, tmpA/tmpB, vmTmp, fireDir). enemyMuzzle (Z.666) und vmWorld (Z.1159) schreiben in einen out-Parameter.
- Reihenfolge der Aufrufe in step() und render() und die Reihenfolge der rnd-Aufrufe bleiben gleich. Rückgabe-API und Exporte von index.js bleiben gleich.

Schritt 2, Nahtstellen laut Architektur B, vollständig, weil index.js danach geschlossen ist:
- Bus (S.on, g.on, call mit Rückgabewert), Ereignisse 'step', 'use', 'dispose'; Rückgabe von 'gameOver' in die Optionen von hud.gameOver mischen.
- g.spec, g.shell, g.input, g.stats (gezählt in fire, damageEnemy, killEnemy, hurtPlayer), g.after, g.schwierigkeit, g.ziel, g.spannung, g.frei.
- g.enemies() ohne Begleiter und je Schritt gecacht.
- SCHWIERIGKEIT in data.js, Wirkung in E() und P(); beide je Schritt einmal gemischt.
- rnd nur in step(), rndBild in render() (Kamerawackeln Z.1393, Mündungsblitz Z.1215), pick() über rnd statt Math.random.
- after() in Simulationszeit für Pump-Klang und Hülse; das Ende-Overlay bleibt auf later().
- running() über hud.shell?.laeuft, Anmeldung bei hud.shell?.beimStart für eingabe.lock().
- readInput liefert zusätzlich use: !!inp.use und lean: +inp.lean || 0; die Taste E bleibt in diesem Schritt reiner Waffenschrank.
- pl.lean, pl.slideT; S.view wird in bild.js addiert (Standard 0).
- waffen.wirf(pos, vel, { src }) aus throwNade (Z.954) herauslösen.
- API: errors(), lock(), stats(), foot.nav.

Schritt 3, Allokationen im Schritt entfernen: kein new Vector3 in movePlayer (Z.360) und stepEnemy (Z.587, 606), e.last.copy statt clone (Z.537), kein [...enemies] (Z.1354), updateShells ohne neue Matrix je Bild (Z.941).

Keine neuen Tasten und kein neues Spielgefühl in dieser Aufgabe.

Prüfung: - node tests/e2e/foot.mjs unverändert grün, node tests/e2e/haeuserkampf.mjs (repariert) grün, node tests/docs.mjs grün.
- Gleichlauf nach Schritt 1: dieselbe Eingabefolge über 600 Schritte ergibt vor und nach dem Schnitt dieselbe Spielerposition und denselben Punktestand (Probe-Skript im Scratchpad, nicht im Repo).
- Determinismus nach Schritt 2: zwei Läufe mit gleicher Eingabe über 1800 Schritte, einmal mit render() nach jedem Schritt und einmal ohne, liefern dasselbe state().
- Schrittzeit auf Niedrig höchstens 10 % über dem Grundwert aus Schritt 0.
- index.js unter 300 Zeilen; __hub.game().errors() ist leer; g.on('kill', fn) feuert.

## T2 Kit-Kern ohne Grafik: Speicher, Fortschritt, Missionen, Wertung, Wegenetz
Dateien: src/kit/speicher.js, src/kit/mission.js, src/kit/wegenetz.js, tests/kit-kern.mjs
Hängt ab von: []

Drei reine Module mit genau den Signaturen aus Architektur C. Kein Import von three, Rapier oder DOM.

speicher.js:
- Ein JSON-Objekt je Spiel unter spielwerk-save:<slug> mit Feld v; kaputter Inhalt führt zu einem sauberen Neuanfang ohne Ausnahme.
- createFortschritt: Mission 1 ist immer offen, sonst muss die Vorgängerin geschafft sein. melde() behält das Sterne-Maximum und die Bestzeit und liefert neue Freischaltungen aus mission.schaltetFrei und kampagne.sterneFrei. frei(key) ist wahr für kampagne.startFrei und alles Freigeschaltete.
- Die vorhandenen Schlüssel spielwerk-rekord, -schrank, -tune bleiben unberührt.

mission.js:
- createMission ist eine deterministische Zustandsmaschine; Zeit nur über tick(dt). Ziele laufen der Reihe nach; parallel: true gruppiert aufeinanderfolgende Ziele; optional blockiert nicht.
- 'ausschalten' ist fertig, wenn env.lebend(tag) 0 erreicht, nachdem es mindestens einmal größer 0 war. 'erreichen' prüft den Abstand zu env.ort(ort). 'benutzen' zählt dauer nur, solange env.haelt(id) wahr ist; unterbrich(id) setzt zurück. 'halten' zählt dauer und scheitert nach maxDraussen Sekunden außerhalb; ohne ort heißt es nur überleben. 'begleiten' prüft env.pos(wer) im Radius.
- frist lässt die Mission bei Ablauf scheitern. Ein Ziel mit checkpoint: true meldet beim Abschluss 'checkpoint'. zustand() ist JSON-fähig, start(zustand) setzt dort fort.
- missionSpec kopiert nur entlang des Patch-Pfads (flache Kopie je berührter Ebene); spec.loadout und unberührte Teile bleiben dieselben Objekte.
- werte(): Punkte aus Zeit gegen par.zeit, Trefferquote, Kopftreffern, erlittenem Schaden und optionalen Zielen, mal SCHWIERIGKEIT-Faktor punkte (als Zahl übergeben, kein Import aus foot).

wegenetz.js: Graph mit A*; strafe(a, b) liefert Zusatzkosten je Kante (Grundlage für Flankenwege).

Prüfung: node tests/kit-kern.mjs läuft ohne Browser in unter 2 s und deckt ab:
- jeden Zieltyp bis geschafft und einmal gescheitert (Frist, zu lange draußen, scheitere()),
- parallele und optionale Ziele, start(zustand()) mitten in einem benutzen-Ziel,
- Freischalt-Kette über 6 Missionen, Sterne-Maximum, Sterne-Schwellen von werte(),
- missionSpec lässt das Original unverändert (tiefer Vergleich vorher/nachher) und teilt loadout,
- Speicher mit fehlendem, werfendem und kaputtem localStorage,
- A* findet den kürzesten Weg, liefert null ohne Verbindung und weicht mit strafe aus.

## T3 Musik im Kit: dritter Bus und prozedurale Stücke
Dateien: src/kit/audio.js, src/kit/musik.js, tests/musik.mjs
Hängt ab von: []

audio.js (nur additiv): Bus 'music' am Master, setMix nimmt music, mix liefert music mit (Standard 0.6), neu ctx() und bus(name). Das Verhalten von sfx und engine bleibt gleich (tests/e2e/hub.mjs:277 prüft volume, sfx, engine).

musik.js, createMusik(audio) laut Architektur D:
- Kein eigener AudioContext, keine Dateien, kein fetch.
- tick() plant Noten 0,3 s voraus auf ctx().currentTime; kein setInterval und kein setTimeout. Der Hub ruft tick() je Bild.
- start(stueck) tut nichts, solange audio.running falsch ist. Aufgerufen wird es nur aus dem Klick-Handler des Start-Knopfs.
- Stück 'einsatz': 4 Schichten mit eigenem Gain: dunkle Fläche (immer), Puls-Bass (ab 0.25), Schlagwerk (ab 0.5), Motiv (ab 0.8). intensitaet(v) blendet über 1,5 s. Stück 'menue': ruhige Fläche mit einzelnen Tönen.
- akzent('sieg' | 'niederlage' | 'ziel') sind kurze Einwürfe.
- takt(stueck, nr, intensitaet) ist eine reine Funktion und liefert die Noten eines Takts.

Schlicht halten: wenige gute Klangfarben statt vieler Spuren.

Prüfung: - node tests/musik.mjs: takt() liefert für beide Stücke und vier Intensitäten endliche Werte, gleiche Eingabe ergibt gleiche Noten, die Schichtzahl wächst mit der Intensität; mit einer Attrappe für audio (running falsch) erzeugen start/tick/stopp keinen Knoten und werfen nicht.
- npm run build läuft.
- Hörprobe erst nach T10; tests/e2e/hub.mjs läuft in T10.

## T4 Kit-Menü: Missionsauswahl, Pause, Einstellungen, Abschluss
Dateien: src/kit/menue.js
Hängt ab von: []

createMenue(...) laut Architektur E. Reine Ansicht: bekommt Daten, meldet Aktionen über auf(aktion, daten); kennt weder Speicher noch Laufzeit.

- DOM mit eingebettetem CSS, Präfix sw-m-, Farben über CSS-Variablen. Texte Deutsch und kurz.
- 'missionen' rendert in startSlot: Karten mit Name, Ort, Sternen, Bestzeit und Schloss; die gewählte Karte zeigt den Missionstext als Einsatzbesprechung; darunter drei Knöpfe Rekrut / Soldat / Veteran und 'Einstellungen'. Der Startknopf selbst ist das vorhandene #playBtn und gehört nicht dem Menü.
- 'pause' rendert in pauseSlot als Fläche über der ganzen Bühne (fängt Klicks ab, damit kein Klick ins Bild die Pause aufhebt): Weiter, Neustart, Ab Checkpoint (nur wenn vorhanden), Einstellungen, Missionen; dazu die Zielliste.
- 'einstellungen' zeigt die übergebenen Zeilen (Bereich, Schalter, Wahl) und meldet 'einstellung'.
- 'abschluss' rendert in endeSlot: Sterne mit Einblend-Animation (CSS), Wertungszeilen, neue Freischaltungen, Knöpfe Nächste Mission, Ab Checkpoint, Missionen. #againBtn bleibt der Nochmal-Knopf des Hubs.
- Jede Aktion feuert synchron im click-Handler eines echten <button>.
- Bedienung: Pfeiltasten/WASD, Enter, Esc für zurück; Gamepad (Steuerkreuz, A, B) wird nur abgefragt, solange ein Schirm offen ist; große Ziele für Touch.
- Im Fotomodus (Klasse photo an der Bühne) per CSS versteckt. dispose() entfernt DOM und Listener; keine Zeitgeber, die dispose überleben.

Prüfung: - npm run build läuft; esbuild bündelt menue.js ohne three (Bundle-Probe: node -e mit esbuild.build, platform browser).
- Kurze Probe-Seite im Scratchpad (nicht im Repo) mit Playwright: jeder der vier Schirme rendert mit Beispieldaten, ein Klick auf eine Missionskarte meldet 'mission' mit id, gesperrte Karte meldet nichts, Esc in den Einstellungen meldet 'zurueck', nach dispose() ist kein .sw-m-Element mehr im DOM.
- Vollprüfung im Hub in T11.

## T5 Bewegung: Rutschen, Lehnen, Sprung-Komfort, Gamepad
Dateien: src/kit/foot/bewegung.js, src/kit/foot/eingabe.js, src/kit/foot/bild.js
Hängt ab von: ['T1']

Übernimmt die drei Dateien von T1.

bewegung.js:
- Rutschen: Ducken im Sprint am Boden ab 5 m/s setzt pl.slideT = 0.75 s. Starttempo Sprint x 1,2, klingt mit Reibung aus, Lenkung auf +-25 Grad begrenzt, Kapsel geduckt, Schießen erlaubt. Sprung bricht ab und behält das Tempo. 0,4 s Sperre danach.
- Lehnen: pl.lean folgt I.lean mit 12/s, nicht im Sprint oder Rutschen. S.view.offX = lean x 0.38 m, S.view.roll = lean x 8 Grad. Ein seitlicher Raycast begrenzt den Versatz vor Wänden. eyePos und shotEye rechnen den Versatz ein.
- Sprung-Puffer 0,12 s, Kantenzeit 0,1 s, Landungs-Nicken nach Fallhöhe über S.view.offY.
- Zuletzt und streichbar: Hochziehen an Kanten von 0,6 bis 1,3 m (Sprung gegen die Kante, freier Platz darüber, 0,3 s).
- Unverändert bleiben Lauftempo, Sprintfaktor, Sprunghöhe, Landung.

eingabe.js:
- Q/E beim Zielen (I.aim) ergeben I.lean -1 / +1; zusätzlich inp.lean für Bot und Tests.
- E ohne Zielen: S.call('use'); nur wenn nichts true zurückgibt, öffnet der Waffenschrank wie bisher (heute Z.1260). I.use = E gehalten oder fhud.touch.use oder inp.use.
- Gamepad ergänzen: Knopf 3 Waffe weiter, 5 Granate, 4 Benutzen (halten), 14/15 Lehnen beim Zielen, 12 Waffenschrank; Blick-Tempo mal PREFS.sens.
- takeLook und der Maus-Pfad bleiben unangetastet (Eingabeverzögerung).

bild.js: FOV +6 beim Rutschen über S.view.fovAdd, Kamera-Absenkung beim Rutschen.

Prüfung: - node tests/e2e/foot.mjs unverändert grün (Laufen 2,5-6 m in 1 s, Sprint > 1,3x, Sprung > 0,5 m, Landung +-0,05, Ducken aus dem Stand, ADS > 0,95 nach 30 Schritten).
- Probe über __hub.stepFrames im Scratchpad: 60 Schritte Sprint, dann crouch -> game().player().slideT > 0 und in 0,5 s mehr als 3 m Weg; aim + lean: 1 nach 30 Schritten -> player().lean > 0.8; dieselbe Probe direkt an einer Wand -> seitlicher Augversatz unter 0,15 m.
- g.on('use', () => true) verhindert das Öffnen des Schranks bei Taste E.

## T6 Waffen mit Wucht: Rückstoß-Muster, Trefferzonen, Durchschlag, Einschläge, Klang
Dateien: src/kit/foot/waffen.js, src/kit/foot/effekte.js, src/kit/foot/viewmodel.js, src/kit/foot/sfx.js, src/kit/fx.js
Hängt ab von: ['T1']

Übernimmt waffen.js, effekte.js, viewmodel.js von T1.

waffen.js:
- Rückstoß als Verlauf je Waffe: erste 3 Schuss steil hoch, danach seitliches Muster aus S.rnd, Rückholung nach 0,25 s Feuerpause. Die Summe je Schuss und der Griff-Faktor bleiben gleich.
- Trefferzonen über die Trefferhöhe am Gegner: Kopf x2 (wie heute), Rumpf x1, Beine x0.8. Rumpftreffer beim Typ 'schwer' melden zone 'panzer' (nur Rückmeldung, kein anderer Schaden).
- Durchschlag: pierce aus data.js:13 lesen; der Strahl läuft durch einen Gegner oder dünne Deckung unter 0,25 m mit 60 % Restschaden weiter.
- S.call('hit', { e, zone, dmg, kill, kopf, dist }) und fhud.hitmarker(kill, head, info). fx.hitstop(0.03) nur beim Abschuss per Kopftreffer.
- Treffer-Taumeln: e.anim.hitDir aus der Schussrichtung.

effekte.js:
- Einschläge je Oberfläche (stein, metall, holz, glas, erde, koerper) mit eigener Partikelfarbe; zwei Loch-Größen über die vorhandene Textur; weiter 160 Decals und 48 Tracer.
- Tracer als gestreckter Streifen mit 0,09 s Lebensdauer.

viewmodel.js: Rückstoß als Feder zweiter Ordnung (Position und Drehung getrennt), Nachladen in 3 Phasen mit Klang-Marken, Waffe kippt mit pl.lean, Rutsch-Haltung bei pl.slideT > 0, Mündungsblitz-Varianten je Waffenklasse über Skalierung und Drehung.

sfx.js:
- shot(): eigene ferne Hall-Schicht ab 35 m, Innen-Variante mit kürzerer Fahne und mehr Druck.
- impact(surf) für die 6 Oberflächen; neu slide(), tick(), ruf(art, pos) mit 'kontakt' | 'granate' | 'laden' als kurze Formant-Laute.
- Höchstens 24 gleichzeitige Stimmen.
- keydown aus der Freischalt-Liste (Z.46-47) entfernen; pointerdown und touchstart bleiben (Projektregel: Audio nur aus Klick).

fx.js: tracer() cached das Material je Farbe statt eines neuen je Schuss (Z.103).

Keine neuen Lichter und keine neuen Material-Schlüssel zur Laufzeit.

Prüfung: - node tests/e2e/foot.mjs unverändert grün (10-13 Schuss/s, '30 / 150', Magazin 30 nach Nachladen, Pistole 1 Schuss, Griff + Schalldämpfer: kick < 70 % und loud < 0,5, Schaden 60 -> 54, Kill mit Punkten und Feed 'Soldat').
- node tests/e2e/haeuserkampf.mjs grün (Regler Schaden 60).
- Probe: g.on('hit') liefert zone 'kopf' bei Kopftreffer; ein Scharfschützen-Schuss durch eine Haustür trifft den Gegner dahinter mit rund 60 % Schaden; nach 300 Schüssen ist die Zahl der Materialien in __hub.scene() nicht gewachsen; 200 Schüsse und 200 Einschläge in 5 s Spielzeit ohne Konsolenfehler.

## T7 Gegner-KI: Wegenetz aus Hausdaten, Trupp-Rollen, faire Treffer, Granaten, Posen
Dateien: src/kit/foot/ki.js, src/kit/foot/taktik.js, src/kit/foot/navfoot.js, src/kit/foot/soldier.js, tests/taktik.mjs
Hängt ab von: ['T1', 'T2']

Übernimmt ki.js von T1.

navfoot.js: baueNetz(S, { budget = 40 }) -> { netz, fertig(), schritt(), route(von, zu, { verdeckt } = {}) -> [[x, y, z]] | null }.
- Knoten: Straßenachsen aus g.city.strassen (a, b; alle 8 m), je Tür zwei Knoten 0,8 m vor und hinter der Wand (doors[].center, normal, etage), Raummitten aus house.plan.rooms (lokal -> Welt über die Haus-Gruppe), Treppe aus house.plan.stair (Fuß, Podest, Kopf je Etage), Deckungspunkte.
- Kanten per Sichtprüfung in 0,5 m Höhe, höchstens budget Prüfungen je Schritt (angemeldet über S.on('step')). Bis fertig() gilt das alte Verhalten (Direktlinie plus streetRoute).
- route mit verdeckt: Kanten in Sichtlinie des Spielers bekommen Strafkosten = Flankenweg. S.nav = dieses Objekt.

taktik.js (rein): rollen(trupp, lage) -> Map(e -> 'feuer' | 'flanke' | 'vor' | 'halten'); deckungsWert(pt, lage) -> Zahl; trefferChance({ dist, quer, deckung, supp, genau, salve }) -> 0..1; willGranate({ sekInDeckung, dist, bahnFrei, sperre }) -> bool.

ki.js:
- Bewegung über S.nav.route (Neuplanung je Gegner höchstens alle 0,6 s, höchstens 2 Planungen je Schritt); das Raycast-Ausweichen bleibt als Nahkorrektur.
- Je Trupp alle 2 s Rollen, reihum ein Trupp je Schritt: einer hält nieder, ein bis zwei flankieren verdeckt, der Rest rückt von Deckung zu Deckung vor; unter 30 % Leben Rückzug. Höchstens 2 Gegner feuern gleichzeitig gezielt, die übrigen unterdrücken.
- trefferChance ersetzt den Würfel (Z.673): die erste Salve geht sichtbar daneben, die Chance fällt bei Sprint quer, Rutschen und Deckung.
- Granate über S.waffen.wirf, wenn der Spieler länger als 4 s in derselben Deckung bleibt, mit sfx.ruf('granate'); höchstens eine je Trupp alle 12 s; auf 'leicht' aus.
- findCover über ein Raster der Deckungspunkte (Zellen 8 m), höchstens 12 Kandidaten.
- Sichtprüfung gestaffelt über die Gegner; keine Allokationen im Schritt.
- Begleiter: spawnEnemy({ begleiter: true }) schießt nicht, folgt e.folge über route mit 2 m Abstand, duckt sich bei Beschuss; Gegner zielen nur selten auf ihn.

soldier.js: pose() um sprint, lean (Spähen), blind, throw, stagger mit Richtung und eine zweite Umfall-Variante erweitern; Trupp 'zivil' in SQUADS; kleines Mündungsblitz-Mesh am Gegner aus dem vorhandenen 'flash'-Material; frustumCulled wieder an mit fester Bounding-Kugel (Z.92); kein Schattenwurf ab 40 m. Ohne neue Felder sieht alles aus wie heute.

Prüfung: - node tests/taktik.mjs (ohne Browser, unter 1 s): bei 3 oder mehr Gegnern mindestens eine 'flanke', deckungsWert bevorzugt gedeckte und freie Punkte, trefferChance ist 0 bei der ersten Salve und monoton in dist und quer, willGranate beachtet die Sperre.
- node tests/e2e/foot.mjs grün (Kill, spawnEnemy, Rezept Stadt mit >= 2 Gegnern am Boden, Ein Haus, Neustart gibt > 60 % Geometrie frei).
- Probe im Scratchpad: ein Gegner mit alert + hunt hinter einem Häuserblock kommt in 20 s Spielzeit auf unter 12 m heran; ein Gegner erreicht den Spieler im Obergeschoss eines Hauses; bei 16 Gegnern bleibt die mittlere Schrittzeit auf Niedrig unter 4 ms und der Start ruckelt nicht (kein Schritt über 12 ms während des Netzaufbaus).

## T8 Einsatz-Bindung im Shooter: Ziel-HUD, Benutzen, Geisel, Zonen, gesperrter Waffenschrank
Dateien: src/kit/foot/einsatz.js, src/kit/foot/hud.js, src/kit/foot/schrank.js
Hängt ab von: ['T1', 'T2']

Übernimmt schrank.js von T1.

einsatz.js, starteEinsatz(g, kampagne, { zustand }) laut Architektur G:
- Gibt null zurück, wenn g.on fehlt (Doku-Test mit Attrappen-g). Importiert nur src/kit/mission.js und src/kit/speicher.js, kein three.
- Liest g.spec.einsatz { id, stufe }; fortschritt = g.shell?.fortschritt, sonst eigener über createSpeicher(g.spec.slug).
- Ruft def.aufbau(g, M); beim Aktivwerden eines Ziels def.phase[zielId](g, M). So spawnen Gegner je Abschnitt, nicht alle am Anfang.
- M.trupp(n, fn) ruft fn round(n x SCHWIERIGKEIT.anzahl) mal. M.geisel nutzt g.spawnEnemy({ begleiter: true, squad: 'zivil', hp: 60 }). M.ring legt einen Bodenring als ein Mesh über g.THREE und g.add an.
- Hängt sich nur über den Bus ein: 'step' (mission.tick, Marker über g.marker, g.ziel, g.info = '<Mission> · <Zieltext> · m:ss', g.spannung aus Gegnern im Kampf, Restzeit und Leben), 'use' (true, wenn ein benutzen-Ziel in Reichweite ist), 'playerHit' (unterbricht benutzen mit abbruchBeiTreffer), 'gameOver' (liefert { title: 'Einsatz gescheitert', text, ergebnis }), 'dispose'.
- g.frei = key => fortschritt.frei(key).
- Sieg: werte(g.stats, def, Stufenfaktor), fortschritt.melde(id, ergebnis), dann g.end({ title: 'Einsatz geschafft', text: 'Zeit m:ss · n Punkte', ergebnis }).
- zustand() liefert den Missionsstand samt letztem Checkpoint (Spielerposition); mit zustand startet der Einsatz dort.

hud.js (alles zusätzlich, bestehende Klassen bleiben):
- ziele(liste): höchstens 4 Zeilen oben links mit Haken; timer(sek | null): m:ss, unter 30 s rot; balken(text, v | null); banner(titel, unter): 2,5 s; benutzen(text | null): Hinweis 'E – <text>' und auf dem Handy der Knopf BENUTZEN (setzt touch.use).
- hitmarker(kill, head, info): Varianten Treffer, Kopf, Panzer, Abschuss mit kurzer Skalier-Animation.
- Alles liegt in .foot-hud (genau ein .foot-hud, verschwindet im Fotomodus) und schreibt nur bei Änderung.
- Schrank-Dialog: Einträge mit gesperrt: true grau mit Schloss und grund ('Mission 3', '9 Sterne'); nicht wählbar.

schrank.js: liest S.g.frei. Gesperrte Waffen und Aufsätze erscheinen als gesperrt; eine gespeicherte Auswahl mit gesperrten Teilen fällt auf die Startwaffe zurück, ohne den Speicher zu löschen. Ohne g.frei ist alles frei wie heute.

Prüfung: - node tests/e2e/foot.mjs grün (kein g.frei: Schrank unverändert, genau ein .foot-hud nach Neustart, HUD im Fotomodus aus), node tests/docs.mjs grün.
- Probe im Scratchpad gegen fuss-test: per page.evaluate eine Mini-Kampagne mit je einem Ziel jedes Typs starten (starteEinsatz über einen Test-Hook im Probe-Skript) und per Teleport und stepFrames abschließen: Zielliste zählt mit, benutzen füllt den Balken nur bei inp.use, ein Treffer setzt ihn zurück, Sieg ruft g.end mit ergebnis.sterne >= 1; zustand() mitten im benutzen-Ziel und Neustart damit setzt am Checkpoint fort.
- Mit g.frei = k => k === 'waffe:gewehr' zeigt der Schrank die übrigen Waffen gesperrt, ein Klick ändert spec.loadout nicht.

## T9 Probespiel-Bot im Kit
Dateien: src/kit/probebot.js, src/kit/foot/bot.js, tests/bot-kern.mjs
Hängt ab von: []

probebot.js laut Architektur H:
- spieleDurch: Schleife api.setInput(fahrer.eingabe()) -> api.step(1/60), misst performance.now() je Schritt, zeichnet nie. Alle pause Schritte ein await auf einen Makrotask, damit die Seite reagiert und Echtzeit-Zeitgeber laufen. Ende bei fahrer.fertig(), bei maxSchritte ('zeit'), bei api.errors?.().length > 0 ('fehler') oder wenn fahrer.versetzt 6 übersteigt ('haenger'). ok ist nur bei 'sieg' wahr.
- createAutopilot(fahrer) liefert die Eingabe-Funktion für den Echtzeit-Lauf im Hub.

foot/bot.js, footFahrer(api, { seed, gott }), nutzt nur die öffentliche API (setInput-Felder, aimAt, weapon(), player(), g.enemies(), g.ziel, foot.nav(), g.teleport):
- Ziel = g.ziel ({ typ, pos, r }), sonst der nächste lebende Gegner. Weg über foot.nav()?.route, sonst Direktlinie.
- Sichtbarer Gegner unter 45 m: stehen bleiben oder ducken, aimAt auf Brusthöhe mit 0,15 s Verzögerung und kleiner Streuung aus eigenem Seed, Feuerstöße, Nachladen bei leerem Magazin, Waffenwechsel bei leerer Reserve.
- 'benutzen': hinlaufen, inp.use halten. 'halten': in der Zone bleiben. 'begleiten': mit Wartepausen zum Ziel.
- Hänger: unter 1 m in 4 s -> erst Sprung und Seitschritt, dann befreie() = g.teleport 3 m Richtung nächstem Wegpunkt; jeder Teleport zählt in versetzt.
- gott: füllt das Leben des Spielers je Schritt auf (der Lauf soll Fehler finden, nicht an der Schwierigkeit scheitern). Der Bot nutzt nie g.damage.
- fertig(): 'sieg' bei g.over und lebendem Spieler, 'tod' bei totem Spieler.

Prüfung: node tests/bot-kern.mjs (ohne Browser, unter 2 s) mit einer Attrappen-api: Sieg, Tod, Zeitlimit, Fehlerabbruch und Hänger liefern den jeweils richtigen grund; schrittMs enthält avg, p95, max; der Fahrer erzeugt bei gleichem Seed dieselbe Eingabefolge. Der Lauf im echten Spiel wird in T10 und T11 geprüft.

## T10 Hub-Anbindung: shell, Missionswahl beim Start, Menü, Musik-Regler, Probespiel
Dateien: src/hub/main.js, src/hub/index.html, src/hub/keys.js, tools/probespiel.mjs
Hängt ab von: ['T1', 'T2', 'T3', 'T4', 'T9']

main.js, schmal und ohne Sonderfälle je slug; alles hängt an game.kampagne:
- Bei game.kampagne: createSpeicher(slug), createFortschritt, createMusik(audio), createMenue mit den drei Slots; auswahl = fortschritt.letzte(). hud.shell laut Architektur F.
- startGameWithHooks (Z.535): nach dem Bau von liveSpec `if (game.kampagne) liveSpec = missionSpec(liveSpec, auswahl)`. neustart(auswahl, { checkpoint }) merkt die Auswahl im Fortschritt, ruft startGameWithHooks(checkpoint ? { mission: checkpoint } : null), setzt running = false und zeigt #startOv mit der Einsatzbesprechung. So kommen Ton und Maus-Fang wieder aus einem Klick.
- #playBtn (Z.577): zuerst synchron alle beimStart-Hörer, dann wie heute audio.unlock; danach musik.start('einsatz'). Text bei Kampagne: 'Einsatz starten'.
- hud.gameOver (Z.372): füllt #overHead und #overTxt wie heute; mit o.ergebnis zusätzlich menue.zeige('abschluss', ...) in #swEnde und musik.akzent.
- frame(): Pause-Schirm zeigen, wenn api.g.paused && running && !photo.on und #overOv versteckt ist, sonst schließen; musik.tick() und musik.intensitaet(api.g.spannung || 0). 'weiter' ruft api.lock(). Esc/P schalten weiter nur g.paused um (Z.671).
- Menü-Aktionen: 'mission' und 'stufe' -> shell.neustart; 'naechste' -> neustart mit der nächsten offenen Mission; 'checkpoint' -> neustart mit Checkpoint; 'einstellung' -> vorhandene view-Werte (sens, invertY, fov, vol, sfx, music), applyView und setTier.
- Ton-Reiter: Zeile { group: 'Ton', key: 'music', label: 'Musik', def: 60 } nur bei game.kampagne; applyView reicht music an audio.setMix.
- bootWithHot: getState trägt auswahl mit, start() stellt sie vor startGameWithHooks wieder her. schema bleibt 1 (Feld ist zusätzlich; ohne Feld gilt fortschritt.letzte()).
- __hub: probespiel({ mission, stufe, gott, maxSchritte, echt }) setzt manual, startet über neustart, blendet #startOv aus und ruft spieleDurch mit footFahrer (dynamischer Import); mit echt läuft die normale Bildschleife mit __hub.autopilot und der Bericht nimmt fps und p95 aus metrics. Dazu neustart, errors(), shell; drawInfo bekommt calls und tris aus renderer.info.render (Feldnamen in three 0.187 beim Einbau prüfen). frame(): `const i = window.__hub.autopilot ? { ...input.read(), ...window.__hub.autopilot() } : input.read()`.
- System-Reiter: Knopf 'Probespiel' (nur bei Kampagne): spielt die gewählte Mission in Echtzeit mit dem Bot und zeigt 'Stufe · FPS (Ziel aus spec.leistung) · Fehler'.

index.html: #swStart, #swEnde, #swPause, Knopf im System-Reiter. keys.js CONTROLS.foot: 'Q / E beim Zielen' Lehnen, 'Ducken im Sprint' Rutschen, KeyE 'Benutzen / Waffenschrank'.

tools/probespiel.mjs (Playwright wie die e2e-Tests, dist/hub): node tools/probespiel.mjs [slug] [--mission id] [--stufe leicht|normal|schwer] [--gott]; ohne --mission alle Missionen; Tabelle mit grund, Schritten, Schrittzeit, Fehlern, versetzt; Exit 1 bei Fehlern.

tools/hub-server.mjs wird nicht angefasst.

Prüfung: - npm run build.
- node tests/e2e/hub.mjs einmal (IDs unverändert, Ton-Regler vol/sfx/engine wie bisher, haeuserkampf weiter 'off' in Z.690-693), node tests/e2e/foot.mjs und node tests/e2e/haeuserkampf.mjs grün: Spiele ohne kampagne verhalten sich wie vorher.
- node tools/probespiel.mjs strassenrausch --gott: der Bot räumt das heutige Spiel, grund 'sieg', 0 Fehler; __hub.drawInfo() liefert calls und tris größer 0. Diese Zahlen sind die Vergleichswerte für T11.
- Menü, Pause und Abschluss werden mit der Kampagne in T11 geprüft.

## T11 Häuserkampf: Kampagnen-Gerüst, Mission 1, Test auf die Kampagne umstellen
Dateien: games/haeuserkampf/game.js, games/haeuserkampf/strasse.js, games/haeuserkampf/kampagne.js, games/haeuserkampf/orte.js, games/haeuserkampf/missionen/m1.js, games/haeuserkampf/missionen/m2.js, games/haeuserkampf/missionen/m3.js, games/haeuserkampf/missionen/m4.js, games/haeuserkampf/missionen/m5.js, games/haeuserkampf/missionen/m6.js, tests/e2e/haeuserkampf.mjs
Hängt ab von: ['T5', 'T6', 'T7', 'T8', 'T10']

Übernimmt tests/e2e/haeuserkampf.mjs von T1. Drei Commits: Gerüst, Mission 1, Test.

strasse.js: die heutige Fabrik street(arcade) wörtlich. game.js: `export { street } from './strasse.js'`, damit games/strassenrausch/game.js unverändert bleibt.

game.js, Standard-Export:
- Basis wie heute (footSetup, Titel, Stil, graphics 'shooter', text, player, weapons, Regler, keys). Alle Regler-Schlüssel bleiben, auch mission.gegner (jetzt Truppgröße: M.trupp rechnet mit mission.gegner / 5) und world.zeit, world.nass, world.viertel.seed, world.viertel.begehbar.
- kampagne aus kampagne.js, leistung { low: 60, medium: 60, high: 90, ultra: 60 }, rules.mode 'free'.
- loadout.schrank behält alle 9 Waffen; ab Werk Gewehr mit Griff, kein Schalldämpfer (der Test erwartet Schaden 60).
- on.start(g, zustand) ruft starteEinsatz(g, kampagne, { zustand }); on.saveRun liefert einsatz?.zustand(). Kein on.tick. Die Hooks müssen mit dem Attrappen-g aus tests/docs.mjs still zurückkehren.
- keys: Lehnen, Rutschen, Benutzen ergänzen.

kampagne.js: defineKampagne({ titel: 'Häuserkampf', startFrei: ['waffe:gewehr', 'waffe:pistole', 'waffe:granate', 'aufsatz:griff'], sterneFrei: [{ ab: 9, keys: ['aufsatz:schnellmagazin'] }, { ab: 14, keys: ['aufsatz:panzermunition'] }], missionen: [m1..m6] }).

orte.js: Orte zur Laufzeit aus g.city und g.houses, nie feste Koordinaten. Jede Suche hat einen Ausweichkandidaten und meldet ihn per g.toast, statt zu brechen.

m1.js 'Straße frei' vollständig (siehe Missionsliste), aus der Logik von besetzen() und Gegenangriff; patch leer, damit die Welt-Regler wirken. m2.js bis m6.js zunächst als lauffähige Platzhalter mit eigenem patch, Namen und einem ausschalten-Ziel, damit Menü, Freischalt-Kette und Bot sechs Einträge haben. world.zeit nur 'tag' | 'abend' | 'nacht'.

tests/e2e/haeuserkampf.mjs neu, 2 Läufe:
- Desktop Niedrig: Titel, a.foot; #swStart zeigt 6 Karten, m2 gesperrt; g.info beginnt mit 'Straße frei'; mindestens 1 .fh-mark; Zielliste sichtbar; Regler-Gruppen Waffe/Aufsätze/Spieler/Gegner/Welt; Haustür-Block und Werkstatt-Block (sens, Schaden 60) wie bisher; Schrank zeigt die MP gesperrt; __hub.neustart({ mission: 'm1', stufe: 'schwer' }) -> g.schwierigkeit 'schwer' und spec().enemies.damage unverändert; __hub.probespiel({ gott: true }) -> grund 'sieg', keine Fehler, versetzt <= 2; #overHead 'Einsatz geschafft', #overTxt /Zeit \d+:\d\d/, Sterne in #swEnde; im Speicher ist m2 offen und 'waffe:mp' frei; Pause-Knopf zeigt und schließt #swPause; Neustart; Fotomodus versteckt HUD und Menü; genau ein .foot-hud.
- Budgets als Konstanten oben im Test: drawInfo calls und tris auf Niedrig höchstens 125 % der Straßenrausch-Werte aus T10; schrittMs.p95 höchstens 8 ms.
- Handy: Start per Tipp auf #playBtn, 7 Knöpfe, Stick > 1,5 m, Feuer >= 3 Schuss.

Prüfung: - node tests/e2e/haeuserkampf.mjs grün, Laufzeit nicht länger als der Grundwert aus T1.
- node tests/docs.mjs, node tests/studio.mjs, node tests/worlds.mjs grün.
- node tools/probespiel.mjs haeuserkampf --gott: 6 mal 'sieg', 0 Fehler. node tools/probespiel.mjs strassenrausch --gott weiter 'sieg'.
- Screenshots aus dem Test: Missionsauswahl, Pause, Abschluss mit Sternen.

## T12 Missionen 2 und 3 ausbauen (Geisel, Zünder)
Dateien: games/haeuserkampf/missionen/m2.js, games/haeuserkampf/missionen/m3.js
Hängt ab von: ['T11']

Übernimmt beide Dateien von T11.

m2 'Hausbesuch': patch { world: { zeit: 'nacht' } }. Ziele: erreichen (Haustür) -> ausschalten (tag 'og') -> benutzen 2 s 'Geisel befreien' (checkpoint) -> begleiten (wer 'geisel', Abholpunkt an der Kreuzung). 6 Gegner im Haus, 4 davor; phase für begleiten spawnt 5 Jäger (alert, hunt). M.geisel im Obergeschoss; stirbt sie: M.scheitere('Geisel verloren'). Haus über orte.haus(g, { etagen: 2 }), Ausweichkandidat Erdgeschoss eines beliebigen begehbaren Hauses. schaltetFrei Schrotflinte, Schalldämpfer. par { zeit: 300 }.

m3 'Zünder': patch { world: { zeit: 'tag', nass: 0.6, viertel: { seed: 7 } } }. Zwei parallele benutzen-Ziele je 4 s mit abbruchBeiTreffer und gemeinsamer frist 240 s; ein Sprengsatz an einer Betonsperre (g.addBox), einer an einem Auto aus g.cars. Bei Fristablauf M.nach(0, ...) die Auto-Explosion auslösen, dann gescheitert. Je Sprengsatz 5 Verteidiger (hold), beim ersten Entschärfen zwei Flankentrupps aus Nachbarstraßen. fhud.timer und sfx.tick laufen über einsatz. schaltetFrei DMR, Zielfernrohr. par { zeit: 210 }.

Gegnerzahl gleichzeitig höchstens 12. Texte Deutsch und kurz. Keine neuen Assets.

Prüfung: - node tools/probespiel.mjs haeuserkampf --mission m2 --gott und --mission m3 --gott: je 'sieg', 0 Fehler, versetzt <= 3.
- Je ein erzwungener Fehlschlag im Probe-Skript (Geisel per g.damage töten, 240 s ohne Eingabe): Abschluss 'Einsatz gescheitert' ohne Konsolenfehler, 'Ab Checkpoint' setzt m2 nach der Befreiung fort.
- Beide Missionen einmal ehrlich (ohne --gott) auf 'leicht': Ergebnis notieren.
- node tests/docs.mjs grün.

## T13 Missionen 4 bis 6 ausbauen (Halten, Offiziere, Flucht)
Dateien: games/haeuserkampf/missionen/m4.js, games/haeuserkampf/missionen/m5.js, games/haeuserkampf/missionen/m6.js
Hängt ab von: ['T11']

Übernimmt die drei Dateien von T11.

m4 'Kreuzung halten': patch { world: { zeit: 'abend', light: { fog: 0.8 } } }. halten { ort: 'kreuzung', r: 14, dauer: 180, maxDraussen: 10 }. 20 s Vorbereitung, dann 4 Wellen über M.nach und M.trupp aus wechselnden Straßen (Welle 2 mit Flanke durch ein Haus, Welle 3 mit einem 'schwer', Welle 4 von allen Seiten). Höchstens 12 gleichzeitig; weitere rücken nach, sobald Platz ist. Vier Betonsperren per g.addBox, zwei Munitionskisten. schaltetFrei MG, erweitertes Magazin. par { punkte: 2400 }.

m5 'Drei Offiziere': patch { world: { zeit: 'tag', viertel: { seed: 12 } } }. Drei parallele ausschalten-Ziele (tags 'offizier1' bis 'offizier3', Typ 'schwer', je zwei Leibwachen) in drei Häusern über orte.haus(g, { n }); beim dritten e.runner = true; danach erreichen 'start'. Gibt es weniger als drei begehbare Häuser, stehen die übrigen Offiziere an Kreuzungen. schaltetFrei Scharfschützengewehr, Laser. par { zeit: 300 }.

m6 'Letzter Wagen': patch { world: { zeit: 'nacht', nass: 0.8, viertel: { autos: 1 } } }. erreichen 'abholung' mit frist 210 s (zwei Zwischenziele als checkpoint) -> halten { dauer: 45 }. Verfolger (alert, hunt) alle 20 s hinter dem Spieler, Sperrtrupps vorn, Betonsperren erzwingen einen Weg durch ein Haus. Beim letzten Abschuss fx.slowmo. schaltetFrei Raketenwerfer, Mündungsbremse. par { zeit: 270 }.

Prüfung: - node tools/probespiel.mjs haeuserkampf --mission m4 --gott, m5, m6: je 'sieg', 0 Fehler, versetzt <= 3.
- m4 ist der Lasttest: schrittMs.p95 <= 8 ms und drawInfo calls/tris auf Niedrig innerhalb der Budgets aus T11.
- Erzwungener Fehlschlag je Mission (Zone verlassen, Frist ablaufen lassen) endet sauber.
- Jede Mission einmal ehrlich auf 'leicht': Ergebnis notieren.
- node tests/docs.mjs grün.

## T14 Abschluss: Tests ergänzen, check-Kette, Doku, Langlauf und Leistungszahlen
Dateien: tests/e2e/haeuserkampf.mjs, tests/e2e/foot.mjs, package.json, docs/kit-api.md, docs/rezepte/ego-shooter.md, docs/rezepte/kampagne.md
Hängt ab von: ['T12', 'T13']

Übernimmt tests/e2e/haeuserkampf.mjs von T11.

haeuserkampf.mjs: ein kurzer Block für m3 (__hub.neustart({ mission: 'm3' }), dann in einer Zeile #startOv ausblenden über stepFrames: Timer sichtbar, 2 Marker); Budgets endgültig festschreiben.

foot.mjs, nur vier zusätzliche Proben, nichts Bestehendes ändern: Rutschen (slideT > 0 und Weg), Lehnen (lean > 0.8), Bus (g.on('kill') feuert, errors() leer), Schwierigkeit (spec().rules.difficulty = 'schwer' ändert g.schwierigkeit, nicht spec().enemies.damage).

package.json: check bekommt vorn node tests/kit-kern.mjs, tests/taktik.mjs, tests/bot-kern.mjs, tests/musik.mjs (zusammen unter 5 s); kein neuer Browser-Test. Neues Skript bot = node tools/probespiel.mjs haeuserkampf.

docs/kit-api.md (Grenze 350 Zeilen laut tests/docs.mjs, heute 269, also knapp halten):
- §3 Zu Fuß: Rutschen, Lehnen, Benutzen, Trefferzonen, Durchschlag, spawnEnemy-Option begleiter, rules.difficulty, Tastenzeile.
- §4: g.on, g.spec, g.input, g.stats, g.after, g.schwierigkeit, g.ziel sowie die bisher fehlenden g.damage, g.scene, g.physics, g.cars.
- Neu in je wenigen Zeilen: Kampagne (Spec-Feld kampagne, Zieltypen, aufbau/phase), Speicher, Menü und hud.shell, Musik (audio.setMix music), Probespiel (__hub.probespiel, npm run bot, spec.leistung).
- §9: errors(), lock(), stats(), foot.nav.
- Den Bibliotheks-Block nur über node tests/docs.mjs --fix anfassen.

docs/rezepte/kampagne.md: baubares Mini-Beispiel mit zwei Missionen (defineGame-Block, Pfade '../../src/kit/...'); ego-shooter.md verweist im Ziele-Abschnitt darauf.

Zum Schluss genau einmal npm run check, einmal npm run bot (alle sechs, ehrlich auf 'leicht') und die Laufzeiten von foot.mjs und haeuserkampf.mjs gegen die Grundwerte aus T1 halten.

Prüfung: - npm run check meldet 'ALLES GRÜN' (einschließlich tests/e2e/hub.mjs, das hier zum zweiten und letzten Mal läuft).
- npm run bot: Tabelle für m1 bis m6 ohne Fehlerzeile; Missionen, die der Bot ehrlich nicht schafft, sind mit grund und Stelle im Abschlussbericht benannt.
- haeuserkampf.mjs ist nicht langsamer als vor dem Umbau.
- Offen für Joni (braucht seine Grafikkarte): in der App je Stufe einmal den Knopf 'Probespiel' drücken; die Zahlen gegen spec.leistung kommen in kit-api.md Abschnitt Leistung.

## Auswirkungen auf Tests
- tests/e2e/haeuserkampf.mjs ist nach Lektüre schon heute veraltet (Z.50 und 124 'Häuser 0/3', Z.51 >= 3 Marker, Z.101-106 e.haus, Z.111 'Sammelpunkt', Z.120 'Geschafft!'; das Spiel liefert 'Abschnitt 1/3', e.abschnitt/e.welle, 'Straße frei!'). Nicht ausgeführt. T1 repariert ihn auf den Ist-Stand (Schutz für den Schnitt), T11 schreibt ihn auf die Kampagne um und kürzt auf 2 Läufe, T14 ergänzt den m3-Block.
- tests/e2e/foot.mjs muss durch T1, T5, T6, T7, T8 unverändert grün bleiben. Harte Zahlen: Laufen 2,5-6 m in 1 s, Sprint > 1,3x, Sprung > 0,5 m, Landung +-0,05 m, 10-13 Schuss/s, '30 / 150', Griff + Schalldämpfer kick < 70 % und loud < 0,5, Schaden 60 -> 54, ADS > 0,95 nach 30 Schritten, genau ein .foot-hud, HUD im Fotomodus aus, Neustart gibt > 60 % Geometrie frei. Erst T14 fügt vier Proben hinzu.
- tests/e2e/foot.mjs baut seinen eigenen Hub aus src/hub/main.js und ersetzt dabei per Regex 'const GAMES = {' (Z.55-57). T10 darf diese Zeile und den Import von foot/index.js nicht umformen.
- tests/e2e/hub.mjs (829 Zeilen, lang) läuft nur zweimal: in T10 nach der main.js-Änderung und in T14 im vollen check. Es hängt an #playBtn, #againBtn, #overHead, #overTxt, #pauseBtn, #restartBtn, prüft __hub.audio() nur auf volume, sfx, engine (Z.277; music ist zusätzlich) und erwartet für haeuserkampf Bewegungsunschärfe 'off' (Z.690-693; graphics 'shooter' bleibt).
- tests/docs.mjs: docs/kit-api.md darf höchstens 350 Zeilen haben (heute 269). Jeder tune-key muss im Spec stehen (mission.gegner und die world-Schlüssel bleiben). on.start und on.tick werden mit einem Attrappen-g ohne city und ohne g.on aufgerufen, deshalb gibt starteEinsatz dort null zurück. game.js muss ohne three bündelbar bleiben (einsatz.js importiert kein three). Das neue Rezept kampagne.md wird mitgebaut.
- tests/studio.mjs (Z.20: haeuserkampf und strassenrausch mit world.zeit 'nacht') und tests/worlds.mjs bleiben gültig, weil die Regler-Schlüssel bleiben. Nach T11 einmal laufen lassen.
- Straßenrausch: games/strassenrausch/game.js bleibt 2 Zeilen, weil game.js street weiter exportiert. Es hat keinen eigenen Test; der Bot-Lauf node tools/probespiel.mjs strassenrausch --gott (T10, T11) ist der Ersatz. Die Kit-Verbesserungen aus T5 bis T7 wirken dort mit.
- Neu und schnell, ohne Browser: tests/kit-kern.mjs, tests/taktik.mjs, tests/bot-kern.mjs, tests/musik.mjs (zusammen unter 5 s), ab T14 vorn in npm run check.
- Kein neuer Browser-Test. Der Bot spielt im check nur Mission 1 innerhalb von haeuserkampf.mjs, ohne Zeichnen. Alle sechs Missionen laufen über npm run bot außerhalb von check. Testdisziplin je Aufgabe: nur die im verify genannten Dateien fahren, nie das ganze check zwischendurch.
- Bildrate ist unter SwiftShader nicht messbar (bei __hub.manual läuft keine Bildschleife). Im Test stehen deshalb Budgets für Zeichenaufrufe und Dreiecke auf Niedrig (125 % der Straßenrausch-Werte) und Schrittzeit p95 <= 8 ms; echte FPS misst der Probespiel-Knopf in der App.
- __hub bleibt abwärtskompatibel: ready, manual, stepFrames, state, spec, game, restart, metrics, setTier, photo, tune, drawInfo.far bleiben; neu sind nur zusätzliche Felder. Der Hot-Reload-Zustand bekommt das zusätzliche Feld auswahl, schema bleibt 1.

## Risiken
- T1 ist Engpass und größtes Risiko: geteilte Scratch-Objekte (ray, tmpA/tmpB, vmTmp, fireDir; enemyMuzzle gibt tmpA zurück) erzeugen beim Trennen leicht Alias-Fehler. Gegenmittel: erst rein mechanisch schneiden, je Modul ein Commit mit foot.mjs, Gleichlauf-Probe; Nahtstellen und Allokationen erst danach. T2, T3, T4, T9 laufen parallel, damit keine Wartezeit entsteht.
- index.js ist nach T1 geschlossen. Fehlt später eine Nahtstelle, muss sie über den Bus (S.on) oder ein eigenes Feld an S bzw. g gelöst werden, nicht durch einen Griff in index.js. Die Liste in Architektur B ist deshalb bewusst vollständig; wer in Welle 2 trotzdem etwas vermisst, meldet es, statt die Datei anzufassen.
- Die Aufgaben der Welle 2 programmieren gegen Schnittstellen, die parallel entstehen (T8 nutzt spawnEnemy({ begleiter }) aus T7 und inp.use aus T5; T5 liest fhud.touch.use aus T8; T6 ruft fhud.hitmarker mit drittem Argument). Alle sind so gewählt, dass ein fehlendes Gegenstück nichts bricht. Zusammen geprüft wird erst in T11; dort ist Zeit für Nacharbeit einzuplanen.
- liveSpec teilt Unterobjekte mit dem Spiel-Modul (main.js:539). missionSpec kopiert entlang des Patch-Pfads; ein Patch, der versehentlich in ein geteiltes Objekt schreibt, würde die nächste Mission verschmutzen. Der Test in T2 prüft das Original auf Unverändertheit. spec.loadout bleibt absichtlich geteilt, weil der Waffenschrank es zur Laufzeit ändert (urLoadout-WeakMap).
- Welt-Regler: zeit, nass und Stadtteil wirken voll nur in Mission 1; m2 bis m6 überschreiben sie mit ihrem Patch. Das muss im Regler-Hinweis stehen, sonst wirkt der Regler 'kaputt'.
- Pause-Zustände überlagern sich (g.paused, Pointer-Lock-Verlust mit pausedByLock, schrankAuf, running im Hub, neu der Pause-Schirm). Die Regel: der Schirm ist eine Fläche über der ganzen Bühne und fängt Klicks ab; 'Weiter' ruft api.lock(), das denselben Weg wie der Klick ins Bild geht. T11 prüft genau den Fall 'Klick bei offenem Pause-Schirm'.
- Audio und Pointer-Lock nur aus Klick: Nach jedem Missionswechsel zeigt der Hub wieder #startOv mit der Einsatzbesprechung, damit Ton, Musik und Maus-Fang aus dem Klick auf 'Einsatz starten' kommen. 'Nochmal' (#againBtn) startet wie heute sofort; dort muss der Spieler einmal ins Bild klicken. sfx.js verliert die Freischaltung per keydown (T6); ein Start ganz ohne Klick bleibt stumm bis zum ersten Klick.
- Taste E ist dreifach belegt (beim Zielen rechts lehnen, am Ziel Benutzen, sonst Waffenschrank). Kann sich hakelig anfühlen. Rückfall ohne Umbau: Lehnen auf Q und X legen; betrifft nur eingabe.js (T5), keys.js und die Tastenzeile.
- Wegenetz: Knoten kommen aus den Hausdaten des Bau-Kits (plan.rooms, plan.stair, doors[].center/normal/etage; gelesen in haus.js:184-195, 423 und plan.js:133). Ob die Treppen-Knoten für Gegner und Geisel in jedem Grundriss begehbar verbunden sind, zeigt erst der Lauf. Rückfall: Ziele von m2 und m5 ins Erdgeschoss legen. Der Aufbau ist auf 40 Prüfungen je Schritt begrenzt, damit der Start unter SwiftShader nicht ruckelt.
- Leistung auf Niedrig: neue Lichter oder Material-Schlüssel zur Laufzeit lassen den Renderer Materialien neu bauen (fx.js:6-8, mats.js:81-85). Regel für T6 bis T8: nichts davon zur Laufzeit anlegen, Gegner-Mündungsblitz aus dem vorhandenen Material, Bodenring als ein Mesh, höchstens 12 Gegner gleichzeitig, KI-Entscheidungen und Sichtprüfungen gestaffelt. Das Budget im Test (125 % von Straßenrausch) fängt Ausreißer.
- Eingabeverzögerung (laut Memory hohe Priorität für Joni): takeLook in render, die WebGPU-Warteschlangen-Bremse (main.js:638-640) und der Maus-Pfad bleiben unverändert. HUD und Menü schreiben nur bei Änderung; der Pause-Schirm wird nur beim Wechsel gezeigt oder geschlossen, nicht je Bild neu gebaut.
- Der Bot kann an einer Mission hängen, obwohl sie für Menschen spielbar ist. Im check läuft er deshalb nur in Mission 1 mit gott und Teleport-Rückfall (versetzt <= 2). Für m2 bis m6 gilt außerhalb von check: 0 Fehler und Sieg mit gott sind Pflicht, der ehrliche Lauf auf 'leicht' wird nur berichtet.
- Schrittzeit-Messung schwankt auf geteilten Maschinen. Hartes Kriterium im check sind Zeichenaufrufe und Dreiecke; die Schrittzeit hat mit 8 ms p95 viel Luft. Die Feldnamen von renderer.info.render in three 0.187 sind nicht nachgelesen; T10 prüft sie beim Einbau.
- Zeitgeber: Pump-Klang und Hülse laufen nach T1 in Simulationszeit, das Ende-Overlay weiter in Echtzeit (0,9 bzw. 1,4 s). Der Bot wertet deshalb g.over, der Test wartet danach per waitForFunction auf #overHead.
- Missionsorte hängen von Seed und Viertel ab. Jede Ortssuche in orte.js hat einen Ausweichkandidaten mit Toast; trotzdem muss jede Mission einmal von Hand begangen werden. Geprüft werden die festen Seeds der Missionen, nicht alle 50 Stellungen des Reglers 'Stadtteil'.
- Prozedurale Musik ist qualitativ der unsicherste Teil. Schlicht halten (Fläche, Puls, Schlagwerk, ein Motiv), Regler ab Werk 60 %. Musikdateien wären nur mit CC0/CC-BY und CREDITS.md-Zeile erlaubt und sind nicht eingeplant.
- T11 ist groß (Gerüst, Mission 1, Testumbau) und der erste Punkt, an dem alles zusammenläuft. Zwischen dem Gerüst-Commit und dem Test-Commit ist haeuserkampf.mjs rot; die drei Commits gehören in einen Zug, erst danach wird gepusht.
- Umfang: Wenn die Zeit knapp wird, zuerst streichen: Hochziehen an Kanten (T5), Gegner-Rufe und Innen-Klangvariante (T6), zweite Umfall-Pose (T7), Echtzeit-Knopf 'Probespiel' (T10; das Kommandozeilen-Werkzeug bleibt). Nicht streichen: Wegenetz, Trupp-Rollen, erste Salve daneben, Rutschen und Lehnen, Hitmarker-Zustände, Bot in Mission 1.
- Nicht geprüft, weil in diesem Schritt nichts ausgeführt wurde: ob haeuserkampf.mjs heute wirklich rot ist, die tatsächlichen Laufzeiten der Tests, das Verhalten des KinematicCharacterController beim Rutschen und Hochziehen. T1 Schritt 0 misst die ersten beiden.
- Aus dem Memory (Notizen gelesen, nichts geändert): Mergen nach main ist nur bei komplett grünem Selbsttest erlaubt; CLAUDE.md verlangt für main zusätzlich Jonis 'passt'. Der Plan selbst merged nichts; die Hauptsitzung entscheidet an den Punkten nach T1, nach Welle 2 und nach T14. Der Wunsch nach Multiple-Choice-Rückfragen im Hub-Chat gehört zur Hub-Etappe und ist hier nicht enthalten.

## Kritik am Plan – diese Korrekturen gelten und gehen dem Aufgabentext vor
- [Welle 1 bis 4 (alle parallelen Aufgaben)] PROBLEM: Parallele Aufgaben zerstören sich gegenseitig die Testläufe, wenn sie in derselben Arbeitskopie laufen. foot.mjs löscht und baut immer denselben Ordner dist/foot-test, und fünf Aufgaben der Welle 2 fahren genau diesen Test. npm run build tauscht dist/hub mit neuen Hash-Namen aus, während ein anderer Test daraus liest.
  BELEG: tests/e2e/foot.mjs:13, :62, :317 (rmSync von dist/foot-test am Anfang und Ende); tests/e2e/haeuserkampf.mjs:12 (ROOT = 'dist/hub'); tools/build.mjs:9 und :47-50 (Tausch von dist/hub). Dazu committen T1 (ein Commit je Modul) und T2/T3/T4/T9 gleichzeitig auf denselben Zweig.
  VERBINDLICHE KORREKTUR: Jede parallele Aufgabe bekommt einen eigenen git-Worktree mit eigenem dist; zusammengeführt wird am Wellenende durch die Hauptsitzung. Alternativ: Aufgaben schreiben parallel, aber Build und Browser-Tests laufen nur einmal nacheinander am Wellenende. T10 darf seine drei Browser-Tests erst fahren, wenn T5 bis T8 eingecheckt sind, sonst prüft es halbfertige foot-Dateien.
- [T9, T8, T12, T13] PROBLEM: Der Bot meldet einen gescheiterten Einsatz als Sieg. fertig() ist als 'sieg bei g.over und lebendem Spieler' definiert, aber g.end setzt g.over bei jedem Ende. Fristablauf (m3, m6), tote Geisel (m2) und verlassene Zone (m4) enden über g.end mit lebendem Spieler.
  BELEG: src/kit/foot/index.js:96 (g.end setzt g.over = true ohne Unterscheidung); Plan T8 ('gameOver' liefert 'Einsatz gescheitert', M.scheitere) gegen Plan T9 (fertig()).
  VERBINDLICHE KORREKTUR: T1 legt g.ergebnis = null an; einsatz.js setzt bei Ende g.ergebnis = { geschafft, grund }. footFahrer.fertig() liest zuerst g.ergebnis und fällt nur ohne Kampagne (Straßenrausch) auf g.over und lebend zurück. In tests/bot-kern.mjs einen Fall 'g.over, Spieler lebt, geschafft falsch' ergänzen.
- [T1, T8, T12] PROBLEM: einsatz.js soll nur g benutzen, erreicht darüber aber weder das Shooter-HUD noch die Shooter-Klänge noch die Auto-Sprengung. g hat kein Feld für fhud oder sfx, und g.damage kennt nur Spieler und Gegner. Die Nahtstellen-Liste in Architektur B enthält nichts davon, und index.js ist nach T1 zu.
  BELEG: src/kit/foot/index.js:75-97 (g ohne hud/sfx; :81 damage nur pl oder Gegner); damageCar und blowCar sind intern (:730-747). Plan T8 ruft fhud.ziele/timer/balken/banner/benutzen, T12 'fhud.timer und sfx.tick laufen über einsatz' und 'Auto-Explosion auslösen'.
  VERBINDLICHE KORREKTUR: In T1 zusätzlich einbauen: g.hud = fhud, g.sfx = sfx, g.sprenge(auto) (oder g.damage erkennt Einträge aus g.cars). einsatz.js ruft alles mit ?. auf, damit das Attrappen-g aus tests/docs.mjs still bleibt.
- [T1, T8, T11] PROBLEM: Die Sperre im Waffenschrank greift zu spät. Gespeicherte Schrank-Auswahl und Spieler-Waffen werden in init vor dem Hook start geladen, g.frei setzt einsatz.js aber erst in on.start. Außerdem steht die Schrotflinte in der Startausrüstung, obwohl sie erst Mission 2 freischaltet, und MP, MG und DMR haben ab Werk Aufsätze. Jonis vorhandener Schrank-Speicher (z. B. mit MG) gilt damit ungebremst weiter.
  BELEG: src/kit/foot/index.js:1490 (ladeSchrank), :1491 (makePlayer), :1499 (call('start')); :1045-1047 übernimmt gespeicherte Waffen ohne Prüfung. games/haeuserkampf/game.js:11 (weapons mit 'schrotflinte'), :131-133 (mp/mg/dmr mit Aufsätzen).
  VERBINDLICHE KORREKTUR: T1 setzt g.frei schon beim Anlegen von S: g.frei = hud.shell ? key => hud.shell.fortschritt.frei(key) : null. schrank.laden() und die Waffenliste in makePlayer filtern darüber. T11 setzt loadout.weapons der Kampagne auf ['gewehr', 'pistole', 'granate']. Die drei Aufsatz-Regler der Werkstatt umgehen die Sperre weiterhin; das im Regler-Hinweis sagen oder die Regler ausblenden.
- [T5, T10] PROBLEM: Die neue Tasten- und Gamepad-Belegung kollidiert mit der Hub-Eingabe, die parallel weiterläuft. Q bedeutet dort schon Zielen, also würde Q allein zielen und links lehnen; der Rückfall 'Lehnen auf Q und X' hat dasselbe Problem. Am Gamepad sind Knopf 5 (geplant: Granate) schon Feuer und Knopf 4 (geplant: Benutzen) schon Zielen. RT wird zusätzlich als Gas gelesen, also läuft man beim Schießen vorwärts.
  BELEG: src/kit/input.js:55 (alt = … k('KeyQ')), :69-71 (rt - lt = throttle, buttons[0]/[5] = fire, buttons[2]/[4] = alt). src/kit/foot/index.js:1297 (aim: inp.aim || inp.alt), :1302 (I.my = inp.throttle), :1304 (eigene Gamepad-Abfrage obendrauf). src/kit/input.js steht in keiner Dateiliste.
  VERBINDLICHE KORREKTUR: src/kit/input.js in die Dateiliste von T10 aufnehmen: createInput(canvas, { foot: RT === 'foot' }) überspringt für den Shooter das Gamepad und KeyQ/KeyK/KeyJ; die Gamepad-Belegung liegt dann allein in eingabe.js. Ohne Änderung an input.js: Lehnen nicht auf Q legen und die Knöpfe 0, 2, 4, 5, 6, 7 nicht neu belegen.
- [T10, T4, T11] PROBLEM: Der Pause-Schirm hat drei Fehler. (1) Er wird in frame() gezeigt, frame() läuft im Testmodus aber nicht, also kann der T11-Test '#swPause zeigt und schließt' nie grün werden. (2) 'Weiter' ruft nur api.lock(); das hebt die Pause nur auf, wenn sie durch Maus-Verlust entstand, nicht nach Taste P oder Pause-Knopf. (3) Esc im Pause-Schirm wird doppelt verarbeitet: das Menü meldet 'weiter', und die Hub-Eingabe schaltet g.paused im selben Bild zurück.
  BELEG: src/hub/main.js:690 (kein requestAnimationFrame bei __hub.manual), :332-338 (pauseBtn und syncPause), :671 (i.pause schaltet um). src/kit/foot/index.js:1279 (click() löst nur bei pausedByLock). src/kit/input.js:21 (Escape setzt st.pause).
  VERBINDLICHE KORREKTUR: Pause-Schirm in syncPause() zeigen und schließen; das wird schon vom Pause-Knopf und aus frame() gerufen. 'weiter' setzt api.g.paused = false und ruft danach api.lock(). menue.js fängt Tasten bei offenem Schirm in der Capture-Phase mit stopImmediatePropagation ab, wie kdS beim Waffenschrank (index.js:1252-1257).
- [T1] PROBLEM: Die Prüfung 'gleiches state() mit und ohne render() nach jedem Schritt' ist mit den geplanten Änderungen nicht erreichbar. Mehrere Simulationswerte entstehen in render(), nicht nur die Zufallszahlen. Für den Bot, der nie zeichnet, heißt das: die Augenhöhe bleibt beim Ducken auf 1,62 m stehen.
  BELEG: src/kit/foot/index.js:484 (shotEye nimmt viewEye aus dem letzten Bild), :1382 mit :340 (pl.crouch wird in render gemischt und bestimmt eyeH für Sicht und Schüsse), :1208 mit :1342 (vm.retract aus render steuert das Anlegen), :1159-1163 mit :967 (Raketenstart aus der gezeichneten Waffenlage), :1398 mit :1321 (fovNow aus render in der Maus-Empfindlichkeit).
  VERBINDLICHE KORREKTUR: Kriterium ändern auf: zwei Läufe mit gleicher Eingabe und gleichem Zeichen-Takt liefern dasselbe state(). Für den Bot nur pl.crouch in den Schritt verlegen (das Bild mischt weiter über prev und alpha). shotEye und takeLook bleiben unverändert, weil das Zielgefühl daran hängt.
- [T10, T11, T13] PROBLEM: Das Budget für Zeichenaufrufe und Dreiecke wird flackern. three setzt renderer.info nur in seiner eigenen Bildschleife zurück, nicht je render(). Liest der Test nach einem Browser-Bild, steht dort 0; fallen zwei draw() in dasselbe Bild, steht dort die Summe. Die Feldnamen sind drawCalls und triangles; calls zählt seit App-Start.
  BELEG: node_modules/three/src/renderers/common/Animation.js:83 (einzige Stelle mit info.reset()); Info.js:59-62 und :187-193; src/hub/main.js:733-744 (stepFrames ruft draw() synchron); gleiche Leseart in src/kit/bau/vorschau.js:102.
  VERBINDLICHE KORREKTUR: In draw() direkt vor post.render(): renderer.info.reset(); direkt danach drawInfo.calls = renderer.info.render.drawCalls und drawInfo.tris = renderer.info.render.triangles. Der Test liest nur drawInfo(), nie renderer.info.
- [T11] PROBLEM: Neue Studio-Projekte auf Basis von Häuserkampf brechen nach dem Aufteilen von game.js. Das Studio kopiert nur den Quelltext von game.js in games/studio-…/; die Importe './strasse.js', './kampagne.js' und './missionen/…' zeigen dort ins Leere. Weil die Projekt-Liste in den Hub gebündelt wird, scheitert dann npm run build. tests/studio.mjs merkt das nicht.
  BELEG: tools/studio.mjs:25-39 (liest games/<id>/game.js, schreibt nur game.js und studio.json), :52 (import('./games/<id>/game.js') im Hub-Bündel); tests/studio.mjs:37 (resolveDir ist der Original-Ordner), :20 (Fälle haeuserkampf und strassenrausch).
  VERBINDLICHE KORREKTUR: In games/haeuserkampf/game.js über den Spielordner importieren, wie es strassenrausch schon tut: '../haeuserkampf/strasse.js', '../haeuserkampf/kampagne.js'. kampagne.js und die Missionen dürfen relativ bleiben. Probe in T11: game.js-Text mit resolveDir games/studio-x bündeln.
- [T1 (Schritt 0)] PROBLEM: Die Reparatur von haeuserkampf.mjs ist kein Umbenennen. Das heutige Spiel prüft nur alle 0,2 s und erst nach 0,5 s Phasenzeit, der Test macht 3 Schritte. Nach jedem Abschnitt kommt ein Gegenangriff mit neuen Gegnern (e.welle), der Sieg kommt direkt nach dem letzten Gegenangriff. Einen Sammelpunkt gibt es nicht mehr.
  BELEG: games/haeuserkampf/game.js:307-308 (pruefT 0.2), :336 (phaseT > 0.5), :343 und :84-85 (gegenangriff setzt e.welle), :348-363 (Sieg erst nach dem letzten Konter, Titel 'Straße frei!'). tests/e2e/haeuserkampf.mjs:101 (stepFrames(3)), :104-120 (Teleport zum Sammelpunkt).
  VERBINDLICHE KORREKTUR: Testblock neu schreiben: bis zu 6-mal alle g.enemies() per g.damage töten, dann stepFrames(45); nach der ersten Runde /Gegenangriff/ in g.info prüfen, am Ende per waitForFunction auf #overHead 'Straße frei!' warten. Zeile 50 und 124 auf /^Abschnitt 1\/3/.
- [T13 (m5), T7] PROBLEM: 'Der letzte Offizier flieht (vorhandenes e.runner)' stimmt nicht. e.runner macht nur Infizierte schneller, Soldaten werten es nicht aus, und ein Fluchtverhalten gibt es nicht.
  BELEG: src/kit/foot/index.js:545-549 (e.runner nur im Zweig e0.infected als Tempofaktor 1,48).
  VERBINDLICHE KORREKTUR: T7 ergänzt e.flieht = { x, z }: der Gegner läuft über S.nav.route dorthin und feuert nur blind. m5 setzt das beim dritten Offizier. Wenn die Zeit knapp ist, die Flucht aus m5 streichen.
- [T1] PROBLEM: 'g.enemies() je Schritt gecacht' liefert veraltete Listen. Nach g.damage oder g.spawnEnemy im selben Schritt enthält die Liste noch den Toten oder noch nicht den Neuen. Sobald ein 'step'-Hörer (einsatz.js) die Liste früh im Schritt abruft, sieht auch der Test nach dem Schritt den getöteten Gegner noch.
  BELEG: src/kit/foot/index.js:80 (heute je Aufruf frisch gefiltert); tests/e2e/foot.mjs:189-192 (Abschuss in der Schleife, danach enemies().length === 0 erwartet), :198; games/haeuserkampf/game.js:309.
  VERBINDLICHE KORREKTUR: Cache nicht je Schritt, sondern über eine Änderungsmarke: spawnEnemy, killEnemy und removeEnemy setzen sie, g.enemies() baut nur dann neu. Die Liste nicht nach außen verändern lassen (Kopie für den Bot).
- [T8, T10, T11, T14] PROBLEM: Das Probespiel verändert den echten Spielstand. Ein Bot-Sieg mit Unverwundbarkeit ruft fortschritt.melde: in der App schaltet der Knopf 'Probespiel' damit Missionen, Waffen und Bestzeiten frei, ohne dass Joni gespielt hat. Umgekehrt ist nicht festgelegt, ob neustart gesperrte Missionen startet; im frischen Browser sind m2 bis m6 gesperrt, tools/probespiel.mjs und der m3-Block in T14 brauchen sie aber.
  BELEG: Plan T8 (Sieg: fortschritt.melde), T10 (Knopf im System-Reiter, probespiel über neustart), T11 (Test erwartet nach probespiel 'm2 offen und waffe:mp frei'), T14 (__hub.neustart({ mission: 'm3' })).
  VERBINDLICHE KORREKTUR: probespiel setzt shell.probe = true; einsatz.js wertet dann, ruft aber melde nicht. Der T11-Test prüft das Freischalten stattdessen über einen direkten Aufruf von einsatz.mission.erfuelle bzw. fortschritt.melde. shell.neustart prüft 'offen' nicht; die Sperre liegt nur im Menü.
- [T7] PROBLEM: Die Hausdaten sind nicht in der Form, die navfoot.js annimmt. Die Tür-Normale ist ein lokaler 2D-Vektor, die Tür-Mitte dagegen schon in Weltkoordinaten; bei gedrehten Häusern im Viertel lägen die Knoten 'vor und hinter der Wand' falsch. Die Treppe hat keine Punkte Fuß/Podest/Kopf, nur Streifen-Grenzen in lokalen Koordinaten.
  BELEG: src/kit/bau/haus.js:182 (nrm = [0, 1] oder [1, 0], Kommentar 'x,z lokal'), :186 (center über cs.pt in Welt); src/kit/bau/plan.js:126-131 (stair: rise, zt, zb, zp, lauf1, lauf2, sx0, sx1).
  VERBINDLICHE KORREKTUR: In navfoot.js die Tür-Normale mit der Drehung der Haus-Gruppe in die Welt drehen. Treppenknoten aus lauf1/lauf2, zt, zp und plan.H je Etage berechnen und mit group.localToWorld umrechnen. tests/taktik.mjs um einen Fall mit gedrehtem Haus ergänzen (reine Rechnung, ohne Browser).
- [T7, T12] PROBLEM: Der Begleiter (Geisel) wird vom vorhandenen Code wie ein Gegner behandelt. Sein Tod gibt Punkte, Combo, Abschussmeldung, Hitmarker und Munitionskiste. Gegner können nur auf den Spieler zielen, ihre Kugeln gehen durch andere Figuren. In den Stilen Comic und Neon bekommt er die Gegner-Uniform.
  BELEG: src/kit/foot/index.js:706-721 (killEnemy ohne Unterscheidung), :527-535 und :674-679 (Sicht und Ziel fest auf pl; Strahl-Maske ohne G_ENEMY), :42 (squadFor ersetzt jeden Trupp außer 'infected').
  VERBINDLICHE KORREKTUR: T7: killEnemy bei e.begleiter ohne Punkte, Feed und Kiste, stattdessen S.call('begleiterTot', e). squadFor nimmt 'zivil' aus; die Funktion legt T1 in data.js ab, weil ki.js und bild.js sie beide brauchen. 'Gegner zielen selten auf ihn' auf Explosionen und Spielerfeuer beschränken oder als eigenen Punkt mit Aufwand einplanen.
- [T2, T12, T13] PROBLEM: Die Wertung ist widersprüchlich definiert. Sterne hängen an par.punkte, die Zeitpunkte an par.zeit; die Missionen nennen aber jeweils nur eines von beiden.
  BELEG: Plan Architektur C (werte: Sterne ab 60 % und 100 % von par.punkte, Punkte aus Zeit gegen par.zeit) gegen T12/T13 (m2 par { zeit: 300 }, m3 { zeit: 210 }, m4 { punkte: 2400 }, m5 { zeit: 300 }, m6 { zeit: 270 }).
  VERBINDLICHE KORREKTUR: defineKampagne verlangt beide Werte und wirft sonst einen Fehler; jede Mission trägt par { zeit, punkte }. tests/kit-kern.mjs prüft, dass eine Mission ohne par.punkte abgelehnt wird.
- [T10] PROBLEM: Das Echtzeit-Probespiel misst nicht die gewählte Stufe. Während des Laufs kann der Hub die Grafikstufe automatisch senken oder die Auflösung nachregeln. Außerdem: probespiel setzt __hub.manual, damit endet die Bildschleife endgültig; ein Kommandozeilen-Lauf oder ein Lauf ohne 'echt' in der App lässt den Hub danach ohne Bild stehen.
  BELEG: src/hub/main.js:695-705 (adapt: Stufe runter nach 5 s unter 40 FPS, adaptive Auflösung bei Ziel-FPS), :690 (frame() meldet sich bei manual nicht mehr an).
  VERBINDLICHE KORREKTUR: adapt() kehrt zurück, solange window.__hub.autopilot gesetzt ist; der Bericht nennt die tatsächlich gelaufene Stufe und Auflösung. probespiel merkt sich manual, setzt es am Ende zurück und ruft requestAnimationFrame(frame) wieder an.
- [T8, T12] PROBLEM: 'Ab Checkpoint' ist für m2 nicht durchgeplant. Beim Fortsetzen läuft aufbau erneut, die Phasen erledigter Ziele laufen nicht. Die Geisel wird in aufbau im Obergeschoss gesetzt und folgt erst nach dem Abschluss von 'benutzen'; beim Fortsetzen stünde sie wieder oben und folgte niemandem.
  BELEG: src/kit/foot/index.js:1499 (call('start', restore?.mission) ist der einzige Wiedereinstieg), :335 (makePlayer setzt die Position nur aus restore.player). Plan T8 (zustand() mit Checkpoint) und T12 (Prüfung: 'Ab Checkpoint setzt m2 nach der Befreiung fort').
  VERBINDLICHE KORREKTUR: Vertrag in T8 festlegen: beim Start mit zustand ruft einsatz.js aufbau(g, M) mit M.fortgesetzt = true und danach phase[aktuellesZiel]. In m2 gehören 'Geisel neben den Spieler setzen' und e.folge = g.player in phase.begleiten, nicht in den Abschluss von benutzen.
- [T6] PROBLEM: Die Änderung an src/kit/fx.js trifft den Shooter gar nicht. fx.tracer wird nur von der Auto-Laufzeit benutzt; der Shooter hat eigene Leuchtspuren als Instanzen.
  BELEG: src/kit/fx.js:102-106; einziger Aufrufer src/kit/runtime.js:388; Shooter-Spuren in src/kit/foot/index.js:898-905.
  VERBINDLICHE KORREKTUR: fx.js aus T6 streichen. Das hält die Auto-Spiele aus dem Umbau heraus und spart eine geteilte Datei.

## Vom Kritiker als fehlend gemeldet (mit erledigen, wo es deine Dateien betrifft)
- Musik im Menü: das Stück 'menue' hat keinen Aufrufer. T10 startet nur 'einsatz' im Klick auf den Start-Knopf, und musik.start soll laut T3 nur von dort kommen. Vorschlag: der erste Klick auf einen Menü-Knopf ruft audio.unlock() und musik.start('menue'); nach dem Abschluss-Schirm wechselt es zurück auf 'menue'.
- Bildrate je Grafikstufe wird nirgends automatisch geprüft, nur über Jonis Knopf in der App. spec.leistung nennt für Hoch 90 und für Niedrig, Mittel und Ultra 60 (ohne Begründung im Plan); 'kino' fehlt. Der Knopf sollte Soll und Ist je Stufe nebeneinander zeigen und das Ergebnis im Speicher ablegen, damit es in kit-api.md übernommen werden kann.
- Menü, Fortschritt und Bot sind für andere Laufzeiten nur vorbereitet: hud.shell wird zwar jeder Laufzeit übergeben (src/hub/main.js:545), aber nur runFoot wertet es aus, und einen Fahrer gibt es nur für den Shooter. Für das Ziel 'alle Spiele können es nutzen' fehlt mindestens ein Absatz in docs/rezepte/kampagne.md, was eine andere Laufzeit dafür liefern muss (laeuft, beimStart, g.ergebnis, Fahrer-Vertrag).
- Welt-Regler bei aktiver Kampagne: zeit, nass, Stadtteil und offene Häuser wirken ab Mission 2 nicht mehr, weil der Missions-Patch sie überschreibt. Der Plan nennt das nur als Risiko; keine Aufgabe schreibt den Hinweis in die Regler (hint in games/haeuserkampf/game.js:201-243) oder ins Menü.
- Keine Aufgabe prüft die Kampagne im Hot-Reload: getState soll 'auswahl' mittragen (src/hub/main.js:518), aber ein Test 'Neuladen mitten in Mission 3 landet wieder in Mission 3 am Checkpoint' fehlt in T11 und T14.
- Nichts ausgeführt (nur gelesen). Ob haeuserkampf.mjs heute rot ist, folgt aus dem Lesen: Zeile 50 erwartet 'Häuser 0/3', games/haeuserkampf/game.js:370 liefert 'Abschnitt 1/3'. Playwright liegt nicht in node_modules der Arbeitskopie, ist hier aber unter /opt/node-tools auflösbar.
