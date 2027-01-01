#!/usr/bin/env python3
"""Setzt das Rallye-Auto „Vuk 17 Evo“ zusammen: karosse.py, rad.py, cockpit.py, fahrer.py → Assets/Spiele/rallye/Modelle/rallyeauto.glb.
Prüft vorher Knoten, Dreiecke und Materialnamen nach VERTRAG.md; bei einem Fehler bleibt die alte Datei stehen.
python3 unity/werkzeuge/rallye/rallye-auto.py [--trocken]   (numpy, trimesh, shapely, mapbox_earcut)"""
import importlib
import re
import sys
from pathlib import Path

import numpy as np

HIER = Path(__file__).resolve().parent
sys.path.insert(0, str(HIER))
from formen import glb_schreiben  # noqa: E402

RALLYE = HIER.parents[1] / 'GameCreationHub/Assets/Spiele/rallye'
KNOTEN = {
    'karosse': ['karosse', 'innenblech', 'scheiben', 'frontschmutz'],
    'rad': ['rad', 'sattel'],
    'cockpit': ['cockpit', 'zeiger', 'tempo0', 'tempo1', 'tempo2', 'gang'] + [f'led{i}' for i in range(10)],
    'fahrer': ['lenkrad', 'hand_l', 'hand_r', 'oberarm', 'unterarm', 'fahrer']}
# Höchstens so viele Dreiecke: Name eines Moduls = alles darin, sonst ein Knoten
BUDGET = {('karosse', None): 130_000, ('rad', 'rad'): 16_000, ('rad', 'sattel'): 2_000, ('cockpit', None): 90_000, ('fahrer', None): 60_000}
# Diese Materialien sucht RallyeAuto.cs im Knoten
PFLICHT = {'karosse': ['lack', 'ruecklicht', 'birne'], 'cockpit': ['spiegel'], 'scheiben': ['frontscheibe', 'glas'], 'frontschmutz': ['scheibenschmutz']}


def pruefe(module):
    fehler, stoffe = [], set(re.findall(r'"(\w+)"', (RALLYE / 'Editor/RallyeAuto.cs').read_text('utf8').split('static void Material(')[1]))
    for m, netze in module.items():
        namen = [n.name for n in netze]
        fehler += [f'{m}.py: Knoten {k} fehlt' for k in KNOTEN[m] if k not in namen]
        fehler += [f'{m}.py: Knoten {k} gehört nicht hierher oder ist doppelt' for k in sorted(set(namen)) if k not in KNOTEN[m] or namen.count(k) > 1]
        for n in netze:
            fehler += [f'{n.name}: Material {k} fehlt' for k in PFLICHT.get(n.name, []) if k not in n.teile]
            fehler += [f'{n.name}: Material {k} gibt es in RallyeAuto.cs nicht' for k in n.teile if k not in stoffe]
            for mat, teile in n.teile.items():
                for p, q, u, i in teile:
                    if not all(np.isfinite(a).all() for a in (p, q, u)):
                        fehler.append(f'{n.name}/{mat}: ungültige Zahlen')
                    if len(i) and i.max() >= len(p):
                        fehler.append(f'{n.name}/{mat}: Dreieck zeigt auf eine Ecke, die es nicht gibt')
                    if mat == 'lack' and len(u) and (u.min() < -1e-3 or u.max() > 1.001):
                        fehler.append(f'{n.name}: Lack liegt neben dem Bogen (UV {u.min():.3f} bis {u.max():.3f})')
    for (m, k), hoechstens in BUDGET.items():
        ist = sum(n.zahl() for n in module[m] if k in (None, n.name))
        if ist > hoechstens:
            fehler.append(f'{k or m + ".py"}: {ist} Dreiecke, erlaubt sind {hoechstens}')
    return list(dict.fromkeys(fehler))


if __name__ == '__main__':
    module = {m: importlib.import_module(m).baue() for m in KNOTEN}
    for m, netze in module.items():
        for n in netze:
            if n.zahl() > 300:
                print(f'{m:8} {n.name:12} {n.zahl():6} Dreiecke  {", ".join(n.teile)}')
    fehler = pruefe(module)
    if fehler:
        sys.exit('NICHT GESCHRIEBEN:\n  ' + '\n  '.join(fehler))
    alle = [n for netze in module.values() for n in netze]
    im_spiel = sum(n.zahl() * {'rad': 4, 'sattel': 4, 'oberarm': 2, 'unterarm': 2}.get(n.name, 1) for n in alle)
    if '--trocken' in sys.argv:
        sys.exit(print(f'In Ordnung, {im_spiel} Dreiecke im Spiel, nichts geschrieben'))
    ziel = RALLYE / 'Modelle/rallyeauto.glb'
    glb_schreiben(ziel, alle)
    print(f'{im_spiel} Dreiecke im Spiel (vier Räder), {ziel.stat().st_size / 1e6:.1f} MB, {ziel}')
