#!/usr/bin/env python3
"""Vorschau der Derby-Autos ohne Unity, mit echten Bildern und Stoffen: schau.py <muscle|pickup|buggy|bosstruck|wracks|wrack1…5> [--blick vorn,hinten,…] [--teil haube,rad] [--probe 16] [--breite 800]
Blicke: vorn hinten seite front heck oben nah (Front) nahheck rad cockpit. Mehrere Autos mit Komma. Zeigt Modelle/<auto>.glb mit montierten Rädern.
NICHT zu sehen: was erst Unity anschweißt (Panzerung, Rammbügel, Waffen, Fahrer, Armaturen, Käfig) – das steht in Editor/DerbyAutos.cs."""
import argparse
import sys
from pathlib import Path

import numpy as np

HIER = Path(__file__).resolve().parent
sys.path[:0] = [str(HIER), str(HIER.parents[2] / 'Basis/Modellbau~')]
import studio  # noqa: E402
from gemeinsam import SPIEL  # noqa: E402
from glb import Datei  # noqa: E402

# Laufzeit/Vertrag.cs (Mass) und Editor/DerbyAutos.cs (Raeder, Auge). Hier in glTF-Achsen: x = links, also Unity-x mal −1
MASS = {  # Länge, Breite, Höhe, Radhalbmesser, halbe Spur, Achsen [(z, Teil)], Augpunkt der Cockpit-Kamera
    'muscle': (4.7, 1.95, 1.35, .36, .82, [(1.42, 'rad'), (-1.42, 'rad')], (.44, 1.165, -.18)),
    'pickup': (5.2, 2.05, 1.85, .42, .87, [(1.60, 'rad_v'), (-1.60, 'rad_h')], (.45, 1.62, .28)),
    'buggy': (3.7, 1.95, 1.65, .42, .84, [(1.22, 'rad_v'), (-1.22, 'rad_h')], (0, 1.30, -.12)),
    'bosstruck': (7.2, 2.9, 3.2, .62, 1.18, [(2.30, 'rad_v'), (-1.63, 'rad_h'), (-2.97, 'rad_h')], None)}  # Truck: innen hohl, keine Cockpit-Sicht
WRACK = (4.7, 2.0, 1.5, 0, 0, [], None)

# Material im .glb → (Bilder in Texturen/, Glätte), maßgeblich ist Editor/DerbyTeile.cs, Material(). Diese Stoffe sind in Unity beidseitig
BILD = dict(lack=('muscle_lack', .92), chrom=('muscle_chrom', 1), innen=('muscle_innen', 1), reifen=('muscle_reifen', 1), unten=('muscle_unten', 1), teile=('muscle_teile', 1), pickup=('pickup', .9), pickup_innen=('pickup_innen', .8), buggy=('buggy', .9), raeder=('raeder', 1))
BOSS = dict(lack=('boss_lack', 1), chrom=('boss_chrom', 1), teile=('boss_teile', 1), raeder=('boss_raeder', 1))
TON = {f'wrack{i}': (.92, .88, .84) for i in range(1, 6)}
# ohne Bilder: Farbe, Rauheit, Leuchten, Deckung. lampen und ruecklicht sind in Unity einseitig: Rückseiten unsichtbar
GLATT = dict(glas_hell=('#10161a', .07, None, .34), klarglas=('#dfe6e6', .07, None, .20), rotglas=('#5a0604', .07, None, .88), glas=('#0b1014', .07, None, .62), lampen=('#e6d2a6', .1, (1, .72, .38, 1.5), 1), ruecklicht=('#6a0c08', .15, (1, .06, .03, 1), 1))
GLATT |= dict(glas_alt=('pickup_glas.png', .15, None, 1), glaskante=('#8fb5a4', .1, None, .8), blinker=('#b8560c', .15, None, 1))  # Pickup; .png = Bild mit Deckung
EINSEITIG = ('lampen', 'ruecklicht', 'blinker')


