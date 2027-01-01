#!/usr/bin/env python3
"""Vorschau des Rallye-Autos ohne Unity (Blender als Python-Paket: pip install bpy). Dazu der Lackbogen, den karosse.py und rallye-lack.py teilen.
python3 schau.py [--modul karosse,rad,...] [--blick vorn,hinten,seite,front,heck,oben,ego,radnah] [--aus /tmp/auto] [--probe 48] [--breite 1280]
Ohne --modul: alle Module, die es gibt. Räder werden viermal eingesetzt."""
import argparse
import importlib
import math
import subprocess
import sys
from pathlib import Path

import numpy as np

HIER = Path(__file__).resolve().parent
sys.path.insert(0, str(HIER))
TEX = HIER.parents[1] / 'GameCreationHub/Assets/Spiele/rallye/Texturen'
EINSEITIG = True  # Rückseiten sind in Unity unsichtbar, also auch hier
MODULE = ('karosse', 'rad', 'cockpit', 'fahrer')

# Feld: u0, v0 (Ecke links oben), Maßstab s, Name. v läuft nach unten
LACK_FELDER = {
    'links': (0.005, 0.005, 0.235), 'rechts': (0.005, 0.345, 0.235), 'oben': (0.005, 0.685, 0.155),
    'vorn': (0.69, 0.685, 0.145), 'hinten': (0.69, 0.845, 0.145)}
H = 1.45  # höchste Blechkante; der Flügel darf bis v0 reichen


def lack_uv(P, feld):
    """P (n,3) → Bildkoordinaten (u rechts, v nach UNTEN, 0..1). Für formen.Netz: np.c_[u, 1 - v]"""
    x, y, z = np.asarray(P, float).T
    u0, v0, s = LACK_FELDER[feld]
    u, v = {'links': (2.10 - z, H - y), 'rechts': (2.10 + z, H - y), 'oben': (2.10 - z, 1.0 + x),
            'vorn': (1.0 + x, 1.05 - y), 'hinten': (1.0 - x, 1.05 - y)}[feld]
    return np.c_[u0 + u * s, v0 + v * s]


def quelle():
    """Delta-Modell holen (liegt auf dem Modellzweig, nicht im Arbeitsstand)"""
    p = Path.home() / '.cache/game-creation-hub/rallye/rallye_delta.glb'
    if not p.exists():
        p.parent.mkdir(parents=True, exist_ok=True)
        p.write_bytes(subprocess.check_output(['git', '-C', str(HIER), 'show', 'c1b27cb:unity/GameCreationHub/Assets/Basis/Modelle/fahrzeuge/rallye_delta/rallye_delta.glb']))
    return p


# Farbe, Rauheit, Metall, Lackschicht — nur für die Vorschau, maßgeblich ist Editor/RallyeAuto.cs
STOFF = dict(lack=('#ffffff', .35, 0, 1), kunststoff=('#17181a', .55, 0, 0), gummi=('#0c0c0d', .8, 0, 0), schwarz=('#0f1012', .5, 0, 0), chrom=('#d6d8da', .1, 1, 0),
             chromdunkel=('#5a5d61', .32, 1, 0), alu=('#b2b5b8', .42, 1, 0), carbon=('#15171a', .4, 0, .8), auspuff=('#8b8177', .4, 1, 0), lappen=('#101214', .7, 0, 0),
             haken=('#d02c1a', .45, 0, 0), netz=('#0a0a0b', .7, 0, 0), blinker=('#ff8a12', .15, 0, 0), ruecklicht=('#8e0d08', .12, 0, 1), spiegel=('#8d949b', .03, 1, 0),
             unterboden=('#3a3a3a', .6, .6, 0), innenblech=('#8f959b', .45, 0, 0), reifen=('#1a1918', .85, 0, 0), felge=('#e6e3da', .3, 0, .5), bremse=('#7a766f', .35, 1, 0),
             sattel=('#d9a322', .4, 0, 0), feder=('#e2b426', .4, 0, 0), kaefig=('#c6cacd', .38, 0, .3), polster=('#141517', .9, 0, 0), boden=('#2b2d31', .7, 0, 0),
             flock=('#161719', .95, 0, 0), gurt=('#b4221a', .7, 0, 0), griff=('#121315', .8, 0, 0), sitzstoff=('#24272c', .85, 0, 0), kabel=('#26282b', .6, 0, 0),
             schalter_rot=('#c62a1a', .4, 0, 0), schalter_gelb=('#efb01f', .4, 0, 0), schalter_gruen=('#2f9f4e', .4, 0, 0), wildleder=('#18181a', .95, 0, 0),
             mittelmarke=('#f2be1e', .7, 0, 0), nabe=('#e4570f', .4, 0, 0), handschuh=('#1d1f22', .8, 0, 0), handschuh_grau=('#cfcdc6', .7, 0, 0),
             handschuh_rot=('#dd5210', .8, 0, 0), anzug=('#1b1f26', .8, 0, 0), anzug_rot=('#e4570f', .8, 0, 0), anzug_weiss=('#e2e0d8', .8, 0, 0),
             helm=('#efede6', .15, 0, 1), visier=('#101216', .05, .5, 0), zeiger=('#ff3a1a', .7, 0, 0), led=('#1c2022', .3, 0, 0), birne=('#fff4dc', .2, 0, 0))
