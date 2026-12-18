// Bau-Kit → Rapier: Kollisions-Beschreibungen ({ type:'box', center, halfExtents, rotationY | quat, tag, dynamic })
// in Rapier-Körper verwandeln. R = geladenes Rapier-Modul (aus initPhysics), world = Rapier-Welt.
// Feste Teile: EIN fester Körper mit vielen Quadern. Türen: je ein kinematischer Körper, sync() zieht sie nach.
import { colliderQuat } from './geo.js'

/** built = Ergebnis von haus()/viertel() (oder Liste von Beschreibungen). opts.skip = Tags auslassen (z. B. ['boden']), opts.groups = Zahl oder d => Zahl. */
export function bauRapier(R, world, built, { skip = [], friction = 0.8, groups } = {}) {
  const list = Array.isArray(built) ? built : built.colliders
  const fixed = world.createRigidBody(R.RigidBodyDesc.fixed())
  const doors = [], handles = []
  const desc = d => {
    const c = R.ColliderDesc.cuboid(d.halfExtents[0], d.halfExtents[1], d.halfExtents[2]).setFriction(friction)
    if (groups != null) c.setCollisionGroups(typeof groups === 'function' ? groups(d) : groups) // groups(d) = je Tag (z. B. Glas eigene Gruppe)
    return c
  }
  for (const d of list) {
    if (d.type !== 'box' || skip.includes(d.tag)) continue
    if (d.dynamic) {
      const q = colliderQuat(d)
      const body = world.createRigidBody(R.RigidBodyDesc.kinematicPositionBased().setTranslation(d.center[0], d.center[1], d.center[2]).setRotation(q))
      handles.push(world.createCollider(desc(d), body)); doors.push({ d, body }); continue
    }
    const c = desc(d).setTranslation(d.center[0], d.center[1], d.center[2]).setRotation(colliderQuat(d))
    handles.push(world.createCollider(c, fixed))
  }
  return {
    body: fixed, colliders: handles, tueren: doors, // tueren: [{ d (Beschreibung), body }]
    /** Türen nachziehen – jeden Physik-Schritt nach built.update() aufrufen. */
    sync() { for (const { d, body } of doors) { body.setNextKinematicTranslation({ x: d.center[0], y: d.center[1], z: d.center[2] }); body.setNextKinematicRotation(colliderQuat(d)) } },
    dispose() { for (const { body } of doors) world.removeRigidBody(body); world.removeRigidBody(fixed) },
  }
}
