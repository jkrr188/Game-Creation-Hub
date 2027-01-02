"""Neues Motorrad (Assets/Spiele/motocross/Modellbau~) als .blend für die Vorschau des Fahrers: bikeblend.py <bike> <ziel.blend>. Eigener Lauf, weil dort auch Module „teile“ und „schau“ heißen"""
import sys, pathlib
hier=pathlib.Path(__file__).resolve(); q=next(p for p in (hier.parents[2]/'GameCreationHub/Assets/Spiele/motocross/Modellbau~',pathlib.Path('/tmp/swarm/fahrer/unity/werkzeuge/motocross-bike')) if p.exists()); sys.path.insert(0,str(q)); sys.path[:]=[p for p in sys.path if pathlib.Path(p or '.').resolve()!=hier.parent]
import schau; from schau import *
bpy.ops.wm.read_factory_settings(use_empty=True); l=motorrad(1)
for wo in ('koerper','lenkung','gabel','vorderrad','hinterrad','schwinge'):
    vor=set(bpy.data.objects); zeige([x for x in l if x[0]==wo],sys.argv[1])
    for o in set(bpy.data.objects)-vor: o.name='BIKE|'+wo+'|'+o.name
print(len(bpy.data.objects),'Teile'); bpy.ops.wm.save_as_mainfile(filepath=sys.argv[2])