GLAS = dict(glas=('#202629', .45), frontscheibe=('#e8eeee', .07), streuglas=('#eef3f6', .22), scheibenschmutz=('#8b7455', 0.0))
BILD = dict(lack=('lack', 'lack_normal'), zifferblatt=('zifferblatt',), display=('display',), trip=('trip',), ziffern=('ziffern',), reifen=('reifen', 'reifen_normal'),
            aufkleber=('aufkleber',), anzug=(None, 'anzug_normal'), handschuh=(None, 'handschuh_normal'))

BLICK = {  # Kamera, Ziel, Brennweite; glTF-Achsen
    'vorn': ((3.1, 1.25, 4.6), (0, .6, .1), 48), 'hinten': ((-3.1, 1.5, -4.6), (0, .65, -.1), 48), 'seite': ((7.5, 1.0, 0), (0, .65, 0), 55), 'rechts': ((-7.5, 1.0, 0), (0, .65, 0), 55),
    'front': ((0, .9, 7.5), (0, .65, 0), 60), 'heck': ((0, 1.1, -7.5), (0, .65, 0), 60), 'oben': ((1.2, 7, .6), (0, .5, 0), 50), 'verfolger': ((0, 2.1, -6.0), (0, 1.0, 2), 35),
    'nahvorn': ((1.9, .9, 3.3), (.35, .6, 1.5), 50), 'nahheck': ((-1.8, 1.0, -3.3), (-.3, .8, -1.5), 50), 'radnah': ((2.6, .5, 1.9), (.85, .33, 1.278), 60), 'tuer': ((3.2, 1.1, .5), (.8, .8, -.1), 45),
    'ego': ((.35, 1.18, -.25), (.33, 1.08, 1.0), 20), 'egolinks': ((.35, 1.18, -.25), (1.2, 1.0, .5), 22), 'egorechts': ((.35, 1.18, -.25), (-.6, .85, .5), 20)}


