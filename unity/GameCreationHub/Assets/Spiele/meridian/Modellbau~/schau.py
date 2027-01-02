#!/usr/bin/env python3
"""Vorschau der Figuren und Geräte mit echten Bildern, Farben und dem Licht der Sternwarte, ohne Unity.
Aufruf im Hub: node tools/unity/hub.mjs modell meridian schau.py [--nur soldat,panzer] [--blick reihe,vorn,hinten,seite,oben,nah,brett] [--farbe 0] [--neu] [--probe 16] [--breite 800]
Figuren: soldat panzer laeufer bunker hauptstadt flugzeug vulkan wuerfel (Standard: diese acht) · Geräte: ring sonne teleskop armillar leuchte regal
reihe = alle nebeneinander in zwei Farben, brett = so klein wie im Spiel. --farbe: 0 Rubin 1 Saphir 2 Smaragd 3 Bernstein 4 Amethyst 5 Onyx
--neu baut die mit --nur genannten Figuren aus figuren.py und zeigt sie, ohne etwas im Spiel zu ändern.
Stoffe liest die Vorschau aus Editor/BauplanVorlagen.cs, die Lackfarben aus Skripte/Vertrag.cs, es gibt also nur eine Stelle."""
import argparse
import math
import re
import shutil
import sys
import tempfile
from pathlib import Path

HIER = Path(__file__).resolve().parent
sys.path[:0] = [str(HIER), str(HIER.parents[2] / 'Basis/Modellbau~')]
import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

import figuren as F  # noqa: E402
import studio  # noqa: E402

SPIEL = HIER.parent
NITS = 76.8  # Weiß bei der festen Belichtung 6 des Spiels (BauplanRaum.cs)
HIMMEL, SONNEN = 125, ((370, 31, 208, (1, .90, .80)), (105, 6, 146, (1, .93, .85)))  # Lux, Höhe, Richtung, Farbe, wie in BauplanRaum.cs
BLICK = {  # Drehung der Figur (0 = schaut zur Kamera), Kamera (seitlich, hoch, weg) und Ziel in Figurhöhen oder -breiten, Brennweite
    'vorn': (28, (0, .75, 4.2), .45, 70), 'hinten': (205, (0, .9, 4.2), .45, 70), 'seite': (90, (0, .5, 4.2), .45, 70), 'oben': (25, (0, 3.6, 2.2), .4, 70), 'nah': (22, (.1, .8, 2.5), .62, 70)}
ZAHL = r'(-?[\d.]+)f?'


def lin(c):
    return tuple(x / 12.92 if x <= .04045 else ((x + .055) / 1.055) ** 2.4 for x in c)


def tabelle():
    """Platz im Modell → (Ordner oder None, Kachel in Metern, Glätte, Metall, Farbe, Leuchten)"""
    t, o = (SPIEL / 'Editor/BauplanVorlagen.cs').read_text(), {}
    for p, rest in re.findall(r'plaetze\["(\w+)"\] = Bau\.Material\("[^"]*", (.*?)\);\n', t):
        bild = re.match(r'"([^"]+)"', rest)[1]
        farbe = re.search(r'new Color\(' + ', '.join([ZAHL] * 3), rest)
        z = [float(x) for x in re.findall(ZAHL + r'(?=,|$)', rest.split('", ')[1].split(', new Color')[0])]
        o[p] = (bild, z[0], z[1], z[3], tuple(map(float, farbe.groups())) if farbe else (1, 1, 1), 0)
    for p, farbe, rest in re.findall(r'plaetze\["(\w+)"\] = Bau\.Farbe\("[^"]*", new Color\(([^)]*)\)([^;]*)\);\n', t):
        z = [float(x) for x in re.findall(ZAHL, rest)] + [0, 0]
        o[p] = (None, 1, z[0], z[1], tuple(float(x.strip(' f')) for x in farbe.split(',')), z[2] if len(z) > 4 else 0)
    o['Raummessing'] = ('Texturen/messing', 1.4, 1, 1, (1, 1, 1), 0)
    return o


def lackfarben():
    t = (SPIEL / 'Skripte/Vertrag.cs').read_text()
    return [tuple(map(float, c)) for c in re.findall(r'new Color\(' + ', '.join([ZAHL] * 3) + r'\)', t[t.index('Color[] Farbe'):])[:6]]


STOFF, LACK = tabelle(), lackfarben()


