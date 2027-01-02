"""Zeigt irgendein Modell (.glb) ohne Unity, Kamera stellt sich selbst auf.
zeig.py <datei.glb ab Spielordner oder Assets/…> [--teil name,name] [--blick vorn,hinten,seite,front,heck,oben,nah] [--probe 24] [--breite 960] [--liste]
Ohne Bilder im Modell bekommt jedes Material eine eigene Farbe: Hier zählt die Form, den Stoff gibt erst Unity dazu."""
import argparse
import colorsys
import os
import sys
import zlib
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import studio  # noqa: E402

RICHTUNG = {'vorn': (.62, .32, .9), 'hinten': (-.62, .36, -.9), 'seite': (1, .12, .02), 'rechts': (-1, .12, .02), 'front': (0, .12, 1), 'heck': (0, .15, -1), 'oben': (.15, 1, .1), 'nah': (.75, .25, .7)}
a = argparse.ArgumentParser()
a.add_argument('datei')
a.add_argument('--teil', default='')
a.add_argument('--blick', default='vorn,hinten')
a.add_argument('--probe', type=int, default=24)
a.add_argument('--breite', type=int, default=960)
a.add_argument('--liste', action='store_true')
a = a.parse_args()
wahl = [Path(a.datei), Path(os.environ.get('MODELL_SPIEL', '.')) / a.datei, studio.ASSETS.parent / a.datei, studio.WURZEL / a.datei]
datei = next((p for p in wahl if p.is_file()), None)
if not datei:
    sys.exit('Datei nicht gefunden: ' + a.datei)
import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(datei))
netze = [o for o in bpy.context.scene.objects if o.type == 'MESH']
summe = 0
for o in netze:
    n = sum(len(p.vertices) - 2 for p in o.data.polygons)
    summe += n
    if a.liste:
        print(f'{o.name:28} {n:7} Dreiecke  {", ".join(m.name for m in o.data.materials if m)}')
print(f'{datei.name}: {len(netze)} Teile, {summe} Dreiecke')
if a.teil:
    teile = a.teil.split(',')
    for o in [o for o in netze if not any(t in o.name for t in teile)]:
        netze.remove(o)
        bpy.data.objects.remove(o)
    if not netze:
        sys.exit('Kein Teil heißt so, Namen zeigt --liste')
for m in bpy.data.materials:
    b = next((k for k in m.node_tree.nodes if k.type == 'BSDF_PRINCIPLED'), None) if m.node_tree else None
    if b and not any(k.type == 'TEX_IMAGE' for k in m.node_tree.nodes):
        b.inputs['Base Color'].default_value = (*colorsys.hsv_to_rgb(zlib.crc32(m.name.encode()) % 360 / 360, .3, .45), 1)
        b.inputs['Roughness'].default_value, b.inputs['Metallic'].default_value = .45, 0
bpy.context.view_layer.update()
E = [o.matrix_world @ Vector(c) for o in netze for c in o.bound_box]
lo, hi = (Vector([f(e[i] for e in E) for i in range(3)]) for f in (min, max))
m, r = (lo + hi) / 2, (hi - lo).length / 2
print('Größe (Breite x Höhe x Länge):', ' x '.join(f'{v:.2f}' for v in (hi.x - lo.x, hi.z - lo.z, hi.y - lo.y)), 'm')
s = studio.aufbau(a.probe, a.breite)
bpy.data.objects[next(o.name for o in s.objects if o.type == 'MESH' and o not in netze)].location.z = lo.z
ziel = (m.x, m.z, -m.y)
for b in a.blick.split(','):
    d = Vector(RICHTUNG[b]).normalized() * r * (2.0 if b == 'nah' else 3.1)
    studio.foto(s, tuple(z + k for z, k in zip(ziel, d)), ziel, 50, studio.aus(f'{datei.stem}_{b}.jpg'))
