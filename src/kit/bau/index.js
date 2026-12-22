// Bau-Kit: Häuser, Möbel, Stadtviertel – reine Bauteile ohne Laufzeit. Beide Laufzeiten (runGame, runFoot) können sie setzen:
//   const h = haus({ seed: 3, etagen: 2 })          → { group, colliders, spawns, doors, lights, update(dt, spielerPos) }
//   const v = viertel({ bloecke: [4, 4], begehbar: 0.2 })
//   scene.add(h.group); bauRapier(R, world, h) → feste Kollision + bewegte Türen; jeden Schritt h.update(dt, pos) + sync()
// Doku: docs/kit-api.md (Abschnitt Bau-Kit).
export { haus, FASSADEN, wallPieces } from './haus.js'
export { viertel } from './viertel.js'
export { moebel, batchGroup } from './moebel.js'
export { grundriss, RAUM_TYP, H as GESCHOSS } from './plan.js'
export { Batch, Colliders, colliderQuat, seeded } from './geo.js'
export { BAU_MATS, bauMaterial, bauMesh, licht, setzeNacht } from './mats.js'
export { sandsaecke, betonsperre } from './krieg.js'
export { auswahlGruppe } from './auswahl.js'
export { szene, szenen, lichtkegel, banner } from './aufstand.js'
export { kriegsluft } from './krieg.js'
export { bauRapier } from './rapier.js'