def blicke(name):
    """Kamera, Ziel, Brennweite je Blick, in glTF-Achsen"""
    l, b, h, r, s, achsen, auge = MASS.get(name, WRACK)
    if name == 'wracks':
        l, h = 13, 1.5
    g = max(l, h * 1.9) * (1.2 if h > 2.5 else 1)
    za, m = achsen[0][0] if achsen else l * .3, .46 * h
    return {'vorn': ((.78 * g, .30 * g, 1.12 * g), (0, m, .02 * l), 40), 'hinten': ((-.78 * g, .33 * g, -1.12 * g), (0, m, -.02 * l), 40),
            'seite': ((1.95 * g, .17 * g, 0), (0, m, 0), 50), 'front': ((0, .2 * g, 1.6 * g), (0, m, 0), 62), 'heck': ((0, .24 * g, -1.6 * g), (0, m, 0), 62), 'oben': ((.35 * g, 1.6 * g, .2 * g), (0, .3 * h, 0), 50),
            'nah': ((1.15 * b, .78 * h, .5 * l + .75 * b), (.18 * b, .42 * h, .36 * l), 40), 'nahheck': ((-1.15 * b, .85 * h, -.5 * l - .75 * b), (-.18 * b, .45 * h, -.36 * l), 40),
            'rad': ((s + 4.2 * r, 1.5 * r, za + 2.2 * r), (s, r, za), 42), 'cockpit': (auge, auge and (auge[0] * .97, auge[1] - .16, auge[2] + 1), 18)}


def szene(name, nur):
    """[(Teil, Material, P, N, U, I)] in glTF-Achsen, Räder an den Achsen"""
    wrack = name.startswith('wrack')
    T = Datei(str(SPIEL / f"Modelle/{'wracks' if wrack else name}.glb")).teile()
    aus, (*_, r, s, achsen, _a) = [], MASS.get(name, WRACK)
    for t in T:
        if nur and not any(t['name'].startswith(n) for n in nur):
            continue
        if wrack:
            if t['name'].endswith('_fern') != name.endswith('_fern') or name.removesuffix('_fern') not in ('wracks', t['name'].removesuffix('_fern')):
                continue
            x = (3 - int(t['name'][5])) * 3.1 if name.startswith('wracks') else 0
            aus.append((t['name'], t['mat'], t['P'] + [x, 0, 0], t['N'], t['U'], t['I']))
        elif t['name'].startswith('rad'):
            for z, teil in achsen:
                if teil == t['name']:  # das Modell zeigt das rechte Rad
                    for q in (-1, 1):
                        d = np.array([-q, 1, -q])
                        aus.append((t['name'], t['mat'], t['P'] * d + [q * s, r, z], t['N'] * d, t['U'], t['I']))
        elif t['mat'] == 'lampen':  # wie DerbyAutos.Ruecklichter: hinter der Mitte rot
            h = t['P'][t['I'][:, 0]][:, 2] < 0
            aus += [(t['name'], m, t['P'], t['N'], t['U'], t['I'][w]) for m, w in (('lampen', ~h), ('ruecklicht', h)) if w.any()]
        else:
            aus.append((t['name'], t['mat'], t['P'], t['N'], t['U'], t['I']))
    return aus


def lin(c):
    c = np.asarray(c, float)
    return np.where(c > .04045, ((c + .055) / 1.055) ** 2.4, c / 12.92)