def stoff(name, spieler, ordner):
    """wie Bau.Material und Bau.Farbe: Rauheit = 1 − (1 − Bild) · Glätte"""
    k = f'{name}{spieler if name == "Lack" else ""}|{ordner}'
    if k in bpy.data.materials:
        return bpy.data.materials[k]
    m = bpy.data.materials.new(k)
    m.use_nodes = True
    t = m.node_tree
    b = t.nodes['Principled BSDF']
    if name not in STOFF and name != 'Lack':
        print('Unbekannter Platz (rosa), in BauplanVorlagen.cs eintragen:', name)
    bild, kachel, glatt, metall, farbe, licht = ('Texturen/figuren', 1, 1, 0, LACK[spieler], 0) if name == 'Lack' else STOFF.get(name, (None, 1, .3, 0, (1, 0, .6), 0))
    b.inputs['Base Color'].default_value, b.inputs['Metallic'].default_value, b.inputs['Roughness'].default_value = (*lin(farbe), 1), metall, 1 - glatt
    if name == 'Lack':
        b.inputs['Coat Weight'].default_value, b.inputs['Coat Roughness'].default_value = .5, .1
    if licht:
        b.inputs['Emission Color'].default_value, b.inputs['Emission Strength'].default_value = (*lin(farbe), 1), licht / NITS
    d = ordner / bild if bild else None
    if d and not d.exists():  # aus dem Repertoire, liegt erst nach dem Bau vor
        b.inputs['Base Color'].default_value, b.inputs['Roughness'].default_value = (*(.3 * x for x in lin(farbe)), 1), .55
        return m
    if not d:
        return m

    def lies(art, farbig=False):
        f = d / f'{art}.jpg'
        if not f.exists():
            return None
        i, u, s = (t.nodes.new(x) for x in ('ShaderNodeTexImage', 'ShaderNodeUVMap', 'ShaderNodeMapping'))
        i.image = bpy.data.images.load(str(f), check_existing=True)
        i.image.colorspace_settings.name = 'sRGB' if farbig else 'Non-Color'
        s.inputs['Scale'].default_value = (1 / kachel,) * 3
        t.links.new(u.outputs[0], s.inputs[0])
        t.links.new(s.outputs[0], i.inputs[0])
        return i.outputs[0]
    x = t.nodes.new('ShaderNodeMix')
    x.data_type, x.blend_type, x.inputs[0].default_value, x.inputs[7].default_value = 'RGBA', 'MULTIPLY', 1, (*lin(farbe), 1)
    t.links.new(lies('color', True), x.inputs[6])
    t.links.new(x.outputs[2], b.inputs['Base Color'])
    r = lies('rough')
    if r:
        q = t.nodes.new('ShaderNodeMath')
        q.operation, q.inputs[1].default_value, q.inputs[2].default_value = 'MULTIPLY_ADD', glatt, 1 - glatt  # 1 − (1 − r)·g
        t.links.new(r, q.inputs[0])
        t.links.new(q.outputs[0], b.inputs['Roughness'])
    r = lies('metal')
    if r:
        t.links.new(r, b.inputs['Metallic'])
    return m


def hole(name, spieler, ordner):
    vor = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(ordner / f'Modelle/{name}.fbx'))
    o = next(q for q in bpy.data.objects if q not in vor)
    for i, m in enumerate(o.data.materials):
        o.data.materials[i] = stoff(m.name.split('.')[0], spieler, ordner)
    bpy.context.view_layer.update()
    o.data.transform(o.matrix_world)  # FBX kommt mit gedrehter Achse, danach ist z oben
    o.matrix_world.identity()
    bpy.context.view_layer.update()
    return o


def aufbau(probe, breite, hoehe):
    """Licht der Sternwarte in echten Lux. Blender-Achsen: Unity x = −x, y = z, z = −y; die Kamera des Spiels steht bei Unity −Z, hier +y"""
    s = studio.aufbau(probe, breite, SPIEL / 'Texturen/sternwarte.hdr', boden=False)
    s.render.resolution_y = hoehe
    s.view_settings.look = 'AgX - Medium High Contrast'
    bpy.data.objects.remove(bpy.data.objects['sonne'])
    t = s.world.node_tree
    env = next(k for k in t.nodes if k.type == 'TEX_ENVIRONMENT')
    next(k for k in t.nodes if k.type == 'BACKGROUND').inputs[1].default_value = HIMMEL / NITS
    u, d = t.nodes.new('ShaderNodeTexCoord'), t.nodes.new('ShaderNodeMapping')
    d.inputs['Rotation'].default_value[2] = math.pi / 2
    t.links.new(u.outputs['Generated'], d.inputs[0])
    t.links.new(d.outputs[0], env.inputs[0])
    for lux, hoch, richtung, farbe in SONNEN:
        h, r = math.radians(hoch), math.radians(richtung)
        l = bpy.data.objects.new('licht', bpy.data.lights.new('licht', 'SUN'))
        l.data.energy, l.data.color, l.data.angle = lux / NITS, farbe, .03
        l.rotation_euler = Vector((-math.sin(r) * math.cos(h), -math.cos(r) * math.cos(h), math.sin(h))).to_track_quat('Z', 'Y').to_euler()
        s.collection.objects.link(l)
    # Freies Land der Karte, in echter Größe um die Alpen
    bpy.ops.mesh.primitive_plane_add(size=400)
    b = bpy.context.object
    b.name = 'land'
    m = bpy.data.materials.new('land')
    m.use_nodes = True
    p = m.node_tree.nodes['Principled BSDF']
    i, n, k, x = (m.node_tree.nodes.new(a) for a in ('ShaderNodeTexImage', 'ShaderNodeNewGeometry', 'ShaderNodeMapping', 'ShaderNodeMix'))
    i.image, i.extension = bpy.data.images.load(str(SPIEL / 'Texturen/erde/land_farbe.jpg')), 'MIRROR'
    k.inputs['Scale'].default_value, k.inputs['Location'].default_value = (-1 / 31.4, -1 / 15.7, 1), ((10 + 169.5) / 360, (46 + 90) / 180, 0)
    x.data_type, x.blend_type, x.inputs[0].default_value, x.inputs[7].default_value = 'RGBA', 'MULTIPLY', 1, (*lin((.90, .85, .74)), 1)
    for a, c in ((n.outputs['Position'], k.inputs[0]), (k.outputs[0], i.inputs[0]), (i.outputs[0], x.inputs[6]), (x.outputs[2], p.inputs['Base Color'])):
        m.node_tree.links.new(a, c)
    p.inputs['Roughness'].default_value = .65
    b.data.materials.append(m)
    return s