def rendern(netze, blick, aus, probe=48, breite=1280):
    import bpy
    from mathutils import Vector
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s, mats = bpy.context.scene, {}

    def hexe(h):
        return [((int(h[i:i + 2], 16) / 255 + .055) / 1.055) ** 2.4 if int(h[i:i + 2], 16) > 10 else int(h[i:i + 2], 16) / 3294.6 for i in (1, 3, 5)] + [1]

    def stoff(n):
        if n in mats:
            return mats[n]
        m = mats[n] = bpy.data.materials.new(n)
        m.use_nodes = True
        t = m.node_tree
        b = next(k for k in t.nodes if k.type == 'BSDF_PRINCIPLED')
        f, r, me, co = STOFF.get(n, ('#ff00ff', .5, 0, 0))
        if n not in STOFF and n not in GLAS and n not in BILD:
            print('Unbekanntes Material (rosa):', n)
        b.inputs['Base Color'].default_value, b.inputs['Roughness'].default_value, b.inputs['Metallic'].default_value = hexe(f), r, me
        b.inputs['Coat Weight'].default_value, b.inputs['Coat Roughness'].default_value = co, .04
        if n in GLAS:
            b.inputs['Base Color'].default_value, b.inputs['Alpha'].default_value, b.inputs['Roughness'].default_value = hexe(GLAS[n][0]), GLAS[n][1], .03
        if n == 'birne':
            b.inputs['Emission Color'].default_value, b.inputs['Emission Strength'].default_value = (1, .9, .7, 1), 3
        bilder = BILD.get(n, ())
        for i, name in enumerate(bilder):
            p = TEX / f'{name}.png'
            if not name or not p.exists():
                continue
            k = t.nodes.new('ShaderNodeTexImage')
            k.image = bpy.data.images.load(str(p))
            if i == 0:
                t.links.new(k.outputs[0], b.inputs['Base Color'])
                if n in ('display', 'trip', 'ziffern', 'zifferblatt'):
                    t.links.new(k.outputs[0], b.inputs['Emission Color'])
                    b.inputs['Emission Strength'].default_value = 1
            else:
                k.image.colorspace_settings.name = 'Non-Color'
                q = t.nodes.new('ShaderNodeNormalMap')
                t.links.new(k.outputs[0], q.inputs['Color'])
                t.links.new(q.outputs[0], b.inputs['Normal'])
        if EINSEITIG:  # wie Unity: Rückseiten unsichtbar
            aus = next(k for k in t.nodes if k.type == 'OUTPUT_MATERIAL')
            g, d, x = (t.nodes.new(k) for k in ('ShaderNodeNewGeometry', 'ShaderNodeBsdfTransparent', 'ShaderNodeMixShader'))
            t.links.new(g.outputs['Backfacing'], x.inputs[0])
            t.links.new(b.outputs[0], x.inputs[1])
            t.links.new(d.outputs[0], x.inputs[2])
            t.links.new(x.outputs[0], aus.inputs['Surface'])
        return m

    def dazu(n, M):
        for mat, teile in n.teile.items():
            o, P, N, U, I = 0, [], [], [], []
            for p, q, u, i in teile:
                P.append(p), N.append(q), U.append(u), I.append(i + o)
                o += len(p)
            P, N, U, I = np.vstack(P), np.vstack(N), np.vstack(U), np.vstack(I)
            P = P @ M[:3, :3].T + M[:3, 3]
            N = N @ np.linalg.inv(M[:3, :3])
            if np.linalg.det(M[:3, :3]) < 0:
                I = I[:, ::-1]
            P, N = np.c_[P[:, 0], -P[:, 2], P[:, 1]], np.c_[N[:, 0], -N[:, 2], N[:, 1]]
            me = bpy.data.meshes.new(n.name)
            me.from_pydata(P.tolist(), [], I.tolist())
            l = me.uv_layers.new()
            l.data.foreach_set('uv', U[I.reshape(-1)].reshape(-1))
            me.normals_split_custom_set_from_vertices((N / (np.linalg.norm(N, axis=1, keepdims=True) + 1e-12)).tolist())
            me.materials.append(stoff(mat))
            s.collection.objects.link(bpy.data.objects.new(n.name, me))

    from formen import dreh, lage
    E = np.eye(4)
    innen = [b for b in blick if b.startswith('ego')]
    for n in netze:
        if n.name in ('rad', 'sattel'):
            for z in (1.278, -1.272):
                for sx in (1, -1):
                    dazu(n, lage((sx * .825, .325, z), None if sx > 0 else dreh(0, 180)))
        elif n.name == 'lenkrad' or n.name.startswith('hand_'):
            dazu(n, lage((.35, .945, .29), dreh(20)))
        elif n.name == 'zeiger':
            dazu(n, lage(np.array((.35, .957, .438)) + dreh(16) @ np.array((.088, -.004, -.006)), dreh(16)))
        elif n.name in ('oberarm', 'unterarm'):
            pass  # bewegt Wagen.cs, siehe fahrer.py
        elif n.name == 'fahrer' and innen and len(innen) == len(blick):
            pass
        else:
            dazu(n, E)
    s.render.engine, s.cycles.samples, s.cycles.use_denoising = 'CYCLES', probe, True
    s.render.threads_mode, s.render.threads = 'FIXED', 2
    s.view_settings.view_transform = 'AgX'
    s.render.resolution_x, s.render.resolution_y = breite, int(breite * 9 / 16)
    w = s.world = bpy.data.worlds.new('w')
    w.use_nodes = True
    bg = next(k for k in w.node_tree.nodes if k.type == 'BACKGROUND')
    hdr = HIER.parents[1] / 'GameCreationHub/Assets/Spiele/rallye/CC0/himmel/mittag.hdr'
    env = w.node_tree.nodes.new('ShaderNodeTexEnvironment')
    env.image = bpy.data.images.load(str(hdr))
    w.node_tree.links.new(env.outputs[0], bg.inputs[0])
    bg.inputs[1].default_value = 1
    so = bpy.data.objects.new('sonne', bpy.data.lights.new('sonne', 'SUN'))
    so.data.energy, so.data.angle, so.rotation_euler = 3.5, .01, (.85, .1, .7)
    s.collection.objects.link(so)
    bpy.ops.mesh.primitive_plane_add(size=80)
    b = bpy.data.materials.new('grund')
    b.use_nodes = True
    k = next(k for k in b.node_tree.nodes if k.type == 'BSDF_PRINCIPLED')
    k.inputs['Base Color'].default_value, k.inputs['Roughness'].default_value = (.16, .145, .125, 1), .9
    bpy.context.object.data.materials.append(b)
    c = bpy.data.objects.new('kamera', bpy.data.cameras.new('kamera'))
    s.collection.objects.link(c)
    s.camera, c.data.clip_start = c, .02
    for name in blick:
        v, z, f = BLICK[name]
        v, z = Vector((v[0], -v[2], v[1])), Vector((z[0], -z[2], z[1]))
        c.location, c.rotation_euler, c.data.lens = v, (z - v).to_track_quat('-Z', 'Y').to_euler(), f
        s.render.filepath = f'{aus}_{name}.png'
        bpy.ops.render.render(write_still=True)
        print('Bild', s.render.filepath)


if __name__ == '__main__':
    a = argparse.ArgumentParser()
    a.add_argument('--modul', default='')
    a.add_argument('--blick', default='vorn,hinten')
    a.add_argument('--aus', default='/tmp/auto')
    a.add_argument('--probe', type=int, default=48)
    a.add_argument('--breite', type=int, default=1280)
    a = a.parse_args()
    netze = []
    for m in (a.modul.split(',') if a.modul else [m for m in MODULE if (HIER / f'{m}.py').exists()]):
        t = importlib.import_module(m).baue()
        print(m, {n.name: n.zahl() for n in t})
        netze += t
    rendern(netze, a.blick.split(','), a.aus, a.probe, a.breite)