def stoff(bpy, auto, n):
    m = bpy.data.materials.new(n)
    m.use_nodes = True
    t = m.node_tree
    b = next(k for k in t.nodes if k.type == 'BSDF_PRINCIPLED')
    e, v = b.inputs, t.links.new

    def knoten(art, ein=(), **w):
        k = t.nodes.new(art)
        for a, x in w.items():
            setattr(k, a, x)
        for i, x in ein:
            k.inputs[i].default_value = x
        return k

    def bild(satz, art):
        k = knoten('ShaderNodeTexImage', image=bpy.data.images.load(str(SPIEL / f'Texturen/{satz}_{art}_2k.jpg')))
        if art != 'farbe':
            k.image.colorspace_settings.name = 'Non-Color'
        return k.outputs[0]

    if n in GLATT:
        f, rauh, licht, deck = GLATT[n]
        if f.endswith('.png'):
            k, f = knoten('ShaderNodeTexImage', image=bpy.data.images.load(str(SPIEL / 'Texturen' / f))), '#808080'
            v(k.outputs[0], e['Base Color']), v(k.outputs[1], e['Alpha'])
        e['Base Color'].default_value, e['Roughness'].default_value, e['Alpha'].default_value = (*lin([int(f[i:i + 2], 16) / 255 for i in (1, 3, 5)]), 1), rauh, deck
        if licht:
            e['Emission Color'].default_value, e['Emission Strength'].default_value = (*lin(licht[:3]), 1), licht[3]
    else:
        satz, glatt = (BOSS if auto == 'bosstruck' else {}).get(n) or BILD.get(n) or (n, .5)
        arm = knoten('ShaderNodeSeparateColor')
        v(bild(satz, 'arm'), arm.inputs[0])
        # Schatten aus dem Bild nur halb: HDRP nimmt ihn fürs Umgebungslicht, hier rechnet das Licht die großen Schatten schon selbst
        schatten = knoten('ShaderNodeMapRange', ((3, .5), (4, 1)))
        v(arm.outputs[0], schatten.inputs[0])
        mal = knoten('ShaderNodeVectorMath', operation='SCALE')
        ton = knoten('ShaderNodeVectorMath', ((1, tuple(lin(TON.get(n, (1, 1, 1))))),), operation='MULTIPLY')
        v(bild(satz, 'farbe'), ton.inputs[0]), v(ton.outputs[0], mal.inputs[0]), v(schatten.outputs[0], mal.inputs['Scale']), v(mal.outputs[0], e['Base Color'])
        rauh = knoten('ShaderNodeMapRange', ((3, 1 - glatt), (4, 1)))  # Glätte = glatt · (1 − Rauheit)
        v(arm.outputs[1], rauh.inputs[0]), v(rauh.outputs[0], e['Roughness']), v(arm.outputs[2], e['Metallic'])
        no = knoten('ShaderNodeNormalMap')
        v(bild(satz, 'nor_gl'), no.inputs['Color']), v(no.outputs[0], e['Normal'])
    if n in EINSEITIG:
        g, d, x = (t.nodes.new(k) for k in ('ShaderNodeNewGeometry', 'ShaderNodeBsdfTransparent', 'ShaderNodeMixShader'))
        v(g.outputs['Backfacing'], x.inputs[0]), v(b.outputs[0], x.inputs[1]), v(d.outputs[0], x.inputs[2])
        v(x.outputs[0], next(k for k in t.nodes if k.type == 'OUTPUT_MATERIAL').inputs['Surface'])
    return m


def zeige(name, wahl, nur, probe, breite):
    import bpy
    bpy.ops.wm.read_factory_settings(use_empty=True)
    alle = blicke(name)
    falsch = [b for b in wahl if b not in alle or not alle[b][0]]
    if falsch:
        raise SystemExit(f'Blick gibt es für {name} nicht: {", ".join(falsch)}')
    mats, zahl, glas = {}, {}, []
    for teil, mat, P, N, U, I in szene(name, nur):
        zahl[teil] = zahl.get(teil, 0) + len(I)
        me = bpy.data.meshes.new(teil)
        me.from_pydata(np.c_[P[:, 0], -P[:, 2], P[:, 1]].tolist(), [], I.tolist())
        me.uv_layers.new().data.foreach_set('uv', np.c_[U[:, 0], 1 - U[:, 1]][I.reshape(-1)].reshape(-1))
        me.normals_split_custom_set_from_vertices(np.c_[N[:, 0], -N[:, 2], N[:, 1]].tolist())
        me.materials.append(mats.get(mat) or mats.setdefault(mat, stoff(bpy, name, mat)))
        o = bpy.data.objects.new(teil, me)
        bpy.context.scene.collection.objects.link(o)
        if teil == 'glas':
            glas.append(o)
    if not zahl:
        raise SystemExit('Kein Teil heißt so')
    print(name, 'Dreiecke mit allen Rädern:', sum(zahl.values()), zahl)
    s = studio.aufbau(probe, breite)
    sonne = bpy.data.objects['sonne'].rotation_euler
    vorn = sonne[2]
    for b in wahl:
        sonne[2] = vorn + (np.pi if b in ('hinten', 'heck', 'nahheck') else 0)  # Sonne immer auf der gezeigten Seite
        for o in glas:
            o.hide_render = b == 'cockpit'  # wie im Spiel: von innen ohne Scheiben
        studio.foto(s, *alle[b], studio.aus(f'{name}_{b}.jpg'))


if __name__ == '__main__':
    a = argparse.ArgumentParser()
    a.add_argument('auto')
    a.add_argument('--blick', default='vorn,hinten')
    a.add_argument('--teil', default='')
    a.add_argument('--probe', type=int, default=16)
    a.add_argument('--breite', type=int, default=800)
    a = a.parse_args()
    for n in a.auto.split(','):
        if n not in MASS and n.removesuffix('_fern') not in ('wracks', 'wrack1', 'wrack2', 'wrack3', 'wrack4', 'wrack5'):
            raise SystemExit(f'Auto „{n}“ gibt es nicht. Da sind: {", ".join(MASS)}, wracks, wrack1 … wrack5')
        zeige(n, a.blick.split(','), [t for t in a.teil.split(',') if t], a.probe, a.breite)