def knipse(s, von, auf, brennweite, name):
    c = s.camera
    c.location, c.data.lens = von, brennweite
    c.rotation_euler = (Vector(auf) - Vector(von)).to_track_quat('-Z', 'Y').to_euler()
    s.render.filepath = studio.aus(name) + '.jpg'
    bpy.ops.render.render(write_still=True)
    print('Bild', s.render.filepath)


if __name__ == '__main__':
    p = argparse.ArgumentParser()
    p.add_argument('--nur', default='')
    p.add_argument('--blick', default='')
    p.add_argument('--farbe', type=int, default=0)
    p.add_argument('--neu', action='store_true')
    p.add_argument('--probe', type=int, default=16)
    p.add_argument('--breite', type=int, default=800)
    a = p.parse_args()
    welche = a.nur.split(',') if a.nur else list(F.KACHEL)
    blicke = a.blick.split(',') if a.blick else ['vorn', 'hinten'] if a.nur else ['reihe']
    if set(welche) - {*F.KACHEL, *F.RAUM} or set(blicke) - {*BLICK, 'reihe', 'brett'}:
        sys.exit(f'Figuren: {" ".join([*F.KACHEL, *F.RAUM])} · Blicke: {" ".join([*BLICK, "reihe", "brett"])}')
    ordner = SPIEL
    if a.neu:
        if not a.nur:
            sys.exit('--neu braucht --nur, z. B. --nur panzer')
        ordner = Path(tempfile.mkdtemp(prefix='meridian-'))
        for d in ('figuren', 'ring', 'messing'):
            shutil.copytree(SPIEL / 'Texturen' / d, ordner / 'Texturen' / d, copy_function=shutil.copyfile)
        F.ZIEL = str(ordner)
        F.baue(welche)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    hoehe = int(a.breite * (.42 if blicke == ['reihe'] and len(welche) > 4 else .62))
    s = aufbau(a.probe, a.breite, hoehe)
    unten = lambda n: F.HOEHE['wuerfel'] / 2 if n == 'wuerfel' else .12 if n == 'flugzeug' else 8.5 if n == 'ring' else 0
    if set(blicke) & {'reihe', 'brett'}:
        x, alle = 0., []
        for n in welche:
            paar = [hole(n, a.farbe, ordner), hole(n, (a.farbe + 1) % 6, ordner)]
            g = .42 if n == 'wuerfel' else 1  # in echt deutlich größer als die Figuren
            b = max(paar[0].dimensions.x, paar[0].dimensions.y * .8) * g
            for i, o in enumerate(paar):
                o.scale = (g,) * 3
                o.location, o.rotation_euler[2] = (-(x + b / 2), -i * .55 * max(1, b / .5), unten(n) * g), math.pi - math.radians(24)
                alle.append(o)
            x += b + .07
        for o in alle:
            o.location.x += x / 2
        for b in set(blicke) & {'reihe', 'brett'}:
            weg = x * 72 / 36 * (1.05 if b == 'reihe' else 3.2)
            knipse(s, (0, weg * .9, weg * .42), (0, -.12, .12), 72, b)
        for o in alle:
            bpy.data.objects.remove(o)
    for n in welche:
        einzel = [b for b in blicke if b in BLICK]
        if not einzel:
            break
        o = hole(n, a.farbe, ordner)
        g = max(o.dimensions.z, max(o.dimensions.x, o.dimensions.y) * .68)
        o.location.z = unten(n)
        mitte = o.location.z + (o.dimensions.z * -.5 if n in ('wuerfel', 'ring') else 0)
        for b in einzel:
            dreh, (q, hoch, weg), ziel, lens = BLICK[b]
            o.rotation_euler[2] = math.pi - math.radians(dreh)
            knipse(s, (-q * g, weg * g, mitte + hoch * g), (0, 0, mitte + ziel * o.dimensions.z), lens, f'{n}_{b}')
        bpy.data.objects.remove(o)
